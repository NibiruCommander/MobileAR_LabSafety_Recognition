# 剪板机 Review Packet

- equipmentId: `shearing_machine_001`
- displayNameEN: Hydraulic Shearing Machine
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `high`
- quizDraftCount: `3`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `false`
- recognitionImagesAvailable: `false`

## Source Documents

- `设备SOP/剪板机/剪板机SOP.pdf`
- `设备SOP/剪板机/4-1600剪板机使用说明书.pdf`
- `设备SOP/剪板机/E21S使用说明.pdf`

## Extracted SOP Content for Review

### Scope

用于金属板材剪切，包含刀片间隙调整、数控后挡料宽度输入、油泵启动和脚踏剪切。

### Required PPE

- 防割手套，必要时佩戴护目镜

### Operation Flow

1. 佩戴防割手套。
2. 根据剪切板厚调整上下刀片间隙，SOP 提示板厚减 0.5 约等于刀片间隙。
3. 电源钥匙旋转，确认电源指示灯亮起。
4. 打开数控开关并启动油泵。
5. 在数控面板输入剪板宽度值，确认 XP 闪烁后输入宽度，再同步到 X 值。
6. 踩脚踏板执行剪板。
7. 工作完毕后按急停停止油泵，关闭数控面板和电源。

### Main Risks

- 刀口和压料机构可能造成严重夹伤或切割伤。
- 刀片间隙与板厚不匹配会影响剪切质量并增加设备风险。
- 脚踏误触可能导致非预期剪切。

### Precautions

- 调整刀片间隙时必须谨慎，避免手进入危险区域。
- 确认材料厚度在设备允许范围内：SOP 提到不锈钢 2mm、A3 板 4mm、铝合金和铜 6mm。
- 脚踏板区域应避免无关人员靠近。

### Emergency Response

发生误触、夹伤、异常噪声或剪切卡滞时，立即按急停，停止油泵，通知负责人。

### RAG Boundary

- AI answers for `shearing_machine_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.

## Draft Quiz Questions

### Q1. 剪板机 SOP 要求佩戴什么防护用品？

- status: `ai_draft_teacher_review_required`
- EN: What PPE does the shearing machine SOP require?
- source: `剪板机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 防割手套 | Cut-resistant gloves | yes |
| 1 | 普通棉手套 | Ordinary cotton gloves |  |
| 2 | 无需防护 | No PPE |  |

**Draft explanation**

- CN: SOP 第一项是佩戴防割手套。
- EN: The first SOP item is wearing cut-resistant gloves.

### Q2. 输入剪板宽度值后，需要将哪个值同步到 X 值？

- status: `ai_draft_teacher_review_required`
- EN: After entering the cutting width, which value is synchronized to X?
- source: `剪板机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | XP 值 | XP value | yes |
| 1 | 温度值 | Temperature value |  |
| 2 | 油压值 | Oil pressure value |  |

**Draft explanation**

- CN: SOP 写明运行/停止后机器将同步 XP 值到 X 值。
- EN: The SOP states that XP is synchronized to X.

### Q3. 剪板结束后首先应如何停止油泵？

- status: `ai_draft_teacher_review_required`
- EN: How should the oil pump be stopped after cutting?
- source: `剪板机SOP.pdf`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 按下急停按键 | Press the emergency stop button | yes |
| 1 | 继续踩脚踏板 | Keep pressing the foot pedal |  |
| 2 | 只关闭显示器 | Only turn off the display |  |

**Draft explanation**

- CN: 工作完毕步骤写明按下急停按键，油泵停止。
- EN: The completion step says pressing emergency stop stops the oil pump.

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

AI answers for `shearing_machine_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
