# 音棱 TimbreFacet v0.1.1 验收报告

测试时间：2026-12-19。目标机：Windows x64 / RTX 4060 Laptop；无可用物理麦克风；未安装 Voicemeeter 官方引擎/Remote DLL；无官方 RVC Python 环境/assets；无 faiss（系统 Python 3.13）。执行状态严格区分 PASS / Partial / Pending / FAIL。

## 执行环境

- 构建：`.NET Framework csc 4.8`、MinGW-w64 g++ 16.2、`onnxruntime.dll`/`DirectML.dll` 来自只读 `VoxMorph-0.9.2\免安装版`。
- 版本真源：`VERSION=0.1.1`；`check_sync.ps1` 通过，`webui/workbench.py` 与 `tools/workbench.py` SHA256 一致（`bdeabf093933c6e2f99e8502949a3a20d76587efedbc0ffc0492d4223928ab9a`）。
- 模型：`百灵女声`（本地测试模型，不随发行包分发）；输入样本 `tang_ref.wav`（48 kHz mono）。

## T-01 ~ T-24 结果

| 用例 | 结果 | 命令 / 关键证据 |
|---|---|---|
| T-01 冷启动与游客直启 | **PASS** | 解压 `TimbreFacet-0.1.1-Windows-x64.zip` 到 `_clean-test-0.1.1`，运行 `TimbreFacet.exe --no-startup-animation`；窗口标题 `音棱 TimbreFacet 0.1.1`，无需登录，进程响应正常。 |
| T-02 与 VoxMorph 并存 | **PASS** | 同时启动 `VoxMorph 0.9.2` 与 `TimbreFacet 0.1.1`，窗口/进程均存活：`VoxMorph 0.9.2 · DSP Match` 与 `音棱 TimbreFacet 0.1.1`；数据目录与 Mutex 独立。 |
| T-03 剥离彻底性与品牌 | **PASS** | `src/` 正则扫描 `VoxMorph|MeanVC2|Qwen|DSP Match|VocalExtract|音灵|TimbreFacetOffline084` 无命中；`go(0/1/2/4/5/6/7)` 页面全部 OK；旧键仅保留 `TimbreFacetOffline010` 迁移回退。 |
| T-04 RVC 实时主链 | **Pending（硬件）** | 无可用物理麦克风，实时上麦未测；离线主链 PASS：`TimbreFacet.exe --rvc-offline models/百灵女声 tang_ref.wav out.wav --json` 退出 0，输出 48 kHz mono PCM WAV 1,171,500 字节、12.203 s。有麦克风后复测实时启动与 `fault=0`。 |
| T-05 Voicemeeter 已安装联动 | **Pending（环境）** | 本机无 `VoicemeeterRemote64.dll`；`Remote.cs` 核心未改。安装官方 Voicemeeter 后打开「连接控制」复测增益/静音/EQ/电平/回读。 |
| T-06 Voicemeeter 未安装降级 | **PASS** | 无 Remote DLL 环境启动应用并渲染全部页面无异常；Remote 入口禁用/提示；内置调音台与 RVC 页可打开。 |
| T-07 WebUI 按需拉起与严格探活 | **PASS** | 启动后 `GET /health` 返回 `{"ok": true, "app": "TimbreFacet", "version": "0.1.1", "pid": ...}`；假端口 7865 返回 `hello` 时自动跳过并选 7866（T-24 测试）。 |
| T-08 WebUI 退出/强杀回收 | **PASS** | `tests/test_webui_host_fallback.ps1` 强杀宿主后等待 2 秒，含 `tf11-host-`/`workbench.py` 的 python 进程为 0；Job Object + `taskkill /T` 生效。 |
| T-09 显存互斥切换与冷却 | **Pending（硬件）** | 代码路径已完成：`App.toggle()` 检测 `webUiRunning||webUiBusy`、停止后 `stopWebUi()` 轮询端口释放并等待 400 ms；无物理麦克风无法完成实时侧实测。 |
| T-10 共享模型目录互通 | **PASS** | `models/rvc/` 新增模型后 `/api/status`、`/api/models` 立即列出；`tests/test_workbench.py::test_model_index_meta` 验证 `voice.onnx/content.onnx` + 索引/元数据；实时页共用 `sharedModelNames()`。 |
| T-11 安全与宿主协议回归 | **PASS** | `tests/host_protocol.ps1` 7/7 PASS；`test_workbench.py` Host/Origin 403、路径穿越 404、`_temp` 清理 PASS；无 token/权重入仓。 |
| T-12 构建与洁净打包 | **PASS** | `build.ps1 -Stage All -RuntimeRoot <VoxMorph-0.9.2\免安装版>` 退出 0；产出 exe、DLL、zip、Setup、Source.zip、manifest、SHA256；zip 禁止后缀扫描 `bad=[]`；冷启动 PASS。 |
| T-13 GitHub 同名仓发布校验 | **PASS** | 私有仓 `neomm060616/TimbreFacet`；`main` 已推、Tag `v0.1.1`（构建提交 `b7d28308f85a97121f6e07266394ff900e1d29f05346734567c99b8e36358115`）；Release `https://github.com/neomm060616/TimbreFacet/releases/tag/v0.1.1` 已发布，11 个资产并通过 API size/digest 回读；仓库仍为 Private。 |
| T-14 Google 云盘归档校验 | **PASS** | `gdrive:TimbreFacet/0.1.1/` 发行根 13 文件 + `source/` 181 文件 + 任务书副本；`rclone check --checksum`：0 differences / 13 matching（发行根）、0 differences / 181 matching（source）；总计 194 objects / 59.999 MiB；未修改 0.1.0。 |
| T-15 源码缺失兜底回退 | **PASS** | `tests/test_webui_host_fallback.ps1` 删除 `webui/` 后由 `tools/workbench.py` 启动，无 WorkingDirectory 异常，`/health` 200，页面 6/7 渲染正常。 |
| T-16 RVC WebUI 功能对齐 | **Partial** | 异步 JOBS、诊断、目录契约、假端口跳过、`/health`、无后端 400/409 已实测；真实训练/索引因缺官方 Python 环境与 assets 标 Pending。 |
| T-17 RVC 实时功能对齐 | **Partial** | `protect`/`indexRadius` 原生数学测试 PASS；F0 枚举 0..3 与缺权重回退 PM 已实现并测试；真实实时上麦、RMVPE/FCPE ONNX 推理未实测/未适配（明确缺口）。 |
| T-18 Voicemeeter 功能对齐 | **Pending（环境）** | Remote 代码入口保留、`External.cs` 注册表键改为新键+旧键回退；官方 DLL 缺失，T-05/T-18 待安装复测。 |
| T-19 26→29 配置平滑迁移 | **PASS** | `tests/test_config_migration.ps1`：0.1.0 26 元配置启动后迁移为 29 元、`k[26..28]=[50,0,0]`、原 0..25 不变，`canSave=True`。 |
| T-20 WebUI 异步 JOBS 引擎 | **PASS** | `python -m unittest tests.test_workbench tests.test_import_voice_cli`：12 tests OK；覆盖异步生命周期、取消、并发 409、Host/Origin、temp 清理、XSS escape、双份一致性。 |
| T-21 离线 CLI 参数化 | **PASS** | `tests/test_offline_cli.ps1`：5 参数兼容 PASS；`--pitch 0`/`--pitch 4` 输出哈希不同；`--protect 0.33`、`--json` 字段正确；f0Used=pm。 |
| T-22 自动绑 f32 与 kmeans 导入 | **Partial** | `tests/test_auto_index.ps1`：合法 `features.f32` 自动绑定、非法大小清空 PASS；`test_import_voice_cli.py` 无依赖/非法扩展名结构化退出 PASS；真实 faiss kmeans 因本机缺 faiss-cpu Pending。 |
| T-23 protect/半径/F0 降级 | **PASS** | `build/test_rvc_math.exe`：protect=0.50 零差异、protect=0 清音保留原特征、indexRadius 超距回退、缺 rmvpe 回退 PM 全部 PASS。 |
| T-24 单一真源与双份同步 | **PASS** | `tools/check_sync.ps1` 退出 0；两份 workbench.py 字节一致；VERSION/CHANGELOG/README/MODEL_GUIDE 校验通过；假端口跳过测试 PASS。 |

## 测试命令汇总

```powershell
python -m unittest tests.test_workbench tests.test_import_voice_cli
powershell -File tests\host_protocol.ps1
g++ -std=c++17 -O2 tests\test_rvc_math.cpp -o build\test_rvc_math.exe; .\build\test_rvc_math.exe
powershell -File tests\test_config_migration.ps1
powershell -File tests\test_auto_index.ps1
powershell -File tests\test_webui_host_fallback.ps1
powershell -File tests\test_offline_cli.ps1
powershell -File tools\check_sync.ps1
```

## 环境受限复测

```powershell
# 物理麦克风 / 实时
Start-Process .\TimbreFacet.exe -ArgumentList '--no-startup-animation'
# 选择麦克风/监听/CABLE -> 开始变声，检查事件日志 fault=0

# Voicemeeter
# 安装并启动官方 Voicemeeter；打开 TimbreFacet -> 连接控制 -> 增益/静音/EQ/电平回读

# RVC 官方环境
$env:RVC_WEBUI_PYTHON = "E:\rvc_env\.venv\Scripts\python.exe"
# 在 webui\rvc_webui\ 放置官方源码与 assets；提交 /api/train，检查 /api/jobs 与自动导出

# 真实索引（需 faiss-cpu）
python tools\import_voice.py .\added.index .\models\rvc\<模型> --sampling kmeans --json
```
