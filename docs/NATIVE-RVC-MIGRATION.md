# RVC / RVC WebUI 源码级原生迁移记录（TimbreFacet 0.1.3）

## 0.1.3 离线扩展

模型库新增模型处理、pymss 分离与 Windows TTS。实时调参和推理支持单目录 Speaker、Harvest 和 CREPE。完整 ZIP 含 runtime/python、tools/ffmpeg、独立分离权重及 webui/rvc_webui 上游 283 文件。安装版需另配运行库和分离权重。见 README.md 和发行目录 RELEASE-MANIFEST.md。

以下保留阶段记录，当前范围以上述离线版及最终验收记录为准。


> 0.1.3 更新见 TEST-REPORT-0.1.3.md。下文 0.1.2 构建数字为历史记录。

日期：2026-12-20
上游参考：RVC-Project/Retrieval-based-Voice-Conversion-WebUI，commit `81eed5e8f68b6bed1789f682fe78cdd324495afc`（MIT）。

## 1. 源码分析

### 1.1 上游 RVC WebUI 关键文件

| 上游文件 | 核心函数 / 内容 | 作用 |
|---|---|---|
| `webui.py` | `vc_single_with_speaker`（276 行）、单次推理页控件（`resample_sr0` / `index_rate1` / `protect` / `rms_mix_rate` / `f0_up_key` 等） | Gradio 单次推理页与参数提交 |
| `infer/vc/modules.py` | `VC.get_vc`（101 行）、`VC.vc_single`（226 行） | 加载 `.pth` 模型；读取音频、抽取 HuBERT、F0、检索、合成、RMS 混合、重采样，返回 `(tgt_sr, audio)` |
| `infer/vc/pipeline.py` | `Pipeline.get_f0`（64 行）、`Pipeline.vc`（141 行）、`Pipeline.pipeline`（255 行）、`change_rms`（23 行） | 推理主链：F0 提取（pm/harvest/crepe/rmvpe/fcpe）、特征检索、生成器推理、音量包络混合 |
| `infer/hubert.py` | `load_hubert_model` | 加载本地 HuBERT/ContentVec（Transformers） |
| `infer/lib/rmvpe.py` 等 | RMVPE/FCPE 的 PyTorch 实现与权重加载 | 音高提取算法族 |
| `realtime_gui.py` / `RVCRealtimeVST` | 官方实时变声 GUI/VST | 本次不使用；实时链路由主工程 C++ 引擎承担 |

### 1.2 主工程对应模块

| 主工程文件 | 关键点 | 说明 |
|---|---|---|
| `src/rvc.hpp` | `configureV2`、`convertClip`、`rvc::pitch_ac`、`F0Onnx` 调用、`Model::convert` | 原生 C++ RVC ONNX 引擎：HuBERT→content.onnx（v1=256/v2=768），F0→PM/YIN/可选 ONNX（F0=0 跳过），检索索引→256/768 维，生成器→voice.onnx（动态 speaker_id、32/40/48k、带/无 F0、旧 4 输入图兼容） |
| `src/f0.hpp` | `F0Onnx::infer` | RMVPE/FCPE 的 ONNX 入口（需 `_base/rmvpe.onnx` / `fcpe.onnx`；缺失安全回退 PM） |
| `src/Offline084.cs` | `decodeFile`、`offlineJob084`、`worker084`、`rvcOfflineCli` | 单条音频推理编排；`--offline-084` 内部 worker 隔离异常，调用 `TimbreFacetCore.dll` 完成实际推理 |
| `src/rvc.hpp` + `src/audio.cpp` | WASAPI/miniaudio 采集与输出、RVC 实时链路 | 已有实时变声原生实现 |
| `src/InferenceHost.cs`（新增） | `startInference`、`runInferenceCore084`、`writeInferenceWav084`、`resampleInference084`、`chooseInferenceInput`/`chooseInferenceOutput`、`playInferenceResult` | 新增的原生推理控制逻辑，直接使用主工程 `Mix`/`conf.ai`、`offlineJob084` 和 `decodeFile`；支持输出重采样（Blackman 窗 sinc） |
| `src/ModelImportHost.cs`（新增） | `importPthModel`、`importIndexModel`、`importPython084` | 模型库页的 `.pth → voice.onnx` / `.index → features.f32` 入口，调用主工程 `tools/import_voice.py` |
| `src/TrainHost.cs` / `src/TrainPage.cs` | `startTraining`、`stopTraining`、`preflightTrain084`、`buildMultispeakerManifest084`/`FromRows084`、`trainPage` | WPF 原生「训练与索引」页：单/多说话人、32k/40k/48k、v1/v2、F0 开/关、PM/RMVPE、epoch/batch/save_every、-l/-c/-sw、GPU 列表、预处理并行/per、预训练 G/D 自动/覆盖、索引 CPU/模式、清单目录扫描/行编辑、续训/从头备份、自动建索引/导出 ONNX、环境预检、真实 epoch/loss 进度、日志/取消 |
| `tools/rvc_train_worker.py` | `main`、`ensure_mute_assets`、`build_filelist`、`backup_outputs`、`run` | 训练链 worker：manifest（单/多说话人）→ preprocess → extract_f0（PM/RMVPE，GPU/CPU，if_f0 开关）→ HuBERT（v1/v2）→ 静音样本补齐 → filelist/config（模板 v1/v2、spk_embed_dim/speaker_info）→ train.py（全部参数）→ train_index.py → import_voice 导出 ONNX/索引/voice.meta.json；续训交给上游自动加载 checkpoint，从头训练先备份 |
| `src/InferencePage.cs`（新增） | `inferencePage()`、`modelLibraryPage()` | WPF 原生单次推理页面与共享模型库页 |
| `src/App.cs` | `Config.inferInput/inferOutput`、`titles[7]="模型推理"`、`toggle()` 显存互斥 | 配置纳入主工程持久化；实时与推理互斥 |
| `src/Pages.cs` / `src/Modules.cs` | 导航、模型按钮、参数页文案 | 统一入口改为「模型推理」，与实时页共用 `conf.ai` |
| `src/External.cs` | `externalRvcActive` 固定 false，`externalPane()` 去掉原窗启动入口 | 原第三方 RVC 窗口不再能作为引擎被拉起 |
| `build.ps1` / `src/Setup.cs` | 编译列表换成 `InferenceHost.cs`、`InferencePage.cs`；移除 `rvc_webui`、`workbench.py`、`prepare-rvc-window.py` 的打包 | 发布物只含主工程原生代码与现有模型导入工具 |

原 WebUI 启动层（`WebUiHost.cs`、`WebUiPage.cs`）与旧测试已移入 `docs/legacy-webui/` 存档，不参与编译、不进入安装包。

### 1.3 数据流（迁移后）

```
WPF 原生「模型推理」页 (InferencePage.cs)
  → conf.ai (共享模型目录/音高/检索比例/保护/响度/F0 算法) + 输入/输出路径
  → startInference() (InferenceHost.cs)
  → runInferenceCore084()
      → decodeFile()  (audio.cpp / miniaudio 解码输入音频)
      → offlineJob084() → 自有 TimbreFacet.exe --offline-084 worker
          → configureV2() / mixSettings() / convertClip()  (rvc.hpp)
              → content.onnx (HuBERT 特征) + F0 (PM/YIN/可选 RMVPE/FCPE ONNX)
              → retrieval（features.f32 索引）
              → voice.onnx (S1 生成器，ORT + DirectML)
      → writeInferenceWav084() 写出 48 kHz PCM16 WAV
  → 页面显示时长/峰值/RMS/耗时/实际 F0 算法，可播放或打开输出目录
```

## 2. 功能对应关系

| 上游 RVC WebUI 功能 | 迁移后实现位置 | 状态 |
|---|---|---|
| 模型选择（多模型目录） | `sharedModelNames()` + `InferencePage.inferencePage` 的 combo，映射 `models/rvc/<name>/` | 已完成（ONNX 形态） |
| 单次推理：读取 WAV/MP3/FLAC、时长限制 | `runInferenceCore084` → `decodeFile`；最长 60 秒 | 已完成（既有边界） |
| 音高 `f0_up_key` ±24 | `conf.ai.pitch` → `Mix.pitch` → `rvc.hpp` | 已完成 |
| 索引率 `index_rate` | `conf.ai.k[22]` → `configureV2` | 已完成 |
| 清辅音保护 `protect` 0–0.5 | `conf.ai.k[26]`（0–50 百分比）→ `rvc.hpp` | 已完成 |
| 响度混合 `rms_mix_rate` | `conf.ai.k[15]` 0–100% → `change_rms` 等价路径 | 已完成 |
| F0 方法 PM / YIN | `conf.ai.k[21]` → `rvc::pitch_ac` / `yin` | 已完成 |
| F0 RMVPE / FCPE | 16 kHz 单声道 9680 样本 → 60 帧 Hz | 已导出并在原生 CLI 验证，异常回退 PM |
| 检索索引 `file_index` | `tryBindModelIndex` 自动绑定 `features.f32`；`retrieval.hpp` | 已完成（`.index` 到 f32 用主工程既有 `tools/import_voice.py` 转换） |
| 合成与输出 | `rvc.hpp` `convertClip`（content.onnx + voice.onnx） | 已完成；默认 48 kHz，可选 16/24/32/40/44.1 kHz 重采样输出 PCM16 WAV |
| WebUI 训练 / 建索引 / ONNX 导出（全部规格） | `TrainPage.cs` + `TrainHost.cs` + `tools/rvc_train_worker.py` + `tools/import_voice.py` 调度上游 `train/` 源码 | 已迁移：单/多说话人；32k/40k/48k；v1/v2；if_f0 开/关；PM/RMVPE；预处理 n_p/per；HuBERT；训练全部开关；索引；续训/从头备份；mute 样本；预检/取消；真实 epoch/loss。训练实测 40k v2 F0、48k v2 F0、32k v2 F0=0、v1 40k、多说话人 40k v2 F0 均成功；ONNX 导出与离线推理已泛化到 v1/v2、32/40/48k、F0/无 F0、动态 speaker_id（5 个 fixture 验证形状与离线输出）；多说话人主目录+`<exp>_s<id>` 目录；续训加载 checkpoint 到 epoch 2；取消后无残留 worker 子进程 |
| 官方实时 GUI | 不迁移；主工程 `src/rvc.hpp` 原生实时引擎 + `Modules.cs` 实时页 | 保留原生实现 |
| 外部 RVC 原窗启动 | `External.externalRvcActive=false`，界面移除原窗入口 | 已移除 |

## 3. 分阶段迁移计划与执行结果

| 阶段 | 内容 | 状态 |
|---|---|---|
| 0 分析 | 盘点上游 `webui.py` / `infer/vc/modules.py` / `pipeline.py` / `hubert.py` 与主工程 `rvc.hpp` / `Offline084.cs` 的对应关系 | 完成（本文档第 1 节） |
| 1 宿主替换 | 删除 WebUI 子进程/浏览器页，改为 WPF 原生推理页；新增 `InferenceHost.cs`、`InferencePage.cs` | 完成 |
| 2 数据/配置接入 | `conf.ai` 与模型库共享；`inferInput/inferOutput` 存入 `preferences.json`；实时/推理显存互斥 | 完成 |
| 3 旧入口清理 | 导航/按钮统一为「模型推理」；禁用外部 RVC 原窗；从打包与编译中移除 WebUI 启动器与工作台脚本 | 完成 |
| 4 构建 | `build.ps1 -Stage All -Version 0.1.2` 成功，产物为原生代码 | 完成 |
| 5 功能与回归 | 见第 4 节 | 完成（部分环境项见限制） |

## 4. 实际执行结果（2026-12-20）

- 构建：`build.ps1 -Stage All -Version 0.1.2` 退出码 0；生成 `TimbreFacet.exe`、`TimbreFacetCore.dll`、Zip 与 Setup。
- 原生推理功能测试：`tests/test_native_inference.ps1`（`tests/inference_probe.cs` 加载免安装版 `TimbreFacet.exe`，切到第 7 页渲染 `inferencePage` 并调用 `startInference`）：
  - `busy=False detail=完成 · 16.005 秒 · 峰值 -4.43 dB · RMS -29.41 dB · 5147 ms · F0 PM error=`
  - `outputExists=True size=1536524`
  - `PASS native inference: UI page rendered, C++ ONNX conversion completed, output WAV written`
  - 输出重采样实测：`inferResample=16000` → WAV `sr=16000, frames=256080`（16.005 s），文件 512,204 字节。
- 训练页完整链路实测（`tests/train_probe.cs` 加载免安装版，渲染第 8 页并调用 `startTraining`）：
  - 数据集：60 s 单人语音（`original-620s.wav` 截取）；`epochs=1, batch=1, f0=pm, index=1, export=1`。
  - 结果：`busy=False stage=训练完成 progress=100 error=`；生成 `qa_wpf.pth`、`qa_wpf/voice.onnx`（190,515,539 字节）、`content.onnx`、`features.f32`（5,815,296 字节）、`features.meta.json`。
  - worker 独立运行同一链路（`qa_smoke2`）日志：`Training epoch: 1`、`loss_disc=4.339, loss_gen=2.750, loss_fm=11.465, loss_mel=38.243, loss_kl=9.000`、`Training completed`、`Index built successfully`、`{"ok": true ... voice.onnx}`。
- 回归：
  - `tools/check_sync.ps1`：OK（VERSION=0.1.2）
  - `python -m unittest tests.test_workbench tests.test_import_voice_cli`：12 tests OK
  - `tests/host_protocol.ps1`：PASS（7 项）
  - `tests/test_protect_steps.ps1`：PASS（51 步、参数自愈）
  - `tests/test_base_filter.ps1`：PASS
  - `tests/test_rvc_math.cpp`：PASS（protect / 半径 / 缺 rmvpe 回退 PM）
  - `tests/test_offline_cli.ps1`：PASS（pitch0/4、protect 0.33 等）

### 4.1 训练流水线补齐实测（2026-12-22，当前 0.1.3 开发版）

- 数据集：`qa_dataset/speech60.wav`（60 s 单人语音）、`qa_multi/`（alice_0_1、bob_1_1 两个说话人，各 30 s）。
- WPF 原生页面端到端测试（`tests/test_native_training.ps1`，实际加载免安装版 `TimbreFacet.exe`，渲染第 8 页并调用 `startTraining`）：
  - 40k / v2 / F0=1 / 单说话人（PM）：`busy=False stage=训练完成 · 导出说话人 ID 0 progress=100 error=`；生成 `.pth`、`voice.onnx`、`content.onnx`、`features.f32`、`features.meta.json`、`voice.meta.json`。
  - 32k / v2 / F0=0（PM）：`PASS ... export=0 exp=qa_wpf_32nof0`；filelist 使用无 F0 三段格式；保留 `.pth` 并跳过 ONNX 导出。
  - 多说话人 / 40k / v2 / F0=1（PM）：`PASS native training: mode=multi sr=40k version=v2 useF0=1 export=1 exp=qa_wpf_multi`（复测 `qa_wpf_multi2`）；`voice.meta.json` 记录 `speakerId=0, speakerCount=110, speakerInfo=[alice(0), bob(1)]`；`speakerId` 按清单最小 speaker id 自动选择；train_index 按 speaker 生成 `*_spkid0.index`/`*_spkid1.index`，导出 features.f32 时选择与导出说话人一致的索引（日志 `[[TF_INDEX_FILE]] qa_wpf_multi2_added_IVF23_Flat_nprobe_1_qa_wpf_multi2_v2_spkid0.index`）。
  - 从头训练备份（同实验名 `qa_wpf_full`，`-Resume 0`）：日志目录备份为 `logs/qa_wpf_full_bak_<时间>`；旧 `qa_wpf_full.pth`、索引、模型目录备份到 `models/rvc/_backup_<时间>/`，随后重新训练并导出成功。
- worker 直接实测补充：
  - 断点续训：`qa_wpf_full`（`-Resume 1, epochs=2`）日志 `Loaded checkpoint './logs\qa_wpf_full/G_13.pth' (epoch 1)`，随后训练到 `Epoch: 2`，`TF_DONE ok`。
  - 清单：`--build-manifest-only 1`（目录扫描）与 `--rows-file`（行格式：音频文件夹路径|说话人名称|ID|重复次数）均生成合法 manifest；用已有 manifest 训练成功。
  - 静音样本：`ensure_mute_assets` 自动生成 `logs/mute/0_gt_wavs/mute{32k,40k,48k}.wav`、`1_16k_wavs/mute.wav`、`3_feature{256,768}/mute.npy`、`2a_f0/mute.wav.npy`、`2b-f0nsf/mute.wav.npy`；单说话人 filelist 13 行（11 切片 + 2 条 mute 行）。
  - 取消：`tests/train_cancel_probe.cs` 在训练中出现 `Training epoch` 后调用 `stopTraining`，`busy=False stage=已取消`，随后无 `python.exe` 进程命令行包含 `qa_cancel`。
- 审计补强（2026-12-22）：
  - 训练互斥：`App.toggle()` 拦截训练中启动实时；`InferenceHost.startInference()` 拦截训练/模型导入中推理；`ModelImportHost.importPthModel()/importIndexModel()` 拦截训练中导入；`Entry.Closing` 调用 `stopTraining()` 回收训练 worker 树。
  - 导出说话人：worker 训练前/导出前校验显式 speaker 合法性（单说话人必须等于 trainSpkId；多说话人必须在 manifest speakers 内）；仅真正执行导出时发送 `[[TF_EXPORT_SPEAKER]]`；多说话人按 `*_spkid<export_speaker>.index` 选索引；`tests/test_native_training.ps1` 复测 qa_audit 40k/v2/F0/单说话人 PASS。
  - 续训一致性：`validate_resume_compat()` 拒绝已有实验与当前 mode/sr/version/if_f0 不符的续训（Python 直接验证 4 种不一致全部拒绝、匹配通过）；多说话人 speakers 集合变化也拒绝续训，需改实验名或从头训练。
  - 从头备份：旧 logs 目录移动到 `_bak_`；旧模型/.pth/索引改为**复制**到 `models/rvc/_backup_*`，原路径在训练期间保持可用；失败不会丢失当前模型。
  - 预检增强：检查 torchaudio/numpy/librosa/transformers；导出时检查 onnxruntime/onnx；HuBERT 权重 `pytorch_model.bin`；显式导出 speaker 合法性；已有 manifest 条目中的非 WAV 文件也要求 ffmpeg；多说话人 manifest 行提示明确为音频文件夹路径。
  - 多 GPU：RMVPE/HuBERT 多设备分区改为 `run_parallel()` 并发启动并按分区读取输出、统一回收；单 GPU 默认路径不变并已复测 PASS（本机仅单卡，多卡并发无硬件实测）。
  - 模型库手动导入 .pth 新增说话人 ID 选择对话框（`chooseImportSpeaker084()`），传 `--speaker-id` 给 import_voice。
- 训练进行中参数区整体禁用（`TrainPage.trainPage()` 的 form.IsEnabled=!trainBusy），防止界面修改与运行任务不一致。

### 4.2 ONNX 泛化与多说话人模型目录（2026-12-23，当前）

- `tools/synth_modules.py`（含 `vendor/mobile-rvc/synth_modules.py` 同步副本）：`TextEncoder(f0)`、`GeneratorNSF(f0)`、`MobileSynth(cfg,phone_dim,f0)`，支持 v1=256/v2=768 与 F0/无 F0 权重键。
- `tools/import_voice.py`：按 `.pth` 的 version/f0/config 导出；动态输入 `speaker_id`（F0：phone,pitch,noise,source,speaker_id；无 F0：phone,noise,speaker_id）；`voice.meta.json` 写入 `sampleRate/featureDim/frameSamples/speakerId/speakerCount/speakerInfo/f0`；v1 自动生成 256 维 `content.onnx`（HuBERT 第 9 层 + `final_proj`）；`import_index` 支持 256/768 维。
- `src/rvc.hpp`：读取 `voice.meta.json`，按 `featureDim/sampleRate/f0/frameSamples` 分配；按 ONNX 输入名探测，兼容旧 4 输入图与新 5/3 输入图；F0=0 走无 pitch/source 分支；source 相位、SOLA tail/blend/search/alignment、48k 输出映射按 `modelSr/48000` 泛化；`speaker_id` 取 meta 的 `speakerId`。
- `src/retrieval.hpp`：运行期 256/768 维；C# `EngineState/Modules/Offline084/Session` 同步按模型 `featureDim` 校验索引。
- `tools/rvc_train_worker.py`：导出策略放开到全部规格；多说话人主目录导出所选 speaker，其余 active speaker 额外生成 `models/rvc/<exp>_s<id>/`（硬链接/复制 voice.onnx/content.onnx、speakerId meta、对应 `_spkid<id>.index` 的 features.f32）。
- 验证：5 个随机权重 fixture（v2-40k-F0、v2-48k-F0、v2-32k-无F0、v1-40k-F0、多说话人）导出成功，ONNX Runtime 输入/输出形状正确，动态 speaker_id 0/1 输出不同且有限；`--rvc-offline`（走 `convertClip` 48k 分块/SOLA 实时同一转换路径）对 5 个 fixture 全部 exit 0、2s 输入输出 48k/96000 帧非静音；旧版 `百灵女声` 4 输入 ONNX 仍 exit 0 兼容。上述 4.1 中 48k/32k/无F0/v1“跳过 ONNX”的记录只属于旧阶段，当前已不再跳过。

## 5. 限制与未完成项（如实）

- **RMVPE / FCPE**：两套音高权重随包提供，固定长度推理。真实设备表现见本版测试报告。
2. **`resample_sr`**：已提供 0/16/24/32/40/44.1/48 kHz 选择，使用 Blackman 窗 sinc 重采样；与上游 scipy FFT 重采样不保证逐样本一致。
4. **`.pth` 到 ONNX**：仍使用主工程既有的 `tools/import_voice.py`（Python，不是 RVC WebUI 或第三方应用）；推理页本身完全不依赖 Python。
5. **实时变声**：已测试 Realtek 麦克风输入，长稳与监听听感尚待验收。
6. **Voicemeeter**：闭源，仍只通过官方 Remote API 对接，不在本次源码迁移范围。
7. 上游 WebUI 源码现已完整随发行包保留在 `webui/rvc_webui/`（MIT，commit 81eed5e），不参与主程序编译但作为训练/导出运行源码；排除的仅是 `.venv`、`__pycache__`/`*.pyc`、`logs`、`TEMP`、`.git`，`assets`（hubert_base/rmvpe/pretrained_v2）10 个权重文件一并保留；许可证与版权声明随源码保留。多 GPU 分区代码已按并发实现，但本机仅单卡，未做多卡硬件实测。
8. **训练/导出环境与上游源码**：需要本机 `webui/rvc_webui/.venv`（Python 3.12 + torch 2.7.1+cu128、transformers 等）与 `webui/rvc_webui` 上游源码。上游源码为 MIT，精简源码约数 MB，可随包分发，但 v1 256 维 `content.onnx` 现场导出还依赖 `assets/hubert_base`（约 189 MB）与 venv；当前发行包未捆绑源码、HuBERT 权重与 venv，手工 v1 导入需设置 `RVC_TRAIN_SOURCE` 或预先提供 256 维 `content.onnx`。非 WAV 数据集需要 PATH 中有 ffmpeg.exe；静音样本为 `ensure_mute_assets` 自动生成的等价静音资产（非官方预构建 logs/mute）；其他规格缺少预训练底模时按上游规则空路径从零训练（本机现有底模仅 pretrained_v2/f0G40k.pth、f0D40k.pth）。
