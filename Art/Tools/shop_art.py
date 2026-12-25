"""Maintenance shop floor, bay paint, shutter, calendar and sounds (2026-12-24): python Art/Tools/shop_art.py [out folder]
Then in Unity: Tools > Rooms > Build Shop Pieces."""
import os, sys, wave
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "_Project", "Resources", "Maintenance")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(11); R = 44100
def t(s): return np.arange(int(R * s)) / R
def hiss(n, lo, hi):
    f = np.fft.rfft(rng.normal(size=n)); k = np.fft.rfftfreq(n, 1 / R); f[(k < lo) | (k > hi)] = 0; x = np.fft.irfft(f, n); return x / np.abs(x).max()
def wav(name, x, peak=.8):
    x = x / np.abs(x).max() * peak; e = int(R * .008); x[:e] *= np.linspace(0, 1, e); x[-e:] *= np.linspace(1, 0, e)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype("<i2").tobytes())
def ring(q, freqs, decay): return sum(np.sin(2 * np.pi * f * q) * a for f, a in freqs) * np.exp(-q * decay)
# a dry wheel: two rising squeals
q = t(1.1); f = 1150 + 420 * np.sin(q * 5.2) + 60 * np.sin(q * 71); g = np.clip(np.sin(q * 5.7), 0, 1) ** .6
wav("Squeak", (np.sin(2 * np.pi * np.cumsum(f) / R) + .5 * np.sin(4 * np.pi * np.cumsum(f) / R) + .15 * hiss(len(q), 900, 5000)) * g, .45)
# ratchet: fast clicks, then a clank
q = t(1.6); x = np.zeros(len(q))
for i in range(13):
    a = int(R * (.05 + i * .085)); n = int(R * .03); x[a:a + n] += hiss(n, 2200, 9000) * np.exp(-np.linspace(0, 9, n))
a = int(R * 1.25); u = t(.34); x[a:a + len(u)] += ring(u, [(830, .8), (1470, .5), (2310, .3)], 16)
wav("Ratchet", x, .6)
# hammer: three clanks
q = t(1.5); x = np.zeros(len(q))
for s in (.05, .5, .95):
    a = int(R * s); u = t(.45); x[a:a + len(u)] += ring(u, [(620, 1), (1390, .6), (2870, .35)], 13) + hiss(len(u), 1500, 7000) * np.exp(-u * 70) * .8
wav("Hammer", x, .7)

# ── pictures ──
FONT = os.path.join(ROOT, "Assets", "_Project", "Resources", "Resource_Fonts", "Grandstander-Medium.ttf")
def noise(n, cells):
    g = rng.random((cells, cells)); g = np.pad(g, ((0, 1), (0, 1)), mode="wrap")
    k = np.arange(n) * cells / n; i = k.astype(int); f = k - i; f = f * f * (3 - 2 * f)
    a = g[i][:, i] * (1 - f) + g[i][:, i + 1] * f; b = g[i + 1][:, i] * (1 - f) + g[i + 1][:, i + 1] * f
    return a * (1 - f[:, None]) + b * f[:, None]
def save(name, a, mode="RGB"): Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), mode).save(os.path.join(OUT, name + ".png"))
# old concrete with oil on it (seamless; stains wrap round the edges)
n = 1024
a = np.array([126, 124, 118.])[None, None] + ((noise(n, 6) - .5) * 26 + (noise(n, 40) - .5) * 14 + rng.normal(0, 3, (n, n)))[..., None]
oil = Image.new("L", (n, n), 0); d = ImageDraw.Draw(oil)
for _ in range(16):
    x, y, r = rng.uniform(0, n), rng.uniform(0, n), rng.uniform(14, 85)
    for _ in range(7):
        px, py, q = x + rng.normal(0, r * .5), y + rng.normal(0, r * .5), r * rng.uniform(.25, .8)
        for ox in (-n, 0, n):
            for oy in (-n, 0, n): d.ellipse((px + ox - q, py + oy - q, px + ox + q, py + oy + q), fill=int(rng.uniform(110, 205)))
k = np.array(oil.filter(ImageFilter.GaussianBlur(5))).astype(float)[..., None] / 255
a = a * (1 - k * .8) + np.array([30, 27, 24]) * k * .8
for c in (0, n // 2): a[c:c + 3] *= .72; a[:, c:c + 3] *= .72
save("Floor", a)
# the bay: hazard stripes round the edge, a worn wash of paint inside
n = 1024; e = 62; yy, xx = np.mgrid[0:n, 0:n]; edge = np.minimum(np.minimum(xx, yy), np.minimum(n - 1 - xx, n - 1 - yy))
b = np.zeros((n, n, 4)); stripe = ((xx + yy) // 46) % 2 == 0
b[..., :3] = np.where(stripe[..., None], (236, 184, 32), (32, 31, 30)); b[..., 3] = np.where(edge < e, 235, 0)
inside = edge >= e; b[inside, :3] = (58, 92, 120); b[inside, 3] = 62
b[..., 3] *= np.clip(1.5 - np.clip(noise(n, 26) * .6 + noise(n, 90) * .55 - .28, 0, 1) * 1.5, .1, 1)
save("Bay", b, "RGBA")
# roll-up shutter: slats
h, w = 1024, 256; y = np.arange(h) % 64
v = np.where(y < 4, 92, np.where(y < 12, 214, 176 + 14 * np.sin(y / 64 * np.pi))).astype(float)
c = np.repeat(np.repeat(v[:, None], w, 1)[..., None], 3, 2) + rng.normal(0, 2, (h, w, 1)); c *= np.array([.94, .98, 1.0])
c[-150:-20] = np.where((((np.mgrid[0:130, 0:w].sum(0)) // 34) % 2 == 0)[..., None], (232, 180, 30), (36, 35, 34))
save("Shutter", c)
# wall calendar: a forklift, thirty days, crossed off by hand; the lower strip is left free for the next PM
im = Image.new("RGB", (384, 512), (244, 240, 228)); d = ImageDraw.Draw(im); f = lambda z: ImageFont.truetype(FONT, z)
d.rectangle((0, 0, 384, 190), fill=(212, 92, 40)); d.text((192, 26), "FORKS OF THE MONTH", font=f(28), fill=(255, 240, 215), anchor="mm")
d.rectangle((120, 92, 214, 146), fill=(244, 190, 40)); d.line((130, 92, 130, 52, 190, 52, 205, 92), fill=(40, 38, 36), width=7); d.line((226, 46, 226, 156), fill=(40, 38, 36), width=9); d.line((226, 156, 288, 156), fill=(40, 38, 36), width=7)
for x in (142, 200): d.ellipse((x - 17, 136, x + 17, 170), fill=(30, 28, 28)); d.ellipse((x - 6, 147, x + 6, 159), fill=(190, 186, 180))
for i in range(30):
    x, y0 = 20 + i % 7 * 50, 204 + i // 7 * 42; d.rectangle((x, y0, x + 44, y0 + 36), outline=(150, 142, 128), width=2); d.text((x + 6, y0 + 3), str(i + 1), font=f(15), fill=(70, 66, 60))
    if i < 11: d.line((x + 8, y0 + 8, x + 36, y0 + 30), fill=(178, 30, 28), width=3); d.line((x + 36, y0 + 8, x + 8, y0 + 30), fill=(178, 30, 28), width=3)
d.rectangle((0, 424, 384, 512), fill=(250, 246, 200))
im.save(os.path.join(OUT, "Calendar.png"))
