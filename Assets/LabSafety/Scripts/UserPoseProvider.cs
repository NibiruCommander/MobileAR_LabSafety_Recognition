using System;
using System.Linq;
using UnityEngine;

public class UserPoseProvider : MonoBehaviour
{
    public string currentNodeId = "entrance";
    public float mapNorthYawOffset;
    public bool useDebugHeading;
    [Range(0f, 360f)] public float debugHeading;

    [Header("Mobile heading input")]
    public bool useMobileGyroscope = true;
    public bool useMobileCompass = true;
    [Min(0f)] public float headingSmoothingSpeed = 14f;
    [Min(0f)] public float compassCorrectionSpeed = 0.35f;
    [Min(0f)] public float compassCorrectionDeadbandDegrees = 4f;
    [Min(0.1f)] public float maxCompassCorrectionDegreesPerSecond = 1.5f;
    [Min(1f)] public float maxAcceptedCompassAccuracy = 25f;
    public bool holdVisualHeadingAfterMapCalibration = true;
    public bool autoLockVisualHeadingFromCompass = true;
    [Range(3, 20)] public int autoLockRequiredSamples = 6;
    [Min(1f)] public float autoLockMaximumAccuracyDegrees = 18f;
    [Min(1f)] public float autoLockMaximumSpreadDegrees = 6f;

    [Header("Runtime heading state")]
    public float rawDeviceYawDegrees;
    public float calibratedHeadingDegrees;
    public float headingOffsetDegrees;
    public bool isHeadingCalibrated;
    public string headingSource = "Camera";
    public float headingAccuracyDegrees = -1f;
    public bool HasGyroscopeHeadingSample { get; private set; }
    public float RawGyroscopeHeadingDegrees { get; private set; }
    public bool HasCameraHeadingSample { get; private set; }
    public float RawCameraHeadingDegrees { get; private set; }
    public bool HasCompassHeadingSample { get; private set; }
    public float RawCompassHeadingDegrees { get; private set; }
    public float ReferenceToCompassOffsetDegrees => hasReferenceToCompassOffset
        ? referenceToCompassOffset
        : 0f;
    public float TrackingWorldToMapYawOffsetDegrees => trackingWorldToMapYawOffsetDegrees;
    public string lastLocalizationSource = "Manual";
    [Range(0f, 1f)] public float localizationConfidence = 1f;
    public bool HasLocalizedPosition { get; private set; }

    [Header("Relative position tracking")]
    public bool isRelativePositionTracking;
    [Min(0.01f)] public float mapUnitsPerMeter = 1f;
    [Min(0.1f)] public float nodeArrivalRadius = 0.7f;
    [Min(0.02f)] public float visualStationarySpeedThreshold = 0.12f;
    [Min(0.2f)] public float visualStationaryHoldSeconds = 0.65f;

    public float VisualMotionSpeedMetersPerSecond { get; private set; }
    public bool IsVisualPositionStationary =>
        isRelativePositionTracking && visualStationaryDuration >= visualStationaryHoldSeconds;

    public event Action PoseChanged;
    public event Action LocationChanged;
    public event Action HeadingCalibrationChanged;

    public LabMapData MapData { get; private set; }
    public float HeadingDegrees => GetCurrentHeadingDegrees();
    public LabNode CurrentNode => MapData != null ? MapData.GetNode(currentNodeId) : null;
    public Vector2 CurrentMapPosition { get; private set; }

    private Camera trackingCamera;
    private float lastNotifiedHeading = float.NaN;
    private Vector3 trackingOriginWorldPosition;
    private Vector2 trackingOriginMapPosition;
    private float trackingWorldToMapYawOffsetDegrees;
    private Vector2 lastNotifiedMapPosition;
    private bool hasRawHeadingSample;
    private bool hasReferenceToCompassOffset;
    private float referenceToCompassOffset;
    private double lastProcessedCompassSampleTime = -1d;
    private string lastCompassInputSource = string.Empty;
    private bool hasExternalHeading;
    private float externalHeadingDegrees;
    private float externalHeadingAccuracy = -1f;
    private float externalHeadingRealtime = -1f;
    private bool mapHeadingReferenceLocked;
    private int headingLockStableSamples;
    private float headingLockCandidateOffset;
    private float headingLockAccuracyDegrees = -1f;
    private Vector3 lastVisualMotionWorldPosition;
    private float lastVisualMotionRealtime = -1f;
    private float visualStationaryDuration;

    public bool IsMapHeadingReferenceLocked => mapHeadingReferenceLocked;

    public void Initialize(LabMapData mapData)
    {
        MapData = mapData;
        EnableMobileHeadingSensors();
        mapNorthYawOffset = mapData != null ? mapData.mapNorthYawOffsetDegrees : mapNorthYawOffset;
        headingOffsetDegrees = mapNorthYawOffset;
        if (CurrentNode == null && mapData != null && mapData.nodes.Count > 0)
        {
            LabNode preferredNode = mapData.nodes.FirstOrDefault(node => node.nodeType == LabNodeType.MockLocation && node.id == "mock_center_area")
                ?? mapData.nodes.FirstOrDefault(node => node.nodeType == LabNodeType.MockLocation)
                ?? mapData.nodes.FirstOrDefault(node => node.nodeType == LabNodeType.WorkArea)
                ?? mapData.nodes[0];
            currentNodeId = preferredNode.id;
        }

        if (!isRelativePositionTracking && CurrentNode != null)
        {
            CurrentMapPosition = CurrentNode.mapPosition;
            lastNotifiedMapPosition = CurrentMapPosition;
        }

        HasLocalizedPosition = false;
        lastLocalizationSource = "Waiting";
        localizationConfidence = 0f;
        RefreshHeading(true);
    }

    private void Update()
    {
        RefreshHeading(false);
        RefreshVisualMotionState();
        RefreshRelativePosition();
    }

    public void SetCurrentNode(string nodeId)
    {
        LabNode node = MapData != null ? MapData.GetNode(nodeId) : null;
        if (node == null)
        {
            return;
        }

        bool nodeChanged = currentNodeId != nodeId;
        currentNodeId = nodeId;
        CurrentMapPosition = node.mapPosition;
        HasLocalizedPosition = true;
        RebaseRelativeTracking();
        if (nodeChanged)
        {
            LocationChanged?.Invoke();
        }
        PoseChanged?.Invoke();
    }

    public void ApplyBeaconEstimate(string nodeId, float confidence, string source = "Beacon")
    {
        localizationConfidence = Mathf.Clamp01(confidence);
        lastLocalizationSource = string.IsNullOrWhiteSpace(source) ? "Beacon" : source;
        SetCurrentNode(nodeId);
    }

    public void ApplyManualNodeSelection(string nodeId)
    {
        localizationConfidence = 1f;
        lastLocalizationSource = "Manual";
        SetCurrentNode(nodeId);
    }

    public void ApplyBeaconEstimate(Vector2 mapPosition, float confidence, string source = "Beacon")
    {
        bool hadLocalizedPosition = HasLocalizedPosition;
        Vector2 previousPosition = CurrentMapPosition;
        localizationConfidence = Mathf.Clamp01(confidence);
        lastLocalizationSource = string.IsNullOrWhiteSpace(source) ? "Beacon" : source;
        CurrentMapPosition = MapData != null
            ? new Vector2(Mathf.Clamp(mapPosition.x, 0f, MapData.mapSize.x), Mathf.Clamp(mapPosition.y, 0f, MapData.mapSize.y))
            : mapPosition;
        HasLocalizedPosition = true;
        UpdateNearestNodeReference();
        ApplyAbsoluteTrackingCorrection(previousPosition, hadLocalizedPosition);
        LocationChanged?.Invoke();
        PoseChanged?.Invoke();
    }

    public void ApplyVisualAnchorEstimate(
        Vector2 mapPosition,
        float mapHeadingDegrees,
        float confidence,
        string source = "Visual Anchor")
    {
        ApplyBeaconEstimate(mapPosition, confidence, source);

        mapHeadingDegrees = Mathf.Repeat(mapHeadingDegrees, 360f);
        headingOffsetDegrees = Mathf.DeltaAngle(rawDeviceYawDegrees, mapHeadingDegrees);
        calibratedHeadingDegrees = mapHeadingDegrees;
        isHeadingCalibrated = true;
        mapHeadingReferenceLocked = true;
        headingLockAccuracyDegrees = Mathf.Lerp(18f, 3f, Mathf.Clamp01(confidence));
        lastNotifiedHeading = calibratedHeadingDegrees;

        EnsureTrackingCamera();
        if (isRelativePositionTracking && trackingCamera != null)
        {
            Vector3 cameraForward = Vector3.ProjectOnPlane(
                trackingCamera.transform.forward,
                Vector3.up);
            if (cameraForward.sqrMagnitude > 0.001f)
            {
                float cameraWorldHeading = Mathf.Repeat(
                    Mathf.Atan2(cameraForward.x, cameraForward.z) * Mathf.Rad2Deg,
                    360f);
                trackingOriginWorldPosition = trackingCamera.transform.position;
                trackingOriginMapPosition = CurrentMapPosition;
                trackingWorldToMapYawOffsetDegrees = Mathf.DeltaAngle(
                    cameraWorldHeading,
                    mapHeadingDegrees);
                ResetVisualMotionState();
            }
        }

        HeadingCalibrationChanged?.Invoke();
        PoseChanged?.Invoke();
    }

    public void MarkLocalizationConfidence(string source, float confidence)
    {
        if (!string.IsNullOrWhiteSpace(source))
        {
            lastLocalizationSource = source;
        }

        localizationConfidence = Mathf.Clamp01(confidence);
        PoseChanged?.Invoke();
    }

    public void OnLocationAnchorDetected(string nodeId)
    {
        SetCurrentNode(nodeId);
    }

    public void BeginRelativePositionTracking()
    {
        EnsureTrackingCamera();
        if (trackingCamera == null)
        {
            isRelativePositionTracking = false;
            return;
        }

        RefreshHeading(false);
        trackingOriginWorldPosition = trackingCamera.transform.position;
        trackingOriginMapPosition = CurrentMapPosition;
        trackingWorldToMapYawOffsetDegrees = GetWorldToMapYawOffsetDegrees();
        lastNotifiedMapPosition = CurrentMapPosition;
        isRelativePositionTracking = true;
        ResetVisualMotionState();
        PoseChanged?.Invoke();
    }

    public void SetTrackingCamera(Camera camera)
    {
        trackingCamera = camera;
        if (isRelativePositionTracking && trackingCamera != null)
        {
            RebaseRelativeTracking();
        }
    }

    public void StopRelativePositionTracking()
    {
        isRelativePositionTracking = false;
        VisualMotionSpeedMetersPerSecond = 0f;
        visualStationaryDuration = 0f;
        lastVisualMotionRealtime = -1f;
    }

    public void RefreshRelativePosition()
    {
        if (!isRelativePositionTracking || !HasLocalizedPosition || MapData == null)
        {
            return;
        }

        EnsureTrackingCamera();
        if (trackingCamera == null)
        {
            return;
        }

        Vector3 worldDelta = trackingCamera.transform.position - trackingOriginWorldPosition;
        float radians = trackingWorldToMapYawOffsetDegrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        Vector2 mapDelta = new Vector2(
            worldDelta.x * cos + worldDelta.z * sin,
            -worldDelta.x * sin + worldDelta.z * cos) * mapUnitsPerMeter;
        Vector2 nextPosition = trackingOriginMapPosition + mapDelta;
        CurrentMapPosition = new Vector2(
            Mathf.Clamp(nextPosition.x, 0f, MapData.mapSize.x),
            Mathf.Clamp(nextPosition.y, 0f, MapData.mapSize.y));

        TryAdvanceNearestNode();
        if (Vector2.Distance(lastNotifiedMapPosition, CurrentMapPosition) >= 0.04f)
        {
            lastNotifiedMapPosition = CurrentMapPosition;
            PoseChanged?.Invoke();
        }
    }

    public void SetDebugHeading(float degrees)
    {
        useDebugHeading = true;
        debugHeading = Mathf.Repeat(degrees, 360f);
        RefreshHeading(true);
    }

    public void SetDebugHeadingEnabled(bool enabled)
    {
        useDebugHeading = enabled;
        RefreshHeading(true);
    }

    public void ApplyExternalHeading(float headingDegrees, float accuracyDegrees, string source = "iOS CoreLocation")
    {
        externalHeadingDegrees = Mathf.Repeat(headingDegrees, 360f);
        externalHeadingAccuracy = accuracyDegrees;
        externalHeadingRealtime = Time.realtimeSinceStartup;
        hasExternalHeading = true;
        RefreshHeading(false);
    }

    public void CalibrateHeadingToMapNorth()
    {
        CalibrateHeadingToMapDirection(Vector2.up);
    }

    public void CalibrateHeadingToMapDirection(Vector2 mapDirection)
    {
        if (mapDirection.sqrMagnitude < 0.0001f)
        {
            mapDirection = Vector2.up;
        }

        RefreshHeading(false);
        float mapBearing = Mathf.Atan2(mapDirection.x, mapDirection.y) * Mathf.Rad2Deg;
        headingOffsetDegrees = Mathf.DeltaAngle(rawDeviceYawDegrees, mapBearing);
        calibratedHeadingDegrees = Mathf.Repeat(rawDeviceYawDegrees + headingOffsetDegrees, 360f);
        isHeadingCalibrated = true;
        mapHeadingReferenceLocked = holdVisualHeadingAfterMapCalibration && hasReferenceToCompassOffset;
        headingLockAccuracyDegrees = mapHeadingReferenceLocked ? headingAccuracyDegrees : -1f;
        lastNotifiedHeading = calibratedHeadingDegrees;
        HeadingCalibrationChanged?.Invoke();
        PoseChanged?.Invoke();
    }

    public void ResetHeadingCalibration()
    {
        isHeadingCalibrated = false;
        mapHeadingReferenceLocked = false;
        headingLockStableSamples = 0;
        headingLockAccuracyDegrees = -1f;
        headingOffsetDegrees = mapNorthYawOffset;
        calibratedHeadingDegrees = Mathf.Repeat(rawDeviceYawDegrees + headingOffsetDegrees, 360f);
        lastNotifiedHeading = float.NaN;
        HeadingCalibrationChanged?.Invoke();
        PoseChanged?.Invoke();
    }

    public float GetCurrentHeadingDegrees()
    {
        return GetARRouteHeadingDegrees();
    }

    public float GetARRouteHeadingDegrees()
    {
        return calibratedHeadingDegrees;
    }

    public float GetWorldToMapYawOffsetDegrees()
    {
        if (TryGetTrackingCameraHeading(out float cameraWorldHeading))
        {
            return CalculateWorldToMapYawOffsetDegrees(
                cameraWorldHeading,
                calibratedHeadingDegrees);
        }

        float compassOffset = hasReferenceToCompassOffset ? referenceToCompassOffset : 0f;
        return Mathf.DeltaAngle(0f, compassOffset + headingOffsetDegrees);
    }

    public static float CalculateWorldToMapYawOffsetDegrees(
        float cameraWorldHeadingDegrees,
        float mapHeadingDegrees)
    {
        return Mathf.DeltaAngle(
            Mathf.Repeat(cameraWorldHeadingDegrees, 360f),
            Mathf.Repeat(mapHeadingDegrees, 360f));
    }

    public float GetMapNorthWorldYawDegrees()
    {
        return Mathf.Repeat(-headingOffsetDegrees, 360f);
    }

    private void RefreshHeading(bool force)
    {
        float measuredHeading = rawDeviceYawDegrees;
        bool hasHeading = false;
        if (!useDebugHeading)
        {
            bool hasGyroscopeHeading = TryGetMobileGyroscopeHeading(out float gyroscopeHeading);
            bool hasCameraHeading = TryGetTrackingCameraHeading(out float cameraHeading);
            HasGyroscopeHeadingSample = hasGyroscopeHeading;
            RawGyroscopeHeadingDegrees = hasGyroscopeHeading ? gyroscopeHeading : 0f;
            HasCameraHeadingSample = hasCameraHeading;
            RawCameraHeadingDegrees = hasCameraHeading ? cameraHeading : 0f;
            bool preferVisualHeading = isRelativePositionTracking && hasCameraHeading;
            bool hasReferenceHeading = hasGyroscopeHeading || hasCameraHeading;
            float referenceHeading = preferVisualHeading
                ? cameraHeading
                : (hasGyroscopeHeading ? gyroscopeHeading : cameraHeading);
            string referenceInputSource = preferVisualHeading
                ? "AR Camera"
                : (hasGyroscopeHeading ? "Gyroscope" : "AR Camera");
            bool hasExternalCompass = TryGetFreshExternalHeading(out float compassHeading, out float compassAccuracy, out double compassSampleTime);
            bool hasCompassHeading = hasExternalCompass ||
                TryGetMobileCompassHeading(out compassHeading, out compassAccuracy, out compassSampleTime);
            HasCompassHeadingSample = hasCompassHeading;
            RawCompassHeadingDegrees = hasCompassHeading ? compassHeading : 0f;

            if (hasReferenceHeading && hasCompassHeading)
            {
                float targetOffset = Mathf.DeltaAngle(referenceHeading, compassHeading);
                string compassInputSource = hasExternalCompass ? "iOS CoreLocation" : "Compass";
                bool inputChanged = !string.Equals(lastCompassInputSource, compassInputSource, StringComparison.Ordinal);
                if (!hasReferenceToCompassOffset || (!mapHeadingReferenceLocked && (force || inputChanged)))
                {
                    referenceToCompassOffset = targetOffset;
                    hasReferenceToCompassOffset = true;
                }
                else if (!mapHeadingReferenceLocked && compassSampleTime > lastProcessedCompassSampleTime + 0.0001d)
                {
                    float quality = compassAccuracy < 0f
                        ? 0.35f
                        : 1f - Mathf.InverseLerp(8f, maxAcceptedCompassAccuracy, compassAccuracy);
                    float correctionSpeed = Mathf.Lerp(0.35f, compassCorrectionSpeed, quality);
                    float sampleDelta = lastProcessedCompassSampleTime >= 0d
                        ? Mathf.Clamp((float)(compassSampleTime - lastProcessedCompassSampleTime), 0.016f, 1f)
                        : Mathf.Max(Time.unscaledDeltaTime, 0.001f);
                    float offsetError = Mathf.DeltaAngle(referenceToCompassOffset, targetOffset);
                    if (Mathf.Abs(offsetError) > compassCorrectionDeadbandDegrees)
                    {
                        float correction = 1f - Mathf.Exp(-correctionSpeed * sampleDelta);
                        float desiredStep = offsetError * correction;
                        float maxStep = maxCompassCorrectionDegreesPerSecond * sampleDelta * Mathf.Lerp(0.35f, 1f, quality);
                        referenceToCompassOffset = Mathf.DeltaAngle(
                            0f,
                            referenceToCompassOffset + Mathf.Clamp(desiredStep, -maxStep, maxStep));
                    }
                }

                TryAutoLockHeadingReference(targetOffset, compassAccuracy, compassSampleTime);
                lastProcessedCompassSampleTime = compassSampleTime;
                lastCompassInputSource = compassInputSource;

                measuredHeading = Mathf.Repeat(referenceHeading + referenceToCompassOffset, 360f);
                headingAccuracyDegrees = mapHeadingReferenceLocked ? headingLockAccuracyDegrees : compassAccuracy;
                headingSource = mapHeadingReferenceLocked
                    ? "Map North Lock + " + referenceInputSource
                    : compassInputSource + " + " + referenceInputSource;
                hasHeading = true;
            }
            else if (hasCompassHeading)
            {
                measuredHeading = compassHeading;
                headingAccuracyDegrees = compassAccuracy;
                headingSource = "Compass";
                hasHeading = true;
            }
            else if (hasReferenceHeading)
            {
                measuredHeading = hasReferenceToCompassOffset
                    ? Mathf.Repeat(referenceHeading + referenceToCompassOffset, 360f)
                    : referenceHeading;
                headingAccuracyDegrees = -1f;
                headingSource = hasReferenceToCompassOffset
                    ? referenceInputSource + " + Held Compass"
                    : referenceInputSource;
                hasHeading = true;
            }
        }
        else
        {
            measuredHeading = Mathf.Repeat(debugHeading, 360f);
            headingSource = "Debug";
            headingAccuracyDegrees = 0f;
            hasHeading = true;
        }

        if (!hasHeading)
        {
            return;
        }

        if (force || !hasRawHeadingSample || headingSmoothingSpeed <= 0f)
        {
            rawDeviceYawDegrees = Mathf.Repeat(measuredHeading, 360f);
            hasRawHeadingSample = true;
        }
        else
        {
            float blend = 1f - Mathf.Exp(-headingSmoothingSpeed * Mathf.Max(Time.unscaledDeltaTime, 0.001f));
            rawDeviceYawDegrees = Mathf.Repeat(Mathf.LerpAngle(rawDeviceYawDegrees, measuredHeading, blend), 360f);
        }

        calibratedHeadingDegrees = Mathf.Repeat(rawDeviceYawDegrees + headingOffsetDegrees, 360f);

        if (!isHeadingCalibrated)
        {
            isHeadingCalibrated = true;
            HeadingCalibrationChanged?.Invoke();
        }

        if (force || float.IsNaN(lastNotifiedHeading) || Mathf.Abs(Mathf.DeltaAngle(lastNotifiedHeading, calibratedHeadingDegrees)) >= 1f)
        {
            lastNotifiedHeading = calibratedHeadingDegrees;
            PoseChanged?.Invoke();
        }
    }

    private void TryAutoLockHeadingReference(float targetOffset, float compassAccuracy, double compassSampleTime)
    {
        if (!autoLockVisualHeadingFromCompass || mapHeadingReferenceLocked ||
            compassSampleTime <= lastProcessedCompassSampleTime + 0.0001d ||
            compassAccuracy < 0f || compassAccuracy > autoLockMaximumAccuracyDegrees)
        {
            return;
        }

        if (headingLockStableSamples == 0)
        {
            headingLockCandidateOffset = targetOffset;
            headingLockStableSamples = 1;
            return;
        }

        float candidateError = Mathf.Abs(Mathf.DeltaAngle(headingLockCandidateOffset, targetOffset));
        if (candidateError > autoLockMaximumSpreadDegrees)
        {
            headingLockCandidateOffset = targetOffset;
            headingLockStableSamples = 1;
            return;
        }

        headingLockStableSamples++;
        headingLockCandidateOffset = Mathf.LerpAngle(
            headingLockCandidateOffset,
            targetOffset,
            1f / headingLockStableSamples);
        if (headingLockStableSamples < Mathf.Max(3, autoLockRequiredSamples))
        {
            return;
        }

        referenceToCompassOffset = Mathf.DeltaAngle(0f, headingLockCandidateOffset);
        hasReferenceToCompassOffset = true;
        mapHeadingReferenceLocked = true;
        headingLockAccuracyDegrees = compassAccuracy;
        isHeadingCalibrated = true;
        HeadingCalibrationChanged?.Invoke();
    }

    private void EnableMobileHeadingSensors()
    {
        if (!Application.isMobilePlatform)
        {
            return;
        }

        if (useMobileGyroscope && SystemInfo.supportsGyroscope)
        {
            Input.gyro.enabled = true;
            Input.gyro.updateInterval = 1f / 60f;
        }

        if (useMobileCompass)
        {
            Input.compensateSensors = true;
            Input.compass.enabled = true;
            if (Input.location.status == LocationServiceStatus.Stopped)
            {
                Input.location.Start(10f, 5f);
            }
        }
    }

    private bool TryGetMobileGyroscopeHeading(out float heading)
    {
        heading = 0f;
        if (!useMobileGyroscope || !Application.isMobilePlatform || !SystemInfo.supportsGyroscope)
        {
            return false;
        }

        if (!Input.gyro.enabled)
        {
            EnableMobileHeadingSensors();
        }

        Quaternion attitude = Input.gyro.attitude;
        Quaternion unityRotation = Quaternion.Euler(90f, 0f, 0f) * new Quaternion(attitude.x, attitude.y, -attitude.z, -attitude.w);
        Vector3 forward = Vector3.ProjectOnPlane(unityRotation * Vector3.forward, Vector3.up);
        if (forward.sqrMagnitude <= 0.001f)
        {
            return false;
        }

        heading = Mathf.Repeat(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 360f);
        return true;
    }

    private bool TryGetMobileCompassHeading(out float heading, out float accuracy, out double sampleTime)
    {
        heading = 0f;
        accuracy = -1f;
        sampleTime = -1d;
        if (!useMobileCompass || !Application.isMobilePlatform)
        {
            return false;
        }

        if (!Input.compass.enabled)
        {
            EnableMobileHeadingSensors();
        }

        if (Input.compass.timestamp <= 0d)
        {
            return false;
        }

        accuracy = Input.compass.headingAccuracy;
        if (accuracy > maxAcceptedCompassAccuracy)
        {
            return false;
        }

        float measured = Input.location.status == LocationServiceStatus.Running
            ? Input.compass.trueHeading
            : Input.compass.magneticHeading;
        if (float.IsNaN(measured) || float.IsInfinity(measured))
        {
            return false;
        }

        heading = Mathf.Repeat(measured, 360f);
        sampleTime = Input.compass.timestamp;
        return true;
    }

    private bool TryGetFreshExternalHeading(out float heading, out float accuracy, out double sampleTime)
    {
        heading = externalHeadingDegrees;
        accuracy = externalHeadingAccuracy;
        sampleTime = externalHeadingRealtime;
        return hasExternalHeading && externalHeadingRealtime >= 0f &&
            (accuracy < 0f || accuracy <= maxAcceptedCompassAccuracy) &&
            Time.realtimeSinceStartup - externalHeadingRealtime <= 2f;
    }

    private bool TryGetTrackingCameraHeading(out float heading)
    {
        heading = 0f;
        EnsureTrackingCamera();
        if (trackingCamera == null)
        {
            return false;
        }

        Vector3 forward = Vector3.ProjectOnPlane(trackingCamera.transform.forward, Vector3.up);
        if (forward.sqrMagnitude <= 0.001f)
        {
            return false;
        }

        heading = Mathf.Repeat(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 360f);
        return true;
    }

    private void EnsureTrackingCamera()
    {
        if (trackingCamera == null)
        {
            trackingCamera = Camera.main;
        }
    }

    private void ResetVisualMotionState()
    {
        EnsureTrackingCamera();
        if (trackingCamera == null)
        {
            lastVisualMotionRealtime = -1f;
            return;
        }

        lastVisualMotionWorldPosition = trackingCamera.transform.position;
        lastVisualMotionRealtime = Time.realtimeSinceStartup;
        VisualMotionSpeedMetersPerSecond = 0f;
        visualStationaryDuration = 0f;
    }

    private void RefreshVisualMotionState()
    {
        if (!isRelativePositionTracking)
        {
            return;
        }

        EnsureTrackingCamera();
        if (trackingCamera == null)
        {
            return;
        }

        float now = Time.realtimeSinceStartup;
        if (lastVisualMotionRealtime < 0f)
        {
            ResetVisualMotionState();
            return;
        }

        float elapsed = now - lastVisualMotionRealtime;
        if (elapsed < 0.04f)
        {
            return;
        }

        Vector3 delta = trackingCamera.transform.position - lastVisualMotionWorldPosition;
        float horizontalDistance = new Vector2(delta.x, delta.z).magnitude;
        float instantaneousSpeed = horizontalDistance / Mathf.Max(0.001f, elapsed);
        // Tracking relocalization can produce one-frame jumps. Treat those as motion, but do not
        // let them pollute the smoothed speed for several seconds.
        instantaneousSpeed = Mathf.Min(instantaneousSpeed, 2.5f);
        float blend = 1f - Mathf.Exp(-5f * elapsed);
        VisualMotionSpeedMetersPerSecond = Mathf.Lerp(
            VisualMotionSpeedMetersPerSecond,
            instantaneousSpeed,
            blend);
        if (VisualMotionSpeedMetersPerSecond <= visualStationarySpeedThreshold)
        {
            visualStationaryDuration += elapsed;
        }
        else
        {
            visualStationaryDuration = 0f;
        }

        lastVisualMotionWorldPosition = trackingCamera.transform.position;
        lastVisualMotionRealtime = now;
    }

    private void RebaseRelativeTracking()
    {
        lastNotifiedMapPosition = CurrentMapPosition;
        if (!isRelativePositionTracking)
        {
            return;
        }

        EnsureTrackingCamera();
        if (trackingCamera != null)
        {
            trackingOriginWorldPosition = trackingCamera.transform.position;
            trackingOriginMapPosition = CurrentMapPosition;
            trackingWorldToMapYawOffsetDegrees = GetWorldToMapYawOffsetDegrees();
            ResetVisualMotionState();
        }
    }

    private void ApplyAbsoluteTrackingCorrection(Vector2 previousPosition, bool hadLocalizedPosition)
    {
        if (!isRelativePositionTracking || !hadLocalizedPosition)
        {
            RebaseRelativeTracking();
            return;
        }

        // Preserve the AR/VIO frame and shift only its map origin by the absolute BLE correction.
        trackingOriginMapPosition += CurrentMapPosition - previousPosition;
        lastNotifiedMapPosition = CurrentMapPosition;
    }

    private void TryAdvanceNearestNode()
    {
        UpdateNearestNodeReference(true);
    }

    private void UpdateNearestNodeReference(bool notifyWhenChanged = false)
    {
        LabNode nearest = null;
        float nearestDistance = nodeArrivalRadius;
        foreach (LabNode node in MapData.nodes)
        {
            if (node == null || !node.isWalkable || node.id == currentNodeId)
            {
                continue;
            }

            float distance = Vector2.Distance(CurrentMapPosition, node.mapPosition);
            if (distance <= nearestDistance)
            {
                nearest = node;
                nearestDistance = distance;
            }
        }

        if (nearest != null)
        {
            bool changed = currentNodeId != nearest.id;
            currentNodeId = nearest.id;
            if (changed && notifyWhenChanged)
            {
                LocationChanged?.Invoke();
            }
        }
    }
}
