import sys,os,json
from pathlib import Path
root=Path(__file__).resolve().parents[1]
src=root/'webui/rvc_webui'
weights=root/'assets/pymss_weights'
sys.path.insert(0,str(src))
os.environ['weight_pymss_root']=str(weights)
os.environ['PATH']=str(root/'tools/ffmpeg')+os.pathsep+os.environ['PATH']
sys.stdout.reconfigure(encoding='utf8')
sys.stderr.reconfigure(encoding='utf8')
j=json.loads(sys.stdin.buffer.read().decode('utf-8-sig'))
os.chdir(src)
from tools import pymss_webui as api
api.FFMPEG_PATH=root/'tools/ffmpeg/ffmpeg.exe'
spec=api.MODEL_BY_LABEL[j['model']]
if not j['output'].strip():raise ValueError('请选择输出目录')
files=api.collect_input_paths(j.get('batch',''),[]) if j.get('batch') else [j['input']]
if not files or not all(Path(f).is_file() for f in files): raise ValueError('无有效输入')
print(spec.label,len(files),weights/spec.model_file)
def progress(*args,**kwargs):print('progress',args,kwargs,flush=True)
with api.MSSTBatchSeparator(spec,j['format'],j['output'],j['output'],model_dtype=j.get('dtype','auto'),progress_callback=progress) as engine:
    for i,f in enumerate(files):
        print(i+1,'/',len(files),f,flush=True)
        for p in engine.separate_file(f)['outputs']:print(p,flush=True)
