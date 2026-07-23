using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class BeaconFingerprintPositioning
{
    private const float SameReferencePositionToleranceMeters = 0.05f;

    public static bool TryEstimate(
        IReadOnlyList<BeaconSignalReading> readings,
        IReadOnlyList<BeaconFingerprintReferencePoint> referencePoints,
        int neighborCount,
        int minimumBeaconMatches,
        float maximumRssiErrorDb,
        out BeaconFingerprintEstimate estimate)
    {
        estimate = default;
        if (readings == null || referencePoints == null || referencePoints.Count == 0)
        {
            return false;
        }

        Dictionary<string, float> observed = BuildObservedSignals(readings);
        if (observed.Count < Mathf.Max(2, minimumBeaconMatches))
        {
            return false;
        }

        List<FingerprintCandidate> candidates = new List<FingerprintCandidate>();
        foreach (BeaconFingerprintReferencePoint point in referencePoints)
        {
            if (point == null || point.signals == null || point.signals.Count == 0)
            {
                continue;
            }

            if (TryScoreReferencePoint(observed, point, minimumBeaconMatches, out FingerprintCandidate candidate))
            {
                candidates.Add(candidate);
            }
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        candidates.Sort((left, right) => left.errorDb.CompareTo(right.errorDb));
        candidates = CollapseOrientationVariants(candidates);
        FingerprintCandidate best = candidates[0];
        if (best.errorDb > Mathf.Max(3f, maximumRssiErrorDb))
        {
            return false;
        }

        int usedNeighbors = Mathf.Clamp(neighborCount, 1, candidates.Count);
        float totalWeight = 0f;
        Vector2 weightedPosition = Vector2.zero;
        float weightedError = 0f;
        float weightedCoverage = 0f;
        for (int i = 0; i < usedNeighbors; i++)
        {
            FingerprintCandidate candidate = candidates[i];
            float weight = 1f / Mathf.Max(1f, candidate.errorDb * candidate.errorDb);
            totalWeight += weight;
            weightedPosition += candidate.point.mapPosition * weight;
            weightedError += candidate.errorDb * weight;
            weightedCoverage += candidate.coverage * weight;
        }

        if (totalWeight <= 0.0001f)
        {
            return false;
        }

        Vector2 position = weightedPosition / totalWeight;
        float meanError = weightedError / totalWeight;
        float coverage = weightedCoverage / totalWeight;
        float neighborSpread = 0f;
        for (int i = 0; i < usedNeighbors; i++)
        {
            neighborSpread += Vector2.Distance(position, candidates[i].point.mapPosition) / usedNeighbors;
        }

        float errorQuality = 1f - Mathf.InverseLerp(3f, Mathf.Max(6f, maximumRssiErrorDb), meanError);
        float spreadQuality = 1f - Mathf.InverseLerp(1f, 5f, neighborSpread);
        float neighborQuality = Mathf.InverseLerp(1f, 3f, usedNeighbors);
        float confidence = Mathf.Clamp01(coverage * errorQuality * Mathf.Lerp(0.7f, 1f, spreadQuality) *
            Mathf.Lerp(0.75f, 1f, neighborQuality));

        estimate = new BeaconFingerprintEstimate
        {
            mapPosition = position,
            confidence = confidence,
            meanRssiErrorDb = meanError,
            matchedBeaconCount = best.matchedBeaconCount,
            neighborCount = usedNeighbors,
            nearestReferencePointId = best.point.id
        };
        return true;
    }

    private static List<FingerprintCandidate> CollapseOrientationVariants(
        IReadOnlyList<FingerprintCandidate> sortedCandidates)
    {
        List<FingerprintCandidate> uniquePositions = new List<FingerprintCandidate>();
        foreach (FingerprintCandidate candidate in sortedCandidates)
        {
            bool positionAlreadyRepresented = uniquePositions.Any(existing =>
                Vector2.Distance(existing.point.mapPosition, candidate.point.mapPosition) <=
                SameReferencePositionToleranceMeters);
            if (!positionAlreadyRepresented)
            {
                // Candidates are sorted, so the first sample at a position is its best matching orientation.
                uniquePositions.Add(candidate);
            }
        }

        return uniquePositions;
    }

    private static Dictionary<string, float> BuildObservedSignals(IReadOnlyList<BeaconSignalReading> readings)
    {
        Dictionary<string, float> observed = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        foreach (BeaconSignalReading reading in readings)
        {
            if (reading.rssi >= 0f)
            {
                continue;
            }

            string id = BuildBeaconId(reading.beaconId, reading.uuid, reading.proximityUuid, reading.major, reading.minor);
            if (!string.IsNullOrWhiteSpace(id))
            {
                observed[id] = reading.rssi;
            }
        }

        return observed;
    }

    private static bool TryScoreReferencePoint(
        IReadOnlyDictionary<string, float> observed,
        BeaconFingerprintReferencePoint point,
        int minimumBeaconMatches,
        out FingerprintCandidate candidate)
    {
        candidate = default;
        List<MatchedSignal> matched = new List<MatchedSignal>();
        foreach (BeaconFingerprintSignal signal in point.signals)
        {
            if (signal == null || signal.meanRssi >= 0f)
            {
                continue;
            }

            string id = BuildBeaconId(signal.beaconId, signal.uuid, signal.proximityUuid, signal.major, signal.minor);
            if (string.IsNullOrWhiteSpace(id) || !observed.TryGetValue(id, out float observedRssi))
            {
                continue;
            }

            matched.Add(new MatchedSignal
            {
                difference = observedRssi - signal.meanRssi,
                standardDeviation = Mathf.Clamp(signal.standardDeviation > 0f ? signal.standardDeviation : 4f, 2.5f, 10f)
            });
        }

        int requiredMatches = Mathf.Max(2, minimumBeaconMatches);
        if (matched.Count < requiredMatches)
        {
            return false;
        }

        // Removing the median RSSI offset makes matching tolerant of device and antenna gain differences.
        float deviceBias = Median(matched.Select(item => item.difference).ToList());
        float weightedSquaredError = 0f;
        float totalWeight = 0f;
        foreach (MatchedSignal signal in matched)
        {
            float residual = signal.difference - deviceBias;
            float weight = 1f / (signal.standardDeviation * signal.standardDeviation);
            weightedSquaredError += residual * residual * weight;
            totalWeight += weight;
        }

        int expectedSignals = point.signals.Count(signal => signal != null && signal.meanRssi < 0f);
        float coverage = matched.Count / (float)Mathf.Max(observed.Count, expectedSignals);
        int missingSignals = Mathf.Max(0, Mathf.Min(observed.Count, expectedSignals) - matched.Count);
        float errorDb = Mathf.Sqrt(weightedSquaredError / Mathf.Max(0.0001f, totalWeight)) + missingSignals * 1.25f;

        candidate = new FingerprintCandidate
        {
            point = point,
            errorDb = errorDb,
            coverage = Mathf.Clamp01(coverage),
            matchedBeaconCount = matched.Count
        };
        return true;
    }

    public static string BuildBeaconId(string beaconId, string uuid, string proximityUuid, int major, int minor)
    {
        if (!string.IsNullOrWhiteSpace(beaconId))
        {
            return beaconId.Trim().ToLowerInvariant();
        }

        string resolvedUuid = !string.IsNullOrWhiteSpace(uuid) ? uuid : proximityUuid;
        return string.IsNullOrWhiteSpace(resolvedUuid)
            ? string.Empty
            : $"{resolvedUuid.Trim()}-{major}-{minor}".ToLowerInvariant();
    }

    private static float Median(List<float> values)
    {
        values.Sort();
        int middle = values.Count / 2;
        return values.Count % 2 == 0
            ? (values[middle - 1] + values[middle]) * 0.5f
            : values[middle];
    }

    private struct MatchedSignal
    {
        public float difference;
        public float standardDeviation;
    }

    private struct FingerprintCandidate
    {
        public BeaconFingerprintReferencePoint point;
        public float errorDb;
        public float coverage;
        public int matchedBeaconCount;
    }
}

[Serializable]
public class BeaconFingerprintReferencePoint
{
    public string id;
    public string displayName;
    public Vector2 mapPosition;
    public List<BeaconFingerprintSignal> signals = new List<BeaconFingerprintSignal>();
}

[Serializable]
public class BeaconFingerprintSignal
{
    public string beaconId;
    public string uuid;
    public string proximityUuid;
    public int major;
    public int minor;
    public float meanRssi;
    public float medianRssi;
    public float standardDeviation = 4f;
    public int sampleCount;
}

[Serializable]
public struct BeaconFingerprintEstimate
{
    public Vector2 mapPosition;
    [Range(0f, 1f)] public float confidence;
    public float meanRssiErrorDb;
    public int matchedBeaconCount;
    public int neighborCount;
    public string nearestReferencePointId;
}
