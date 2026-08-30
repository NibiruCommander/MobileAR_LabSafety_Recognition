from __future__ import annotations

import json
import math
import statistics
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Iterable


@dataclass(frozen=True)
class SignalObservation:
    distance_meters: float
    rssi: float


def _linear_fit(observations: list[SignalObservation]) -> tuple[float, float]:
    x = [math.log10(max(0.2, item.distance_meters)) for item in observations]
    y = [item.rssi for item in observations]
    mean_x = statistics.fmean(x)
    mean_y = statistics.fmean(y)
    denominator = sum((value - mean_x) ** 2 for value in x)
    slope = (
        sum((x_value - mean_x) * (y_value - mean_y) for x_value, y_value in zip(x, y))
        / denominator
        if denominator > 1e-9
        else 0.0
    )
    return mean_y - slope * mean_x, slope


def _theil_sen_fit(observations: list[SignalObservation]) -> tuple[float, float]:
    x = [math.log10(max(0.2, item.distance_meters)) for item in observations]
    y = [item.rssi for item in observations]
    slopes: list[float] = []
    for left in range(len(x)):
        for right in range(left + 1, len(x)):
            delta = x[right] - x[left]
            if abs(delta) > 1e-9:
                slopes.append((y[right] - y[left]) / delta)
    slope = statistics.median(slopes) if slopes else 0.0
    intercept = statistics.median(
        y_value - slope * x_value for x_value, y_value in zip(x, y)
    )
    return intercept, slope


def _correlation(left: list[float], right: list[float]) -> float:
    if len(left) < 2:
        return 0.0
    mean_left = statistics.fmean(left)
    mean_right = statistics.fmean(right)
    numerator = sum(
        (left_value - mean_left) * (right_value - mean_right)
        for left_value, right_value in zip(left, right)
    )
    denominator = math.sqrt(
        sum((value - mean_left) ** 2 for value in left)
        * sum((value - mean_right) ** 2 for value in right)
    )
    return numerator / denominator if denominator > 1e-9 else 0.0


def fit_signal_model(observations: Iterable[SignalObservation]) -> dict[str, Any]:
    samples = [
        item
        for item in observations
        if item.distance_meters > 0.0 and item.rssi < 0.0
    ]
    if len(samples) < 3:
        raise ValueError("At least three valid signal observations are required.")

    ols_intercept, ols_slope = _linear_fit(samples)
    intercept, slope = _theil_sen_fit(samples)
    path_loss_exponent = -slope / 10.0
    residuals = [
        item.rssi
        - (intercept + slope * math.log10(max(0.2, item.distance_meters)))
        for item in samples
    ]
    absolute_residuals = [abs(value) for value in residuals]
    distance_correlation = _correlation(
        [item.distance_meters for item in samples],
        [item.rssi for item in samples],
    )
    physically_plausible = (
        distance_correlation <= -0.55
        and 1.2 <= path_loss_exponent <= 4.0
        and statistics.median(absolute_residuals) <= 4.5
    )
    return {
        "sampleCount": len(samples),
        "minimumDistanceMeters": min(item.distance_meters for item in samples),
        "maximumDistanceMeters": max(item.distance_meters for item in samples),
        "referenceRssiAtOneMeter": intercept,
        "pathLossExponent": path_loss_exponent,
        "olsReferenceRssiAtOneMeter": ols_intercept,
        "olsPathLossExponent": -ols_slope / 10.0,
        "distanceRssiCorrelation": distance_correlation,
        "medianAbsoluteResidualDb": statistics.median(absolute_residuals),
        "rootMeanSquareResidualDb": math.sqrt(
            statistics.fmean(value * value for value in residuals)
        ),
        "usableForRangePositioning": physically_plausible,
    }


def load_fingerprint_observations(
    map_payload: dict[str, Any],
    calibration_directory: Path,
) -> dict[int, list[SignalObservation]]:
    anchors = {
        int(anchor["minor"]): anchor
        for anchor in map_payload.get("beaconAnchors", [])
        if anchor.get("hasMapPosition", True)
    }
    observations: dict[int, list[SignalObservation]] = {
        minor: [] for minor in anchors
    }
    for path in sorted(calibration_directory.glob("*.json")):
        payload = json.loads(path.read_text(encoding="utf-8"))
        receiver_x = float(payload["mapX"])
        receiver_y = float(payload["mapY"])
        for signal in payload.get("signals", []):
            minor = int(signal.get("minor", 0))
            anchor = anchors.get(minor)
            if anchor is None:
                continue
            horizontal_distance = math.hypot(
                receiver_x - float(anchor["mapX"]),
                receiver_y - float(anchor["mapY"]),
            )
            vertical_distance = abs(
                float(anchor.get("installationHeightMeters", 1.3))
                - float(anchor.get("receiverHeightMeters", 1.3))
            )
            observations[minor].append(
                SignalObservation(
                    distance_meters=max(
                        0.2, math.hypot(horizontal_distance, vertical_distance)
                    ),
                    rssi=float(signal["medianRssi"]),
                )
            )
    return observations


def load_manual_distance_observations(
    payload: dict[str, Any],
    anchors: dict[int, dict[str, Any]],
) -> dict[int, list[SignalObservation]]:
    observations: dict[int, list[SignalObservation]] = {}
    receiver_height = float(payload.get("receiverHeightMeters", 1.3))
    distances_are_horizontal = payload.get("distanceType", "horizontal") == "horizontal"
    for beacon in payload.get("beacons", []):
        minor = int(beacon["minor"])
        anchor = anchors.get(minor, {})
        vertical_distance = abs(
            float(anchor.get("installationHeightMeters", receiver_height))
            - receiver_height
        )
        samples: list[SignalObservation] = []
        for measurement in beacon.get("measurements", []):
            measured_distance = float(measurement["distanceMeters"])
            direct_distance = (
                math.hypot(measured_distance, vertical_distance)
                if distances_are_horizontal
                else measured_distance
            )
            rssi_values = [
                value if value < 0.0 else -value
                for value in (
                    float(raw_value) for raw_value in measurement.get("rssi", [])
                )
            ]
            if rssi_values:
                samples.append(
                    SignalObservation(
                        distance_meters=max(0.2, direct_distance),
                        rssi=statistics.median(rssi_values),
                    )
                )
        observations[minor] = samples
    return observations


def build_signal_model_report(
    map_payload: dict[str, Any],
    calibration_directory: Path,
    manual_payload: dict[str, Any] | None = None,
) -> dict[str, Any]:
    anchors = {
        int(anchor["minor"]): anchor
        for anchor in map_payload.get("beaconAnchors", [])
        if anchor.get("hasMapPosition", True)
    }
    fingerprint_observations = load_fingerprint_observations(
        map_payload, calibration_directory
    )
    manual_observations = (
        load_manual_distance_observations(manual_payload, anchors)
        if manual_payload
        else {}
    )
    beacons: list[dict[str, Any]] = []
    for minor, anchor in anchors.items():
        fingerprint_fit = (
            fit_signal_model(fingerprint_observations[minor])
            if len(fingerprint_observations[minor]) >= 3
            else None
        )
        manual_fit = (
            fit_signal_model(manual_observations[minor])
            if len(manual_observations.get(minor, [])) >= 3
            else None
        )
        beacons.append(
            {
                "minor": minor,
                "localName": anchor.get("localName", ""),
                "currentReferenceRssiAtOneMeter": anchor.get(
                    "referenceRssiAtOneMeter"
                ),
                "currentPathLossExponent": anchor.get("pathLossExponent"),
                "fingerprintFit": fingerprint_fit,
                "manualDistanceFit": manual_fit,
                "recommendation": _recommendation(fingerprint_fit, manual_fit),
            }
        )
    return {"beacons": beacons}


def _recommendation(
    fingerprint_fit: dict[str, Any] | None,
    manual_fit: dict[str, Any] | None,
) -> str:
    if manual_fit and manual_fit["usableForRangePositioning"]:
        return "manual-distance-model-usable"
    if fingerprint_fit and fingerprint_fit["usableForRangePositioning"]:
        return "fingerprint-model-usable-for-bootstrap-only"
    return "do-not-use-for-range-or-trilateration"


def render_signal_model_markdown(report: dict[str, Any]) -> str:
    lines = [
        "# Beacon signal model report",
        "",
        "| Beacon | Current A / n | Fingerprint A / n / corr | Manual A / n / corr | Decision |",
        "|---|---:|---:|---:|---|",
    ]
    for beacon in report["beacons"]:
        fingerprint = beacon.get("fingerprintFit")
        manual = beacon.get("manualDistanceFit")
        lines.append(
            "| {name} ({minor}) | {current_a:.1f} / {current_n:.2f} | {fingerprint} | "
            "{manual} | {decision} |".format(
                name=beacon["localName"],
                minor=beacon["minor"],
                current_a=float(beacon["currentReferenceRssiAtOneMeter"]),
                current_n=float(beacon["currentPathLossExponent"]),
                fingerprint=_format_fit(fingerprint),
                manual=_format_fit(manual),
                decision=beacon["recommendation"],
            )
        )
    lines.extend(
        [
            "",
            "`A` is the expected RSSI at one metre. `n` is the path-loss exponent.",
            "A model rejected by this report must not be used for RSSI trilateration.",
            "",
        ]
    )
    return "\n".join(lines)


def _format_fit(fit: dict[str, Any] | None) -> str:
    if not fit:
        return "no data"
    return "{:.1f} / {:.2f} / {:.2f}".format(
        fit["referenceRssiAtOneMeter"],
        fit["pathLossExponent"],
        fit["distanceRssiCorrelation"],
    )
