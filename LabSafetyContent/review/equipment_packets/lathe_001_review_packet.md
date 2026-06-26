# 数控车床 Review Packet

- equipmentId: `lathe_001`
- displayNameEN: CNC Lathe
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `high`
- quizDraftCount: `3`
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

## Extracted SOP Content for Review

### Scope

数控卧式车床，用于金属切削。资料覆盖开机、关机、X/Z 轴对刀、程序拷贝和 FANUC 系统安全说明。

### Required PPE

- 护目镜、防护鞋、防割手套按车削任务确认

### Operation Flow

1. 开机：背面总电源打到 ON，按通电按钮，顺时针旋转急停按钮，切到手动模式并按准备完毕。
2. X/Z 对刀：切到手轮模式，选择对应轴，通过手轮倍率和手脉移动刀尖到工件表面，并用纸张辅助确认接触。
3. 程序拷贝：编辑模式下选择 USB 或 CNC MEM，复制目标程序；注意目的地必须命名。
4. 关机：按急停，按断电按钮，背面总电源打到 OFF，确认运行灯不亮。

### Main Risks

- 车床用于金属切削，主轴、卡盘和刀具运动风险高。
- 对刀错误、程序错误或工件装夹不当可能造成撞刀或飞出。
- 说明书强调只有经过专业培训的人员才可操作。

### Precautions

- 开始操作前确保所有安全装置就位并有效。
- 拷贝程序目的地必须命名，否则可能出现无名且无法删除的文件。
- 对刀时按轴向和纸张接触步骤谨慎操作。
- 未培训人员不得操作。

### Emergency Response

发生撞刀、工件松动、异常振动、报警或人员进入危险区域时，立即按急停，保持距离并通知负责人。

### RAG Boundary

- AI answers for `lathe_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.

## Draft Quiz Questions

### Q1. 数控车床开机后应将模式切到哪里？

- status: `ai_draft_teacher_review_required`
- EN: After startup, which mode should the CNC lathe be switched to?
- source: `开机.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 手动 | Manual | yes |
| 1 | 自动连续加工 | Automatic continuous machining |  |
| 2 | 关机模式 | Shutdown mode |  |

**Draft explanation**

- CN: 开机 SOP 第 4 步是将模式打到“手动”。
- EN: Startup SOP step 4 is switching the mode to Manual.

### Q2. 拷贝程序时目的地为什么必须命名？

- status: `ai_draft_teacher_review_required`
- EN: Why must the destination be named when copying a program?
- source: `拷贝程序.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 否则可能出现没有名字且无法删除的文件 | Otherwise an unnamed undeletable file may appear | yes |
| 1 | 为了改变机床颜色 | To change machine color |  |
| 2 | 为了让主轴更快 | To make the spindle faster |  |

**Draft explanation**

- CN: 程序拷贝 SOP 明确提示目的地必须命名。
- EN: The program-copying SOP explicitly notes the destination must be named.

### Q3. 关机成功通过什么确认？

- status: `ai_draft_teacher_review_required`
- EN: How is successful shutdown confirmed?
- source: `关机.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 运行灯不亮 | Running light is off | yes |
| 1 | 主轴开始转动 | Spindle starts rotating |  |
| 2 | 屏幕出现程序列表 | Program list appears |  |

**Draft explanation**

- CN: 关机 SOP 要求确认设备运行灯不亮。
- EN: Shutdown SOP requires confirming the running light is off.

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
