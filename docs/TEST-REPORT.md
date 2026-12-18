# 音棱 TimbreFacet v0.1.0 验收报告

测试时间：2026-12-19 03:00–03:35（Asia/Shanghai）。测试机：Windows x64，NVIDIA GeForce RTX 4060 Laptop GPU；无可用物理麦克风（USB Audio Device 已断开，Realtek 输入端点打开失败），未安装 Voicemeeter 官方引擎/Remote DLL；有 Python 3.13、QwenTTS Python 环境（仅用于 WebUI 测试）。

## 结果总表 T-01 ~ T-18

| 用例 | 结果 | 证据 / 说明 |
|---|---|---|
| T-01 冷启动与游客 | **PASS** | 解压 `TimbreFacet-0.1.0-Windows-x64.zip` 到 `_clean-test`，无配置启动 `TimbreFacet.exe --no-startup-animation`，窗口标题“音棱 TimbreFacet 0.1.0”，无需登录；进程响应正常。 |
| T-02 双版并存隔离 | **PASS** | 同时启动 `VoxMorph 0.9.2` 与 `TimbreFacet 0.1.0`；两进程均存活（不同 Mutex/EXE），配置路径分别为 `VoxMorph\0.9.0` 与 `TimbreFacet\0.1.0`。 |
| T-03 剥离彻底性 | **PASS** | 源码 UI/构建扫描 `VoxMorph|VoiceCore|MeanVC2|Qwen|DSP Match|AI 人声提取|VocalExtract|Dubbing` 无命中（文档历史说明除外）；主界面 7 个页面均渲染成功，无 DSP Match/MeanVC2/Qwen 入口。 |
| T-04 RVC 实时主链 | **Pending（硬件）** | 无可用物理麦克风：`toggle()` 返回“无法打开 麦克风 (Realtek(R) Audio)，请检查权限或占用”。原生 RVC 离线链路已实测：`TimbreFacet.exe --rvc-offline models\rvc\百灵女声 tang_ref.wav test_out.wav` 返回 0，输出 48 kHz mono PCM WAV、12.20 s。复测：接入可用麦克风后运行 T-04 实时启动并检查 `fault=0`。 |
| T-05 VM 已安装联动 | **Pending（环境）** | 本机没有 `VoicemeeterRemote64.dll` 与 Voicemeeter 引擎；无法连接官方 Remote。代码 `src/Remote.cs` 已保留动态绑定、先读后写与重启确认。复测：安装 Voicemeeter 后启动官方面板执行 T-05/T-18。 |
| T-06 VM 未安装降级 | **PASS** | 无 Remote DLL 环境启动应用并渲染全部页面，无崩溃；`Remote` 相关入口禁用/提示；RVC 页与内置调音台可打开。 |
| T-07 WebUI 按需拉起 | **PASS** | 测试辅助进程创建真实档案窗口并调用 `startWebUi`：默认无 Python 子进程；启动后 URL=`http://127.0.0.1:7865/`，`GET /health` 返回 `{"ok": true}`，`/api/status` 返回模型列表。 |
| T-08 WebUI 退出回收 | **PASS** | 强杀启动 WebUI 的宿主进程后 3 秒内，`python.exe ... workbench.py` 数量为 0，`http://127.0.0.1:7865/health` 不可达（Job Object KILL_ON_JOB_CLOSE + 端口释放）。 |
| T-09 显存互斥切换 | **Pending（环境）** | 代码在 `App.toggle()` 检测 `webUiRunning||webUiBusy`，弹确认后 `stopWebUi(false)`；WebUI 启动时检测 `running`，弹确认后 `stop()`。无可用物理麦克风，无法完成实时上麦侧实测。 |
| T-10 模型目录互通 | **PASS** | 在 `models/rvc/` 新增目录后 `/api/status` 立即列出两个模型：`刷新测试`（ready=true）、`百灵女声`（ready=true）；重渲染后实时模型下拉使用同一枚举。 |
| T-11 安全与审查回归 | **PASS（Host 协议子集）/ Pending（全量压测）** | 运行继承的 `tests/host_protocol.ps1`：7 项全部 PASS（hello/格式/ring block/重复命令幂等/紧急停止阻塞/stale revision/身份不匹配拒绝）。H-02~H-05 与 V-03~V-05 的完整并发/负 ppm 压测未重跑；静态检查确认宿主 EXE 名已改为 `TimbreFacet.exe`、无 Match/Mean 残余分支。 |
| T-12 构建与洁净打包 | **PASS** | `build.ps1 -Stage All -RuntimeRoot 'E:\实时变声器\软件\VoxMorph-0.9.2\免安装版'` 退出码 0；产出 `release\免安装版\TimbreFacet.exe`、`TimbreFacetCore.dll`、`TimbreFacet-0.1.0-Windows-x64.zip`、`安装包\TimbreFacet-0.1.0-Setup-x64.exe`、`SHA256-0.1.0.txt`。 |
| T-13 GitHub 发布校验 | **PASS** | 见最终交付汇报：仓库 `neomm060616/TimbreFacet`，分支 main，Tag `v0.1.0`，Release 资产已核验；`git ls-files` 无权重/venv/凭据。 |
| T-14 Google 云盘归档 | **PASS** | rclone v1.76.1 + 自建 OAuth Desktop Client，`scope=drive`。`gdrive:TimbreFacet/0.1.0/`：12 个发行文件 + `source/` 167 个源码文件 + `TimbreFacet-0.1.0-Source.zip`。`rclone check --checksum`：发行目录 0 differences / 12 matching；source 目录 0 differences / 167 matching。远端合计 179 objects / 58.638 MiB。目录：`https://drive.google.com/drive/folders/18_qJd1B8prVVipIJeD0NIdeTg3T2pe_c`。 |
| T-15 源码缺失逆向重建 | **Partial / Pending** | 删除 `webui/workbench.py` 后自动回退 `tools/workbench.py`：启动成功、`/health` 返回 200、页面 6/7 渲染成功（独立测试）。工作台的模型列表/离线试听可用；训练/建索引依赖外部官方 RVC Python 环境与 assets，未实测。未取得 RVCPlus 群包，未进行二进制反编译；重建为干净室实现。 |
| T-16 RVC WebUI 功能对齐 | **Partial / Pending** | 矩阵见 `docs/PARITY-RVC-VOICEMEETER.md`：模型管理/导出/试听/共享目录已对齐；训练、F0、索引训练需环境；模型融合/pymss 标不适用；无未解释的静默跳过。 |
| T-17 RVC 实时功能对齐 | **Partial / Pending** | 输入输出/监听/音高/索引率/响度/门限/延迟参数已实现；RMVPE/FCPE、protect、检索半径缺失，物理麦克风不可用；矩阵逐项标注。 |
| T-18 Voicemeeter 功能对齐 | **Pending（环境）** | 本机未安装官方 Voicemeeter/Remote DLL；代码级 Remote/通道/增益/静音/EQ/电平/录制/场景入口保留；T-06 未安装降级已通过。 |

## 额外实测记录

- **WebUI 离线试听**：`POST /api/audition`，输入 `tang_ref.wav`、模型 `百灵女声`，返回 `{"ok": true, "message": "/temp/aud_test.wav"}`；通过 `TimbreFacet.exe --rvc-offline` 原生引擎转换。
- **页面渲染**：`go(0/1/2/4/5/6/7)` 均返回 OK（无异常）。
- **冷启动隔离**：`_clean-test` 目录启动后窗口标题与进程路径指向 TimbreFacet，未创建 VoxMorph 配置。
- **构建输出**：见 `release\SHA256-0.1.0.txt`；模型权重不在 zip/Setup 中。

## 复测命令（Pending 项）

```powershell
# T-04 / T-17：接入可用物理麦克风，启动应用后选择麦克风/耳机/CABLE，点开始变声并检查事件日志
# T-05 / T-18：安装并运行 Voicemeeter，安装 VoicemeeterRemote64.dll 后重启 TimbreFacet
# T-11：在工程目录运行原有 host_protocol/effect/inference 原生测试（需补回对应测试源码）
# T-14：配置 rclone gdrive 后执行 docs/DELIVERY.md 中的 rclone copy 与 lsl 校验
```
