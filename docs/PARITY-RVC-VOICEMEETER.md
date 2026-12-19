# 音棱 TimbreFacet 上游功能对标矩阵（v0.1.1）

锁定日期：2026-12-19。基线只用于功能对齐，不要求超过上游。

## 基线锁定

| 上游 | 版本 / Commit | 获取日期 | 许可 | 本机状态 |
|---|---|---|---|---|
| [RVC-Project/Retrieval-based-Voice-Conversion-WebUI](https://github.com/RVC-Project/Retrieval-based-Voice-Conversion-WebUI) | `81eed5e8f68b6bed1789f682fe78cdd324495afc`（2026-08-04） | 2026-12-19 | MIT | 源码参考，未随包分发 |
| RVC 实时模块（同仓库 realtime_gui / rtrvc 语义） | 同上；vendor 快照见 `vendor/RVC-Realtime/SHA256-upstream.txt` | 2026-12-19 | MIT | 已内置 `vendor/RVC-Realtime` |
| VB-Audio Voicemeeter + Remote SDK | 本机未安装官方引擎/Remote DLL，版本无法锁定；按公开 Remote API 对齐 | 2026-12-19 | 官方产品 | 未安装（T-05/T-18 Pending） |

## v0.1.1 结论

- **已落地并实测**：WebUI 异步 JOBS/日志/取消/409、`/api/status` 分项诊断、严格 `/health`、Host/Origin 防护、目录契约 `webui/rvc_webui` 优先 + `webui` 回退、离线 CLI 全参数化（默认 pitch=0）、自动绑定 features.f32、`protect`、`indexRadius`、Mix 26→29 迁移、`configureV2`、IPC 0x564D8402、Host 协议 7/7、WebUI 兜底/假端口跳过、Python unittest。
- **环境受限 Pending**：物理麦克风（T-04/T-09/T-17 听感/延迟）、Voicemeeter（T-05/T-18）、官方 RVC Python 环境与 assets（真实训练/索引/ONNX 导出）、faiss（真实 kmeans 索引转换，T-22 真实转换）。
- **明确缺口**：RMVPE/FCPE 已实现枚举与缺权重回退 PM 的框架，但**尚未接入真实 ONNX F0 推理**；UI/矩阵已标注，不伪装为已对齐。

## 矩阵

状态定义：已对齐 / 部分对齐 / 缺失 / 不适用。验证列的 Pending 表示环境受限。

| 功能域 | 上游能力 | v0.1.0 状态 | v0.1.1 状态 | 证据 / 缺口 |
|---|---|---|---|---|
| RVC WebUI · 模型列表/刷新 | 模型下拉、assets/weights | 已对齐 | 已对齐 | `/api/models`、`/api/status`、实时页模型库；T-10 |
| RVC WebUI · `.pth → ONNX` | 推理导出 | 入口 | 已对齐（入口） | `import_pth` + import_voice.py；实测 Pending（缺 RVC torch/onnx） |
| RVC WebUI · `.index → f32` | 索引 | 均匀抽稀 | 已对齐（kmeans/uniform + meta） | 无依赖退出码/参数测试 PASS；faiss 真实转换 Pending |
| RVC WebUI · 模型融合/ckpt | process_ckpt | 不适用 | 不适用 | 外部官方 WebUI 负责，非实时上麦定位 |
| RVC WebUI · pymss 人声分离 | pymss | 不适用 | 不适用 | 外部官方 WebUI 负责 |
| RVC WebUI · 预处理/切片 | preprocess.py | 入口 | 已对齐（入口） | `/api/train` 异步；真实训练 Pending |
| RVC WebUI · F0 提取（训练） | pm/rmvpe/fcpe 等 | 部分 | 部分对齐 | 透传 f0/device；真实权重 Pending |
| RVC WebUI · HuBERT 特征 | extract_hubert_feature.py | 入口 | 已对齐（入口） | 透传 CUDA/CPU；真实 assets Pending |
| RVC WebUI · 训练与保存 | train.py | 同步阻塞 | 已对齐（异步入口） | JOBS/取消/自动导出；真实训练 Pending |
| RVC WebUI · 断点续训 | train.py 参数 | 入口 | 部分对齐 | 透传 epochs/batch/saveEvery；resume 参数透传未独立实测 |
| RVC WebUI · 索引训练 | train_index.py | 同步阻塞 | 已对齐（异步入口） | `/api/train_index` 异步；真实环境 Pending |
| RVC WebUI · 离线试听 | 音高/索引/protect/算法 | 写死 +4/空索引 | 已对齐 | T-21：pitch0 vs pitch4、protect、JSON、5 参数兼容 |
| RVC 实时 · 输入/输出设备 | 设备选择 | 代码 | 已对齐（代码） | T-04 硬件 Pending |
| RVC 实时 · 监听 | 监听开关 | 代码 | 已对齐（代码） | T-04 Pending |
| RVC 实时 · 音高 | 半音 | 已对齐 | 已对齐 | CLI 实测 pitch/JSON；实时待麦克风 |
| RVC 实时 · 索引率 | index_rate | 已对齐（4096 行） | 已对齐（4096 行） | 自动绑定 features.f32；T-22 |
| RVC 实时 · 检索半径 | 上游距离阈值 | 缺失 | **已对齐** | k[27] 映射余弦距离 0.05..1.00；T-23 超距回退 PASS |
| RVC 实时 · 清辅音保护 | protect | 缺失 | **已对齐** | k[26] 0..50；T-23 protect=.5 零差异、protect=0 保留 orig PASS |
| RVC 实时 · 响度/静音阈值 | rms_mix/gate | 已对齐 | 已对齐 | 参数与原生 Channel；听感待硬件 |
| RVC 实时 · F0 算法切换 | PM/RMVPE/FCPE | 仅 PM/YIN | **部分对齐** | k[21] 0..3；RMVPE/FCPE 缺权重回退 PM 已验证；真实 ONNX F0 推理未接入 |
| RVC 实时 · 延迟/缓冲 | block/crossfade | 已对齐（参数） | 已对齐（参数） | 端到端延迟待硬件 |
| RVC 实时 · 热切换/录音 | 实时 GUI | 代码 | 已对齐（代码） | T-04/T-09 硬件 Pending |
| Voicemeeter · 通道路由 | Remote API | 代码 | 已对齐（代码） | Remote.cs 核心未改；T-06 降级 PASS |
| Voicemeeter · 增益/静音/独奏/单声道 | Remote 参数 | 代码 | 已对齐（代码） | 官方 DLL Pending |
| Voicemeeter · EQ/电平/设备 | Remote 参数/电平 | 代码 | 已对齐（代码） | 官方 DLL Pending |
| Voicemeeter · 录制/场景/回读 | 官方场景/Remote | 代码 | 已对齐（代码） | 官方 DLL Pending |
| 模型/工作流互通 | models/rvc 共享 | 已对齐 | 已对齐 | T-10；自动绑定索引 |
| 配置兼容 | preferences | v0.1.0 26 元 | **已对齐** | T-19 只读迁移 26→29，canSave=true |
| 安全边界 | Host/Origin/temp | 无 | **已对齐** | T-11 unittest：403/404/TTL；Job/进程树 |
| 目录契约 | rvc_webui/webui | 冲突 | **已对齐** | resolve_rvc_backend 优先 rvc_webui，回退 webui；T-16 入口 |
| 源码缺失兜底 | workbench 回退 | 失败 | **已对齐** | T-15/T-24：删除 webui 后 tools 兜底，假端口跳过；check_sync 守卫 |

## 场景/品牌清理

- `Scenes.cs` 的 `@VCTK-40k` → `@SHARED`，旧场景 JSON 兼容映射；共享目录为空时给出“请先在 RVC WebUI 导入模型”。
- DSP 场景/引擎信息明确显示“基础调音（免模型旁路）”，避免误解为已剥离的 DSP Match。
- `src/` 品牌扫描无 `VoxMorph / MeanVC2 / Qwen / DSP Match / VocalExtract / 音灵 / TimbreFacetOffline084` 残留（历史文档/兼容旧键除外）。

## 逆向重建证据

- **RVCPlus**：公开渠道未找到仓库或发行包，未做二进制反编译；未复制其界面/资源。
- **兜底工作台**：`webui/workbench.py` 为干净室实现，`tools/workbench.py` 字节级一致（SHA256 由 check_sync 校验），无 `webui/` 时工作台仍可启动。
- **RVC 上游实时模块**：保留 `vendor/RVC-Realtime` MIT 源码与 SHA 清单，protect/radius/F0 枚举语义按上游对齐；RMVPE/FCPE 真实 ONNX 推理未适配，明确标注为后续版本工作。

## 复测命令

```powershell
# 单元与协议
python -m unittest tests.test_workbench tests.test_import_voice_cli
powershell -File tests\host_protocol.ps1
g++ -std=c++17 -O2 tests\test_rvc_math.cpp -o build\test_rvc_math.exe; .\build\test_rvc_math.exe
# WebUI 兜底/假端口/强杀
powershell -File tests\test_webui_host_fallback.ps1
# 离线 CLI（有模型时）
powershell -File tests\test_offline_cli.ps1
```
