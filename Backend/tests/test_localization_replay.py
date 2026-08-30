import json

from app.localization_replay import (
    BoundedBleCorrectionEstimator,
    Fingerprint,
    FingerprintEstimator,
    Prediction,
    RobustHybridEstimator,
    WalkabilityProjector,
    _validation_evidence_quality,
    _visual_inertial_anchor_replay,
    aggregate_fingerprints_by_position,
    build_benchmark_report,
    parse_beacon_payload,
)


def test_parse_beacon_payload_uses_identified_negative_rssi():
    payload = json.dumps(
        {
            "readings": [
                {"minor": 10, "rssi": -65},
                {"minor": 11, "rssi": 0},
                {"minor": 0, "rssi": -70},
            ]
        }
    )
    assert parse_beacon_payload(payload) == {10: -65.0}


def test_fingerprint_estimator_removes_common_device_bias():
    fingerprints = [
        Fingerprint(
            fingerprint_id="left",
            x=1.0,
            y=2.0,
            signals={1: -60.0, 2: -70.0, 3: -80.0},
            deviations={1: 3.0, 2: 3.0, 3: 3.0},
        ),
        Fingerprint(
            fingerprint_id="right",
            x=9.0,
            y=2.0,
            signals={1: -80.0, 2: -70.0, 3: -60.0},
            deviations={1: 3.0, 2: 3.0, 3: 3.0},
        ),
    ]
    estimate = FingerprintEstimator(
        fingerprints,
        neighbor_count=1,
        minimum_matches=3,
    ).estimate({1: -66.0, 2: -76.0, 3: -86.0})
    assert estimate is not None
    assert (estimate.x, estimate.y) == (1.0, 2.0)


def test_orientation_aggregation_merges_only_same_training_position():
    fingerprints = [
        Fingerprint(
            fingerprint_id="north",
            x=2.0,
            y=3.0,
            signals={1: -60.0, 2: -75.0},
            deviations={1: 3.0, 2: 4.0},
        ),
        Fingerprint(
            fingerprint_id="south",
            x=2.0,
            y=3.0,
            signals={1: -70.0, 2: -73.0},
            deviations={1: 3.0, 2: 4.0},
        ),
        Fingerprint(
            fingerprint_id="other",
            x=8.0,
            y=3.0,
            signals={1: -82.0, 2: -61.0},
            deviations={1: 3.0, 2: 4.0},
        ),
    ]
    aggregated = aggregate_fingerprints_by_position(fingerprints)
    assert len(aggregated) == 2
    merged = next(point for point in aggregated if point.x == 2.0)
    assert merged.signals[1] == -65.0
    assert merged.deviations[1] >= 7.0


def test_walkability_projection_moves_estimate_out_of_obstacle():
    map_payload = {
        "mapSize": {"width": 10.0, "height": 8.0},
        "walkability": {
            "humanClearanceRadius": 0.25,
            "gridCellSize": 0.25,
        },
        "obstacles": [
            {"x": 4.0, "y": 3.0, "width": 2.0, "height": 2.0}
        ],
    }
    projector = WalkabilityProjector(map_payload)
    assert projector.is_walkable(5.0, 4.0) is False
    projected = projector.project(5.0, 4.0)
    assert projector.is_walkable(*projected) is True
    assert projected != (5.0, 4.0)


def test_bounded_ble_correction_cannot_teleport_two_meters_per_update():
    class FixedEstimator:
        def __init__(self):
            self.calls = 0

        def reset(self):
            self.calls = 0

        def estimate(self, timestamp, observed):
            del timestamp, observed
            self.calls += 1
            return Prediction(
                x=0.0 if self.calls == 1 else 20.0,
                y=0.0,
                confidence=1.0,
                source="fixed",
            )

    estimator = BoundedBleCorrectionEstimator(FixedEstimator())
    first = estimator.estimate(0.0, {})
    second = estimator.estimate(1.0, {})

    assert first is not None and second is not None
    assert 0.0 < second.x - first.x < 2.0


def test_report_keeps_validation_out_of_training():
    map_payload = {
        "mapSize": {"measuredWidth": 10.0, "height": 8.0},
        "beaconAnchors": [
            {
                "minor": 1,
                "mapX": 1.0,
                "mapY": 1.0,
                "signalReliability": 1.0,
                "hasMapPosition": True,
            },
            {
                "minor": 2,
                "mapX": 9.0,
                "mapY": 1.0,
                "signalReliability": 1.0,
                "hasMapPosition": True,
            },
        ],
        "beaconFingerprints": [
            {
                "id": "training-only",
                "mapX": 1.0,
                "mapY": 1.0,
                "signals": [
                    {"minor": 1, "meanRssi": -60.0, "standardDeviation": 3.0},
                    {"minor": 2, "meanRssi": -80.0, "standardDeviation": 3.0},
                ],
            },
            {
                "id": "validation_leak",
                "datasetRole": "validation_only",
                "sourceValidationSessionId": "same-validation",
                "mapX": 9.0,
                "mapY": 1.0,
                "signals": [
                    {"minor": 1, "meanRssi": -80.0, "standardDeviation": 3.0},
                    {"minor": 2, "meanRssi": -60.0, "standardDeviation": 3.0},
                ],
            }
        ],
    }
    sample = {
        "sessionElapsedSeconds": 1.0,
        "hasEstimatedPosition": True,
        "estimatedMapX": 2.0,
        "estimatedMapY": 1.0,
        "headingDegrees": 0.0,
        "headingErrorDegrees": 0.0,
        "headingSource": "test",
        "rawBeaconPayload": json.dumps(
            {"readings": [{"minor": 1, "rssi": -60}, {"minor": 2, "rssi": -80}]}
        ),
    }
    validation = {
        "_sourcePath": "validation.json",
        "_recordedJumpCount": 0,
        "checkpoints": [
            {
                "checkpointId": "P01",
                "groundTruthMapX": 1.0,
                "groundTruthMapY": 1.0,
                "expectedHeadingDegrees": 0.0,
                "samples": [sample],
            }
        ],
        "routeSamples": [sample],
        "summary": {},
    }
    report = build_benchmark_report(map_payload, validation)
    assert report["dataSplit"]["trainingFingerprintCount"] == 1
    assert report["dataSplit"]["validationSamplesUsedForTraining"] == 0
    assert report["dataSplit"]["validationDerivedFingerprintCountExcluded"] == 1
    assert report["dataSplit"]["leakageDetected"] is True
    assert set(report["candidates"]) == {
        "robustHybridBle",
        "orientationRobustZoneFingerprint",
        "mapConstrainedZoneFingerprint",
        "temporalZoneConsensusBleOnly",
        "trainingSelectedBoundedBleCorrection",
    }
    assert (
        "Validation coordinates are not read"
        in report["trainingOnlyHyperparameterSelection"]["method"]
    )


def test_visual_inertial_replay_uses_only_first_truth_as_anchor():
    def sample(timestamp, camera_z):
        return {
            "sessionElapsedSeconds": timestamp,
            "elapsedSeconds": 0.0,
            "hasCameraHeading": True,
            "rawCameraHeadingDegrees": 0.0,
            "cameraWorldX": 0.0,
            "cameraWorldZ": camera_z,
            "trackingWorldToMapYawOffsetDegrees": 0.0,
        }

    first = sample(0.0, 0.0)
    second = sample(1.0, 1.0)
    third = sample(2.0, 2.0)
    validation = {
        "checkpoints": [
            {
                "checkpointId": "P01",
                "groundTruthMapX": 1.0,
                "groundTruthMapY": 1.0,
                "expectedHeadingDegrees": -1.0,
                "samples": [first],
            },
            {
                "checkpointId": "P02",
                "groundTruthMapX": 1.0,
                "groundTruthMapY": 2.0,
                "expectedHeadingDegrees": 0.0,
                "samples": [second],
            },
            {
                "checkpointId": "P03",
                "groundTruthMapX": 1.0,
                "groundTruthMapY": 3.0,
                "expectedHeadingDegrees": 0.0,
                "samples": [third],
            },
        ],
        "routeSamples": [first, second, third],
    }

    replay = _visual_inertial_anchor_replay(
        validation,
        width=10.0,
        height=8.0,
    )

    assert replay["available"] is True
    assert replay["anchorCheckpointId"] == "P01"
    assert replay["usesOnlyFirstGroundTruthAsAnchor"] is True
    assert replay["evaluationGroundTruthUsedForEstimation"] is False
    assert replay["checkpointMetrics"]["sampleCount"] == 2
    assert replay["checkpointMetrics"]["maximumErrorMeters"] == 0.0
    assert replay["continuityMetrics"]["jumpCount"] == 0
    assert replay["headingMetrics"]["meanAbsoluteErrorDegrees"] == 0.0


def test_visual_inertial_replay_rejects_missing_camera_pose():
    replay = _visual_inertial_anchor_replay(
        {
            "checkpoints": [
                {
                    "checkpointId": "P01",
                    "groundTruthMapX": 1.0,
                    "groundTruthMapY": 1.0,
                    "samples": [{"sessionElapsedSeconds": 0.0}],
                }
            ],
            "routeSamples": [{"sessionElapsedSeconds": 0.0}],
        },
        width=10.0,
        height=8.0,
    )

    assert replay["available"] is False
    assert replay["routeCameraPoseCoverage"] == 0.0


def test_evidence_quality_separates_ble_baseline_from_fusion_validation():
    payload = json.dumps({"readings": [{"minor": 1, "rssi": -65}]})
    checkpoints = []
    route_samples = []
    for checkpoint_index in range(8):
        samples = []
        for sample_index in range(8):
            sample = {
                "sessionElapsedSeconds": checkpoint_index * 10 + sample_index,
                "rawBeaconPayload": payload,
                "hasGyroscopeHeading": False,
                "hasCameraHeading": False,
                "hasCompassHeading": False,
            }
            samples.append(sample)
            route_samples.append(sample)
        checkpoints.append(
            {
                "checkpointId": f"P{checkpoint_index + 1:02}",
                "groundTruthMapX": float(checkpoint_index),
                "groundTruthMapY": 1.0,
                "expectedHeadingDegrees": (
                    -1.0 if checkpoint_index == 0 else 90.0
                ),
                "samples": samples,
            }
        )

    quality = _validation_evidence_quality(
        {"checkpoints": checkpoints, "routeSamples": route_samples}
    )

    assert quality["bleBenchmarkReady"] is True
    assert quality["fusionBenchmarkReady"] is False
    assert quality["headingBenchmarkReady"] is False
    assert quality["rawBleCoverage"] == 1.0
    assert "camera_pose_coverage_below_80_percent" in quality["flags"]


def test_evidence_quality_accepts_complete_fusion_sensor_stream():
    payload = json.dumps({"readings": [{"minor": 1, "rssi": -65}]})
    checkpoints = []
    route_samples = []
    for checkpoint_index in range(8):
        samples = []
        for sample_index in range(10):
            sample = {
                "sessionElapsedSeconds": checkpoint_index * 12 + sample_index,
                "rawBeaconPayload": payload,
                "hasGyroscopeHeading": True,
                "hasCameraHeading": True,
                "hasCompassHeading": True,
            }
            samples.append(sample)
            route_samples.append(sample)
        checkpoints.append(
            {
                "checkpointId": f"P{checkpoint_index + 1:02}",
                "groundTruthMapX": float(checkpoint_index),
                "groundTruthMapY": 1.0,
                "expectedHeadingDegrees": (
                    -1.0 if checkpoint_index == 0 else 90.0
                ),
                "samples": samples,
            }
        )

    quality = _validation_evidence_quality(
        {"checkpoints": checkpoints, "routeSamples": route_samples}
    )

    assert quality["bleBenchmarkReady"] is True
    assert quality["fusionBenchmarkReady"] is True
    assert quality["headingBenchmarkReady"] is True
    assert quality["flags"] == []
