# TimbreFacet 0.1.4 工程准备与基线审计

2026-12-24 · 准备与基线审计完成（审计时 alpha.1 至 alpha.6、rc.1、正式版尚未开始；后续 alpha.1 工作与验证记录见 `docs/ALPHA1-PROGRESS.md`）。准备审计时 VERSION 仍为 0.1.3；阶段实现记录见对应进度文档。此处未更改产品源码、配置格式或音频默认值。

## 工程与可回退范围

独立目录 E:\实时变声器\软件\TimbreFacet-0.1.4-dev\源码，分支 feature/ui-0.1.4，起点 v0.1.3 → cfff89f2ace26d270bd1b72b5c21879f818fa7304c1d51bdca034686511a8510。旧目录无 Git 元数据。521 个跟踪路径逐一比较，统一 CRLF 后仅 delta.txt 两项不同（True 表示旧目录存在），沿用标签版本。未向旧项目写入，未发布或推送。回退只涉及 docs/audit014，可用 git revert <审计提交号>。本地依赖、临时探针、构建目录及 .git/info/exclude 独立于提交，单独克隆不能恢复离线环境。

E 盘 NTFS 从 37.75 GiB 到约 12.94 GiB。未复制 ZIP、安装器、旧 build 树和 Python 缓存。开发 .venv 与免安装 runtime/python 分开保留。files.txt 前十行依次为目录、文件数、字节数、旧多链接文件数、新多链接文件数。按相对路径逐项检查大小与新链接数，排除 .gitkeep、缓存及 .git，未逐项做内容散列。包含开发 webui、免安装上游 283 文件、五份分离权重、底模、FFmpeg、依赖。后九行记录指定文档行数及 SHA256。历史结论以最终清单和实际源码优先，早期仅 v2/40k/F0 等记录有时序差异。

注意 tools/stage_runtime.py 后续打包会尝试硬链接。写入前复查链接，先生成独立副本再替换。开发 .venv 的 pyvenv.cfg 依赖本机 uv Python，随包解释器已独立测试。剩余空间不足以保证全量打包，日常只编译 Native 与 App。当前运行目录为 release/免安装版，不是正式分发包。

## 页面与回归清单

old 和 rebuilt 下 page-N.png 对应以下编号。Pages.cs 的 render 与 navigateSection084 分派页面。侧栏顺序 0、7、6、8、4、1，齿轮进入 2，RVC 调参进入 5，旧 3 重定向 1。

|编号与入口|保留功能与数据路径|后续重点回归|
|---|---|---|
|0 实时变声 desk|设备、引擎、预设、试录、录音、监听、静音、启停、电平。deviceBox → sync，slider → val → apply，toggle → syncMix，update 读取 liveStats、gpuActive|设备断开、队列满、欠载、切换、急停|
|1 设置中心 routing|麦克风、发送端、监听耳机、最终发布端、虚拟线与外部路由，conf.publishId|无驱动回退、占用互斥、重检|
|2 偏好与诊断 settings|主题、语言、窗口与设备诊断，setPalette → save → render|四套配色、缩放、重启恢复|
|4 专业调音台 consolePage|通道、总线、效果、自动增益、旁路、发布及监听，board → syncConsole，matrixRead，插件与外部控制|B1/B2、场景、状态恢复、无意外外发|
|5 RVC 参数 rvcPage|模型、说话人、音高算法、检索、保护、分块与缓冲，Mix → touch → syncMix|模型缺失、CPU 回退、六算法、实时和离线一致性|
|6 模型库 modelLibraryPage|共享目录、底模过滤、PTH、ONNX、索引导入与绑定，ModelImportHost。workbench 打开 TTS、模型处理、人声分离|导入互斥、输出验证、取消、离线权重|
|7 模型推理 inferencePage|单次与批量、文件选择、重采样、音高、说话人、输出与回放，startInference → InferenceHost|60 秒边界、取消、错误日志、索引|
|8 训练与索引 trainPage|数据集、实验、采样率、版本、F0、底模、续训、说话人、索引与导出。startTraining / stopTraining → rvc_train_worker.py|预检、备份、日志、取消、关窗清理|

## 控件与绑定

bindings.csv 为 593 条静态源码行索引，包含文件、行号、近邻方法、匹配项及回调原文。方法列按语法模式推断，跨行和动态生成控件需结合源码检查。行数不代表独立控件数量。无新增产品控件。并未逐个触发所有动作。

- App.apply 调用 syncMix，运行时 changeChecked 失败显示队列已满。App.update 的 100 ms 调度与音频回调分离，勿在音频线程做 WPF 操作。
- Modules.cs 的 Mix.k 索引包括 2 增益、14 共振峰、15 响度、19 CPU 线程、20 上下文、21 PM/YIN/RMVPE/FCPE/Harvest/CREPE、22 检索比例、23 预填充、25 额外缓冲、26 保护值乘 100、27 检索半径、28 speakerId 加 1。gate、pitch、blend、chunk 另存。全数组 29 项应保留，旧 26 项迁移需回归。
- workspaceKeys 的 Ctrl+F12 调用 emergencyAction，防重复触发。保留手动解除、停止、关窗清理、调参方向键、Home/End、PageUp/PageDown、Enter/Escape、托盘、游客和账号流程。关注训练/导入/推理与实时互斥。
- Entry.migrateLegacyHome 仅查 0.1.2/0.1.1/0.1.0。升级前须增加 0.1.3 优先级与迁移前备份，验证 Guest/Account、ThemeImages、已有配置及失败恢复。本次没有迁移用户配置。原版本直接双击仍使用 0.1.3 用户目录，复测应继续隔离。

## 验证与证据

在新源码根目录执行，显式传参避开本机 Windows PowerShell 默认参数中 PSScriptRoot 为空的问题。build.ps1 BOM 为 EF BB BF，App 文件为显式列表，后续新增 C# 文件需检查入列。

~~~powershell
$r=(Get-Location).Path
foreach($stage in 'App','Native'){
 powershell -NoProfile -ExecutionPolicy Bypass -File "$r\build.ps1" -Stage $stage -OutputRoot "$r\release" -RuntimeRoot "$r\build" -CredentialRoot "$r\vendor"
 if($LASTEXITCODE){throw $stage}
}
g++ -std=c++17 -O2 tests/test_rvc_math.cpp -o build/math.exe
.\build\math.exe
# 依赖本次保留的隔离种子 build/probe-profile/0.1.3/Guest/preferences.json
powershell -NoProfile -ExecutionPolicy Bypass -File "$r\tests\test_config_migration.ps1"
& "$r\release\免安装版\runtime\python\python.exe" -B -c "import torch,onnxruntime,faiss,pyworld,torchcrepe;print(torch.__version__,onnxruntime.__version__)"
~~~ 

App、Native 退出码均为 0，已有编译警告见 App.txt。math.txt 验证保护、半径、RMVPE 缺失回退 PM。migration.txt 验证隔离样本 0.1.2/0.1.0 → 0.1.3 及主题复制。随包导入成功，torch 2.7.1+cu128，onnxruntime 1.19.2。

Audit.cs 用 Framework64 v4.0.30319 csc /platform:x64 引用 WPF 的 PresentationFramework、PresentationCore、WindowsBase、System.Xaml 编译。置于隔离测试程序同目录运行 Audit.exe --no-startup-animation。探针在进程内重定向 home 至 probe-profile，调用原程序集 Main、go，使用 WPF RenderTargetBitmap 保存 1456×939 可见区域，检查页号和关闭。仅在独立测试目录运行，勿覆盖成品或真实配置。

初次不同目录测试有路径差异（initial-rebuilt.txt 为早期记录）。最终将旧发布 EXE/DLL 副本及重编译版本依次置于同一新工程运行环境，已恢复新构建。7 页 PNG 完全相同，推理页差异矩形 [870,374) 至 [917,385)，对应 InferenceHost.cs 第 29 行生成的带毫秒时间戳输出路径。未覆盖滚动区全部内容、模态框、账号、托盘与启动动画。

baseline.log.txt 与 rebuilt.log.txt 按页记录经过毫秒、累计 CPU 毫秒和工作集字节。旧版首采样 757 ms、140500992 字节，末采样 6684 ms、164732928 字节。重编译首采样 840 ms、144281600 字节，末采样 6727 ms、167936000 字节。包含 650 ms 定时等待、截图及探针开销，单次数据不能用作启动耗时或性能改善结论。

历史证据见 TEST-REPORT-0.1.3.md、RELEASE-MANIFEST.md、STREAM-8H-0.1.3.md。FCPE 90 ms 离线回放 8 小时共 320001 块，平均 32.7764 ms，超时 46。物理设备 Harvest 有失败及复测通过记录，应保留风险。分块不等于端到端延迟。本轮未重测麦克风、实际外发、长稳、听感、训练、分离、完整模型推理及安装分发。tests/test_pitch013.ps1 等依赖旧发布目录和外部音色，不能直接作为新目录验收。
