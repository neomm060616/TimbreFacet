# -*- coding: utf-8 -*-
"""Parallel resumable downloader for the RVC base assets (dev helper)."""
import concurrent.futures
import os
import sys
import threading
import time
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, 'webui', 'rvc_webui', 'assets')
BASE = 'https://huggingface.co/lj1995/VoiceConversionWebUI/resolve/main/'
FILES = [
    ('pretrained_v2/f0D40k.pth', 'pretrained_v2/f0D40k.pth', 142875703),
    ('pretrained_v2/f0G48k.pth', 'pretrained_v2/f0G48k.pth', 75465569),
    ('pretrained_v2/f0D48k.pth', 'pretrained_v2/f0D48k.pth', 142875703),
]
LOG = os.path.join(os.path.dirname(ROOT), 'download-rvc-assets.log')
lock = threading.Lock()


def log(msg):
    with lock:
        with open(LOG, 'a', encoding='utf-8') as f:
            f.write(msg + '\n')
        print(msg, flush=True)


def dl_range(url, path, start, end, idx):
    pos = start
    while pos < end:
        if os.path.getsize(path) > end and start == 0 and end == 0:
            pass
        attempt = 0
        while attempt < 25:
            try:
                req = urllib.request.Request(url, headers={'Range': 'bytes=%d-%d' % (pos, end - 1)})
                with urllib.request.urlopen(req, timeout=90) as r:
                    if getattr(r, 'status', 200) != 206:
                        raise RuntimeError('server returned %s for range' % getattr(r, 'status', '?'))
                    with open(path, 'r+b') as f:
                        f.seek(pos)
                        while pos < end:
                            chunk = r.read(512 * 1024)
                            if not chunk:
                                break
                            f.write(chunk)
                            pos += len(chunk)
                if pos < end:
                    attempt += 1
                    log('part%d short %s %d/%d' % (idx, os.path.basename(path), pos, end))
                    time.sleep(1 + attempt)
            except Exception as e:
                attempt += 1
                log('part%d retry %d %s %r' % (idx, attempt, os.path.basename(path), e))
                time.sleep(min(10, 1 + attempt))
        if attempt >= 25:
            raise RuntimeError('part%d failed' % idx)
    return pos


def fetch(remote, rel, total, workers=8):
    url = BASE + remote
    dest = os.path.join(ASSETS, rel)
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    have = os.path.getsize(dest) if os.path.isfile(dest) else 0
    if have > total:
        os.remove(dest)
        have = 0
    if have == total:
        log('OK %s' % remote)
        return True
    # ensure the file exists up to the total length so workers can write in place
    with open(dest, 'ab') as f:
        if have < total:
            f.seek(total - 1)
            f.truncate(total)
    remaining = total - have
    chunk = 8 * 1024 * 1024
    ranges = []
    pos = have
    while pos < total:
        end = min(total, pos + chunk)
        ranges.append((pos, end))
        pos = end
    log('START %s have=%d remaining=%d chunks=%d' % (remote, have, remaining, len(ranges)))
    ok = True
    with concurrent.futures.ThreadPoolExecutor(max_workers=workers) as ex:
        futures = [ex.submit(dl_range, url, dest, a, b, i) for i, (a, b) in enumerate(ranges)]
        for f in concurrent.futures.as_completed(futures):
            try:
                f.result()
            except Exception as e:
                log('FATAL %r' % e)
                ok = False
    if os.path.getsize(dest) == total and ok:
        log('DONE %s' % remote)
        return True
    log('FAILED %s' % remote)
    return False


def main():
    ok = True
    for remote, rel, total in FILES:
        ok = fetch(remote, rel, total) and ok
    log('ALL OK' if ok else 'SOME FAILED')
    return 0 if ok else 1


if __name__ == '__main__':
    sys.exit(main())
