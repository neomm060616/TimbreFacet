# 音棱 TimbreFacet 模型指南

## 共享目录

```text
models/rvc/
  百灵女声/
    voice.onnx       # 实时生成器（RVC v2 / 40 kHz）
    content.onnx     # ContentVec 特征编码器
    features.f32     # 可选，768 维检索索引
```

实时变声与 RVC WebUI 工作台共用这个目录；工作台里的「刷新实时模型库」会让实时页立即看到新模型，无需重开主程序。

## 获取或训练模型

- 已有兼容模型：直接把整个模型目录复制到 `models/rvc/<音色名>/`。
- 官方 RVC 模型 `.pth`（v2 / 40 kHz / 带 F0）：在 WebUI 工作台「导入 .pth 并导出 ONNX」输入本地路径与模型名，调用 `tools/import_voice.py` 生成 `voice.onnx`。
- 需要基座 `content.onnx` 时，把它放在 `models/rvc/_base/content.onnx` 或程序根目录；导出时会复制到新模型目录。
- `.index` 文件：在 WebUI 工作台导入并转换为最多 4096 行的 `features.f32`（本机实时引擎的原生限制）；优先 `--sampling kmeans` 聚类抽样，失败或超限时回退 `uniform` 等距抽样，并原子写入 `features.meta.json`（sourceFile/originalRows/savedRows/dim/sampling/maxAbs/sha256/createdAt）。
- 训练：官方 RVC WebUI 后端优先探测 `webui/rvc_webui/`，兼容回退到 `webui/`；需要独立 Python 环境（至少包含 PyTorch、torchaudio、onnxruntime、onnx、faiss-cpu、librosa 等 RVC 依赖）与官方 `assets/hubert_base`、`assets/rmvpe`、`assets/pretrained_v2`。工作台「训练」页会异步调用官方 `train/preprocess.py`、`train/dataset/extract_*.py`、`train/train.py`、`train/train_index.py`，完成后可自动导出 `.pth` 到共享模型目录。
- 可选 F0 权重：`rmvpe.onnx` 或 `fcpe.onnx` 放在对应模型目录或 `models/rvc/_base/`；缺失、损坏或不支持的 ONNX 输入格式时实时引擎安全回退 PM。v0.1.2 提供实验性音频输入 F0 runner；真实 RMVPE/FCPE 权重的推理与听感仍需实测。
- 数据建议：10–30 分钟干净、单人、无混响语音；采样率 40 kHz/48 kHz；避免音乐、多人、削波。

## 许可和隐私

- 权重不随本仓库或发行包分发；请自行确认声音授权和模型许可。
- `tools/import_voice.py` 使用的 MobileSynth 代码来自 mobile-rvc（MIT）；官方 RVC 训练代码来自 RVC-Project（MIT）；模型权重的不分发。
- WebUI 默认仅绑定 `127.0.0.1`，不联网、不静默上传；训练和试听均在本机执行。
- 参考 RVC 上游：`RVC-Project/Retrieval-based-Voice-Conversion-WebUI`，锁定提交 `81eed5e8f68b6bed1789f682fe78cdd324495afc`（2026-08-04）。

## 常见问题

- **WebUI 无法启动**：确认 `webui/.venv/Scripts/python.exe`、`webui/runtime/python.exe` 或 `PATH` 中存在 Python；工作台只需要标准库即可运行，模型训练/导出才需要完整 RVC 依赖。
- **模型不可见**：确认目录内同时有 `voice.onnx` 与 `content.onnx`，然后点击「刷新实时模型库」。
- **提示缺少 content.onnx**：在 `models/rvc/_base/content.onnx` 放一份与模型匹配的 ContentVec 编码器。
- **索引未生效**：实时引擎原生只支持最多 4096 行 768 维 float32；索引转换后重新在实时页选择模型，合法 `features.f32` 会被自动挂载并显示行数。
