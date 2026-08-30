from __future__ import annotations

import json
import math
import os
import re
import threading
from datetime import datetime, timezone
from pathlib import Path

from fastapi import APIRouter, HTTPException
from pydantic import BaseModel, Field

from .localization_replay import build_benchmark_report, render_markdown


router = APIRouter(prefix="/api/v1/localization", tags=["localization calibration"])

REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
CALIBRATION_DIR = Path(
    os.getenv("LAB_SAFETY_CALIBRATION_DIR", REPOSITORY_ROOT / "Backend/data/beacon_calibration")
)
DIAGNOSTIC_DIR = Path(
    os.getenv("LAB_SAFETY_DIAGNOSTIC_DIR", REPOSITORY_ROOT / "Backend/data/localization_diagnostics")
)
VALIDATION_DIR = Path(
    os.getenv("LAB_SAFETY_VALIDATION_DIR", REPOSITORY_ROOT / "Backend/data/localization_validation")
)
MAP_JSON_PATH = Path(
    os.getenv(
        "LAB_SAFETY_MAP_JSON_PATH",
        REPOSITORY_ROOT / "Assets/LabSafety/Data/Resources/LabMaps/lab_001_main_lab_map_draft.json",
    )
)
ENABLE_CALIBRATION = os.getenv("LAB_SAFETY_ENABLE_CALIBRATION", "false").lower() in {"1", "true", "yes"}
ENABLE_AUTO_IMPORT_CALIBRATION = os.getenv(
    "LAB_SAFETY_AUTO_IMPORT_CALIBRATION",
    "false",
).lower() in {"1", "true", "yes"}
_write_lock = threading.Lock()


class CalibrationSignal(BaseModel):
    beaconId: str
    uuid: str = ""
    major: int = 0
    minor: int = 0
    meanRssi: float
    medianRssi: float
    standardDeviation: float
    sampleCount: int
    rawRssi: list[float] = Field(default_factory=list)


class CalibrationQuality(BaseModel):
    accepted: bool
    expectedBeaconCount: int
    coveredBeaconCount: int
    stableBeaconCount: int
    issueSummary: str = ""


class CalibrationSession(BaseModel):
    sessionId: str
    mapId: str
    referencePointId: str
    displayName: str
    mapX: float
    mapY: float
    headingDegrees: float
    platform: str = ""
    deviceModel: str = ""
    startedAtUtc: str
    completedAtUtc: str
    durationSeconds: float
    frameCount: int
    signals: list[CalibrationSignal]
    quality: CalibrationQuality


class CalibrationReceipt(BaseModel):
    sessionId: str
    accepted: bool
    imported: bool
    referencePointId: str
    message: str


class DiagnosticBatch(BaseModel):
    sessionId: str
    deviceModel: str = ""
    platform: str = ""
    frames: list[dict[str, object]]


class ValidationSample(BaseModel):
    utcTimestamp: str = ""
    elapsedSeconds: float = 0.0
    sessionElapsedSeconds: float = 0.0
    hasEstimatedPosition: bool = False
    estimatedMapX: float = 0.0
    estimatedMapY: float = 0.0
    positionErrorMeters: float = -1.0
    localizationConfidence: float = 0.0
    localizationSource: str = ""
    headingDegrees: float = 0.0
    headingAccuracyDegrees: float = -1.0
    headingSource: str = ""
    expectedHeadingDegrees: float = -1.0
    headingErrorDegrees: float = -1.0
    rawBeaconPayload: str = ""
    hasGyroscopeHeading: bool = False
    rawGyroscopeHeadingDegrees: float = 0.0
    hasCameraHeading: bool = False
    rawCameraHeadingDegrees: float = 0.0
    hasCompassHeading: bool = False
    rawCompassHeadingDegrees: float = 0.0
    referenceToCompassOffsetDegrees: float = 0.0
    trackingWorldToMapYawOffsetDegrees: float = 0.0
    visualMotionSpeedMetersPerSecond: float = 0.0
    visualStationary: bool = False
    cameraWorldX: float = 0.0
    cameraWorldY: float = 0.0
    cameraWorldZ: float = 0.0
    cameraWorldYawDegrees: float = 0.0


class ValidationCheckpoint(BaseModel):
    checkpointId: str
    groundTruthMapX: float
    groundTruthMapY: float
    expectedHeadingDegrees: float = -1.0
    groundTruthSelectedSessionSeconds: float = 0.0
    captureStartedSessionSeconds: float = 0.0
    captureCompletedSessionSeconds: float = 0.0
    captureStartedAtUtc: str = ""
    captureCompletedAtUtc: str = ""
    sampleCount: int = 0
    meanErrorMeters: float = -1.0
    medianErrorMeters: float = -1.0
    p90ErrorMeters: float = -1.0
    maximumErrorMeters: float = -1.0
    meanHeadingErrorDegrees: float = -1.0
    firstArrivalSeconds: float = -1.0
    samples: list[ValidationSample] = Field(default_factory=list)


class ValidationSummary(BaseModel):
    checkpointCount: int = 0
    acceptedCheckpointCount: int = 0
    sampleCount: int = 0
    routeLengthMeters: float = 0.0
    meanErrorMeters: float = -1.0
    medianErrorMeters: float = -1.0
    p90ErrorMeters: float = -1.0
    maximumErrorMeters: float = -1.0
    meanHeadingErrorDegrees: float = -1.0


class ValidationSession(BaseModel):
    sessionId: str
    mapId: str
    platform: str = ""
    deviceModel: str = ""
    startedAtUtc: str
    completedAtUtc: str
    checkpoints: list[ValidationCheckpoint]
    routeSamples: list[ValidationSample] = Field(default_factory=list)
    summary: ValidationSummary = Field(default_factory=ValidationSummary)


@router.post("/calibration-sessions", response_model=CalibrationReceipt)
def receive_calibration_session(session: CalibrationSession) -> CalibrationReceipt:
    if not ENABLE_CALIBRATION:
        raise HTTPException(status_code=503, detail="Localization calibration receiver is disabled.")

    _validate_session(session)
    accepted = _server_quality_accepts(session)
    with _write_lock:
        _save_raw_session(session)
        imported = accepted and ENABLE_AUTO_IMPORT_CALIBRATION and _import_fingerprint(session)

    if not accepted:
        message = "Session saved for diagnostics but rejected by the calibration quality gate."
    elif imported:
        message = "Session saved and imported into beaconFingerprints."
    elif not ENABLE_AUTO_IMPORT_CALIBRATION:
        message = (
            "Session passed the capture quality gate and was saved for offline validation. "
            "Automatic production import is disabled to prevent training/validation leakage."
        )
    else:
        message = "Session saved, but the map JSON was unavailable and was not changed."

    return CalibrationReceipt(
        sessionId=session.sessionId,
        accepted=accepted,
        imported=imported,
        referencePointId=session.referencePointId,
        message=message,
    )


@router.get("/calibration-sessions")
def list_calibration_sessions() -> dict[str, object]:
    if not ENABLE_CALIBRATION:
        raise HTTPException(status_code=503, detail="Localization calibration receiver is disabled.")

    CALIBRATION_DIR.mkdir(parents=True, exist_ok=True)
    sessions: list[dict[str, object]] = []
    for path in sorted(CALIBRATION_DIR.glob("*.json"), reverse=True):
        try:
            payload = json.loads(path.read_text(encoding="utf-8"))
        except (OSError, json.JSONDecodeError):
            continue
        sessions.append(
            {
                "sessionId": payload.get("sessionId", path.stem),
                "mapX": payload.get("mapX"),
                "mapY": payload.get("mapY"),
                "headingDegrees": payload.get("headingDegrees"),
                "accepted": payload.get("quality", {}).get("accepted", False),
                "frameCount": payload.get("frameCount", 0),
                "completedAtUtc": payload.get("completedAtUtc", ""),
            }
        )
    return {"count": len(sessions), "sessions": sessions}


@router.post("/diagnostic-batches")
def receive_diagnostic_batch(batch: DiagnosticBatch) -> dict[str, object]:
    if not ENABLE_CALIBRATION:
        raise HTTPException(status_code=503, detail="Localization diagnostic receiver is disabled.")
    if not re.fullmatch(r"[A-Za-z0-9_.-]{1,160}", batch.sessionId):
        raise HTTPException(status_code=400, detail="Invalid diagnostic session id.")
    if not 1 <= len(batch.frames) <= 100:
        raise HTTPException(status_code=400, detail="A diagnostic batch must contain 1 to 100 frames.")

    DIAGNOSTIC_DIR.mkdir(parents=True, exist_ok=True)
    target = DIAGNOSTIC_DIR / f"{batch.sessionId}.jsonl"
    with _write_lock:
        with target.open("a", encoding="utf-8") as stream:
            for frame in batch.frames:
                enriched = {
                    "sessionId": batch.sessionId,
                    "deviceModel": batch.deviceModel,
                    "platform": batch.platform,
                    **frame,
                }
                stream.write(json.dumps(enriched, ensure_ascii=False, separators=(",", ":")) + "\n")
    return {"sessionId": batch.sessionId, "received": len(batch.frames)}


@router.post("/validation-sessions")
def receive_validation_session(session: ValidationSession) -> dict[str, object]:
    if not ENABLE_CALIBRATION:
        raise HTTPException(status_code=503, detail="Localization validation receiver is disabled.")
    if not re.fullmatch(r"[A-Za-z0-9_.-]{1,160}", session.sessionId):
        raise HTTPException(status_code=400, detail="Invalid validation session id.")
    if not session.checkpoints:
        raise HTTPException(status_code=400, detail="A validation session requires at least one checkpoint.")
    if any(not checkpoint.samples for checkpoint in session.checkpoints):
        raise HTTPException(status_code=400, detail="Every validation checkpoint requires captured samples.")

    report = _build_validation_report(session)
    VALIDATION_DIR.mkdir(parents=True, exist_ok=True)
    session_path = VALIDATION_DIR / f"{session.sessionId}.json"
    report_path = VALIDATION_DIR / f"{session.sessionId}.report.json"
    benchmark_path = VALIDATION_DIR / f"{session.sessionId}.benchmark.json"
    benchmark: dict[str, object] | None = None
    with _write_lock:
        session_payload = session.model_dump()
        _atomic_write_json(session_path, session_payload)
        _atomic_write_json(VALIDATION_DIR / f"{session.sessionId}.report.json", report)
        (VALIDATION_DIR / f"{session.sessionId}.report.md").write_text(
            _render_validation_report_markdown(report),
            encoding="utf-8",
        )
        if MAP_JSON_PATH.is_file():
            map_payload = json.loads(MAP_JSON_PATH.read_text(encoding="utf-8"))
            replay_payload = {
                **session_payload,
                "_sourcePath": str(session_path),
                "_recordedJumpCount": report.get("continuity", {}).get("jumpCount", -1),
                "summary": {
                    **session_payload.get("summary", {}),
                    "serverContinuity": report.get("continuity", {}),
                },
            }
            benchmark = build_benchmark_report(map_payload, replay_payload)
            _atomic_write_json(benchmark_path, benchmark)
            (VALIDATION_DIR / f"{session.sessionId}.benchmark.md").write_text(
                render_markdown(benchmark),
                encoding="utf-8",
            )
    return {
        "sessionId": session.sessionId,
        "checkpointCount": len(session.checkpoints),
        "sampleCount": report["summary"]["sampleCount"],
        "medianErrorMeters": report["summary"]["medianErrorMeters"],
        "p90ErrorMeters": report["summary"]["p90ErrorMeters"],
        "reportPath": str(report_path),
        "benchmarkPath": str(benchmark_path) if benchmark is not None else "",
        "candidateEligibleForRuntime": (
            bool(
                benchmark.get("conclusion", {}).get(
                    "eligibleCandidates",
                    [],
                )
            )
            if benchmark is not None
            else False
        ),
        "eligibleCandidateKeys": (
            benchmark.get("conclusion", {}).get("eligibleCandidates", [])
            if benchmark is not None
            else []
        ),
    }


@router.get("/validation-sessions")
def list_validation_sessions() -> dict[str, object]:
    VALIDATION_DIR.mkdir(parents=True, exist_ok=True)
    reports: list[dict[str, object]] = []
    for path in sorted(VALIDATION_DIR.glob("*.report.json"), reverse=True):
        try:
            payload = json.loads(path.read_text(encoding="utf-8"))
        except (OSError, json.JSONDecodeError):
            continue
        reports.append(
            {
                "sessionId": payload.get("sessionId", path.name.removesuffix(".report.json")),
                "createdAtUtc": payload.get("createdAtUtc", ""),
                "summary": payload.get("summary", {}),
                "flags": payload.get("flags", []),
            }
        )
    return {"count": len(reports), "sessions": reports}


def _validate_session(session: CalibrationSession) -> None:
    if not re.fullmatch(r"[A-Za-z0-9_.-]{1,160}", session.sessionId):
        raise HTTPException(status_code=400, detail="Invalid calibration session id.")
    if not re.fullmatch(r"[A-Za-z0-9_.-]{1,160}", session.referencePointId):
        raise HTTPException(status_code=400, detail="Invalid reference point id.")
    if not (0.0 <= session.mapX <= 100.0 and 0.0 <= session.mapY <= 100.0):
        raise HTTPException(status_code=400, detail="Calibration map position is outside the supported range.")
    if len(session.signals) < 3:
        raise HTTPException(status_code=400, detail="At least three beacon signals are required.")
    if session.frameCount < 1 or session.durationSeconds <= 0:
        raise HTTPException(status_code=400, detail="Calibration session contains no samples.")


def _server_quality_accepts(session: CalibrationSession) -> bool:
    if not session.quality.accepted or session.durationSeconds < 25.0 or session.frameCount < 20:
        return False

    covered_signals = [signal for signal in session.signals if signal.sampleCount >= 12]
    stable_signals = [signal for signal in covered_signals if signal.standardDeviation <= 10.0]
    return len(covered_signals) >= 4 and len(stable_signals) >= 4


def _save_raw_session(session: CalibrationSession) -> None:
    CALIBRATION_DIR.mkdir(parents=True, exist_ok=True)
    target = CALIBRATION_DIR / f"{session.sessionId}.json"
    _atomic_write_json(target, session.model_dump())


def _import_fingerprint(session: CalibrationSession) -> bool:
    if not MAP_JSON_PATH.is_file():
        return False

    map_payload = json.loads(MAP_JSON_PATH.read_text(encoding="utf-8"))
    fingerprints = map_payload.setdefault("beaconFingerprints", [])
    fingerprint = {
        "id": session.referencePointId,
        "displayName": session.displayName,
        "mapX": round(session.mapX, 3),
        "mapY": round(session.mapY, 3),
        "headingDegrees": round(session.headingDegrees, 1),
        "capturedAtUtc": session.completedAtUtc,
        "deviceModel": session.deviceModel,
        "signals": [
            {
                "beaconId": signal.beaconId,
                "uuid": signal.uuid,
                "major": signal.major,
                "minor": signal.minor,
                "meanRssi": round(signal.meanRssi, 3),
                "medianRssi": round(signal.medianRssi, 3),
                "standardDeviation": round(signal.standardDeviation, 3),
                "sampleCount": signal.sampleCount,
            }
            for signal in session.signals
        ],
    }

    replaced = False
    for index, existing in enumerate(fingerprints):
        if existing.get("id") == session.referencePointId:
            fingerprints[index] = fingerprint
            replaced = True
            break
    if not replaced:
        fingerprints.append(fingerprint)

    map_payload["beaconFingerprintMetadata"] = {
        "lastImportedAtUtc": datetime.now(timezone.utc).isoformat(),
        "referencePointCount": len(fingerprints),
    }
    _atomic_write_json(MAP_JSON_PATH, map_payload)
    return True


def _build_validation_report(session: ValidationSession) -> dict[str, object]:
    checkpoint_reports: list[dict[str, object]] = []
    all_errors: list[float] = []
    all_heading_errors: list[float] = []
    all_bias_x: list[float] = []
    all_bias_y: list[float] = []
    flags: set[str] = set()

    for checkpoint in session.checkpoints:
        positioned = [sample for sample in checkpoint.samples if sample.hasEstimatedPosition]
        errors = [
            _distance(
                sample.estimatedMapX,
                sample.estimatedMapY,
                checkpoint.groundTruthMapX,
                checkpoint.groundTruthMapY,
            )
            for sample in positioned
        ]
        heading_errors = [
            sample.headingErrorDegrees
            for sample in checkpoint.samples
            if sample.headingErrorDegrees >= 0.0
        ]
        bias_x = [sample.estimatedMapX - checkpoint.groundTruthMapX for sample in positioned]
        bias_y = [sample.estimatedMapY - checkpoint.groundTruthMapY for sample in positioned]
        first_arrival = next(
            (
                sample.elapsedSeconds
                for sample, error in zip(positioned, errors, strict=False)
                if error <= 1.0
            ),
            -1.0,
        )
        median_error = _percentile(errors, 0.5)
        p90_error = _percentile(errors, 0.9)
        if len(positioned) < max(3, len(checkpoint.samples) // 2):
            flags.add("missing_position_frames")
        if first_arrival < 0.0 or first_arrival > 4.0:
            flags.add("slow_or_missing_convergence")
        if median_error >= 0.0 and p90_error - median_error > 1.5:
            flags.add("position_jitter")

        stationary, beacon_signals, stationary_flags = _analyze_stationary_checkpoint(checkpoint)
        flags.update(stationary_flags)

        checkpoint_reports.append(
            {
                "checkpointId": checkpoint.checkpointId,
                "groundTruth": {
                    "x": checkpoint.groundTruthMapX,
                    "y": checkpoint.groundTruthMapY,
                },
                "sampleCount": len(checkpoint.samples),
                "positionedSampleCount": len(positioned),
                "meanErrorMeters": _mean(errors),
                "medianErrorMeters": median_error,
                "p90ErrorMeters": p90_error,
                "maximumErrorMeters": max(errors) if errors else -1.0,
                "meanBiasX": _mean(bias_x),
                "meanBiasY": _mean(bias_y),
                "firstArrivalWithinOneMeterSeconds": first_arrival,
                "meanHeadingErrorDegrees": _mean(heading_errors),
                "stationaryMapDrift": stationary,
                "beaconSignals": beacon_signals,
            }
        )
        all_errors.extend(errors)
        all_heading_errors.extend(heading_errors)
        all_bias_x.extend(bias_x)
        all_bias_y.extend(bias_y)

    mean_bias_x = _mean(all_bias_x)
    mean_bias_y = _mean(all_bias_y)
    if abs(mean_bias_x) > 0.75 or abs(mean_bias_y) > 0.75:
        flags.add("systematic_map_bias")
    overall_p90 = _percentile(all_errors, 0.9)
    if overall_p90 > 3.0:
        flags.add("p90_error_above_three_meters")
    if _mean(all_heading_errors) > 25.0:
        flags.add("heading_error_above_25_degrees")

    continuity, transition_reports, continuity_flags = _analyze_route_continuity(session)
    flags.update(continuity_flags)
    heading_sensors, heading_sensor_flags = _analyze_heading_sensors(session)
    flags.update(heading_sensor_flags)
    visual_inertial, visual_inertial_flags = _analyze_visual_inertial_tracking(session)
    flags.update(visual_inertial_flags)

    return {
        "sessionId": session.sessionId,
        "mapId": session.mapId,
        "deviceModel": session.deviceModel,
        "platform": session.platform,
        "createdAtUtc": datetime.now(timezone.utc).isoformat(),
        "summary": {
            "checkpointCount": len(session.checkpoints),
            "sampleCount": len(all_errors),
            "meanErrorMeters": _mean(all_errors),
            "medianErrorMeters": _percentile(all_errors, 0.5),
            "p90ErrorMeters": overall_p90,
            "maximumErrorMeters": max(all_errors) if all_errors else -1.0,
            "meanBiasX": mean_bias_x,
            "meanBiasY": mean_bias_y,
            "meanHeadingErrorDegrees": _mean(all_heading_errors),
        },
        "flags": sorted(flags),
        "recommendedActions": _recommended_actions(flags),
        "continuity": continuity,
        "headingSensors": heading_sensors,
        "visualInertial": visual_inertial,
        "transitions": transition_reports,
        "checkpoints": checkpoint_reports,
    }


def _analyze_stationary_checkpoint(
    checkpoint: ValidationCheckpoint,
) -> tuple[dict[str, object], list[dict[str, object]], set[str]]:
    positioned = [sample for sample in checkpoint.samples if sample.hasEstimatedPosition]
    x_values = [sample.estimatedMapX for sample in positioned]
    y_values = [sample.estimatedMapY for sample in positioned]
    median_x = _percentile(x_values, 0.5)
    median_y = _percentile(y_values, 0.5)
    radii = [
        _distance(sample.estimatedMapX, sample.estimatedMapY, median_x, median_y)
        for sample in positioned
    ] if positioned else []
    steps = [
        _distance(
            previous.estimatedMapX,
            previous.estimatedMapY,
            current.estimatedMapX,
            current.estimatedMapY,
        )
        for previous, current in zip(positioned, positioned[1:], strict=False)
    ]
    map_path_length = sum(steps)
    net_displacement = (
        _distance(
            positioned[0].estimatedMapX,
            positioned[0].estimatedMapY,
            positioned[-1].estimatedMapX,
            positioned[-1].estimatedMapY,
        )
        if len(positioned) >= 2
        else 0.0
    )

    signal_rows: dict[str, list[tuple[ValidationSample, float]]] = {}
    payloads: list[tuple[ValidationSample, dict[str, float]]] = []
    for sample in checkpoint.samples:
        readings = _parse_beacon_rssi(sample.rawBeaconPayload)
        payloads.append((sample, readings))
        for beacon_id, rssi in readings.items():
            signal_rows.setdefault(beacon_id, []).append((sample, rssi))

    beacon_reports: list[dict[str, object]] = []
    maximum_signal_std = -1.0
    maximum_position_correlation = -1.0
    most_position_correlated_beacon = ""
    flags: set[str] = set()
    for beacon_id, rows in sorted(signal_rows.items()):
        rssi_values = [rssi for _, rssi in rows]
        positioned_rows = [(sample, rssi) for sample, rssi in rows if sample.hasEstimatedPosition]
        x_correlation = _pearson(
            [rssi for _, rssi in positioned_rows],
            [sample.estimatedMapX for sample, _ in positioned_rows],
        )
        y_correlation = _pearson(
            [rssi for _, rssi in positioned_rows],
            [sample.estimatedMapY for sample, _ in positioned_rows],
        )
        standard_deviation = _standard_deviation(rssi_values)
        maximum_signal_std = max(maximum_signal_std, standard_deviation)
        correlation = max(abs(x_correlation), abs(y_correlation))
        if correlation > maximum_position_correlation:
            maximum_position_correlation = correlation
            most_position_correlated_beacon = beacon_id
        if standard_deviation > 7.5:
            flags.add("unstable_beacon_rssi")
        beacon_reports.append(
            {
                "beaconId": beacon_id,
                "sampleCount": len(rssi_values),
                "meanRssi": _mean(rssi_values),
                "medianRssi": _percentile(rssi_values, 0.5),
                "standardDeviationDb": standard_deviation,
                "rangeDb": round(max(rssi_values) - min(rssi_values), 4),
                "rssiToXCorrelation": x_correlation,
                "rssiToYCorrelation": y_correlation,
            }
        )

    map_steps: list[float] = []
    signal_changes: list[float] = []
    for (former_sample, former_readings), (latter_sample, latter_readings) in zip(
        payloads, payloads[1:], strict=False
    ):
        if not former_sample.hasEstimatedPosition or not latter_sample.hasEstimatedPosition:
            continue
        common = former_readings.keys() & latter_readings.keys()
        if not common:
            continue
        map_steps.append(
            _distance(
                former_sample.estimatedMapX,
                former_sample.estimatedMapY,
                latter_sample.estimatedMapX,
                latter_sample.estimatedMapY,
            )
        )
        signal_changes.append(
            sum(abs(latter_readings[key] - former_readings[key]) for key in common) / len(common)
        )
    signal_change_to_map_step_correlation = _pearson(signal_changes, map_steps)

    p90_radius = _percentile(radii, 0.9)
    maximum_step = max(steps) if steps else 0.0
    if p90_radius > 0.75 or maximum_step > 1.5 or map_path_length > 4.0:
        flags.add("stationary_map_drift")
    if p90_radius > 0.5 and maximum_position_correlation > 0.7:
        flags.add("rssi_noise_correlates_with_map_drift")
    if p90_radius > 0.75 and 0.0 <= maximum_signal_std <= 4.0:
        flags.add("stationary_drift_not_explained_by_rssi")

    return (
        {
            "assumedStationary": True,
            "positionedSampleCount": len(positioned),
            "medianEstimatedX": median_x,
            "medianEstimatedY": median_y,
            "p90DriftRadiusMeters": p90_radius,
            "maximumDriftRadiusMeters": max(radii) if radii else -1.0,
            "accumulatedMapMovementMeters": round(map_path_length, 4),
            "netMapDisplacementMeters": round(net_displacement, 4),
            "maximumSingleStepMeters": round(maximum_step, 4),
            "xRangeMeters": round(max(x_values) - min(x_values), 4) if x_values else -1.0,
            "yRangeMeters": round(max(y_values) - min(y_values), 4) if y_values else -1.0,
            "meanBeaconRssiChangeToMapStepCorrelation": signal_change_to_map_step_correlation,
            "mostPositionCorrelatedBeacon": most_position_correlated_beacon,
            "maximumAbsoluteBeaconPositionCorrelation": round(maximum_position_correlation, 4),
        },
        beacon_reports,
        flags,
    )


def _analyze_route_continuity(
    session: ValidationSession,
) -> tuple[dict[str, object], list[dict[str, object]], set[str]]:
    positioned = sorted(
        (sample for sample in session.routeSamples if sample.hasEstimatedPosition),
        key=lambda sample: sample.sessionElapsedSeconds,
    )
    intervals: list[float] = []
    steps: list[float] = []
    speeds: list[float] = []
    jump_count = 0
    for previous, current in zip(positioned, positioned[1:], strict=False):
        delta_time = current.sessionElapsedSeconds - previous.sessionElapsedSeconds
        if delta_time <= 0.0:
            continue
        distance = _distance(
            previous.estimatedMapX,
            previous.estimatedMapY,
            current.estimatedMapX,
            current.estimatedMapY,
        )
        intervals.append(delta_time)
        steps.append(distance)
        speeds.append(distance / delta_time)
        if delta_time <= 1.5 and distance >= 2.0:
            jump_count += 1

    duration = (
        positioned[-1].sessionElapsedSeconds - positioned[0].sessionElapsedSeconds
        if len(positioned) >= 2
        else 0.0
    )
    update_rate = (len(positioned) - 1) / duration if duration > 0.0 else 0.0
    long_gap_count = sum(interval > 2.0 for interval in intervals)
    flags: set[str] = set()
    if positioned and update_rate < 1.0:
        flags.add("low_position_update_rate")
    if long_gap_count > 0:
        flags.add("long_position_update_gaps")
    if jump_count > 0:
        flags.add("position_teleports")

    transition_reports: list[dict[str, object]] = []
    for index in range(1, len(session.checkpoints)):
        previous_checkpoint = session.checkpoints[index - 1]
        checkpoint = session.checkpoints[index]
        start_time = previous_checkpoint.captureCompletedSessionSeconds
        end_time = checkpoint.groundTruthSelectedSessionSeconds
        transition_samples = [
            sample
            for sample in positioned
            if start_time <= sample.sessionElapsedSeconds <= end_time
        ]
        true_distance = _distance(
            previous_checkpoint.groundTruthMapX,
            previous_checkpoint.groundTruthMapY,
            checkpoint.groundTruthMapX,
            checkpoint.groundTruthMapY,
        )
        estimated_displacement = -1.0
        travelled_distance = 0.0
        endpoint_error = -1.0
        if transition_samples:
            first = transition_samples[0]
            last = transition_samples[-1]
            estimated_displacement = _distance(
                first.estimatedMapX,
                first.estimatedMapY,
                last.estimatedMapX,
                last.estimatedMapY,
            )
            endpoint_error = _distance(
                last.estimatedMapX,
                last.estimatedMapY,
                checkpoint.groundTruthMapX,
                checkpoint.groundTruthMapY,
            )
            for former, latter in zip(transition_samples, transition_samples[1:], strict=False):
                travelled_distance += _distance(
                    former.estimatedMapX,
                    former.estimatedMapY,
                    latter.estimatedMapX,
                    latter.estimatedMapY,
                )
        if true_distance >= 2.0 and (
            not transition_samples or estimated_displacement < true_distance * 0.45
        ):
            flags.add("motion_under_tracked")
        transition_reports.append(
            {
                "fromCheckpoint": previous_checkpoint.checkpointId,
                "toCheckpoint": checkpoint.checkpointId,
                "durationSeconds": max(0.0, end_time - start_time),
                "sampleCount": len(transition_samples),
                "groundTruthDisplacementMeters": round(true_distance, 4),
                "estimatedDisplacementMeters": round(estimated_displacement, 4),
                "estimatedTravelledDistanceMeters": round(travelled_distance, 4),
                "endpointErrorMeters": round(endpoint_error, 4),
            }
        )

    continuity = {
        "routeSampleCount": len(session.routeSamples),
        "positionedRouteSampleCount": len(positioned),
        "durationSeconds": round(duration, 4),
        "positionUpdateRateHz": round(update_rate, 4),
        "medianUpdateIntervalSeconds": _percentile(intervals, 0.5),
        "p95UpdateIntervalSeconds": _percentile(intervals, 0.95),
        "longGapCount": long_gap_count,
        "jumpCount": jump_count,
        "maximumStepMeters": round(max(steps), 4) if steps else -1.0,
        "maximumEstimatedSpeedMetersPerSecond": round(max(speeds), 4) if speeds else -1.0,
    }
    return continuity, transition_reports, flags


def _analyze_heading_sensors(
    session: ValidationSession,
) -> tuple[dict[str, object], set[str]]:
    sensor_fields = {
        "fused": ("headingDegrees", None),
        "gyroscope": ("rawGyroscopeHeadingDegrees", "hasGyroscopeHeading"),
        "camera": ("rawCameraHeadingDegrees", "hasCameraHeading"),
        "compass": ("rawCompassHeadingDegrees", "hasCompassHeading"),
    }
    sensor_rows: dict[str, list[tuple[float, float]]] = {
        key: [] for key in sensor_fields
    }
    labelled_checkpoint_count = 0
    for checkpoint in session.checkpoints:
        expected = checkpoint.expectedHeadingDegrees
        if expected < 0.0:
            continue
        labelled_checkpoint_count += 1
        for sensor_name, (value_field, availability_field) in sensor_fields.items():
            values = [
                float(getattr(sample, value_field))
                for sample in checkpoint.samples
                if availability_field is None or bool(getattr(sample, availability_field))
            ]
            if values:
                sensor_rows[sensor_name].append((_circular_mean(values), expected))

    reports: dict[str, object] = {}
    flags: set[str] = set()
    for sensor_name, rows in sensor_rows.items():
        measured = [row[0] for row in rows]
        expected = [row[1] for row in rows]
        offsets = [
            _signed_angle_delta(measurement, target)
            for measurement, target in rows
        ]
        best_offset = _circular_mean(offsets, signed=True) if offsets else 0.0
        aligned_errors = [
            abs(_signed_angle_delta(measurement + best_offset, target))
            for measurement, target in rows
        ]
        coverage = len(rows) / labelled_checkpoint_count if labelled_checkpoint_count else 0.0
        reports[sensor_name] = {
            "labelledCheckpointCount": len(rows),
            "coverage": round(coverage, 4),
            "rawHeadingSpanDegrees": _circular_span(measured),
            "expectedHeadingSpanDegrees": _circular_span(expected),
            "bestConstantMapOffsetDegrees": round(best_offset, 3),
            "alignedMeanAbsoluteErrorDegrees": _mean(aligned_errors),
            "alignedP90ErrorDegrees": _percentile(aligned_errors, 0.9),
        }
        if sensor_name == "gyroscope":
            if coverage < 0.8:
                flags.add("raw_gyroscope_heading_unavailable")
            elif _mean(aligned_errors) > 25.0:
                flags.add("raw_gyroscope_heading_inconsistent")
        if sensor_name == "camera" and coverage < 0.8:
            flags.add("camera_heading_unavailable")
        if sensor_name == "compass" and coverage >= 0.5 and _mean(aligned_errors) > 35.0:
            flags.add("compass_heading_disturbed")

    reports["labelledCheckpointCount"] = labelled_checkpoint_count
    reports["method"] = (
        "Each raw sensor receives one best constant map offset for evaluation only. "
        "Residual error measures relative-turn consistency without training the runtime algorithm."
    )
    return reports, flags


def _analyze_visual_inertial_tracking(
    session: ValidationSession,
) -> tuple[dict[str, object], set[str]]:
    samples = sorted(
        (sample for sample in session.routeSamples if sample.hasCameraHeading),
        key=lambda sample: sample.sessionElapsedSeconds,
    )
    camera_steps: list[float] = []
    map_steps: list[float] = []
    stationary_camera_steps: list[float] = []
    stationary_map_steps: list[float] = []
    for previous, current in zip(samples, samples[1:], strict=False):
        elapsed = current.sessionElapsedSeconds - previous.sessionElapsedSeconds
        if elapsed <= 0.0 or elapsed > 2.5:
            continue
        camera_step = math.hypot(
            current.cameraWorldX - previous.cameraWorldX,
            current.cameraWorldZ - previous.cameraWorldZ,
        )
        camera_steps.append(camera_step)
        if previous.hasEstimatedPosition and current.hasEstimatedPosition:
            map_step = _distance(
                previous.estimatedMapX,
                previous.estimatedMapY,
                current.estimatedMapX,
                current.estimatedMapY,
            )
            map_steps.append(map_step)
            if previous.visualStationary and current.visualStationary:
                stationary_camera_steps.append(camera_step)
                stationary_map_steps.append(map_step)

    camera_path = sum(camera_steps)
    map_path = sum(map_steps)
    stationary_camera_path = sum(stationary_camera_steps)
    stationary_map_path = sum(stationary_map_steps)
    flags: set[str] = set()
    route_coverage = len(samples) / len(session.routeSamples) if session.routeSamples else 0.0
    if route_coverage < 0.8:
        flags.add("camera_pose_unavailable")
    if camera_path >= 3.0 and map_path < camera_path * 0.45:
        flags.add("visual_motion_under_tracked")
    if stationary_camera_path <= 0.5 and stationary_map_path >= 3.0:
        flags.add("map_moves_while_visual_pose_stationary")

    return {
        "routeSampleCount": len(session.routeSamples),
        "cameraPoseSampleCount": len(samples),
        "cameraPoseCoverage": round(route_coverage, 4),
        "cameraHorizontalPathMeters": round(camera_path, 4),
        "mapPathOverSameFramesMeters": round(map_path, 4),
        "mapToCameraPathRatio": round(map_path / camera_path, 4) if camera_path > 0.05 else -1.0,
        "visualStationaryCameraPathMeters": round(stationary_camera_path, 4),
        "visualStationaryMapPathMeters": round(stationary_map_path, 4),
    }, flags


def _recommended_actions(flags: set[str]) -> list[str]:
    actions: list[str] = []
    if "systematic_map_bias" in flags:
        actions.append("Check beacon map coordinates, map origin/scale, and fingerprint reference-point alignment.")
    if "position_jitter" in flags or "position_teleports" in flags:
        actions.append("Tune robust RSSI filtering, outlier rejection, motion gating, and visual-inertial fusion weights.")
    if "slow_or_missing_convergence" in flags or "motion_under_tracked" in flags:
        actions.append("Reduce stale movement priors and verify that BLE ranging frames continue while the user walks.")
    if "low_position_update_rate" in flags or "long_position_update_gaps" in flags:
        actions.append("Inspect iBeacon ranging cadence, app lifecycle, network-independent processing, and frame timestamps.")
    if "heading_error_above_25_degrees" in flags:
        actions.append("Recheck map-north alignment and fuse ARKit relative yaw after a stable absolute-heading lock.")
    if "raw_gyroscope_heading_unavailable" in flags or "camera_heading_unavailable" in flags:
        actions.append("Use the new iPhone build and verify that raw gyroscope and camera headings are present before tuning heading fusion.")
    if "raw_gyroscope_heading_inconsistent" in flags:
        actions.append("Inspect iOS-to-Unity attitude conversion and screen orientation before changing compass weights.")
    if "compass_heading_disturbed" in flags:
        actions.append("Treat the magnetometer as a slow north reference only; calibrate or use a measured visual anchor in the metal lab.")
    if "camera_pose_unavailable" in flags:
        actions.append("Verify Vuforia Device Tracker pose output; labelled VIO evaluation requires camera world pose on the full route.")
    if "visual_motion_under_tracked" in flags:
        actions.append("Check Vuforia Device Tracker/world tracking and camera pose scale before changing BLE localization.")
    if "map_moves_while_visual_pose_stationary" in flags:
        actions.append("Reduce BLE correction frequency and reject low-consensus corrections while VIO reports the phone stationary.")
    if "missing_position_frames" in flags:
        actions.append("Inspect beacon coverage and localization quality gates at the affected checkpoints.")
    if "unstable_beacon_rssi" in flags:
        actions.append("Inspect the per-beacon RSSI table and reduce the weight of unstable transmitters.")
    if "rssi_noise_correlates_with_map_drift" in flags:
        actions.append("Apply per-beacon robust filtering because RSSI noise is directly moving the displayed map point.")
    if "stationary_drift_not_explained_by_rssi" in flags:
        actions.append("Inspect position smoothing and visual-inertial correction because drift remains while RSSI is stable.")
    return actions


def _parse_beacon_rssi(raw_payload: str) -> dict[str, float]:
    if not raw_payload:
        return {}
    try:
        payload = json.loads(raw_payload)
    except (TypeError, json.JSONDecodeError):
        return {}
    readings = payload.get("readings", []) if isinstance(payload, dict) else []
    result: dict[str, float] = {}
    for reading in readings if isinstance(readings, list) else []:
        if not isinstance(reading, dict):
            continue
        try:
            rssi = float(reading.get("rssi", 0.0))
        except (TypeError, ValueError):
            continue
        if rssi >= 0.0 or rssi <= -120.0:
            continue
        beacon_id = str(reading.get("beaconId") or "").strip().lower()
        if not beacon_id:
            uuid = str(reading.get("uuid") or reading.get("proximityUuid") or "").strip().lower()
            major = reading.get("major", 0)
            minor = reading.get("minor", 0)
            beacon_id = f"{uuid}-{major}-{minor}" if uuid else f"major-{major}-minor-{minor}"
        result[beacon_id] = rssi
    return result


def _standard_deviation(values: list[float]) -> float:
    if not values:
        return -1.0
    mean = sum(values) / len(values)
    return round(math.sqrt(sum((value - mean) ** 2 for value in values) / len(values)), 4)


def _pearson(left: list[float], right: list[float]) -> float:
    if len(left) != len(right) or len(left) < 3:
        return 0.0
    left_mean = sum(left) / len(left)
    right_mean = sum(right) / len(right)
    numerator = sum(
        (left_value - left_mean) * (right_value - right_mean)
        for left_value, right_value in zip(left, right, strict=False)
    )
    left_energy = sum((value - left_mean) ** 2 for value in left)
    right_energy = sum((value - right_mean) ** 2 for value in right)
    denominator = math.sqrt(left_energy * right_energy)
    return round(numerator / denominator, 4) if denominator > 1e-9 else 0.0


def _signed_angle_delta(origin_degrees: float, target_degrees: float) -> float:
    return (target_degrees - origin_degrees + 180.0) % 360.0 - 180.0


def _circular_mean(values: list[float], signed: bool = False) -> float:
    if not values:
        return 0.0
    x = sum(math.cos(math.radians(value)) for value in values)
    y = sum(math.sin(math.radians(value)) for value in values)
    angle = math.degrees(math.atan2(y, x))
    return round(angle if signed else angle % 360.0, 4)


def _circular_span(values: list[float]) -> float:
    if len(values) < 2:
        return 0.0 if values else -1.0
    ordered = sorted(value % 360.0 for value in values)
    gaps = [
        latter - former
        for former, latter in zip(ordered, ordered[1:], strict=False)
    ]
    gaps.append(ordered[0] + 360.0 - ordered[-1])
    return round(360.0 - max(gaps), 4)


def _distance(x1: float, y1: float, x2: float, y2: float) -> float:
    return ((x1 - x2) ** 2 + (y1 - y2) ** 2) ** 0.5


def _mean(values: list[float]) -> float:
    return round(sum(values) / len(values), 4) if values else -1.0


def _percentile(values: list[float], percentile: float) -> float:
    if not values:
        return -1.0
    sorted_values = sorted(values)
    index = max(0.0, min(1.0, percentile)) * (len(sorted_values) - 1)
    lower = int(index)
    upper = min(lower + 1, len(sorted_values) - 1)
    fraction = index - lower
    return round(sorted_values[lower] * (1.0 - fraction) + sorted_values[upper] * fraction, 4)


def _render_validation_report_markdown(report: dict[str, object]) -> str:
    summary = report["summary"]
    flag_names = {
        "missing_position_frames": "部分采集帧没有定位结果",
        "slow_or_missing_convergence": "到达真实位置后收敛超过 4 秒，或始终未进入 1 米范围",
        "position_jitter": "同一打卡点内定位抖动明显",
        "systematic_map_bias": "存在超过 0.75 米的整体固定偏移",
        "p90_error_above_three_meters": "90% 分位定位误差超过 3 米",
        "heading_error_above_25_degrees": "平均朝向误差超过 25 度",
        "low_position_update_rate": "连续定位更新频率低于 1 Hz",
        "long_position_update_gaps": "连续移动期间出现超过 2 秒的更新空档",
        "position_teleports": "定位在短时间内发生超过 2 米的跳变",
        "motion_under_tracked": "真实点位已明显移动，但算法估计位移不足",
        "stationary_map_drift": "8 秒静止打卡期间地图蓝点仍明显移动",
        "unstable_beacon_rssi": "至少一枚信标在静止窗口内 RSSI 波动过大",
        "rssi_noise_correlates_with_map_drift": "RSSI 波动与地图点位漂移存在明显相关性",
        "stationary_drift_not_explained_by_rssi": "RSSI相对稳定但地图点仍漂移，问题更可能在滤波或融合",
        "raw_gyroscope_heading_unavailable": "原始陀螺仪朝向覆盖不足",
        "raw_gyroscope_heading_inconsistent": "陀螺仪相对转向与真实路线不一致",
        "camera_heading_unavailable": "相机/VIO 朝向覆盖不足",
        "compass_heading_disturbed": "指南针在实验室金属环境中受到明显干扰",
        "camera_pose_unavailable": "连续路线缺少相机世界位姿，无法评估 VIO",
        "visual_motion_under_tracked": "相机实际移动明显，但地图轨迹没有同步移动",
        "map_moves_while_visual_pose_stationary": "相机位姿静止时地图定位仍持续移动",
    }
    lines = [
        f"# 定位验证报告：{report['sessionId']}",
        "",
        f"- 设备：{report.get('deviceModel') or '未知'}",
        f"- 打卡点：{summary['checkpointCount']}",
        f"- 有效定位样本：{summary['sampleCount']}",
        f"- 平均误差：{summary['meanErrorMeters']:.2f} m",
        f"- 中位误差：{summary['medianErrorMeters']:.2f} m",
        f"- P90 误差：{summary['p90ErrorMeters']:.2f} m",
        f"- 最大误差：{summary['maximumErrorMeters']:.2f} m",
        f"- 平均偏移：X {summary['meanBiasX']:.2f} m，Y {summary['meanBiasY']:.2f} m",
        f"- 平均朝向误差：{summary['meanHeadingErrorDegrees']:.1f}°",
        "",
        "## 自动诊断",
        "",
    ]
    flags = report.get("flags", [])
    if flags:
        lines.extend(f"- {flag_names.get(flag, flag)}" for flag in flags)
    else:
        lines.append("- 未触发明显异常规则。")
    if report.get("recommendedActions"):
        lines.extend(["", "## 建议排查", ""])
        lines.extend(f"- {action}" for action in report["recommendedActions"])

    lines.extend(
        [
            "",
            "## 连续移动",
            "",
            f"- 定位更新频率：{report['continuity']['positionUpdateRateHz']:.2f} Hz",
            f"- 更新间隔中位数 / P95：{report['continuity']['medianUpdateIntervalSeconds']:.2f}s / {report['continuity']['p95UpdateIntervalSeconds']:.2f}s",
            f"- 超过 2 秒空档：{report['continuity']['longGapCount']}",
            f"- 短时跳点：{report['continuity']['jumpCount']}",
            f"- 最大单次跳变：{report['continuity']['maximumStepMeters']:.2f} m",
            "",
            "## 点位间移动",
            "",
            "| 区间 | 时长 | 样本 | 真实位移 | 估计位移 | 估计轨迹长度 | 到点误差 |",
            "|---|---:|---:|---:|---:|---:|---:|",
        ]
    )
    for transition in report["transitions"]:
        lines.append(
            f"| {transition['fromCheckpoint']}→{transition['toCheckpoint']} "
            f"| {transition['durationSeconds']:.1f}s "
            f"| {transition['sampleCount']} "
            f"| {transition['groundTruthDisplacementMeters']:.2f} m "
            f"| {transition['estimatedDisplacementMeters']:.2f} m "
            f"| {transition['estimatedTravelledDistanceMeters']:.2f} m "
            f"| {transition['endpointErrorMeters']:.2f} m |"
        )

    heading_sensors = report.get("headingSensors", {})
    lines.extend(
        [
            "",
            "## 原始朝向传感器",
            "",
            "| 来源 | 点位覆盖 | 原始跨度 | 对齐后平均误差 | 对齐后 P90 |",
            "|---|---:|---:|---:|---:|",
        ]
    )
    heading_labels = {
        "fused": "当前融合输出",
        "gyroscope": "陀螺仪",
        "camera": "相机/VIO",
        "compass": "指南针",
    }
    for key in ("fused", "gyroscope", "camera", "compass"):
        sensor = heading_sensors.get(key, {})
        lines.append(
            f"| {heading_labels[key]} "
            f"| {sensor.get('coverage', 0.0):.0%} "
            f"| {sensor.get('rawHeadingSpanDegrees', -1.0):.1f}° "
            f"| {sensor.get('alignedMeanAbsoluteErrorDegrees', -1.0):.1f}° "
            f"| {sensor.get('alignedP90ErrorDegrees', -1.0):.1f}° |"
        )

    visual = report.get("visualInertial", {})
    lines.extend(
        [
            "",
            "## 视觉惯性轨迹",
            "",
            f"- 相机位姿覆盖率：{visual.get('cameraPoseCoverage', 0.0):.0%}",
            f"- 相机水平轨迹：{visual.get('cameraHorizontalPathMeters', -1.0):.2f} m",
            f"- 同帧地图轨迹：{visual.get('mapPathOverSameFramesMeters', -1.0):.2f} m",
            f"- 地图/相机轨迹比：{visual.get('mapToCameraPathRatio', -1.0):.2f}",
            f"- VIO 静止期间地图累计移动：{visual.get('visualStationaryMapPathMeters', -1.0):.2f} m",
        ]
    )

    lines.extend(
        [
            "",
            "## 各打卡点",
            "",
            "| 点位 | 真实坐标 | 样本 | 中位误差 | P90误差 | X偏移 | Y偏移 | 进入1米耗时 | 朝向误差 |",
            "|---|---:|---:|---:|---:|---:|---:|---:|---:|",
        ]
    )
    for checkpoint in report["checkpoints"]:
        ground_truth = checkpoint["groundTruth"]
        arrival = checkpoint["firstArrivalWithinOneMeterSeconds"]
        arrival_text = f"{arrival:.1f}s" if arrival >= 0.0 else "未进入"
        lines.append(
            f"| {checkpoint['checkpointId']} "
            f"| ({ground_truth['x']:.2f}, {ground_truth['y']:.2f}) "
            f"| {checkpoint['positionedSampleCount']}/{checkpoint['sampleCount']} "
            f"| {checkpoint['medianErrorMeters']:.2f} m "
            f"| {checkpoint['p90ErrorMeters']:.2f} m "
            f"| {checkpoint['meanBiasX']:.2f} m "
            f"| {checkpoint['meanBiasY']:.2f} m "
            f"| {arrival_text} "
            f"| {checkpoint['meanHeadingErrorDegrees']:.1f}° |"
        )
    lines.extend(
        [
            "",
            "## 静止 8 秒内地图点漂移",
            "",
            "| 点位 | P90漂移半径 | 累计移动 | 净位移 | 最大单步 | X范围 | Y范围 | 最相关信标 | 相关系数 |",
            "|---|---:|---:|---:|---:|---:|---:|---|---:|",
        ]
    )
    for checkpoint in report["checkpoints"]:
        drift = checkpoint["stationaryMapDrift"]
        lines.append(
            f"| {checkpoint['checkpointId']} "
            f"| {drift['p90DriftRadiusMeters']:.2f} m "
            f"| {drift['accumulatedMapMovementMeters']:.2f} m "
            f"| {drift['netMapDisplacementMeters']:.2f} m "
            f"| {drift['maximumSingleStepMeters']:.2f} m "
            f"| {drift['xRangeMeters']:.2f} m "
            f"| {drift['yRangeMeters']:.2f} m "
            f"| {drift['mostPositionCorrelatedBeacon'] or '无'} "
            f"| {drift['maximumAbsoluteBeaconPositionCorrelation']:.2f} |"
        )

    lines.extend(["", "## 各点信标波动与坐标相关性", ""])
    for checkpoint in report["checkpoints"]:
        lines.extend(
            [
                f"### {checkpoint['checkpointId']}",
                "",
                "| 信标 | 样本 | RSSI中位数 | 标准差 | 极差 | 与X相关 | 与Y相关 |",
                "|---|---:|---:|---:|---:|---:|---:|",
            ]
        )
        for signal in checkpoint["beaconSignals"]:
            lines.append(
                f"| {signal['beaconId']} "
                f"| {signal['sampleCount']} "
                f"| {signal['medianRssi']:.1f} dBm "
                f"| {signal['standardDeviationDb']:.2f} dB "
                f"| {signal['rangeDb']:.1f} dB "
                f"| {signal['rssiToXCorrelation']:.2f} "
                f"| {signal['rssiToYCorrelation']:.2f} |"
            )
        lines.append("")
    return "\n".join(lines) + "\n"


def _atomic_write_json(path: Path, payload: object) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix(path.suffix + ".tmp")
    temporary.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    temporary.replace(path)
