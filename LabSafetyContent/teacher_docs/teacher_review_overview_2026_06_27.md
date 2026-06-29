# AR 实验室安全培训内容审核总览

生成日期：2026-06-27
项目：MobileAR_LabSafety_Recognition
实验室：`lab_001_main_lab`

## 1. 当前整理结果

本轮整理已将老师/实验室资料转换为适合教学 App 使用的多层内容结构：

- 面向学生 App：设备风险、操作步骤、注意事项、应急处置、草稿 quiz。
- 面向 AI/RAG：按 `equipmentId` 强制隔离的知识块，共 `87` 条。
- 面向老师审核：每台设备一个 review packet，集中展示 SOP 摘要、题目草稿和审核勾选项。
- 面向 Unity：生成 runtime catalog draft，但暂不覆盖当前正式运行目录。

## 2. 设备覆盖状态

| Equipment ID | CN Name | Risk | Sources | RAG Chunks | Quiz Draft | Vuforia/Photos | Status |
|---|---|---:|---:|---:|---:|---|---|
| `beltsanding_001` | 砂带机 | medium | 1 | 8 | 3 | targets yes; images yes | `draft_teacher_review_required` |
| `bench_drill_001` | 台钻 | medium | 2 | 8 | 3 | targets missing; images missing | `draft_teacher_review_required` |
| `cncengraving_001` | 数控雕刻机 | high | 10 | 8 | 3 | targets yes; images yes | `draft_teacher_review_required` |
| `die_cutting_machine_001` | 模切机 | high | 3 | 8 | 3 | targets missing; images missing | `draft_teacher_review_required` |
| `dust_collector_001` | 工业集尘器 / 吸尘器 | medium | 4 | 8 | 3 | targets missing; images missing | `draft_teacher_review_required` |
| `laser_marking_machine_001` | 激光刻印机 | high | 3 | 8 | 3 | targets missing; images missing | `draft_teacher_review_required` |
| `lathe_001` | 数控车床 | high | 8 | 8 | 3 | targets missing; images missing | `draft_teacher_review_required` |
| `machining_center_001` | 加工中心 | high | 5 | 8 | 3 | targets yes via legacy `four-axis_001`; images yes | `draft_teacher_review_required` |
| `press_brake_001` | 折弯机 | high | 5 | 8 | 3 | targets missing; images missing | `draft_teacher_review_required` |
| `shearing_machine_001` | 剪板机 | high | 3 | 8 | 3 | targets missing; images missing | `draft_teacher_review_required` |
| `tapping_drilling_machine_001` | 攻钻一体机 | medium | 1 | 3 | 0 | targets missing; images missing | `source_incomplete` |

## 3. 需要老师重点审核的问题

1. 设备名称是否应该改成实验室真实资产名称。
2. 每台设备的负责人、准入权限、是否允许学生独立操作。
3. PPE 是否完整，尤其是切削、激光、粉尘和高反材料相关设备。
4. 操作流程是否缺少开机前检查、加工中检查、关机和清洁维护。
5. 应急处置是否准确，是否需要明确急停按钮位置或断电流程。
6. 草稿 quiz 是否有且只有一个明确正确答案。
7. 哪些照片用于 Vuforia 识别，哪些只用于详情页展示。

## 4. AI/RAG 设计原则

系统采用“AR 标签上下文约束的设备级 RAG”：学生扫描某台设备后，AI 只能检索同一 `equipmentId` 的知识块。这样可以避免学生在砂带机标签下问问题时，AI 使用车床或激光刻印机的 SOP 误答。

该机制适合安全培训场景，因为实验室设备之间的风险、PPE、急停方式、操作顺序差异很大，不能只做普通知识库问答。

## 5. Unity 使用边界

`LabSafetyContent/runtime_exports/lab_001_main_lab_equipment_catalog_draft.json` 已按 Unity 当前设备目录结构导出，但它仍是草稿。多数设备尚未绑定 Vuforia target，不能直接覆盖 `Assets/LabSafety/Data/Resources/LabSafetyEquipmentCatalog.json`。

建议流程：

1. 先选 2-3 台设备完成照片和 Vuforia target。
2. 在对应 `equipment.json` 中加入 target 名称。
3. 重新运行 `python3 LabSafetyContent/tools/build_content_indexes.py`。
4. 只把已经有 target 且内容经过审核的设备合并进 Unity runtime catalog。

## 6. 当前主要缺口

- 攻钻一体机：只有转速表，缺完整 SOP。
- 角磨机：只有未下载完成的视频，暂不能生成正式内容。
- 加工中心沿用早期 `four-axis_001` 多角度 target；App 中已统一显示为加工中心。
- 砂带机和数控雕刻机已补充 Vuforia target 和识别照片归档，仍需教师审核题库和 SOP 摘要。
- 其他多数设备：内容已整理，但缺 Vuforia target 映射和识别照片归档。
- 所有 quiz：目前仍是 AI 草稿，正式考核前必须老师审核。

## 7. 建议下一步

第一阶段：老师审核内容，确定每台设备名称、PPE、禁止操作和应急流程。
第二阶段：选择 2-3 台优先落地设备，完成照片命名、Vuforia target、Unity runtime catalog 合并。
第三阶段：接入 AI API，使用 `equipmentId` 过滤 RAG，并在真机上测试标签问答。
第四阶段：整理实验数据，为论文/发刊提供“AR 场景上下文约束 RAG 安全培训”的技术路线和评估指标。
