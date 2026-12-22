"""Alternate two local models using the packaged native DLL, without recording audio."""
import ctypes as c
from pathlib import Path
import wave, math, time, sys, os
root=Path(__file__).resolve().parents[1]
port=root/'release/0.1.3/免安装版'
models=root/'release/免安装版/models/rvc'
os.add_dll_directory(str(port))
lib=c.CDLL(str(port/'TimbreFacetCore.dll'))
with wave.open(str(root/'build/speech.wav')) as w:
    assert w.getframerate()==48000 and w.getsampwidth()==2 and w.getnchannels()==1
    samples=[s/32768 for s in memoryview(w.readframes(24000)).cast('h')]
f=c.c_float
x=(f*len(samples))(*samples)
out=(f*len(samples))()
mix=(f*7)(0,0,0,0,-60,90,20)
params=(f*7)(0,0,1,1,1,0,1)
controls=(f*29)()
controls[18]=int(sys.argv[2])
controls[26]=50
lib.mixSettings(mix,1)
runtime=str(port/'onnxruntime.dll')
start=time.monotonic()
for i in range(int(sys.argv[1])):
    folder=models/('_qa_test' if i%2==0 else '百灵女声')
    controls[21]=i%2
    assert lib.configureV2(controls,29,None,None)
    assert lib.convertClip(x,len(x),out,params,runtime,str(folder))
    assert lib.clipF0()==i%2 and all(math.isfinite(a) for a in out)
    peak=max(map(abs,out))
    assert peak>1e-5
    print(i+1,round(time.monotonic()-start,2),round(peak,4),flush=True)
