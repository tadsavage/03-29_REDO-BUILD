"""Mr Savage's own bathroom recordings (2026-12-29) made into what the game plays: seamless loops, the pee loud on purpose, the sink softer.
python Assets/_Project/Audio/Tools/bathroom_recordings.py      (Audio/peepee.wav, sink_running.wav -> Resources/Bathrooms/PeeLoop.wav, SinkRun.wav)
Zach's humming (Audio/zach_humming.ogg) is used as it is: a copy in Resources/Bathrooms/ZachHum.ogg."""
import os, shutil, wave
import numpy as np
AUDIO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(AUDIO, "..", "Resources", "Bathrooms")

def load(name):
    with wave.open(os.path.join(AUDIO, name)) as w:
        assert w.getsampwidth() == 2
        return np.frombuffer(w.readframes(-1), "<i2").reshape(-1, w.getnchannels()).mean(1) / 32768, w.getframerate()
def db(x): return 10 * np.log10(np.mean(x ** 2) + 1e-12)
def make(src, out, level, lively=-18., fade=.2):
    """level = loudness in dB; lively = how far under its loudest the ends are cut off; fade = how long the end runs into the start."""
    x, r = load(src)
    step = r // 20
    env = np.array([db(x[i:i + step]) for i in range(0, len(x) - step, step)])
    on = np.flatnonzero(env > env.max() + lively)
    x = x[on[0] * step:(on[-1] + 1) * step]
    n = int(fade * r); t = np.linspace(0, np.pi / 2, n)
    y = x[:-n].copy(); y[:n] = x[:n] * np.sin(t) + x[-n:] * np.cos(t)
    gain = 10 ** ((level - db(y)) / 20)
    y = .97 * np.tanh(y * gain / .97)                        # as loud as asked without clipping
    with wave.open(os.path.join(OUT, out), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(r)
        w.writeframes((y * 32767).astype("<i2").tobytes())
    print(out, round(len(y) / r, 2), "s", round(float(db(y)), 1), "dB")

make("peepee.wav", "PeeLoop.wav", -11.)
make("sink_running.wav", "SinkRun.wav", -25., lively=-30.)
shutil.copyfile(os.path.join(AUDIO, "zach_humming.ogg"), os.path.join(OUT, "ZachHum.ogg"))
