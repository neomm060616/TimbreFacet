# 音棱 TimbreFacet v0.1.4-rc.2

> **专业 Windows 本地 AI 音频工作站**：实时变声、专业调音台、音色库、音频分析与可视化、音频变声、人声分离、离线 TTS、模型训练与模型工具。全程本机离线运行，不依赖在线服务或浏览器页面。

## 0.1.4-rc.2 宣传发布简介

TimbreFacet 0.1.4 是一次面向“专业音频工作站”的整体升级。它保留 0.1.3 已打通的 RVC 实时变声、训练/导出与完整离线环境，同时重做了全局 WPF 界面、实时工作台、音色资产管理、音频分析、训练监控和音频创作工具，并提供完整免安装 ZIP 与 Setup + 本地资源包的离线交付方案。

**核心亮点**

- **专业工作站外壳**：可折叠导航、全局状态栏、右侧参数检查面板、底部任务/状态区；蓝白、深色、渐变紫主题；响应式布局与 0.1.3 配置只读备份迁移。
- **实时变声三模式**：简洁/标准/专家；音色大卡片、说话人选择、收藏与预设、真实电平与处理耗时、全局急停；底层音频算法默认值保持不变。
- **专业调音台与音效**：原有五通道/总线/路由/场景/Remote 能力保留；音量、三段 EQ、降噪、动态、效果器、检索与六种 F0（PM/YIN/RMVPE/FCPE/Harvest/CREPE）。
- **音色资产管理**：搜索、收藏、最近使用、分类、标签、本机封面、模型诊断、重复提示、多说话人 Speaker 绑定、模型导入/移除/物理删除保护。
- **真实音频分析与可视化**：基于原生 scope 输入/输出数据的双轨波形、FFT 频谱、声谱图、Peak/RMS/削波、F0 估计与性能统计；支持简洁/专业视图与关闭/暂停。
- **训练工作台**：项目列表、八步流程概览、只读数据集扫描、真实 Epoch/Loss/CPU/内存监控、日志工具；保留完整训练参数与 worker 路径。
- **音频创作工具**：统一任务管理、原生 WPF 播放器、独立离线参数与批量推理队列、五模型人声分离工作区、System.Speech 离线 TTS（含分段合成与可选 SAPI→RVC 工作流）。
- **离线交付**：完整 Windows ZIP 内含 PythonRuntime、ffmpeg、pymss 权重、`_base` 与完整上游 RVC 源码；Setup 自动校验并部署本地资源包，无需手动复制 assets、配置 Python 或联网。

**下载与校验**：发布产物位于 `release\0.1.4-rc.2\`；完整 Windows ZIP 因本机 E 盘空间限制存于 `C:\TimbreFacet-0.1.4-rc.2-archive\TimbreFacet-0.1.4-Windows-x64.zip`，发布目录中的同名文件是指向它的符号链接。分发时请复制链接目标实际文件或使用 GitHub Release 分卷合并后的完整 ZIP。SHA256 与文件清单见 `release\0.1.4-rc.2\SHA256-0.1.4.txt`、`RELEASE-MANIFEST.md`。

**发布说明**：`rc.2` 是候选发布版，不是最终质量认证。已通过项目见 `docs\TEST-REPORT-0.1.4.md`；尚未实测、设备限制与已知问题（包括实时 Harvest/CREPE 高负载吞吐未达标、GPU 使用率/显存无遥测、物理多显示器/DPI、长稳与部分安装交互未重验）见 `docs\KNOWN-ISSUES-0.1.4.md`。请以 `docs\RELEASE-NOTES-0.1.4-rc.2.md` 作为发布页文案底稿。

当前为 **0.1.4-rc.2 回归修复、并发/音频调度与离线发布准备版**（分支 `feature/ui-0.1.4`）。rc.2 在 rc.1 基础上纳入 e5277ce..8a978b4 九个修复提交和本批 WIP（MMCSS、Python F0 notify-event/并行编码器、桥接宽限、暂存硬链接保护、安装清单完整校验、可复用/重定向打包）。发布状态、功能矩阵、测试命令与未验证边界见 `docs\FEATURE-MATRIX-0.1.4.md`、`docs\TEST-REPORT-0.1.4.md`、`docs\KNOWN-ISSUES-0.1.4.md`、`docs\PERFORMANCE-0.1.4.md`、`docs\MIGRATION-0.1.4.md`、`docs\UI-DESIGN-0.1.4.md`、`docs\RC2-PROGRESS.md`、`docs\RC2-LICENSE-AUDIT.md`；阶段报告见 `docs\ALPHA1-PROGRESS.md` 至 `docs\ALPHA6-PROGRESS.md`。以下 0.1.3 离线版功能说明与运行/模型/训练文档仍然适用。

## 0.1.4-rc.2 发布要点

- **修复提交 e5277ce..8a978b4**：Setup 校验受管载荷并在清理旧目录前提交可恢复迁移；数据集副本先在源树外计划/校验，支持取消并拒绝链接穿越；任务历史清理只删除筛选结果且不丢活动/新增任务；Setup 清单强制包含版本化 CHANGELOG；音色库保护共享模型资产并修复分类/搜索动作；训练索引绑定到同一 voice 图并安全替换共享导出；新增生产 IPC 队列定时回放测试；分析视图保留全部 scope 样本并按时间顺序绘制 FFT/F0；恢复被裁切控件、保留撤销历史、急停改由自有 WPF 窗口承载。详见 `docs\RC2-PROGRESS.md`。
- **实时音频与 Python F0**：实时/回放/推理子进程线程申请 Windows MMCSS `Audio` 任务（`AudioTask014`，失败保持原优先级）；`tools\f0_worker.py` 支持 `--notify-event <HANDLE>`，结果 flush 后发自动复位事件，原生端等待事件/子进程而不是固定 2–16 ms 轮询；GPU 上 Python F0（Harvest/CREPE）与内容编码器并行；健康 Python F0 子进程关闭宽限由 250 ms 提到 800 ms。
- **发布工程**：`build.ps1` 拒绝覆盖已有 `RELEASE-MANIFEST.md` 的发布目录；`TF_REUSE_PACKS014` 可只读复用旧 Runtime/Weights 归档并硬链接同卷不可变资源；`TF_WINDOWS_ARCHIVE_DIR014` 可把完整 ZIP 存到其他卷并在 OutputRoot 建符号链接；`SHA256-0.1.4.txt` 扩展为归档 + Setup + 全部内嵌文件 + 分离权重的逐文件清单。`stage_runtime.py` 不再原地改写硬链接的 `pyvenv.cfg`/`python312._pth`；`installer_catalog014.py` 校验归档每项与暂存文件字节一致、暂存不得多文件、拒绝链接/重解析点/Windows 非法与保留名、原子写入清单。
- **许可与文档**：新增 `docs\native-notices\GPL-3.0.txt` 与 `docs\RC2-LICENSE-AUDIT.md`，`LICENSE.txt` 拼接 FFmpeg GPLv3 全文；README/CHANGELOG/功能矩阵/测试报告/性能/迁移/已知问题均补充 rc.2 记录。
- **交付物**：新发布目录 `release\0.1.4-rc.2\`（不覆盖 `release\0.1.4\` 的 rc.1 产物）：`免安装版\`、`安装包\TimbreFacet-0.1.4-Setup-x64.exe`、`TimbreFacet-0.1.4-Windows-x64.zip`、`TimbreFacet-0.1.4-PythonRuntime-x64.zip`、`TimbreFacet-0.1.4-SeparateWeights-x64.zip`、`TimbreFacet-0.1.4-rc.2-SourceReview.zip`、`SHA256-0.1.4.txt`、`RELEASE-MANIFEST.md`。本机因 E 盘余量，完整 Windows ZIP 通过 `TF_WINDOWS_ARCHIVE_DIR014` 存放到 C 盘归档目录，`release\0.1.4-rc.2\TimbreFacet-0.1.4-Windows-x64.zip` 为指向它的符号链接，实际路径与字节数/SHA 见 RELEASE-MANIFEST。
- **质量边界**：rc.2 的实测通过/失败/未实测项见 `docs\TEST-REPORT-0.1.4.md` 第 5 节与 `docs\KNOWN-ISSUES-0.1.4.md` 第 5 节。GPU 使用率/显存仍不可用；物理 DPI/多显示器、Voicemeeter/CABLE 端到端、8 小时以上长稳、完整 Setup 静默安装（本机磁盘不足以重跑 12 GB+ 解压）仍未在 rc.2 重验；实时 Python F0 的 Harvest/CREPE 吞吐仍未达标（见已知问题）。

## 0.1.4-rc.1 发布要点（历史）

- **完整免安装 ZIP**（`TimbreFacet-0.1.4-Windows-x64.zip`）：解压到可写目录运行 `TimbreFacet.exe`。包含主程序/Core、`webui\rvc_webui` 完整上游源码 283 个文件 + 10 个 assets 文件、`runtime\python`（torch 2.7.1+cu128 等完整运行环境）、`tools\ffmpeg`、`models\rvc\_base`（content/rmvpe/fcpe）、`assets\pymss_weights` 五个 ckpt 与 yaml、全部工具脚本与发布文档。释放后约 12 GB，请留足磁盘。
- **离线安装（Setup + 本地资源包自动部署）**：`安装包\TimbreFacet-0.1.4-Setup-x64.exe` 内嵌主程序、WebUI 源码、`_base` 与工具，**不再要求手动复制 assets 或配置 Python/联网**。发行目录中的 `TimbreFacet-0.1.4-PythonRuntime-x64.zip` 与 `TimbreFacet-0.1.4-SeparateWeights-x64.zip` 是本地资源包：把 Setup 与两个 ZIP 放同一文件夹，或保持 `0.1.4\安装包\Setup.exe` 与上级 `0.1.4\` 两个 ZIP 的目录结构；Setup 启动安装时自动校验大小与 SHA256，再解压 `runtime\python\**` 与 `assets\pymss_weights\**` 到安装目录。支持 `/currentUser <目录>` 静默安装；卸载按部署清单清理。不修改用户模型与既有配置。
- **独立 PythonRuntime 归档**（`TimbreFacet-0.1.4-PythonRuntime-x64.zip`，`runtime\python\**`）与 **分离权重包**（`TimbreFacet-0.1.4-SeparateWeights-x64.zip`，`assets\pymss_weights\*.ckpt|*.yaml`）可单独分发/复用；`SHA256-0.1.4.txt` 列出全部归档与安装包的哈希，分卷/合并说明见 `release\0.1.4\RELEASE-MANIFEST.md`。
- **界面与创作能力**：9 个可见导航入口覆盖 12 个页面名（旧编号 2/3/5 自动映射）；三主题与自定义皮肤；统一任务管理（等待/运行/成功/失败/已取消、日志、耗时、取消/重试/结果路径/历史、实时优先的高负载互斥）；原生 WPF 播放器（真实波形/区间/A-B/循环）；音频变声独立离线参数副本与批量队列；五模型人声分离与 TTS 独立页；训练工作台项目/监控；模型工具 process_ckpt 入口保留并接入任务。详见功能矩阵。
- **rc.1 审计修订**：修复旧播放器在页面重建时累积不释放、任务面板误触发设备重扫、任务历史日志导致配置膨胀、批量取消摘要未计入等待项、批量运行中开始按钮可点、TTS 分段计数不随文本刷新与 TXT 编码探测、批量推理中 Speaker 仍可改、开发工具硬编码路径、extract 误用打包 .pth 的报错可读性等（见 `docs\TEST-REPORT-0.1.4.md` 第 1 节）。
- **质量边界**：rc.1 实测通过项与未实测/失败/设备限制严格区分，见 `docs\KNOWN-ISSUES-0.1.4.md`。GPU 使用率/显存仍不可用；真实物理 DPI/多显示器、Voicemeeter/CABLE 端到端、8 小时以上长稳未验证；实时只做了 FCPE 10/30 秒短时探针；训练只做了 40k/v2/F0/单说话人/1 epoch 与导出。

## 0.1.4-alpha.6 阶段要点

- **统一任务管理**：实时页底部新增任务面板，记录等待/运行/成功/失败/已取消、日志、取消/重试、结果路径与历史；训练、单次/批量推理、人声分离、TTS、模型工具启动均接入。实时变声运行时拒绝启动高负载任务并提示先停止实时；同一时间只允许一个高负载任务。
- **原生 WPF 播放器**：`AudioPlayer014` 使用进程内 `MediaPlayer`，支持选择/拖入本地音频、播放/暂停/停止、真实样本波形、定位、时间、音量、循环、区间拖动、A/B 两路和打开所在目录；不启动外部播放器窗口。
- **音频变声页**：顶部模型/Speaker、原声/结果双轨与快速切换、保留全部推理参数，新增推理参数预设、索引选择/清除；默认独立离线 Mix 参数副本（不写 `conf.ai`），可显式切换共享实时；批量队列支持多选/目录、命名规则、WAV 输出、真实耗时、逐项状态、失败重试、单项/全部取消。
- **人声分离独立页**：五种真实 pymss 模型、三轨波形试听与静音/独奏/音量、模型说明/权重大小/资源需求、分轨/全部导出、送入音频变声、新建训练数据集副本（不改原数据集）；任务可取消。
- **TTS 新页**：本机 System.Speech/SAPI 语音/语言列表、多行文本/TXT/字符统计、真实语速/音高/音量、WAV 生成/试听/历史/导出、按行或标点分段逐段合成合并与分段导出、可选 SAPI→RVC 原生推理工作流（必须选择完整音色库模型与 Speaker；非 AI 音色复刻）。
- **模型工具页**：第 11 页保留原 `process_ckpt` 下拉入口（merge/extract/info/inspect）与 Process/Job 取消，并接入统一任务管理。
- 构建：`powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage App -OutputRoot "$PWD\release" -RuntimeRoot "$PWD\build" -CredentialRoot "$PWD\vendor"`；阶段探针：`tests\creator014.ps1`（真实 MediaPlayer、SAPI、pymss 分离、可选原生推理、取消、数据集副本隔离）。完整测试与边界见 `docs\ALPHA6-PROGRESS.md`。

## 0.1.4-rc.2 使用与安装

1. **免安装（推荐用于验收）**：使用 `release\0.1.4-rc.2\TimbreFacet-0.1.4-Windows-x64.zip`（或直接运行 `release\0.1.4-rc.2\免安装版\TimbreFacet.exe`，该目录含 NTFS 硬链接，分发请使用 ZIP）。解压到可写、非网络盘目录，运行 `TimbreFacet.exe`。首次启动自动把 0.1.3 配置只读复制到 `%LOCALAPPDATA%\TimbreFacet\0.1.4\Guest`（保留 `.before-0.1.3.bak` 与 ThemeImages），旧目录不改写。
2. **Setup 离线安装**：保持 `release\0.1.4-rc.2\安装包\TimbreFacet-0.1.4-Setup-x64.exe` 与上级目录两个资源 ZIP 的布局（或把 Setup 与两个 ZIP 放同一文件夹），运行 Setup 选择目录安装；安装器自动校验并部署运行库与分离权重。支持 `/currentUser <目录>`。
3. 校验：`release\0.1.4-rc.2\SHA256-0.1.4.txt` 与 `RELEASE-MANIFEST.md`；本机最终构建产物字节数见 MANIFEST。
4. rc.2 的完整 Windows ZIP 在本机存于 `C:\TimbreFacet-0.1.4-rc.2-archive\TimbreFacet-0.1.4-Windows-x64.zip`，发布目录内同名文件是指向它的符号链接；拷贝分发时请复制链接目标实际文件，或直接在 C 盘归档目录取文件。

## 0.1.4-rc.1 使用与安装（历史）

1. **免安装（推荐用于验收）**：解压 `release\0.1.4\TimbreFacet-0.1.4-Windows-x64.zip` 到可写、非网络盘目录，运行 `TimbreFacet.exe`。首次启动自动把 0.1.3 配置只读复制到 `%LOCALAPPDATA%\TimbreFacet\0.1.4\Guest`（保留 `.before-0.1.3.bak` 与 ThemeImages），旧目录不改写。
2. **Setup 离线安装**：保持 `release\0.1.4\安装包\TimbreFacet-0.1.4-Setup-x64.exe` 与上级目录两个资源 ZIP 的布局（或把 Setup 与两个 ZIP 放同一文件夹），运行 Setup 选择目录安装；安装器自动校验并部署运行库与分离权重。
3. 校验：`release\0.1.4\SHA256-0.1.4.txt` 与 `RELEASE-MANIFEST.md`；本机最终构建产物字节数见 MANIFEST。`release\0.1.4\免安装版\` 为构建目录中的解压态，分发请使用完整 ZIP（构建目录内 runtime 与 pymss 权重使用 NTFS 硬链接节省空间，直接移动可能失效）。

## 0.1.3 离线版使用说明（历史）

0.1.3 的历史交付与校验清单位于 `TimbreFacet-0.1.3-dev\源码\release\0.1.3\`（本工程未改动）。0.1.3 安装器曾要求另将 `PythonRuntime-x64.zip` 解压到安装根目录并手动复制 `assets/pymss_weights`；0.1.4-rc.1 已由 Setup 自动完成。

- **实时 RVC 调参和模型推理**均可选择 Speaker。读取 voice.meta.json 的 speakerCount、speakerInfo、speakerId。单说话人禁用。离线参数为 `--speaker 0`。优先匹配 features_spkid0.f32、_s0/features.f32 或 *_spkid0.index，默认 ID 可用 features.f32。没有匹配时清除索引。切换索引会重新启动流，保留独立的实验名_sID 目录。
- **音高**支持 PM、YIN、RMVPE、FCPE、Harvest、CREPE。后两项使用 tools/f0_worker.py、pyworld 和 torchcrepe 内置 full.pth。模型加载需要时间，失败回退 PM，可查看 f0-worker.log。训练仍用 PM 或 RMVPE。
- **共享 RVC 模型库 → 模型处理**提供 merge、extract、info、inspect。选择匹配的采样率、版本及 F0，填写另存名称。融合结果写入 models/rvc 并导出 ONNX。仅加载可信来源的权重。v1 使用 256 维内容编码器，v2 使用 768 维，支持 32/40/48 kHz、带或不带 F0 和动态说话人，训练组合由上游配置决定。
- **模型库 → 人声分离**使用 pymss 的五个模型，可选单文件或目录、输出格式和 DirectML 精度。离线权重位于 assets/pymss_weights。模型文件清单见源码 docs/pymss-sha256.txt。
- **模型库 → TTS**使用 Windows System.Speech 本机已安装语音，选择语言和音色，设置语速、音高及音量后合成 WAV。缺少语音时需另行安装对应的 Windows 离线语音包。
- **训练、导入和扩展算法**优先使用 runtime/python/python.exe，运行库约 7.61 GB，包含 torch 2.7.1+cu128。tools/ffmpeg/ffmpeg.exe 用于音频编解码。webui/rvc_webui 保留 MIT 上游 81eed5e 的 283 个文件，其中 assets 有 10 个文件。新增分离权重独立存放。无需启动 Gradio 或 WebUI。


从 VoxMorph 0.9.2 拆分出的独立桌面软件，聚焦 **RVC 实时变声 + Voicemeeter 路由 + 原生 RVC 单次推理与训练/索引**。DSP Match、MeanVC2与 Qwen3-TTS已从本产品剥离，另行维护。

## 0.1.3 实时推理

发行包附带 RMVPE 和 FCPE 音高网络。按需导入自己的音色，开始变声后在实时电平区查看实际算法、后端、队列、超时块和欠载次数。70 ms 为极速模式分块大小，不能用来推算端到端延迟。

## 特性

- **RVC 实时主链**：48 kHz WASAPI、内置五路调音台、DirectML 自动选择 GPU；沿用 RVC 实时 ONNX 推理、SOLA 拼接与音频宿主隔离。
- **原生 RVC 单次推理**：RVC WebUI `VC.vc_single` / `Pipeline.pipeline` 的能力已迁移为主工程 WPF 页面（`InferencePage.cs`）与原生控制逻辑（`InferenceHost.cs`），直接调用内置 C++ RVC ONNX 引擎（`rvc.hpp`），不启动 RVC WebUI/Python/浏览器。alpha.6 起模型来自共享模型库，但参数默认使用独立离线 Mix 副本（不改 `conf.ai`），可显式切换共享实时参数；支持批量队列与任务取消。
- **原生训练与索引页**：`TrainPage.cs` / `TrainHost.cs` 提供 WPF 原生「训练与索引」页，`tools/rvc_train_worker.py` 调用主工程内 `webui/rvc_webui/train/` 源码与随包 Python。支持单/多说话人（目录命名或清单行编辑）、32k/40k/48k、v1/v2、F0 开/关、PM/RMVPE；暴露 epoch/batch/save_every、-l/-c/-sw、GPU 列表、预处理 n_p/per、预训练 G/D（自动/覆盖）、索引 CPU/模式、续训/从头训练备份；自动补齐静音样本、生成 filelist/config、真实 epoch/loss 进度、日志、取消、环境预检；自动建索引并导出 `voice.onnx`/`content.onnx`/`features.f32`。
- **v0.1.2 实时增强**：`Mix.k` 26→29 兼容扩展，新增清辅音保护 `protect`、独立检索半径、F0 PM/YIN/RMVPE/FCPE 枚举与安全回退；旧配置自动只读迁移。
- **共享模型目录**：`models/rvc/<音色名>/` 下放置 `voice.onnx`、`content.onnx`，可选 `features.f32`；实时页与模型推理页共用同一目录与参数。
- **Voicemeeter 联动**：`VoicemeeterRemote64.dll` 仅在用户本机存在时动态加载；未安装时显示指引，不阻塞 RVC 实时上麦与内置调音台。
- **独立身份**：互斥体 `Local\TimbreFacetDesktop01`、数据目录 `LocalAppData\TimbreFacet\0.1.3`、文档目录 `Documents\TimbreFacet\0.1.3`，可与 VoxMorph 0.9.x 并存；首次启动优先从 0.1.2 只读复制配置。
- **本地优先**：游客直接启动；可选 `init-account.ps1` 生成离线本地账号（PBKDF2-SHA256）。无设备指纹、IP/地区锁定、验证码、2FA 或账号封禁策略。

## 快速开始

1. 解压免安装包到新目录，运行 `TimbreFacet.exe`。
2. 模型：把兼容的 `voice.onnx` 和 `content.onnx` 放到 `models/rvc/<音色名>/`（发行包不含个人音色）。需要从 `.pth` 转换时可使用源码中的 `tools/import_voice.py`。
3. 在「设备与路由」选择麦克风、监听耳机和输出（直连 CABLE Input，或 Voicemeeter）。实时页点「开始变声」。
4. 需要单次变换音频时，进入「模型推理」页选择模型与输入音频、调整参数并点「开始推理」；结果写出 48 kHz PCM16 WAV，可在页面播放或打开输出目录。
5. 需要训练自己的音色时，进入「训练与索引」页选择数据集/实验名与参数并点「开始训练」；训练计算调用包内完整保留的 `webui/rvc_webui/train/` 源码和随包 Python（venv 不随发行包提供），页面只负责参数、预检、进度/日志、取消与模型库导出。

## 构建

要求 Windows x64、PowerShell 7（或 Windows PowerShell 5.1）、.NET Framework 4.8 编译器、MinGW-w64 gcc/g++。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage All -Version 0.1.4 -OutputRoot '.\release\0.1.4-rc.2'
```

`VERSION` 必须为三段数字且与 `-Version` 一致；`RELEASE_STAGE` 为 `rc.2`，标题显示 `0.1.4-rc.2`。`-Version 0.1.4` 时 `$packageVersion=0.1.4`（产物文件名沿用 `TimbreFacet-0.1.4-*`，版本差异由 `RELEASE_STAGE` 与独立 OutputRoot 表达）；也可直接传 `-Version 0.1.4-rc.2` 得到带 `-rc.2` 的产物名。`-Stage App` 只编译管理与界面；`-Stage Native` 编译 `TimbreFacetCore.dll`；`-Stage Package/Installer` 会从 `webui\rvc_webui\.venv` 暂存 `runtime\python`、打包/复用运行时 ZIP 与分离权重 ZIP、把资源包元数据生成到 `src\Packs.generated.cs` 后编译 Setup（自动校验并解压两个本地资源包），最后生成完整 ZIP 与哈希清单。`build.ps1` 保持 UTF-8 BOM；`appFiles` 为显式清单（含 `AudioPlayer014/Creator014/Separate014/Task014/Tts014` 等）。`RuntimeRoot` 需要提供 `onnxruntime.dll` 与 `DirectML.dll`；发行包附带 RMVPE、FCPE，不包含个人音色模型与 Voicemeeter 官方组件。本机复用参数：`$env:TF_REUSE_PACKS014='...\release\0.1.4'`、`$env:TF_WINDOWS_ARCHIVE_DIR014='C:\TimbreFacet-0.1.4-rc.2-archive'`。

## 原生 RVC 推理（v0.1.3）

迁移说明、源码对应关系和限制见 `docs/NATIVE-RVC-MIGRATION.md`。要点：

- 「模型推理」页是 WPF 原生页面，参数与实时页共享 `conf.ai`，模型来自共享 `models/rvc/`；
- 后台直接调用主工程 `TimbreFacetCore.dll` 的 RVC ONNX 引擎（content.onnx + voice.onnx + 可选 features.f32），输出 48 kHz PCM16 WAV；
- 不编译、不启动、不打包 RVC WebUI/Python 工作台/外部原窗；旧的 WebUI 启动层与测试已存档到 `docs/legacy-webui/`；
- 已迁移：模型选择、音高、索引率、保护、响度、F0 PM/YIN（RMVPE/FCPE 仅在存在对应 ONNX 图时可用，缺图回退 PM）；
- 已迁移：训练/建索引（单/多说话人；32k/40k/48k；v1/v2；F0 开/关；PM/RMVPE；上游 WebUI 训练参数与续训/从头训练）、输出重采样、模型导入；模型合并、分离和 TTS 从模型库进入。`.pth → ONNX` 由既有 `tools/import_voice.py` 完成，Harvest 和 CREPE 使用 Python。
- 训练页需要随包 Python（含上游 requirements，`RVC_IMPORT_PYTHON`/`RVC_WEBUI_PYTHON` 或 `webui/rvc_webui/.venv`）；`webui/rvc_webui` 源码与 `assets`（hubert_base/rmvpe/pretrained_v2）已随发行包完整保留，也可用 `RVC_TRAIN_SOURCE` 覆盖。缺少底模时按上游规则不使用底模从零训练。**自动导出 ONNX 已支持 v1/v2、32k/40k/48k、F0 开/关与多说话人**：`voice.meta.json` 记录 sampleRate/featureDim/frameSamples/speakerId，ONNX `speaker_id` 为动态输入；多说话人主目录导出所选 speaker，其余 speaker 生成 `<实验名>_s<ID>` 模型目录；v1 自动导出 256 维 `content.onnx`（使用包内 `infer/hubert.py` + `assets/hubert_base`，依赖已随包）；非 WAV 数据集优先使用随包 FFmpeg。

## 与 VoxMorph 的关系

本源码自 VoxMorph 0.9.2 的 RVC 实时、内置调音台、Voicemeeter Remote 与 RVC-Realtime 组件拆分；DSP Match、MeanVC2与 Qwen3-TTS不在本仓库。第三方来源与许可见 `LICENSE.txt`、`docs/PARITY-RVC-VOICEMEETER.md` 及 `vendor/` 内各许可文件。

## 模型许可与数据


## 升级与测试

- 0.1.3 的 `preferences.json` 首次启动自动只读复制到 0.1.4 数据目录（`.before-0.1.3.bak`），palette/dark/customSkin/ThemeImages/voices/presets/imports 保留；0.1.2/0.1.1/0.1.0 链式只读迁移保留；26 槽 `k` 自动补 `[50,0,0]`。损坏配置保留原件与 `.bad-*` 并暂停自动保存。详见 `docs\MIGRATION-0.1.4.md`。
- 回归：`powershell -File tools\check_sync.ps1`、`python -m unittest tests.test_workbench tests.test_import_voice_cli tests.test_export014`、`tests\host_protocol.ps1`、`tests\test_rvc_math.cpp`、`tests\test_config_migration.ps1`、`tests\test_config_migration014.ps1`、`tests\test_offline_cli.ps1`、`tests\test_native_inference.ps1 -InputWav <wav>`、`tests\test_native_training.ps1 -Dataset <目录> -Exp <实验名>`、`tests\ui014.ps1`、`tests\studio014.ps1`、`tests\analysis014.ps1`、`tests\train014.ps1`、`tests\library014.ps1`、`tests\task014.ps1`、`tests\creator014.ps1`、`tests\setup014.ps1`、`tests\dataset014.ps1`、`tests\history014.ps1`、`tests\library_safety014.ps1`、`tests\scope014.ps1`、`tests\ipc014.ps1` 等；测试目录解析优先 `release\0.1.4-rc.2\免安装版`，其次 `release\0.1.4\免安装版`（可用 `TF_PORTABLE` 覆盖）。rc.2 真实命令/结果见 `docs\TEST-REPORT-0.1.4.md` 第 5 节。
- T-01 ~ T-24 结果见 `docs/TEST-REPORT.md`；0.1.3 报告见 `docs/TEST-REPORT-0.1.3.md`；rc.1/rc.2 报告见 `docs/TEST-REPORT-0.1.4.md`。硬件/环境缺失项诚实标为未实测/设备限制。
