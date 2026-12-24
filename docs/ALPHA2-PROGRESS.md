# TimbreFacet 0.1.4-alpha.2 阶段报告

2026-12-24 · 第二阶段实时变声首页及专业调音系统升级。

## 已实现

- `src/Studio014.cs`（新增）：实时首页三种模式、参数锁定、撤销/重做、预设 CRUD/导入导出、收藏、模型绑定、A/B 参数对比；所有写入仍使用 `Mix`/`Config`，通过 `syncMix()` 进入原生引擎。
- `src/Workspace014.cs`：`liveMode014` 映射为 `0=标准模式`、`1=简洁模式`、`2=专家模式`；旧快速工作台/紧凑/音色卡片入口保留兼容，导航与滚动状态保持沿用 alpha.1 机制。
- `build.ps1`：`appFiles` 加入 `Studio014`。
- 专家模式复用原 `rvcControls()`、`processors()`：保留六种 F0、RMVPE/FCPE 权重存在性检查、Harvest/CREPE 选择、检索比例、清辅音保护、响度、分块/后端/线程/预填充/额外缓冲/上下文/交叉淡化等原参数。
- 基础参数：音高偏移、输入音量、输出音量、共振峰、输入降噪、常用预设；进阶参数：F0 六算法、检索比例、清辅音保护、响度跟随、索引、说话人、原有效果器；专家参数：分块/缓冲/SOLA/交叉淡化/重采样由原 `rvcControls`/`processors` 及推理页保留。
- 参数注册表见 `docs/ALPHA2-PARAMETERS.md`。
- 预设兼容性：加载沿用 `voice()` 的模型/分块/索引/重启检查；A/B 切换若涉及重启/模型/索引且引擎运行中会拒绝并提示先停止；预设保存记录 `presetModels014[name]=modelDir`，用于模型绑定/核对。
- 保留 `Ctrl+F12` 全局急停、紧急发送锁、监听/录音/外发原路径；没有修改 C++ 音频算法默认值。
- 专业调音台沿用原 `ConsolePage.cs`：五通道专业推子、电平表、静音/独听、路由 B1/B2、EQ/效果器、场景、设备/录音、Remote；通道名可直接编辑，水平滚动与面板切换保留。

## 验证证据（本次实际执行）

- `build.ps1 -Stage App`：exit 0。
- `tests\ui014.ps1`（alpha.1 回归）：exit 0，既有主题/导航/布局/启动探针全部 PASS。
- `tests\studio014.ps1`：exit 0，输出：
  - `PASS standard live mode`
  - `PASS simple live mode`
  - `PASS expert live mode`
  - `PASS preset saved`
  - `PASS A/B swap restores saved parameters`
  - `PASS console page opens`
- 截图（真实 WPF 运行渲染）：
  - `docs\alpha2\screenshots\mode-standard.png`
  - `docs\alpha2\screenshots\mode-simple.png`
  - `docs\alpha2\screenshots\mode-expert.png`
  - `docs\alpha2\screenshots\console-mixer.png`

## 仍待验证/边界

- 本阶段没有连接物理麦克风/扬声器做听感、长时间实时稳定、真实录音、监听、外发测试；仅验证 UI/状态/参数绑定与既有构建回归。`Ctrl+F12` 路径由既有 host_protocol/探针覆盖。
- 预设的导入/导出/重命名/复制/删除对话框及收藏持久化未全部做自动化点击；核心保存/加载/A-B 已由探针验证。
- 锁定的参数仍在控件上显示输入值，但写入会被拒绝，不会进入引擎；不是把控件禁用。
- 专家模式复用原有 `rvcControls()`，部分底层/保留参数（如 k[24]）仍由原生默认控制，未新增不存在的控件。
- 物理设备多分辨率/DPI、完整训练、分离、模型转换与正式发布验收仍未在本阶段重跑；不生成大型发布 ZIP/Setup，不推送远端。

## 复现命令

```powershell
cd E:\实时变声器\软件\TimbreFacet-0.1.4-dev\源码
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage App -OutputRoot "$PWD\release" -RuntimeRoot "$PWD\build" -CredentialRoot "$PWD\vendor"
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\ui014.ps1 -EvidenceDirectory "$PWD\build\alpha2-ui"
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\studio014.ps1 -EvidenceDirectory "$PWD\docs\alpha2\screenshots"
```
