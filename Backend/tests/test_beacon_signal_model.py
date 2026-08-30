import json
from pathlib import Path

from app.beacon_signal_model import (
    SignalObservation,
    build_signal_model_report,
    fit_signal_model,
)


def test_fit_signal_model_recovers_log_distance_parameters():
    observations = []
    for distance in (1.0, 2.0, 4.0, 8.0):
        rssi = -64.0 - 18.0 * __import__("math").log10(distance)
        observations.append(SignalObservation(distance, rssi))

    fit = fit_signal_model(observations)

    assert abs(fit["referenceRssiAtOneMeter"] + 64.0) < 0.01
    assert abs(fit["pathLossExponent"] - 1.8) < 0.01
    assert fit["usableForRangePositioning"] is True


def test_bad_distance_correlation_is_rejected():
    fit = fit_signal_model(
        [
            SignalObservation(1.0, -70.0),
            SignalObservation(2.0, -65.0),
            SignalObservation(4.0, -71.0),
            SignalObservation(8.0, -66.0),
        ]
    )

    assert fit["usableForRangePositioning"] is False


def test_project_report_keeps_manual_and_fingerprint_fits_separate(tmp_path: Path):
    map_payload = {
        "beaconAnchors": [
            {
                "localName": "B1",
                "minor": 1,
                "mapX": 0.0,
                "mapY": 0.0,
                "installationHeightMeters": 1.3,
                "receiverHeightMeters": 1.3,
                "referenceRssiAtOneMeter": -64.0,
                "pathLossExponent": 1.8,
                "hasMapPosition": True,
            }
        ]
    }
    for index, distance in enumerate((1.0, 2.0, 4.0)):
        payload = {
            "mapX": distance,
            "mapY": 0.0,
            "signals": [
                {
                    "minor": 1,
                    "medianRssi": -64.0 - 18.0 * __import__("math").log10(distance),
                }
            ],
        }
        (tmp_path / f"{index}.json").write_text(json.dumps(payload))
    manual = {
        "receiverHeightMeters": 1.3,
        "distanceType": "horizontal",
        "beacons": [
            {
                "minor": 1,
                "measurements": [
                    {"distanceMeters": 1.0, "rssi": [-64, -64]},
                    {"distanceMeters": 2.0, "rssi": [-69, -70]},
                    {"distanceMeters": 4.0, "rssi": [-75, -75]},
                ],
            }
        ],
    }

    report = build_signal_model_report(map_payload, tmp_path, manual)

    beacon = report["beacons"][0]
    assert beacon["fingerprintFit"]["sampleCount"] == 3
    assert beacon["manualDistanceFit"]["sampleCount"] == 3
