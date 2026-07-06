using System;
using UnityEngine;

public class BeaconLocalizationBridge : MonoBehaviour
{
    public UserPoseProvider userPoseProvider;
    public BeaconLocalizationEstimate lastEstimate;

    public event Action<BeaconLocalizationEstimate> EstimateReceived;

    private void Awake()
    {
        if (userPoseProvider == null)
        {
            userPoseProvider = FindObjectOfType<UserPoseProvider>();
        }
    }

    public void ApplyAreaEstimate(string nodeId, float confidence)
    {
        ApplyAreaEstimate(nodeId, confidence, "Beacon");
    }

    public void ApplyAreaEstimate(string nodeId, float confidence, string source)
    {
        BeaconLocalizationEstimate estimate = new BeaconLocalizationEstimate
        {
            source = string.IsNullOrWhiteSpace(source) ? "Beacon" : source,
            nodeId = nodeId,
            confidence = Mathf.Clamp01(confidence),
            hasMapPosition = false
        };
        ApplyEstimate(estimate);
    }

    public void ApplyMapPositionEstimate(float x, float y, float confidence)
    {
        BeaconLocalizationEstimate estimate = new BeaconLocalizationEstimate
        {
            source = "Beacon",
            mapPosition = new Vector2(x, y),
            confidence = Mathf.Clamp01(confidence),
            hasMapPosition = true
        };
        ApplyEstimate(estimate);
    }

    public void ApplyEstimate(BeaconLocalizationEstimate estimate)
    {
        lastEstimate = estimate;
        if (userPoseProvider == null)
        {
            userPoseProvider = FindObjectOfType<UserPoseProvider>();
        }

        if (userPoseProvider != null)
        {
            if (estimate.hasMapPosition)
            {
                userPoseProvider.ApplyBeaconEstimate(estimate.mapPosition, estimate.confidence, estimate.source);
            }
            else
            {
                userPoseProvider.ApplyBeaconEstimate(estimate.nodeId, estimate.confidence, estimate.source);
            }
        }

        EstimateReceived?.Invoke(estimate);
    }
}

[Serializable]
public struct BeaconLocalizationEstimate
{
    public string source;
    public string nodeId;
    public Vector2 mapPosition;
    [Range(0f, 1f)] public float confidence;
    public bool hasMapPosition;
}
