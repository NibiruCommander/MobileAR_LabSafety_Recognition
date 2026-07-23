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

    [Header("Runtime heading state")]
    public float rawDeviceYawDegrees;
    public float calibratedHeadingDegrees;
    public float headingOffsetDegrees;
    public bool isHeadingCalibrated;
    public string headingSource = "Camera";
    public float headingAccuracyDegrees = -1f;
    public string lastLocalizationSource = "Manual";
    [Range(0f, 1f)] public float localizationConfidence = 1f;
    public bool HasLocalizedPosition { get; private set; }

    [Header("Relative position tracking")]
    public bool isRelativePositionTracking;
    [Min(0.01f)] public float mapUnitsPerMeter = 1f;
    [Min(0.1f)] public float nodeArrivalRadius = 0.7f;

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

        trackingOriginWorldPosition = trackingCamera.transform.position;
        trackingOriginMapPosition = CurrentMapPosition;
        trackingWorldToMapYawOffsetDegrees = GetWorldToMapYawOffsetDegrees();
        lastNotifiedMapPosition = CurrentMapPosition;
        isRelativePositionTracking = true;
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
        lastNotifiedHeading = calibratedHeadingDegrees;
        HeadingCalibrationChanged?.Invoke();
        PoseChanged?.Invoke();
    }

    public void ResetHeadingCalibration()
    {
        isHeadingCalibrated = false;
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
        if (TryGetTrackingCameraHeading(out float cameraHeading) && hasReferenceToCompassOffset)
        {
            return Mathf.Repeat(cameraHeading + referenceToCompassOffset + headingOffsetDegrees, 360f);
        }

        return calibratedHeadingDegrees;
    }

    public float GetWorldToMapYawOffsetDegrees()
    {
        float compassOffset = hasReferenceToCompassOffset ? referenceToCompassOffset : 0f;
        return Mathf.DeltaAngle(0f, compassOffset + headingOffsetDegrees);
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
            bool hasCameraHeading = TryGetTrackingCameraHeading(out float referenceHeading);
            bool hasReferenceHeading = hasCameraHeading || TryGetMobileGyroscopeHeading(out referenceHeading);
            bool hasExternalCompass = TryGetFreshExternalHeading(out float compassHeading, out float compassAccuracy, out double compassSampleTime);
            bool hasCompassHeading = hasExternalCompass ||
                TryGetMobileCompassHeading(out compassHeading, out compassAccuracy, out compassSampleTime);

            if (hasReferenceHeading && hasCompassHeading)
            {
                float targetOffset = Mathf.DeltaAngle(referenceHeading, compassHeading);
                string compassInputSource = hasExternalCompass ? "iOS CoreLocation" : "Compass";
                bool inputChanged = !string.Equals(lastCompassInputSource, compassInputSource, StringComparison.Ordinal);
                if (!hasReferenceToCompassOffset || force || inputChanged)
                {
                    referenceToCompassOffset = targetOffset;
                    hasReferenceToCompassOffset = true;
                }
                else if (compassSampleTime > lastProcessedCompassSampleTime + 0.0001d)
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

                lastProcessedCompassSampleTime = compassSampleTime;
                lastCompassInputSource = compassInputSource;

                measuredHeading = Mathf.Repeat(referenceHeading + referenceToCompassOffset, 360f);
                headingAccuracyDegrees = compassAccuracy;
                headingSource = hasCameraHeading ? compassInputSource + " + AR" : compassInputSource + " + Gyroscope";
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
                    ? (trackingCamera != null ? "AR Camera + Held Compass" : "Gyroscope + Held Compass")
                    : (trackingCamera != null ? "AR Camera" : "Gyroscope");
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
