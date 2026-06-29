# Operation Manual Page Map

Source PDF: `LabSafetyContent/inbox/raw_teacher_materials_2026_06_26/operation manmual.pdf`

This source is a workshop-level CNC operation manual. It should not be used as a
single global knowledge source. Split retrieval by equipment and page range.

## Equipment Page Ranges

| Equipment ID | Equipment | PDF Pages | Manual Section |
|---|---|---:|---|
| `cncengraving_001` | 数控雕刻机 / CNC Engraving Machine | 6-106 | Parts 1-3: coaster, planar four-bar mechanism, bookmark tutorials |
| `machining_center_001` | 加工中心 / CNC Machining Center | 107-132 | Part 4: anti-gravity levitator tutorial |
| `lathe_001` | 数控车床 / CNC Lathe | 133-149 | Part 5: vase tutorial |

## RAG Use Rule

When answering from this PDF, retrieve only the pages mapped to the active
equipment unless the student explicitly names another equipment item.

Answers should cite the source as:

```text
Source: operation manmual.pdf, p. <page>
```

The PDF can support draft quiz generation, but quiz items remain draft until a
teacher moves them into `quiz_reviewed.json`.

## Notes

- The filename keeps the original spelling `operation manmual.pdf` to match the
  file provided by the lab.
- Page numbers above are PDF page numbers as displayed by extraction tools.
- This manual includes software modeling and practical operation steps. For
  safety-critical authorization, teacher/lab-owner review is still required.
