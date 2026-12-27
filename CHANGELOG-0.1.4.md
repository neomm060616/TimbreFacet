# TimbreFacet [0.1.4] — 0.1.4-rc.2

## 0.1.4-rc.2 回归修复、音频调度与发布工程加固（2026-12-27）

- 纳入 e5277ce..8a978b4 九个修复提交：Setup 受管载荷校验与可恢复迁移事务；数据集副本源树外计划/校验/取消与链接穿越拒绝；任务历史筛选清理确认与持久化；Setup 清单强制版本化 CHANGELOG；音色库共享资产保护与分类/搜索动作；训练索引绑定同一 voice graph 与共享导出安全替换；生产 IPC 队列定时哈希回放测试；分析 scope 全样本保留/有界后台/时间顺序 FFT-F0；裁切控件恢复、撤销历史保留、急停自有 WPF 窗口。
- 实时/原生：`AudioTask014` 为实时 worker、IPC 回放与推理子进程申请 MMCSS `Audio` 任务（失败保持原优先级）；`tools\f0_worker.py --notify-event <HANDLE>` 在结果 flush 后发自动复位事件，原生端改为等待事件/子进程而非固定轮询，并检查管道写入字节数；GPU 上 Harvest/CREPE Python F0 与 encoder 并行；健康 Python F0 子进程关闭宽限 250→800 ms。
- 发布工程：`build.ps1` 拒绝覆盖已有 `RELEASE-MANIFEST.md` 的 OutputRoot；`TF_REUSE_PACKS014` 复用 rc.1 只读 Runtime/Weights 归档并硬链接同卷不可变资源；`TF_WINDOWS_ARCHIVE_DIR014` 将完整 ZIP 重定向到其他卷并建符号链接；`SHA256-0.1.4.txt` 扩展为归档+Setup+全部内嵌文件+分离权重的逐项清单；`stage_runtime.py` 用临时文件+`os.replace` 写 `python312._pth`/`pyvenv.cfg`，不原地改硬链接；`installer_catalog014.py` 完整核对暂存文件集合、归档条目/文件名/链接与原子写入。
- 许可：新增 `docs\native-notices\GPL-3.0.txt`（GPLv3 全文）与 `docs\RC2-LICENSE-AUDIT.md`（FFmpeg 9.1-essentials_build-www.gyan.dev 实测哈希/配置/来源）；`LICENSE.txt` 拼接 GPLv3；`docs\RC2-LICENSE-AUDIT.md` 随免安装版与 Setup 文档发布。
- 文档：更新 README、CHANGELOG、FEATURE-MATRIX、TEST-REPORT、PERFORMANCE、MIGRATION、KNOWN-ISSUES、UI-DESIGN；新增 `docs\RC2-PROGRESS.md` 与 `docs\rc2\screenshots\` 12 张实测截图。
- 本地验收（详见 `docs\TEST-REPORT-0.1.4.md` 第 5 节）：Native/App/Installer 编译 exit 0；check_sync、host_protocol 7/7、rvc_math、unittest 14、ui014（标题 0.1.4-rc.2）、studio014、analysis014、train014、library014、task014、creator014（101 PASS）、setup014、dataset014、history014、library_safety014、scope014、alias014、desktop014、offline_cli、f0_fallback、protect、auto_index、base_filter、native_inference、catalog 负向 fixture 全部通过；IPC FCPE 20 s/90 ms 与 CREPE 20 s/140 ms 通过（MMCSS priority=13、child exit_code=0）；Harvest 20 s/140 ms 与 5 s/90 ms 均未达标（exit 8/18，超预算/欠载/fault8）；完整 Setup 静默安装与真实训练未在 rc.2 重跑（磁盘/耗时边界）。最终产物字节数/SHA 与 ZIP 校验见 `release\0.1.4-rc.2\RELEASE-MANIFEST.md`。

## 0.1.4-rc.1 综合优化、完整回归与离线发布准备（2026-12-24）

- 发布工程（`build.ps1` / `tools/stage_runtime.py` / `tools/runtime_archive.ps1` / `src/Setup.cs` / `src/Installer.xaml` / 新增 `src/Packs.generated.cs` 生成步骤）：
  - 完整免安装 ZIP 明确包含主程序/Core、`webui\rvc_webui` 283 个上游源文件与 10 个 assets 文件、`runtime\python`、`tools\ffmpeg`、`models\rvc\_base`、`assets\pymss_weights`（5 ckpt + 4 yaml）、全部工具脚本与 rc.1 文档；构建时断言上游文件数=283、分离 ckpt=5、runtime python.exe 与归档条目数。
  - 新增 `TimbreFacet-0.1.4-SeparateWeights-x64.zip`；Setup 编译时嵌入两个资源包的名称/字节数/SHA256/解压后大小；安装前校验大小与 SHA256，随后自动解压 `runtime\python\**` 与 `assets\pymss_weights\**` 到安装目录，不再要求手动复制 assets/配置 Python/联网；记录部署清单，卸载时清理；`/currentUser <目录>` 静默安装可用。资源包查找顺序：Setup 同目录 → 上级目录。
  - `build.ps1` 保持 UTF-8 BOM，`appFiles` 显式清单保留 alpha.6 新文件；`-Stage Package` 顺序调整为先打包 runtime/weights 并生成 `src\Packs.generated.cs`，再编译 Setup，最后生成完整 ZIP 与 `SHA256-0.1.4.txt`。
- 代码审计修复：创作页重建时释放旧 `AudioPlayer014`（`RetireCreatorPlayers014`）；`taskPanel014` 不再误调用设备 `refresh()`；任务历史日志截尾 6000 字符避免配置膨胀；批量推理摘要按实际项状态统计成功/失败/已取消；批量运行中“开始推理”禁用并显示“批量运行中…”；共享参数模式说明改为准确描述；TTS 文本变化即时刷新分段数、空输出路径同时报错、TXT 导入新增 UTF-16/UTF-8/系统 ANSI 自动探测；批量推理期间禁用 Speaker 选择；`tools/install_rvc_env.py` 去除硬编码开发路径；`tools/rvc_model_tools.py` 对 extract 误传已打包 .pth 给出明确提示。
- 测试工程：新增 `tests/_portable.ps1` 统一解析 `release\0.1.4\免安装版`；`tests/task014_probe.cs`+`tests/task014.ps1`（菜单 9 入口覆盖 12 页名、旧编号映射、三创作页标题/缓存、process_ckpt 下拉、任务状态机/互斥/取消/重试/历史/面板渲染）；`tests/config014_probe.cs`+`tests/test_config_migration014.ps1`（无配置、0.1.3 迁移只读+备份字节一致+主题/预设/最近使用、损坏配置、26→29 槽、中文空格路径）；`tests/perf_probe.cs`+`tests/perf.ps1`（0.1.3/0.1.4 启动近似、内存、页面切换、分析 DSP 开销）。全部 ps1 补 UTF-8 BOM；探针改用项目根探测，不再假设 `release\免安装版` 两级布局。
- 文档：新增 `docs\FEATURE-MATRIX-0.1.4.md`、`docs\KNOWN-ISSUES-0.1.4.md`、`docs\UI-DESIGN-0.1.4.md`、`docs\TEST-REPORT-0.1.4.md`、`docs\PERFORMANCE-0.1.4.md`、`docs\MIGRATION-0.1.4.md`；更新 `README.md`、`CHANGELOG.md`、本文件；发布后生成 `release\0.1.4\RELEASE-MANIFEST.md` 与 `SHA256-0.1.4.txt`（含最终字节数与 SHA256）。
- 本地验收（详见 TEST-REPORT）：编译、check_sync、host_protocol 7 项、rvc_math、unittest 12 项、配置迁移全部、auto index、_base 过滤、protect、F0 回退、离线 CLI、原生推理页、真实训练 40k/v2/F0/1 epoch+ONNX 导出、模型工具 merge/info/inspect/extract（G_*.pth）、其余四个分离模型、UI 探针 ui014/studio014/analysis014/train014/library014/task014、creator014 基础与 `TF_ALPHA6_FULL=1`（真实 SAPI/MediaPlayer/分离/取消/推理/TTS→RVC）、实时 FCPE 30 秒与同模型 10 秒对照。已记录未实测/失败/设备限制（物理 DPI 与多屏、Voicemeeter/CABLE 端到端、长稳、stream_soak 回放 bridge fault 6、0.1.3 live_probe f0 遥测断言等）。

## 0.1.4-alpha.6 音频创作工具全面升级

- 新增统一任务管理（`src/Task014.cs`）：等待/运行/成功/失败/已取消，任务名/类型/日志/取消与重试 Action/结果路径/历史；训练、单次与批量推理、人声分离、TTS、模型工具启动入口登记；实时变声运行时拒绝高负载任务，同一时间只串行一个高负载任务；实时页底部提供任务管理面板。
- 新增原生 WPF 播放器 `src/AudioPlayer014.cs`：`MediaPlayer` 进程内播放、播放/暂停/停止/定位/音量/循环、真实 WAV/原生解码波形、拖动区间、A/B 两路文件、打开所在目录；不嵌入外部播放器窗口。
- 音频变声页升级（`InferencePage.cs` / `InferenceHost.cs` / `Offline084.cs`）：原声/结果双轨播放器与快速切换；默认独立离线 Mix 参数副本（不写 `conf.ai`），显式共享/独立切换与从实时复制；推理参数预设；索引自动/选择/清除；保留全部六种 F0 与原有参数；多选/目录批量队列、命名规则、WAV 输出、真实耗时、逐项状态、失败重试、单项/全部取消；复用原生 `--offline-084` 路径。
- 新增人声分离独立页（`src/Separate014.cs`）：五种真实 pymss 模型 label、单音频/批量目录/输出目录、三轨原声/主输出/辅输出波形试听与静音/独奏/音量、模型/格式/精度/说明/资源需求、分轨与全部导出、送入音频变声、新建训练数据集副本（不改原数据集）；统一任务支持取消。
- 新增 TTS 页（`src/Tts014.cs`）：本机 System.Speech/SAPI 组合音列表与语言筛选、多行文本/字符统计/TXT 导入/清空、真实语速/音高/音量、WAV 生成、播放器/历史/导出、按行或标点分段逐段合成并合并 WAV、可保留分段、可选 SAPI→RVC 原生推理工作流（需完整模型与 Speaker，非 AI 音色复刻）。
- Workspace 第 9/10/11 页切换到新 TTS、人声分离、模型工具封装页（保留原 process_ckpt 下拉 merge/extract/info/inspect 与 Process/Job 取消）；新增 `tests/creator014_probe.cs`、`tests/creator014.ps1` 与阶段报告 `docs/ALPHA6-PROGRESS.md`；`RELEASE_STAGE` 更新为 `alpha.6`。

## 0.1.4-alpha.5 训练工作台及模型工具重构

- `src/Train014.cs`：训练项目管理（新建/打开/最近/复制/保存/导入导出项目配置、继续/从头训练）、项目列表、8 步训练流程状态、只读数据集扫描摘要、真实训练监控（阶段/Epoch/运行时间/实测每轮耗时/预计剩余/内存/CPU/不可用 GPU 遥测/Loss 曲线来自真实 worker 日志）、日志暂停/复制/导出/错误筛选。
- 保留原 `trainPage()` 的全部训练参数、预检、续训、多说话人清单、开始/取消、真实 worker 路径；仅在其上方增加项目/流程/数据集/监控/日志工具层。
- `build.ps1` 加入 `Train014`；截图见 `docs/alpha5/screenshots/`；阶段边界见 `docs/ALPHA5-PROGRESS.md`。

## 0.1.4-alpha.4

## 0.1.4-alpha.4 实时音频分析与可视化工作台

- `src/Analysis014.cs`：通过原生 `visual.hpp` 的 `scopeSubscribe/scopeNext` 消费真实输入/输出 scope 环形缓冲区；C# 侧有界历史缓冲与独立 DispatcherTimer 分析，不阻塞音频线程，队列满由原生丢旧帧。
- 实时标准页增加简洁/专业分析视图：输入/输出双波形、真实 FFT（1024/2048/4096/8192，Hann/Hamming/Blackman/矩形窗）、dBFS、峰值保持、平滑、时间/振幅缩放、Peak/RMS、削波计数、声谱图（1024 点 STFT、蓝白/热力/灰度配色）、输入/输出自相关 F0（无声帧保持 NaN）。
- 支持暂停观察、15/30/60 FPS、关闭可视化、页面离开停止 UI 定时器；不把实时麦克风音频写入磁盘。
- `build.ps1` 加入 `Analysis014`；截图见 `docs/alpha4/screenshots/`；阶段边界见 `docs/ALPHA4-PROGRESS.md`。

## 0.1.4-alpha.3

## 0.1.4-alpha.3 音色库及模型资产管理系统重构

- `src/Library014.cs`：原生音色库页替换旧卡片列表，包含顶部搜索/导入/创建分类/排序/筛选/卡片列表切换/扫描刷新；左侧全部、收藏、最近使用、最近导入、自定义分类、异常模型；中间卡片/列表；右侧详情与操作。
- 从 `voice.meta.json` 与文件长度真实读取：名称、路径、大小、sampleRate、featureDim、frameSamples、speakerId/Count、F0、索引维度/状态、导入/最近使用时间；无元数据/损坏模型明确显示未知或异常。不会为渲染读取完整模型权重。
- 模型资产：自定义显示名、标签、收藏、分类、本机封面、导出模型资料、打开目录、模型诊断、重复模型提示、从库移除（只隐藏管理记录）、物理删除（先检测硬链接，确认后删除）。
- 导入入口复用 `chooseModel`、`importPthModel`、`importIndexModel`、TTS/分离/模型工具；支持按模型/标签搜索、收藏/分类状态持久化、元数据扫描缓存与刷新。
- 多说话人详情提供 Speaker 选择，绑定对应动态 speaker_id 与索引；可应用到实时变声/离线推理；内置合法 440 Hz 测试音试听仅本机播放，不自动外发。
- 卡片/列表/详情截图见 `docs/alpha3/screenshots/`；阶段边界见 `docs/ALPHA3-PROGRESS.md`。

## 0.1.4-alpha.2

## 0.1.4-alpha.2 实时变声首页与专业调音升级

- 实时变声首页改为三种真实显示模式：简洁模式、标准模式、专家模式；模式切换仍使用原引擎、设备、测量与配置对象。
- 标准模式提供设备/计算/引擎状态栏、当前音色大卡片（模型、说话人、收藏、上一个/下一个、打开音色库、原声对比）、常用参数与预设、真实输入输出电平/处理耗时、底部固定启停/静音/监听/录音/外发/急停控制。
- 常用参数和专家参数统一接入 `Mix`/`Conf`：音高、输入/输出音量、共振峰、输入降噪、输出音量、检索比例、清辅音保护、响度、F0 六算法、索引/说话人、效果器、分块/缓冲/SOLA/交叉淡化/后端等。
- 滑杆/机械旋钮/精密步进共用直接输入、滚轮、Shift 精调、双击复位、方向键、工具提示、单项/分组复位；新增参数锁定、撤销/重做；需要重启后端/分块的参数标明下次启动生效。
- 预设支持另存、重命名、复制、删除、导入、导出、绑定模型、收藏与 A/B 参数切换；切换仍检查模型/引擎兼容性。
- 保留专业调音台原有通道/总线/效果/场景/Remote 功能；补充模式截图与回归探针。
- 详细参数注册表见 `docs/ALPHA2-PARAMETERS.md`，阶段测试与边界见 `docs/ALPHA2-PROGRESS.md`。

## 0.1.4-alpha.1

完成原生 WPF 全局外壳、九项导航、折叠侧栏、三主题、状态栏、常驻创作工具、响应式布局及配置备份迁移。程序集版本为 0.1.4.0。

阶段报告、功能映射、测试命令及未验证项见 docs/ALPHA1-PROGRESS.md，运行截图和测试结果见 docs/alpha1。

这是第一阶段开发版本，未发布或完成音频质量与正式版本验收。GPU 使用率和显存显示不可用。真实多显示器 DPI、麦克风长稳和完整模型任务未在本阶段重新验收。
