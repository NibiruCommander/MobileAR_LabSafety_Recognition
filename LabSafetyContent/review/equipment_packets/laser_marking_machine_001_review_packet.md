# 激光刻印机 Review Packet

- equipmentId: `laser_marking_machine_001`
- displayNameEN: Laser Marking Machine
- labId: `lab_001_main_lab`
- contentStatus: `draft_teacher_review_required`
- riskLevel: `high`
- quizDraftCount: `3`
- reviewedQuizAvailable: `false`
- vuforiaTargetsAvailable: `false`
- recognitionImagesAvailable: `false`

## Source Documents

- `设备SOP/激光刻印机/要点.docx`
- `设备SOP/激光刻印机/Open.xlsx`
- `设备SOP/激光刻印机/Close.xlsx`

## Extracted SOP Content for Review

### Scope

用于激光刻印，资料包含红光连续模式、水冷维护、关机顺序、材料烧焦程度、频率/脉宽/速度和旋转轴参数要点。

### Required PPE

- 激光防护眼镜等按设备等级确认

### Operation Flow

1. 可使用红光连续模式辅助定位。
2. 每三个月更换一次纯净水，每六个月用气枪吹一次水冷机过滤网。
3. 关机最好先从电脑界面关机，再关闭总电源。
4. 材料烧焦程度由浅到深可表现为白、灰、黑、金。
5. 频率 1-30，数值越大越容易烧焦；脉冲宽度和速度影响方向相反。
6. 铝和钢为高反材料，尽量少打，避免伤害镜头。
7. 旋转轴打标需按工件直径和 X/Y 方向设置。

### Main Risks

- 激光可能伤眼或损伤镜头。
- 高反材料如铝和钢可能反射激光，增加镜头风险。
- 水冷维护不足可能影响设备稳定。

### Precautions

- 不要修改电流 1。
- 铝和钢尽量少打。
- 按周期维护水冷机。
- 旋转轴参数需确保红框在圆柱体正中间。

### Emergency Response

出现异常反光、焦糊、镜头异常、水冷报警或软件异常时，停止标刻并联系负责人。

### RAG Boundary

- AI answers for `laser_marking_machine_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.

## Draft Quiz Questions

### Q1. 水冷机纯净水建议多久更换一次？

- status: `ai_draft_teacher_review_required`
- EN: How often should purified water be replaced?
- source: `要点.docx`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 每三个月 | Every three months | yes |
| 1 | 每天 | Every day |  |
| 2 | 每三年 | Every three years |  |

**Draft explanation**

- CN: 资料写明每三个月换一次纯净水。
- EN: The notes state purified water should be replaced every three months.

### Q2. 为什么铝和钢应尽量少打？

- status: `ai_draft_teacher_review_required`
- EN: Why should aluminum and steel be marked less often?
- source: `要点.docx`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 它们是高反材料，可能伤害镜头 | They are highly reflective and may damage the lens | yes |
| 1 | 它们太软 | They are too soft |  |
| 2 | 它们不会导电 | They are not conductive |  |

**Draft explanation**

- CN: 资料写明铝和钢是高反材料，会伤害镜头。
- EN: The notes state aluminum and steel are highly reflective and can damage the lens.

### Q3. 关机顺序建议是什么？

- status: `ai_draft_teacher_review_required`
- EN: What shutdown order is recommended?
- source: `要点.docx`
- suggestedAnswerIndex: `0`

| Option | 中文 | English | Suggested Correct |
|---:|---|---|---|
| 0 | 先从电脑界面关机，再关总电源 | Shut down from the computer UI first, then main power | yes |
| 1 | 直接拔电源 | Pull the power cable directly |  |
| 2 | 只关显示器 | Only turn off the display |  |

**Draft explanation**

- CN: 资料写明关机最好先从电脑界面关机，再关总电源。
- EN: The notes recommend shutting down via the computer UI before main power.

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

AI answers for `laser_marking_machine_001` must be grounded only in this equipment's approved content. If the student asks about another machine, the tutor should ask them to scan or select that machine first.
