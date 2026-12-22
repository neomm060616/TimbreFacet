from pathlib import Path
import wave
base=Path(__file__).resolve().parents[1]
with wave.open(str(base.parent/'qa_dataset/speech60.wav')) as src:
    assert src.getparams()[:3]==(1,2,48000)
    with wave.open(str(base/'build/speech.wav'),'wb') as dst:
        dst.setparams(src.getparams())
        dst.writeframes(src.readframes(48000*6))
