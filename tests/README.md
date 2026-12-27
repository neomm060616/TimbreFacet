# TimbreFacet 回归测试

所有命令在仓库根目录执行。0.1.4-rc.2 起 `tests\_portable.ps1` 统一解析便携目录：优先 `$env:TF_PORTABLE`，其次 `release\0.1.4-rc.2\免安装版`，再 `release\0.1.4\免安装版`，最后兼容旧 `release\免安装版`。全部 ps1 使用 UTF-8 BOM（Windows PowerShell 5.1 中文脚本必需）。

0.1.4-rc.2 新增/重跑（详细结果见 `docs\TEST-REPORT-0.1.4.md` 第 5 节）：
- `tests\build_ipc014.ps1` + `tests\ipc014.ps1`：生产 AiWorker 队列/Bridge 定时哈希回放；FCPE 20 s/90 ms、CREPE 20 s/140 ms 通过，Harvest 20 s/140 ms 与 5 s/90 ms 吞吐失败（exit 8/18）。
- `tests\setup014.ps1`（受管载荷/迁移事务 fixture）、`tests\dataset014.ps1`、`tests\history014.ps1`、`tests\library_safety014.ps1`、`tests\scope014.ps1`、`tests\alias014_probe.cs`、`tests\desktop014.ps1`。
- `tests\scope014.ps1` 的 `-OutputWav` 必须是已存在的 WAV（用于 In/Out 两路对照）；`ui014` 若 `startup timeout` 先检查残留 `TimbreFacet.exe` 占用单实例 mutex。

0.1.4-rc.1 新增：
- `tests\task014.ps1`（`task014_probe.cs`）：菜单 9 入口覆盖 12 页名、旧编号 2/3/5 映射、三创作页标题/缓存、第 11 页 process_ckpt 下拉、统一任务等待/运行/成功/失败/已取消/取消/重试/互斥/历史/面板渲染；截图写入 `docs\rc1\screenshots`。
- `tests\test_config_migration014.ps1`（`config014_probe.cs`）：无配置、0.1.3 迁移只读+备份字节一致+主题/预设/导入保留、损坏配置、26→29 槽、中文空格路径；仅使用 `build\rc1-config-*` 隔离 home。
- `tests\perf.ps1`（`perf_probe.cs`）：0.1.3 vs 0.1.4 的进程内启动近似/内存/页面切换/分析 DSP 开销；结果写入 `build\rc1-logs\perf-*.log`，结论见 `docs\PERFORMANCE-0.1.4.md`。
- `tests\creator014.ps1` 支持 `TF_ALPHA6_FULL=1` 真实分离/取消；`tests\ui014.ps1` 等已切换为共享便携目录解析。
- 0.1.3 QA 专用脚本（`test_pitch013.ps1`、`regression013.ps1`、`switch_models.py`、`stream_soak.ps1` 等）仍指向 0.1.3 QA 目录，未在 0.1.4 树重写，不随 rc.1 回归声明。

```powershell
# 1) 单一真源与双份 workbench 一致性
powershell -File tools\check_sync.ps1

# 2) Python 回归（标准库，12 tests）
python -m unittest tests.test_workbench tests.test_import_voice_cli

# 3) Host 协议 7 项
powershell -File tests\host_protocol.ps1

# 4) 原生 protect/半径/F0 降级
g++ -std=c++17 -O2 tests\test_rvc_math.cpp -o build\test_rvc_math.exe
.\build\test_rvc_math.exe

# 5) 26→29 配置迁移（使用本机 0.1.0 配置备份/恢复）
powershell -File tests\test_config_migration.ps1

# 6) 自动绑定 features.f32
powershell -File tests\test_auto_index.ps1

# 7) 原生 RVC 推理页（WPF 页面渲染 + C++ ONNX 推理 + 输出 WAV）
powershell -File tests\test_native_inference.ps1 -InputWav <non-silent.wav>

# 7b) 原生训练页（WPF 页面 → 上游 train/ 源码 + venv → 索引 → ONNX）
powershell -File tests\test_native_training.ps1 -Dataset <dataset-dir> -Exp qa_wpf_full
# 其他训练规格（ExpectExport=0 表示该规格按 import_voice 限制明确跳过 ONNX，仅保留 .pth）
powershell -File tests\test_native_training.ps1 -Dataset <dataset-dir> -Exp qa_wpf_48 -Sr 48k -ExpectExport 0
powershell -File tests\test_native_training.ps1 -Dataset <dataset-dir> -Exp qa_wpf_v1 -Version v1 -ExpectExport 0
powershell -File tests\test_native_training.ps1 -Dataset <dataset-dir> -Exp qa_wpf_32nof0 -Sr 32k -UseF0 0 -ExpectExport 0
powershell -File tests\test_native_training.ps1 -Dataset <多说话人根目录> -Exp qa_wpf_multi -Mode multi -ExpectExport 1 -ExpectSpeakerId 0
# 从头训练备份（旧实验目录/模型/索引移动到 *_bak_* 与 models/rvc/_backup_*）
powershell -File tests\test_native_training.ps1 -Dataset <dataset-dir> -Exp qa_wpf_full -Resume 0

# 8) 离线 CLI 参数化（有兼容模型时执行模型断言；无模型输出 Pending）
powershell -File tests\test_offline_cli.ps1

# 9) v0.1.2 新增回归
powershell -File tests\test_protect_steps.ps1
powershell -File tests\test_f0_fallback.ps1
powershell -File tests\test_base_filter.ps1
```

2026-12-22 训练流水线补齐实测（当前 0.1.3 开发版，WPF 页面真实执行 startTraining → worker → train/）：

- 40k/v2/F0=1/单说话人（PM）：PASS，`progress=100`，导出 `voice.onnx`、`content.onnx`、`features.f32`、`voice.meta.json`（speakerId=0, speakerCount=109）。
- 48k/v2/F0=1（PM）：PASS，训练并建索引成功；ONNX 按限制跳过（`ExpectExport=0`）。
- 32k/v2/F0=0（PM）：PASS，无 F0 filelist（3 段格式）；ONNX 按限制跳过。
- 多说话人/40k/v2/F0=1（PM，alice_0_1 + bob_1_1）：PASS，manifest speakers=2、spk_embed_dim=110、speaker_info 正确；导出 speakerId=0, speakerCount=110。
- v1/40k/F0=1（PM）：worker 直接实测 PASS，feature shape (1893,256)，保留 .pth 并跳过 ONNX。
- 续训：同实验 `-Resume 1, epochs=2` 日志加载 `G_13.pth (epoch 1)` 后训练至 `Epoch: 2`；从头训练 `-Resume 0` 生成 `logs/<exp>_bak_<时间>` 与 `models/rvc/_backup_<时间>/`。
- 清单：`tests/manifest_probe.cs` 验证 WPF「按目录生成清单」「按编辑行生成清单」；`--rows-file` 行格式 `音频文件夹路径|说话人名称|ID|重复次数`。
- 取消：`tests/train_cancel_probe.cs` 在出现 `Training epoch` 后 stopTraining，结果 `busy=False stage=已取消`，无残留 `python.exe`（命令行含 qa_cancel）。
- 静音样本：worker 自动生成 `logs/mute/{0_gt_wavs,1_16k_wavs,2a_f0,2b-f0nsf,3_feature256|768}` 等价资产；单说话人 filelist 含 2 条 mute 行。

回归（2026-12-19/2026-12-22）：check_sync 0；Python 12 tests OK；host protocol 7/7；rvc math PASS；config migration PASS；auto index PASS；offline CLI PASS；protect 51 步与自愈 PASS；F0 损坏/缺失回退 PASS；`_base` 过滤/Setup 动态清单 PASS；`tests\test_native_inference.ps1` 于 2026-12-20 PASS（需重跑最终 0.1.3 产物）。真实 faiss kmeans、官方 RVC 训练在 2026-12-22 已阶段实测（见上）；Voicemeeter 与部分硬件项仍受环境限制，详见 `docs/TEST-REPORT-0.1.3.md`。
