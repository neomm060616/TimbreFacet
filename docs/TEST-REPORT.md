# 音棱 TimbreFacet v0.1.2 验收报告

测试时间：2026-12-19。目标机：Windows x64 / RTX 4060 Laptop；无可用物理麦克风；未安装 Voicemeeter 官方引擎/Remote DLL；无官方 RVC Python 环境/assets；系统 Python 3.13 无 faiss、无 torch。严格区分 PASS / Partial / Pending / FAIL。

## 环境与构建

- `VERSION=0.1.2`；`build.ps1 -Stage All -RuntimeRoot <VoxMorph-0.9.2\免安装版>` 退出 0。
- `tools/check_sync.ps1` 退出 0；`webui/workbench.py` 与 `tools/workbench.py` SHA256 一致。
- 本地测试模型：`百灵女声`（不随发行包分发）；测试输入：`tang_ref.wav`（48 kHz mono，10.000 s）。
- 洁净 zip 禁止后缀扫描 `bad=[]`；冷启动窗口标题 `音棱 TimbreFacet 0.1.2`。

## T-01 ~ T-28 结果

| 用例 | 结果 | 命令 / 关键证据 |
|---|---|---|
| T-01 冷启动与游客 | **PASS** | 解压 `TimbreFacet-0.1.2-Windows-x64.zip` 到 `_clean-test-0.1.2`，运行 `TimbreFacet.exe --no-startup-animation`；窗口标题 `音棱 TimbreFacet 0.1.2`，无需登录。 |
| T-02 与 VoxMorph 并存 | **PASS** | 同时运行 `VoxMorph 0.9.2` 与 `TimbreFacet 0.1.2`，窗口/进程均存活，数据目录/Mutex 独立。 |
| T-03 剥离与品牌 | **PASS** | `src/` 正则扫描 `VoxMorph|MeanVC2|Qwen|DSP Match|VocalExtract|音灵|TimbreFacetOffline084` 无命中；`go(0/1/2/4/5/6/7)` 页面全部 OK。 |
| T-04 RVC 实时主链 | **Pending（硬件）** | 无可用物理麦克风；离线主链 PASS：`--rvc-offline ... --json` 退出 0，输出 10.000 s、960,044 字节 WAV。 |
| T-05 Voicemeeter 已安装联动 | **Pending（环境）** | 本机无 Remote DLL；Remote.cs 核心未改。 |
| T-06 Voicemeeter 未安装降级 | **PASS** | 无 Remote DLL 下全部页面渲染正常，入口友好提示/禁用。 |
| T-10 共享模型目录互通 | **PASS** | `models/rvc/` 列表/索引/元数据测试通过；`_base` 等内部目录已过滤（T-28）。 |
| T-07 WebUI 按需拉起与严格探活 | **PASS** | `/health` 返回 `ok=true, app=TimbreFacet, version=0.1.2`；严格匹配；假端口 7865 被跳过并选 7866（T-24）。 |
| T-08 WebUI 退出/强杀回收 | **PASS** | `test_webui_host_fallback.ps1` 强杀宿主后 2 秒内相关 python workbench 进程归 0，端口释放。 |
| T-09 显存互斥切换与冷却 | **Pending（硬件）** | 代码路径保留并完成端口释放/400 ms 冷却；无麦克风无法实测实时侧。 |
| T-11 安全与宿主协议 | **PASS** | `host_protocol.ps1` 7/7 PASS；`test_workbench.py` Host/Origin 403、路径穿越 404、temp 清理 PASS。 |
| T-12 构建与洁净打包 | **PASS** | `build.ps1 -Stage All` 退出 0；zip 禁止后缀 `bad=[]`；冷启动 PASS。 |
| T-13 GitHub 发布校验 | **PASS** | 私有仓 `neomm060616/TimbreFacet`；main 已推、Tag `v0.1.2`（`093206b417d47063333562dfd02ec65d3d59f77efd72aaee6f91407e3018f3ef`）；Release 已发布，11 个资产通过 API size/digest 回读；仓库仍 Private。 |
| T-14 Google 云盘校验 | **PASS** | `gdrive:TimbreFacet/0.1.2/` 发行根 13 文件 + `source/` 188 文件；两次 `rclone check --checksum` 均 0 differences（13/188 matching）；总计 201 objects / 59.484 MiB；0.1.0/0.1.1 未修改。 |
| T-15 源码缺失兜底 | **PASS** | `test_webui_host_fallback.ps1` 删除 `webui/` 后回退 `tools/workbench.py`，无 WorkingDirectory 异常。 |
| T-16 RVC WebUI 功能对齐 | **Partial** | 异步 JOBS/诊断/目录契约已测；真实训练/索引因缺官方环境与 assets Pending。 |
| T-17 RVC 实时功能对齐 | **Partial** | protect/radius 原生单测 PASS；F0 枚举与损坏/缺失回退 PASS；真实 RMVPE/FCPE 权重推理与听感 Pending。 |
| T-18 Voicemeeter 功能对齐 | **Pending（环境）** | Remote 代码入口保留，官方 DLL 缺失。 |
| T-19 26→29 配置迁移 | **PASS** | `test_config_migration.ps1`：0.1.0/0.1.1 → 0.1.2，26/29 → 29，`canSave=true`，原配置字节不变。 |
| T-20 WebUI 异步 JOBS | **PASS** | `python -m unittest tests.test_workbench tests.test_import_voice_cli`：12 tests OK。 |
| T-21 离线 CLI 参数化 | **PASS** | `test_offline_cli.ps1`：pitch0/pitch4 输出哈希不同、protect=0.33、JSON 正确、5 参数兼容。 |
| T-22 自动绑 f32 与 kmeans 导入 | **Partial** | 自动绑定/非法清空 PASS；import_voice 结构化退出/扩展名校验 PASS；真实 faiss kmeans Pending（无 faiss）。 |
| T-23 protect/半径/F0 降级 | **PASS** | `test_rvc_math.exe`：protect 0.50 零差异、protect=0 保留 orig、indexRadius 超距回退、缺 rmvpe→PM。 |
| T-24 单一真源与双份同步 | **PASS** | `check_sync.ps1` 0；双份 workbench 字节一致；假端口跳过 PASS。 |
| T-25 protect 全步长与防死锁 | **PASS** | `test_protect_steps.ps1`：0..50 共 51 档校验通过；`28.999998f -> 29`；注入浮点噪声后 loadPreferences `canSave=True`。 |
| T-26 RMVPE/FCPE 校验与回退 | **PASS（回退子集）/ Pending（真实权重）** | `test_f0_fallback.ps1`：放入损坏 `rmvpe.onnx`，CLI 不崩溃、f0Used=pm、f0Fallback=true、输出 960,044 字节；真实权重 Hz 输出与听感 Pending。 |
| T-27 0.1.1/0.1.0 → 0.1.2 链式迁移 | **PASS** | `test_config_migration.ps1`：优先 0.1.1、回退 0.1.0；preferences 原文件 SHA 不变；ThemeImages 复制；26/29→29。 |
| T-28 `_base` 过滤与 Setup 动态清单 | **PASS** | `test_base_filter.ps1`：`_base` 不进入共享模型列表；`Setup.cs` 使用 `CHANGELOG-`+`BuildInfo.Version`+`.md`；check_sync 0。 |

## 复测 Pending

```powershell
# T-04/T-05/T-09/T-16/T-17/T-18：硬件/环境
Start-Process .\TimbreFacet.exe -ArgumentList '--no-startup-animation'
# 麦克风/耳机/CABLE 后启动；Voicemeeter 安装后连接控制；
$env:RVC_WEBUI_PYTHON = "E:\rvc_env\.venv\Scripts\python.exe"
# 挂载 webui\rvc_webui\ 官方源码与 assets，提交 /api/train
# 真实 RMVPE/FCPE：放置真实 rmvpe.onnx/fcpe.onnx 后运行 --rvc-offline ... --f0 rmvpe --json
# faiss：pip install faiss-cpu 后运行 tools\import_voice.py ... --sampling kmeans --json
```
