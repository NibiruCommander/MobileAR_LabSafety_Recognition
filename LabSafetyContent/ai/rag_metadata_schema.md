# RAG Metadata Schema

The RAG source file is `LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl`.
Each line is one chunk.

## Required Fields

| Field | Meaning | Runtime Use |
|---|---|---|
| `chunkId` | Stable chunk identifier | logging/debug |
| `labId` | Lab scope | multi-lab filtering later |
| `equipmentId` | Device scope | required retrieval filter |
| `displayNameCN` | Chinese equipment name | UI/debug |
| `displayNameEN` | English equipment name | UI/debug |
| `riskLevel` | high/medium/low | prioritization and UI label |
| `status` | draft/reviewed/source_incomplete | review warning |
| `section` | SOP section name | answer framing |
| `sourceDocuments` | source file names | teacher audit |
| `sourcePages` | optional PDF page range or page list | student citation and source trace |
| `language` | chunk language | response language matching |
| `text` | chunk content | answer generation |
| `retrievalPolicy.mustFilterByEquipmentId` | hard safety boundary | must be true |

## Runtime Query Pattern

```text
WHERE labId = currentLabId
AND equipmentId = activeEquipmentId
```

Do not run broad lab-wide retrieval for student answers unless the user is in a teacher/admin search mode.
