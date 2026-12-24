"""Makes the thud sounds and the dust picture for placing things. Run from the project root: python Art/Tools/placement_fx.py"""
import numpy as np
from PIL import Image
from scipy.io import wavfile
from scipy.signal import butter, sosfilt
from scipy.ndimage import gaussian_filter

OUT = "Assets/_Project/Resources/Placement/"
SR = 44100

def band(x, lo, hi):
    if lo is None: s = butter(2, hi, "low", fs=SR, output="sos")
    else: s = butter(2, [lo, hi], "band", fs=SR, output="sos")
    return sosfilt(s, x)

def thud(name, seed, start, end, body, slap, rumble, ring=0.0, length=0.7):
    r = np.random.default_rng(seed)
    t = np.arange(int(SR * length)) / SR
    f = end + (start - end) * np.exp(-t * 28)                       # the pitch falls: that is what reads as weight
    ph = 2 * np.pi * np.cumsum(f) / SR
    tone = np.sin(ph) + 0.35 * np.sin(2 * ph + 0.4) * np.exp(-t * 18)
    x = tone * np.exp(-t / body) * (1 - np.exp(-t * 1500))
    n = r.standard_normal(len(t))
    x += slap * band(n, 500, 3200) * np.exp(-t * 95) * 1.6           # the slap of the first contact
    x += rumble * band(n, None, 260) * np.exp(-t * 13) * 5           # low rumble through the floor
    x += 0.05 * band(n, 900, 4500) * np.exp(-((t - 0.09) / 0.06) ** 2)   # grit scattering
    if ring:
        for k, m in enumerate([410, 655, 1013, 1487, 2210]):
            m *= 1 + 0.03 * r.standard_normal()
            x += ring * np.sin(2 * np.pi * m * t + k) * np.exp(-t * (13 + 6 * k)) / (1 + 0.5 * k)
    d = int(SR * 0.031); wet = np.zeros_like(x)                      # a hint of a big room
    for i, g in enumerate([0.22, 0.13, 0.08]):
        s = d * (i + 1) + 97 * i; wet[s:] += g * x[:-s]
    x = np.tanh(1.7 * (x + band(wet, None, 1800)))
    x *= np.clip((length - t) / 0.08, 0, 1)
    x *= 0.89 / np.abs(x).max()
    wavfile.write(OUT + name + ".wav", SR, (x * 32767).astype(np.int16))

for i in range(3):
    j = 1 + 0.07 * (i - 1)
    thud(f"ThudHeavy{i+1}", 10 + i, 150 * j, 44 * j, 0.17, 0.55, 0.55, length=0.85)
    thud(f"ThudMetal{i+1}", 20 + i, 175 * j, 58 * j, 0.12, 0.6, 0.35, ring=0.13)
    thud(f"ThudLight{i+1}", 30 + i, 230 * j, 84 * j, 0.075, 0.6, 0.2, length=0.45)

# Four different billowy puffs on one sheet, lit a little from above.
S = 256
sheet = np.zeros((S * 2, S * 2, 4), np.float32)
yy, xx = np.mgrid[0:S, 0:S] / (S - 1) * 2 - 1
for k in range(4):
    r = np.random.default_rng(100 + k)
    h = np.zeros((S, S))
    for _ in range(46):
        a, d = r.uniform(0, 2 * np.pi), 0.55 * np.sqrt(r.uniform())
        rad = r.uniform(0.14, 0.32) * (1.15 - 0.5 * d)
        q = 1 - ((xx - d * np.cos(a)) ** 2 + (yy - d * np.sin(a)) ** 2) / rad ** 2
        h = np.maximum(h, np.sqrt(np.clip(q, 0, 1)) * rad)
    h = gaussian_filter(h, 3)
    noise = sum(gaussian_filter(r.standard_normal((S, S)), s) * s * w for s, w in ((14, 1), (6, .6), (3, .35)))
    alpha = np.clip(gaussian_filter(np.clip(h / 0.17, 0, 1), 7) * (0.86 + 0.3 * noise), 0, 1)
    alpha *= np.clip((1 - np.hypot(xx, yy)) / 0.25, 0, 1)
    gy, gx = np.gradient(gaussian_filter(h, 2) * S / 2)
    light = np.clip(0.84 + 0.17 * gy + 0.07 * gx, 0.62, 1)          # image rows run down, so +gy faces up
    y, x = (k // 2) * S, (k % 2) * S
    sheet[y:y+S, x:x+S, :3] = light[..., None]
    sheet[y:y+S, x:x+S, 3] = alpha
Image.fromarray((np.clip(sheet, 0, 1) * 255).astype(np.uint8), "RGBA").save(OUT + "DustPuffs.png")
