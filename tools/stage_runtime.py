"""Build a relocatable Python tree with a private standard library."""
from pathlib import Path
import os,sys,shutil
root=Path(__file__).resolve().parents[1]
venv=root/'webui/rvc_webui/.venv'
base=Path((venv/'pyvenv.cfg').read_text().splitlines()[0].split('=',1)[1].strip())
dst=Path(sys.argv[1])/'runtime/python'
def stage(src,output,link=False):
    for path,dirs,files in os.walk(src):
        dirs[:]=[n for n in dirs if n!='__pycache__']
        folder=output/Path(path).relative_to(src)
        folder.mkdir(parents=True,exist_ok=True)
        for name in files:
            if name.endswith(('.pyc','.part')) or name in ['pyvenv.cfg','.lock']:continue
            p=Path(path)/name
            q=folder/name
            if q.exists() and not link and p.stat().st_size==q.stat().st_size and p.stat().st_mtime_ns==q.stat().st_mtime_ns:continue
            if q.exists():
                if q.samefile(p):continue
                q.unlink()
            if link:
                try:os.link(p,q);continue
                except OSError:pass
            shutil.copy2(p,q)
stage(base,dst)
stage(venv,dst,True)
if not (dst/'python312._pth').exists():(dst/'python312._pth').write_text('python312.zip\n.\nDLLs\nLib\nLib/site-packages\nimport site\n')
cfg='include-system-site-packages = false\nversion = 3.12\n'
if not (dst/'pyvenv.cfg').exists() or (dst/'pyvenv.cfg').read_text()!=cfg:(dst/'pyvenv.cfg').write_text(cfg)
if '--weights' in sys.argv:stage(root/'assets/pymss_weights',dst.parents[1]/'assets/pymss_weights',True)
print(dst)
