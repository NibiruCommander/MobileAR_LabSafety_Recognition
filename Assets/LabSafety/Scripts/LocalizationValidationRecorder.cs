using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class LocalizationValidationRecorder : MonoBehaviour
{
    public string mapId = "lab_001_main_lab";
    [Min(4f)] public float checkpointCaptureSeconds = 12f;
    [Min(0f)] public float checkpointWarmupSeconds = 3f;
    [Min(2)] public int minimumSamplesPerCheckpoint = 10;
    [Min(0.2f)] public float arrivalRadiusMeters = 1f;
    public bool autoUpload = true;
    public string editorUploadUrl = "http://127.0.0.1:8002/api/v1/localization/validation-sessions";
    public string deviceUploadUrl = "http://127.0.0.1:8002/api/v1/localization/validation-sessions";
    [Min(5)] public int uploadTimeoutSeconds = 20;

    public bool IsSessionActive { get; private set; }
    public bool IsCapturingCheckpoint { get; private set; }
    public bool HasSelectedGroundTruth { get; private set; }
    public Vector2 SelectedGroundTruth { get; private set; }
    public float CaptureProgress01 => IsCapturingCheckpoint
        ? Mathf.Clamp01(
            (Time.realtimeSinceStartup - captureStartedRealtime) /
            Mathf.Max(1f, checkpointWarmupSeconds + checkpointCaptureSeconds))
        : 0f;
    public int CurrentSampleCount => activeSamples.Count;
    public int CompletedCheckpointCount => checkpoints.Count;
    public string Status { get; private set; } = "Start a validation route.";
    public bool IsUploading { get; private set; }
    public bool LastUploadSucceeded { get; private set; }
    public LocalizationValidationSession LastCompletedSession { get; private set; }
    public bool HasRecentDiagnosticFrame =>
        lastDiagnosticFrameRealtime >= 0f &&
        Time.realtimeSinceStartup - lastDiagnosticFrameRealtime <= SensorFrameStaleSeconds;
    public bool HasRecentBlePayload { get; private set; }
    public bool HasGyroscopeHeading { get; private set; }
    public bool HasCameraHeading { get; private set; }
    public bool HasCompassHeading { get; private set; }
    public bool HasMapHeadingReference { get; private set; }
    public float RecentSensorFrameRateHz
    {
        get
        {
            if (recentDiagnosticFrameTimes.Count < 2)
            {
                return 0f;
            }

            float duration = recentDiagnosticFrameTimes.Last() - recentDiagnosticFrameTimes.Peek();
            return duration > 0.01f
                ? (recentDiagnosticFrameTimes.Count - 1) / duration
                : 0f;
        }
    }
    public bool IsSensorPreflightReady => EvaluateSensorPreflight(
        HasRecentDiagnosticFrame,
        HasRecentBlePayload,
        HasGyroscopeHeading,
        HasCameraHeading,
        RecentSensorFrameRateHz,
        out _);

    public event Action StateChanged;

    private LabMapData mapData;
    private BeaconLocalizationBridge localizationBridge;
    private readonly List<LocalizationValidationCheckpoint> checkpoints = new List<LocalizationValidationCheckpoint>();
    private readonly List<LocalizationValidationSample> activeSamples = new List<LocalizationValidationSample>();
    private readonly List<LocalizationValidationSample> routeSamples = new List<LocalizationValidationSample>();
    private string sessionId;
    private string sessionStartedUtc;
    private float sessionStartedRealtime;
    private float captureStartedRealtime;
    private string captureStartedUtc;
    private float groundTruthSelectedSessionSeconds;
    private bool retryStarted;
    private bool stateRestored;
    private float nextDraftSaveRealtime;
    private float lastDiagnosticFrameRealtime = -1f;
    private readonly Queue<float> recentDiagnosticFrameTimes = new Queue<float>();

    private const string ActiveDraftFileName = "active_route_validation_draft.json";
    private const float SensorFrameWindowSeconds = 5f;
    private const float SensorFrameStaleSeconds = 3f;
    private const float MinimumSensorFrameRateHz = 0.5f;

    public void Initialize(LabMapData data, BeaconLocalizationBridge bridge)
    {
        if (localizationBridge != null)
        {
            localizationBridge.DiagnosticFrameCaptured -= HandleDiagnosticFrame;
        }

        mapData = data;
        localizationBridge = bridge;
        if (localizationBridge != null)
        {
            localizationBridge.DiagnosticFrameCaptured -= HandleDiagnosticFrame;
            localizationBridge.DiagnosticFrameCaptured += HandleDiagnosticFrame;
        }

        RestoreDraftIfAvailable();

        if (!retryStarted && Application.isPlaying)
        {
            retryStarted = true;
            StartCoroutine(RetryPendingUploads());
        }
    }

    private void Update()
    {
        if (IsCapturingCheckpoint &&
            Time.realtimeSinceStartup - captureStartedRealtime >=
            checkpointWarmupSeconds + checkpointCaptureSeconds)
        {
            CompleteCheckpointCapture();
        }
    }

    private void OnDestroy()
    {
        SaveDraft();
        if (localizationBridge != null)
        {
            localizationBridge.DiagnosticFrameCaptured -= HandleDiagnosticFrame;
        }
    }

    public void BeginSession()
    {
        IsSessionActive = true;
        IsCapturingCheckpoint = false;
        HasSelectedGroundTruth = false;
        checkpoints.Clear();
        activeSamples.Clear();
        routeSamples.Clear();
        sessionId = "route_validation_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
        sessionStartedUtc = DateTime.UtcNow.ToString("O");
        sessionStartedRealtime = Time.realtimeSinceStartup;
        LastCompletedSession = null;
        IsUploading = false;
        LastUploadSucceeded = false;
        SetStatus("Validation route started. Select your real position on the map.");
        SaveDraft();
    }

    public void CancelSession()
    {
        IsSessionActive = false;
        IsCapturingCheckpoint = false;
        HasSelectedGroundTruth = false;
        checkpoints.Clear();
        activeSamples.Clear();
        routeSamples.Clear();
        SetStatus("Validation route cancelled.");
        DeleteDraft();
    }

    public void SetGroundTruthPosition(Vector2 mapPosition)
    {
        if (!IsSessionActive)
        {
            BeginSession();
        }

        SelectedGroundTruth = mapData != null
            ? new Vector2(
                Mathf.Clamp(mapPosition.x, 0f, mapData.mapSize.x),
                Mathf.Clamp(mapPosition.y, 0f, mapData.mapSize.y))
            : mapPosition;
        HasSelectedGroundTruth = true;
        groundTruthSelectedSessionSeconds = Mathf.Max(0f, Time.realtimeSinceStartup - sessionStartedRealtime);
        float expectedHeading = CalculateExpectedHeading();
        string headingInstruction = expectedHeading >= 0f
            ? $" Face the direction you just walked ({expectedHeading:0}° on the map)."
            : " The first point records position only.";
        SetStatus(
            $"True position selected: ({SelectedGroundTruth.x:0.00}, {SelectedGroundTruth.y:0.00})." +
            headingInstruction + " Tap Check In.");
        SaveDraft();
    }

    public bool BeginCheckpointCapture()
    {
        if (!IsSessionActive || IsCapturingCheckpoint || !HasSelectedGroundTruth)
        {
            return false;
        }
        if (!EvaluateSensorPreflight(
                HasRecentDiagnosticFrame,
                HasRecentBlePayload,
                HasGyroscopeHeading,
                HasCameraHeading,
                RecentSensorFrameRateHz,
                out string reason))
        {
            SetStatus("Sensor preflight failed: " + reason);
            return false;
        }

        activeSamples.Clear();
        captureStartedRealtime = Time.realtimeSinceStartup;
        captureStartedUtc = DateTime.UtcNow.ToString("O");
        IsCapturingCheckpoint = true;
        SetStatus(
            $"Checkpoint {checkpoints.Count + 1}: hold still for {checkpointWarmupSeconds:0} s warm-up, " +
            $"then {checkpointCaptureSeconds:0} s automatic capture.");
        SaveDraft();
        return true;
    }

    public bool FinishSession()
    {
        if (!IsSessionActive || IsCapturingCheckpoint || checkpoints.Count == 0)
        {
            return false;
        }

        List<float> errors = checkpoints
            .SelectMany(checkpoint => checkpoint.samples)
            .Select(sample => sample.positionErrorMeters)
            .Where(error => error >= 0f)
            .ToList();
        List<float> headingErrors = checkpoints
            .SelectMany(checkpoint => checkpoint.samples)
            .Select(sample => sample.headingErrorDegrees)
            .Where(error => error >= 0f)
            .ToList();

        LocalizationValidationSession session = new LocalizationValidationSession
        {
            sessionId = sessionId,
            mapId = mapId,
            platform = Application.platform.ToString(),
            deviceModel = SystemInfo.deviceModel,
            startedAtUtc = sessionStartedUtc,
            completedAtUtc = DateTime.UtcNow.ToString("O"),
            checkpoints = checkpoints.ToList(),
            routeSamples = routeSamples.ToList(),
            summary = new LocalizationValidationSummary
            {
                checkpointCount = checkpoints.Count,
                sampleCount = errors.Count,
                routeLengthMeters = CalculateRouteLength(checkpoints),
                meanErrorMeters = Mean(errors),
                medianErrorMeters = Percentile(errors, 0.5f),
                p90ErrorMeters = Percentile(errors, 0.9f),
                maximumErrorMeters = errors.Count > 0 ? errors.Max() : -1f,
                meanHeadingErrorDegrees = Mean(headingErrors),
                acceptedCheckpointCount = checkpoints.Count(checkpoint => checkpoint.sampleCount >= minimumSamplesPerCheckpoint)
            }
        };

        LastCompletedSession = session;
        string json = JsonUtility.ToJson(session, true);
        string localPath = SaveSession(json, session.sessionId, autoUpload);
        IsSessionActive = false;
        HasSelectedGroundTruth = false;
        SetStatus(
            $"Route saved: {session.summary.checkpointCount} checkpoints, " +
            $"median error {session.summary.medianErrorMeters:0.00} m, P90 {session.summary.p90ErrorMeters:0.00} m.");
        if (autoUpload)
        {
            IsUploading = true;
            LastUploadSucceeded = false;
            StartCoroutine(UploadSession(json, localPath));
        }
        SaveDraft();

        return true;
    }

    private void HandleDiagnosticFrame(LocalizationDiagnosticFrame frame)
    {
        if (frame == null)
        {
            return;
        }

        lastDiagnosticFrameRealtime = Time.realtimeSinceStartup;
        recentDiagnosticFrameTimes.Enqueue(lastDiagnosticFrameRealtime);
        while (recentDiagnosticFrameTimes.Count > 0 &&
               lastDiagnosticFrameRealtime - recentDiagnosticFrameTimes.Peek() > SensorFrameWindowSeconds)
        {
            recentDiagnosticFrameTimes.Dequeue();
        }
        HasRecentBlePayload =
            !string.IsNullOrWhiteSpace(frame.rawPayload) ||
            !string.IsNullOrWhiteSpace(frame.estimate.strongestBeaconId);
        HasGyroscopeHeading = frame.hasGyroscopeHeading;
        HasCameraHeading = frame.hasCameraHeading;
        HasCompassHeading = frame.hasCompassHeading;
        HasMapHeadingReference = frame.mapHeadingReferenceLocked;
        StateChanged?.Invoke();

        if (!IsSessionActive)
        {
            return;
        }

        float captureElapsed = Time.realtimeSinceStartup - captureStartedRealtime;
        bool isCheckpointSample = IsCapturingCheckpoint &&
            captureElapsed >= checkpointWarmupSeconds;
        float positionError = isCheckpointSample && frame.hasLocalizedPosition
            ? Vector2.Distance(frame.mapPosition, SelectedGroundTruth)
            : -1f;
        float expectedHeading = isCheckpointSample ? CalculateExpectedHeading() : -1f;
        float headingError = expectedHeading >= 0f
            ? Mathf.Abs(Mathf.DeltaAngle(frame.headingDegrees, expectedHeading))
            : -1f;
        LocalizationValidationSample sample = new LocalizationValidationSample
        {
            utcTimestamp = frame.utcTimestamp,
            elapsedSeconds = isCheckpointSample
                ? Mathf.Max(0f, captureElapsed - checkpointWarmupSeconds)
                : -1f,
            sessionElapsedSeconds = Mathf.Max(0f, Time.realtimeSinceStartup - sessionStartedRealtime),
            hasEstimatedPosition = frame.hasLocalizedPosition,
            estimatedMapX = frame.mapPosition.x,
            estimatedMapY = frame.mapPosition.y,
            positionErrorMeters = positionError,
            localizationConfidence = frame.localizationConfidence,
            localizationSource = frame.localizationSource,
            headingDegrees = frame.headingDegrees,
            headingAccuracyDegrees = frame.headingAccuracyDegrees,
            headingSource = frame.headingSource,
            expectedHeadingDegrees = expectedHeading,
            headingErrorDegrees = headingError,
            rawBeaconPayload = frame.rawPayload,
            hasGyroscopeHeading = frame.hasGyroscopeHeading,
            rawGyroscopeHeadingDegrees = frame.rawGyroscopeHeadingDegrees,
            hasCameraHeading = frame.hasCameraHeading,
            rawCameraHeadingDegrees = frame.rawCameraHeadingDegrees,
            hasCompassHeading = frame.hasCompassHeading,
            rawCompassHeadingDegrees = frame.rawCompassHeadingDegrees,
            referenceToCompassOffsetDegrees = frame.referenceToCompassOffsetDegrees,
            trackingWorldToMapYawOffsetDegrees = frame.trackingWorldToMapYawOffsetDegrees,
            visualMotionSpeedMetersPerSecond = frame.visualMotionSpeedMetersPerSecond,
            visualStationary = frame.visualStationary,
            cameraWorldX = frame.cameraWorldPosition.x,
            cameraWorldY = frame.cameraWorldPosition.y,
            cameraWorldZ = frame.cameraWorldPosition.z,
            cameraWorldYawDegrees = frame.cameraWorldEulerAngles.y
        };
        routeSamples.Add(sample);
        if (isCheckpointSample)
        {
            activeSamples.Add(sample);
        }
        StateChanged?.Invoke();
        if (Time.realtimeSinceStartup >= nextDraftSaveRealtime)
        {
            SaveDraft();
            nextDraftSaveRealtime = Time.realtimeSinceStartup + 3f;
        }
    }

    private void CompleteCheckpointCapture()
    {
        IsCapturingCheckpoint = false;
        List<float> errors = activeSamples
            .Where(sample => sample.hasEstimatedPosition && sample.positionErrorMeters >= 0f)
            .Select(sample => sample.positionErrorMeters)
            .ToList();
        List<float> headingErrors = activeSamples
            .Select(sample => sample.headingErrorDegrees)
            .Where(error => error >= 0f)
            .ToList();
        LocalizationValidationSample firstArrival = activeSamples.FirstOrDefault(
            sample => sample.hasEstimatedPosition && sample.positionErrorMeters <= arrivalRadiusMeters);
        LocalizationValidationCheckpoint checkpoint = new LocalizationValidationCheckpoint
        {
            checkpointId = $"P{checkpoints.Count + 1:00}",
            groundTruthMapX = SelectedGroundTruth.x,
            groundTruthMapY = SelectedGroundTruth.y,
            expectedHeadingDegrees = CalculateExpectedHeading(),
            groundTruthSelectedSessionSeconds = groundTruthSelectedSessionSeconds,
            captureStartedSessionSeconds = Mathf.Max(
                0f,
                captureStartedRealtime + checkpointWarmupSeconds - sessionStartedRealtime),
            captureCompletedSessionSeconds = Mathf.Max(0f, Time.realtimeSinceStartup - sessionStartedRealtime),
            captureStartedAtUtc = captureStartedUtc,
            captureCompletedAtUtc = DateTime.UtcNow.ToString("O"),
            sampleCount = activeSamples.Count,
            meanErrorMeters = Mean(errors),
            medianErrorMeters = Percentile(errors, 0.5f),
            p90ErrorMeters = Percentile(errors, 0.9f),
            maximumErrorMeters = errors.Count > 0 ? errors.Max() : -1f,
            meanHeadingErrorDegrees = Mean(headingErrors),
            firstArrivalSeconds = firstArrival != null ? firstArrival.elapsedSeconds : -1f,
            samples = activeSamples.ToList()
        };
        checkpoints.Add(checkpoint);
        activeSamples.Clear();
        HasSelectedGroundTruth = false;
        SetStatus(
            $"{checkpoint.checkpointId} saved: median error {checkpoint.medianErrorMeters:0.00} m, " +
            $"P90 {checkpoint.p90ErrorMeters:0.00} m. Move to the next point and select it on the map.");
        SaveDraft();
    }

    private float CalculateExpectedHeading()
    {
        if (checkpoints.Count == 0)
        {
            return -1f;
        }

        LocalizationValidationCheckpoint previous = checkpoints[checkpoints.Count - 1];
        Vector2 delta = SelectedGroundTruth - new Vector2(previous.groundTruthMapX, previous.groundTruthMapY);
        return delta.sqrMagnitude < 0.04f
            ? -1f
            : Mathf.Repeat(Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg, 360f);
    }

    private static float CalculateRouteLength(IReadOnlyList<LocalizationValidationCheckpoint> values)
    {
        float length = 0f;
        for (int index = 1; index < values.Count; index++)
        {
            Vector2 from = new Vector2(values[index - 1].groundTruthMapX, values[index - 1].groundTruthMapY);
            Vector2 to = new Vector2(values[index].groundTruthMapX, values[index].groundTruthMapY);
            length += Vector2.Distance(from, to);
        }
        return length;
    }

    private string SaveSession(string json, string id, bool pendingUpload)
    {
        string directory = Path.Combine(Application.persistentDataPath, "LocalizationValidation");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, id + (pendingUpload ? ".pending.json" : ".json"));
        File.WriteAllText(path, json, Encoding.UTF8);
        return path;
    }

    private IEnumerator RetryPendingUploads()
    {
        yield return null;
        if (!autoUpload)
        {
            yield break;
        }

        string directory = Path.Combine(Application.persistentDataPath, "LocalizationValidation");
        if (!Directory.Exists(directory))
        {
            yield break;
        }

        foreach (string path in Directory.GetFiles(directory, "*.pending.json"))
        {
            string json;
            try
            {
                json = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception)
            {
                continue;
            }
            IsUploading = true;
            LastUploadSucceeded = false;
            SetStatus("Saved validation report found. Uploading to Mac...");
            yield return UploadSession(json, path);
        }
    }

    private IEnumerator UploadSession(string json, string localPath)
    {
#if UNITY_EDITOR
        string url = editorUploadUrl;
#else
        string url = deviceUploadUrl;
#endif
        using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = Mathf.Max(5, uploadTimeoutSeconds);
            request.SetRequestHeader("Content-Type", "application/json");
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                IsUploading = false;
                LastUploadSucceeded = false;
                SetStatus(Status + " Upload pending; it will retry next time.");
                SaveDraft();
                yield break;
            }
        }

        MarkUploaded(localPath);
        IsUploading = false;
        LastUploadSucceeded = true;
        SetStatus("Upload completed. The validation report is available on the Mac.");
        SaveDraft();
    }

    private string GetDraftPath()
    {
        string directory = Path.Combine(Application.persistentDataPath, "LocalizationValidation");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, ActiveDraftFileName);
    }

    private void SaveDraft()
    {
        if (!Application.isPlaying || string.IsNullOrWhiteSpace(sessionId))
        {
            return;
        }

        try
        {
            LocalizationValidationDraft draft = new LocalizationValidationDraft
            {
                isSessionActive = IsSessionActive,
                isCapturingCheckpoint = IsCapturingCheckpoint,
                hasSelectedGroundTruth = HasSelectedGroundTruth,
                selectedGroundTruthX = SelectedGroundTruth.x,
                selectedGroundTruthY = SelectedGroundTruth.y,
                status = Status,
                isUploading = IsUploading,
                lastUploadSucceeded = LastUploadSucceeded,
                sessionId = sessionId,
                sessionStartedUtc = sessionStartedUtc,
                sessionElapsedSeconds = Mathf.Max(0f, Time.realtimeSinceStartup - sessionStartedRealtime),
                captureStartedUtc = captureStartedUtc,
                captureElapsedSeconds = IsCapturingCheckpoint
                    ? Mathf.Max(0f, Time.realtimeSinceStartup - captureStartedRealtime)
                    : 0f,
                groundTruthSelectedSessionSeconds = groundTruthSelectedSessionSeconds,
                checkpoints = checkpoints.ToList(),
                activeSamples = activeSamples.ToList(),
                routeSamples = routeSamples.ToList(),
                lastCompletedSession = LastCompletedSession
            };
            File.WriteAllText(GetDraftPath(), JsonUtility.ToJson(draft), Encoding.UTF8);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Localization validation draft could not be saved: " + exception.Message);
        }
    }

    private void RestoreDraftIfAvailable()
    {
        if (stateRestored || !Application.isPlaying)
        {
            return;
        }
        stateRestored = true;

        string path = GetDraftPath();
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            LocalizationValidationDraft draft = JsonUtility.FromJson<LocalizationValidationDraft>(
                File.ReadAllText(path, Encoding.UTF8));
            if (draft == null || string.IsNullOrWhiteSpace(draft.sessionId))
            {
                return;
            }

            IsSessionActive = draft.isSessionActive;
            IsCapturingCheckpoint = draft.isSessionActive && draft.isCapturingCheckpoint;
            HasSelectedGroundTruth = draft.hasSelectedGroundTruth;
            SelectedGroundTruth = new Vector2(draft.selectedGroundTruthX, draft.selectedGroundTruthY);
            Status = string.IsNullOrWhiteSpace(draft.status)
                ? "Validation route restored."
                : draft.status;
            IsUploading = false;
            LastUploadSucceeded = draft.lastUploadSucceeded;
            sessionId = draft.sessionId;
            sessionStartedUtc = draft.sessionStartedUtc;
            sessionStartedRealtime = Time.realtimeSinceStartup - Mathf.Max(0f, draft.sessionElapsedSeconds);
            captureStartedUtc = draft.captureStartedUtc;
            captureStartedRealtime = Time.realtimeSinceStartup - Mathf.Max(0f, draft.captureElapsedSeconds);
            groundTruthSelectedSessionSeconds = draft.groundTruthSelectedSessionSeconds;
            checkpoints.Clear();
            checkpoints.AddRange(draft.checkpoints ?? new List<LocalizationValidationCheckpoint>());
            activeSamples.Clear();
            activeSamples.AddRange(draft.activeSamples ?? new List<LocalizationValidationSample>());
            routeSamples.Clear();
            routeSamples.AddRange(draft.routeSamples ?? new List<LocalizationValidationSample>());
            LastCompletedSession = draft.lastCompletedSession;
            if (draft.isUploading && !LastUploadSucceeded)
            {
                Status = "Saved validation report found. Uploading to Mac...";
            }
            StateChanged?.Invoke();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Localization validation draft could not be restored: " + exception.Message);
        }
    }

    private void DeleteDraft()
    {
        try
        {
            string path = GetDraftPath();
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Localization validation draft could not be removed: " + exception.Message);
        }
    }

    private static void MarkUploaded(string pendingPath)
    {
        if (string.IsNullOrWhiteSpace(pendingPath) ||
            !File.Exists(pendingPath) ||
            !pendingPath.EndsWith(".pending.json", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string uploadedPath = pendingPath.Substring(0, pendingPath.Length - ".pending.json".Length) + ".uploaded.json";
        if (File.Exists(uploadedPath))
        {
            File.Delete(uploadedPath);
        }
        File.Move(pendingPath, uploadedPath);
    }

    private void SetStatus(string value)
    {
        Status = value;
        StateChanged?.Invoke();
    }

    private static float Mean(IReadOnlyList<float> values)
    {
        return values == null || values.Count == 0 ? -1f : values.Average();
    }

    private static float Percentile(IReadOnlyList<float> values, float percentile)
    {
        if (values == null || values.Count == 0)
        {
            return -1f;
        }

        List<float> sorted = values.OrderBy(value => value).ToList();
        float index = Mathf.Clamp01(percentile) * (sorted.Count - 1);
        int lower = Mathf.FloorToInt(index);
        int upper = Mathf.CeilToInt(index);
        return Mathf.Lerp(sorted[lower], sorted[upper], index - lower);
    }

    public string GetSensorPreflightStatus(bool chinese)
    {
        bool ready = EvaluateSensorPreflight(
            HasRecentDiagnosticFrame,
            HasRecentBlePayload,
            HasGyroscopeHeading,
            HasCameraHeading,
            RecentSensorFrameRateHz,
            out string reason);
        string compass = HasCompassHeading ? "OK" : (chinese ? "可选缺失" : "optional missing");
        string reference = HasMapHeadingReference ? "OK" : (chinese ? "待锁定" : "not locked");
        string details = chinese
            ? $"BLE {(HasRecentBlePayload ? "OK" : "缺失")} · 陀螺仪 {(HasGyroscopeHeading ? "OK" : "缺失")} · " +
              $"AR相机 {(HasCameraHeading ? "OK" : "缺失")} · 指南针 {compass} · 朝向参考 {reference} · " +
              $"{RecentSensorFrameRateHz:0.0} Hz"
            : $"BLE {(HasRecentBlePayload ? "OK" : "missing")} · gyro {(HasGyroscopeHeading ? "OK" : "missing")} · " +
              $"AR camera {(HasCameraHeading ? "OK" : "missing")} · compass {compass} · heading reference {reference} · " +
              $"{RecentSensorFrameRateHz:0.0} Hz";
        if (ready)
        {
            return (chinese ? "传感器预检通过：" : "Sensor preflight ready: ") + details;
        }

        return (chinese ? "传感器预检未通过：" : "Sensor preflight not ready: ") +
            LocalizePreflightReason(reason, chinese) + "\n" + details;
    }

    public static bool EvaluateSensorPreflight(
        bool hasRecentFrame,
        bool hasBlePayload,
        bool hasGyroscope,
        bool hasCamera,
        float frameRateHz,
        out string reason)
    {
        if (!hasRecentFrame)
        {
            reason = "no recent BLE diagnostic frame";
            return false;
        }
        if (!hasBlePayload)
        {
            reason = "BLE payload is missing";
            return false;
        }
        if (!hasGyroscope)
        {
            reason = "gyroscope heading is unavailable";
            return false;
        }
        if (!hasCamera)
        {
            reason = "AR camera heading is unavailable";
            return false;
        }
        if (frameRateHz < MinimumSensorFrameRateHz)
        {
            reason = "sensor frame rate is below 0.5 Hz";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private static string LocalizePreflightReason(string reason, bool chinese)
    {
        if (!chinese)
        {
            return reason;
        }

        switch (reason)
        {
            case "no recent BLE diagnostic frame":
                return "最近 3 秒没有收到 BLE 数据";
            case "BLE payload is missing":
                return "BLE 原始广播数据缺失";
            case "gyroscope heading is unavailable":
                return "陀螺仪朝向不可用";
            case "AR camera heading is unavailable":
                return "AR 相机姿态不可用";
            case "sensor frame rate is below 0.5 Hz":
                return "BLE/传感器采样频率低于 0.5 Hz";
            default:
                return reason;
        }
    }
}

[Serializable]
public class LocalizationValidationSession
{
    public string sessionId;
    public string mapId;
    public string platform;
    public string deviceModel;
    public string startedAtUtc;
    public string completedAtUtc;
    public List<LocalizationValidationCheckpoint> checkpoints = new List<LocalizationValidationCheckpoint>();
    public List<LocalizationValidationSample> routeSamples = new List<LocalizationValidationSample>();
    public LocalizationValidationSummary summary = new LocalizationValidationSummary();
}

[Serializable]
public class LocalizationValidationCheckpoint
{
    public string checkpointId;
    public float groundTruthMapX;
    public float groundTruthMapY;
    public float expectedHeadingDegrees = -1f;
    public float groundTruthSelectedSessionSeconds;
    public float captureStartedSessionSeconds;
    public float captureCompletedSessionSeconds;
    public string captureStartedAtUtc;
    public string captureCompletedAtUtc;
    public int sampleCount;
    public float meanErrorMeters = -1f;
    public float medianErrorMeters = -1f;
    public float p90ErrorMeters = -1f;
    public float maximumErrorMeters = -1f;
    public float meanHeadingErrorDegrees = -1f;
    public float firstArrivalSeconds = -1f;
    public List<LocalizationValidationSample> samples = new List<LocalizationValidationSample>();
}

[Serializable]
public class LocalizationValidationSample
{
    public string utcTimestamp;
    public float elapsedSeconds;
    public float sessionElapsedSeconds;
    public bool hasEstimatedPosition;
    public float estimatedMapX;
    public float estimatedMapY;
    public float positionErrorMeters = -1f;
    public float localizationConfidence;
    public string localizationSource;
    public float headingDegrees;
    public float headingAccuracyDegrees;
    public string headingSource;
    public float expectedHeadingDegrees = -1f;
    public float headingErrorDegrees = -1f;
    public string rawBeaconPayload;
    public bool hasGyroscopeHeading;
    public float rawGyroscopeHeadingDegrees;
    public bool hasCameraHeading;
    public float rawCameraHeadingDegrees;
    public bool hasCompassHeading;
    public float rawCompassHeadingDegrees;
    public float referenceToCompassOffsetDegrees;
    public float trackingWorldToMapYawOffsetDegrees;
    public float visualMotionSpeedMetersPerSecond;
    public bool visualStationary;
    public float cameraWorldX;
    public float cameraWorldY;
    public float cameraWorldZ;
    public float cameraWorldYawDegrees;
}

[Serializable]
public class LocalizationValidationSummary
{
    public int checkpointCount;
    public int acceptedCheckpointCount;
    public int sampleCount;
    public float routeLengthMeters;
    public float meanErrorMeters = -1f;
    public float medianErrorMeters = -1f;
    public float p90ErrorMeters = -1f;
    public float maximumErrorMeters = -1f;
    public float meanHeadingErrorDegrees = -1f;
}

[Serializable]
public class LocalizationValidationDraft
{
    public bool isSessionActive;
    public bool isCapturingCheckpoint;
    public bool hasSelectedGroundTruth;
    public float selectedGroundTruthX;
    public float selectedGroundTruthY;
    public string status;
    public bool isUploading;
    public bool lastUploadSucceeded;
    public string sessionId;
    public string sessionStartedUtc;
    public float sessionElapsedSeconds;
    public string captureStartedUtc;
    public float captureElapsedSeconds;
    public float groundTruthSelectedSessionSeconds;
    public List<LocalizationValidationCheckpoint> checkpoints = new List<LocalizationValidationCheckpoint>();
    public List<LocalizationValidationSample> activeSamples = new List<LocalizationValidationSample>();
    public List<LocalizationValidationSample> routeSamples = new List<LocalizationValidationSample>();
    public LocalizationValidationSession lastCompletedSession;
}
