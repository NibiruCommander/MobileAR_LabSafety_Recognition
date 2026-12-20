# AR + AI Lab Safety Training

用 iPhone 扫描实验室设备，就能看到操作规程和风险提示。也可以参加安全考试，跟着 AR 路线找急救箱、灭火器和安全出口。

An iOS prototype for lab safety training with image-target recognition, equipment guidance, an AI tutor, and AR wayfinding.

## 演示 · Demo

[![iPhone 识别加工中心后显示设备培训面板](Docs/demo-preview.jpg)](https://github.com/NibiruCommander/MobileAR_LabSafety_Recognition/releases/tag/demo)

[下载 49 秒静音演示 MP4](https://github.com/NibiruCommander/MobileAR_LabSafety_Recognition/releases/download/demo/mobile-ar-lab-safety-demo.mp4)

视频从通识考试开始，接着演示设备识别、向 AI 助教提问、AR 导航和准入进度。

## 功能

- **设备培训** · Vuforia 图像识别、设备 SOP、风险提示、应急处置与设备测验。
- **应急导览** · 结合 BLE 指纹、视觉锚点与地图，显示前往安全设施的路线。
- **AI 助教** · 支持本地 Ollama 与内置资料回退。iPhone 优先使用系统语音识别，也可配置 Faster Whisper 服务。
- **账号与准入** · 游客模式、离线进度、联网同步、证书与二维码核验。管理端支持查询和 CSV 导出。

## 快速开始

需要 Unity Hub、Unity `2022.3.34f1`、Vuforia Engine `11.4.4` 和 Git LFS。构建 iOS 时还需要 macOS、Unity iOS Build Support、Xcode 和 Apple 开发签名。

```bash
git lfs install
git clone https://github.com/NibiruCommander/MobileAR_LabSafety_Recognition.git
cd MobileAR_LabSafety_Recognition
git lfs pull
```

1. 从 [Vuforia 官方下载中心](https://developer.vuforia.com/downloads/sdk) 获取 Unity 版 `11.4.4`。将安装器导入一个临时 Unity 工程，安装结束后把生成的 `com.ptc.vuforia.engine-11.4.4.tgz` 复制到本仓库的 `Packages/`。
2. 将 `Docs/VuforiaConfiguration.asset.example` 复制为 `Assets/Resources/VuforiaConfiguration.asset`，再用 Unity Hub 打开仓库根目录。在 Vuforia Configuration 中填入自己的 App License Key。
3. 在 Build Settings 中确认场景顺序为 `Assets/Scenes/AppHome.unity`、`Assets/Scenes/SampleScene.unity`。在编辑器中打开 `AppHome` 可以试用游客入口。用 iPhone 体验 AR、BLE 定位和系统语音。

## 本地服务

后端支持 Python `3.10–3.12`。先安装依赖，再启动账号服务。

```bash
python3.12 -m venv Backend/.venv
Backend/.venv/bin/python -m pip install -r Backend/requirements-dev.txt
```

账号、同步、证书和管理员平台：

```bash
Backend/start_platform.sh
```

- API：`http://127.0.0.1:8001`
- 管理员：`http://127.0.0.1:8001/admin`
- 创建管理员：

```bash
Backend/.venv/bin/python Backend/manage.py create-admin \
  --email admin@example.edu \
  --name "Lab Administrator"
```

语音服务需要额外安装 `Backend/requirements.txt`，启动端口为 `8000`：

```bash
Backend/.venv/bin/python -m pip install -r Backend/requirements.txt
Backend/start_local.sh
```

BLE 校准接收服务使用端口 `8002`：

```bash
Backend/start_calibration.sh
```

## Unity 配置

| 配置文件 | 用途 | 默认状态 |
| --- | --- | --- |
| `Assets/LabSafety/Data/Resources/Account/AccountBackendConfig.json` | 账号平台地址 | Editor 使用 `127.0.0.1:8001` |
| `Assets/LabSafety/Data/Resources/AITutor/OllamaConfig.json` | 本地 Ollama 地址和模型 | Editor 启用，iPhone 关闭 |
| `Assets/LabSafety/Data/Resources/AITutor/SpeechConfig.json` | 语音识别 | iPhone 优先使用系统本机识别 |
| `Assets/LabSafety/Data/Resources/AITutor/CloudOllamaConfig.json` | 公网 AI 网关 | 关闭 |

iPhone 不能通过 `127.0.0.1` 访问开发电脑。真机使用局域网服务时，将相应 `deviceBaseUrl` 或 `deviceApiUrl` 改为开发电脑的局域网地址；使用公网服务时改为固定 HTTPS 地址。数据库密码和 Ollama API Key 通过后端环境变量配置。

本地 Ollama：

```bash
ollama pull minicpm-v4.6:q4_0
ollama serve
```

## iOS 构建

1. Unity 中选择 iOS 平台并执行 `Build`，输出目录放在仓库外。
2. Xcode 中设置开发团队和唯一 Bundle Identifier。
3. 保留相机、麦克风、语音识别、蓝牙和本地网络权限说明。
4. 真机首次运行时允许相应系统权限。

## 验证

后端测试：

```bash
cd Backend
.venv/bin/python -m pytest -q
```

Unity Editor 菜单验证：

- `Lab Safety > Verify Navigation Core`
- `Lab Safety > Verify Account and Certificate Core`
- `Lab Safety > Validate UI Typography`

## 目录

- `Assets/LabSafety/`：Unity 业务代码、配置和运行时数据
- `Assets/StreamingAssets/Vuforia/`：运行时 Vuforia 数据库
- `LabSafetyContent/`：设备内容源、识别素材和数据库导出
- `Backend/`：FastAPI、数据库迁移、管理员页面和测试
- `Tools/`：定位数据分析与基准脚本
- `Docs/`：定位实验方法和阶段验证记录
- `render.yaml`：Render 部署模板

## Render 部署

用 `render.yaml` 创建 FastAPI 服务和 PostgreSQL 数据库，按 `Backend/deploy.env.example` 配置环境变量。部署后将 Unity 的账号服务地址指向自己的 HTTPS 地址。
