# 数控雕刻机 Review Packet

- equipmentId: `cncengraving_001`
- displayNameEN: CNC Engraving Machine
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `high`
- quizDraftCount: `3`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `false`
- recognitionImagesAvailable: `false`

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

## Extracted SOP Content for Review

### Scope

用于数控雕刻加工，涉及上电、回零、程序加载、换刀、对刀、原点设置、暖机和吸盘清洗等流程。

### Required PPE

- 护目镜、防割手套按实验室要求确认

### Operation Flow

1. 开机：总电源上电，打开控制系统并登录，旋转主机电源钥匙，依次执行回参考点、正压吹气、照明、自动冷却、ALL。
2. 暖机：进入 MDI 和参数化编程，选择暖机程序并设置参数后启动。
3. 程序加载：插入 U 盘，在编辑模式打开程序文件，选择 NC 格式，核对 T 与 H 数值后编译。
4. 换刀：点动模式下按松拉刀按钮装刀，在弹框输入目标刀位，并通过 MDI/F7/E2 执行预设换刀程序。
5. 对刀/原点设置：按 SOP 进入触碰式对刀或手轮模式，记录刀长和 G54 原点。
6. 关机：退出系统，关闭电脑，切断设备总电源，确认运行灯熄灭。
7. 使用后按流程清洗吸盘，否则可能造成设备损失。

### Main Risks

- 主轴、刀具和运动轴可能造成夹伤、割伤或碰撞。
- 程序、刀补或刀长错误可能导致撞刀、损坏工件或设备。
- 吸盘未清洗或吸附不足可能导致工件松动。

### Precautions

- 程序加载后必须核对刀补和刀长 T/H 数值。
- 换刀和对刀流程必须按设备 SOP 执行。
- 所有轴回零和加工指示灯状态需确认。
- 未经培训不得独立操作。

### Emergency Response

出现撞刀、异常声音、轴运动异常、吸附失效或报警时，立即停止程序，远离运动部件并联系负责人。

### RAG Boundary

- AI answers for `cncengraving_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.

## Draft Quiz Questions

### Q1. 程序加载后需要重点确认哪两个数值是否一致？

- status: `ai_draft_teacher_review_required`
- EN: After loading a program, which two values should be checked for consistency?
- source: `程序加载.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | T 和 H | T and H | yes |
| 1 | X 和 Y | X and Y |  |
| 2 | 电压和温度 | Voltage and temperature |  |

**Draft explanation**

- CN: 程序加载 SOP 要求确认刀补和刀长，即 T 与 H 后面的数值。
- EN: The program loading SOP requires checking the tool compensation and tool length values, T and H.

### Q2. 数控雕刻机使用后为什么要清洗吸盘？

- status: `ai_draft_teacher_review_required`
- EN: Why must the vacuum table/suction cups be cleaned after use?
- source: `吸盘清洗.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 保证后续工件能再次吸紧 | To ensure later workpieces can be held securely | yes |
| 1 | 让设备颜色更好看 | To improve the machine color |  |
| 2 | 减少屏幕亮度 | To reduce screen brightness |  |

**Draft explanation**

- CN: 吸盘清洗 SOP 写明不清洗会影响再次吸紧并造成损失。
- EN: The suction cleaning SOP states cleaning is needed so the workpiece can be held securely again.

### Q3. 关机流程中最后应确认什么？

- status: `ai_draft_teacher_review_required`
- EN: What should be confirmed at the end of shutdown?
- source: `关机.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 设备运行灯不亮 | The running indicator is off | yes |
| 1 | U盘还插着 | The USB drive remains inserted |  |
| 2 | 主轴继续旋转 | The spindle continues rotating |  |

**Draft explanation**

- CN: 关机 SOP 要求确认设备运行灯不亮即关机成功。
- EN: The shutdown SOP confirms power-off by checking the running indicator is off.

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
