from __future__ import annotations

import csv
import hashlib
import html
import io
import json
import os
import secrets
import threading
import uuid
from collections import defaultdict, deque
from datetime import datetime, timedelta, timezone
from pathlib import Path
from typing import Annotated

from argon2 import PasswordHasher
from argon2.exceptions import VerifyMismatchError
from fastapi import APIRouter, Cookie, Depends, Form, Header, HTTPException, Request, Response
from fastapi.responses import HTMLResponse, RedirectResponse, StreamingResponse
from pydantic import BaseModel, Field, field_validator
from sqlalchemy import Boolean, DateTime, ForeignKey, Integer, String, Text, create_engine, or_, select
from sqlalchemy.orm import DeclarativeBase, Mapped, Session, mapped_column, sessionmaker


UTC = timezone.utc
SESSION_DAYS = 30
POLICY_VERSION = "pilot-v1"
PASSING_SCORE = 80
REQUIRED_CHECKPOINTS = {
    "first_aid_1",
    "fire_extinguisher_1",
    "fire_extinguisher_2",
    "safety_exit_1",
    "safety_exit_2",
}
DEFAULT_DATABASE_PATH = Path(__file__).resolve().parents[1] / "data" / "labsafety.db"


def normalize_database_url(value: str) -> str:
    """Use the installed psycopg v3 driver for provider-style Postgres URLs."""
    if value.startswith("postgresql://"):
        return value.replace("postgresql://", "postgresql+psycopg://", 1)
    return value


DATABASE_URL = normalize_database_url(
    os.getenv("LAB_SAFETY_DATABASE_URL", f"sqlite:///{DEFAULT_DATABASE_PATH}")
)
PUBLIC_BASE_URL = os.getenv("LAB_SAFETY_PUBLIC_BASE_URL", "http://127.0.0.1:8000").rstrip("/")
COOKIE_SECURE = os.getenv("LAB_SAFETY_COOKIE_SECURE", "false").lower() in {"1", "true", "yes"}


def utcnow() -> datetime:
    return datetime.now(UTC)


def normalize_email(value: str) -> str:
    return value.strip().lower()


def token_hash(value: str) -> str:
    return hashlib.sha256(value.encode("utf-8")).hexdigest()


def json_list(value: str | None) -> list[str]:
    if not value:
        return []
    try:
        parsed = json.loads(value)
        return [str(item) for item in parsed] if isinstance(parsed, list) else []
    except (TypeError, ValueError):
        return []


class Base(DeclarativeBase):
    pass


class User(Base):
    __tablename__ = "users"

    id: Mapped[str] = mapped_column(String(36), primary_key=True)
    email: Mapped[str] = mapped_column(String(320), unique=True, index=True)
    school_person_id: Mapped[str] = mapped_column(String(80), unique=True, index=True)
    display_name: Mapped[str] = mapped_column(String(120))
    account_type: Mapped[str] = mapped_column(String(20), default="student")
    password_hash: Mapped[str] = mapped_column(Text)
    must_change_password: Mapped[bool] = mapped_column(Boolean, default=False)
    is_admin: Mapped[bool] = mapped_column(Boolean, default=False)
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)
    updated_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)


class UserSession(Base):
    __tablename__ = "user_sessions"

    id: Mapped[str] = mapped_column(String(36), primary_key=True)
    user_id: Mapped[str] = mapped_column(ForeignKey("users.id"), index=True)
    token_hash: Mapped[str] = mapped_column(String(64), unique=True, index=True)
    expires_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)
    revoked_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), nullable=True)


class ProgressState(Base):
    __tablename__ = "progress_states"

    user_id: Mapped[str] = mapped_column(ForeignKey("users.id"), primary_key=True)
    revision: Mapped[int] = mapped_column(Integer, default=0)
    equipment_records_json: Mapped[str] = mapped_column(Text, default="[]")
    highest_general_exam_score: Mapped[int] = mapped_column(Integer, default=0)
    general_exam_passed_at: Mapped[str] = mapped_column(String(40), default="")
    checkpoint_ids_json: Mapped[str] = mapped_column(Text, default="[]")
    exit_route_target_id: Mapped[str] = mapped_column(String(200), default="")
    exit_route_completed_at: Mapped[str] = mapped_column(String(40), default="")
    updated_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)


class Certificate(Base):
    __tablename__ = "certificates"

    id: Mapped[str] = mapped_column(String(36), primary_key=True)
    certificate_id: Mapped[str] = mapped_column(String(40), unique=True, index=True)
    user_id: Mapped[str] = mapped_column(ForeignKey("users.id"), index=True)
    public_token: Mapped[str] = mapped_column(String(80), unique=True)
    public_token_hash: Mapped[str] = mapped_column(String(64), unique=True, index=True)
    policy_version: Mapped[str] = mapped_column(String(40), default=POLICY_VERSION)
    status: Mapped[str] = mapped_column(String(20), default="active")
    issued_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)
    expires_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), nullable=True)
    revoked_at: Mapped[datetime | None] = mapped_column(DateTime(timezone=True), nullable=True)
    revocation_reason: Mapped[str] = mapped_column(Text, default="")


class AuditLog(Base):
    __tablename__ = "audit_logs"

    id: Mapped[str] = mapped_column(String(36), primary_key=True)
    actor_user_id: Mapped[str | None] = mapped_column(String(36), nullable=True, index=True)
    action: Mapped[str] = mapped_column(String(80), index=True)
    target_user_id: Mapped[str | None] = mapped_column(String(36), nullable=True, index=True)
    detail: Mapped[str] = mapped_column(Text, default="")
    created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), default=utcnow)


connect_args = {"check_same_thread": False} if DATABASE_URL.startswith("sqlite") else {}
engine = create_engine(DATABASE_URL, pool_pre_ping=True, connect_args=connect_args)
SessionLocal = sessionmaker(engine, expire_on_commit=False)
password_hasher = PasswordHasher()
router = APIRouter()


def initialize_database() -> None:
    if DATABASE_URL.startswith("sqlite"):
        database_path = DATABASE_URL.removeprefix("sqlite:///")
        os.makedirs(os.path.dirname(database_path) or ".", exist_ok=True)
    Base.metadata.create_all(engine)


def bootstrap_admin_from_environment() -> None:
    email = normalize_email(os.getenv("LAB_SAFETY_BOOTSTRAP_ADMIN_EMAIL", ""))
    password = os.getenv("LAB_SAFETY_BOOTSTRAP_ADMIN_PASSWORD", "")
    display_name = os.getenv("LAB_SAFETY_BOOTSTRAP_ADMIN_NAME", "Lab Administrator").strip()
    if not email and not password:
        return
    if not email or not password:
        raise RuntimeError("Both bootstrap administrator email and password must be configured.")
    if len(password) < 12 or len(password) > 128:
        raise RuntimeError("Bootstrap administrator password must contain 12-128 characters.")

    with SessionLocal() as database:
        if database.scalar(select(User).where(User.is_admin.is_(True))) is not None:
            return
        if database.scalar(select(User).where(User.email == email)) is not None:
            raise RuntimeError("Bootstrap administrator email already belongs to a non-admin account.")
        user = User(
            id=str(uuid.uuid4()),
            email=email,
            school_person_id=f"admin-{uuid.uuid4().hex[:10]}",
            display_name=display_name or "Lab Administrator",
            account_type="staff",
            password_hash=password_hasher.hash(password),
            is_admin=True,
        )
        database.add(user)
        add_audit(database, "admin.bootstrap", user.id, user.id, "Initial deployment administrator")
        database.commit()


def get_db():
    with SessionLocal() as database:
        yield database


Db = Annotated[Session, Depends(get_db)]


class SlidingWindowLimiter:
    def __init__(self, limit: int, seconds: int):
        self.limit = limit
        self.window = timedelta(seconds=seconds)
        self.events: dict[str, deque[datetime]] = defaultdict(deque)
        self.lock = threading.Lock()

    def check(self, key: str) -> None:
        now = utcnow()
        with self.lock:
            events = self.events[key]
            while events and now - events[0] > self.window:
                events.popleft()
            if len(events) >= self.limit:
                raise HTTPException(status_code=429, detail="Too many attempts. Please try again later.")
            events.append(now)


login_limiter = SlidingWindowLimiter(8, 15 * 60)
register_limiter = SlidingWindowLimiter(5, 60 * 60)


class UserProfile(BaseModel):
    userId: str
    displayName: str
    email: str
    schoolPersonId: str
    accountType: str
    mustChangePassword: bool = False


class RegisterRequest(BaseModel):
    displayName: str = Field(min_length=1, max_length=120)
    email: str = Field(min_length=3, max_length=320)
    schoolPersonId: str = Field(min_length=1, max_length=80)
    accountType: str = "student"
    password: str = Field(min_length=12, max_length=128)

    @field_validator("accountType")
    @classmethod
    def validate_account_type(cls, value: str) -> str:
        normalized = value.strip().lower()
        if normalized not in {"student", "staff"}:
            raise ValueError("accountType must be student or staff")
        return normalized


class LoginRequest(BaseModel):
    email: str
    password: str


class ChangePasswordRequest(BaseModel):
    currentPassword: str
    newPassword: str = Field(min_length=12, max_length=128)


class AuthResponse(BaseModel):
    user: UserProfile
    sessionToken: str
    expiresAt: str


class EquipmentProgressData(BaseModel):
    equipmentId: str
    completedItems: list[str] = Field(default_factory=list)


class ProgressSnapshot(BaseModel):
    revision: int = 0
    equipmentRecords: list[EquipmentProgressData] = Field(default_factory=list)
    highestGeneralExamScore: int = 0
    generalExamPassedAt: str = ""
    checkedPointIds: list[str] = Field(default_factory=list)
    exitRouteTargetId: str = ""
    exitRouteCompletedAt: str = ""
    updatedAt: str = ""


class CertificateSummary(BaseModel):
    certificateId: str = ""
    status: str = "pending"
    verificationUrl: str = ""
    policyVersion: str = POLICY_VERSION
    issuedAt: str = ""
    expiresAt: str = ""


class SyncResult(BaseModel):
    progress: ProgressSnapshot
    certificate: CertificateSummary


def profile(user: User) -> UserProfile:
    return UserProfile(
        userId=user.id,
        displayName=user.display_name,
        email=user.email,
        schoolPersonId=user.school_person_id,
        accountType=user.account_type,
        mustChangePassword=user.must_change_password,
    )


def add_audit(db: Session, action: str, actor: str | None = None, target: str | None = None, detail: str = "") -> None:
    db.add(AuditLog(
        id=str(uuid.uuid4()),
        actor_user_id=actor,
        action=action,
        target_user_id=target,
        detail=detail[:2000],
    ))


def create_session(db: Session, user: User) -> tuple[str, datetime]:
    raw_token = secrets.token_urlsafe(48)
    expires_at = utcnow() + timedelta(days=SESSION_DAYS)
    db.add(UserSession(
        id=str(uuid.uuid4()),
        user_id=user.id,
        token_hash=token_hash(raw_token),
        expires_at=expires_at,
    ))
    return raw_token, expires_at


def bearer_token(authorization: str | None) -> str:
    if not authorization or not authorization.startswith("Bearer "):
        raise HTTPException(status_code=401, detail="Authentication required.")
    return authorization[7:].strip()


def current_user(
    db: Db,
    response: Response,
    authorization: Annotated[str | None, Header()] = None,
) -> User:
    raw_token = bearer_token(authorization)
    session = db.scalar(select(UserSession).where(UserSession.token_hash == token_hash(raw_token)))
    if session is None or session.revoked_at is not None or aware(session.expires_at) <= utcnow():
        raise HTTPException(status_code=401, detail="Session is invalid or expired.")
    user = db.get(User, session.user_id)
    if user is None:
        raise HTTPException(status_code=401, detail="Account no longer exists.")
    if aware(session.expires_at) - utcnow() <= timedelta(days=7):
        session.expires_at = utcnow() + timedelta(days=SESSION_DAYS)
        db.commit()
    response.headers["X-Session-Expires-At"] = aware(session.expires_at).isoformat()
    return user


CurrentUser = Annotated[User, Depends(current_user)]


def aware(value: datetime) -> datetime:
    return value.replace(tzinfo=UTC) if value.tzinfo is None else value.astimezone(UTC)


@router.post("/api/v1/auth/register", response_model=AuthResponse, status_code=201)
def register(payload: RegisterRequest, request: Request, db: Db) -> AuthResponse:
    register_limiter.check(request.client.host if request.client else "unknown")
    email = normalize_email(payload.email)
    school_id = payload.schoolPersonId.strip()
    if "@" not in email:
        raise HTTPException(status_code=422, detail="Enter a valid email address.")
    duplicate = db.scalar(select(User).where(or_(User.email == email, User.school_person_id == school_id)))
    if duplicate is not None:
        raise HTTPException(status_code=409, detail="An account already uses that email or school ID.")
    user = User(
        id=str(uuid.uuid4()),
        email=email,
        school_person_id=school_id,
        display_name=payload.displayName.strip(),
        account_type=payload.accountType,
        password_hash=password_hasher.hash(payload.password),
    )
    db.add(user)
    # PostgreSQL enforces the foreign keys used by progress and sessions during
    # the same flush, so persist the user row before adding dependent records.
    db.flush()
    db.add(ProgressState(user_id=user.id))
    token, expires_at = create_session(db, user)
    add_audit(db, "account.register", user.id, user.id, "Unverified pilot account")
    db.commit()
    return AuthResponse(user=profile(user), sessionToken=token, expiresAt=expires_at.isoformat())


@router.post("/api/v1/auth/login", response_model=AuthResponse)
def login(payload: LoginRequest, request: Request, db: Db) -> AuthResponse:
    email = normalize_email(payload.email)
    limiter_key = f"{request.client.host if request.client else 'unknown'}:{email}"
    login_limiter.check(limiter_key)
    user = db.scalar(select(User).where(User.email == email))
    try:
        if user is None:
            password_hasher.verify(password_hasher.hash("invalid-password-placeholder"), payload.password)
            raise VerifyMismatchError()
        password_hasher.verify(user.password_hash, payload.password)
    except VerifyMismatchError:
        raise HTTPException(status_code=401, detail="Email or password is incorrect.") from None
    token, expires_at = create_session(db, user)
    add_audit(db, "account.login", user.id, user.id)
    db.commit()
    return AuthResponse(user=profile(user), sessionToken=token, expiresAt=expires_at.isoformat())


@router.post("/api/v1/auth/logout", status_code=204)
def logout(db: Db, user: CurrentUser, authorization: Annotated[str | None, Header()] = None):
    raw_token = bearer_token(authorization)
    session = db.scalar(select(UserSession).where(UserSession.token_hash == token_hash(raw_token)))
    if session is not None:
        session.revoked_at = utcnow()
    add_audit(db, "account.logout", user.id, user.id)
    db.commit()


@router.post("/api/v1/auth/change-password", response_model=UserProfile)
def change_password(payload: ChangePasswordRequest, db: Db, user: CurrentUser) -> UserProfile:
    try:
        password_hasher.verify(user.password_hash, payload.currentPassword)
    except VerifyMismatchError:
        raise HTTPException(status_code=401, detail="Current password is incorrect.") from None
    user.password_hash = password_hasher.hash(payload.newPassword)
    user.must_change_password = False
    user.updated_at = utcnow()
    add_audit(db, "account.password_changed", user.id, user.id)
    db.commit()
    return profile(user)


@router.get("/api/v1/me", response_model=UserProfile)
def me(user: CurrentUser) -> UserProfile:
    return profile(user)


def state_snapshot(state: ProgressState) -> ProgressSnapshot:
    try:
        equipment = [EquipmentProgressData.model_validate(item) for item in json.loads(state.equipment_records_json or "[]")]
    except (TypeError, ValueError):
        equipment = []
    return ProgressSnapshot(
        revision=state.revision,
        equipmentRecords=equipment,
        highestGeneralExamScore=state.highest_general_exam_score,
        generalExamPassedAt=state.general_exam_passed_at,
        checkedPointIds=json_list(state.checkpoint_ids_json),
        exitRouteTargetId=state.exit_route_target_id,
        exitRouteCompletedAt=state.exit_route_completed_at,
        updatedAt=aware(state.updated_at).isoformat(),
    )


def merge_equipment(server_json: str, client: list[EquipmentProgressData]) -> list[dict[str, object]]:
    merged: dict[str, set[str]] = defaultdict(set)
    try:
        for item in json.loads(server_json or "[]"):
            equipment_id = str(item.get("equipmentId", "")).strip()
            if equipment_id:
                merged[equipment_id].update(str(value) for value in item.get("completedItems", []))
    except (TypeError, ValueError):
        pass
    for item in client:
        if item.equipmentId.strip():
            merged[item.equipmentId.strip()].update(value for value in item.completedItems if value)
    return [
        {"equipmentId": key, "completedItems": sorted(values)}
        for key, values in sorted(merged.items())
    ]


def certificate_status(certificate: Certificate | None) -> str:
    if certificate is None:
        return "pending"
    if certificate.status == "revoked":
        return "revoked"
    if certificate.expires_at and aware(certificate.expires_at) <= utcnow():
        return "expired"
    return "active"


def certificate_summary(certificate: Certificate | None, public_token: str = "") -> CertificateSummary:
    if certificate is None:
        return CertificateSummary()
    return CertificateSummary(
        certificateId=certificate.certificate_id,
        status=certificate_status(certificate),
        verificationUrl=f"{PUBLIC_BASE_URL}/verify/{public_token or certificate.public_token}",
        policyVersion=certificate.policy_version,
        issuedAt=aware(certificate.issued_at).isoformat(),
        expiresAt=aware(certificate.expires_at).isoformat() if certificate.expires_at else "",
    )


def eligible(state: ProgressState) -> bool:
    return state.highest_general_exam_score >= PASSING_SCORE and REQUIRED_CHECKPOINTS.issubset(set(json_list(state.checkpoint_ids_json)))


def active_certificate(db: Session, user_id: str) -> Certificate | None:
    return db.scalar(
        select(Certificate)
        .where(Certificate.user_id == user_id)
        .order_by(Certificate.issued_at.desc())
    )


def issue_certificate_if_eligible(db: Session, user: User, state: ProgressState) -> tuple[Certificate | None, str]:
    existing = active_certificate(db, user.id)
    if existing is not None or not eligible(state):
        return existing, ""
    public_token = secrets.token_urlsafe(32)
    certificate = Certificate(
        id=str(uuid.uuid4()),
        certificate_id=f"SMARTLAB-{secrets.token_hex(5).upper()}",
        user_id=user.id,
        public_token=public_token,
        public_token_hash=token_hash(public_token),
    )
    db.add(certificate)
    add_audit(db, "certificate.issued", None, user.id, certificate.certificate_id)
    return certificate, public_token


@router.get("/api/v1/progress", response_model=ProgressSnapshot)
def get_progress(db: Db, user: CurrentUser) -> ProgressSnapshot:
    state = db.get(ProgressState, user.id)
    if state is None:
        state = ProgressState(user_id=user.id)
        db.add(state)
        db.commit()
    return state_snapshot(state)


@router.put("/api/v1/progress", response_model=SyncResult)
def put_progress(payload: ProgressSnapshot, db: Db, user: CurrentUser) -> SyncResult:
    state = db.get(ProgressState, user.id)
    if state is None:
        state = ProgressState(user_id=user.id)
        db.add(state)
    merged_equipment = merge_equipment(state.equipment_records_json, payload.equipmentRecords)
    checkpoints = sorted(set(json_list(state.checkpoint_ids_json)) | set(payload.checkedPointIds))
    previous_score = state.highest_general_exam_score
    state.equipment_records_json = json.dumps(merged_equipment, ensure_ascii=False)
    state.highest_general_exam_score = max(previous_score, min(100, max(0, payload.highestGeneralExamScore)))
    state.general_exam_passed_at = state.general_exam_passed_at or payload.generalExamPassedAt
    state.checkpoint_ids_json = json.dumps(checkpoints, ensure_ascii=False)
    state.exit_route_target_id = state.exit_route_target_id or payload.exitRouteTargetId
    state.exit_route_completed_at = state.exit_route_completed_at or payload.exitRouteCompletedAt
    state.revision += 1
    state.updated_at = utcnow()
    certificate, raw_public_token = issue_certificate_if_eligible(db, user, state)
    add_audit(db, "progress.synced", user.id, user.id, f"revision={state.revision}")
    db.commit()
    summary = certificate_summary(certificate, raw_public_token)
    return SyncResult(progress=state_snapshot(state), certificate=summary)


@router.get("/api/v1/certificates/current", response_model=CertificateSummary)
def get_current_certificate(db: Db, user: CurrentUser) -> CertificateSummary:
    return certificate_summary(active_certificate(db, user.id))


def mask_name(value: str) -> str:
    value = value.strip()
    if len(value) <= 1:
        return "*"
    return value[0] + "*" * max(1, len(value) - 1)


def mask_identifier(value: str) -> str:
    value = value.strip()
    if len(value) <= 4:
        return "*" * len(value)
    return "*" * (len(value) - 4) + value[-4:]


def page(title: str, body: str) -> str:
    return f"""<!doctype html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>{html.escape(title)}</title><style>
    body{{margin:0;background:#f2f5f9;color:#111827;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif}}main{{max-width:920px;margin:40px auto;padding:0 20px}}.panel{{background:white;border:1px solid #dce3ec;border-radius:8px;padding:24px;box-shadow:0 8px 24px #0f27400d}}h1{{font-size:26px;margin:0 0 16px}}h2{{font-size:18px}}.status{{font-size:22px;font-weight:700;padding:12px 16px;border-left:5px solid #147d64;background:#e8f7f2}}.bad{{border-color:#b42318;background:#fff0ee}}.muted{{color:#667085}}table{{width:100%;border-collapse:collapse}}th,td{{padding:10px;border-bottom:1px solid #e5e7eb;text-align:left}}input,select{{padding:10px;border:1px solid #cbd5e1;border-radius:5px}}button,.button{{display:inline-block;padding:10px 14px;border:0;border-radius:5px;background:#145ea8;color:white;text-decoration:none;cursor:pointer}}form.inline{{display:inline}}nav{{display:flex;gap:12px;margin-bottom:16px;flex-wrap:wrap}}.grid{{display:grid;grid-template-columns:repeat(auto-fit,minmax(190px,1fr));gap:12px}}.metric{{padding:14px;background:#f8fafc;border:1px solid #e5e7eb;border-radius:6px}}</style></head><body><main>{body}</main></body></html>"""


@router.get("/verify/{public_token}", response_class=HTMLResponse)
def verify_certificate(public_token: str, db: Db) -> HTMLResponse:
    certificate = db.scalar(select(Certificate).where(Certificate.public_token_hash == token_hash(public_token)))
    if certificate is None:
        return HTMLResponse(page("Certificate not found", '<section class="panel"><h1>准入证书核验</h1><div class="status bad">未找到该证书</div><p class="muted">请检查二维码是否完整，或联系实验室管理员。</p></section>'), status_code=404)
    user = db.get(User, certificate.user_id)
    status = certificate_status(certificate)
    labels = {"active": "有效", "revoked": "已撤销", "expired": "已过期"}
    reason = f"<p>撤销原因：{html.escape(certificate.revocation_reason)}</p>" if status == "revoked" and certificate.revocation_reason else ""
    body = f"""<section class=\"panel\"><h1>实验室安全准入证书</h1><div class=\"status {'bad' if status != 'active' else ''}\">{labels.get(status, status)}</div>{reason}<div class=\"grid\"><div class=\"metric\"><b>姓名</b><br>{html.escape(mask_name(user.display_name if user else ''))}</div><div class=\"metric\"><b>学号/工号</b><br>{html.escape(mask_identifier(user.school_person_id if user else ''))}</div><div class=\"metric\"><b>实验室</b><br>HKUST(GZ) Smart Lab</div><div class=\"metric\"><b>签发时间</b><br>{aware(certificate.issued_at).strftime('%Y-%m-%d %H:%M')}</div></div><p><b>证书编号：</b>{html.escape(certificate.certificate_id)}</p><p><b>准入规则：</b>{html.escape(certificate.policy_version)}</p><p>准入要求已完成。详细成绩和个人信息仅向授权管理员开放。</p><p class=\"muted\">当前为自主开发测试系统，尚未接入学校统一身份认证。</p></section>"""
    return HTMLResponse(page("实验室安全准入核验", body))


def admin_session(db: Session, raw_token: str | None) -> User | None:
    if not raw_token:
        return None
    session = db.scalar(select(UserSession).where(UserSession.token_hash == token_hash(raw_token)))
    if session is None or session.revoked_at is not None or aware(session.expires_at) <= utcnow():
        return None
    user = db.get(User, session.user_id)
    return user if user and user.is_admin else None


def require_admin(db: Session, raw_token: str | None) -> User:
    user = admin_session(db, raw_token)
    if user is None:
        raise HTTPException(status_code=401, detail="Administrator login required.")
    return user


def csrf_valid(form_token: str, cookie_token: str | None) -> bool:
    return bool(cookie_token and form_token and secrets.compare_digest(form_token, cookie_token))


def admin_matching_users(db: Session, query: str) -> list[User]:
    users = list(db.scalars(select(User).where(User.is_admin.is_(False)).order_by(User.created_at.desc())).all())
    needle = query.strip().lower()
    if not needle:
        return users

    matches: list[User] = []
    for user in users:
        certificate = active_certificate(db, user.id)
        searchable = [
            user.display_name,
            user.email,
            user.school_person_id,
            user.account_type,
            certificate.certificate_id if certificate else "",
            certificate_status(certificate),
        ]
        if any(needle in (value or "").lower() for value in searchable):
            matches.append(user)
    return matches


@router.get("/admin/login", response_class=HTMLResponse)
def admin_login_page() -> HTMLResponse:
    body = """<section class=\"panel\"><h1>管理员登录</h1><p class=\"muted\">测试管理员账号由后台命令创建，不能公开注册。</p><form method=\"post\"><p><input name=\"email\" type=\"email\" placeholder=\"Email\" required></p><p><input name=\"password\" type=\"password\" placeholder=\"Password\" required></p><button type=\"submit\">登录</button></form></section>"""
    return HTMLResponse(page("管理员登录", body))


@router.post("/admin/login")
def admin_login(request: Request, db: Db, email: Annotated[str, Form()], password: Annotated[str, Form()]):
    login_limiter.check(f"admin:{request.client.host if request.client else 'unknown'}:{normalize_email(email)}")
    user = db.scalar(select(User).where(User.email == normalize_email(email), User.is_admin.is_(True)))
    try:
        if user is None:
            raise VerifyMismatchError()
        password_hasher.verify(user.password_hash, password)
    except VerifyMismatchError:
        return HTMLResponse(page("登录失败", '<section class="panel"><h1>登录失败</h1><p>邮箱或密码不正确。</p><a class="button" href="/admin/login">返回</a></section>'), status_code=401)
    raw_token, _ = create_session(db, user)
    csrf_token = secrets.token_urlsafe(24)
    add_audit(db, "admin.login", user.id, user.id)
    db.commit()
    response = RedirectResponse("/admin", status_code=303)
    response.set_cookie("labsafety_admin_session", raw_token, httponly=True, secure=COOKIE_SECURE, samesite="strict", max_age=SESSION_DAYS * 86400)
    response.set_cookie("labsafety_csrf", csrf_token, httponly=False, secure=COOKIE_SECURE, samesite="strict", max_age=SESSION_DAYS * 86400)
    return response


@router.get("/admin", response_class=HTMLResponse)
def admin_dashboard(
    db: Db,
    q: str = "",
    labsafety_admin_session: Annotated[str | None, Cookie()] = None,
    labsafety_csrf: Annotated[str | None, Cookie()] = None,
):
    admin = admin_session(db, labsafety_admin_session)
    if admin is None:
        return RedirectResponse("/admin/login", status_code=303)
    users = admin_matching_users(db, q)
    rows = []
    csrf = html.escape(labsafety_csrf or "")
    for user in users:
        state = db.get(ProgressState, user.id)
        cert = active_certificate(db, user.id)
        status = certificate_status(cert)
        rows.append(f"<tr><td><a href=\"/admin/users/{user.id}\">{html.escape(user.display_name)}</a></td><td>{html.escape(user.school_person_id)}</td><td>{html.escape(user.email)}</td><td>{state.highest_general_exam_score if state else 0}</td><td>{html.escape(status)}</td><td><a class=\"button\" href=\"/admin/users/{user.id}\">查看详情</a> <form class=\"inline\" method=\"post\" action=\"/admin/users/{user.id}/reset-password\"><input type=\"hidden\" name=\"csrfToken\" value=\"{csrf}\"><button>重置密码</button></form>{f'<form class="inline" method="post" action="/admin/certificates/{cert.id}/revoke"><input type="hidden" name="csrfToken" value="{csrf}"><input name="reason" placeholder="撤销原因" required><button>撤销证书</button></form>' if cert and status == 'active' else ''}</td></tr>")
    body = f"""<nav><a class=\"button\" href=\"/admin\">记录</a><a class=\"button\" href=\"/admin/export.csv?q={html.escape(q)}\">导出 CSV</a><a class=\"button\" href=\"/admin/audit\">审计记录</a></nav><section class=\"panel\"><h1>安全准入管理</h1><p class=\"muted\">测试身份尚未经过学校认证。</p><form method=\"get\"><input name=\"q\" value=\"{html.escape(q)}\" placeholder=\"姓名、邮箱、学号、证书号或状态\"><button>搜索</button></form><table><thead><tr><th>姓名</th><th>学号/工号</th><th>邮箱</th><th>考试</th><th>证书</th><th>操作</th></tr></thead><tbody>{''.join(rows)}</tbody></table></section>"""
    return HTMLResponse(page("安全准入管理", body))


@router.get("/admin/users/{user_id}", response_class=HTMLResponse)
def admin_user_detail(
    user_id: str,
    db: Db,
    labsafety_admin_session: Annotated[str | None, Cookie()] = None,
    labsafety_csrf: Annotated[str | None, Cookie()] = None,
):
    if admin_session(db, labsafety_admin_session) is None:
        return RedirectResponse("/admin/login", status_code=303)
    user = db.get(User, user_id)
    if user is None or user.is_admin:
        raise HTTPException(status_code=404, detail="User not found.")

    state = db.get(ProgressState, user.id)
    certificate = active_certificate(db, user.id)
    try:
        equipment = json.loads(state.equipment_records_json or "[]") if state else []
    except (TypeError, ValueError):
        equipment = []
    equipment_rows = "".join(
        f"<tr><td>{html.escape(str(item.get('equipmentId', '')))}</td><td>{html.escape(', '.join(str(value) for value in item.get('completedItems', [])))}</td></tr>"
        for item in equipment
        if isinstance(item, dict)
    ) or '<tr><td colspan="2" class="muted">暂无设备学习记录</td></tr>'
    checkpoints = json_list(state.checkpoint_ids_json) if state else []
    checkpoint_text = html.escape(", ".join(checkpoints) or "暂无")
    updated_at = aware(state.updated_at).strftime("%Y-%m-%d %H:%M:%S") if state else "暂无同步"
    certificate_id = html.escape(certificate.certificate_id) if certificate else "尚未签发"
    cert_status = html.escape(certificate_status(certificate))
    certificate_link = (
        f'<a class="button" href="{html.escape(PUBLIC_BASE_URL)}/verify/{html.escape(certificate.public_token)}" target="_blank">打开公开核验页</a>'
        if certificate else ""
    )
    csrf = html.escape(labsafety_csrf or "")
    revoke_form = (
        f'<form method="post" action="/admin/certificates/{certificate.id}/revoke"><input type="hidden" name="csrfToken" value="{csrf}"><input name="reason" placeholder="撤销原因" required><button>撤销证书</button></form>'
        if certificate and certificate_status(certificate) == "active" else ""
    )
    body = f"""<nav><a class="button" href="/admin">返回记录</a><a class="button" href="/admin/audit">审计记录</a></nav><section class="panel"><h1>{html.escape(user.display_name)}</h1><p class="muted">测试身份尚未经过学校认证。</p><div class="grid"><div class="metric"><b>邮箱</b><br>{html.escape(user.email)}</div><div class="metric"><b>学号/工号</b><br>{html.escape(user.school_person_id)}</div><div class="metric"><b>身份类型</b><br>{html.escape(user.account_type)}</div><div class="metric"><b>最后同步</b><br>{updated_at}</div></div><h2>学习与准入进度</h2><p><b>通识考试最高分：</b>{state.highest_general_exam_score if state else 0}</p><p><b>检查点：</b>{checkpoint_text}</p><p><b>出口路线：</b>{html.escape(state.exit_route_target_id if state else '') or '暂无'}</p><table><thead><tr><th>设备</th><th>已完成项目</th></tr></thead><tbody>{equipment_rows}</tbody></table><h2>证书</h2><p><b>编号：</b>{certificate_id}　<b>状态：</b>{cert_status}</p>{certificate_link}{revoke_form}<h2>账号操作</h2><form method="post" action="/admin/users/{user.id}/reset-password"><input type="hidden" name="csrfToken" value="{csrf}"><button>生成一次性临时密码</button></form></section>"""
    return HTMLResponse(page("用户准入详情", body))


@router.post("/admin/users/{user_id}/reset-password", response_class=HTMLResponse)
def admin_reset_password(
    user_id: str,
    db: Db,
    csrfToken: Annotated[str, Form()],
    labsafety_admin_session: Annotated[str | None, Cookie()] = None,
    labsafety_csrf: Annotated[str | None, Cookie()] = None,
):
    admin = require_admin(db, labsafety_admin_session)
    if not csrf_valid(csrfToken, labsafety_csrf):
        raise HTTPException(status_code=403, detail="Invalid CSRF token.")
    user = db.get(User, user_id)
    if user is None or user.is_admin:
        raise HTTPException(status_code=404, detail="User not found.")
    temporary_password = secrets.token_urlsafe(12)
    user.password_hash = password_hasher.hash(temporary_password)
    user.must_change_password = True
    db.query(UserSession).filter(UserSession.user_id == user.id, UserSession.revoked_at.is_(None)).update({"revoked_at": utcnow()})
    add_audit(db, "admin.password_reset", admin.id, user.id)
    db.commit()
    body = f"<section class=\"panel\"><h1>临时密码已生成</h1><p>{html.escape(user.display_name)}：<b>{html.escape(temporary_password)}</b></p><p>此密码只在本页显示。用户登录后必须修改。</p><a class=\"button\" href=\"/admin\">返回</a></section>"
    return HTMLResponse(page("临时密码", body))


@router.post("/admin/certificates/{certificate_id}/revoke")
def admin_revoke_certificate(
    certificate_id: str,
    db: Db,
    reason: Annotated[str, Form()],
    csrfToken: Annotated[str, Form()],
    labsafety_admin_session: Annotated[str | None, Cookie()] = None,
    labsafety_csrf: Annotated[str | None, Cookie()] = None,
):
    admin = require_admin(db, labsafety_admin_session)
    if not csrf_valid(csrfToken, labsafety_csrf):
        raise HTTPException(status_code=403, detail="Invalid CSRF token.")
    certificate = db.get(Certificate, certificate_id)
    if certificate is None:
        raise HTTPException(status_code=404, detail="Certificate not found.")
    certificate.status = "revoked"
    certificate.revoked_at = utcnow()
    certificate.revocation_reason = reason.strip()
    add_audit(db, "certificate.revoked", admin.id, certificate.user_id, reason)
    db.commit()
    return RedirectResponse("/admin", status_code=303)


@router.get("/admin/export.csv")
def admin_export(
    db: Db,
    q: str = "",
    labsafety_admin_session: Annotated[str | None, Cookie()] = None,
):
    require_admin(db, labsafety_admin_session)
    output = io.StringIO()
    writer = csv.writer(output)
    writer.writerow(["userId", "displayName", "email", "schoolPersonId", "accountType", "examScore", "checkpoints", "certificateId", "certificateStatus", "updatedAt"])
    for user in admin_matching_users(db, q):
        state = db.get(ProgressState, user.id)
        certificate = active_certificate(db, user.id)
        writer.writerow([user.id, user.display_name, user.email, user.school_person_id, user.account_type, state.highest_general_exam_score if state else 0, "|".join(json_list(state.checkpoint_ids_json) if state else []), certificate.certificate_id if certificate else "", certificate_status(certificate), aware(state.updated_at).isoformat() if state else ""])
    response = StreamingResponse(iter([output.getvalue()]), media_type="text/csv; charset=utf-8")
    response.headers["Content-Disposition"] = 'attachment; filename="lab_safety_admission.csv"'
    return response


@router.get("/admin/audit", response_class=HTMLResponse)
def admin_audit(
    db: Db,
    labsafety_admin_session: Annotated[str | None, Cookie()] = None,
):
    require_admin(db, labsafety_admin_session)
    logs = list(db.scalars(select(AuditLog).order_by(AuditLog.created_at.desc()).limit(300)).all())
    rows = "".join(f"<tr><td>{aware(item.created_at).strftime('%Y-%m-%d %H:%M:%S')}</td><td>{html.escape(item.action)}</td><td>{html.escape(item.actor_user_id or '')}</td><td>{html.escape(item.target_user_id or '')}</td><td>{html.escape(item.detail)}</td></tr>" for item in logs)
    body = f"<nav><a class=\"button\" href=\"/admin\">返回记录</a></nav><section class=\"panel\"><h1>审计记录</h1><table><thead><tr><th>时间</th><th>事件</th><th>操作者</th><th>对象</th><th>详情</th></tr></thead><tbody>{rows}</tbody></table></section>"
    return HTMLResponse(page("审计记录", body))
