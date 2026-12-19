"""TimbreFacet v0.1.1 local RVC import: .pth -> voice.onnx, .index -> features.f32."""
from pathlib import Path
from datetime import datetime, timezone
import argparse
import hashlib
import json
import os
import sys


def fail(code, message, json_mode=False):
    if json_mode:
        print(json.dumps({"ok": False, "code": code, "error": message}, ensure_ascii=False))
    else:
        print("import_voice: " + message, file=sys.stderr)
    raise SystemExit(code)


def atomic_write_bytes(path, data):
    tmp = str(path) + ".tmp-" + str(os.getpid())
    with open(tmp, "wb") as f:
        f.write(data)
    os.replace(tmp, path)


def atomic_write_text(path, text):
    atomic_write_bytes(path, text.encode("utf-8"))


def import_index(source, target, sampling="kmeans", json_mode=False):
    try:
        import numpy as np
    except Exception as e:
        fail(10, "missing dependency numpy: " + str(e), json_mode)
    try:
        import faiss
    except Exception as e:
        fail(10, "missing dependency faiss-cpu: " + str(e) + " (install faiss-cpu, or pass --sampling uniform if faiss is available)", json_mode)
    try:
        index = faiss.read_index(str(source))
    except Exception as e:
        fail(2, "cannot read index: " + str(e), json_mode)
    if index.d != 768 or not 0 < index.ntotal <= 2000000:
        fail(11, "expected 768-dimensional index with 1..2000000 rows", json_mode)
    if hasattr(index, "make_direct_map"):
        index.make_direct_map()
    n = int(index.ntotal)
    saved = min(n, 4096)
    used = "uniform"
    rows = None
    if n > 4096 and sampling == "kmeans":
        try:
            data = np.empty((n, 768), dtype="<f4")
            for i in range(n):
                data[i] = index.reconstruct(i)
            kmeans = faiss.Kmeans(d=768, k=4096, niter=12, verbose=False)
            kmeans.train(data)
            rows = np.asarray(kmeans.centroids, dtype="<f4")
            if rows.shape != (4096, 768):
                raise ValueError("kmeans returned unexpected shape")
            used = "kmeans"
        except Exception as e:
            print("warning: kmeans failed, falling back to uniform: " + str(e), file=sys.stderr)
            rows = None
    if rows is None:
        try:
            rows = np.array([index.reconstruct(int(i)) for i in
                             np.linspace(0, n - 1, saved, dtype=int)], dtype="<f4")
        except Exception as e:
            fail(2, "cannot reconstruct index rows: " + str(e), json_mode)
        used = "uniform" if n > 4096 else "uniform"
    if rows.shape != (saved, 768):
        fail(11, "unexpected output shape", json_mode)
    if not np.isfinite(rows).all():
        fail(12, "index contains NaN/Inf", json_mode)
    max_abs = float(np.abs(rows).max()) if rows.size else 0.0
    if max_abs > 100:
        fail(12, "index values exceed safe range", json_mode)
    data = rows.astype("<f4", copy=False).tobytes()
    if len(data) % 3072 != 0 or not (1 <= rows.shape[0] <= 4096) or rows.shape[1] != 768:
        fail(11, "features.f32 invariant failed: bytes=%d rows=%s dim=%s" % (len(data), rows.shape[0], rows.shape[1]), json_mode)
    features = target / "features.f32"
    atomic_write_bytes(features, data)
    meta = {
        "sourceFile": str(source),
        "originalRows": n,
        "savedRows": int(rows.shape[0]),
        "dim": 768,
        "sampling": used,
        "maxAbs": max_abs,
        "sha256": hashlib.sha256(data).hexdigest(),
        "createdAt": datetime.now(timezone.utc).isoformat(),
    }
    atomic_write_text(target / "features.meta.json", json.dumps(meta, ensure_ascii=False, indent=2))
    if json_mode:
        print(json.dumps({"ok": True, "rows": int(rows.shape[0]), "originalRows": n, "sampling": used,
                          "maxAbs": max_abs, "meta": str(target / "features.meta.json")}, ensure_ascii=False))
    return 0


def import_pth(source, target, json_mode=False):
    lib = Path(__file__).with_name("synth_modules.py")
    try:
        digest = hashlib.sha256(lib.read_bytes()).hexdigest()
    except Exception as e:
        fail(10, "missing synth_modules.py: " + str(e), json_mode)
    if digest != "a844252a015e05431cb7cd009dc8cc8b0a4237289dc12144e562175176bda06a":
        fail(13, "mobile-rvc module checksum mismatch", json_mode)
    try:
        import torch
        import numpy as np
        import onnxruntime as ort
        from importlib.util import module_from_spec, spec_from_file_location
    except Exception as e:
        fail(10, "missing dependency (torch/numpy/onnxruntime): " + str(e), json_mode)
    spec = spec_from_file_location("synth_modules", lib)
    synth = module_from_spec(spec)
    spec.loader.exec_module(synth)
    MobileSynth = synth.MobileSynth
    torch.set_num_threads(4)
    try:
        data = torch.load(str(source), map_location="cpu", weights_only=True)
    except Exception as e:
        fail(2, "cannot load .pth: " + str(e), json_mode)
    try:
        if data.get("version") != "v2" or int(data.get("f0", 1)) != 1 or int(data["config"][-1]) != 40000:
            fail(11, "expected RVC v2 / 40 kHz / F0 model", json_mode)
    except SystemExit:
        raise
    except Exception as e:
        fail(11, "unsupported model metadata: " + str(e), json_mode)

    weights = {k: v.float() for k, v in data["weight"].items()}

    class Voice(MobileSynth):
        def forward(self, phone, pitch, noise, source):
            mean, logs = self.enc_p(phone, pitch)
            z = self.flow.reverse(mean + torch.exp(logs) * noise * 0.4, self.speaker)
            har = torch.tanh(source * self.scale + self.bias)
            return self.dec(z[:, :, -24:], har, self.speaker)

    net = Voice(data["config"], 768).eval()
    net.load_state_dict({k: v for k, v in weights.items() if k in net.state_dict()})
    net.register_buffer("speaker", weights["emb_g.weight"][:1, :, None])
    net.register_buffer("scale", weights["dec.m_source.l_linear.weight"].reshape(1))
    net.register_buffer("bias", weights["dec.m_source.l_linear.bias"].reshape(1))
    inputs = (torch.zeros(1, 60, 768), torch.ones(1, 60, dtype=torch.long), torch.randn(1, 192, 60), torch.randn(1, 1, 9600))
    try:
        with torch.no_grad():
            torch.onnx.export(net, inputs, str(target / "voice.onnx"), input_names=["phone", "pitch", "noise", "source"],
                              output_names=["audio"], opset_version=17, dynamo=False)
            sess = ort.InferenceSession(str(target / "voice.onnx"), providers=["CPUExecutionProvider"])
            out = sess.run(None, {i.name: v.numpy() for i, v in zip(sess.get_inputs(), inputs)})[0]
    except Exception as e:
        fail(2, "ONNX export failed: " + str(e), json_mode)
    if out.size != 9600 or not np.isfinite(out).all():
        fail(12, "bad ONNX output", json_mode)
    if json_mode:
        print(json.dumps({"ok": True, "output": str(target / "voice.onnx")}, ensure_ascii=False))
    return 0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("source")
    ap.add_argument("target")
    ap.add_argument("--sampling", choices=["kmeans", "uniform"], default="kmeans")
    ap.add_argument("--json", action="store_true")
    args = ap.parse_args()
    source = Path(args.source)
    target = Path(args.target)
    if not source.is_file():
        fail(2, "source file not found", args.json)
    if not target.is_dir():
        fail(2, "target directory not found", args.json)
    if source.suffix.lower() == ".index":
        return import_index(source, target, args.sampling, args.json)
    if source.suffix.lower() == ".pth":
        return import_pth(source, target, args.json)
    fail(2, "expected .index or .pth", args.json)


if __name__ == "__main__":
    sys.exit(main())
