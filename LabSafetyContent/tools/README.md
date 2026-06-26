# LabSafetyContent Tools

These tools keep the local content library reproducible.

## Build RAG and Review Indexes

Run from the Unity project root:

```bash
python3 LabSafetyContent/tools/build_content_indexes.py
```

The script reads:

- `LabSafetyContent/labs/lab_001_main_lab/equipment/*/equipment.json`
- `LabSafetyContent/labs/lab_001_main_lab/equipment/*/knowledge/chunks.md`
- `LabSafetyContent/labs/lab_001_main_lab/equipment/*/quiz/quiz_draft.json`
- `LabSafetyContent/labs/lab_001_main_lab/equipment/*/quiz/quiz_reviewed.json`

It writes:

- `LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl`
- `LabSafetyContent/rag/lab_001_main_lab_knowledge_manifest.json`
- `LabSafetyContent/rag/RAG_POLICY.md`
- `LabSafetyContent/review/teacher_review_checklist_2026_06_26.md`
- `LabSafetyContent/review/content_gap_report_2026_06_26.md`
- `LabSafetyContent/review/equipment_review_status_2026_06_26.csv`

## Validation Only

```bash
python3 LabSafetyContent/tools/build_content_indexes.py --validate-only
```

Validation checks that generated RAG chunks are scoped by `equipmentId`, because
the AI tutor must not answer a scanned equipment question from another machine's
material.

## Workflow

1. Add or update a device folder under `labs/lab_001_main_lab/equipment/`.
2. Update `equipment.json`, `knowledge/chunks.md`, and draft quiz files.
3. Run this tool.
4. Commit the updated text files.
5. Add large PDFs, photos, videos, or Vuforia packages only when they are needed
   long term; those files should go through Git LFS.
