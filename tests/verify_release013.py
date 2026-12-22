import os,sys,hashlib,zipfile
from pathlib import Path
root=Path(__file__).resolve().parents[1]
dist=root/'release/0.1.3'
port=dist/'免安装版'
prefix='webui/rvc_webui/'
skip={'.venv','__pycache__','logs','TEMP','.git'}
def digest(f):
    with f:return hashlib.file_digest(f,'sha256').hexdigest()
def manifest(d,exclude):
    out={}
    for parent,dirs,files in os.walk(d):
        if exclude:dirs[:]=[i for i in dirs if i not in skip]
        for n in files:
            if exclude and n.endswith('.pyc'):continue
            p=Path(parent)/n
            out[p.relative_to(d).as_posix()]=digest(p.open('rb'))
    return out
src=manifest(root/prefix,True)
assert len(src)==283 and sum(s.startswith('assets/') for s in src)==10,len(src)
assert src==manifest(port/prefix,False)
print('portable matches upstream 283 including 10 assets')
with zipfile.ZipFile(dist/'TimbreFacet-0.1.3-Windows-x64.zip') as z,zipfile.ZipFile(dist/'TimbreFacet-0.1.3-PythonRuntime-x64.zip') as r:
    assert len(set(z.namelist()))==len(z.namelist())
    assert src=={n[len(prefix):]:digest(z.open(n)) for n in z.namelist() if n.startswith(prefix)}
    runtime=lambda a:{f.filename:(f.CRC,f.file_size) for f in a.infolist() if f.filename.startswith('runtime/')}
    assert runtime(z)==runtime(r) and len(r.namelist())==len(runtime(r))
    print('ZIP source hashes equal; runtime entries',len(runtime(r)),'bytes',sum(f.file_size for f in r.infolist()))
    assert z.testzip() is None and r.testzip() is None
    for n in z.namelist():
        if n.startswith((prefix,'runtime/')):continue
        assert digest(z.open(n))==digest((port/n).open('rb')),n
    print('ZIP all CRC and non-runtime payload SHA256 pass',len(z.namelist()))
for p in sorted([*dist.glob('*.zip'),*dist.glob('安装包/*.exe')]):
    print(p.name,p.stat().st_size,digest(p.open('rb')))
