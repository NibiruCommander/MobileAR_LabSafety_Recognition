# 模切机 Review Packet

- equipmentId: `die_cutting_machine_001`
- displayNameEN: Packaging Die Cutting Machine
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `high`
- quizDraftCount: `3`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `false`
- recognitionImagesAvailable: `false`

## Source Documents

- `设备SOP/模切机/模切机SOP.pdf`
- `设备SOP/模切机/Open.xlsx`
- `设备SOP/模切机/Close.xlsx`

## Extracted SOP Content for Review

### Scope

用于包装材料模切/开槽等加工，资料强调仅限经纬官方认可技术人员培训后操作。

### Required PPE

- 护目镜、防割手套按材料和刀具要求确认

### Operation Flow

1. 右侧后方总电源顺时针旋转打开，确认绿色指示灯亮。
2. 前侧操作台红色开关向右旋转弹起，等待屏幕启动。
3. 点击经纬科技字样，机器复位检查归位。
4. 复位过程设备会运动，必须观察周围有无人员。
5. 根据工具类型安装震动刀、拖刀、压轮或开槽工具等。
6. 安装刀片时确认刀刃方向和锁紧状态。

### Main Risks

- 未经培训操作可能造成人身伤害或损坏设备。
- 设备复位时会运动，周围人员靠近有碰撞风险。
- 刀片安装方向错误或未锁紧可能导致刀具风险。

### Precautions

- 未经过培训不得操作。
- 复位前确认设备周围无人。
- 刀片安装到底并拧紧小螺丝，工具锁紧后再运行。

### Emergency Response

设备复位或加工中出现碰撞、异常运动、刀具松动或人员进入危险区域时，立即停止并通知负责人。

### RAG Boundary

- AI answers for `die_cutting_machine_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.

## Draft Quiz Questions

### Q1. 模切机资料明确谁可以操作？

- status: `ai_draft_teacher_review_required`
- EN: Who is allowed to operate the die cutting machine according to the material?
- source: `模切机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 经纬官方认可技术人员培训后人员 | Personnel trained and approved by Jingwei technicians | yes |
| 1 | 任何学生 | Any student |  |
| 2 | 只要会开机即可 | Anyone who can power it on |  |

**Draft explanation**

- CN: 资料写明本教程只针对经纬官方认可技术人员培训后方可操作。
- EN: The manual states operation is only for personnel trained by approved Jingwei technicians.

### Q2. 机器复位检查归位时需要注意什么？

- status: `ai_draft_teacher_review_required`
- EN: What must be checked during reset/homing?
- source: `模切机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 观察周围有无人员 | Check whether people are nearby | yes |
| 1 | 关闭所有灯光 | Turn off all lights |  |
| 2 | 拔出所有工具 | Remove all tools |  |

**Draft explanation**

- CN: 资料说明机器复位时会动，应观察周围有无人员。
- EN: The material states the machine moves during reset, so check for nearby people.

### Q3. 震动刀刀片安装后需要怎么处理小螺丝？

- status: `ai_draft_teacher_review_required`
- EN: What should be done to the small screws after installing the oscillating knife blade?
- source: `模切机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 拧紧 | Tighten them | yes |
| 1 | 全部拆除 | Remove all of them |  |
| 2 | 保持松动 | Leave them loose |  |

**Draft explanation**

- CN: 资料要求刀片装到底后把螺丝拧紧。
- EN: The material requires tightening the screws after fully inserting the blade.

## Teacher Approval Checklist

- [ ] Equipment name and model are correct.
- [ ] Required PPE is complete.
- [ ] Operation steps are correct and in the right order.
- [ ] Main risks are accurate and not overstated/understated.
- [ ] Forbidden actions are explicitly covered.
- [ ] Emergency stop / safe shutdown response is correct.
- [ ] Quiz questions have one clear correct answer.
- [ ] Approved questions have been moved to `quiz_reviewed.json`.
- [ ] Vuforia target names are recorded after database upload.
- [ ] Recognition photos are archived with stable file names.

## Notes for AI Tutor

AI answers for `die_cutting_machine_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
