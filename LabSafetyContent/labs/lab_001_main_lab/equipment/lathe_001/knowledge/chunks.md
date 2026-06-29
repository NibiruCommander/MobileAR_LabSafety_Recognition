# 数控车床 / CNC Lathe

- equipmentId: `lathe_001`
- intendedUse: student learning modules, AR detail panel, equipment-scoped RAG

## Source Documents
- `设备SOP/车床/开机.pdf`
- `设备SOP/车床/关机.pdf`
- `设备SOP/车床/X轴对刀.pdf`
- `设备SOP/车床/Z轴对刀.pdf`
- `设备SOP/车床/拷贝程序（U盘到设备）.pdf`
- `设备SOP/车床/拷贝程序 (设备到U盘).pdf`
- `设备SOP/车床/L-25H-35H-45H数控车床使用说明书（发那科）2022.3.22（110020283）(1).pdf`
- `设备SOP/车床/编程说明书.PDF`
- `operation manmual.pdf pp. 133-149 (CNC lathe tutorial)`

## Scope
- 用于旋转工件的车削加工，工件旋转、刀具进给和坐标设置共同决定加工结果。
- 学生需要理解开关机、X/Z 对刀、程序传输和加工监控。
- 车床风险集中在旋转夹持、长料甩动、切屑飞出和坐标错误。

## Main Risks
- 高速旋转工件和卡盘可卷入手套、袖口、头发或工具。
- 长条工件伸出过长会甩动，造成打击伤。
- 切屑锋利且可能高温，徒手清理容易割伤或烫伤。
- X/Z 对刀错误或程序错误会导致撞刀和工件飞出。

## Operation Flow
1. 开机后检查急停、卡盘、刀架、防护门和润滑/冷却状态。
2. 装夹工件前确认尺寸、伸出长度和夹紧方式，必要时请老师确认。
3. 按流程完成 X 轴和 Z 轴对刀，核对程序和坐标。
4. 试运行或单段运行时观察刀具路径、声音和切屑状态。
5. 结束后停止主轴，等待完全停稳，用工具清理切屑并按关机流程关闭。

## Precautions
- 严禁戴普通手套接近旋转部件，长发和袖口必须固定。
- 不得用手触摸旋转工件、卡盘或切屑。
- 卡盘扳手使用后必须立即取下，不得留在卡盘上。
- 程序、夹持、对刀不确定时不得启动自动加工。

## Emergency Response
- 工件松动、异常振动、撞刀、切屑缠绕或报警时立即停止。
- 按急停后不要伸手处理旋转件，必须等待完全停稳。
- 切屑缠绕或刀具异常由老师处理，学生不得自行排故。
- 割伤或烫伤时远离设备并按急救流程处理。

## RAG Boundary
- AI answers for `lathe_001` should primarily use this equipment folder.
- If a student explicitly names another equipment, retrieval may include that named equipment in addition to the active one.
