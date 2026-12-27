# -*- coding: utf-8 -*-
"""TimbreFacet native training page backend (full upstream training parity).

Runs the upstream RVC training chain (train/preprocess.py, extract_f0.py,
extract_hubert_feature.py, train.py, train_index.py) from the in-repo RVC
source directory using the locally prepared Python environment. The WPF page
owns parameters/logs/progress/cancellation; this worker mirrors the upstream
WebUI orchestration for sample rate/version/F0, multispeaker manifests,
mute samples, filelist/config generation, checkpoint resume/restart and
model/index export.
"""
import argparse
import glob
import importlib.util
import json
import os
import random
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import wave

LOG_FH = None
LOG_LOCK = threading.Lock()


def emit(kind, value):
    line = "[[TF_%s]] %s" % (kind, value)
    with LOG_LOCK:
        print(line, flush=True)
        if LOG_FH is not None:
            try:
                LOG_FH.write(line + "\n")
                LOG_FH.flush()
            except Exception:
                pass


def log_line(line):
    with LOG_LOCK:
        print(line, flush=True)
        if LOG_FH is not None:
            try:
                LOG_FH.write(line + "\n")
                LOG_FH.flush()
            except Exception:
                pass


# Isolated Windows Python ignores PYTHONPATH. Use the validated training source as cwd.
MODULE_ENTRY = """
import os,sys,runpy
sys.path.insert(0,os.getcwd())
module=sys.argv.pop(1)
if module=='train.train' and os.name=='nt':
    import torch.utils.data as data
    loader=data.DataLoader
    def windows_loader(*args,**kwargs):
        # Each spawned CUDA-enabled interpreter reserves several GB of Windows commit.
        kwargs.update(num_workers=0,persistent_workers=False,prefetch_factor=None)
        return loader(*args,**kwargs)
    data.DataLoader=windows_loader
runpy.run_module(module,run_name='__main__',alter_sys=True)
"""

def stage(name):
    emit("STAGE", name)


def run(cmd, cwd, env, label):
    stage(label)
    log_line("$ " + " ".join(cmd))
    p = subprocess.Popen(cmd, cwd=cwd, env=env, stdout=subprocess.PIPE,
                         stderr=subprocess.STDOUT, text=True, encoding="utf-8",
                         errors="replace", bufsize=1)
    for line in p.stdout:
        log_line(line.rstrip("\n"))
    rc = p.wait()
    if rc != 0:
        raise RuntimeError("%s 失败，退出码 %d" % (label, rc))
    return rc


def run_parallel(cmds, cwd, env, label):
    """Run multiple upstream GPU-partition processes concurrently."""
    if not cmds:
        return
    if len(cmds) == 1:
        run(cmds[0], cwd, env, label)
        return
    stage(label)
    procs = []
    for cmd in cmds:
        log_line("$ " + " ".join(cmd))
        p = subprocess.Popen(cmd, cwd=cwd, env=env, stdout=subprocess.PIPE,
                             stderr=subprocess.STDOUT, text=True, encoding="utf-8",
                             errors="replace", bufsize=1)
        procs.append(p)

    def reader(p):
        for line in p.stdout:
            log_line(line.rstrip("\n"))

    threads = []
    for p in procs:
        t = threading.Thread(target=reader, args=(p,))
        t.start()
        threads.append(t)
    for t in threads:
        t.join()
    rcs = [p.wait() for p in procs]
    for rc in rcs:
        if rc != 0:
            raise RuntimeError("%s 失败，退出码 %d" % (label, rc))


def safe_name(v):
    keep = []
    for c in (v or "").strip():
        keep.append(c if c not in '\\/:*?"<>|' else "_")
    s = "".join(keep).strip().strip(".")
    if not s:
        raise RuntimeError("实验名不能为空")
    return s[:64]


def load_multispeaker_module(src):
    path = os.path.join(src, "tools", "multispeaker.py")
    spec = importlib.util.spec_from_file_location("tf_rvc_multispeaker", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def has_cuda(py, cwd, env):
    try:
        p = subprocess.run([py, "-c", "import torch;print('1' if torch.cuda.is_available() else '0')"],
                           cwd=cwd, env=env, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
                           text=True, timeout=90)
        return p.returncode == 0 and p.stdout.strip().endswith("1")
    except Exception:
        return False


def write_silence_wav(path, rate, seconds=3.7):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    n = int(round(rate * seconds))
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(b"\x00\x00" * n)


def ensure_mute_assets(src, py, env, sr, version, if_f0, dev, half):
    """Prepare upstream-compatible logs/mute sample assets if missing.

    Upstream WebUI appends mute rows to filelist.txt; the official release
    ships logs/mute prebuilt, but the source checkout does not. We create the
    same file layout: silence wavs for 32k/40k/48k, HuBERT features for v1/v2
    and zero F0 arrays for the requested version.
    """
    mute_dir = os.path.join(src, "logs", "mute")
    w16 = os.path.join(mute_dir, "1_16k_wavs", "mute.wav")
    if not os.path.isfile(w16):
        write_silence_wav(w16, 16000)
    for tag, rate in (("32k", 32000), ("40k", 40000), ("48k", 48000)):
        gw = os.path.join(mute_dir, "0_gt_wavs", "mute%s.wav" % tag)
        if not os.path.isfile(gw):
            write_silence_wav(gw, rate)
    fea_dim = 256 if version == "v1" else 768
    feat = os.path.join(mute_dir, "3_feature%d" % fea_dim, "mute.npy")
    if not os.path.isfile(feat):
        os.makedirs(os.path.join(mute_dir, "3_feature%d" % fea_dim), exist_ok=True)
        # extract_hubert_feature reads 1_16k_wavs/mute.wav and writes mute.npy.
        module = "train.dataset.extract_hubert_feature"
        cmd = [py, "-X", "utf8", "-B", "-c", MODULE_ENTRY, module, dev, "1", "0", mute_dir, version, half]
        stage("生成静音样本特征")
        p = subprocess.Popen(cmd, cwd=src, env=env, stdout=subprocess.PIPE,
                             stderr=subprocess.STDOUT, text=True, encoding="utf-8",
                             errors="replace", bufsize=1)
        for line in p.stdout:
            log_line(line.rstrip("\n"))
        if p.wait() != 0 or not os.path.isfile(feat):
            raise RuntimeError("静音样本 HuBERT 特征生成失败")
    if if_f0:
        f0a = os.path.join(mute_dir, "2a_f0", "mute.wav.npy")
        f0b = os.path.join(mute_dir, "2b-f0nsf", "mute.wav.npy")
        if not os.path.isfile(f0a) or not os.path.isfile(f0b):
            os.makedirs(os.path.dirname(f0a), exist_ok=True)
            os.makedirs(os.path.dirname(f0b), exist_ok=True)
            import numpy as np
            with wave.open(w16, "rb") as w:
                n16 = w.getnframes()
            frames = max(1, n16 // 160)
            np.save(f0a, np.ones(frames, dtype=np.int64), allow_pickle=False)
            np.save(f0b, np.zeros(frames, dtype=np.float32), allow_pickle=False)


def stem_of(name):
    if name.endswith(".wav.npy"):
        return name[:-len(".wav.npy")]
    if name.endswith(".npy") or name.endswith(".wav"):
        return name[:-4]
    return os.path.splitext(name)[0]


def build_filelist(exp_dir, src, sr, version, if_f0, multi, manifest, spk_id):
    gt = os.path.join(exp_dir, "0_gt_wavs")
    fea_dim = 256 if version == "v1" else 768
    feat = os.path.join(exp_dir, "3_feature%d" % fea_dim)
    dirs = [gt, feat]
    if if_f0:
        f0d = os.path.join(exp_dir, "2a_f0")
        f0nsf = os.path.join(exp_dir, "2b-f0nsf")
        dirs += [f0d, f0nsf]
    for d in dirs:
        if not os.path.isdir(d):
            raise RuntimeError("缺少训练中间目录: " + d)
    sets = []
    for d in dirs:
        sets.append({stem_of(name) for name in os.listdir(d) if os.path.isfile(os.path.join(d, name))})
    names = sorted(set.intersection(*sets)) if sets else []
    manifest_by_key = {}
    if multi:
        if manifest is None:
            raise RuntimeError("多说话人训练缺少清单")
        manifest_by_key = {e["output_key"]: e for e in manifest["entries"]}
        names = [n for n in names if n.rsplit("_", 1)[0] in manifest_by_key]
    if not names:
        raise RuntimeError("没有可用于训练的有效音频切片（请检查数据集与预处理输出）")

    def esc(p):
        return p.replace("\\", "\\\\")

    opt = []
    active_names = {}
    for name in names:
        entry = manifest_by_key.get(name.rsplit("_", 1)[0]) if multi else None
        speaker_id = int(entry["speaker_id"]) if entry else int(spk_id)
        speaker_name = entry["speaker_name"] if entry else None
        repeat = int(entry["repeat"]) if entry else 1
        if multi:
            active_names[speaker_id] = speaker_name
        if if_f0:
            line = "%s|%s|%s|%s|%s" % (
                esc(os.path.join(gt, name + ".wav")),
                esc(os.path.join(feat, name + ".npy")),
                esc(os.path.join(f0d, name + ".wav.npy")),
                esc(os.path.join(f0nsf, name + ".wav.npy")),
                speaker_id)
        else:
            line = "%s|%s|%s" % (
                esc(os.path.join(gt, name + ".wav")),
                esc(os.path.join(feat, name + ".npy")),
                speaker_id)
        if multi:
            line = "%s|%s" % (line, speaker_name)
        opt.extend([line] * max(1, repeat))

    mute_ids = sorted(active_names) if multi else [int(spk_id)]
    mute_root = os.path.join(src, "logs", "mute").replace("\\", "/")
    for speaker_id in mute_ids:
        for _ in range(2):
            if if_f0:
                line = "%s/0_gt_wavs/mute%s.wav|%s/3_feature%d/mute.npy|%s/2a_f0/mute.wav.npy|%s/2b-f0nsf/mute.wav.npy|%s" % (
                    mute_root, sr, mute_root, fea_dim, mute_root, mute_root, speaker_id)
            else:
                line = "%s/0_gt_wavs/mute%s.wav|%s/3_feature%d/mute.npy|%s" % (
                    mute_root, sr, mute_root, fea_dim, speaker_id)
            if multi:
                line = "%s|%s" % (line, active_names.get(speaker_id, ""))
            opt.append(line)
    random.shuffle(opt)
    with open(os.path.join(exp_dir, "filelist.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(opt))
    log_line("filelist: %d 条" % len(opt))
    return len(opt), active_names


def experiment_indexes(models, exp, version, multi):
    """Do not pick up a newer index written by a different experiment."""
    speaker = r"_spkid[0-9]+" if multi else ""
    literal = re.escape(exp)
    pattern = re.compile(literal + r"_added_IVF[0-9]+_Flat_nprobe_[0-9]+_" +
                         literal + "_" + re.escape(version) + speaker + r"\.index")
    with os.scandir(models) as entries:
        matches = [p.path for p in entries if pattern.fullmatch(p.name) and p.is_file(follow_symlinks=False)]
    return sorted(matches, key=os.path.getmtime, reverse=True)


def backup_outputs(src, models, exp, exp_dir):
    ts = time.strftime("%Y%m%d_%H%M%S")
    if os.path.isdir(exp_dir):
        bak = os.path.join(src, "logs", exp + "_bak_" + ts)
        os.replace(exp_dir, bak)
        log_line("已备份旧实验目录: " + bak)
    out = []
    for pat in (os.path.join(models, exp + ".pth"), os.path.join(models, exp + "_*.pth"),
                os.path.join(models, "*" + exp + "*.index"), os.path.join(models, exp)):
        out.extend([p for p in glob.glob(pat) if os.path.exists(p)])
    out = sorted(set(out))
    if out:
        bdir = os.path.join(models, "_backup_" + ts)
        os.makedirs(bdir, exist_ok=True)
        for p in out:
            if not os.path.exists(p):
                continue
            dst = os.path.join(bdir, os.path.basename(p))
            if os.path.isdir(p) and not os.path.islink(p):
                shutil.copytree(p, dst, symlinks=True)
            else:
                shutil.copy2(p, dst)
            log_line("已备份旧模型输出(副本，原路径保持不变): " + dst)


def validate_resume_compat(exp_dir, sr, version, if_f0, mode):
    """Refuse to mix an existing experiment with incompatible parameters."""
    cfg_path = os.path.join(exp_dir, "config.json")
    if not os.path.isfile(cfg_path):
        return
    try:
        with open(cfg_path, "r", encoding="utf-8") as f:
            cfg = json.load(f)
    except Exception as e:
        raise RuntimeError("续训失败：已有 config.json 无法解析，请改实验名或选择从头训练: %s" % e)
    sr_num = int(sr[:-1]) * 1000
    ex_sr = int(cfg.get("data", {}).get("sampling_rate", 0) or 0)
    if ex_sr and ex_sr != sr_num:
        raise RuntimeError("续训参数不一致：已有采样率 %d，当前请求 %s；请换实验名或选择从头训练" % (ex_sr, sr))
    ex_multi = bool(cfg.get("speaker_info")) or int(cfg.get("model", {}).get("spk_embed_dim", 0) or 0) >= 110
    if ex_multi != (mode == "multi"):
        raise RuntimeError("续训参数不一致：已有实验是%s模式，当前请求是%s模式；请换实验名或选择从头训练" % (
            "多说话人" if ex_multi else "单说话人", "多说话人" if mode == "multi" else "单说话人"))
    has_v1 = os.path.isdir(os.path.join(exp_dir, "3_feature256"))
    has_v2 = os.path.isdir(os.path.join(exp_dir, "3_feature768"))
    if version == "v1" and has_v2 and not has_v1:
        raise RuntimeError("续训参数不一致：已有特征是 v2(768维)，当前请求 v1(256维)；请换实验名或选择从头训练")
    if version == "v2" and has_v1 and not has_v2:
        raise RuntimeError("续训参数不一致：已有特征是 v1(256维)，当前请求 v2(768维)；请换实验名或选择从头训练")
    has_f0 = os.path.isdir(os.path.join(exp_dir, "2a_f0")) or os.path.isdir(os.path.join(exp_dir, "2b-f0nsf"))
    if has_f0 != bool(if_f0):
        raise RuntimeError("续训参数不一致：已有特征是 F0=%s，当前请求 F0=%s；请换实验名或选择从头训练" % (
            "1" if has_f0 else "0", "1" if if_f0 else "0"))


def main():
    global LOG_FH
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", required=True)
    ap.add_argument("--models", required=True)
    ap.add_argument("--dataset", default="")
    ap.add_argument("--exp", required=True)
    ap.add_argument("--epochs", type=int, default=20)
    ap.add_argument("--batch", type=int, default=4)
    ap.add_argument("--save-every", type=int, default=5)
    ap.add_argument("--mode", choices=["single", "multi"], default="single")
    ap.add_argument("--sr", choices=["32k", "40k", "48k"], default="40k")
    ap.add_argument("--version", choices=["v1", "v2"], default="v2")
    ap.add_argument("--if-f0", type=int, default=1)
    ap.add_argument("--f0", choices=["pm", "rmvpe"], default="rmvpe")
    ap.add_argument("--spk-id", type=int, default=0)
    ap.add_argument("--np", type=int, default=4)
    ap.add_argument("--per", type=float, default=3.7)
    ap.add_argument("--pre-g", default="")
    ap.add_argument("--pre-d", default="")
    ap.add_argument("--save-latest", type=int, default=0)
    ap.add_argument("--cache-gpu", type=int, default=0)
    ap.add_argument("--save-weights", type=int, default=0)
    ap.add_argument("--gpus", default="0")
    ap.add_argument("--feature-gpus", default="0")
    ap.add_argument("--rmvpe-gpus", default="0")
    ap.add_argument("--index", type=int, default=1)
    ap.add_argument("--index-cpu", type=int, default=4)
    ap.add_argument("--index-mode", choices=["auto", "single", "multi"], default="auto")
    ap.add_argument("--export", type=int, default=1)
    ap.add_argument("--export-speaker", type=int, default=-1)
    ap.add_argument("--resume", type=int, default=1)
    ap.add_argument("--multi-manifest", type=int, default=0)
    ap.add_argument("--build-manifest-only", type=int, default=0)
    ap.add_argument("--rows-file", default="")
    args = ap.parse_args()

    src = os.path.abspath(args.source)
    models = os.path.abspath(args.models)
    exp = safe_name(args.exp)
    epochs = max(1, int(args.epochs))
    batch = max(1, int(args.batch))
    save_every = min(max(1, int(args.save_every)), epochs)
    if args.version == "v1" and args.sr == "32k":
        args.sr = "40k"
        log_line("v1 不支持 32k，已按上游 UI 规则切换为 40k")
    if not os.path.isdir(os.path.join(src, "train")):
        raise RuntimeError("RVC 源码目录无效（缺少 train/）: " + src)
    os.makedirs(models, exist_ok=True)
    exp_dir = os.path.join(src, "logs", exp)
    if args.build_manifest_only:
        ms = load_multispeaker_module(src)
        os.makedirs(exp_dir, exist_ok=True)
        if args.rows_file and os.path.isfile(args.rows_file):
            rows = []
            with open(args.rows_file, "r", encoding="utf-8-sig") as f:
                for line in f:
                    line = line.strip()
                    if not line:
                        continue
                    parts = [x.strip() for x in line.split("|")]
                    if len(parts) < 4:
                        raise RuntimeError("清单行格式错误（需：音频文件夹路径|说话人名称|ID|重复次数）：" + line)
                    rows.append(parts[:4])
            if not rows:
                raise RuntimeError("多说话人清单行为空")
            manifest, invalid_rows = ms.build_manifest_from_rows(rows)
            if invalid_rows:
                emit("MANIFEST_WARN", "无效行号: " + ",".join(str(x) for x in invalid_rows))
        else:
            if not args.dataset or not os.path.isdir(args.dataset):
                raise RuntimeError("多说话人数据集根目录不存在")
            manifest = ms.build_manifest_from_root(args.dataset)
        path = ms.write_manifest(exp_dir, manifest)
        emit("MANIFEST", "%s speakers=%d entries=%d" % (path, len(manifest.get("speakers", [])), len(manifest["entries"])))
        return 0
    if args.mode == "single":
        if not args.dataset or not os.path.isdir(args.dataset):
            raise RuntimeError("数据集目录不存在: " + args.dataset)
    else:
        if not args.multi_manifest and (not args.dataset or not os.path.isdir(args.dataset)):
            raise RuntimeError("多说话人模式需要数据集根目录（或改用手工清单）")
    if args.resume and os.path.isdir(exp_dir):
        validate_resume_compat(exp_dir, args.sr, args.version, args.if_f0, args.mode)
    if not args.resume and os.path.isdir(exp_dir):
        backup_outputs(src, models, exp, exp_dir)
    os.makedirs(exp_dir, exist_ok=True)
    try:
        LOG_FH = open(os.path.join(exp_dir, "timbre_training_worker.log"), "a", encoding="utf-8")
    except Exception:
        LOG_FH = None

    py = sys.executable
    env = os.environ.copy()
    env["PYTHONIOENCODING"] = "utf-8"
    ffdir = os.path.join(os.path.dirname(os.path.abspath(__file__)), "ffmpeg")
    if os.path.isfile(os.path.join(ffdir, "ffmpeg.exe")):
        env["PATH"] = ffdir + os.pathsep + env.get("PATH", "")
    env["PYTHONPATH"] = src + (os.pathsep + env["PYTHONPATH"] if env.get("PYTHONPATH") else "")
    env["weight_root"] = models
    env["outside_index_root"] = models
    env["rmvpe_root"] = os.path.join(src, "assets", "rmvpe")
    env["index_root"] = os.path.join(src, "logs")
    env["RVC_CUDA_GRAPH"] = "0"

    gpu = has_cuda(py, src, env)
    emit("CUDA", "1" if gpu else "0")
    t0 = time.time()
    try:
        manifest = None
        ms = None
        old_speakers = None
        if args.mode == "multi":
            ms = load_multispeaker_module(src)
            manifest_path = os.path.join(exp_dir, "multispeaker_manifest.json")
            if args.resume and os.path.isfile(manifest_path):
                try:
                    old_manifest = ms.load_manifest(exp_dir)
                    old_speakers = sorted((int(x["id"]), str(x["name"])) for x in old_manifest.get("speakers", []))
                except Exception:
                    old_speakers = None
            built_from_root = False
            if args.multi_manifest or not args.dataset:
                manifest = ms.load_manifest(exp_dir)
            else:
                manifest = ms.build_manifest_from_root(args.dataset)
                built_from_root = True
            if old_speakers is not None:
                new_speakers = sorted((int(x["id"]), str(x["name"])) for x in manifest.get("speakers", []))
                if new_speakers != old_speakers:
                    raise RuntimeError("续训参数不一致：多说话人清单 speakers 与已有清单不同（已有 %s，当前 %s）；请换实验名或选择从头训练" % (
                        old_speakers, new_speakers))
            if built_from_root:
                ms.write_manifest(exp_dir, manifest)
            emit("MANIFEST", "speakers=%d entries=%d" % (len(manifest.get("speakers", [])), len(manifest["entries"])))
            export_supported_early = True
            if args.export and export_supported_early and args.export_speaker >= 0:
                ids = {int(x["id"]) for x in manifest.get("speakers", [])}
                if args.export_speaker not in ids:
                    raise RuntimeError("导出说话人 ID %s 不在多说话人清单中（可用：%s）" % (
                        args.export_speaker, ",".join(str(x) for x in sorted(ids))))
        else:
            export_supported_early = True
            if args.export and export_supported_early and args.export_speaker >= 0 and args.export_speaker != int(args.spk_id):
                raise RuntimeError("单说话人模型仅训练 speaker ID %s，不能导出 %s" % (args.spk_id, args.export_speaker))
        if args.mode == "multi":
            manifest_arg = os.path.join(exp_dir, "multispeaker_manifest.json")
            pre_extra = [manifest_arg]
        else:
            pre_extra = []

        stage("数据切片与重采样")
        sr_num = int(args.sr[:-1]) * 1000
        cmd = [py, "-X", "utf8", "-B", "-c", MODULE_ENTRY, "train.preprocess", args.dataset or "", str(sr_num),
               str(max(1, int(args.np))), exp_dir, "False", "%.1f" % float(args.per)] + pre_extra
        run(cmd, src, env, "数据切片")

        # config template / config.json
        if args.version == "v1" or args.sr == "40k":
            cfg_rel = "configs/v1/%s.json" % args.sr
        else:
            cfg_rel = "configs/v2/%s.json" % args.sr
        cfg_path = os.path.join(exp_dir, "config.json")
        if not os.path.isfile(cfg_path):
            shutil.copyfile(os.path.join(src, cfg_rel), cfg_path)
        with open(cfg_path, "r", encoding="utf-8") as f:
            cfg_data = json.load(f)
        if args.mode == "multi":
            cfg_data.setdefault("model", {})["spk_embed_dim"] = 110
            cfg_data["speaker_info"] = sorted(
                [{"id": int(e["id"]), "name": e["name"]} for e in manifest.get("speakers", [])],
                key=lambda x: x["id"])
        else:
            cfg_data.pop("speaker_info", None)
        with open(cfg_path, "w", encoding="utf-8") as f:
            json.dump(cfg_data, f, ensure_ascii=False, indent=4, sort_keys=True)
            f.write("\n")

        if args.if_f0:
            if args.f0 == "pm":
                run([py, "-X", "utf8", "-B", "-c", MODULE_ENTRY, "train.dataset.extract_f0", "cpu", exp_dir,
                     str(max(1, int(args.np))), "pm"], src, env, "提取音高 (PM)")
            else:
                rmvpe_list = [x for x in (args.rmvpe_gpus or "").split("-") if x != ""]
                if rmvpe_list and gpu:
                    cmds = [[py, "-X", "utf8", "-B", "-c", MODULE_ENTRY, "train.dataset.extract_f0", "cuda",
                             str(len(rmvpe_list)), str(idx), g, exp_dir, "False"]
                            for idx, g in enumerate(rmvpe_list)]
                    run_parallel(cmds, src, env, "提取音高 (RMVPE 多 GPU 并发)")
                else:
                    run([py, "-X", "utf8", "-B", "-c", MODULE_ENTRY, "train.dataset.extract_f0", "cpu", exp_dir,
                         str(max(1, int(args.np))), "rmvpe"], src, env, "提取音高 (RMVPE CPU)")
        emit("STAGE", "跳过音高提取 (if_f0=0)" if not args.if_f0 else "音高提取完成")

        dev = "cuda:0" if gpu else "cpu"
        half = "True" if gpu else "False"
        feature_gpus = [x for x in (args.feature_gpus or "").split("-") if x != ""]
        if feature_gpus and gpu:
            cmds = [[py, "-X", "utf8", "-B", "-c", MODULE_ENTRY, "train.dataset.extract_hubert_feature", dev,
                     str(len(feature_gpus)), str(idx), g, exp_dir, args.version, half]
                    for idx, g in enumerate(feature_gpus)]
            run_parallel(cmds, src, env, "提取 HuBERT 特征 (多 GPU 并发)")
        else:
            run([py, "-X", "utf8", "-B", "-c", MODULE_ENTRY, "train.dataset.extract_hubert_feature", dev, "1", "0",
                 exp_dir, args.version, half], src, env, "提取 HuBERT 特征")

        ensure_mute_assets(src, py, env, args.sr, args.version, bool(args.if_f0), dev, half)

        count, active_names = build_filelist(exp_dir, src, args.sr, args.version, bool(args.if_f0),
                                             args.mode == "multi", manifest, args.spk_id)
        emit("FILELIST", str(count))

        # pretrained paths: user override if given, else upstream auto rule.
        path_str = "" if args.version == "v1" else "_v2"
        f0_str = "f0" if args.if_f0 else ""
        auto_g = "assets/pretrained%s/%sG%s.pth" % (path_str, f0_str, args.sr)
        auto_d = "assets/pretrained%s/%sD%s.pth" % (path_str, f0_str, args.sr)
        pre_g = args.pre_g or (auto_g if os.path.isfile(os.path.join(src, auto_g)) else "")
        pre_d = args.pre_d or (auto_d if os.path.isfile(os.path.join(src, auto_d)) else "")
        if pre_g and not os.path.isfile(os.path.join(src, pre_g)):
            raise RuntimeError("预训练生成器路径不存在: " + pre_g)
        if pre_d and not os.path.isfile(os.path.join(src, pre_d)):
            raise RuntimeError("预训练判别器路径不存在: " + pre_d)
        emit("PRETRAINED", "G=%s D=%s" % (pre_g or "(none)", pre_d or "(none)"))

        stage("开始训练模型")
        cmd = [py, "-X", "utf8", "-B", "-c", MODULE_ENTRY, "train.train", "-e", exp, "-sr", args.sr,
               "-f0", "1" if args.if_f0 else "0", "-bs", str(batch)]
        if args.gpus:
            cmd += ["-g", args.gpus]
        cmd += ["-te", str(epochs), "-se", str(save_every)]
        if pre_g:
            cmd += ["-pg", pre_g]
        if pre_d:
            cmd += ["-pd", pre_d]
        cmd += ["-l", "1" if args.save_latest else "0",
                "-c", "1" if args.cache_gpu else "0",
                "-sw", "1" if args.save_weights else "0",
                "-v", args.version]
        run(cmd, src, env, "训练模型")

        index_candidates = []
        imode = args.index_mode
        if args.index:
            stage("训练检索索引")
            if imode == "auto":
                imode = "multi" if args.mode == "multi" else "single"
            run([py, "-X", "utf8", "-B", "-c", MODULE_ENTRY, "train.train_index", exp, args.version, models,
                 str(max(1, int(args.index_cpu))), imode], src, env, "训练索引")
            index_candidates = experiment_indexes(models, exp, args.version, imode == "multi")

        pth = os.path.join(models, exp + ".pth")
        if not pth or not os.path.isfile(pth):
            raise RuntimeError("训练结束但未找到导出的 .pth 权重")
        emit("PTH", pth)

        export_supported = True
        export_speaker = args.export_speaker
        if export_speaker < 0:
            if args.mode == "multi":
                export_speaker = sorted(active_names)[0] if active_names else 0
            else:
                export_speaker = int(args.spk_id)
        elif args.export and export_supported:
            if args.mode == "multi" and export_speaker not in active_names:
                raise RuntimeError("导出说话人 ID %s 不在已训练的多说话人清单中（可用：%s）" % (
                    export_speaker, ",".join(str(x) for x in sorted(active_names))))
            if args.mode == "single" and export_speaker != int(args.spk_id):
                raise RuntimeError("单说话人模型仅训练了 speaker ID %s，不能导出 %s" % (
                    args.spk_id, export_speaker))
        if args.export and export_supported:
            emit("EXPORT_SPEAKER", str(export_speaker))
        index_file = ""
        if index_candidates and args.export and export_supported:
            if args.mode == "multi" and imode == "multi":
                suffix = "_spkid%d.index" % export_speaker
                matches = [p for p in index_candidates if p.endswith(suffix)]
                if matches:
                    index_file = max(matches, key=os.path.getmtime)
                else:
                    emit("INDEX_SKIPPED", "未找到 speaker %d 对应索引，未写入 features.f32" % export_speaker)
            else:
                index_file = max(index_candidates, key=os.path.getmtime)
        if index_file and args.export and export_supported:
            emit("INDEX_FILE", os.path.basename(index_file))

        if args.export and not export_supported:
            emit("EXPORT_SKIPPED", "当前 import_voice 仅支持 v2/40k/F0 模型，已保留 .pth；未导出 ONNX")
            stage("训练完成（ONNX 导出已跳过）")
        if args.export and export_supported:
            stage("导出 ONNX 并写入模型库")
            target = os.path.join(models, exp)
            os.makedirs(target, exist_ok=True)
            tool = os.path.join(os.path.dirname(os.path.abspath(__file__)), "import_voice.py")
            run([py, "-X", "utf8", "-B", tool, pth, target, "--speaker-id", str(export_speaker), "--json"], src, env, "导出 voice.onnx")
            base = os.path.join(models, "_base", "content.onnx")
            dst_content = os.path.join(target, "content.onnx")
            if not os.path.isfile(dst_content):
                if not os.path.isfile(base):
                    raise RuntimeError("缺少 content.onnx 基座: " + base)
                shutil.copy2(base, dst_content)
            if index_file:
                import_index = index_file
                tmp_index = ""
                if any(ord(c) > 127 for c in index_file):
                    tmp_index = os.path.join(tempfile.gettempdir(), "tf_rvc_index_%d.index" % os.getpid())
                    shutil.copy2(index_file, tmp_index)
                    import_index = tmp_index
                try:
                    run([py, "-X", "utf8", "-B", tool, import_index, target, "--sampling", "kmeans", "--json"], src, env, "导出 features.f32")
                finally:
                    if tmp_index and os.path.isfile(tmp_index):
                        try:
                            os.remove(tmp_index)
                        except OSError:
                            pass
            if args.mode == "multi":
                import json as _json
                main_voice = os.path.join(target, "voice.onnx")
                main_content = os.path.join(target, "content.onnx")
                main_meta_path = os.path.join(target, "voice.meta.json")
                for sid in sorted(active_names):
                    if sid == export_speaker:
                        continue
                    alt = os.path.join(models, exp + "_s%d" % sid)
                    os.makedirs(alt, exist_ok=True)
                    for srcf, dstf in ((main_voice, os.path.join(alt, "voice.onnx")), (main_content, os.path.join(alt, "content.onnx"))):
                        with tempfile.TemporaryDirectory(dir=alt, prefix=".tf-link-") as work:
                            staged = os.path.join(work, os.path.basename(dstf))
                            try:
                                os.link(srcf, staged)
                            except OSError:
                                shutil.copy2(srcf, staged)
                            os.replace(staged, dstf)
                    if os.path.isfile(main_meta_path):
                        with open(main_meta_path, "r", encoding="utf-8") as mf:
                            meta = _json.load(mf)
                        meta["speakerId"] = sid
                        with tempfile.TemporaryDirectory(dir=alt, prefix=".tf-meta-") as work:
                            staged = os.path.join(work, "voice.meta.json")
                            with open(staged, "x", encoding="utf-8") as mf:
                                _json.dump(meta, mf, ensure_ascii=False, indent=2)
                            os.replace(staged, os.path.join(alt, "voice.meta.json"))
                    alt_idx = ""
                    for cand in index_candidates:
                        if cand.endswith("_spkid%d.index" % sid):
                            alt_idx = cand
                            break
                    if alt_idx:
                        import_index = alt_idx
                        tmp_index = ""
                        if any(ord(c) > 127 for c in alt_idx):
                            tmp_index = os.path.join(tempfile.gettempdir(), "tf_rvc_index_%d_%d.index" % (os.getpid(), sid))
                            shutil.copy2(alt_idx, tmp_index)
                            import_index = tmp_index
                        try:
                            run([py, "-X", "utf8", "-B", tool, import_index, alt, "--sampling", "kmeans", "--json"], src, env, "导出 speaker %d features.f32" % sid)
                        finally:
                            if tmp_index and os.path.isfile(tmp_index):
                                try:
                                    os.remove(tmp_index)
                                except OSError:
                                    pass
        stage("训练完成")
        emit("DONE", "ok")
        log_line("=== 训练完成，用时 %.1f 秒 ===" % (time.time() - t0))
        return 0
    except Exception as e:
        emit("ERROR", str(e))
        log_line("训练失败: " + str(e))
        return 1


if __name__ == "__main__":
    try:
        sys.exit(main())
    except SystemExit:
        raise
    except Exception as exc:
        emit("ERROR", str(exc))
        print("训练失败: " + str(exc), flush=True)
        sys.exit(1)
