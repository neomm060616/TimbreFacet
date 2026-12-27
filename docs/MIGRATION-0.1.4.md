# TimbreFacet 0.1.4-rc.1 / rc.2 配置迁移与兼容说明

2026-12-24（rc.1）/ 2026-12-27（rc.2） · 证据：`tests/test_config_migration014.ps1`（rc.2 重跑全部 PASS）、`tests/setup014.ps1`（Setup 迁移事务 fixture，rc.2 PASS）与 `tests/test_config_migration.ps1`（既有链式迁移，rc.1 PASS，rc.2 未改该链路）。测试使用隔离 home，不读写用户真实配置目录。**rc.2 兼容性变化见文末第 6 节。**

## 1. 数据目录与首次启动

- 访客配置：`%LOCALAPPDATA%\TimbreFacet\0.1.4\Guest\preferences.json`；录音默认 `%USERPROFILE%\Documents\TimbreFacet\0.1.4\Guest\Recordings`；训练项目 `Documents\TimbreFacet\0.1.4\TrainingProjects`；数据集副本 `Documents\TimbreFacet\0.1.4\DatasetCopies`。
- 首次启动若 0.1.4 配置不存在，`Entry.migrateLegacyHome()` 依次查找 `0.1.3`、`0.1.2`、`0.1.1`、`0.1.0` 的 `Guest`/`Account` 目录：
  1. 先把旧配置原样复制为 `preferences.json.before-<版本>.bak`；
  2. 再复制为 0.1.4 的 `preferences.json`（旧文件只读，哈希不变）；
  3. 复制旧目录 `ThemeImages` 中尚不存在的文件（不覆盖 0.1.4 已有主题图）。
- 旧版本目录不删除、不改写；用户模型 `models/rvc` 不使用配置目录，升级时原样保留。

## 2. 配置字段兼容

| 项目 | 0.1.3 | 0.1.4-rc.1 处理 |
|---|---|---|
| Mix 控制槽 `k` | 29 槽 | 保留 29 槽；对 26 槽旧数据（0.1.0/0.1.1）`migrateMix` 补 `[50,0,0]` 并校验范围；`normalizeMix` 对 21/26/27/28 做容差取整与限幅 |
| 旧 `conf.ai` / `current.mix` / `voices` / `presets` | 有 | 反序列化后逐项校验；`inferSpeakerId`、`inferSpeakerModel` 等既有字段保留 |
| 主题/palette/dark/customSkin | 有 | 保留；ThemeImages 随 home 复制。测试：`palette=2, dark=true` + `ThemeImages/old-theme.txt` → 0.1.4 读取为 palette=2、dark=True、themeImages=1 |
| 音色预设 `voices` | 有 | 保留。测试：`旧音色A` 在 0.1.4 的 `conf.voices` 中仍存在 |
| 参数预设 `presets` | 有 | 保留。测试：`QA旧预设` 仍可反序列化并保留 |
| 最近/导入记录 `imports` | 有 | 保留。测试：`qa-model` 键保留；0.1.4 新增的 `libraryRecent014` 为默认空列表（0.1.3 无此字段） |
| 新增 0.1.4 字段默认值 | — | `inferShareParams014=false`（独立离线副本）、`inferMix014=null`（首次取用时从 `conf.ai` 克隆）、`inferPresets014={}`、批量队列字段、`sep*`、`tts*`、`taskHistory014=[]`、`trainProjects014=[]`、`library*014=[]`、`analysis*014`、`navigation014=0`、`liveMode014=0`、`animations014=true`、`inspector014=false` 等；缺失时沿用类初始化默认值 |
| 旧编号页面 `page`/`startPage` | 0..8 | 运行时经 `navigate014`/`go()` 映射（2→设置偏好页签、3→实时、5→实时+高级参数）；不修改旧配置里的数值 |

## 3. 异常与边界

- **无配置**：正常启动，`canSave=True`，默认值生效（aiLen=29、palette=0、dark=False、inferShare=False、inferMixNull=True、taskHist=0）。
- **损坏的 JSON**：`loadPreferences()` 先把原始内容写入 `preferences.json.bad-<时间戳>`，尝试字段修复；无法修复时 `canSave=False`，界面提示“配置文件无效，已保留原件并暂停自动保存”，原 `preferences.json` 字节不变。测试验证：原文件 SHA256 不变、`.bad-*` 存在、`logged=True`。
- **可修复的字段问题**：26 槽 Mix 在正常加载路径即自动迁移为 29 槽并回写（`canSave=True`）。
- **中文与空格路径**：隔离目录 `中文 路径 测试` 下完成 0.1.3→0.1.4 迁移、备份写入与配置保存（`preferencesExists=True`、aiLen=29）。
- **0.1.3→0.1.4 迁移备份字节一致**：`.before-0.1.3.bak` 与旧 `preferences.json` SHA256 相同，旧文件哈希前后一致。

## 4. 旧 0.1.2/0.1.0 链式迁移（既有测试）

`tests/test_config_migration.ps1` 本轮通过：0.1.2/0.1.0 → 0.1.3 只读复制、ThemeImages 迁移、26→29 槽，`canSave=True aiLen=29 currentLen=29 k26=50 k27=0 k28=1`。该脚本的 `$rt` 已改为经 `tests/_portable.ps1` 解析，默认指向 `release/0.1.4/免安装版`。

## 5. 未验证 / 边界

- 未使用真实用户配置或真实 `Account` 档案测试（只测访客 `Guest` 隔离目录）；账号登录/记忆会话未在 rc.1 重测。
- 未测试 0.1.1 独立目录（脚本覆盖 0.1.3/0.1.2/0.1.0 与无配置）；`Entry` 中 0.1.1 分支按同一代码路径处理但未单独造样本。
- 未测试 0.1.3 含真实自定义皮肤图片（`customSkin.imageData/imageKey`）的迁移渲染；只测了 `ThemeImages` 文件复制与 palette/dark。
- 未测试损坏配置中“字段级修复成功”分支（本轮只覆盖 JSON 不可解析与 26 槽自动迁移两种）。

## 6. rc.2 迁移/兼容增量（2026-12-27）

- 用户配置的数据目录、`preferences.json` 字段与 0.1.3/0.1.2/0.1.0 只读迁移逻辑未改变；rc.2 重跑 `tests\test_config_migration014.ps1` 全部 PASS（fresh、0.1.3 迁移与备份字节一致、损坏 JSON 保留原件、26→29 槽、中文/空格路径保存）。
- `tests\test_config_migration.ps1` 旧链式迁移本轮未重跑（脚本未改、逻辑未改）；rc.2 没有新增配置字段到 runtime，`RELEASE_STAGE=rc.2` 不改变 `%LOCALAPPDATA%\TimbreFacet\0.1.4\...` 数据目录。
- 安装器目录迁移（旧安装目录→新安装目录）改为 `SetupDeployment014`/`SetupTransaction014` 的受管载荷校验 + 可恢复提交，不覆盖用户配置/模型；`tests\setup014.ps1` 10 PASS 覆盖：锁定载荷保留并记录、重复移除/重试、提交前进程退出不破坏旧安装、提交后重启恢复、硬链接/符号链接/被修改文件保护、隔离 HKCU 下快捷方式/卸载/用户数据保留。
- 数据集副本新增 `DatasetCopy014`：副本计划/校验/取消在源树外进行，拒绝 junction/symlink 穿越、源树内目标、已存在目标；`tests\dataset014.ps1` 14 PASS。副本位置仍为 `Documents\TimbreFacet\0.1.4\{Guest|Account}\DatasetCopies` 约定下的安全目标。
- 训练导出的 speaker 索引绑定改为同一 voice graph（`<experiment>_s<ID>` sibling 必须与主模型 `voice.onnx` 为同一硬链接/文件，且 speakerId/speakerCount 匹配）；`alias014` 与 `tests.test_export014` PASS。旧 0.1.3 导出的独立 `features.f32` 仍按原规则读取，迁移无额外步骤。
- 安装/运行目录：rc.2 交付使用新发布目录 `release\0.1.4-rc.2\`，不覆盖 `release\0.1.4\` 的 rc.1 记录；用户已有的 0.1.4 配置目录与模型目录不受发布目录变化影响。`release\0.1.4-rc.2\TimbreFacet-0.1.4-Windows-x64.zip` 在本机是指向 C 盘归档目录的符号链接（详见 MANIFEST）。
