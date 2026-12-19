# TimbreFacet v0.1.2 回归测试

所有命令在仓库根目录执行；构建产物位于 `release\免安装版`。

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

# 7) WebUI 兜底、假端口跳过、强杀回收
powershell -File tests\test_webui_host_fallback.ps1

# 8) 离线 CLI 参数化（有兼容模型时执行模型断言；无模型输出 Pending）
powershell -File tests\test_offline_cli.ps1

# 9) v0.1.2 新增回归
powershell -File tests\test_protect_steps.ps1
powershell -File tests\test_f0_fallback.ps1
powershell -File tests\test_base_filter.ps1
```

当前结果（2026-12-19）：check_sync 0；Python 12 tests OK；host protocol 7/7；rvc math PASS；config migration（0.1.1/0.1.0→0.1.2 + ThemeImages）PASS；auto index PASS；WebUI fallback PASS；offline CLI PASS；protect 51 步与自愈 PASS；F0 损坏/缺失回退 PASS；`_base` 过滤/Setup 动态清单 PASS。真实 faiss kmeans、官方 RVC 训练、真实 RMVPE/FCPE 权重与物理麦克风/Voicemeeter 受环境限制，详见 `docs/TEST-REPORT.md`。
