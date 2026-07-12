from __future__ import annotations

import os
import tempfile
import threading
from pathlib import Path

from fastapi import FastAPI, File, Form, HTTPException, Request, UploadFile
from fastapi.concurrency import run_in_threadpool
from pydantic import BaseModel


MAX_AUDIO_BYTES = 16 * 1024 * 1024
WHISPER_MODEL = os.getenv("LAB_SAFETY_WHISPER_MODEL", "small")
WHISPER_DEVICE = os.getenv("LAB_SAFETY_WHISPER_DEVICE", "cpu")
WHISPER_COMPUTE_TYPE = os.getenv("LAB_SAFETY_WHISPER_COMPUTE_TYPE", "int8")
WHISPER_HOTWORDS = os.getenv(
    "LAB_SAFETY_WHISPER_HOTWORDS",
    "砂带机 台钻 数控雕刻机 模切机 工业集尘器 激光刻印机 数控车床 加工中心 折弯机 剪板机 攻钻一体机 角磨机",
)

app = FastAPI(title="Lab Safety Local AI Backend", version="0.1.0")

_model = None
_model_lock = threading.Lock()
_inference_lock = threading.Lock()


class HealthResponse(BaseModel):
    status: str
    whisperModel: str
    modelLoaded: bool


class TranscriptionResponse(BaseModel):
    text: str
    language: str
    languageProbability: float


@app.get("/health", response_model=HealthResponse)
def health() -> HealthResponse:
    return HealthResponse(
        status="ok",
        whisperModel=WHISPER_MODEL,
        modelLoaded=_model is not None,
    )


@app.post("/api/transcribe", response_model=TranscriptionResponse)
async def transcribe(
    file: UploadFile = File(...),
    language: str | None = Form(default=None),
) -> TranscriptionResponse:
    audio = await file.read()
    suffix = Path(file.filename or "voice.wav").suffix or ".wav"
    return await _transcribe_audio(audio, suffix, language)


@app.post("/api/transcribe-wav", response_model=TranscriptionResponse)
async def transcribe_wav(
    request: Request,
    language: str | None = None,
) -> TranscriptionResponse:
    audio = await request.body()
    return await _transcribe_audio(audio, ".wav", language)


async def _transcribe_audio(
    audio: bytes,
    suffix: str,
    language: str | None,
) -> TranscriptionResponse:
    if not audio:
        raise HTTPException(status_code=400, detail="No audio data was uploaded.")
    if len(audio) > MAX_AUDIO_BYTES:
        raise HTTPException(status_code=413, detail="Audio upload exceeds the 16 MB limit.")

    with tempfile.NamedTemporaryFile(suffix=suffix, delete=False) as temporary:
        temporary.write(audio)
        temporary_path = temporary.name

    try:
        text, detected_language, probability = await run_in_threadpool(
            _transcribe_file,
            temporary_path,
            language,
        )
    finally:
        Path(temporary_path).unlink(missing_ok=True)

    if not text:
        raise HTTPException(status_code=422, detail="No speech was detected in the recording.")

    return TranscriptionResponse(
        text=text,
        language=detected_language,
        languageProbability=probability,
    )


def _get_model():
    global _model
    if _model is not None:
        return _model

    with _model_lock:
        if _model is None:
            from faster_whisper import WhisperModel

            _model = WhisperModel(
                WHISPER_MODEL,
                device=WHISPER_DEVICE,
                compute_type=WHISPER_COMPUTE_TYPE,
                cpu_threads=4,
                num_workers=1,
            )
    return _model


def _transcribe_file(path: str, language: str | None) -> tuple[str, str, float]:
    model = _get_model()
    normalized_language = language.strip() if language and language.strip() else None
    with _inference_lock:
        segments, info = model.transcribe(
            path,
            language=normalized_language,
            beam_size=1,
            best_of=1,
            temperature=0.0,
            vad_filter=True,
            vad_parameters={"min_silence_duration_ms": 300},
            condition_on_previous_text=False,
            without_timestamps=True,
            max_new_tokens=64,
            hallucination_silence_threshold=1.0,
            initial_prompt=WHISPER_HOTWORDS if normalized_language in {None, "zh"} else None,
            hotwords=WHISPER_HOTWORDS if normalized_language in {None, "zh"} else None,
        )
        text = "".join(segment.text for segment in segments).strip()
    return text, info.language or "", float(info.language_probability or 0.0)
