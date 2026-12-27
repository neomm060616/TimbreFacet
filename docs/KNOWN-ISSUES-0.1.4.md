# TimbreFacet 0.1.4-rc.1 / rc.2 已知问题与未验证边界

> 第 1–4 节为 2026-12-24 的 **rc.1** 记录（保留原文）；**rc.2 新增/仍存在的边界见第 5 节（2026-12-27）**。

2026-12-24 · 按“已实现未实测 / 测试失败 / 设备限制 / 未完成”分类；不把未测写成通过。环境：Windows 11 x64（中文，代码页 936）、.NET Framework 4.8、RTX 4060 Laptop（DirectML）、Realtek 内置麦克风、SAPI Huihui/Zira、VB-Audio Virtual Cable 已安装（未做路由验收）。

## 1. 已实现未实测

### 界面/交互
- 真实物理 DPI 缩放（100/125/150/175/200% 物理显示器）、多显示器跨屏拖动、竖屏/超宽屏、高对比度系统主题、触摸/手写笔；布局探针只验证了逻辑 DIP 尺寸与 96 DPI 渲染。
- 播放器：循环到结尾自动回绕、真实鼠标拖动/点击波形定位、文件拖入（`AllowDrop`）、打开所在目录、播放中切换 A/B 的听感连续性；自动化只验证了加载/播放/暂停/停止/A-B/区间状态。
- 推理页：保存/删除预设的 UI 点击流；输出采样率 16k–44.1k 逐档；60 秒边界与超限提示；批量目录含混合格式/损坏文件的错误明细。
- 分离页：批量目录多结果组（`sepPairs014` 多组）UI 选择、全部导出按钮、静音/独奏对实际混音的影响、送入音频变声按钮、导出主/辅轨按钮；本轮 UI 只真实验收单文件“去伴奏”全链路与取消，其余四模型走 `tools/separate.py` CLI。
- TTS：按标点分段、TXT 导入（rc.1 的 UTF-8/UTF-16/ANSI 探测）、导出按钮、历史列表点击换歌、取消按钮计时；本轮真实验收整段（中/英）与按行分段（2 段合并+分段导出）与 SAPI→RVC。
- 音色库：收藏/分类/标签/封面/导出资料/物理删除/隐藏/应用到实时或离线/440 Hz 试听/导入 .pth/.index 的点击流；本轮只验证扫描、卡片视图、损坏诊断、搜索过滤渲染。
- 训练工作台：多说话人（目录与手工清单）、48k/32k、v1、无 F0、续训/从头备份、训练取消、静音样本自动生成；本轮只跑 40k/v2/F0/单说话人/1 epoch。
- 模型工具：Process/Job 取消计时、inspect 的 UI 输出滚动、extract/merge 在 UI 中的完整点击流；本轮以 CLI/脚本真实执行 merge/info/inspect/extract。
- 设置中心“偏好与诊断”的旧诊断面板、专业调音台所有通道/效果/场景、Remote、VST3 插件加载、外发急停的物理音频验证；本轮只验证旧编号映射、控制台页打开与急停标志。
- 主题：自定义主题编辑器保存后的重启持久化（探针验证了预览/保存/应用与对象非空，未逐像素比对）。

### 音频与推理
- 实时长稳：FCPE 只做了 10 秒与 30 秒短时；>30 秒、8 小时/24 小时长稳、内存/句柄增长未测。
- 实时 Harvest/CREPE、90 ms 分块、其他预留值、实时 0.1.3 的 30 秒三算法对比未在 rc.1 重测（0.1.3 报告见 `docs/TEST-REPORT-0.1.3.md`）。
- 实时端到端延迟（麦克风→耳机/虚拟输出）、Voicemeeter/CABLE 路由写入、监听/耳返、外发到 CABLE 的真实环回；本轮 live_probe 只开本地推理（head/send=-1），不路由、不录音。
- 音频质量（主观/ASR 相似度/音高准确度）未评估；本轮只用峰值、RMS、时长、非静音与不同算法输出差异做正确性判断。
- 实时六算法全量 CLI、`--index auto` 的 FAISS 音频相似度效果、复杂模型结构（v1/48k/多说话人）推理；QAAlpha6 是 `models/rvc/_qa_test/voice.onnx` 与 `_base/content.onnx` 的临时拼装，**不是产品自带音色**，验证后已从最终发行包移除。
- `tests/test_pitch013.ps1`、`tests/switch_models.py`、`tests/regression013.ps1` 等 0.1.3 QA 脚本硬编码 `release\0.1.3`（仅存在于 0.1.3 工程），本轮未在 0.1.4 树重写执行；六算法 0.1.3 数据未重新采集。

### 安装与分发
- Setup 图形界面人工点击（本机真实窗口交互）；本轮以 `/currentUser <dir>` 静默路径做自动部署验证并在 `RELEASE-MANIFEST.md` 记录。卸载 `/remove` 的交互确认与“卸载后保留配置/录音、删除程序/运行库/权重”的完整人工流程未跑（`removeDeployed` 逻辑只做代码审查）。
- 从 0.1.3 已安装版本原地升级（Setup 旧注册表 `TimbreFacetOffline` 识别）未在真实旧安装上测试；`previous()` 与迁移注册表键保持兼容。
- 磁盘不足、下载不完整（包大小/SHA256 不匹配）、被杀毒软件拦截等失败路径只做了代码检查（校验逻辑在 `/currentUser` 前执行），未注入真实坏包测试。
- 分卷压缩/合并：本轮归档均在单卷内完成，未实际切分或合并测试；说明见 RELEASE-MANIFEST。

## 2. 测试失败（如实记录）

| 项目 | 命令 | 现象 | 判断 |
|---|---|---|---|
| 共享内存回放 `stream_soak`（0.1.4 与 0.1.3） | `build\stream_soak_rc1.exe <onnxruntime.dll> <模型> build\speech.wav 10 0 90` 等 | 两版均 `bridge fault 6`，exit 16，未产生回放指标 | 环境/机制限制：`bridge084.hpp` 的 CreateProcess/Job 子进程启动在本会话失败；不据此评价音频性能。已用 `live_probe` 真实麦克风短时替代 |
| 0.1.3 `live_probe`（同模型 10 秒对照） | `LiveProbe.exe 10 3 <百灵女声> 2 140 200 605` | 音频运行 10.1s、phase=3、gpu=1、blocks=53、under/late/fault=0，但 `streamStats` 的 f0 读数=0，探针退出条件 `a[4]==algo` 失败，exit 6 | 旧版遥测槽位口径问题（0.1.4 同探针返回 f0=3、exit 0）；不是 0.1.3 音频链路故障，但按命令退出码记为失败 |
| `rvc_model_tools.py extract` 传入已打包模型 `.pth`（qa_rc1_train.pth、All_Frmvpe.pth） | stdin `{"op":"extract",...}` | 上游 `train\process_ckpt.py:107` `ckpt[key].half()` → `AttributeError: 'dict' object has no attribute 'half'`，exit 1 | 输入类型误用：extract 需要原始训练检查点（`logs/<exp>/G_*.pth`）。用 `G_13.pth` 实测 exit 0。rc.1 在 `tools/rvc_model_tools.py` 增加预检并给出明确中文提示（对已打包 .pth 仍会失败，但不再抛上游堆栈） |
| `tests/test_native_training.ps1` 首次运行 | 同上 | 训练真实完成（`stage=训练完成 · 导出说话人 ID 0 progress=100`），但脚本第 36 行中文正则因脚本无 UTF-8 BOM 在 Windows PowerShell 5.1 下乱码导致误判 | 测试脚本编码问题，非产物缺陷；已给全部 `tests\*.ps1`/`tools\*.ps1` 补 UTF-8 BOM，重跑 PASS |

## 3. 设备限制

- GPU 使用率/显存：无可靠遥测接口，界面与训练监控明示“不可用”，不填充模拟数据。
- 物理音频：只有 Realtek 内置麦克风可用于探针；USB Audio Device 未单独验收；Voicemeeter 未安装或未路由验证；CABLE 设备存在但未做端到端环回；无法验证不同声卡/驱动/蓝牙设备。
- 仅一块 DirectML GPU（NVIDIA RTX 4060 Laptop，8GB 级）；CUDA 训练后端状态未作为结论（训练实际使用 worker 自动选择设备并成功导出）。
- 多显示器/物理 DPI 不可用（受会话桌面限制）。
- 麦克风长稳需要真实说话/环境声与长时间占用，本轮未做。

## 4. 未完成 / 交付边界

- 未做 8 小时/24 小时实时长稳与内存泄漏曲线。
- 未做完整多说话人/48k/32k/v1/无 F0/续训的真实训练回归；未做全部训练器第三方 ckpt 的 extract 兼容性。
- 未做 TTS 全部音色的韵律/情感质量评估（产品不宣称 AI 音色复刻或情感控制）。
- 未对五个人声分离模型做 SDR/主观质量评分；只验证可运行、输出非静音、时长/采样率合理。
- 未做正式代码签名、安装包签名、杀软兼容性与 Windows 10 实机验证（本机 Windows 11 x64）。
- 单文件 Setup 受 PE/编译器资源体积限制，不内嵌 7.26 GB Python 运行库与 3.83 GB 分离权重；rc.1 采用“Setup.exe + 同目录/上级目录 PythonRuntime ZIP + SeparateWeights ZIP”的离线方案，由 Setup 校验 SHA256 后自动解压，不需要用户手动解压、配置 Python 或联网。分发时须保持 `TimbreFacet-0.1.4-rc.1-…` 三个文件在同一发布目录（Setup 位于 `安装包\`，资源包位于其上级 `0.1.4\`；或把三个文件放到同一文件夹）。
- `workbenchPage014()` 中的 TTS/人声分离分支与 `InferencePage.modelLibraryPage()` 旧卡片页已不被导航路由，作为遗留代码保留（不影响功能，未删除以免破坏旧探针的反射/资源假设）；`workbenchPage014` 仅由 `modelToolsPage014()` 调用，已由 `task014` 验证第 11 页操作下拉为 merge/extract/info/inspect。
- 旧 `tools/install_rvc_env.py` 的硬编码开发路径已改为按脚本位置推导（仅开发依赖安装工具，不随发行包）。

## 5. rc.2 已知问题 / 未验证边界（2026-12-27）

### 5.1 测试失败 / 性能不达标（如实记录）

- **Python F0 Harvest 实时吞吐不足**：IPC 回放（真实 `AiWorker` 队列 + Bridge + QA_RC2 + DirectML）：
  - 20 s / 140 ms：完成 142 块，`over_budget=15 underruns=2 stalled_samples=480 fault=0`，脚本结果 `INCOMPLETE`（exit 8）；单帧约 127–156 ms，超出 140 ms 预算。
  - 5 s / 90 ms：1.09 s 后 `fault=8`，`over_budget=5 underruns=3 stalled_samples=4560`，exit 18。
  - 判断：pyworld Harvest 的 Python/CPU 侧吞吐不满足当前 90/140 ms 实时预算；rc.2 的 MMCSS、notify-event、并行 encoder、800 ms 关停宽限均已生效（子进程 `exit_code=0`，无崩溃），但无法把 Harvest 算进实时达标。
- **Python F0 CREPE**：140 ms / 20 s 回放通过（142 块、over=0、under=0、fault=0、child exit 0）；90 ms 分块未通过（WIP 留存 `short-rc2a.out`：3.88 s 后 fault8，child exit 7）；冷启动约 24.8 s，首次进实时有明显等待。未测 CPU 后端。
- **Setup 完整静默安装未在 rc.2 重跑**：本机 C 盘可用约 14.4 GB、E 盘约 5 GB（最终构建后剩余更少），完整安装需求约 13 GB+ 且会占用系统盘；rc.2 以 `tests\setup014.ps1`（真实 `SetupDeployment014`/`SetupTransaction014` + `installer_catalog014.py`，10 PASS）与最终 Setup 内嵌 `Packs014` 元数据/外部 ZIP 的字节与 SHA256 核对替代。Setup 图形点击、`/remove` 交互、真实旧版原地升级仍未重验。
- **真实训练未在 rc.2 重跑**：`tests\test_native_training.ps1`（40k/v2/F0/1 epoch）与多说话人/48k/32k/v1/续训等仍需重跑；rc.2 训练相关改动由 `alias014`（真实 rc2_multi 训练图 speaker 0/1 索引绑定，8 PASS）与 `tests.test_export014`（2 项隔离导出单测）覆盖，不据此声称完整训练链路退出码已复验。
- **`tests\ui014.ps1` 首次失败为环境残留**：旧 rc.1 `TimbreFacet.exe` 进程占用单实例 mutex，清理后重跑 PASS；若 CI/本机再次出现 `startup timeout`，先检查残留 `TimbreFacet.exe`。
- **`tests\scope014.ps1` 参数要求**：`-OutputWav` 必须是已存在的 WAV（探针用于 In/Out 两路对照）；首次误传新路径导致 `Resolve-Path` 失败，非产品问题。

### 5.2 仍未实测 / 设备限制

- 真实物理多显示器/DPI、高对比度、触摸/手写笔；`desktop014` 只验证逻辑 DIP 与 WPF 控件裁切。
- Voicemeeter/CABLE 端到端路由、真实麦克风→耳机延迟、耳返/外发环回、USB/蓝牙声卡。
- 8 小时/24 小时实时长稳与内存/句柄增长曲线；`stream_soak` 共享内存回放。
- GPU 使用率/显存遥测不可用；仅一块 RTX 4060 Laptop（DirectML）实测。
- 完整音质评估（主观/ASR/SDR）、全部音色/全部 TTS 语音、全部五个人声分离模型的 SDR。
- 完整多说话人/多规格训练与训练取消计时、模型工具 UI 全点击流、音色库收藏/封面/物理删除等交互（rc.1 未测项仍保留）。
- 正式代码签名、安装包签名、杀毒软件兼容性、Windows 10 实机。
- 分卷 ZIP 生成/合并未实测（rc.2 完整 ZIP 单卷存放于 C 盘归档目录，发布目录符号链接；拷贝分发时需复制目标文件）。

### 5.3 rc.2 环境/打包边界

- E 盘余量不足（最终构建前约 5–6 GB）：rc.2 使用 `TF_REUSE_PACKS014='...\release\0.1.4'` 复用 rc.1 的 PythonRuntime/SeparateWeights 归档并硬链接同卷不可变资源；用 `TF_WINDOWS_ARCHIVE_DIR014='C:\TimbreFacet-0.1.4-rc.2-archive'` 把完整 Windows ZIP 写到 C 盘，`release\0.1.4-rc.2\TimbreFacet-0.1.4-Windows-x64.zip` 为符号链接。**复制/移动发布目录时需复制链接目标实际文件**。
- `release\0.1.4\` 的 rc.1 产物保持只读未覆盖；`release\0.1.4-rc.2\` 为独立目录。已发布目录因 `RELEASE-MANIFEST.md` 存在而被 `build.ps1` 拒绝重写。
- 完整 Windows ZIP 为单卷 7.9 GB 级归档，FAT32 单文件 4 GB 限制不适用；分卷方案说明沿用 rc.1 MANIFEST（不在本次重复测试）。
- FFmpeg 为 GPLv3 二进制（`ffmpeg 9.1-essentials_build-www.gyan.dev`，`--enable-gpl --enable-version3`）；GPLv3 全文已并入 `LICENSE.txt`，对应源码获取方式与真实哈希见 `docs\RC2-LICENSE-AUDIT.md`；随包不含 FFmpeg 源码。
