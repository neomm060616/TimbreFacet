from pathlib import Path
import sys,shutil,tempfile,os
sys.path.insert(0,str(Path(__file__).resolve().parent))
from import_voice import import_index
source,target=map(Path,sys.argv[1:])
with tempfile.TemporaryDirectory() as t:
    tmp=Path(t)
    shutil.copyfile(source,tmp/'speaker.index')
    if import_index(tmp/'speaker.index',tmp,'uniform',True):raise RuntimeError(source)
    target.parent.mkdir(exist_ok=True)
    for ext in ['meta.json','f32']:
        src=tmp/('features.'+ext)
        if src.exists():shutil.move(src,target.parent/src.name)
