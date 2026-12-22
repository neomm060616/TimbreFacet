# -*- coding: utf-8 -*-
"""Verify the official WebUI lists .pth files from TimbreFacet's shared model root."""
import json
import os
import subprocess
import sys
import time
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
UPSTREAM = os.path.join(ROOT, 'webui', 'rvc_webui')
PY = os.path.join(UPSTREAM, '.venv', 'Scripts', 'python.exe')
MODELS = os.path.join(ROOT, 'release', '免安装版', 'models', 'rvc')
PORT = 7872
LOG = os.path.join(os.path.dirname(ROOT), 'official-webui-shared-weights.log')

env = os.environ.copy()
env['TIMBREFACET_LISTEN_HOST'] = '127.0.0.1'
env['TIMBREFACET_LISTEN_PORT'] = str(PORT)
env['GRADIO_ANALYTICS_ENABLED'] = 'False'
env['weight_root'] = MODELS
env['outside_index_root'] = MODELS

out = open(LOG, 'w', encoding='utf-8', errors='replace')
p = subprocess.Popen([PY, '-B', 'webui.py'], cwd=UPSTREAM, env=env,
                     stdout=out, stderr=subprocess.STDOUT)
ok = False
try:
    t0 = time.time()
    while time.time() - t0 < 180:
        if p.poll() is not None:
            print('webui exited early', p.returncode)
            break
        try:
            with urllib.request.urlopen('http://127.0.0.1:%d/' % PORT, timeout=2) as r:
                if r.status == 200:
                    break
        except Exception:
            time.sleep(1)
    else:
        raise SystemExit('timeout waiting for webui')
    with urllib.request.urlopen('http://127.0.0.1:%d/config' % PORT, timeout=10) as r:
        config = json.loads(r.read().decode('utf-8'))
    blob = json.dumps(config, ensure_ascii=False)
    ok = 'All_Frmvpe.pth' in blob
    print('config components=%d has_shared_weight=%s' % (len(config.get('components', [])), ok))
    if not ok:
        # Show choices containing .pth for diagnosis
        for comp in config.get('components', []):
            s = json.dumps(comp, ensure_ascii=False)
            if '.pth' in s:
                print(s[:400])
finally:
    if p.poll() is None:
        p.terminate()
        try:
            p.wait(timeout=10)
        except subprocess.TimeoutExpired:
            p.kill()
    out.close()
sys.exit(0 if ok else 1)
