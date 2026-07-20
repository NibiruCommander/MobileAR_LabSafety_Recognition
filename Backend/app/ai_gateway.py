from __future__ import annotations

import logging
import os
from typing import Any

import httpx
from fastapi import APIRouter, HTTPException, Request
from pydantic import BaseModel, Field

from app.admission import SlidingWindowLimiter


logger = logging.getLogger(__name__)
router = APIRouter(prefix="/api/v1/ai", tags=["ai"])

OLLAMA_API_URL = os.getenv("LAB_SAFETY_OLLAMA_API_URL", "https://ollama.com/api/chat")
OLLAMA_MODEL = os.getenv("LAB_SAFETY_OLLAMA_MODEL", "qwen3.5")
OLLAMA_TIMEOUT_SECONDS = float(os.getenv("LAB_SAFETY_OLLAMA_TIMEOUT_SECONDS", "90"))
MAX_CONTEXT_CHARS = 24_000

chat_limiter = SlidingWindowLimiter(30, 60)


class AiTutorClientContext(BaseModel):
    scene: str = Field(default="ARExperience", max_length=80)
    source: str = Field(default="ar_tutor_panel", max_length=80)


class AiTutorRetrievedChunk(BaseModel):
    chunkId: str = Field(default="", max_length=200)
    equipmentId: str = Field(default="", max_length=200)
    equipmentName: str = Field(default="", max_length=200)
    section: str = Field(default="", max_length=200)
    text: str = Field(default="", max_length=8_000)
    status: str = Field(default="", max_length=80)
    sourceDocuments: list[str] = Field(default_factory=list, max_length=12)


class AiTutorRequest(BaseModel):
    labId: str = Field(default="lab_001_main_lab", max_length=120)
    activeEquipmentId: str = Field(default="", max_length=200)
    activeEquipmentName: str = Field(default="", max_length=200)
    activeEquipmentRisk: str = Field(default="", max_length=8_000)
    activeEquipmentOperation: str = Field(default="", max_length=8_000)
    activeEquipmentPrecautions: str = Field(default="", max_length=8_000)
    activeEquipmentEmergency: str = Field(default="", max_length=8_000)
    question: str = Field(min_length=1, max_length=2_000)
    language: str = Field(default="zh-CN", max_length=20)
    mentionedEquipmentIds: list[str] = Field(default_factory=list, max_length=12)
    availableEquipmentIds: list[str] = Field(default_factory=list, max_length=100)
    retrievedChunks: list[AiTutorRetrievedChunk] = Field(default_factory=list, max_length=12)
    clientContext: AiTutorClientContext = Field(default_factory=AiTutorClientContext)


class AiTutorCitation(BaseModel):
    sourceType: str = "local"
    equipmentId: str = ""
    sourceDocument: str = ""
    page: int = 0
    section: str = ""


class AiTutorResponse(BaseModel):
    answer: str
    usedEquipmentIds: list[str] = Field(default_factory=list)
    citations: list[AiTutorCitation] = Field(default_factory=list)
    needsClarification: bool = False
    safetyEscalation: bool = False
    blockedBySafety: bool = False
    safetyCategory: str = ""
    moderationAction: str = ""
    error: str = ""


class CloudAIStatus(BaseModel):
    provider: str
    model: str
    configured: bool


def ollama_cloud_configured() -> bool:
    return bool(os.getenv("OLLAMA_API_KEY", "").strip())


def _client_key(request: Request) -> str:
    forwarded = request.headers.get("x-forwarded-for", "").split(",", 1)[0].strip()
    if forwarded:
        return forwarded
    return request.client.host if request.client else "unknown"


def _clean(value: str, fallback: str) -> str:
    cleaned = (value or "").strip()
    return cleaned if cleaned else fallback


def _build_messages(payload: AiTutorRequest) -> list[dict[str, str]]:
    chinese = payload.language.lower().startswith("zh")
    missing = "暂无" if chinese else "Not available"
    equipment = _clean(payload.activeEquipmentName, "未识别" if chinese else "Not recognized")

    chunk_blocks: list[str] = []
    context_chars = 0
    for chunk in payload.retrievedChunks:
        block = f"[{_clean(chunk.equipmentName, chunk.equipmentId)} | {_clean(chunk.section, 'Context')}]\n{chunk.text.strip()}"
        if context_chars + len(block) > MAX_CONTEXT_CHARS:
            break
        chunk_blocks.append(block)
        context_chars += len(block)
    retrieved = "\n\n".join(chunk_blocks) or missing

    if chinese:
        system = (
            "你是香港科技大学（广州）实验室安全 AI 导师。用自然、清楚、适合学生理解的中文直接回答问题。"
            "安全内容必须以客户端提供的设备资料和检索资料为依据；资料不足时明确说明，不得编造设备参数、"
            "学校制度、准入权限、设施位置或疏散路线。先回答核心问题，再解释原因和具体安全动作。"
            f"\n当前场景：{payload.clientContext.scene}"
            f"\n当前设备：{equipment}"
            f"\n风险资料：{_clean(payload.activeEquipmentRisk, missing)}"
            f"\n操作资料：{_clean(payload.activeEquipmentOperation, missing)}"
            f"\n注意事项：{_clean(payload.activeEquipmentPrecautions, missing)}"
            f"\n应急资料：{_clean(payload.activeEquipmentEmergency, missing)}"
            f"\n运行时检索资料：\n{retrieved}"
        )
    else:
        system = (
            "You are the HKUST(GZ) laboratory safety AI tutor. Answer directly in clear, practical English. "
            "Ground equipment guidance in the supplied equipment and retrieved material. If it is insufficient, say so. "
            "Never invent equipment parameters, institutional policy, admission permissions, facility locations, or routes."
            f"\nCurrent scene: {payload.clientContext.scene}"
            f"\nCurrent equipment: {equipment}"
            f"\nRisk material: {_clean(payload.activeEquipmentRisk, missing)}"
            f"\nOperation material: {_clean(payload.activeEquipmentOperation, missing)}"
            f"\nPrecautions: {_clean(payload.activeEquipmentPrecautions, missing)}"
            f"\nEmergency material: {_clean(payload.activeEquipmentEmergency, missing)}"
            f"\nRuntime retrieved material:\n{retrieved}"
        )

    return [
        {"role": "system", "content": system},
        {"role": "user", "content": payload.question.strip()},
    ]


def _citations(payload: AiTutorRequest) -> list[AiTutorCitation]:
    result: list[AiTutorCitation] = []
    seen: set[tuple[str, str, str]] = set()
    for chunk in payload.retrievedChunks:
        for source in chunk.sourceDocuments:
            key = (chunk.equipmentId, source, chunk.section)
            if not source.strip() or key in seen:
                continue
            seen.add(key)
            result.append(AiTutorCitation(
                equipmentId=chunk.equipmentId,
                sourceDocument=source,
                section=chunk.section,
            ))
    return result


def _used_equipment_ids(payload: AiTutorRequest) -> list[str]:
    identifiers = [chunk.equipmentId for chunk in payload.retrievedChunks if chunk.equipmentId]
    if not identifiers and payload.activeEquipmentId:
        identifiers.append(payload.activeEquipmentId)
    return list(dict.fromkeys(identifiers))


async def _request_ollama(messages: list[dict[str, str]]) -> dict[str, Any]:
    api_key = os.getenv("OLLAMA_API_KEY", "").strip()
    if not api_key:
        raise HTTPException(status_code=503, detail="Ollama Cloud has not been configured yet.")

    request_body = {
        "model": OLLAMA_MODEL,
        "messages": messages,
        "stream": False,
        "think": False,
        "options": {
            "temperature": 0.25,
            "num_predict": 700,
            "num_ctx": 4096,
        },
    }
    timeout = httpx.Timeout(OLLAMA_TIMEOUT_SECONDS, connect=15.0)
    try:
        async with httpx.AsyncClient(timeout=timeout) as client:
            response = await client.post(
                OLLAMA_API_URL,
                headers={"Authorization": f"Bearer {api_key}"},
                json=request_body,
            )
    except httpx.TimeoutException as exception:
        raise HTTPException(status_code=504, detail="The AI service took too long to respond.") from exception
    except httpx.HTTPError as exception:
        logger.warning("Ollama Cloud connection failed: %s", type(exception).__name__)
        raise HTTPException(status_code=503, detail="The AI service is temporarily unavailable.") from exception

    if response.status_code == 429:
        raise HTTPException(status_code=429, detail="The AI usage limit has been reached. Please try again later.")
    if response.status_code in {401, 403}:
        logger.error("Ollama Cloud rejected the configured API key.")
        raise HTTPException(status_code=503, detail="The AI service configuration needs attention.")
    if response.status_code >= 400:
        logger.warning("Ollama Cloud returned HTTP %s", response.status_code)
        raise HTTPException(status_code=503, detail="The AI service is temporarily unavailable.")
    try:
        return response.json()
    except ValueError as exception:
        raise HTTPException(status_code=502, detail="The AI service returned an invalid response.") from exception


@router.get("/status", response_model=CloudAIStatus)
def ai_status() -> CloudAIStatus:
    return CloudAIStatus(provider="ollama-cloud", model=OLLAMA_MODEL, configured=ollama_cloud_configured())


@router.post("/chat", response_model=AiTutorResponse)
async def chat(payload: AiTutorRequest, request: Request) -> AiTutorResponse:
    chat_limiter.check(_client_key(request))
    upstream = await _request_ollama(_build_messages(payload))
    message = upstream.get("message") if isinstance(upstream, dict) else None
    answer = message.get("content", "").strip() if isinstance(message, dict) else ""
    if not answer:
        raise HTTPException(status_code=502, detail="The AI service returned no answer.")
    return AiTutorResponse(
        answer=answer,
        usedEquipmentIds=_used_equipment_ids(payload),
        citations=_citations(payload),
    )
