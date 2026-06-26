# 砂带机 Review Packet

- equipmentId: `beltsanding_001`
- displayNameEN: Belt Sander
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `medium`
- quizDraftCount: `3`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `false`
- recognitionImagesAvailable: `false`

## Source Documents

- `设备SOP/砂带机/砂带机SOP.pdf`

## Extracted SOP Content for Review

### Scope

用于工件表面打磨和固定角度打磨的砂带设备。当前内容来自砂带机 SOP，需实验室负责人审核后用于正式培训。

### Required PPE

- 护目镜

### Operation Flow

1. 佩戴护目镜。
2. 将电源开关打到 ON。
3. 自由打磨时站在设备侧面，双手拿牢工件进行打磨。
4. 固定打磨时先调整角度调节器到所需角度。
5. 固定打磨时人员站在设备侧面，将工件放在工作台上实施打磨。
6. 结束后将开关打到 OFF。

### Main Risks

- 砂带高速运动可能卷入手指、衣物或松散物品。
- 打磨产生粉尘、飞屑和火花，可能伤眼或引发吸入风险。
- 工件未握稳可能被砂带带走或弹出。

### Precautions

- 不要正对砂带站立，优先站在设备侧面。
- 打磨前确认工件可稳定握持或稳定放置。
- 避免手指靠近砂带运动区域。
- 长发、宽松袖口和挂绳应收紧。

### Emergency Response

发现异常振动、异响、工件失控或人员受伤时，立即关闭电源并通知实验室负责人。

### RAG Boundary

- AI answers for `beltsanding_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.

## Draft Quiz Questions

### Q1. 使用砂带机前必须佩戴哪类防护用品？

- status: `ai_draft_teacher_review_required`
- EN: What PPE is required before using the belt sander?
- source: `砂带机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 护目镜 | Safety goggles | yes |
| 1 | 一次性手套即可 | Disposable gloves only |  |
| 2 | 耳机 | Headphones |  |

**Draft explanation**

- CN: SOP 明确要求佩戴护目镜。
- EN: The SOP requires safety goggles.

### Q2. 自由打磨时人员应站在哪里？

- status: `ai_draft_teacher_review_required`
- EN: Where should the operator stand during freehand sanding?
- source: `砂带机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 设备侧面 | At the side of the machine | yes |
| 1 | 砂带正前方 | Directly in front of the belt |  |
| 2 | 设备后方越远越好 | Far behind the machine |  |

**Draft explanation**

- CN: SOP 写明自由打磨时站在设备侧面并拿牢工件。
- EN: The SOP states the operator should stand at the side and hold the workpiece firmly.

### Q3. 结束使用后应如何关闭设备？

- status: `ai_draft_teacher_review_required`
- EN: How should the machine be shut down after use?
- source: `砂带机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 将开关打到 OFF | Turn the switch to OFF | yes |
| 1 | 拔掉任意线缆 | Pull any cable |  |
| 2 | 让砂带自然一直运行 | Leave the belt running |  |

**Draft explanation**

- CN: SOP 最后一步是将开关打到 OFF。
- EN: The final SOP step is switching the machine OFF.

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

AI answers for `beltsanding_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
