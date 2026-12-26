"""Pictures and the hum of the cold (2026-12-25): frost, a sparkle, breath, ice round the screen, and the sound of a cooling unit.
Run from anywhere, then Tools > Cooling > Build Cooling Unit."""
from pathlib import Path
import wave
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/Cold"
OUT.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(32)


def save(name, rgb, alpha):
    a = np.clip(alpha, 0, 1)
    img = np.dstack([np.clip(rgb, 0, 1), a]) * 255
    Image.fromarray(img.astype(np.uint8), "RGBA").save(OUT / f"{name}.png")


def clouds(w, h, power, seed):
    """Noise that repeats at the edges, 0..1."""
    r = np.random.default_rng(seed)
    f = np.hypot(np.fft.fftfreq(h)[:, None] * h, np.fft.fftfreq(w)[None, :] * w)
    f[0, 0] = 1
    n = np.real(np.fft.ifft2(np.fft.fft2(r.normal(size=(h, w))) / f ** power))
    return (n - n.min()) / (n.max() - n.min())


def feathers(size_w, size_h, starts, scale, wrap):
    """Ice ferns: a stem with side needles that get shorter to the tip."""
    img = Image.new("L", (size_w, size_h), 0)
    d = ImageDraw.Draw(img)

    def line(x0, y0, x1, y1, v, w):
        for ox in ((-size_w, 0, size_w) if wrap else (0,)):
            for oy in ((-size_h, 0, size_h) if wrap else (0,)):
                d.line([x0 + ox, y0 + oy, x1 + ox, y1 + oy], fill=v, width=w)

    for x, y, ang, ln in starts:
        bend = rng.uniform(-0.25, 0.25)
        n = max(4, int(ln / (5 * scale)))
        px, py = x, y
        for i in range(n):
            k = i / n
            a = ang + bend * k
            nx, ny = px + np.cos(a) * ln / n, py + np.sin(a) * ln / n
            v = int(255 * (1 - k * 0.75))
            line(px, py, nx, ny, v, max(1, round(2.4 * scale * (1 - k))))
            for s in (-1, 1):
                b = a + s * 1.05
                m = ln * 0.30 * (1 - k) * rng.uniform(0.5, 1.1)
                line(nx, ny, nx + np.cos(b) * m, ny + np.sin(b) * m, int(v * 0.75), max(1, round(1.3 * scale)))
            px, py = nx, ny
    return np.asarray(img, float) / 255


# Frost for floors and walls (repeats).
N = 1024
f = feathers(N, N, [(rng.uniform(0, N), rng.uniform(0, N), rng.uniform(0, 6.28), rng.uniform(90, 260)) for _ in range(130)], 1.0, True)
c, fine = clouds(N, N, 1.3, 1), clouds(N, N, 0.5, 2)
a = np.clip(0.30 + 0.75 * (c - 0.35) + 0.35 * (fine - 0.5) + 0.55 * f, 0.03, 1)
save("Frost", np.dstack([0.84 + 0.16 * f, 0.93 + 0.07 * f, np.ones((N, N))]), a)

# A twinkle: a soft core with four long rays.
n = 128
y, x = (np.mgrid[0:n, 0:n] - (n - 1) / 2) / (n / 2)
r = np.hypot(x, y)
ray = np.exp(-np.abs(x) * 34) * np.clip(1 - np.abs(y), 0, 1) ** 2.5 + np.exp(-np.abs(y) * 34) * np.clip(1 - np.abs(x), 0, 1) ** 2.5
save("Sparkle", np.ones((n, n, 3)), (np.exp(-r * r * 60) * 1.3 + ray * 0.9 + np.exp(-r * 7) * 0.25) * np.clip((1 - r) * 5, 0, 1))

# Breath: a ragged soft ball.
save("Breath", np.ones((n, n, 3)), np.clip(1 - r, 0, 1) ** 1.3 * (0.35 + 0.9 * clouds(n, n, 1.6, 5)))

# Ice round the screen: clear in the middle, ferns growing in from the edges.
W, H = 1920, 1080
starts = []
for _ in range(430):
    side = rng.integers(4)
    ln = rng.uniform(60, 330) * (1 if rng.random() < 0.6 else 0.6)
    if side < 2:
        starts.append((rng.uniform(0, W), 0 if side == 0 else H, (1 if side == 0 else -1) * (np.pi / 2 + rng.uniform(-0.7, 0.7)), ln * 0.75))
    else:
        starts.append((0 if side == 2 else W, rng.uniform(0, H), (0 if side == 2 else np.pi) + rng.uniform(-0.7, 0.7), ln))
fern = feathers(W, H, starts, 1.4, False)
yy, xx = np.mgrid[0:H, 0:W]
edge = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy))
u, v = xx / W * 2 - 1, yy / H * 2 - 1
corner = np.clip((np.abs(u) ** 3 + np.abs(v) ** 3) - 0.75, 0, 1)
wob = clouds(W, H, 1.5, 9)
rim = np.clip(1 - edge / (55 + 170 * wob + 190 * corner), 0, 1)
glow = np.asarray(Image.fromarray((fern * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(5)), float) / 255
a = np.clip(rim ** 1.6 * 0.95 + fern * np.clip(1.25 - edge / 330, 0, 1) * 0.8 + glow * 0.3 * np.clip(1.2 - edge / 330, 0, 1), 0, 0.95)
shade = np.clip(0.55 * wob + 0.6 * fern + 0.25, 0, 1)
save("ScreenIce", np.dstack([0.62 + 0.38 * shade, 0.82 + 0.18 * shade, 0.95 + 0.05 * shade]), a)

# The hum: 8 s that repeat without a seam (only whole cycles, noise made in the spectrum).
SR, T = 44100, 8
t = np.arange(SR * T) / SR


def tone(hz, amp, ph=0.0):
    return amp * np.sin(2 * np.pi * round(hz * T) / T * t + ph)


def band(lo, hi, amp, seed):
    r = np.random.default_rng(seed)
    fr = np.fft.rfftfreq(len(t), 1 / SR)
    m = np.exp(-((np.log(np.maximum(fr, 1)) - np.log(np.sqrt(lo * hi))) / (np.log(hi / lo) / 2)) ** 2)
    s = np.fft.irfft(m * np.exp(1j * r.uniform(0, 6.283, len(fr))), len(t))
    return amp * s / np.abs(s).max()


hum = tone(60, .42) + tone(120, .5, 1) + tone(180, .16, 2) + tone(240, .2, .4) + tone(360, .07, 2.2) + tone(119.25, .18) + tone(47.5, .16, .7)
fan = band(90, 420, .55, 3) * (1 + 0.28 * np.sin(2 * np.pi * 11 * t)) + band(500, 2400, .16, 4) * (1 + 0.2 * np.sin(2 * np.pi * 11 * t + 1))
rattle = band(900, 1700, .05, 6) * np.clip(np.sin(2 * np.pi * 0.375 * t), 0, 1) ** 3
s = np.tanh((hum + fan + rattle) * 0.9)
s = (s / np.abs(s).max() * 0.8 * 32767).astype(np.int16)
with wave.open(str(OUT / "CoolingHum.wav"), "wb") as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(s.tobytes())
print("seam", abs(int(s[0]) - int(s[-1])), "saved", OUT)
