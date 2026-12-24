# 音棱 TimbreFacet v0.1.4-alpha.6

当前开发阶段为 **0.1.4-alpha.6 音频创作工具全面升级**；阶段验证证据和未验证边界见 `docs\ALPHA6-PROGRESS.md`（前序阶段见 `docs\ALPHA1-PROGRESS.md` 至 `docs\ALPHA5-PROGRESS.md`）。以下 0.1.3 离线版功能说明与运行/模型/训练文档仍然适用。

## 0.1.4-alpha.6 阶段要点

- **统一任务管理**：实时页底部新增任务面板，记录等待/运行/成功/失败/已取消、日志、取消/重试、结果路径与历史；训练、单次/批量推理、人声分离、TTS、模型工具启动均接入。实时变声运行时拒绝启动高负载任务并提示先停止实时；同一时间只允许一个高负载任务。
- **原生 WPF 播放器**：`AudioPlayer014` 使用进程内 `MediaPlayer`，支持选择/拖入本地音频、播放/暂停/停止、真实样本波形、定位、时间、音量、循环、区间拖动、A/B 两路和打开所在目录；不启动外部播放器窗口。
- **音频变声页**：顶部模型/Speaker、原声/结果双轨与快速切换、保留全部推理参数，新增推理参数预设、索引选择/清除；默认独立离线 Mix 参数副本（不写 `conf.ai`），可显式切换共享实时；批量队列支持多选/目录、命名规则、WAV 输出、真实耗时、逐项状态、失败重试、单项/全部取消。
- **人声分离独立页**：五种真实 pymss 模型、三轨波形试听与静音/独奏/音量、模型说明/权重大小/资源需求、分轨/全部导出、送入音频变声、新建训练数据集副本（不改原数据集）；任务可取消。
- **TTS 新页**：本机 System.Speech/SAPI 语音/语言列表、多行文本/TXT/字符统计、真实语速/音高/音量、WAV 生成/试听/历史/导出、按行或标点分段逐段合成合并与分段导出、可选 SAPI→RVC 原生推理工作流（必须选择完整音色库模型与 Speaker；非 AI 音色复刻）。
- **模型工具页**：第 11 页保留原 `process_ckpt` 下拉入口（merge/extract/info/inspect）与 Process/Job 取消，并接入统一任务管理。
- 构建：`powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage App -OutputRoot "$PWD\release" -RuntimeRoot "$PWD\build" -CredentialRoot "$PWD\vendor"`；阶段探针：`tests\creator014.ps1`（真实 MediaPlayer、SAPI、pymss 分离、可选原生推理、取消、数据集副本隔离）。完整测试与边界见 `docs\ALPHA6-PROGRESS.md`。

## 0.1.3 离线版使用说明

完整安装优先解压 `TimbreFacet-0.1.3-Windows-x64.zip` 到可写目录，运行 `TimbreFacet.exe`。安装器单独安装主程序与上游源码。使用安装器时另将 `TimbreFacet-0.1.3-PythonRuntime-x64.zip` 解压到安装根目录，并从免安装版复制 `assets/pymss_weights`。交付件及校验清单位于 `release/0.1.3/`，准确字节数及 SHA256 见同目录的 `RELEASE-MANIFEST.md` 和 `SHA256-0.1.3.txt`。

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
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage All -OutputRoot '.\release\0.1.3'
```

`-Stage App` 只编译管理与界面；`-Stage Native` 编译 `TimbreFacetCore.dll`；`-Stage Package` 生成安装程序。`RuntimeRoot` 需要提供 `onnxruntime.dll` 与 `DirectML.dll`；发行包附带 RMVPE、FCPE，不包含音色模型、Python venv 与 Voicemeeter 官方组件。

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

- v0.1.0 的 `preferences.json` 首次启动自动只读复制到 0.1.3 数据目录；`k[0..25]` 原值不变并补 `[50, 0, 0]`，0.1.0 原件与录音保留。
- 回归：`powershell -File tools\check_sync.ps1`、`python -m unittest tests.test_workbench tests.test_import_voice_cli`、`tests\host_protocol.ps1`、`tests\test_rvc_math.cpp`、`tests\test_config_migration.ps1`、`tests\test_offline_cli.ps1`、`tests\test_native_inference.ps1 -InputWav <wav>`、`tests\test_native_training.ps1 -Dataset <目录> -Exp <实验名>`（更多规格见 `tests\README.md`）。
- T-01 ~ T-24 结果见 `docs/TEST-REPORT.md`；硬件/环境缺失项诚实标 Pending/Partial。
