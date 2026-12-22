# TimbreFacet 接入说明（对上游源码的最小改动）

上游：RVC-Project/Retrieval-based-Voice-Conversion-WebUI，commit `81eed5e8f68b6bed1789f682fe78cdd324495afc`（MIT）。
本目录是上游源码的接入副本，只做了下面这些最小改动：

1. `webui.py` → `launch_webui_with_port_fallback`
   - 读取环境变量 `TIMBREFACET_LISTEN_HOST`（默认 `127.0.0.1`）作为监听地址；
   - 读取 `TIMBREFACET_LISTEN_PORT` 作为首选端口（未设置则沿用 `configs/config.json` 的 `listen_port`）；
   - 环境变量存在时禁用 Gradio 自动打开浏览器（由 TimbreFacet 统一控制）。
2. `train/process_ckpt.py`
   - 保存小模型/修改信息/融合时优先写入环境变量 `weight_root` 指向的目录（TimbreFacet 传入 `models/rvc`），未设置时沿用上游 `assets/weights`。

其余上游文件保持原样。WebUI 由 `TimbreFacet.exe` 的「RVC WebUI」页按需拉起：
`python -B webui.py`，工作目录为本目录，退出/强杀由 Windows Job Object 回收。

启动时 TimbreFacet 还会设置 `weight_root=<models/rvc>`、`outside_index_root=<models/rvc>`，
让官方 WebUI 的权重/索引列表与 TimbreFacet 的共享模型目录一致。

模型权重（`assets/weights`、`assets/indices`、`assets/pretrained_v2`、`assets/hubert_base`、`assets/rmvpe`）以及 Python venv 不随软件分发，由用户本机准备。
