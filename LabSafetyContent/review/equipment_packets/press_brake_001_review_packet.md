# 折弯机 Review Packet

- equipmentId: `press_brake_001`
- displayNameEN: Magnetic Sheet Metal Bending Machine
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `high`
- quizDraftCount: `3`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `false`
- recognitionImagesAvailable: `false`

## Source Documents

- `设备SOP/折弯机/折弯机SOP.pdf`
- `设备SOP/折弯机/中文安装操作说明书(1).pdf`
- `设备SOP/折弯机/Dingtalk_20240415094244.jpg`
- `设备SOP/折弯机/WeChat_20230209161432.mp4`
- `设备SOP/折弯机/WeChat_20230209161439.mp4`

## Extracted SOP Content for Review

### Scope

电磁手动折弯机利用电磁铁夹紧钣金件，通过抬起把柄完成折弯。

### Required PPE

- 护目镜、防割手套

### Operation Flow

1. 佩戴护目镜和防割手套。
2. 使用内六角扳手调整固定停止环到所需折弯角度。
3. 通过旋转压板上的旋钮调整折弯间隙。
4. 将板材放置到需要折弯的位置。
5. 按下 Power 按钮接通电源。
6. 按下 Bending 按钮接通磁性线圈。
7. 持续按住 START 按钮或脚踏开关吸稳工件。
8. 双手抬起把柄完成折弯。

### Main Risks

- 夹紧和折弯过程可能造成夹伤。
- 板材边缘锋利，可能割伤手部。
- 磁性夹紧未稳定时工件可能移位。

### Precautions

- 必须持续按住 START 或脚踏开关确保工件吸稳。
- 折弯前确认停止环角度和折弯间隙。
- 双手抬把柄时保持身体和手指离开夹紧危险区。

### Emergency Response

发生夹伤、工件移位、无法释放或电磁异常时，立即释放操作，断电并通知负责人。

### RAG Boundary

- AI answers for `press_brake_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.

## Draft Quiz Questions

### Q1. 折弯机 SOP 要求佩戴哪些防护用品？

- status: `ai_draft_teacher_review_required`
- EN: What PPE does the bending machine SOP require?
- source: `折弯机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 护目镜和防割手套 | Safety goggles and cut-resistant gloves | yes |
| 1 | 只需耳塞 | Earplugs only |  |
| 2 | 无需防护 | No PPE |  |

**Draft explanation**

- CN: SOP 第一项要求佩戴护目镜、防割手套。
- EN: The SOP requires safety goggles and cut-resistant gloves.

### Q2. 吸稳工件时需要持续按住什么？

- status: `ai_draft_teacher_review_required`
- EN: What must be held to keep the workpiece clamped?
- source: `折弯机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | START 按钮或脚踏开关 | START button or foot pedal | yes |
| 1 | 关闭按钮 | Power-off button |  |
| 2 | 显示器边框 | Display frame |  |

**Draft explanation**

- CN: SOP 写明需持续按住 START 按钮或脚踏开关。
- EN: The SOP states that START or foot pedal must be held continuously.

### Q3. 折弯动作如何完成？

- status: `ai_draft_teacher_review_required`
- EN: How is the bending action performed?
- source: `折弯机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 双手抬起把柄 | Lift the handle with both hands | yes |
| 1 | 单手推显示屏 | Push the display with one hand |  |
| 2 | 踩油门踏板 | Press an accelerator pedal |  |

**Draft explanation**

- CN: SOP 最后一步是双手抬起把柄实现折弯。
- EN: The final SOP step is lifting the handle with both hands.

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

AI answers for `press_brake_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
