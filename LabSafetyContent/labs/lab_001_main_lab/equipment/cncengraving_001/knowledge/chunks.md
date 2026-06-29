# 数控雕刻机 / CNC Engraving Machine

- equipmentId: `cncengraving_001`
- status: `draft_teacher_review_required`
- intendedUse: AR detail panel, RAG knowledge chunks, quiz drafting
- source: teacher-provided SOP/manual files listed below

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

## Scope
用于数控雕刻加工，涉及上电、回零、程序加载、换刀、对刀、原点设置、暖机和吸盘清洗等流程。

## Required PPE
- 护目镜、防割手套按实验室要求确认

## Operation Flow
1. 开机：总电源上电，打开控制系统并登录，旋转主机电源钥匙，依次执行回参考点、正压吹气、照明、自动冷却、ALL。
2. 暖机：进入 MDI 和参数化编程，选择暖机程序并设置参数后启动。
3. 程序加载：插入 U 盘，在编辑模式打开程序文件，选择 NC 格式，核对 T 与 H 数值后编译。
4. 换刀：点动模式下按松拉刀按钮装刀，在弹框输入目标刀位，并通过 MDI/F7/E2 执行预设换刀程序。
5. 对刀/原点设置：按 SOP 进入触碰式对刀或手轮模式，记录刀长和 G54 原点。
6. 关机：退出系统，关闭电脑，切断设备总电源，确认运行灯熄灭。
7. 使用后按流程清洗吸盘，否则可能造成设备损失。

## Main Risks
- 主轴、刀具和运动轴可能造成夹伤、割伤或碰撞。
- 程序、刀补或刀长错误可能导致撞刀、损坏工件或设备。
- 吸盘未清洗或吸附不足可能导致工件松动。

## Precautions
- 程序加载后必须核对刀补和刀长 T/H 数值。
- 换刀和对刀流程必须按设备 SOP 执行。
- 所有轴回零和加工指示灯状态需确认。
- 未经培训不得独立操作。

## Emergency Response
出现撞刀、异常声音、轴运动异常、吸附失效或报警时，立即停止程序，远离运动部件并联系负责人。

## Operation Manual Scope (pp. 6-106)
来源：`operation manmual.pdf` 第 6-106 页。该范围覆盖数控雕刻机的三个教学项目：杯垫、平面四杆机构、书签。内容包括设备简介、材料准备、软件建模、加工向导、实操培训、装夹、原点设置、对刀、程序加载、加工后处理等。回答学生问题时，应优先引用当前设备页码，不要把加工中心或车床页码混入数控雕刻机答案。

## Operation Manual Software Workflow (pp. 9-30, 39-65, 76-100)
软件流程主要包括：插入实体密钥并打开软件，新建精密加工项目，完成 2D 绘图、3D 绘图、图形聚中、加工向导、刀具选择、加工参数设置、刀路生成和程序导出。杯垫、四杆机构和书签示例的具体建模对象不同，但共同强调加工前需要检查几何尺寸、图形间距、刀具编号和刀路设置。来源：`operation manmual.pdf` 第 9-30、39-65、76-100 页。

## Operation Manual Practical Workflow (pp. 31-36, 66-72, 101-106)
实操流程反复强调以下关键步骤：装夹工件；通过 F7/E3 输入转速；切换手轮模式；设置或确认 G54 的 XYZ 原点；进行对刀并复制刀具外形 L 长数值；插入 U 盘并在编辑模式加载程序；确认程序中的 T 和 H 后面的数值一致；加工后对工件进行必要的打磨和后处理。来源：`operation manmual.pdf` 第 31-36、66-72、101-106 页。

## Operation Manual Quiz Cues (pp. 7, 31-36, 66-72, 101-106)
可生成草稿题的知识点包括：数控雕刻机用途和参数；装夹前检查；G54 原点设置；对刀时外形 L 长复制；程序加载后确认 T/H 数值一致；加工后处理和毛刺去除。所有题目仍需老师审核后才能进入正式准入题库。来源：`operation manmual.pdf` 第 7、31-36、66-72、101-106 页。

## RAG Boundary
- AI answers for `cncengraving_001` should only use this equipment folder and reviewed source documents unless the user explicitly switches equipment.
- If a question asks about another machine, the tutor should say that the current tag only covers this machine and ask the student to scan/select the correct equipment.
- This file is a draft extraction. Teacher review is required before formal student assessment.
