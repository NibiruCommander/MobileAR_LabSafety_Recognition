from __future__ import annotations

import json
import math
import statistics
from collections import Counter
from pathlib import Path
from typing import Iterable

from .localization_replay import distance, percentile


def _vector2(value: object) -> tuple[float, float]:
    if not isinstance(value, dict):
        return (0.0, 0.0)
    return (float(value.get("x", 0.0)), float(value.get("y", 0.0)))


def _camera_horizontal(value: object) -> tuple[float, float]:
    if not isinstance(value, dict):
        return (0.0, 0.0)
    return (float(value.get("x", 0.0)), float(value.get("z", 0.0)))


def _circular_standard_deviation_degrees(values: Iterable[float]) -> float:
    values = list(values)
    if not values:
        return -1.0
    radians = [math.radians(value) for value in values]
    mean_cos = statistics.fmean(math.cos(value) for value in radians)
    mean_sin = statistics.fmean(math.sin(value) for value in radians)
    resultant = min(1.0, max(1e-9, math.hypot(mean_cos, mean_sin)))
    return math.degrees(math.sqrt(max(0.0, -2.0 * math.log(resultant))))


def load_diagnostic_frames(path: Path) -> list[dict[str, object]]:
    by_timestamp: dict[str, dict[str, object]] = {}
    with path.open(encoding="utf-8") as stream:
        for line in stream:
            try:
                frame = json.loads(line)
            except json.JSONDecodeError:
                continue
            timestamp = str(frame.get("utcTimestamp", ""))
            if timestamp:
                by_timestamp[timestamp] = frame
    return sorted(
        by_timestamp.values(),
        key=lambda frame: float(frame.get("realtimeSeconds", 0.0)),
    )


def analyze_diagnostic_frames(
    frames: list[dict[str, object]],
    *,
    source_path: str = "",
) -> dict[str, object]:
    if not frames:
        return {
            "sourcePath": source_path,
            "frameCount": 0,
            "hasGroundTruth": False,
        }

    map_steps: list[float] = []
    camera_steps: list[float] = []
    intervals: list[float] = []
    camera_speeds: list[float] = []
    stationary_map_steps: list[float] = []
    fingerprint_ids: list[str] = []
    heading_offsets: list[float] = []
    localization_source_counts: Counter[str] = Counter()
    heading_source_counts: Counter[str] = Counter()
    strongest_counts: Counter[str] = Counter()
    sensor_field_counts: Counter[str] = Counter()
    map_jump_count = 0
    fingerprint_switch_count = 0

    previous = None
    previous_fingerprint = ""
    for frame in frames:
        localization_source_counts[str(frame.get("localizationSource", ""))] += 1
        heading_source_counts[str(frame.get("headingSource", ""))] += 1
        estimate = frame.get("estimate", {})
        if isinstance(estimate, dict):
            strongest = str(estimate.get("strongestBeaconId", ""))
            if strongest:
                strongest_counts[strongest] += 1
        fingerprint = frame.get("fingerprint", {})
        fingerprint_id = (
            str(fingerprint.get("nearestReferencePointId", ""))
            if isinstance(fingerprint, dict)
            else ""
        )
        if fingerprint_id:
            fingerprint_ids.append(fingerprint_id)
            if previous_fingerprint and fingerprint_id != previous_fingerprint:
                fingerprint_switch_count += 1
            previous_fingerprint = fingerprint_id

        for field in (
            "hasGyroscopeHeading",
            "hasCameraHeading",
            "hasCompassHeading",
            "visualStationary",
        ):
            if field in frame:
                sensor_field_counts[field] += 1

        euler = frame.get("cameraWorldEulerAngles", {})
        if isinstance(euler, dict) and "y" in euler and "headingDegrees" in frame:
            heading_offsets.append(
                (
                    float(frame["headingDegrees"])
                    - float(euler.get("y", 0.0))
                    + 180.0
                )
                % 360.0
                - 180.0
            )

        if previous is None:
            previous = frame
            continue
        interval = float(frame.get("realtimeSeconds", 0.0)) - float(
            previous.get("realtimeSeconds", 0.0)
        )
        if interval <= 0.0 or interval > 10.0:
            previous = frame
            continue
        map_step = distance(
            _vector2(previous.get("mapPosition")),
            _vector2(frame.get("mapPosition")),
        )
        camera_step = distance(
            _camera_horizontal(previous.get("cameraWorldPosition")),
            _camera_horizontal(frame.get("cameraWorldPosition")),
        )
        camera_speed = camera_step / interval
        intervals.append(interval)
        map_steps.append(map_step)
        camera_steps.append(camera_step)
        camera_speeds.append(camera_speed)
        if interval <= 1.5 and map_step >= 2.0:
            map_jump_count += 1
        if camera_speed <= 0.08:
            stationary_map_steps.append(map_step)
        previous = frame

    duration = (
        float(frames[-1].get("realtimeSeconds", 0.0))
        - float(frames[0].get("realtimeSeconds", 0.0))
    )
    update_rate = (len(frames) - 1) / duration if duration > 0.0 else 0.0
    validation_reference_matches = sum(
        1
        for fingerprint_id in fingerprint_ids
        if fingerprint_id.lower().startswith("validation_")
    )
    limitations = [
        "This session has no ground-truth positions, so it can measure continuity and sensor behavior but not absolute map error."
    ]
    if validation_reference_matches:
        limitations.append(
            "Validation-derived fingerprints were active in this historical runtime "
            "session. Its fingerprint behavior is contaminated and must not be used "
            "as independent accuracy evidence."
        )
    return {
        "sourcePath": source_path,
        "sessionId": frames[0].get("sessionId", ""),
        "deviceModel": frames[0].get("deviceModel", ""),
        "platform": frames[0].get("platform", ""),
        "frameCount": len(frames),
        "durationSeconds": duration,
        "updateRateHz": update_rate,
        "hasGroundTruth": False,
        "mapMotion": {
            "pathLengthMeters": sum(map_steps),
            "medianStepMeters": percentile(map_steps, 0.5),
            "p90StepMeters": percentile(map_steps, 0.9),
            "maximumStepMeters": max(map_steps) if map_steps else -1.0,
            "teleportCount": map_jump_count,
        },
        "cameraMotion": {
            "horizontalPathLengthMeters": sum(camera_steps),
            "medianSpeedMetersPerSecond": percentile(camera_speeds, 0.5),
            "p90SpeedMetersPerSecond": percentile(camera_speeds, 0.9),
        },
        "cameraStationaryMapMotion": {
            "framePairCount": len(stationary_map_steps),
            "pathLengthMeters": sum(stationary_map_steps),
            "medianStepMeters": percentile(stationary_map_steps, 0.5),
            "p90StepMeters": percentile(stationary_map_steps, 0.9),
        },
        "fingerprint": {
            "solvedFrameCount": len(fingerprint_ids),
            "referenceSwitchCount": fingerprint_switch_count,
            "validationDerivedReferenceMatchCount": validation_reference_matches,
            "validationContaminationDetected": validation_reference_matches > 0,
            "topReferences": Counter(fingerprint_ids).most_common(8),
        },
        "heading": {
            "sources": heading_source_counts.most_common(),
            "cameraToFusedOffsetCircularStdDegrees": (
                _circular_standard_deviation_degrees(heading_offsets)
            ),
            "rawSensorFieldsPresent": dict(sensor_field_counts),
        },
        "localizationSources": localization_source_counts.most_common(),
        "strongestBeacons": strongest_counts.most_common(),
        "limitations": limitations,
    }


def render_diagnostic_markdown(report: dict[str, object]) -> str:
    if report.get("frameCount", 0) == 0:
        return "# Localization diagnostic analysis\n\nNo valid frames.\n"
    map_motion = report["mapMotion"]
    camera_motion = report["cameraMotion"]
    stationary = report["cameraStationaryMapMotion"]
    fingerprint = report["fingerprint"]
    heading = report["heading"]
    lines = [
        f"# Diagnostic analysis: {report['sessionId']}",
        "",
        f"- Frames: {report['frameCount']}",
        f"- Duration: {report['durationSeconds']:.1f} s",
        f"- Update rate: {report['updateRateHz']:.2f} Hz",
        "- Ground truth: unavailable",
        "",
        "## Motion",
        "",
        f"- Map path: {map_motion['pathLengthMeters']:.2f} m",
        f"- Camera horizontal path: {camera_motion['horizontalPathLengthMeters']:.2f} m",
        f"- Map teleports >= 2 m: {map_motion['teleportCount']}",
        f"- Maximum map step: {map_motion['maximumStepMeters']:.2f} m",
        f"- Camera-stationary map path: {stationary['pathLengthMeters']:.2f} m "
        f"across {stationary['framePairCount']} frame pairs",
        "",
        "## Fingerprint",
        "",
        f"- Solved frames: {fingerprint['solvedFrameCount']}",
        f"- Reference switches: {fingerprint['referenceSwitchCount']}",
        f"- Validation contamination detected: "
        f"{fingerprint['validationContaminationDetected']}",
        f"- Validation-derived matches: "
        f"{fingerprint['validationDerivedReferenceMatchCount']}",
        f"- Top references: {fingerprint['topReferences']}",
        "",
        "## Heading",
        "",
        f"- Sources: {heading['sources']}",
        (
            "- Camera-to-fused offset circular standard deviation: "
            f"{heading['cameraToFusedOffsetCircularStdDegrees']:.1f} degrees"
        ),
        f"- New raw sensor fields: {heading['rawSensorFieldsPresent']}",
        "",
        "## Limitation",
        "",
        *[f"- {limitation}" for limitation in report["limitations"]],
    ]
    return "\n".join(lines) + "\n"
