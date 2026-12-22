#!/usr/bin/env python3
"""TimbreFacet v0.1.1 local RVC workbench (loopback-only, stdlib)."""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import threading
import time
import urllib.parse
import uuid
from collections import deque
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

CFG = {"root": "", "models": "", "webui": ""}
LOCK = threading.Lock()
JOBS = {}
GPU_KINDS = {"train", "train_index", "import_pth", "import_index"}
CREATE_NEW_PROCESS_GROUP = 0x00000200 if os.name == "nt" else 0


def app_version():
    try:
        with open(os.path.join(CFG["root"], "VERSION"), "r", encoding="utf-8") as f:
            v = f.read().strip()
        if re.match(r"^\d+\.\d+\.\d+$", v):
            return v
    except Exception:
        pass
    return "0.1.2"


def safe_name(name):
    name = re.sub(r"[^0-9A-Za-z_.\-\u4e00-\u9fff]+", "_", str(name or "")).strip(" ._")
    return name[:64]


def inside(base, target):
    try:
        return os.path.commonpath([os.path.realpath(base), os.path.realpath(target)]) == os.path.realpath(base)
    except Exception:
        return False


def safe_model_dir(name):
    name = safe_name(name)
    if not name:
        return ""
    target = os.path.join(CFG["models"], name)
    return target if inside(CFG["models"], target) else ""


def index_rows(path):
    try:
        n = os.path.getsize(path)
        return n // 3072 if n > 0 and n % 3072 == 0 and n <= 4096 * 3072 else 0
    except Exception:
        return 0


def index_meta(path):
    try:
        with open(path, "r", encoding="utf-8") as f:
            return json.load(f)
    except Exception:
        return {}


def model_dirs():
    root = CFG["models"]
    if not os.path.isdir(root):
        return []
    out = []
    for name in sorted(os.listdir(root)):
        d = os.path.join(root, name)
        if not os.path.isdir(d) or not inside(root, d):
            continue
        files = sorted(os.listdir(d))
        idx = os.path.join(d, "features.f32")
        meta = index_meta(os.path.join(d, "features.meta.json"))
        total = 0
        for fn in files:
            fp = os.path.join(d, fn)
            try:
                if os.path.isfile(fp):
                    total += os.path.getsize(fp)
            except Exception:
                pass
        out.append({"name": name, "path": d, "files": files,
                    "ready": "voice.onnx" in files and "content.onnx" in files,
                    "index": os.path.isfile(idx), "indexRows": index_rows(idx),
                    "indexMeta": meta, "sizeBytes": total})
    return out


def find_base_content():
    for c in [os.path.join(CFG["root"], "content.onnx"),
              os.path.join(CFG["models"], "_base", "content.onnx"),
              os.path.join(CFG["root"], "models", "rvc", "_base", "content.onnx")]:
        if os.path.isfile(c):
            return c
    for m in model_dirs():
        c = os.path.join(m["path"], "content.onnx")
        if os.path.isfile(c):
            return c
    return None


def run(args, timeout=600, cwd=None):
    p = subprocess.run(args, cwd=cwd or CFG["root"], stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                       text=True, encoding="utf-8", errors="replace", timeout=timeout)
    return p.returncode, (p.stdout or "") + (p.stderr or "")


def python_for_rvc():
    cands = [os.environ.get("RVC_WEBUI_PYTHON", ""),
             os.path.join(CFG["webui"], "rvc_webui", ".venv", "Scripts", "python.exe"),
             os.path.join(CFG["webui"], "rvc_webui", "runtime", "python.exe"),
             os.path.join(CFG["webui"], ".venv", "Scripts", "python.exe"),
             os.path.join(CFG["webui"], "runtime", "python.exe"),
             os.path.join(CFG["root"], "runtime", "python.exe")]
    for d in os.environ.get("PATH", "").split(os.pathsep):
        if d:
            cands.append(os.path.join(d, "python.exe" if os.name == "nt" else "python"))
    for p in cands:
        if not p or "\\WindowsApps\\" in p.lower():
            continue
        if os.path.isfile(p):
            return p
    return ""


def resolve_rvc_backend():
    for d in [os.path.join(CFG["webui"], "rvc_webui"), CFG["webui"]]:
        if os.path.isfile(os.path.join(d, "webui.py")) and os.path.isfile(os.path.join(d, "train", "train.py")):
            return d
    return ""


def training_backend():
    src = resolve_rvc_backend()
    return bool(src and python_for_rvc() and os.path.isdir(os.path.join(src, "assets", "hubert_base")))


def env_checks():
    py = python_for_rvc() or sys.executable
    src = resolve_rvc_backend()
    out = {"python": bool(py), "pythonVersion": "", "torch": False, "cuda": False, "faiss": False,
           "onnx": False, "onnxruntime": False,
           "hubert_base": bool(src and os.path.isdir(os.path.join(src, "assets", "hubert_base"))),
           "rmvpe": bool(src and (os.path.isfile(os.path.join(src, "assets", "rmvpe", "rmvpe.pt")) or
                                   os.path.isfile(os.path.join(CFG["models"], "_base", "rmvpe.onnx")))),
           "pretrained_v2": bool(src and os.path.isdir(os.path.join(src, "assets", "pretrained_v2")))}
    try:
        code, text = run([py, "-c", "import sys;print('.'.join(map(str,sys.version_info[:3])))"], timeout=10)
        if code == 0 and text.strip():
            out["pythonVersion"] = text.strip().splitlines()[-1]
    except Exception:
        pass
    probe = "import importlib.util as u; print('torch',bool(u.find_spec('torch')),'faiss',bool(u.find_spec('faiss')),'onnx',bool(u.find_spec('onnx')),'ort',bool(u.find_spec('onnxruntime')))"
    try:
        code, text = run([py, "-c", probe], timeout=20)
        if code == 0:
            for line in text.splitlines():
                if line.startswith("torch "):
                    vals = [x == "True" for x in line.split()[1:5]]
                    while len(vals) < 4:
                        vals.append(False)
                    out["torch"], out["faiss"], out["onnx"], out["onnxruntime"] = vals[:4]
    except Exception:
        pass
    if out["torch"]:
        try:
            code, text = run([py, "-c", "import torch;print(torch.cuda.is_available())"], timeout=30)
            out["cuda"] = code == 0 and text.strip().endswith("True")
        except Exception:
            pass
    return out


def cleanup_temp(max_age_hours=24, max_total_mb=500):
    temp = os.path.join(CFG["webui"], "_temp")
    removed = 0
    freed = 0
    if not os.path.isdir(temp):
        return {"ok": True, "removedFiles": 0, "freedBytes": 0}
    now = time.time()
    files = []
    for name in os.listdir(temp):
        p = os.path.join(temp, name)
        if not os.path.isfile(p) or not inside(temp, p) or not name.lower().endswith(".wav"):
            continue
        try:
            st = os.stat(p)
            if now - st.st_mtime > max_age_hours * 3600:
                os.remove(p)
                removed += 1
                freed += st.st_size
            else:
                files.append((st.st_mtime, p, st.st_size))
        except Exception:
            pass
    total = sum(x[2] for x in files)
    limit = max_total_mb * 1024 * 1024
    for mtime, p, size in sorted(files):
        if total <= limit:
            break
        try:
            os.remove(p)
            removed += 1
            freed += size
            total -= size
        except Exception:
            pass
    return {"ok": True, "removedFiles": removed, "freedBytes": freed}


def _now_iso():
    return time.strftime("%Y-%m-%dT%H:%M:%S", time.localtime())


def job_public(j):
    keys = ["id", "kind", "status", "stage", "progress", "createdAt", "updatedAt", "finishedAt",
            "pid", "result", "error"]
    d = {k: j.get(k) for k in keys}
    d["logs"] = list(j.get("logs", []))
    return d


def prune_jobs():
    done = [j for j in JOBS.values() if j.get("status") in ("completed", "failed", "cancelled")]
    if len(done) > 50:
        done.sort(key=lambda x: x.get("finishedAt") or 0)
        for j in done[:len(done) - 50]:
            JOBS.pop(j["id"], None)


def gpu_busy():
    with LOCK:
        for j in JOBS.values():
            if j.get("status") in ("queued", "running") and j.get("kind") in GPU_KINDS:
                return True
    return False


def create_job(kind):
    if kind in GPU_KINDS and gpu_busy():
        return None
    jid = uuid.uuid4().hex[:12]
    j = {"id": jid, "kind": kind, "status": "queued", "stage": "queued", "progress": 0,
         "createdAt": time.time(), "updatedAt": time.time(), "finishedAt": None, "pid": None,
         "logs": deque(maxlen=300), "result": None, "error": None, "cancelEvent": threading.Event()}
    with LOCK:
        JOBS[jid] = j
        prune_jobs()
    return j


def job_log(j, line):
    if line is None:
        return
    line = str(line).rstrip("\r\n")
    if not line:
        return
    with LOCK:
        j["logs"].append(line)
        j["updatedAt"] = time.time()
        low = line.lower()
        for key, stage, progress in [("preprocess", "preprocess", 15), ("extract_f0", "extract_f0", 35),
                                     ("extract_hubert", "extract_hubert", 55), ("train_index", "train_index", 95),
                                     ("export", "export_onnx", 100), ("train.py", "train", 85)]:
            if key in low:
                j["stage"] = stage
                j["progress"] = progress
                break


def run_job_cmd(j, args, cwd=None, timeout=86400):
    j["stage"] = "running"
    j["progress"] = max(int(j.get("progress") or 0), 5)
    proc = subprocess.Popen(args, cwd=cwd or CFG["root"], stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                            text=True, encoding="utf-8", errors="replace", creationflags=CREATE_NEW_PROCESS_GROUP)
    j["pid"] = proc.pid
    start = time.time()
    try:
        if proc.stdout:
            for line in proc.stdout:
                job_log(j, line)
                if j["cancelEvent"].is_set():
                    break
                if time.time() - start > timeout:
                    j["error"] = "timeout"
                    break
        if j["cancelEvent"].is_set() or j.get("error") == "timeout":
            try:
                subprocess.run(["taskkill", "/T", "/F", "/PID", str(proc.pid)] if os.name == "nt" else ["kill", "-9", str(proc.pid)],
                               stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=10)
            except Exception:
                try:
                    proc.kill()
                except Exception:
                    pass
        code = proc.wait(timeout=30)
        return code
    except Exception as e:
        try:
            proc.kill()
        except Exception:
            pass
        raise RuntimeError(str(e))


def job_cancel(jid):
    with LOCK:
        j = JOBS.get(jid)
    if not j:
        return None
    if j.get("status") in ("completed", "failed", "cancelled"):
        return j
    j["cancelEvent"].set()
    pid = j.get("pid")
    if pid:
        try:
            subprocess.run(["taskkill", "/T", "/F", "/PID", str(pid)] if os.name == "nt" else ["kill", "-9", str(pid)],
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=10)
        except Exception:
            pass
    j["status"] = "cancelled"
    j["finishedAt"] = time.time()
    j["updatedAt"] = time.time()
    j["error"] = "cancelled"
    return j


def start_job(kind, fn, *args):
    j = create_job(kind)
    if not j:
        return None

    def runner():
        j["status"] = "running"
        j["stage"] = "start"
        j["updatedAt"] = time.time()
        try:
            result = fn(j, *args)
            if j["cancelEvent"].is_set():
                j["status"] = "cancelled"
                j["error"] = j.get("error") or "cancelled"
            else:
                j["status"] = "completed"
                j["stage"] = "done"
                j["progress"] = 100
                j["result"] = result
        except Exception as e:
            if j["cancelEvent"].is_set():
                j["status"] = "cancelled"
                j["error"] = "cancelled"
            else:
                j["status"] = "failed"
                j["error"] = str(e)
        finally:
            j["finishedAt"] = time.time()
            j["updatedAt"] = time.time()
    t = threading.Thread(target=runner, name="job-" + j["id"], daemon=True)
    t.start()
    return j["id"]


def import_pth_sync(path, name, index_path=""):
    path = os.path.abspath(path or "")
    if not os.path.isfile(path) or not path.lower().endswith(".pth"):
        return False, "请选择本地 .pth 文件"
    target = safe_model_dir(name)
    if not target:
        return False, "请输入模型名"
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
        ok, msg = import_index_sync(index_path, name)
        if not ok:
            return False, "ONNX 已生成，但索引导入失败：" + msg
    return True, "已导出 ONNX 到 models/rvc/" + safe_name(name)


def import_index_sync(path, name, sampling="kmeans"):
    path = os.path.abspath(path or "")
    if not os.path.isfile(path) or not path.lower().endswith(".index"):
        return False, "请选择本地 .index 文件"
    target = safe_model_dir(name)
    if not target or not os.path.isdir(target):
        return False, "模型目录不存在：" + safe_name(name)
    tool = os.path.join(CFG["root"], "tools", "import_voice.py")
    py = python_for_rvc() or sys.executable
    code, msg = run([py, "-I", "-B", tool, path, target, "--sampling", sampling], timeout=300)
    if code != 0 or not os.path.isfile(os.path.join(target, "features.f32")):
        return False, "索引转换失败（需要 faiss-cpu）：" + msg[-800:]
    return True, "索引已转换到 models/rvc/" + safe_name(name) + "/features.f32"


def import_pth_job(j, path, name, index_path=""):
    ok, msg = import_pth_sync(path, name, index_path)
    if not ok:
        raise RuntimeError(msg)
    return msg


def import_index_job(j, path, name, sampling="kmeans"):
    ok, msg = import_index_sync(path, name, sampling)
    if not ok:
        raise RuntimeError(msg)
    return msg


def audition(input_path, name, out_name, pitch=0.0, formant=0.0, index_rate=0.0, protect=0.5, f0="pm", rms=0.0, use_index=True):
    input_path = os.path.abspath(input_path or "")
    if not os.path.isfile(input_path):
        return False, "输入音频不存在", {}
    model = safe_model_dir(name)
    if not model or not (os.path.isfile(os.path.join(model, "voice.onnx")) and os.path.isfile(os.path.join(model, "content.onnx"))):
        return False, "模型缺少 voice.onnx/content.onnx", {}
    exe = os.path.join(CFG["root"], "TimbreFacet.exe")
    if not os.path.isfile(exe):
        return False, "找不到 TimbreFacet.exe", {}
    cleanup_temp()
    out_name = safe_name(out_name) or ("audition_" + str(int(time.time() * 1000)))
    if not out_name.lower().endswith(".wav"):
        out_name += ".wav"
    temp = os.path.join(CFG["webui"], "_temp")
    os.makedirs(temp, exist_ok=True)
    out_path = os.path.join(temp, out_name)
    if not inside(temp, out_path):
        return False, "输出路径无效", {}
    args = [exe, "--rvc-offline", model, input_path, out_path, "--pitch", str(pitch), "--formant", str(formant),
            "--index", "auto" if use_index else "none", "--index-rate", str(index_rate),
            "--protect", str(protect), "--rms", str(rms), "--f0", str(f0), "--json"]
    code, msg = run(args, timeout=900)
    if code != 0 or not os.path.isfile(out_path):
        return False, "离线试听失败：" + msg[-800:], {}
    metrics = {}
    for line in msg.splitlines():
        line = line.strip()
        if line.startswith("{"):
            try:
                metrics = json.loads(line)
            except Exception:
                pass
    return True, "/temp/" + urllib.parse.quote(out_name), metrics


def train_index_sync(j, exp, version="v2", n_cpu="4", mode="auto"):
    src = resolve_rvc_backend()
    py = python_for_rvc()
    if not training_backend():
        raise RuntimeError("训练/索引后端未就绪：需要 webui/rvc_webui 源码、独立 Python 环境与官方 RVC assets（hubert_base/rmvpe/pretrained_v2）")
    exp = safe_name(exp)
    if not exp:
        raise RuntimeError("请输入实验名")
    code = run_job_cmd(j, [py, "-I", "-B", "train/train_index.py", exp, version,
                           os.path.join(src, "assets", "indices"), str(n_cpu), mode], cwd=src, timeout=1800)
    if code != 0:
        raise RuntimeError("建索引失败: exit %s" % code)
    return "索引训练完成（assets/indices）"


def train_sync(j, dataset, exp, f0="rmvpe", epochs=20, batch=4, device="auto", auto_export=True):
    src = resolve_rvc_backend()
    py = python_for_rvc()
    if not training_backend():
        raise RuntimeError("训练后端未就绪：需要 webui/rvc_webui 源码、独立 Python 环境与官方 RVC assets（hubert_base/rmvpe/pretrained_v2）")
    dataset = os.path.abspath(dataset or "")
    exp = safe_name(exp)
    if not os.path.isdir(dataset) or not exp:
        raise RuntimeError("请选择数据集目录并填写实验名")
    dev = device
    if dev == "auto":
        try:
            code, text = run([py, "-c", "import torch;print('cuda' if torch.cuda.is_available() else 'cpu')"], timeout=30)
            dev = "cuda:0" if code == 0 and "cuda" in text.lower() else "cpu"
        except Exception:
            dev = "cpu"
    logs = os.path.join(src, "logs", exp)
    os.makedirs(logs, exist_ok=True)
    code = run_job_cmd(j, [py, "-I", "-B", "train/preprocess.py", dataset, "40000", "4", logs, "False", "3.7"], cwd=src, timeout=3600)
    if code != 0:
        raise RuntimeError("预处理失败: exit %s" % code)
    code = run_job_cmd(j, [py, "-I", "-B", "train/dataset/extract_f0.py", dev, logs, "4", f0], cwd=src, timeout=7200)
    if code != 0:
        raise RuntimeError("F0 提取失败: exit %s" % code)
    code = run_job_cmd(j, [py, "-I", "-B", "train/dataset/extract_hubert_feature.py", dev, "1", "0", logs, "v2", "False"], cwd=src, timeout=7200)
    if code != 0:
        raise RuntimeError("HuBERT 特征提取失败: exit %s" % code)
    code = run_job_cmd(j, [py, "-I", "-B", "train/train.py", "-e", exp, "-sr", "40k", "-f0", "1", "-bs", str(batch),
                           "-te", str(epochs), "-se", "10", "-l", "1", "-c", "0", "-sw", "1", "-v", "v2"], cwd=src, timeout=86400)
    if code != 0:
        raise RuntimeError("训练失败: exit %s" % code)
    msg = "训练完成"
    if auto_export:
        candidates = []
        for base in [os.path.join(src, "logs", exp), os.path.join(src, "assets", "weights")]:
            if os.path.isdir(base):
                for root, dirs, files in os.walk(base):
                    for fn in files:
                        if fn.lower().endswith(".pth"):
                            fp = os.path.join(root, fn)
                            candidates.append((os.path.getmtime(fp), fp))
        if candidates:
            pth = sorted(candidates)[-1][1]
            ok, emsg = import_pth_sync(pth, exp)
            if not ok:
                raise RuntimeError("训练完成但导出 ONNX 失败: " + emsg)
            msg += "；已导出 models/rvc/" + exp
    idx = run_job_cmd(j, [py, "-I", "-B", "train/train_index.py", exp, "v2", os.path.join(src, "assets", "indices"), "4", "auto"], cwd=src, timeout=1800)
    if idx != 0:
        msg += "；建索引失败 exit %s" % idx
    return msg


def train_index_job(j, exp, version="v2", n_cpu="4", mode="auto"):
    return train_index_sync(j, exp, version, n_cpu, mode)


def train_job(j, dataset, exp, f0, epochs, batch, device, auto_export):
    return train_sync(j, dataset, exp, f0, epochs, batch, device, auto_export)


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
        self.send_header("X-Content-Type-Options", "nosniff")
        self.end_headers()
        self.wfile.write(body)

    def _host_ok(self):
        host = (self.headers.get("Host") or "").strip()
        port = self.server.server_port
        allowed = {"127.0.0.1:%d" % port, "localhost:%d" % port, "[::1]:%d" % port, "127.0.0.1", "localhost", "[::1]"}
        return host in allowed

    def _origin_ok(self):
        origin = self.headers.get("Origin")
        if not origin:
            return True
        port = self.server.server_port
        return origin in ("http://127.0.0.1:%d" % port, "http://localhost:%d" % port, "http://[::1]:%d" % port)

    def _json(self):
        n = int(self.headers.get("Content-Length", "0") or 0)
        if n > 2 * 1024 * 1024:
            return {}
        try:
            return json.loads(self.rfile.read(n).decode("utf-8") or "{}")
        except Exception:
            return {}

    def do_GET(self):
        if not self._host_ok():
            return self._send(403, {"ok": False, "error": "forbidden host"})
        parsed = urllib.parse.urlparse(self.path)
        path = parsed.path
        if path == "/health":
            return self._send(200, {"ok": True, "app": "TimbreFacet", "version": app_version(), "pid": os.getpid()})
        if path == "/api/status":
            with LOCK:
                active = sum(1 for j in JOBS.values() if j.get("status") in ("queued", "running"))
            return self._send(200, {"root": CFG["root"], "models": CFG["models"], "webui": CFG["webui"],
                                    "rvcBackendDir": resolve_rvc_backend(), "trainingBackend": training_backend(),
                                    "checks": env_checks(), "modelsList": model_dirs(), "activeJobs": active,
                                    "python": python_for_rvc() or sys.executable, "version": app_version()})
        if path == "/api/models":
            return self._send(200, {"models": model_dirs()})
        if path == "/api/jobs":
            with LOCK:
                jobs = [job_public(JOBS[k]) for k in sorted(JOBS)]
            return self._send(200, {"jobs": jobs[-50:]})
        if path.startswith("/api/jobs/"):
            tail = path[len("/api/jobs/"):]
            if tail.endswith("/cancel"):
                return self._send(405, {"ok": False, "error": "POST required"})
            with LOCK:
                j = JOBS.get(tail)
            if not j:
                return self._send(404, {"ok": False, "error": "job not found"})
            d = job_public(j)
            try:
                q = urllib.parse.parse_qs(parsed.query)
                n = int((q.get("tail") or ["200"])[0])
                d["logs"] = d["logs"][-max(1, min(n, 300)):]
            except Exception:
                pass
            return self._send(200, d)
        if path.startswith("/temp/"):
            raw = urllib.parse.unquote(path[6:])
            if not re.match(r"^[A-Za-z0-9_.\-\u4e00-\u9fff]+\.wav$", raw) or ".." in raw or "/" in raw or "\\" in raw:
                return self._send(404, {"error": "not found"})
            temp = os.path.join(CFG["webui"], "_temp")
            file = os.path.join(temp, raw)
            if not inside(temp, file) or not os.path.isfile(file):
                return self._send(404, {"error": "not found"})
            with open(file, "rb") as f:
                data = f.read()
            return self._send(200, data, "audio/wav")
        if path == "/":
            return self._send(200, INDEX_HTML, "text/html; charset=utf-8")
        return self._send(404, {"error": "not found"})

    def do_POST(self):
        if not self._host_ok():
            return self._send(403, {"ok": False, "error": "forbidden host"})
        if not self._origin_ok():
            return self._send(403, {"ok": False, "error": "forbidden origin"})
        path = urllib.parse.urlparse(self.path).path
        data = self._json()
        if path.startswith("/api/jobs/") and path.endswith("/cancel"):
            jid = path[len("/api/jobs/"):-len("/cancel")]
            j = job_cancel(jid)
            if not j:
                return self._send(404, {"ok": False, "error": "job not found"})
            return self._send(200, {"ok": True, "status": "cancelling" if j.get("pid") and j.get("status") not in ("completed", "failed", "cancelled") else j.get("status")})
        if path == "/api/import_pth":
            if data.get("async"):
                jid = start_job("import_pth", import_pth_job, data.get("path", ""), data.get("name", ""), data.get("index", ""))
                if not jid:
                    return self._send(409, {"ok": False, "error": "已有 GPU 任务在运行，请等待或取消"})
                return self._send(200, {"ok": True, "jobId": jid})
            ok, msg = import_pth_sync(data.get("path", ""), data.get("name", ""), data.get("index", ""))
            return self._send(200 if ok else 400, {"ok": ok, "message": msg})
        if path == "/api/import_index":
            if data.get("async"):
                jid = start_job("import_index", import_index_job, data.get("path", ""), data.get("name", ""), data.get("sampling", "kmeans"))
                if not jid:
                    return self._send(409, {"ok": False, "error": "已有 GPU 任务在运行，请等待或取消"})
                return self._send(200, {"ok": True, "jobId": jid})
            ok, msg = import_index_sync(data.get("path", ""), data.get("name", ""), data.get("sampling", "kmeans"))
            return self._send(200 if ok else 400, {"ok": ok, "message": msg})
        if path == "/api/audition":
            ok, msg, metrics = audition(data.get("input", ""), data.get("name", ""), data.get("output", ""),
                                        _num(data.get("pitch"), 0.0), _num(data.get("formant"), 0.0),
                                        _num(data.get("indexRate"), 0.0), _num(data.get("protect"), 0.5),
                                        str(data.get("f0", "pm")), _num(data.get("rms"), 0.0), data.get("useIndex", True) is not False)
            return self._send(200 if ok else 400, {"ok": ok, "message": msg, "metrics": metrics})
        if path == "/api/train":
            if not training_backend():
                return self._send(400, {"ok": False, "error": "训练后端未就绪：需要 webui/rvc_webui 源码、独立 Python 环境与官方 RVC assets"})
            jid = start_job("train", train_job, data.get("dataset", ""), data.get("exp", ""), data.get("f0", "rmvpe"),
                            int(data.get("epochs", 20)), int(data.get("batch", 4)), data.get("device", "auto"), data.get("autoExport", True))
            if not jid:
                return self._send(409, {"ok": False, "error": "已有 GPU 任务在运行，请等待或取消"})
            return self._send(200, {"ok": True, "jobId": jid})
        if path == "/api/train_index":
            if not training_backend():
                return self._send(400, {"ok": False, "error": "训练/索引后端未就绪：需要 webui/rvc_webui 源码、独立 Python 环境与官方 RVC assets"})
            jid = start_job("train_index", train_index_job, data.get("exp", ""), data.get("version", "v2"),
                            data.get("cpu", "4"), data.get("mode", "auto"))
            if not jid:
                return self._send(409, {"ok": False, "error": "已有 GPU 任务在运行，请等待或取消"})
            return self._send(200, {"ok": True, "jobId": jid})
        if path == "/api/cleanup_temp":
            return self._send(200, cleanup_temp(int(data.get("maxAgeHours", 24)), int(data.get("maxMB", 500))))
        return self._send(404, {"error": "not found"})


def _num(v, default):
    try:
        return float(v)
    except Exception:
        return default


INDEX_HTML = r"""<!doctype html><html lang="zh-CN"><head><meta charset="utf-8">
<title>音棱 TimbreFacet · RVC WebUI 工作台</title>
<style>body{font-family:Microsoft YaHei,Segoe UI,sans-serif;background:#111827;color:#e5e7eb;margin:0;padding:24px}h1{margin:0 0 4px;font-size:24px}h2{font-size:16px;margin:18px 0 8px}section{background:#1f2937;border:1px solid #374151;border-radius:10px;padding:16px;margin:14px 0;max-width:1100px}input,select,button{font-family:inherit;font-size:14px;padding:8px 10px;border-radius:6px;border:1px solid #4b5563;background:#111827;color:#e5e7eb}button{background:#0f766e;border-color:#0f766e;cursor:pointer}button:hover{background:#115e59}input[type=text]{width:360px}pre{white-space:pre-wrap;background:#0b1220;padding:10px;border-radius:6px;max-height:230px;overflow:auto}small{color:#9ca3af}.row{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:6px 0}table{width:100%;border-collapse:collapse}td,th{padding:6px;border-bottom:1px solid #374151;text-align:left;font-size:13px}.badge{display:inline-block;padding:2px 7px;border-radius:9px;margin:2px;font-size:12px}.ok{background:#065f46}.bad{background:#7f1d1d}</style></head><body>
<h1>音棱 TimbreFacet · RVC WebUI 工作台</h1><small id="status">加载中…</small><div id="checks"></div>
<section><h2>模型管理 / ONNX 导出</h2><div id="models"></div><div class="row"><button onclick="refresh()">刷新</button><span id="msg"></span></div></section>
<section><h2>导入 .pth 并导出 ONNX</h2><div class="row"><input id="pth" type="text" placeholder="C:\path\model.pth"><input id="name" type="text" placeholder="模型名" style="width:150px"><input id="idx" type="text" placeholder="可选 .index 路径"></div><div class="row"><button onclick="post('/api/import_pth',{path:v('pth'),name:v('name'),index:v('idx'),async:true})">异步导出 ONNX</button><small>RVC v2 / 40 kHz / 带 F0 的 .pth；基座 content.onnx 放在 models/rvc/_base/。</small></div></section>
<section><h2>建索引 / 导入索引</h2><div class="row"><input id="iname" type="text" placeholder="模型名" style="width:150px"><input id="ipath" type="text" placeholder="C:\path\added.index"><select id="sampling"><option value="kmeans">kmeans</option><option value="uniform">uniform</option></select></div><div class="row"><button onclick="post('/api/import_index',{path:v('ipath'),name:v('iname'),sampling:v('sampling'),async:true})">异步转换索引</button></div><div class="row"><input id="exp" type="text" placeholder="训练实验名" style="width:150px"><button onclick="post('/api/train_index',{exp:v('exp')})">异步训练索引</button></div></section>
<section><h2>离线试听</h2><div class="row"><input id="ain" type="text" placeholder="C:\path\input.wav"><input id="amodel" type="text" placeholder="模型名" style="width:150px"><button onclick="audition()">转换并试听</button></div>
<div class="row"><label>音高 <input id="pitch" type="number" value="0" step="0.1" style="width:80px"></label><label>共振峰 <input id="formant" type="number" value="0" step="0.1" style="width:80px"></label><label>索引率% <input id="irate" type="number" value="0" min="0" max="100" style="width:80px"></label><label>protect <input id="protect" type="number" value="0.5" min="0" max="0.5" step="0.01" style="width:80px"></label><label>F0 <select id="f0"><option>pm</option><option>yin</option><option>rmvpe</option><option>fcpe</option></select></label><label>响度% <input id="rms" type="number" value="0" min="0" max="100" style="width:80px"></label><label><input id="useindex" type="checkbox" checked> 使用索引</label></div>
<audio id="audio" controls style="width:100%;margin-top:8px"></audio><small id="ametrics"></small></section>
<section><h2>训练（官方 RVC WebUI 后端）</h2><div class="row"><input id="dataset" type="text" placeholder="C:\path\dataset（10–30 分钟干净单人语音）"><input id="name2" type="text" placeholder="实验名" style="width:150px"><input id="epochs" type="number" value="20" style="width:80px"><input id="batch" type="number" value="4" style="width:80px"><select id="device"><option value="auto">auto</option><option value="cuda:0">cuda:0</option><option value="cpu">cpu</option></select></div><div class="row"><button onclick="post('/api/train',{dataset:v('dataset'),exp:v('name2'),f0:v('f0'),epochs:+v('epochs'),batch:+v('batch'),device:v('device'),autoExport:true})">异步开始训练</button><small>需要 webui/rvc_webui 源码、独立 Python 环境和 assets；训练完成自动导出入库。</small></div></section>
<section><h2>后台任务与实时日志</h2><div id="jobs"></div><pre id="joblog">选择任务查看日志</pre><div class="row"><button onclick="refreshJobs()">刷新任务</button><button onclick="cancelJob()">取消选中任务</button></div></section>
<section><h2>说明</h2><small>WebUI 仅绑定 127.0.0.1；模型权重不随软件分发；训练/索引需要 RVC 官方资源与本机 GPU/Python 环境。所有动态文本均转义显示。</small></section>
<script>
const $=id=>document.getElementById(id);const v=id=>$(id).value;let selectedJob=null;const msg=t=>{const m=$('msg');if(m)m.textContent=t};
function esc(s){return String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))}
async function refresh(){const r=await fetch('/api/status');const s=await r.json();$('status').textContent='共享目录：'+s.models+'　|　后端：'+(s.rvcBackendDir||'未命中')+'　|　Python：'+s.python;const c=s.checks||{};let b='';for(const k of ['python','torch','cuda','faiss','onnx','onnxruntime','hubert_base','rmvpe','pretrained_v2']){b+='<span class="badge '+(c[k]?'ok':'bad')+'">'+esc(k)+'</span>';}b+='<small> Python '+esc(c.pythonVersion||'')+'　activeJobs='+s.activeJobs+'</small>';$('checks').innerHTML=b;let h='<table><tr><th>模型</th><th>文件</th><th>状态</th><th>索引行数</th></tr>';for(const m of s.modelsList){const im=(m.indexMeta&&m.indexMeta.sampling)?m.indexMeta.sampling+' / '+(m.indexMeta.savedRows||'?'):'-';h+='<tr><td>'+esc(m.name)+'</td><td>'+esc(m.files.join(', '))+'</td><td>'+(m.ready?'ONNX 就绪':'缺 voice.onnx/content.onnx')+(m.index?' + 索引':'')+'</td><td>'+esc(m.indexRows)+' ('+esc(im)+')</td></tr>';}h+='</table>';$('models').innerHTML=h;refreshJobs();}
async function refreshJobs(){try{const r=await fetch('/api/jobs');const j=await r.json();let h='<table><tr><th>任务</th><th>类型</th><th>状态</th><th>阶段</th><th>进度</th></tr>';for(const x of (j.jobs||[]).slice().reverse()){h+='<tr onclick="showJob(\''+esc(x.id)+'\')" style="cursor:pointer"><td>'+esc(x.id)+'</td><td>'+esc(x.kind)+'</td><td>'+esc(x.status)+'</td><td>'+esc(x.stage)+'</td><td>'+esc(x.progress)+'%</td></tr>';}h+='</table>';$('jobs').innerHTML=h;if(selectedJob)showJob(selectedJob);}catch(e){}}
async function showJob(id){selectedJob=id;try{const r=await fetch('/api/jobs/'+encodeURIComponent(id)+'?tail=200');const j=await r.json();$('joblog').textContent=(j.logs||[]).join('\n')+'\n\n'+(j.error?('ERROR: '+j.error):'');}catch(e){}}
async function cancelJob(){if(!selectedJob){msg('先选择任务');return;}const r=await fetch('/api/jobs/'+encodeURIComponent(selectedJob)+'/cancel',{method:'POST',headers:{'Content-Type':'application/json'},body:'{}'});const j=await r.json();msg(j.status||'已请求取消');refreshJobs();}
async function post(url,body){msg('处理中…');const r=await fetch(url,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});const j=await r.json();msg(j.message||j.error||(j.ok?('job '+j.jobId):'失败'));refresh();}
async function audition(){msg('离线转换中…');const body={input:v('ain'),name:v('amodel'),pitch:+v('pitch'),formant:+v('formant'),indexRate:+v('irate'),protect:+v('protect'),f0:v('f0'),rms:+v('rms'),useIndex:v('useindex')};const r=await fetch('/api/audition',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});const j=await r.json();msg(j.message||'完成');if(j.ok){$('audio').src=j.message+'?t='+Date.now();$('audio').play();$('ametrics').textContent=JSON.stringify(j.metrics||{});}}
refresh();setInterval(refreshJobs,1500);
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
    cleanup_temp()
    server = ThreadingHTTPServer((a.host, a.port), Handler)
    print("TimbreFacet WebUI http://%s:%d/" % (a.host, a.port), flush=True)
    server.serve_forever()


if __name__ == "__main__":
    main()
