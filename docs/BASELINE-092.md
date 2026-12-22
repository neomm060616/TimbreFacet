# Phase 0：VoxMorph 0.9.2 基线盘点与拆分归属

盘点日期：2026-12-19。源快照：`VoxMorph 0.9.2`（Git tag `v0.9.2`，commit `46ad972`，322 个受版本控制文件；本地源码目录在执行本任务前已含一键监听/外发补丁）。本节只记录拆分依据，不修改原 0.9.2 目录。

## 0.9.0 → 0.9.2 增量（相对任务书 0.9.0 蓝本）

`git diff --name-status v0.9.0 v0.9.2` 的真实变更：

- 修改：`App.cs`、`Appearance.cs`、`ConsolePage.cs`、`Dubbing.cs`、`Entry.cs`、`Installer.xaml`、`Locale084.cs`、`Match90.cs`、`Modules.cs`、`Pages.cs`、`Reference.cs`、`Runtime084.cs`、`Setup.cs`、`VoxMorph.manifest`、`buses.hpp`、`capture_host084.hpp`、`channel.hpp`、`effect084.hpp`、`effect_controller084.hpp`、`endpoints.hpp`、`inference084.hpp`、`local_preview.hpp`、`match90.cpp`、`mixer.hpp`、`output_host084.hpp`、`preview.hpp`、`preview_host084.hpp`、`preview_play_host084.hpp`、`rack.hpp`、`retrieval.hpp`、`rvc.hpp`、`skin.xaml`、`sources.hpp`、`verification.hpp`、`world90.cpp`、`build.ps1`、`README.md`、`CHANGELOG.md`。
- 新增：`src/VocalExtract092.cs`、`tests/vocal092.cs`、`tests/vocal092.ps1`、`tests/vocal_fixture092.py`、`tools/vocal_extract.py`、`tools/vocal_extract_model.json`、`docs/AI-VOCAL-EXTRACT-092.md`、`docs/native-review-091.md`、`docs/vocal-notices/*`、`tests/review091.*`。

## 归属与处理

| 分组 | 文件 | 归属 | TimbreFacet 处理 |
|---|---|---|---|
| RVC 主链 | `rvc.hpp`、`retrieval.hpp`、`ai_worker.hpp`、`inference084.hpp`、`bridge084.hpp`、`host084.hpp`、`capture_host084.hpp`、`output_host084.hpp`、`mixer.hpp`、`buses.hpp`、`channel.hpp`、`endpoints.hpp`、`audio.cpp`、`ma.c` | 应用 2 保留 | 保留；移除 Match90 分支和 MeanVC2 `ref` 分支 |
| 音频与效果 | `effect084.hpp`、`effect_controller084.hpp`、`effect_state084.hpp`、`Plugin084.cs`、`EffectPresets084.cs`、`vst3` | 应用 2 保留 | 保留 |
| 路由与设备 | `Remote.cs`、`ConsolePage.cs`、`ConsoleState.cs`、`External.cs`、`Session.cs`、`Pages.cs` 的设备/路由部分 | 应用 2 保留 | 保留；删除 MeanVC2 入口与不存在的引用 |
| 外壳与通用 | `App.cs`、`Appearance.cs`、`Brand084.cs`、`Icon084.cs`、`Locale084.cs`、`Shell084.cs`、`Runtime084.cs`、`Scenes.cs`、`PreviewTools.cs`、`CompatTools.cs`、`EngineState.cs` | 应用 2 保留+瘦身 | 重命名、去除 Match/Mean/Qwen/配音分支 |
| RVC WebUI | `vendor/RVC-Realtime`、`tools/prepare-rvc-window.py`、`tools/requirements-rvc-window.txt` | 应用 2 保留 | 保留并接入新 WebUI 托管 |
| 新建 | `src/WebUiHost.cs`、`src/WebUiPage.cs`、`src/Offline084.cs`（RVC-only 恢复）、`webui/workbench.py`、`tools/workbench.py` | 新增 | 共享模型、按需 Python 子进程、Job Object、显存互斥、循环地址、离线试听/模型导出入口 |
| DSP Match | `Match90.cs`、`match90.cpp/.h`、`world90.cpp`、`vendor/World`、`vendor/Stretch`、`Tuning.cs`、`Workspace.cs` 中匹配部分、`Code` 中 `matchMode` 分支 | 应用 1 剥离 | **删除/移除**（音频原生亦不再链接 World/Match90） |
| MeanVC2 | `Reference.cs`、`reference.hpp`、`refMode`、`refs`、`referenceDir`、`createVoice`、`conf.reference` | 应用 3 剥离 | **删除**；`ai_worker`/`inference`/`preview` 去掉 reference 分支 |
| Qwen3-TTS / 配音 | `Dubbing.cs`、`VoiceValidation.cs`、`read_voice.py`、`QwenTTS` 相关 UI/资源、`VoiceValidation` 等 | 应用 3 剥离 | **删除**；工作台页面替换为 RVC WebUI |
| AI 人声提取 | `VocalExtract092.cs`、`tools/vocal_extract.py`、`tools/vocal_extract_model.json`、`docs/AI-VOCAL-EXTRACT-092.md`、`docs/vocal-notices`、`VocalExtract` 模型资源 | 应用 3 剥离 | **删除**；`build.ps1` 资源列表不再包含 |
| 目录/迁移 | `Catalog.cs`、`Profile084.cs`、`Migration084.cs`、`MigrationPreview.cs`、`Workbench.cs`、`DeskHistory.cs`、`EngineHistory.cs`、`VisualDesk.cs`、`MaskTools.cs`、`PlotSurface.cs`、`ScopeAnalysis.cs` | 应用 2 精简 | 移除不必要耦合文件；保留等价功能于新 UI/兼容工具（WebUI 承担文件处理） |

## 实际删除的源码文件（相对 0.9.2）

`Match90.cs`、`match90.cpp`、`match90.h`、`world90.cpp`、`Reference.cs`、`reference.hpp`、`Dubbing.cs`、`VoiceValidation.cs`、`VocalExtract092.cs`、`Tuning.cs`、`Workspace.cs`、`Catalog.cs`、`Profile084.cs`、`Migration084.cs`、`MigrationPreview.cs`、`OneClick084.cs`、`Workbench.cs`、`DeskHistory.cs`、`EngineHistory.cs`、`VisualDesk.cs`、`MaskTools.cs`、`PlotSurface.cs`、`ScopeAnalysis.cs`。

## 实际新增/重建的源码文件

`src/App.cs`（重写）、`src/Entry.cs`（重写）、`src/Pages.cs`（重写）、`src/Modules.cs`（重写）、`src/Studio.cs`（重写）、`src/Session.cs`（重写）、`src/Shell084.cs`（重写）、`src/Runtime084.cs`（重写）、`src/EngineState.cs`、`src/PreviewTools.cs`、`src/CompatTools.cs`、`src/WebUiHost.cs`、`src/WebUiPage.cs`、`src/Offline084.cs`（RVC-only）、`webui/workbench.py`、`tools/workbench.py`。

## 原生构建变化

- 去掉 `match90.cpp`、`world90.cpp` 与 `vendor/World`、`vendor/Stretch` 依赖。
- `audio.cpp` 去掉 `match90.h` 与 `match90` 处理分支。
- `endpoints.hpp` 去掉 `start90`、`destroy90`、`create90`/`safe90`，`startEngine` 仅走 RVC/DSP。
- `ai_worker.hpp`/`inference084.hpp`/`preview.hpp` 去掉 `reference.hpp`/`refvc::Stream` 分支，设置 `useReference=false`。
- `buses.hpp` 不再调用 `latency90(match90)`。
- 编译输出 `TimbreFacetCore.dll`；宿主 EXE 名称改为 `TimbreFacet.exe`（`bridge084.hpp`、`capture_host084.hpp`、`preview_play_host084.hpp`）。

## 基线风险与已确认修复

- 0.9.2 的 `StartupBrand`/主题文件名/`rvcGuiRoot` 等名称保留功能但已改品牌；`%LOCALAPPDATA%`/Documents 路径已独立为 `TimbreFacet\0.1.0`。
- 配置校验曾复制了错误的 k[10]/k[11]/k[13] 检查导致“配置文件无效”；已移除并复测 `canSave=true`。
- 0.9.2 的 `loadPreferences` 对 refs/voices/matches 的依赖已按新 Config 精简；`scenes` 保留（场景矩阵功能保留）。
- 密码/账号可选功能保留；游客默认绕过登录。
