using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class BeaconCalibrationRecorder : MonoBehaviour
{
    public string mapId = "lab_001_main_lab";
    [Min(5f)] public float collectionDurationSeconds = 30f;
    [Min(1)] public int minimumFrames = 20;
    [Min(1)] public int minimumSamplesPerBeacon = 12;
    [Min(2)] public int minimumCoveredBeacons = 4;
    [Min(1f)] public float maximumStableStandardDeviationDb = 10f;
    public bool autoUpload = true;
    public string editorUploadUrl = "http://127.0.0.1:8002/api/v1/localization/calibration-sessions";
    public string deviceUploadUrl = "http://fansihandeMacBook-Air.local:8002/api/v1/localization/calibration-sessions";
    [Min(5)] public int uploadTimeoutSeconds = 20;

    public bool IsCollecting { get; private set; }
    public bool HasGroundTruthPosition { get; private set; }
    public Vector2 GroundTruthPosition { get; private set; }
    public float Progress01 => IsCollecting
        ? Mathf.Clamp01((Time.realtimeSinceStartup - collectionStartedRealtime) / Mathf.Max(1f, collectionDurationSeconds))
        : 0f;
    public int FrameCount => frameCount;
    public BeaconCalibrationSession LastCompletedSession { get; private set; }
    public string LastSavedPath { get; private set; }
    public string Status { get; private set; } = "Select a measured map position.";

    public event Action StateChanged;
    public event Action<BeaconCalibrationSession> SessionCompleted;

    private LabMapData mapData;
    private UserPoseProvider userPoseProvider;
    private IosBeaconScannerController iosScanner;
    private MacBeaconScannerController macScanner;
    private float collectionStartedRealtime;
    private string collectionStartedUtc;
    private int frameCount;
    private readonly Dictionary<string, BeaconSampleAccumulator> samples =
        new Dictionary<string, BeaconSampleAccumulator>(StringComparer.OrdinalIgnoreCase);
    private bool retryStarted;

    public void Initialize(
        LabMapData data,
        UserPoseProvider poseProvider,
        IosBeaconScannerController iosController,
        MacBeaconScannerController macController)
    {
        Unsubscribe();
        mapData = data;
        userPoseProvider = poseProvider;
        iosScanner = iosController;
        macScanner = macController;

        if (userPoseProvider != null)
        {
            userPoseProvider.PoseChanged += CaptureManualGroundTruth;
            CaptureManualGroundTruth();
        }

        if (iosScanner != null)
        {
            iosScanner.PayloadReceived += ReceiveBeaconPayload;
        }

        if (macScanner != null)
        {
            macScanner.PayloadReceived += ReceiveBeaconPayload;
        }

        if (!retryStarted && Application.isPlaying)
        {
            retryStarted = true;
            StartCoroutine(RetryPendingUploads());
        }
    }

    private void Update()
    {
        if (IsCollecting && Time.realtimeSinceStartup - collectionStartedRealtime >= collectionDurationSeconds)
        {
            CompleteCollection();
        }
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    public void SetGroundTruthPosition(Vector2 mapPosition)
    {
        GroundTruthPosition = mapData != null
            ? new Vector2(Mathf.Clamp(mapPosition.x, 0f, mapData.mapSize.x), Mathf.Clamp(mapPosition.y, 0f, mapData.mapSize.y))
            : mapPosition;
        HasGroundTruthPosition = true;
        SetStatus($"Ground truth: ({GroundTruthPosition.x:0.00}, {GroundTruthPosition.y:0.00}). Ready to collect.");
    }

    public bool BeginCollection()
    {
        if (IsCollecting)
        {
            return false;
        }

        CaptureManualGroundTruth();
        if (!HasGroundTruthPosition)
        {
            SetStatus("Select the measured position on the map before collecting.");
            return false;
        }

        if (mapData == null || mapData.beaconAnchors == null || mapData.beaconAnchors.Count == 0)
        {
            SetStatus("No beacon anchors are configured for this map.");
            return false;
        }

        samples.Clear();
        frameCount = 0;
        collectionStartedRealtime = Time.realtimeSinceStartup;
        collectionStartedUtc = DateTime.UtcNow.ToString("o");
        IsCollecting = true;
        SetStatus($"Collecting at ({GroundTruthPosition.x:0.00}, {GroundTruthPosition.y:0.00})...");
        return true;
    }

    public void CancelCollection()
    {
        if (!IsCollecting)
        {
            return;
        }

        IsCollecting = false;
        samples.Clear();
        frameCount = 0;
        SetStatus("Collection cancelled. The selected map position is retained.");
    }

    public void ReceiveBeaconPayload(string json)
    {
        if (!IsCollecting || string.IsNullOrWhiteSpace(json))
        {
            return;
        }

        BeaconLocalizationPayload payload;
        try
        {
            payload = JsonUtility.FromJson<BeaconLocalizationPayload>(json);
        }
        catch (Exception)
        {
            return;
        }

        if (payload == null || payload.readings == null)
        {
            return;
        }

        Dictionary<string, BeaconReadingPayload> frameReadings =
            new Dictionary<string, BeaconReadingPayload>(StringComparer.OrdinalIgnoreCase);
        foreach (BeaconReadingPayload reading in payload.readings)
        {
            if (reading == null || reading.rssi >= 0f)
            {
                continue;
            }

            string beaconId = BeaconFingerprintPositioning.BuildBeaconId(
                reading.beaconId, reading.uuid, reading.proximityUuid, reading.major, reading.minor);
            if (string.IsNullOrWhiteSpace(beaconId))
            {
                continue;
            }

            frameReadings[beaconId] = reading;
        }

        frameCount++;
        foreach (BeaconAnchorDefinition anchor in mapData.beaconAnchors.Where(anchor => anchor != null))
        {
            string beaconId = (anchor.beaconId ?? string.Empty).Trim().ToLowerInvariant();
            if (!samples.TryGetValue(beaconId, out BeaconSampleAccumulator accumulator))
            {
                ParseBeaconId(beaconId, out string uuid, out int major, out int minor);
                accumulator = new BeaconSampleAccumulator
                {
                    beaconId = beaconId,
                    uuid = uuid,
                    major = major,
                    minor = minor
                };
                samples.Add(beaconId, accumulator);
            }

            if (frameReadings.TryGetValue(beaconId, out BeaconReadingPayload reading))
            {
                accumulator.uuid = FirstNonEmpty(reading.uuid, reading.proximityUuid, accumulator.uuid);
                accumulator.major = reading.major;
                accumulator.minor = reading.minor;
                accumulator.rssiValues.Add(reading.rssi);
            }
            else
            {
                accumulator.rssiValues.Add(-100f);
            }
        }

        StateChanged?.Invoke();
    }

    public static BeaconCalibrationSignal SummarizeSignal(
        string beaconId,
        string uuid,
        int major,
        int minor,
        IReadOnlyList<float> values)
    {
        List<float> raw = values == null ? new List<float>() : values.ToList();
        List<float> valid = values == null
            ? new List<float>()
            : values.Where(value => value < 0f && value > -100f).ToList();
        if (valid.Count == 0)
        {
            return new BeaconCalibrationSignal
            {
                beaconId = beaconId,
                uuid = uuid,
                major = major,
                minor = minor,
                meanRssi = -100f,
                medianRssi = -100f,
                standardDeviation = 10f,
                sampleCount = 0,
                rawRssi = raw
            };
        }

        float mean = valid.Average();
        List<float> sorted = valid.OrderBy(value => value).ToList();
        int middle = sorted.Count / 2;
        float median = sorted.Count % 2 == 0
            ? (sorted[middle - 1] + sorted[middle]) * 0.5f
            : sorted[middle];
        float variance = valid.Sum(value => (value - mean) * (value - mean)) / valid.Count;
        return new BeaconCalibrationSignal
        {
            beaconId = beaconId,
            uuid = uuid,
            major = major,
            minor = minor,
            meanRssi = mean,
            medianRssi = median,
            standardDeviation = Mathf.Sqrt(variance),
            sampleCount = valid.Count,
            rawRssi = raw
        };
    }

    private void CaptureManualGroundTruth()
    {
        if (userPoseProvider == null || !userPoseProvider.HasLocalizedPosition ||
            !string.Equals(userPoseProvider.lastLocalizationSource, "Manual Map Selection", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Vector2 selected = userPoseProvider.CurrentMapPosition;
        if (!HasGroundTruthPosition || Vector2.Distance(selected, GroundTruthPosition) > 0.01f)
        {
            SetGroundTruthPosition(selected);
        }
    }

    private void CompleteCollection()
    {
        IsCollecting = false;
        float duration = Mathf.Max(0f, Time.realtimeSinceStartup - collectionStartedRealtime);
        List<BeaconCalibrationSignal> signals = BuildSignals();
        int coveredBeacons = signals.Count(signal => signal.sampleCount >= minimumSamplesPerBeacon);
        int stableBeacons = signals.Count(signal => signal.sampleCount >= minimumSamplesPerBeacon &&
            signal.standardDeviation <= maximumStableStandardDeviationDb);
        List<string> issues = new List<string>();
        if (duration < collectionDurationSeconds * 0.85f) issues.Add("duration too short");
        if (frameCount < minimumFrames) issues.Add($"only {frameCount} frames");
        if (coveredBeacons < minimumCoveredBeacons) issues.Add($"only {coveredBeacons} beacons covered");
        if (stableBeacons < minimumCoveredBeacons) issues.Add($"only {stableBeacons} stable beacons");

        float heading = userPoseProvider != null ? userPoseProvider.HeadingDegrees : 0f;
        string sessionId = BuildSessionId(GroundTruthPosition, heading);
        BeaconCalibrationSession session = new BeaconCalibrationSession
        {
            sessionId = sessionId,
            mapId = mapId,
            referencePointId = sessionId,
            displayName = $"Field sample ({GroundTruthPosition.x:0.00}, {GroundTruthPosition.y:0.00}) heading {heading:0}",
            mapX = GroundTruthPosition.x,
            mapY = GroundTruthPosition.y,
            headingDegrees = heading,
            platform = Application.platform.ToString(),
            deviceModel = SystemInfo.deviceModel,
            startedAtUtc = collectionStartedUtc,
            completedAtUtc = DateTime.UtcNow.ToString("o"),
            durationSeconds = duration,
            frameCount = frameCount,
            signals = signals,
            quality = new BeaconCalibrationQuality
            {
                accepted = issues.Count == 0,
                expectedBeaconCount = mapData.beaconAnchors.Count,
                coveredBeaconCount = coveredBeacons,
                stableBeaconCount = stableBeacons,
                issueSummary = issues.Count == 0 ? string.Empty : string.Join("; ", issues)
            }
        };

        LastCompletedSession = session;
        string json = JsonUtility.ToJson(session, true);
        LastSavedPath = SaveSession(json, session.sessionId, autoUpload);
        SetStatus(session.quality.accepted
            ? $"Collection passed: {frameCount} frames, {coveredBeacons}/{signals.Count} beacons. Saved locally."
            : $"Collection retained but not imported: {session.quality.issueSummary}.");
        SessionCompleted?.Invoke(session);

        if (autoUpload)
        {
            StartCoroutine(UploadSession(json, LastSavedPath));
        }
    }

    private List<BeaconCalibrationSignal> BuildSignals()
    {
        List<BeaconCalibrationSignal> result = new List<BeaconCalibrationSignal>();
        foreach (BeaconAnchorDefinition anchor in mapData.beaconAnchors.Where(anchor => anchor != null))
        {
            string beaconId = (anchor.beaconId ?? string.Empty).Trim().ToLowerInvariant();
            samples.TryGetValue(beaconId, out BeaconSampleAccumulator accumulator);
            ParseBeaconId(beaconId, out string uuid, out int major, out int minor);
            result.Add(SummarizeSignal(
                beaconId,
                accumulator != null ? accumulator.uuid : uuid,
                accumulator != null ? accumulator.major : major,
                accumulator != null ? accumulator.minor : minor,
                accumulator != null ? accumulator.rssiValues : null));
        }

        return result;
    }

    private string SaveSession(string json, string sessionId, bool pendingUpload)
    {
        string directory = Path.Combine(Application.persistentDataPath, "BeaconCalibration");
        Directory.CreateDirectory(directory);
        string suffix = pendingUpload ? ".pending.json" : ".json";
        string path = Path.Combine(directory, sessionId + suffix);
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

        string directory = Path.Combine(Application.persistentDataPath, "BeaconCalibration");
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

            yield return UploadSession(json, path);
        }
    }

    private IEnumerator UploadSession(string json, string localPath)
    {
        string url = CurrentUploadUrl;
        if (string.IsNullOrWhiteSpace(url))
        {
            SetStatus(Status + " Upload URL is not configured.");
            yield break;
        }

        using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = Mathf.Max(5, uploadTimeoutSeconds);
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Accept", "application/json");
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                SetStatus(Status + " Upload pending: " + request.error + ".");
                yield break;
            }

            MarkUploaded(localPath);
            SetStatus(Status + " Uploaded to Mac and processed.");
        }
    }

    private string CurrentUploadUrl
    {
        get
        {
#if UNITY_EDITOR
            return editorUploadUrl;
#else
            return deviceUploadUrl;
#endif
        }
    }

    private static void MarkUploaded(string pendingPath)
    {
        if (string.IsNullOrWhiteSpace(pendingPath) || !File.Exists(pendingPath) ||
            !pendingPath.EndsWith(".pending.json", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string uploadedPath = pendingPath.Substring(0, pendingPath.Length - ".pending.json".Length) + ".uploaded.json";
        if (File.Exists(uploadedPath)) File.Delete(uploadedPath);
        File.Move(pendingPath, uploadedPath);
    }

    private void Unsubscribe()
    {
        if (userPoseProvider != null) userPoseProvider.PoseChanged -= CaptureManualGroundTruth;
        if (iosScanner != null) iosScanner.PayloadReceived -= ReceiveBeaconPayload;
        if (macScanner != null) macScanner.PayloadReceived -= ReceiveBeaconPayload;
    }

    private void SetStatus(string value)
    {
        Status = value;
        StateChanged?.Invoke();
    }

    private static string BuildSessionId(Vector2 position, float heading)
    {
        return $"fp_x{Mathf.RoundToInt(position.x * 100f):0000}_y{Mathf.RoundToInt(position.y * 100f):0000}_h{Mathf.RoundToInt(heading):000}_{DateTime.UtcNow:yyyyMMdd_HHmmss}";
    }

    private static void ParseBeaconId(string beaconId, out string uuid, out int major, out int minor)
    {
        uuid = string.Empty;
        major = 0;
        minor = 0;
        string[] parts = (beaconId ?? string.Empty).Split('-');
        if (parts.Length < 3 || !int.TryParse(parts[parts.Length - 2], out major) ||
            !int.TryParse(parts[parts.Length - 1], out minor))
        {
            return;
        }

        uuid = string.Join("-", parts.Take(parts.Length - 2));
    }

    private static string FirstNonEmpty(params string[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;
    }

    private sealed class BeaconSampleAccumulator
    {
        public string beaconId;
        public string uuid;
        public int major;
        public int minor;
        public readonly List<float> rssiValues = new List<float>();
    }
}

[Serializable]
public class BeaconCalibrationSession
{
    public string sessionId;
    public string mapId;
    public string referencePointId;
    public string displayName;
    public float mapX;
    public float mapY;
    public float headingDegrees;
    public string platform;
    public string deviceModel;
    public string startedAtUtc;
    public string completedAtUtc;
    public float durationSeconds;
    public int frameCount;
    public List<BeaconCalibrationSignal> signals = new List<BeaconCalibrationSignal>();
    public BeaconCalibrationQuality quality = new BeaconCalibrationQuality();
}

[Serializable]
public class BeaconCalibrationSignal
{
    public string beaconId;
    public string uuid;
    public int major;
    public int minor;
    public float meanRssi;
    public float medianRssi;
    public float standardDeviation;
    public int sampleCount;
    public List<float> rawRssi = new List<float>();
}

[Serializable]
public class BeaconCalibrationQuality
{
    public bool accepted;
    public int expectedBeaconCount;
    public int coveredBeaconCount;
    public int stableBeaconCount;
    public string issueSummary;
}
