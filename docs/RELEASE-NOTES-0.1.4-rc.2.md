# TimbreFacet 0.1.4-rc.2 — 本地离线 AI 音频工作站

**版本**：0.1.4-rc.2（候选发布版）  
**平台**：Windows 11 x64（.NET Framework 4.8，DirectML/CPU）  
**许可与第三方**：见 `LICENSE`、`LICENSE.txt`、`docs\RC2-LICENSE-AUDIT.md` 与 `docs\native-notices\`

## 一句话介绍

音棱 TimbreFacet 是一款面向 Windows 的专业本地离线 AI 音频工作站：把 RVC 实时变声、专业调音台、音色资产管理、音频分析、批量变声、人声分离、离线文本转语音、模型训练与模型工具整合在同一套原生 WPF 桌面界面中。

## 0.1.4-rc.2 更新亮点

### 界面与实时变声

- 全新原生 WPF 工作站：可折叠导航、全局状态栏、右侧高级参数面板、底部任务/状态提示。
- 简洁、标准、专家三种实时变声首页；音色卡片、说话人选择、收藏、音高/共振峰/降噪/预设、真实输入输出电平与处理耗时。
- 蓝白、深色、渐变紫三套主题，自定义主题导入/导出/编辑保持兼容；0.1.3 配置只读备份迁移。
- 专业调音台、五通道/总线路由、场景、Remote、原有快捷键与全局急停保留。

### 音色库与模型资产

- 搜索、收藏、最近使用/导入、自定义分类、标签、本机封面、异常模型筛选。
- 卡片/列表视图与模型详情；从 `voice.meta.json` 读取版本、采样率、维度、F0、说话人数与索引状态。
- 模型诊断、重复提示、硬链接保护下的物理删除确认、从库移除仅删管理记录。
- 保留 `.pth`/`.index`/ONNX 目录导入与多说话人动态 speaker_id。

### 音频分析

- 基于原生 scope 的真实输入/输出双轨波形、FFT（1024–8192 点、多窗函数、dBFS、平滑/峰值保持）、声谱图与 Peak/RMS/削波。
- 输入/输出 F0 自相关估计与无声帧处理；分析在 UI 定时器拉取有界 ring，音频线程不直接调用 WPF。

### 训练与模型工具

- 训练项目列表、八步流程概览、只读数据集扫描、真实 Epoch/Loss/CPU/内存监控、日志导出/筛选。
- 保留原有单/多说话人、32k/40k/48k、v1/v2、F0、PM/RMVPE、续训/从头训练、索引与 ONNX 导出参数。
- 保留 `process_ckpt` 的 merge/extract/info/inspect 真实后端入口与任务管理。

### 音频创作工具

- 统一任务管理：等待/运行/成功/失败/已取消，日志、取消、重试、结果路径与历史；实时变声优先的资源互斥。
- 原生 WPF 播放器：本地 WAV/解码波形、播放/暂停/停止、定位、时间、音量、循环、区间、A/B、打开目录。
- 音频变声：原声/结果双轨、独立离线参数副本、批量队列、输出命名与格式、重试/取消、实际耗时；保留六种 F0 与原有推理参数。
- 人声分离：五模型独立工作区、原声/人声/伴奏三轨试听、静音/独奏/音量、分轨/全部导出、送入音频变声、加入训练数据集副本（不改原始数据集）。
- 离线 TTS：使用 Windows System.Speech/SAPI 本机语音，支持多语音/语言、文本导入、字符统计、语速/音高/音量、分段合成与合并、历史与导出，以及可选 SAPI→RVC 原生推理工作流。

### 发布工程与安全

- 完整 Windows ZIP：主程序/Core、`webui\rvc_webui` 283 个上游源文件与 10 个 assets、runtime/python、tools/ffmpeg、`models\rvc\_base`、pymss 五模型权重与工具脚本。
- Setup 离线安装：Setup 自动校验同目录/上级目录的 Runtime 与权重包并解压部署，无需手动复制 assets、配置 Python 或联网。
- 安装清单逐文件 SHA256/暂存一致性校验、可恢复迁移事务、拒绝覆盖已发布目录、硬链接/符号链接保护。
- 独立 `PythonRuntime` 与 `SeparateWeights` 归档、完整 SHA256 清单与分卷合并说明。

## 下载与安装

1. **免安装 ZIP（推荐）**：下载 `TimbreFacet-0.1.4-Windows-x64.zip` 全部分卷并合并，解压到可写目录，运行 `TimbreFacet.exe`。首次启动自动把 0.1.3 配置只读备份迁移到 `%LOCALAPPDATA%\TimbreFacet\0.1.4\Guest`，不会修改旧配置。
2. **离线 Setup**：将 `TimbreFacet-0.1.4-Setup-x64.exe` 与 `TimbreFacet-0.1.4-PythonRuntime-x64.zip`、`TimbreFacet-0.1.4-SeparateWeights-x64.zip` 放在同一目录，运行 Setup 选择安装路径；Setup 会自动校验并部署运行库与分离权重。支持 `/currentUser <目录>` 静默安装。
3. **校验**：下载同目录 `SHA256-0.1.4.txt`、`RELEASE-MANIFEST.md`、各分卷的 SHA256/`parts-manifest.json`；按 `JOIN-README.txt` 的 `copy /b` 命令合并分卷。

## 已知限制（请先阅读）

- 当前为 **rc.2 候选版**，不是最终质量签名版；`Harvest` 实时 90/140 ms 与 `CREPE` 90 ms 分块存在超预算/欠载记录，`CREPE` 冷启动较慢；稳定性要求高时优先使用 FCPE/PM 或更大分块。
- GPU 使用率/显存遥测不可用；物理多显示器/DPI、Voicemeeter/CABLE 端到端路由、8h/24h 长稳、完整 Setup 静默安装与全部训练规格尚未在 rc.2 重验。
- 本机完整 Windows ZIP 的发布目录文件是指向 `C:\TimbreFacet-0.1.4-rc.2-archive\TimbreFacet-0.1.4-Windows-x64.zip` 的符号链接；分发时需复制实际文件或 GitHub Release 分卷。
- 完整测试通过/失败/未验证清单见 `docs\TEST-REPORT-0.1.4.md`、`docs\KNOWN-ISSUES-0.1.4.md`、`docs\RC2-PROGRESS.md`。

## 支持与反馈

问题复现请使用 `--rvc-offline --json` 或 `tools\` 脚本输出并保留日志；勿提交个人音频、模型权重或凭据。许可证与第三方权重来源见 `docs\RC2-LICENSE-AUDIT.md`。
