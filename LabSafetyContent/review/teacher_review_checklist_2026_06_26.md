# Teacher Review Checklist - Lab 001 Equipment Content

Generated: 2026-06-26

Purpose: review AI-drafted SOP summaries, quiz drafts, and metadata before using them for student-facing training or assessment.

## Review Status Table

| Equipment ID | CN Name | Content | Quiz Draft | Source Docs | Vuforia/Photos | Required Review |
|---|---|---:|---:|---:|---|---|
| `beltsanding_001` | 砂带机 | 8 chunks | 3 questions | 1 | targets missing; images missing | Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers. Quiz draft is not approved yet. |
| `bench_drill_001` | 台钻 | 8 chunks | 3 questions | 2 | targets missing; images missing | Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers. Quiz draft is not approved yet. |
| `cncengraving_001` | 数控雕刻机 | 8 chunks | 3 questions | 10 | targets missing; images missing | Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers. Quiz draft is not approved yet. |
| `die_cutting_machine_001` | 模切机 | 8 chunks | 3 questions | 3 | targets missing; images missing | Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers. Quiz draft is not approved yet. |
| `dust_collector_001` | 工业集尘器 / 吸尘器 | 8 chunks | 3 questions | 4 | targets missing; images missing | Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers. Quiz draft is not approved yet. |
| `four_axis_001` | 四轴设备 | 4 chunks | 0 questions | 0 | targets yes; images yes | Placeholder real target: replace with official SOP or map to true device name. |
| `laser_marking_machine_001` | 激光刻印机 | 8 chunks | 3 questions | 3 | targets missing; images missing | Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers. Quiz draft is not approved yet. |
| `lathe_001` | 数控车床 | 8 chunks | 3 questions | 8 | targets missing; images missing | Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers. Quiz draft is not approved yet. |
| `machining_center_001` | 加工中心 | 8 chunks | 3 questions | 5 | targets missing; images missing | Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers. Quiz draft is not approved yet. |
| `press_brake_001` | 折弯机 | 8 chunks | 3 questions | 5 | targets missing; images missing | Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers. Quiz draft is not approved yet. |
| `shearing_machine_001` | 剪板机 | 8 chunks | 3 questions | 3 | targets missing; images missing | Teacher must verify SOP accuracy, PPE, forbidden actions, emergency response, and quiz answers. Quiz draft is not approved yet. |
| `tapping_drilling_machine_001` | 攻钻一体机 | 3 chunks | 0 questions | 1 | targets missing; images missing | Source incomplete: request full SOP before formal use. |

## Teacher Review Questions

- Is the equipment name correct and should it use a real local asset name?
- Who is the responsible person or lab owner for this equipment?
- Which student groups are allowed to operate it independently, supervised, or not at all?
- Are the PPE requirements complete?
- Are any steps missing before startup, during operation, after shutdown, or for cleanup?
- Which actions are strictly forbidden?
- Where is the emergency stop or safe power-off control?
- What abnormal conditions require immediate stop?
- Are draft quiz answers correct and unambiguous?
- Which photos should become Vuforia recognition targets, and which should only be gallery/detail images?

## Review Output Expected

- Move approved questions from `quiz_draft.json` to `quiz_reviewed.json`.
- Change `equipment.json` status from `draft_teacher_review_required` to `reviewed` only after approval.
- Add reviewed source document version names to `source_docs/` when final files are selected for long-term Git LFS storage.
- Add real Vuforia target names to `equipment.json` after the Vuforia database is built.
