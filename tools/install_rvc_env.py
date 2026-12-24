# -*- coding: utf-8 -*-
import os
import subprocess
import sys
import time

SOURCE_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ROOT = os.path.dirname(SOURCE_ROOT)
VENV = os.path.join(SOURCE_ROOT, 'webui', 'rvc_webui', '.venv')
PY = os.path.join(VENV, 'Scripts', 'python.exe')
REQ = os.path.join(SOURCE_ROOT, 'webui', 'rvc_webui', 'requirments_cu128_py312.txt')
LOG = os.path.join(ROOT, 'install-rvc-env.log')
os.makedirs(os.path.dirname(LOG), exist_ok=True)

env = os.environ.copy()
env['UV_CACHE_DIR'] = os.path.join(ROOT, 'uv-cache')


def log(msg):
    with open(LOG, 'a', encoding='utf-8') as f:
        f.write(msg + '\n')
    print(msg, flush=True)


def run(cmd):
    log('$ ' + ' '.join(cmd))
    p = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                       encoding='utf-8', errors='replace', env=env)
    with open(LOG, 'a', encoding='utf-8') as f:
        f.write(p.stdout or '')
    log('exit=%s' % p.returncode)
    return p.returncode


rc = run(['uv', 'pip', 'install', '--python', PY, 'torch==2.7.1+cu128', 'torchaudio==2.7.1+cu128',
          '--index-url', 'https://mirrors.nju.edu.cn/pytorch/whl/cu128',
          '--extra-index-url', 'https://mirrors.pku.edu.cn/pypi/simple',
          '--index-strategy', 'unsafe-best-match'])
if rc != 0:
    sys.exit(rc)
rc = run(['uv', 'pip', 'install', '--python', PY, '-r', REQ,
          '--index-url', 'https://mirrors.pku.edu.cn/pypi/simple'])
if rc != 0:
    sys.exit(rc)
code = ('import torch, torchaudio, gradio, numpy, faiss; '
        'print("torch", torch.__version__, "cuda", torch.cuda.is_available(), '
        '"device", torch.cuda.get_device_name(0) if torch.cuda.is_available() else "", '
        '"gradio", gradio.__version__, "numpy", numpy.__version__)')
sys.exit(run([PY, '-c', code]))
