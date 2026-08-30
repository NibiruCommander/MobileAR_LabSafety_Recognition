# Lab Safety Platform Backend

This FastAPI service now has three independently deployable responsibilities:

- Account, progress synchronization, server-issued certificates, public QR verification, and administrator records.
- Optional local speech-to-text for the Unity AI tutor.
- A public Ollama Cloud gateway for iPhone AI Tutor requests. The Ollama API key stays on the server.
- A local-only BLE calibration receiver that quality-gates field samples and imports accepted fingerprints into the Unity map JSON.

## Setup

Use Python 3.10-3.12. The current Mac setup uses Python 3.12 because some native speech packages may not yet publish Python 3.14 wheels.

```bash
PYTHON_BIN=/path/to/python3.12 Backend/setup_local.sh
Backend/start_local.sh
```

`Backend/start_local.sh` keeps the existing speech service on port `8000`.
Run the account and certificate platform separately on port `8001`:

```bash
Backend/start_platform.sh
```

Run the development-only BLE field calibration receiver on port `8002`:

```bash
Backend/start_calibration.sh
```

Unity can start this receiver without Terminal from `Lab Safety > Start BLE Calibration Receiver`.

The Unity account client uses `http://127.0.0.1:8001` in the Editor. For an
iPhone local-network build, set `deviceBaseUrl` to the development computer's
LAN address and keep both devices on the same network.

## Account and certificate endpoints

- `POST /api/v1/auth/register`
- `POST /api/v1/auth/login`
- `POST /api/v1/auth/logout`
- `POST /api/v1/auth/change-password`
- `GET /api/v1/me`
- `GET/PUT /api/v1/progress`
- `GET /api/v1/certificates/current`
- `GET /verify/{publicToken}`
- `GET /admin`

Create or replace a local administrator interactively:

```bash
Backend/.venv/bin/python Backend/manage.py create-admin \
  --email admin@example.com \
  --name "Lab Administrator"
```

Pilot accounts are self-declared and are not school-verified identities.

## Public deployment

The repository-level `render.yaml` defines a lightweight Render web service and
PostgreSQL database in Singapore. It excludes local Whisper/model weights, proxies
AI requests to Ollama Cloud, and configures the public HTTPS origin automatically.
In Render, create a new Blueprint from this
repository and provide a 12-128 character value when prompted for
`LAB_SAFETY_BOOTSTRAP_ADMIN_PASSWORD`. Provide an Ollama Cloud API key as
`OLLAMA_API_KEY`; never put that key in Unity, Git, or a QR code.

The free Render database expires after 30 days and has no backups. Use it only
for demonstrations with test identities. Upgrade the database before any real
student or staff information is collected.

For another hosting provider, configure:

```bash
LAB_SAFETY_DATABASE_URL=postgresql+psycopg://USER:PASSWORD@HOST/DATABASE
LAB_SAFETY_PUBLIC_BASE_URL=https://your-public-host.example
LAB_SAFETY_COOKIE_SECURE=true
LAB_SAFETY_ENABLE_TRANSCRIPTION=false
LAB_SAFETY_OLLAMA_API_URL=https://ollama.com/api/chat
LAB_SAFETY_OLLAMA_MODEL=gemma4
OLLAMA_API_KEY=replace-with-an-ollama-cloud-api-key
LAB_SAFETY_BOOTSTRAP_ADMIN_EMAIL=admin@example.edu
LAB_SAFETY_BOOTSTRAP_ADMIN_NAME="Lab Administrator"
LAB_SAFETY_BOOTSTRAP_ADMIN_PASSWORD=replace-with-a-random-password
```

The Docker startup command runs database migrations before starting the web
service. To run them manually:

```bash
cd Backend
alembic upgrade head
```

## Endpoints

- `GET /health`
- `POST /api/transcribe` with multipart field `file` and optional `language=zh|en`
- `POST /api/transcribe-wav?language=zh|en` with a raw `audio/wav` request body (used by Unity)
- `POST /api/v1/localization/calibration-sessions` for development-build field samples
- `GET /api/v1/localization/calibration-sessions` for received-session summaries
- `GET /api/v1/ai/status`
- `POST /api/v1/ai/chat` with an `AiTutorRequest` JSON body

The default model is `small`. Chinese requests use a neutral Mandarin prompt and
the returned transcript is normalized to Simplified Chinese. Use `base` only when
lower memory use matters more than recognition accuracy:

```bash
LAB_SAFETY_WHISPER_MODEL=base Backend/start_local.sh
```

The first transcription downloads the selected Whisper model. Later requests use the local model cache.
