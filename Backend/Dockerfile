FROM python:3.12-slim

WORKDIR /app
COPY requirements-core.txt ./
RUN pip install --no-cache-dir -r requirements-core.txt
COPY app ./app
COPY manage.py ./manage.py
COPY alembic.ini ./alembic.ini
COPY migrations ./migrations

ENV LAB_SAFETY_ENABLE_TRANSCRIPTION=false
EXPOSE 8000
CMD ["sh", "-c", "alembic upgrade head && uvicorn app.main:app --host 0.0.0.0 --port ${PORT:-8000}"]
