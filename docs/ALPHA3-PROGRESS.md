# TimbreFacet 0.1.4-alpha.3 阶段报告

2026-12-24 · 第三阶段音色库及模型资产管理系统重构。

## 已实现

- 新增 `src/Library014.cs`，并加入 `build.ps1` 的 `appFiles`；`Workspace014` 第 6 页改为新 `libraryPage014()`。
- 布局：顶部搜索、导入目录/.pth/.index、创建分类、排序、筛选、卡片/列表切换、刷新；左侧全部/收藏/最近使用/最近导入/自定义分类/异常模型；中间卡片或列表；右侧详情（元数据、标签、试听、应用到实时/离线、诊断、导出、移除/物理删除、打开目录、封面、收藏、自定义名称）。
- 元数据来自 `voice.meta.json` 与文件长度，不读取完整权重；`ScanLibrary014(true)` 刷新缓存；可显示未知/异常模型。
- 多说话人详情可展开 Speaker 按钮并写入 `speakerId`，通过原 `tryBindModelIndex` 绑定索引；保留动态 speaker_id 与 `_s<id>` 目录。
- 本机默认封面（WPF 渐变+首字母）；可选本机图片封面（BitmapImage 异步/冻结加载，无在线服务）。
- 试听：内置合法 440 Hz 0.5 秒测试音 WAV，本机 SoundPlayer 播放/停止，不发送到虚拟音频输出；不自动改变外发状态。
- 管理记录与文件分离：`LibraryRemoveRecord014` 只加入隐藏列表；`LibraryDeletePhysical014` 先通过 `fsutil hardlink list` 检查硬链接，有共享链接拒绝删除，确认后才删本地目录。
- 收藏、标签、分类、自定义名称/封面、最近使用、导入/最近使用时间保存于 `Config`（preferences.json），可重启保持。

## 实际验证

- `build.ps1 -Stage App`：exit 0。
- `tests\library014.ps1`：exit 0，PASS：
  - `scan finds single/multi/broken models`
  - `library card view opens`
  - `broken model reports diagnostic`
  - `search/filter path renders`
- 探针临时创建单说话人 v2/40k/768 维带索引、多说话人 v1/48k/256 维无索引、损坏 voice.meta 三个模型；测试结束清理。
- 截图：
  - `docs\alpha3\screenshots\library-cards.png`
  - `docs\alpha3\screenshots\library-detail.png`
  - `docs\alpha3\screenshots\library-list.png`
- 既有 `tests\ui014.ps1`、`tests\studio014.ps1` 及 `check_sync`/协议/配置迁移/RVC 数学/12 项 Python unittest 回归在本轮随后复跑。

## 未完成/未验证边界

- 拖拽目录到窗口、批量多选导入/批量操作未完整自动化验证；现有目录/.pth/.index 导入按钮复用原实现。
- “受支持 ONNX 模型组合”导入/批量转换未新增独立向导，仍用目录导入与 .pth 导出工具。
- 试听目前为内置 440 Hz 测试音，暂未接入用户指定本地音频、明确启动的麦克风试录以及原声/转换后 A/B 播放；未自动外发。
- 封面为同步加载 + 冻结，列表为普通 `StackPanel/WrapPanel` 而非完整 `VirtualizingStackPanel` 虚拟化；大量模型性能未压测。
- 目录扫描目前为同步枚举，未实现可取消后台任务；元数据缓存已做，扫描不读取完整权重。
- 物理删除只做了硬链接拒绝和确认；未验证 Windows 上所有文件系统/权限异常。
- 界面截图证明页面运行渲染；未做真实物理设备试听、推理以及多说话人真实权重切换回归。

## 复现

```powershell
cd E:\实时变声器\软件\TimbreFacet-0.1.4-dev\源码
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage App -OutputRoot "$PWD\release" -RuntimeRoot "$PWD\build" -CredentialRoot "$PWD\vendor"
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\library014.ps1 -EvidenceDirectory "$PWD\docs\alpha3\screenshots"
```
