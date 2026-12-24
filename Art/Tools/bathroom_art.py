"""Bathroom tiles, graffiti, puddle and sounds (2026-12-24): python Art/Tools/bathroom_art.py [out folder]
Then in Unity: Tools > Rooms > Build Bathroom Pieces."""
import os, sys, wave
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "_Project", "Resources", "Bathrooms")
FONT = os.path.join(ROOT, "Assets", "_Project", "Resources", "Resource_Fonts", "Grandstander-Medium.ttf")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)

def noise(n, cells):
    """Seamless soft noise 0..1."""
    g = rng.random((cells, cells)); g = np.pad(g, ((0, 1), (0, 1)), mode="wrap")
    t = np.arange(n) * cells / n; i = t.astype(int); f = t - i; f = f * f * (3 - 2 * f)
    a = g[i][:, i] * (1 - f) + g[i][:, i + 1] * f; b = g[i + 1][:, i] * (1 - f) + g[i + 1][:, i + 1] * f
    return a * (1 - f[:, None]) + b * f[:, None]
def save(name, a): Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name + ".png"))

def tiles(name, across, colour, grout, spread, dirt=0.0, cracked=0, gap=5, brick=False):
    n = 512; a = np.zeros((n, n, 3)) + grout; w = n // across; h = w // 2 if brick else w
    for r in range(n // h):
        for c in range(across):
            x0 = c * w + (w // 2 if brick and r % 2 else 0); col = np.array(colour) + rng.normal(0, spread)
            ys = slice(r * h + gap // 2, (r + 1) * h - gap // 2); xs = np.arange(x0 + gap // 2, x0 + w - gap // 2) % n
            a[ys, xs] = col; a[ys.start:ys.start + 3, xs] = col + 14; a[ys.stop - 3:ys.stop, xs] = col - 16
            if rng.random() < cracked / 100:
                im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)); d = ImageDraw.Draw(im); p = [x0 % n + w * .2, r * h + h * .1]
                for _ in range(4): q = [p[0] + rng.uniform(-w / 5, w / 3), p[1] + h * .22]; d.line(p + q, fill=(58, 55, 48), width=2); p = q
                a = np.array(im).astype(float)
    if dirt:
        k = np.clip(noise(n, 4) * .6 + noise(n, 11) * .4 - .42, 0, 1)[..., None] * 2.4 * dirt
        a = a * (1 - k) + np.array([92, 78, 44]) * k
    save(name, a)
def marble(name, base, vein, across):
    n = 512; f = noise(n, 3) * 5 + noise(n, 8) * 2.2 + noise(n, 20) * .6; v = np.clip(1 - np.abs(np.sin(f * np.pi)) * 7, 0, 1)[..., None]
    a = np.array(base) + (noise(n, 6)[..., None] - .5) * 16; a = a * (1 - v * .7) + np.array(vein) * v * .7
    w = n // across
    for i in range(across): a[i * w:i * w + 3] = (168, 132, 60); a[:, i * w:i * w + 3] = (168, 132, 60)
    save(name, a)
tiles("WallDingy", 5, (146, 148, 132), (76, 72, 58), 7, .75, 14)
tiles("FloorDingy", 4, (112, 110, 100), (54, 50, 42), 8, .9, 16)
tiles("WallModern", 4, (240, 244, 246), (200, 208, 212), 1.5, gap=4, brick=True)
tiles("FloorModern", 2, (206, 212, 216), (166, 174, 180), 1.5, gap=4)
marble("WallExecutive", (30, 34, 40), (150, 140, 112), 1); marble("FloorExecutive", (226, 220, 206), (150, 132, 100), 2)

# ── graffiti: 16 pictures, see-through around them (the first is bottom left) ──
C = 256; sheet = Image.new("RGBA", (C * 4, C * 4), (0, 0, 0, 0)); pens = [(24, 24, 30), (150, 24, 28), (24, 60, 140), (20, 96, 50), (90, 30, 110)]
def words(text, size): 
    def go(d, p):
        f = ImageFont.truetype(FONT, size); d.multiline_text((C / 2, C / 2), text, font=f, fill=p, anchor="mm", align="center", spacing=2)
    return go
def kilroy(d, p): d.line((10, 160, 246, 160), fill=p, width=6); d.arc((78, 70, 178, 200), 180, 360, fill=p, width=6); d.ellipse((108, 118, 118, 130), fill=p); d.ellipse((138, 118, 148, 130), fill=p); d.arc((114, 130, 142, 205), 0, 180, fill=p, width=6); [d.arc((x, 146, x + 14, 180), 0, 360, fill=p, width=5) for x in (30, 48, 194, 212)]
def heart(d, p): d.polygon([(128, 215), (40, 120), (50, 70), (90, 55), (128, 90), (166, 55), (206, 70), (216, 120)], outline=p, width=6); d.text((128, 125), "ME +\nLUNCH", font=ImageFont.truetype(FONT, 34), fill=p, anchor="mm", align="center")
def face(d, p): d.ellipse((50, 50, 206, 206), outline=p, width=7); d.line((85, 95, 115, 110), fill=p, width=7); d.line((171, 95, 141, 110), fill=p, width=7); d.arc((90, 140, 166, 200), 190, 350, fill=p, width=7)
def tally(d, p):
    for k in range(3):
        for i in range(4): d.line((40 + k * 66 + i * 11, 90, 36 + k * 66 + i * 11, 160), fill=p, width=5)
        d.line((30 + k * 66, 150, 82 + k * 66, 100), fill=p, width=5)
    d.text((128, 200), "days no soap", font=ImageFont.truetype(FONT, 32), fill=p, anchor="mm")
def eye(d, p): d.ellipse((60, 40, 196, 176), outline=p, width=7); d.ellipse((100, 80, 156, 136), fill=(190, 20, 20)); d.text((128, 215), "HAL SEES U", font=ImageFont.truetype(FONT, 36), fill=p, anchor="mm")
def bowl(d, p): d.arc((60, 90, 196, 210), 0, 180, fill=p, width=7); d.line((60, 150, 196, 150), fill=p, width=7); d.rectangle((150, 60, 196, 148), outline=p, width=7); [d.arc((70 + i * 26, 90, 90 + i * 26, 135), 60, 300, fill=p, width=4) for i in range(3)]; d.text((128, 30), "RIP", font=ImageFont.truetype(FONT, 40), fill=p, anchor="mm")
art = [words("FOR A GOOD\nTIME CALL\nDEBBIE", 40), kilroy, words("TUG WAS\nHERE\n(4 hours)", 42), heart, words("$15/HR\nTO SIT\nHERE", 48), face, words("WASH UR\nPAWS", 50), eye,
       words("NOT A\nDRILL", 56), tally, words("BOSS\nMAKES A $\nI MAKE A #2", 38), bowl, words("AIM\nBETTER\nKEVIN", 52), words("it burns", 50), words("NO PAPER.\nGOOD LUCK", 40), words("UNION\nNOW?", 58)]
for i, a in enumerate(art):
    cell = Image.new("RGBA", (C, C), (0, 0, 0, 0)); pen = pens[i % 5]; a(ImageDraw.Draw(cell), pen + (235,)); cell = cell.rotate(float(rng.uniform(-10, 10)), resample=Image.BICUBIC, fillcolor=pen + (0,))
    sheet.paste(cell, (i % 4 * C, (3 - i // 4) * C))
g = np.array(sheet); clear = g[..., 3] == 0; g[clear, :3] = (60, 40, 50); Image.fromarray(g).save(os.path.join(OUT, "Graffiti.png"))

k = noise(256, 5) * .6 + noise(256, 14) * .4; a = np.array([74, 50, 20]) + (k[..., None] - .5) * np.array([60, 44, 22]); lumps = noise(256, 24) > .86; a[lumps] = (46, 30, 12); save("Sewage", a)
im = Image.new("RGBA", (64, 160), (70, 46, 18, 0)); d = ImageDraw.Draw(im); d.ellipse((8, 4, 56, 100), fill=(70, 46, 18, 200)); d.ellipse((14, 108, 50, 156), fill=(70, 46, 18, 200))
for y in range(14, 150, 14): d.line((6, y, 58, y + 4), fill=(70, 46, 18, 70), width=3)
im.filter(ImageFilter.GaussianBlur(1)).save(os.path.join(OUT, "Footprint.png"))

# ── sounds ──
R = 44100
def t(s): return np.arange(int(R * s)) / R
def hiss(n, lo, hi):
    f = np.fft.rfft(rng.normal(0, 1, n)); q = np.fft.rfftfreq(n, 1 / R); f *= np.exp(-np.clip(lo - q, 0, None) / (lo * .3)) * np.exp(-np.clip(q - hi, 0, None) / (hi * .3)); x = np.fft.irfft(f, n); return x / np.abs(x).max()
def bubbles(sec, count, lo, hi):
    y = np.zeros(int(R * sec))
    for _ in range(count):
        s = rng.uniform(.05, .16); q = t(s); f = rng.uniform(lo, hi); b = np.sin(2 * np.pi * (f * q + f * 2.2 * q * q)) * np.sin(np.pi * q / s) ** 2; i = rng.integers(0, len(y) - len(b)); y[i:i + len(b)] += b * rng.uniform(.4, 1)
    return y / max(1, np.abs(y).max())
def wav(name, x, peak=.8):
    n = min(len(x) // 8, 900); x = x.copy(); x[:n] *= np.linspace(0, 1, n); x[-n:] *= np.linspace(1, 0, n); x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype("<i2").tobytes())
q = t(3.2); wav("Flush", hiss(len(q), 250, 2600) * np.interp(q, [0, .15, 1.3, 2.2, 3.2], [.1, 1, .8, .3, 0]) + bubbles(3.2, 40, 130, 420) * np.interp(q, [0, 1.2, 2.2, 3.2], [0, .3, .9, .1]))
q = t(4); wav("Water", hiss(len(q), 900, 5200) * (.8 + .2 * np.sin(q * 9)) + bubbles(4, 90, 500, 1300) * .4, .45)
q = t(.38); wav("Squelch", hiss(len(q), 180, 1500) * np.exp(-q * 9) + np.sin(2 * np.pi * (320 * q - 330 * q * q)) * np.exp(-q * 8) * .7)
q = t(1.7); p = (np.sin(q * 11) > 0) * np.abs(np.sin(q * 11)); wav("Plunge", hiss(len(q), 120, 900) * p + bubbles(1.7, 30, 110, 340) * .8)
q = t(2.8); s = np.abs(np.sin(q * 3.4)); wav("Mop", hiss(len(q), 500, 3400) * s ** 1.5, .4)
wav("Clog", bubbles(2.6, 70, 90, 300) * np.linspace(.3, 1, int(R * 2.6)))
print("ok", sorted(os.listdir(OUT)))
