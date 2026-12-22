# 音棱 TimbreFacet 上游功能对标矩阵（v0.1.3）

## 0.1.3 离线扩展

模型库新增模型处理、pymss 分离与 Windows TTS。实时调参和推理支持单目录 Speaker、Harvest 和 CREPE。完整 ZIP 含 runtime/python、tools/ffmpeg、独立分离权重及 webui/rvc_webui 上游 283 文件。安装版需另配运行库和分离权重。见 README.md 和发行目录 RELEASE-MANIFEST.md。

以下保留阶段记录，当前范围以上述离线版及最终验收记录为准。


> 0.1.3 更新见 TEST-REPORT-0.1.3.md。下文 0.1.2 构建数字为历史记录。

锁定日期：2026-12-20。
上游基线：RVC-Project/Retrieval-based-Voice-Conversion-WebUI commit `81eed5e8f68b6bed1789f682fe78cdd324495afc`（MIT，本机 `webui/rvc_webui/`，不参与主程序编译；现已完整随发行包保留作为训练/导出源码，排除 `.venv`、`__pycache__`、`logs`、`TEMP`、`.git`、`*.pyc`）。
Voicemeeter 基线：VB-Audio Voicemeeter / Remote SDK；本机未安装 Voicemeeter，无法读回 DLL/版本或执行 T-18 实测，相关项保留复测命令。

状态定义：已对齐 / 部分对齐 / 缺失 / 不适用（条件不触发）。

| 功能域 | 上游能力 | 状态 | 证据 / 缺口与复测 |
|---|---|---|---|
| RVC WebUI · 模型管理/共享目录 | 模型列表、切换模型 | 已对齐 | 原生「模型库」页读取 `models/rvc/<name>/`；模型推理页与实时页共用 `conf.ai` 和 `conf.modelDir` |
| RVC WebUI · `.pth → ONNX` | 导出 voice.onnx | 已对齐（入口+工具） | 模型库页「导入 .pth」调用主工程 `tools/import_voice.py`（Python，torch/numpy/onnxruntime）；本机已实测将 `All_Frmvpe.pth` 导出 190,515,539 字节 `voice.onnx` |
| RVC WebUI · `.index → features.f32` | faiss → f32 + meta | 已对齐（入口+工具） | 模型库页「导入 .index」调用 `tools/import_voice.py --sampling kmeans`；需本机 Python + faiss-cpu，尚未在干净环境跑真实 faiss 转换 |
| RVC WebUI · 单次推理 | 模型选择、音高 ±24、索引率、保护、响度混合、重采样、输入输出 | **已对齐** | 原生 WPF「模型推理」页（`InferencePage.cs`）+ `InferenceHost.cs`；参数绑定 `conf.ai`；实测 16.005 s 音频输出 48 kHz/16 kHz（`inferResample`）PCM16 WAV，DirectML，F0 PM，约 5.1–8.5 s |
| RVC WebUI · F0 PM / YIN | f0 提取 | 已对齐 | 原生 `rvc.hpp` 的 `rvc::pitch_ac` / YIN；离线推理默认 PM 已实测 |
| F0 RMVPE / FCPE | 16 kHz 单声道 9680 样本 → 60 帧 Hz | 已导出并在原生 CLI 验证，异常回退 PM |
| RVC WebUI · 训练流水线 | 单/多说话人；32k/40k/48k；v1/v2；F0 开/关；PM/RMVPE；预处理切片；HuBERT；训练；保存；索引；续训/从头训练 | **已对齐（训练与导出）** | WPF 原生「训练与索引」页（`TrainPage.cs`/`TrainHost.cs`）调度上游 `train/` 源码 + 随包 Python（`tools/rvc_train_worker.py`）。已接：train/preprocess、extract_f0、extract_hubert_feature、train、train_index；参数含 epoch/batch/save_every、-l/-c/-sw、GPU 列表、预训练 G/D 自动+覆盖、n_p、per、索引 CPU/模式、单/多说话人 manifest（目录扫描/行编辑）、静音样本自动补齐、断点续训/从头训练备份、真实 epoch/loss 解析、预检/取消。训练实测 40k v2 F0、48k v2 F0、32k v2 F0=0、多说话人 40k v2 F0、v1 40k 均成功；ONNX 导出已泛化到 v1/v2、32k/40k/48k、F0/无 F0、动态 speaker_id；5 个 fixture 导出并用 ONNX Runtime 验证形状，离线 CLI 全部通过；v1 自动生成 256 维 content.onnx；多说话人生成主目录 + `<exp>_s<id>` 目录；静音样本为自动生成的等价资产（非官方预置） |
| RVC 实时 · 音频设备/输入输出/监听/延迟 | WASAPI、监听、路由 | 已对齐（代码）；待真机 | 主工程原有 C++ 引擎；无物理麦克风环境，本轮未做实时听感/延迟实测 |
| RVC 实时 · 音高、索引率、检索半径、保护、响度、静音阈值 | 参数 | 已对齐 | `Modules.cs` 的 RVC 参数页与 `conf.ai`/`rvc.hpp`；回归测试 `test_protect_steps`、`test_rvc_math`、`test_offline_cli` 通过 |
| RVC 实时 · Mix.k 26→29 兼容 | 配置迁移 | 已对齐 | `migrateMix`/`normalizeMix`；`test_config_migration`、`test_protect_steps` 通过 |
| Voicemeeter · Remote API | 路由/增益/静音/EQ/电平/回读 | 部分对齐（代码就绪，环境待测） | `src/Remote.cs` 动态加载 `VoicemeeterRemote64.dll`；本机未安装 Voicemeeter，无法回读；复测：安装官方版本后运行 T-05/T-18 |
| Voicemeeter · 通道与路由、A1–A5/B1–B3、场景/录制 | 官方调音台能力 | 部分对齐（代码就绪，环境待测） | 同 `Remote.cs` + `ConsolePage` 内置调音台；未在本机安装官方软件验证 |
| 共享目录/模型互通 | `models/rvc/` | 已对齐 | `sharedModelNames()`、`selectSharedModel()`、`tryBindModelIndex()`；推理页/实时页/模型库共享 |
| 配置/状态/错误恢复 | 主工程配置持久化 | 已对齐 | `Config.inferInput/inferOutput/inferResample`、`save()`/`loadPreferences()`；推理状态/错误显示于页面与 `events.log` |
| 安全/打包洁净 | 发行包内容受控 | 已对齐 | Zip 含主程序/核心 DLL、运行 DLL、文档、tools、随包音高 ONNX，以及**完整上游 `webui/rvc_webui` 源码树 283 个文件（含 `assets` 10 个权重文件，MIT commit 81eed5e）**；排除 `.venv`、`__pycache__`/`*.pyc`、`logs`、`TEMP`、`.git`；不含 `.pth`、音色 `voice.onnx`/`content.onnx`、训练数据 |

## 验收矩阵 T-15 ~ T-18

| 用例 | 状态 | 说明 |
|---|---|---|
| T-15 源码缺失逆向重建 | **不适用** | 本机已有完整上游源码（commit `81eed5e`）；条件不触发，未做二进制反编译 |
| T-16 RVC WebUI 功能对齐 | **通过（训练/推理核心链路，有残余项）** | 推理、模型库、导入导出、重采样、训练/建索引已实测；训练输入规格对齐上游（32k/40k/48k、v1/v2、F0 开关、单/多说话人、PM/RMVPE、续训）；ONNX 导出与原生引擎已泛化 v1/v2、32/40/48k、F0/无 F0、动态 speaker_id；单目录 Speaker、模型处理、pymss 与 TTS 已接入。听感未评分。 |
| T-18 Voicemeeter 功能对齐 | **Pending（环境受限）** | 本机未安装 Voicemeeter，Remote API 无法联调；代码保留动态加载与降级；复测：安装官方 Voicemeeter 后执行 T-05/T-18 回读 |

## 复测/缺口闭环命令

```powershell
# 构建与原生推理功能测试
.\build.ps1 -Stage All -OutputRoot .\release\0.1.3
.\tests\test_native_inference.ps1 -InputWav <非静音wav>

# 原生训练页（完整链路，真实执行 WPF startTraining → worker → train/ → 索引/导出）
.\tests\test_native_training.ps1 -Dataset <数据集目录> -Exp qa_wpf_full
.\tests\test_native_training.ps1 -Dataset <数据集目录> -Exp qa_wpf_48 -Sr 48k -ExpectExport 0
.\tests\test_native_training.ps1 -Dataset <数据集目录> -Exp qa_wpf_32nof0 -Sr 32k -UseF0 0 -ExpectExport 0
.\tests\test_native_training.ps1 -Dataset <多说话人根目录> -Exp qa_wpf_multi -Mode multi -ExpectExport 1 -ExpectSpeakerId 0

# 回归
.\tools\check_sync.ps1
python -m unittest tests.test_workbench tests.test_import_voice_cli
.\tests\host_protocol.ps1
.\tests\test_protect_steps.ps1
.\tests\test_base_filter.ps1
.\tests\test_offline_cli.ps1

# F0 真实权重（随 0.1.3 提供）
.\release\免安装版\TimbreFacet.exe --rvc-offline .\models\rvc\<模型> input.wav out.wav --f0 rmvpe --json
# Voicemeeter（安装官方软件后）
# 启动 TimbreFacet → RVC 参数 → 连接 Remote → 读取/写入参数并回读 T-05/T-18
```

## 未完成项的阻塞与原生方案

- **训练流水线**：已接入上游 WebUI 全部训练输入规格（32k/40k/48k、v1/v2、F0 开/关、单/多说话人、PM/RMVPE、静音样本、断点续训/从头训练、预检、取消、真实进度/日志）；ONNX 导出/原生引擎已支持 v1/v2、32k/40k/48k、F0/无 F0 与动态 speaker_id；多说话人通过主目录 + `<exp>_s<id>` 目录在模型库选择；`webui/rvc_webui` 完整源码与 `assets` 权重已随发行包保留，训练/导出仍依赖随包 Python（不随包）。
- **RMVPE / FCPE**：两套音高权重随包提供，固定长度推理。真实设备表现见本版测试报告。
- **Voicemeeter**：闭源，无源码；只通过 RVC 之外的本机官方 Remote API 做控制层。本机未安装官方软件，环境待测。
