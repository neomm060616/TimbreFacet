import sys,struct
import numpy as np
def pitch(x,k):
    if k==4:
        import pyworld
        y=x.astype('float64')
        f,t=pyworld.harvest(y,16000,f0_floor=50,f0_ceil=1100,frame_period=10)
        return pyworld.stonemask(y,f,t,16000)[:60]
    import torch,torchcrepe
    device='cuda' if torch.cuda.is_available() else 'cpu'
    with torch.inference_mode():
        f,p=torchcrepe.predict(torch.tensor(x.copy())[None].to(device),16000,160,50,1100,'full',batch_size=128,device=device,return_periodicity=True)
        p=torchcrepe.filter.median(p,3)
        f=torchcrepe.filter.mean(f,3)
        f[p<.1]=0
        return f[0,:60].cpu().numpy()
if __name__=='__main__':
    notify = None
    if len(sys.argv) == 3 and sys.argv[1] == "--notify-event":
        import ctypes
        event = ctypes.c_void_p(int(sys.argv[2]))
        notify = ctypes.WinDLL("kernel32", use_last_error=True).SetEvent
        notify.argtypes = [ctypes.c_void_p]
        notify.restype = ctypes.c_int
    while True:
        raw=sys.stdin.buffer.read(4)
        if not raw: break
        x=np.frombuffer(sys.stdin.buffer.read(9680*4),dtype='<f4')
        f=np.asarray(pitch(x,struct.unpack('<i',raw)[0]),dtype='<f4')
        if f.size!=60 or not np.isfinite(f).all(): raise ValueError('invalid F0')
        sys.stdout.buffer.write(f.tobytes())
        sys.stdout.buffer.flush()
        if notify is not None:
            notify(event)
