# 台钻 Review Packet

- equipmentId: `bench_drill_001`
- displayNameEN: Bench Drill
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `medium`
- quizDraftCount: `3`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `false`
- recognitionImagesAvailable: `false`

## Source Documents

- `设备SOP/台钻/台钻SOP.pdf`
- `设备SOP/台钻/台钻.pdf`

## Extracted SOP Content for Review

### Scope

用于钻孔作业，资料包含钻夹头安装、装刀、行程调整、脚踏/定深反转功能和开关机步骤。

### Required PPE

- 护目镜

### Operation Flow

1. 佩戴护目镜。
2. 将钻夹头套入主轴端部并顺时针转动钻夹头。
3. 将钻头塞入钻夹头，用钻夹头钥匙顺时针旋紧。
4. 旋松右侧锁紧盖板后通过旋转刻度线调整下刀行程。
5. 按绿色按钮启动电源。
6. 根据需要选择脚踏反转或脚踏反转加定深反转。
7. 按红色按钮关闭电源。

### Main Risks

- 旋转钻头可能卷入头发、衣物或手套。
- 钻头未夹紧可能脱落。
- 飞屑可能伤眼。

### Precautions

- 钻头必须用钻夹头钥匙夹紧。
- 钻孔时保持工件稳定，不用手直接扶持危险位置。
- 长发、宽松衣物和挂绳应收紧。

### Emergency Response

钻头卡滞、工件松动、飞屑伤人或异常声音出现时，立即关闭电源并通知负责人。

### RAG Boundary

- AI answers for `bench_drill_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.

## Draft Quiz Questions

### Q1. 台钻操作前需要佩戴什么？

- status: `ai_draft_teacher_review_required`
- EN: What PPE is required before using the bench drill?
- source: `台钻SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 护目镜 | Safety goggles | yes |
| 1 | 墨镜 | Sunglasses |  |
| 2 | 无需防护 | No PPE |  |

**Draft explanation**

- CN: 台钻 SOP 第一项为佩戴护目镜。
- EN: Bench drill SOP first requires safety goggles.

### Q2. 钻头应如何固定？

- status: `ai_draft_teacher_review_required`
- EN: How should the drill bit be secured?
- source: `台钻SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 用钻夹头钥匙顺时针旋紧 | Tighten clockwise with the chuck key | yes |
| 1 | 用手轻轻插入即可 | Insert it lightly by hand only |  |
| 2 | 用胶带固定 | Use tape |  |

**Draft explanation**

- CN: SOP 要求用钻夹头钥匙顺时针方向旋紧。
- EN: The SOP requires tightening clockwise with the chuck key.

### Q3. 关闭台钻电源应按哪个按钮？

- status: `ai_draft_teacher_review_required`
- EN: Which button turns off the bench drill?
- source: `台钻SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 红色按钮 | Red button | yes |
| 1 | 绿色按钮 | Green button |  |
| 2 | 脚踏板 | Foot pedal |  |

**Draft explanation**

- CN: SOP 最后一步为按红色按钮关闭电源。
- EN: The final SOP step is pressing the red button to turn off power.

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

AI answers for `bench_drill_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
