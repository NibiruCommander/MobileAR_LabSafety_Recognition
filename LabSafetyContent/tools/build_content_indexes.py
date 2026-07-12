#!/usr/bin/env python3
"""Build RAG and review indexes from LabSafetyContent equipment folders.

This tool intentionally uses only the Python standard library so it can run on
macOS and Windows without extra setup.
"""

from __future__ import annotations

import argparse
import csv
import json
import re
from dataclasses import dataclass
from pathlib import Path
from typing import Any


SECTION_RE = re.compile(r"^##\s+(.+)$", re.MULTILINE)
SOURCE_PAGE_RE = re.compile(r"\(pp\.\s*([^)]+)\)")
DEFAULT_LAB_ID = "lab_001_main_lab"
SKIP_EQUIPMENT_IDS = {"equipment_template"}

LEARNING_EN_PROFILES: dict[str, dict[str, list[str]]] = {
    "angle_grinder_001": {
        "overview": [
            "Used for cutting, grinding, rust removal, and edge finishing. Treat it as a high-risk handheld rotating tool.",
            "Focus on wheel selection, guard position, two-hand control, workpiece clamping, and body position.",
            "The core goal is to prevent wheel burst, kickback, flying debris, and electric shock.",
        ],
        "risks": [
            "A high-speed wheel or cutting disc can break and throw fragments toward the face or body.",
            "Kickback can make the tool suddenly move out of control, causing cuts or impact injuries.",
            "Sparks, dust, and noise can affect eyes, breathing, hearing, and nearby combustible materials.",
            "Damaged cables, wet environments, wrong accessories, or loose plugs increase electrical and mechanical risk.",
        ],
        "workflow": [
            "Before use, check the guard, side handle, cable, plug, switch, and wheel condition.",
            "Confirm the wheel specification, maximum speed rating, and intended use. Do not use damaged or unknown accessories.",
            "Secure the workpiece, wear eye or face protection, hearing and respiratory protection, and remove flammable items nearby.",
            "Hold the tool with both hands, stand slightly behind the wheel plane, and let it run freely before contacting the workpiece.",
            "Use a stable angle and light pressure. After finishing, wait until the wheel fully stops before putting the tool down.",
        ],
        "safety_rules": [
            "Do not remove the guard or side handle, and do not use wheels rated below the tool speed.",
            "Do not cut small parts by hand or stand directly in front of the wheel plane.",
            "Do not grind with the side of a cutting disc or force the tool in the wrong direction.",
            "Do not operate in wet areas, near flammable materials, or when people are close to the spark direction.",
        ],
        "emergency": [
            "If the wheel cracks, vibration becomes severe, kickback occurs, sparks look abnormal, or the cable is damaged, release the switch and step away.",
            "Do not touch or put down the tool until the wheel has completely stopped.",
            "For cuts, eye injuries, or suspected electric shock, stop immediately and call for help.",
            "If sparks ignite materials, follow the lab fire response procedure and do not continue operation.",
        ],
    },
    "beltsanding_001": {
        "overview": [
            "Used for surface sanding, chamfering, and fixed-angle finishing when material needs to be removed quickly.",
            "Focus on free sanding, fixed-angle sanding, stable stance, firm grip, and the correct shutdown sequence.",
            "The core goal is to keep the workpiece stable, keep hands away from the belt direction, and control dust and debris.",
        ],
        "risks": [
            "The moving belt can catch fingers, hair, sleeves, gloves, cords, or loose accessories.",
            "An unstable workpiece can be pulled away, thrown out, or suddenly change direction.",
            "Dust and chips can injure eyes, irritate breathing, and contaminate the work area.",
            "Long sanding generates heat, so workpiece edges may become hot or sharp.",
        ],
        "workflow": [
            "Wear eye protection and inspect the sanding belt, worktable, angle guide, and surrounding clearance.",
            "Start the machine and wait for the belt to run steadily before touching the workpiece to the belt.",
            "For free sanding, stand to the side, hold the workpiece firmly with both hands, and use light pressure in short passes.",
            "For fixed-angle sanding, set and lock the angle first, then keep the workpiece flat against the table.",
            "Turn the machine off, wait for the belt to stop, then clean dust and remove the workpiece.",
        ],
        "safety_rules": [
            "Do not stand directly in front of the belt or place fingers near the contact zone.",
            "Do not sand parts that are too small, too thin, or impossible to hold steadily.",
            "Do not wear loose gloves, hanging cords, jewelry, or wide sleeves near the belt.",
            "If the belt drifts, makes unusual noise, or the workpiece becomes unstable, turn the machine off immediately.",
        ],
        "emergency": [
            "If the workpiece is pulled in or thrown out, turn off power and step back.",
            "Stop using the machine if the belt is damaged, drifting, smoking, or producing unusual odor.",
            "If dust enters the eyes, stop work, use the eyewash station, and report the incident.",
            "For abrasions, cuts, or burns, move away from the machine and follow the first-aid procedure.",
        ],
    },
    "bench_drill_001": {
        "overview": [
            "Used for vertical drilling in plates, blocks, and small workpieces.",
            "Focus on clamping, drill-bit selection, speed, feed pressure, and chip removal.",
            "Although the drill press looks simple, the rotating bit and unsecured workpiece are the main hazards.",
        ],
        "risks": [
            "The rotating bit can catch hair, sleeves, gloves, or long thin materials.",
            "An unclamped workpiece can spin with the drill bit and strike the operator.",
            "Chips can be sharp and hot, so clearing them by hand can cause cuts.",
            "Wrong bit size, speed, or feed pressure can break the bit or make it jam.",
        ],
        "workflow": [
            "Wear eye protection, secure hair and sleeves, and choose the correct drill bit and speed.",
            "Clamp the workpiece with a vise or fixture instead of holding it by hand.",
            "After startup, let the bit rotate steadily, then feed vertically and evenly without forcing it.",
            "Watch sound, vibration, and chip formation; retract the bit when needed to clear chips safely.",
            "After stopping, wait until the bit is still, clean chips with a brush, and organize the station.",
        ],
        "safety_rules": [
            "Do not wear ordinary gloves near a rotating drill bit.",
            "Do not clear chips by hand or adjust the workpiece while the bit is rotating.",
            "Remove the chuck key immediately after using it.",
            "If material, bit, speed, or clamping method is uncertain, ask the instructor before drilling.",
        ],
        "emergency": [
            "If the workpiece rotates, the bit jams or breaks, or vibration becomes abnormal, stop the machine immediately.",
            "Wait for a full stop before clearing a jam or removing the workpiece.",
            "For eye injuries or cuts from chips, stop operation and follow first-aid procedures.",
            "If there is odor, smoke, or electrical abnormality, cut power and report it.",
        ],
    },
    "cncengraving_001": {
        "overview": [
            "Used for engraving, slotting, and contour machining; stability depends on program, tool, coordinates, and vacuum or clamping.",
            "Focus on startup and shutdown, warm-up, program loading, tool change, tool setting, centering, and work origin.",
            "The learning focus is to understand why each step is required instead of treating machining as simply pressing Start.",
        ],
        "risks": [
            "A high-speed spindle can cause cuts, flying chips, tool breakage, and workpiece ejection.",
            "Weak vacuum or clamping can let the workpiece move, leading to tool collision or failed machining.",
            "Wrong origin, centering, or tool setting can drive the tool into the wrong position.",
            "Dust, noise, and chips can affect breathing, hearing, and visibility.",
        ],
        "workflow": [
            "After power-on, check air or vacuum, cooling, worktable, tool condition, and program file.",
            "Complete warm-up, vacuum-table cleaning, workpiece fixing, origin setting, and centering according to the material and task.",
            "After tool change and tool setting, confirm tool number, tool length or tip position, and machining coordinates.",
            "Preview the tool path, confirm the machining range stays within limits, then run a low-speed trial.",
            "After machining, wait for the spindle to stop, remove the workpiece, clean dust and chips, and shut down correctly.",
        ],
        "safety_rules": [
            "Wear eye protection, and use dust or hearing protection when required.",
            "Do not change tools, reach inside, clean, or move the workpiece while the spindle is rotating.",
            "Do not skip vacuum or clamping checks, and do not machine unconfirmed materials.",
            "If program, origin, or tool parameters are uncertain, stop and ask the instructor to confirm.",
        ],
        "emergency": [
            "Pause or emergency-stop immediately if there is impact noise, screaming sound, tool breakage, or workpiece movement.",
            "Stop machining and keep distance if dust, odor, smoke, or material overheating appears.",
            "After emergency stop, preserve the scene and do not restart or rerun the original program by yourself.",
            "For injuries, confirm the spindle has stopped, then follow the lab first-aid and reporting procedure.",
        ],
    },
}


@dataclass
class EquipmentSummary:
    equipment_id: str
    display_name_cn: str
    display_name_en: str
    status: str
    risk_level: str
    source_count: int
    knowledge_chunk_count: int
    quiz_draft_count: int
    has_reviewed_quiz: bool
    has_vuforia_targets: bool
    has_recognition_images: bool
    needs_teacher_review: bool

    def as_manifest_dict(self) -> dict[str, Any]:
        return {
            "equipmentId": self.equipment_id,
            "displayNameCN": self.display_name_cn,
            "displayNameEN": self.display_name_en,
            "status": self.status,
            "riskLevel": self.risk_level,
            "sourceCount": self.source_count,
            "knowledgeChunkCount": self.knowledge_chunk_count,
            "quizDraftCount": self.quiz_draft_count,
            "hasReviewedQuiz": self.has_reviewed_quiz,
            "hasVuforiaTargets": self.has_vuforia_targets,
            "hasRecognitionImages": self.has_recognition_images,
            "needsTeacherReview": self.needs_teacher_review,
        }


def repo_root_from_script() -> Path:
    return Path(__file__).resolve().parents[2]


def read_json(path: Path) -> Any:
    with path.open("r", encoding="utf-8") as handle:
        return json.load(handle)


def write_text(path: Path, text: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")


def slug(value: str) -> str:
    return (
        value.lower()
        .replace(" ", "_")
        .replace("/", "_")
        .replace(":", "_")
        .replace("(", "")
        .replace(")", "")
    )


def split_markdown_sections(markdown: str) -> list[tuple[str, str]]:
    matches = list(SECTION_RE.finditer(markdown))
    if not matches:
        body = markdown.strip()
        return [("body", body)] if body else []

    sections: list[tuple[str, str]] = []
    preamble = markdown[: matches[0].start()].strip()
    if preamble:
        sections.append(("metadata", preamble))

    for index, match in enumerate(matches):
        title = match.group(1).strip()
        start = match.end()
        end = matches[index + 1].start() if index + 1 < len(matches) else len(markdown)
        body = markdown[start:end].strip()
        if body:
            sections.append((title, body))
    return sections


def source_pages_from_section(section: str, body: str) -> list[dict[str, str]]:
    combined = f"{section}\n{body}"
    if "operation manmual.pdf" not in combined:
        return []
    match = SOURCE_PAGE_RE.search(section)
    pages = match.group(1).strip() if match else ""
    return [
        {
            "sourceDocument": "operation manmual.pdf",
            "pages": pages,
        }
    ]


def reviewed_quiz_has_questions(path: Path) -> bool:
    if not path.exists():
        return False
    data = read_json(path)
    if isinstance(data, list):
        return len(data) > 0
    if isinstance(data, dict):
        questions = data.get("questions")
        return isinstance(questions, list) and len(questions) > 0
    return False


def quiz_draft_count(path: Path) -> int:
    if not path.exists():
        return 0
    data = read_json(path)
    if isinstance(data, list):
        return len(data)
    if isinstance(data, dict):
        questions = data.get("questions")
        if isinstance(questions, list):
            return len(questions)
    return 0


def load_quiz_items(path: Path) -> list[dict[str, Any]]:
    if not path.exists():
        return []
    data = read_json(path)
    if isinstance(data, list):
        return [item for item in data if isinstance(item, dict)]
    if isinstance(data, dict):
        questions = data.get("questions")
        if isinstance(questions, list):
            return [item for item in questions if isinstance(item, dict)]
    return []


def iter_equipment_dirs(equipment_root: Path) -> list[Path]:
    return [
        path
        for path in sorted(equipment_root.iterdir())
        if path.is_dir() and path.name not in SKIP_EQUIPMENT_IDS
    ]


def build_rag_records(
    equipment_root: Path,
    lab_id: str,
) -> tuple[list[dict[str, Any]], list[EquipmentSummary]]:
    records: list[dict[str, Any]] = []
    summaries: list[EquipmentSummary] = []

    for equipment_dir in iter_equipment_dirs(equipment_root):
        equipment_path = equipment_dir / "equipment.json"
        chunks_path = equipment_dir / "knowledge" / "chunks.md"
        if not equipment_path.exists() or not chunks_path.exists():
            continue

        equipment = read_json(equipment_path)
        equipment_id = equipment["id"]
        status = equipment.get("status", "draft")
        source_documents = equipment.get("sourceDocuments", [])
        section_count = 0

        for section, body in split_markdown_sections(chunks_path.read_text(encoding="utf-8")):
            if section == "Source Documents":
                continue
            text = body.strip()
            if not text or text.startswith("- equipmentId:"):
                continue
            section_count += 1
            record = {
                "chunkId": f"{equipment_id}::{slug(section)}",
                "labId": lab_id,
                "equipmentId": equipment_id,
                "displayNameCN": equipment.get("displayNameCN", ""),
                "displayNameEN": equipment.get("displayNameEN", ""),
                "riskLevel": equipment.get("riskLevel", ""),
                "status": status,
                "section": section,
                "sourceDocuments": source_documents,
                "language": "zh-CN",
                "text": text,
                "retrievalPolicy": {
                    "mustFilterByEquipmentId": True,
                    "allowCrossEquipmentFallback": False,
                    "teacherReviewRequired": status != "reviewed",
                },
            }
            source_pages = source_pages_from_section(section, text)
            if source_pages:
                record["sourcePages"] = source_pages
            records.append(record)

        summaries.append(
            EquipmentSummary(
                equipment_id=equipment_id,
                display_name_cn=equipment.get("displayNameCN", ""),
                display_name_en=equipment.get("displayNameEN", ""),
                status=status,
                risk_level=equipment.get("riskLevel", ""),
                source_count=len(source_documents),
                knowledge_chunk_count=section_count,
                quiz_draft_count=quiz_draft_count(equipment_dir / "quiz" / "quiz_draft.json"),
                has_reviewed_quiz=reviewed_quiz_has_questions(
                    equipment_dir / "quiz" / "quiz_reviewed.json"
                ),
                has_vuforia_targets=bool(target_names_from_equipment(equipment)),
                has_recognition_images=has_recognition_images(equipment_dir, equipment),
                needs_teacher_review=status != "reviewed",
            )
        )

    return records, summaries


def write_rag_outputs(
    output_dir: Path,
    lab_id: str,
    records: list[dict[str, Any]],
    summaries: list[EquipmentSummary],
) -> None:
    output_dir.mkdir(parents=True, exist_ok=True)
    jsonl_path = output_dir / f"{lab_id}_knowledge.jsonl"
    manifest_path = output_dir / f"{lab_id}_knowledge_manifest.json"
    policy_path = output_dir / "RAG_POLICY.md"

    write_text(
        jsonl_path,
        "\n".join(json.dumps(record, ensure_ascii=False) for record in records) + "\n",
    )
    write_text(
        manifest_path,
        json.dumps(
            {
                "labId": lab_id,
                "generatedFrom": f"LabSafetyContent/labs/{lab_id}/equipment/*/knowledge/chunks.md",
                "chunkCount": len(records),
                "equipmentCount": len(summaries),
                "requiredRuntimeFilter": "equipmentId",
                "notes": [
                    "Each chunk is scoped to exactly one equipmentId.",
                    "AI tutor queries from an AR tag should filter retrieval by that tag equipmentId.",
                    "All current content is draft unless status is reviewed.",
                ],
                "equipment": [summary.as_manifest_dict() for summary in summaries],
            },
            ensure_ascii=False,
            indent=2,
        )
        + "\n",
    )
    write_text(
        policy_path,
        "\n".join(
            [
                "# RAG Retrieval Policy for AR Equipment Tags",
                "",
                "This content library is designed for equipment-scoped AI answers. When a student opens an AR tag, the app must pass the active `equipmentId` into retrieval and only retrieve chunks with the same `equipmentId` by default.",
                "",
                "The only allowed cross-equipment behavior is explicit mention expansion. If the student clearly names another equipment item in the question, retrieval may use the active equipment plus the explicitly mentioned equipment. The app should not show a separate comparison mode or search the whole lab library.",
                "",
                "## Required Runtime Rule",
                "",
                "1. Active AR tag determines `equipmentId`.",
                "2. Retrieval query must filter by `equipmentId == activeEquipmentId`.",
                "3. If no matching chunk is found, answer that the current equipment has no reviewed content yet.",
                "4. If the student explicitly names another equipment item, retrieve only `activeEquipmentId` plus the named equipment ID.",
                "5. If the student says only \"another device\", \"that machine\", or similar vague wording, ask them to name the equipment.",
                "6. Do not answer from another machine unless the user explicitly switches equipment, scans another tag, or names it in the question.",
                "7. Do not use `quiz_draft.json` as final assessment content until teacher review is complete.",
                "8. For workshop-level manuals, first map PDF page ranges to equipment IDs. Retrieve only pages belonging to the active or explicitly mentioned equipment.",
                "",
                "## Recommended Prompt Boundary",
                "",
                "You are the lab safety tutor for the currently selected equipment. Use only the retrieved chunks whose `equipmentId` equals the active tag unless the student's question explicitly names another equipment item. In that case, use only the active equipment and the named equipment. If the reviewed material does not contain the answer, say that the content is not available in the relevant equipment record and ask the student to consult the lab owner.",
                "",
                "## Files",
                "",
                f"- `{lab_id}_knowledge.jsonl`: RAG-ready JSON Lines file.",
                f"- `{lab_id}_knowledge_manifest.json`: chunk counts and equipment readiness summary.",
                "- `../shared_sources/operation_manual_page_map.json`: page-range map for the workshop CNC operation manual.",
                "",
            ]
        ),
    )


def write_unity_rag_export(
    repo_root: Path,
    lab_id: str,
    records: list[dict[str, Any]],
) -> None:
    runtime_path = (
        repo_root
        / "Assets"
        / "LabSafety"
        / "Data"
        / "Resources"
        / "AITutor"
        / "Lab001Knowledge.json"
    )
    write_text(
        runtime_path,
        json.dumps(
            {
                "labId": lab_id,
                "chunks": records,
            },
            ensure_ascii=False,
            separators=(",", ":"),
        )
        + "\n",
    )


def review_message(summary: EquipmentSummary) -> str:
    if summary.status == "source_incomplete":
        return "Source incomplete: request full SOP before formal use."

    message = "Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers."
    if summary.quiz_draft_count and not summary.has_reviewed_quiz:
        message += " Quiz draft is not approved yet."
    return message


def pluralize(count: int, singular: str, plural: str) -> str:
    label = singular if count == 1 else plural
    return f"{count} {label}"


def markdown_table_escape(value: Any) -> str:
    return str(value).replace("|", "\\|").replace("\n", "<br>")


def get_option_index(question: dict[str, Any]) -> int | None:
    for key in ("correctOptionIndex", "correctIndex"):
        value = question.get(key)
        if isinstance(value, int):
            return value
    return None


def quiz_question_to_markdown(question: dict[str, Any], index: int) -> list[str]:
    question_cn = question.get("questionCN") or question.get("question") or ""
    question_en = question.get("questionEN") or ""
    options_cn = question.get("optionsCN") or question.get("options") or []
    options_en = question.get("optionsEN") or []
    correct_index = get_option_index(question)
    explanation_cn = question.get("explanationCN") or question.get("explanation") or ""
    explanation_en = question.get("explanationEN") or ""
    status = question.get("reviewStatus", question.get("reviewStatusCN", "ai_draft_teacher_review_required"))
    source = question.get("source", "")

    lines = [
        f"### Q{index}. {question_cn}",
        "",
        f"- status: `{status}`",
    ]
    if question_en:
        lines.append(f"- EN: {question_en}")
    if source:
        lines.append(f"- source: `{source}`")
    if correct_index is not None:
        lines.append(f"- suggestedAnswerIndex: `{correct_index}`")
    lines.append("")
    lines.append("| Option | 中文 | English | Suggested Correct |")
    lines.append("|---:|---|---|---|")
    max_len = max(len(options_cn), len(options_en))
    for option_index in range(max_len):
        cn = options_cn[option_index] if option_index < len(options_cn) else ""
        en = options_en[option_index] if option_index < len(options_en) else ""
        correct = "yes" if correct_index == option_index else ""
        lines.append(
            f"| {option_index} | {markdown_table_escape(cn)} | {markdown_table_escape(en)} | {correct} |"
        )
    if explanation_cn or explanation_en:
        lines.extend(["", "**Draft explanation**", ""])
        if explanation_cn:
            lines.append(f"- CN: {explanation_cn}")
        if explanation_en:
            lines.append(f"- EN: {explanation_en}")
    return lines


def risk_level_cn(risk_level: str) -> str:
    normalized = risk_level.strip().lower()
    if normalized == "high":
        return "高"
    if normalized == "medium":
        return "中"
    if normalized == "low":
        return "低"
    return risk_level


def runtime_quiz_question(question: dict[str, Any]) -> dict[str, Any]:
    return {
        "question": question.get("questionEN") or question.get("question") or "",
        "questionCN": question.get("questionCN") or question.get("question") or "",
        "options": question.get("optionsEN") or question.get("options") or [],
        "optionsCN": question.get("optionsCN") or question.get("options") or [],
        "correctOptionIndex": get_option_index(question) or 0,
        "explanation": question.get("explanationEN") or question.get("explanation") or "",
        "explanationCN": question.get("explanationCN") or question.get("explanation") or "",
    }


def normalize_markdown_body(value: str) -> str:
    lines: list[str] = []
    for raw_line in value.splitlines():
        line = raw_line.strip()
        if not line:
            continue
        if line.startswith("- "):
            line = "• " + line[2:].strip()
        lines.append(line)
    return "\n".join(lines)


def markdown_list_items(value: str) -> list[str]:
    items: list[str] = []
    for raw_line in value.splitlines():
        line = raw_line.strip()
        if not line:
            continue
        if line.startswith("- "):
            items.append(line[2:].strip())
            continue
        numbered = re.match(r"^\d+\.\s+(.*)$", line)
        if numbered:
            items.append(numbered.group(1).strip())
    return items


def student_module_summary(module_id: str, display_name: str) -> dict[str, str]:
    summaries = {
        "overview": (
            "Understand the equipment purpose, learning scope, and the key items to identify.",
            "了解设备用途、学习范围和需要识别的重点。"
        ),
        "risks": (
            "Identify the hazards that must be controlled before using this equipment.",
            "识别使用本设备前必须控制的关键危险源。"
        ),
        "workflow": (
            "Understand the safe sequence from pre-check to shutdown and cleanup.",
            "按照“检查、准备、运行、停机清理”的顺序理解安全操作。"
        ),
        "safety_rules": (
            "Remember the protective requirements and forbidden actions during operation.",
            "记住操作中必须遵守的防护要求和禁止行为。"
        ),
        "emergency": (
            "Know how to stop, isolate risk, report, and protect people during abnormal events.",
            "掌握异常情况下停机、隔离风险、报告和人员保护的顺序。"
        ),
    }
    summary, summary_cn = summaries.get(module_id, ("Review the key learning points.", "阅读本模块的关键知识点。"))
    return {
        "summary": summary.replace("equipment", display_name),
        "summaryCN": summary_cn,
    }


def english_learning_body(equipment: dict[str, Any], module_id: str, point_title: str, original_cn: str, index: int) -> str:
    equipment_id = equipment.get("id", "")
    profile = LEARNING_EN_PROFILES.get(equipment_id, {})
    module_points = profile.get(module_id, [])
    if index < len(module_points):
        return module_points[index]

    display_name = equipment.get("displayNameEN") or equipment.get("displayNameCN") or "this equipment"
    lower_title = point_title.lower()

    if module_id == "overview":
        if index == 0:
            return f"{display_name} is introduced by its purpose, operating boundary, and typical work scenarios."
        if index == 1:
            return f"Focus on the parts, controls, workholding method, and safe operating conditions that must be checked before use."
        return f"The training goal is to recognize the main hazards, follow the correct sequence, and know when to stop and report."

    if module_id == "risks":
        if "laser" in lower_title:
            return "Laser exposure can injure eyes and skin, and reflected light must be controlled before operation."
        if "pinch" in lower_title or "crush" in lower_title:
            return "Moving or closing parts can pinch, crush, or shear hands if the danger zone is entered."
        if "rotating" in lower_title:
            return "Rotating spindles, tools, drills, or wheels can catch loose items and throw debris."
        if "setup" in lower_title:
            return "Incorrect program, origin, tool, or parameter settings can cause collision, scrap, or equipment damage."
        if "dust" in lower_title:
            return "Dust, chips, liquid, or debris can affect breathing, visibility, traction, and machine reliability."
        if "electrical" in lower_title:
            return "Electrical faults, damaged cables, or wet environments can create shock or fire risk."
        if "fire" in lower_title:
            return "Heat, sparks, smoke, or combustible material can develop into a fire if work is not stopped promptly."
        return f"Identify the key hazard for {display_name} and control it before operation starts."

    if module_id == "workflow":
        workflow = [
            "Complete the pre-use inspection, including guards, fixtures, tools, power, and surrounding clearance.",
            "Prepare the material, setup, program, or tooling only after the operating condition is confirmed.",
            "Run a low-risk check or trial step before full operation whenever the task allows it.",
            "During operation, monitor sound, vibration, position, chips, dust, temperature, and abnormal movement.",
            "After operation, stop the machine, wait for moving parts to stop, remove the workpiece, clean the area, and shut down correctly.",
        ]
        return workflow[min(index, len(workflow) - 1)]

    if module_id == "safety_rules":
        rules = [
            "Wear the required PPE and keep hair, sleeves, gloves, cords, and accessories away from moving parts.",
            "Do not bypass guards, interlocks, clamps, extraction, or other safety controls.",
            "Do not adjust workpieces, tools, programs, or parameters while the equipment is running.",
            "If the correct material, setup, permission, or procedure is uncertain, stop and ask the instructor before continuing.",
        ]
        return rules[min(index, len(rules) - 1)]

    if module_id == "emergency":
        emergency = [
            "Stop the equipment immediately if abnormal sound, vibration, smoke, odor, collision, or unsafe movement occurs.",
            "Keep distance from moving parts and do not reset or restart until the cause has been checked.",
            "For injury, isolate the hazard first, call for help, and follow the lab first-aid procedure.",
            "Report the event to the responsible person and preserve the scene when equipment damage or unsafe operation is suspected.",
        ]
        return emergency[min(index, len(emergency) - 1)]

    return original_cn


def clean_student_facing_cn(value: str) -> str:
    return (
        value.replace("学生需要能识别的重点", "需要识别的重点")
        .replace("学生需要理解", "重点理解")
        .replace("学生需要掌握", "重点掌握")
        .replace("学生应该", "需要")
    )


def learning_point_title(module_id: str, text: str, index: int) -> tuple[str, str]:
    if module_id == "overview":
        if "用于" in text or "适合" in text:
            return "Use Case", "设备用途"
        if "核心" in text or "目标" in text:
            return "Training Goal", "培训目标"
        if "学生需要" in text or "理解" in text:
            return "Learning Focus", "学习重点"
        return "Equipment Context", "设备认知"

    if module_id == "risks":
        if any(keyword in text for keyword in ["激光", "光束", "光辐射"]):
            return "Laser Exposure", "激光暴露"
        if any(keyword in text for keyword in ["夹", "卷入", "挤压", "压伤", "剪切"]):
            return "Pinch / Crush Hazard", "夹伤与挤压"
        if any(keyword in text for keyword in ["高速", "旋转", "刀具", "砂轮", "主轴", "钻头"]):
            return "Rotating Parts", "旋转部件"
        if any(keyword in text for keyword in ["程序", "坐标", "对刀", "刀补", "参数"]):
            return "Setup Error", "设置错误"
        if any(keyword in text for keyword in ["粉尘", "切削液", "油污", "金属屑", "碎屑", "烟尘"]):
            return "Dust / Debris", "粉尘与碎屑"
        if any(keyword in text for keyword in ["电", "触电", "电气"]):
            return "Electrical Risk", "电气风险"
        if any(keyword in text for keyword in ["火花", "火灾", "易燃", "烟味"]):
            return "Fire Risk", "火花与火情"
        return "Key Hazard", "关键风险"

    if module_id == "workflow":
        titles = [
            ("Pre-check", "操作前检查"),
            ("Startup / Setup", "启动与准备"),
            ("Trial Run", "运行前确认"),
            ("During Operation", "操作中监控"),
            ("Shutdown / Cleanup", "停机与清理"),
        ]
        return titles[min(index, len(titles) - 1)]

    if module_id == "safety_rules":
        if any(keyword in text for keyword in ["护目", "面屏", "手套", "长发", "袖口", "PPE", "佩戴"]):
            return "PPE / Clothing", "PPE与着装"
        if "不得" in text or "禁止" in text:
            return "Forbidden Action", "禁止行为"
        if any(keyword in text for keyword in ["未经", "确认", "权限", "修改", "参数"]):
            return "Authorization", "权限与确认"
        if any(keyword in text for keyword in ["取放", "清理", "停止", "停机"]):
            return "After Stop", "停机后处理"
        return "Safety Rule", "安全要求"

    if module_id == "emergency":
        if any(keyword in text for keyword in ["受伤", "止血", "冲洗", "人员", "呼救"]):
            return "Injury Response", "人员受伤处置"
        if any(keyword in text for keyword in ["立即", "暂停", "急停", "停止"]):
            return "Stop First", "先停机"
        if any(keyword in text for keyword in ["不要立即复位", "保持现场", "通知", "报告"]):
            return "Report / Preserve", "报告与保留现场"
        if any(keyword in text for keyword in ["电气", "冒烟", "火花", "火情", "灭火器", "切断电源"]):
            return "Fire / Electrical", "火情与电气异常"
        return "Emergency Action", "应急动作"

    return f"Point {index + 1}", f"要点 {index + 1}"


def build_learning_modules_from_chunks(equipment: dict[str, Any], chunks_path: Path) -> list[dict[str, Any]]:
    sections = {}
    if chunks_path.exists():
        for title, body in split_markdown_sections(chunks_path.read_text(encoding="utf-8")):
            sections[title] = body

    display_name = equipment.get("displayNameEN") or equipment.get("displayNameCN") or equipment.get("id", "Equipment")
    module_specs = [
        ("overview", "Equipment Basics", "设备认知", "Scope"),
        ("risks", "Risk Recognition", "风险识别", "Main Risks"),
        ("workflow", "Workflow", "操作流程", "Operation Flow"),
        ("safety_rules", "Safety Rules", "安全规则", "Precautions"),
        ("emergency", "Emergency Response", "应急处置", "Emergency Response"),
    ]

    modules: list[dict[str, Any]] = []
    for module_id, title, title_cn, section_title in module_specs:
        items = markdown_list_items(sections.get(section_title, ""))
        points: list[dict[str, str]] = []
        for index, item in enumerate(items):
            point_title, point_title_cn = learning_point_title(module_id, item, index)
            points.append(
                {
                    "title": point_title,
                    "titleCN": point_title_cn,
                    "body": english_learning_body(equipment, module_id, point_title, item, index),
                    "bodyCN": clean_student_facing_cn(item),
                }
            )

        summary = student_module_summary(module_id, display_name)
        modules.append(
            {
                "moduleId": module_id,
                "title": title,
                "titleCN": title_cn,
                "summary": summary["summary"],
                "summaryCN": summary["summaryCN"],
                "points": points,
            }
        )
    return modules


def section_map_from_chunks(chunks_path: Path) -> dict[str, str]:
    if not chunks_path.exists():
        return {}
    sections: dict[str, str] = {}
    for title, body in split_markdown_sections(chunks_path.read_text(encoding="utf-8")):
        sections[title] = normalize_markdown_body(body)
    return sections


def target_names_from_equipment(equipment: dict[str, Any]) -> list[str]:
    names: list[str] = []
    for target_name in equipment.get("targetNames", []):
        if isinstance(target_name, str) and target_name and target_name not in names:
            names.append(target_name)
    for target in equipment.get("vuforiaTargets", []):
        if not isinstance(target, dict):
            continue
        target_name = target.get("targetName")
        if target_name and target_name not in names:
            names.append(target_name)
    return names


def has_recognition_images(equipment_dir: Path, equipment: dict[str, Any]) -> bool:
    if equipment.get("recognitionImages"):
        return True
    recognition_dir = equipment_dir / "images" / "recognition"
    if not recognition_dir.exists():
        return False
    return any(path.suffix.lower() in {".jpg", ".jpeg", ".png"} for path in recognition_dir.iterdir())


def runtime_equipment_record(equipment_dir: Path) -> dict[str, Any]:
    equipment = read_json(equipment_dir / "equipment.json")
    sections = equipment.get("sections", {})
    chunk_sections = section_map_from_chunks(equipment_dir / "knowledge" / "chunks.md")
    equipment_id = equipment["id"]
    risk_level = equipment.get("riskLevel", "")
    quiz_items = load_quiz_items(equipment_dir / "quiz" / "quiz_draft.json")
    target_names = target_names_from_equipment(equipment)
    first_quiz = runtime_quiz_question(quiz_items[0]) if quiz_items else None

    risk_cn = chunk_sections.get("Main Risks") or sections.get("risksCN", "")
    operation_cn = chunk_sections.get("Operation Flow") or sections.get("operationCN", "")
    precautions_cn = chunk_sections.get("Precautions") or sections.get("precautionsCN", "")
    emergency_cn = chunk_sections.get("Emergency Response") or sections.get("emergencyCN", "")

    return {
        "deviceId": equipment_id,
        "equipmentId": equipment_id,
        "deviceName": equipment.get("displayNameEN", equipment_id),
        "name": equipment.get("displayNameEN", equipment_id),
        "nameCN": equipment.get("displayNameCN", equipment_id),
        "riskLevel": risk_level.title() if risk_level else "",
        "riskLevelCN": risk_level_cn(risk_level),
        "risk": sections.get("risksEN", risk_cn),
        "riskDescription": sections.get("risksEN", risk_cn),
        "riskDescriptionCN": risk_cn,
        "operationRule": sections.get("operationEN", ""),
        "operationGuide": sections.get("operationEN", ""),
        "operationGuideCN": operation_cn,
        "precautions": sections.get("precautionsEN", ""),
        "precautionsCN": precautions_cn,
        "emergencyAction": sections.get("emergencyEN", ""),
        "emergencyResponse": sections.get("emergencyEN", ""),
        "emergencyResponseCN": emergency_cn,
        "trainingTip": sections.get("usageGuideEN", ""),
        "trainingTipCN": sections.get("usageGuideCN", ""),
        "assessmentPlaceholder": first_quiz["question"] if first_quiz else "",
        "assessmentPlaceholderCN": first_quiz["questionCN"] if first_quiz else "",
        "aiContextNote": (
            f"Use only content for equipmentId {equipment_id}. "
            "If another equipment is explicitly named, retrieval may include only that named equipment in addition to the active one."
        ),
        "sourceDocuments": equipment.get("sourceDocuments", []),
        "learningModules": equipment.get("learningModules", []),
        "sourceAssets": equipment.get("sourceAssets", []),
        "isDemoPlaceholder": equipment.get("status") == "source_incomplete",
        "targetNames": target_names,
        "quizQuestions": [runtime_quiz_question(question) for question in quiz_items],
    }


def write_runtime_export(repo_root: Path, lab_id: str, equipment_root: Path) -> None:
    export_dir = repo_root / "LabSafetyContent" / "runtime_exports"
    records: list[dict[str, Any]] = []
    for equipment_dir in iter_equipment_dirs(equipment_root):
        equipment_path = equipment_dir / "equipment.json"
        if not equipment_path.exists():
            continue
        records.append(runtime_equipment_record(equipment_dir))

    catalog = {
        "laboratoryId": lab_id,
        "laboratoryName": "Lab 001 Main Lab Draft",
        "studentDisplayName": "Demo Student",
        "studentIdentifier": "Login not connected",
        "equipments": records,
    }
    write_text(
        export_dir / f"{lab_id}_equipment_catalog_draft.json",
        json.dumps(catalog, ensure_ascii=False, indent=2) + "\n",
    )
    write_text(
        export_dir / "README.md",
        "\n".join(
            [
                "# Runtime Export Drafts",
                "",
                "These files are generated from `LabSafetyContent/labs/` for Unity runtime import testing.",
                "",
                "Do not automatically copy this draft over `Assets/LabSafety/Data/Resources/LabSafetyEquipmentCatalog.json`.",
                "Most equipment records still have no Vuforia target names, so importing the full draft directly would add devices that cannot be scanned yet.",
                "",
                "Recommended use:",
                "",
                "1. Build or update Vuforia targets for a selected equipment item.",
                "2. Add the target names to that equipment folder's `equipment.json`.",
                "3. Run `python3 LabSafetyContent/tools/build_content_indexes.py`.",
                "4. Copy only the reviewed, target-ready equipment records into the Unity runtime catalog.",
                "",
                f"- Draft catalog: `{lab_id}_equipment_catalog_draft.json`",
                "",
            ]
        ),
    )


def write_equipment_review_packets(
    output_dir: Path,
    lab_id: str,
    equipment_root: Path,
    summaries: list[EquipmentSummary],
) -> None:
    packet_dir = output_dir / "equipment_packets"
    packet_dir.mkdir(parents=True, exist_ok=True)

    summary_by_id = {summary.equipment_id: summary for summary in summaries}
    index_lines = [
        "# Equipment Review Packets",
        "",
        "These packets are generated for teacher/lab-owner review. They combine the equipment metadata, extracted SOP knowledge, draft quiz questions, and approval checklist into one readable file per machine.",
        "",
        "| Equipment ID | CN Name | Packet | Status |",
        "|---|---|---|---|",
    ]

    for equipment_dir in iter_equipment_dirs(equipment_root):
        equipment_path = equipment_dir / "equipment.json"
        chunks_path = equipment_dir / "knowledge" / "chunks.md"
        if not equipment_path.exists() or not chunks_path.exists():
            continue

        equipment = read_json(equipment_path)
        equipment_id = equipment["id"]
        summary = summary_by_id[equipment_id]
        packet_name = f"{equipment_id}_review_packet.md"
        packet_path = packet_dir / packet_name
        source_documents = equipment.get("sourceDocuments", [])
        quiz_items = load_quiz_items(equipment_dir / "quiz" / "quiz_draft.json")
        sections = split_markdown_sections(chunks_path.read_text(encoding="utf-8"))

        lines = [
            f"# {equipment.get('displayNameCN', equipment_id)} Review Packet",
            "",
            f"- equipmentId: `{equipment_id}`",
            f"- displayNameEN: {equipment.get('displayNameEN', '')}",
            f"- labId: `{lab_id}`",
            f"- contentStatus: `{equipment.get('status', '')}`",
            f"- riskLevel: `{equipment.get('riskLevel', '')}`",
            f"- quizDraftCount: `{summary.quiz_draft_count}`",
            f"- reviewedQuizAvailable: `{str(summary.has_reviewed_quiz).lower()}`",
            f"- vuforiaTargetsAvailable: `{str(summary.has_vuforia_targets).lower()}`",
            f"- recognitionImagesAvailable: `{str(summary.has_recognition_images).lower()}`",
            "",
            "## Source Documents",
            "",
        ]
        if source_documents:
            lines.extend([f"- `{source}`" for source in source_documents])
        else:
            lines.append("- No source document recorded yet.")

        lines.extend(
            [
                "",
                "## Extracted SOP Content for Review",
                "",
            ]
        )
        for title, body in sections:
            if title in {"metadata", "Source Documents"}:
                continue
            lines.extend([f"### {title}", "", body, ""])

        lines.extend(["## Draft Quiz Questions", ""])
        if quiz_items:
            for index, question in enumerate(quiz_items, start=1):
                lines.extend(quiz_question_to_markdown(question, index))
                lines.append("")
        else:
            lines.append("No draft quiz questions are available yet.")
            lines.append("")

        lines.extend(
            [
                "## Teacher Approval Checklist",
                "",
                "- [ ] Equipment name and model are correct.",
                "- [ ] Required PPE is complete.",
                "- [ ] Operation steps are correct and in the right order.",
                "- [ ] Main risks are accurate and not overstated/understated.",
                "- [ ] Forbidden actions are explicitly covered.",
                "- [ ] Emergency stop / safe shutdown response is correct.",
                "- [ ] Quiz questions have one clear correct answer.",
                "- [ ] Approved questions have been moved to `quiz_reviewed.json`.",
                "- [ ] Vuforia target names are recorded after database upload.",
                "- [ ] Recognition photos are archived with stable file names.",
                "",
                "## Notes for AI Tutor",
                "",
                f"AI answers for `{equipment_id}` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.",
                "",
            ]
        )

        write_text(packet_path, "\n".join(lines))
        index_lines.append(
            f"| `{equipment_id}` | {summary.display_name_cn} | [packet](equipment_packets/{packet_name}) | `{summary.status}` |"
        )

    write_text(output_dir / "equipment_review_packets_index.md", "\n".join(index_lines) + "\n")


def admin_section_body(sections: dict[str, str], title: str) -> list[str]:
    items = markdown_list_items(sections.get(title, ""))
    if items:
        return [f"- {item}" for item in items]
    body = normalize_markdown_body(sections.get(title, ""))
    return [body] if body else ["- 暂无内容。"]


def quiz_review_lines(quiz_items: list[dict[str, Any]]) -> list[str]:
    if not quiz_items:
        return ["暂无题目。", ""]

    lines: list[str] = []
    for index, question in enumerate(quiz_items, start=1):
        question_text = question.get("questionCN") or question.get("question") or f"Question {index}"
        options = question.get("optionsCN") or question.get("options") or []
        correct_index = get_option_index(question)
        explanation = question.get("explanationCN") or question.get("explanation") or ""
        lines.extend([f"### Q{index}. {question_text}", ""])
        for option_index, option in enumerate(options):
            marker = "（正确答案）" if option_index == correct_index else ""
            lines.append(f"- {chr(65 + option_index)}. {option}{marker}")
        if explanation:
            lines.extend(["", f"解析：{explanation}"])
        lines.append("")
    return lines


def write_admin_review_packets(repo_root: Path, lab_id: str, equipment_root: Path) -> None:
    output_dir = repo_root / "LabSafetyContent" / "admin_review"
    packet_dir = output_dir / "equipment"
    packet_dir.mkdir(parents=True, exist_ok=True)

    index_lines = [
        "# 实验室管理员审核资料包",
        "",
        "本目录用于给实验室管理员、设备负责人或导师审核学生端展示内容。",
        "",
        "说明：",
        "",
        "- 本目录只保留教学审核需要的内容，不包含开发过程字段。",
        "- 每台设备文件包含：设备信息、风险识别、操作流程、安全规则、应急处置、题库和资料来源。",
        "- 管理员可直接在 Markdown 中修改或批注；修改后再同步回设备内容文件。",
        "",
        "| 设备 | 文件 |",
        "|---|---|",
    ]

    for equipment_dir in iter_equipment_dirs(equipment_root):
        equipment_path = equipment_dir / "equipment.json"
        chunks_path = equipment_dir / "knowledge" / "chunks.md"
        if not equipment_path.exists() or not chunks_path.exists():
            continue

        equipment = read_json(equipment_path)
        equipment_id = equipment["id"]
        display_name = equipment.get("displayNameCN") or equipment.get("displayNameEN") or equipment_id
        display_name_en = equipment.get("displayNameEN", "")
        source_documents = equipment.get("sourceDocuments", [])
        quiz_items = load_quiz_items(equipment_dir / "quiz" / "quiz_draft.json")
        sections = {title: body for title, body in split_markdown_sections(chunks_path.read_text(encoding="utf-8"))}
        packet_name = f"{equipment_id}_admin_review.md"

        lines = [
            f"# {display_name} 安全培训内容审核",
            "",
            "## 设备基本信息",
            "",
            f"- 设备名称：{display_name}",
            f"- English Name：{display_name_en}",
            f"- 设备编号：`{equipment_id}`",
            f"- 风险等级：{risk_level_cn(equipment.get('riskLevel', ''))}",
            "",
            "## 设备认知",
            "",
            *admin_section_body(sections, "Scope"),
            "",
            "## 风险识别",
            "",
            *admin_section_body(sections, "Main Risks"),
            "",
            "## 操作流程",
            "",
            *admin_section_body(sections, "Operation Flow"),
            "",
            "## 安全规则",
            "",
            *admin_section_body(sections, "Precautions"),
            "",
            "## 应急处置",
            "",
            *admin_section_body(sections, "Emergency Response"),
            "",
            "## Quiz 题库与答案",
            "",
            *quiz_review_lines(quiz_items),
            "## 原始资料来源",
            "",
        ]
        if source_documents:
            lines.extend([f"- {source}" for source in source_documents])
        else:
            lines.append("- 暂无已登记资料。")

        lines.extend(
            [
                "",
                "## 管理员确认清单",
                "",
                "- [ ] 设备名称、型号和所在区域正确。",
                "- [ ] 风险描述准确，没有夸大或遗漏关键危险。",
                "- [ ] 操作流程顺序正确，符合现场 SOP。",
                "- [ ] 安全规则覆盖 PPE、禁止行为和权限要求。",
                "- [ ] 应急处置符合实验室规定。",
                "- [ ] Quiz 每题只有一个明确正确答案。",
                "- [ ] 原始资料来源可追溯。",
                "",
            ]
        )

        write_text(packet_dir / packet_name, "\n".join(lines))
        index_lines.append(f"| {display_name} | [查看](equipment/{packet_name}) |")

    write_text(output_dir / "README.md", "\n".join(index_lines) + "\n")


def write_review_outputs(output_dir: Path, lab_id: str, summaries: list[EquipmentSummary]) -> None:
    output_dir.mkdir(parents=True, exist_ok=True)

    checklist_lines = [
        "# Teacher Review Checklist - Lab 001 Equipment Content",
        "",
        "Generated: 2026-06-26",
        "",
        "Purpose: review AI-drafted SOP summaries, quiz drafts, and metadata before using them for student-facing training or assessment.",
        "",
        "## Review Status Table",
        "",
        "| Equipment ID | CN Name | Content | Quiz Draft | Source Docs | Vuforia/Photos | Required Review |",
        "|---|---|---:|---:|---:|---|---|",
    ]
    for summary in summaries:
        vuforia_status = "targets yes" if summary.has_vuforia_targets else "targets missing"
        image_status = "images yes" if summary.has_recognition_images else "images missing"
        checklist_lines.append(
            f"| `{summary.equipment_id}` | {summary.display_name_cn} | {pluralize(summary.knowledge_chunk_count, 'chunk', 'chunks')} | {pluralize(summary.quiz_draft_count, 'question', 'questions')} | {summary.source_count} | {vuforia_status}; {image_status} | {review_message(summary)} |"
        )

    checklist_lines.extend(
        [
            "",
            "## Teacher Review Questions",
            "",
            "- Is the equipment name correct and should it use a real local asset name?",
            "- Who is the responsible person or lab owner for this equipment?",
            "- Which student groups are allowed to operate it independently, supervised, or not at all?",
            "- Are the PPE requirements complete?",
            "- Are any steps missing before startup, during operation, after shutdown, or for cleanup?",
            "- Which actions are strictly forbidden?",
            "- Where is the emergency stop or safe power-off control?",
            "- What abnormal conditions require immediate stop?",
            "- Are draft quiz answers correct and unambiguous?",
            "- Which photos should become Vuforia recognition targets, and which should only be gallery/detail images?",
            "",
            "## Review Output Expected",
            "",
            "- Move approved questions from `quiz_draft.json` to `quiz_reviewed.json`.",
            "- Change `equipment.json` status from `draft_teacher_review_required` to `reviewed` only after approval.",
            "- Add reviewed source document version names to `source_docs/` when final files are selected for long-term Git LFS storage.",
            "- Add real Vuforia target names to `equipment.json` after the Vuforia database is built.",
        ]
    )
    write_text(output_dir / "teacher_review_checklist_2026_06_26.md", "\n".join(checklist_lines) + "\n")

    gap_lines = [
        "# Content Gap Report - Lab 001",
        "",
        "Generated: 2026-06-26",
        "",
        "This report lists what still blocks production-quality AR training, AI tutor grounding, and quiz deployment.",
        "",
        "## Critical Gaps",
        "",
        "| Equipment ID | Gap | Why It Matters | Next Action |",
        "|---|---|---|---|",
    ]
    for summary in summaries:
        gaps: list[tuple[str, str, str]] = []
        if summary.status == "source_incomplete":
            gaps.append(
                (
                    "Full SOP missing",
                    "Cannot safely generate formal operation/risk/emergency content.",
                    "Ask lab owner for complete SOP and photos.",
                )
            )
        if not summary.has_vuforia_targets:
            gaps.append(
                (
                    "Vuforia target mapping missing",
                    "AR scan cannot open this equipment entry until target names are added.",
                    "Upload recognition photos to Vuforia and record target names in equipment.json.",
                )
            )
        if not summary.has_recognition_images:
            gaps.append(
                (
                    "Recognition image archive missing",
                    "Future database rebuilds will be hard to audit.",
                    "Copy selected final recognition photos into images/recognition with stable names.",
                )
            )
        if summary.quiz_draft_count and not summary.has_reviewed_quiz:
            gaps.append(
                (
                    "Quiz not reviewed",
                    "Draft questions should not be used as formal assessment.",
                    "Teacher reviews and moves accepted items into quiz_reviewed.json.",
                )
            )
        for gap, why, next_action in gaps:
            gap_lines.append(f"| `{summary.equipment_id}` | {gap} | {why} | {next_action} |")

    gap_lines.extend(
        [
            "",
            "## Missing Source Categories Found During Import",
            "",
            "- `angle_grinder_001`: only an incomplete `.baiduyun.p.downloading` video existed; no content folder generated yet.",
            "- `tapping_drilling_machine_001`: only a legacy `.xls` speed table existed; placeholder folder generated, but formal SOP is still needed.",
            "- Some long manuals were scanned/image-based and produced no text layer; use short SOP PDFs first, or OCR later if those manuals become important.",
            "",
            "## Recommended Next Work Order",
            "",
            "1. Teacher reviews and corrects the generated `knowledge/chunks.md` files for the 10 equipment items with usable SOPs.",
            "2. Choose the first 2-3 devices for real AR rollout and add recognition photos/Vuforia target names.",
            "3. Move approved questions into `quiz_reviewed.json` only after teacher approval.",
            f"4. Integrate `LabSafetyContent/rag/{lab_id}_knowledge.jsonl` into the AI service using `equipmentId` filtering.",
            "5. Add only selected final source PDFs/photos to Git LFS; keep the full raw inbox local unless long-term archiving is required.",
        ]
    )
    write_text(output_dir / "content_gap_report_2026_06_26.md", "\n".join(gap_lines) + "\n")

    csv_path = output_dir / "equipment_review_status_2026_06_26.csv"
    with csv_path.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(
            handle,
            fieldnames=[
                "equipmentId",
                "displayNameCN",
                "status",
                "riskLevel",
                "sourceCount",
                "knowledgeChunkCount",
                "quizDraftCount",
                "hasReviewedQuiz",
                "hasVuforiaTargets",
                "hasRecognitionImages",
                "needsTeacherReview",
            ],
            lineterminator="\n",
        )
        writer.writeheader()
        for summary in summaries:
            writer.writerow(
                {
                    "equipmentId": summary.equipment_id,
                    "displayNameCN": summary.display_name_cn,
                    "status": summary.status,
                    "riskLevel": summary.risk_level,
                    "sourceCount": summary.source_count,
                    "knowledgeChunkCount": summary.knowledge_chunk_count,
                    "quizDraftCount": summary.quiz_draft_count,
                    "hasReviewedQuiz": str(summary.has_reviewed_quiz).lower(),
                    "hasVuforiaTargets": str(summary.has_vuforia_targets).lower(),
                    "hasRecognitionImages": str(summary.has_recognition_images).lower(),
                    "needsTeacherReview": str(summary.needs_teacher_review).lower(),
                }
            )


def validate_outputs(repo_root: Path, lab_id: str, records: list[dict[str, Any]], summaries: list[EquipmentSummary]) -> None:
    if not records:
        raise ValueError("No RAG records generated.")
    if not summaries:
        raise ValueError("No equipment summaries generated.")
    for record in records:
        if not record.get("equipmentId"):
            raise ValueError(f"Missing equipmentId in record: {record}")
        policy = record.get("retrievalPolicy", {})
        if policy.get("mustFilterByEquipmentId") is not True:
            raise ValueError(f"RAG record is missing equipment filter policy: {record['chunkId']}")

    jsonl_path = repo_root / "LabSafetyContent" / "rag" / f"{lab_id}_knowledge.jsonl"
    manifest_path = repo_root / "LabSafetyContent" / "rag" / f"{lab_id}_knowledge_manifest.json"
    loaded_count = 0
    for line in jsonl_path.read_text(encoding="utf-8").splitlines():
        row = json.loads(line)
        if not row["retrievalPolicy"]["mustFilterByEquipmentId"]:
            raise ValueError(f"Invalid RAG policy in {row['chunkId']}")
        loaded_count += 1
    manifest = read_json(manifest_path)
    if manifest["chunkCount"] != loaded_count:
        raise ValueError("Manifest chunk count does not match JSONL.")

    runtime_path = (
        repo_root
        / "Assets"
        / "LabSafety"
        / "Data"
        / "Resources"
        / "AITutor"
        / "Lab001Knowledge.json"
    )
    runtime_data = read_json(runtime_path)
    if runtime_data.get("labId") != lab_id or len(runtime_data.get("chunks", [])) != loaded_count:
        raise ValueError("Unity runtime RAG export does not match the source JSONL.")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Build LabSafetyContent RAG and review indexes.")
    parser.add_argument("--repo-root", type=Path, default=repo_root_from_script())
    parser.add_argument("--lab-id", default=DEFAULT_LAB_ID)
    parser.add_argument("--validate-only", action="store_true")
    return parser.parse_args()


def main() -> None:
    args = parse_args()
    repo_root = args.repo_root.resolve()
    lab_id = args.lab_id
    equipment_root = repo_root / "LabSafetyContent" / "labs" / lab_id / "equipment"
    rag_dir = repo_root / "LabSafetyContent" / "rag"
    review_dir = repo_root / "LabSafetyContent" / "review"

    records, summaries = build_rag_records(equipment_root, lab_id)
    if not args.validate_only:
        write_rag_outputs(rag_dir, lab_id, records, summaries)
        write_unity_rag_export(repo_root, lab_id, records)
        write_review_outputs(review_dir, lab_id, summaries)
        write_equipment_review_packets(review_dir, lab_id, equipment_root, summaries)
        write_admin_review_packets(repo_root, lab_id, equipment_root)
        write_runtime_export(repo_root, lab_id, equipment_root)
    validate_outputs(repo_root, lab_id, records, summaries)
    print(f"Built {len(records)} RAG chunks for {len(summaries)} equipment records.")


if __name__ == "__main__":
    main()
