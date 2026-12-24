"""Build a relocatable Python tree with a private standard library.

usage: python tools/stage_runtime.py <portable-root> [--weights]

- Copies the private base CPython from the venv's pyvenv.cfg `home`.
- Hardlinks (falling back to copy) the venv site-packages into runtime/python.
- With --weights hardlinks assets/pymss_weights (5 ckpt + 4 yaml) into place.
Prints a one-line summary and fails with a non-zero exit code on incomplete input.
"""
from pathlib import Path
import os, sys, shutil

root = Path(__file__).resolve().parents[1]
venv = root / 'webui/rvc_webui/.venv'
portable = Path(sys.argv[1])
dst = portable / 'runtime/python'


def fail(msg):
    print('stage_runtime: ' + msg, file=sys.stderr)
    sys.exit(1)


if not (venv / 'pyvenv.cfg').exists():
    fail('missing venv: ' + str(venv))
cfg_lines = (venv / 'pyvenv.cfg').read_text(encoding='utf-8').splitlines()
if not cfg_lines or '=' not in cfg_lines[0]:
    fail('cannot parse pyvenv.cfg home line')
base = Path(cfg_lines[0].split('=', 1)[1].strip())
if not (base / 'python.exe').exists():
    fail('base CPython home missing: ' + str(base))


def stage(src, output, link=False):
    copied = linked = 0
    for path, dirs, files in os.walk(src):
        dirs[:] = [n for n in dirs if n != '__pycache__']
        folder = output / Path(path).relative_to(src)
        folder.mkdir(parents=True, exist_ok=True)
        for name in files:
            if name.endswith(('.pyc', '.part')) or name in ('pyvenv.cfg', '.lock'):
                continue
            p = Path(path) / name
            q = folder / name
            if q.exists() and not link and p.stat().st_size == q.stat().st_size and p.stat().st_mtime_ns == q.stat().st_mtime_ns:
                copied += 1
                continue
            if q.exists():
                try:
                    if q.samefile(p):
                        continue
                except OSError:
                    pass
                q.unlink()
            if link:
                try:
                    os.link(p, q)
                    linked += 1
                    continue
                except OSError:
                    pass
            shutil.copy2(p, q)
            copied += 1
    return copied, linked


base_copied, _ = stage(base, dst)
venv_copied, venv_linked = stage(venv, dst, link=True)
pth = dst / 'python312._pth'
if not pth.exists():
    pth.write_text('python312.zip\n.\nDLLs\nLib\nLib/site-packages\nimport site\n')
cfg = 'include-system-site-packages = false\nversion = 3.12\n'
if not (dst / 'pyvenv.cfg').exists() or (dst / 'pyvenv.cfg').read_text() != cfg:
    (dst / 'pyvenv.cfg').write_text(cfg)
if not (dst / 'python.exe').exists():
    fail('staged python.exe missing: ' + str(dst))

weights = ''
if '--weights' in sys.argv:
    wsrc = root / 'assets/pymss_weights'
    wdst = portable / 'assets/pymss_weights'
    ckpts = sorted(p.name for p in wsrc.glob('*.ckpt'))
    yamls = sorted(p.name for p in wsrc.glob('*.yaml'))
    if len(ckpts) != 5 or len(yamls) < 4:
        fail('expected 5 ckpt + >=4 yaml in ' + str(wsrc) + ', got ' + str(len(ckpts)) + '/' + str(len(yamls)))
    wc, wl = stage(wsrc, wdst, link=True)
    weights = ' weights_files=%d weights_linked=%d' % (wc, wl)

print('staged %s base_copied=%d venv_files=%d venv_linked=%d%s' % (dst, base_copied, venv_copied + venv_linked, venv_linked, weights))
