# 音棱 TimbreFacet 更新日志

## [0.1.2] - 2026-12-19

> 功能稳定与 Bug 清零 Patch 版本，基于 v0.1.1。**严格冻结 UI**（不改 skin.xaml、Appearance.cs、导航布局，不引入 v0.1.3 的毛玻璃/A-B-C/悬浮窗设计）。

### 修复 (Fixed)

- **BUG-01 配置死锁**：`Modules.cs` 清辅音保护改为 `Math.Round` 整数化；`Studio.cs` 在 `validateMix()` 前执行 `normalizeMix()`（1e-3 容差取整与安全钳位）；`Session.cs` 读取失败先写 `preferences.json.bad-<timestamp>`，再尝试字段级修复。
- **BUG-02 F0 管线**：新增 `src/f0.hpp` 可选 RMVPE/FCPE ONNX 会话加载器；`rvc.hpp` 在模型目录/`_base` 探测权重，校验文件大小与输入类型后尝试推理；缺失、损坏或不支持（例如 Mel 输入）时安全回退 PM，并在 stderr/UI 明确记录；`tests/test_f0_fallback.ps1` 验证损坏权重隔离。
- **BUG-03 默认音高**：`Mix.pitch` 默认值由 4 改为 0（不改写已有用户配置）。
- **BUG-04 内部目录**：`sharedModelNames()` 与默认模型枚举过滤 `_` / `.` 开头目录；清理 `selectSharedModel()` 重复赋值。
- **BUG-05 严格探活**：`webUiHealthy()` 移除缺少 `app=TimbreFacet` 仍放行的兼容分支；日志记录实际绑定端口/PID；端口占用时继续扫描 7865–7899。
- **BUG-06 链式迁移**：数据目录升级为 `LocalAppData\TimbreFacet\0.1.2`；按 `0.1.1 → 0.1.0` 顺序只读复制 `preferences.json` 与 `ThemeImages/`；兼容 26/29 元 `Mix.k`。
- **BUG-07 Setup 清单**：`names[]` 使用 `CHANGELOG-` + `BuildInfo.Version` + `.md`，不再硬编码旧日志。
- **BUG-08 场景容错**：`@SHARED` 无就绪模型时返回友好状态并保持当前配置，不抛破坏性异常中断切换。
- **BUG-09 配置自愈**：备份损坏配置后尝试字段级修复（k[26] 舍入/钳位），记录 events.log。
- **BUG-10 日志口径**：`report()` 对 priorCpu/时间差做防负、防除零保护；输出 `worker_ms` 与 `buffer_est_ms` 双口径。
- **BUG-11 索引校验**：`import_voice.py` 写出后校验字节整除 3072、行数 1..4096、维度 768；大索引默认 kmeans，缺 faiss 给结构化退出码与 uniform 提示；`tryBindModelIndex` 校验 `features.meta.json` 的 dim/savedRows。
- **BUG-12 回归补全**：新增 T-25 protect 全步长、T-26 F0 回退、T-27 链式迁移、T-28 `_base` 过滤与 Setup 动态清单测试。

### 新增 (Added)

- `src/f0.hpp`：RMVPE/FCPE ONNX 实验性推理入口（音频输入）；不支持格式安全回退。
- `tests/test_protect_steps.ps1`、`tests/test_f0_fallback.ps1`、`tests/test_base_filter.ps1`；扩展 `test_config_migration.ps1`。

### 变更 (Changed)

- `VERSION=0.1.2` 驱动 `BuildInfo`、EXE/Setup/标题/托盘与 Changelog。
- Setup/卸载键继续使用稳定键 `TimbreFacetOffline`，兼容旧键回退。

### 安全 (Security)

- 延续 Host/Origin 防护、`_temp` 清理、Job Object/进程树回收、无遥测、无权重/venv/token 打包。
- `f0.hpp` 对文件大小、输入类型、输出有限值做校验；异常不崩溃、不静音。

### 升级说明 (Upgrade Notes)

- 首次启动自动从 `0.1.1`（若无则 `0.1.0`）只读复制配置与 `ThemeImages/` 到 0.1.2，不删除旧目录。
- 不修改 v0.1.1 归档、v0.1.0 归档与 `VoxMorph-0.9.2`。

### 验收汇总 (Verification Summary)

- T-01 ~ T-28 实测见 `TEST-REPORT.md`；缺物理麦克风/Voicemeeter/官方 RVC 环境/faiss 项继续诚实标 Pending/Partial。
- RMVPE/FCPE 真实权重推理与听感在本机无权重条件下标 Pending；损坏/缺失回退已实测。

### 已知限制 (Known Limitations)

- 不随包分发模型权重、Python venv、Voicemeeter 组件或 OAuth 凭据。
- 真实 RMVPE/FCPE 权重推理、官方训练、物理麦克风实时延迟、Voicemeeter 联调需在具备环境的机器复测。
