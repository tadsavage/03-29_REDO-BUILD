"""Makes the sounds of the living side dock. Run from the project root: python Art/Tools/dock_fx.py"""
import os
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

OUT = "Assets/_Project/Resources/DockMood/"
SR = 44100
os.makedirs(OUT, exist_ok=True)

def save(name, x, peak=0.8):
    n = int(SR * 0.02); x = x.copy(); x[-n:] *= np.linspace(1, 0, n)
    wavfile.write(OUT + name + ".wav", SR, (x / np.abs(x).max() * peak * 32767).astype(np.int16))

def coin(base, seed, length=0.45):
    """A coin rings at frequencies that are not multiples of each other; that is what makes it metal and not a bell."""
    r = np.random.default_rng(seed); t = np.arange(int(SR * length)) / SR
    x = np.zeros_like(t)
    for k, (m, a, d) in enumerate([(1, 1, 13), (1.52, .7, 17), (2.41, .55, 24), (3.17, .3, 34), (4.3, .16, 50)]):
        x += a * np.sin(2 * np.pi * base * m * (1 + 0.004 * r.standard_normal()) * t + r.uniform(0, 6)) * np.exp(-t * d)
    x += 0.5 * r.standard_normal(len(t)) * np.exp(-t * 420)
    return x * (1 - np.exp(-t * 4000))

def mix(parts, length):
    x = np.zeros(int(SR * length))
    for at, g, p in parts:
        i = int(at * SR); n = min(len(p), len(x) - i)
        if n > 0: x[i:i + n] += g * p[:n]
    return x

def bell(f, length=1.2, d=4.5):
    t = np.arange(int(SR * length)) / SR
    return sum(a * np.sin(2 * np.pi * f * m * t) * np.exp(-t * d * k) for m, a, k in ((1, 1, 1), (2, .45, 1.6), (3, .2, 2.4), (4.2, .1, 4))) * (1 - np.exp(-t * 900))

for i, b in enumerate((2350, 2620, 2910, 3180)): save(f"Coin{i+1}", coin(b, i), 0.6)

def pour(length, n, seed):
    r = np.random.default_rng(seed)
    at = np.sort(length * 0.86 * r.beta(1.5, 1.7, n))
    return [(a, r.uniform(.12, .5), coin(r.uniform(2100, 3500), 100 + k, .3)) for k, a in enumerate(at)]

save("Coins", mix(pour(2.2, 60, 5), 2.4), 0.75)
notes = [(k * .085, .8, bell(f, .9, 6)) for k, f in enumerate([523, 659, 784, 1047, 784, 1047, 1319, 1568])]
notes += [(.75, .55, bell(f, 1.8, 2.6)) for f in (1047, 1319, 1568, 2093)]
save("Jackpot", mix(notes + [(a + .3, g * .8, p) for a, g, p in pour(2.6, 90, 6)], 3.2), 0.8)
save("Rainbow", mix([(k * .11, 1 - .05 * k, bell(f, 1.6, 3.2)) for k, f in enumerate([587, 740, 880, 1109, 1175, 1480, 1760])], 2.6), 0.6)

t = np.arange(int(SR * 1.5)) / SR; r = np.random.default_rng(9)
h = sosfilt(butter(2, [2200, 9000], "band", fs=SR, output="sos"), r.standard_normal(len(t)))
save("Hiss", h * (1 - np.exp(-t * 60)) * (np.exp(-t * 3.4) + .12 * np.exp(-t * 1.2)) * (1 + .25 * sosfilt(butter(1, 18, fs=SR, output="sos"), r.standard_normal(len(t))) * 12), 0.55)

t = np.arange(int(SR * .22)) / SR
save("Reel", np.sin(2 * np.pi * 180 * t) * np.exp(-t * 38) + .7 * coin(1500, 40, .22) + .5 * r.standard_normal(len(t)) * np.exp(-t * 160), 0.7)
