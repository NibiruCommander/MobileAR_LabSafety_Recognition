# 剪板机 / Hydraulic Shearing Machine

- equipmentId: `shearing_machine_001`
- status: `draft_teacher_review_required`
- intendedUse: AR detail panel, RAG knowledge chunks, quiz drafting
- source: teacher-provided SOP/manual files listed below

## Source Documents
- `设备SOP/剪板机/剪板机SOP.pdf`
- `设备SOP/剪板机/4-1600剪板机使用说明书.pdf`
- `设备SOP/剪板机/E21S使用说明.pdf`

## Scope
用于金属板材剪切，包含刀片间隙调整、数控后挡料宽度输入、油泵启动和脚踏剪切。

## Required PPE
- 防割手套，必要时佩戴护目镜

## Operation Flow
1. 佩戴防割手套。
2. 根据剪切板厚调整上下刀片间隙，SOP 提示板厚减 0.5 约等于刀片间隙。
3. 电源钥匙旋转，确认电源指示灯亮起。
4. 打开数控开关并启动油泵。
5. 在数控面板输入剪板宽度值，确认 XP 闪烁后输入宽度，再同步到 X 值。
6. 踩脚踏板执行剪板。
7. 工作完毕后按急停停止油泵，关闭数控面板和电源。

## Main Risks
- 刀口和压料机构可能造成严重夹伤或切割伤。
- 刀片间隙与板厚不匹配会影响剪切质量并增加设备风险。
- 脚踏误触可能导致非预期剪切。

## Precautions
- 调整刀片间隙时必须谨慎，避免手进入危险区域。
- 确认材料厚度在设备允许范围内：SOP 提到不锈钢 2mm、A3 板 4mm、铝合金和铜 6mm。
- 脚踏板区域应避免无关人员靠近。

## Emergency Response
发生误触、夹伤、异常噪声或剪切卡滞时，立即按急停，停止油泵，通知负责人。

## RAG Boundary
- AI answers for `shearing_machine_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.
