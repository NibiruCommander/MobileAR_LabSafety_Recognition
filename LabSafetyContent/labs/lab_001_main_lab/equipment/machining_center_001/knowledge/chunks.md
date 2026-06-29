# 加工中心 / Machining Center

- equipmentId: `machining_center_001`
- intendedUse: student learning modules, AR detail panel, equipment-scoped RAG

## Source Documents
- `设备SOP/加工中心/开机.pdf`
- `设备SOP/加工中心/关机.pdf`
- `设备SOP/加工中心/原点设置.pdf`
- `设备SOP/加工中心/对刀.pdf`
- `设备SOP/加工中心/加工中心操作手册.pdf`
- `operation manmual.pdf pp. 107-132 (CNC machining center tutorial)`

## Scope
- 用于多轴铣削、钻孔和轮廓加工，适合需要较高精度和重复定位的工件。
- 学生需要理解开机、回零、装夹、对刀、程序确认和加工结束清理之间的顺序关系。
- 核心学习目标不是直接独立加工，而是能识别危险区域、理解老师示范流程并知道异常时如何停机。

## Main Risks
- 高速旋转刀具可能造成切割伤、飞屑伤眼和刀具断裂飞出。
- 主轴、刀库、工作台和夹具运动区域存在夹伤、碰撞和卷入风险。
- 程序、坐标或对刀错误会导致撞刀、工件报废和设备损伤。
- 切削液、油污和金属屑可能造成滑倒、割伤或皮肤刺激。

## Operation Flow
1. 操作前确认设备周围无杂物，防护门、急停、气压/电源和切削液状态正常。
2. 按开机流程启动系统，完成回零或原点确认，再检查工件装夹、刀具状态和程序文件。
3. 对刀和坐标设置必须按老师示范完成，运行前先进行空运行、单段或低速检查。
4. 加工过程中保持防护门关闭，观察声音、振动、切屑和切削液状态，不用手接触运动部件。
5. 结束后停止主轴，等待运动完全停止，清理切屑、擦拭工作区并按关机流程退出。

## Precautions
- 佩戴护目镜，长发、挂绳和宽松袖口必须收好。
- 不得绕过门锁、防护罩或急停保护，不得在主轴旋转时开门伸手。
- 未经确认不得修改程序、坐标、刀补、进给倍率或主轴转速。
- 取放工件和清理切屑必须在设备停止后进行，并优先使用刷子或工具。

## Emergency Response
- 出现撞刀声、异常振动、刀具断裂、报警、烟味或切削液异常时立即按暂停或急停。
- 按下急停后不要立即复位，保持现场状态并通知老师或设备负责人。
- 如果有人受伤，先确保设备停止和人员远离运动部件，再进行止血、冲洗或呼救。
- 发生电气异味、冒烟或火花时切断电源并使用合适灭火器，禁止用水处理电气火情。

## RAG Boundary
- AI answers for `machining_center_001` should primarily use this equipment folder.
- If a student explicitly names another equipment, retrieval may include that named equipment in addition to the active one.
