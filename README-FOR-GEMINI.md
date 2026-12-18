# 音棱 TimbreFacet v0.1.0 — Gemini 分析说明

本目录是 `TimbreFacet v0.1.0` 的源码快照。产品自 `VoxMorph 0.9.2` 拆分，定位为 **RVC 实时变声 + Voicemeeter 路由 + RVC WebUI 工作台**。原 VoxMorph 的 DSP Match、MeanVC2、Qwen3-TTS 与 AI 人声提取已剥离。

## 目录结构

- `src/`：C# WPF 外壳与原生 C++ 音频核心源文件。
  - `Entry.cs` / `App.cs` / `Pages.cs` / `Modules.cs` / `EngineState.cs`：启动、主窗口、导航与 RVC 参数。
  - `WebUiHost.cs` / `WebUiPage.cs`：按需启动 Python 子进程、动态端口、Job Object 回收、显存互斥。
  - `Offline084.cs`：`--rvc-offline` 离线试听 CLI。
  - `Remote.cs` / `ConsolePage.cs` / `ConsoleState.cs`：Voicemeeter Remote P/Invoke 与内置调音台。
  - `rvc.hpp`、`retrieval.hpp`、`ai_worker.hpp`、`inference084.hpp`、`preview.hpp`、`mixer.hpp`、`audio.cpp`、`ma.c`：原生音频/RVC 主链。
- `webui/workbench.py`：内置重建 WebUI 工作台（模型列表、`.pth → voice.onnx`、`.index → features.f32`、离线试听、训练/索引入口）。
- `tools/workbench.py`：同一工作台的源码缺失兜底副本；`tools/import_voice.py` 调用 `vendor/mobile-rvc/synth_modules.py`。
- `vendor/`：mobile-rvc、RVC-Realtime、onnxruntime 头文件、VST3 SDK、miniaudio。不包含模型权重。
- `docs/`：
  - `PARITY-RVC-VOICEMEETER.md`：RVC WebUI / RVC 实时 / Voicemeeter 上游对标矩阵与缺口。
  - `TEST-REPORT.md`：T-01 ~ T-18 验收记录。
  - `DELIVERY.md`：本机与云盘交付说明。
  - `BASELINE-092.md`：0.9.2 基线差异与剥离清单。
- `build.ps1`：Windows x64 构建/打包脚本；`models/rvc/.gitkeep` 为共享模型目录标记。
- `tests/`：继承的 host protocol 回归脚本与说明。

## 当前状态摘要

- 已构建：`TimbreFacet.exe`、`TimbreFacetCore.dll`、`TimbreFacet-0.1.0-Windows-x64.zip`、`TimbreFacet-0.1.0-Setup-x64.exe`。
- 已实测：WebUI 按需启动/停止、Job Object 强制回收、离线 RVC 转换（`百灵女声`）、共享模型目录刷新、Host 协议 7 项、Google Drive 上传与 `rclone check --checksum`。
- 环境受限：物理麦克风不可用，Voicemeeter 官方 Remote 未安装；RVC 训练/索引需要官方 Python 环境与 assets，尚未实测。
- 已知缺口：RVC 实时 RMVPE/FCPE、`protect`、独立检索半径；见对标矩阵。
- 仓库/发行包不包含模型权重、Python venv 或 Google/rclone token。

## 云盘布局

- `TimbreFacet/0.1.0/`：发行资产与文档。
- `TimbreFacet/0.1.0/source/`：本源码树（不含 `.git`、`build/`、`release/`）。
- `TimbreFacet/0.1.0/TimbreFacet-0.1.0-Source.zip`：源码压缩包。
- `TimbreFacet/0.1.0/SOURCE-MANIFEST.sha256`：源码文件 SHA256 清单。

分析时请优先阅读 `docs/TEST-REPORT.md`、`docs/PARITY-RVC-VOICEMEETER.md` 与 `README.md`。
