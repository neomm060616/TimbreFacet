# TimbreFacet 0.1.4-rc.2 第三方许可与 FFmpeg / GPL 审计

2026-12-27 · 适用 `VERSION=0.1.4`、`RELEASE_STAGE=rc.2`。本文件只记录仓库中实际存在的二进制、许可原文与来源信息，不替代正式法律意见。

## 1. 随包 FFmpeg

| 项目 | 实测值 |
|---|---|
| 路径 | `tools/ffmpeg/ffmpeg.exe`（随免安装版与 Setup 一起分发） |
| 字节数 | 110,590,976 |
| SHA256 | `ed8f66cb877087a96f5bbb40a2944f0e764f2ad8870d5cb647360d912e62bc07` |
| `ffmpeg -version` 首行 | `ffmpeg version 9.1-essentials_build-www.gyan.dev Copyright (c) 2000-2026 the FFmpeg developers` |
| 编译器 | `gcc 16.2.0 (Rev6, Built by MSYS2 project)` |
| 构建开关（实测输出） | `--enable-gpl --enable-version3 --enable-static`，其余完整配置见 `docs/native-notices/ffmpeg.txt` |
| 许可判断 | 配置同时启用 `--enable-gpl` 与 `--enable-version3`，按 FFmpeg 许可说明适用 GNU GPL v3（或更高版本） |
| 上游二进制页 | https://www.gyan.dev/ffmpeg/builds/ |
| 上游源码页 | https://ffmpeg.org/download.html |
| 许可原文页 | https://www.gnu.org/licenses/gpl-3.0.txt |

本次构建未修改 `ffmpeg.exe`，也未重新编译 FFmpeg。对应源码的取得方式为上述 gyan.dev 构建页/FFmpeg 官方下载页；本仓库与发布包不包含 FFmpeg 源码树。再分发该二进制时需按 GPLv3 提供对应源码（或有效的书面要约），并保留本审计与许可原文。

### 1.1 GPLv3 原文

- 文件：`docs/native-notices/GPL-3.0.txt`
- 字节数：35,821
- SHA256：`0b383d5a63da644f628d99c33976ea6487ed89aaa59f0b3257992deac1171e6b`
- 来源：GNU 官方 GPLv3 文本（`https://www.gnu.org/licenses/gpl-3.0.txt`），与 `ffmpeg.txt` 中列出的许可 URL 一致；文件未修改。
- 打包行为：`build.ps1` 将 `docs/native-notices/GPL-3.0.txt` 加入 `LICENSE.txt` 的拼接输入；因此免安装版与 Setup 内嵌的 `LICENSE.txt` 同时包含 FFmpeg 声明、GPLv3 全文与其他第三方许可。

### 1.2 FFmpeg 声明

- 文件：`docs/native-notices/ffmpeg.txt`
- 字节数：2,267
- SHA256：`b3b7c16ac3c8244db40572ce02f9d5e43760ad82c3fd6075363ca24ecad4eebb`
- 内容：FFmpeg 版本 9.1-essentials_build-www.gyan.dev、GPLv3 声明、实测配置、库版本与二进制/源码/许可链接。

## 2. LICENSE.txt 拼接输入

`build.ps1` 的 `$licenses` 依次拼接以下真实文件，再追加 `vendor/miniaudio.h` 尾部 48 行许可与 GCC/mingw-w64/winpthreads 运行时许可（存在时）：

| 文件 | 字节数 | SHA256 |
|---|---:|---|
| `docs/native-notices/ffmpeg.txt` | 2,267 | `b3b7c16ac3c8244db40572ce02f9d5e43760ad82c3fd6075363ca24ecad4eebb` |
| `docs/native-notices/torchfcpe.txt` | 1,065 | `a7bc5dbde7b601271495b838ac903ad57657b791b14a9f9de70f35300ae8d4d8` |
| `docs/native-notices/rvc-pitch.txt` | 1,142 | `bec61ed1eb9a3748644ddbc50303aa6978e14eeaba46822e59a006c722b52585` |
| `vendor/vst3/pluginterfaces/LICENSE.txt` | 1,116 | `b99e03d84202686308ba0c6556fcdff70885897cab8a87c02e75e4964a29aa76` |
| `vendor/mobile-rvc/LICENSE` | 1,083 | `fd85b3fecad482a8005a80b8dd4e7bc18bc86306822377b02ea1ff7a4ef999c8` |
| `vendor/mobile-rvc/RVC-MIT.txt` | 1,185 | `2ec9758ba13ea443391166883a3a8ffdce7607940855781259cf6c672684b37b` |
| `vendor/mobile-rvc/LICENSE-ContentVec` | 1,078 | `1562a639d7aeab4f9ab3a262e0c96c593b29a99b55031fd1ec8394ee6dd77727` |
| `vendor/mobile-rvc/Apache-2.0.txt` | 11,560 | `3ddf9be5c28fe27dad143a5dc76eea25222ad1dd68934a047064e56ed2fa40c5` |
| `vendor/ort/LICENSE` | 1,094 | `c250d6278f0b47a6439fb7592b08b58a55eb9f535aa49a1db63211c3f982b674` |
| `vendor/ort/ThirdPartyNotices.txt` | 333,022 | `e00f828e0a33de591a355ae6606d2625f5758da7d2c844db7821c9dd3e3647b6` |
| `vendor/ort/DirectML-License.txt` | 10,439 | `a05138e3a085ff60a44881eedfa58dccb03ecc1d7b1f6ae888418e8c2fec4b8d` |
| `vendor/ort/DirectML-ThirdParty.txt` | 4,577 | `2c95795c13ff48a58b6ed916f37901c23d964b5d9d601af422f17ad2172e7950` |
| `vendor/RVC-Realtime/LICENSE` | 1,142 | `bec61ed1eb9a3748644ddbc50303aa6978e14eeaba46822e59a006c722b52585` |
| `docs/native-notices/GPL-3.0.txt` | 35,821 | `0b383d5a63da644f628d99c33976ea6487ed89aaa59f0b3257992deac1171e6b` |

## 3. 其他原生与运行时许可

- `vendor/miniaudio.h`：公有领域/MIT-0 双许可；`build.ps1` 追加该文件末尾 48 行。
- `docs/native-notices/GCC-RUNTIME.txt`（3,397 B，SHA256 `90077ba306ee9d8ed966cab1b4abd69b6e728acf08777283cc50283cd9503fa6`）、`mingw-w64.txt`（2,369 B，SHA256 `3e2869a3c22fc597214f310515f5ebd0bbf69509b3374f8477b6a428952ce91d`）、`winpthreads.txt`（2,940 B，SHA256 `1c8d23063c3772b9435831410b31b51fef3d9cf2138a442dc367ef5d72239f67`）：MinGW-w64 运行时许可，随 `LICENSE.txt` 保留。
- `webui/rvc_webui/LICENSE`：MIT（1,142 B，SHA256 `bec61ed1eb9a3748644ddbc50303aa6978e14eeaba46822e59a006c722b52585`），与 `docs/native-notices/rvc-pitch.txt` 相同；上游 RVC WebUI 源码按 MIT 保留，修改说明见 `webui/rvc_webui/TimbreFacet-PATCH.md`。
- `runtime/python/**`：CPython 3.12 与 venv 中各 Python 包的许可保留在对应 `*.dist-info` 目录；未移除许可文件。
- `assets/pymss_weights/**`：五个 ckpt 与四个 yaml 来自上游 `baicai1145/pymss` 仓库；逐文件 SHA256 见 `docs/pymss-sha256.txt`。上游目录未提供可交叉验证的许可哈希，本审计不补写未取得的许可声明。
- `models/rvc/_base/**`：content/rmvpe/fcpe 为发布包自带基础权重；本次未改变来源。

## 4. 本机核对命令

```powershell
& .\tools\ffmpeg\ffmpeg.exe -version
Get-FileHash -Algorithm SHA256 .\tools\ffmpeg\ffmpeg.exe
Get-ChildItem docs\native-notices -File | ForEach-Object {
  "{0}`t{1}`t{2}" -f $_.Name,$_.Length,(Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower()
}
```

以上命令在 rc.2 构建机上实际执行；`ffmpeg -version` 退出码 0，输出与 `docs/native-notices/ffmpeg.txt` 一致。
