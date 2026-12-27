# TimbreFacet 0.1.3 → 0.1.4 功能与测试状态矩阵（rc.1 + rc.2）

2026-12-24（rc.1）/ 2026-12-27（rc.2） · 状态口径：**已实现且测试通过** / **已实现未实测** / **测试失败** / **设备限制** / **未完成**。
“通过”指本机 0.1.4 相应阶段源码构建产物的真实运行结果；A–G 节为 rc.1 基线（HEAD b5a5d50 + rc.1 修订），**rc.2 增量与最新状态见文末 H 节**；命令与输出摘要见 `docs/TEST-REPORT-0.1.4.md` 第 1–4 节（rc.1）与第 5 节（rc.2）。

## A. 外壳、导航、主题与配置

| 功能 | 0.1.3 | 0.1.4-rc.1 | 状态 / 证据 |
|---|---|---|---|
| 原生 WPF 外壳与 9 项导航 | 有（9 页） | 9 个可见入口覆盖 12 个页面名（2/3/5 为旧编号别名） | 已实现且测试通过：`task014.ps1`、`ui014.ps1` |
| 三主题 + 自定义皮肤 | 有 | 保留并适配新页面 | 已实现且测试通过：`ui014.ps1` 主题 0/2/1 + 自定义主题编辑/导出/导入/应用 |
| 页面缓存 / 滚动恢复 / 草稿 | 基础 | 按页缓存 + 工具页实例缓存 + 草稿保留 | 已实现且测试通过：`ui014.ps1`（工具页文本、训练页控件、滚动位置） |
| 响应式布局 | 有 | 重写 `ResponsiveGrid014`，大双卡 <840 DIP 单列，导航 64/208 DIP 切换 | 已实现且测试通过（逻辑 DIP）：5 分辨率×5 缩放×15 视图无水平溢出；物理 DPI/多屏未实测 |
| 配置读写/迁移备份 | 0.1.0/0.1.2→0.1.3 | 0.1.3→0.1.4 只读复制 + `.before-0.1.3.bak` + ThemeImages | 已实现且测试通过：`test_config_migration014.ps1` |
| 新 0.1.4 配置字段默认值 | — | `inferShareParams014=false`、`inferMix014`、预设/批量、分离、TTS、任务历史、训练项目、音色库管理、分析、导航/动画 | 已实现且测试通过：`config014_probe` 五个场景 |
| 损坏配置处理 | 有（.bad 备份/修复） | 保留；不可修复时只读并保留原件 | 已实现且测试通过：损坏 JSON → `canSave=False`、原件哈希不变、`.bad-*` 存在 |
| 中文/空格路径 | — | 配置目录、迁移、保存 | 已实现且测试通过：临时隔离目录 `中文 路径 测试` |

## B. 实时变声与音频

| 功能 | 0.1.3 | 0.1.4-rc.1 | 状态 / 证据 |
|---|---|---|---|
| RVC 实时主链/调音台/Remote/VST3 | 有 | 保留；alpha.2 增加简洁/标准/专家模式、预设、锁定、撤销 | 程序集与探针通过；Expert/预设/A-B 交换测试通过（`studio014`）。长稳与 VST3 未重测 |
| 六种 F0（PM/YIN/RMVPE/FCPE/Harvest/CREPE） | 有 | 保留；推理页/实时页均可选，缺权重回退 PM | 已实现且测试通过：`offline_cli`（PM/YIN 参数路径）、`test_f0_fallback`（损坏 RMVPE→PM）；六算法全量 CLI 未重跑（0.1.3 报告有）；实时 FCPE 探针通过 |
| Speaker 选择（实时/离线） | 有 | 保留；TTS→RVC 也可选 | 已实现且测试通过：`creator014`（QAAlpha6 speaker 0）、`native_inference`（百灵女声） |
| 实时分析/可视化（alpha.4） | — | 输入/输出波形、FFT/声谱图/F0、峰值、暂停、15/30/60 FPS | 已实现且测试通过（DSP/控件）：`analysis014`（440/660 Hz 峰值、静音 NaN、控件）；真实物理显示/长时间开销见性能文档 |
| 实时真实麦克风（GPU/DirectML） | 0.1.3 报告 30s | FCPE/140ms/200ms：30.3s，200 块，末秒处理 41.72ms，under/late/fault=0 | 已实现且短时测试通过（短时 30s，非长稳）：`live_probe.ps1`；未测 >30s、Harvest/CREPE 实时、其他设备 |
| 音频 CPU/GPU 使用率、显存 | 不可用 | 不可用（界面明示） | 设备限制 |
| 实时录音/外发/耳返/Voicemeeter | 有 | 保留 | 已实现未实测（本轮没有真实 Voicemeeter/CABLE 端到端人工验收） |

## C. 音频变声（离线推理）

| 功能 | 0.1.3 | 0.1.4-rc.1 | 状态 / 证据 |
|---|---|---|---|
| 原生 RVC 单次推理页面 | 有 | 升级版面；模型来自共享库；保留参数 | 已实现且测试通过：`native_inference`（6.0s 输出 576,044 字节，F0 PM，48k）、`creator014` |
| 独立离线参数副本（不改 conf.ai） | 无（共享 conf.ai） | 默认 `inferShareParams014=false`；写入 `conf.inferMix014`；显式共享/从实时复制 | 已实现且测试通过：`creator014`（修改滑杆后 conf.ai.pitch 不变、副本变化） |
| 推理参数预设 | 无 | 保存/应用/删除（仅参数） | 已实现未实测（UI 点击保存/删除未单独自动化；底层复制函数经 `creator014` 的 CopyInferParams 路径间接使用） |
| 索引自动/选择/清除 | 自动/选择 | 增加清除；按 Speaker 自动重绑 | 已实现且测试通过：`test_auto_index`（合法/损坏 features.f32）、`creator014` 页面存在 |
| 原声/结果双轨试听 | 无 | 两个 `AudioPlayer014` + 听原声/听结果/双轨停止 | 已实现且测试通过：`creator014`（播放/暂停/停止/A-B/区间） |
| 批量队列 | 无 | 多选/目录（顶层）、命名规则、WAV、真实耗时/状态、重试、单项/全部取消 | 已实现且测试通过：`creator014` 单/批量真实推理、批量取消（任务/项目均“已取消”）、失败摘要重算修订 |
| 输出采样率重采样 | 有 | 保留 16k–48k | 已实现未实测（未逐采样率跑输出；代码沿用 0.1.3） |
| 60 秒上限 | 有 | 保留（≤60s） | 已实现未实测（未测边界 60s/超限） |

## D. 音色库（alpha.3）

| 功能 | 0.1.3 | 0.1.4-rc.1 | 状态 / 证据 |
|---|---|---|---|
| 模型列表 | 卡片列表 | 搜索/分类/收藏/最近/排序、卡片/列表、详情、诊断、重复提示、隐藏/物理删除、封面、导出 | 已实现且测试通过（核心扫描/诊断/搜索渲染）：`library014`；点击类操作未逐项自动化 |
| Speaker 详情与应用 | 仅页面选择 | 库内选择并应用到实时/离线 | 已实现未实测（UI 应用动作未单独自动化） |
| 440 Hz 试听 | — | 本机播放 | 已实现未实测 |
| 导入模型/.pth/.index | 有 | 保留 | 已实现未实测（本轮未重新导入真实 .pth/.index） |

## E. 训练与模型工具

| 功能 | 0.1.3 | 0.1.4-rc.1 | 状态 / 证据 |
|---|---|---|---|
| 训练工作台/项目/流程/监控 | 只有训练页 | alpha.5 项目、8 步流程、只读数据集扫描、真实监控/Loss、日志工具 | 已实现且测试通过（渲染/扫描/项目保存）：`train014`；真实训练通过 |
| 真实小规模训练 40k/v2/F0/单说话人/1 epoch | 0.1.3 报告通过 | 通过 | 已实现且测试通过：`test_native_training.ps1`（`qa_rc1_train`，voice.onnx 190,626,445 字节，voice.meta.json speakerCount 109 / featureDim 768 / sr 40000 / f0 1 / frameSamples 400） |
| 训练取消 | 有 | 保留并入统一任务 | 已实现未实测（本轮未重跑取消计时探针） |
| 多说话人/48k/32k/v1/续训/从头训练 | 0.1.3 报告通过 | 保留 | 已实现未实测（本轮只跑 40k/v2/F0/单说话人/1 epoch） |
| 模型工具 merge | 有 | 保留+统一任务/取消 | 已实现且测试通过：merge(qa_rc1_train×2, alpha 0.5) 生成 qa_rc1_merged.pth + voice.onnx，离线 CLI 转换 6s 峰值 −0.85 dB |
| 模型工具 extract | 有 | 保留 | 已实现且测试通过（原始 G_*.pth：`logs/qa_rc1_train/G_13.pth` → qa_rc1_extract.pth）；已打包 .pth 输入会得到明确报错（输入类型限制，见 KNOWN-ISSUES） |
| 模型工具 info / inspect | 有 | 保留 | 已实现且测试通过：info 生成 qa_rc1_info.pth；inspect 输出 v2/40k/F0 1 |
| 模型工具取消 | 有 | 保留 Process/Job 取消 | 已实现未实测（本轮未单独计时取消） |

## F. 音频创作（alpha.6）

| 功能 | 0.1.3 | 0.1.4-rc.1 | 状态 / 证据 |
|---|---|---|---|
| 统一任务管理 | 无 | 等待/运行/成功/失败/已取消、日志、耗时、结果路径、取消/重试/打开、历史 60 条、高负载互斥（实时优先） | 已实现且测试通过：`task014`（状态机/互斥/取消/重试/历史/渲染）、`creator014`（推理/分离/TTS 真实登记与取消） |
| 原生播放器 | 仅 `SoundPlayer` | `AudioPlayer014`：播放/暂停/停止/定位/音量/循环/真实波形/区间/A-B/拖入/打开目录 | 已实现且测试通过（播放/暂停/停止/A-B/区间）：`creator014`；循环回绕、真实鼠标拖动、拖入未自动化（已实现未实测） |
| TTS 本机 SAPI | 旧 workbench 页（未路由） | 新独立页：语音/语言、文本/TXT、语速/音高/音量、WAV、历史/导出、整段/按行/按标点、保留分段、SAPI→RVC | 已实现且测试通过：`creator014`（Huihui 4.31s/峰值 0.4125，Zira 4.11s/峰值 0.4641，按行 2 段合并 4.96s/峰值 0.6871，TTS→RVC 4.173s/峰值 −1.03 dB）；按标点分段/TXT 导入编码分支/导出/历史点击为已实现未实测（rc.1 新增 `ReadTextAuto014` 未单独单测） |
| 人声分离独立页 | 旧 workbench 页（未路由） | 五模型、三轨试听/静音/独奏/音量、模型说明、分轨/全部导出、送入变声、数据集副本、取消 | 已实现且测试通过（去伴奏 UI 全链路 + 取消；其余四模型 CLI）：去混响/去混响（激进）/去伴奏（激进）/提主旋律各 exit 0，2.0s 44.1k 双轨输出，主轨峰值 0.3845/0.3839/0.3835/0.3836；批量多组/全部导出/静音独奏混音效果/送入变声按钮未逐项自动化（已实现未实测） |
| 数据集副本隔离 | — | 文档目录新副本，原数据集只读 | 已实现且测试通过：`creator014`（原目录字节/文件数不变，副本含原文件+主/辅轨） |
| 旧 `workbenchPage014` 误用 | — | 仅 `modelToolsPage014()` 调用；旧 `modelLibraryPage()`/`workbenchPage014("TTS"/"人声分离")` 未路由 | 代码审计通过（`Select-String` 仅 1 处生产调用） |

## G. 打包、安装与发布工程

| 交付物 | 0.1.3 | 0.1.4-rc.1 | 状态 / 证据 |
|---|---|---|---|
| 完整免安装 ZIP | 有 | `TimbreFacet-0.1.4-Windows-x64.zip`：app/docs/tools/_base/webui 283 文件+10 assets/ffmpeg/pymss 9 权重/`runtime/python` | 最终构建产物校验结果见 `release/0.1.4/RELEASE-MANIFEST.md` |
| 独立 PythonRuntime 归档 | 有（Setup 需手动解压） | `TimbreFacet-0.1.4-PythonRuntime-x64.zip`（`runtime/python/**`） | 同上 |
| 分离权重包 | 无（需手动复制 assets） | `TimbreFacet-0.1.4-SeparateWeights-x64.zip`（`assets/pymss_weights/*.ckpt|*.yaml`） | 同上 |
| Setup 离线安装 | 嵌入主程序/WebUI/_base，需手动解压 runtime 与复制 assets | 嵌入主程序/docs/tools/_base/WebUI；自动校验并解压同目录/上级目录的两个资源包到安装目录；支持 `/currentUser <dir>` 静默安装、卸载清理清单 | 构建并测试（结果见 RELEASE-MANIFEST） |
| SHA256 清单 | 有 | 覆盖 ZIP/Setup/runtime/权重包与关键产物 | 同上 |
| 第三方许可/权重来源 | 有 | 保留 LICENSE.txt 汇总 + docs/native-notices；权重来源见 `docs/pymss-sha256.txt` 与 manifest | 同上 |

## H. rc.2 增量（2026-12-27，HEAD 8a978b4 + rc.2 WIP）

| 功能/修复 | 状态 | 证据 / 边界 |
|---|---|---|
| Setup 受管载荷校验 + 可恢复迁移事务 | 已实现且测试通过 | `tests\setup014.ps1` 10 PASS（锁定载荷、提交前后退出恢复、硬链接/符号链接/修改文件保护、隔离 HKCU 卸载）；完整 13 GB 静默安装未重跑 |
| 部署清单强制当前版本 CHANGELOG、完整文件集合/名称/链接校验 | 已实现且测试通过 | `installer_catalog014.py` 暂存构建 `32607 files`；负向 fixture 拒绝暂存多文件/归档多条目；`tools\legacy...` 不变 |
| 数据集副本源树外计划/校验/取消/链接穿越拒绝 | 已实现且测试通过 | `tests\dataset014.ps1` 14 PASS |
| 任务历史筛选清理确认与持久化 | 已实现且测试通过 | `tests\history014.ps1` 30 PASS |
| 音色库共享模型资产保护、分类/搜索动作 | 已实现且测试通过 | `tests\library_safety014.ps1` 23 PASS；`library014.ps1` PASS；收藏/封面/物理删除点击流仍未逐项自动化 |
| 训练索引绑定同一 voice graph、共享导出安全替换 | 已实现且测试通过（针对性） | `alias014` 8 PASS（真实 rc2_multi 训练图 speaker 0/1）；`test_export014` 2 项 OK；完整真实训练未在 rc.2 重跑 |
| 分析 scope 全样本/有界后台/时间顺序 FFT-F0 | 已实现且测试通过 | `scope014.ps1` FAILURES=0、mean 1.096 ms/p95 1.497 ms、900 包无 gaps、回绕无旧样本、队列有界；`analysis014.ps1` PASS |
| 裁切控件/撤销历史/急停窗口 | 已实现且测试通过 | `desktop014.ps1` 63 PASS、FAILURES=0；`ui014.ps1` PASS（标题 0.1.4-rc.2） |
| MMCSS AudioTask（实时 worker/回放/推理子进程） | 已实现且测试通过 | IPC 回放三次日志均 `SCHEDULER replay_mmcss=1 priority=13`；不支持 MMCSS 时保持原优先级（代码路径，未在缺 avrt 环境实测） |
| Python F0 notify-event + 管道写入字节检查 | 已实现且测试通过（GPU/DirectML） | CREPE 140 ms / 20 s：runs=142、over/under/fault=0、child exit_code=0；CPU 后端/多模型/长时未测 |
| Python F0 与 encoder 并行 | 已实现且测试通过 | CREPE 140 ms 20 s 单帧均值约 89–93 ms，over_budget=0；Harvest 仍因 pyworld 吞吐不达标 |
| Python F0 健康子进程 800 ms 关闭宽限 | 已实现且测试通过 | FCPE/CREPE 回放 `CLOSE ... exit_code=0 result=COMPLETE`；故障/在途仍 250 ms（代码路径） |
| 暂存不改写硬链接配置 | 已实现且测试通过 | `fsutil hardlink list` 仅暂存路径（nlink=1）；源 venv `pyvenv.cfg` 哈希保持 |
| 发布目录不可覆盖 / 复用 packs / 跨卷 ZIP / 全量 SHA | 已实现且测试通过（暂存 + 最终构建记录） | 暂存构建 exit 0；`TF_REUSE_PACKS014`、`TF_WINDOWS_ARCHIVE_DIR014` 实跑；最终字节/SHA/ZIP 复验见 `release\0.1.4-rc.2\RELEASE-MANIFEST.md` |
| FFmpeg GPLv3 文本与审计 | 已实现且核对 | `docs\RC2-LICENSE-AUDIT.md`、`docs\native-notices\GPL-3.0.txt`；`LICENSE.txt` 拼接；随包文档 |
| IPC 队列回放 FCPE/CREPE | 已实现且测试通过 | FCPE 20 s/90 ms exit 0；CREPE 20 s/140 ms exit 0 |
| IPC 队列回放 Harvest | 测试失败（性能边界） | Harvest 20 s/140 ms exit 8（15 超预算/2 欠载）；5 s/90 ms exit 18（fault8）。详见 TEST-REPORT 5.3 / KNOWN-ISSUES 5.1 |
| 真实训练、完整 Setup 静默安装、长稳、真实麦克风、Voicemeeter/CABLE | 未在 rc.2 重跑 | 边界见 KNOWN-ISSUES 第 5 节；不把 rc.1 记录当作 rc.2 新验证 |
