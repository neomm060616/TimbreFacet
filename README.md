# 音棱 TimbreFacet v0.1.1

从 VoxMorph 0.9.2 拆分出的独立桌面软件，聚焦 **RVC 实时变声 + Voicemeeter 路由 + RVC WebUI 工作台**。DSP Match、MeanVC2、Qwen3-TTS 与 AI 人声提取已从本产品剥离，另行维护。

## 特性

- **RVC 实时主链**：48 kHz WASAPI、内置五路调音台、DirectML 自动探测 NVIDIA GPU；沿用 RVC 实时 ONNX 推理、SOLA 拼接与音频宿主隔离。
- **独立 RVC WebUI 工作台**：按需拉起 Python 子进程，默认绑定 `127.0.0.1` 动态端口；Job Object 在退出或强杀主程序时回收子进程树。工作台提供模型管理、`.pth → voice.onnx` 导出、`.index → features.f32`（kmeans/uniform + meta）、参数化离线试听、异步训练/索引任务、日志与取消。
- **v0.1.1 实时增强**：`Mix.k` 26→29 兼容扩展，新增清辅音保护 `protect`、独立检索半径、F0 PM/YIN/RMVPE/FCPE 枚举与安全回退；旧配置自动只读迁移。
- **共享模型目录**：`models/rvc/<音色名>/` 下放置 `voice.onnx`、`content.onnx`，可选 `features.f32`；实时页与 WebUI 共用同一目录。
- **Voicemeeter 联动**：`VoicemeeterRemote64.dll` 仅在用户本机存在时动态加载；未安装时显示指引，不阻塞 RVC 实时上麦与内置调音台。
- **独立身份**：互斥体 `Local\TimbreFacetDesktop01`、数据目录 `LocalAppData\TimbreFacet\0.1.1`、文档目录 `Documents\TimbreFacet\0.1.1`，可与 VoxMorph 0.9.x 并存；首次启动从 0.1.0 只读复制配置。
- **本地优先**：游客直接启动；可选 `init-account.ps1` 生成离线本地账号（PBKDF2-SHA256）。无设备指纹、IP/地区锁定、验证码、2FA 或账号封禁策略。

## 快速开始

1. 解压免安装包到新目录，运行 `TimbreFacet.exe`。
2. 模型：把兼容的 `voice.onnx` 和 `content.onnx` 放到 `models/rvc/<音色名>/`（不随发行包分发权重）。可在「RVC WebUI 工作台」导入 `.pth` 自动导出，或直接复制已有模型目录。
3. 在「设备与路由」选择麦克风、监听耳机和输出（直连 CABLE Input，或 Voicemeeter）。实时页点「开始变声」。
4. 需要训练、建索引或离线试听时，进入「RVC WebUI」点「启动工作台」。工作台脚本运行需要本机 Python 3.10+（可用 `RVC_WEBUI_PYTHON`、`webui\.venv\Scripts\python.exe`、`webui\runtime\python.exe`、`runtime\python.exe` 或 `PATH` 中的 `python.exe`，跳过 WindowsApps 占位）。

## 构建

要求 Windows x64、PowerShell 7（或 Windows PowerShell 5.1）、.NET Framework 4.8 编译器、MinGW-w64 gcc/g++。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage All -RuntimeRoot 'E:\实时变声器\软件\VoxMorph-0.9.2\免安装版'
```

`-Stage App` 只编译管理与界面；`-Stage Native` 编译 `TimbreFacetCore.dll`；`-Stage Package` 生成安装程序。`RuntimeRoot` 需要提供 `onnxruntime.dll` 与 `DirectML.dll`；发行包不包含模型权重、Python venv 与 Voicemeeter 官方组件。

## WebUI 工作台

`webui/workbench.py` 是内置重建工作台；缺少 `webui/` 时回退到 `tools/workbench.py`（两份字节级一致，由 `tools/check_sync.ps1` 守卫）。它只绑定 127.0.0.1，不联网，不复制模型。训练与建索引使用可选的官方 RVC 后端（优先 `webui/rvc_webui/`，兼容回退 `webui/`；需要独立 Python 环境与官方 assets）；没有该环境时页面会明确提示并保持模型管理与离线试听可用。

## 与 VoxMorph 的关系

本源码自 VoxMorph 0.9.2 的 RVC 实时、内置调音台、Voicemeeter Remote 与 RVC-Realtime 组件拆分；DSP Match、MeanVC2、Qwen3-TTS 与 AI 人声提取不在本仓库。第三方来源与许可见 `LICENSE.txt`、`docs/PARITY-RVC-VOICEMEETER.md` 及 `vendor/` 内各许可文件。

## 模型许可与数据

不随包分发 `.pth`、`.index`、`.onnx`、`.f32` 或录音。用户自行准备模型时请确认相应声音的授权与模型许可。共享目录规范见 `MODEL_GUIDE.md`。

## 升级与测试

- v0.1.0 的 `preferences.json` 首次启动自动只读复制到 0.1.1 数据目录；`k[0..25]` 原值不变并补 `[50, 0, 0]`，0.1.0 原件与录音保留。
- 回归：`powershell -File tools\check_sync.ps1`、`python -m unittest tests.test_workbench`、`tests\host_protocol.ps1`、`tests\test_rvc_math.cpp`、`tests\test_config_migration.ps1`、`tests\test_offline_cli.ps1`、`tests\test_webui_host_fallback.ps1`。
- T-01 ~ T-24 结果见 `docs/TEST-REPORT.md`；硬件/环境缺失项诚实标 Pending/Partial。
