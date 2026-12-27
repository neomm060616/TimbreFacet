"""TimbreFacet v0.1.1 local RVC import: .pth -> voice.onnx, .index -> features.f32."""
from pathlib import Path
from datetime import datetime, timezone
import argparse
import hashlib
import json
import math
import os
import sys
import tempfile


def fail(code, message, json_mode=False):
    if json_mode:
        print(json.dumps({"ok": False, "code": code, "error": message}, ensure_ascii=False))
    else:
        print("import_voice: " + message, file=sys.stderr)
    raise SystemExit(code)


def atomic_write_bytes(path, data):
    with tempfile.TemporaryDirectory(dir=path.parent, prefix=".tf-write-") as work:
        tmp = Path(work) / path.name
        tmp.write_bytes(data)
        os.replace(tmp, path)


def atomic_write_text(path, text):
    atomic_write_bytes(path, text.encode("utf-8"))


def _find_rvc_source():
    candidates = []
    env = os.environ.get("RVC_TRAIN_SOURCE", "")
    if env:
        candidates.append(env)
    cwd = os.getcwd()
    here = os.path.dirname(os.path.abspath(__file__))
    for start in (cwd, here):
        cur = start
        for _ in range(7):
            candidates.append(cur)
            candidates.append(os.path.join(cur, "webui", "rvc_webui"))
            parent = os.path.dirname(cur)
            if parent == cur:
                break
            cur = parent
    seen = set()
    for c in candidates:
        if not c or c in seen:
            continue
        seen.add(c)
        if os.path.isfile(os.path.join(c, "assets", "hubert_base", "config.json")) and os.path.isfile(os.path.join(c, "infer", "hubert.py")):
            return c
    return ""


def ensure_v1_content(target, json_mode=False):
    """Create the 256-dim (HuBERT layer 9 + final_proj) content encoder for v1.

    v2 content.onnx outputs 768 dims; a v1 voice graph consumes 256 dims.
    """
    import onnxruntime as ort
    existing = target / "content.onnx"
    if existing.is_file():
        try:
            s = ort.InferenceSession(str(existing), providers=["CPUExecutionProvider"])
            shp = s.get_outputs()[0].shape
            if shp and int(shp[-1]) == 256:
                return
        except Exception:
            pass
    src = _find_rvc_source()
    if not src:
        fail(11, "v1 model requires 256-dim content.onnx; place it in the model directory or set RVC_TRAIN_SOURCE to the RVC source", json_mode)
    try:
        import torch
        if src not in sys.path:
            sys.path.insert(0, src)
        from infer.hubert import HubertModelWithFinalProj
        model = HubertModelWithFinalProj.from_pretrained(os.path.join(src, "assets", "hubert_base"), local_files_only=True).eval()

        class V1(torch.nn.Module):
            def __init__(self, m):
                super().__init__()
                self.m = m

            def forward(self, input_values, attention_mask):
                o = self.m(input_values=input_values, attention_mask=attention_mask, output_hidden_states=True, return_dict=True)
                return self.m.final_proj(o.hidden_states[9])

        with tempfile.TemporaryDirectory(dir=target, prefix=".tf-export-") as work:
            staged = Path(work) / "content.onnx"
            with torch.no_grad():
                torch.onnx.export(V1(model), (torch.zeros(1, 9680), torch.ones(1, 9680, dtype=torch.long)),
                                  str(staged), input_names=["input_values", "attention_mask"],
                                  output_names=["hidden_states"], opset_version=17, dynamo=False)
            s = ort.InferenceSession(str(staged), providers=["CPUExecutionProvider"])
            shp = s.get_outputs()[0].shape
            del s
            if not shp or int(shp[-1]) != 256:
                fail(11, "v1 content encoder export shape invalid: %r" % (shp,), json_mode)
            os.replace(staged, existing)
    except SystemExit:
        raise
    except Exception as e:
        fail(11, "v1 content encoder export failed: " + str(e), json_mode)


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
    dim = int(index.d)
    if dim not in (256, 768) or not 0 < index.ntotal <= 2000000:
        fail(11, "expected 256/768-dimensional index with 1..2000000 rows", json_mode)
    if hasattr(index, "make_direct_map"):
        index.make_direct_map()
    n = int(index.ntotal)
    saved = min(n, 4096)
    used = "uniform"
    rows = None
    if n > 4096 and sampling == "kmeans":
        try:
            data = np.empty((n, dim), dtype="<f4")
            for i in range(n):
                data[i] = index.reconstruct(i)
            kmeans = faiss.Kmeans(d=dim, k=4096, niter=12, verbose=False)
            kmeans.train(data)
            rows = np.asarray(kmeans.centroids, dtype="<f4")
            if rows.shape != (4096, dim):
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
    if rows.shape != (saved, dim):
        fail(11, "unexpected output shape", json_mode)
    if not np.isfinite(rows).all():
        fail(12, "index contains NaN/Inf", json_mode)
    max_abs = float(np.abs(rows).max()) if rows.size else 0.0
    if max_abs > 100:
        fail(12, "index values exceed safe range", json_mode)
    data = rows.astype("<f4", copy=False).tobytes()
    if len(data) % (dim * 4) != 0 or not (1 <= rows.shape[0] <= 4096) or rows.shape[1] != dim:
        fail(11, "features.f32 invariant failed: bytes=%d rows=%s dim=%s" % (len(data), rows.shape[0], rows.shape[1]), json_mode)
    features = target / "features.f32"
    atomic_write_bytes(features, data)
    meta = {
        "sourceFile": str(source),
        "originalRows": n,
        "savedRows": int(rows.shape[0]),
        "dim": dim,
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


def import_pth(source, target, json_mode=False, speaker_id=0):
    lib = Path(__file__).with_name("synth_modules.py")
    try:
        digest = hashlib.sha256(lib.read_bytes()).hexdigest()
    except Exception as e:
        fail(10, "missing synth_modules.py: " + str(e), json_mode)
    if digest != "ad50e489ed717e7a98e2971a40cbef82eac8aeb9a86f078a193edec14ee2997c":
        fail(13, "mobile-rvc module checksum mismatch", json_mode)
    try:
        import torch
        import torch.nn.functional as F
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
        version = data.get("version")
        if version not in ("v1", "v2"):
            fail(11, "unsupported RVC version: %r" % (version,), json_mode)
        f0_flag = 1 if int(data.get("f0", 1)) else 0
        cfg = list(data["config"])
        sr_value = cfg[17] if len(cfg) > 17 else data.get("sr", 40000)
        if isinstance(sr_value, str):
            sr_value = {"32k": 32000, "40k": 40000, "48k": 48000}.get(sr_value.lower(), int(sr_value) if sr_value.isdigit() else 0)
        sr_value = int(sr_value)
        if sr_value not in (32000, 40000, 48000):
            fail(11, "unsupported RVC sample rate: %r" % (sr_value,), json_mode)
        phone_dim = 256 if version == "v1" else 768
        frame = int(math.prod([int(x) for x in cfg[12]]))
        if frame != sr_value // 100:
            fail(11, "unexpected upsample rates %r for %d Hz" % (cfg[12], sr_value), json_mode)
        out_samples = 24 * frame
    except SystemExit:
        raise
    except Exception as e:
        fail(11, "unsupported model metadata: " + str(e), json_mode)

    weights = {k: v.float() for k, v in data["weight"].items()}
    try:
        n_spk = int(weights["emb_g.weight"].shape[0])
        if speaker_id < 0 or speaker_id >= n_spk:
            fail(11, "speaker id %d out of range 0..%d" % (speaker_id, n_spk - 1), json_mode)
    except SystemExit:
        raise
    except Exception as e:
        fail(11, "cannot read speaker embeddings: " + str(e), json_mode)

    class VoiceF0(MobileSynth):
        def __init__(self, cfg, phone_dim, f0, spk_weight):
            super().__init__(cfg, phone_dim, f0=f0)
            self.register_buffer("spk_weight", spk_weight)
            if f0:
                self.register_buffer("scale", weights["dec.m_source.l_linear.weight"].reshape(1))
                self.register_buffer("bias", weights["dec.m_source.l_linear.bias"].reshape(1))

        def forward(self, phone, pitch, noise, source, speaker_id):
            g = F.embedding(speaker_id, self.spk_weight).unsqueeze(-1)
            mean, logs = self.enc_p(phone, pitch)
            z = self.flow.reverse(mean + torch.exp(logs) * noise * 0.4, g)
            har = torch.tanh(source * self.scale + self.bias)
            return self.dec(z[:, :, -24:], har, g)

    class VoiceNoF0(MobileSynth):
        def __init__(self, cfg, phone_dim, f0, spk_weight):
            super().__init__(cfg, phone_dim, f0=f0)
            self.register_buffer("spk_weight", spk_weight)

        def forward(self, phone, noise, speaker_id):
            g = F.embedding(speaker_id, self.spk_weight).unsqueeze(-1)
            mean, logs = self.enc_p(phone, None)
            z = self.flow.reverse(mean + torch.exp(logs) * noise * 0.4, g)
            return self.dec(z[:, :, -24:], None, g)

    net = (VoiceF0 if f0_flag else VoiceNoF0)(cfg, phone_dim, bool(f0_flag), weights["emb_g.weight"]).eval()
    missing = [k for k in net.state_dict().keys() if k not in weights and k not in ("spk_weight", "scale", "bias") and not k.startswith("emb_g.")]
    if missing:
        fail(11, "checkpoint is missing model weights: " + ",".join(missing[:5]), json_mode)
    net.load_state_dict({k: v for k, v in weights.items() if k in net.state_dict()}, strict=False)
    speaker_tensor = torch.tensor([speaker_id], dtype=torch.long)
    if f0_flag:
        inputs = (torch.zeros(1, 60, phone_dim), torch.ones(1, 60, dtype=torch.long), torch.randn(1, 192, 60),
                  torch.randn(1, 1, out_samples), speaker_tensor)
        input_names = ["phone", "pitch", "noise", "source", "speaker_id"]
    else:
        inputs = (torch.zeros(1, 60, phone_dim), torch.randn(1, 192, 60), speaker_tensor)
        input_names = ["phone", "noise", "speaker_id"]
    try:
        # The previous voice graph may be hard-linked to another speaker.
        # Export and check a private file, then replace only this directory entry.
        with tempfile.TemporaryDirectory(dir=target, prefix=".tf-export-") as work:
            staged = Path(work) / "voice.onnx"
            with torch.no_grad():
                torch.onnx.export(net, inputs, str(staged), input_names=input_names,
                                  output_names=["audio"], opset_version=17, dynamo=False)
                sess = ort.InferenceSession(str(staged), providers=["CPUExecutionProvider"])
                out = sess.run(None, {i.name: v.numpy() for i, v in zip(sess.get_inputs(), inputs)})[0]
                del sess
            if out.shape != (1, 1, out_samples) or not np.isfinite(out).all():
                fail(12, "bad ONNX output shape %r (expected (1, 1, %d))" % (tuple(out.shape), out_samples), json_mode)
            if version == "v1":
                ensure_v1_content(target, json_mode)
            os.replace(staged, target / "voice.onnx")
    except Exception as e:
        fail(2, "ONNX export failed: " + str(e), json_mode)
    meta = {
        "speakerId": speaker_id,
        "speakerCount": n_spk,
        "speakerInfo": data.get("speaker_info"),
        "version": version,
        "sr": data.get("sr", "%dk" % (sr_value // 1000)),
        "f0": f0_flag,
        "sampleRate": sr_value,
        "featureDim": phone_dim,
        "frameSamples": frame,
        "speakerInput": True,
    }
    try:
        atomic_write_text(target / "voice.meta.json", json.dumps(meta, ensure_ascii=False, indent=2))
    except Exception:
        pass
    if json_mode:
        print(json.dumps({"ok": True, "output": str(target / "voice.onnx"),
                          "speakerId": speaker_id, "speakerCount": n_spk, "version": version,
                          "sampleRate": sr_value, "featureDim": phone_dim, "f0": f0_flag,
                          "frameSamples": frame, "outputSamples": out_samples}, ensure_ascii=False))
    return 0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("source")
    ap.add_argument("target")
    ap.add_argument("--sampling", choices=["kmeans", "uniform"], default="kmeans")
    ap.add_argument("--speaker-id", type=int, default=0)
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
        return import_pth(source, target, args.json, args.speaker_id)
    fail(2, "expected .index or .pth", args.json)


if __name__ == "__main__":
    sys.exit(main())
