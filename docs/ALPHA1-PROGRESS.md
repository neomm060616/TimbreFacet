# alpha.1 实施前审查

状态为进行中，未达到 alpha.1 验收。产品源码尚未修改。

已定位 Pages.cs 的 go、navigateSection084、render、setPalette，App.cs 的 theme、apply、update，Shell084.cs 的 allowNavigation、preferences084、bindNumber084，以及 Workbench.cs 的 workbench。

优先处理 render 中 finishTake(false) 与整页重建的耦合、960/1050 最小宽度、专业调音台单独布局分支。需要继续审查输入状态、页面字段引用和异步任务生命周期后再设计页面复用。

拟修改 App.cs、Pages.cs、Shell084.cs、Appearance.cs、Icon084.cs、Locale084.cs、Session.cs、Entry.cs、skin.xaml、build.ps1。Brand084.cs 先检查启动及动画行为再决定修改。拟新增工作站外壳文件 Workspace014.cs、布局与配置迁移探针、导航映射及阶段测试报告。新增编译文件必须加入 build.ps1 显式列表。

导航映射草案

|旧入口|目标入口|
|---|---|
|实时变声、快速工作台|实时变声及其显示模式|
|专业调音台|专业调音台|
|模型库|音色库|
|模型推理|音频变声|
|模型库中的 TTS|文本转语音|
|模型库中的人声分离|人声分离|
|训练与索引|模型训练|
|模型库中的模型处理|模型工具|
|设置中心、偏好与诊断|设置中心|
|RVC 参数|实时变声高级参数面板|

验证方案包括显式目录运行 build.ps1 的 App、Native 阶段，tests/test_config_migration.ps1 和原生 test_rvc_math.cpp。增加隔离配置下的导航、滚动与未提交输入、主题持久化、任务切页及急停回归。三主题分别保存截图，按所要求五种分辨率及五档 DPI 验证，逻辑布局测试与实际 DPI 测试分开记录。

影响范围为导航、页面生命周期、任务与录音退出、用户配置、主题资源、焦点和辅助功能。状态栏仅使用可验证的引擎数据，GPU 利用率与显存未找到现成接口时显示不可用。下一步继续完成重点文件审查，然后实现外壳和配置迁移。