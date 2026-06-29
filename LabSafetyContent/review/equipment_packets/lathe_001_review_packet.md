# 数控车床 Review Packet

- equipmentId: `lathe_001`
- displayNameEN: CNC Lathe
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `high`
- quizDraftCount: `5`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `false`
- recognitionImagesAvailable: `false`

## Source Documents

- `设备SOP/车床/开机.pdf`
- `设备SOP/车床/关机.pdf`
- `设备SOP/车床/X轴对刀.pdf`
- `设备SOP/车床/Z轴对刀.pdf`
- `设备SOP/车床/拷贝程序（U盘到设备）.pdf`
- `设备SOP/车床/拷贝程序 (设备到U盘).pdf`
- `设备SOP/车床/L-25H-35H-45H数控车床使用说明书（发那科）2022.3.22（110020283）(1).pdf`
- `设备SOP/车床/编程说明书.PDF`
- `operation manmual.pdf pp. 133-149 (CNC lathe tutorial)`

## Extracted SOP Content for Review

### Scope

- 用于旋转工件的车削加工，工件旋转、刀具进给和坐标设置共同决定加工结果。
- 学生需要理解开关机、X/Z 对刀、程序传输和加工监控。
- 车床风险集中在旋转夹持、长料甩动、切屑飞出和坐标错误。

### Main Risks

- 高速旋转工件和卡盘可卷入手套、袖口、头发或工具。
- 长条工件伸出过长会甩动，造成打击伤。
- 切屑锋利且可能高温，徒手清理容易割伤或烫伤。
- X/Z 对刀错误或程序错误会导致撞刀和工件飞出。

### Operation Flow

1. 开机后检查急停、卡盘、刀架、防护门和润滑/冷却状态。
2. 装夹工件前确认尺寸、伸出长度和夹紧方式，必要时请老师确认。
3. 按流程完成 X 轴和 Z 轴对刀，核对程序和坐标。
4. 试运行或单段运行时观察刀具路径、声音和切屑状态。
5. 结束后停止主轴，等待完全停稳，用工具清理切屑并按关机流程关闭。

### Precautions

- 严禁戴普通手套接近旋转部件，长发和袖口必须固定。
- 不得用手触摸旋转工件、卡盘或切屑。
- 卡盘扳手使用后必须立即取下，不得留在卡盘上。
- 程序、夹持、对刀不确定时不得启动自动加工。

### Emergency Response

- 工件松动、异常振动、撞刀、切屑缠绕或报警时立即停止。
- 按急停后不要伸手处理旋转件，必须等待完全停稳。
- 切屑缠绕或刀具异常由老师处理，学生不得自行排故。
- 割伤或烫伤时远离设备并按急救流程处理。

### RAG Boundary

- AI answers for `lathe_001` should primarily use this equipment folder.
- If a student explicitly names another equipment, retrieval may include that named equipment in addition to the active one.

## Draft Quiz Questions

### Q1. 使用该设备前，第一步最应该确认什么？

- status: `ai_draft_teacher_review_required`
- EN: What should be confirmed first before using this equipment?
- source: `structured_learning_modules`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 开机后检查急停、卡盘、刀架、防护门和润滑/冷却状态。 | 开机后检查急停、卡盘、刀架、防护门和润滑/冷却状态。 | yes |
| 1 | 只看设备外观即可 | 只看设备外观即可 |  |
| 2 | 可以直接启动，无需检查 | 可以直接启动，无需检查 |  |

**Draft explanation**

- CN: 操作前确认防护、工件/材料、工具和环境状态。
- EN: 操作前确认防护、工件/材料、工具和环境状态。

### Q2. 哪个行为属于禁止行为？

- status: `ai_draft_teacher_review_required`
- EN: Which action is forbidden?
- source: `structured_learning_modules`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 严禁戴普通手套接近旋转部件，长发和袖口必须固定。 | 严禁戴普通手套接近旋转部件，长发和袖口必须固定。 | yes |
| 1 | 开机后检查急停、卡盘、刀架、防护门和润滑/冷却状态。 | 开机后检查急停、卡盘、刀架、防护门和润滑/冷却状态。 |  |
| 2 | 先确认风险再操作 | 先确认风险再操作 |  |

**Draft explanation**

- CN: 禁止行为通常会绕过防护或让身体进入危险区。
- EN: 禁止行为通常会绕过防护或让身体进入危险区。

### Q3. 出现异常声音、振动或报警时应如何处理？

- status: `ai_draft_teacher_review_required`
- EN: What should you do if abnormal noise, vibration, or alarm occurs?
- source: `structured_learning_modules`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 工件松动、异常振动、撞刀、切屑缠绕或报警时立即停止。 | 工件松动、异常振动、撞刀、切屑缠绕或报警时立即停止。 | yes |
| 1 | 继续观察一会儿 | 继续观察一会儿 |  |
| 2 | 提高速度让设备稳定 | 提高速度让设备稳定 |  |

**Draft explanation**

- CN: 异常是停止信号，应先停止并报告。
- EN: 异常是停止信号，应先停止并报告。

### Q4. 为什么必须保持工件稳定或夹紧？

- status: `ai_draft_teacher_review_required`
- EN: Why must the workpiece be stable or clamped?
- source: `structured_learning_modules`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 避免工件移动、弹出或导致工具/刀具损坏 | 避免工件移动、弹出或导致工具/刀具损坏 | yes |
| 1 | 为了让设备更响 | 为了让设备更响 |  |
| 2 | 为了缩短清理时间 | 为了缩短清理时间 |  |

**Draft explanation**

- CN: 工件稳定是防止夹伤、飞出和加工事故的基础。
- EN: 工件稳定是防止夹伤、飞出和加工事故的基础。

### Q5. 本设备最需要重点防范的风险是什么？

- status: `ai_draft_teacher_review_required`
- EN: What is the key risk to control for this equipment?
- source: `structured_learning_modules`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 高速旋转工件和卡盘可卷入手套、袖口、头发或工具。 | 高速旋转工件和卡盘可卷入手套、袖口、头发或工具。 | yes |
| 1 | 设备颜色是否统一 | 设备颜色是否统一 |  |
| 2 | 按钮标签是否好看 | 按钮标签是否好看 |  |

**Draft explanation**

- CN: 题目对应本设备最核心的危险源。
- EN: 题目对应本设备最核心的危险源。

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

AI answers for `lathe_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
