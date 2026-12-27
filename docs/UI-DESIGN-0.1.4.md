# TimbreFacet 0.1.4-rc.1 / rc.2 UI 设计说明

2026-12-24（rc.1）/ 2026-12-27（rc.2） · 适用 0.1.4-rc.2 本地构建（分支 `feature/ui-0.1.4`）。本文只描述代码中真实存在的界面结构，不把未实测项写成通过。rc.2 变更见文末“rc.2 UI 修订与实测”。

## 1. 总体结构

- 原生 WPF 窗口（`src/Entry.cs`、`src/Workspace014.cs`）：顶部状态栏（引擎/音色/设备/处理耗时/GPU 遥测不可用提示、主题切换、外发急停），左侧折叠导航，中间页面滚动区，底部任务/警告状态栏，窗口最小 480×300 DIP。
- 12 个页面名（`names014`）：实时变声、设置中心、偏好与诊断、实时变声、专业调音台、高级参数、音色库、音频变声、模型训练、文本转语音、人声分离、模型工具。导航只显示 9 个入口，编号 2→设置中心（偏好与诊断页签），3→实时变声，5→实时变声 + 高级参数侧栏，由 `navigate014()` 映射；`tests/task014_probe.cs` 对此做了断言。
- 三套内置主题（蓝白 palette 0、渐变紫 dark、深色 palette 2、兼容霓虹 palette 3）+ 自定义皮肤（`Appearance.cs`）；主题、导航模式、动画开关、离线参数副本等均可持久化。
- 页面缓存：`pageViews014` 按页面保存滚动位置与控件草稿（仅保留正在编辑或 `persistent-draft014` 的 TextBox 草稿，其余以 Config 为准）；第 9/10/11 页缓存于 `toolPages014`，运行中的模型工具视图在导航后保持同一实例。
- 响应式：`ResponsiveGrid014` 在可用宽度低于“固定列 + 星号列×96”阈值时把子项堆叠成单列；大双卡布局在 <840 DIP 时早切换；窗口宽度 <800 DIP 或手动收起到图标模式时导航宽 64 DIP，否则 208 DIP。
- 性能/生命周期修订（rc.1）：
  - `RetireCreatorPlayers014()`：每次结构重建推理/分离/TTS 页前，先 `Shutdown()` 上一批 `AudioPlayer014`（释放 MediaPlayer、DispatcherTimer 与解码波形内存），避免会话内累积；`ShutdownCreatorPlayers014()` 在窗口关闭时兜底。
  - `taskPanel014()` 不再调用音频设备 `refresh()`（那会重扫设备、清空错误信息），改为 `RefreshTasksSoon014()`。
  - `FinishTask014()` 写历史时只保留日志尾部 6000 字符（实时行仍保留完整 160 KB 上限），控制 `preferences.json` 体积与签名序列化开销。

## 2. 实时变声页（`Workspace014.cs` + `Studio014.cs` + `Analysis014.cs` + `Task014.cs`）

- 三种显示模式（标准/简洁/专家）与原引擎、设备、测量对象共用；模式选择 `conf.liveMode014`。
- 标准/专家模式保留调音台与高级参数侧栏（`rvcPage()`，宽度 ≥1400 且关闭检查器时挂右侧，否则内联）。
- 底部统一任务管理面板（`taskPanel014()`）：本次会话任务行（名称/类型/高负载标记/状态/耗时/最近 4 行日志/结果路径/取消/重试/打开结果）+ 历史（最多 10 条展示，持久化最多 60 条）+ 清理历史；状态栏汇总进行中任务。
- 实时分析（alpha.4）提供输入/输出双波形、FFT（1024–8192、Hann/Hamming/Blackman/矩形）、峰值保持、声谱图、自相关 F0、15/30/60 FPS；只在页面可见时由 UI `DispatcherTimer` 拉取原生无锁环形缓冲，不阻塞音频线程；离开页面停止 UI 定时器。
- 状态栏明确显示“GPU 使用率 / 显存 不可用”，不伪造遥测。

## 3. 音频变声页（`InferencePage.cs` + `InferenceHost.cs` + `Creator014.cs` + `AudioPlayer014.cs`）

- 顶部共享模型下拉 + Speaker 选择 + 模型库/刷新；参数模式切换（默认“独立离线副本”，显式“共享实时”）+“从实时复制到离线”。独立副本模型仍取共享模型库，参数写入 `conf.inferMix014`，不写 `conf.ai`。
- 输入/输出卡、原声轨/结果轨两个可复用 `AudioPlayer014`、“听原声/听结果/双轨停止”、推理参数滑杆（音高、共振峰、检索比例、清辅音保护、响度、检索半径、输出采样率、六种 F0、索引选择/清除）、推理参数预设（仅参数，不含模型/索引/Speaker）。
- 批量队列：多选音频/目录（顶层）、输出目录、命名规则 `{name}/{index}/{model}/{date}`、WAV（PCM16）、真实逐项状态/耗时/输出路径、单项/全部取消、重试失败/取消、移除/清空；批量与单项共用高负载互斥。rc.1 修订：批量结束摘要按真实项状态重算成功/失败/已取消数量；批量运行时“开始推理”禁用并显示“批量运行中…”。
- 播放器（`AudioPlayer014`）：进程内 `MediaPlayer`，WAV 直接解析样本（PCM 8/16/24/32、float 32/64、extensible），非 WAV 用原生 `decodeFile` 解码最多 60 秒；真实波形、点击定位、拖动选区、区间输入（秒或 m:ss.s）、循环（选区或整段）、音量、静音、A/B 两路、打开所在目录。未嵌入/未启动外部播放器窗口。

## 4. 音色库页（`Library014.cs`）

- 左：全部/收藏/最近使用/最近导入/自定义分类/异常模型；中：搜索、卡片/列表切换；右：详情与操作（显示名、标签、收藏、分类、本机封面、导出资料、打开目录、诊断、重复提示、从库移除=只隐藏管理记录、物理删除）。
- 数据来源：`voice.meta.json` 与文件长度解析，无元数据/损坏显示未知或异常；不为渲染读取完整权重。
- Speaker 选择可应用到实时/离线；内置 440 Hz 测试音仅本机播放。`_base` 与以下划线开头的目录不作为音色模型展示。

## 5. 训练工作台（`Train014.cs` + `TrainHost.cs` + `TrainPage.cs`）

- 训练项目管理（新建/打开/最近/复制/保存/导入导出 JSON，文档目录 `TrainingProjects/`）、继续/从头训练、8 步流程状态（来自真实 worker 阶段/日志字符串）、只读数据集扫描摘要、真实监控（阶段/Epoch/耗时/均值/预计剩余/内存/CPU/GPU 不可用/Loss 曲线来自日志）、日志暂停/复制/导出/仅错误/完整。
- 原 `trainPage()` 的参数全部保留在下方；统一任务登记训练，取消=终止 worker 与 Job 子进程树。

## 6. 文本转语音页（`Tts014.cs`）

- 左：语言筛选 + 已启用 SAPI 语音列表 + 重新检测。中：多行文本、字符/行数统计、导入 TXT（UTF-8/UTF-16 BOM，严格 UTF-8 失败回退系统 ANSI/GBK）、清空。右：语速 -10..10、音高 ±10 半音、音量 0..100、输出 WAV、分段方式（整段/按行/按标点）、保留分段。
- 结果播放器、历史 20 条、导出、送入音频变声、打开目录；可选“SAPI 合成 → RVC 推理”工作流（需完整音色库模型 + Speaker）。
- rc.1 修订：文本变化时立即刷新“当前文本将分为 N 段”；输出路径为空时同时设置 error 与状态提示；TXT 导入改用 `ReadTextAuto014()`。

## 7. 人声分离页（`Separate014.cs`）

- 导入/输出卡（单音频、批量目录优先、输出目录、清除批量、打开目录）；右侧模型/格式/精度与模型说明（真实权重文件名与文件大小）；中间三路 `AudioPlayer014`（原声/主输出/辅输出）+ 静音/独奏/音量 + 结果组下拉；动作卡（开始/取消、分轨导出主辅、全部导出、送入变声、复制到训练数据集副本、副本同时含辅轨）；真实进程日志框。
- 静音/独奏只影响本页试听；导出/送入始终使用真实文件；数据集副本写入文档目录 `TimbreFacet/0.1.4/DatasetCopies`（原数据集只读）。
- 五个模型 label 与 `pymss` 真实权重一一对应（去伴奏、去混响、去混响（激进）、去伴奏（激进）、提主旋律）。

## 8. 模型工具页（`Workbench.cs`）

- 第 11 页 = 说明卡 + 原 `workbenchPage014("模型处理")` 真实后端：操作下拉 merge/extract/info/inspect、模型 A/B、alpha、采样率、版本、F0、另存名称、说明、开始/停止、日志、真实进度条；保留 Process/Job 取消并登记统一任务。
- `workbenchPage014()` 现在只被 `modelToolsPage014()` 调用（不再有旧页误用）；其内的 TTS/人声分离分支与 `InferencePage.modelLibraryPage()` 旧卡片页属于未路由的遗留代码，不参与导航。

## 9. 可访问性与交互约定

- 新页面关键控件设置 `AutomationProperties.Name`（推理共享模型、批量输出目录、批量命名规则、分离模型/格式/精度、TTS 语音列表/文本/输出/分段模式/RVC 模型/Speaker 等），供探针与辅助技术读取。
- 主要按钮禁用态与实际忙碌字段联动；取消/重试只在真实句柄存在时可用；错误进入底部警示栏与任务日志，不伪造进度。

## 10. 界面验收证据

- `tests/ui014.ps1`：workspace014_probe（导航/缓存/参数绑定/主题/自定义主题编辑/5 分辨率×5 缩放×15 页面无水平溢出/导航折叠/配置持久化）+ startup014_probe（真实 Main 标题 `音棱 TimbreFacet 0.1.4-rc.1`，启动画面与直启两条路径）。rc.1 通过，证据 `build/rc1-ui014/*`。
- `tests/task014.ps1`（rc.1 新增）：菜单 9 入口覆盖 12 页名、旧编号映射、三创作页标题与缓存、第 11 页保留 process_ckpt 下拉、任务状态机/互斥/取消/重试/历史/任务面板渲染。通过，截图 `docs/rc1/screenshots/live-task-manager.png`、`tts-rc1.png`、`separate-rc1.png`、`model-tools-rc1.png`。
- `tests/creator014.ps1`（含 `TF_ALPHA6_FULL=1`）：推理页截图 `docs/rc1/screenshots/inference.png`、分离 `separate.png`、TTS `tts.png`。
- `tests/studio014.ps1`、`tests/analysis014.ps1`、`tests/train014.ps1`、`tests/library014.ps1` 均通过，证据目录 `build/rc1-*`。
- 历史阶段截图：`docs/alpha1`…`docs/alpha6`（未删除）。
- 未验证：真实物理 DPI 缩放、多显示器拖拽/跨屏、高对比度系统主题、触摸/手写笔、超宽屏与竖屏物理显示器；探针只验证了逻辑 DIP 布局与 96 DPI 渲染。

---

## rc.2 UI 修订与实测（2026-12-27）

- `src/Studio014.cs` 等：修复被布局裁切的控件，保留参数撤销/重做历史（不再因切页或重建丢失）；急停改由自有 WPF 窗口承载，避免依赖外部消息框/窗口归属。
- `tests/desktop014_probe.cs` 是测试探针（非产品页面）：`tests\desktop014.ps1` 以隔离 profile 打开真实 WPF 主窗，验证 640/1280/最大化等尺寸、简洁/标准/专家模式、分析控件、训练操作、六种 F0 下拉（PM/YIN/RMVPE/FCPE/Harvest/CREPE）宽度与绑定；rc.2 实测 63 PASS、`FAILURES=0`。
- `tests\ui014.ps1` rc.2 重跑 PASS：9 个可见入口/12 页名与旧编号映射、页面缓存/滚动恢复、参数滑杆不重建、三主题与自定义皮肤、逻辑 DIP 布局、配置持久化；主窗口标题实测 `音棱 TimbreFacet 0.1.4-rc.2`（启动画面 `splash=True elapsed_ms=1166`；无动画 `splash=False elapsed_ms=699`）。
- 分析视图（`Analysis014.cs`）rc.2 修订：保留每个 scope 样本、后台分析有界、FFT/F0/声谱图按时间顺序绘制；`tests\analysis014.ps1` PASS，`tests\scope014.ps1` `FAILURES=0`（mean 1.096 ms、p95 1.497 ms）。
- 任务/音色库/创作页：`task014`、`library014`、`library_safety014`、`creator014` 均 PASS；截图见 `docs\rc2\screenshots\`（12 张）。
- 仍未验证：真实物理 DPI/多屏、高对比度、触摸/手写笔；`desktop014` 只验证逻辑 DIP 与 WPF 渲染。
