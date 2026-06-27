# Publication / Paper Technical Concept Note

## Working Direction

A context-aware AR laboratory safety training system that combines Vuforia-based equipment recognition, equipment-scoped RAG, teacher-reviewed SOP content, and mobile AR emergency guidance.

## Core Technical Idea

The system does not treat the AI tutor as a generic lab-safety chatbot. Instead, the AR recognition result becomes a hard context boundary. When a device target is recognized, the app activates one `equipmentId`; all AI retrieval, quiz explanation, and safety guidance are constrained to that equipment record.

This is important for safety-critical education because wrong cross-equipment transfer can be dangerous. For example, a response grounded in CNC lathe content should not be used when the student is viewing a belt sander.

## Possible Innovation Claims

1. AR-tag-driven retrieval boundary: visual recognition controls RAG scope at the equipment level.
2. Teacher-in-the-loop safety content pipeline: source SOP -> structured chunks -> draft quiz -> teacher review -> runtime catalog.
3. Dual-mode knowledge delivery: visual AR labels provide immediate context, while RAG provides deeper explanation without leaving the device page.
4. Auditability for safety education: every AI answer can be traced back to an equipment folder, source document list, and review status.
5. Progressive deployment model: content can be prepared before Vuforia targets are complete, then activated equipment by equipment.

## System Pipeline

```text
Teacher SOP / photos / manuals
        ↓
Stable equipment folder with equipmentId
        ↓
Structured knowledge chunks + quiz draft
        ↓
Teacher review packet
        ↓
RAG JSONL + runtime catalog draft
        ↓
Unity AR recognition + equipment-scoped AI tutor
```

## Evaluation Ideas

- Recognition stability: target rating, tracking continuity, label jitter, recognition distance.
- Learning effectiveness: pre/post quiz improvement, completion rate, wrong-action reduction.
- AI answer safety: percentage of answers grounded in correct equipment chunks, refusal accuracy for missing information.
- Usability: task completion time, perceived clarity, screen clutter, AR label readability.
- Maintainability: time required to add a new equipment SOP and generate review/runtime assets.

## Research Questions

1. Does equipment-scoped RAG reduce unsafe or irrelevant AI responses compared with a general lab-safety knowledge base?
2. Does AR recognition plus contextual safety labeling improve student recall of equipment-specific procedures?
3. Can a teacher-review content pipeline make AI-assisted safety training auditable enough for laboratory deployment?
4. How should AR UI balance immediate visual guidance and deeper AI explanation without increasing cognitive load?

## Current Evidence Assets in This Repo

- RAG chunks: `LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl`
- Prompt contract: `LabSafetyContent/ai/prompts/equipment_scoped_tutor_system_prompt.md`
- Review packets: `LabSafetyContent/review/equipment_packets/`
- Runtime draft: `LabSafetyContent/runtime_exports/lab_001_main_lab_equipment_catalog_draft.json`
- Emergency navigation scaffold and AR ground-route prototype in Unity scripts.

## Recommended Paper Framing

Use the current MVP as a design-and-prototype study first. Avoid claiming full autonomous navigation or fully validated AI tutoring until real-lab testing is complete. The stronger claim is the engineering workflow: AR recognition creates a safety-critical context key, and RAG is constrained by that key with teacher review before formal assessment.
