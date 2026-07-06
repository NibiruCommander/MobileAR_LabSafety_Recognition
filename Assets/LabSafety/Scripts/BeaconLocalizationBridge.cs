using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class BeaconLocalizationBridge : MonoBehaviour
{
    public UserPoseProvider userPoseProvider;
    public LabMapData mapData;
    public bool autoRegisterMockNodeAnchors = true;
    public string mockBeaconIdPrefix = "mock-beacon-";
    [Min(0.5f)] public float staleTimeoutSeconds = 8f;
    [Range(0f, 1f)] public float staleConfidence = 0.2f;
    public List<BeaconAnchorDefinition> beaconAnchors = new List<BeaconAnchorDefinition>();
    public BeaconLocalizationEstimate lastEstimate;

    public event Action<BeaconLocalizationEstimate> EstimateReceived;

    private float lastEstimateRealtime = -1f;
    private bool staleApplied;

    private void Awake()
    {
        if (userPoseProvider == null)
        {
            userPoseProvider = FindObjectOfType<UserPoseProvider>();
        }

        if (mapData == null && userPoseProvider != null)
        {
            mapData = userPoseProvider.MapData;
        }

        EnsureDefaultBeaconAnchors();
    }

    private void Update()
    {
        if (lastEstimateRealtime < 0f || staleApplied || staleTimeoutSeconds <= 0f)
        {
            return;
        }

        if (Time.realtimeSinceStartup - lastEstimateRealtime < staleTimeoutSeconds)
        {
            return;
        }

        if (userPoseProvider == null)
        {
            userPoseProvider = FindObjectOfType<UserPoseProvider>();
        }

        if (userPoseProvider != null && IsCurrentBeaconSource(userPoseProvider.lastLocalizationSource))
        {
            string staleSource = string.IsNullOrWhiteSpace(lastEstimate.source)
                ? "Beacon"
                : lastEstimate.source + " Stale";
            userPoseProvider.MarkLocalizationConfidence(staleSource, staleConfidence);
        }

        staleApplied = true;
    }

    public void Initialize(UserPoseProvider poseProvider, LabMapData data)
    {
        userPoseProvider = poseProvider != null ? poseProvider : userPoseProvider;
        mapData = data != null ? data : mapData;
        EnsureDefaultBeaconAnchors();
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
        ApplyMapPositionEstimate(x, y, confidence, "Beacon");
    }

    public void ApplyMapPositionEstimate(float x, float y, float confidence, string source)
    {
        BeaconLocalizationEstimate estimate = new BeaconLocalizationEstimate
        {
            source = string.IsNullOrWhiteSpace(source) ? "Beacon" : source,
            mapPosition = new Vector2(x, y),
            confidence = Mathf.Clamp01(confidence),
            hasMapPosition = true
        };
        ApplyEstimate(estimate);
    }

    public void RegisterBeaconAnchor(string beaconId, string nodeId)
    {
        RegisterBeaconAnchor(beaconId, nodeId, Vector2.zero, false);
    }

    public void RegisterBeaconAnchor(string beaconId, float mapX, float mapY)
    {
        RegisterBeaconAnchor(beaconId, string.Empty, new Vector2(mapX, mapY), true);
    }

    public void RegisterBeaconAnchor(string beaconId, string nodeId, Vector2 mapPosition, bool hasMapPosition)
    {
        if (string.IsNullOrWhiteSpace(beaconId))
        {
            return;
        }

        BeaconAnchorDefinition existing = beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == beaconId);
        if (existing == null)
        {
            existing = new BeaconAnchorDefinition();
            beaconAnchors.Add(existing);
        }

        existing.beaconId = beaconId;
        existing.nodeId = nodeId;
        existing.mapPosition = mapPosition;
        existing.hasMapPosition = hasMapPosition;
    }

    public int EnsureDefaultBeaconAnchors()
    {
        if (!autoRegisterMockNodeAnchors)
        {
            return 0;
        }

        EnsureMapData();
        if (mapData == null || mapData.nodes == null)
        {
            return 0;
        }

        int added = 0;
        foreach (LabNode node in mapData.nodes.Where(node => node != null && node.nodeType == LabNodeType.MockLocation))
        {
            string beaconId = mockBeaconIdPrefix + node.id;
            if (FindAnchor(beaconId) != null)
            {
                continue;
            }

            RegisterBeaconAnchor(beaconId, node.id);
            added++;
        }

        return added;
    }

    public bool ApplyBeaconReadings(params BeaconSignalReading[] readings)
    {
        if (!TryBuildEstimateFromReadings(readings, out BeaconLocalizationEstimate estimate))
        {
            return false;
        }

        ApplyEstimate(estimate);
        return true;
    }

    public bool ApplyBeaconRssiReadings(string[] beaconIds, float[] rssis)
    {
        if (beaconIds == null || rssis == null)
        {
            return false;
        }

        int count = Mathf.Min(beaconIds.Length, rssis.Length);
        BeaconSignalReading[] readings = new BeaconSignalReading[count];
        for (int i = 0; i < count; i++)
        {
            readings[i] = new BeaconSignalReading
            {
                beaconId = beaconIds[i],
                rssi = rssis[i],
                confidence = 1f
            };
        }

        return ApplyBeaconReadings(readings);
    }

    public bool ApplyBeaconJsonPayload(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        BeaconLocalizationPayload payload;
        try
        {
            payload = JsonUtility.FromJson<BeaconLocalizationPayload>(json);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Beacon JSON payload could not be parsed: " + exception.Message);
            return false;
        }

        if (payload == null)
        {
            return false;
        }

        if (payload.anchors != null)
        {
            foreach (BeaconAnchorPayload anchor in payload.anchors)
            {
                if (anchor == null || string.IsNullOrWhiteSpace(anchor.beaconId))
                {
                    continue;
                }

                if (anchor.hasMapPosition)
                {
                    RegisterBeaconAnchor(anchor.beaconId, anchor.mapX, anchor.mapY);
                }
                else
                {
                    RegisterBeaconAnchor(anchor.beaconId, anchor.nodeId);
                }
            }
        }

        if (payload.hasMapPosition)
        {
            ApplyMapPositionEstimate(payload.mapX, payload.mapY, payload.confidence, payload.source);
            return true;
        }

        if (!string.IsNullOrWhiteSpace(payload.nodeId))
        {
            ApplyAreaEstimate(payload.nodeId, payload.confidence, string.IsNullOrWhiteSpace(payload.source) ? "Beacon" : payload.source);
            return true;
        }

        if (payload.readings != null && payload.readings.Length > 0)
        {
            BeaconSignalReading[] readings = new BeaconSignalReading[payload.readings.Length];
            for (int i = 0; i < payload.readings.Length; i++)
            {
                BeaconReadingPayload reading = payload.readings[i];
                readings[i] = new BeaconSignalReading
                {
                    beaconId = reading != null ? reading.beaconId : string.Empty,
                    rssi = reading != null ? reading.rssi : 0f,
                    distanceMeters = reading != null ? reading.distanceMeters : 0f,
                    confidence = reading != null ? reading.confidence : 1f
                };
            }

            return ApplyBeaconReadings(readings);
        }

        return false;
    }

    public void ReceiveBeaconJsonPayload(string json)
    {
        ApplyBeaconJsonPayload(json);
    }

    public bool TryBuildEstimateFromReadings(IReadOnlyList<BeaconSignalReading> readings, out BeaconLocalizationEstimate estimate)
    {
        estimate = default;
        if (readings == null || readings.Count == 0)
        {
            return false;
        }

        EnsureDefaultBeaconAnchors();
        List<WeightedBeaconPosition> weightedPositions = new List<WeightedBeaconPosition>();
        BeaconSignalReading strongestReading = default;
        BeaconAnchorDefinition strongestAnchor = null;
        float strongestWeight = -1f;

        foreach (BeaconSignalReading reading in readings)
        {
            if (string.IsNullOrWhiteSpace(reading.beaconId))
            {
                continue;
            }

            BeaconAnchorDefinition anchor = FindAnchor(reading.beaconId);
            if (anchor == null)
            {
                continue;
            }

            float weight = CalculateReadingWeight(reading);
            if (weight > strongestWeight)
            {
                strongestWeight = weight;
                strongestReading = reading;
                strongestAnchor = anchor;
            }

            if (TryResolveAnchorPosition(anchor, out Vector2 position))
            {
                weightedPositions.Add(new WeightedBeaconPosition
                {
                    position = position,
                    weight = weight
                });
            }
        }

        if (weightedPositions.Count > 0)
        {
            float totalWeight = Mathf.Max(0.0001f, weightedPositions.Sum(item => item.weight));
            Vector2 blended = Vector2.zero;
            foreach (WeightedBeaconPosition item in weightedPositions)
            {
                blended += item.position * (item.weight / totalWeight);
            }

            estimate = new BeaconLocalizationEstimate
            {
                source = "Beacon RSSI",
                mapPosition = blended,
                confidence = EstimateConfidence(weightedPositions.Count, strongestWeight),
                hasMapPosition = true,
                strongestBeaconId = strongestReading.beaconId,
                strongestRssi = strongestReading.rssi
            };
            return true;
        }

        if (strongestAnchor != null && !string.IsNullOrWhiteSpace(strongestAnchor.nodeId))
        {
            estimate = new BeaconLocalizationEstimate
            {
                source = "Beacon RSSI",
                nodeId = strongestAnchor.nodeId,
                confidence = EstimateConfidence(1, strongestWeight),
                hasMapPosition = false,
                strongestBeaconId = strongestReading.beaconId,
                strongestRssi = strongestReading.rssi
            };
            return true;
        }

        return false;
    }

    public void ApplyEstimate(BeaconLocalizationEstimate estimate)
    {
        lastEstimate = estimate;
        lastEstimateRealtime = Time.realtimeSinceStartup;
        staleApplied = false;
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

    private bool IsCurrentBeaconSource(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(lastEstimate.source) &&
            string.Equals(source, lastEstimate.source, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return source.IndexOf("Beacon", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void EnsureMapData()
    {
        if (mapData != null)
        {
            return;
        }

        if (userPoseProvider == null)
        {
            userPoseProvider = FindObjectOfType<UserPoseProvider>();
        }

        if (userPoseProvider != null && userPoseProvider.MapData != null)
        {
            mapData = userPoseProvider.MapData;
        }
    }

    private BeaconAnchorDefinition FindAnchor(string beaconId)
    {
        return beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == beaconId);
    }

    private bool TryResolveAnchorPosition(BeaconAnchorDefinition anchor, out Vector2 position)
    {
        position = Vector2.zero;
        if (anchor == null)
        {
            return false;
        }

        if (anchor.hasMapPosition)
        {
            position = anchor.mapPosition;
            return true;
        }

        EnsureMapData();
        LabNode node = mapData != null ? mapData.GetNode(anchor.nodeId) : null;
        if (node == null)
        {
            return false;
        }

        position = node.mapPosition;
        return true;
    }

    private static float CalculateReadingWeight(BeaconSignalReading reading)
    {
        if (reading.distanceMeters > 0.05f)
        {
            return 1f / Mathf.Max(0.2f, reading.distanceMeters * reading.distanceMeters);
        }

        if (reading.rssi < 0f)
        {
            return Mathf.Clamp01((reading.rssi + 100f) / 60f) + 0.05f;
        }

        return Mathf.Clamp01(reading.confidence) + 0.05f;
    }

    private static float EstimateConfidence(int anchorCount, float strongestWeight)
    {
        float anchorFactor = Mathf.Clamp01(anchorCount / 3f);
        float signalFactor = Mathf.Clamp01(strongestWeight);
        return Mathf.Clamp01(0.35f + anchorFactor * 0.35f + signalFactor * 0.30f);
    }

    private struct WeightedBeaconPosition
    {
        public Vector2 position;
        public float weight;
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
    public string strongestBeaconId;
    public float strongestRssi;
}

[Serializable]
public class BeaconAnchorDefinition
{
    public string beaconId;
    public string nodeId;
    public Vector2 mapPosition;
    public bool hasMapPosition;
}

[Serializable]
public struct BeaconSignalReading
{
    public string beaconId;
    public float rssi;
    public float distanceMeters;
    [Range(0f, 1f)] public float confidence;
}

[Serializable]
public class BeaconLocalizationPayload
{
    public string source;
    public string nodeId;
    public float mapX;
    public float mapY;
    public bool hasMapPosition;
    [Range(0f, 1f)] public float confidence = 1f;
    public BeaconAnchorPayload[] anchors;
    public BeaconReadingPayload[] readings;
}

[Serializable]
public class BeaconAnchorPayload
{
    public string beaconId;
    public string nodeId;
    public float mapX;
    public float mapY;
    public bool hasMapPosition;
}

[Serializable]
public class BeaconReadingPayload
{
    public string beaconId;
    public float rssi;
    public float distanceMeters;
    [Range(0f, 1f)] public float confidence = 1f;
}
