# 交付与归档说明（v0.1.0）

## 本机目录

- 源码：`E:\实时变声器\软件\TimbreFacet-0.1.0\源码`
- 免安装版：`E:\实时变声器\软件\TimbreFacet-0.1.0\免安装版`
- 安装包：`E:\实时变声器\软件\TimbreFacet-0.1.0\安装包\TimbreFacet-0.1.0-Setup-x64.exe`
- 发布归档：`E:\实时变声器\软件\TimbreFacet-0.1.0\发布`
- GitHub：`https://github.com/neomm060616/TimbreFacet`（私有仓库；Tag `v0.1.0`，提交 `c309703b84fc58f2f76bb27cda4c37224f1717af62c184e8e68b01a40a67f4f8`）
- Release：`https://github.com/neomm060616/TimbreFacet/releases/tag/v0.1.0`（已上传 zip / Setup / SHA256 / CHANGELOG / MODEL_GUIDE / PARITY / TEST-REPORT）
- 校验清单：`发布\SHA256-0.1.0.txt`

## Google 云盘（待授权）

本机未安装 `rclone`，也没有 Google Drive 授权，未执行上传。配置远端（例如 `gdrive`）后执行：

```powershell
$src = 'E:\实时变声器\软件\TimbreFacet-0.1.0\发布'
rclone copy $src "gdrive:TimbreFacet/0.1.0/" --progress
rclone lsl "gdrive:TimbreFacet/0.1.0/"
```

目标目录 `TimbreFacet/0.1.0/` 必传文件：

- `TimbreFacet-0.1.0-Windows-x64.zip`
- `TimbreFacet-0.1.0-Setup-x64.exe`
- `CHANGELOG-0.1.0.md`
- `SHA256-0.1.0.txt`
- `MODEL_GUIDE.md`
- 本任务书副本（外部文件，不在仓库内）

上传后逐项核对远端文件大小与 `SHA256-0.1.0.txt`；本机当前无法回读云盘。


## 实际归档结果（2026-12-19 04:42）

- rclone v1.76.1；Google Cloud 项目 `My Project 38677`；自建 OAuth Desktop Client；scope `drive`。
- 上传位置：`gdrive:TimbreFacet/0.1.0/`
- 目录链接：`https://drive.google.com/drive/folders/18_qJd1B8prVVipIJeD0NIdeTg3T2pe_c`
- 校验：`rclone check --checksum` 返回 `0 differences found`、`10 matching files`。
- 测试模式 refresh token 约 7 天过期；到期后执行 `rclone config reconnect gdrive:`。


## 完整源码归档（2026-12-19 04:48）

- `gdrive:TimbreFacet/0.1.0/source/`：167 个源码/文档/测试/工具文件（已排除 `.git`、`build`、`release`、`.venv`），`rclone check --checksum` 0 differences。
- `gdrive:TimbreFacet/0.1.0/TimbreFacet-0.1.0-Source.zip`：由 Git HEAD 生成的源码包。
- `gdrive:TimbreFacet/0.1.0/SOURCE-MANIFEST.sha256`：167 个源码文件的 SHA256 清单。
- 发行根目录共 12 个文件；远端 `0.1.0/` 合计 179 objects / 58.638 MiB。
- `README-FOR-GEMINI.md` 已随源码上传，供 Gemini 分析时阅读项目结构、当前状态与已知缺口。
