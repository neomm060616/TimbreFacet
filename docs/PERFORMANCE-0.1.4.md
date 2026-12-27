# TimbreFacet 0.1.4-rc.1 / rc.2 性能对照记录

> 第 1–6 节为 2026-12-24 的 **rc.1** 测量（保留原文）；**rc.2 的 IPC 队列/算法回放测量见第 7 节（2026-12-27）**。rc.2 没有重跑 rc.1 的启动/内存/页面切换近似对照。

2026-12-24 · 对照对象：本机 `E:\实时变声器\软件\TimbreFacet-0.1.3-dev\源码\release\0.1.3\免安装版`（0.1.3 正式构建）与 0.1.4-rc.1 开发树构建（HEAD b5a5d50 + rc.1 修订）。所有数据为单机短时真实测量，不是统计显著基准，也不是端到端延迟。

## 1. 方法与边界

- **启动/内存/页面切换**（`tests/perf.ps1` + `tests/perf_probe.cs`）：
  - 探针 exe 先由 Windows 加载，然后在进程内 `Assembly.LoadFrom("TimbreFacet.exe")`、调用真实 `Main`、等待主窗口可见；计时从 `LoadFrom` 开始，到主窗口 `IsVisible` 为止。两个版本都通过 `TF_TEST_STARTUP_HOLD_MS=100` 固定启动画面停留 100 ms，因此 `startup_ms` 不是“从双击 EXE 到窗口”的完整冷启动时间，只是**近似、可比较**的托管加载+初始化+启动画面+主窗口构建耗时。
  - 每版本跑 3 次独立进程：run1 使用全新隔离配置目录（可视为冷配置），run2/run3 复用同一配置目录（热配置）。0.1.3 与 0.1.4 各自使用隔离 home，不触碰真实用户配置；0.1.3 与 0.1.4 分别从各自发行版复制 `TimbreFacet.exe/TimbreFacetCore.dll/onnxruntime.dll/DirectML.dll` 到 `build/rc1-perf/portable013|014`，`models/rvc` 为空。
  - 页面切换：对 `go(i)` + 等待 dispatcher 空闲计时；`first_ms` 是该进程内该页首次切换（含页面构建），`second_ms` 是紧接着第二轮同一页切换（0.1.4 命中页面缓存/签名复用；0.1.3 按其原逻辑重绘）。每页只取了 6 个两版同名页：1 设置、4 调音台、6 模型库、7 推理、8 训练、0 实时。单位 ms，单次样本。
  - 内存为探针进程 `WorkingSet64`（含探针自身 WPF 运行时），在窗口可见时记一次、在完成两轮页面切换后记一次。
- **可视化开销**（仅 0.1.4）：`AnalysisEngine014.Analyze(conf)` 直接调用（fft=2048、Hann、默认平滑/缩放），预热 3 次后连续 20 次计时。它包含双通道波形桶、双通道 FFT、峰值保持、双路自相关 F0 与 80×48 声谱图 STFT 的纯计算耗时；测试时内部环形缓冲为静音，不含 WPF `OnRender` 绘制与真实麦克风采集。
- **实时 audio 指标**（`tests/live_probe.ps1`/`tests/live_probe.cs`）：调用生产 `TimbreFacetCore.dll` 的 `startEngine`，真实麦克风 `麦克风 (Realtek(R) Audio)`（设备索引 2），`head=-1/send=-1`（不路由、不录音），`DirectML` GPU；FCPE，hop=140 ms，队列预留 200 ms，上下文 605。`ms` 是引擎报告的单块处理耗时，`under` 欠载、`late` 超时块、`fault` 故障、`blocks` 处理块数。**处理耗时不是端到端延迟**；本探针不测麦克风→声卡的总往返延迟。
- **CPU/GPU 利用率与显存**：两个版本均不提供遥测，不记录。

## 2. 启动与内存

| 指标 | 0.1.3 run1 / run2 / run3 | 0.1.4 run1 / run2 / run3 | 三轮均值对照 |
|---|---|---|---|
| startup_ms（含 100 ms 启动画面） | 875 / 858 / 853 | 913 / 957 / 1014 | 862.0 → 961.3 ms（+99.3 ms，约 +11.5%） |
| 主窗口可见时 WorkingSet（字节） | 143,253,504 / 146,550,784 / 146,558,976 | 150,704,128 / 151,277,568 / 151,101,440 | 约 138.7 → 144.0 MiB（+5.3 MiB） |
| 两轮页面切换后 WorkingSet（字节） | 158,085,120 / 162,578,432 / 162,504,704 | 175,812,608 / 172,847,104 / 171,945,984 | 约 153.6 → 165.5 MiB（+11.9 MiB） |

观察：0.1.4 主窗口初始化慢约 0.1 s、常驻内存多约 5 MiB，切换/缓存更多页面后多约 12 MiB；与新增分析/任务/播放器/创作页控件及页面缓存一致，属于可接受增加，但未做长时间内存回归。

## 3. 页面切换耗时（ms，单次样本，三轮均值）

| 页面 | 0.1.3 首次 | 0.1.3 第二轮 | 0.1.4 首次 | 0.1.4 第二轮 |
|---|---|---|---|---|
| 1 设置/偏好 | 69.0 | 51.6 | 100.9 | 51.3 |
| 4 专业调音台 | 131.3 | 70.8 | 144.8 | 76.1 |
| 6 模型库/音色库 | 42.6 | 33.5 | 60.3 | 57.2 |
| 7 音频变声/推理 | 50.2 | 28.2 | 110.9 | 56.3 |
| 8 模型训练/训练工作台 | 61.9 | 48.2 | 142.2 | 73.4 |
| 0 实时变声 | 38.6 | 31.8 | 64.2 | 57.9 |

说明：0.1.4 的 6/7/8 页包含 alpha.3–alpha.6 新增的库卡片、双播放器/批量队列、训练项目/监控等内容，首次构建约为 0.1.3 的 1.4–2.2 倍（推理页 110.9 ms 对 50.2 ms 增幅最大），第二轮除模型库（0.1.4 第二轮仍会按签名重建）外与 0.1.3 同级或略高。三轮原始日志见 `build/rc1-logs/perf-013-run*.log`、`perf-014-run*.log`（构建机本地产物，不随发行包发布）。

## 4. 可视化（分析引擎）计算开销（0.1.4）

- 20 帧均值：3.70 / 3.99 / 3.93 ms（三轮均值 3.87 ms）；最大单帧：5.02 / 10.28 / 10.09 ms。
- 配置：fft=2048、Hann、默认平滑 0.6、时间/幅度缩放 1、静音缓冲。30 FPS 的帧预算为 33.3 ms，纯 DSP 均值约占 12%；真实运行还叠加 WPF 绘制（双波形、频谱、峰值保持、声谱图）。未在真实音频输入下测每帧上限，也未测 60 FPS 长时绘制。

## 5. 实时 audio 短时探针

### 5.1 0.1.4-rc.1（30 秒，FCPE，hop=140 ms，预留下限 200 ms，模型 QAAlpha6）

最后一行：`sec=30.3 frames=1453680 phase=3 gpu=1 blocks=200 ms=41.72 hop=140 queue=350 under=0 late=0 f0=3 fault=0 in=0.04852 out=0.01728`（exit 0）。
解释：30.3 秒内处理 200 块，末秒处理耗时 41.72 ms/块，排队 350 ms，欠载 0、超时块 0、故障 0，F0 实际使用 FCPE（3），输入/输出电平非零。日志 `build/rc1-logs/live_probe014_30s.log`。

### 5.2 同模型 10 秒对照（百灵女声，FCPE，hop=140 ms）

- 0.1.4-rc.1：`blocks=55 ms=47.03 hop=140 queue=285 under=0 late=0 f0=3 fault=0 in=0.04645 out=0.05087`，10.1 s，exit 0。
- 0.1.3：`blocks=53 ms=53.84 hop=140 queue=335 under=0 late=0 f0=0 fault=0 in=0.04576 out=0.02223`，10.1 s；处理与欠载/故障指标正常（phase=3、gpu=1、out 非零），但该版本 `streamStats` 的 f0 槽位未回传（读数 0），探针退出条件 `a[4]==algo` 不满足，**exit=6（测试断言口径失败，不代表音频链路故障）**。
- 两次均为单次短时样本，耗时在 32–54 ms/块之间随秒波动，量级一致；不能据此声称 0.1.4 更快或更慢。0.1.3 在临时隔离目录（复制其发布版 exe/Core/onnxruntime/DirectML 与模型）中运行，未修改 0.1.3 原工程或 release。

### 5.3 未完成的实时测试

- `tests/stream_soak.ps1` 的共享内存回放（0.1.4 新编译 `build/stream_soak_rc1.exe` 与 0.1.3 现有 `build/stream_soak.exe`）在本机均于启动子进程阶段返回 `bridge fault 6`（exit 16，CreateProcess/Job 属性设置失败），未得到回放数据；不作为性能结论。**测试失败（环境/机制）**，详见 KNOWN-ISSUES。
- Harvest/CREPE 实时、90 ms 分块、>30 秒长稳、Voicemeeter/CABLE 路由、USB 麦克风、其他声卡均未在 rc.1 重测。

## 6. 结论（按口径）

- 已实现且测试通过：启动/内存/页面切换近似对照、分析 DSP 开销、0.1.4 FCPE 真实麦克风短时 30 秒与同模型 10 秒对照、0.1.3 10 秒对照的音频指标（仅探针断言 f0 字段失败）。
- 已实现未实测：物理端到端延迟、WPF 绘制帧耗时、长时间内存曲线、60 FPS、更多模型/算法/分块。
- 测试失败：共享内存回放 `stream_soak`（两版均 bridge fault 6）。
- 设备限制：GPU/显存遥测不可用；仅一块 Realtek 内置麦克风 + RTX 4060 Laptop（DirectML）可用。
- 未完成：8 小时/24 小时长稳、Voicemeeter 链路、主观音质与 ASR 相似度评估。

## 7. rc.2 专项：生产 IPC 队列/算法回放（2026-12-27）

测量对象：`tests\ipc014.ps1` 驱动的生产 `AiWorker` 队列/Bridge host（`build\rc2\ipc-host\ipc014.exe`），48 kHz、输入包 240、模型 QA_RC2（`content.onnx` 121,966,558 B + `voice.onnx` 190,515,539 B）、DirectML GPU（RTX 4060 Laptop）、`reserve=80`、哈希校验的 6 s 本地 SAPI 语音 PCM 连续回放，输出到本机内存 sink（不写物理设备）。`stats` 各列：块数、末秒均值、p95、最大、平均/有效、超预算块数、欠载块数；最后两个值 0/0 为该脚本固定输出。**这是处理耗时/预算测量，不是端到端延迟。**

| 算法（F0） | 分块 | 时长 | runs | 单帧处理 ms（均/p95/最大） | over_budget | underruns | stalled | fault | 结果 |
|---|---|---:|---:|---|---:|---:|---:|---:|---|
| FCPE (3, ONNX) | 90 ms (hop 4320) | 20 s | 222 | 43.28 / 49.70 / 55.95 | 0 | 0 | 0 | 0 | **COMPLETE（exit 0）**，`CLOSE exit_code=0` |
| CREPE (5, Python F0) | 140 ms (hop 6720) | 20 s | 142 | 89.18 / 90.65 / 92.80（max 93.19） | 0 | 0 | 0 | 0 | **COMPLETE（exit 0）**，`CLOSE exit_code=0`，冷启动 24.83 s |
| Harvest (4, Python F0) | 140 ms | 20 s | 142 | 126.98 / 142.65 / 152.80（max 155.70） | 15 | 2 | 480 | 0 | **INCOMPLETE（exit 8）**，子进程仍 exit_code=0 |
| Harvest (4, Python F0) | 90 ms | 5 s（1.09 s 中止） | 8 | 100.38 / 135.17 / 135.17 | 5 | 3 | 4560 | 8 | **INCOMPLETE（exit 18）** |

- 回放 host 每次均输出 `SCHEDULER replay_mmcss=1 priority=13`，覆盖 rc.2 的 MMCSS `AudioTask014`。
- FCPE/CREPE 的 `READY` 行给出 `gpu=1 hop=4320/6720 init_s=4.0593/24.83`；结束行 `late_wakes=0`、`max_wakeup_ms=1.8974/0.7583`、`peak=0.879965/0.865217`（输出非静音）。
- CREPE 140 ms 的 20 s COMPLETE 是 rc.2 notify-event + 并行 encoder + 800 ms 关停宽限成功的实测证据；Harvest 虽能运行并正常关停，但 pyworld 单帧约 127–156 ms，超过 140 ms 预算，90 ms 下更触发 fault8。**不把 Harvest 计入实时达标。**
- WIP 留存的 `build\rc2\short-rc2a.out` 另记录（同一 rc.2 WIP、QA_RC2、90 ms）：PM/YIN/RMVPE/FCPE 各 60 s 均 0 over_budget/0 underruns/0 fault，exit 0、MMCSS priority=13；Harvest 1.0 s fault8（exit 18）；CREPE 3.88 s fault8（exit 7）。该文件作为历史证据保留在构建机，不属于发行包。
- 未测：CPU 后端、其他模型/采样率、长时（>20 s）队列曲线、真实设备端到端延迟。启动/内存/页面切换近似对照仍为 rc.1 数据，未在 rc.2 重跑。
