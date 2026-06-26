# 加工中心 Review Packet

- equipmentId: `machining_center_001`
- displayNameEN: Machining Center
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `high`
- quizDraftCount: `3`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `false`
- recognitionImagesAvailable: `false`

## Source Documents

- `设备SOP/加工中心/开机.pdf`
- `设备SOP/加工中心/关机.pdf`
- `设备SOP/加工中心/原点设置.pdf`
- `设备SOP/加工中心/对刀.pdf`
- `设备SOP/加工中心/加工中心操作手册.pdf`

## Extracted SOP Content for Review

### Scope

用于数控铣削/加工，当前资料覆盖开机、急停复位、原点设置、对刀、关机和设备安全须知。

### Required PPE

- 护目镜、防护鞋、防割手套按实验室要求确认

### Operation Flow

1. 开机：背面总电源打到 ON，按设备 ON 键，顺时针旋转急停按钮解除急停并按 Reset。
2. 原点设置：进入手轮模式，主轴正转并按需要调整速度，摇动手轮到建模原点，进入 OFT/SET 工件坐标系设置 G54 的 X/Y/Z。
3. 对刀：进入单动，输入对刀程序，关闭前门，程序启动，随后在 OFT/SET 确认刀长信息。
4. 关机：按紧急停止，点击 OFF，在电柜处总电源打到 OFF，确认运行灯不亮。

### Main Risks

- 主轴和刀具高速旋转，存在切削、飞屑和夹伤风险。
- 前门未关闭或程序错误可能导致设备和人员风险。
- 原点、刀长或坐标系错误可能造成撞刀。

### Precautions

- 对刀程序启动前必须关闭前门。
- G54 坐标和刀长信息必须确认。
- 急停解除后必须复位报警。
- 未经培训不得独立运行程序。

### Emergency Response

出现撞刀、异常振动、异响、报警或人员靠近危险区域时，立即急停并通知负责人。

### RAG Boundary

- AI answers for `machining_center_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.

## Draft Quiz Questions

### Q1. 加工中心开机后解除急停报警需要按哪个键？

- status: `ai_draft_teacher_review_required`
- EN: Which key resets the emergency-stop alarm after startup?
- source: `开机.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | Reset 键 | Reset key | yes |
| 1 | Start 键 | Start key |  |
| 2 | 照明键 | Light key |  |

**Draft explanation**

- CN: 开机 SOP 第 4 步为按 Reset 复位急停报警。
- EN: Startup SOP step 4 is pressing Reset to clear the emergency-stop alarm.

### Q2. 对刀程序启动前必须确认什么？

- status: `ai_draft_teacher_review_required`
- EN: What must be confirmed before starting the tool-setting program?
- source: `对刀.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 前门关闭 | The front door is closed | yes |
| 1 | 电柜门打开 | The electrical cabinet door is open |  |
| 2 | 工件移出机床 | The workpiece is removed |  |

**Draft explanation**

- CN: 对刀 SOP 第 3 步为关闭前门。
- EN: Tool-setting SOP step 3 is closing the front door.

### Q3. 关机成功应通过什么状态确认？

- status: `ai_draft_teacher_review_required`
- EN: How is successful shutdown confirmed?
- source: `关机.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 设备运行灯不亮 | Running indicator is off | yes |
| 1 | 主轴开始旋转 | Spindle starts rotating |  |
| 2 | 屏幕亮度升高 | Screen brightness increases |  |

**Draft explanation**

- CN: 关机 SOP 写明运行灯不亮即关机成功。
- EN: Shutdown SOP confirms success when the running indicator is off.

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

AI answers for `machining_center_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
