# 训练流水线源码移植状态（SOURCE-PORT-STATE）

# TimbreFacet 0.1.3 发布与验收

## 交付与安装

解压 Windows-x64.zip 可直接运行。使用 Setup 时需另将 PythonRuntime-x64.zip 解压至安装根目录，把免安装版的 assets 文件夹复制到同一目录。模型分离所需的五个 ckpt 不在 PythonRuntime 归档内。TTS 使用系统已安装的桌面语音。免安装版的运行库及分离权重使用 NTFS 硬链接节省构建盘空间，移动分发请使用完整 ZIP。不要原地修改共享的权重或依赖文件。

免安装版 `E:\实时变声器\软件\TimbreFacet-0.1.3-dev\源码\release\0.1.3\免安装版`

- `E:\实时变声器\软件\TimbreFacet-0.1.3-dev\源码\release\0.1.3\TimbreFacet-0.1.3-PythonRuntime-x64.zip`
  - 3,981,003,021 字节
  - SHA256 `8784f420251d5a5b0718777a1a0d21079224b4018fa30ff8e3ce536120b1a187`
- `E:\实时变声器\软件\TimbreFacet-0.1.3-dev\源码\release\0.1.3\TimbreFacet-0.1.3-Windows-x64.zip`
  - 8,011,535,869 字节
  - SHA256 `27e13789fe239afb6c5f4327af90070ddb7c1002ddbf11faca84823f58fb9e3d`
- `E:\实时变声器\软件\TimbreFacet-0.1.3-dev\源码\release\0.1.3\安装包\TimbreFacet-0.1.3-Setup-x64.exe`
  - 1,264,960,512 字节
  - SHA256 `555897d3df38df2c61740cd1cc7d71c150823bb43f34402fa3a638e46cec5399`

## 功能与测试

测试根目录为源码目录。下文 $port 代表免安装版，$p 指向其中 runtime/python/python.exe。WPF 探针在独立临时副本执行，测试结束后不随产品发布。测试素材的峰值只用于判断非静音，不代表主观音质。

### A 说话人

EngineState.cs 的 speakers、speakerFile、speakerPicker 与 tryBindModelIndex 读取 voice.meta.json。InferencePage.cs、Modules.cs 和 InferenceHost.cs 区分实时与离线设置。Offline084.cs 处理 --speaker。保留 29 个控制槽，最后一个原保留槽传递 ID 加一，零表示沿用元数据，无需改变 Frame。channel.hpp、Studio.cs 同步校验范围。rvc.hpp 每次 convert 取当前值。tools/speaker_index.py 按需转换匹配的 FAISS 索引。

- PASS，TimbreFacet.exe --rvc-offline build/export_out/v2_40k_f0_multi build/qa_in.wav build/sp0.wav --speaker 0 --json，分别运行 0、1。均为 2 秒、48 kHz，峰值 −7.82、−7.86 dB。默认输出与 1 一致。-1 和 110 均返回 1。
- PASS，tests/speaker_probe.cs 在两个 WPF 页真实选择 0、1 和两个新音高算法，单说话人不可选。缺索引时清空。另用真实 3 行 FAISS 文件 *_spkid1.index 和 1 行 features_spkid0.f32 实测，CLI 返回 indexRows 1 和 3。
- PASS，tests/speaker_stream.cpp 使用两条相同实时输入，切换前 L1 差值 0，切换后一块为 3.22393。切换需要更换索引时会重启流，可能短暂中断。

### D 模型处理

src/Workbench.cs 和 InferencePage.cs 从共享模型库进入。tools/rvc_model_tools.py 的 run 调用上游 process_ckpt.merge、extract_small_model、change_info 和 show_info，融合后调用 import_voice.py。操作通过 UTF-8 JSON 标准输入传入。

- PASS，python -IB tools/rvc_model_tools.py 以 op=merge、alpha=0.5、sr=40k、version=v2、f0=1 和 build/export_fixtures 下的 v2_40k_f0_single.pth、v2_40k_f0_multi.pth 执行。ONNX 导出为 768 维、109 个 speaker。离线 WAV 2 秒，峰值 −20.94 dB。
- PASS，将 fixture 权重放入 model 键构成训练检查点后执行 extract，另对小模型执行 info。torch.load 复读两份输出均为 info=QA，config 末项 40000。此项未覆盖所有训练器生成的第三方 ckpt 格式。

### B 音高算法

src/f0.hpp、python_f0.hpp、channel.hpp、rvc.hpp 和 tools/f0_worker.py 使用长驻子进程与二进制管道。WPF 与 CLI 均支持六种算法。pyworld 0.3.5 使用 Harvest 与 StoneMask，torchcrepe 0.0.24 使用 full 权重和周期性过滤。失败回退 PM。

- PASS，--rvc-offline 对同一 2 秒 WAV 逐个传入 --f0 pm、yin、rmvpe、fcpe、harvest、crepe 和 --json，f0Used 均匹配，f0Fallback 全为 false。tests/test_pitch013.ps1 四种原有算法通过，tests/test_f0_fallback.ps1 损坏权重回退 PM 通过。
- tests/pitch_classic.cpp 与 python -IBu tests/pitch_reference.py 使用 speech.wav 从第 1 秒起的同一 9680 样本窗口。六种算法均为 60 个有限值。PM、YIN 有声帧分别为 45、28，使用原生实现，没有独立的同算法 PyTorch 参照。
- 以下为最大及平均绝对误差，单位 Hz。RMVPE、FCPE 对照 tools/export_pitch.Pitch 的 PyTorch 封装，Harvest 对照 pyworld，CREPE 对照直接调用 torchcrepe。CREPE 的解码有随机性。

```
rmvpe 60 max 7.6293945e-05 mean 1.8183391e-05 voiced 54
fcpe 60 max 7.6293945e-05 mean 2.2506714e-05 voiced 53
harvest 60 max 6.4674767088490626e-06 mean 2.297311622119954e-06 voiced 55
crepe 60 max 1.502655 mean 0.43389308 voiced 49
```

实时共享内存回放使用 tests/stream_soak.cpp。90 ms 块、3 秒测试中 Harvest 和 CREPE 分别有 20/20 与 27/27 块超出时限。140 ms 块、5 秒复测中 Harvest 26/29 块超时，平均 170.705 ms。CREPE 0/36 块超时，平均 104.431 ms。回放与打包同时进行，时延不能直接等同端到端延迟。

物理设备使用 tests/live_probe.ps1 -Seconds 30 -Chunk 140 -Reserve 200，未写入麦克风录音。5 秒初测尚未完成预热。正式测试最后一行如下。

- FCPE PASS `sec=30.3 frames=1455120 phase=3 gpu=1 blocks=201 ms=88.13 hop=140 queue=330 under=0 late=0 f0=3 fault=0 in=0.04276 out=0.39885`

- Harvest FAIL `sec=26.1 frames=1252080 phase=2 gpu=1 blocks=145 ms=246.75 hop=140 queue=140 under=6 late=56 f0=4 fault=8 in=0.05004 out=0.17310`

- CREPE PASS `sec=30.2 frames=1452240 phase=3 gpu=1 blocks=78 ms=104.31 hop=140 queue=270 under=0 late=0 f0=5 fault=0 in=0.04953 out=0.39783`

在相同 140 ms 分块、200 ms 预留条件下，将有效上下文改为 250 ms。第一次运行至 28.1 秒出现 fault=8。构建完成后复测的结果如下。建议对稳定性要求高时优先选择 FCPE；较短上下文会减少可用的历史音频。

PASS sec=30.2 frames=1435920 phase=3 gpu=1 blocks=128 ms=95.52 hop=140 queue=320 under=0 late=0 f0=4 fault=0 in=0.02910 out=0.39905

### C 人声分离

tools/separate.py 调用上游 MODEL_BY_LABEL 和 MSSTBatchSeparator。模型库的人声分离窗口支持文件、目录、输出格式与精度设置。五个模型都使用原始模型目录下载，长度与上游 model_catalog.json 对应。首轮去混响激进版遇到 CUDA 内存错误，单独重试成功。

- PASS，runtime/python/python.exe -X utf8 -IBu tools/separate.py，依次传入五个模型、qa_in.wav 和 format=wav。每次均生成两条 soundfile 可读、时长 2 秒、峰值大于零的音轨。去伴奏的 vocals 和 instrumental 峰值分别为 0.383654、0.000556。未做分离质量评分。
- 权重来源为上游指定的 ModelScope baicai1145/pymss 仓库。本地 SHA256 如下，上游目录未提供可交叉验证的哈希。

```
assets\pymss_weights\model_bs_roformer_ep_368_sdr_12.9628.ckpt 639317465 F6C94864ADFB73BBB0CA58EC14D58DD0B364549E9FB61433AE51916F3E2F8D0B
assets\pymss_weights\model_mel_band_roformer_karaoke_aufr33_viperx_sdr_10.1956.ckpt 913096801 1DE20D459332FE8869AEB01327A31DF0032262706E1365114E852DC271779813
assets\pymss_weights\dereverb_mel_band_roformer_anvuew_sdr_19.1729.ckpt 913107578 9262877B87E9EBB0FB808A456B0A411FA677F5DF31C8383C1254AF531C078970
assets\pymss_weights\dereverb_mel_band_roformer_less_aggressive_anvuew_sdr_18.8050.ckpt 913107578 0DB8F1B41C00CEAD1112E967262A12802FD32E76C0C3A8EB207E772BAE25D07B
assets\pymss_weights\model_bs_roformer_ep_317_sdr_12.9755.ckpt 639331213 5B84F37E8D444C8CB30C79D77F613A41C05868FF9C9AC6C7049C00AEFAE115AA

```

### E 离线 TTS

Entry.cs 的 --tts 调用 Workbench.speechWorker，枚举本地 System.Speech 语音，SetOutputToWaveFile 和 SpeakSsml 处理语速、音高和音量。

- PASS，TimbreFacet.exe --tts 通过标准输入传入 JSON。中文 Huihui Desktop 3.948 秒、峰值 0.3963，英文 Zira Desktop 2.674 秒、峰值 0.5060，均由 soundfile 解码。
- PASS，tests/workbench_stop.cs 依次点击分离、TTS 和模型处理窗口的开始与停止按钮。三个后台任务均返回已取消。通过 Windows Job 终止子进程树。

### F 运行库与 G 音频预处理

build.ps1、tools/stage_runtime.py、tools/runtime_archive.ps1 和 Setup.cs 处理打包。完整运行库 7,609,883,330 字节，使用本地 python312.dll、Lib 和 python312._pth 定位，不依赖开发环境的绝对 home。pyvenv.cfg 保留隔离配置。TrainHost、ModelImportHost 与训练 worker 统一使用 UTF-8。Windows 训练使用主进程加载数据，规避多进程同时载入 CUDA 导致的提交内存不足，不改变上游模型算法。

- PASS，复制到 C 盘临时目录，移除 RVC_* 环境变量，runtime/python/python.exe -IB -c "import torch,transformers,torchaudio,onnxruntime,onnx,numpy,faiss,librosa,pyworld,torchcrepe;print(torch.__version__,torch.cuda.is_available())" 返回 2.7.1+cu128 True。
- PASS，import_voice.py 转换 v1_40k_f0_single.pth，生成 content.onnx 及 voice.onnx，featureDim=256。临时目录的 Harvest、CREPE 和 pymss 均成功。
- PASS，tools/ffmpeg/ffmpeg.exe 将 speech60.wav 转为 16 秒 MP3。tests/test_native_training.ps1 -Dataset 临时数据目录 -Exp tf013_s2 -Resume 1 通过，实际训练 1 epoch，预处理 1/1，导出说话人 0，生成 .pth、索引、voice.onnx 与 content.onnx。此前发现的解释器路径、中文路径编码和 CUDA 内存问题均已修正并复测。FFmpeg 9.1 许可见 docs/native-notices/ffmpeg.txt 和随包 LICENSE.txt。
- PASS，tools/check_sync.ps1，python -m unittest tests.test_workbench tests.test_import_voice_cli 共 12 项，tests/host_protocol.ps1，tests/test_offline_cli.ps1，tests/test_native_inference.ps1 和 tests/test_rvc_math.cpp。WPF 推理的 2 秒输出为 192044 字节。

## 构建与完整性

`build.ps1 -Stage All -Version 0.1.3 -OutputRoot .\release\0.1.3`。tests/verify_setup013.ps1 以只读反射比对安装包资源。tests/verify_release013.py 比对源码、免安装目录及 ZIP 的相对路径及 SHA256，核对运行库条目和 CRC。上游 283 文件含 assets 10 文件，已排除 .venv、__pycache__、*.pyc、logs、TEMP、.git。未改动原 0.1.2。未在另一台机器验证安装、卸载、长时间稳定性或多 GPU。

portable matches upstream 283 including 10 assets
ZIP source hashes equal; runtime entries 32287 bytes 7609883330
ZIP all CRC and non-runtime payload SHA256 pass 32600


## 历史阶段记录


## 0.1.3 离线扩展

模型库新增模型处理、pymss 分离与 Windows TTS。实时调参和推理支持单目录 Speaker、Harvest 和 CREPE。完整 ZIP 含 runtime/python、tools/ffmpeg、独立分离权重及 webui/rvc_webui 上游 283 文件。安装版需另配运行库和分离权重。见 README.md 和发行目录 RELEASE-MANIFEST.md。

以下保留阶段记录，当前范围以上述离线版及最终验收记录为准。


- 项目根：`E:\实时变声器\软件\TimbreFacet-0.1.3-dev\源码`
- 版本：`VERSION=0.1.3`
- 上游基线：`webui\rvc_webui`（`81eed5e`，MIT；完整源码树 283 个文件连同 assets 10 个权重文件现已随发行包保留；不启动 WebUI）
- 最近更新：2026-12-22

## 1. 已核对/修改的源文件与关键函数

- `src\TrainPage.cs`
  - `trainPage()`：完整参数页（数据/实验名/单多说话人/32k-40k-48k/v1-v2/F0 开关/PM-RMVPE/spk id/epochs/batch/save_every/-l/-c/-sw/GPU 列表/np/per/预训练 G-D/索引 CPU+模式/导出 speaker/续训方式/多说话人清单行）。
  - `chooseTrainDataset()`、`trainInput084()`、清单生成/打开回调；训练中参数区整体禁用（`form.IsEnabled=!trainBusy`）。
- `src\TrainHost.cs`
  - `startTraining()`、`stopTraining()`、`preflightTrain084()`、`trainPyCheck084()`、`autoTrainPretrained084()`。
  - `buildMultispeakerManifest084()`、`buildMultispeakerManifestFromRows084()`、`runManifestBuild084()`、`openMultispeakerManifest084()`、`openTrainingLogFile()`、`openTrainingFolder()`。
  - `onTrainLine()`：真实 epoch/loss 解析；`[[TF_MANIFEST]]` 不再污染导出状态；成功时清理 loss、进度置 100。
  - `manifestSpeakerIds084()`、`manifestNeedsFfmpeg084()`、`datasetNeedsFfmpeg084()`、`findExeInPath084()`。
  - 预检：源码/Python/worker、torch/transformers/torchaudio/numpy/librosa、faiss、onnxruntime/onnx、HuBERT config+pytorch_model.bin、rmvpe.pt、预训练路径、非 WAV（dataset 及 manifest entries）需 ffmpeg、`_base\content.onnx`、显式导出 speaker 合法性。
- `src\App.cs`
  - Config 训练字段（见第 2 节）；`toggle()` 训练中禁止启动实时。
- `src\Entry.cs`
  - `Closing` 调用 `stopTraining()`（位于 `switching084||!logged` early-return 之前）。
- `src\InferenceHost.cs`
  - `startInference()` 检查 `inferenceBusy`、`trainBusy`、`modelImportBusy`。
- `src\ModelImportHost.cs`
  - `importPthModel()` / `importIndexModel()` 检查 `trainBusy`、`inferenceBusy`；`.pth` 导入弹窗 `chooseImportSpeaker084()`（0–109）并传 `--speaker-id`。
- `tools\rvc_train_worker.py`
  - `main()`、`run()`、`run_parallel()`、`emit()`、`log_line()`、`stage()`、`safe_name()`。
  - `load_multispeaker_module()`、`has_cuda()`、`write_silence_wav()`、`ensure_mute_assets()`、`stem_of()`、`build_filelist()`、`backup_outputs()`、`validate_resume_compat()`。
  - 导出前 speaker 合法性校验；`export=0`/不支持规格时不发 `[[TF_EXPORT_SPEAKER]]`；仅在实际导出且规格支持时选择/报告索引。
- `tools\import_voice.py`
  - `import_pth(source,target,json_mode=False,speaker_id=0)`、`--speaker-id`、`voice.meta.json`；`atomic_write_text` 写 metadata；`import_index()` 保持 f32/meta。
- `build.ps1`
  - `appFiles` 含 TrainHost、TrainPage；Package 复制 worker/import_voice/synth_modules；ZIP 类型加载修复（`System.IO.Compression.FileSystem` + `System.IO.Compression`，全名 `System.IO.Compression.ZipFile`/`ZipArchiveMode`）。
- `src\Setup.cs`
  - `names[]` 含 worker/import_voice/synth_modules 及 `models\rvc\_base\rmvpe.onnx`、`fcpe.onnx`。
- 文档：`README.md`、`MODEL_GUIDE.md`、`README-FOR-GEMINI.md`、`CHANGELOG.md`、`CHANGELOG-0.1.3.md`、`docs\NATIVE-RVC-MIGRATION.md`、`docs\PARITY-RVC-VOICEMEETER.md`、`docs\TEST-REPORT-0.1.3.md` 已同步；本文件为状态锚点。

## 2. Config 字段（默认值）

```
trainDataset=""  trainExp=""  trainF0="rmvpe"
trainMode="single"  trainSr="40k"  trainVersion="v2"  trainUseF0=true
trainEpochs=20  trainBatch=4  trainSaveEvery=10
trainSpkId=0  trainNp=4  trainPer=3.7
trainPreG=""  trainPreD=""
trainSaveLatest=false  trainCacheGpu=false  trainSaveWeights=false
trainGpus="0"  trainFeatureGpus="0"  trainRmvpeGpus="0"
trainIndex=true  trainIndexCpu=4  trainIndexMode="auto"
trainExport=true  trainExportSpeaker=-1
trainResume=true  trainMultiUseManifest=false  trainMultiRows=""
```

## 3. worker argparse 参数

`--source --models --dataset --exp --epochs --batch --save-every --mode --sr --version --if-f0 --f0 --spk-id --np --per --pre-g --pre-d --save-latest --cache-gpu --save-weights --gpus --feature-gpus --rmvpe-gpus --index --index-cpu --index-mode --export --export-speaker --resume --multi-manifest --build-manifest-only --rows-file`

## 4. 已实现功能清单

- [x] 32k/40k/48k、v1/v2（v1 不支持 32k，按上游回退 40k）、F0 开/关、PM/RMVPE。
- [x] 配置模板：`v1` 或 `40k` → `configs\v1\<sr>.json`；其余 → `configs\v2\<sr>.json`；特征目录 256/768。
- [x] if_f0=0：跳过 F0；filelist 与 mute 行使用无 F0 格式。
- [x] 预训练自动规则 + 手动路径校验；缺失按上游空路径从零训练。
- [x] 单/多说话人；目录扫描、清单行编辑、已有清单开关、打开/编辑清单。
- [x] 多说话人 manifest（上游 tools\multispeaker）；`spk_embed_dim=110`、`speaker_info`；repeat、speaker_name；单说话人 pop speaker_info。
- [x] 静音样本自动补齐（`logs\mute` 全布局，已存在不覆盖）；每 speaker 2 条 mute 行。
- [x] 全部训练参数：epochs/batch/save_every、-l/-c/-sw、GPU 列表、特征/RMVPE GPU、n_p/per、预训练 G/D、索引开关/CPU/模式、导出开关/speaker、续训方式。
- [x] 续训一致性校验（sr/mode/version/F0、multi speakers）；resume=0 移动 logs 到 `_bak_`，复制模型/.pth/索引到 `_backup_`（原路径保留）。
- [x] 真实 epoch/loss 进度与日志；无伪造阶段百分比；worker 完整日志 `logs\<exp>\timbre_training_worker.log`；打开 train.log/worker 日志。
- [x] 取消训练：Kill worker + Job Object 关闭回收进程树。
- [x] 互斥与清理：实时/推理/模型导入/训练互斥；窗口关闭调用 stopTraining。
- [x] 环境预检：见 TrainHost 预检项；导出 speaker 提前校验。
- [x] 导出：voice.onnx、content.onnx 复制、features.f32 按 `*_spkid<export_speaker>.index` 匹配；非 ASCII 索引走临时 ASCII 副本；voice.meta.json；model 自动选中。
- [x] 自动导出范围：仅 v2/40k/F0；其他规格发 `[[TF_EXPORT_SKIPPED]]` 并保留 .pth/索引；export=0 不发 EXPORT_SPEAKER。
- [x] 多 GPU 分区并发（`run_parallel()` 线程读取输出 + 统一回收）；单 GPU 路径不变。
- [x] 模型库手动导入 .pth 可选 speaker ID（0–109）。
- [x] 构建/安装清单：appFiles、Package、Setup names[] 均含训练工具；BOM；0.1.3 音高 ONNX 保留。

## 5. 明确边界（不允许误写成缺陷已修复）

1. import_voice 支持 v1/v2、32/40/48 kHz、带或不带 F0 的模型。
2. 多说话人支持动态 speaker_id，按 voice.meta.json 校验，兼容独立目录。
3. `logs\mute` 为 `ensure_mute_assets()` 自动生成的等价静音资产（非官方预置）；存在不覆盖。
4. 32k/48k/v1/F0=0 本机缺少对应预训练底模时按上游规则不使用底模从零训练；放入对应底模后自动识别。
5. 非 WAV 数据集优先使用 tools/ffmpeg/ffmpeg.exe。
7. 多 GPU 并发源码已实现，本机仅单卡，多卡硬件实测不属于本轮源码范围。
8. UVR5、模型融合、TTS 不属于训练页范围。

## 6. 验证与构建记录（本轮只做允许项）

- 本轮未新增/修改/运行 tests\ 下任何测试；未运行训练冒烟、unittest、回归或压测。
- 已执行：
  1. `python -m py_compile tools\rvc_train_worker.py tools\import_voice.py` → 退出码 0
  2. `build.ps1 -Stage All -Version 0.1.3 -OutputRoot .\release\0.1.3` → 退出码 0（编译 Native/App、Setup、Zip）
- 最终包（2026-12-22）：
  - `release\0.1.3\TimbreFacet-0.1.3-Windows-x64.zip`：335,272,785 字节；SHA256 `547445df0acd9b6e7d15b1adb8f83ad2b65280ea3435ea84471426d026a7ec7e`
  - `release\0.1.3\安装包\TimbreFacet-0.1.3-Setup-x64.exe`：443,198,976 字节；SHA256 `8ac79886a154f687216552c75c943b16f3053144c99b1d87657348cd7ac5aec9`
  - `release\0.1.3\SHA256-0.1.3.txt` 已更新。
- 包核验：15 条目；worker/import_voice 包内与源码 SHA 一致；仅包含 0.1.3 必需音高 ONNX `models/rvc/_base/rmvpe.onnx`、`fcpe.onnx`；不含 `.pth`、`.venv`、`rvc_webui`、`qa_*`、`voice.onnx`、`content.onnx`。

## 7. 待办

- 后续若恢复测试阶段，按 `tests\README.md` 重新运行各训练分支回归与最终包安装验证；真实声卡实时回放听感/驱动兼容仍需目标设备验收。

## 8. ONNX 泛化阶段（2026-12-23 已完成）

- `tools/synth_modules.py`、`vendor/mobile-rvc/synth_modules.py`：`TextEncoder(f0)`、`GeneratorNSF(f0)`、`MobileSynth(cfg,phone_dim,f0)`；支持 256/768 维与 F0/无 F0 权重键；两份 SHA256 一致（`ad50e489...e2997c`），`import_voice.py` 校验值同步。
- `tools/import_voice.py`：`import_pth` 从 `.pth` 的 version/f0/config 读取规格；动态输入 `speaker_id`（F0 图 5 输入 phone,pitch,noise,source,speaker_id；无 F0 图 3 输入 phone,noise,speaker_id）；`voice.meta.json` 写 sampleRate/featureDim/frameSamples/speakerId/speakerCount/speakerInfo/f0；v1 自动导出/校验 256 维 `content.onnx`（HuBERT layer9+final_proj，需上游源码；`ensure_v1_content`）；`import_index` 支持 256/768 维。
- `src/retrieval.hpp`：`Retrieval.load(dim)` 运行期 256/768 维、行大小 dim*4、投影 min(96,dim)。
- `src/rvc.hpp`：读 voice.meta.json；按 featDim/sampleRate/f0/frameSamples 分配；Gen 输入按 ONNX 输入名探测（兼容旧的 4 输入图与新的 5/3 输入图）；F0=0 走无 pitch/source 分支；源相位步长 hz/modelSr；SOLA tail/blend/search/alignment/输出插值按 modelSr/48k 比例泛化；speaker_id 从 meta 的 speakerId 传入。
- `src/inference084.hpp`：tail 清零适配 vector。
- C#：`EngineState.modelFeatureDim084`、`tryBindModelIndex`、`Modules.pickIndexFor`、`Offline084.localIndexOk084` 按模型 featureDim 校验 256/768 索引；`Session` 错误文案更新。
- `tools/rvc_train_worker.py`：导出策略放开到全部规格；v1 由 import_voice 自动生成 content.onnx；多说话人主目录导出所选 speaker，其余 active speaker 额外生成 `models/rvc/<exp>_s<id>/` 目录（voice.onnx/content.onnx 硬链接或复制、对应 `speakerId` meta、对应 `_spkidN.index` 的 features.f32）。
- 验证（2026-12-23）：
  - 5 个最小 `.pth` fixture（v2-40k-F0、v2-48k-F0、v2-32k-无F0、v1-40k-F0、多说话人）导出成功；ONNX Runtime 输入/输出形状分别为：v2-40k-F0 `[1,60,768]/[1,1,9600]`、v2-48k-F0 `[1,60,768]/[1,1,11520]`、v2-32k-无F0 `phone[1,60,768],noise[1,192,60],speaker_id[1]→[1,1,7680]`、v1-40k-F0 `[1,60,256]/[1,1,9600]`、多说话人 `[1,60,768]/[1,1,9600]`，动态 `speaker_id=0/1` 输出不同且有限。
  - 离线 CLI（`--rvc-offline`，走 convertClip 的 48k 分块 SOLA 实时路径）对 5 个 fixture 全部 exit 0，2s 输入输出均为 48k/96000 帧、峰值/RMS 非零；旧版 `百灵女声` 模型仍 exit 0 兼容。
- `build.ps1 -Stage All -Version 0.1.3 -OutputRoot .\release\0.1.3` 与随后 `-Stage Package` 成功；完整源码树打包后 Zip 876,439,417 字节 / SHA256 `1d31747686e1248906f63d68b70ee27db123671c74f70543ce1c1803d9300363`，Setup 1,032,365,056 字节 / SHA256 `56b9b9b6307c945084ddae0b894e7bc340d5f33505cb2d73779e563de5c78a21`；包内含上游 `webui\rvc_webui` 283 个文件（含 assets 10 个权重，MIT 81eed5e），排除 .venv/__pycache__/*.pyc/logs/TEMP/.git；源目录/免安装版/Zip/Setup 资源四处 SHA256 清单逐项一致。
- 尚未验证/边界：真实声卡的实时听感与驱动兼容未做本轮验收；多说话人通过多模型目录选择（无单目录 speaker 下拉）；v1 content.onnx 导出需本机上游 `infer/hubert.py` + `assets/hubert_base`；fixture 为随机权重，只验证结构/形状/管线，不代表音质。

A EngineState.speakerPicker, Modules, InferencePage, InferenceHost, Offline084, channel/rvc convert. --rvc-offline build/export_out/v2_40k_f0_multi build/qa_in.wav build/spN.wav --speaker N --json (absolute paths) 0/1 exit0 peak -7.82/-7.86 dB. WPF and index verification passed.
D Workbench.cs, rvc_model_tools.py merge alpha .5 + import_voice --json + --rvc-offline 2s peak -20.94 dB; extract synthetic model ckpt and info torch.load QA 40000 both. Next B C E F.
B src/python_f0.hpp + f0/rvc/channel, tools/f0_worker.py, Modules/InferencePage/App/Offline084/InferenceHost. uv pyworld torchcrepe resampy. --rvc-offline --f0 each see build/pitch6.txt. See the final numerical comparison.
C tools/separate.py MSSTBatchSeparator + Workbench. qa_in.wav soundfile 2s vocals peak .383654 instrumental .0005555. B six/6 no fallback. 
E Workbench.speechWorker/Entry --tts System.Speech. zh Huihui 3.948s .3963 en Zira 2.674s .50595 soundfile. 

F stage_runtime.py + runtime_archive.ps1. Clean C: copy without RVC_* passed torch 2.7.1+cu128 True, v1 content dim=256, pymss, Harvest & CREPE. pyvenv.cfg omits absolute home so multiprocessing resolves bundled python.exe. MP3 preprocessed 1/1. Added -X utf8 for Chinese training paths. WPF speaker_probe PASS. 
F PASS clean MP3 -> v2 40k single PM 1 epoch tf013_s2 ONNX + index. Windows train DataLoader uses main process to avoid system commit pressure. WPF cancellation tested across 3 tools, explicit cancellation state fixes Job exit code zero. 
