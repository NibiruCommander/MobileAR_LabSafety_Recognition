# AR + AI 实验室安全培训

Unity iOS 原型，面向实验室设备识别、安全培训、应急导航和准入管理。当前实验室数据为 `lab_001_main_lab`，账号身份和准入规则仍属于测试环境，不代表学校正式认证。

## 功能

- Vuforia 设备与安全设施图像识别
- 设备 SOP、风险、应急处置、问答和培训进度
- BLE 指纹、视觉锚点和地图路径导航
- Ollama `minicpm-v4.6:q4_0` AI Tutor，服务不可用时回退到内置安全资料
- iOS 本机语音识别，可选 Faster Whisper 服务
- 游客、注册、登录、离线缓存、进度同步和账号切换
- 服务器签发准入证书、二维码核验、管理员查询和 CSV 导出

## 环境

- Unity `2022.3.34f1`
- Vuforia Engine `11.4.4`
- Git LFS
- iOS 构建：macOS、Xcode、Apple Developer 签名
- 后端：Python `3.10-3.12`
- 本地 AI：Ollama 与 `minicpm-v4.6:q4_0`

## 获取工程

```bash
git lfs install
git clone git@github.com:NibiruCommander/MobileAR_LabSafety_Recognition.git
cd MobileAR_LabSafety_Recognition
git lfs pull
```

用 Unity Hub 打开仓库根目录。Build Settings 中保留以下场景顺序：

1. `Assets/Scenes/AppHome.unity`
2. `Assets/Scenes/SampleScene.unity`

## 本地服务

安装核心后端和测试依赖：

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

iPhone 不能通过 `127.0.0.1` 访问开发电脑。真机使用局域网服务时，将相应 `deviceBaseUrl` 或 `deviceApiUrl` 改为开发电脑的局域网地址；使用公网服务时改为固定 HTTPS 地址。不得将数据库密码、管理员密码或 Ollama API Key 写入 Unity 配置或提交到 Git。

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

真机交接至少验证：启动、游客模式、账号登录、AR 识别、AI 文字问答、语音输入、应急导航、离线进度恢复、联网同步、二维码核验。

## 目录

- `Assets/LabSafety/`：Unity 业务代码、配置和运行时数据
- `Assets/StreamingAssets/Vuforia/`：运行时 Vuforia 数据库
- `LabSafetyContent/`：设备内容源、识别素材和数据库导出
- `Backend/`：FastAPI、数据库迁移、管理员页面和测试
- `Tools/`：定位数据分析与基准脚本
- `Docs/`：定位实验方法和阶段验证记录
- `render.yaml`：Render 部署模板

## 部署边界

`render.yaml` 可创建 FastAPI 服务和 PostgreSQL 数据库。仓库不包含可持续使用的公网实例、数据库数据、管理员凭据或 Ollama Cloud Key。正式部署需要新建数据库和域名，并配置 `Backend/deploy.env.example` 中的环境变量。

正式试点前必须确认学校统一身份认证、隐私政策、管理员权限、准入规则、证书有效期、数据保留周期和安全内容审核责任。
