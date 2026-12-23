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
