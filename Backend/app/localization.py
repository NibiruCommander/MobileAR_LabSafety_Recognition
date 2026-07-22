from __future__ import annotations

import json
import os
import re
import threading
from datetime import datetime, timezone
from pathlib import Path

from fastapi import APIRouter, HTTPException
from pydantic import BaseModel, Field


router = APIRouter(prefix="/api/v1/localization", tags=["localization calibration"])

REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
CALIBRATION_DIR = Path(
    os.getenv("LAB_SAFETY_CALIBRATION_DIR", REPOSITORY_ROOT / "Backend/data/beacon_calibration")
)
MAP_JSON_PATH = Path(
    os.getenv(
        "LAB_SAFETY_MAP_JSON_PATH",
        REPOSITORY_ROOT / "Assets/LabSafety/Data/Resources/LabMaps/lab_001_main_lab_map_draft.json",
    )
)
ENABLE_CALIBRATION = os.getenv("LAB_SAFETY_ENABLE_CALIBRATION", "false").lower() in {"1", "true", "yes"}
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


@router.post("/calibration-sessions", response_model=CalibrationReceipt)
def receive_calibration_session(session: CalibrationSession) -> CalibrationReceipt:
    if not ENABLE_CALIBRATION:
        raise HTTPException(status_code=503, detail="Localization calibration receiver is disabled.")

    _validate_session(session)
    accepted = _server_quality_accepts(session)
    with _write_lock:
        _save_raw_session(session)
        imported = accepted and _import_fingerprint(session)

    if not accepted:
        message = "Session saved for diagnostics but rejected by the calibration quality gate."
    elif imported:
        message = "Session saved and imported into beaconFingerprints."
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


def _atomic_write_json(path: Path, payload: object) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix(path.suffix + ".tmp")
    temporary.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    temporary.replace(path)
