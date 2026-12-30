"""Sounds of the boss in the bathroom (V mode, 2026-12-28): stall door, latch, knock, zip, urinal. All synthesised. Farts = Mr Savage, Assets/_Project/Audio/Tools/fart_audio.py.
python Art/Tools/bathroom_boss_sounds.py -> Assets/_Project/Resources/Bathrooms/. A real recording under the same name replaces one."""
import os, wave
import numpy as np
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Project", "Resources", "Bathrooms")
R = 44100; rng = np.random.default_rng(28)
def t(s): return np.arange(int(R * s)) / R
def hiss(n, lo, hi):
    f = np.fft.rfft(rng.normal(0, 1, n)); q = np.fft.rfftfreq(n, 1 / R)
    f *= np.exp(-np.clip(lo - q, 0, None) / (lo * .3)) * np.exp(-np.clip(q - hi, 0, None) / (hi * .3)); x = np.fft.irfft(f, n); return x / np.abs(x).max()
def bubbles(sec, count, lo, hi, a=.05, b=.16):
    y = np.zeros(int(R * sec))
    for _ in range(count):
        s = rng.uniform(a, b); q = t(s); f = rng.uniform(lo, hi); w = np.sin(2 * np.pi * (f * q + f * 2.2 * q * q)) * np.sin(np.pi * q / s) ** 2
        i = rng.integers(0, len(y) - len(w)); y[i:i + len(w)] += w * rng.uniform(.4, 1)
    return y / max(1, np.abs(y).max())
def wav(name, x, peak=.8):
    n = min(len(x) // 8, 500); x = x.copy(); x[:n] *= np.linspace(0, 1, n); x[-n:] *= np.linspace(1, 0, n); x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype("<i2").tobytes())
def hit(q, at, freqs, fall, noise=.4):
    d = np.clip(q - at, 0, None); on = q >= at
    return on * (sum(np.sin(2 * np.pi * f * d) / (i + 1) for i, f in enumerate(freqs)) * np.exp(-d * fall) + noise * rng.normal(0, 1, len(q)) * np.exp(-d * fall * 5))
# door: a dry hinge (a stick-slip chirp train that slows down), then a slide bolt
q = t(.75); rate = np.interp(q, [0, .3, .75], [30, 52, 24]); ph = np.cumsum(rate) / R % 1; tone = np.interp(q, [0, .4, .75], [620, 880, 560])
wav("StallDoor", np.exp(-ph * 9) * np.sin(2 * np.pi * np.cumsum(tone) / R) * np.interp(q, [0, .08, .6, .75], [0, 1, .6, 0]) + hiss(len(q), 150, 900) * .12, .5)
q = t(.4); wav("StallLatch", hit(q, 0, (170, 410, 990), 28) + .8 * hit(q, .16, (1350, 2300, 3900), 45), .75)
q = t(.95); wav("Knock", sum(hit(q, a, (190, 330, 610), 34, .25) for a in (0, .2, .42)), .8)
q = t(.42); wav("Zip", hiss(len(q), 1800, 7500) * (.35 + .65 * (np.cumsum(np.interp(q, [0, .42], [70, 190])) / R % 1 < .4)) * np.interp(q, [0, .05, .35, .42], [0, 1, .9, 0]), .4)
q = t(.9); wav("Paper", hiss(len(q), 900, 6500) * np.abs(np.sin(q * 15)) ** .6 * np.interp(q, [0, .1, .7, .74, .9], [0, .7, .8, 1, 0]), .4)
q = t(.7); plop = np.zeros(len(q)); d = t(.13); plop[:len(d)] = np.sin(2 * np.pi * (260 * d + 1500 * d * d)) * np.sin(np.pi * d / .13); wav("Plop", plop + .5 * bubbles(.7, 7, 350, 900, .03, .08) * np.exp(-q * 5) + .15 * hiss(len(q), 500, 3000) * np.exp(-q * 14), .8)
q = t(6.5); env = np.interp(q, [0, .25, 4.2, 5.0, 5.15, 5.5, 5.6, 5.95, 6.05, 6.5], [0, 1, .85, .25, .02, .5, .02, .3, .01, 0])
wav("PeeUrinal", (hiss(len(q), 1100, 4800) * .55 + bubbles(6.5, 520, 700, 2100, .015, .05) * .9) * env, .55)
wav("PeeBowl", (hiss(len(q), 500, 2600) * .35 + bubbles(6.5, 520, 320, 950, .025, .07)) * env, .6)
q = t(2.2); wav("UrinalFlush", hit(q, 0, (900, 1700), 50) * .3 + hiss(len(q), 500, 4200) * np.interp(q, [0, .1, 1.1, 2.2], [0, 1, .7, 0]) + .4 * bubbles(2.2, 40, 200, 600) * np.interp(q, [0, 1, 2.2], [0, .6, .5]), .75)
# the door that swings shut by itself: a longer, slower, drier hinge that nearly stops half way (the latch is StallLatch)
q = t(1.4); rate = np.interp(q, [0, .35, .7, 1.0, 1.4], [16, 38, 13, 34, 20]); ph = np.cumsum(rate) / R % 1; tone = np.interp(q, [0, .35, .7, 1.0, 1.4], [520, 760, 500, 840, 600])
wav("StallCreak", np.exp(-ph * 7) * (np.sin(2 * np.pi * np.cumsum(tone) / R) + .4 * np.sin(2 * np.pi * np.cumsum(tone * 2.76) / R)) * np.interp(q, [0, .12, .7, 1.0, 1.25, 1.4], [0, 1, .45, .9, .35, 0]) + hiss(len(q), 150, 900) * .06, .55)
print("ok")
