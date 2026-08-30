#!/usr/bin/env python3
import argparse
import json
import math
import statistics
from collections import Counter, defaultdict
from pathlib import Path


def distance(left, right):
    return math.hypot(left["x"] - right["x"], left["y"] - right["y"])


def percentile(values, fraction):
    if not values:
        return 0.0
    ordered = sorted(values)
    index = min(len(ordered) - 1, max(0, round((len(ordered) - 1) * fraction)))
    return ordered[index]


def main():
    parser = argparse.ArgumentParser(description="Summarize a Lab Safety localization JSONL log.")
    parser.add_argument("log", type=Path)
    args = parser.parse_args()

    frames = []
    for line_number, line in enumerate(args.log.read_text(encoding="utf-8").splitlines(), 1):
        if not line.strip():
            continue
        try:
            frames.append(json.loads(line))
        except json.JSONDecodeError as error:
            raise SystemExit(f"Invalid JSON on line {line_number}: {error}") from error

    if not frames:
        raise SystemExit("The log contains no frames.")

    duration = max(0.0, frames[-1]["realtimeSeconds"] - frames[0]["realtimeSeconds"])
    intervals = [
        frames[index]["realtimeSeconds"] - frames[index - 1]["realtimeSeconds"]
        for index in range(1, len(frames))
        if frames[index]["realtimeSeconds"] > frames[index - 1]["realtimeSeconds"]
    ]
    jumps = [
        distance(frames[index]["mapPosition"], frames[index - 1]["mapPosition"])
        for index in range(1, len(frames))
    ]
    confidences = [frame.get("localizationConfidence", 0.0) for frame in frames]
    heading_accuracies = [
        frame.get("headingAccuracyDegrees", -1.0)
        for frame in frames
        if frame.get("headingAccuracyDegrees", -1.0) >= 0.0
    ]
    sources = Counter(frame.get("localizationSource", "Unknown") for frame in frames)
    beacon_samples = defaultdict(list)
    missing_payloads = 0
    for frame in frames:
        raw = frame.get("rawPayload", "")
        if not raw:
            missing_payloads += 1
            continue
        try:
            payload = json.loads(raw)
        except json.JSONDecodeError:
            continue
        for reading in payload.get("readings", []):
            beacon_id = (
                reading.get("beaconId")
                or f'{reading.get("uuid", reading.get("proximityUuid", ""))}-'
                f'{reading.get("major", 0)}-{reading.get("minor", 0)}'
            ).lower()
            beacon_samples[beacon_id].append(float(reading.get("rssi", 0.0)))

    print(f"frames: {len(frames)}")
    print(f"duration_seconds: {duration:.1f}")
    print(f"mean_update_hz: {len(intervals) / sum(intervals):.2f}" if intervals else "mean_update_hz: 0")
    print(f"median_interval_seconds: {statistics.median(intervals):.3f}" if intervals else "median_interval_seconds: n/a")
    print(f"mean_confidence: {statistics.mean(confidences):.3f}")
    print(f"position_jump_median_m: {statistics.median(jumps):.3f}" if jumps else "position_jump_median_m: n/a")
    print(f"position_jump_p95_m: {percentile(jumps, 0.95):.3f}" if jumps else "position_jump_p95_m: n/a")
    print(f"position_jump_max_m: {max(jumps):.3f}" if jumps else "position_jump_max_m: n/a")
    print(
        f"heading_accuracy_median_deg: {statistics.median(heading_accuracies):.1f}"
        if heading_accuracies
        else "heading_accuracy_median_deg: n/a"
    )
    print(f"frames_without_raw_payload: {missing_payloads}")
    print("sources:")
    for source, count in sources.most_common():
        print(f"  {count:5d}  {source}")
    print("beacons:")
    for beacon_id, samples in sorted(beacon_samples.items()):
        valid = [value for value in samples if value < 0.0]
        if not valid:
            continue
        print(
            f"  {beacon_id}: samples={len(valid)}, median={statistics.median(valid):.1f} dBm, "
            f"spread_p05_p95={percentile(valid, 0.05):.1f}..{percentile(valid, 0.95):.1f} dBm"
        )


if __name__ == "__main__":
    main()
