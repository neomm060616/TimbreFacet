# 音棱 TimbreFacet 上游功能对标矩阵（v0.1.2）

锁定日期：2026-12-19。上游 RVC-Project commit `81eed5e8f68b6bed1789f682fe78cdd324495afc`（MIT）；Voicemeeter 本机未安装，按公开 Remote API 对齐。

## v0.1.2 变化

- **F0 管线**：新增 `src/f0.hpp`，探测模型目录/`_base` 下 `rmvpe.onnx`/`fcpe.onnx`，校验文件大小与输入类型；仅支持音频输入的 ONNX 图可执行 Session；缺权重、损坏、Mel 输入或不支持格式时安全回退 PM，并写 stderr/UI 提示。**真实 RMVPE/FCPE 权重推理与听感本机无权重，标 Pending**；不将实验性 runner 声称为已验证完整对齐。
- **protect/indexRadius**：v0.1.1 已实现；v0.1.2 增加 k[26] 滑动整数化与配置自愈，T-25/T-23 通过。
- **配置迁移**：0.1.1 → 0.1.0 链式只读复制 preferences 与 ThemeImages 到 0.1.2；26/29 元均升级为 29 元。
- **WebUI**：严格 `/health`（必须 app=TimbreFacet）、假端口跳过、端口/PID 日志；异步 JOBS/诊断保留。
- **内部目录**：`sharedModelNames()`/默认模型过滤 `_`/`.` 开头目录。
- **索引**：import_voice 写出后校验 3072 整除、1..4096 行、768 维；大索引默认 kmeans，缺 faiss 返回结构化退出码；meta 维度/savedRows 参与自动绑定校验。
- **UI 严格冻结**：未修改 skin.xaml、Appearance.cs 主题配色、导航结构；未引入 v0.1.3 的毛玻璃/A-B-C/悬浮窗。

## 矩阵（状态定义：已对齐 / 部分对齐 / 缺失 / 不适用）

| 功能域 | 上游能力 | v0.1.2 状态 | 证据 / 缺口 |
|---|---|---|---|
| RVC WebUI · 模型管理/共享目录 | 模型列表 | 已对齐 | `/api/models`、`_base` 过滤、T-10/T-28 |
| RVC WebUI · `.pth → ONNX` | 导出 | 已对齐（入口） | import_voice；真实导出缺 RVC Python 环境 Pending |
| RVC WebUI · `.index → f32` | kmeans/uniform + meta | 已对齐（代码） | T-22 自动绑定/错误码 PASS；faiss 真实转换 Pending |
| RVC WebUI · 异步训练/索引 | 队列/日志/中断 | 已对齐（入口） | JOBS/取消/409/诊断；真实训练 Pending |
| RVC WebUI · 离线试听 | pitch/index/protect/f0 | 已对齐 | T-21 PASS（pitch0/4、protect、JSON、5参数） |
| RVC 实时 · protect | 0..0.50 | 已对齐 | T-23/T-25 PASS |
| RVC 实时 · 检索半径 | 距离阈值 | 已对齐 | T-23 超距回退 PASS |
| RVC 实时 · F0 算法 | PM/YIN/RMVPE/FCPE | **部分对齐** | 枚举/回退/损坏隔离 PASS（T-26）；真实 RMVPE/FCPE 权重推理与 Hz 输出 Pending，Mel 输入未实现 |
| RVC 实时 · 输入/输出/监听/延迟 | WASAPI | 已对齐（代码） | 无物理麦克风，T-04/T-09/T-17 实时实测 Pending |
| RVC 实时 · Mix.k 26→29 | 兼容迁移 | 已对齐 | T-19/T-27 PASS；configureV2/旧 configure 兼容 |
| Voicemeeter · Remote API | 路由/增益/静音/EQ/电平/回读 | 已对齐（代码） | 无官方 DLL；T-05/T-18 Pending；T-06 降级 PASS |
| 配置自愈/备份 | bad 备份 + 字段修复 | 已对齐 | T-25/T-27；`preferences.json.bad-*` |
| 安全边界 | Host/Origin/路径/_temp | 已对齐 | T-11 unittest：403/404/清理 |
| 版本/安装器 | VERSION 单一真源 | 已对齐 | VERSION=0.1.2；BuildInfo；Setup 动态 CHANGELOG；T-28 |

## 逆向/重建证据

- RVCPlus 未找到公开仓库/发行包，未做二进制反编译；兜底工作台为干净室实现，双份 workbench 字节一致。
- RVC-Realtime 上游 MIT 源码保留 `vendor/RVC-Realtime`；F0 语义按上游 PM/RMVPE/FCPE 枚举对齐，真实 ONNX 权重适配仍需资产验证。

## 复测

```powershell
# 真实 F0 权重（放置 rmvpe.onnx/fcpe.onnx 后）
.\TimbreFacet.exe --rvc-offline .\models\rvc\<模型> .\input.wav .\out.wav --f0 rmvpe --json
# 真实训练（挂载 rvc_webui + Python 环境后）
$env:RVC_WEBUI_PYTHON = "E:\rvc_env\.venv\Scripts\python.exe"
Invoke-RestMethod -Uri http://127.0.0.1:7865/api/train -Method Post -ContentType 'application/json' -Body '{"dataset":"C:\\data","exp":"smoke","epochs":1,"batch":2}'
```
