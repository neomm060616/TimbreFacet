#!/usr/bin/env python3
"""TimbreFacet local RVC workbench.

A self-contained, loopback-only WebUI used when an external RVC WebUI runtime is
not mounted. It exposes model management, .pth/.index import, ONNX export,
offline audition (through TimbreFacet.exe) and training/index hooks. No network
access is required and no model weights are packaged.
"""
import argparse
import html
import json
import mimetypes
import os
import re
import shutil
import subprocess
import sys
import threading
import time
import urllib.parse
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

CFG = {"root": "", "models": "", "webui": ""}
LOCK = threading.Lock()
JOBS = {}


def safe_name(name):
    name = re.sub(r"[^0-9A-Za-z_.\-\u4e00-\u9fff]+", "_", str(name or "")).strip(" ._")
    return name[:64]


def model_dirs():
    root = CFG["models"]
    if not os.path.isdir(root):
        return []
    out = []
    for name in sorted(os.listdir(root)):
        d = os.path.join(root, name)
        if os.path.isdir(d):
            files = sorted(os.listdir(d))
            out.append({"name": name, "path": d, "files": files,
                        "ready": "voice.onnx" in files and "content.onnx" in files,
                        "index": "features.f32" in files})
    return out


def find_base_content():
    candidates = [
        os.path.join(CFG["root"], "content.onnx"),
        os.path.join(CFG["models"], "_base", "content.onnx"),
        os.path.join(CFG["root"], "models", "rvc", "_base", "content.onnx"),
    ]
    for c in candidates:
        if os.path.isfile(c):
            return c
    for m in model_dirs():
        c = os.path.join(m["path"], "content.onnx")
        if os.path.isfile(c):
            return c
    return None


def run(args, timeout=600, cwd=None):
    p = subprocess.run(args, cwd=cwd or CFG["root"], stdout=subprocess.PIPE,
                       stderr=subprocess.PIPE, text=True, encoding="utf-8",
                       errors="replace", timeout=timeout)
    return p.returncode, (p.stdout or "") + (p.stderr or "")


def python_for_rvc():
    for p in [
        os.environ.get("RVC_WEBUI_PYTHON", ""),
        os.path.join(CFG["webui"], ".venv", "Scripts", "python.exe"),
        os.path.join(CFG["webui"], "runtime", "python.exe"),
    ]:
        if p and os.path.isfile(p):
            return p
    return ""


def import_pth(path, name, index_path=""):
    path = os.path.abspath(path or "")
    if not os.path.isfile(path) or not path.lower().endswith(".pth"):
        return False, "请选择本地 .pth 文件"
    name = safe_name(name)
    if not name:
        return False, "请输入模型名"
    target = os.path.join(CFG["models"], name)
    os.makedirs(target, exist_ok=True)
    tool = os.path.join(CFG["root"], "tools", "import_voice.py")
    py = python_for_rvc() or sys.executable
    code, msg = run([py, "-I", "-B", tool, path, target], timeout=600)
    if code != 0 or not os.path.isfile(os.path.join(target, "voice.onnx")):
        return False, "ONNX 导出失败：" + msg[-800:]
    if not os.path.isfile(os.path.join(target, "content.onnx")):
        base = find_base_content()
        if base:
            shutil.copy2(base, os.path.join(target, "content.onnx"))
        else:
            return False, "voice.onnx 已生成，但缺少 content.onnx 基座；请把兼容的 content.onnx 放到 models/rvc/_base/"
    if index_path:
        ok, msg = import_index(index_path, name)
        if not ok:
            return False, "ONNX 已生成，但索引导入失败：" + msg
    return True, "已导出 ONNX 到 models/rvc/" + name


def import_index(path, name):
    path = os.path.abspath(path or "")
    if not os.path.isfile(path) or not path.lower().endswith(".index"):
        return False, "请选择本地 .index 文件"
    name = safe_name(name)
    target = os.path.join(CFG["models"], name)
    if not os.path.isdir(target):
        return False, "模型目录不存在：" + name
    tool = os.path.join(CFG["root"], "tools", "import_voice.py")
    py = python_for_rvc() or sys.executable
    code, msg = run([py, "-I", "-B", tool, path, target], timeout=300)
    if code != 0 or not os.path.isfile(os.path.join(target, "features.f32")):
        return False, "索引转换失败（需要 faiss-cpu）：" + msg[-800:]
    return True, "索引已转换到 models/rvc/" + name + "/features.f32"


def audition(input_path, name, out_name):
    input_path = os.path.abspath(input_path or "")
    if not os.path.isfile(input_path):
        return False, "输入音频不存在"
    name = safe_name(name)
    model = os.path.join(CFG["models"], name)
    if not (os.path.isfile(os.path.join(model, "voice.onnx")) and os.path.isfile(os.path.join(model, "content.onnx"))):
        return False, "模型缺少 voice.onnx/content.onnx"
    exe = os.path.join(CFG["root"], "TimbreFacet.exe")
    if not os.path.isfile(exe):
        return False, "找不到 TimbreFacet.exe"
    out_name = safe_name(out_name) or ("audition_" + str(int(time.time() * 1000)))
    if not out_name.endswith(".wav"):
        out_name += ".wav"
    temp = os.path.join(CFG["webui"], "_temp")
    os.makedirs(temp, exist_ok=True)
    out_path = os.path.join(temp, out_name)
    code, msg = run([exe, "--rvc-offline", model, input_path, out_path], timeout=900)
    if code != 0 or not os.path.isfile(out_path):
        return False, "离线试听失败：" + msg[-800:]
    return True, "/temp/" + urllib.parse.quote(out_name)


def training_backend():
    src = CFG["webui"]
    py = python_for_rvc()
    assets = os.path.join(src, "assets", "hubert_base")
    return bool(src and os.path.isfile(os.path.join(src, "webui.py")) and py and os.path.isdir(assets))


def train_index(exp, version="v2", n_cpu="4", mode="auto"):
    src = CFG["webui"]
    py = python_for_rvc()
    if not training_backend():
        return False, "训练/索引后端未就绪：需要 webui/rvc_webui 源码、独立 Python 环境与官方 RVC assets（hubert_base/rmvpe/pretrained_v2）"
    exp = safe_name(exp)
    if not exp:
        return False, "请输入实验名"
    # train_index.py reads its arguments from sys.argv and writes the result into
    # assets/indices; run it in the official source root so relative paths match.
    code, msg = run([py, "-I", "-B", "train/train_index.py", exp, version,
                     os.path.join(src, "assets", "indices"), str(n_cpu), mode],
                    timeout=1800, cwd=src)
    if code != 0:
        return False, "建索引失败：" + msg[-800:]
    return True, "索引训练完成（assets/indices）"


def train(dataset, exp, f0="rmvpe", epochs=20, batch=4):
    src = CFG["webui"]
    py = python_for_rvc()
    if not training_backend():
        return False, "训练后端未就绪：需要 webui/rvc_webui 源码、独立 Python 环境与官方 RVC assets（hubert_base/rmvpe/pretrained_v2）"
    dataset = os.path.abspath(dataset or "")
    exp = safe_name(exp)
    if not os.path.isdir(dataset) or not exp:
        return False, "请选择数据集目录并填写实验名"
    logs = os.path.join(src, "logs", exp)
    os.makedirs(logs, exist_ok=True)
    try:
        code, msg = run([py, "-I", "-B", "train/preprocess.py", dataset, "40000", "4", logs, "False", "3.7"], timeout=3600, cwd=src)
        if code != 0:
            return False, "预处理失败：" + msg[-800:]
        code, msg = run([py, "-I", "-B", "train/dataset/extract_f0.py", "cpu", logs, "4", f0], timeout=7200, cwd=src)
        if code != 0:
            return False, "F0 提取失败：" + msg[-800:]
        code, msg = run([py, "-I", "-B", "train/dataset/extract_hubert_feature.py", "cpu", "1", "0", logs, "v2", "False"], timeout=7200, cwd=src)
        if code != 0:
            return False, "HuBERT 特征提取失败：" + msg[-800:]
        code, msg = run([py, "-I", "-B", "train/train.py", "-e", exp, "-sr", "40k", "-f0", "1", "-bs", str(batch), "-te", str(epochs), "-se", "10", "-l", "1", "-c", "0", "-sw", "1", "-v", "v2"], timeout=86400, cwd=src)
        if code != 0:
            return False, "训练失败：" + msg[-800:]
        ok, msg = train_index(exp)
        return (ok, "训练完成；" + msg) if ok else (False, "训练完成但建索引失败：" + msg)
    except Exception as e:
        return False, "训练任务异常：" + str(e)


class Handler(BaseHTTPRequestHandler):
    def log_message(self, fmt, *args):
        pass

    def _send(self, code, body, ctype="application/json; charset=utf-8"):
        if isinstance(body, (dict, list)):
            body = json.dumps(body, ensure_ascii=False).encode("utf-8")
        elif isinstance(body, str):
            body = body.encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def _json(self):
        n = int(self.headers.get("Content-Length", "0") or 0)
        if n > 2 * 1024 * 1024:
            return {}
        try:
            return json.loads(self.rfile.read(n).decode("utf-8"))
        except Exception:
            return {}

    def do_GET(self):
        parsed = urllib.parse.urlparse(self.path)
        path = parsed.path
        if path == "/health":
            return self._send(200, {"ok": True})
        if path == "/api/status":
            return self._send(200, {"root": CFG["root"], "models": CFG["models"],
                                    "webui": CFG["webui"], "modelsList": model_dirs(),
                                    "trainingBackend": training_backend(),
                                    "python": python_for_rvc() or sys.executable})
        if path == "/api/models":
            return self._send(200, {"models": model_dirs()})
        if path.startswith("/temp/"):
            name = safe_name(urllib.parse.unquote(path[6:]))
            file = os.path.join(CFG["webui"], "_temp", name)
            if not os.path.isfile(file):
                return self._send(404, {"error": "not found"})
            data = open(file, "rb").read()
            return self._send(200, data, "audio/wav")
        if path == "/":
            return self._send(200, INDEX_HTML, "text/html; charset=utf-8")
        return self._send(404, {"error": "not found"})

    def do_POST(self):
        path = urllib.parse.urlparse(self.path).path
        data = self._json()
        if path == "/api/import_pth":
            ok, msg = import_pth(data.get("path", ""), data.get("name", ""), data.get("index", ""))
        elif path == "/api/import_index":
            ok, msg = import_index(data.get("path", ""), data.get("name", ""))
        elif path == "/api/audition":
            ok, msg = audition(data.get("input", ""), data.get("name", ""), data.get("output", ""))
        elif path == "/api/train_index":
            ok, msg = train_index(data.get("exp", ""), data.get("version", "v2"), data.get("cpu", "4"), data.get("mode", "auto"))
        elif path == "/api/train":
            ok, msg = train(data.get("dataset", ""), data.get("exp", ""), data.get("f0", "rmvpe"), int(data.get("epochs", 20)), int(data.get("batch", 4)))
        else:
            return self._send(404, {"error": "not found"})
        return self._send(200 if ok else 400, {"ok": ok, "message": msg})


INDEX_HTML = """<!doctype html><html lang="zh-CN"><head><meta charset="utf-8">
<title>音棱 TimbreFacet · RVC WebUI 工作台</title>
<style>body{font-family:Microsoft YaHei,Segoe UI,sans-serif;background:#111827;color:#e5e7eb;margin:0;padding:24px}h1{margin:0 0 4px;font-size:24px}h2{font-size:16px;margin:18px 0 8px}section{background:#1f2937;border:1px solid #374151;border-radius:10px;padding:16px;margin:14px 0;max-width:1050px}input,select,button{font-family:inherit;font-size:14px;padding:8px 10px;border-radius:6px;border:1px solid #4b5563;background:#111827;color:#e5e7eb}button{background:#0f766e;border-color:#0f766e;cursor:pointer}button:hover{background:#115e59}input[type=text]{width:390px}pre{white-space:pre-wrap;background:#0b1220;padding:10px;border-radius:6px;max-height:230px;overflow:auto}small{color:#9ca3af}.row{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:6px 0}table{width:100%;border-collapse:collapse}td,th{padding:6px;border-bottom:1px solid #374151;text-align:left;font-size:13px}</style></head><body>
<h1>音棱 TimbreFacet · RVC WebUI 工作台</h1><small id="status">加载中…</small>
<section><h2>模型管理 / ONNX 导出</h2><div id="models"></div><div class="row"><button onclick="refresh()">刷新</button><span id="msg"></span></div></section>
<section><h2>导入 .pth 并导出 ONNX</h2><div class="row"><input id="pth" type="text" placeholder="C:\\path\\model.pth"><input id="name" type="text" placeholder="模型名" style="width:150px"><input id="idx" type="text" placeholder="可选 .index 路径"></div><div class="row"><button onclick="post('/api/import_pth',{path:v('pth'),name:v('name'),index:v('idx')})">导出 ONNX 并加入共享模型库</button><small>需要 RVC v2 / 40 kHz / 带 F0 的 .pth；基座 content.onnx 放在 models/rvc/_base/ 或程序目录。</small></div></section>
<section><h2>建索引 / 导入索引</h2><div class="row"><input id="iname" type="text" placeholder="模型名" style="width:150px"><input id="ipath" type="text" placeholder="C:\\path\\added.index"></div><div class="row"><button onclick="post('/api/import_index',{path:v('ipath'),name:v('iname')})">导入并转换 .index → features.f32</button></div><div class="row"><input id="exp" type="text" placeholder="训练实验名" style="width:150px"><button onclick="post('/api/train_index',{exp:v('exp')})">训练索引（官方 RVC 后端）</button></div></section>
<section><h2>离线试听</h2><div class="row"><input id="ain" type="text" placeholder="C:\\path\\input.wav"><input id="amodel" type="text" placeholder="模型名" style="width:150px"><button onclick="audition()">转换并试听</button></div><audio id="audio" controls style="width:100%;margin-top:8px"></audio><small>通过 TimbreFacet.exe --rvc-offline 调用本机 ONNX 引擎。</small></section>
<section><h2>训练（官方 RVC WebUI 后端）</h2><div class="row"><input id="dataset" type="text" placeholder="C:\\path\\dataset（10–30 分钟干净单人语音）"><input id="name2" type="text" placeholder="实验名" style="width:150px"></div><div class="row"><button onclick="post('/api/train',{dataset:v('dataset'),exp:v('name2'),f0:'rmvpe',epochs:20,batch:4})">开始训练</button><small>需要 webui/rvc_webui 源码、独立 Python 环境和 assets 权重；只在本机运行。</small></div></section>
<section><h2>说明</h2><small>WebUI 仅绑定 127.0.0.1。模型权重不随软件分发；训练/索引需要 RVC 官方资源与本机 GPU/Python 环境。训练产生的 .pth 可用上方导出功能转为实时 ONNX。</small></section>
<script>
const $=id=>document.getElementById(id);const v=id=>$(id).value;const msg=t=>{const m=$('msg');if(m)m.textContent=t};
function esc(s){return String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))}
async function refresh(){const r=await fetch('/api/status');const s=await r.json();$('status').textContent='共享目录：'+s.models+'　|　训练后端：'+(s.trainingBackend?'就绪':'未就绪（需要官方 RVC 环境）')+'　|　Python：'+s.python;let h='<table><tr><th>模型</th><th>文件</th><th>状态</th></tr>';for(const m of s.modelsList){h+='<tr><td>'+esc(m.name)+'</td><td>'+esc(m.files.join(', '))+'</td><td>'+(m.ready?'ONNX 就绪':'缺 voice.onnx/content.onnx')+(m.index?' + 索引':'')+'</td></tr>';}h+='</table>';$('models').innerHTML=h;}
async function post(url,body){msg('处理中…');const r=await fetch(url,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});const j=await r.json();msg(j.message||(j.ok?'完成':'失败'));if(j.ok)refresh();}
async function audition(){msg('离线转换中…');const r=await fetch('/api/audition',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({input:v('ain'),name:v('amodel')})});const j=await r.json();msg(j.message||'完成');if(j.ok){$('audio').src=j.message+'?t='+Date.now();$('audio').play();}}
refresh();
</script></body></html>"""


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=7865)
    ap.add_argument("--root", required=True)
    ap.add_argument("--models", required=True)
    a = ap.parse_args()
    CFG["root"] = os.path.abspath(a.root)
    CFG["models"] = os.path.abspath(a.models)
    CFG["webui"] = os.path.join(CFG["root"], "webui")
    os.makedirs(CFG["models"], exist_ok=True)
    os.makedirs(os.path.join(CFG["webui"], "_temp"), exist_ok=True)
    server = ThreadingHTTPServer((a.host, a.port), Handler)
    print("TimbreFacet WebUI http://%s:%d/" % (a.host, a.port), flush=True)
    server.serve_forever()


if __name__ == "__main__":
    main()
