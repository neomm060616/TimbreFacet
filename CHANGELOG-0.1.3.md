# TimbreFacet [0.1.3]

## 0.1.3 离线扩展

模型库新增模型处理、pymss 分离与 Windows TTS。实时调参和推理支持单目录 Speaker、Harvest 和 CREPE。完整 ZIP 含 runtime/python、tools/ffmpeg、独立分离权重及 webui/rvc_webui 上游 283 文件。安装版需另配运行库和分离权重。见 README.md 和发行目录 RELEASE-MANIFEST.md。


- 实时与离线推理支持 RMVPE、FCPE，内置两个固定 605 ms 窗口的音高模型。命令行 JSON 和界面报告实际算法。缺失或损坏时回退 PM。
- DirectML 自动选择专用显存较大的硬件适配器，自动模式初始化失败后重试 CPU。音高网络在 CPU 运行，与 GPU 内容编码并行。
- 极速预设使用 70 ms GPU 分块。均衡模式使用 90 ms。分块大小不等于端到端延迟。若出现欠载，请增大分块或额外缓冲。
- 实时电平区域显示计算后端、实际音高算法、分块、排队、超时块和欠载次数。恢复输出时淡入，减少突变。
- 首次启动优先复制 0.1.2 配置。完整 ZIP 包含离线环境。
- 仍需自行提供兼容的 voice.onnx 和 content.onnx。长时间稳定性、监听听感和不同声卡兼容性需在目标设备验收。
- 原生「训练与索引」页补齐上游 WebUI 训练输入规格：单/多说话人（目录扫描或清单行编辑）、32k/40k/48k、v1/v2、F0 开/关、PM/RMVPE；训练参数含 epoch/batch/save_every、-l/-c/-sw、GPU 列表、预处理 n_p/per、预训练 G/D 自动/覆盖、索引 CPU/模式；支持续训/从头训练备份、静音样本自动补齐、环境预检、真实 epoch/loss 进度、日志与取消。
- 训练成功自动建索引并导出 voice.onnx/content.onnx/features.f32（自动导出已支持 v1/v2、32k/40k/48k、F0/无 F0；多说话人默认导出最小 speaker id，并为其余 speaker 生成 `<exp>_s<id>` 模型目录；voice.meta.json 记录 speakerId/Count/Info）。
- 发行包完整保留上游 `webui/rvc_webui` 源码树（MIT commit 81eed5e，283 个文件，含 assets 10 个权重文件；排除 .venv/__pycache__/logs/TEMP/.git/*.pyc）并随 Zip/Setup 分发；ONNX 导出/原生引擎已泛化到 v1/v2、32k/40k/48k、F0/无 F0、动态 speaker_id；多说话人主目录 + `<exp>_s<id>` 模型目录；v1 自动生成 256 维 content.onnx。
