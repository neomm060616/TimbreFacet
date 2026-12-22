# -*- coding: utf-8 -*-
"""Fetch missing RVC pretrained_v2 assets with huggingface_hub (dev helper)."""
import os
import sys

from huggingface_hub import hf_hub_download

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, 'webui', 'rvc_webui', 'assets')
REPO = 'lj1995/VoiceConversionWebUI'
FILES = [
    ('pretrained_v2/f0D40k.pth', 142875703),
    ('pretrained_v2/f0G48k.pth', 75465569),
    ('pretrained_v2/f0D48k.pth', 142875703),
]

for rel, expected in FILES:
    dest = os.path.join(ASSETS, rel)
    if os.path.isfile(dest) and os.path.getsize(dest) == expected:
        print('OK existing', rel, expected, flush=True)
        continue
    if os.path.isfile(dest):
        print('removing incomplete/suspect', rel, os.path.getsize(dest), flush=True)
        os.remove(dest)
    print('downloading', rel, flush=True)
    p = hf_hub_download(repo_id=REPO, filename=rel, local_dir=ASSETS)
    print('got', p, os.path.getsize(p), flush=True)
print('ALL OK', flush=True)
