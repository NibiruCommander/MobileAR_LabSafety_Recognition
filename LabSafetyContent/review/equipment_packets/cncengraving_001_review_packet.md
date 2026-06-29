# 数控雕刻机 Review Packet

- equipmentId: `cncengraving_001`
- displayNameEN: CNC Engraving Machine
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `high`
- quizDraftCount: `5`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `true`
- recognitionImagesAvailable: `true`

## Source Documents

- `设备SOP/雕刻机/开机.pdf`
- `设备SOP/雕刻机/关机.pdf`
- `设备SOP/雕刻机/程序加载.pdf`
- `设备SOP/雕刻机/换刀.pdf`
- `设备SOP/雕刻机/对刀.pdf`
- `设备SOP/雕刻机/原点设置.pdf`
- `设备SOP/雕刻机/分中.pdf`
- `设备SOP/雕刻机/暖机.pdf`
- `设备SOP/雕刻机/吸盘清洗.pdf`
- `设备SOP/雕刻机/数控雕刻机使用说明书.pdf`
- `operation manmual.pdf pp. 6-106 (CNC engraving tutorials)`

## Extracted SOP Content for Review

### Scope

- 用于材料雕刻、开槽和轮廓加工，通常依赖程序、刀具、坐标和吸附/夹持共同保证加工稳定。
- 学生需要掌握开关机、暖机、程序加载、换刀、对刀、分中和原点设置的作用。
- 学习重点是理解每一步为什么要做，避免把程序运行当成单纯点击开始。

### Main Risks

- 刀具高速旋转可能造成割伤、飞屑、刀具断裂和工件弹出。
- 吸盘或夹持不稳会导致工件移动，进而引发撞刀或加工失败。
- 原点、分中或对刀错误会让刀具切入错误位置。
- 粉尘、噪声和碎屑会影响呼吸、听力和视线。

### Operation Flow

1. 开机后检查气源/真空/冷却、工作台、刀具和程序文件。
2. 根据材料和任务完成暖机、吸盘清洗、工件固定、原点设置和分中。
3. 换刀和对刀后确认刀具编号、刀长/刀尖位置和加工坐标。
4. 程序加载后先预览路径，确认加工范围不会越界，再低速试运行。
5. 加工结束后等待主轴停止，移除工件，清理粉尘和碎屑，按关机流程关闭。

### Precautions

- 必须佩戴护目镜，必要时佩戴防尘或听力防护。
- 不得在主轴旋转时换刀、伸手、清洁或移动工件。
- 不得跳过吸附/夹持检查，不得加工未确认适配的材料。
- 程序、原点和刀具参数不确定时必须停止并请老师确认。

### Emergency Response

- 听到异常撞击、尖叫声、刀具断裂或看到工件移动时立即暂停或急停。
- 发生粉尘异常、烟味或材料过热时停止加工并保持距离。
- 急停后保留现场，不要自行重新启动或继续运行原程序。
- 人员受伤时先确认主轴停止，再按实验室急救和报告流程处理。

### RAG Boundary

- AI answers for `cncengraving_001` should primarily use this equipment folder.
- If a student explicitly names another equipment, retrieval may include that named equipment in addition to the active one.

## Draft Quiz Questions

### Q1. 使用该设备前，第一步最应该确认什么？

- status: `ai_draft_teacher_review_required`
- EN: What should be confirmed first before using this equipment?
- source: `structured_learning_modules`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 开机后检查气源/真空/冷却、工作台、刀具和程序文件。 | 开机后检查气源/真空/冷却、工作台、刀具和程序文件。 | yes |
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
| 0 | 必须佩戴护目镜，必要时佩戴防尘或听力防护。 | 必须佩戴护目镜，必要时佩戴防尘或听力防护。 | yes |
| 1 | 开机后检查气源/真空/冷却、工作台、刀具和程序文件。 | 开机后检查气源/真空/冷却、工作台、刀具和程序文件。 |  |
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
| 0 | 听到异常撞击、尖叫声、刀具断裂或看到工件移动时立即暂停或急停。 | 听到异常撞击、尖叫声、刀具断裂或看到工件移动时立即暂停或急停。 | yes |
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
| 0 | 刀具高速旋转可能造成割伤、飞屑、刀具断裂和工件弹出。 | 刀具高速旋转可能造成割伤、飞屑、刀具断裂和工件弹出。 | yes |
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

AI answers for `cncengraving_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
