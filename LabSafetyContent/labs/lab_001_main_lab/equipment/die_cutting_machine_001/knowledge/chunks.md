# 模切机 / Die Cutting Machine

- equipmentId: `die_cutting_machine_001`
- intendedUse: student learning modules, AR detail panel, equipment-scoped RAG

## Source Documents
- `设备SOP/模切机/模切机SOP.pdf`
- `设备SOP/模切机/Open.xlsx`
- `设备SOP/模切机/Close.xlsx`

## Scope
- 用于材料压切、成形或打样，依靠模具、压力和定位完成加工。
- 学生需要理解开机、定位、模具/材料检查和关机流程。
- 核心目标是远离压合区域并避免误启动。

## Main Risks
- 压合区域存在夹伤、压伤风险。
- 刀模或材料边缘锋利，取放时可能割伤。
- 压力、模具或材料不匹配会导致模具损坏或材料飞出。
- 误触启动按钮可能造成手部进入危险区域时动作。

## Operation Flow
1. 开机前检查急停、防护、工作台、刀模和材料位置。
2. 确认模具安装牢固，材料平整放置并完成定位。
3. 启动前双手离开压合区，观察设备动作是否平稳。
4. 加工后等待机构复位，再取出材料和废料。
5. 结束后按关机流程关闭并清理刀模、边角料和工作台。

## Precautions
- 不得把手伸入压合区或在设备动作时调整材料。
- 不得使用破损刀模或不适配材料。
- 不得绕过双手/防护/急停等安全装置。
- 清理废料前必须确认设备停止并复位。

## Emergency Response
- 材料卡住、模具错位、异常声响或人员夹伤时立即急停。
- 卡料不得强拉，应由负责人确认释放方式。
- 割伤或压伤时停止设备并进行急救报告。
- 电气异常或焦味时切断电源并停止使用。

## RAG Boundary
- AI answers for `die_cutting_machine_001` should primarily use this equipment folder.
- If a student explicitly names another equipment, retrieval may include that named equipment in addition to the active one.
