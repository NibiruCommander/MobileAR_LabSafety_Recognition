from app.localization_diagnostics_analysis import analyze_diagnostic_frames


def test_diagnostic_analysis_dedicated_metrics_do_not_claim_ground_truth():
    frames = [
        {
            "sessionId": "diagnostic_test",
            "realtimeSeconds": 1.0,
            "mapPosition": {"x": 1.0, "y": 1.0},
            "cameraWorldPosition": {"x": 0.0, "z": 0.0},
            "cameraWorldEulerAngles": {"y": 10.0},
            "headingDegrees": 20.0,
            "localizationSource": "test",
            "fingerprint": {"nearestReferencePointId": "A"},
        },
        {
            "sessionId": "diagnostic_test",
            "realtimeSeconds": 2.0,
            "mapPosition": {"x": 3.5, "y": 1.0},
            "cameraWorldPosition": {"x": 0.01, "z": 0.0},
            "cameraWorldEulerAngles": {"y": 11.0},
            "headingDegrees": 21.0,
            "localizationSource": "test",
            "fingerprint": {
                "nearestReferencePointId": "validation_same_session_P01"
            },
        },
    ]
    report = analyze_diagnostic_frames(frames)
    assert report["hasGroundTruth"] is False
    assert report["mapMotion"]["teleportCount"] == 1
    assert report["fingerprint"]["referenceSwitchCount"] == 1
    assert report["fingerprint"]["validationContaminationDetected"] is True
    assert report["fingerprint"]["validationDerivedReferenceMatchCount"] == 1
    assert report["cameraStationaryMapMotion"]["pathLengthMeters"] == 2.5
