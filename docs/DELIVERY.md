# 音棱 TimbreFacet v0.1.1 交付与归档记录

日期：2026-12-19。版本真源：`VERSION=0.1.1`。代码/文档提交见 GitHub `main`；Release Tag 为 `v0.1.1`。

## 本机目录

- 源码：`E:\实时变声器\软件\TimbreFacet-0.1.1\源码`
- 免安装版：`E:\实时变声器\软件\TimbreFacet-0.1.1\免安装版`
- 安装包：`E:\实时变声器\软件\TimbreFacet-0.1.1\安装包\TimbreFacet-0.1.1-Setup-x64.exe`
- 发布归档：`E:\实时变声器\软件\TimbreFacet-0.1.1\发布`

## 构建与产物

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Stage All -RuntimeRoot 'E:\实时变声器\软件\VoxMorph-0.9.2\免安装版'
```

| 文件 | 字节数 | SHA256 |
|---|---:|---|
| `TimbreFacet.exe` | 393,728 | 见 `SHA256-0.1.1.txt` / 构建目录 |
| `TimbreFacetCore.dll` | 1,591,808 | 见 `SHA256-0.1.1.txt` / 构建目录 |
| `TimbreFacet-0.1.1-Windows-x64.zip` | 16,072,498 | `2eec797f14ca4d414d624d928e3a3b6de70721c844864b93ab0cd3462472f95c` |
| `TimbreFacet-0.1.1-Setup-x64.exe` | 37,584,384 | `6620f061dd6644d5102aef8ed52b1df8d965532accbcafddb786db112e0c37a3` |
| `TimbreFacet-0.1.1-Source.zip` | 1,359,519 | `3ab7bb559a15150c634db3fba46b3559dc0a08dc81e47fc1c32d3a6a3e281e5a` |
| `SOURCE-MANIFEST.sha256` | 17,298 | 随文件生成，逐文件清单见文件正文 |

构建脚本退出码 0；zip 禁止后缀扫描 `bad=[]`；模型权重、venv、token、preferences 均未进入发行包。

## GitHub

- 仓库：`https://github.com/neomm060616/TimbreFacet`（保持 **Private**）
- 分支：`main`；开发分支：`release/0.1.1`
- Tag：`v0.1.1` → commit `b7d28308f85a97121f6e07266394ff900e1d29f05346734567c99b8e36358115`（Release 构建提交）
- Release：`https://github.com/neomm060616/TimbreFacet/releases/tag/v0.1.1`
- 已上传资产：Windows zip、Setup、Source.zip、SHA256、SOURCE-MANIFEST、CHANGELOG、MODEL_GUIDE、PARITY、TEST-REPORT、DELIVERY、README-FOR-GEMINI
- 发布后文档追补会单独提交到 `main`，不改变 `v0.1.1` Tag 指向。

## Google 云盘

- 根路径：`gdrive:TimbreFacet/0.1.1/`
- 目录链接：`https://drive.google.com/drive/folders/1am0xtsSCRfKAhgeTDkAiFa-d9psPnrhZ`
- 发行根：13 个文件（zip、Setup、Source.zip、SHA256、SOURCE-MANIFEST、CHANGELOG、MODEL_GUIDE、PARITY、TEST-REPORT、DELIVERY、README、README-FOR-GEMINI、本任务书副本）
- 源码树：`gdrive:TimbreFacet/0.1.1/source/`（181 个文件；排除 `.git/build/release/.venv/权重/临时文件/生成文件`）
- 校验（2026-12-19）：`rclone check --checksum --max-depth 1 发布 gdrive:TimbreFacet/0.1.1/` → **0 differences found / 13 matching files**；`source/` → **0 differences found / 181 matching files**。
- 远端统计：`rclone size gdrive:TimbreFacet/0.1.1/` → **194 objects / 59.999 MiB**；`source/` → 181 objects / 6.370 MiB。
- 云盘 0.1.0 历史归档未修改、未覆盖。

## 授权与维护

rclone v1.76.1；Google Cloud 项目 `My Project 38677`；自建 OAuth Desktop Client；scope `drive`。OAuth 同意屏幕当前为 Testing，refresh token 约 7 天过期。过期时执行：

```powershell
rclone config reconnect gdrive:
```

不得把 `rclone.conf`、client_secret 或 refresh_token 写入仓库/文档/聊天记录。云盘任务书副本：`TimbreFacet-v0.1.1-一次性开发与交付任务书.docx`。

## 验收与待复测

完整 T-01 ~ T-24 见 `TEST-REPORT.md`；PASS 项与 Partial/Pending 项均附命令与原因。环境受限项（物理麦克风、Voicemeeter、官方 RVC Python/assets、faiss、RMVPE/FCPE 权重）需在具备条件的机器上复测；不将 Pending 写成 PASS。
