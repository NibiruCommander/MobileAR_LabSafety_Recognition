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

## RAG Boundary
- AI answers for `lathe_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.
