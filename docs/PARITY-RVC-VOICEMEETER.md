# 音棱 TimbreFacet 上游功能对标矩阵

锁定日期：2026-12-19。基线只用于功能对齐，不要求超过上游。

## 基线锁定

| 上游 | 版本 / Commit | 获取日期 | 许可 | 本机状态 |
|---|---|---|---|---|
| [RVC-Project/Retrieval-based-Voice-Conversion-WebUI](https://github.com/RVC-Project/Retrieval-based-Voice-Conversion-WebUI) | `81eed5e8f68b6bed1789f682fe78cdd324495afc`（2026-08-04） | 2026-12-19 | MIT | 源码参考，未随包分发 |
| RVC 实时模块（同仓库 `realtime_gui.py` / `infer/rtrvc.py`） | 同上；本项目 vendor 快照见 `vendor/RVC-Realtime/SHA256-upstream.txt` | 2026-12-19 | MIT | 已内置 `vendor/RVC-Realtime` 源码 |
| VB-Audio Voicemeeter + Remote SDK | 本机未检测到 `VoicemeeterRemote64.dll` 与官方引擎，版本无法锁定；按官方公开 Remote SDK 接口对齐 | 2026-12-19 | 官方产品 / SDK 声明 | 未安装（T-05/T-18 环境 Pending） |

## 结论

本机已实现并验证：实时 RVC 主链（离线转换路径）、共享模型目录、WebUI 托管、模型库刷新、模型/索引转换入口、离线试听、无 Voicemeeter 降级。**未完成对齐**：RVC 实时 `RMVPE/FCPE` 算法切换、`protect`、检索半径、稳定训练/索引实测（缺官方 Python 环境与 assets）。这些不是“暂不实现”，而是本版明确记录的缺口，详见下表。

## 矩阵

状态定义：已对齐 / 部分对齐 / 缺失 / 不适用。验证列中的 Pending 表示环境受限（无物理麦克风、无 RVC Python 环境/权重、无 Voicemeeter）。

| 功能域 | 上游入口 | 本产品实现 | 状态 | 验收证据 / 缺口 |
|---|---|---|---|---|
| RVC WebUI · 模型列表与刷新 | `webui.py` 模型下拉、`assets/weights` | `webui/workbench.py` `/api/models`；实时页 `modelLibraryPage` / `rvcFiles`；共享 `models/rvc/` | 已对齐 | `/api/status`、`/api/models` 实测；T-10 通过 |
| RVC WebUI · `.pth` 导出 ONNX | 官方推理/导出路径 | 工作台 `import_pth` 调用 `tools/import_voice.py` | 已对齐（入口） | 代码路径与源码挂载完成；本机缺 RVC Python 依赖，实测 Pending（附命令） |
| RVC WebUI · `.index` 转换 | `train_index.py` / index 导入 | 工作台 `import_index` 调用 `import_voice.py`（最多 4096 行） | 已对齐（受原生 4096 行限制） | 代码路径完成；索引实测 Pending（缺 faiss/样本索引） |
| RVC WebUI · 模型融合 / ckpt 处理 | `train/process_ckpt.py` | 未内置 | 不适用 | 本产品 v0.1.0 定位为模型管理/训练/实时上麦；模型融合由外部官方 WebUI 处理，不阻塞实时链路 |
| RVC WebUI · 人声/伴奏分离（pymss） | `tools/pymss_webui.py` | 未内置 | 不适用 | 与实时上麦主定位无关；外部 WebUI 可独立执行 |
| RVC WebUI · 预处理 / 切片 | `train/preprocess.py` | 工作台 `/api/train` 调用官方命令 | 已对齐（入口） | 未实测：缺 RVC Python 环境与数据集 |
| RVC WebUI · F0 提取（训练） | `train/dataset/extract_f0.py`，算法 pm/rmvpe/fcpe 等 | `/api/train` 入口调用官方脚本；本机 RVC 资源未安装 | 部分对齐 | 入口与参数透传完成；FCPE/Harvest/CREPE 需 RVC 环境；训练实测 Pending |
| RVC WebUI · HuBERT 特征 | `train/dataset/extract_hubert_feature.py` | `/api/train` 调用官方命令 | 已对齐（入口） | 需官方 `assets/hubert_base`；实测 Pending |
| RVC WebUI · 训练与保存 | `train/train.py`（v2/40 kHz/f0） | `/api/train` 调用官方命令 | 已对齐（入口） | 需官方 `pretrained_v2` 与 GPU/Python 环境；实测 Pending |
| RVC WebUI · 断点续训 | `train.py` 参数与 ckpt | 通过官方 `train.py` 入口 | 已对齐（入口） | 需官方环境；未独立回归 |
| RVC WebUI · 索引训练 | `train/train_index.py` | `/api/train_index` 调用官方命令 | 已对齐（入口） | 需官方环境与 exp；实测 Pending |
| RVC WebUI · 离线试听 | `webui.py` 推理试听 | 工作台 `/api/audition` → `TimbreFacet.exe --rvc-offline` | 已对齐 | 实测：`百灵女声` 输入 `tang_ref.wav` → `aud_test.wav` 成功，HTTP 返回 `/temp/aud_test.wav` |
| RVC WebUI · 模型选择与 ONNX | 模型下拉 / `.onnx` | 共享模型库、`modelDir`、`voice.onnx`+`content.onnx` | 已对齐 | 实时页启动前扫描（T-10 代码路径） |
| RVC 实时 · 输入/输出设备 | `realtime_gui.py` 设备选择 | `Pages.deviceBox` / `refresh()` WASAPI 设备枚举 | 已对齐（代码） | 设备枚举实测（CABLE/Realtek）；物理麦克风打开失败，T-04 Pending |
| RVC 实时 · 监听 | `realtime_gui.py` 监听开关 | `listenButton` + `publish(0)` | 已对齐（代码） | `sendMuted`/监听开关与原生总线；缺物理麦克风无法实测 |
| RVC 实时 · 音高 | `realtime_gui.py` 音高 | `m.pitch` ±24 半音 | 已对齐 | 参数入口；实时输出待 T-04 复测 |
| RVC 实时 · 索引率 | `index_rate` / `rtrvc.py` | `检索比例` 0–100%，`retrieval.hpp` | 已对齐（有限制） | 最多 4096 行；无索引文件时禁用 |
| RVC 实时 · 检索半径 | 上游检索参数 | 无独立半径控制 | 缺失 | 本机只提供检索比例与 96 维投影 top-8；后续版本需补 |
| RVC 实时 · 音高保护 | `protect` 清辅音保护 | 未实现 | 缺失 | 原生 `rvc.hpp` 无 protect 参数；T-17 已记录 |
| RVC 实时 · 响度/静音阈值 | `rms_mix_rate`、gate | `gate`、`响度跟随`、`输出预降噪` | 已对齐（参数语义） | 原生 `Channel` 实现；缺听感实测 |
| RVC 实时 · f0 算法切换 | `pm / rmvpe / fcpe` 等 | `音高算法：PM / YIN` | 部分对齐 | 缺 RMVPE/FCPE；`rvc.hpp` 仅 pitch_ac + yin |
| RVC 实时 · 延迟/缓冲 | block/crossfade/extra | `输出预填充`、`额外缓冲`、`GPU 分块`、`有效上下文` | 已对齐（参数） | 原生 605 ms 输入窗；端到端延迟待硬件复测 |
| RVC 实时 · 热切换/录音回放 | 实时 GUI 控件 | 参数热更新、录音、打开文件夹 | 已对齐（参数） | 无物理麦克风，录音/实时 Pending |
| Voicemeeter · 通道路由 | 官方面板/Remote API | `src/Remote.cs` 动态绑定 + `busi` 混音 | 已对齐（代码） | 本机无官方 DLL，T-18 Pending |
| Voicemeeter · 增益/静音/独奏/单声道 | 官方参数 | `ConsoleState` / `ConsolePage` 参数读写 | 已对齐（代码） | 同上；T-06 未安装降级已测 |
| Voicemeeter · EQ/电平表/设备 | 官方参数/电平 | `Remote.cs` / `ConsolePage` | 已对齐（代码） | 同上 |
| Voicemeeter · 录制/回放与场景 | 官方录音/场景 | `Scenes.cs` 本地场景 + Remote 参数 | 已对齐（代码） | 官方场景未实测 |
| Voicemeeter · 参数回读 | Remote Get/Set | `Remote.cs` 先读后写、回读核验 | 已对齐（代码） | 缺官方 DLL，T-18 Pending |
| 模型/工作流互通 | 模型目录约定 | `models/rvc/` 共享、刷新实时模型库 | 已对齐 | T-10 通过；WebUI 模型列表可读 |
| 缺口闭环 | 3.6 矩阵 | 本文件 | **未闭环** | T-16/T-17/T-18 中训练、实时 F0/protect/半径、Voicemeeter 硬件项为 Pending/缺失，已在上述行明示 |

## 逆向重建证据

- **RVCPlus**：公开渠道未找到 GitHub/Gitee 源码仓库；B 站作者视频 `BV1yPHs6AETv` 置顶评论给出 QQ 群 833931846，未取得发行包，因此**未做二进制反汇编/反编译**，未复制其界面或资源。
- **本产品兜底工作台**：按官方 RVC WebUI 的公开功能域（模型管理、`.pth` 导出、索引转换、试听、训练命令合同）以干净室方式重写 `webui/workbench.py`；无 `webui/` 时使用 `tools/workbench.py`。分析工具：Python 3 标准库、官方 RVC MIT 源码阅读；回归结果见 `docs/TEST-REPORT.md`。
- **RVC 上游实时模块**：使用 `vendor/RVC-Realtime` 原始 MIT 源码，仅移植其功能概念（`extra_time`、crossfade、index、protect 作为缺口），未复制闭源二进制。
- **Voicemeeter**：只使用公开 Remote API 的自行编写的 P/Invoke 适配；不复制、不打包官方驱动、安装器或界面素材。

## 复测命令

```powershell
# WebUI 与健康检查
& .\TimbreFacet.exe --no-startup-animation
# 工作台启动后：
Invoke-WebRequest http://127.0.0.1:7865/health

# 离线试听（无需物理麦克风）
.\TimbreFacet.exe --rvc-offline .\models\rvc\<音色> .\input.wav .\out.wav
```
