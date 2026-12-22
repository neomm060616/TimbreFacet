"""Export fixed 605 ms audio -> Hz graphs for TimbreFacetCore."""
from pathlib import Path
import sys
import torch
import torch.nn.functional as F
import numpy as np
import onnxruntime as ort

root = Path(__file__).resolve().parents[1]
rvc = root / "webui/rvc_webui"
sys.path.insert(0, str(rvc))
torch.set_num_threads(4)

class Pitch(torch.nn.Module):
    def __init__(self, name):
        super().__init__()
        self.rm = name == "rmvpe"
        if self.rm:
            from infer.rmvpe import E2E, MelSpectrogram
            self.net = E2E(4, 1, (2, 2))
            self.net.load_state_dict(torch.load(rvc / "assets/rmvpe/rmvpe.pt", map_location="cpu", weights_only=True))
            basis = MelSpectrogram(False, 128, 16000, 1024, 160, None, 30, 8000).mel_basis
        else:
            from torchfcpe import spawn_bundled_infer_model
            runner = spawn_bundled_infer_model(device="cpu")
            self.net = runner.model
            m = runner.wav2mel.mel_extractor
            assert m.n_fft == 1024 and m.hop_length == 160
            basis = m.mel_basis
        self.register_buffer("basis", basis)
        self.register_buffer("win", torch.hann_window(1024))

    def forward(self, x):
        p = 512 if self.rm else 432
        z = torch.stft(F.pad(x, (p,p), mode="reflect"), 1024, 160, window=self.win,
                       center=False, return_complex=False)
        mag = (z.square().sum(-1) + (0 if self.rm else 1e-9)).sqrt()
        mel = (self.basis @ mag).clamp_min(1e-5).log()
        if not self.rm:
            y = self.net(mel.transpose(1,2))
            confidence, peak = y.max(-1, keepdim=True)
            bins = (peak + torch.arange(-4,5)).clamp(0,self.net.out_dims-1)
            w = y.gather(-1,bins)
            table = self.net.cent_table.reshape(1,1,-1).expand_as(y)
            cents = (table.gather(-1,bins)*w).sum(-1)/w.sum(-1).clamp_min(1e-8)
            return torch.where(confidence.squeeze(-1)>0.006,10*2**(cents/1200),0.)
        y = self.net(F.pad(mel, (0,3)))[:, :60]
        bins = torch.arange(360)
        weights = y * ((bins-y.argmax(-1,keepdim=True)).abs() <= 4)
        cents = (weights*(20*bins+1997.37940844)).sum(-1)/weights.sum(-1).clamp_min(1e-8)
        return torch.where(y.amax(-1)>0.03, 10*2**(cents/1200), 0.)

@torch.no_grad()
def export(name):
    net = Pitch(name).eval()
    path = root / "models/rvc/_base" / (name+".onnx")
    temp = path.with_suffix(".pending")
    t = torch.arange(9680)/16000
    torch.onnx.export(net, (0.3*torch.sin(1382*t))[None], str(temp), opset_version=17,
                      input_names=["audio"], output_names=["hz"], dynamo=False)
    session = ort.InferenceSession(str(temp), providers=["CPUExecutionProvider"])
    for freq in (110,220,440):
        audio = (sum(.24/k*torch.sin(2*torch.pi*freq*k*t) for k in range(1,10)))[None]
        pred = session.run(None, {"audio":audio.numpy()})[0]
        print(name, freq, np.median(pred), np.max(abs(pred-net(audio).numpy())))
        assert pred.shape == (1,60) and abs(np.median(pred)-freq)<freq*.04
        np.testing.assert_allclose(pred,net(audio).numpy(),atol=.5,rtol=.005)
    silence = session.run(None, {"audio":np.zeros((1,9680),np.float32)})[0]
    print("silence",silence.min(),silence.max())
    assert np.isfinite(silence).all()
    del session
    temp.replace(path)

for name in sys.argv[1:]:
    export(name)


