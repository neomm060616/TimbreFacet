# TimbreFacet 更新日志

## [0.1.4] — 2026-12-27（rc.2）

- 修复提交 e5277ce..8a978b4：Setup 受管载荷校验/可恢复迁移、数据集副本源树外计划与链接穿越拒绝、任务历史筛选清理、版本化 CHANGELOG 校验、音色库共享资产保护、训练索引绑定 voice graph 与共享导出替换、生产 IPC 回放测试、分析 scope 全样本与时间顺序 FFT/F0、裁切控件/撤销/急停窗口修复。
- 音频调度：MMCSS `Audio` 任务（`AudioTask014`）；Python F0 `--notify-event` 自动复位事件与管道写入字节检查；GPU 上 Python F0 与 encoder 并行；健康 Python F0 子进程 800 ms 关闭宽限。
- 打包：拒绝覆盖已发布 OutputRoot；`TF_REUSE_PACKS014` 只读复用 Runtime/Weights 归档与硬链接；`TF_WINDOWS_ARCHIVE_DIR014` 跨卷存放完整 ZIP 并建符号链接；`SHA256-0.1.4.txt` 覆盖全部归档/内嵌文件/分离权重；`stage_runtime.py` 不改写硬链接配置；`installer_catalog014.py` 完整集合/名称/链接校验与原子写入。
- 许可与文档：新增 GPLv3 全文与 `docs\RC2-LICENSE-AUDIT.md` 并并入 LICENSE.txt；README/CHANGELOG/矩阵/测试报告/性能/迁移/已知问题/UI 设计更新；新增 `docs\RC2-PROGRESS.md` 与 rc.2 实测截图。
- 实测：应用与打包构建 exit 0；check_sync、host_protocol 7/7、rvc_math、unittest 14、ui014/studio014/analysis014/train014/library014/task014/creator014（101 PASS）/setup014/dataset014/history014/library_safety014/scope014/alias014/desktop014/offline_cli/f0_fallback/protect/auto_index/base_filter/native_inference 全部通过；IPC FCPE 20 s/90 ms 与 CREPE 20 s/140 ms 通过，Harvest 140 ms/90 ms 吞吐失败（exit 8/18）；完整 Setup 静默安装、真实训练与长稳未在 rc.2 重跑。详见 `docs\TEST-REPORT-0.1.4.md` 第 5 节与 `docs\KNOWN-ISSUES-0.1.4.md` 第 5 节。

## [0.1.4] — 2026-12-24（rc.1）

- 离线发布升级：完整免安装 ZIP 含 runtime\python、assets、webui\rvc_webui 完整 283 源文件+10 assets、ffmpeg、pymss 5 ckpt+4 yaml、_base、全部工具与 rc.1 文档；新增分离权重 ZIP；Setup 自动校验 SHA256 并解压 PythonRuntime 与分离权重到安装目录（Setup 同目录或上级目录本地资源包），部署清单卸载清理，`/currentUser` 静默安装；`build.ps1` 保持 UTF-8 BOM 与显式 appFiles 清单。
- 代码审计修复：释放旧播放器/定时器；任务面板不再误重扫设备；任务历史日志截尾；批量推理失败/取消摘要重算；批量中禁用开始推理与 Speaker；TTS 分段实时刷新/TXT 编码探测/空路径报错；共享模式说明准确化；extract 输入类型明确提示；移除开发工具硬编码路径。
- 测试与文档：新增 task014 / config014 / perf 探针与 `_portable.ps1`；全量回归、真实训练/模型工具/五分离模型/实时 FCPE 30 秒/creator 全链路；新增 FEATURE-MATRIX、KNOWN-ISSUES、UI-DESIGN、TEST-REPORT、PERFORMANCE、MIGRATION 与 RELEASE-MANIFEST/SHA256 文档。真实结果与未实测边界见 `docs\TEST-REPORT-0.1.4.md`、`docs\KNOWN-ISSUES-0.1.4.md`。

## [0.1.4] — 2026-12-24（alpha.6）

第六阶段音频创作工具全面升级：

- 统一任务管理：等待/运行/成功/失败/已取消、日志、取消/重试、结果路径与历史；训练/推理/人声分离/TTS/模型工具接入；实时变声运行时拒绝高负载任务，单实例高负载互斥；实时页底部任务面板。
- 原生 WPF 播放器 `AudioPlayer014`：MediaPlayer 播放/暂停/停止/定位/音量/循环、真实样本波形、拖动区间、A/B 两路、打开目录。
- 音频变声页：原声/结果双轨播放器；默认独立离线参数副本不写 `conf.ai` 并可显式共享；参数预设；索引/ Speaker；批量队列、命名规则、真实耗时、逐项状态、失败重试与取消。
- 人声分离独立页：五种真实模型 label、三轨波形试听与静音/独奏/音量、模型资源说明、分轨/全部导出、送入音频变声、训练数据集副本隔离复制、统一任务取消。
- TTS 新页：真实 SAPI 语音/语言列表、文本/TXT/统计、语速/音高/音量、WAV 生成与历史/导出、按行或标点分段合成合并及分段导出、可选 SAPI→RVC 原生推理工作流。
- Workspace 第 9/10/11 页切换为新页面并保留模型工具 process_ckpt 后端；新增 `docs/ALPHA6-PROGRESS.md`、`tests/creator014_probe.cs`、`tests/creator014.ps1`；真实测试结果与边界见阶段报告。

## [0.1.4] — 2026-12-24（alpha.5）

第五阶段训练工作台及模型工具重构：

- 训练工作台新增项目列表/配置保存导入导出、继续/从头训练入口、八步流程状态、只读数据集摘要、真实训练监控与 Loss 曲线、日志暂停/复制/导出/错误筛选；保留原训练参数与 worker 执行路径。
- 模型工具四区域拆分尚未完全落地，现有 `workbenchPage014("模型处理")` 仍保留原 process_ckpt 后端下拉入口，详见 `docs/ALPHA5-PROGRESS.md`。

## [0.1.4] — 2026-12-24（alpha.4）

第四阶段实时音频分析与可视化工作台：

- 基于原生 scope 真实输入/输出缓冲区的实时波形、FFT 频谱、声谱图、Peak/RMS/削波、输入/输出 F0 估计；支持简洁/专业视图、暂停、15/30/60 FPS、关闭可视化、FFT 点数/窗函数/平滑/缩放/颜色配置。
- 分析仅在 UI 定时器拉取有界 ring 数据并计算，音频线程不调用 WPF；未接实时设备时显示等待数据，不伪造波形。详细边界见 `docs/ALPHA4-PROGRESS.md`。

## [0.1.4] — 2026-12-24（alpha.3）

第三阶段音色库及模型资产管理系统重构：

- 原生音色库页：搜索、排序、筛选、卡片/列表视图、全部/收藏/最近使用/最近导入/自定义分类/异常模型；右侧模型详情、标签、封面、诊断、重复模型提示与试听。
- 真实读取 voice.meta.json 元数据（版本、采样率、特征维度、F0、说话人数量/索引状态）；支持本机封面、自定义名称、分类/标签/收藏持久化。
- 导入目录/.pth/.index 与模型工具入口保留；从库移除默认仅管理记录，物理删除检测硬链接并二次确认；多说话人可选择 speaker 并联动索引，支持应用到实时/离线推理。

## [0.1.4] — 2026-12-24（alpha.2）

第二阶段实时变声首页与专业调音系统升级：

- 实时变声首页提供简洁、标准、专家三种显示模式；标准模式整合音色大卡片、说话人选择、收藏/上一个/下一个、参数预设、真实电平与处理耗时、底部固定启停/静音/监听/录音/外发/急停控制。
- 三级参数系统：基础（音高/输入输出音量/共振峰/降噪）、进阶（六种 F0/检索比例/保护/响度/索引/说话人/效果器）、专家（分块/缓冲/SOLA/交叉淡化/后端等）；新增参数锁定与撤销/重做。
- 预设支持另存、重命名、复制、删除、导入、导出、模型绑定、收藏与 A/B 切换；保留专业调音台原有通道/总线/路由/效果/场景功能。
- 详细参数注册表见 `docs/ALPHA2-PARAMETERS.md`，阶段报告与截图见 `docs/ALPHA2-PROGRESS.md`、`docs/alpha2/screenshots/`。

## [0.1.4] — 2026-12-24（alpha.1）

第一阶段全局 UI 框架及视觉系统重构：

- 原生 WPF 专业工作站布局：可折叠图标导航、顶部真实状态栏、主工作区、右侧高级参数检查面板、底部任务与状态提示。
- 导航整合为核心功能（实时变声、专业调音台、音色库）、音频创作（音频变声、文本转语音、人声分离）、模型开发（模型训练、模型工具）、系统（设置中心）；旧快速工作台、RVC 参数、偏好与诊断均保留原功能入口。
- 蓝白、深色、渐变紫三套内置主题；保留旧自定义主题导入、导出、编辑兼容；页面缓存、滑杆不重建页面、主题实时切换与持久化、可选动画。
- 响应式布局与 1290/1366/1920/2560/3840 等效宽度及 100%–200% DPI 逻辑验证；无模拟指标，GPU 使用率/显存显示不可用。
- 0.1.3 配置只读备份迁移；保留原有快捷键、全局急停与音频默认行为。

详细功能映射、测试证据与未验证边界见 `docs/ALPHA1-PROGRESS.md`、`docs/alpha1/`。本阶段未推送、未发布。

## [0.1.3]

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

# 音棱 TimbreFacet 更新日志





## [0.1.2] - 2026-12-19

> 功能稳定与 Bug 清零 Patch 版本，基于 v0.1.1。**严格冻结 UI**（不改 skin.xaml、Appearance.cs、导航布局，不引入 v0.1.3 的毛玻璃/A-B-C/悬浮窗设计）。

### 修复 (Fixed)

- **BUG-01 配置死锁**：`Modules.cs` 清辅音保护改为 `Math.Round` 整数化；`Studio.cs` 在 `validateMix()` 前执行 `normalizeMix()`（1e-3 容差取整与安全钳位）；`Session.cs` 读取失败先写 `preferences.json.bad-<timestamp>`，再尝试字段级修复。
- **BUG-02 F0 管线**：新增 `src/f0.hpp` 可选 RMVPE/FCPE ONNX 会话加载器；`rvc.hpp` 在模型目录/`_base` 探测权重，校验文件大小与输入类型后尝试推理；缺失、损坏或不支持（例如 Mel 输入）时安全回退 PM，并在 stderr/UI 明确记录；`tests/test_f0_fallback.ps1` 验证损坏权重隔离。
- **BUG-03 默认音高**：`Mix.pitch` 默认值由 4 改为 0（不改写已有用户配置）。
- **BUG-04 内部目录**：`sharedModelNames()` 与默认模型枚举过滤 `_` / `.` 开头目录；清理 `selectSharedModel()` 重复赋值。
- **BUG-05 严格探活**：`webUiHealthy()` 移除缺少 `app=TimbreFacet` 仍放行的兼容分支；日志记录实际绑定端口/PID；端口占用时继续扫描 7865–7899。
- **BUG-06 链式迁移**：数据目录升级为 `LocalAppData\TimbreFacet\0.1.2`；按 `0.1.1 → 0.1.0` 顺序只读复制 `preferences.json` 与 `ThemeImages/`；兼容 26/29 元 `Mix.k`。
- **BUG-07 Setup 清单**：`names[]` 使用 `CHANGELOG-` + `BuildInfo.Version` + `.md`，不再硬编码旧日志。
- **BUG-08 场景容错**：`@SHARED` 无就绪模型时返回友好状态并保持当前配置，不抛破坏性异常中断切换。
- **BUG-09 配置自愈**：备份损坏配置后尝试字段级修复（k[26] 舍入/钳位），记录 events.log。
- **BUG-10 日志口径**：`report()` 对 priorCpu/时间差做防负、防除零保护；输出 `worker_ms` 与 `buffer_est_ms` 双口径。
- **BUG-11 索引校验**：`import_voice.py` 写出后校验字节整除 3072、行数 1..4096、维度 768；大索引默认 kmeans，缺 faiss 给结构化退出码与 uniform 提示；`tryBindModelIndex` 校验 `features.meta.json` 的 dim/savedRows。
- **BUG-12 回归补全**：新增 T-25 protect 全步长、T-26 F0 回退、T-27 链式迁移、T-28 `_base` 过滤与 Setup 动态清单测试。

### 新增 (Added)

- `src/f0.hpp`：RMVPE/FCPE ONNX 实验性推理入口（音频输入）；不支持格式安全回退。
- `tests/test_protect_steps.ps1`、`tests/test_f0_fallback.ps1`、`tests/test_base_filter.ps1`；扩展 `test_config_migration.ps1`。

### 变更 (Changed)

- `VERSION=0.1.2` 驱动 `BuildInfo`、EXE/Setup/标题/托盘与 Changelog。
- Setup/卸载键继续使用稳定键 `TimbreFacetOffline`，兼容旧键回退。

### 安全 (Security)

- 延续 Host/Origin 防护、`_temp` 清理、Job Object/进程树回收、无遥测、无权重/venv/token 打包。
- `f0.hpp` 对文件大小、输入类型、输出有限值做校验；异常不崩溃、不静音。

### 升级说明 (Upgrade Notes)

- 首次启动自动从 `0.1.1`（若无则 `0.1.0`）只读复制配置与 `ThemeImages/` 到 0.1.2，不删除旧目录。
- 不修改 v0.1.1 归档、v0.1.0 归档与 `VoxMorph-0.9.2`。

### 验收汇总 (Verification Summary)

- T-01 ~ T-28 实测见 `TEST-REPORT.md`；缺物理麦克风/Voicemeeter/官方 RVC 环境/faiss 项继续诚实标 Pending/Partial。
- RMVPE/FCPE 真实权重推理与听感在本机无权重条件下标 Pending；损坏/缺失回退已实测。

### 已知限制 (Known Limitations)

- 不随包分发模型权重、Python venv、Voicemeeter 组件或 OAuth 凭据。
- 真实 RMVPE/FCPE 权重推理、官方训练、物理麦克风实时延迟、Voicemeeter 联调需在具备环境的机器复测。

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
