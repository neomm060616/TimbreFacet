# -*- coding: utf-8 -*-
"""Reproduce upstream RVC single-file inference with the official RVC code.

Run from the dev repo:  python tests/reproduce_rvc_infer.py <model.pth> <in.wav> <out.wav>
The process cwd must be webui/rvc_webui so upstream relative asset paths resolve.
"""
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
UPSTREAM = os.path.join(ROOT, 'webui', 'rvc_webui')
os.chdir(UPSTREAM)
sys.path.insert(0, UPSTREAM)

import numpy as np
import soundfile as sf
import torch

from configs.config import Config
from infer.vc.modules import VC

pth = os.path.abspath(sys.argv[1])
in_wav = os.path.abspath(sys.argv[2])
out_wav = os.path.abspath(sys.argv[3])
os.environ.setdefault('weight_root', os.path.dirname(pth))
os.environ.setdefault('rmvpe_root', os.path.join(UPSTREAM, 'assets', 'rmvpe'))
os.environ.setdefault('outside_index_root', os.path.join(UPSTREAM, 'assets', 'indices'))
os.environ.setdefault('index_root', os.path.join(UPSTREAM, 'logs'))

t0 = time.time()
# upstream Config.arg_parse() parses process arguments on construction.
sys.argv = [sys.argv[0]]
config = Config()
vc = VC(config)
vc.get_vc(os.path.basename(pth))
info, audio = vc.vc_single(0, in_wav, 0, 'rmvpe', '', 0, 0, 0.0, 0.33)
sr, data = audio
print('info=', info)
print('sr=', sr, 'samples=', None if data is None else len(data),
      'peak=', None if data is None else float(np.max(np.abs(data))))
if data is None:
    raise SystemExit(1)
sf.write(out_wav, data.astype(np.float32), int(sr), subtype='PCM_16')
print('wrote', out_wav, 'elapsed=%.1fs' % (time.time() - t0))
