# 四轴设备 Review Packet

- equipmentId: `four_axis_001`
- displayNameEN: Four-Axis Equipment
- labId: `lab_001_main_lab`
- contentStatus: `draft`
- riskLevel: `medium`
- quizDraftCount: `1`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `true`
- recognitionImagesAvailable: `true`

## Source Documents

- No source document recorded yet.

## Extracted SOP Content for Review

### overview

First real equipment target connected to the AR training flow. The current text
is not the official SOP.

### recognition

Eight Image Targets map to the same equipment entry. The front, back, left,
right, and panel photos are recognition anchors, not separate devices.

### teacher-review-required

- official Chinese equipment name
- model and manufacturer
- access requirement
- PPE requirement
- forbidden operations
- startup and shutdown steps
- abnormal condition handling
- common student questions

## Draft Quiz Questions

### Q1. 多个图像目标映射到同一设备是什么意思？

- status: `ai_draft_teacher_review_required`
- EN: What does it mean when several image targets map to the same equipment?
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 不同角度都会打开同一个设备培训模块 | Different views open the same equipment training module | yes |
| 1 | 每个角度都被当成不同设备 | Each view is treated as a different device |  |
| 2 | 应用应同时显示八个标签 | The app should show eight labels at once |  |

**Draft explanation**

- CN: 这些 target 是识别锚点，它们共同指向同一台真实设备。
- EN: The targets are recognition anchors. They all identify the same physical equipment.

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

AI answers for `four_axis_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
