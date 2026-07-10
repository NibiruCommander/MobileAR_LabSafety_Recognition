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
    [Min(0f)] public float headingSmoothingSpeed = 14f;

    [Header("Runtime heading state")]
    public float rawDeviceYawDegrees;
    public float calibratedHeadingDegrees;
    public float headingOffsetDegrees;
    public bool isHeadingCalibrated;
    public string headingSource = "Camera";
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
    private Vector2 lastNotifiedMapPosition;
    private bool hasRawHeadingSample;

    public void Initialize(LabMapData mapData)
    {
        MapData = mapData;
        EnableMobileHeadingSensor();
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
        localizationConfidence = Mathf.Clamp01(confidence);
        lastLocalizationSource = string.IsNullOrWhiteSpace(source) ? "Beacon" : source;
        CurrentMapPosition = MapData != null
            ? new Vector2(Mathf.Clamp(mapPosition.x, 0f, MapData.mapSize.x), Mathf.Clamp(mapPosition.y, 0f, MapData.mapSize.y))
            : mapPosition;
        HasLocalizedPosition = true;
        UpdateNearestNodeReference();
        RebaseRelativeTracking();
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
        lastNotifiedMapPosition = CurrentMapPosition;
        isRelativePositionTracking = true;
        PoseChanged?.Invoke();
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
        float radians = headingOffsetDegrees * Mathf.Deg2Rad;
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
        return calibratedHeadingDegrees;
    }

    public float GetMapNorthWorldYawDegrees()
    {
        return Mathf.Repeat(-headingOffsetDegrees, 360f);
    }

    private void RefreshHeading(bool force)
    {
        float measuredHeading = rawDeviceYawDegrees;
        if (!useDebugHeading)
        {
            if (TryGetMobileGyroscopeHeading(out float gyroHeading))
            {
                measuredHeading = gyroHeading;
                headingSource = "Gyroscope";
            }
            else if (TryGetTrackingCameraHeading(out float cameraHeading))
            {
                measuredHeading = cameraHeading;
                headingSource = "AR Camera";
            }
        }
        else
        {
            measuredHeading = Mathf.Repeat(debugHeading, 360f);
            headingSource = "Debug";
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

        if (force || float.IsNaN(lastNotifiedHeading) || Mathf.Abs(Mathf.DeltaAngle(lastNotifiedHeading, calibratedHeadingDegrees)) >= 1f)
        {
            lastNotifiedHeading = calibratedHeadingDegrees;
            PoseChanged?.Invoke();
        }
    }

    private void EnableMobileHeadingSensor()
    {
        if (!useMobileGyroscope || !Application.isMobilePlatform || !SystemInfo.supportsGyroscope)
        {
            return;
        }

        Input.gyro.enabled = true;
        Input.gyro.updateInterval = 1f / 60f;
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
            EnableMobileHeadingSensor();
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
        }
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
