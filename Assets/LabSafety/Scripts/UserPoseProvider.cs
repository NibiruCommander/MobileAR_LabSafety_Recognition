using System;
using UnityEngine;

public class UserPoseProvider : MonoBehaviour
{
    public string currentNodeId = "entrance";
    public float mapNorthYawOffset;
    public bool useDebugHeading;
    [Range(0f, 360f)] public float debugHeading;

    public event Action PoseChanged;

    public LabMapData MapData { get; private set; }
    public float HeadingDegrees { get; private set; }
    public LabNode CurrentNode => MapData != null ? MapData.GetNode(currentNodeId) : null;

    private Camera trackingCamera;
    private float lastNotifiedHeading = float.NaN;

    public void Initialize(LabMapData mapData)
    {
        MapData = mapData;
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
                    HeadingDegrees = Mathf.Repeat(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg + mapNorthYawOffset, 360f);
                }
            }
        }
        else
        {
            HeadingDegrees = Mathf.Repeat(debugHeading, 360f);
        }

        if (force || float.IsNaN(lastNotifiedHeading) || Mathf.Abs(Mathf.DeltaAngle(lastNotifiedHeading, HeadingDegrees)) >= 1f)
        {
            lastNotifiedHeading = HeadingDegrees;
            PoseChanged?.Invoke();
        }
    }
}
