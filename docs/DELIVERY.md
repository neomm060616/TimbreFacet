# 音棱 TimbreFacet v0.1.2 交付与归档记录

日期：2026-12-19。版本真源：`VERSION=0.1.2`。

## 本机目录

- 源码：`E:\实时变声器\软件\TimbreFacet-0.1.2\源码`
- 免安装版：`E:\实时变声器\软件\TimbreFacet-0.1.2\免安装版`
- 安装包：`E:\实时变声器\软件\TimbreFacet-0.1.2\安装包\TimbreFacet-0.1.2-Setup-x64.exe`
- 发布归档：`E:\实时变声器\软件\TimbreFacet-0.1.2\发布`

## 构建产物

| 文件 | 字节数 | SHA256 |
|---|---:|---|
| `TimbreFacet.exe` | 396,288 | 见 `SHA256-0.1.2.txt` / 构建目录 |
| `TimbreFacetCore.dll` | 1,601,536 | 见 `SHA256-0.1.2.txt` / 构建目录 |
| `TimbreFacet-0.1.2-Windows-x64.zip` | 16,079,617 | `6904c9285b011c0c30910febee59285049441118b8a061c40fa6a810ef5413ad` |
| `TimbreFacet-0.1.2-Setup-x64.exe` | 37,600,768 | `5c999b92def511d3fd184bbaae6dde8f9a857897b65fdc1a8d26a5413594e060` |

构建命令：`build.ps1 -Stage All -RuntimeRoot 'E:\实时变声器\软件\VoxMorph-0.9.2\免安装版'` 退出 0。zip 禁止后缀扫描 `bad=[]`；不包含模型权重、venv、token、preferences。

## GitHub

- 仓库：`https://github.com/neomm060616/TimbreFacet`（保持 Private）
- Tag：`v0.1.2` → commit `093206b417d47063333562dfd02ec65d3d59f77efd72aaee6f91407e3018f3ef`
- Release：`https://github.com/neomm060616/TimbreFacet/releases/tag/v0.1.2`（已发布；11 个资产，API 回读 size/digest 一致）

## Google 云盘

- 目标：`gdrive:TimbreFacet/0.1.2/` 与 `gdrive:TimbreFacet/0.1.2/source/`
- 目录链接：`https://drive.google.com/drive/folders/1_ACXVIb0zFE1PDwGiX1RCAknMFPfDpwX`
- 发行根：13 个文件（含本任务书副本）；source/：188 个文件；总计 201 objects / 59.484 MiB；source 6.388 MiB。
- `rclone check --checksum --max-depth 1 发布 gdrive:TimbreFacet/0.1.2/` → 0 differences / 13 matching files；`source/` → 0 differences / 188 matching files。
- 保留 0.1.0/0.1.1 历史归档，未覆盖删除。

## 验收

T-01 ~ T-28 见 `TEST-REPORT.md`。硬件/外部环境项（物理麦克风、Voicemeeter、官方 RVC Python/assets、faiss、真实 RMVPE/FCPE 权重）按任务书要求标 Pending/Partial，不伪造 PASS。
