using System;
using UnityEngine;

public class UserPoseProvider : MonoBehaviour
{
    public string currentNodeId = "entrance";
    public float mapNorthYawOffset;
    public bool useDebugHeading;
    [Range(0f, 360f)] public float debugHeading;

    [Header("Runtime heading state")]
    public float rawDeviceYawDegrees;
    public float calibratedHeadingDegrees;
    public float headingOffsetDegrees;
    public bool isHeadingCalibrated;

    public event Action PoseChanged;
    public event Action LocationChanged;
    public event Action HeadingCalibrationChanged;

    public LabMapData MapData { get; private set; }
    public float HeadingDegrees => GetCurrentHeadingDegrees();
    public LabNode CurrentNode => MapData != null ? MapData.GetNode(currentNodeId) : null;

    private Camera trackingCamera;
    private float lastNotifiedHeading = float.NaN;

    public void Initialize(LabMapData mapData)
    {
        MapData = mapData;
        headingOffsetDegrees = mapNorthYawOffset;
        if (CurrentNode == null && mapData != null && mapData.nodes.Count > 0)
        {
            currentNodeId = mapData.nodes[0].id;
        }

        RefreshHeading(true);
    }

    private void Update()
    {
        RefreshHeading(false);
    }

    public void SetCurrentNode(string nodeId)
    {
        if (MapData == null || MapData.GetNode(nodeId) == null || currentNodeId == nodeId)
        {
            return;
        }

        currentNodeId = nodeId;
        LocationChanged?.Invoke();
        PoseChanged?.Invoke();
    }

    public void OnLocationAnchorDetected(string nodeId)
    {
        SetCurrentNode(nodeId);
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
        if (!useDebugHeading)
        {
            if (trackingCamera == null)
            {
                trackingCamera = Camera.main;
            }

            if (trackingCamera != null)
            {
                Vector3 forward = Vector3.ProjectOnPlane(trackingCamera.transform.forward, Vector3.up);
                if (forward.sqrMagnitude > 0.001f)
                {
                    rawDeviceYawDegrees = Mathf.Repeat(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 360f);
                }
            }
        }
        else
        {
            rawDeviceYawDegrees = Mathf.Repeat(debugHeading, 360f);
        }

        calibratedHeadingDegrees = Mathf.Repeat(rawDeviceYawDegrees + headingOffsetDegrees, 360f);

        if (force || float.IsNaN(lastNotifiedHeading) || Mathf.Abs(Mathf.DeltaAngle(lastNotifiedHeading, calibratedHeadingDegrees)) >= 1f)
        {
            lastNotifiedHeading = calibratedHeadingDegrees;
            PoseChanged?.Invoke();
        }
    }
}
