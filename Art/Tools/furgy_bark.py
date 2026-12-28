"""Furgy's voice (2026-12-27), synthesised: python Art/Tools/furgy_bark.py [outdir]"""
import sys, wave, numpy as np
OUT = sys.argv[1] if len(sys.argv) > 1 else "Assets/_Project/Resources/Campaign/Look"; R = 44100
def save(n, x):
    x = np.concatenate([x, np.zeros(R // 20)]); x = x / np.abs(x).max() * .85
    with wave.open(f"{OUT}/{n}.wav", "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype("<i2").tobytes())
def formant(x, f, bw):
    r = np.exp(-np.pi * bw / R); a1, a2 = 2 * r * np.cos(2 * np.pi * f / R), -r * r; y = np.zeros_like(x); p = q = 0.
    for i, v in enumerate(x): s = v + a1 * p + a2 * q; y[i] = s; q, p = p, s
    return y / (np.abs(y).max() + 1e-9)
def voice(dur, pitch, rough, forms, seed, attack=.012, decay=9.):
    r = np.random.default_rng(seed); n = int(dur * R); t = np.arange(n) / R; f = pitch(t / dur) * (1 + rough * .05 * np.interp(t, np.linspace(0, dur, 40), r.normal(0, 1, 40)))
    ph = np.cumsum(f) / R; src = (2 * (ph % 1) - 1) + rough * .55 * r.normal(0, 1, n) * (.4 + .6 * (ph % 1 < .4)); y = sum(g * formant(src, fr, b) for fr, b, g in forms)
    env = np.minimum(1, t / attack) * np.exp(-np.maximum(0, t - dur * .3) * decay) * np.minimum(1, (dur - t) / .03); return np.tanh(y * env * 1.6)
F = [(620, 160, 1.), (1250, 220, .75), (2700, 400, .35)]
for i, (p, d) in enumerate([(430, .21), (395, .25), (470, .18)]): save(f"Bark{i + 1}", voice(d, lambda k, p=p: p * (.72 + .55 * np.sin(np.pi * np.clip(k * 1.25 + .08, 0, 1))), 1., F, i))
a = voice(.16, lambda k: 720 + 420 * k, .35, [(900, 200, 1.), (1900, 300, .6)], 9, decay=5.); b = voice(.2, lambda k: 820 + 520 * np.sin(np.pi * k), .35, [(900, 200, 1.), (1900, 300, .6)], 10, decay=5.)
save("Yip", np.concatenate([a, np.zeros(R // 14), b]))
