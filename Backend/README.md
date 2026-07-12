# Local AI Backend

This FastAPI service provides local speech-to-text for the Unity AI tutor. It uses `faster-whisper` on the Mac and does not require an OpenAI API key.

## Setup

Use Python 3.10-3.12. The current Mac setup uses Python 3.12 because some native speech packages may not yet publish Python 3.14 wheels.

```bash
PYTHON_BIN=/path/to/python3.12 Backend/setup_local.sh
Backend/start_local.sh
```

The service listens on `0.0.0.0:8000` so an iPhone on the same local network can reach it.

## Endpoints

- `GET /health`
- `POST /api/transcribe` with multipart field `file` and optional `language=zh|en`
- `POST /api/transcribe-wav?language=zh|en` with a raw `audio/wav` request body (used by Unity)

The default model is `small` with an experiment-equipment hotword prompt. Use `base` only when lower memory use matters more than recognition accuracy:

```bash
LAB_SAFETY_WHISPER_MODEL=base Backend/start_local.sh
```

The first transcription downloads the selected Whisper model. Later requests use the local model cache.
