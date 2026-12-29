"""Fart Noises by Mr Savage (his credit, his words). Cuts his four recordings (Audio/Fart_*.m4a) into the clips for the toilets, 2026-12-28.
python Assets/_Project/Audio/Tools/fart_audio.py <folder with the four as .wav> <out folder>   (out: Assets/_Project/Resources/Bathrooms/Farts)
The game plays whatever is in that folder. Clips called Boss... have his voice in them and are only for the boss."""
import os, sys, wave
import numpy as np
SRC, OUT = sys.argv[1:3]; R = 48000

def load(name):
    with wave.open(os.path.join(SRC, "Fart_" + name + ".wav")) as w:
        assert w.getframerate() == R; return np.frombuffer(w.readframes(-1), "<i2").reshape(-1, w.getnchannels()).mean(1) / 32768
T = {n: load(n) for n in ("Chilli", "Loooong", "Reg", "Wooo")}
def band(x, gain):
    k = np.fft.rfftfreq(len(x), 1 / R); return np.fft.irfft(np.fft.rfft(x) * gain(np.maximum(k, 1)), len(x))
def smooth(v, n): c = np.cumsum(np.pad(v, (n, n), "edge")); return (c[2 * n:] - c[:-2 * n])[:len(v)] / (2 * n)

def cut(tape, a, b, speed, top=900., level=.8, fade=.05):
    """seconds a to b; speed under 1 = slower and deeper. level: how much loud and quiet stretches are evened out, slowly, so the flutter stays: without it this is only hiss."""
    x = T[tape][int(a * R):int(b * R)]
    x = np.interp(np.arange(0, len(x) - 1, speed), np.arange(len(x)), x)
    x = band(x, lambda k: 1 / (1 + (38 / k) ** 6) / (1 + (k / top) ** 3) ** .5 * (1 + 1.6 * np.exp(-(np.log2(k / 130)) ** 2 / .9)))   # no rumble of the room, less hiss, more belly
    p = np.percentile(np.abs(x), 97); x = np.clip(x, -1.6 * p, 1.6 * p)                                                                  # the pop of the lips at the start
    e = np.sqrt(smooth(x ** 2, int(.16 * R))) + 1e-9; x = x * (np.maximum(e, e.max() * .08) ** -level)
    x = np.tanh(1.25 * x / np.percentile(np.abs(x), 98))
    n, m = int(.004 * R), min(int(fade * R), len(x) // 3); x[:n] *= np.linspace(0, 1, n); x[-m:] *= np.linspace(1, 0, m) ** 1.5
    return x
def save(name, *parts):
    x = np.concatenate([np.zeros(int(p * R)) if isinstance(p, float) else p for p in parts] + [np.zeros(int(.12 * R))])
    y = x.copy()
    for ms, h in ((9, .22), (17, .15), (31, .09), (53, .05)): d = int(ms * R / 1000); y[d:] += h * x[:-d]                               # the bowl
    y = np.tanh(1.15 * y / np.abs(y).max()) ; y *= .97 / np.abs(y).max()
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((y * 32767).astype("<i2").tobytes())

C, L, G, W = "Chilli", "Loooong", "Reg", "Wooo"
# short
save("Short1", cut(C, 1.13, 1.60, .80)); save("Short2", cut(W, 1.40, 2.18, .82)); save("Short3", cut(C, 1.84, 2.11, .62)); save("Short4", cut(W, 3.81, 4.66, .74))
save("Short5", cut(G, 1.21, 2.05, .85))
# toots: the only ones not slowed much
save("Toot1", cut(C, 4.35, 4.56, 1.05, 1500)); save("Toot2", cut(W, 2.58, 2.82, .95, 1500)); save("Toot3", cut(C, 8.18, 8.36, 1.0, 1500), .10, cut(C, 7.42, 7.65, 1.1, 1500), .12, cut(W, 2.58, 2.82, .85, 1500))
# long
save("Long1", cut(L, .87, 4.85, .80)); save("Long2", cut(G, 2.68, 5.38, .72)); save("Long3", cut(C, 2.40, 3.93, .66)); save("Long4", cut(C, 5.70, 7.30, .70)); save("Long5", cut(G, 1.21, 2.55, .62))
save("Long6", cut(L, 1.90, 4.85, .58))                                                                                                # the bottom of the barrel
# put together
save("Combo1", cut(C, 1.13, 1.60, .85), .12, cut(C, 1.84, 2.11, .8), .10, cut(G, 2.68, 5.38, .78))
save("Combo2", cut(C, 4.35, 4.56, .9), .09, cut(W, 2.58, 2.82, .8), .30, cut(L, .87, 3.30, .68), .22, cut(C, 8.18, 8.36, .75))
save("Combo3", cut(W, 1.40, 2.18, .9), .05, cut(C, 2.40, 3.93, .75))
# as performed: the relief is his own voice, never slowed
save("BossWooo", cut(W, 3.81, 4.66, .88), cut(W, 4.68, 5.95, 1., 4000, .35, .3))
print("ok")
