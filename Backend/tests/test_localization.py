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


def test_server_rejects_phone_accepted_session_with_insufficient_samples(tmp_path, monkeypatch):
    calibration_dir = tmp_path / "sessions"
    map_path = tmp_path / "map.json"
    map_path.write_text('{"beaconFingerprints": []}', encoding="utf-8")
    monkeypatch.setattr(localization, "ENABLE_CALIBRATION", True)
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
