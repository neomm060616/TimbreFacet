# TimbreFacet 0.1.0 验收与回归

- 构建：`build.ps1 -Stage All -RuntimeRoot <含 onnxruntime.dll 和 DirectML.dll 的目录>`。
- 离线 RVC：`TimbreFacet.exe --rvc-offline <modelDir> <input.wav> <output.wav>`，用于无物理麦克风环境验证原生 RVC 推理。
- WebUI：启动主程序 → RVC WebUI → 启动工作台 → `GET /health`、`GET /api/status`；关闭主程序或强杀后检查 `python.exe` 无 `workbench.py` 残留、端口释放。
- 实时麦克风、Voicemeeter 与训练/索引的测试环境和复测命令见 `docs/TEST-REPORT.md` 与 `docs/PARITY-RVC-VOICEMEETER.md`。

本目录不包含模型权重、录音或凭据。

## 已运行的原生子集

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\host_protocol.ps1
```

2026-12-19 结果：7 项 host protocol 校验全部 PASS。
