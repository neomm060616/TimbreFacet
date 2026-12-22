# 音棱 TimbreFacet 模型指南

## 0.1.3 离线版使用说明

完整安装优先解压 `TimbreFacet-0.1.3-Windows-x64.zip` 到可写目录，运行 `TimbreFacet.exe`。安装器单独安装主程序与上游源码。使用安装器时另将 `TimbreFacet-0.1.3-PythonRuntime-x64.zip` 解压到安装根目录，并从免安装版复制 `assets/pymss_weights`。交付件及校验清单位于 `release/0.1.3/`，准确字节数及 SHA256 见同目录的 `RELEASE-MANIFEST.md` 和 `SHA256-0.1.3.txt`。

- **实时 RVC 调参和模型推理**均可选择 Speaker。读取 voice.meta.json 的 speakerCount、speakerInfo、speakerId。单说话人禁用。离线参数为 `--speaker 0`。优先匹配 features_spkid0.f32、_s0/features.f32 或 *_spkid0.index，默认 ID 可用 features.f32。没有匹配时清除索引。切换索引会重新启动流，保留独立的实验名_sID 目录。
- **音高**支持 PM、YIN、RMVPE、FCPE、Harvest、CREPE。后两项使用 tools/f0_worker.py、pyworld 和 torchcrepe 内置 full.pth。模型加载需要时间，失败回退 PM，可查看 f0-worker.log。训练仍用 PM 或 RMVPE。
- **共享 RVC 模型库 → 模型处理**提供 merge、extract、info、inspect。选择匹配的采样率、版本及 F0，填写另存名称。融合结果写入 models/rvc 并导出 ONNX。仅加载可信来源的权重。v1 使用 256 维内容编码器，v2 使用 768 维，支持 32/40/48 kHz、带或不带 F0 和动态说话人，训练组合由上游配置决定。
- **模型库 → 人声分离**使用 pymss 的五个模型，可选单文件或目录、输出格式和 DirectML 精度。离线权重位于 assets/pymss_weights。模型文件清单见源码 docs/pymss-sha256.txt。
- **模型库 → TTS**使用 Windows System.Speech 本机已安装语音，选择语言和音色，设置语速、音高及音量后合成 WAV。缺少语音时需另行安装对应的 Windows 离线语音包。
- **训练、导入和扩展算法**优先使用 runtime/python/python.exe，运行库约 7.61 GB，包含 torch 2.7.1+cu128。tools/ffmpeg/ffmpeg.exe 用于音频编解码。webui/rvc_webui 保留 MIT 上游 81eed5e 的 283 个文件，其中 assets 有 10 个文件。新增分离权重独立存放。无需启动 Gradio 或 WebUI。


## 共享目录

```text
models/rvc/
  百灵女声/
    voice.onnx       # 实时生成器（RVC v2 / 40 kHz）
    content.onnx     # ContentVec 特征编码器
    features.f32     # 可选，768 维检索索引
```

实时变声、模型推理、模型库与训练导出共用这个目录；模型库页的「刷新」会让实时/推理页立即看到新模型，无需重开主程序。

## 获取或训练模型

- 已有兼容模型：直接把整个模型目录复制到 `models/rvc/<音色名>/`。
- 官方 RVC 模型 `.pth`（v2 / 40 kHz / 带 F0）：在「模型库」页导入 `.pth`，调用 `tools/import_voice.py` 生成 `voice.onnx`。
- 需要基座 `content.onnx` 时，把它放在 `models/rvc/_base/content.onnx` 或程序根目录；导出时会复制到新模型目录。
- `.index` 文件：在「模型库」页导入并转换为最多 4096 行的 `features.f32`（本机实时引擎的原生限制）；优先 `--sampling kmeans` 聚类抽样，失败或超限时回退 `uniform` 等距抽样，并原子写入 `features.meta.json`（sourceFile/originalRows/savedRows/dim/sampling/maxAbs/sha256/createdAt）。
- 训练/导出：在 WPF 原生「训练与索引」页选择数据集/实验名与参数并点击「开始训练」。后台 worker 用随包 Python 调度**包内完整保留的** `webui/rvc_webui/train/` 上游源码（preprocess → F0 → HuBERT → train → train_index），不启动 RVC WebUI/Gradio；需要随包 Python（torch、torchaudio、transformers、onnxruntime、onnx、faiss-cpu、numpy 等，`.venv` 不随包）以及包内 `webui/rvc_webui/assets`（hubert_base、rmvpe、pretrained_v2；10 个权重文件已随包保留）。支持 32k/40k/48k、v1/v2、F0 开/关、单/多说话人、PM/RMVPE、续训/从头备份与静音样本自动补齐；自动导出 ONNX 已支持全部规格（v1/v2、32k/40k/48k、F0/无 F0、动态 speaker_id；v1 的 256 维 content.onnx 用包内 `infer/hubert.py` + `assets/hubert_base` 生成，依赖已随包）。
- 可选 F0 权重：`rmvpe.onnx` 或 `fcpe.onnx` 放在对应模型目录或 `models/rvc/_base/`；缺失、损坏或不支持的 ONNX 输入格式时实时引擎安全回退 PM。v0.1.3 已附带两套音高权重，切换后请重新启动实时变声。
- 数据建议：10–30 分钟干净、单人、无混响语音；采样率 40 kHz/48 kHz；避免音乐、多人、削波。

## 许可和隐私

- 音色模型（`.pth`、音色 `voice.onnx`、`content.onnx`）不随发行包分发；0.1.3 发行包完整保留上游 `webui/rvc_webui` 源码（MIT commit 81eed5e）及 `assets` 权重（hubert_base、rmvpe、pretrained_v2）和两个音高 ONNX。用户自训/导入音色请自行确认声音授权和模型许可。
- `tools/import_voice.py` 使用的 MobileSynth 代码来自 mobile-rvc（MIT）；官方 RVC 训练代码来自 RVC-Project（MIT）；FCPE 来自 torchfcpe 0.0.4，RMVPE 来自本地 RVC assets。两套音高权重由 tools/export_pitch.py 导出。
- 训练、模型导入、推理与试听均由主工程 WPF 页面和本机子进程执行，不启动 RVC WebUI，不联网、不静默上传。
- 参考 RVC 上游：`RVC-Project/Retrieval-based-Voice-Conversion-WebUI`，锁定提交 `81eed5e8f68b6bed1789f682fe78cdd324495afc`（2026-08-04）。

## 常见问题

- **训练页提示找不到训练源码或 Python**：确认 `webui/rvc_webui/train/train.py` 与 `webui/rvc_webui/.venv/Scripts/python.exe` 存在，或设置 `RVC_TRAIN_SOURCE`、`RVC_IMPORT_PYTHON` / `RVC_WEBUI_PYTHON`；训练需要完整 RVC Python 依赖，模型库导入也依赖本机 Python。
- **模型不可见**：确认目录内同时有 `voice.onnx` 与 `content.onnx`，然后点击「刷新实时模型库」。
- **提示缺少 content.onnx**：在 `models/rvc/_base/content.onnx` 放一份与模型匹配的 ContentVec 编码器。
- **索引未生效**：实时引擎原生只支持最多 4096 行 768 维 float32；索引转换后重新在实时页选择模型，合法 `features.f32` 会被自动挂载并显示行数。
