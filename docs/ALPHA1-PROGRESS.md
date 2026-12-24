# TimbreFacet 0.1.4-alpha.1 阶段交付

2026-12-24。第一阶段实际产品开发及可执行验证已完成，尚未进入第二阶段。开发目录为 E:\实时变声器\软件\TimbreFacet-0.1.4-dev\源码，分支 feature/ui-0.1.4。基线 cfff89f，准备提交 ac1274b，阶段本地提交见 `git log`（未发布、推送或覆盖旧工程）。

## 已实现

- 原生 WPF 工作站外壳、顶部状态栏、底部任务与错误提示、可折叠分组导航。导航支持展开、图标模式及自动适应，偏好持久化。
- 九个功能入口。TTS、人声分离、模型工具复用原有实际工作进程，现已成为主窗口内的独立页面。切页保留工具实例、输入、日志、进度与任务，关窗清理进程。
- 实时变声提供标准、紧凑和音色卡片显示模式。高级参数在宽窗口使用右侧检查面板，窄窗口移入主内容区。设置中心包括设备路由与偏好诊断。
- 默认蓝白、深色、渐变紫色主题。保留旧霓虹主题与旧自定义主题格式。主题即时更新资源，避免为切换主题重建全部页面。
- 公共按钮、危险按钮、图标、下拉框、搜索、数字输入、滑杆、旋钮、开关、卡片、文本、进度、工具提示、确认框及状态反馈复用统一样式。图标采用矢量路径。保留数字步进、拖动、键盘操作、焦点反馈与原快捷键。
- ResponsiveGrid014 按可用宽度折列。移除页面 960/1050 及效果器 850 的硬性最小宽度。调音台保留通道横向滚动，页面垂直滚动。保留 PerMonitorV2 清单，启用 WPF DPI 变化响应、布局取整。
- 缓存页面与其 UI 引用，配置或引擎状态变化时重新构造相关页面。保留滚动位置、已绑定配置、创作页输入、搜索草稿和必要焦点。滑杆写入原 Mix 参数，不重建页面。动画为 120 ms，可关闭，设置同时控制启动动画。
- Pages.render 不再调用 finishTake，也不在导航时停止预览或任务。旧 finishTake 在本基线中本来为空实现，本阶段没有将移除此调用描述为音频算法修复。
- 状态栏从原引擎状态、音色、后端、处理耗时及外发状态取值。GPU 使用率和显存没有现成接口，明确显示不可用。处理耗时不是端到端延迟。
- 0.1.3 配置优先迁移，先在新档案中保存 preferences.json.before-0.1.3.bak，再复制配置和主题图片。旧档案保持原状。
- VERSION 为 0.1.4，程序集版本 0.1.4.0，RELEASE_STAGE 为 alpha.1，窗口标题显示 0.1.4-alpha.1。build.ps1 保持 UTF-8 BOM，并修复默认路径参数在本机 PowerShell 下的兼容问题。

## 旧新入口映射

|旧页面或入口|现入口|保留的函数或执行路径|
|---|---|---|
|0 实时变声|核心功能 → 实时变声|desk、toggle、apply、deviceBox、recordToggle、sendSwitch|
|3 快速工作台|实时变声显示模式|navigate014 → liveMode014；原调音台送麦检查仍转设置路由|
|4 专业调音台|核心功能 → 专业调音台|consolePage、mixSurface、rackPane、preferencesPane、scenePane、officialPane|
|6 模型库|核心功能 → 音色库|modelLibraryPage、ModelImportHost、selectSharedModel；新增真实名称与文件搜索|
|7 模型推理|音频创作 → 音频变声|inferencePage、startInference、输出与回放原逻辑|
|模型库 TTS|音频创作 → 文本转语音|workbenchPage014 → 原 speechWorker|
|模型库人声分离|音频创作 → 人声分离|workbenchPage014 → separate.py|
|8 训练与索引|模型开发 → 模型训练|trainPage、startTraining、stopTraining、rvc_train_worker.py|
|模型库模型处理|模型开发 → 模型工具|workbenchPage014 → rvc_model_tools.py|
|1 设置中心|系统 → 设置中心 → 设备与路由|routing、externalPane|
|2 偏好与诊断|系统 → 设置中心 → 偏好与诊断|settings、preferences084、performancePanel、诊断导出|
|5 RVC 参数|实时变声 → 高级参数|rvcPage、rvcFiles、rvcControls、processors、liveControls|
|主题、身份、录音目录|设置中心 → 偏好与诊断|原主题导入、导出、编辑、身份切换、目录操作|
|Ctrl+F12、外发急停|顶部固定按钮及原快捷键|emergencyAction、emergencySend；解除仍需原确认|

## 修改范围

|文件|主要修改|
|---|---|
|src/Workspace014.cs（新增）|ResponsiveGrid014；renderWorkspace014、navigate014、resizeWorkspace014；页面缓存、主题绑定、状态栏、搜索、确认框|
|src/App.cs|theme、T、icon、row、box、btn、combo、update；默认主题与公共外观|
|src/Pages.cs|render、go、navigateSection084、setPalette；薄化导航入口，去除 render 的退出清理|
|src/Shell084.cs|allowNavigation、preferences084；导航解耦与动画开关|
|src/Appearance.cs|applySkin、copySkin、showSkin；实时主题与冻结画刷修复|
|src/Workbench.cs|workbench、workbenchPage014；模态工具改为常驻原生页面，进程状态与关闭清理|
|src/Entry.cs|migrateLegacyHome、MainWindow、Main；备份、窗口尺寸、DPI、启动动画及关窗任务清理|
|src/ConsolePage.cs|移除面板硬性最小宽度，沿用调音台功能|
|src/Modules.cs|高级参数标题及修正旧 row 参数个数导致按钮被忽略的问题|
|src/Icon084.cs、src/Locale084.cs|矢量图标与新导航文字翻译|
|src/skin.xaml、src/TimbreFacet.manifest|公共控件状态、字体、DPI 与版本标识|
|build.ps1、VERSION、RELEASE_STAGE（新增）|编译清单、路径参数、阶段显示与版本|
|tests/workspace014_probe.cs、tests/startup014_probe.cs、tests/ui014.ps1（新增）|真实 WPF 运行、状态、布局、主题和启动验证|
|CHANGELOG-0.1.4.md、docs/ALPHA1-PROGRESS.md、docs/alpha1（新增或更新）|进度、映射与验证证据|

Brand084.cs、Session.cs 已检查，沿用其品牌启动、会话及参数逻辑。未改动任何 C++ 音频算法或 Python 模型算法，未新增第三方依赖。已有上游源码、assets、runtime 和 FFmpeg 保留。

## 验证结果

App 与 Native 真实编译通过。现有编译警告保留在 build-app.txt，未将警告误报为零。ui-tests.txt 包含 36 个界面／行为检查和两次真实 Main 入口启动检查。

- 九项主导航、旧入口、设置诊断子页、右侧参数面板可打开。
- 创作页文本与实例保持，训练页控件复用和滚动恢复通过。
- 模型工具真实子进程启动后切页、返回及完成结果显示通过，没有用模拟任务替代。
- 滑杆真实写入 Mix.gate，调参前后页面对象保持同一实例。
- 实际调用全局急停后 emergency 与 sendMuted 为真。原生 host_protocol 的七项协议回归通过，包括急停阻止旧启动命令与恢复后新启动。
- 三套主题可切换，导出、导入、应用通过。实际打开主题编辑器完成预览与保存。主题、导航、动画偏好重启恢复通过。
- 0.1.3 迁移备份与输入文件逐字节一致。原 0.1.2/0.1.0 迁移测试、26→29 参数补齐及主题复制回归通过。
- 原生 RVC 数学测试通过，覆盖清辅音保护、检索半径及缺失 RMVPE 回退。
- 375 组布局测量全部通过主内容视口横向溢出检查。包含 5 种分辨率 × 5 档缩放等效 DIP 尺寸 × 15 个页面／子页。layout.csv 的 401–404 代表调音台效果器、设备录音、场景、外部 Remote；2 为诊断；5 为高级参数。
- 在 640×360 DIP 下图标导航、主区滚动和顶部急停可见，见 logical-640x360.png。所有截图为运行中的 WPF 控件渲染，没有生成设计图替代。
- Main 启动测量包含探针和调度开销。最终一次含启动动画约 1136 ms，工作集 148508672 字节；跳过动画约 744 ms，145674240 字节。不是标准性能基准，不能据此声称性能提升。

## 验证边界与实现取舍

本机未切换 Windows 的真实 DPI 设置或连接五组物理显示器。375 组验证覆盖等效逻辑布局，物理 125/150/175/200% 跨显示器拖动及对应字体栅格化仍需设备验收。没有重新进行真实麦克风长稳、监听听感、完整训练、人声分离、模型转换及安装包验证。当前游客构建没有账号资源，账号登录未实测。

新蓝白内置主题严格使用任务书指定颜色。其部分次级文字与状态色不满足原自定义主题的严格对比度阈值，因此只在创建自定义编辑／导出副本时提高这些颜色的对比度，并在编辑器提示。已有自定义主题格式和校验保持兼容。内置主题显示不受此调整影响。

页面结构变化仍可能重建当前页，以同步依赖模型、引擎及设备的控件启用状态。普通滑杆调节、主题切换和常驻创作工具不重建页面。没有承诺所有结构变化均零重建。

尚未验证的项目不阻塞本阶段其余开发交付，不代表已完成音频质量或正式版验收。下一阶段未开始。

## 复现命令

在新工程源码目录运行。需要已有本地运行库，配置回归使用准备阶段保留的 build/probe-profile 隔离种子。测试不读取用户真实档案作为写入目标。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage App
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage Native
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\ui014.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\test_config_migration.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\host_protocol.ps1
g++ -std=c++17 -O2 tests/test_rvc_math.cpp -o build/math014.exe
.\build\math014.exe
git -c core.whitespace=blank-at-eol,blank-at-eof,space-before-tab,cr-at-eol diff --check
```

运行产物位于 release/免安装版/TimbreFacet.exe。该目录为开发运行目录，未重新生成大型发布 ZIP。Git 提交包含源码、测试和文档，运行库仍由本地离线目录提供。

## 第一阶段收尾复验（2026-12-24 晚间）

- `build.ps1 -Stage Native` 与 `-Stage App`（显式传 `OutputRoot/RuntimeRoot/CredentialRoot`）均 exit 0。
- `tests\ui014.ps1 -EvidenceDirectory build\alpha1-final` exit 0：38 个 PASS、0 个 FAIL；三套主题、主题编辑器、导航、布局与两次真实 Main 启动探针通过。
- `tests\host_protocol.ps1`（7 项协议检查）exit 0；`tests\test_config_migration.ps1`（0.1.2/0.1.0→0.1.3 只读备份迁移、26/29→29）exit 0；`tests\test_rvc_math.cpp` 编译运行 exit 0；`python -m unittest tests.test_workbench tests.test_import_voice_cli` 12 项 OK；`git diff --check` exit 0。
- `tools\check_sync.ps1` 曾因 CHANGELOG/README 的 0.1.4 版本串未同步报错；已补齐 `CHANGELOG-0.1.4.md`、`CHANGELOG.md`、`README.md` 的 `[0.1.4]` / 0.1.4 标记并复验。
- 本轮没有重新生成全量发布 ZIP/Setup，没有推送远端；真实多显示器 DPI 切换、物理声卡、完整训练/分离/推理与账号登录仍未实测。
