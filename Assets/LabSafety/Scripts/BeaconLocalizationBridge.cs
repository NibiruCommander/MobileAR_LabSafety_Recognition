using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class BeaconLocalizationBridge : MonoBehaviour
{
    public UserPoseProvider userPoseProvider;
    public LabMapData mapData;
    public bool autoRegisterMockNodeAnchors = true;
    public string mockBeaconIdPrefix = "mock-beacon-";
    [Min(0.5f)] public float staleTimeoutSeconds = 4f;
    [Range(0f, 1f)] public float staleConfidence = 0.2f;
    [Header("RSSI smoothing")]
    [Min(0.2f)] public float readingMemorySeconds = 1.6f;
    [Range(0.05f, 1f)] public float rssiSmoothingFactor = 0.58f;
    [Range(0.05f, 1f)] public float positionSmoothingFactor = 0.28f;
    [Min(0f)] public float positionDeadbandMeters = 0.3f;
    [Min(2)] public int minimumStableSamples = 2;
    [Min(0.1f)] public float snapToStrongBeaconDistanceMeters = 1.4f;
    [Range(0f, 1f)] public float minimumCloseLockReliability = 0.68f;
    [Min(1.05f)] public float closeBeaconDistanceRatio = 1.35f;
    [Min(0.1f)] public float closeBeaconDistanceGapMeters = 0.45f;
    [Header("RSSI fingerprint positioning")]
    public bool useFingerprintPositioning = true;
    [Range(1, 5)] public int fingerprintNeighborCount = 3;
    [Range(2, 8)] public int minimumFingerprintBeaconMatches = 4;
    [Min(3f)] public float maximumFingerprintRssiErrorDb = 9f;
    [Range(0f, 1f)] public float minimumFingerprintConfidence = 0.3f;
    [Header("BLE + visual-inertial fusion")]
    [Min(0.1f)] public float maxBleCorrectionSpeedMetersPerSecond = 0.7f;
    [Min(0.05f)] public float stationaryBleCorrectionSpeedMetersPerSecond = 0.22f;
    [Min(0.5f)] public float movingBleCorrectionIntervalSeconds = 3f;
    [Min(0.5f)] public float stationaryBleCorrectionIntervalSeconds = 2f;
    [Range(2, 8)] public int coarseZoneColumns = 3;
    [Range(2, 6)] public int coarseZoneRows = 2;
    [Min(2)] public int crossZoneRequiredSamples = 5;
    [Min(1f)] public float crossZoneConfirmationSeconds = 6f;
    [Range(3, 9)] public int positionConsensusSampleCount = 4;
    [Min(1f)] public float movingConsensusWindowSeconds = 2.6f;
    [Min(2f)] public float stationaryConsensusWindowSeconds = 5.5f;
    [Min(0.5f)] public float positionConsensusOutlierMeters = 2.4f;
    [Min(0.5f)] public float largeCorrectionDistanceMeters = 2.2f;
    [Min(0.1f)] public float largeCorrectionAgreementMeters = 1.4f;
    [Min(2)] public int largeCorrectionRequiredSamples = 2;
    public List<BeaconAnchorDefinition> beaconAnchors = new List<BeaconAnchorDefinition>();
    public BeaconLocalizationEstimate lastEstimate;
    public BeaconFingerprintEstimate lastFingerprintEstimate;
    [Header("Diagnostics")]
    public bool writeLocalizationDiagnosticLog = true;
    public string diagnosticLogFileName;
    public bool autoUploadLocalizationDiagnostics = true;
    public string editorDiagnosticUploadUrl = "http://127.0.0.1:8002/api/v1/localization/diagnostic-batches";
    public string deviceDiagnosticUploadUrl = "http://127.0.0.1:8002/api/v1/localization/diagnostic-batches";
    [Range(4, 30)] public int diagnosticUploadBatchSize = 8;
    [Min(5)] public int diagnosticUploadTimeoutSeconds = 15;
    [Min(1f)] public float diagnosticUploadRetrySeconds = 3f;
    public string lastDiagnosticUploadStatus;

    public event Action<BeaconLocalizationEstimate> EstimateReceived;
    public event Action<LocalizationDiagnosticFrame> DiagnosticFrameCaptured;
    public event Action AnchorsChanged;

    private float lastEstimateRealtime = -1f;
    private bool staleApplied;
    private readonly Dictionary<string, SmoothedBeaconReading> smoothedReadings = new Dictionary<string, SmoothedBeaconReading>();
    private PathfindingService mapConstraintPathfinding;
    private readonly List<Vector2> walkableMapCandidates = new List<Vector2>();
    private float mapCandidateCellSize;
    private Vector2 pendingLargeCorrection;
    private int pendingLargeCorrectionSamples;
    private float pendingLargeCorrectionRealtime = -1f;
    private readonly List<TemporalPositionCandidate> recentPositionCandidates = new List<TemporalPositionCandidate>();
    private bool lastVisualStationaryState;
    private bool hasVisualStationaryState;
    private float lastBlePositionCorrectionRealtime = -1f;
    private int pendingCoarseZone = -1;
    private int pendingCoarseZoneSamples;
    private float pendingCoarseZoneRealtime = -1f;
    private string pendingDiagnosticRawPayload;
    private readonly List<LocalizationDiagnosticFrame> pendingDiagnosticFrames = new List<LocalizationDiagnosticFrame>();
    private string diagnosticUploadSessionId;
    private bool diagnosticUploadInProgress;
    private float nextDiagnosticUploadRealtime;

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
        TryStartDiagnosticUpload();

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
        smoothedReadings.Clear();
        lastEstimate = default;
        lastFingerprintEstimate = default;
        lastEstimateRealtime = -1f;
        staleApplied = false;
        ResetPendingLargeCorrection();
        recentPositionCandidates.Clear();
        hasVisualStationaryState = false;
        lastBlePositionCorrectionRealtime = -1f;
        ResetPendingCoarseZone();
        mapConstraintPathfinding = mapData != null ? new PathfindingService(mapData) : null;
        RebuildWalkableMapCandidates();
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

    public void RegisterBeaconAnchor(string beaconId, string nodeId, Vector2 mapPosition, bool hasMapPosition, string displayNameEN, string displayNameCN,
        float referenceRssiAtOneMeter = -59f, float pathLossExponent = 2.2f, float signalReliability = 1f,
        float proximityReliability = 1f, float verticalSeparationMeters = 0f)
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
        changed |= Mathf.Abs(existing.referenceRssiAtOneMeter - referenceRssiAtOneMeter) > 0.01f;
        changed |= Mathf.Abs(existing.pathLossExponent - pathLossExponent) > 0.01f;
        changed |= Mathf.Abs(existing.signalReliability - signalReliability) > 0.01f;
        changed |= Mathf.Abs(existing.proximityReliability - proximityReliability) > 0.01f;
        changed |= Mathf.Abs(existing.verticalSeparationMeters - verticalSeparationMeters) > 0.01f;
        existing.referenceRssiAtOneMeter = referenceRssiAtOneMeter < 0f ? referenceRssiAtOneMeter : -59f;
        existing.pathLossExponent = Mathf.Max(1.2f, pathLossExponent);
        existing.signalReliability = Mathf.Clamp01(signalReliability);
        existing.proximityReliability = Mathf.Clamp01(proximityReliability);
        existing.verticalSeparationMeters = Mathf.Max(0f, verticalSeparationMeters);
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
            RegisterBeaconAnchor(anchor.beaconId, anchor.nodeId, anchor.mapPosition, anchor.hasMapPosition, anchor.displayNameEN, anchor.displayNameCN,
                anchor.referenceRssiAtOneMeter, anchor.pathLossExponent, anchor.signalReliability, anchor.proximityReliability,
                anchor.verticalSeparationMeters);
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

        pendingDiagnosticRawPayload = json;
        BeaconLocalizationPayload payload;
        try
        {
            payload = JsonUtility.FromJson<BeaconLocalizationPayload>(json);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Beacon JSON payload could not be parsed: " + exception.Message);
            pendingDiagnosticRawPayload = string.Empty;
            return false;
        }

        if (payload == null)
        {
            pendingDiagnosticRawPayload = string.Empty;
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
                    RegisterBeaconAnchor(beaconKey, string.Empty, new Vector2(anchor.mapX, anchor.mapY), true, anchor.displayNameEN, anchor.displayNameCN,
                        anchor.referenceRssiAtOneMeter, anchor.pathLossExponent, anchor.signalReliability, anchor.proximityReliability,
                        anchor.verticalSeparationMeters);
                }
                else
                {
                    RegisterBeaconAnchor(beaconKey, anchor.nodeId, Vector2.zero, false, anchor.displayNameEN, anchor.displayNameCN,
                        anchor.referenceRssiAtOneMeter, anchor.pathLossExponent, anchor.signalReliability, anchor.proximityReliability,
                        anchor.verticalSeparationMeters);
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
                estimate.source = string.IsNullOrWhiteSpace(estimate.source)
                    ? payload.source
                    : estimate.source + " via " + payload.source;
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
        List<BeaconRangeObservation> observations = new List<BeaconRangeObservation>();
        BeaconSignalReading strongestReading = default;
        BeaconAnchorDefinition strongestAnchor = null;
        float strongestNormalizedSignal = float.NegativeInfinity;
        bool hasPriorPosition = TryGetPriorPosition(out Vector2 priorPosition);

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

            if (smoothedReading.SampleCount < Mathf.Max(2, minimumStableSamples))
            {
                continue;
            }

            float referenceRssi = anchor.referenceRssiAtOneMeter < 0f ? anchor.referenceRssiAtOneMeter : -59f;
            float normalizedSignal = reading.rssi - referenceRssi;
            if (normalizedSignal > strongestNormalizedSignal)
            {
                strongestNormalizedSignal = normalizedSignal;
                strongestReading = reading;
                strongestAnchor = anchor;
            }

            if (TryResolveAnchorPosition(anchor, out Vector2 position))
            {
                float ageSeconds = Mathf.Max(0f, Time.realtimeSinceStartup - smoothedReading.lastSeenRealtime);
                float freshness = Mathf.Exp(-ageSeconds / Mathf.Max(0.5f, readingMemorySeconds));
                float spread = smoothedReading.GetRssiSpread();
                float stability = Mathf.Lerp(1f, 0.18f, Mathf.InverseLerp(3f, 14f, spread));
                float estimatedDistance = EstimateDistanceMeters(reading.rssi, anchor);
                float reliability = Mathf.Clamp01(anchor.signalReliability) * freshness * stability *
                    Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(reading.confidence));
                float proximityReliability = Mathf.Clamp01(anchor.proximityReliability) * freshness * stability *
                    Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(reading.confidence));
                if (hasPriorPosition)
                {
                    float priorDistance = Vector2.Distance(priorPosition, position);
                    float residual = Mathf.Abs(priorDistance - estimatedDistance);
                    float allowedResidual = Mathf.Max(1.8f, estimatedDistance * 0.65f);
                    if (residual > allowedResidual)
                    {
                        reliability *= Mathf.Lerp(0.22f, 0.05f,
                            Mathf.InverseLerp(allowedResidual, allowedResidual + 4f, residual));
                    }
                }

                observations.Add(new BeaconRangeObservation
                {
                    reading = reading,
                    anchor = anchor,
                    anchorPosition = position,
                    estimatedDistanceMeters = estimatedDistance,
                    reliability = reliability,
                    proximityReliability = proximityReliability,
                    sampleCount = smoothedReading.SampleCount,
                    rssiSpread = spread
                });
            }
        }

        if (observations.Count > 0)
        {
            observations.Sort((left, right) => left.estimatedDistanceMeters.CompareTo(right.estimatedDistanceMeters));
            BeaconFingerprintEstimate fingerprintEstimate = default;
            bool fingerprintSolved = useFingerprintPositioning && mapData != null &&
                BeaconFingerprintPositioning.TryEstimate(
                    observations.Select(observation => observation.reading).ToList(),
                    mapData.beaconFingerprints,
                    fingerprintNeighborCount,
                    minimumFingerprintBeaconMatches,
                    maximumFingerprintRssiErrorDb,
                    out fingerprintEstimate);
            lastFingerprintEstimate = fingerprintSolved ? fingerprintEstimate : default;
            bool hasFingerprintEstimate = fingerprintSolved &&
                fingerprintEstimate.confidence >= minimumFingerprintConfidence;
            BeaconRangeObservation strongestObservation = observations[0];
            strongestReading = strongestObservation.reading;
            strongestAnchor = strongestObservation.anchor;
            string strongestBeaconKey = BuildBeaconKey(strongestReading);
            bool strongestBeaconChanged = hasPriorPosition &&
                !string.IsNullOrWhiteSpace(lastEstimate.strongestBeaconId) &&
                !string.Equals(lastEstimate.strongestBeaconId, strongestBeaconKey, StringComparison.OrdinalIgnoreCase);
            bool clearlyNearest = observations.Count == 1 ||
                (observations[1].estimatedDistanceMeters >= strongestObservation.estimatedDistanceMeters * closeBeaconDistanceRatio &&
                 observations[1].estimatedDistanceMeters - strongestObservation.estimatedDistanceMeters >= closeBeaconDistanceGapMeters);
            bool closeBeaconLock = strongestObservation.estimatedDistanceMeters <= snapToStrongBeaconDistanceMeters &&
                strongestObservation.anchor.proximityReliability >= minimumCloseLockReliability &&
                strongestObservation.proximityReliability >= 0.45f &&
                strongestObservation.sampleCount >= Mathf.Max(3, minimumStableSamples) &&
                strongestObservation.rssiSpread <= 8f && clearlyNearest;
            bool relaxMovementPrior = strongestBeaconChanged || pendingLargeCorrectionSamples > 0 ||
                strongestObservation.estimatedDistanceMeters <= 2.5f;

            Vector2 solvedPosition;
            float fitQuality;
            string estimateSource = "Beacon RSSI + Map";
            bool hasAbsolutePositionCandidate;
            if (closeBeaconLock)
            {
                solvedPosition = strongestObservation.anchorPosition;
                fitQuality = 0.92f;
                estimateSource = "Beacon Proximity Lock + Visual";
                hasAbsolutePositionCandidate = true;
            }
            else
            {
                List<BeaconRangeObservation> solverObservations = SelectSolverObservations(observations);
                Vector2 rangePosition = Vector2.zero;
                float rangeFitQuality = 0f;
                bool hasRangeEstimate = solverObservations.Count >= 2 &&
                    TrySolveMapConstrainedPosition(solverObservations, relaxMovementPrior, out rangePosition, out rangeFitQuality);
                if (hasFingerprintEstimate)
                {
                    solvedPosition = ConstrainToWalkable(fingerprintEstimate.mapPosition);
                    fitQuality = Mathf.Max(0.35f, fingerprintEstimate.confidence);
                    estimateSource = "Beacon Fingerprint + Visual";
                    hasAbsolutePositionCandidate = true;
                }
                else if (!hasPriorPosition && hasRangeEstimate)
                {
                    solvedPosition = ConstrainToWalkable(rangePosition);
                    fitQuality = rangeFitQuality * 0.55f;
                    estimateSource = "Beacon Range Bootstrap + Visual";
                    hasAbsolutePositionCandidate = true;
                }
                else if (TryGetPriorPosition(out solvedPosition))
                {
                    fitQuality = 0.18f;
                    estimateSource = "Beacon Hold + Visual";
                    hasAbsolutePositionCandidate = false;
                }
                else
                {
                    return false;
                }
            }

            bool visuallyStationary = userPoseProvider != null && userPoseProvider.IsVisualPositionStationary;
            if (!hasVisualStationaryState || visuallyStationary != lastVisualStationaryState)
            {
                if (hasPriorPosition)
                {
                    recentPositionCandidates.Clear();
                }
                lastVisualStationaryState = visuallyStationary;
                hasVisualStationaryState = true;
            }

            if (hasAbsolutePositionCandidate)
            {
                AddTemporalPositionCandidate(solvedPosition, fitQuality, visuallyStationary);
                if (TryGetTemporalPositionConsensus(visuallyStationary, out Vector2 consensusPosition, out float consensusSpread))
                {
                    solvedPosition = ConstrainToWalkable(consensusPosition);
                    float consensusQuality = 1f - Mathf.InverseLerp(0.45f, positionConsensusOutlierMeters, consensusSpread);
                    fitQuality = Mathf.Clamp01(fitQuality * Mathf.Lerp(0.55f, 1f, consensusQuality));
                    estimateSource += visuallyStationary ? " + Stationary Consensus" : " + Motion Consensus";
                }
                else if (!hasPriorPosition)
                {
                    return false;
                }
                else
                {
                    solvedPosition = priorPosition;
                    fitQuality *= 0.5f;
                }
            }

            float estimateConfidence = EstimateConfidence(observations.Count, strongestObservation.estimatedDistanceMeters, fitQuality, closeBeaconLock);
            if (hasPriorPosition)
            {
                float delta = Vector2.Distance(priorPosition, solvedPosition);
                float now = Time.realtimeSinceStartup;
                float correctionInterval = visuallyStationary
                    ? stationaryBleCorrectionIntervalSeconds
                    : movingBleCorrectionIntervalSeconds;
                bool correctionDue = closeBeaconLock ||
                    lastBlePositionCorrectionRealtime < 0f ||
                    now - lastBlePositionCorrectionRealtime >= Mathf.Max(0.5f, correctionInterval);
                bool coarseZoneConfirmed = closeBeaconLock ||
                    ConfirmCoarseZoneTransition(priorPosition, solvedPosition);
                if (!correctionDue || !coarseZoneConfirmed)
                {
                    solvedPosition = priorPosition;
                    fitQuality *= 0.65f;
                    estimateSource += " + VIO Hold";
                    delta = 0f;
                }
                float activeDeadband = visuallyStationary
                    ? Mathf.Max(positionDeadbandMeters, 0.38f)
                    : positionDeadbandMeters;
                if (delta <= activeDeadband)
                {
                    solvedPosition = priorPosition;
                    ResetPendingLargeCorrection();
                }
                else
                {
                    bool largeCorrection = delta >= largeCorrectionDistanceMeters;
                    bool correctionConfirmed = closeBeaconLock || !largeCorrection || ConfirmLargeCorrection(solvedPosition);
                    float elapsed = lastEstimateRealtime >= 0f
                        ? Mathf.Clamp(Time.realtimeSinceStartup - lastEstimateRealtime, 0.2f, 2f)
                        : 1f;
                    float correctionQuality = correctionConfirmed
                        ? Mathf.Max(fitQuality, closeBeaconLock ? 0.9f : 0f)
                        : fitQuality * 0.22f;
                    float nominalCorrectionSpeed = visuallyStationary
                        ? stationaryBleCorrectionSpeedMetersPerSecond
                        : maxBleCorrectionSpeedMetersPerSecond;
                    float correctionSpeed = correctionConfirmed
                        ? nominalCorrectionSpeed
                        : Mathf.Min(0.2f, nominalCorrectionSpeed);
                    float smoothing = visuallyStationary
                        ? Mathf.Min(positionSmoothingFactor, 0.18f)
                        : positionSmoothingFactor;
                    solvedPosition = FilterPositionCorrection(
                        priorPosition,
                        solvedPosition,
                        elapsed,
                        correctionQuality,
                        smoothing,
                        correctionSpeed,
                        out _);
                    if (!correctionConfirmed)
                    {
                        estimateConfidence *= 0.72f;
                    }
                    else
                    {
                        ResetPendingLargeCorrection();
                    }

                    if (!closeBeaconLock)
                    {
                        solvedPosition = ConstrainToWalkable(solvedPosition);
                    }
                    lastBlePositionCorrectionRealtime = now;
                }
            }

            estimate = new BeaconLocalizationEstimate
            {
                source = estimateSource,
                mapPosition = solvedPosition,
                confidence = estimateConfidence,
                hasMapPosition = true,
                strongestBeaconId = strongestBeaconKey,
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
                confidence = EstimateConfidence(1, EstimateDistanceMeters(strongestReading.rssi, strongestAnchor), 0.25f, false),
                hasMapPosition = false,
                strongestBeaconId = BuildBeaconKey(strongestReading),
                strongestBeaconName = GetAnchorDisplayName(strongestAnchor),
                strongestRssi = strongestReading.rssi
            };
            return true;
        }

        return false;
    }

    public static Vector2 FilterPositionCorrection(
        Vector2 currentPosition,
        Vector2 measuredPosition,
        float elapsedSeconds,
        float measurementQuality,
        float baseSmoothingFactor,
        float maximumCorrectionSpeed,
        out bool speedLimited)
    {
        float quality = Mathf.Clamp01(measurementQuality);
        float blend = Mathf.Clamp(
            baseSmoothingFactor + (quality - 0.5f) * 0.36f,
            0.16f,
            0.76f);
        Vector2 correction = (measuredPosition - currentPosition) * blend;
        float maximumCorrection = Mathf.Max(0.08f, Mathf.Max(0.1f, maximumCorrectionSpeed) *
            Mathf.Clamp(elapsedSeconds, 0.05f, 2f));
        speedLimited = correction.magnitude > maximumCorrection;
        if (speedLimited)
        {
            correction = correction.normalized * maximumCorrection;
        }

        return currentPosition + correction;
    }

    public static bool TryCalculateRobustPositionConsensus(
        IReadOnlyList<Vector2> positions,
        float outlierDistanceMeters,
        out Vector2 consensus,
        out float spreadMeters)
    {
        consensus = Vector2.zero;
        spreadMeters = 0f;
        if (positions == null || positions.Count < 3)
        {
            return false;
        }

        float[] xs = positions.Select(position => position.x).OrderBy(value => value).ToArray();
        float[] ys = positions.Select(position => position.y).OrderBy(value => value).ToArray();
        Vector2 componentMedian = new Vector2(Median(xs), Median(ys));
        float threshold = Mathf.Max(0.5f, outlierDistanceMeters);
        List<Vector2> inliers = positions
            .Where(position => Vector2.Distance(position, componentMedian) <= threshold)
            .ToList();
        int requiredInliers = Mathf.Max(3, Mathf.CeilToInt(positions.Count * 0.6f));
        if (inliers.Count < requiredInliers)
        {
            return false;
        }

        float[] inlierXs = inliers.Select(position => position.x).OrderBy(value => value).ToArray();
        float[] inlierYs = inliers.Select(position => position.y).OrderBy(value => value).ToArray();
        Vector2 resolvedConsensus = new Vector2(Median(inlierXs), Median(inlierYs));
        consensus = resolvedConsensus;
        float[] distances = inliers
            .Select(position => Vector2.Distance(position, resolvedConsensus))
            .OrderBy(value => value)
            .ToArray();
        spreadMeters = distances[Mathf.Clamp(Mathf.CeilToInt(distances.Length * 0.9f) - 1, 0, distances.Length - 1)];
        return true;
    }

    private void AddTemporalPositionCandidate(Vector2 position, float quality, bool visuallyStationary)
    {
        float now = Time.realtimeSinceStartup;
        recentPositionCandidates.Add(new TemporalPositionCandidate
        {
            position = position,
            quality = Mathf.Clamp01(quality),
            realtime = now
        });
        float window = visuallyStationary ? stationaryConsensusWindowSeconds : movingConsensusWindowSeconds;
        recentPositionCandidates.RemoveAll(candidate => now - candidate.realtime > Mathf.Max(1f, window));
        int maximumSamples = Mathf.Max(5, positionConsensusSampleCount + 3);
        if (recentPositionCandidates.Count > maximumSamples)
        {
            recentPositionCandidates.RemoveRange(0, recentPositionCandidates.Count - maximumSamples);
        }
    }

    private bool TryGetTemporalPositionConsensus(bool visuallyStationary, out Vector2 consensus, out float spreadMeters)
    {
        int required = visuallyStationary
            ? Mathf.Max(3, positionConsensusSampleCount)
            : Mathf.Max(3, positionConsensusSampleCount - 2);
        List<Vector2> positions = recentPositionCandidates
            .Where(candidate => candidate.quality >= 0.12f)
            .Select(candidate => candidate.position)
            .ToList();
        if (positions.Count < required)
        {
            consensus = Vector2.zero;
            spreadMeters = 0f;
            return false;
        }

        if (positions.Count > required)
        {
            positions = positions.Skip(positions.Count - required).ToList();
        }
        return TryCalculateRobustPositionConsensus(
            positions,
            positionConsensusOutlierMeters,
            out consensus,
            out spreadMeters);
    }

    private static float Median(IReadOnlyList<float> sortedValues)
    {
        int count = sortedValues != null ? sortedValues.Count : 0;
        if (count == 0)
        {
            return 0f;
        }
        int middle = count / 2;
        return count % 2 == 0
            ? (sortedValues[middle - 1] + sortedValues[middle]) * 0.5f
            : sortedValues[middle];
    }

    private bool ConfirmCoarseZoneTransition(Vector2 currentPosition, Vector2 measuredPosition)
    {
        int currentZone = GetCoarseZoneIndex(currentPosition);
        int measuredZone = GetCoarseZoneIndex(measuredPosition);
        if (currentZone < 0 || measuredZone < 0 || currentZone == measuredZone)
        {
            ResetPendingCoarseZone();
            return true;
        }

        float now = Time.realtimeSinceStartup;
        if (pendingCoarseZone != measuredZone ||
            pendingCoarseZoneRealtime < 0f ||
            now - pendingCoarseZoneRealtime > Mathf.Max(1f, crossZoneConfirmationSeconds))
        {
            pendingCoarseZone = measuredZone;
            pendingCoarseZoneSamples = 1;
            pendingCoarseZoneRealtime = now;
            return false;
        }

        pendingCoarseZoneSamples++;
        pendingCoarseZoneRealtime = now;
        if (pendingCoarseZoneSamples < Mathf.Max(2, crossZoneRequiredSamples))
        {
            return false;
        }

        ResetPendingCoarseZone();
        return true;
    }

    private int GetCoarseZoneIndex(Vector2 position)
    {
        if (mapData == null || mapData.mapSize.x <= 0f || mapData.mapSize.y <= 0f)
        {
            return -1;
        }

        int columns = Mathf.Max(2, coarseZoneColumns);
        int rows = Mathf.Max(2, coarseZoneRows);
        int column = Mathf.Clamp(
            Mathf.FloorToInt(position.x / mapData.mapSize.x * columns),
            0,
            columns - 1);
        int row = Mathf.Clamp(
            Mathf.FloorToInt(position.y / mapData.mapSize.y * rows),
            0,
            rows - 1);
        return row * columns + column;
    }

    private void ResetPendingCoarseZone()
    {
        pendingCoarseZone = -1;
        pendingCoarseZoneSamples = 0;
        pendingCoarseZoneRealtime = -1f;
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
        AppendDiagnosticFrame(estimate);
    }

    public string GetDiagnosticLogPath()
    {
        EnsureDiagnosticLogFileName();
        return Path.Combine(Application.persistentDataPath, diagnosticLogFileName);
    }

    private void AppendDiagnosticFrame(BeaconLocalizationEstimate estimate)
    {
        if (!writeLocalizationDiagnosticLog || !Application.isPlaying)
        {
            pendingDiagnosticRawPayload = string.Empty;
            return;
        }

        try
        {
            Camera camera = Camera.main;
            LocalizationDiagnosticFrame frame = new LocalizationDiagnosticFrame
            {
                utcTimestamp = DateTime.UtcNow.ToString("O"),
                realtimeSeconds = Time.realtimeSinceStartup,
                rawPayload = pendingDiagnosticRawPayload,
                estimate = estimate,
                fingerprint = lastFingerprintEstimate,
                hasLocalizedPosition = userPoseProvider != null && userPoseProvider.HasLocalizedPosition,
                mapPosition = userPoseProvider != null ? userPoseProvider.CurrentMapPosition : estimate.mapPosition,
                localizationConfidence = userPoseProvider != null ? userPoseProvider.localizationConfidence : estimate.confidence,
                localizationSource = userPoseProvider != null ? userPoseProvider.lastLocalizationSource : estimate.source,
                headingDegrees = userPoseProvider != null ? userPoseProvider.GetCurrentHeadingDegrees() : 0f,
                headingAccuracyDegrees = userPoseProvider != null ? userPoseProvider.headingAccuracyDegrees : -1f,
                headingSource = userPoseProvider != null ? userPoseProvider.headingSource : string.Empty,
                mapHeadingReferenceLocked = userPoseProvider != null && userPoseProvider.IsMapHeadingReferenceLocked,
                hasGyroscopeHeading = userPoseProvider != null && userPoseProvider.HasGyroscopeHeadingSample,
                rawGyroscopeHeadingDegrees = userPoseProvider != null ? userPoseProvider.RawGyroscopeHeadingDegrees : 0f,
                hasCameraHeading = userPoseProvider != null && userPoseProvider.HasCameraHeadingSample,
                rawCameraHeadingDegrees = userPoseProvider != null ? userPoseProvider.RawCameraHeadingDegrees : 0f,
                hasCompassHeading = userPoseProvider != null && userPoseProvider.HasCompassHeadingSample,
                rawCompassHeadingDegrees = userPoseProvider != null ? userPoseProvider.RawCompassHeadingDegrees : 0f,
                referenceToCompassOffsetDegrees = userPoseProvider != null
                    ? userPoseProvider.ReferenceToCompassOffsetDegrees
                    : 0f,
                trackingWorldToMapYawOffsetDegrees = userPoseProvider != null
                    ? userPoseProvider.TrackingWorldToMapYawOffsetDegrees
                    : 0f,
                visualMotionSpeedMetersPerSecond = userPoseProvider != null
                    ? userPoseProvider.VisualMotionSpeedMetersPerSecond
                    : 0f,
                visualStationary = userPoseProvider != null && userPoseProvider.IsVisualPositionStationary,
                cameraWorldPosition = camera != null ? camera.transform.position : Vector3.zero,
                cameraWorldEulerAngles = camera != null ? camera.transform.eulerAngles : Vector3.zero
            };
            File.AppendAllText(GetDiagnosticLogPath(), JsonUtility.ToJson(frame) + Environment.NewLine);
            DiagnosticFrameCaptured?.Invoke(frame);
            QueueDiagnosticUpload(frame);
        }
        catch (Exception exception)
        {
            writeLocalizationDiagnosticLog = false;
            Debug.LogWarning("Localization diagnostic logging was disabled: " + exception.Message);
        }
        finally
        {
            pendingDiagnosticRawPayload = string.Empty;
        }
    }

    private void EnsureDiagnosticLogFileName()
    {
        if (string.IsNullOrWhiteSpace(diagnosticLogFileName))
        {
            diagnosticLogFileName = "localization_diagnostic_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".jsonl";
        }
    }

    private void QueueDiagnosticUpload(LocalizationDiagnosticFrame frame)
    {
        if (!autoUploadLocalizationDiagnostics)
        {
            return;
        }

        pendingDiagnosticFrames.Add(frame);
        if (pendingDiagnosticFrames.Count > 600)
        {
            pendingDiagnosticFrames.RemoveRange(0, pendingDiagnosticFrames.Count - 600);
        }

        TryStartDiagnosticUpload();
    }

    private void TryStartDiagnosticUpload()
    {
        if (!autoUploadLocalizationDiagnostics ||
            diagnosticUploadInProgress ||
            pendingDiagnosticFrames.Count == 0 ||
            Time.realtimeSinceStartup < nextDiagnosticUploadRealtime)
        {
            return;
        }

        bool batchIsFull = pendingDiagnosticFrames.Count >= Mathf.Max(4, diagnosticUploadBatchSize);
        bool partialBatchWaitedLongEnough =
            lastEstimateRealtime >= 0f &&
            Time.realtimeSinceStartup - lastEstimateRealtime >= Mathf.Max(1f, diagnosticUploadRetrySeconds);
        if (batchIsFull || partialBatchWaitedLongEnough)
        {
            StartCoroutine(UploadDiagnosticBatch());
        }
    }

    private System.Collections.IEnumerator UploadDiagnosticBatch()
    {
        string url = Application.isEditor ? editorDiagnosticUploadUrl : deviceDiagnosticUploadUrl;
        if (string.IsNullOrWhiteSpace(url) || pendingDiagnosticFrames.Count == 0)
        {
            yield break;
        }

        diagnosticUploadInProgress = true;
        int count = Mathf.Min(pendingDiagnosticFrames.Count, Mathf.Max(4, diagnosticUploadBatchSize));
        LocalizationDiagnosticFrame[] frames = pendingDiagnosticFrames.Take(count).ToArray();
        if (string.IsNullOrWhiteSpace(diagnosticUploadSessionId))
        {
            diagnosticUploadSessionId = "diagnostic_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
        }

        LocalizationDiagnosticBatch batch = new LocalizationDiagnosticBatch
        {
            sessionId = diagnosticUploadSessionId,
            deviceModel = SystemInfo.deviceModel,
            platform = Application.platform.ToString(),
            frames = frames
        };
        string json = JsonUtility.ToJson(batch);
        bool uploaded = false;
        using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = Mathf.Max(5, diagnosticUploadTimeoutSeconds);
            request.SetRequestHeader("Content-Type", "application/json");
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success)
            {
                pendingDiagnosticFrames.RemoveRange(0, count);
                uploaded = true;
                lastDiagnosticUploadStatus =
                    $"Uploaded {count} localization frames at {DateTime.Now:HH:mm:ss}.";
            }
            else
            {
                lastDiagnosticUploadStatus =
                    $"Upload failed at {DateTime.Now:HH:mm:ss}: {request.error}";
            }
        }

        diagnosticUploadInProgress = false;
        nextDiagnosticUploadRealtime = Time.realtimeSinceStartup +
            (uploaded ? 0.1f : Mathf.Max(1f, diagnosticUploadRetrySeconds));
        if (uploaded && pendingDiagnosticFrames.Count > 0)
        {
            TryStartDiagnosticUpload();
        }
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

    private static float EstimateDistanceMeters(float rssi, BeaconAnchorDefinition anchor)
    {
        if (rssi >= 0f || anchor == null)
        {
            return 30f;
        }

        float referenceRssi = anchor.referenceRssiAtOneMeter < 0f ? anchor.referenceRssiAtOneMeter : -59f;
        float exponent = Mathf.Clamp(anchor.pathLossExponent, 1.2f, 4f);
        float spatialDistance = Mathf.Pow(10f, (referenceRssi - rssi) / (10f * exponent));
        float verticalSeparation = Mathf.Max(0f, anchor.verticalSeparationMeters);
        float horizontalDistance = verticalSeparation > 0f
            ? Mathf.Sqrt(Mathf.Max(0.04f, spatialDistance * spatialDistance - verticalSeparation * verticalSeparation))
            : spatialDistance;
        return Mathf.Clamp(horizontalDistance, 0.2f, 30f);
    }

    private bool TrySolveMapConstrainedPosition(
        IReadOnlyList<BeaconRangeObservation> observations,
        bool relaxMovementPrior,
        out Vector2 position,
        out float fitQuality)
    {
        position = Vector2.zero;
        fitQuality = 0f;
        EnsureMapConstraintPathfinding();
        if (mapData == null || mapConstraintPathfinding == null || observations == null || observations.Count < 2)
        {
            return false;
        }

        EnsureWalkableMapCandidates();
        if (walkableMapCandidates.Count == 0)
        {
            return false;
        }

        List<BeaconMapCandidate> bestCandidates = new List<BeaconMapCandidate>(8);
        bool hasPrevious = TryGetPriorPosition(out Vector2 previousPosition);
        float elapsed = lastEstimateRealtime >= 0f
            ? Mathf.Clamp(Time.realtimeSinceStartup - lastEstimateRealtime, 0.2f, 2f)
            : 1f;

        foreach (Vector2 candidate in walkableMapCandidates)
        {
            float cost = CalculateRangeFitCost(candidate, observations);
            if (hasPrevious)
            {
                float movement = Vector2.Distance(previousPosition, candidate);
                float plausibleMovement = 0.5f + elapsed * 1.8f;
                float excessMovement = Mathf.Max(0f, movement - plausibleMovement);
                float movementPenalty = relaxMovementPrior ? 0.08f : 0.35f;
                cost += excessMovement * excessMovement * movementPenalty;
                cost += Mathf.Min(movement, 3f) * (relaxMovementPrior ? 0.005f : 0.02f);
            }

            AddBestCandidate(bestCandidates, new BeaconMapCandidate { position = candidate, cost = cost }, 8);
        }

        if (bestCandidates.Count == 0)
        {
            return false;
        }

        float bestCost = bestCandidates[0].cost;
        float totalWeight = 0f;
        Vector2 weightedPosition = Vector2.zero;
        foreach (BeaconMapCandidate candidate in bestCandidates)
        {
            float weight = Mathf.Exp(-(candidate.cost - bestCost) / 0.4f);
            totalWeight += weight;
            weightedPosition += candidate.position * weight;
        }

        position = totalWeight > 0.0001f ? weightedPosition / totalWeight : bestCandidates[0].position;
        fitQuality = Mathf.Clamp01(1f / (1f + Mathf.Sqrt(Mathf.Max(0f, bestCost))));
        return true;
    }

    private static float CalculateRangeFitCost(Vector2 candidate, IReadOnlyList<BeaconRangeObservation> observations)
    {
        float weightedCost = 0f;
        float totalReliability = 0f;
        foreach (BeaconRangeObservation observation in observations)
        {
            float actualDistance = Vector2.Distance(candidate, observation.anchorPosition);
            float residualScale = Mathf.Max(0.9f, observation.estimatedDistanceMeters * 0.35f);
            float normalizedResidual = Mathf.Abs(actualDistance - observation.estimatedDistanceMeters) / residualScale;
            float huber = normalizedResidual <= 1f
                ? 0.5f * normalizedResidual * normalizedResidual
                : normalizedResidual - 0.5f;
            float distanceWeight = 1f / (1f + observation.estimatedDistanceMeters * 0.35f);
            float reliability = Mathf.Max(0.05f, observation.reliability * distanceWeight);
            weightedCost += huber * reliability;
            totalReliability += reliability;
        }

        return weightedCost / Mathf.Max(0.05f, totalReliability);
    }

    private static List<BeaconRangeObservation> SelectSolverObservations(IReadOnlyList<BeaconRangeObservation> observations)
    {
        List<BeaconRangeObservation> nearby = observations
            .Where(observation => observation.estimatedDistanceMeters <= 5f && observation.reliability >= 0.08f)
            .Take(4)
            .ToList();
        if (nearby.Count >= 3)
        {
            return nearby;
        }

        return observations.Take(Mathf.Min(4, observations.Count)).ToList();
    }

    private static void AddBestCandidate(List<BeaconMapCandidate> candidates, BeaconMapCandidate candidate, int capacity)
    {
        int insertIndex = candidates.FindIndex(existing => candidate.cost < existing.cost);
        if (insertIndex < 0)
        {
            if (candidates.Count < capacity)
            {
                candidates.Add(candidate);
            }
            return;
        }

        candidates.Insert(insertIndex, candidate);
        if (candidates.Count > capacity)
        {
            candidates.RemoveAt(candidates.Count - 1);
        }
    }

    private Vector2 ConstrainToWalkable(Vector2 position)
    {
        EnsureMapConstraintPathfinding();
        if (mapConstraintPathfinding == null || mapConstraintPathfinding.IsMapPositionWalkable(position))
        {
            return position;
        }

        return mapConstraintPathfinding.TryProjectToNearestWalkablePosition(position, out Vector2 walkable)
            ? walkable
            : position;
    }

    private void EnsureMapConstraintPathfinding()
    {
        EnsureMapData();
        if (mapConstraintPathfinding == null && mapData != null)
        {
            mapConstraintPathfinding = new PathfindingService(mapData);
        }
    }

    private void EnsureWalkableMapCandidates()
    {
        EnsureMapConstraintPathfinding();
        float desiredCellSize = mapData != null ? Mathf.Clamp(mapData.gridCellSize, 0.25f, 0.5f) : 0f;
        if (walkableMapCandidates.Count == 0 || Mathf.Abs(mapCandidateCellSize - desiredCellSize) > 0.001f)
        {
            RebuildWalkableMapCandidates();
        }
    }

    private void RebuildWalkableMapCandidates()
    {
        walkableMapCandidates.Clear();
        EnsureMapConstraintPathfinding();
        if (mapData == null || mapConstraintPathfinding == null)
        {
            return;
        }

        mapCandidateCellSize = Mathf.Clamp(mapData.gridCellSize, 0.25f, 0.5f);
        int columns = Mathf.Max(1, Mathf.CeilToInt(mapData.mapSize.x / mapCandidateCellSize));
        int rows = Mathf.Max(1, Mathf.CeilToInt(mapData.mapSize.y / mapCandidateCellSize));
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                Vector2 candidate = new Vector2(
                    Mathf.Min(mapData.mapSize.x, (x + 0.5f) * mapCandidateCellSize),
                    Mathf.Min(mapData.mapSize.y, (y + 0.5f) * mapCandidateCellSize));
                if (mapConstraintPathfinding.IsMapPositionWalkable(candidate))
                {
                    walkableMapCandidates.Add(candidate);
                }
            }
        }
    }

    private bool TryGetPriorPosition(out Vector2 position)
    {
        if (userPoseProvider != null && userPoseProvider.HasLocalizedPosition &&
            userPoseProvider.localizationConfidence > staleConfidence &&
            IsCurrentBeaconSource(userPoseProvider.lastLocalizationSource))
        {
            position = userPoseProvider.CurrentMapPosition;
            return true;
        }

        if (lastEstimate.hasMapPosition && IsCurrentBeaconSource(lastEstimate.source))
        {
            position = lastEstimate.mapPosition;
            return true;
        }

        position = Vector2.zero;
        return false;
    }

    private bool ConfirmLargeCorrection(Vector2 candidate)
    {
        float now = Time.realtimeSinceStartup;
        bool expired = pendingLargeCorrectionRealtime < 0f || now - pendingLargeCorrectionRealtime > 3f;
        bool disagrees = !expired && Vector2.Distance(pendingLargeCorrection, candidate) > largeCorrectionAgreementMeters;
        if (expired || disagrees)
        {
            pendingLargeCorrection = candidate;
            pendingLargeCorrectionSamples = 1;
        }
        else
        {
            pendingLargeCorrection = Vector2.Lerp(pendingLargeCorrection, candidate, 0.35f);
            pendingLargeCorrectionSamples++;
        }

        pendingLargeCorrectionRealtime = now;
        return pendingLargeCorrectionSamples >= Mathf.Max(2, largeCorrectionRequiredSamples);
    }

    private void ResetPendingLargeCorrection()
    {
        pendingLargeCorrection = Vector2.zero;
        pendingLargeCorrectionSamples = 0;
        pendingLargeCorrectionRealtime = -1f;
    }

    private static float EstimateConfidence(int anchorCount, float nearestDistanceMeters, float fitQuality, bool closeBeaconLock)
    {
        float anchorFactor = Mathf.Clamp01((anchorCount - 1f) / 2f);
        float signalFactor = 1f - Mathf.InverseLerp(0.6f, 10f, nearestDistanceMeters);
        float confidence = 0.22f + anchorFactor * 0.28f + signalFactor * 0.24f + Mathf.Clamp01(fitQuality) * 0.26f;
        return closeBeaconLock ? Mathf.Max(0.76f, confidence) : Mathf.Clamp01(confidence);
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

    private struct BeaconRangeObservation
    {
        public BeaconSignalReading reading;
        public BeaconAnchorDefinition anchor;
        public Vector2 anchorPosition;
        public float estimatedDistanceMeters;
        public float reliability;
        public float proximityReliability;
        public int sampleCount;
        public float rssiSpread;
    }

    private struct BeaconMapCandidate
    {
        public Vector2 position;
        public float cost;
    }

    private struct TemporalPositionCandidate
    {
        public Vector2 position;
        public float quality;
        public float realtime;
    }

    private void UpdateSmoothedReadings(IReadOnlyList<BeaconSignalReading> readings)
    {
        float now = Time.realtimeSinceStartup;
        foreach (BeaconSignalReading reading in readings)
        {
            if (reading.rssi >= 0f || reading.rssi < -115f)
            {
                continue;
            }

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
                smoothed.AddRssiSample(reading.rssi);
                bool consistentShift = smoothed.TryGetConsistentRecentShift(out float shiftedRssi);
                float targetRssi = consistentShift ? shiftedRssi : smoothed.GetMedianRssi();
                float jump = Mathf.Abs(targetRssi - smoothed.smoothedRssi);
                float adaptiveAlpha = consistentShift
                    ? Mathf.Max(alpha, 0.72f)
                    : jump >= 10f ? Mathf.Min(alpha, 0.18f) : alpha;
                smoothed.smoothedRssi = Mathf.Lerp(smoothed.smoothedRssi, targetRssi, adaptiveAlpha);
                if (reading.distanceMeters > 0.05f)
                {
                    smoothed.smoothedDistanceMeters = smoothed.smoothedDistanceMeters > 0.05f
                        ? Mathf.Lerp(smoothed.smoothedDistanceMeters, reading.distanceMeters, alpha)
                        : reading.distanceMeters;
                }

                smoothed.confidence = Mathf.Lerp(smoothed.confidence, reading.confidence, alpha);
                smoothed.lastSeenRealtime = now;
            }

            if (smoothed.recentRssiSamples.Count == 0)
            {
                smoothed.AddRssiSample(reading.rssi);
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

    private class SmoothedBeaconReading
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
        public readonly List<float> recentRssiSamples = new List<float>(5);
        public int SampleCount => recentRssiSamples.Count;

        public void AddRssiSample(float rssi)
        {
            recentRssiSamples.Add(rssi);
            while (recentRssiSamples.Count > 5)
            {
                recentRssiSamples.RemoveAt(0);
            }
        }

        public float GetMedianRssi()
        {
            if (recentRssiSamples.Count == 0)
            {
                return smoothedRssi;
            }

            float[] sorted = recentRssiSamples.OrderBy(value => value).ToArray();
            return sorted[sorted.Length / 2];
        }

        public float GetRssiSpread()
        {
            if (recentRssiSamples.Count < 3)
            {
                return 0f;
            }

            float[] sorted = recentRssiSamples.OrderBy(value => value).ToArray();
            return sorted.Length >= 5
                ? sorted[sorted.Length - 2] - sorted[1]
                : sorted[sorted.Length - 1] - sorted[0];
        }

        public bool TryGetConsistentRecentShift(out float shiftedRssi)
        {
            shiftedRssi = smoothedRssi;
            if (recentRssiSamples.Count < 3)
            {
                return false;
            }

            float latest = recentRssiSamples[recentRssiSamples.Count - 1];
            float previous = recentRssiSamples[recentRssiSamples.Count - 2];
            float beforePrevious = recentRssiSamples[recentRssiSamples.Count - 3];
            float recentSpread = Mathf.Max(latest, Mathf.Max(previous, beforePrevious)) -
                Mathf.Min(latest, Mathf.Min(previous, beforePrevious));
            float recentMean = (latest + previous + beforePrevious) / 3f;
            if (recentSpread > 6f || Mathf.Abs(recentMean - smoothedRssi) < 4.5f)
            {
                return false;
            }

            shiftedRssi = recentMean;
            return true;
        }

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
public class LocalizationDiagnosticFrame
{
    public string utcTimestamp;
    public float realtimeSeconds;
    public string rawPayload;
    public BeaconLocalizationEstimate estimate;
    public BeaconFingerprintEstimate fingerprint;
    public bool hasLocalizedPosition;
    public Vector2 mapPosition;
    public float localizationConfidence;
    public string localizationSource;
    public float headingDegrees;
    public float headingAccuracyDegrees;
    public string headingSource;
    public bool mapHeadingReferenceLocked;
    public bool hasGyroscopeHeading;
    public float rawGyroscopeHeadingDegrees;
    public bool hasCameraHeading;
    public float rawCameraHeadingDegrees;
    public bool hasCompassHeading;
    public float rawCompassHeadingDegrees;
    public float referenceToCompassOffsetDegrees;
    public float trackingWorldToMapYawOffsetDegrees;
    public float visualMotionSpeedMetersPerSecond;
    public bool visualStationary;
    public Vector3 cameraWorldPosition;
    public Vector3 cameraWorldEulerAngles;
}

[Serializable]
public class LocalizationDiagnosticBatch
{
    public string sessionId;
    public string deviceModel;
    public string platform;
    public LocalizationDiagnosticFrame[] frames;
}

[Serializable]
public class BeaconAnchorDefinition
{
    public string beaconId;
    public string nodeId;
    public string displayNameEN;
    public string displayNameCN;
    public float referenceRssiAtOneMeter = -59f;
    public float pathLossExponent = 2.2f;
    [Range(0f, 1f)] public float signalReliability = 1f;
    [Range(0f, 1f)] public float proximityReliability = 1f;
    [Min(0f)] public float verticalSeparationMeters;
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
    public float referenceRssiAtOneMeter = -59f;
    public float pathLossExponent = 2.2f;
    [Range(0f, 1f)] public float signalReliability = 1f;
    [Range(0f, 1f)] public float proximityReliability = 1f;
    public float verticalSeparationMeters;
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
