# 工业集尘器 / 吸尘器 Review Packet

- equipmentId: `dust_collector_001`
- displayNameEN: Industrial Dust Collector
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `medium`
- quizDraftCount: `3`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `false`
- recognitionImagesAvailable: `false`

## Source Documents

- `设备SOP/吸尘器/欧曼克集尘器FC说明书 .doc`
- `设备SOP/吸尘器/欧曼克5400F吸尘器说明书.doc`
- `设备SOP/吸尘器/WeChat_20230209160407.mp4`
- `设备SOP/吸尘器/WeChat_20230209160412.mp4`

## Extracted SOP Content for Review

### Scope

用于收集加工粉尘，FC 系列资料说明其具备自控定时反吹、过滤、连续工作和抽斗式集灰结构。

### Required PPE

- 防尘口罩/护目镜按粉尘类型确认

### Operation Flow

1. 首次使用前阅读说明书。
2. 确认电源、电压和设备状态符合要求。
3. 连接吸尘/集尘管路并确认集灰抽斗安装到位。
4. 运行期间观察吸力、噪声和滤芯状态。
5. 定期清灰或按设备自控反吹机制维护滤芯。
6. 停机后按要求处理集尘抽斗内粉尘。

### Main Risks

- 粉尘吸入可能危害呼吸系统。
- 过滤或管路异常会降低吸尘效果。
- 电气故障、过载或漏电存在安全风险。

### Precautions

- 不可将包装材料当家庭垃圾处理，应回收。
- 按说明书使用设备，不随意改接电源或拆除保护。
- 处理集尘粉尘时避免二次扬尘。

### Emergency Response

出现过载、漏电、异常噪声、吸力骤降或粉尘外泄时，停止设备并通知负责人。

### RAG Boundary

- AI answers for `dust_collector_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.

## Draft Quiz Questions

### Q1. FC 系列集尘器的一个核心功能是什么？

- status: `ai_draft_teacher_review_required`
- EN: What is one core feature of the FC dust collector?
- source: `欧曼克集尘器FC说明书 .doc`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 自控定时反吹清灰 | Timed automatic back-pulse cleaning | yes |
| 1 | 高速切削 | High-speed cutting |  |
| 2 | 激光标刻 | Laser marking |  |

**Draft explanation**

- CN: 说明书介绍 FC 系列采用自控清灰机构定时反吹。
- EN: The manual states the FC series uses timed automatic back-pulse cleaning.

### Q2. 处理集尘粉尘时应注意什么？

- status: `ai_draft_teacher_review_required`
- EN: What should be considered when handling collected dust?
- source: `欧曼克集尘器FC说明书 .doc`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 避免二次扬尘 | Avoid secondary dust generation | yes |
| 1 | 直接吹向人员 | Blow it toward people |  |
| 2 | 随意倒在实验台 | Dump it on the bench |  |

**Draft explanation**

- CN: 集尘器用于收集粉尘，处理粉尘时应避免再次扬尘。
- EN: Dust collectors collect dust; handling should avoid releasing it again.

### Q3. 出现漏电或过载风险时应怎么做？

- status: `ai_draft_teacher_review_required`
- EN: What should be done if leakage or overload risk occurs?
- source: `欧曼克集尘器FC说明书 .doc`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 停止设备并通知负责人 | Stop the equipment and notify the responsible person | yes |
| 1 | 继续运行观察 | Keep running and observe |  |
| 2 | 拆掉保护装置 | Remove the protection |  |

**Draft explanation**

- CN: 说明书提到缺相、过载、漏电等保护，应按安全流程停机处理。
- EN: The manual mentions phase-loss, overload, and leakage protection; stop and handle safely.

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

AI answers for `dust_collector_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
