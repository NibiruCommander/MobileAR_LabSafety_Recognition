from __future__ import annotations

import json

from fastapi.testclient import TestClient

from app.main import app
from app import localization


def calibration_payload(accepted: bool = True) -> dict:
    signals = []
    for index in range(6):
        signals.append(
            {
                "beaconId": f"01122334-4556-6778-899a-abbccddeeff0-1800-{1286 + index}",
                "uuid": "01122334-4556-6778-899A-ABBCCDDEEFF0",
                "major": 1800,
                "minor": 1286 + index,
                "meanRssi": -60.0 - index,
                "medianRssi": -60.0 - index,
                "standardDeviation": 3.0,
                "sampleCount": 30,
                "rawRssi": [-59.0 - index, -60.0 - index, -61.0 - index],
            }
        )
    return {
        "sessionId": "fp_x0800_y0495_h090_20260722_120000",
        "mapId": "lab_001_main_lab",
        "referencePointId": "fp_x0800_y0495_h090_20260722_120000",
        "displayName": "Field sample (8.00, 4.95) heading 90",
        "mapX": 8.0,
        "mapY": 4.95,
        "headingDegrees": 90.0,
        "platform": "IPhonePlayer",
        "deviceModel": "iPhone",
        "startedAtUtc": "2026-07-22T12:00:00Z",
        "completedAtUtc": "2026-07-22T12:00:30Z",
        "durationSeconds": 30.0,
        "frameCount": 30,
        "signals": signals,
        "quality": {
            "accepted": accepted,
            "expectedBeaconCount": 6,
            "coveredBeaconCount": 6,
            "stableBeaconCount": 6,
            "issueSummary": "" if accepted else "only 2 stable beacons",
        },
    }


def test_accepted_calibration_is_saved_and_imported(tmp_path, monkeypatch):
    calibration_dir = tmp_path / "sessions"
    map_path = tmp_path / "map.json"
    map_path.write_text('{"beaconFingerprints": []}', encoding="utf-8")
    monkeypatch.setattr(localization, "ENABLE_CALIBRATION", True)
    monkeypatch.setattr(localization, "ENABLE_AUTO_IMPORT_CALIBRATION", True)
    monkeypatch.setattr(localization, "CALIBRATION_DIR", calibration_dir)
    monkeypatch.setattr(localization, "MAP_JSON_PATH", map_path)

    response = TestClient(app).post("/api/v1/localization/calibration-sessions", json=calibration_payload())
    assert response.status_code == 200
    assert response.json()["imported"] is True
    assert len(list(calibration_dir.glob("*.json"))) == 1
    imported = json.loads(map_path.read_text(encoding="utf-8"))
    assert len(imported["beaconFingerprints"]) == 1
    assert imported["beaconFingerprints"][0]["mapX"] == 8.0
    assert len(imported["beaconFingerprints"][0]["signals"]) == 6


def test_rejected_calibration_is_saved_without_changing_map(tmp_path, monkeypatch):
    calibration_dir = tmp_path / "sessions"
    map_path = tmp_path / "map.json"
    map_path.write_text('{"beaconFingerprints": []}', encoding="utf-8")
    monkeypatch.setattr(localization, "ENABLE_CALIBRATION", True)
    monkeypatch.setattr(localization, "ENABLE_AUTO_IMPORT_CALIBRATION", True)
    monkeypatch.setattr(localization, "CALIBRATION_DIR", calibration_dir)
    monkeypatch.setattr(localization, "MAP_JSON_PATH", map_path)

    response = TestClient(app).post(
        "/api/v1/localization/calibration-sessions", json=calibration_payload(accepted=False)
    )
    assert response.status_code == 200
    assert response.json()["imported"] is False
    assert len(list(calibration_dir.glob("*.json"))) == 1
    imported = json.loads(map_path.read_text(encoding="utf-8"))
    assert imported["beaconFingerprints"] == []


def test_accepted_calibration_is_quarantined_when_auto_import_is_disabled(
    tmp_path,
    monkeypatch,
):
    calibration_dir = tmp_path / "sessions"
    map_path = tmp_path / "map.json"
    map_path.write_text('{"beaconFingerprints": []}', encoding="utf-8")
    monkeypatch.setattr(localization, "ENABLE_CALIBRATION", True)
    monkeypatch.setattr(localization, "ENABLE_AUTO_IMPORT_CALIBRATION", False)
    monkeypatch.setattr(localization, "CALIBRATION_DIR", calibration_dir)
    monkeypatch.setattr(localization, "MAP_JSON_PATH", map_path)

    response = TestClient(app).post(
        "/api/v1/localization/calibration-sessions",
        json=calibration_payload(),
    )

    assert response.status_code == 200
    assert response.json()["accepted"] is True
    assert response.json()["imported"] is False
    assert "offline validation" in response.json()["message"]
    assert len(list(calibration_dir.glob("*.json"))) == 1
    imported = json.loads(map_path.read_text(encoding="utf-8"))
    assert imported["beaconFingerprints"] == []


def test_server_rejects_phone_accepted_session_with_insufficient_samples(tmp_path, monkeypatch):
    calibration_dir = tmp_path / "sessions"
    map_path = tmp_path / "map.json"
    map_path.write_text('{"beaconFingerprints": []}', encoding="utf-8")
    monkeypatch.setattr(localization, "ENABLE_CALIBRATION", True)
    monkeypatch.setattr(localization, "ENABLE_AUTO_IMPORT_CALIBRATION", True)
    monkeypatch.setattr(localization, "CALIBRATION_DIR", calibration_dir)
    monkeypatch.setattr(localization, "MAP_JSON_PATH", map_path)
    payload = calibration_payload()
    payload["signals"][0]["sampleCount"] = 2
    payload["signals"][1]["sampleCount"] = 2
    payload["signals"][2]["sampleCount"] = 2

    response = TestClient(app).post("/api/v1/localization/calibration-sessions", json=payload)

    assert response.status_code == 200
    assert response.json()["accepted"] is False
    assert response.json()["imported"] is False
    imported = json.loads(map_path.read_text(encoding="utf-8"))
    assert imported["beaconFingerprints"] == []


def test_diagnostic_batches_are_appended_as_json_lines(tmp_path, monkeypatch):
    diagnostic_dir = tmp_path / "diagnostics"
    monkeypatch.setattr(localization, "ENABLE_CALIBRATION", True)
    monkeypatch.setattr(localization, "DIAGNOSTIC_DIR", diagnostic_dir)
    payload = {
        "sessionId": "diagnostic_20260723_120000",
        "deviceModel": "iPhone",
        "platform": "IPhonePlayer",
        "frames": [
            {"utcTimestamp": "2026-07-23T12:00:00Z", "localizationConfidence": 0.7},
            {"utcTimestamp": "2026-07-23T12:00:00.5Z", "localizationConfidence": 0.8},
        ],
    }

    response = TestClient(app).post("/api/v1/localization/diagnostic-batches", json=payload)

    assert response.status_code == 200
    assert response.json()["received"] == 2
    lines = (diagnostic_dir / "diagnostic_20260723_120000.jsonl").read_text(encoding="utf-8").splitlines()
    assert len(lines) == 2
    assert json.loads(lines[0])["deviceModel"] == "iPhone"


def test_validation_session_generates_ground_truth_error_report(tmp_path, monkeypatch):
    validation_dir = tmp_path / "validation"
    monkeypatch.setattr(localization, "ENABLE_CALIBRATION", True)
    monkeypatch.setattr(localization, "VALIDATION_DIR", validation_dir)
    payload = {
        "sessionId": "route_validation_20260724_120000",
        "mapId": "lab_001_main_lab",
        "platform": "IPhonePlayer",
        "deviceModel": "iPhone 14 Plus",
        "startedAtUtc": "2026-07-24T12:00:00Z",
        "completedAtUtc": "2026-07-24T12:00:10Z",
        "checkpoints": [
            {
                "checkpointId": "P01",
                "groundTruthMapX": 8.0,
                "groundTruthMapY": 5.0,
                "expectedHeadingDegrees": 90.0,
                "sampleCount": 2,
                "samples": [
                    {
                        "elapsedSeconds": 0.5,
                        "hasEstimatedPosition": True,
                        "estimatedMapX": 9.0,
                        "estimatedMapY": 5.0,
                        "headingErrorDegrees": 10.0,
                        "hasGyroscopeHeading": True,
                        "rawGyroscopeHeadingDegrees": 10.0,
                        "hasCameraHeading": True,
                        "rawCameraHeadingDegrees": 20.0,
                        "hasCompassHeading": True,
                        "rawCompassHeadingDegrees": 80.0,
                    },
                    {
                        "elapsedSeconds": 1.0,
                        "hasEstimatedPosition": True,
                        "estimatedMapX": 10.0,
                        "estimatedMapY": 5.0,
                        "headingErrorDegrees": 20.0,
                        "hasGyroscopeHeading": True,
                        "rawGyroscopeHeadingDegrees": 10.0,
                        "hasCameraHeading": True,
                        "rawCameraHeadingDegrees": 20.0,
                        "hasCompassHeading": True,
                        "rawCompassHeadingDegrees": 80.0,
                    },
                ],
            }
        ],
        "routeSamples": [
            {
                "sessionElapsedSeconds": 0.0,
                "hasEstimatedPosition": True,
                "estimatedMapX": 8.0,
                "estimatedMapY": 5.0,
                "hasCameraHeading": True,
                "cameraWorldX": 0.0,
                "cameraWorldZ": 0.0,
            },
            {
                "sessionElapsedSeconds": 0.5,
                "hasEstimatedPosition": True,
                "estimatedMapX": 9.0,
                "estimatedMapY": 5.0,
                "hasCameraHeading": True,
                "cameraWorldX": 1.0,
                "cameraWorldZ": 0.0,
            },
            {
                "sessionElapsedSeconds": 1.0,
                "hasEstimatedPosition": True,
                "estimatedMapX": 12.0,
                "estimatedMapY": 5.0,
                "hasCameraHeading": True,
                "cameraWorldX": 2.0,
                "cameraWorldZ": 0.0,
            },
        ],
        "summary": {},
    }

    response = TestClient(app).post("/api/v1/localization/validation-sessions", json=payload)

    assert response.status_code == 200
    assert response.json()["sampleCount"] == 2
    assert response.json()["medianErrorMeters"] == 1.5
    assert response.json()["candidateEligibleForRuntime"] is False
    assert response.json()["eligibleCandidateKeys"] == []
    report = json.loads(
        (validation_dir / "route_validation_20260724_120000.report.json").read_text(encoding="utf-8")
    )
    assert report["summary"]["meanBiasX"] == 1.5
    assert report["checkpoints"][0]["firstArrivalWithinOneMeterSeconds"] == 0.5
    assert "systematic_map_bias" in report["flags"]
    assert "position_teleports" in report["flags"]
    assert report["continuity"]["positionUpdateRateHz"] == 2.0
    assert report["checkpoints"][0]["stationaryMapDrift"]["accumulatedMapMovementMeters"] == 1.0
    assert report["headingSensors"]["gyroscope"]["alignedMeanAbsoluteErrorDegrees"] == 0.0
    assert report["visualInertial"]["cameraPoseCoverage"] == 1.0
    markdown = (
        validation_dir / "route_validation_20260724_120000.report.md"
    ).read_text(encoding="utf-8")
    assert "定位验证报告" in markdown
    assert "P01" in markdown
    benchmark = json.loads(
        (validation_dir / "route_validation_20260724_120000.benchmark.json").read_text(
            encoding="utf-8"
        )
    )
    assert benchmark["dataSplit"]["validationSamplesUsedForTraining"] == 0
    assert benchmark["dataSplit"]["leakageDetected"] is False
