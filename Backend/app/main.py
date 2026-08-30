from __future__ import annotations

import os
import tempfile
import threading
from contextlib import asynccontextmanager
from pathlib import Path

from fastapi import FastAPI, File, Form, HTTPException, Request, UploadFile
from fastapi.concurrency import run_in_threadpool
from fastapi.responses import RedirectResponse
from opencc import OpenCC
from pydantic import BaseModel

from app.admission import bootstrap_admin_from_environment, initialize_database, router as admission_router
from app.ai_gateway import ollama_cloud_configured, router as ai_router
from app.localization import router as localization_router


MAX_AUDIO_BYTES = 16 * 1024 * 1024
WHISPER_MODEL = os.getenv("LAB_SAFETY_WHISPER_MODEL", "small")
WHISPER_DEVICE = os.getenv("LAB_SAFETY_WHISPER_DEVICE", "cpu")
WHISPER_COMPUTE_TYPE = os.getenv("LAB_SAFETY_WHISPER_COMPUTE_TYPE", "float32")
WHISPER_HOTWORDS = os.getenv(
    "LAB_SAFETY_WHISPER_HOTWORDS",
    "砂带机 台钻 数控雕刻机 模切机 工业集尘器 激光刻印机 数控车床 加工中心 折弯机 剪板机 攻钻一体机 角磨机",
)
ENABLE_TRANSCRIPTION = os.getenv("LAB_SAFETY_ENABLE_TRANSCRIPTION", "true").lower() in {"1", "true", "yes"}

_model = None
_model_lock = threading.Lock()
_inference_lock = threading.Lock()
_simplified_chinese = OpenCC("t2s")


@asynccontextmanager
async def lifespan(_app: FastAPI):
    initialize_database()
    bootstrap_admin_from_environment()
    if ENABLE_TRANSCRIPTION:
        # Keep startup responsive while warming the model before the first phone recording.
        threading.Thread(target=_get_model, name="whisper-preload", daemon=True).start()
    yield


app = FastAPI(title="Lab Safety Platform Backend", version="1.0.0", lifespan=lifespan)
app.include_router(admission_router)
app.include_router(ai_router)
app.include_router(localization_router)
initialize_database()


class HealthResponse(BaseModel):
    status: str
    whisperModel: str
    modelLoaded: bool
    ollamaCloudConfigured: bool


class TranscriptionResponse(BaseModel):
    text: str
    language: str
    languageProbability: float


@app.get("/", include_in_schema=False)
def home() -> RedirectResponse:
    return RedirectResponse(url="/admin", status_code=303)


@app.get("/health", response_model=HealthResponse)
def health() -> HealthResponse:
    return HealthResponse(
        status="ok",
        whisperModel=WHISPER_MODEL,
        modelLoaded=_model is not None,
        ollamaCloudConfigured=ollama_cloud_configured(),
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
    if not ENABLE_TRANSCRIPTION:
        raise HTTPException(status_code=503, detail="Speech transcription is disabled on this deployment.")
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
            beam_size=5,
            best_of=1,
            temperature=0.0,
            vad_filter=True,
            vad_parameters={"min_silence_duration_ms": 300},
            condition_on_previous_text=False,
            without_timestamps=True,
            max_new_tokens=96,
            hallucination_silence_threshold=1.0,
            initial_prompt="以下是普通话简体中文对话。" if normalized_language == "zh" else None,
            hotwords=WHISPER_HOTWORDS if normalized_language == "zh" else None,
        )
        text = "".join(segment.text for segment in segments).strip()
        if normalized_language == "zh" or info.language == "zh":
            text = _simplified_chinese.convert(text)
    return text, info.language or "", float(info.language_probability or 0.0)
