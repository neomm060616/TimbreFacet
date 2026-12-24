# TimbreFacet 0.1.4-alpha.6 阶段报告

2026-12-24 · 第六阶段音频创作工具全面升级、统一任务管理及原生播放器。

## 已真实实现

### 1. 统一任务管理（`src/Task014.cs`，`build.ps1` appFiles）

- C# 任务列表 `taskItems014`：任务名、类型、状态（等待/运行/成功/失败/已取消）、日志、取消 Action、重试 Action、结果路径、开始/结束时间、实测耗时、高负载标志。
- 历史记录持久化到本机偏好 `conf.taskHistory014`（最多 60 条），底部「统一任务管理」显示本次会话任务及上次会话历史，支持取消、重试、打开结果、清理历史；跨页任务状态在底部状态栏汇总。
- 高负载互斥 `TaskBlockingReason014`：训练、单次/批量推理、人声分离、TTS→RVC、模型工具启动前检查。实时变声 `running` 时**拒绝启动并提示先停止实时**（不再自动停止实时）；已存在活动任务/训练/推理/模型导入时拒绝第二个高负载任务。反向在 `toggle()` 启动实时前也检查活动高负载任务。
- 接入既有入口：
  - 训练：`startTraining` 登记「训练」任务；取消按钮/任务取消调用原 `stopTraining`，重试调用 `startTraining`；完成/失败/已取消写入任务历史。多说话人清单生成仅增加了互斥检查（见未验收边界）。
  - 推理：`startInference` 登记「推理」任务；`CancellationToken` 传入 `offlineJob084`，取消时终止独立 `TimbreFacet.exe --offline-084` 子进程并置「已取消」；重试调用 `startInference`。
  - 人声分离：登记「人声分离」任务，取消终止 Python 进程/Job 子进程树；结果路径为实际主轨 WAV。
  - TTS：普通 SAPI 合成登记非高负载任务（不占用显存，允许实时运行），TTS→RVC 登记高负载任务；均有取消 Action 与重试入口。
  - 模型工具：保留原 `workbenchPage014("模型处理")` 的真实 `tools/rvc_model_tools.py` 下拉入口（merge/extract/info/inspect）、`toolTasks014` 状态与 Process/Job 取消；新增 `modelToolsPage014()` 包装页，开始/取消/重试同步登记到统一任务管理器。页面 11 仍保留原 `process_ckpt` 功能。

### 2. 原生 WPF 播放器（`src/AudioPlayer014.cs`）

- `AudioPlayer014` 基于 `System.Windows.Media.MediaPlayer`，进程内播放，不启动外部窗口/不嵌入外部播放器。
- 本地文件选择、`AllowDrop` 拖入；播放/暂停/停止、位置滑块（`MediaPlayer.Position` 定位）、时间显示、音量、循环。
- 波形 `Waveform014`：真实解析 WAV 样本（PCM 8/16/24/32、IEEE float 32/64、extensible WAV，支持多声道）计算每桶 min/max；非 WAV 通过原生 `decodeFile` 解码真实样本（最多前 60 秒）。支持点击定位、鼠标拖动选择区间、播放头；无模拟波形/随机数据。
- 区间起点/终点设置、输入/应用/清除、循环时播放选区或整段、到终点停止；A/B 两路独立 MediaPlayer 文件、载入 A/B、听 A/B 切换并保持位置；打开所在目录。

### 3. 音频变声页升级（`src/InferencePage.cs`、`InferenceHost.cs`、`Offline084.cs`、`Creator014.cs`）

- 顶部共享模型 / Speaker；中部「原声轨 / 结果轨」两个 `AudioPlayer014` 双轨试听，提供「听原声 / 听结果 / 双轨停止」快速切换。
- 保留原推理参数：音高、共振峰后处理、检索比例、检索半径、清辅音保护、响度跟随、六种 F0（PM/YIN/RMVPE/FCPE/Harvest/CREPE）、输出采样率、索引自动/选择/清除、Speaker ID（`conf.inferSpeakerId` 经 `offlineJob084 --speaker` 生效）。
- **参数绑定修复**：`conf.inferShareParams014` 默认 `false`，默认使用独立 `conf.inferMix014` 副本，页面滑杆/输入改的是离线副本，不写 `conf.ai`；显式切换「参数：独立离线副本 / 参数：共享实时」，「从实时复制到离线」按钮。Speaker/模型变化时离线副本按 speaker 自动重绑索引；推理启动时再次克隆快照。
- 推理参数预设：`conf.inferPresets014` 保存/应用/删除（只保存参数，不覆盖模型/索引/Speaker），本机持久化。
- 批量队列：多选音频 / 添加目录、清空、逐项显示等待/运行/成功/失败/已取消+输出路径+实际耗时；输出目录、命名规则 `{name}/{index}/{model}/{date}`、WAV 格式固定/遵循采样率；失败重试（全部/单项）、取消当前项、全部取消、单项移除；队列文件列表持久化。批量逐项调用 `runInferenceCore084` → `offlineJob084` → 原生 `--offline-084`，不启动 WebUI，同一时间串行一项。

### 4. 人声分离独立页（`src/Separate014.cs`）

- 顶部单音频/批量目录/输出目录选择；保留五种模型 label 和 `tools\separate.py` 真实调用：去伴奏、去混响、去混响（激进）、去伴奏（激进）、提主旋律；输出格式 WAV/FLAC/MP3/M4A、DirectML 精度 auto/fp16/fp32。
- 右侧模型说明、主/辅轨后缀与真实权重文件大小/资源需求；模型下拉来自固定真实 spec（与 `pymss_webui.py` 对应）。
- 中间原声、主输出、辅输出三路 `AudioPlayer014` 波形与试听；每路静音/独奏复选框（全局 solo 逻辑）与播放器内音量；结果组下拉选择批量结果组。
- 分轨导出主轨/辅轨、全部导出、送入音频变声页、复制选定结果到**新建**训练数据集副本（若已设置 trainDataset 则只读复制其内容到新目录，原数据集文件和路径不变；可选同时复制辅轨）。页面登录任务管理器并支持取消。

### 5. TTS 新页（`src/Tts014.cs`）

- 真实本机 `System.Speech` SAPI，经现有 `TimbreFacet.exe --tts` / `Workbench.speechWorker` 合成，不联网、不调用 WebUI。
- 左侧语言筛选 + 已启用语音列表（System.Speech 枚举），中间多行文本编辑器、字符/行数统计、TXT 导入（UTF-8/默认编码检测）、清空；右侧语速 -10..10、音高 ±10 半音、音量 0..100、输出 WAV 路径、分段方式（整段/按行/按标点）、保留分段 WAV；显示当前分成的真实段数。
- 分段/批量合成：逐段调用真实 SAPI worker，输出到临时分段 WAV，再按 PCM 合并为一个 WAV（校验分段格式一致、数据长度、非静默），可选保留 `<名>_seg001.wav` 等分段文件；每段状态/真实耗时/日志写入统一任务。
- 结果播放器、历史结果列表（最近 20 条，点击试听）、导出结果（复制）、送入音频变声页、打开输出目录。
- 无系统语音时显示明确提示和重新检测按钮。
- 可选真实工作流：选择完整音色库模型与 Speaker 后，「SAPI 合成 → RVC 推理」先用 SAPI 生成中间 WAV，再调用现有 `runInferenceCore084`/`offlineJob084` 原生推理引擎输出 `<名>_rvc.wav`；使用离线独立/共享参数设置，不称为 AI 音色复刻，不提供虚构情感控制。

### 6. Workspace 第 9/10/11 页

- `Workspace014.cs` 第 9 页 → `ttsPage014()`，第 10 页 → `separatePage014()`，第 11 页 → `modelToolsPage014()`（原 process_ckpt 下拉入口及后端保留）。
- 实时页底部新增统一任务管理面板；页面离开时停止创作者播放器；窗口关闭取消活动任务并关闭所有 MediaPlayer。
- `build.ps1` 的 appFiles 已加入 `AudioPlayer014`、`Creator014`、`Separate014`、`Task014`、`Tts014`（清单保持 UTF-8 BOM）；`RELEASE_STAGE=alpha.6`。

## 实际验证（本机）

构建：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage App -OutputRoot "$PWD\release" -RuntimeRoot "$PWD\build" -CredentialRoot "$PWD\vendor"
```

- 编译 exit 0（`release\免安装版\TimbreFacet.exe`，0.1.4-alpha.6）。
- `tests\ui014.ps1` exit 0（含 0.1.3 迁移备份、全部页面导航/缓存、布局 5 分辨率×5 DPI、主题、模型工具真实进程启动/完成、实际 Main 入口标题显示 `0.1.4-alpha.6`）。
- `tests\studio014.ps1` exit 0；`tests\analysis014.ps1` exit 0；`tests\train014.ps1` exit 0；`tests\library014.ps1` exit 0。
- `tools\check_sync.ps1` exit 0；`tests\host_protocol.ps1` exit 0（7 项 PASS）；`tests\test_config_migration.ps1` exit 0（链式迁移 PASS）。
- 系统 Python 3.15：`python -m unittest tests.test_workbench tests.test_import_voice_cli` → Ran 12 tests, OK（随包嵌入式 Python 因 `._pth` 限制不含源码工作目录，故用系统 Python）。
- 新探针 `tests\creator014.ps1`（`tests\creator014_probe.cs`，真实运行窗口，临时 profile/文件最后清理）：
  - 默认/干净配置 `TF_ALPHA6_FULL=1`：exit 0，日志 `docs\alpha6\creator014.txt`。
    - 推理页双播放器、全部按钮/批量字段、默认独立 Mix；真实滑杆修改只改 `conf.inferMix014` 不改 `conf.ai`；添加真实音频后队列项为「等待」并按命名规则计算输出；清空队列。
    - 分离页三播放器、五个真实模型 label、静音/独奏、导出/送入/训练副本控件；真实运行 pymss「去伴奏」（输入为真实 SAPI 语音）：任务管理器记录运行→成功，生成 `sep-speech_vocals.wav` / `sep-speech_instrumental.wav`，主轨非静音。
    - 本机两个 SAPI 语音：中文 Huihui `4.31 s, peak 0.4125`，English Zira `4.11 s, peak 0.4641`；均通过真实 `--tts` worker 生成非静音 WAV，任务列表出现运行中→成功并写入历史。
    - MediaPlayer 真实 WAV：打开 1.40 s、播放位置前进约 600 ms、暂停后位置稳定、停止归零；A/B 两文件载入及切换；区间状态设置/清除；真实波形截图可见。
    - 按行分段合成（2 段）：合并 WAV `4.96 s, peak 0.6871`，并保留 `_seg001.wav`/`_seg002.wav`；任务成功。
    - 数据集副本：只读原数据集 `original.wav` 字节不变、原目录文件数不变；新副本含原文件+选定主轨+辅轨；清理副本。
    - 截图：`docs\alpha6\screenshots\inference.png`、`separate.png`、`tts.png`。
  - 可选 QA 模型全量日志 `docs\alpha6\creator014-native-qa.txt`：临时把现有 `models\rvc\_qa_test\voice.onnx` 与 `_base\content.onnx` 拼为 `QAAlpha6`（未提交、不进发行包，验证后已删除），运行 `TF_ALPHA6_FULL=1` exit 0：
    - 单次原生推理：输出 1.40 s、peak 0.8190 非静音；任务「推理」运行→成功；单次取消记录「已取消」并释放 busy。
    - 批量推理：真实批量项成功（约 2.64 s）并生成非静音 WAV；批量取消使任务/项目均「已取消」并释放 busy。
    - 分离取消：真实 Python/Job 取消，状态「已取消」；随后再次运行「去伴奏」成功。
    - TTS→RVC：SAPI 中间 WAV + 原生 RVC 输出非静音，状态完成（约 4.17 s、峰值约 -1.03 dB、PM、48 kHz）。
    - 注意：该 QA 模型仅为验证临时拼装，不是产品自带音色。

## 未完成 / 未重新验收边界

- 发行目录不包含完整 RVC 音色模型；干净发行包下单次/批量的原生 RVC 推理、TTS→RVC 仅靠临时 `QAAlpha6` 验证，最终截图/默认日志不展示该临时模型。
- 未重新执行真实 GPU 实时变声麦克风长稳、实时变声运行中启动高负载任务的端到端人工点按（互斥函数已实现并经代码路径检查；探针在无实时麦克风会话中验证了任务取消与模型/分离/TTS 路径）。
- 未重新跑完整单/多说话人训练、训练取消、训练 ONNX/索引导出；训练入口已接入统一任务与互斥，原有训练页/worker 保留。多说话人清单生成只接入互斥检查，未登记为可取消的统一任务项。
- 模型工具仅通过原下拉入口做 inspect 启动/完成回归；merge/extract/info 全量样本运行未重新验收；Process/Job 取消代码保留。
- TTS 仅实测整段合成与按行分段；按标点分段、TXT 导入、历史列表点击换歌、导出按钮的端到端 UI 手点未单独自动化（底层/代码路径已实现）。TTS 取消按钮与模型工具取消未单独计时触发验证。
- 人声分离五模型中仅真实验收「去伴奏」；批量目录结果分组、分轨/全部导出按钮、静音/独奏对实际混音的影响、送入音频变声按钮未逐项做完整 UI 端到端验收。
- 播放器循环实际到结尾自动回绕、用真实鼠标拖动选区/点击定位、打开所在目录窗口未自动化测量；播放/暂停/停止、A/B 切换、区间状态已经真实验证。
- GPU 使用率/显存仍不可用（沿用既有状态栏说明）；没有承诺音质指标、ASR 相似度或自动情感控制。
