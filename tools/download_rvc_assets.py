# -*- coding: utf-8 -*-
"""Download the RVC base assets required by the official WebUI/training.

Local development helper: assets are not redistributed with TimbreFacet.
"""
import os
import sys
import time
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, 'webui', 'rvc_webui', 'assets')
BASE = 'https://huggingface.co/lj1995/VoiceConversionWebUI/resolve/main/'
FILES = [
    ('rmvpe.pt', 'rmvpe/rmvpe.pt', 181184272),
    ('pretrained_v2/f0G40k.pth', 'pretrained_v2/f0G40k.pth', 73106273),
    ('pretrained_v2/f0D40k.pth', 'pretrained_v2/f0D40k.pth', 142875703),
    ('pretrained_v2/f0G48k.pth', 'pretrained_v2/f0G48k.pth', 75465569),
    ('pretrained_v2/f0D48k.pth', 'pretrained_v2/f0D48k.pth', 142875703),
]
LOG = os.path.join(os.path.dirname(ROOT), 'download-rvc-assets.log')


def log(msg):
    with open(LOG, 'a', encoding='utf-8') as f:
        f.write(msg + '\n')
    print(msg, flush=True)


def fetch(remote, dest, expected):
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    attempt = 0
    while attempt < 30:
        have = os.path.getsize(dest) if os.path.isfile(dest) else 0
        if have == expected:
            log('OK %s (%d)' % (dest, have))
            return True
        if have > expected:
            log('TRUNCATE oversized %s (%d > %d)' % (dest, have, expected))
            os.remove(dest)
            have = 0
        req = urllib.request.Request(BASE + remote)
        if have:
            req.add_header('Range', 'bytes=%d-' % have)
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                code = getattr(r, 'status', 200)
                if have and code != 206:
                    log('server ignored range for %s (status %s), restart' % (remote, code))
                    mode = 'wb'
                    have = 0
                else:
                    mode = 'ab' if have else 'wb'
                mode = 'wb' if not have else 'ab'
                with open(dest, mode) as f:
                    last = time.time()
                    while True:
                        chunk = r.read(1024 * 1024)
                        if not chunk:
                            break
                        f.write(chunk)
                        have += len(chunk)
                        if time.time() - last > 15:
                            log('%s %d/%d (%.1f%%)' % (remote, have, expected, 100.0 * have / expected))
                            last = time.time()
            if os.path.getsize(dest) == expected:
                log('DONE %s' % remote)
                return True
            log('short %s got=%d expected=%d' % (remote, os.path.getsize(dest), expected))
            attempt += 1
        except Exception as e:
            attempt += 1
            log('retry %d %s: %r' % (attempt, remote, e))
            time.sleep(min(15, 2 + attempt))
    return False


def main():
    # A previous curl run left a partial file in assets/rmvpe.pt.
    stray = os.path.join(ASSETS, 'rmvpe.pt')
    target = os.path.join(ASSETS, 'rmvpe', 'rmvpe.pt')
    if os.path.isfile(stray) and (not os.path.isfile(target) or os.path.getsize(stray) > os.path.getsize(target)):
        os.makedirs(os.path.dirname(target), exist_ok=True)
        os.replace(stray, target)
        log('moved partial rmvpe.pt -> assets/rmvpe/rmvpe.pt')
    ok = True
    for remote, rel, expected in FILES:
        ok = fetch(remote, os.path.join(ASSETS, rel), expected) and ok
    log('ALL OK' if ok else 'SOME FAILED')
    return 0 if ok else 1


if __name__ == '__main__':
    sys.exit(main())
