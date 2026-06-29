# 数控雕刻机 / CNC Engraving Machine

- equipmentId: `cncengraving_001`
- intendedUse: student learning modules, AR detail panel, equipment-scoped RAG

## Source Documents
- `设备SOP/雕刻机/开机.pdf`
- `设备SOP/雕刻机/关机.pdf`
- `设备SOP/雕刻机/程序加载.pdf`
- `设备SOP/雕刻机/换刀.pdf`
- `设备SOP/雕刻机/对刀.pdf`
- `设备SOP/雕刻机/原点设置.pdf`
- `设备SOP/雕刻机/分中.pdf`
- `设备SOP/雕刻机/暖机.pdf`
- `设备SOP/雕刻机/吸盘清洗.pdf`
- `设备SOP/雕刻机/数控雕刻机使用说明书.pdf`
- `operation manmual.pdf pp. 6-106 (CNC engraving tutorials)`

## Scope
- 用于材料雕刻、开槽和轮廓加工，通常依赖程序、刀具、坐标和吸附/夹持共同保证加工稳定。
- 学生需要掌握开关机、暖机、程序加载、换刀、对刀、分中和原点设置的作用。
- 学习重点是理解每一步为什么要做，避免把程序运行当成单纯点击开始。

## Main Risks
- 刀具高速旋转可能造成割伤、飞屑、刀具断裂和工件弹出。
- 吸盘或夹持不稳会导致工件移动，进而引发撞刀或加工失败。
- 原点、分中或对刀错误会让刀具切入错误位置。
- 粉尘、噪声和碎屑会影响呼吸、听力和视线。

## Operation Flow
1. 开机后检查气源/真空/冷却、工作台、刀具和程序文件。
2. 根据材料和任务完成暖机、吸盘清洗、工件固定、原点设置和分中。
3. 换刀和对刀后确认刀具编号、刀长/刀尖位置和加工坐标。
4. 程序加载后先预览路径，确认加工范围不会越界，再低速试运行。
5. 加工结束后等待主轴停止，移除工件，清理粉尘和碎屑，按关机流程关闭。

## Precautions
- 必须佩戴护目镜，必要时佩戴防尘或听力防护。
- 不得在主轴旋转时换刀、伸手、清洁或移动工件。
- 不得跳过吸附/夹持检查，不得加工未确认适配的材料。
- 程序、原点和刀具参数不确定时必须停止并请老师确认。

## Emergency Response
- 听到异常撞击、尖叫声、刀具断裂或看到工件移动时立即暂停或急停。
- 发生粉尘异常、烟味或材料过热时停止加工并保持距离。
- 急停后保留现场，不要自行重新启动或继续运行原程序。
- 人员受伤时先确认主轴停止，再按实验室急救和报告流程处理。

## RAG Boundary
- AI answers for `cncengraving_001` should primarily use this equipment folder.
- If a student explicitly names another equipment, retrieval may include that named equipment in addition to the active one.
