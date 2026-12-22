# 官方 RVC WebUI 接入记录（v0.1.3-dev）

日期：2026-12-20
上游：RVC-Project/Retrieval-based-Voice-Conversion-WebUI，commit `81eed5e8f68b6bed1789f682fe78cdd324495afc`（MIT）

## 做法

1. 上游源码放入 `webui/rvc_webui/`（不含 `.git`）。唯一改动是 `webui.py` 的 `launch_webui_with_port_fallback`：
   - `TIMBREFACET_LISTEN_HOST` 默认 `127.0.0.1`；
   - `TIMBREFACET_LISTEN_PORT` 作为首选端口，没有则用 `configs/config.json` 的 `listen_port`；
   - 被 TimbreFacet 拉起时禁用 Gradio 自动开浏览器。
2. `src/WebUiHost.cs`：
   - 探测 `webui/rvc_webui/webui.py`（带接入补丁标记）或 `RVC_WEBUI_SOURCE` 指向的目录；
   - 官方模式启动：`<venv>\python.exe -B webui.py`，工作目录为官方源码目录，环境变量设置监听地址/端口；
   - 官方模式就绪探测：HTTP GET `http://127.0.0.1:<port>/` 返回 2xx/3xx；等待上限 180 秒（torch 首次导入慢）；
   - 继续使用 Windows Job Object（KILL_ON_JOB_CLOSE）回收进程树；启动前停实时引擎，停止/强杀后释放端口；
   - 启动官方 WebUI 时注入 `weight_root=<models/rvc>`、`outside_index_root=<models/rvc>`，让官方页与 TimbreFacet 共享 `.pth` 模型与 `.index` 列表；
   - 没有官方源码/环境时，保留 `webui/workbench.py` 内置工作台作为兜底。
3. `src/WebUiPage.cs`：检测到官方源码时主按钮变为「启动官方 RVC WebUI」，同时保留「内置工作台」按钮；页面显示当前模式与共享目录。
4. `webui/workbench.py` 与 `tools/workbench.py`：`python_for_rvc()` 增加 `webui/rvc_webui/.venv` 与 `runtime` 两个 Python 候选路径（两份保持字节一致）。
5. `webui/rvc_webui/train/process_ckpt.py`：保存/修改/融合出的 `.pth` 写入 `weight_root`（TimbreFacet 传入 `models/rvc`），未设置时保持上游 `assets/weights`。

## 本机环境

- 显卡：NVIDIA GeForce RTX 4060 Laptop GPU（8 GB，驱动 581.42）。
- venv：`webui/rvc_webui/.venv`，Python 3.12.16。
- torch：`2.7.1+cu128`，CUDA 可用；torchaudio 同版本；gradio `3.14.0`，numpy `1.26.4`。
- 依赖按上游 `requirments_cu128_py312.txt` 安装（安装器：`tools/install_rvc_env.py`）。
- 已放 `assets/hubert_base`（来自本机 VoxMorph 的 RVC-2.3.260718 资产）；`rmvpe.pt`、`pretrained_v2` 等尚未下载，相关推理/训练项仍为 Pending。

## 实测结果（2026-12-20）

1. 独立启动：`python -B webui.py`，env `TIMBREFACET_LISTEN_HOST=127.0.0.1`、`TIMBREFACET_LISTEN_PORT=7871` → 18.1 秒后 `http://127.0.0.1:7871/` 返回 HTTP 200，日志 `Current device: cuda:0 | Inference precision: torch.float16`。
2. 应用内启动（probe：`tests/official_webui_probe.cs`，从免安装版目录加载 `TimbreFacet.exe`）：
   - `officialAvailable=True`，source 指向 `release/免安装版/webui/rvc_webui`；
   - 调用 `startWebUi()` → `url=http://127.0.0.1:7865/ mode=official error=`；
   - 调用 `stopWebUi()` → 无 `webui.py` Python 进程残留，7865 端口释放，mode 回 `workbench`。
3. RVC 推理复现（`.pth → ONNX → 实时引擎离线转换`）：
   - 用 `tools/import_voice.py` 将本机 `All_Frmvpe.pth` 转成 `voice.onnx`（190,515,539 字节），配 `content.onnx`；
   - `TimbreFacet.exe --rvc-offline <model> r26-live-20261217-054008.wav out.wav --pitch 0 --f0 pm --json` →
     `{"ok":true,"duration":16.005,"sampleRate":48000,"peakDb":-2.64,"rmsDb":-32.53,"clipped":0,"elapsedMs":7092,"f0Used":"pm","f0Fallback":false}`。
4. 上游 RVC 推理复现（`tests/reproduce_rvc_infer.py`，直接用官方 `infer.vc.modules.VC`）：
   - `vc_single(... f0=rmvpe ...)` → `Status：Success`，`sr=40000`，640000 采样（16 s），耗时 11.8 s（F0 3.93 s、Synthesis 1.81 s）。
   - 所需基础资产：`assets/hubert_base/*`、`assets/rmvpe/rmvpe.pt`、`assets/pretrained_v2/f0G40k.pth` 等（`tools/download_rvc_assets.py` 下载，不入库/不进包）。
5. 共享模型目录验证（`tests/test_official_webui_shared_weights.py`）：官方 WebUI 启动后读取 `/config`，283 个组件中能看到 `models/rvc` 下的 `All_Frmvpe.pth`（`has_shared_weight=True`），证明 `weight_root=models/rvc` 生效。

## 尚未完成（诚实标记）

- 真实训练 / 建索引的端到端验证（基础资产下载中，尚无数据集跑 1 epoch smoke）。
- 官方 WebUI 的模型输出与 TimbreFacet `models/rvc/` 共享目录的自动同步（目前官方 WebUI 用自己的 `assets/`、`logs/` 目录）。
- 将 `webui/rvc_webui`（2.6 MB 源码，不含 venv/权重）打进正式发行包清单：当前用目录联接（junction）做本机开发验证，正式打包需在 build.ps1 / Setup.cs 补文件清单。
- Voicemeeter：闭源无源码，继续走官方 Remote API + 内置调音台，不存在源码融合。
