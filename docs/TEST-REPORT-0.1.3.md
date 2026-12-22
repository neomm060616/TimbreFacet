# TimbreFacet 0.1.3 本地发布验收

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



## 交付范围

构建目录为 源码\release\0.1.3。安装版、主程序和核心 DLL 的文件版本均为 0.1.3.0。以该目录下 SHA256-0.1.3.txt 为准。上一级 release\免安装版 属于带本地音色的开发测试目录，请勿将它作为公开分发包。

安装程序在隔离目录调用自身 extract 方法，分别完成首次解压和覆盖升级解压。ZIP、安装程序和免安装目录的 15 个有效载荷逐个比对 SHA-256 一致，四项发布校验和已复算。未更改当前用户安装记录，未执行开始菜单、注册表写入或卸载。软件随附 RMVPE、FCPE，不含个人音色及内容编码器。使用时需要兼容的 voice.onnx 与 content.onnx。

## 音高和推理

- 从 webui/rvc_webui/assets/rmvpe/rmvpe.pt 和本地 torchfcpe 0.0.4 随附的 fcpe_c_v001.pt 导出，使用 tools/export_pitch.py。权重摘要见 docs/pitch-sha256.txt。两者输入均为 16 kHz 单声道 9680 个样本，输出 60 帧 Hz。使用 PyTorch 2.7.1、ONNX opset 17。
- 110、220、440 Hz 谐波输入，RMVPE 中位数分别为 109.59、219.43、439.68 Hz，FCPE 为 110.01、219.98、439.71 Hz。导出图与对应 PyTorch 封装在这些样本上逐帧最大差值低于 0.001 Hz。单独用纯正弦 110 Hz 时 RMVPE 曾判为无声，不能据此推断对所有音源均准确。
- 使用发布版 EXE 和外部音色目录，对 qa_dataset/speech60.wav 前 6 秒执行 PM、YIN、RMVPE、FCPE。四次 JSON 均为请求算法，未回退、无削波，输出 48 kHz PCM16，文件哈希各异。损坏 RMVPE 权重时回退 PM，JSON 正确标记。
- DirectML 自动选择 RTX 4060 Laptop GPU。音高神经网络在 CPU 上执行，与 GPU 内容编码并行。自动模式下 GPU 初始化失败会尝试 CPU。未模拟驱动崩溃或热拔插，不提供 CUDA 推理后端。
- 发布版 DLL 在同一 CPU 进程中交替加载两种不同音色，PM/YIN 各 50 次，100 次均输出有限且非零样本，共 182.07 秒。该测试仅验证重复加载与短片段转换，不涵盖 GUI 热切换或显存泄漏。
- RMVPE 110 ms 分块通过实际推理子进程回放 60 秒，与 CPU 模型切换压测部分重叠。546 块平均 80.05 ms，最大 139.00 ms，超时 3 块。

## 实时设备

采集由 WASAPI 驱动，关闭监听、外发和录音，仅记录指标。分块长度、推理耗时与用户实际听到的往返延迟不同。未做扬声器回环测量或主观听感验收。

- USB Audio Device 的麦克风以宿主和进程内两种方式打开均无数据帧，分别出现故障码 1 和 9。此设备未通过。
- Realtek 麦克风使用 FCPE。优化前 120.7 秒、1316 块，欠载 2 次。调整缓冲、并行编码和恢复淡入后，90 ms 分块连续 180.2 秒、1978 块，零欠载、零超时、零故障。每秒抽样的最近一块推理耗时均值为 36.03 ms。推荐优先使用均衡模式。
- 70 ms 分块无额外缓冲，60.4 秒、830 块，1 次欠载，恢复后继续处理，零超时、零故障。

- 70 ms 分块增加 20 ms 额外缓冲，75.5 秒、1043 块，出现 1 个超时块，零欠载、零故障。

## 回归记录

- tools/check_sync.ps1 通过。Python unittest 共 12 项，宿主协议 7 项，原生数学测试通过。
- tests/regression013.ps1 七组通过，包含共享目录过滤、自动索引、0.1.2/0.1.0 配置迁移、51 步保护和自愈、WPF 单次推理、损坏权重回退、离线 CLI。测试在开发目录内使用独立配置，未运行全量重新训练。
- tests/test_pitch013.ps1 验证发布包四种算法。tests/verify_package.ps1 检查解压、完整性与版本。tests/live_probe.ps1 可指定设备编号、分块、预留缓冲和时长。tests/stream_soak.ps1 通过真实 IPC 进行定时语音回放。
- 原始记录保存在 build 下的 regression-final.log、verify-final.log、pitch013.log、switch.log、realtek-final.log、realtek-70.log、soak-rmvpe.log 等文件。编译存在已有 C# 未使用字段警告。两套音高模型随本地交付包提供，未单独核验权重对外再分发许可。

## 长稳测试范围

tests/long_run013.ps1 使用经过哈希验证的安装解压副本和本地语音，每 90 ms 送入一块，持续 8 小时，记录 2 小时与 8 小时检查点。实测进度见 docs/STREAM-8H-0.1.3.md 与 build/stream-8h.log。没有结束记录时不能视为通过。该项仅覆盖实时推理进程和 IPC，未进行 8 小时麦克风采集。


## 8 小时实测结论

第一轮于 06:18 发生 Windows 空闲睡眠，最后完整记录为 2940 秒，随后出现 bridge fault 8。原始日志为 build/stream-sleep-interrupted.log。该轮中断，未合并进复测时长。仅修改测试程序，在接通电源时请求系统保持运行。未改 Windows 电源计划，未更换交付程序。

复测从 2026-12-22 08:13 至 16:13，使用 FCPE、DirectML 和 90 ms 分块，推理子进程连续运行 8 小时，无重启。统计包括跨进程往返开销。

| 检查点 | 累计块 | 均值 | 最大值 | 超过 90 ms | 子进程工作集 |
|---|---:|---:|---:|---:|---:|
| 2 小时 | 80,001 | 32.93 ms | 165.10 ms | 41 | 170.4 MiB |
| 8 小时 | 320,001 | 32.78 ms | 177.30 ms | 46 | 190.9 MiB |

8 小时累计超时率为 0.0144%。超时块不直接代表播放欠载。没有以麦克风连续采集 8 小时，也未测量端到端延迟。工作集变化不足以排除显存或内存泄漏。长稳进程已退出，临时唤醒请求随进程释放。

## 训练流水线补齐验收（2026-12-22）

- 实现：`src/TrainHost.cs`、`src/TrainPage.cs`、`tools/rvc_train_worker.py`、`tools/import_voice.py`（新增 `--speaker-id` 与 `voice.meta.json`）；上游 `webui/rvc_webui/train/` 算法未改；WPF 原生页面通过随包 Python 调度 `train/` 源码，不启动 RVC WebUI/Gradio。
- 输入规格：单/多说话人；32k/40k/48k；v1/v2；if_f0 开/关；PM/RMVPE；预处理 n_p/per；预训练 G/D 自动/覆盖；索引 CPU/模式；静音样本自动补齐；清单目录扫描或行编辑；续训/从头训练备份；环境预检；真实 epoch/loss 进度；取消。
- WPF 页面真实执行（`tests\test_native_training.ps1`，数据集 `qa_dataset/speech60.wav` 与 `qa_multi`）：
  - 40k/v2/F0=1/单说话人/PM（`qa_wpf_full`）：PASS，进度 100，导出 `voice.onnx`、`content.onnx`、`features.f32`、`features.meta.json`、`voice.meta.json`（speakerId=0，speakerCount=109）。
  - 48k/v2/F0=1/PM（`qa_wpf_48`）：PASS，训练并建索引成功；ONNX 按限制跳过（保留 .pth，原因明确显示）。
  - 32k/v2/F0=0/PM（`qa_wpf_32nof0`）：PASS，无 F0 filelist 三段格式；ONNX 按限制跳过。
  - 多说话人/40k/v2/F0=1/PM（`qa_wpf_multi`/`qa_wpf_multi2`，alice_0_1 + bob_1_1）：PASS，manifest speakers=2、spk_embed_dim=110、speaker_info 正确，导出 speakerId=0、speakerCount=110；多说话人索引按 speaker 分别生成 `*_spkid0.index`/`*_spkid1.index`，worker 导出 `features.f32` 时选择与导出 speaker 匹配的 `spkid0` 索引（worker 日志 `[[TF_INDEX_FILE]] ..._spkid0.index`）。
  - 从头训练（`qa_wpf_full -Resume 0`）：旧日志移动为 `logs/qa_wpf_full_bak_*`，旧 `.pth`/索引/模型目录移动为 `models/rvc/_backup_*`，随后重训并导出 PASS。
- worker 直接实测：v1/40k/F0=1/PM 训练+索引成功（feature shape (1893,256)，保留 .pth、跳过 ONNX）；续训 `-Resume 1, epochs=2` 加载 `G_13.pth (epoch 1)` 后到 `Epoch: 2` PASS；`--build-manifest-only` 目录扫描与 `--rows-file` 行编辑生成 manifest PASS；用已有 manifest 训练 PASS；取消测试 `tests\train_cancel_probe.cs` 在出现 `Training epoch` 后停止，`busy=False stage=已取消` 且无残留 `python.exe`（qa_cancel）PASS。
- 增量回归：check_sync OK（VERSION=0.1.3）；Python unittest 12 tests OK；host_protocol 7/7 PASS；protect 51 步 PASS；base_filter PASS；config_migration PASS（修正测试读取 UTF-8 种子与 BOM）；rvc_math PASS；offline_cli PASS；f0_fallback PASS；native inference（`qa_wpf_full` 模型，F0 PM，48k）PASS；打包 `-Stage All -Version 0.1.3 -OutputRoot .\release\0.1.3` 成功。
- 打包核验：zip 15 条目，包含 `tools/rvc_train_worker.py`，含 0.1.3 随包音高权重 `models/rvc/_base/rmvpe.onnx`、`fcpe.onnx`；不含 `.pth`、`.venv`、`rvc_webui`、训练数据/日志、`content.onnx`、`voice.onnx`。安装包清单（Setup.cs）与 build.ps1 `$files` 已含 worker。
- 残余限制：`tools/import_voice.py` 只支持 v2/40k/F0 导出 ONNX，其他训练规格保留 `.pth` 并跳过导出；多说话人 ONNX 只导出所选一个 speaker（默认最小 speaker id，`voice.meta.json` 记录信息）；静音样本为自动生成的等价静音资产（非官方预置 logs/mute）；32k/48k/v1/非 F0 底模本机缺失，按上游规则不使用底模从零训练（本次冒烟已如此通过）；非 WAV 数据集需要 PATH 中有 ffmpeg.exe；训练依赖随包 Python 与上游训练源码，不随发行包分发；UVR5/模型合并/TTS 不在本次训练页范围。

### 审计补强（2026-12-22 晚，最终包）

- 互斥与生命周期：`App.toggle()` 训练中禁止启动实时；`InferenceHost.startInference()` 训练/导入中禁止推理；`ModelImportHost.importPthModel()/importIndexModel()` 训练中禁止导入；`Entry.Closing` 调用 `stopTraining()`（先于未登录 early-return）。
- 导出说话人合法性：worker 在训练前与导出前校验显式 speaker（单说话人必须等于 trainSpkId；多说话人必须在 manifest 内）；只有真实导出且规格支持时才发送 `[[TF_EXPORT_SPEAKER]]`；关闭导出/不支持规格时不会显示导出说话人；`import_voice.py --speaker-id` + `voice.meta.json` 保持。
- 续训一致性：`validate_resume_compat()` 检查已有 config 的采样率、单/多说话人、v1/v2 特征目录、F0 目录；多说话人还比较 speakers 集合；不一致拒绝续训并提示改实验名/从头训练。Python 直接验证：匹配通过，32k/v1/no-F0/multi 四种不一致全部拒绝。
- 从头训练备份：旧 logs 移动到 `_bak_`；旧 `.pth`/索引/模型目录改为复制到 `models/rvc/_backup_*`，原路径在训练期间保持可用，避免失败后当前模型失效。
- 预检补齐：Python 包检查加入 torchaudio/numpy/librosa/transformers；开启导出时检查 onnxruntime/onnx；HuBERT 检查 `pytorch_model.bin`；显式导出 speaker 合法性提前预检；已有 manifest entries 的非 WAV 也检查 ffmpeg；清单行明确必须是音频文件夹路径。
- 多 GPU：RMVPE/HuBERT 多设备分区改为 `run_parallel()` 并发（线程读取输出、统一回收）；单 GPU 默认路径已通过 `qa_audit` 训练复测。本机仅单卡，多卡硬件未实测。
- 模型库手动导入 `.pth` 新增说话人 ID 对话框（0–109），传 `--speaker-id`；训练页参数区训练中整体禁用。
- 复测：`qa_audit`（40k/v2/F0=1/单说话人/PM）WPF 训练→worker→train→索引→导出 PASS：`busy=False stage=训练完成 · 导出说话人 ID 0 progress=100 error=`；`py_compile` OK；C# `-Stage App`/`-Stage All` 编译成功。最终 Zip 15 条目，无 `.pth`/`.venv`/`rvc_webui`/`qa_*`/`voice.onnx`/`content.onnx`；`tools/rvc_train_worker.py` 与 `tools/import_voice.py` 包内与源码 SHA 一致并含 `validate_resume_compat`。
