from __future__ import annotations

import os
import re
import uuid
from datetime import timedelta

os.environ.setdefault("LAB_SAFETY_DATABASE_URL", "sqlite:////tmp/lab-safety-tests.db")
os.environ.setdefault("LAB_SAFETY_ENABLE_TRANSCRIPTION", "false")
os.environ.setdefault("LAB_SAFETY_PUBLIC_BASE_URL", "http://testserver")

import pytest
from fastapi.testclient import TestClient
from sqlalchemy import select

from app.admission import (
    Base,
    SessionLocal,
    User,
    UserSession,
    bootstrap_admin_from_environment,
    engine,
    login_limiter,
    normalize_database_url,
    password_hasher,
    register_limiter,
    token_hash,
    utcnow,
)
from app.main import app
from app.ai_gateway import chat_limiter


@pytest.fixture(autouse=True)
def fresh_database():
    Base.metadata.drop_all(engine)
    Base.metadata.create_all(engine)
    login_limiter.events.clear()
    register_limiter.events.clear()
    chat_limiter.events.clear()
    yield


@pytest.fixture
def client():
    with TestClient(app) as test_client:
        yield test_client


def register(client: TestClient, email: str = "alice@example.com", school_id: str = "S001") -> dict:
    response = client.post(
        "/api/v1/auth/register",
        json={
            "displayName": "Alice Chen",
            "email": email,
            "schoolPersonId": school_id,
            "accountType": "student",
            "password": "correct-horse-battery",
        },
    )
    assert response.status_code == 201, response.text
    return response.json()


def authorization(auth: dict) -> dict[str, str]:
    return {"Authorization": f"Bearer {auth['sessionToken']}"}


def complete_progress(score: int = 88) -> dict:
    return {
        "revision": 0,
        "equipmentRecords": [{"equipmentId": "lathe_001", "completedItems": ["Overview", "Risk"]}],
        "highestGeneralExamScore": score,
        "checkedPointIds": [
            "first_aid_1",
            "fire_extinguisher_1",
            "fire_extinguisher_2",
            "safety_exit_1",
            "safety_exit_2",
        ],
    }


def create_admin() -> None:
    with SessionLocal() as database:
        database.add(
            User(
                id=str(uuid.uuid4()),
                email="admin@example.com",
                school_person_id="ADMIN-1",
                display_name="Lab Administrator",
                account_type="staff",
                password_hash=password_hasher.hash("administrator-password"),
                is_admin=True,
            )
        )
        database.commit()


def admin_login(client: TestClient) -> None:
    create_admin()
    response = client.post(
        "/admin/login",
        data={"email": "admin@example.com", "password": "administrator-password"},
        follow_redirects=False,
    )
    assert response.status_code == 303


def test_provider_database_url_uses_psycopg_v3():
    assert normalize_database_url("postgresql://user:pass@host/db") == (
        "postgresql+psycopg://user:pass@host/db"
    )


def test_bootstrap_admin_is_created_once(monkeypatch):
    monkeypatch.setenv("LAB_SAFETY_BOOTSTRAP_ADMIN_EMAIL", "owner@example.com")
    monkeypatch.setenv("LAB_SAFETY_BOOTSTRAP_ADMIN_NAME", "Pilot Owner")
    monkeypatch.setenv("LAB_SAFETY_BOOTSTRAP_ADMIN_PASSWORD", "first-secure-password")
    bootstrap_admin_from_environment()

    monkeypatch.setenv("LAB_SAFETY_BOOTSTRAP_ADMIN_PASSWORD", "replacement-password")
    bootstrap_admin_from_environment()
    with SessionLocal() as database:
        admin = database.scalar(select(User).where(User.email == "owner@example.com"))
        assert admin is not None
        assert admin.is_admin is True
        assert admin.display_name == "Pilot Owner"
        assert password_hasher.verify(admin.password_hash, "first-secure-password")


def test_root_redirects_to_admin(client: TestClient):
    response = client.get("/", follow_redirects=False)
    assert response.status_code == 303
    assert response.headers["location"] == "/admin"


def test_cloud_ai_reports_missing_server_key(client: TestClient, monkeypatch):
    monkeypatch.delenv("OLLAMA_API_KEY", raising=False)
    status = client.get("/api/v1/ai/status")
    assert status.status_code == 200
    assert status.json()["provider"] == "ollama-cloud"
    assert status.json()["configured"] is False

    response = client.post("/api/v1/ai/chat", json={"question": "砂带机有什么风险？"})
    assert response.status_code == 503
    assert "configured" in response.json()["detail"]


def test_cloud_ai_returns_grounded_answer_and_citations(client: TestClient, monkeypatch):
    monkeypatch.setenv("OLLAMA_API_KEY", "test-only-key")

    async def fake_ollama(messages):
        assert "砂带机" in messages[0]["content"]
        assert messages[1]["content"] == "最重要的风险是什么？"
        return {"message": {"role": "assistant", "content": "最重要的是避免手部接触运动中的砂带。"}}

    monkeypatch.setattr("app.ai_gateway._request_ollama", fake_ollama)
    response = client.post(
        "/api/v1/ai/chat",
        json={
            "activeEquipmentId": "beltsanding_001",
            "activeEquipmentName": "砂带机",
            "question": "最重要的风险是什么？",
            "language": "zh-CN",
            "retrievedChunks": [{
                "chunkId": "beltsanding_001::risk",
                "equipmentId": "beltsanding_001",
                "equipmentName": "砂带机",
                "section": "Main Risks",
                "text": "运动中的砂带可能造成卷入和擦伤。",
                "sourceDocuments": ["设备SOP/砂带机.pdf"],
            }],
        },
    )
    assert response.status_code == 200, response.text
    body = response.json()
    assert "避免手部" in body["answer"]
    assert body["usedEquipmentIds"] == ["beltsanding_001"]
    assert body["citations"][0]["sourceDocument"] == "设备SOP/砂带机.pdf"


def test_registration_login_logout_and_password_hash(client: TestClient):
    auth = register(client)
    duplicate = client.post(
        "/api/v1/auth/register",
        json={
            "displayName": "Other",
            "email": "alice@example.com",
            "schoolPersonId": "S002",
            "accountType": "student",
            "password": "another-secure-password",
        },
    )
    assert duplicate.status_code == 409
    with SessionLocal() as database:
        user = database.scalar(select(User).where(User.email == "alice@example.com"))
        assert user is not None
        assert user.password_hash != "correct-horse-battery"
        assert password_hasher.verify(user.password_hash, "correct-horse-battery")

    bad_login = client.post("/api/v1/auth/login", json={"email": "alice@example.com", "password": "wrong-password"})
    assert bad_login.status_code == 401
    login = client.post("/api/v1/auth/login", json={"email": "alice@example.com", "password": "correct-horse-battery"})
    assert login.status_code == 200
    token_headers = authorization(login.json())
    with SessionLocal() as database:
        session = database.scalar(select(UserSession).where(UserSession.token_hash == token_hash(login.json()["sessionToken"])))
        session.expires_at = utcnow() + timedelta(days=1)
        database.commit()
    me = client.get("/api/v1/me", headers=token_headers)
    assert me.status_code == 200
    assert me.headers["x-session-expires-at"]
    with SessionLocal() as database:
        renewed = database.scalar(select(UserSession).where(UserSession.token_hash == token_hash(login.json()["sessionToken"])))
        assert renewed.expires_at.replace(tzinfo=utcnow().tzinfo) > utcnow() + timedelta(days=29)
    assert client.post("/api/v1/auth/logout", headers=token_headers).status_code == 204
    assert client.get("/api/v1/me", headers=token_headers).status_code == 401


def test_progress_is_isolated_and_monotonically_merged(client: TestClient):
    alice = register(client)
    bob = register(client, "bob@example.com", "S002")
    first = client.put("/api/v1/progress", headers=authorization(alice), json={
        "equipmentRecords": [{"equipmentId": "lathe_001", "completedItems": ["Overview"]}],
        "highestGeneralExamScore": 60,
        "checkedPointIds": ["first_aid_1"],
    })
    assert first.status_code == 200
    second = client.put("/api/v1/progress", headers=authorization(alice), json={
        "equipmentRecords": [{"equipmentId": "lathe_001", "completedItems": ["Risk"]}],
        "highestGeneralExamScore": 50,
        "checkedPointIds": ["safety_exit_1"],
    })
    merged = second.json()["progress"]
    assert merged["highestGeneralExamScore"] == 60
    assert set(merged["checkedPointIds"]) == {"first_aid_1", "safety_exit_1"}
    assert set(merged["equipmentRecords"][0]["completedItems"]) == {"Overview", "Risk"}
    bob_progress = client.get("/api/v1/progress", headers=authorization(bob)).json()
    assert bob_progress["highestGeneralExamScore"] == 0
    assert bob_progress["equipmentRecords"] == []


def test_certificate_public_page_is_masked_and_revocation_is_live(client: TestClient):
    auth = register(client)
    synced = client.put("/api/v1/progress", headers=authorization(auth), json=complete_progress())
    assert synced.status_code == 200
    certificate = synced.json()["certificate"]
    assert certificate["status"] == "active"
    assert certificate["verificationUrl"].startswith("http://testserver/verify/")
    public_path = certificate["verificationUrl"].removeprefix("http://testserver")
    public_page = client.get(public_path)
    assert public_page.status_code == 200
    assert "Alice Chen" not in public_page.text
    assert "alice@example.com" not in public_page.text
    assert "A*********" in public_page.text
    assert "S001" not in public_page.text
    assert "****" in public_page.text

    admin_login(client)
    dashboard = client.get("/admin")
    assert dashboard.status_code == 200
    assert "Alice Chen" in dashboard.text
    csrf = client.cookies.get("labsafety_csrf")
    with SessionLocal() as database:
        from app.admission import Certificate
        issued = database.scalar(select(Certificate))
        certificate_id = issued.id
    revoked = client.post(
        f"/admin/certificates/{certificate_id}/revoke",
        data={"csrfToken": csrf, "reason": "Pilot access withdrawn"},
        follow_redirects=False,
    )
    assert revoked.status_code == 303
    assert "已撤销" in client.get(public_path).text
    resync = client.put("/api/v1/progress", headers=authorization(auth), json=complete_progress())
    assert resync.json()["certificate"]["status"] == "revoked"


def test_admin_export_and_temporary_password(client: TestClient):
    auth = register(client)
    synced = client.put("/api/v1/progress", headers=authorization(auth), json=complete_progress())
    certificate_id = synced.json()["certificate"]["certificateId"]
    admin_login(client)
    detail = client.get(f"/admin/users/{auth['user']['userId']}")
    assert detail.status_code == 200
    assert "lathe_001" in detail.text
    assert "fire_extinguisher_2" in detail.text
    assert certificate_id in detail.text
    search = client.get("/admin", params={"q": certificate_id})
    assert "Alice Chen" in search.text
    export = client.get("/admin/export.csv")
    assert export.status_code == 200
    assert "alice@example.com" in export.text
    csrf = client.cookies.get("labsafety_csrf")
    reset = client.post(
        f"/admin/users/{auth['user']['userId']}/reset-password",
        data={"csrfToken": csrf},
    )
    assert reset.status_code == 200
    assert "临时密码已生成" in reset.text
    assert client.get("/api/v1/me", headers=authorization(auth)).status_code == 401
    temporary_password = re.search(r"<b>([^<]+)</b>", reset.text).group(1)
    temporary_login = client.post(
        "/api/v1/auth/login",
        json={"email": "alice@example.com", "password": temporary_password},
    )
    assert temporary_login.status_code == 200
    assert temporary_login.json()["user"]["mustChangePassword"] is True
    changed = client.post(
        "/api/v1/auth/change-password",
        headers=authorization(temporary_login.json()),
        json={"currentPassword": temporary_password, "newPassword": "replacement-password-2026"},
    )
    assert changed.status_code == 200
    assert changed.json()["mustChangePassword"] is False


def test_login_rate_limit(client: TestClient):
    register(client)
    for _ in range(8):
        response = client.post(
            "/api/v1/auth/login",
            json={"email": "alice@example.com", "password": "incorrect-password"},
        )
        assert response.status_code == 401
    limited = client.post(
        "/api/v1/auth/login",
        json={"email": "alice@example.com", "password": "incorrect-password"},
    )
    assert limited.status_code == 429
