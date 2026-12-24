# TimbreFacet 0.1.4-alpha.5 阶段报告

2026-12-24 · 第五阶段训练工作台及模型工具重构。

## 已实现

- 新增 `src/Train014.cs`，加入 `build.ps1`；`Workspace014` 第 8 页改为 `trainWorkbench014()`，其末尾继续嵌入原 `trainPage()`，保留全部原有训练参数、预检、续训/从头训练、多说话人清单、开始/取消、真实 worker 路径。
- 训练项目：`Config.trainProjects014`、`SaveProject014/OpenProject014/NewProject014/DuplicateProject014/ExportProject014/ImportProject014`；项目 JSON 保存于文档目录 `TimbreFacet/0.1.4/TrainingProjects`，列表显示名称、版本/采样率、轮数、状态、最后修改时间；支持继续/从头训练按钮写入 `conf.trainResume`。
- 分阶段流程条：创建项目、导入数据集、预检、预处理、F0/特征提取、训练、索引、导出试听；状态依据 `trainBusy/trainStage/trainLog` 实际状态展示，不是计时进度条。
- 数据集只读摘要：WAV 头解析文件数、有效/损坏、采样率、声道、有效时长、重复可疑、说话人数（多说话人按子目录统计）；不修改原始文件。保留原多说话人目录命名与手工清单界面。
- 训练监控：阶段、Epoch/总 Epoch、百分比、运行时间、实测每轮均耗时与剩余估计（样本不足显示暂不可用）、内存、CPU 累计；GPU/显存明确显示不可用；Loss 曲线 `TrainLossView014` 只解析 worker 真实日志中的 loss_disc/loss_gen/loss_fm/loss_mel 并分色绘制。
- 日志工具：暂停/继续自动滚动、复制全部、导出、仅错误/警告筛选、显示完整日志；原 `trainLogBox` 仍显示完整日志。
- 模型工具：**未完成四区域拆分**；第 11 页仍为原 `workbenchPage014("模型处理")`，通过下拉调用真实 `rvc_model_tools.py`（merge/extract/info/inspect）。

## 实际验证

- `build.ps1 -Stage App` exit 0。
- `tests\train014.ps1` exit 0（探针临时生成 1 秒 48kHz WAV，只读扫描后清理）：
  - `training workbench opens`
  - `dataset scan finds valid wav`
  - `dataset duration ~1s`
  - `training project saved`
- 截图：`docs\alpha5\screenshots\train-workbench.png`

## 未完成/未验证边界

- 模型工具四独立区域（A/B 双卡片融合、提取、信息修改、检查）未拆分；现有合并/提取/信息/检查后端仍在旧 workbench 下拉页面。
- 未执行真实单说话人/多说话人训练、从头训练、续训、取消、索引/ONNX 导出、离线推理、模型融合/提取/检查的整套验收；本轮只做 UI 构建、数据集只读扫描与项目保存探针。
- 多说话人手工清单/目录规则沿用原 trainPage，未新增示例和错误定位；数据集扫描未读取全部音频内容做静音/真损坏判定，`静音/无效可疑`为轻量提示；非 WAV 不解析时长/声道。
- 流程状态为日志/阶段匹配的概览，非持久化步骤状态机；重新执行前上下游缓存兼容性检查未新增。
- GPU 使用率/显存遥测不可用；预计剩余时间仅在已有 Epoch 且运行超过 5 秒时估算，样本不足显示暂不可用；Loss 解析只匹配 `loss_<name>=value` 形式，完整日志建议以原始 train.log 为准。
- 训练日志搜索、错误定位/用户友好说明未完整实现；仅复制/导出/暂停/错误筛选。
- 未重新跑完整上游训练回归、pymss/TTS、安装器及发布包。

## 复现

```powershell
cd E:\实时变声器\软件\TimbreFacet-0.1.4-dev\源码
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage App -OutputRoot "$PWD\release" -RuntimeRoot "$PWD\build" -CredentialRoot "$PWD\vendor"
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\train014.ps1 -EvidenceDirectory "$PWD\docs\alpha5\screenshots"
```
