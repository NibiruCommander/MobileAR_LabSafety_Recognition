# 加工中心 / Machining Center

- equipmentId: `machining_center_001`
- status: `draft_teacher_review_required`
- intendedUse: AR detail panel, RAG knowledge chunks, quiz drafting
- source: teacher-provided SOP/manual files listed below

## Source Documents
- `设备SOP/加工中心/开机.pdf`
- `设备SOP/加工中心/关机.pdf`
- `设备SOP/加工中心/原点设置.pdf`
- `设备SOP/加工中心/对刀.pdf`
- `设备SOP/加工中心/加工中心操作手册.pdf`

## Scope
用于数控铣削/加工，当前资料覆盖开机、急停复位、原点设置、对刀、关机和设备安全须知。

## Required PPE
- 护目镜、防护鞋、防割手套按实验室要求确认

## Operation Flow
1. 开机：背面总电源打到 ON，按设备 ON 键，顺时针旋转急停按钮解除急停并按 Reset。
2. 原点设置：进入手轮模式，主轴正转并按需要调整速度，摇动手轮到建模原点，进入 OFT/SET 工件坐标系设置 G54 的 X/Y/Z。
3. 对刀：进入单动，输入对刀程序，关闭前门，程序启动，随后在 OFT/SET 确认刀长信息。
4. 关机：按紧急停止，点击 OFF，在电柜处总电源打到 OFF，确认运行灯不亮。

## Main Risks
- 主轴和刀具高速旋转，存在切削、飞屑和夹伤风险。
- 前门未关闭或程序错误可能导致设备和人员风险。
- 原点、刀长或坐标系错误可能造成撞刀。

## Precautions
- 对刀程序启动前必须关闭前门。
- G54 坐标和刀长信息必须确认。
- 急停解除后必须复位报警。
- 未经培训不得独立运行程序。

## Emergency Response
出现撞刀、异常振动、异响、报警或人员靠近危险区域时，立即急停并通知负责人。

## Operation Manual Scope (pp. 107-132)
来源：`operation manmual.pdf` 第 107-132 页。该范围是“以反重力悬浮摆件为例的数控加工中心操作使用教程”，覆盖三轴数控加工中心介绍、材料和成品、软件培训、NC 程序修改、实操培训、换刀、原点设置和程序加载。该页码范围用于 `machining_center_001`，不要与数控雕刻机或车床混用。

## Operation Manual Software Workflow (pp. 111-127)
软件流程包括：新建精密加工项目；绘制铝合金板材和反重力悬浮器底座轮廓；完成 3D 绘图和图形聚中；进入加工向导；设置钻孔和外圆轮廓切割；生成刀路；导出 NC 程序；导出后检查并修改程序细节。来源：`operation manmual.pdf` 第 111-127 页。

## Operation Manual Practical Workflow (pp. 128-132)
实操流程包括：输入换刀程序；摇动手轮将主轴移动至建模原点；进行程序加载；插入 U 盘并进入编辑；输入拷贝至设备的程序名后粘贴；确认程序进入设备内存。该部分可用于回答学生关于加工中心换刀、原点设置、程序导入的问题。来源：`operation manmual.pdf` 第 128-132 页。

## Operation Manual Quiz Cues (pp. 108, 126-132)
可生成草稿题的知识点包括：三轴数控加工中心用途；NC 程序导出后需要检查和修改细节；换刀程序输入；手轮移动主轴到建模原点；U 盘程序拷贝到设备时需要输入程序名。所有题目仍需老师审核后才能进入正式准入题库。来源：`operation manmual.pdf` 第 108、126-132 页。

## RAG Boundary
- AI answers for `machining_center_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.
