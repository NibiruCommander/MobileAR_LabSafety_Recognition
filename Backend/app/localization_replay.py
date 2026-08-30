from __future__ import annotations

import json
import math
import statistics
from collections import defaultdict, deque
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import Iterable


@dataclass(frozen=True)
class BeaconAnchor:
    minor: int
    x: float
    y: float
    reliability: float


@dataclass(frozen=True)
class Fingerprint:
    fingerprint_id: str
    x: float
    y: float
    signals: dict[int, float]
    deviations: dict[int, float]


@dataclass(frozen=True)
class Prediction:
    x: float
    y: float
    confidence: float
    source: str


def percentile(values: Iterable[float], quantile: float) -> float:
    ordered = sorted(values)
    if not ordered:
        return -1.0
    position = (len(ordered) - 1) * min(1.0, max(0.0, quantile))
    lower = int(math.floor(position))
    upper = min(len(ordered) - 1, lower + 1)
    return ordered[lower] + (ordered[upper] - ordered[lower]) * (position - lower)


def distance(a: tuple[float, float], b: tuple[float, float]) -> float:
    return math.hypot(a[0] - b[0], a[1] - b[1])


def parse_beacon_payload(raw_payload: str) -> dict[int, float]:
    if not raw_payload:
        return {}
    try:
        payload = json.loads(raw_payload)
    except (TypeError, json.JSONDecodeError):
        return {}

    readings = payload.get("readings", []) if isinstance(payload, dict) else []
    result: dict[int, float] = {}
    for reading in readings if isinstance(readings, list) else []:
        if not isinstance(reading, dict):
            continue
        try:
            minor = int(reading.get("minor", 0))
            rssi = float(reading.get("rssi", 0.0))
        except (TypeError, ValueError):
            continue
        if minor > 0 and -120.0 < rssi < 0.0:
            result[minor] = rssi
    return result


def load_model(map_payload: dict[str, object]) -> tuple[list[BeaconAnchor], list[Fingerprint]]:
    anchors = [
        BeaconAnchor(
            minor=int(anchor["minor"]),
            x=float(anchor["mapX"]),
            y=float(anchor["mapY"]),
            reliability=max(0.15, float(anchor.get("signalReliability", 1.0))),
        )
        for anchor in map_payload.get("beaconAnchors", [])
        if anchor.get("hasMapPosition", False)
    ]
    fingerprints: list[Fingerprint] = []
    for point in map_payload.get("beaconFingerprints", []):
        fingerprint_id = str(point.get("id", ""))
        if (
            fingerprint_id.lower().startswith("validation_")
            or point.get("sourceValidationSessionId")
            or str(point.get("datasetRole", "training")).lower() != "training"
        ):
            continue
        signals: dict[int, float] = {}
        deviations: dict[int, float] = {}
        for signal in point.get("signals", []):
            try:
                minor = int(signal["minor"])
                mean_rssi = float(signal.get("meanRssi", signal.get("medianRssi", 0.0)))
            except (KeyError, TypeError, ValueError):
                continue
            if minor <= 0 or mean_rssi >= 0.0:
                continue
            signals[minor] = mean_rssi
            deviations[minor] = min(
                10.0,
                max(2.5, float(signal.get("standardDeviation", 4.0))),
            )
        if signals:
            fingerprints.append(
                Fingerprint(
                    fingerprint_id=fingerprint_id,
                    x=float(point["mapX"]),
                    y=float(point["mapY"]),
                    signals=signals,
                    deviations=deviations,
                )
            )
    return anchors, fingerprints


class FingerprintEstimator:
    def __init__(
        self,
        fingerprints: list[Fingerprint],
        *,
        neighbor_count: int = 3,
        minimum_matches: int = 3,
    ) -> None:
        self.fingerprints = fingerprints
        self.neighbor_count = max(1, neighbor_count)
        self.minimum_matches = max(2, minimum_matches)

    def estimate(self, observed: dict[int, float]) -> Prediction | None:
        candidates: list[tuple[float, Fingerprint]] = []
        for point in self.fingerprints:
            common = observed.keys() & point.signals.keys()
            if len(common) < self.minimum_matches:
                continue
            signal_bias = statistics.median(
                observed[minor] - point.signals[minor] for minor in common
            )
            normalized_residuals = [
                (observed[minor] - point.signals[minor] - signal_bias)
                / point.deviations[minor]
                for minor in common
            ]
            error = math.sqrt(
                sum(residual * residual for residual in normalized_residuals)
                / len(normalized_residuals)
            )
            candidates.append((error, point))
        if not candidates:
            return None

        candidates.sort(key=lambda candidate: candidate[0])
        unique_positions: list[tuple[float, Fingerprint]] = []
        for candidate in candidates:
            if all(
                distance(
                    (candidate[1].x, candidate[1].y),
                    (existing[1].x, existing[1].y),
                )
                > 0.05
                for existing in unique_positions
            ):
                unique_positions.append(candidate)
        selected = unique_positions[: self.neighbor_count]
        weights = [1.0 / max(1.0, error * error) for error, _ in selected]
        total_weight = sum(weights)
        x = sum(point.x * weight for (_, point), weight in zip(selected, weights)) / total_weight
        y = sum(point.y * weight for (_, point), weight in zip(selected, weights)) / total_weight
        mean_error = sum(error * weight for (error, _), weight in zip(selected, weights)) / total_weight
        confidence = max(0.0, min(1.0, 1.0 - (mean_error - 0.5) / 4.5))
        return Prediction(x=x, y=y, confidence=confidence, source="robust_fingerprint")


def aggregate_fingerprints_by_position(
    fingerprints: list[Fingerprint],
) -> list[Fingerprint]:
    grouped: dict[tuple[float, float], list[Fingerprint]] = defaultdict(list)
    for point in fingerprints:
        grouped[(round(point.x, 3), round(point.y, 3))].append(point)

    result: list[Fingerprint] = []
    for (x, y), points in sorted(grouped.items()):
        signals: dict[int, float] = {}
        deviations: dict[int, float] = {}
        minors = set().union(*(point.signals.keys() for point in points))
        for minor in minors:
            values = [
                point.signals[minor]
                for point in points
                if minor in point.signals
            ]
            if not values:
                continue
            center = statistics.median(values)
            orientation_spread = (
                statistics.median(abs(value - center) for value in values) * 1.4826
            )
            reported_deviations = [
                point.deviations.get(minor, 4.0)
                for point in points
                if minor in point.signals
            ]
            signals[minor] = center
            deviations[minor] = min(
                12.0,
                max(
                    3.0,
                    orientation_spread,
                    statistics.median(reported_deviations),
                ),
            )
        result.append(
            Fingerprint(
                fingerprint_id=f"position_{x:.3f}_{y:.3f}",
                x=x,
                y=y,
                signals=signals,
                deviations=deviations,
            )
        )
    return result


def _fingerprint_scores(
    fingerprints: list[Fingerprint],
    observed: dict[int, float],
    minimum_matches: int = 3,
) -> list[tuple[float, Fingerprint]]:
    candidates: list[tuple[float, Fingerprint]] = []
    for point in fingerprints:
        common = observed.keys() & point.signals.keys()
        if len(common) < minimum_matches:
            continue
        signal_bias = statistics.median(
            observed[minor] - point.signals[minor] for minor in common
        )
        residuals = [
            (observed[minor] - point.signals[minor] - signal_bias)
            / point.deviations[minor]
            for minor in common
        ]
        robust_residuals = sorted(abs(value) for value in residuals)
        keep_count = max(3, math.ceil(len(robust_residuals) * 0.8))
        kept = robust_residuals[:keep_count]
        error = math.sqrt(sum(value * value for value in kept) / len(kept))
        missing_penalty = 0.12 * max(0, len(observed) - len(common))
        candidates.append((error + missing_penalty, point))
    return sorted(candidates, key=lambda candidate: candidate[0])


class ZoneGatedFingerprintEstimator:
    def __init__(
        self,
        fingerprints: list[Fingerprint],
        *,
        width: float,
        height: float,
        neighbor_count: int = 3,
        minimum_matches: int = 3,
    ) -> None:
        self.fingerprints = aggregate_fingerprints_by_position(fingerprints)
        self.width = width
        self.height = height
        self.neighbor_count = max(1, neighbor_count)
        self.minimum_matches = max(2, minimum_matches)

    def estimate(self, observed: dict[int, float]) -> Prediction | None:
        candidates = _fingerprint_scores(
            self.fingerprints,
            observed,
            self.minimum_matches,
        )
        if not candidates:
            return None

        by_zone: dict[str, list[tuple[float, Fingerprint]]] = defaultdict(list)
        for candidate in candidates:
            point = candidate[1]
            by_zone[
                zone_for_position(
                    point.x,
                    point.y,
                    width=self.width,
                    height=self.height,
                )
            ].append(candidate)

        def zone_score(values: list[tuple[float, Fingerprint]]) -> float:
            selected = values[: min(2, len(values))]
            return statistics.fmean(error for error, _ in selected)

        selected_zone = min(by_zone, key=lambda zone: zone_score(by_zone[zone]))
        selected = by_zone[selected_zone][: self.neighbor_count]
        weights = [1.0 / max(0.35, error * error) for error, _ in selected]
        total_weight = sum(weights)
        x = sum(
            point.x * weight
            for (_, point), weight in zip(selected, weights)
        ) / total_weight
        y = sum(
            point.y * weight
            for (_, point), weight in zip(selected, weights)
        ) / total_weight
        mean_error = sum(
            error * weight
            for (error, _), weight in zip(selected, weights)
        ) / total_weight
        confidence = max(0.0, min(1.0, 1.0 - mean_error / 4.0))
        return Prediction(
            x=x,
            y=y,
            confidence=confidence,
            source=f"zone_fingerprint_{selected_zone}",
        )


class WalkabilityProjector:
    def __init__(self, map_payload: dict[str, object]) -> None:
        size = map_payload.get("mapSize", {})
        self.width = float(size.get("width", size.get("measuredWidth", 19.64)))
        self.height = float(size.get("height", 15.35))
        walkability = map_payload.get("walkability", {})
        self.clearance = max(
            0.0,
            float(walkability.get("humanClearanceRadius", 0.35)),
        )
        self.cell_size = max(
            0.1,
            float(walkability.get("gridCellSize", 0.25)),
        )
        self.obstacles = [
            (
                float(item["x"]) - self.clearance,
                float(item["y"]) - self.clearance,
                float(item["x"]) + float(item["width"]) + self.clearance,
                float(item["y"]) + float(item["height"]) + self.clearance,
            )
            for item in map_payload.get("obstacles", [])
            if float(item.get("width", 0.0)) > 0.0
            and float(item.get("height", 0.0)) > 0.0
        ]

    def is_walkable(self, x: float, y: float) -> bool:
        if not (0.0 <= x <= self.width and 0.0 <= y <= self.height):
            return False
        return not any(
            left <= x <= right and bottom <= y <= top
            for left, bottom, right, top in self.obstacles
        )

    def project(self, x: float, y: float) -> tuple[float, float]:
        x = min(self.width, max(0.0, x))
        y = min(self.height, max(0.0, y))
        if self.is_walkable(x, y):
            return x, y

        maximum_ring = math.ceil(max(self.width, self.height) / self.cell_size)
        for ring in range(1, maximum_ring + 1):
            candidates: list[tuple[float, float, float]] = []
            for dx in range(-ring, ring + 1):
                for dy in (-ring, ring):
                    candidate_x = x + dx * self.cell_size
                    candidate_y = y + dy * self.cell_size
                    if self.is_walkable(candidate_x, candidate_y):
                        candidates.append(
                            (
                                distance((x, y), (candidate_x, candidate_y)),
                                candidate_x,
                                candidate_y,
                            )
                        )
            for dy in range(-ring + 1, ring):
                for dx in (-ring, ring):
                    candidate_x = x + dx * self.cell_size
                    candidate_y = y + dy * self.cell_size
                    if self.is_walkable(candidate_x, candidate_y):
                        candidates.append(
                            (
                                distance((x, y), (candidate_x, candidate_y)),
                                candidate_x,
                                candidate_y,
                            )
                        )
            if candidates:
                _, projected_x, projected_y = min(candidates)
                return projected_x, projected_y
        return x, y


class MapConstrainedEstimator:
    def __init__(self, estimator: object, projector: WalkabilityProjector) -> None:
        self.estimator = estimator
        self.projector = projector

    def reset(self) -> None:
        reset = getattr(self.estimator, "reset", None)
        if callable(reset):
            reset()

    def estimate(self, *args: object) -> Prediction | None:
        prediction = self.estimator.estimate(*args)
        if prediction is None:
            return None
        x, y = self.projector.project(prediction.x, prediction.y)
        return Prediction(
            x=x,
            y=y,
            confidence=prediction.confidence,
            source=prediction.source + "_map_constrained",
        )


class TemporalZoneConsensusEstimator:
    def __init__(
        self,
        estimator: object,
        *,
        width: float,
        height: float,
        required_cross_zone_samples: int = 5,
    ) -> None:
        self.estimator = estimator
        self.width = width
        self.height = height
        self.required_cross_zone_samples = max(2, required_cross_zone_samples)
        self.current: Prediction | None = None
        self.last_timestamp = -1.0
        self.pending_zone = ""
        self.pending_count = 0

    def reset(self) -> None:
        reset = getattr(self.estimator, "reset", None)
        if callable(reset):
            reset()
        self.current = None
        self.last_timestamp = -1.0
        self.pending_zone = ""
        self.pending_count = 0

    def estimate(
        self,
        timestamp: float,
        observed: dict[int, float],
    ) -> Prediction | None:
        candidate = self.estimator.estimate(observed)
        if candidate is None:
            return self.current
        if self.current is None:
            self.current = candidate
            self.last_timestamp = timestamp
            return candidate

        current_zone = zone_for_position(
            self.current.x,
            self.current.y,
            width=self.width,
            height=self.height,
        )
        candidate_zone = zone_for_position(
            candidate.x,
            candidate.y,
            width=self.width,
            height=self.height,
        )
        if candidate_zone != current_zone:
            if candidate_zone == self.pending_zone:
                self.pending_count += 1
            else:
                self.pending_zone = candidate_zone
                self.pending_count = 1
            if self.pending_count < self.required_cross_zone_samples:
                self.last_timestamp = timestamp
                return Prediction(
                    x=self.current.x,
                    y=self.current.y,
                    confidence=min(self.current.confidence, candidate.confidence),
                    source="temporal_zone_hold",
                )
        else:
            self.pending_zone = ""
            self.pending_count = 0

        elapsed = max(0.05, timestamp - self.last_timestamp)
        maximum_step = 0.35 + 1.6 * min(1.5, elapsed)
        delta_x = candidate.x - self.current.x
        delta_y = candidate.y - self.current.y
        candidate_distance = math.hypot(delta_x, delta_y)
        if candidate_distance > maximum_step:
            scale = maximum_step / candidate_distance
            candidate = Prediction(
                x=self.current.x + delta_x * scale,
                y=self.current.y + delta_y * scale,
                confidence=candidate.confidence * 0.8,
                source=candidate.source + "_speed_limited",
            )

        self.current = candidate
        self.last_timestamp = timestamp
        self.pending_zone = ""
        self.pending_count = 0
        return candidate


class TimestampedEstimator:
    def __init__(self, estimator: object) -> None:
        self.estimator = estimator

    def reset(self) -> None:
        reset = getattr(self.estimator, "reset", None)
        if callable(reset):
            reset()

    def estimate(
        self,
        timestamp: float,
        observed: dict[int, float],
    ) -> Prediction | None:
        del timestamp
        return self.estimator.estimate(observed)


class RankCentroidEstimator:
    def __init__(
        self,
        anchors: list[BeaconAnchor],
        *,
        signal_scale_db: float = 4.0,
        maximum_beacons: int = 4,
    ) -> None:
        self.anchors = {anchor.minor: anchor for anchor in anchors}
        self.signal_scale_db = max(1.0, signal_scale_db)
        self.maximum_beacons = max(2, maximum_beacons)

    def estimate(self, observed: dict[int, float]) -> Prediction | None:
        available = sorted(
            (
                (minor, rssi)
                for minor, rssi in observed.items()
                if minor in self.anchors
            ),
            key=lambda item: item[1],
            reverse=True,
        )[: self.maximum_beacons]
        if len(available) < 2:
            return None

        strongest_rssi = available[0][1]
        weights = [
            math.exp((rssi - strongest_rssi) / self.signal_scale_db)
            * self.anchors[minor].reliability
            for minor, rssi in available
        ]
        total_weight = sum(weights)
        x = sum(
            self.anchors[minor].x * weight
            for (minor, _), weight in zip(available, weights)
        ) / total_weight
        y = sum(
            self.anchors[minor].y * weight
            for (minor, _), weight in zip(available, weights)
        ) / total_weight
        dominance = weights[0] / total_weight
        return Prediction(
            x=x,
            y=y,
            confidence=max(0.0, min(1.0, dominance * 1.8)),
            source="rank_centroid",
        )


class RobustHybridEstimator:
    def __init__(
        self,
        anchors: list[BeaconAnchor],
        fingerprints: list[Fingerprint],
        *,
        history_seconds: float = 6.0,
        fingerprint_weight: float = 0.5,
    ) -> None:
        self.fingerprint = FingerprintEstimator(fingerprints)
        self.centroid = RankCentroidEstimator(anchors)
        self.history_seconds = max(0.0, history_seconds)
        self.fingerprint_weight = min(1.0, max(0.0, fingerprint_weight))
        self.history: dict[int, deque[tuple[float, float]]] = defaultdict(deque)

    def reset(self) -> None:
        self.history.clear()

    def estimate(self, timestamp: float, observed: dict[int, float]) -> Prediction | None:
        for minor, rssi in observed.items():
            self.history[minor].append((timestamp, rssi))
        for minor, samples in list(self.history.items()):
            while samples and timestamp - samples[0][0] > self.history_seconds:
                samples.popleft()
            if not samples:
                self.history.pop(minor, None)
        smoothed = {
            minor: statistics.median(rssi for _, rssi in samples)
            for minor, samples in self.history.items()
            if samples
        }
        fingerprint = self.fingerprint.estimate(smoothed)
        centroid = self.centroid.estimate(smoothed)
        if fingerprint is None:
            return centroid
        if centroid is None:
            return fingerprint
        x = fingerprint.x * self.fingerprint_weight + centroid.x * (1.0 - self.fingerprint_weight)
        y = fingerprint.y * self.fingerprint_weight + centroid.y * (1.0 - self.fingerprint_weight)
        confidence = min(fingerprint.confidence, centroid.confidence)
        return Prediction(x=x, y=y, confidence=confidence, source="robust_hybrid")


class BoundedBleCorrectionEstimator:
    """A BLE-only surrogate for the low-frequency correction side of VIO fusion.

    It deliberately does not claim to replay VIO. The bounded correction lets
    the offline benchmark reject BLE candidates that would teleport a live
    visual trajectory.
    """

    def __init__(
        self,
        estimator: object,
        *,
        response_time_seconds: float = 1.8,
        maximum_step_meters: float = 1.8,
        maximum_speed_meters_per_second: float = 1.4,
    ) -> None:
        self.estimator = estimator
        self.response_time_seconds = max(0.2, response_time_seconds)
        self.maximum_step_meters = max(0.2, maximum_step_meters)
        self.maximum_speed_meters_per_second = max(
            0.2, maximum_speed_meters_per_second
        )
        self.current: Prediction | None = None
        self.last_timestamp = -1.0

    def reset(self) -> None:
        reset = getattr(self.estimator, "reset", None)
        if callable(reset):
            reset()
        self.current = None
        self.last_timestamp = -1.0

    def estimate(
        self,
        timestamp: float,
        observed: dict[int, float],
    ) -> Prediction | None:
        candidate = self.estimator.estimate(timestamp, observed)
        if candidate is None:
            return self.current
        if self.current is None:
            self.current = candidate
            self.last_timestamp = timestamp
            return candidate

        elapsed = max(0.05, timestamp - self.last_timestamp)
        alpha = 1.0 - math.exp(-elapsed / self.response_time_seconds)
        delta_x = (candidate.x - self.current.x) * alpha
        delta_y = (candidate.y - self.current.y) * alpha
        proposed_step = math.hypot(delta_x, delta_y)
        maximum_step = min(
            self.maximum_step_meters,
            0.35 + elapsed * self.maximum_speed_meters_per_second,
        )
        if proposed_step > maximum_step:
            scale = maximum_step / proposed_step
            delta_x *= scale
            delta_y *= scale

        self.current = Prediction(
            x=self.current.x + delta_x,
            y=self.current.y + delta_y,
            confidence=min(self.current.confidence, candidate.confidence),
            source=candidate.source + "_bounded_ble_correction",
        )
        self.last_timestamp = timestamp
        return self.current


def zone_for_position(
    x: float,
    y: float,
    *,
    width: float,
    height: float,
) -> str:
    column = min(2, max(0, int(x / max(0.01, width / 3.0))))
    row = min(1, max(0, int(y / max(0.01, height / 2.0))))
    return f"r{row + 1}c{column + 1}"


def summarize_errors(errors: list[float]) -> dict[str, float | int]:
    return {
        "sampleCount": len(errors),
        "meanErrorMeters": statistics.fmean(errors) if errors else -1.0,
        "medianErrorMeters": percentile(errors, 0.5),
        "p90ErrorMeters": percentile(errors, 0.9),
        "maximumErrorMeters": max(errors) if errors else -1.0,
    }


def _pearson(left: list[float], right: list[float]) -> float:
    if len(left) != len(right) or len(left) < 2:
        return 0.0
    left_mean = statistics.fmean(left)
    right_mean = statistics.fmean(right)
    numerator = sum(
        (left_value - left_mean) * (right_value - right_mean)
        for left_value, right_value in zip(left, right)
    )
    denominator = math.sqrt(
        sum((value - left_mean) ** 2 for value in left)
        * sum((value - right_mean) ** 2 for value in right)
    )
    return numerator / denominator if denominator > 1e-9 else 0.0


def _training_consistency(
    anchors: list[BeaconAnchor],
    fingerprints: list[Fingerprint],
) -> dict[str, object]:
    errors: list[float] = []
    same_position_count = 0
    for target in fingerprints:
        estimator = FingerprintEstimator(
            [
                point
                for point in fingerprints
                if point.fingerprint_id != target.fingerprint_id
            ],
            neighbor_count=1,
            minimum_matches=4,
        )
        prediction = estimator.estimate(target.signals)
        if prediction is None:
            continue
        error = distance((prediction.x, prediction.y), (target.x, target.y))
        errors.append(error)
        same_position_count += error <= 0.5

    beacon_distance_correlations: list[dict[str, object]] = []
    for anchor in anchors:
        distances: list[float] = []
        signal_strengths: list[float] = []
        for point in fingerprints:
            if anchor.minor not in point.signals:
                continue
            distances.append(distance((anchor.x, anchor.y), (point.x, point.y)))
            signal_strengths.append(point.signals[anchor.minor])
        beacon_distance_correlations.append(
            {
                "minor": anchor.minor,
                "sampleCount": len(distances),
                "distanceToRssiPearson": _pearson(distances, signal_strengths),
            }
        )
    return {
        **summarize_errors(errors),
        "samePositionWithinHalfMeterCount": same_position_count,
        "samePositionWithinHalfMeterRate": (
            same_position_count / len(errors) if errors else 0.0
        ),
        "beaconDistanceCorrelations": beacon_distance_correlations,
    }


def _select_hybrid_weight_from_training(
    anchors: list[BeaconAnchor],
    fingerprints: list[Fingerprint],
) -> dict[str, object]:
    rows: list[dict[str, float | int]] = []
    for weight in (0.35, 0.5, 0.65, 0.8):
        errors: list[float] = []
        for target in fingerprints:
            estimator = RobustHybridEstimator(
                anchors,
                [
                    point
                    for point in fingerprints
                    if point.fingerprint_id != target.fingerprint_id
                ],
                history_seconds=0.0,
                fingerprint_weight=weight,
            )
            prediction = estimator.estimate(0.0, target.signals)
            if prediction is not None:
                errors.append(
                    distance(
                        (prediction.x, prediction.y),
                        (target.x, target.y),
                    )
                )
        metrics = summarize_errors(errors)
        score = (
            float(metrics["meanErrorMeters"])
            + 0.5 * float(metrics["p90ErrorMeters"])
            + 0.25 * float(metrics["maximumErrorMeters"])
        )
        rows.append(
            {
                "fingerprintWeight": weight,
                **metrics,
                "selectionScore": score,
            }
        )
    selected = min(rows, key=lambda row: float(row["selectionScore"]))
    return {
        "method": (
            "Leave-one-capture-out training-only selection. Validation "
            "coordinates are not read by this procedure."
        ),
        "objective": "mean + 0.5 * P90 + 0.25 * maximum error",
        "candidates": rows,
        "selectedFingerprintWeight": selected["fingerprintWeight"],
    }


def _checkpoint_recorded_metrics(validation: dict[str, object]) -> dict[str, object]:
    errors: list[float] = []
    zone_correct = 0
    zone_total = 0
    width = 19.64
    height = 15.35
    for checkpoint in validation["checkpoints"]:
        truth = (
            float(checkpoint["groundTruthMapX"]),
            float(checkpoint["groundTruthMapY"]),
        )
        truth_zone = zone_for_position(*truth, width=width, height=height)
        for sample in checkpoint["samples"]:
            if not sample.get("hasEstimatedPosition", False):
                continue
            predicted = (
                float(sample["estimatedMapX"]),
                float(sample["estimatedMapY"]),
            )
            errors.append(distance(predicted, truth))
            zone_total += 1
            zone_correct += (
                zone_for_position(*predicted, width=width, height=height)
                == truth_zone
            )
    metrics = summarize_errors(errors)
    metrics["zoneAccuracy"] = zone_correct / zone_total if zone_total else -1.0
    return metrics


def _recorded_continuity_metrics(
    samples: list[dict[str, object]],
) -> dict[str, object]:
    positions = [
        (
            float(sample.get("sessionElapsedSeconds", 0.0)),
            (
                float(sample["estimatedMapX"]),
                float(sample["estimatedMapY"]),
            ),
        )
        for sample in sorted(
            samples,
            key=lambda item: float(item.get("sessionElapsedSeconds", 0.0)),
        )
        if sample.get("hasEstimatedPosition", False)
    ]
    steps: list[float] = []
    jump_count = 0
    for (former_time, former), (latter_time, latter) in zip(
        positions,
        positions[1:],
        strict=False,
    ):
        interval = latter_time - former_time
        if interval <= 0.0:
            continue
        step = distance(former, latter)
        steps.append(step)
        if interval <= 1.5 and step >= 2.0:
            jump_count += 1
    duration = (
        positions[-1][0] - positions[0][0]
        if len(positions) >= 2
        else 0.0
    )
    return {
        "sampleCount": len(positions),
        "positionUpdateRateHz": (
            (len(positions) - 1) / duration
            if duration > 0.0
            else 0.0
        ),
        "medianStepMeters": percentile(steps, 0.5),
        "p90StepMeters": percentile(steps, 0.9),
        "maximumStepMeters": max(steps) if steps else -1.0,
        "jumpCount": jump_count,
        "estimatedPathLengthMeters": sum(steps),
    }


def _validation_evidence_quality(
    validation: dict[str, object],
) -> dict[str, object]:
    checkpoints = list(validation.get("checkpoints", []))
    checkpoint_samples = [
        sample
        for checkpoint in checkpoints
        for sample in checkpoint.get("samples", [])
    ]
    route_samples = sorted(
        validation.get("routeSamples", []),
        key=lambda item: float(item.get("sessionElapsedSeconds", 0.0)),
    )
    checkpoint_counts = [
        len(checkpoint.get("samples", []))
        for checkpoint in checkpoints
    ]

    def coverage(samples: list[dict[str, object]], key: str) -> float:
        return (
            sum(bool(sample.get(key, False)) for sample in samples) / len(samples)
            if samples
            else 0.0
        )

    raw_ble_coverage = (
        sum(
            bool(parse_beacon_payload(str(sample.get("rawBeaconPayload", ""))))
            for sample in checkpoint_samples
        )
        / len(checkpoint_samples)
        if checkpoint_samples
        else 0.0
    )
    timestamps_monotonic = all(
        float(latter.get("sessionElapsedSeconds", 0.0))
        >= float(former.get("sessionElapsedSeconds", 0.0))
        for former, latter in zip(route_samples, route_samples[1:], strict=False)
    )
    ground_truth_finite = all(
        math.isfinite(float(checkpoint.get("groundTruthMapX", math.nan)))
        and math.isfinite(float(checkpoint.get("groundTruthMapY", math.nan)))
        for checkpoint in checkpoints
    )
    median_checkpoint_samples = (
        statistics.median(checkpoint_counts)
        if checkpoint_counts
        else 0.0
    )
    gyro_coverage = coverage(route_samples, "hasGyroscopeHeading")
    camera_coverage = coverage(route_samples, "hasCameraHeading")
    compass_coverage = coverage(route_samples, "hasCompassHeading")
    expected_heading_count = sum(
        float(checkpoint.get("expectedHeadingDegrees", -1.0)) >= 0.0
        for checkpoint in checkpoints
    )
    ble_ready = (
        len(checkpoints) >= 8
        and median_checkpoint_samples >= 8
        and raw_ble_coverage >= 0.9
        and timestamps_monotonic
        and ground_truth_finite
    )
    fusion_ready = (
        ble_ready
        and len(route_samples) >= 20
        and gyro_coverage >= 0.8
        and camera_coverage >= 0.8
    )
    heading_ready = (
        fusion_ready
        and expected_heading_count >= 3
    )
    flags: list[str] = []
    if len(checkpoints) < 8:
        flags.append("fewer_than_eight_validation_checkpoints")
    if median_checkpoint_samples < 8:
        flags.append("insufficient_checkpoint_samples")
    if raw_ble_coverage < 0.9:
        flags.append("raw_ble_coverage_below_90_percent")
    if not timestamps_monotonic:
        flags.append("route_timestamps_not_monotonic")
    if not ground_truth_finite:
        flags.append("invalid_ground_truth_coordinate")
    if gyro_coverage < 0.8:
        flags.append("gyroscope_coverage_below_80_percent")
    if camera_coverage < 0.8:
        flags.append("camera_pose_coverage_below_80_percent")
    if expected_heading_count < 3:
        flags.append("insufficient_heading_ground_truth")
    return {
        "checkpointCount": len(checkpoints),
        "checkpointSampleCount": len(checkpoint_samples),
        "medianSamplesPerCheckpoint": median_checkpoint_samples,
        "routeSampleCount": len(route_samples),
        "rawBleCoverage": raw_ble_coverage,
        "gyroscopeCoverage": gyro_coverage,
        "cameraPoseCoverage": camera_coverage,
        "compassCoverage": compass_coverage,
        "expectedHeadingCheckpointCount": expected_heading_count,
        "timestampsMonotonic": timestamps_monotonic,
        "groundTruthFinite": ground_truth_finite,
        "bleBenchmarkReady": ble_ready,
        "fusionBenchmarkReady": fusion_ready,
        "headingBenchmarkReady": heading_ready,
        "flags": flags,
    }


def _summarize_convergence(
    checkpoint_series: list[list[tuple[float, float]]],
    *,
    threshold_meters: float = 4.0,
    required_consecutive_samples: int = 2,
) -> dict[str, object]:
    convergence_times: list[float] = []
    converged_count = 0
    for series in checkpoint_series:
        ordered = sorted(series)
        duration = max((elapsed for elapsed, _ in ordered), default=0.0)
        convergence_time: float | None = None
        for index in range(
            0,
            max(0, len(ordered) - required_consecutive_samples + 1),
        ):
            window = ordered[index : index + required_consecutive_samples]
            if all(error <= threshold_meters for _, error in window):
                convergence_time = window[0][0]
                break
        if convergence_time is not None:
            converged_count += 1
            convergence_times.append(convergence_time)
        else:
            convergence_times.append(duration + 1.0)
    checkpoint_count = len(checkpoint_series)
    return {
        "checkpointCount": checkpoint_count,
        "thresholdMeters": threshold_meters,
        "requiredConsecutiveSamples": required_consecutive_samples,
        "convergedCheckpointCount": converged_count,
        "convergenceRate": (
            converged_count / checkpoint_count if checkpoint_count else 0.0
        ),
        "medianConvergenceSeconds": percentile(convergence_times, 0.5),
        "p90ConvergenceSeconds": percentile(convergence_times, 0.9),
    }


def _checkpoint_recorded_latency(
    validation: dict[str, object],
) -> dict[str, object]:
    series: list[list[tuple[float, float]]] = []
    for checkpoint in validation["checkpoints"]:
        truth = (
            float(checkpoint["groundTruthMapX"]),
            float(checkpoint["groundTruthMapY"]),
        )
        checkpoint_series: list[tuple[float, float]] = []
        for sample in checkpoint["samples"]:
            if not sample.get("hasEstimatedPosition", False):
                continue
            checkpoint_series.append(
                (
                    float(sample.get("elapsedSeconds", 0.0)),
                    distance(
                        (
                            float(sample["estimatedMapX"]),
                            float(sample["estimatedMapY"]),
                        ),
                        truth,
                    ),
                )
            )
        series.append(checkpoint_series)
    return _summarize_convergence(series)


def _candidate_checkpoint_metrics(
    validation: dict[str, object],
    estimator_factory: object,
    width: float,
    height: float,
) -> tuple[dict[str, object], list[dict[str, object]], dict[str, object]]:
    estimator = estimator_factory()
    errors: list[float] = []
    zone_correct = 0
    zone_total = 0
    checkpoint_rows: list[dict[str, object]] = []
    convergence_series: list[list[tuple[float, float]]] = []
    for checkpoint in validation["checkpoints"]:
        estimator.reset()
        truth = (
            float(checkpoint["groundTruthMapX"]),
            float(checkpoint["groundTruthMapY"]),
        )
        truth_zone = zone_for_position(*truth, width=width, height=height)
        checkpoint_errors: list[float] = []
        checkpoint_convergence: list[tuple[float, float]] = []
        for sample in checkpoint["samples"]:
            prediction = estimator.estimate(
                float(sample["sessionElapsedSeconds"]),
                parse_beacon_payload(str(sample.get("rawBeaconPayload", ""))),
            )
            if prediction is None:
                continue
            error = distance((prediction.x, prediction.y), truth)
            errors.append(error)
            checkpoint_errors.append(error)
            checkpoint_convergence.append(
                (float(sample.get("elapsedSeconds", 0.0)), error)
            )
            zone_total += 1
            zone_correct += (
                zone_for_position(
                    prediction.x,
                    prediction.y,
                    width=width,
                    height=height,
                )
                == truth_zone
            )
        row = {"checkpointId": checkpoint["checkpointId"], **summarize_errors(checkpoint_errors)}
        checkpoint_rows.append(row)
        convergence_series.append(checkpoint_convergence)
    metrics = summarize_errors(errors)
    metrics["zoneAccuracy"] = zone_correct / zone_total if zone_total else -1.0
    return metrics, checkpoint_rows, _summarize_convergence(convergence_series)


def _candidate_continuity_metrics(
    validation: dict[str, object],
    estimator_factory: object,
) -> dict[str, object]:
    estimator = estimator_factory()
    predictions: list[tuple[float, Prediction]] = []
    for sample in sorted(
        validation.get("routeSamples", []),
        key=lambda item: float(item["sessionElapsedSeconds"]),
    ):
        timestamp = float(sample["sessionElapsedSeconds"])
        prediction = estimator.estimate(
            timestamp,
            parse_beacon_payload(str(sample.get("rawBeaconPayload", ""))),
        )
        if prediction is not None:
            predictions.append((timestamp, prediction))

    steps: list[float] = []
    intervals: list[float] = []
    jump_count = 0
    for (former_time, former), (latter_time, latter) in zip(
        predictions,
        predictions[1:],
        strict=False,
    ):
        interval = latter_time - former_time
        if interval <= 0.0:
            continue
        step = distance((former.x, former.y), (latter.x, latter.y))
        intervals.append(interval)
        steps.append(step)
        if interval <= 1.5 and step >= 2.0:
            jump_count += 1
    duration = (
        predictions[-1][0] - predictions[0][0]
        if len(predictions) >= 2
        else 0.0
    )
    return {
        "sampleCount": len(predictions),
        "positionUpdateRateHz": (
            (len(predictions) - 1) / duration if duration > 0.0 else 0.0
        ),
        "medianStepMeters": percentile(steps, 0.5),
        "p90StepMeters": percentile(steps, 0.9),
        "maximumStepMeters": max(steps) if steps else -1.0,
        "jumpCount": jump_count,
        "estimatedPathLengthMeters": sum(steps),
    }


def _heading_diagnostics(validation: dict[str, object]) -> dict[str, object]:
    expected: list[float] = []
    observed: list[float] = []
    errors: list[float] = []
    sources: set[str] = set()
    for checkpoint in validation["checkpoints"]:
        expected_heading = float(checkpoint.get("expectedHeadingDegrees", -1.0))
        checkpoint_headings = [
            float(sample["headingDegrees"])
            for sample in checkpoint["samples"]
            if "headingDegrees" in sample
        ]
        if expected_heading >= 0.0 and checkpoint_headings:
            expected.append(expected_heading)
            observed.append(statistics.median(checkpoint_headings))
        errors.extend(
            float(sample["headingErrorDegrees"])
            for sample in checkpoint["samples"]
            if float(sample.get("headingErrorDegrees", -1.0)) >= 0.0
        )
        sources.update(
            str(sample.get("headingSource", ""))
            for sample in checkpoint["samples"]
            if sample.get("headingSource")
        )
    observed_span = max(observed) - min(observed) if observed else -1.0
    expected_span = max(expected) - min(expected) if expected else -1.0
    frozen = expected_span >= 90.0 and 0.0 <= observed_span <= 15.0
    return {
        "sampleCount": len(errors),
        "meanAbsoluteErrorDegrees": statistics.fmean(errors) if errors else -1.0,
        "expectedHeadingSpanDegrees": expected_span,
        "observedHeadingSpanDegrees": observed_span,
        "headingSources": sorted(sources),
        "frozenRelativeHeadingDetected": frozen,
        "replayableWithCurrentDataset": False,
        "reason": (
            "The validation payload stores fused heading but not raw gyroscope attitude. "
            "It proves the old output was frozen, but a new build is required to validate the gyroscope-first fix."
        ),
    }


def _visual_inertial_anchor_replay(
    validation: dict[str, object],
    *,
    width: float,
    height: float,
) -> dict[str, object]:
    checkpoints = list(validation.get("checkpoints", []))
    route_samples = sorted(
        validation.get("routeSamples", []),
        key=lambda item: float(item.get("sessionElapsedSeconds", 0.0)),
    )

    def is_camera_sample(sample: dict[str, object]) -> bool:
        return (
            bool(sample.get("hasCameraHeading", False))
            and all(
                key in sample
                for key in (
                    "cameraWorldX",
                    "cameraWorldZ",
                    "trackingWorldToMapYawOffsetDegrees",
                )
            )
        )

    anchor_checkpoint_index = -1
    anchor_checkpoint: dict[str, object] | None = None
    anchor_sample: dict[str, object] | None = None
    for index, checkpoint in enumerate(checkpoints):
        camera_samples = [
            sample
            for sample in checkpoint.get("samples", [])
            if is_camera_sample(sample)
        ]
        if camera_samples:
            anchor_checkpoint_index = index
            anchor_checkpoint = checkpoint
            anchor_sample = min(
                camera_samples,
                key=lambda item: float(item.get("sessionElapsedSeconds", 0.0)),
            )
            break

    route_camera_samples = [sample for sample in route_samples if is_camera_sample(sample)]
    route_coverage = (
        len(route_camera_samples) / len(route_samples)
        if route_samples
        else 0.0
    )
    if anchor_checkpoint is None or anchor_sample is None:
        return {
            "available": False,
            "reason": (
                "No labelled checkpoint contains raw AR camera pose and the "
                "recorded world-to-map yaw transform."
            ),
            "routeCameraPoseCoverage": route_coverage,
            "usesOnlyFirstGroundTruthAsAnchor": True,
            "evaluationGroundTruthUsedForEstimation": False,
        }

    anchor_truth = (
        float(anchor_checkpoint["groundTruthMapX"]),
        float(anchor_checkpoint["groundTruthMapY"]),
    )
    anchor_camera = (
        float(anchor_sample["cameraWorldX"]),
        float(anchor_sample["cameraWorldZ"]),
    )
    anchor_time = float(anchor_sample.get("sessionElapsedSeconds", 0.0))
    yaw_offset_degrees = float(
        anchor_sample["trackingWorldToMapYawOffsetDegrees"]
    )
    radians = math.radians(yaw_offset_degrees)
    cos_yaw = math.cos(radians)
    sin_yaw = math.sin(radians)

    def predict(sample: dict[str, object]) -> Prediction:
        world_x = float(sample["cameraWorldX"]) - anchor_camera[0]
        world_z = float(sample["cameraWorldZ"]) - anchor_camera[1]
        map_x = anchor_truth[0] + world_x * cos_yaw + world_z * sin_yaw
        map_y = anchor_truth[1] - world_x * sin_yaw + world_z * cos_yaw
        return Prediction(
            x=min(width, max(0.0, map_x)),
            y=min(height, max(0.0, map_y)),
            confidence=1.0,
            source="visual_inertial_anchor_replay",
        )

    errors: list[float] = []
    checkpoint_rows: list[dict[str, object]] = []
    convergence_series: list[list[tuple[float, float]]] = []
    zone_correct = 0
    zone_total = 0
    heading_errors: list[float] = []
    for checkpoint_index, checkpoint in enumerate(checkpoints):
        if checkpoint_index <= anchor_checkpoint_index:
            continue
        truth = (
            float(checkpoint["groundTruthMapX"]),
            float(checkpoint["groundTruthMapY"]),
        )
        truth_zone = zone_for_position(*truth, width=width, height=height)
        checkpoint_errors: list[float] = []
        checkpoint_convergence: list[tuple[float, float]] = []
        expected_heading = float(checkpoint.get("expectedHeadingDegrees", -1.0))
        for sample in checkpoint.get("samples", []):
            if not is_camera_sample(sample):
                continue
            prediction = predict(sample)
            error = distance((prediction.x, prediction.y), truth)
            errors.append(error)
            checkpoint_errors.append(error)
            checkpoint_convergence.append(
                (float(sample.get("elapsedSeconds", 0.0)), error)
            )
            zone_total += 1
            zone_correct += (
                zone_for_position(
                    prediction.x,
                    prediction.y,
                    width=width,
                    height=height,
                )
                == truth_zone
            )
            if expected_heading >= 0.0 and "rawCameraHeadingDegrees" in sample:
                predicted_heading = (
                    float(sample["rawCameraHeadingDegrees"]) + yaw_offset_degrees
                ) % 360.0
                heading_errors.append(
                    abs(
                        (
                            predicted_heading
                            - expected_heading
                            + 180.0
                        )
                        % 360.0
                        - 180.0
                    )
                )
        checkpoint_rows.append(
            {
                "checkpointId": checkpoint["checkpointId"],
                **summarize_errors(checkpoint_errors),
            }
        )
        convergence_series.append(checkpoint_convergence)

    predictions = [
        (
            float(sample.get("sessionElapsedSeconds", 0.0)),
            predict(sample),
        )
        for sample in route_camera_samples
        if float(sample.get("sessionElapsedSeconds", 0.0)) >= anchor_time
    ]
    steps: list[float] = []
    jump_count = 0
    for (former_time, former), (latter_time, latter) in zip(
        predictions,
        predictions[1:],
        strict=False,
    ):
        interval = latter_time - former_time
        if interval <= 0.0:
            continue
        step = distance((former.x, former.y), (latter.x, latter.y))
        steps.append(step)
        if interval <= 1.5 and step >= 2.0:
            jump_count += 1
    duration = (
        predictions[-1][0] - predictions[0][0]
        if len(predictions) >= 2
        else 0.0
    )
    metrics = summarize_errors(errors)
    metrics["zoneAccuracy"] = zone_correct / zone_total if zone_total else -1.0
    available = (
        route_coverage >= 0.8
        and len(checkpoint_rows) >= 2
        and metrics["sampleCount"] > 0
    )
    return {
        "available": available,
        "reason": (
            "Replay uses the first labelled checkpoint as the only absolute "
            "position anchor. Later ground-truth coordinates are used only for scoring."
            if available
            else "Raw camera coverage or labelled post-anchor checkpoints are insufficient."
        ),
        "anchorCheckpointId": anchor_checkpoint["checkpointId"],
        "anchorCheckpointIndex": anchor_checkpoint_index,
        "anchorSessionElapsedSeconds": anchor_time,
        "anchorWorldToMapYawOffsetDegrees": yaw_offset_degrees,
        "usesOnlyFirstGroundTruthAsAnchor": True,
        "evaluationGroundTruthUsedForEstimation": False,
        "routeCameraPoseCoverage": route_coverage,
        "checkpointMetrics": metrics,
        "checkpointBreakdown": checkpoint_rows,
        "latencyMetrics": _summarize_convergence(convergence_series),
        "continuityMetrics": {
            "sampleCount": len(predictions),
            "positionUpdateRateHz": (
                (len(predictions) - 1) / duration
                if duration > 0.0
                else 0.0
            ),
            "medianStepMeters": percentile(steps, 0.5),
            "p90StepMeters": percentile(steps, 0.9),
            "maximumStepMeters": max(steps) if steps else -1.0,
            "jumpCount": jump_count,
            "estimatedPathLengthMeters": sum(steps),
        },
        "headingMetrics": {
            "sampleCount": len(heading_errors),
            "meanAbsoluteErrorDegrees": (
                statistics.fmean(heading_errors) if heading_errors else -1.0
            ),
            "p90AbsoluteErrorDegrees": percentile(heading_errors, 0.9),
        },
    }


def build_benchmark_report(
    map_payload: dict[str, object],
    validation: dict[str, object],
) -> dict[str, object]:
    anchors, fingerprints = load_model(map_payload)
    validation_derived_fingerprints = [
        point
        for point in map_payload.get("beaconFingerprints", [])
        if (
            str(point.get("id", "")).lower().startswith("validation_")
            or point.get("sourceValidationSessionId")
            or str(point.get("datasetRole", "training")).lower() != "training"
        )
    ]
    width = float(
        map_payload.get("mapSize", {}).get(
            "width",
            map_payload.get("mapSize", {}).get("measuredWidth", 19.64),
        )
    )
    height = float(map_payload.get("mapSize", {}).get("height", 15.35))
    recorded = _checkpoint_recorded_metrics(validation)
    recorded_latency = _checkpoint_recorded_latency(validation)
    recorded_continuity = validation.get("summary", {})
    report_path = validation.get("_sourcePath", "")
    evidence_quality = _validation_evidence_quality(validation)
    projector = WalkabilityProjector(map_payload)
    hybrid_weight_selection = _select_hybrid_weight_from_training(
        anchors, fingerprints
    )
    visual_inertial_replay = _visual_inertial_anchor_replay(
        validation,
        width=width,
        height=height,
    )
    if visual_inertial_replay["available"]:
        anchor_checkpoint_index = int(
            visual_inertial_replay["anchorCheckpointIndex"]
        )
        anchor_time = float(
            visual_inertial_replay["anchorSessionElapsedSeconds"]
        )
        comparison_validation = {
            "checkpoints": validation["checkpoints"][
                anchor_checkpoint_index + 1 :
            ],
            "routeSamples": [
                sample
                for sample in validation.get("routeSamples", [])
                if float(sample.get("sessionElapsedSeconds", 0.0)) >= anchor_time
            ],
        }
        comparison_recorded_metrics = _checkpoint_recorded_metrics(
            comparison_validation
        )
        comparison_recorded_latency = _checkpoint_recorded_latency(
            comparison_validation
        )
        comparison_recorded_continuity = _recorded_continuity_metrics(
            comparison_validation["routeSamples"]
        )
        visual_metrics = visual_inertial_replay["checkpointMetrics"]
        visual_latency = visual_inertial_replay["latencyMetrics"]
        visual_continuity = visual_inertial_replay["continuityMetrics"]
        visual_coverage = (
            visual_metrics["sampleCount"]
            / comparison_recorded_metrics["sampleCount"]
            if comparison_recorded_metrics["sampleCount"] > 0
            else 0.0
        )
        visual_passes_accuracy = (
            visual_coverage >= 0.9
            and visual_metrics["medianErrorMeters"] >= 0.0
            and visual_metrics["p90ErrorMeters"] >= 0.0
            and visual_metrics["medianErrorMeters"]
            < comparison_recorded_metrics["medianErrorMeters"]
            and visual_metrics["p90ErrorMeters"]
            < comparison_recorded_metrics["p90ErrorMeters"]
        )
        visual_passes_continuity = (
            visual_continuity["jumpCount"]
            < comparison_recorded_continuity["jumpCount"]
        )
        visual_passes_latency = (
            visual_latency["convergenceRate"]
            >= comparison_recorded_latency["convergenceRate"]
            and visual_latency["medianConvergenceSeconds"]
            <= comparison_recorded_latency["medianConvergenceSeconds"]
            and visual_latency["p90ConvergenceSeconds"]
            <= comparison_recorded_latency["p90ConvergenceSeconds"]
        )
        visual_inertial_replay.update(
            {
                "recordedComparison": {
                    "checkpointMetrics": comparison_recorded_metrics,
                    "latencyMetrics": comparison_recorded_latency,
                    "continuityMetrics": comparison_recorded_continuity,
                },
                "validationCoverage": visual_coverage,
                "passesEvidenceQualityGate": evidence_quality[
                    "fusionBenchmarkReady"
                ],
                "passesAccuracyGate": visual_passes_accuracy,
                "passesContinuityGate": visual_passes_continuity,
                "passesLatencyGate": visual_passes_latency,
                "eligibleForRuntime": (
                    evidence_quality["fusionBenchmarkReady"]
                    and visual_passes_accuracy
                    and visual_passes_continuity
                    and visual_passes_latency
                ),
            }
        )
    else:
        visual_inertial_replay.update(
            {
                "passesEvidenceQualityGate": False,
                "passesAccuracyGate": False,
                "passesContinuityGate": False,
                "passesLatencyGate": False,
                "eligibleForRuntime": False,
            }
        )
    selected_hybrid_weight = float(
        hybrid_weight_selection["selectedFingerprintWeight"]
    )
    candidate_specs = {
        "robustHybridBle": {
            "description": (
                "Six-second per-beacon median, device-bias-tolerant fingerprint estimate, "
                "and RSSI-rank anchor centroid blended 50/50."
            ),
            "factory": lambda: RobustHybridEstimator(anchors, fingerprints),
        },
        "orientationRobustZoneFingerprint": {
            "description": (
                "Opposite-heading captures merged by position, robust beacon residuals, "
                "and coarse-zone-first fingerprint selection."
            ),
            "factory": lambda: TimestampedEstimator(
                ZoneGatedFingerprintEstimator(
                    fingerprints,
                    width=width,
                    height=height,
                )
            ),
        },
        "mapConstrainedZoneFingerprint": {
            "description": (
                "Orientation-robust zone fingerprint with estimates inside measured "
                "obstacles projected to the nearest clearance-safe map point."
            ),
            "factory": lambda: TimestampedEstimator(
                MapConstrainedEstimator(
                    ZoneGatedFingerprintEstimator(
                        fingerprints,
                        width=width,
                        height=height,
                    ),
                    projector,
                )
            ),
        },
        "temporalZoneConsensusBleOnly": {
            "description": (
                "Map-constrained zone fingerprint with five-sample cross-zone consensus "
                "and a pedestrian speed limit. This BLE-only temporal baseline measures "
                "the lag-versus-jump tradeoff; it is not the intended VIO fusion."
            ),
            "factory": lambda: TemporalZoneConsensusEstimator(
                MapConstrainedEstimator(
                    ZoneGatedFingerprintEstimator(
                        fingerprints,
                        width=width,
                        height=height,
                    ),
                    projector,
                ),
                width=width,
                height=height,
            ),
        },
        "trainingSelectedBoundedBleCorrection": {
            "description": (
                "Training-only selected robust hybrid estimate, projected to "
                "walkable space and applied as a physically bounded low-frequency "
                "BLE correction. This is a conservative surrogate for the BLE side "
                "of VIO fusion, not a replay of missing camera poses."
            ),
            "factory": lambda: BoundedBleCorrectionEstimator(
                MapConstrainedEstimator(
                    RobustHybridEstimator(
                        anchors,
                        fingerprints,
                        history_seconds=3.0,
                        fingerprint_weight=selected_hybrid_weight,
                    ),
                    projector,
                ),
            ),
        },
    }
    # The recorded continuity values are recomputed by the server report, so use
    # the session's report when available. Missing values keep the deployment gate closed.
    recorded_jump_count = validation.get("_recordedJumpCount", -1)
    candidates: dict[str, object] = {}
    for candidate_key, specification in candidate_specs.items():
        factory = specification["factory"]
        (
            checkpoint_metrics,
            checkpoint_rows,
            latency_metrics,
        ) = _candidate_checkpoint_metrics(
            validation,
            factory,
            width,
            height,
        )
        continuity_metrics = _candidate_continuity_metrics(validation, factory)
        coverage = (
            checkpoint_metrics["sampleCount"] / recorded["sampleCount"]
            if recorded["sampleCount"] > 0
            else 0.0
        )
        passes_accuracy = (
            coverage >= 0.9
            and checkpoint_metrics["medianErrorMeters"] >= 0.0
            and checkpoint_metrics["p90ErrorMeters"] >= 0.0
            and checkpoint_metrics["medianErrorMeters"]
            < recorded["medianErrorMeters"]
            and checkpoint_metrics["p90ErrorMeters"]
            < recorded["p90ErrorMeters"]
        )
        passes_continuity = (
            recorded_jump_count >= 0
            and continuity_metrics["jumpCount"] < recorded_jump_count
        )
        passes_latency = (
            latency_metrics["convergenceRate"]
            >= recorded_latency["convergenceRate"]
            and latency_metrics["medianConvergenceSeconds"]
            <= recorded_latency["medianConvergenceSeconds"]
            and latency_metrics["p90ConvergenceSeconds"]
            <= recorded_latency["p90ConvergenceSeconds"]
        )
        candidates[candidate_key] = {
            "description": specification["description"],
            "checkpointMetrics": checkpoint_metrics,
            "continuityMetrics": continuity_metrics,
            "latencyMetrics": latency_metrics,
            "checkpointBreakdown": checkpoint_rows,
            "validationCoverage": coverage,
            "passesAccuracyGate": passes_accuracy,
            "passesContinuityGate": passes_continuity,
            "passesLatencyGate": passes_latency,
            "passesEvidenceQualityGate": (
                evidence_quality["bleBenchmarkReady"]
                and not validation_derived_fingerprints
            ),
            "eligibleForRuntime": (
                evidence_quality["bleBenchmarkReady"]
                and not validation_derived_fingerprints
                and passes_accuracy
                and passes_continuity
                and passes_latency
            ),
        }
    eligible_candidates = [
        key
        for key, candidate in candidates.items()
        if candidate["eligibleForRuntime"]
    ]
    if visual_inertial_replay["eligibleForRuntime"]:
        eligible_candidates.append("visualInertialAnchorReplay")
    return {
        "schemaVersion": 1,
        "createdAtUtc": datetime.now(timezone.utc).isoformat(),
        "dataSplit": {
            "trainingSource": "map.beaconFingerprints",
            "trainingFingerprintCount": len(fingerprints),
            "trainingUniquePositionCount": len(
                {(round(point.x, 3), round(point.y, 3)) for point in fingerprints}
            ),
            "validationSource": report_path,
            "validationCheckpointCount": len(validation["checkpoints"]),
            "validationSamplesUsedForTraining": 0,
            "validationDerivedFingerprintCountExcluded": len(
                validation_derived_fingerprints
            ),
            "leakageDetected": bool(validation_derived_fingerprints),
        },
        "trainingConsistency": _training_consistency(anchors, fingerprints),
        "validationEvidenceQuality": evidence_quality,
        "trainingOnlyHyperparameterSelection": hybrid_weight_selection,
        "zoneDefinition": {
            "type": "fixed_3_by_2_grid",
            "widthMeters": width,
            "heightMeters": height,
        },
        "recordedRuntime": {
            "checkpointMetrics": recorded,
            "latencyMetrics": recorded_latency,
            "continuitySummaryFromSession": recorded_continuity,
        },
        "candidates": candidates,
        "visualInertialAnchorReplay": visual_inertial_replay,
        "heading": _heading_diagnostics(validation),
        "conclusion": {
            "runtimePositionAlgorithmChanged": False,
            "candidateApprovedForIntegration": bool(eligible_candidates),
            "eligibleCandidates": eligible_candidates,
            "reason": (
                "At least one candidate satisfies the independent accuracy, continuity, "
                "and convergence-latency gates."
                if eligible_candidates
                else "No offline BLE candidate improves independent median, P90, "
                "route continuity, and convergence latency at the same time. "
                "BLE remains an absolute initialization "
                "and low-frequency correction source; continuous motion requires visual-inertial tracking."
            ),
            "visualInertialReplayAvailable": visual_inertial_replay["available"],
            "visualInertialReplayReason": (
                visual_inertial_replay["reason"]
            ),
        },
    }


def render_markdown(report: dict[str, object]) -> str:
    recorded = report["recordedRuntime"]["checkpointMetrics"]
    recorded_latency = report["recordedRuntime"]["latencyMetrics"]
    heading = report["heading"]
    visual_inertial = report["visualInertialAnchorReplay"]
    split = report["dataSplit"]
    consistency = report["trainingConsistency"]
    evidence = report["validationEvidenceQuality"]
    lines = [
        "# Localization replay benchmark",
        "",
        "## Data split",
        "",
        f"- Training fingerprints: {split['trainingFingerprintCount']} "
        f"({split['trainingUniquePositionCount']} unique positions)",
        f"- Validation checkpoints: {split['validationCheckpointCount']}",
        "- Validation samples used for training: 0",
        f"- Leakage detected: {split['leakageDetected']}",
        f"- Leave-one-orientation-out median error: "
        f"{consistency['medianErrorMeters']:.2f} m",
        f"- Same-position recovery within 0.5 m: "
        f"{consistency['samePositionWithinHalfMeterRate']:.1%}",
        "",
        "## Validation evidence quality",
        "",
        f"- Checkpoints: {evidence['checkpointCount']}",
        f"- Median samples per checkpoint: {evidence['medianSamplesPerCheckpoint']:.1f}",
        f"- Raw BLE coverage: {evidence['rawBleCoverage']:.1%}",
        f"- Gyroscope coverage: {evidence['gyroscopeCoverage']:.1%}",
        f"- AR camera pose coverage: {evidence['cameraPoseCoverage']:.1%}",
        f"- Route timestamps monotonic: {evidence['timestampsMonotonic']}",
        f"- BLE benchmark ready: {evidence['bleBenchmarkReady']}",
        f"- Fusion benchmark ready: {evidence['fusionBenchmarkReady']}",
        f"- Heading benchmark ready: {evidence['headingBenchmarkReady']}",
        f"- Quality flags: {', '.join(evidence['flags']) or 'none'}",
        "",
        "## Checkpoint accuracy",
        "",
        "| Algorithm | Median | P90 | Mean | Maximum | Zone accuracy |",
        "|---|---:|---:|---:|---:|---:|",
        (
            f"| Recorded runtime | {recorded['medianErrorMeters']:.2f} m | "
            f"{recorded['p90ErrorMeters']:.2f} m | {recorded['meanErrorMeters']:.2f} m | "
            f"{recorded['maximumErrorMeters']:.2f} m | {recorded['zoneAccuracy']:.1%} |"
        ),
    ]
    display_names = {
        "robustHybridBle": "Robust hybrid BLE",
        "orientationRobustZoneFingerprint": "Orientation-robust zone fingerprint",
        "mapConstrainedZoneFingerprint": "Map-constrained zone fingerprint",
        "temporalZoneConsensusBleOnly": "Temporal zone consensus (BLE-only)",
        "trainingSelectedBoundedBleCorrection": (
            "Training-selected bounded BLE correction"
        ),
    }
    for key, candidate in report["candidates"].items():
        metrics = candidate["checkpointMetrics"]
        lines.append(
            f"| {display_names.get(key, key)} | {metrics['medianErrorMeters']:.2f} m | "
            f"{metrics['p90ErrorMeters']:.2f} m | {metrics['meanErrorMeters']:.2f} m | "
            f"{metrics['maximumErrorMeters']:.2f} m | {metrics['zoneAccuracy']:.1%} |"
        )
    lines.extend(
        [
            "",
            "## Convergence latency",
            "",
            f"- Recorded convergence rate: "
            f"{recorded_latency['convergenceRate']:.1%}",
            f"- Recorded median convergence: "
            f"{recorded_latency['medianConvergenceSeconds']:.2f} s",
            f"- Recorded P90 convergence: "
            f"{recorded_latency['p90ConvergenceSeconds']:.2f} s",
            "",
            "## Candidate continuity",
            "",
        ]
    )
    for key, candidate in report["candidates"].items():
        continuity = candidate["continuityMetrics"]
        lines.extend(
            [
                f"### {display_names.get(key, key)}",
                "",
                f"- Teleports >= 2 m: {continuity['jumpCount']}",
                f"- Maximum step: {continuity['maximumStepMeters']:.2f} m",
                f"- Estimated path length: {continuity['estimatedPathLengthMeters']:.2f} m",
                f"- Convergence rate: "
                f"{candidate['latencyMetrics']['convergenceRate']:.1%}",
                f"- Median convergence: "
                f"{candidate['latencyMetrics']['medianConvergenceSeconds']:.2f} s",
                f"- Accuracy gate: {candidate['passesAccuracyGate']}",
                f"- Continuity gate: {candidate['passesContinuityGate']}",
                f"- Latency gate: {candidate['passesLatencyGate']}",
                f"- Evidence-quality gate: {candidate['passesEvidenceQualityGate']}",
                f"- Eligible for runtime: {candidate['eligibleForRuntime']}",
                "",
            ]
        )
    lines.extend(
        [
        "## Heading",
            "",
            f"- Mean recorded error: {heading['meanAbsoluteErrorDegrees']:.1f} degrees",
            f"- Expected heading span: {heading['expectedHeadingSpanDegrees']:.1f} degrees",
            f"- Observed heading span: {heading['observedHeadingSpanDegrees']:.1f} degrees",
            f"- Frozen relative heading detected: {heading['frozenRelativeHeadingDetected']}",
        f"- Sources: {', '.join(heading['headingSources'])}",
        "",
        "## Visual-inertial anchor replay",
        "",
        f"- Available: {visual_inertial['available']}",
        f"- Reason: {visual_inertial['reason']}",
        f"- Camera pose coverage: {visual_inertial['routeCameraPoseCoverage']:.1%}",
        "- Ground-truth policy: the first labelled checkpoint is the only absolute "
        "anchor; later checkpoint coordinates are scoring-only.",
        f"- Evidence-quality gate: {visual_inertial['passesEvidenceQualityGate']}",
        f"- Accuracy gate: {visual_inertial['passesAccuracyGate']}",
        f"- Continuity gate: {visual_inertial['passesContinuityGate']}",
        f"- Latency gate: {visual_inertial['passesLatencyGate']}",
        f"- Eligible for runtime: {visual_inertial['eligibleForRuntime']}",
        "",
        "## Decision",
            "",
            report["conclusion"]["reason"],
            "",
            "The gyroscope-first heading correction requires a fresh iPhone validation build "
            "because raw gyroscope attitude was not recorded in this validation session.",
        ]
    )
    return "\n".join(lines) + "\n"
