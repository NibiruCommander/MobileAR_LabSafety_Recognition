# 数控车床 / CNC Lathe

- equipmentId: `lathe_001`
- status: `draft_teacher_review_required`
- intendedUse: AR detail panel, RAG knowledge chunks, quiz drafting
- source: teacher-provided SOP/manual files listed below

## Source Documents
- `设备SOP/车床/开机.pdf`
- `设备SOP/车床/关机.pdf`
- `设备SOP/车床/X轴对刀.pdf`
- `设备SOP/车床/Z轴对刀.pdf`
- `设备SOP/车床/拷贝程序（U盘到设备）.pdf`
- `设备SOP/车床/拷贝程序 (设备到U盘).pdf`
- `设备SOP/车床/L-25H-35H-45H数控车床使用说明书（发那科）2022.3.22（110020283）(1).pdf`
- `设备SOP/车床/编程说明书.PDF`

## Scope
数控卧式车床，用于金属切削。资料覆盖开机、关机、X/Z 轴对刀、程序拷贝和 FANUC 系统安全说明。

## Required PPE
- 护目镜、防护鞋、防割手套按车削任务确认

## Operation Flow
1. 开机：背面总电源打到 ON，按通电按钮，顺时针旋转急停按钮，切到手动模式并按准备完毕。
2. X/Z 对刀：切到手轮模式，选择对应轴，通过手轮倍率和手脉移动刀尖到工件表面，并用纸张辅助确认接触。
3. 程序拷贝：编辑模式下选择 USB 或 CNC MEM，复制目标程序；注意目的地必须命名。
4. 关机：按急停，按断电按钮，背面总电源打到 OFF，确认运行灯不亮。

## Main Risks
- 车床用于金属切削，主轴、卡盘和刀具运动风险高。
- 对刀错误、程序错误或工件装夹不当可能造成撞刀或飞出。
- 说明书强调只有经过专业培训的人员才可操作。

## Precautions
- 开始操作前确保所有安全装置就位并有效。
- 拷贝程序目的地必须命名，否则可能出现无名且无法删除的文件。
- 对刀时按轴向和纸张接触步骤谨慎操作。
- 未培训人员不得操作。

## Emergency Response
发生撞刀、工件松动、异常振动、报警或人员进入危险区域时，立即按急停，保持距离并通知负责人。

## Operation Manual Scope (pp. 133-149)
来源：`operation manmual.pdf` 第 133-149 页。该范围是“以花瓶为例的数控车床操作使用教程”，覆盖数控车床介绍、材料和成品、软件培训、刀路仿真、后处理、实操培训、装夹、X/Z 轴对刀、程序拷贝和设备内存切换。该页码范围用于 `lathe_001`，不要与数控雕刻机或加工中心混用。

## Operation Manual Software Workflow (pp. 136-143)
软件流程包括：插入实体密钥并打开软件；选择对应机器为车床；修改耗材属性；生成刀路并仿真检查；后处理导出 txt 文件；打开导出的程序并删除或修改冗余细节；导入 CIMCO 进行仿真模拟检查。来源：`operation manmual.pdf` 第 136-143 页。

## Operation Manual Practical Workflow (pp. 144-149)
实操流程包括：装夹工件；选择 X 轴并通过手轮倍率和手脉移动刀尖至工件 X 轴表面；点击测量完成 X 轴对刀；继续进行 Z 轴对刀并输入 Z0；选择 USB；复制目标程序；返回 CNC MEM。该部分可用于回答学生关于对刀、程序拷贝和设备内存切换的问题。来源：`operation manmual.pdf` 第 144-149 页。

## Operation Manual Quiz Cues (pp. 134, 137-149)
可生成草稿题的知识点包括：车床作为对应机器的选择；刀路仿真检查；程序后处理和冗余细节修改；X/Z 轴对刀；USB 与 CNC MEM 切换；目标程序复制。所有题目仍需老师审核后才能进入正式准入题库。来源：`operation manmual.pdf` 第 134、137-149 页。

## RAG Boundary
- AI answers for `lathe_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.
