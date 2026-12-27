"""Sounds, soot and the no smoking sign of the fires (2026-12-26): python Art/Tools/fire_fx.py -> Resources/Fire. Then Tools > Fire > Build Fire Pieces."""
import os, wave
import numpy as np
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "_Project", "Resources", "Fire"); os.makedirs(OUT, exist_ok=True)
FONT = os.path.join(HERE, "..", "..", "Assets", "_Project", "Resources", "Resource_Fonts", "WorkSans-Bold.ttf")
rng = np.random.default_rng(11); R = 44100
def t(s): return np.arange(int(R * s)) / R
def band(n, lo, hi):
    f = np.fft.rfft(rng.normal(size=n)); q = np.fft.rfftfreq(n, 1 / R); f[(q < lo) | (q > hi)] = 0; x = np.fft.irfft(f, n); return x / np.abs(x).max()
def wav(name, x, peak=.7, loop=False):
    x = x / np.abs(x).max() * peak
    if not loop: e = int(R * .01); x[:e] *= np.linspace(0, 1, e); x[-e:] *= np.linspace(1, 0, e)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype("<i2").tobytes())

# crackle: a low roar (band() is periodic, so it loops) and hundreds of small snaps, wrapped round the end
n = R * 6; x = band(n, 40, 260) * .5 + band(n, 300, 1400) * .10 * (1 + .6 * band(n, 0.3, 3))
for _ in range(330):
    k = int(R * rng.uniform(.002, .02)); at = rng.integers(0, n); s = band(k * 4, 900, 9000)[:k] * np.exp(-np.linspace(0, 6, k)) * rng.uniform(.1, 1) ** 2 * .9
    x[(at + np.arange(k)) % n] += s
wav("Crackle", x, .75, True)
# alarm: an old bell with a clapper, 11 strikes a second, two seconds on, half a second off
n = int(R * 2.5); a = np.arange(n) / R; x = np.zeros(n)
for i in range(22):
    k = int(R * .22); u = np.arange(k) / R; at = int(i * R / 11)
    x[(at + np.arange(k)) % n] += sum(g * np.sin(2 * np.pi * f * u) for f, g in ((1180, 1), (2410, .6), (3630, .45), (5170, .25))) * np.exp(-u * 17)
wav("Alarm", x, .6, True)
u = t(2.3); wav("Extinguisher", band(len(u), 700, 9000) * np.minimum(1, u * 14) * np.minimum(1, (2.3 - u) * 4) * (1 + .15 * np.sin(u * 60)), .5)
u = t(2.4); wav("Water", (band(len(u), 250, 3800) + .5 * band(len(u), 60, 260)) * np.minimum(1, u * 5) * np.minimum(1, (2.4 - u) * 3), .45)

# soot: black in the middle of every square's pattern, streaky, tiles
N = 512; g = np.zeros((N, N)); fy = np.fft.fftfreq(N)[:, None] * N; fx = np.fft.fftfreq(N)[None] * N; q = np.hypot(fx, fy)
for lo, hi, w in ((2, 6, .5), (6, 24, .3), (24, 120, .2)):
    f = np.fft.fft2(rng.normal(size=(N, N))); f[(q < lo) | (q > hi)] = 0; b = np.real(np.fft.ifft2(f)); g += b / np.abs(b).max() * w
g = np.clip(.17 + .24 * (g - g.min()) / (g.max() - g.min()), 0, 1)
ash = rng.random((N, N)) > .996; g[ash] = .55
Image.fromarray((np.stack([g, g * .96, g * .92], -1) * 255).astype("uint8")).save(os.path.join(OUT, "Soot.png"))

# the sign: white plate, the ring, a cigarette with smoke, two lines
W, H, K = 512, 640, 2
im = Image.new("RGB", (W * K, H * K), "#f7f5ee"); d = ImageDraw.Draw(im); k = lambda *a: [v * K for v in a]
RED, INK = "#cf2a20", "#1d1d1f"
d.rounded_rectangle(k(10, 10, W - 11, H - 11), 26 * K, outline=RED, width=12 * K)
d.rectangle(k(118, 238, 340, 272), fill="#ffffff", outline=INK, width=5 * K); d.rectangle(k(118, 238, 182, 272), fill="#dd9d4c", outline=INK, width=5 * K); d.rectangle(k(340, 238, 362, 272), fill="#f0741a", outline=INK, width=5 * K)
for x0 in (350, 382):
    pts = [((x0 + 13 * np.sin(v * 5.2)) * K, (222 - v * 100) * K) for v in np.linspace(0, 1, 40)]; d.line(pts, fill="#6b6f76", width=11 * K, joint="curve")
cx, cy, r = 256, 238, 172
d.ellipse(k(cx - r, cy - r, cx + r, cy + r), outline=RED, width=32 * K)
c = r * .7071 - 8; d.line(k(cx - c, cy - c, cx + c, cy + c), fill=RED, width=32 * K)
def text(s, y, size, col):
    f = ImageFont.truetype(FONT, size * K); b = d.textbbox((0, 0), s, font=f); d.text(((W * K - b[2] + b[0]) / 2 - b[0], y * K), s, font=f, fill=col)
text("NO SMOKING", 436, 66, INK); text("Yes, that means YOU.", 528, 36, RED)
im.resize((W, H), Image.LANCZOS).save(os.path.join(OUT, "NoSmoking.png"))

# the flames: Synty's low-poly fire frames made solid (their glow-only version vanishes in a bright building), yellow at the core, red at the tips
src = np.asarray(Image.open(os.path.join(HERE, "..", "..", "Assets", "Synty", "PolygonGeneric", "Textures", "FX", "Fire", "Gen_FireFrames_Grey_01.png")).convert("RGB").resize((2000, 2000), Image.LANCZOS)).astype(float) / 255
top, core = src.max(-1), src[..., 2]
ramp = np.array([[.93, .16, .03], [1, .42, .05], [1, .66, .10], [1, .90, .38]]); u = np.clip(core, 0, 1) * 3; i = np.minimum(u.astype(int), 2); w = (u - i)[..., None]
col = ramp[i] * (1 - w) + ramp[i + 1] * w
Image.fromarray((np.dstack([col, np.clip((top - .22) / .2, 0, 1) * .94]) * 255).astype("uint8")).save(os.path.join(OUT, "FlameFrames.png"))
