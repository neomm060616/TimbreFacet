# TimbreFacet 0.1.4-rc.2 回归修复与发布进度

2026-12-27 · 分支 `feature/ui-0.1.4` · rc.2 代码起点 `8a978b4`（本地提交见 `git log` 最后一条 `release: TimbreFacet 0.1.4-rc.2 ...`）。仅本地构建/验收；未 push、未创建远端 Tag、未发布 Release；未修改 0.1.2/0.1.3 工程与 `release/0.1.3`；未覆盖 `release/0.1.4` 的 rc.1 产物。

## 1. 纳入 rc.2 的九个修复提交（e5277ce..8a978b4）

| 提交 | 修复内容 | rc.2 验证 |
|---|---|---|
| `e5277ce` | Setup 先校验受管载荷与目录迁移事务，再清理旧目录；新增 `SetupDeployment014.cs` / `SetupTransaction014.cs` / `LocalPaths014.cs`，`installer_catalog014.py` 从构建资源生成可信部署清单 | `tests/setup014.ps1` 全 PASS；打包时清单核对 32,607 条 |
| `c6f08b5` | 数据集副本先在源树外做计划与校验，可取消；拒绝 junction/symlink 穿越与源树内目标 | `tests/dataset014.ps1` 全 PASS（锁定/已存在/无效输入/链接/原文件哈希） |
| `c1b14af` | 任务历史按筛选结果清理前确认并持久化，不丢失活动或清理期间新增任务 | `tests/history014.ps1` 30 PASS |
| `cca0aa5` | Setup 部署清单强制包含当前版本的 `CHANGELOG-<VERSION>.md` | `tests/setup014.ps1` PASS；最终 Setup 编译 |
| `be40fca` | 音色库保护共享模型资产（硬链接/共享 graph 删除前确认），修复分类与搜索动作可用性 | `tests/library_safety014.ps1` 23 PASS；`tests/library014.ps1` PASS |
| `2df076d` | 训练导出/索引绑定到同一 voice graph，speaker 索引按自身模型解析，共享导出安全替换 | `tests/alias014_probe` 8 PASS；`tests.test_export014` 2 项 OK |
| `89e9220` | 新增生产 `AiWorker` 队列/Bridge 的定时、哈希校验语音回放测试 `tests/ipc014.*` | 本文件第 3 节实测 |
| `6d4be51` | 分析视图保留全部 scope 样本，后台分析有界，FFT/F0/声谱图按时间顺序绘制，环形回绕后不读旧样本 | `tests/scope014.ps1` PASS（FAILURES=0）；`tests/analysis014.ps1` PASS |
| `8a978b4` | 恢复被裁切控件、保留撤销历史、急停改由自有 WPF 窗口承载 | `tests/desktop014.ps1` PASS（FAILURES=0）；`tests/ui014.ps1` PASS |

## 2. rc.2 WIP 审计与保留改动

### 2.1 运行时/原生

- `src/bridge084.hpp` 新增 `AudioTask014`：仅在实时 worker、IPC 回放线程与推理子进程 `serve()` 线程申请 MMCSS `Audio` 任务；`avrt.dll` 从 System32 加载，申请失败保持原优先级；析构 `AvRevertMmThreadCharacteristics` 后释放库。`ai_worker.hpp` / `inference084.hpp` / `tests/ipc014.cpp` 已接入。实测回放线程 `priority=13`、`replay_mmcss=1`。
- `src/python_f0.hpp` + `tools/f0_worker.py`：父进程创建可继承的自动复位事件，命令行传 `--notify-event <HANDLE>`，子进程在 `stdout.flush()` 后 `SetEvent`；父进程 `CreateProcessW` 后清除自身句柄继承位，等待 `{proc, ready}`（16 ms 上限）并在每次 `PeekNamedPipe` 前由事件唤醒。`WriteFile` 现在检查实际写入字节数（4 与 9680×4）。未传事件时保持原轮询路径。
- `src/rvc.hpp`：`useF0 && gpu && (useOnnx || requestedF0==4 || requestedF0==5)` 时异步启动 encoder；Python F0 只读同一 PCM 窗口并写局部 `hz[]`，与 encoder 无共享写入。CPU 路径仍顺序执行。
- `src/bridge084.hpp` 析构：仅在最后一个请求已 ack、无错误且 `actualF0>=4`（Python F0）时把子进程退出宽限提高到 800 ms；故障/在途请求仍为 250 ms 后强杀。CREPE/FCPE 回放均观测到 `CLOSE ... exit_code=0`。
- `src/ai_worker.hpp` / `src/inference084.hpp` 仅新增 `AudioTask014` 局部对象，其余逻辑未变。

### 2.2 暂存与打包

- `tools/stage_runtime.py`：`private_config()` 仅在目标已存在、内容相同且 `st_nlink==1` 时跳过；否则写临时文件后 `os.replace`，不原地改写硬链接的 `python312._pth` / `pyvenv.cfg`。`stage()` 拒绝源/目标 symlink 与解析后位置不一致的暂存目录；`.pyc`/`.part`/`pyvenv.cfg`/`.lock` 仍排除，venv 与权重同卷硬链接。
- `tools/installer_catalog014.py`：新增 `validated()`（正斜杠相对路径、拒绝 `..`/绝对路径/控制字符/`<>"|?*`、Windows 保留名、重复名）与 `local_path()`（`resolve(strict=True)==absolute()` 且为文件，拒绝重解析/符号链接）；每个 pack 条目必须在暂存集合中且去重后归档不得遗漏暂存文件；拒绝 zip 目录项、`orig_filename` 不一致与 symlink 条目；清单写临时文件后 `os.replace` 原子替换。
- `build.ps1`（保持 UTF-8 BOM `EF BB BF`）：已有 `RELEASE-MANIFEST.md` 的 OutputRoot 直接拒绝；`TF_REUSE_PACKS014` 既用于同卷不可变资源硬链接，也用于只读复用 rc.1 的 PythonRuntime/SeparateWeights 归档；`TF_WINDOWS_ARCHIVE_DIR014` 把完整 ZIP 写到其他卷并在 OutputRoot 建符号链接；`Copy-ImmutableResource014` 对已存在目标比对哈希，不一致即失败；WebUI 暂存禁止重解析点并核对 283 文件精确集合；`SHA256-<packageVersion>.txt` 改为归档 + Setup + `$files` 全部内嵌文件 + 分离权重的相对路径 SHA256（UTF-8 无 BOM）。`$appFiles` 已覆盖当前全部业务 partial class（含 `DatasetCopy014`/`LibrarySafety014`/`LocalPaths014`；不含 Setup/Installer/生成文件）。
- `$packageVersion` 逻辑：`-Version 0.1.4` 通过（`requestedVersion==Version`），`DisplayVersion=0.1.4-rc.2`，产物名为 `TimbreFacet-0.1.4-*`；`-Version 0.1.4-rc.2` 也通过（`requestedVersion==displayVersion`），产物名带 `-rc.2`。本次发布用 `-Version 0.1.4` + 独立 OutputRoot `release\0.1.4-rc.2`，避免覆盖 rc.1。
- 许可：`build.ps1` 将 `docs/native-notices/GPL-3.0.txt` 并入 `LICENSE.txt`，并把 `docs/RC2-LICENSE-AUDIT.md` 加入 `$releaseDocs` 与 Setup 内嵌清单。新增文件均为真实内容：FFmpeg 9.1-essentials_build-www.gyan.dev（实测哈希/配置见审计），GPLv3 全文 35,821 字节。

### 2.3 审计发现与处理

- WIP 未引入编译错误或警告；`-Stage Native`、`-Stage App` 均 exit 0，仅有原有 CS 警告（CS1998/CS0219/CS0649/CS0169/CS0414）。WIP 全部保留，无回退。
- `tests/_portable.ps1` 更新为优先 `release\0.1.4-rc.2\免安装版`，其次 `release\0.1.4\免安装版`，保持 `TF_PORTABLE` 最高优先级。
- `tests/ui014.ps1` 首次运行失败是**测试环境残留**：一个 19:50 启动的 rc.1 `TimbreFacet.exe`（`release\免安装版\免安装版\TimbreFacet.exe`，PID 29924）占用单实例 mutex，导致 `startup014_probe` 等待主窗口超时。结束该残留进程后重跑 PASS，标题 `音棱 TimbreFacet 0.1.4-rc.2`。
- `tests/scope014.ps1` 首次调用未提供已存在的 `-OutputWav`，`Resolve-Path` 立即失败；按探针设计（输入/输出两路真实 WAV 对照）改为已存在的 `build\rc2\after-first\inferred.wav` 后重跑 PASS。非产品缺陷。

## 3. 真实测试记录（rc.2 源码构建）

测试环境：Windows 11 x64 中文、Windows PowerShell 5.1、.NET Framework 4.8、MinGW g++、系统 Python 3.15（unittest）、随包 Python 3.12.16 venv、RTX 4060 Laptop DirectML、SAPI Huihui/Zira。测试使用独立构建暂存 `build\rc2\stage-release\免安装版`（同一 rc.2 源码，Native/App/Installer exit 0；测试结束后最终发布另行构建到 `release\0.1.4-rc.2`），未向用户真实配置写入。所有命令在 `源码` 根目录，`TF_PORTABLE` 指向暂存便携版。

### 3.1 基础回归

| 项目 | 结果 | 关键输出 |
|---|---|---|
| `tools\check_sync.ps1` | PASS exit 0 | `check_sync OK: VERSION=0.1.4 workbench sha256=90a71cc4b5fd6b58cf6c1f668708c95679ff54c39f346cc1cd716559faf4f9ea` |
| `tests\host_protocol.ps1` | PASS exit 0，7/7 | 7 行 `PASS host protocol: ...` |
| `tests\test_rvc_math.cpp`（g++ 编译运行） | PASS exit 0 | `PASS rvc math: protect=0.50 zero diff, protect=0 keeps orig, indexRadius fallback, missing rmvpe -> PM` |
| `python -m unittest tests.test_workbench tests.test_import_voice_cli tests.test_export014` | PASS exit 0 | `Ran 14 tests in 1.527s` / `OK` |
| `tests\ui014.ps1` | PASS exit 0（35.33 s，重跑） | `PASS actual Main entry title=音棱 TimbreFacet 0.1.4-rc.2 splash=True elapsed_ms=1166`；`splash=False elapsed_ms=699` |
| `tests\studio014.ps1` | PASS exit 0 | expert live mode / preset saved / A/B swap / console page / closed |
| `tests\analysis014.ps1` | PASS exit 0 | `display F0 ... 440.367 / 657.5342`、FFT 4096 Hamming、静音 NaN、控件渲染 |
| `tests\train014.ps1` | PASS exit 0 | workbench opens、dataset scan valid wav 1s、project saved |
| `tests\library014.ps1` | PASS exit 0 | single/multi/broken scan、card view、broken diagnostic、search/filter |
| `tests\task014.ps1` | PASS exit 0 | 任务状态机/重试/失败释放/面板渲染全部 PASS |
| `tests\creator014.ps1`（默认，含本地 QA_RC2） | PASS exit 0（19.71 s） | 101 行 PASS、0 FAIL；真实 MediaPlayer/SAPI/分段合并/TTS→RVC `4.173 秒 ... F0 PM`、原生单/批量/分离/取消 |
| `tests\test_config_migration014.ps1` | PASS exit 0 | fresh/0.1.3 迁移/损坏/26→29/中文空格路径 |
| `tests\test_offline_cli.ps1` | PASS exit 0 | `pitch0=0 pitch4=4 f0Used=pm protect=0.33 size0=576044 size4=576044` |
| `tests\test_f0_fallback.ps1` | PASS exit 0 | corrupt/missing rmvpe → `f0Used=pm, fallback=True, output=576044` |
| `tests\test_protect_steps.ps1` | PASS exit 0 | `steps=51 rounded=29` |
| `tests\test_auto_index.ps1` | PASS exit 0 | valid features.f32 binds; invalid size clears |
| `tests\test_base_filter.ps1` | PASS exit 0 | `baseFiltered=True`、Setup dynamic CHANGELOG name |
| `tests\test_native_inference.ps1 -InputWav build\speech.wav` | PASS exit 0 | `完成 · 6.000 秒 · 峰值 -3.26 dB · RMS -19.37 dB · 4712 ms · F0 PM · 输出 48000 Hz`；`outputExists=True size=576044` |

### 3.2 rc.2 专项

| 项目 | 结果 | 真实记录 |
|---|---|---|
| `tests\build_ipc014.ps1` | PASS exit 0 | 编译 `build\rc2\ipc-host\ipc014.exe` 并输出源代码/二进制哈希 CSV |
| IPC 回放 FCPE 20 s / 90 ms（`ipc014.ps1 -Algorithm 3 -Chunk 90 -Seconds 20 -Model QA_RC2`） | PASS exit 0 | `READY ... gpu=1 hop=4320 init_s=4.0593`；`SCHEDULER replay_mmcss=1 priority=13`；`END ... elapsed_s=20.029931 runs=222 over_budget=0 underruns=0 stalled_samples=0 fault=0 ... peak=0.879965 late_wakes=0 max_wakeup_ms=1.897400`；`CLOSE ... exit_code=0 result=COMPLETE` |
| IPC 回放 CREPE（Python F0）20 s / 140 ms | PASS exit 0 | `READY ... hop=6720 init_s=24.83`；`SCHEDULER replay_mmcss=1 priority=13`；`END ... elapsed_s=20.000087 runs=142 stats=142,89.179093,90.651802,92.802002,93.191597,0,0 over_budget=0 underruns=0 stalled_samples=0 fault=0 ... peak=0.865217 late_wakes=0`；`CLOSE ... exit_code=0 result=COMPLETE`。证明 `--notify-event` 成功路径、Python F0 与 encoder 并行、健康子进程 800 ms 宽限、MMCSS。 |
| IPC 回放 Harvest（Python F0）20 s / 140 ms | **FAIL exit 8（INCOMPLETE）** | `END ... elapsed_s=20.017714 runs=142 stats=142,126.984233,142.649689,152.797195,155.695297,15,0 over_budget=15 underruns=2 stalled_samples=480 fault=0 ...`；`CLOSE ... exit_code=0 result=INCOMPLETE`。完整跑完无崩溃，但吞吐不达标。 |
| IPC 回放 Harvest 5 s / 90 ms | **FAIL exit 18** | `END ... elapsed_s=1.092663 runs=8 over_budget=5 underruns=3 stalled_samples=4560 fault=8`；`CLOSE ... exit_code=0 result=INCOMPLETE`；`fault8 ... wakeup_late_ms=0.1724`。 |
| IPC 回放 Harvest 20 s（WIP 先前记录 60 s 亦失败） | 失败 | WIP 留存的 `build\rc2\short-rc2a.out`：Harvest 60 s→1.0 s 即 fault8；CREPE 90 ms→3.88 s fault8、child exit 7；其他 PM/YIN/RMVPE/FCPE 60 s 通过。 |
| `tests\setup014.ps1`（受管载荷/迁移事务/链接保护 fixture） | PASS exit 0 | 10 行 PASS；`isolated HKCU, links, uninstall, payload and user data` |
| `tests\dataset014.ps1` | PASS exit 0 | 14 PASS；锁定失败、已存在目标、无效输入、junction/symlink 穿越拒绝、原文件哈希保持 |
| `tests\history014.ps1` | PASS exit 0 | 30 PASS；筛选清理后活动/新增任务与副本仍存在，重启仍干净 |
| `tests\library_safety014.ps1` | PASS exit 0 | 23 PASS；搜索、卡片/列表、隐藏保留文件、实时/离线应用 |
| `tests\scope014.ps1`（输出用已存在的 inferred.wav） | PASS exit 0 | `FAILURES=0`；`analysis timings n=90 mean_ms=1.096 p95_ms=1.497`；900 包无 gaps、回绕后无旧样本、队列有界且报告丢弃 |
| `tests/alias014_probe`（2/3 参数，含真实训练 rc2_multi/rc2_multi_s1 图） | PASS exit 0 | 8 行 PASS；speaker 0/1 索引各自绑定同 graph 的 `features.f32`（838,656 字节） |
| `tests\desktop014.ps1` | PASS exit 0 | 63 行 PASS；`FAILURES=0`；F0 下拉全部六算法绑定、宽度/裁切检查 |
| `installer_catalog014.py` 负向 fixture（`build\rc2\rc2-tests\catalog_negative.py`） | PASS exit 0 | 合法 3 文件 exit 0；暂存多文件→`pack omitted staged files`；归档多条目→`ValueError: runtime/python/ghost.py` |
| 打包（暂存 Installer 构建） | PASS exit 0 | `staged ... base_copied=2820 venv_files=29465 venv_linked=29465 weights_files=0 weights_linked=9`；`Setup verified content inventory: 32607 files`；`Packaged ...\安装包\TimbreFacet-0.1.4-Setup-x64.exe` |
| 硬链接配置保护 | PASS | `fsutil hardlink list` 对暂存 `runtime\python\python312._pth` 与 `pyvenv.cfg` 各只返回暂存路径（nlink=1）；源 `webui\rvc_webui\.venv\pyvenv.cfg` 保持原 uv 内容（SHA256 `e7e5fd341f1e6d2cb6950b557508d24ed8c67f8bf8dd6cde51cbc9b8fefdc0ab`） |
| 目录编码/appFiles | PASS | `build.ps1` BOM=`EF BB BF`；`appFiles` 覆盖所有业务 partial class，新增 `DatasetCopy014`/`LibrarySafety014`/`LocalPaths014` 均在列 |

### 3.3 未实测/未重跑

- `tests\test_native_training.ps1` 真实训练（40k/v2/F0/1 epoch 等）未在 rc.2 重跑；rc.2 训练改动由 `alias014`（真实训练图索引绑定）与 `tests.test_export014`（隔离导出）覆盖，rc.1 训练记录保留在 TEST-REPORT 第 2.5 节。
- `tests\live_probe.ps1` 真实麦克风、8 小时/24 小时长稳、Voicemeeter/CABLE 路由、`stream_soak` 未在 rc.2 重跑。
- Setup 完整静默安装（约 13 GB 解压）未在本机重跑：C 盘可用约 14.4 GB、E 盘约 5 GB，完整安装会挤满系统盘；rc.2 用 `setup014` fixture（真实 `SetupDeployment014`/`SetupTransaction014` + `installer_catalog014.py`）验证逻辑，并对最终 Setup 内嵌 `Packs014` 元数据与外部 ZIP 做字节/哈希核对。
- Harvest 实时吞吐未达标（90 ms/140 ms 分块均出现超预算，90 ms 另有 fault8）；CREPE 冷启动约 24.8 s、90 ms 分块仍 fault8，140 ms 分块通过。属于已知性能边界，不声称全算法实时达标。
- Python F0 在 CPU 后端、多模型/多 session、长时回放下的事件/句柄行为未测；仅验证 GPU DirectML/DML 路径（与 rc.2 改动一致）。

## 4. 最终发布

最终命令（见 `release\0.1.4-rc.2\RELEASE-MANIFEST.md` 记录）：

```powershell
$env:TF_REUSE_PACKS014='E:\实时变声器\软件\TimbreFacet-0.1.4-dev\源码\release\0.1.4'
$env:TF_WINDOWS_ARCHIVE_DIR014='C:\TimbreFacet-0.1.4-rc.2-archive'
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage All -Version 0.1.4 -OutputRoot '.\release\0.1.4-rc.2' -RuntimeRoot '.\build' -CredentialRoot '.\vendor'
```

- 输出目录 `release\0.1.4-rc.2\`；完整 Windows ZIP 在 C 盘归档目录，目录内同名文件为符号链接（见 README 与 MANIFEST）。
- 源码审查包：`release\0.1.4-rc.2\TimbreFacet-0.1.4-rc.2-SourceReview.zip`（不含 GB 资源）。
- 最终产物字节数、SHA256、ZIP CRC/关键文件校验、Setup 内嵌资源包元数据核对、最终编译/测试日志路径与提交 hash 见 `RELEASE-MANIFEST.md` 与 `SOURCE-REVIEW-README.md`。
