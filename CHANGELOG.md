# 音棱 TimbreFacet 更新日志



## [0.1.1] - 2026-12-19

> 基于 v0.1.0 的工程收敛与能力补齐版本。聚焦 WebUI 异步化、离线试听参数化、实时 RVC 参数缺口闭环（`protect` / 检索半径 / F0 算法框架）、配置平滑迁移与自动化回归。
> - 上游参考：`RVC-Project/Retrieval-based-Voice-Conversion-WebUI` (`81eed5e8f68b6bed1789f682fe78cdd324495afc`)

### 新增 (Added)

- **RVC 实时参数补齐（`Mix.k` 26 → 29 槽位，向后兼容）**：
  - 新增清辅音保护 `protect`（`k[26]`，0.00–0.50，默认 0.50 保持原行为不变）。
  - 新增独立检索半径 `indexRadius`（`k[27]`，0=不限；1..1000 映射余弦距离阈值 0.05..1.00，超距回退原始特征）。
  - 扩展 `k[21]` 音高算法枚举支持 `0=PM / 1=YIN / 2=RMVPE / 3=FCPE`；缺权重时安全回退 PM 并记录日志（RMVPE/FCPE ONNX 推理待权重适配，见已知限制）。
  - 新增原生 `configureV2` 接口与 `Offline084` IPC `0x564D8402`（保留旧 `configure` 与 `0x564D8401` 兼容）。
- **WebUI 异步任务引擎与分项诊断**：
  - 正式启用 `JOBS` 线程池，`/api/train`、`/api/train_index` 异步返回 jobId；新增 `GET /api/jobs`、`GET /api/jobs/<id>`、`POST /api/jobs/<id>/cancel`（取消时终止子进程树）。
  - `/api/status` 返回 Python/CUDA/PyTorch/faiss/onnx/onnxruntime/hubert_base/rmvpe/pretrained_v2 分项诊断与 `rvcBackendDir`。
  - `resolve_rvc_backend()` 优先 `webui/rvc_webui/`，兼容回退 `webui/`；训练透传 CUDA 设备并支持完成后自动导出 `.pth` 到共享模型目录。
- **索引导入与自动化测试**：
  - `tools/import_voice.py` 支持 `.index → features.f32` 的 `--sampling kmeans|uniform`，原子写入 `features.meta.json`，结构化退出码 10/11/12/13。
  - 新增 `tools/check_sync.ps1`、`tests/test_workbench.py`、`tests/test_config_migration.ps1`、`tests/test_offline_cli.ps1`、`tests/test_webui_host_fallback.ps1`、`tests/test_rvc_math.cpp`。
- **版本单一真源**：根目录 `VERSION` 文件由 `build.ps1` 注入 `BuildInfo`（EXE/Setup/窗口标题/托盘提示统一 0.1.1）。

### 变更 (Changed)

- WebUI Host 严格探活：必须 HTTP 200 且 JSON `ok=true`、`app=TimbreFacet`；假端口自动跳过。
- WebUI 日志落盘 `%LOCALAPPDATA%\TimbreFacet\0.1.1\<Profile>\webui.log`（2 MB 轮转），新增复制/清空/打开日志与环境诊断。
- 离线试听默认音高从 +4 修正为 **0**；新增 `--pitch/--formant/--index/--index-rate/--protect/--rms/--f0/--chunk/--json`，兼容旧 5 参数调用。
- 共享模型切换/默认加载/目录选择时自动校验并绑定合法 `features.f32`。
- `Scenes.cs` 的 `@VCTK-40k` 迁移为 `@SHARED`（自动匹配共享模型库首个就绪模型）；DSP 明示为“基础调音（免模型旁路）”。
- 数据目录升级为 `LocalAppData\TimbreFacet\0.1.1`；首次启动从 0.1.0 **只读复制** `preferences.json` 并记录 events.log，不删除原件。

### 修复 (Fixed)

- 修复 `WebUiHost.cs` 缺少 `webui/` 时 WorkingDirectory 指向不存在目录导致 Win32Exception（DEF-01）。
- 修复 `webUiHealthy()` 仅判断响应非空导致假端口误判（DEF-02）。
- 修复 `stopWebUi()` 未确认端口释放/显存冷却（DEF-03）。
- 修复 WebUiHost 未读取 `RVC_WEBUI_PYTHON`、未过滤 WindowsApps Store 占位 Python（DEF-04）。
- 修复切换共享模型强制清空索引（DEF-05）。
- 修复离线试听强制 +4 半音与写死空索引（DEF-06）。
- 修复 WebUI 同步阻塞 86400s、JOBS 未启用（DEF-07）。
- 修复目录契约冲突与训练硬编码 cpu（DEF-08）。
- 修复 `External.cs` 仍读 `TimbreFacetOffline084`（DEF-09）。
- 修复 `Setup.cs` 旧卸载键、硬编码 0.1.0、错误 1.9 GB 空间提示（DEF-10）。
- 修复 `App.cs` “音灵”错别字、titles[0/3] 重复与托盘硬编码版本（DEF-11）。
- 修复产品名称/路径/窗口标题/安装器版本残留。

### 安全 (Security)

- WebUI 新增 Host 头防 DNS Rebinding 与 POST Origin 同源校验。
- `/temp/` 使用 `os.path.commonpath` 与严格 `.wav` 文件名校验；启动及试听前执行 `cleanup_temp(max_age_hours=24, max_total_mb=500)`。
- 训练/导出子进程使用 `CREATE_NEW_PROCESS_GROUP`，取消时终止进程树；最多保留 50 条已完成任务。
- 保持游客直启、本地账密可选、无遥测、无权重/venv/凭据打包。

### 升级说明 (Upgrade Notes)

- 首次启动 v0.1.1 时自动从 0.1.0 只读复制配置；`k[0..25]` 原值保持不变，缺失槽位补 `[50, 0, 0]`。
- 推荐使用 0.1.1 新建的 `%LOCALAPPDATA%\TimbreFacet\0.1.1` 数据目录；0.1.0 原件与录音保留。
- OAuth/云盘授权、模型权重、Voicemeeter 官方组件不随包分发。

### 验收汇总 (Verification Summary)

- 详细 PASS/Partial/Pending 结果与命令见随包 `TEST-REPORT.md`（T-01 ~ T-24）。
- 硬件/环境缺失项（物理麦克风、Voicemeeter、官方 RVC Python 环境/assets、faiss）诚实标 Pending/Partial，不伪造 PASS。

### 校验摘要 (Checksums)

- 完整 SHA256 清单见随包 `SHA256-0.1.1.txt` 与 `SOURCE-MANIFEST.sha256`；GitHub Release 与 Google Drive 归档使用同一组文件。

### 已知限制 (Known Limitations)

- 本机无可用物理麦克风与 Voicemeeter 官方 Remote DLL；实时上麦与 VM 联动复测需用户环境。
- 本机无官方 RVC Python 环境/assets；真实训练与索引转换需用户挂载后复测。
- RMVPE/FCPE 尚未接入真实 ONNX 推理；当前缺权重时回退 PM，已在 UI/日志明确标记。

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
