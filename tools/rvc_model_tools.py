import sys,os,json,shutil,subprocess,tempfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
SRC=ROOT/'webui/rvc_webui'
def run(j):
    import torch
    sys.path.insert(0,str(SRC))
    os.chdir(SRC)
    from train import process_ckpt as ck
    op,a,name=j['op'],j['a'],j['name']
    if op=='inspect':
        print(ck.show_info(a))
        return
    if not name or Path(name).name!=name or ':' in name or name in ('.','..'): raise ValueError('Invalid name')
    lib=ROOT/'models/rvc'
    dest=lib/(name+'.pth')
    target=lib/name
    if dest.exists() or target.exists(): raise FileExistsError(dest)
    sr,v,f,info=j['sr'],j['version'],int(j['f0']),j['info']
    with tempfile.TemporaryDirectory(dir=lib,prefix='_stage') as tmp:
        os.environ['weight_root']=tmp
        p=Path(tmp)/'result.pth'
        if op=='merge':
            alpha=float(j['alpha'])
            if not 0<=alpha<=1: raise ValueError('alpha')
            for x in (a,j['b']):
                m=torch.load(x,map_location='cpu',weights_only=True)
                if (m.get('sr'),m.get('version','v1'),int(m.get('f0',1)))!=(sr,v,f): raise ValueError('Mismatch sr/version/f0')
            result=ck.merge(a,j['b'],alpha,sr,ck.i18n('是' if f else '否'),info,'result',v)
        elif op=='extract':
            probe=torch.load(a,map_location='cpu',weights_only=True)
            if isinstance(probe,dict) and 'model' in probe: probe=probe['model']
            if isinstance(probe,dict) and isinstance(probe.get('weight'),dict) and 'config' in probe:
                raise ValueError('extract 需要原始训练检查点（如 logs/<实验名>/G_*.pth）；当前文件是已打包的模型 .pth（含 weight/config），请改用 merge/info/inspect')
            result=ck.extract_small_model(a,'result',sr,f,info,v)
        elif op=='info': result=ck.change_info(a,info,p.name)
        else: raise ValueError(op)
        if not p.exists(): raise RuntimeError(result)
        m=torch.load(p,map_location='cpu',weights_only=True)
        if op!='info':
            n=m['weight']['emb_g.weight'].shape[0]
            m['config'][-3]=n
            if not m.get('speaker_info'):
                for x in ([a,j['b']] if op=='merge' else [a]):
                    names=ck.normalize_speaker_info(torch.load(x,map_location='cpu',weights_only=True).get('speaker_info',[]))
                    m['speaker_info']=[i for i in names if int(i['id'])<n]
                    if m['speaker_info']:break
            torch.save(m,p)
        print(m.get('info'),m.get('config'),flush=True)
        if op=='merge':
            out=Path(tmp)/'export'
            out.mkdir()
            if v=='v2': shutil.copyfile(lib/'_base/content.onnx',out/'content.onnx')
            subprocess.run([sys.executable,'-IB',ROOT/'tools/import_voice.py',p,out,'--json'],check=True)
            out.rename(target)
        p.rename(dest)
        print(dest)
if __name__=='__main__':
    sys.stdout.reconfigure(encoding='utf8')
    sys.stderr.reconfigure(encoding='utf8')
    run(json.loads(sys.stdin.buffer.read().decode("utf-8-sig")))
