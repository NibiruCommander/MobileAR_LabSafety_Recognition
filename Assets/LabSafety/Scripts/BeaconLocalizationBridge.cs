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
    [Min(0.5f)] public float staleTimeoutSeconds = 5f;
    [Range(0f, 1f)] public float staleConfidence = 0.2f;
    [Header("RSSI smoothing")]
    [Min(0.2f)] public float readingMemorySeconds = 2.5f;
    [Range(0.05f, 1f)] public float rssiSmoothingFactor = 0.48f;
    [Range(0.05f, 1f)] public float positionSmoothingFactor = 0.38f;
    [Min(0f)] public float positionDeadbandMeters = 0.18f;
    [Min(0.1f)] public float snapToStrongBeaconDistanceMeters = 1.4f;
    [Range(0.05f, 0.95f)] public float dominantBeaconWeightShare = 0.78f;
    public List<BeaconAnchorDefinition> beaconAnchors = new List<BeaconAnchorDefinition>();
    public BeaconLocalizationEstimate lastEstimate;

    public event Action<BeaconLocalizationEstimate> EstimateReceived;
    public event Action AnchorsChanged;

    private float lastEstimateRealtime = -1f;
    private bool staleApplied;
    private readonly Dictionary<string, SmoothedBeaconReading> smoothedReadings = new Dictionary<string, SmoothedBeaconReading>();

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
            PruneStaleSmoothedReadings();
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

        PruneStaleSmoothedReadings();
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

    public void RegisterBeaconAnchor(string uuid, int major, int minor, string nodeId)
    {
        RegisterBeaconAnchor(BuildBeaconKey(uuid, major, minor), nodeId, Vector2.zero, false);
    }

    public void RegisterBeaconAnchor(string beaconId, float mapX, float mapY)
    {
        RegisterBeaconAnchor(beaconId, string.Empty, new Vector2(mapX, mapY), true);
    }

    public void RegisterBeaconAnchor(string uuid, int major, int minor, float mapX, float mapY)
    {
        RegisterBeaconAnchor(BuildBeaconKey(uuid, major, minor), string.Empty, new Vector2(mapX, mapY), true);
    }

    public void RegisterBeaconAnchor(string beaconId, string nodeId, Vector2 mapPosition, bool hasMapPosition)
    {
        RegisterBeaconAnchor(beaconId, nodeId, mapPosition, hasMapPosition, string.Empty, string.Empty);
    }

    public void RegisterBeaconAnchor(string beaconId, string nodeId, Vector2 mapPosition, bool hasMapPosition, string displayNameEN, string displayNameCN)
    {
        beaconId = NormalizeBeaconId(beaconId);
        if (string.IsNullOrWhiteSpace(beaconId))
        {
            return;
        }

        bool changed = false;
        BeaconAnchorDefinition existing = beaconAnchors.FirstOrDefault(anchor => anchor != null && anchor.beaconId == beaconId);
        if (existing == null)
        {
            existing = new BeaconAnchorDefinition();
            beaconAnchors.Add(existing);
            changed = true;
        }

        changed |= existing.beaconId != beaconId;
        changed |= existing.nodeId != nodeId;
        changed |= existing.hasMapPosition != hasMapPosition;
        changed |= Vector2.Distance(existing.mapPosition, mapPosition) > 0.001f;
        existing.beaconId = beaconId;
        existing.nodeId = nodeId;
        existing.mapPosition = mapPosition;
        existing.hasMapPosition = hasMapPosition;
        changed |= ApplyAnchorDisplayNames(existing, displayNameEN, displayNameCN);

        if (changed)
        {
            AnchorsChanged?.Invoke();
        }
    }

    public int EnsureDefaultBeaconAnchors()
    {
        EnsureMapData();
        if (mapData == null)
        {
            return 0;
        }

        int added = 0;
        added += RegisterMapDataBeaconAnchors();
        if (!autoRegisterMockNodeAnchors || mapData.nodes == null)
        {
            return added;
        }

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

    private int RegisterMapDataBeaconAnchors()
    {
        if (mapData == null || mapData.beaconAnchors == null)
        {
            return 0;
        }

        int added = 0;
        foreach (BeaconAnchorDefinition anchor in mapData.beaconAnchors.Where(anchor => anchor != null && !string.IsNullOrWhiteSpace(anchor.beaconId)))
        {
            bool existed = FindAnchor(anchor.beaconId) != null;
            RegisterBeaconAnchor(anchor.beaconId, anchor.nodeId, anchor.mapPosition, anchor.hasMapPosition, anchor.displayNameEN, anchor.displayNameCN);
            added += existed ? 0 : 1;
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
                if (anchor == null)
                {
                    continue;
                }

                string beaconKey = BuildBeaconKey(anchor);
                if (string.IsNullOrWhiteSpace(beaconKey))
                {
                    continue;
                }

                if (anchor.hasMapPosition)
                {
                    RegisterBeaconAnchor(beaconKey, string.Empty, new Vector2(anchor.mapX, anchor.mapY), true, anchor.displayNameEN, anchor.displayNameCN);
                }
                else
                {
                    RegisterBeaconAnchor(beaconKey, anchor.nodeId, Vector2.zero, false, anchor.displayNameEN, anchor.displayNameCN);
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
                    beaconId = reading != null ? BuildBeaconKey(reading) : string.Empty,
                    rssi = reading != null ? reading.rssi : 0f,
                    distanceMeters = reading != null ? reading.distanceMeters : 0f,
                    confidence = reading != null ? reading.confidence : 1f
                };
            }

            if (!TryBuildEstimateFromReadings(readings, out BeaconLocalizationEstimate estimate))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(payload.source))
            {
                estimate.source = payload.source;
            }

            ApplyEstimate(estimate);
            return true;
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
        UpdateSmoothedReadings(readings);
        List<WeightedBeaconPosition> weightedPositions = new List<WeightedBeaconPosition>();
        BeaconSignalReading strongestReading = default;
        BeaconAnchorDefinition strongestAnchor = null;
        float strongestWeight = -1f;

        foreach (SmoothedBeaconReading smoothedReading in GetActiveSmoothedReadings())
        {
            BeaconSignalReading reading = smoothedReading.ToSignalReading();
            string beaconId = smoothedReading.beaconId;
            if (string.IsNullOrWhiteSpace(beaconId))
            {
                continue;
            }

            BeaconAnchorDefinition anchor = FindAnchor(beaconId);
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
            WeightedBeaconPosition dominantPosition = default;
            float dominantWeight = -1f;
            foreach (WeightedBeaconPosition item in weightedPositions)
            {
                blended += item.position * (item.weight / totalWeight);
                if (item.weight > dominantWeight)
                {
                    dominantWeight = item.weight;
                    dominantPosition = item;
                }
            }

            if (weightedPositions.Count == 1 ||
                (dominantWeight / totalWeight >= dominantBeaconWeightShare &&
                 strongestReading.distanceMeters > 0f &&
                 strongestReading.distanceMeters <= snapToStrongBeaconDistanceMeters))
            {
                blended = Vector2.Lerp(blended, dominantPosition.position, 0.82f);
            }

            float estimateConfidence = EstimateConfidence(weightedPositions.Count, strongestWeight);
            if (lastEstimate.hasMapPosition &&
                !string.IsNullOrWhiteSpace(lastEstimate.source) &&
                IsCurrentBeaconSource(lastEstimate.source))
            {
                float delta = Vector2.Distance(lastEstimate.mapPosition, blended);
                if (delta <= positionDeadbandMeters)
                {
                    blended = lastEstimate.mapPosition;
                }
                else
                {
                    float movementFactor = Mathf.InverseLerp(positionDeadbandMeters, 3.5f, delta);
                    float confidenceFactor = Mathf.Lerp(0.82f, 1.25f, estimateConfidence);
                    float adaptiveSmoothing = Mathf.Clamp(positionSmoothingFactor + movementFactor * 0.30f, 0.18f, 0.72f) * confidenceFactor;
                    blended = Vector2.Lerp(lastEstimate.mapPosition, blended, Mathf.Clamp01(adaptiveSmoothing));
                }
            }

            estimate = new BeaconLocalizationEstimate
            {
                source = "Beacon RSSI",
                mapPosition = blended,
                confidence = estimateConfidence,
                hasMapPosition = true,
                strongestBeaconId = BuildBeaconKey(strongestReading),
                strongestBeaconName = GetAnchorDisplayName(strongestAnchor),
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
                strongestBeaconId = BuildBeaconKey(strongestReading),
                strongestBeaconName = GetAnchorDisplayName(strongestAnchor),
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
        string normalizedBeaconId = NormalizeBeaconId(beaconId);
        return beaconAnchors.FirstOrDefault(anchor => anchor != null && NormalizeBeaconId(anchor.beaconId) == normalizedBeaconId);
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

    private static string GetAnchorDisplayName(BeaconAnchorDefinition anchor)
    {
        if (anchor == null)
        {
            return string.Empty;
        }

        if (LocalizationManager.IsChinese)
        {
            return FirstNonEmpty(anchor.displayNameCN, anchor.displayNameEN, anchor.beaconId);
        }

        return FirstNonEmpty(anchor.displayNameEN, anchor.displayNameCN, anchor.beaconId);
    }

    private static float CalculateReadingWeight(BeaconSignalReading reading)
    {
        if (reading.distanceMeters > 0.05f)
        {
            float distanceWeight = 1f / Mathf.Max(0.18f, reading.distanceMeters * reading.distanceMeters);
            if (reading.rssi < 0f)
            {
                float signalWeight = Mathf.Clamp01((reading.rssi + 100f) / 50f) + 0.08f;
                return distanceWeight * 0.65f + signalWeight * 0.35f;
            }

            return distanceWeight;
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

    private static string BuildBeaconKey(BeaconSignalReading reading)
    {
        if (!string.IsNullOrWhiteSpace(reading.beaconId))
        {
            return NormalizeBeaconId(reading.beaconId);
        }

        return BuildBeaconKey(FirstNonEmpty(reading.uuid, reading.proximityUuid), reading.major, reading.minor);
    }

    private static string BuildBeaconKey(BeaconReadingPayload reading)
    {
        if (reading == null)
        {
            return string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(reading.beaconId))
        {
            return NormalizeBeaconId(reading.beaconId);
        }

        return BuildBeaconKey(FirstNonEmpty(reading.uuid, reading.proximityUuid), reading.major, reading.minor);
    }

    private static string BuildBeaconKey(BeaconAnchorPayload anchor)
    {
        if (anchor == null)
        {
            return string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(anchor.beaconId))
        {
            return NormalizeBeaconId(anchor.beaconId);
        }

        return BuildBeaconKey(FirstNonEmpty(anchor.uuid, anchor.proximityUuid), anchor.major, anchor.minor);
    }

    private static string BuildBeaconKey(string uuid, int major, int minor)
    {
        if (string.IsNullOrWhiteSpace(uuid))
        {
            return string.Empty;
        }

        return NormalizeBeaconId($"{uuid}-{major}-{minor}");
    }

    private static string NormalizeBeaconId(string beaconId)
    {
        return string.IsNullOrWhiteSpace(beaconId)
            ? string.Empty
            : beaconId.Trim().ToLowerInvariant();
    }

    private static bool ApplyAnchorDisplayNames(BeaconAnchorDefinition anchor, string displayNameEN, string displayNameCN)
    {
        if (anchor == null)
        {
            return false;
        }

        bool changed = false;
        if (!string.IsNullOrWhiteSpace(displayNameEN) && anchor.displayNameEN != displayNameEN)
        {
            anchor.displayNameEN = displayNameEN;
            changed = true;
        }

        if (!string.IsNullOrWhiteSpace(displayNameCN) && anchor.displayNameCN != displayNameCN)
        {
            anchor.displayNameCN = displayNameCN;
            changed = true;
        }

        return changed;
    }

    private static string FirstNonEmpty(params string[] values)
    {
        if (values == null)
        {
            return string.Empty;
        }

        foreach (string value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return string.Empty;
    }

    private struct WeightedBeaconPosition
    {
        public Vector2 position;
        public float weight;
    }

    private void UpdateSmoothedReadings(IReadOnlyList<BeaconSignalReading> readings)
    {
        float now = Time.realtimeSinceStartup;
        foreach (BeaconSignalReading reading in readings)
        {
            string beaconId = BuildBeaconKey(reading);
            if (string.IsNullOrWhiteSpace(beaconId))
            {
                continue;
            }

            if (!smoothedReadings.TryGetValue(beaconId, out SmoothedBeaconReading smoothed))
            {
                smoothed = new SmoothedBeaconReading
                {
                    beaconId = beaconId,
                    uuid = reading.uuid,
                    proximityUuid = reading.proximityUuid,
                    major = reading.major,
                    minor = reading.minor,
                    smoothedRssi = reading.rssi,
                    smoothedDistanceMeters = reading.distanceMeters,
                    confidence = reading.confidence,
                    lastSeenRealtime = now
                };
            }
            else
            {
                float alpha = Mathf.Clamp01(rssiSmoothingFactor);
                smoothed.uuid = FirstNonEmpty(reading.uuid, smoothed.uuid);
                smoothed.proximityUuid = FirstNonEmpty(reading.proximityUuid, smoothed.proximityUuid);
                smoothed.major = reading.major != 0 ? reading.major : smoothed.major;
                smoothed.minor = reading.minor != 0 ? reading.minor : smoothed.minor;
                smoothed.smoothedRssi = Mathf.Lerp(smoothed.smoothedRssi, reading.rssi, alpha);
                if (reading.distanceMeters > 0.05f)
                {
                    smoothed.smoothedDistanceMeters = smoothed.smoothedDistanceMeters > 0.05f
                        ? Mathf.Lerp(smoothed.smoothedDistanceMeters, reading.distanceMeters, alpha)
                        : reading.distanceMeters;
                }

                smoothed.confidence = Mathf.Lerp(smoothed.confidence, reading.confidence, alpha);
                smoothed.lastSeenRealtime = now;
            }

            smoothedReadings[beaconId] = smoothed;
        }

        PruneStaleSmoothedReadings();
    }

    private IEnumerable<SmoothedBeaconReading> GetActiveSmoothedReadings()
    {
        float now = Time.realtimeSinceStartup;
        float memory = Mathf.Max(0.2f, readingMemorySeconds);
        return smoothedReadings.Values
            .Where(reading => now - reading.lastSeenRealtime <= memory)
            .OrderByDescending(reading => reading.smoothedRssi);
    }

    private void PruneStaleSmoothedReadings()
    {
        if (smoothedReadings.Count == 0)
        {
            return;
        }

        float now = Time.realtimeSinceStartup;
        float memory = Mathf.Max(0.2f, readingMemorySeconds);
        List<string> staleKeys = smoothedReadings
            .Where(pair => now - pair.Value.lastSeenRealtime > memory)
            .Select(pair => pair.Key)
            .ToList();
        foreach (string key in staleKeys)
        {
            smoothedReadings.Remove(key);
        }
    }

    private struct SmoothedBeaconReading
    {
        public string beaconId;
        public string uuid;
        public string proximityUuid;
        public int major;
        public int minor;
        public float smoothedRssi;
        public float smoothedDistanceMeters;
        public float confidence;
        public float lastSeenRealtime;

        public BeaconSignalReading ToSignalReading()
        {
            return new BeaconSignalReading
            {
                beaconId = beaconId,
                uuid = uuid,
                proximityUuid = proximityUuid,
                major = major,
                minor = minor,
                rssi = smoothedRssi,
                distanceMeters = smoothedDistanceMeters,
                confidence = confidence
            };
        }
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
    public string strongestBeaconName;
    public float strongestRssi;
}

[Serializable]
public class BeaconAnchorDefinition
{
    public string beaconId;
    public string nodeId;
    public string displayNameEN;
    public string displayNameCN;
    public Vector2 mapPosition;
    public bool hasMapPosition;
}

[Serializable]
public struct BeaconSignalReading
{
    public string beaconId;
    public string uuid;
    public string proximityUuid;
    public int major;
    public int minor;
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
    public string uuid;
    public string proximityUuid;
    public int major;
    public int minor;
    public string nodeId;
    public string displayNameEN;
    public string displayNameCN;
    public float mapX;
    public float mapY;
    public bool hasMapPosition;
}

[Serializable]
public class BeaconReadingPayload
{
    public string beaconId;
    public string uuid;
    public string proximityUuid;
    public int major;
    public int minor;
    public float rssi;
    public float distanceMeters;
    [Range(0f, 1f)] public float confidence = 1f;
}
