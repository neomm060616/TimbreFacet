# 音棱 TimbreFacet v0.1.3 — Gemini 分析说明

## 0.1.3 离线版使用说明

完整安装优先解压 `TimbreFacet-0.1.3-Windows-x64.zip` 到可写目录，运行 `TimbreFacet.exe`。安装器单独安装主程序与上游源码。使用安装器时另将 `TimbreFacet-0.1.3-PythonRuntime-x64.zip` 解压到安装根目录，并从免安装版复制 `assets/pymss_weights`。交付件及校验清单位于 `release/0.1.3/`，准确字节数及 SHA256 见同目录的 `RELEASE-MANIFEST.md` 和 `SHA256-0.1.3.txt`。

- **实时 RVC 调参和模型推理**均可选择 Speaker。读取 voice.meta.json 的 speakerCount、speakerInfo、speakerId。单说话人禁用。离线参数为 `--speaker 0`。优先匹配 features_spkid0.f32、_s0/features.f32 或 *_spkid0.index，默认 ID 可用 features.f32。没有匹配时清除索引。切换索引会重新启动流，保留独立的实验名_sID 目录。
- **音高**支持 PM、YIN、RMVPE、FCPE、Harvest、CREPE。后两项使用 tools/f0_worker.py、pyworld 和 torchcrepe 内置 full.pth。模型加载需要时间，失败回退 PM，可查看 f0-worker.log。训练仍用 PM 或 RMVPE。
- **共享 RVC 模型库 → 模型处理**提供 merge、extract、info、inspect。选择匹配的采样率、版本及 F0，填写另存名称。融合结果写入 models/rvc 并导出 ONNX。仅加载可信来源的权重。v1 使用 256 维内容编码器，v2 使用 768 维，支持 32/40/48 kHz、带或不带 F0 和动态说话人，训练组合由上游配置决定。
- **模型库 → 人声分离**使用 pymss 的五个模型，可选单文件或目录、输出格式和 DirectML 精度。离线权重位于 assets/pymss_weights。模型文件清单见源码 docs/pymss-sha256.txt。
- **模型库 → TTS**使用 Windows System.Speech 本机已安装语音，选择语言和音色，设置语速、音高及音量后合成 WAV。缺少语音时需另行安装对应的 Windows 离线语音包。
- **训练、导入和扩展算法**优先使用 runtime/python/python.exe，运行库约 7.61 GB，包含 torch 2.7.1+cu128。tools/ffmpeg/ffmpeg.exe 用于音频编解码。webui/rvc_webui 保留 MIT 上游 81eed5e 的 283 个文件，其中 assets 有 10 个文件。新增分离权重独立存放。无需启动 Gradio 或 WebUI。


本目录是 `TimbreFacet v0.1.3` 的源码快照。产品自 `VoxMorph 0.9.2` 拆分，定位为 **RVC 实时变声 + Voicemeeter 路由 + 原生单次推理与训练页**。DSP Match、MeanVC2与 Qwen3-TTS保持剥离。

## 目录结构

- `src/`：C# WPF 外壳与原生 C++ 音频核心。
  - `Entry.cs` / `App.cs` / `Pages.cs` / `Modules.cs` / `EngineState.cs` / `Session.cs` / `Studio.cs`：启动、主窗口、配置迁移、RVC 参数与 26→29 迁移。
  - `TrainPage.cs` / `TrainHost.cs`：WPF 原生「训练与索引」页、参数/预检/进度/日志/取消、清单生成、Job Object 训练进程树管理；`InferencePage.cs` / `InferenceHost.cs` 为原生推理与模型库页。
  - `Offline084.cs`：`--rvc-offline` 参数化 CLI（默认 pitch=0、protect=0.50、IPC 0x564D8402 兼容旧 0x564D8401）。
  - `rvc.hpp` / `retrieval.hpp` / `ai_worker.hpp` / `inference084.hpp` / `preview.hpp`：protect（k[26]）、indexRadius（k[27]）、F0 0..3 框架与安全回退、configureV2。
  - `channel.hpp` / `stream084.hpp`：ControlCount 29、stream 协议 0x08410002。
  - `Remote.cs` / `ConsolePage.cs` / `ConsoleState.cs`：Voicemeeter Remote 与内置调音台**的核心 P/Invoke 保持不变（非本版改动重点）**。
- `tools/rvc_train_worker.py`：训练 worker，用随包 Python 调用 `webui/rvc_webui/train/` 上游源码（32k/40k/48k、v1/v2、F0 开/关、单/多说话人、PM/RMVPE、静音样本、续训/从头备份、索引与导出）。
- `tools/import_voice.py`：`.pth → voice.onnx`（支持 `--speaker-id` 与 `voice.meta.json`）、`.index → features.f32`（kmeans/uniform、features.meta.json、结构化退出码）。
- `webui/rvc_webui/`：完整上游 RVC 源码树（MIT commit 81eed5e），随发行包原样保留；排除 `.venv`、`__pycache__`/`*.pyc`、`logs`、`TEMP`、`.git`，`assets` 权重（hubert_base/rmvpe/pretrained_v2）一并保留。
- 旧 WebUI 启动层（`WebUiHost.cs`、`WebUiPage.cs`）已移入 `docs/legacy-webui/` 存档，不参与编译、不进入发布包。
- `tools/check_sync.ps1`：VERSION/文档/双份 workbench 一致性守卫。
- `vendor/`：mobile-rvc、RVC-Realtime、onnxruntime 头文件、VST3 SDK、miniaudio。不含模型权重。
- `docs/`：`PARITY-RVC-VOICEMEETER.md`（对标矩阵）、`TEST-REPORT.md`（T-01~T-24）、`DELIVERY.md`、`BASELINE-092.md`、`README-FOR-GEMINI.md`。
- `tests/`：`host_protocol.ps1`、`test_workbench.py`、`test_import_voice_cli.py`、`test_config_migration.ps1`、`test_offline_cli.ps1`、`test_webui_host_fallback.ps1`、`test_auto_index.ps1`、`test_rvc_math.cpp`。
- `VERSION`：`0.1.3` 单一版本真源；`build.ps1` 生成 `BuildInfo`。

## v0.1.3 状态摘要

本地交付范围和限制见 CHANGELOG-0.1.3.md。原生推理使用 DirectML 或 CPU，独立训练环境保留在开发目录。
