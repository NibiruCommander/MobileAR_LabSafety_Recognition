# RAG Retrieval Policy for AR Equipment Tags

This content library is designed for equipment-scoped AI answers. When a student opens an AR tag, the app must pass the active `equipmentId` into retrieval and only retrieve chunks with the same `equipmentId` by default.

The only allowed cross-equipment behavior is explicit mention expansion. If the student clearly names another equipment item in the question, retrieval may use the active equipment plus the explicitly mentioned equipment. The app should not show a separate comparison mode or search the whole lab library.

## Required Runtime Rule

1. Active AR tag determines `equipmentId`.
2. Retrieval query must filter by `equipmentId == activeEquipmentId`.
3. If no matching chunk is found, answer that the current equipment has no reviewed content yet.
4. If the student explicitly names another equipment item, retrieve only `activeEquipmentId` plus the named equipment ID.
5. If the student says only "another device", "that machine", or similar vague wording, ask them to name the equipment.
6. Do not answer from another machine unless the user explicitly switches equipment, scans another tag, or names it in the question.
7. Do not use `quiz_draft.json` as final assessment content until teacher review is complete.
8. For workshop-level manuals, first map PDF page ranges to equipment IDs. Retrieve only pages belonging to the active or explicitly mentioned equipment.

## Recommended Prompt Boundary

You are the lab safety tutor for the currently selected equipment. Use only the retrieved chunks whose `equipmentId` equals the active tag unless the student's question explicitly names another equipment item. In that case, use only the active equipment and the named equipment. If the reviewed material does not contain the answer, say that the content is not available in the relevant equipment record and ask the student to consult the lab owner.

## Files

- `lab_001_main_lab_knowledge.jsonl`: RAG-ready JSON Lines file.
- `lab_001_main_lab_knowledge_manifest.json`: chunk counts and equipment readiness summary.
- `../shared_sources/operation_manual_page_map.json`: page-range map for the workshop CNC operation manual.
