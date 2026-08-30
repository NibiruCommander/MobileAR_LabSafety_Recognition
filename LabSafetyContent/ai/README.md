# AI and RAG Integration Assets

This folder contains the prompt and retrieval contract for the AR lab safety tutor.
Unity uses the generated knowledge resource with the local Ollama or FastAPI
gateway provider and falls back to embedded safety content when neither service
is available.

## Current Content State

- Lab: `lab_001_main_lab`
- Equipment records: `12`
- RAG chunks: `84`
- Runtime catalog draft: `LabSafetyContent/runtime_exports/lab_001_main_lab_equipment_catalog_draft.json`
- Teacher review packets: `LabSafetyContent/review/equipment_packets/`

## Core Principle

The AI tutor must be equipment-scoped. When a student scans or selects a device,
the active `equipmentId` becomes the retrieval boundary. The tutor should not use
another machine's SOP to answer the current machine's question.

Explicit mention expansion is the only exception. If the student clearly names
another equipment item in the question, the tutor may use the active equipment
and the named equipment only. It must not expose a broad comparison mode or
search the whole lab library.

## Files

- `prompts/equipment_scoped_tutor_system_prompt.md`: system/developer prompt for the student-facing tutor.
- `prompts/quiz_generation_teacher_review_prompt.md`: prompt for generating quiz drafts from reviewed equipment content.
- `rag_runtime_contract.json`: machine-readable retrieval and guardrail contract.
- `rag_metadata_schema.md`: explanation of the JSONL fields and filtering rules.
