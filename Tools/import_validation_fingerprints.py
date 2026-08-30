#!/usr/bin/env python3
import argparse
import json
import math
import statistics
from pathlib import Path


def circular_mean_degrees(values):
    if not values:
        return 0.0
    x = sum(math.cos(math.radians(value)) for value in values)
    y = sum(math.sin(math.radians(value)) for value in values)
    return math.degrees(math.atan2(y, x)) % 360.0


def collect_signals(checkpoint, minimum_samples, maximum_stddev):
    samples_by_beacon = {}
    identity_by_beacon = {}
    for sample in checkpoint.get("samples", []):
        raw_payload = sample.get("rawBeaconPayload", "")
        if not raw_payload:
            continue
        try:
            payload = json.loads(raw_payload)
        except json.JSONDecodeError:
            continue
        for reading in payload.get("readings", []):
            uuid = reading.get("uuid") or reading.get("proximityUuid") or ""
            major = int(reading.get("major", 0))
            minor = int(reading.get("minor", 0))
            rssi = float(reading.get("rssi", 0.0))
            if not uuid or rssi >= 0.0:
                continue
            beacon_id = (reading.get("beaconId") or f"{uuid}-{major}-{minor}").lower()
            samples_by_beacon.setdefault(beacon_id, []).append(rssi)
            identity_by_beacon[beacon_id] = (uuid, major, minor)

    signals = []
    for beacon_id, values in sorted(samples_by_beacon.items()):
        standard_deviation = statistics.pstdev(values) if len(values) > 1 else 0.0
        if len(values) < minimum_samples or standard_deviation > maximum_stddev:
            continue
        uuid, major, minor = identity_by_beacon[beacon_id]
        signals.append(
            {
                "beaconId": beacon_id,
                "uuid": uuid,
                "major": major,
                "minor": minor,
                "meanRssi": round(statistics.mean(values), 3),
                "medianRssi": round(statistics.median(values), 3),
                "standardDeviation": round(max(2.5, standard_deviation), 3),
                "sampleCount": len(values),
            }
        )
    return signals


def main():
    parser = argparse.ArgumentParser(
        description=(
            "Export quality-filtered validation fingerprint candidates without "
            "modifying the training map. Validation-derived samples must never "
            "be used to train or tune a model evaluated on the same session."
        )
    )
    parser.add_argument("validation_session", type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--minimum-signals", type=int, default=4)
    parser.add_argument("--minimum-samples", type=int, default=12)
    parser.add_argument("--maximum-stddev", type=float, default=4.5)
    args = parser.parse_args()

    validation = json.loads(args.validation_session.read_text(encoding="utf-8"))
    session_id = validation.get("sessionId", "validation")
    candidates = []
    rejected = []

    for checkpoint in validation.get("checkpoints", []):
        checkpoint_id = checkpoint.get("checkpointId", "point")
        fingerprint_id = f"validation_{session_id}_{checkpoint_id}".lower()
        signals = collect_signals(checkpoint, args.minimum_samples, args.maximum_stddev)
        if len(signals) < args.minimum_signals:
            rejected.append((checkpoint_id, len(signals)))
            continue
        heading_values = [
            float(sample.get("headingDegrees", 0.0))
            for sample in checkpoint.get("samples", [])
        ]
        map_x = float(checkpoint.get("groundTruthMapX", 0.0))
        map_y = float(checkpoint.get("groundTruthMapY", 0.0))
        candidates.append(
            {
                "id": fingerprint_id,
                "displayName": f"Validation sample {checkpoint_id} ({map_x:.2f}, {map_y:.2f})",
                "mapX": map_x,
                "mapY": map_y,
                "headingDegrees": round(circular_mean_degrees(heading_values), 1),
                "capturedAtUtc": checkpoint.get("captureCompletedAtUtc", ""),
                "deviceModel": validation.get("deviceModel", ""),
                "sourceValidationSessionId": session_id,
                "datasetRole": "validation_only",
                "mustNotBeUsedForTraining": True,
                "signals": signals,
            }
        )
    output_path = args.output or args.validation_session.with_suffix(
        ".fingerprint_candidates.json"
    )
    output_payload = {
        "sourceValidationSessionId": session_id,
        "datasetRole": "validation_only",
        "mustNotBeUsedForTraining": True,
        "candidates": candidates,
        "rejected": [
            {"checkpointId": checkpoint_id, "stableSignalCount": count}
            for checkpoint_id, count in rejected
        ],
    }
    output_path.write_text(
        json.dumps(output_payload, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )

    print(f"Exported {len(candidates)} validation-only candidates to {output_path}")
    print(
        "Rejected checkpoints: "
        + (", ".join(f"{checkpoint} ({count} stable signals)" for checkpoint, count in rejected) or "none")
    )
    print("The training map was not modified.")


if __name__ == "__main__":
    main()
