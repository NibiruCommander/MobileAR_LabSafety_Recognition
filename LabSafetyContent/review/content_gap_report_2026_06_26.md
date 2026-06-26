# Content Gap Report - Lab 001

Generated: 2026-06-26

This report lists what still blocks production-quality AR training, AI tutor grounding, and quiz deployment.

## Critical Gaps

| Equipment ID | Gap | Why It Matters | Next Action |
|---|---|---|---|
| `beltsanding_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `beltsanding_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |
| `beltsanding_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `bench_drill_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `bench_drill_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |
| `bench_drill_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `cncengraving_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `cncengraving_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |
| `cncengraving_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `die_cutting_machine_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `die_cutting_machine_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |
| `die_cutting_machine_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `dust_collector_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `dust_collector_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |
| `dust_collector_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `four_axis_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `laser_marking_machine_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `laser_marking_machine_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |
| `laser_marking_machine_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `lathe_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `lathe_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |
| `lathe_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `machining_center_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `machining_center_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |
| `machining_center_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `press_brake_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `press_brake_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |
| `press_brake_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `shearing_machine_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `shearing_machine_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |
| `shearing_machine_001` | Quiz not reviewed | Draft questions should not be used as formal assessment. | Teacher reviews and moves accepted items into quiz_reviewed.json. |
| `tapping_drilling_machine_001` | Full SOP missing | Cannot safely generate formal operation/risk/emergency content. | Ask lab owner for complete SOP and photos. |
| `tapping_drilling_machine_001` | Vuforia target mapping missing | AR scan cannot open this equipment entry until target names are added. | Upload recognition photos to Vuforia and record target names in equipment.json. |
| `tapping_drilling_machine_001` | Recognition image archive missing | Future database rebuilds will be hard to audit. | Copy selected final recognition photos into images/recognition with stable names. |

## Missing Source Categories Found During Import

- `angle_grinder_001`: only an incomplete `.baiduyun.p.downloading` video existed; no content folder generated yet.
- `tapping_drilling_machine_001`: only a legacy `.xls` speed table existed; placeholder folder generated, but formal SOP is still needed.
- Some long manuals were scanned/image-based and produced no text layer; use short SOP PDFs first, or OCR later if those manuals become important.

## Recommended Next Work Order

1. Teacher reviews and corrects the generated `knowledge/chunks.md` files for the 10 equipment items with usable SOPs.
2. Choose the first 2-3 devices for real AR rollout and add recognition photos/Vuforia target names.
3. Move approved questions into `quiz_reviewed.json` only after teacher approval.
4. Integrate `LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl` into the AI service using `equipmentId` filtering.
5. Add only selected final source PDFs/photos to Git LFS; keep the full raw inbox local unless long-term archiving is required.
