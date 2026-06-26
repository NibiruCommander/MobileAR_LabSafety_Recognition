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
DEFAULT_LAB_ID = "lab_001_main_lab"
SKIP_EQUIPMENT_IDS = {"equipment_template"}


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
            records.append(
                {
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
            )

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
                has_vuforia_targets=bool(equipment.get("vuforiaTargets")),
                has_recognition_images=bool(equipment.get("recognitionImages")),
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
                "This content library is designed for equipment-scoped AI answers. When a student opens an AR tag, the app must pass the active `equipmentId` into retrieval and only retrieve chunks with the same `equipmentId`.",
                "",
                "## Required Runtime Rule",
                "",
                "1. Active AR tag determines `equipmentId`.",
                "2. Retrieval query must filter by `equipmentId == activeEquipmentId`.",
                "3. If no matching chunk is found, answer that the current equipment has no reviewed content yet.",
                "4. Do not answer from another machine unless the user explicitly switches equipment or scans another tag.",
                "5. Do not use `quiz_draft.json` as final assessment content until teacher review is complete.",
                "",
                "## Recommended Prompt Boundary",
                "",
                "You are the lab safety tutor for the currently selected equipment only. Use only the retrieved chunks whose `equipmentId` equals the active tag. If the student asks about another machine, tell them to scan or select that machine first. If the reviewed material does not contain the answer, say that the content is not available in the current equipment record and ask the student to consult the lab owner.",
                "",
                "## Files",
                "",
                f"- `{lab_id}_knowledge.jsonl`: RAG-ready JSON Lines file.",
                f"- `{lab_id}_knowledge_manifest.json`: chunk counts and equipment readiness summary.",
                "",
            ]
        ),
    )


def review_message(summary: EquipmentSummary) -> str:
    if summary.status == "source_incomplete":
        return "Source incomplete: request full SOP before formal use."
    if summary.equipment_id == "four_axis_001":
        return "Placeholder real target: replace with official SOP or map to true device name."

    message = "Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers."
    if summary.quiz_draft_count and not summary.has_reviewed_quiz:
        message += " Quiz draft is not approved yet."
    return message


def pluralize(count: int, singular: str, plural: str) -> str:
    label = singular if count == 1 else plural
    return f"{count} {label}"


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
        write_review_outputs(review_dir, lab_id, summaries)
    validate_outputs(repo_root, lab_id, records, summaries)
    print(f"Built {len(records)} RAG chunks for {len(summaries)} equipment records.")


if __name__ == "__main__":
    main()
