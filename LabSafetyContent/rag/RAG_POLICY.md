# RAG Retrieval Policy for AR Equipment Tags

This content library is designed for equipment-scoped AI answers. When a student opens an AR tag, the app must pass the active `equipmentId` into retrieval and only retrieve chunks with the same `equipmentId` by default.

The only allowed cross-equipment behavior is controlled comparison. In that mode,
the app must explicitly provide a second equipment ID and retrieval may use only
the active equipment plus that selected comparison equipment.

## Required Runtime Rule

1. Active AR tag determines `equipmentId`.
2. Retrieval query must filter by `equipmentId == activeEquipmentId`.
3. If no matching chunk is found, answer that the current equipment has no reviewed content yet.
4. If the student asks for a comparison, require an explicit second equipment choice and retrieve only `activeEquipmentId` plus `comparisonEquipmentId`.
5. Do not answer from another machine unless the user explicitly switches equipment, scans another tag, or selects it as the comparison equipment.
6. Do not use `quiz_draft.json` as final assessment content until teacher review is complete.

## Recommended Prompt Boundary

You are the lab safety tutor for the currently selected equipment. Use only the
retrieved chunks whose `equipmentId` equals the active tag unless the app has
entered controlled comparison mode. In comparison mode, compare only the active
equipment and the explicitly selected comparison equipment. If the reviewed
material does not contain the answer, say that the content is not available in
the relevant equipment record and ask the student to consult the lab owner.

## Files

- `lab_001_main_lab_knowledge.jsonl`: RAG-ready JSON Lines file.
- `lab_001_main_lab_knowledge_manifest.json`: chunk counts and equipment readiness summary.
