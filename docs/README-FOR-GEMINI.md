# 音棱 TimbreFacet v0.1.2 — Gemini 分析说明

本目录是 `TimbreFacet v0.1.2` 的源码快照。产品自 `VoxMorph 0.9.2` 拆分，定位为 **RVC 实时变声 + Voicemeeter 路由 + RVC WebUI 工作台**。DSP Match、MeanVC2、Qwen3-TTS 与 AI 人声提取保持剥离。

## 目录结构

- `src/`：C# WPF 外壳与原生 C++ 音频核心。
  - `Entry.cs` / `App.cs` / `Pages.cs` / `Modules.cs` / `EngineState.cs` / `Session.cs` / `Studio.cs`：启动、主窗口、配置迁移、RVC 参数与 26→29 迁移。
  - `WebUiHost.cs` / `WebUiPage.cs`：按需 Python 子进程、动态端口、Job Object、严格 `/health`、端口释放/显存冷却、日志与环境诊断。
  - `Offline084.cs`：`--rvc-offline` 参数化 CLI（默认 pitch=0、protect=0.50、IPC 0x564D8402 兼容旧 0x564D8401）。
  - `rvc.hpp` / `retrieval.hpp` / `ai_worker.hpp` / `inference084.hpp` / `preview.hpp`：protect（k[26]）、indexRadius（k[27]）、F0 0..3 框架与安全回退、configureV2。
  - `channel.hpp` / `stream084.hpp`：ControlCount 29、stream 协议 0x08410002。
  - `Remote.cs` / `ConsolePage.cs` / `ConsoleState.cs`：Voicemeeter Remote 与内置调音台**的核心 P/Invoke 保持不变（非本版改动重点）**。
- `webui/workbench.py`：内置重建 WebUI 工作台（异步 JOBS、模型/索引/训练、CUDA 探测、Host/Origin 防护、临时文件清理）。
- `tools/workbench.py`：与 `webui/workbench.py` 字节级一致的兜底副本。
- `tools/import_voice.py`：`.pth → voice.onnx`、`.index → features.f32`（kmeans/uniform、features.meta.json、结构化退出码）。
- `tools/check_sync.ps1`：VERSION/文档/双份 workbench 一致性守卫。
- `vendor/`：mobile-rvc、RVC-Realtime、onnxruntime 头文件、VST3 SDK、miniaudio。不含模型权重。
- `docs/`：`PARITY-RVC-VOICEMEETER.md`（对标矩阵）、`TEST-REPORT.md`（T-01~T-24）、`DELIVERY.md`、`BASELINE-092.md`、`README-FOR-GEMINI.md`。
- `tests/`：`host_protocol.ps1`、`test_workbench.py`、`test_import_voice_cli.py`、`test_config_migration.ps1`、`test_offline_cli.ps1`、`test_webui_host_fallback.ps1`、`test_auto_index.ps1`、`test_rvc_math.cpp`。
- `VERSION`：`0.1.2` 单一版本真源；`build.ps1` 生成 `BuildInfo`。

## v0.1.2 状态摘要

- 已实现：VERSION 单一真源、数据目录 0.1.0→0.1.2 只读复制迁移、Mix 26→29、protect/indexRadius、F0 0..3 枚举与安全回退、configureV2、IPC 0x564D8402、自动绑定 features.f32、离线 CLI 全参数化、WebUI 异步 JOBS/取消/409、目录契约、Host/Origin 防护、_temp 清理、kmeans/uniform+meta、Scenes @SHARED、测试脚本。
- 已实测：Python unittest、host protocol 7/7、rvc math、配置迁移、离线 CLI 参数/JSON、WebUI 兜底与假端口跳过、构建打包。
- 环境受限：物理麦克风不可用、Voicemeeter Remote DLL 未安装、官方 RVC Python 环境/assets 缺失、faiss 缺失；对应 T-04/T-05/T-09/T-16/T-17/T-18 及真实训练/索引/部分 T-22 诚实标 Pending/Partial。RMVPE/FCPE ONNX 推理尚未接入真实权重，缺权重回退 PM。
- 不随源码/发行包分发模型权重、venv、OAuth token 或本地凭据。

## 云盘/发布布局

- `TimbreFacet/0.1.2/`：发行资产与文档（含本任务书副本）。
- `TimbreFacet/0.1.2/source/`：本源码树（排除 `.git`、`build`、`release`、`.venv`、权重和临时文件）。
- GitHub：`neomm060616/TimbreFacet`（私有），Tag `v0.1.2`。

分析时优先阅读 `docs/TEST-REPORT.md`、`docs/PARITY-RVC-VOICEMEETER.md`、`CHANGELOG-0.1.2.md`。
