# 项目交接说明：AR + AI 实验室安全培训 Unity 工程

这份文档是给协作者看的项目入口说明。目标是让对方不用先翻完整个工程，也能知道当前架构、主要文件位置、哪些模块可以接手、哪些地方暂时不要乱改。

## 仓库信息

- GitHub 仓库：`https://github.com/NibiruCommander/MobileAR_LabSafety_Recognition`
- Unity 版本：`2022.3.34f1`
- 工程根目录：仓库根目录就是 Unity 项目目录
- 不要提交 Unity 自动生成目录：`Library/`、`Temp/`、`Obj/`、`Logs/`、`UserSettings/`、`Build/`、`Builds/`

## 当前项目定位

这是一个 AR 实验室安全培训原型，目前包含：

- 普通 App 主页
- AR 培训入口
- Vuforia 图像识别
- 设备安全信息卡片
- 设备详情模块
- Quiz 答题逻辑
- 培训进度保存
- 应急导航框架版本
- AI/RAG/知识库内容准备区
- Vuforia 识别素材和数据库管理区

当前还不是完整生产级 App。现在的工程重点是先跑通 AR 培训、设备识别、培训内容、进度保存和应急导航框架。

当前状态：

- 设备内容和识别目标已经进入工程。
- 真实实验室地图暂未接入 Unity。
- 应急导航目前是框架版本，还没有接入真实地图、出口坐标和设施坐标。
- 室内定位方向已经确定：使用蓝牙模块提供区域/近场位置参考，同时用摄像头画面里的视觉识别结果辅助定位。例如识别到某个设备或设施后，可以推断用户大致处在该设备周围。
- 当前视觉定位不是高精度地图定位，第一阶段更适合作为 AR 识别和导航提示的辅助信号。
- AI/RAG 内容准备区已经存在，真实 API 接入还没有作为当前 Unity 主流程完成。

## 场景结构

### `Assets/Scenes/AppHome.unity`

普通 App 主页场景。

这个场景不使用 Vuforia，也不应该开启摄像头。

主要作用：

- 显示当前实验室
- 显示模拟用户
- 显示总培训进度
- 显示 AI Tutor 提示
- 提供 `Enter AR Training` 入口
- 提供 `Emergency AR Navigation` 入口
- 作为非 AR 页面基础

相关脚本：

- `AppHomeBootstrap.cs`
- `LabHomeDashboardUI.cs`
- `LabSafetySceneFlow.cs`
- `TrainingProgressManager.cs`

注意：

- `AppHome` 场景里已经有普通 `AppHomeCamera`。
- 这个 Camera 只是为了正常渲染主页 UI，不是 AR Camera。
- 主页不应该出现摄像头画面。

### `Assets/Scenes/SampleScene.unity`

AR 场景。

这个场景包含 Vuforia `ARCamera` 和图像识别目标。

主要作用：

- AR 培训模式
- 应急导航 AR 模式
- Vuforia target 识别
- 显示设备 AR 卡片
- 打开设备详情页
- 处理 Quiz 和学习进度

相关脚本：

- `RecognitionManager.cs`
- `VuforiaRecognitionHandler.cs`
- `ARTargetInfoCard.cs`
- `SafetyDetailPanelUI.cs`
- `LabTrainingProgressHUD.cs`
- `EmergencyNavigationDemoUI.cs`

### `Assets/Scenes/RecognitionDemo.unity`

早期或专门用于识别测试的场景。

通常不要把它当成主流程入口。除非当前任务明确是在测试 Vuforia 识别效果，否则主流程应从 `AppHome` 开始。

## 当前运行流程

```text
AppHome
  -> Enter AR Training
      -> SampleScene + ARTraining mode
      -> 扫描设备 target
      -> 显示设备信息卡片
      -> 打开详情页
      -> 学习模块 / Quiz
      -> 返回 Home

AppHome
  -> Emergency AR Navigation
      -> SampleScene + EmergencyNavigation mode
      -> 摄像头画面 + 应急导航框架 UI
      -> 返回 Home
```

Unity Editor 里已经通过：

`Assets/Editor/LabSafetyPlayModeStartScene.cs`

固定 Play Mode 从 `AppHome` 开始。这样即使当前打开的是 AR 场景，点击 Play 时也会先进入主页，避免 Vuforia 摄像头先打开又被切场景关闭。

## 核心脚本职责

### App 流程和模式控制

#### `LabSafetySceneFlow.cs`

负责场景切换和待进入模式。

当前模式：

- `Home`
- `ARTraining`
- `EmergencyNavigation`

主要职责：

- 加载 `AppHome`
- 加载 `SampleScene`
- 记录进入 AR 场景后应该是培训模式还是应急导航模式

#### `RecognitionManager.cs`

AR 场景里的核心控制器。

主要职责：

- 管理当前页面模式
- 控制识别是否暂停
- 控制普通设备识别卡片是否显示
- 进入 AR 培训模式
- 进入应急导航模式
- 返回主页
- 打开设备详情页

#### `AppHomeBootstrap.cs`

主页场景初始化脚本。

主要职责：

- 确保主页 Camera 存在
- 创建 `SafetyContentManager`
- 创建 `TrainingProgressManager`
- 创建主页 UI

### 主页和进度

#### `LabHomeDashboardUI.cs`

主页 UI。

主要职责：

- 显示实验室信息
- 显示用户信息
- 显示培训进度
- 点击进入 AR 培训
- 点击进入应急导航

#### `TrainingProgressManager.cs`

培训进度管理。

主要职责：

- 记录每个设备的学习模块完成情况
- 记录 Quiz 完成情况
- 跨场景保留进度
- 使用 `DontDestroyOnLoad`
- 可写入 `PlayerPrefs`

注意：

- 当前运行中，从 AR 培训返回主页，主页进度应该立即同步。
- 再次进入 AR 培训，进度不应该归零。

#### `LabTrainingProgressHUD.cs`

AR 培训界面右上角进度条和左上角 Home 按钮。

当前 UI 规则：

- Home 按钮在左上角
- 进度显示在右上角
- 不要把 Home 和进度挤在同一个区域

### AR 培训

#### `VuforiaRecognitionHandler.cs`

挂在 Vuforia target 上。

主要职责：

- 监听 target 是否被识别
- 读取 Vuforia target name
- 映射到设备 ID
- 通知 `RecognitionManager`

#### `ARTargetInfoCard.cs`

设备被识别后显示的小信息卡片。

主要职责：

- 显示设备名称
- 显示简短风险或提示
- 点击后进入设备详情页

#### `SafetyDetailPanelUI.cs`

设备详情页。

当前模块：

- Overview
- Risk
- Operation
- Emergency
- Quiz

主要职责：

- 显示设备安全培训内容
- 控制模块完成按钮
- 控制 Quiz 流程
- 更新 `TrainingProgressManager`

当前交互规则：

- 小模块里保留 `Back` 和 `Close`
- `Back to Scan` 返回扫描状态
- 详情页内部不要重复放 Home 跳转
- Quiz 的 `Submit` 和 `Next Question` 应该在右侧同一操作区域

#### `SafetyContentManager.cs`

运行时内容加载。

主要职责：

- 读取设备 catalog
- 根据设备 ID 查找设备内容
- 根据 target name 映射设备

### 应急导航框架

当前应急导航是框架版本，不是最终真实导航。真实地图暂未接入，当前代码先保留 UI、数据接口和 AR overlay 结构，后续可以替换为真实地图、出口点位、设施点位和定位数据。

#### `EmergencyNavigationDemoUI.cs`

应急导航 UI overlay。

当前包含：

- `Emergency`
- `Facilities`
- 设施 Drawer
- 设施信息卡片
- Mini Map 占位

#### `NavigationManager.cs`

应急导航状态管理。

当前主要是 demo/scaffold 逻辑。

后续数据接入点：

- 真实出口坐标
- 用户位置
- 用户朝向
- 路径数据
- AR 箭头生成
- 蓝牙模块定位结果
- 摄像头视觉识别辅助定位结果

#### `MiniMapController.cs`

Mini Map 占位 UI。

当前只显示：

- User
- Exit
- Facility

不应该假装已经有真实路线。

#### 未来导航相关脚本

以下脚本是之后接入真实地图、蓝牙定位和视觉辅助定位时的扩展点：

- `LabMapData.cs`
- `NavigationService.cs`
- `PathfindingService.cs`
- `UserPoseProvider.cs`
- `LocationAnchorHandler.cs`
- `ARDirectionMarkerUI.cs`
- `ARGroundRouteController.cs`
- `ARRouteArrowUI.cs`

## 数据和内容位置

### Unity 运行时设备目录

路径：

`Assets/LabSafety/Data/Resources/LabSafetyEquipmentCatalog.json`

这是 Unity 运行时读取的设备目录。

注意：

- 只放运行时需要的数据
- 设备 ID 一旦用于进度记录，不要随便改
- Vuforia target name 要正确映射到设备 ID
- demo 数据和真实数据要区分清楚

### 内容源资料库

路径：

`LabSafetyContent/`

这里是实验室真实内容的源资料库，不是 Unity 直接运行目录。

包含：

- 内容审阅资料
- 设备知识库
- RAG chunks
- AI prompt
- Vuforia source uploads
- Vuforia 数据库归档
- Smart Lab 需求和清单

建议先看：

- `LabSafetyContent/README.md`
- `LabSafetyContent/ai/README.md`
- `LabSafetyContent/vuforia/README.md`
- `LabSafetyContent/smartlab/README.md`

原则：

- 原始资料留在 `LabSafetyContent/`
- 只有运行时需要的内容才复制进 `Assets/`

### AI / RAG

重要文件：

- `LabSafetyContent/ai/AI_TUTOR_API_CONTRACT.md`
- `LabSafetyContent/ai/AGENT_INTEGRATION_NOTES.md`
- `LabSafetyContent/ai/prompts/equipment_scoped_tutor_system_prompt.md`
- `LabSafetyContent/rag/RAG_POLICY.md`
- `LabSafetyContent/rag/lab_001_main_lab_knowledge.jsonl`

当前原则：

- AI Tutor 应该按设备范围回答
- 用户扫描或选择哪个设备，当前 `equipmentId` 就是检索边界
- 不要默认让 AI 搜整个实验室知识库
- 正式 Quiz 和准入题库应以已经整理过的题库内容为准，AI 适合作为辅助生成和讲解工具

### Vuforia

运行时文件：

- `Assets/StreamingAssets/Vuforia/*.dat`
- `Assets/StreamingAssets/Vuforia/*.xml`

源文件和归档：

- `LabSafetyContent/vuforia/`

注意：

- 不要随便改 Vuforia target name
- target name 会影响识别后映射到哪个设备
- `.dat` 通常走 Git LFS

## 适合协作者接手的任务

可以优先接手：

- 本地 clone 项目并跑通 Unity
- 检查 `AppHome -> ARTraining -> Home` 流程
- 检查进度是否跨场景保留
- 优化应急导航 UI 流程，但先保持 scaffold
- 检查设备 catalog schema 是否清晰
- 检查 Vuforia target name 和设备 ID 映射
- 后续接入 `AIChatService.cs` 背后的真实 API
- 后续设计培训记录导出或后台数据结构

## 协作注意事项

- 不要移动或删除 `.meta` 文件
- 不要提交 `Library/`、`Temp/`、`Obj/`、`Logs/` 等缓存目录
- 不要随便改 Vuforia target name
- 不要随便改已经用于进度记录的设备 ID
- 真实地图暂未接入，导航逻辑应接数据接口，不要把某一条假路线写死成最终方案
- 不要让 AI 默认跨整个实验室资料库回答问题

## 建议协作流程

协作者建议这样开始：

1. Clone GitHub 仓库。
2. 使用 Unity `2022.3.34f1` 打开项目。
3. 等 Unity 导入完成。
4. 打开 `Assets/Scenes/AppHome.unity`。
5. 点击 Play。
6. 先看 Console 是否有报错。
7. 跑通主页、AR 培训、返回主页、进度保存。
8. 每次只改一个明确任务。
9. 改完说明改了哪些文件、测试了什么。

建议分支名：

- `feature/emergency-ui-flow`
- `feature/ai-service-integration`
- `feature/catalog-schema-cleanup`
- `feature/navigation-data-model`
- `fix/ar-training-progress`

## 当前稳定测试路径

基础测试：

1. 点击 Play。
2. 确认进入 Home 页面。
3. 确认 Home 页面没有摄像头画面。
4. 确认没有 `Display 1 / No cameras rendering`。
5. 点击 `Enter AR Training`。
6. 确认 AR 摄像头打开。
7. 扫描 target。
8. 打开设备详情页。
9. 完成一个模块或 Quiz。
10. 返回 Home。
11. 确认 Home 进度更新。
12. 再次进入 AR Training。
13. 确认进度没有归零。
14. 返回 Home。
15. 点击 Emergency AR Navigation。

如果 Unity Editor 里 AR 画面黑屏：

- 检查 macOS 是否给 Unity 摄像头权限
- 关闭微信、浏览器、会议软件等可能占用摄像头的应用
- 退出 Unity 后重新打开项目
- 不要只依赖 Editor 判断 AR 效果，后续必须做 iPhone 真机测试
