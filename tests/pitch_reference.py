import sys,subprocess,struct
from pathlib import Path
import numpy as np,soundfile as sf,torch,onnxruntime as ort
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/'tools'))
from export_pitch import Pitch
x,sr=sf.read(root/'build/speech.wav',dtype='float32')
assert sr==48000
x=x[::3][16000:25680].copy()
for name in ('rmvpe','fcpe','harvest','crepe'):
    if name in ('fcpe','rmvpe'):
        model=Pitch(name).eval()
        with torch.no_grad():ref=model(torch.from_numpy(x)[None]).numpy()[0]
        sess=ort.InferenceSession(str(root/'models/rvc/_base'/(name+'.onnx')),providers=['CPUExecutionProvider'])
        got=sess.run(None,{'audio':x[None]})[0][0]
        del model,sess
    else:
        if name=='harvest':
            import pyworld
            samples=x.astype(float)
            f,t=pyworld.harvest(samples,16000,f0_floor=50,f0_ceil=1100,frame_period=10)
            ref=pyworld.stonemask(samples,f,t,16000)[:60]
        else:
            import torchcrepe
            dev='cuda' if torch.cuda.is_available() else 'cpu'
            f,p=torchcrepe.predict(torch.from_numpy(x)[None].to(dev),16000,160,50,1100,'full',batch_size=128,device=dev,return_periodicity=True)
            ref=torch.where(torchcrepe.filter.median(p,3)<0.1,0,torchcrepe.filter.mean(f,3))[0,:60].cpu().numpy()
        raw=subprocess.check_output([sys.executable,'-IB',root/'tools/f0_worker.py'],input=struct.pack('<i',4 if name=='harvest' else 5)+x.tobytes())
        got=np.frombuffer(raw,dtype='<f4')
    assert got.shape==ref.shape==(60,) and np.isfinite(got).all()
    err=np.abs(got-ref)
    print(name,len(got),'max',err.max(),'mean',err.mean(),'voiced',sum(got>0),flush=True)
