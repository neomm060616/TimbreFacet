# TimbreFacet 0.1.4-rc.1 / rc.2 综合审计与回归测试报告

> 本文件第 0–4 节为 2026-12-24 的 **rc.1** 记录（保留原文）；**rc.2 的修复、真实测试与未实测项见第 5 节（2026-12-27）**。rc.2 最终发布产物字节数/SHA256/ZIP 校验见 `release\0.1.4-rc.2\RELEASE-MANIFEST.md`。

2026-12-24 · 分支 `feature/ui-0.1.4`，起点 HEAD `b5a5d50`（alpha.6），rc.1 修订后本地提交见最终 git 记录。仅在本地构建/验收；未 push、未创建远端 Tag、未发布 Release；未改动 `TimbreFacet-0.1.3-dev` 与 `0.1.2` 原工程/归档（对 0.1.3 只做了读取与临时目录复制）。
环境：Windows 11 x64 中文（ACP 936）、Windows PowerShell 5.1 + PowerShell 7、.NET Framework 4.8、MinGW-w64 g++、系统 Python（unittest）、RTX 4060 Laptop（DirectML）、Realtek 内置麦克风、SAPI Huihui/Zira。
源码路径含中文：`E:\实时变声器\软件\TimbreFacet-0.1.4-dev\源码`。

## 0. 交付结论总览

| 类别 | 内容 |
|---|---|
| 已实现且测试通过 | 编译（App/Native/Package 最终构建）；check_sync；host_protocol 7 项；rvc_math；unittest 12 项；配置迁移（0.1.3→0.1.4 五场景 + 旧链式）；auto index；_base 过滤；protect 自愈；F0 回退；离线 CLI；原生推理页；原生训练页 40k/v2/F0/单说话人/1 epoch 与导出；模型工具 merge/info/inspect、extract（原始 G_*.pth）；融合模型离线 CLI；UI 探针 ui014/studio014/analysis014/train014/library014；rc.1 新增 task014；creator014 基础与 `TF_ALPHA6_FULL=1`（真实 MediaPlayer/SAPI 两语音/分段合并/隔离副本/原生单次+批量+取消/真实 pymss 去伴奏+取消/TTS→RVC）；其余四个分离模型 CLI；实时 FCPE 麦克风 30s + 同模型 10s；性能近似对照；最终 ZIP/SHA256/CRC 与 Setup 静默自动部署（见 RELEASE-MANIFEST） |
| 已实现未实测 | 见 KNOWN-ISSUES 第 1 节（物理 DPI/多屏、循环回绕/鼠标拖拽、推理预设点击、批量/标点 TTS、大部分音色库操作、训练其它规格、长稳、Voicemeeter 路由、Setup GUI 点击/卸载交互等） |
| 测试失败 | `stream_soak` 共享内存回放两版均 bridge fault 6（exit 16）；0.1.3 live_probe 10s 因 f0 遥测槽位=0 断言 exit 6（音频运行正常）；extract 传入已打包 .pth 的上游 AttributeError（输入类型限制，已加明确提示）；test_native_training.ps1 首次因脚本 BOM 误判（已修复重跑 PASS） |
| 设备限制 | GPU 使用率/显存无遥测；仅一块 Realtek 麦克风与 RTX 4060 Laptop DirectML；无多显示器物理 DPI；仅 Windows 11 x64 |
| 未完成 | 8h/24h 长稳、Voicemeeter/CABLE 端到端、完整多说话人/多规格训练、全部模型工具取消、音质/ASR/SDR 评估、代码签名与 Windows 10 实机 |

## 1. 代码审计（静态 + 真实运行验证）

扫描范围：`src\*.cs`（含 alpha.6 新文件 `Task014.cs`、`AudioPlayer014.cs`、`Creator014.cs`、`Separate014.cs`、`Tts014.cs`，修改的 `InferencePage.cs`/`InferenceHost.cs`/`Workbench.cs`/`Workspace014.cs`/`TrainHost.cs`/`Entry.cs`/`App.cs`/`EngineState.cs`）、`tools\*.py|ps1`、`tests\*.cs|ps1`。

扫描结果：
- 占位/模拟/TODO/FIXME/NotImplemented：`src\*.cs` 无命中；无假进度/模拟波形/模拟电平（`AudioPlayer014` 波形来自 WAV 样本或原生 `decodeFile`；任务耗时来自 `Stopwatch`/时间戳；训练监控来自 worker 日志）。
- 在线依赖：`src\*.cs` 无 `http://`/`https://`（除 XML 命名空间）；TTS 用本机 `System.Speech`，分离/推理/训练用本地进程与本地权重；无 WebUI 启动。
- 硬编码开发路径：`src`/`tools`/`tests` 扫描发现 `tools/install_rvc_env.py` 的 `ROOT = E:\...0.1.3-dev`（开发用环境安装脚本，不随发行包）→ 已改为按 `__file__` 推导。
- 空按钮/仅跳转按钮：`task014_probe` 验证三创作页、任务面板按钮；`creator014` 验证推理/分离/TTS 主要按钮均有真实 Action；`Workbench` 的 `start`/`cancel` 绑定真实 `Process/Job`；`workbench()` 仅按 kind 转到新 TTS/分离/模型工具页（不再进入旧通用页）。
- 旧页误用：`workbenchPage014` 全源码仅 1 处生产调用（`Workbench.cs: modelToolsPage014()`），第 9/10 页已切到 `ttsPage014()/separatePage014()`；`InferencePage.modelLibraryPage()` 与 `workbenchPage014` 内 TTS/分离分支未被路由（遗留代码，见 KNOWN-ISSUES 第 4 节）。
- 事件订阅/定时器/后台线程：`DispatcherTimer` 仅 `AudioPlayer014`（播放中启动、停止/暂停/结束时停止）、分析视图（离开页面停止、仅窗口存在时）与主窗 100ms 状态定时器；`Process` 均有 `Dispose`/Job 取消；`Task.Run` 的长任务（推理、训练、分离、TTS、模型工具）通过 `CancellationToken`/Job 取消并在 `finally` 复位 `busy`。

rc.1 已修复的真实问题：

| # | 文件 | 问题 | 修复 |
|---|---|---|---|
| 1 | `src/Creator014.cs`、`InferencePage.cs`、`Separate014.cs`、`Tts014.cs` | 每次结构重建都 `new AudioPlayer014` 并加入 `creatorPlayers014`，旧播放器的 MediaPlayer/DispatcherTimer/波形引用在会话内累积（内存与句柄泄漏） | 新增 `RetireCreatorPlayers014()`：三个创作页构建前 `Shutdown()` 并清空旧播放器；`ShutdownCreatorPlayers014()` 仅用于窗口关闭；`StopCreatorAudio014()` 仅停止不销毁（用于试听互斥） |
| 2 | `src/Task014.cs` | `taskPanel014()` 末尾误调 `refresh()`（音频设备重扫，会清错误/离开预览），不是刷新任务面板 | 改为 `RefreshTasksSoon014()` |
| 3 | `src/Task014.cs` | 任务历史保存完整日志（单条可达 160 KB×60 条）导致 `preferences.json` 膨胀、每次签名 `json.Serialize(conf)` 变慢 | 历史日志只保留尾部 6000 字符；实时行仍保留完整日志上限 |
| 4 | `src/InferenceHost.cs` | 批量推理结束摘要按循环内计数器统计，UI 取消的“等待”项未计入“已取消”，可能出现“成功 0/失败 0/已取消 0” | 结束后按 `jobs` 真实状态重算 success/failed/cancelled |
| 5 | `src/InferencePage.cs` | 批量运行中“开始推理”仍可点（点击后静默 return）；共享模式说明称 Speaker 与实时联动，实际取离线 Speaker 快照 | 批量运行时按钮禁用并显示“批量运行中…”；共享模式说明改为准确描述（音高/检索/保护读写实时 Mix，索引写实时 Mix，Speaker 取离线选择并在启动时写入快照） |
| 6 | `src/Tts014.cs` | 文本编辑时不更新“当前文本将分为 N 段”；输出路径为空仅改状态不改 error；TXT 导入默认按 UTF-8/BOM，中文 ANSI TXT 可能乱码 | 抽取 `updateSeg` 并在 TextChanged 调用；空路径同时设置 error；新增 `ReadTextAuto014()`（UTF-16/UTF-8 BOM→严格 UTF-8→系统 ANSI/GBK） |
| 7 | `src/EngineState.cs` | Speaker 选择器仅在单次推理忙时禁用，批量推理中仍可改 | 增加 `!inferenceBatchBusy` |
| 8 | `tools/install_rvc_env.py` | 硬编码 `E:\...0.1.3-dev` 开发路径 | 按脚本位置推导 `SOURCE_ROOT/ROOT` |
| 9 | `tools/rvc_model_tools.py` | extract 传入已打包 .pth 时抛上游堆栈（`dict.half`），用户难以理解 | 预检打包模型并抛出明确中文提示，要求原始 `G_*.pth`；用 `G_13.pth` 验证正常路径仍成功 |
| 10 | `tests/*`、`tools/runtime_archive.ps1`、`build.ps1` | 测试/脚本无 UTF-8 BOM 在 Windows PowerShell 5.1（ACP 936）下中文乱码；测试硬编码 `release\免安装版`；性能/任务/配置探针相对路径假设 `release` 下仅两级 | 为全部 ps1 补 UTF-8 BOM；新增 `tests/_portable.ps1` 统一解析（`TF_PORTABLE` → `release\0.1.4\免安装版` → `release\免安装版`）；探针用项目根探测；新增 task/perf/config014 探针 |

审计中确认但保留（非缺陷/边界）：
- `workbenchPage014("TTS"/"人声分离")` 与 `modelLibraryPage()` 为未路由遗留代码（见 KNOWN-ISSUES 第 4 节）。
- `speakerFile()` 在缺少索引转换产物时会同步调用 `speaker_index.py`（最长 60 秒）；这是 0.1.3 既有设计，未改。
- `TrainHost.onTrainLine`、`Separate014`/`Tts014` 的 `Dispatcher.BeginInvoke` 在窗口关闭后可能抛 `TaskCanceledException`，已由 `try/catch` 保护。
- `AudioPlayer014` 的 `MediaPlayer` 事件在 `Shutdown()` 后仍可能由媒体子系统回调；回调只更新已脱离树的控件/字段，无 UI 线程崩溃（探针多轮开关窗口无异常）。

## 2. 复现命令与结果

以下命令均在 `源码` 根目录执行；`powershell` 指 Windows PowerShell 5.1。日志保存在 `build\rc1-logs\`（本地产物，不随发行包）。

### 2.1 编译

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage App    -OutputRoot .\release\0.1.4
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage Native -OutputRoot .\release\0.1.4
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage All -Version 0.1.4 -OutputRoot .\release\0.1.4
```
- App：exit 0，`Compiled ...\release\0.1.4\免安装版\TimbreFacet.exe`（仅既有 CS 警告：CS1998/CS0219/CS0649/CS0169/CS0414）。
- Native：exit 0，`Compiled ...\TimbreFacetCore.dll`。
- 完整 `-Stage All` 最终构建结果、产物字节数与哈希见 `release\0.1.4\RELEASE-MANIFEST.md`（由构建后校验写入）。
- 版本标题：`startup014_probe` 实测 `PASS actual Main entry title=音棱 TimbreFacet 0.1.4-rc.1`。

### 2.2 快速回归（全部 exit 0）

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\check_sync.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\host_protocol.ps1
g++ -pipe -std=c++17 -O2 tests\test_rvc_math.cpp -o build\test_rvc_math_rc1.exe; .\build\test_rvc_math_rc1.exe
python -m unittest tests.test_workbench tests.test_import_voice_cli
```
- check_sync：`check_sync OK: VERSION=0.1.4 workbench sha256=90a71cc4b5fd6b58cf6c1f668708c95679ff54c39f346cc1cd716559faf4f9ea`
- host_protocol：7 行 PASS（hello/format/block、start+四环块、重复命令缓存、紧急停止阻止启动、过期 revision、紧急后新启动、identity 不匹配）。
- rvc_math：`PASS rvc math: protect=0.50 zero diff, protect=0 keeps orig, indexRadius fallback, missing rmvpe -> PM`
- unittest：`Ran 12 tests in 1.432s` / `OK`（Python 3.15 系统解释器；随包嵌入式 Python 受 `._pth` 限制不含源码测试目录，与 alpha.6 相同）。

### 2.3 配置迁移（exit 0）

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\test_config_migration.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\test_config_migration014.ps1
```
- 旧链式：`PASS chain migration: 0.1.2/0.1.0 -> 0.1.3 read-only copy, ThemeImages, 26/29 -> 29`。
- rc.1 场景 A–E 全部 PASS：无配置默认值；0.1.3 迁移（palette=2/dark=True/旧音色A/QA旧预设/qa-model/ThemeImages=1/旧配置哈希不变/备份字节一致）；损坏 JSON（canSave=False/原件保留/.bad）；26 槽自动迁移 29；中文空格路径迁移保存。详见 `docs/MIGRATION-0.1.4.md`。

### 2.4 0.1.3 兼容测试（全部 exit 0）

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\test_auto_index.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\test_base_filter.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\test_protect_steps.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\test_f0_fallback.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests\test_offline_cli.ps1
```
- auto index：`PASS auto index: valid features.f32 binds; invalid size clears`
- base filter：`modelsRoot=...\models\rvc baseFiltered=True` / `PASS _base filter and Setup dynamic CHANGELOG name`
- protect：`steps=51 rounded=29` / `PASS protect steps: 51 steps valid, 28.999998 -> 29, load canSave=true`
- F0 降级：`PASS F0 fallback: corrupt/missing weight -> f0Used=pm, fallback=True, output=576044 bytes`
- 离线 CLI：`PASS offline CLI: pitch0=0 pitch4=4 f0Used=pm protect=0.33 size0=576044 size4=576044`

### 2.5 原生推理 / 训练 / 模型工具（真实）

```powershell
# 临时 QAAlpha6：models\rvc\_qa_test\voice.onnx + models\rvc\_base\content.onnx（测试后删除，不进发行包）
powershell -NoProfile -ExecutionPolicy Bypass -File tests\test_native_inference.ps1 -InputWav build\speech.wav -OutputWav build\rc1-logs\native_inference_out.wav
$env:TF_PROBE_HOME = "$PWD\build\rc1-train-home\0.1.4\Guest"
powershell -NoProfile -ExecutionPolicy Bypass -File tests\test_native_training.ps1 -Dataset 'E:\实时变声器\软件\TimbreFacet-0.1.3-dev\qa_dataset' -Exp qa_rc1_train -Sr 40k -Version v2 -UseF0 1 -F0 pm -TimeoutSec 1500
```
- 原生推理页（inference_probe 使用其隔离 profile 指向 0.1.3 QA 模型 `百灵女声` 只读）：`modelDir=...百灵女声`、`busy=False detail=完成 · 6.000 秒 · 峰值 -3.26 dB · RMS -19.37 dB · 5966 ms · F0 PM · 输出 48000 Hz error=`、`outputExists=True size=576044`、PASS。
- 训练（真实 `rvc_train_worker.py` → 上游 `train/` → 索引 → ONNX）：最终 `busy=False stage=训练完成 · 导出说话人 ID 0 progress=100 error= exportNote=导出说话人 ID 0`，`PASS native training: mode=single sr=40k version=v2 useF0=1 export=1 exp=qa_rc1_train`。
  - 产物：`models\rvc\qa_rc1_train.pth` 55,223,661 B；`models\rvc\qa_rc1_train_added_IVF48_Flat_nprobe_1_qa_rc1_train_v2.index` 5,978,419 B；`models\rvc\qa_rc1_train\voice.onnx` 190,626,445 B、`content.onnx` 121,966,558 B、`features.f32` 5,815,296 B、`voice.meta.json`：speakerId 0 / speakerCount 109 / version v2 / sr 40k / f0 1 / sampleRate 40000 / featureDim 768 / frameSamples 400。
  - 首次运行训练完成但脚本中文正则因无 BOM 误判；补 BOM 后重跑（Resume=1）PASS。训练日志见 `build\rc1-logs\native_training2.log`。
- 模型工具（`runtime\python\python.exe -X utf8 -IBu tools\rvc_model_tools.py`，stdin JSON，工作目录=便携版根）：
  - merge：`{op:merge,a:qa_rc1_train.pth,b:qa_rc1_train.pth,alpha:0.5,sr:40k,version:v2,f0:1,name:qa_rc1_merged}` → exit 0；输出 `qa_rc1_merged.pth` 55,217,325 B + `qa_rc1_merged\voice.onnx`（import_voice JSON：speakerCount 109、sampleRate 40000、featureDim 768、f0 1、frameSamples 400、outputSamples 9600）。
  - 融合模型离线 CLI：`ok:true, duration 6.000, sampleRate 48000, peakDb -0.85, rmsDb -18.62, clipped 0, elapsedMs 5312, f0Used pm, f0Fallback false, indexRows 0`，输出 576,044 B。
  - extract：`G_13.pth`（`webui\rvc_webui\logs\qa_rc1_train\G_13.pth`）→ exit 0，`qa_rc1_extract.pth` 55,217,325 B；已打包 `qa_rc1_train.pth`/`All_Frmvpe.pth` → exit 1（见 KNOWN-ISSUES 第 2 节）。
  - info：`qa_rc1_info.pth` 55,217,261 B，exit 0。
  - inspect：exit 0，输出 `Model information: 1epoch / Sample rate: 40k / Pitch guidance: 1 / Version: v2`。
- 其余四个分离模型（`runtime\python\python.exe -X utf8 -IBu tools\separate.py`，输入 `build\qa_in.wav` 2s，输出 wav，DirectML auto）：
  - 去混响 exit 0（7.3s）→ `qa_in_noreverb.wav`/`qa_in_reverb.wav` 各 705,688 B，44.1k/2.00s/峰值 0.38447 / 0.00105；
  - 去混响（激进）exit 0（6.9s）→ 峰值 0.38385 / 0.00120；
  - 去伴奏（激进）exit 0（6.9s）→ `qa_in_vocals.wav` 0.38346 / `qa_in_instrumental.wav` 0.00107；
  - 提主旋律 exit 0（6.5s）→ `qa_in_main_vocal.wav` 0.38361 / `qa_in_off_vocal.wav` 0.00237。
  - “去伴奏”另由 `creator014` 的 UI 全链路真实验收（见 2.6）。

### 2.6 UI 探针（全部 exit 0）

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\ui014.ps1 -EvidenceDirectory "$PWD\build\rc1-ui014"
powershell -NoProfile -ExecutionPolicy Bypass -File tests\studio014.ps1 -EvidenceDirectory "$PWD\build\rc1-studio014"
powershell -NoProfile -ExecutionPolicy Bypass -File tests\analysis014.ps1 -EvidenceDirectory "$PWD\build\rc1-analysis014"
powershell -NoProfile -ExecutionPolicy Bypass -File tests\train014.ps1 -EvidenceDirectory "$PWD\build\rc1-train014"
powershell -NoProfile -ExecutionPolicy Bypass -File tests\library014.ps1 -EvidenceDirectory "$PWD\build\rc1-library014"
powershell -NoProfile -ExecutionPolicy Bypass -File tests\task014.ps1 -EvidenceDirectory "$PWD\docs\rc1\screenshots"
powershell -NoProfile -ExecutionPolicy Bypass -File tests\creator014.ps1 -EvidenceDirectory "$PWD\docs\rc1\screenshots"
$env:TF_ALPHA6_FULL='1'; powershell -NoProfile -ExecutionPolicy Bypass -File tests\creator014.ps1 -EvidenceDirectory "$PWD\docs\rc1\screenshots"
```
- ui014：0.1.3 迁移备份字节一致；导航 0/4/6/7/9/10/8/11/1；工具页文本保持；训练控件缓存；训练滚动恢复；模型工具真实进程启动/完成（运行中视图导航保留）；旧编号 3/5/2；参数滑杆只更新非重建；主题 0/2/1 + 自定义皮肤复制/导出/导入/应用 + 编辑器预览/保存；5 分辨率×5 缩放×15 视图布局无溢出（脚本未抛错即全 PASS）；640 DIP 自动图标导航；配置持久化+重启；`actual Main entry title=音棱 TimbreFacet 0.1.4-rc.1 splash=True elapsed_ms=1182 working_set=150167552`、`splash=False elapsed_ms=744 working_set=148160512`。
- studio014：expert live mode、preset saved、A/B swap、console page、closed（其余 PASS 行在 `build\rc1-logs\studio014.log`）。
- analysis014：FFT 440Hz→445.3125 Hz、660Hz→656.25 Hz、F0 detected、silence NaN、controls rendered。
- train014：workbench opens、dataset scan valid wav 1.0s、project saved。
- library014：scan single/multi/broken、card view、broken diagnostic、search/filter。
- task014（新增，全部 PASS）：9 个可见导航 id 覆盖 12 页名；go 0/1/4/6/7/8/9/10/11；旧 2/5/3 映射；三创作页标题 + 缓存；第 11 页 process_ckpt 下拉 `merge,extract,info,inspect`；任务 等待→运行→成功/失败/已取消；历史 1 条；重试调用；活动任务拒绝重试；重试/取消 action 调用；实时/高负载互斥三条提示；任务面板渲染行/日志；失败后解除阻塞。截图 4 张（`live-task-manager.png`、`tts-rc1.png`、`separate-rc1.png`、`model-tools-rc1.png`）。
- creator014（基础，未设 `TF_ALPHA6_FULL`，但便携目录有 QAAlpha6 完整模型，故原生可选段全部执行）exit 0：
  - 推理页 2 个 AudioPlayer、所有按钮/批量字段、默认独立参数、编辑只写 `inferMix014`（conf.ai.pitch 不变）、队列命名 `player-test-440_rvc.wav`；
  - 原生单次推理真实 WAV 非静音、任务“推理”运行→成功；单次取消失败记录“已取消”；批量真实成功输出非静音（elapsed 见日志）；批量取消两项均“已取消”且任务记录；退出时释放 busy；
  - 分离页 3 个播放器、5 个真实模型 label、静音/独奏等控件；
  - TTS 列表 2 个语音、控件齐全；真实 MediaPlayer 打开 1.40s、播放推进 586 ms（全量运行 648 ms）、暂停 600→600 ms、停止 0 ms、A/B、区间 0.20–0.60 s；
  - SAPI 中文 Huihui 4.31s 峰值 0.4125；英文 Zira 4.11s 峰值 0.4641；按行 2 段合并 4.96s 峰值 0.6871 + `_seg001/_seg002`；
  - TTS→RVC：`SAPI 已合成中间语音；RVC 完成 · 4.173 秒 · 峰值 -1.03 dB · RMS -19.18 dB · 3582 ms · F0 PM · 输出 48000 Hz`（全量运行 3634 ms），输出非静音；
  - 数据集副本：新目录存在、含原文件+主/辅轨、原 `original.wav` 字节与文件数不变。
- creator014（`TF_ALPHA6_FULL=1`）exit 0：额外真实验收分离取消（`已取消人声分离`，任务“已取消”）与真实 pymss 去伴奏（`分离完成：生成 1 组结果（人声 / 伴奏）`，`sep-speech_vocals.wav` / `sep-speech_instrumental.wav` 均存在，主轨非静音）。
- 截图：`docs\rc1\screenshots\{inference,separate,tts,live-task-manager,tts-rc1,separate-rc1,model-tools-rc1}.png`；alpha1–alpha6 截图保留。

### 2.7 实时与性能

- 0.1.4 实时探针（`tests\live_probe.ps1 -Seconds 30 -Algo 3 -Device 2 -Chunk 140 -Reserve 200`，QAAlpha6，FCPE）exit 0：末行 `sec=30.3 frames=1453680 phase=3 gpu=1 blocks=200 ms=41.72 hop=140 queue=350 under=0 late=0 f0=3 fault=0 in=0.04852 out=0.01728`。
- 0.1.4 同模型 10s（`百灵女声`，放入便携 `models\rvc\A_百灵女声` 测试后删除）exit 0：`blocks=55 ms=47.03 queue=285 under=0 late=0 f0=3 fault=0`。
- 0.1.3 同模型 10s（隔离临时目录运行 0.1.3 发布版副本）：`blocks=53 ms=53.84 queue=335 under=0 late=0 f0=0 fault=0`，exit 6（探针断言 f0 槽位=algo 不满足，见 KNOWN-ISSUES）。
- `stream_soak` 回放两版均 exit 16（bridge fault 6），未得到数据。
- 性能对照详见 `docs\PERFORMANCE-0.1.4.md`（启动/内存/页面切换三轮 + 分析 DSP 20 帧 + 实时指标）。

## 3. 数据与清理

- 0.1.3 原工程/归档未修改；0.1.3-dev 仅作为只读测试输入（qa_dataset、speech.wav、模型权重、stream_soak.exe）被读取。
- 测试临时模型（`QAAlpha6`、`A_百灵女声`、`qa_rc1_train*`、`qa_rc1_merged*`、`qa_rc1_extract.pth`、`qa_rc1_info.pth`）只在测试用便携目录生成，最终发布前全部清理；不进入任何交付物。
- 测试前备份：`D:\TimbreFacet-backup-rc1\src-b5a5d50.zip`（git archive，SHA256 `54C372525EBC9D65EC99B6D2ACB349A44343EC1BCEEA51B20335EBB478043810`）与 `D:\TimbreFacet-backup-rc1\release-0.1.4dev-old-staging`（原 0.1.4-dev 的旧免安装版 staging，32,657 文件 / 12,894,080,252 字节，整体移动保存未删除；真正的 0.1.3 原 release 仍在 0.1.3-dev 目录中未动）。
- 磁盘：E 盘测试前剩余约 12.95 GB（不足以在保留旧 staging 的同时放 12 GB+ 归档），移动旧 staging 到 D 盘备份后 E 盘约 25.0 GB 可用，最终完整打包后以实际剩余空间为准；未删除任何旧版本 release。

## 4. 最终构建与安装验证

最终执行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage All -Version 0.1.4 -OutputRoot .\release\0.1.4
```

产物清单、逐项字节数、SHA256、ZIP CRC 校验、WebUI 283 文件/10 assets 核对、runtime/pymss 权重/ffmpeg/_base 核对、Setup 静默安装（`/currentUser`）到隔离目录后文件哈希比对与清理结果，见 `release\0.1.4\RELEASE-MANIFEST.md`（构建后生成/更新）。本报告不预写尚未执行的校验结论。

## 5. rc.2 回归与审计（2026-12-27）

### 5.1 范围与构建

- 代码起点 `8a978b4` + 本批 rc.2 WIP（`build.ps1`、`src/ai_worker.hpp`、`src/bridge084.hpp`、`src/inference084.hpp`、`src/python_f0.hpp`、`src/rvc.hpp`、`tests/ipc014.cpp`、`tools/f0_worker.py`、`tools/installer_catalog014.py`、`tools/stage_runtime.py`）；WIP 意图与完整性审计见 `docs/RC2-PROGRESS.md`。未修改 0.1.2/0.1.3，未覆盖 `release\0.1.4`。
- Windows PowerShell 5.1 显式参数编译：`-Stage Native`、`-Stage App`、`-Stage Installer` 均 exit 0（暂存目录 `build\rc2\stage-release`，`-OutputRoot/-RuntimeRoot/-CredentialRoot` 全部显式）。App 仅既有 CS1998/CS0219/CS0649/CS0169/CS0414 警告；Native 无新增警告；`build.ps1` 保持 UTF-8 BOM（`EF BB BF`）。
- 完整回归在暂存 rc.2 构建上执行；最终发布用同一源码重新 `-Stage All` 构建到 `release\0.1.4-rc.2`，最终 ZIP/Setup/关键文件复验记录在 `release\0.1.4-rc.2\RELEASE-MANIFEST.md`。
- 测试环境：Windows 11 x64 中文、PowerShell 5.1、.NET Framework 4.8、MinGW g++、系统 Python 3.15（unittest）、随包 Python 3.12.16、RTX 4060 Laptop（DirectML）、SAPI Huihui/Zira。`TF_PORTABLE` 指向 rc.2 暂存便携版；测试用 QA 模型只在暂存目录硬链接，不进入最终发行包。

### 5.2 全部通过的测试（真实 exit 码）

| 命令/探针 | 结果 | 关键真实输出 |
|---|---|---|
| `powershell -File tools\check_sync.ps1` | exit 0 | `check_sync OK: VERSION=0.1.4 workbench sha256=90a71cc4b5fd6b58cf6c1f668708c95679ff54c39f346cc1cd716559faf4f9ea` |
| `powershell -File tests\host_protocol.ps1` | exit 0（7/7 PASS） | hello/format/block、start+四环块、重复命令缓存、紧急停止、过期 revision、紧急后启动、identity 不匹配 |
| `g++ -std=c++17 -O2 tests\test_rvc_math.cpp` + 运行 | exit 0 | `PASS rvc math: protect=0.50 zero diff, protect=0 keeps orig, indexRadius fallback, missing rmvpe -> PM` |
| `python -m unittest tests.test_workbench tests.test_import_voice_cli tests.test_export014` | exit 0 | `Ran 14 tests in 1.527s` / `OK` |
| `tests\ui014.ps1` | exit 0（重跑 35.33 s） | `PASS actual Main entry title=音棱 TimbreFacet 0.1.4-rc.2 splash=True elapsed_ms=1166 working_set=154324992`；`splash=False elapsed_ms=699 working_set=150425600`；全部布局/主题/导航/配置段 PASS |
| `tests\studio014.ps1` | exit 0 | expert live mode / preset saved / A/B swap / console page / closed |
| `tests\analysis014.ps1` | exit 0 | `display F0 on reference tones 440.367 / 657.5342`、FFT 4096 Hamming、静音 NaN、控件渲染 |
| `tests\train014.ps1` | exit 0 | workbench opens、dataset scan valid wav 1s、project saved |
| `tests\library014.ps1` | exit 0 | single/multi/broken scan、card view、broken diagnostic、search/filter |
| `tests\task014.ps1` | exit 0 | 任务状态/重试/失败释放/互斥/面板渲染 PASS |
| `tests\creator014.ps1`（默认） | exit 0（19.71 s） | 101 行 PASS、0 FAIL；真实 MediaPlayer/SAPI/分段合并/隔离副本/单次+批量+取消/pymss 分离；TTS→RVC `4.173 秒 · 峰值 -1.03 dB · RMS -19.18 dB · 3385 ms · F0 PM` |
| `tests\test_config_migration014.ps1` | exit 0 | fresh/0.1.3 只读迁移/损坏 JSON/26→29/中文空格路径 |
| `tests\setup014.ps1`（受管载荷、迁移事务 fixture） | exit 0 | 10 PASS：锁定载荷保留、重复移除重试、提交前/后退出恢复、硬链接/符号链接/修改文件保护、隔离 HKCU/卸载/用户数据 |
| `tests\dataset014.ps1` | exit 0 | 14 PASS：锁定失败、已存在目标、无效输入、junction/symlink 拒绝、原文件哈希保持 |
| `tests\history014.ps1` | exit 0 | 30 PASS：筛选清理后副本保留、重启仍干净、输出存在 |
| `tests\library_safety014.ps1` | exit 0 | 23 PASS：搜索/卡片列表/隐藏保留文件/实时与离线应用 |
| `tests\scope014.ps1` | exit 0 | `FAILURES=0`；`analysis timings n=90 mean_ms=1.096 p95_ms=1.497`；900 包无 gaps、回绕无旧样本、队列有界并报告丢弃 8 包 |
| `tests\alias014_probe`（含真实 rc2_multi/rc2_multi_s1） | exit 0 | 8 PASS：speaker 0/1 各绑定同 voice graph 的 `features.f32`（838,656 B） |
| `tests\desktop014.ps1` | exit 0 | 63 PASS、`FAILURES=0`：裁切控件、六种 F0 下拉、最大化/简洁模式/训练操作/分析控件 |
| `tests\test_offline_cli.ps1` | exit 0 | `pitch0=0 pitch4=4 f0Used=pm protect=0.33 size0=576044 size4=576044` |
| `tests\test_f0_fallback.ps1` | exit 0 | `corrupt/missing rmvpe -> f0Used=pm, fallback=True, output=576044 bytes` |
| `tests\test_protect_steps.ps1` | exit 0 | `steps=51 rounded=29` |
| `tests\test_auto_index.ps1` | exit 0 | valid features.f32 binds; invalid size clears |
| `tests\test_base_filter.ps1` | exit 0 | `baseFiltered=True`、Setup dynamic CHANGELOG name |
| `tests\test_native_inference.ps1 -InputWav build\speech.wav` | exit 0 | `完成 · 6.000 秒 · 峰值 -3.26 dB · RMS -19.37 dB · 4712 ms · F0 PM · 输出 48000 Hz`；`outputExists=True size=576044` |
| `tests\build_ipc014.ps1` | exit 0 | 编译生产 `AiWorker` 队列/Bridge 回放 host 并记录源/二进制 SHA256 CSV |
| IPC 回放 FCPE 20 s / 90 ms | exit 0 | `SCHEDULER replay_mmcss=1 priority=13`；`READY ... gpu=1 hop=4320 init_s=4.0593`；`END ... elapsed_s=20.029931 runs=222 over_budget=0 underruns=0 stalled_samples=0 fault=0 ... peak=0.879965 late_wakes=0 max_wakeup_ms=1.897400`；`CLOSE ... exit_code=0 result=COMPLETE` |
| IPC 回放 CREPE（Python F0）20 s / 140 ms | exit 0 | `READY ... hop=6720 init_s=24.83`；`SCHEDULER replay_mmcss=1 priority=13`；`END ... elapsed_s=20.000087 runs=142 stats=142,89.179093,90.651802,92.802002,93.191597,0,0 over_budget=0 underruns=0 stalled_samples=0 fault=0 ... peak=0.865217 late_wakes=0`；`CLOSE ... exit_code=0 result=COMPLETE` |
| 打包暂存构建（`-Stage Installer`，`TF_REUSE_PACKS014=release\0.1.4`） | exit 0 | `staged ... base_copied=2820 venv_files=29465 venv_linked=29465 weights_files=0 weights_linked=9`；`Setup verified content inventory: 32607 files`；Setup 编译成功 |
| `installer_catalog014.py` 负向 fixture | exit 0 | 合法 3 文件 exit 0；暂存多文件→`pack omitted staged files`；归档多条目→`ValueError: runtime/python/ghost.py` |
| 硬链接配置保护 | PASS | 暂存 `python312._pth` / `pyvenv.cfg` 的 `fsutil hardlink list` 各只返回暂存路径（nlink=1）；源 venv `pyvenv.cfg` 保持 uv 原文（SHA256 `e7e5fd341f1e6d2cb6950b557508d24ed8c67f8bf8dd6cde51cbc9b8fefdc0ab`） |

### 5.3 rc.2 失败项（如实记录）

| 项目 | 结果 | 现象与判断 |
|---|---|---|
| IPC 回放 Harvest 20 s / 140 ms | exit 8（INCOMPLETE） | `runs=142 over_budget=15 underruns=2 stalled_samples=480 fault=0`；`CLOSE ... exit_code=0 result=INCOMPLETE`。子进程正常退出、无崩溃，但 pyworld Harvest 单帧 127–156 ms 超过 140 ms 预算。 |
| IPC 回放 Harvest 5 s / 90 ms | exit 18 | `runs=8 over_budget=5 underruns=3 stalled_samples=4560 fault=8`；`CLOSE ... exit_code=0 result=INCOMPLETE`；`fault8 ... wakeup_late_ms=0.1724`。90 ms 预算下吞吐不足触发队列故障保护。 |
| IPC 回放 Harvest 60 s / CREPE 90 ms（WIP 留存） | 失败 | `build\rc2\short-rc2a.out`：Harvest 1.0 s 即 fault8；CREPE 90 ms 3.88 s fault8、child exit 7。CREPE 在 140 ms 分块下 rc.2 重跑通过。 |
| `tests\ui014.ps1` 首次运行 | exit 1（环境残留） | 19:50 启动的 rc.1 测试进程 `release\免安装版\免安装版\TimbreFacet.exe`（PID 29924）占用单实例 mutex，`startup014_probe` 等待主窗口超时；结束该残留进程后重跑 exit 0。非 rc.2 产品缺陷。 |
| `tests\scope014.ps1` 首次调用 | exit 1（调用参数） | 未传已存在的 `-OutputWav`，脚本第 11 行 `Resolve-Path` 失败；改用已存在的 `build\rc2\after-first\inferred.wav` 重跑 exit 0。 |

### 5.4 rc.2 未实测/未重跑

- 真实训练 `tests\test_native_training.ps1`（40k/v2/F0/1 epoch 等）未在 rc.2 重跑；rc.2 训练改动由 `alias014`（真实训练图索引绑定）与 `tests.test_export014` 覆盖，rc.1 记录见第 2.5 节。
- 真实麦克风 `tests\live_probe.ps1`、8h/24h 长稳、Voicemeeter/CABLE 端到端、`stream_soak` 未在 rc.2 重跑。
- Setup 完整静默安装（约 13 GB 解压）未在 rc.2 重跑（本机磁盘不足）；以 `setup014` fixture 与最终 Setup 内嵌 `Packs014` 元数据/外部 ZIP 核对替代，详见 MANIFEST。
- Python F0 CPU 后端、多模型并发、长时回放下的事件/句柄行为未测。
- 完整 Windows ZIP 的 CRC/关键文件检查在最终发布构建后执行，结果见 `release\0.1.4-rc.2\RELEASE-MANIFEST.md`。
