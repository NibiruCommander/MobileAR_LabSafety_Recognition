#!/bin/sh
set -eu

BACKEND_DIR=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
PYTHON="$BACKEND_DIR/.venv/bin/python"

if [ ! -x "$PYTHON" ]; then
  echo "Backend virtual environment is missing. Run Backend/setup_local.sh first." >&2
  exit 1
fi

export LAB_SAFETY_ENABLE_TRANSCRIPTION=${LAB_SAFETY_ENABLE_TRANSCRIPTION:-false}
export LAB_SAFETY_PUBLIC_BASE_URL=${LAB_SAFETY_PUBLIC_BASE_URL:-http://fansihandeMacBook-Air.local:8001}
exec "$PYTHON" -m uvicorn app.main:app --app-dir "$BACKEND_DIR" --host 0.0.0.0 --port 8001
