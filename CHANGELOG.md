# 音棱 TimbreFacet 更新日志

## [0.1.0] - 2026-12-19

### 独立拆分与三模块融合首发

> 自 VoxMorph 0.9.2 拆分独立，聚焦「RVC 实时变声 + Voicemeeter 路由 + RVC WebUI 工作台」。

### 新增 (Added)

- **独立产品身份与并存隔离**：全量重命名为「音棱 TimbreFacet」，使用独立 Mutex (`Local\TimbreFacetDesktop01`)、数据与缓存目录 (`LocalAppData\TimbreFacet\0.1.0`)、文档目录 (`Documents\TimbreFacet\0.1.0`)，可与 VoxMorph 0.9.x 安全并存。
- **RVC WebUI 融合工作台**：按需拉起独立 Python 子进程（默认仅绑定 `127.0.0.1` 动态端口，不常驻），集成共享模型目录 `models/rvc/` 刷新、`.pth → voice.onnx` 导出、`.index → features.f32`、离线试听与训练/索引入口；主程序或强杀退出时由 Windows Job Object 回收子进程树。
- **显存互斥与生命周期保护**：实时上麦与 WebUI 切换前执行显存回收确认。
- **上游功能对标补齐**：对照 GitHub RVC WebUI + RVC 实时模块与本机 Voicemeeter 建立功能对标矩阵（`docs/PARITY-RVC-VOICEMEETER.md`）；缺失功能优先移植，无法直接移植的按 3.6 逆向重建流程补齐；只与上游对齐，不做上限外优化。

### 保留与改善 (Changed)

- 沿用并加固 RVC 实时推理链路（ORT + DirectML）、隔离音频宿主、五路内置调音台与 `VoicemeeterRemote64.dll` 动态联动。
- 修正音频子进程硬编码宿主 EXE 名称；未安装 Voicemeeter 时自动友好降级。
- 保留游客直接启动与可选本地账密（无设备绑定、无 IP/地区锁定、无验证码）。

### 移除 (Removed)

- 剥离应用 1（DSP Match / Match90 / World 离线匹配链路，另行维护）。
- 剥离应用 3（MeanVC2 / Qwen3-TTS 配音复刻与相关大模型脚本，另行维护）。
- 移除 AI 人声提取弹窗与 VocalExtract 资源列表。

### 已知限制与说明 (Notes)

- 本仓库与发行包**不含** RVC 模型权重（`.pth` / `.index` / `.onnx` / `.f32`）、Python `venv`、个人档案与 Voicemeeter 官方安装器。
- 本机未检测到物理麦克风时，RVC 实时启动属于环境受限项；离线试听、WebUI 与调音台仍可用。
- 训练/建索引需要用户另行准备官方 RVC Python 环境与 assets 权重；本机未安装时工作台显示明确提示并保持其余功能可用。
- 物理麦克风实测延迟、真人盲听与特定显卡兼容状态请以本次构建附带的验收报告为准。
