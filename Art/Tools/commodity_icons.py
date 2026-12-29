"""Pictures for the produce, frozen, meat and luxury items and their vendors: stickers with a white rim, like the grocery ones.
Run:  python Art/Tools/commodity_icons.py [name ...]   then in Unity: Tools > Commodities > Build Items."""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from scipy import ndimage as nd

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', '_Project')
OUT, VEN = (os.path.join(ROOT, 'Resources', 'UI', 'Icons', d) for d in ('Products', 'Vendors'))
FONT = os.path.join(ROOT, 'Resources', 'Resource_Fonts', 'WorkSans-Bold.ttf')
N = 512
Y, X = np.mgrid[0:N, 0:N].astype(np.float32)
RNG = np.random.default_rng(7)
NOISE = {s: (lambda a: (a - a.min()) / (a.max() - a.min()))(nd.gaussian_filter(RNG.random((N, N)), s)) for s in (2, 5, 14)}

def rgb(h): return np.array([(h >> 16) & 255, (h >> 8) & 255, h & 255], np.float32) / 255

# ---- shapes (coordinates 0..100, y down) -> soft masks
def turn(x, y, cx, cy, deg):
    a = math.radians(deg); dx, dy = x - cx, y - cy
    return dx * math.cos(a) + dy * math.sin(a), -dx * math.sin(a) + dy * math.cos(a)
K = N / 100
def E(cx, cy, rx, ry=None, rot=0):
    ry = ry or rx; u, v = turn(X / K, Y / K, cx, cy, rot)
    return np.clip((1 - np.sqrt((u / rx) ** 2 + (v / ry) ** 2)) * min(rx, ry) * K + .5, 0, 1)
def poly(pts, grow=0):
    im = Image.new('L', (N * 2, N * 2)); ImageDraw.Draw(im).polygon([(x * K * 2, y * K * 2) for x, y in pts], fill=255)
    m = np.asarray(im.resize((N, N), Image.LANCZOS), np.float32) / 255
    return soft(m, grow) if grow else m
def soft(m, r):          # rounds the corners
    return np.clip((nd.gaussian_filter(m, r * K) - .5) * r * K * 1.2 + .5, 0, 1)
def RR(cx, cy, w, h, r=3, rot=0):
    u, v = turn(X / K, Y / K, cx, cy, rot); qx, qy = np.abs(u) - w / 2 + r, np.abs(v) - h / 2 + r
    return np.clip(.5 - (np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r) * K, 0, 1)
def S(pts, w, w2=None):  # a stroke, may get thinner
    m = np.zeros((N, N), np.float32); w2 = w if w2 is None else w2; n = len(pts)
    fine = []
    for i in range(n - 1):
        for t in np.linspace(0, 1, 24, endpoint=False): fine.append((pts[i][0] * (1 - t) + pts[i + 1][0] * t, pts[i][1] * (1 - t) + pts[i + 1][1] * t))
    fine.append(pts[-1])
    for i, (x, y) in enumerate(fine): m = np.maximum(m, E(x, y, w + (w2 - w) * i / len(fine)))
    return m
def curve(p0, p1, p2, n=10): return [((1 - t) ** 2 * p0[0] + 2 * t * (1 - t) * p1[0] + t * t * p2[0], (1 - t) ** 2 * p0[1] + 2 * t * (1 - t) * p1[1] + t * t * p2[1]) for t in np.linspace(0, 1, n)]
def minus(a, b): return a * (1 - b)

class Pic:
    def __init__(s): s.c = np.zeros((N, N, 3), np.float32); s.a = np.zeros((N, N), np.float32)
    def put(s, m, col, fat=8, edge=.34, gloss=.35, tex=.07, alpha=1):
        """A shape in one colour, lit from the top left as if it were blown up `fat` units thick."""
        col = rgb(col) if isinstance(col, int) else col
        d = nd.distance_transform_edt(m > .5) / K; t = np.clip(d / max(fat, .1), 0, 1); h = np.sqrt(1 - (1 - t) ** 2) * fat
        h = nd.gaussian_filter(h, 1.6); gy, gx = np.gradient(h * K)
        nz = 1 / np.sqrt(gx * gx + gy * gy + 1); lit = np.clip((gx * .5 + gy * .62 + .62) * nz, 0, 1.2)
        light = .58 + .62 * lit
        c = col[None, None] if col.ndim == 1 else col
        c = c * light[..., None] * (1 + (NOISE[5] - .5) * tex * 2)[..., None]
        shine = np.clip((lit - .93) * 6, 0, 1) * gloss * (t > .15); c = c + shine[..., None] * (1 - c)
        rim = np.clip(1 - d / .9, 0, 1) * edge * 2; c = c * (1 - np.clip(rim, 0, .75))[..., None]
        k = np.clip(m * alpha, 0, 1)
        shadow = np.roll(nd.gaussian_filter(m, 6), (5, 3), (0, 1)) * .3 * s.a * (1 - k); s.c *= (1 - shadow)[..., None]
        s.c = s.c * (1 - k)[..., None] + np.clip(c, 0, 1) * k[..., None]; s.a = np.maximum(s.a, k)
        return s
    def ink(s, m, col, alpha=1):   # flat print on what is there
        col = rgb(col) if isinstance(col, int) else col; k = np.clip(m, 0, 1) * alpha * s.a
        s.c = s.c * (1 - k)[..., None] + col * k[..., None]; return s
    def text(s, t, cx, cy, h, col, wide=90, rot=0):
        f = ImageFont.truetype(FONT, 200); b = f.getbbox(t); im = Image.new('L', (b[2] - b[0] + 8, b[3] - b[1] + 8)); ImageDraw.Draw(im).text((4 - b[0], 4 - b[1]), t, font=f, fill=255)
        k = min(h * K / im.height, wide * K / im.width); im = im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))), Image.LANCZOS)
        if rot: im = im.rotate(rot, expand=True, resample=Image.BICUBIC)
        big = Image.new('L', (N, N)); big.paste(im, (int(cx * K - im.width / 2), int(cy * K - im.height / 2))); return s.ink(np.asarray(big, np.float32) / 255, col)
    def save(s, path):
        solid = s.a > .5; d = nd.distance_transform_edt(~solid)
        ys, xs = np.where(d < 25); size = max(np.ptp(ys), np.ptp(xs)) + 8; cy, cx = (ys.min() + ys.max()) / 2, (xs.min() + xs.max()) / 2
        white, navy = np.clip(15.5 - d, 0, 1), np.clip(21.5 - d, 0, 1)
        c = np.ones((N, N, 3), np.float32) * rgb(0x1C2A4A); c = c * (1 - white)[..., None] + white[..., None]; c = c * (1 - s.a)[..., None] + s.c * s.a[..., None]
        im = Image.fromarray((np.dstack([np.clip(c, 0, 1), navy]) * 255).astype(np.uint8), 'RGBA')
        q = size / 2; im = im.transform((512, 512), Image.EXTENT, (cx - q, cy - q, cx + q, cy + q), Image.BICUBIC).resize((248, 248), Image.LANCZOS)
        o = Image.new('RGBA', (256, 256)); o.paste(im, (4, 4)); o.save(path)

ICONS, VENDORS = {}, {}
def icon(f): ICONS[f.__name__] = f; return f
def vendor(f): VENDORS[f.__name__] = f; return f

# ---- bits used often
def leaf(p, x, y, l, rot, col=0x4F9A35, w=.42):
    a = math.radians(rot); q = lambda t, s: (x + math.cos(a) * l * t - math.sin(a) * l * s, y + math.sin(a) * l * t + math.cos(a) * l * s)
    p.put(poly([q(0, 0), q(.2, w * .7), q(.5, w), q(.8, w * .6), q(1, 0), q(.8, -w * .6), q(.5, -w), q(.2, -w * .7)], .8), col, 3); p.ink(S([q(.05, 0), q(.92, 0)], .5), 0xD5EEB0, .7)
def fruit(p, x, y, r, col, dots=None, squash=1, rot=0, gloss=.4):
    m = E(x, y, r, r * squash, rot); p.put(m, col, r, gloss=gloss)
    if dots: p.ink(m * np.clip((NOISE[2] - .62) * 12, 0, 1), dots, .45)
def bag(p, col, name, band=0xFFFFFF, inkc=0x20304F, rot=0):
    p.put(poly([(24, 14), (76, 14), (79, 30), (77, 60), (80, 88), (20, 88), (23, 60), (21, 30)], 1.6), col, 11, gloss=.55)
    for y in (17.5, 84.5): p.ink(RR(50, y, 54, 1.2, .5), 0x000000, .25)
    p.put(RR(50, 34, 47, 17, 4), band, 2, edge=.15, gloss=0, tex=0); p.text(name, 50, 34, 10, inkc, 42)
def carton(p, front, side, name, inkc=0xFFFFFF, box=(16, 30, 70, 84)):
    x0, y0, x1, y1 = box; d = 13
    p.put(poly([(x0, y0), (x0 + d, y0 - d), (x1 + d, y0 - d), (x1, y0)]), np.clip(rgb(front) * 1.25, 0, 1), .8, gloss=0)
    p.put(poly([(x1, y0), (x1 + d, y0 - d), (x1 + d, y1 - d), (x1, y1)]), side, .8, gloss=0)
    p.put(poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)]), front, .8, gloss=0); p.text(name, (x0 + x1) / 2, y0 + 9, 9, inkc, x1 - x0 - 7)
def jar(p, glass, lid, label=0xF4E9CE, x=50, w=44, top=26, bot=88):
    p.put(RR(x, (top + bot) / 2, w, bot - top, 9), glass, 12, gloss=.8); p.put(RR(x, top - 3, w * .82, 13, 3), lid, 5, gloss=.6)
def bottle(p, glass, x=50, w=26, top=8, shoulder=40, bot=94, neck=9, cap=0xC9A34A, label=0xF4E9CE, name=''):
    m = np.maximum(RR(x, (shoulder + bot) / 2, w, bot - shoulder, 6), RR(x, (top + shoulder) / 2 + 3, neck, shoulder - top + 8, 2)); m = np.maximum(m, poly([(x - neck / 2, shoulder - 11), (x + neck / 2, shoulder - 11), (x + w / 2, shoulder + 6), (x - w / 2, shoulder + 6)]))
    p.put(soft(m, .9), glass, 10, gloss=.8); p.put(RR(x, top + 5, neck + 2, 13, 2), cap, 4, gloss=.7)
    p.put(RR(x, (shoulder + bot) / 2 + 4, w - 1, 24, 1), label, 9, edge=.1, gloss=0); p.text(name, x, (shoulder + bot) / 2 + 4, 7, 0x2A2030, w - 5)
def tray(p, col=0x26282E):
    p.put(RR(50, 56, 90, 62, 8), col, 5); p.put(RR(50, 55, 80, 52, 6), np.clip(rgb(col) * 1.25, 0, 1), 1, edge=.1, gloss=0)
def steak(p, pts, meat, bone=True):
    m = poly(pts, 3); p.put(m, 0xF6E3CF, 6, gloss=.2); i = nd.distance_transform_edt(m > .5) / K; q = np.clip((i - 3.2) * 2, 0, 1); p.put(q, meat, 5, edge=.2, gloss=.35)
    p.ink(q * np.clip((.055 - np.abs(NOISE[14] - .5)) * 26, 0, 1) * np.clip((NOISE[5] - .4) * 6, 0, 1), 0xF8DCD0, .85)

# ---- produce
@icon
def pumpkins(p):
    for dx, w in ((-26, 17), (26, 17), (-14, 19), (14, 19), (0, 17)): p.put(E(50 + dx, 57, w, 32), 0xF07E1A, 15, edge=.22)
    p.put(S([(50, 30), (51, 20), (58, 13)], 4.2, 3.2), 0x7C8B3A, 4); leaf(p, 46, 26, 22, 200)
@icon
def watermelons(p):
    m = E(42, 46, 36, 33, -12); p.put(m, 0x63AC40, 30); u, v = turn(X / K, Y / K, 42, 46, -12)
    for k in range(-3, 4): p.ink(m * np.clip(1.6 - np.abs(u - k * 11 * np.sqrt(np.clip(1 - (v / 34) ** 2, 0, 1)) - (NOISE[5] - .5) * 9) * .7, 0, 1), 0x1F5A24, .85)
    s = E(60, 62, 34) * (turn(X / K, Y / K, 60, 62, -20)[1] > 0); p.put(s, 0x3E8A34, 2)
    p.put(E(60, 62, 30.5) * (turn(X / K, Y / K, 60, 62, -20)[1] > 0), 0xEAF3C8, 1, edge=0, gloss=0); p.put(E(60, 62, 28) * (turn(X / K, Y / K, 60, 62, -20)[1] > 0), 0xEB3E45, 2, edge=.05)
    for x, y in ((50, 74), (58, 80), (68, 78), (76, 68), (63, 70), (72, 60)): p.ink(E(x, y, 1.2, 2.2, 20), 0x2A1A18)
def head(p, dark, mid, pale):
    for r in range(0, 360, 45): a = math.radians(r); p.put(soft(E(50 + 20 * math.cos(a), 54 + 17 * math.sin(a), 21, 17, r), 1), dark, 9, gloss=.1); p.ink(S([(50 + 8 * math.cos(a), 54 + 8 * math.sin(a)), (50 + 36 * math.cos(a), 54 + 30 * math.sin(a))], 1, .4), pale, .8)
    for r in range(20, 380, 72): a = math.radians(r); p.put(E(50 + 9 * math.cos(a), 51 + 8 * math.sin(a), 18, 14, r), mid, 9, gloss=.15); p.ink(S([(50, 51), (50 + 24 * math.cos(a), 51 + 20 * math.sin(a))], 1, .4), pale, .8)
    p.put(E(50, 50, 13, 11), np.clip(rgb(mid) * 1.12, 0, 1), 9, gloss=.2)
@icon
def lettuce(p): head(p, 0x6DB43C, 0x9CD65C, 0xE2F6B4)
@icon
def cabbage(p): head(p, 0x3F8452, 0x7DBB72, 0xD5EFC4)
@icon
def tomatoes(p):
    for x, y, r in ((66, 40, 24), (34, 46, 25), (54, 66, 26)):
        fruit(p, x, y, r, 0xDB2A1C, squash=.9)
        for a in range(0, 360, 72): b = math.radians(a - 90); p.put(S([(x, y - r * .62), (x + 9 * math.cos(b), y - r * .62 + 6 * math.sin(b))], 1.9, .5), 0x3F8A2E, 2)
@icon
def strawberries(p):
    for x, y, s in ((66, 42, 1), (35, 45, 1), (52, 64, 1.1)):
        p.put(poly([(x - 20 * s, y - 14 * s), (x, y - 19 * s), (x + 20 * s, y - 14 * s), (x + 17 * s, y + 6 * s), (x, y + 27 * s), (x - 17 * s, y + 6 * s)], 4), 0xDD1F2D, 15)
        for i in range(-2, 3):
            for j in range(-1, 3): p.ink(E(x + i * 6.5 * s + (j % 2) * 3, y - 4 + j * 7 * s, .9, 1.5) * (abs(i) + max(j, 0) < 4), 0xFFE08A)
        for a in (-160, -125, -90, -55, -20): leaf(p, x, y - 16 * s, 12 * s, a, w=.25)
@icon
def oranges(p):
    fruit(p, 40, 52, 31, 0xFB9420, 0xD66E0C); p.put(E(66, 62, 26), 0xF58A16, 3); p.put(E(66, 62, 23), 0xFFF0CC, 1, edge=0, gloss=0)
    for a in range(0, 360, 45): b = math.radians(a + 12); q = math.radians(a + 45 - 12 + 12); p.put(poly([(66 + 3 * math.cos((b + q) / 2), 62 + 3 * math.sin((b + q) / 2)), (66 + 20 * math.cos(b + .05), 62 + 20 * math.sin(b + .05)), (66 + 21.5 * math.cos((b + q) / 2), 62 + 21.5 * math.sin((b + q) / 2)), (66 + 20 * math.cos(q + .16), 62 + 20 * math.sin(q + .16))], .5), 0xFCA22E, 2, edge=.05)
    leaf(p, 38, 23, 22, -25)
@icon
def red_apples(p):
    for x, y, r in ((66, 48, 25), (38, 57, 28)):
        p.put(np.maximum(E(x - r * .36, y, r * .72, r), E(x + r * .36, y, r * .72, r)), 0xC8232B, r); p.ink(E(x, y - r * .86, r * .4, r * .13), 0x5A0F12, .7)
        p.put(S([(x, y - r * .8), (x + 4, y - r * 1.25)], 1.5), 0x6A4A1E, 2); leaf(p, x + 3, y - r * 1.05, 15, -20)
def citrus(p, col, dots, flesh):
    for x, y in ((64, 40), (36, 50)): p.put(soft(np.maximum(E(x, y, 27, 21, -18), np.maximum(E(x + 24, y - 8, 7), E(x - 24, y + 8, 6))), 1.6), col, 20); p.ink(E(x, y, 26, 20, -18) * np.clip((NOISE[2] - .62) * 12, 0, 1), dots, .4)
    p.put(E(62, 68, 22), col, 3); p.put(E(62, 68, 19.5), 0xFBFAE0, 1, edge=0, gloss=0)
    for a in range(0, 360, 45): b, q = math.radians(a + 5), math.radians(a + 40); p.put(poly([(62 + 2.5 * math.cos((b + q) / 2), 68 + 2.5 * math.sin((b + q) / 2)), (62 + 17 * math.cos(b), 68 + 17 * math.sin(b)), (62 + 18 * math.cos((b + q) / 2), 68 + 18 * math.sin((b + q) / 2)), (62 + 17 * math.cos(q), 68 + 17 * math.sin(q))], .4), flesh, 2, edge=.05)
@icon
def lemons(p): citrus(p, 0xF9DE35, 0xD0A812, 0xFBE96A)
@icon
def limes(p): citrus(p, 0x6DB52F, 0x3E7A17, 0xC2E67A)
@icon
def potatoes(p):
    for x, y, a, b, r in ((62, 38, 29, 20, 15), (34, 56, 27, 20, -20), (64, 66, 27, 19, -8)):
        m = E(x, y, a, b, r); p.put(soft(m, 2), 0xC79A60, 17, gloss=.12); p.ink(m * np.clip((NOISE[2] - .7) * 14, 0, 1), 0x7A5528, .6)
        for i in (-9, 3, 12): p.ink(E(x + i, y + (i % 5) - 3, 2, .9, r), 0x6B4A22, .7)
@icon
def onions(p):
    for x, y, r in ((65, 46, 25), (37, 58, 28)):
        m = soft(np.maximum(E(x, y, r, r * .88), poly([(x - 7, y - r * .7), (x - 2, y - r * 1.35), (x + 2, y - r * 1.35), (x + 7, y - r * .7)])), 1.6); p.put(m, 0xDDA14A, r * .9)
        for k in (-.75, -.4, 0, .4, .75): p.ink(m * np.clip(1 - np.abs(X / K - x - k * r * np.sqrt(np.clip(1 - ((Y / K - y) / r) ** 2, .02, 1))) * 1.2, 0, 1), 0x9C5C1C, .55)
@icon
def carrots(p):
    for x, r in ((32, 14), (68, -14), (50, 0)):
        a = math.radians(r); q = lambda t, s=0: (x + math.sin(-a) * t * .9 + s, 34 + math.cos(a) * t)
        for k in (-20, 0, 20): b = math.radians(-90 + k - r * .6); p.put(S([(x + 1, 32), (x + 1 + 22 * math.cos(b), 32 + 22 * math.sin(b))], 2.2, 3.2), 0x4F9A35, 2.5)
        m = S([q(0), q(56)], 8.5, 1.5); p.put(m, 0xF5811E, 8)
        for t in (9, 20, 30, 40): p.ink(S([q(t, -5), q(t + 1, 1)], .5) * m, 0xB9500A, .7)
@icon
def bananas(p):
    for k, (dx, dy) in enumerate(((18, -10), (9, -3), (0, 5))):
        c = curve((26 + dx, 20 + dy), (26 + dx, 74 + dy), (80 + dx * .4, 76 + dy)); m = S(c[:6], 6, 10); m = np.maximum(m, S(c[5:], 10, 4)); p.put(m, 0xFADB3C, 9); p.ink(m * E(c[-1][0], c[-1][1], 5.5), 0x4A3312); p.ink(S(c[2:-1], .6), 0xC79A16, .7)
    p.put(S([(26, 26), (36, 14), (44, 12)], 4), 0x8A7A22, 4)
@icon
def blueberries(p):
    for x, y in ((50, 28), (31, 38), (69, 38), (42, 50), (60, 51), (24, 58), (77, 58), (50, 70), (34, 72), (67, 72)):
        fruit(p, x, y, 14.5, 0x465AAB, 0x9FB2E2, gloss=.25); p.ink(E(x + 1, y - 4, 5, 4), 0x1D2550); p.ink(E(x + 1, y - 4, 2.6, 2), 0x3B4C94)
    leaf(p, 66, 26, 20, -30)
@icon
def peaches(p):
    for x, y, r in ((64, 44, 26), (38, 57, 29)):
        m = E(x, y, r, r * .96); t = np.clip((X / K - x + r * .5) / (r * 1.4) + (NOISE[14] - .5), 0, 1)[..., None]; p.put(m, rgb(0xFDBB68) * (1 - t) + rgb(0xE85C46) * t, r, gloss=.15)
        p.ink(S(curve((x - 2, y - r * .9), (x - r * .62, y), (x - 1, y + r * .8)), .8, .4), 0xA8382A, .7)
    leaf(p, 40, 29, 24, -30)
@icon
def bell_peppers(p):
    for x, y, c, s in ((66, 46, 0xE8B31E, .92), (36, 54, 0x3F9E35, 1.05), (60, 66, 0xD5281F, .95)):
        for dx in (-10, 10, 0): p.put(E(x + dx * s, y + abs(dx) * -.1, 11.5 * s, 21 * s), c, 11, edge=.2, gloss=.6)
        p.put(S([(x, y - 17 * s), (x + 2, y - 27 * s)], 2.8, 2.2), 0x4C7A2A, 3)
@icon
def cantaloupes(p):
    m = E(42, 48, 33); p.put(m, 0xD9BE84, 30, gloss=.1); net = np.clip((.05 - np.abs(NOISE[5] - .5)) * 40, 0, 1); p.ink(m * net, 0xF7EED2, .85)
    h = E(64, 64, 28, 25, -20); p.put(h, 0xC7AE74, 2); p.put(E(64, 64, 25.5, 22.5, -20), 0xF7A650, 3, edge=.05); p.put(E(64, 64, 12, 8.5, -20), 0xD97E2E, 2, edge=.2, gloss=0)
    for a in range(0, 360, 40): p.put(E(64 + 7.5 * math.cos(math.radians(a)), 64 + 5 * math.sin(math.radians(a)), 2.6, 1.3, a), 0xFBE8B8, 1, edge=.15)

# ---- frozen
@icon
def frozen_pizza(p):
    p.put(E(50, 50, 42), 0xD79A4C, 6); p.put(E(50, 50, 36), 0xC8371E, 1.5, edge=.1); p.put(E(50, 50, 34.5) * np.clip((NOISE[14] - .28) * 9, 0, 1), 0xFBD766, 2, edge=.05)
    for x, y in ((38, 34), (62, 32), (70, 54), (50, 52), (32, 58), (52, 73)): p.put(E(x, y, 7), 0xB72C22, 2.5); p.ink(E(x - 2, y - 1, 1), 0xE88A70)
    for x, y in ((50, 40), (60, 64), (40, 68), (27, 44)): p.put(E(x, y, 3.4, 2, 40), 0x3F8A2E, 1.5)
@icon
def ice_cream(p):
    p.put(poly([(20, 44), (80, 44), (74, 92), (26, 92)], 1.2), 0x7FC4E8, 14); p.put(RR(50, 70, 50, 20, 5), 0xFFFFFF, 1, edge=.1, gloss=0); p.text('VANILLA', 50, 70, 8, 0x24507A, 42)
    for x, y, c in ((34, 33, 0xF9B6C6), (66, 33, 0x8A5A3A), (50, 24, 0xFFF3D2)): p.put(soft(np.maximum(E(x, y, 17), RR(x, y + 11, 33, 9, 4)), 1.2), c, 15, gloss=.3)
    p.put(RR(50, 45, 66, 7, 3), 0x3E8FC4, 3)
@icon
def french_fries(p):
    for i, (x, t, r) in enumerate(((26, 22, -10), (36, 12, -5), (45, 18, 2), (54, 9, -2), (63, 16, 5), (73, 24, 11), (31, 32, -8), (50, 28, 3), (68, 32, 7), (41, 30, -3), (59, 27, 3))): p.put(RR(x, t + 26, 7.5, 52, 1, r), 0xF8CE58, 2.4, gloss=.1)
    p.put(minus(poly([(18, 46), (82, 46), (74, 93), (26, 93)], 1.2), E(50, 42, 27, 11)), 0xD5281F, 5); p.put(E(50, 72, 12), 0xFFFFFF, 1, edge=.1); p.text('F', 50, 72, 13, 0xD5281F)
@icon
def green_peas(p):
    bag(p, 0x4DA344, 'PEAS', inkc=0x24602A)
    for x, y in ((38, 58), (50, 54), (62, 58), (32, 68), (44, 67), (56, 67), (68, 68), (38, 77), (50, 78), (62, 77)): fruit(p, x, y, 6.6, 0x8FD04A)
@icon
def waffles(p):
    for x, y in ((60, 40), (42, 58)):
        m = E(x, y, 33); p.put(m, 0xDC9A44, 7, gloss=.15); g = (np.abs(((X / K - x + 50.2) % 12.5) - 6.25) < 4) & (np.abs(((Y / K - y + 50.2) % 12.5) - 6.25) < 4); p.ink(nd.gaussian_filter(g.astype(np.float32), 1.5) * E(x, y, 28.5), 0x9A5A1C, .75)
    p.put(RR(43, 50, 15, 13, 3, 12), 0xFFE88A, 5)
@icon
def fish_sticks(p):
    for x, y, r in ((50, 30, -16), (50, 47, 10), (48, 63, -6), (54, 78, 12)): m = RR(x, y, 72, 15, 4, r); p.put(m, 0xE09A3C, 6, gloss=.1); p.ink(m * np.clip((NOISE[2] - .58) * 10, 0, 1), 0x9C5614, .55)
@icon
def chicken_nuggets(p):
    for x, y, a, b, r in ((50, 28, 19, 14, 10), (28, 46, 18, 14, -30), (72, 46, 18, 14, 35), (50, 53, 18, 15, 0), (34, 73, 19, 14, 15), (67, 74, 19, 14, -15)): m = soft(np.maximum(E(x, y, a, b, r), E(x + 7, y - 4, 11)), 1.5); p.put(m, 0xE4A348, 11, gloss=.08); p.ink(m * np.clip((NOISE[2] - .6) * 10, 0, 1), 0xA25F18, .6)
@icon
def popsicles(p):
    for x, r, c in ((27, -12, 0xE8323C), (73, 12, 0x3E9BE0), (50, 0, 0xF9A01B)):
        a = math.radians(r); p.put(RR(x - math.sin(a) * 32, 48 + 32 + (4 if r == 0 else 0), 6, 24, 3, r), 0xE6C48A, 3)
        m = np.maximum(RR(x, 46, 24, 44, 5, r), E(x + math.sin(a) * 20, 46 - 20 * math.cos(a), 12)); p.put(m, c, 9, gloss=.6)
        for s in (-4.5, 4.5): p.ink(RR(x + s, 45, 2.4, 32, 1.2, r), 0x000000, .16)
@icon
def burritos(p):
    for x, y, r in ((52, 34, -18), (48, 62, -18)):
        m = RR(x, y, 78, 27, 12, r); p.put(m, 0xEBCB95, 12, gloss=.1); p.ink(m * np.clip((NOISE[5] - .62) * 9, 0, 1), 0xA8743A, .7)
        a = math.radians(r); ex, ey = x + 32 * math.cos(a), y + 32 * math.sin(a); p.put(E(ex, ey, 8, 12.5, r), 0xF5DDB2, 2); p.put(E(ex, ey, 6, 10, r), 0x7A3E1E, 2)
        for dx, dy, c in ((0, -5, 0xD5281F), (1, 3, 0x5DAA3A), (-2, 0, 0xF8CE58), (1, 7, 0xF5F0DC)): p.put(E(ex + dx, ey + dy, 2), c, 1.5)
@icon
def frozen_berries(p):
    bag(p, 0x6A3FA0, 'BERRIES', inkc=0x46246E)
    for x, y, c in ((36, 57, 0xDD1F2D), (50, 55, 0x465AAB), (64, 58, 0x8E1F4F), (31, 71, 0x465AAB), (44, 70, 0x8E1F4F), (58, 70, 0xDD1F2D), (70, 72, 0x465AAB)): fruit(p, x, y, 7.6, c)
    for x, y in ((26, 48), (74, 48), (50, 82)):
        for a in (0, 60, 120): b = math.radians(a); p.ink(S([(x - 5 * math.cos(b), y - 5 * math.sin(b)), (x + 5 * math.cos(b), y + 5 * math.sin(b))], .7), 0xFFFFFF, .9)

# ---- meat
@icon
def ground_beef(p):
    tray(p, 0xE9E9E4)
    for r in range(4):
        for x in range(9): p.put(S([(15 + x * 8.4, 37 + r * 11.5), (19 + x * 8.4, 44 + r * 11.5)], 4.6), 0xC63A34 if (x + r) % 3 else 0xE0776A, 4, edge=.2, gloss=.25)
    p.put(RR(68, 72, 30, 15, 2), 0xFFFFFF, 1, edge=.1, gloss=0); p.text('80/20', 68, 72, 8, 0xB0201C, 25)
@icon
def ribeye_steaks(p): steak(p, [(12, 44), (24, 22), (48, 18), (72, 24), (88, 44), (84, 66), (66, 80), (44, 74), (24, 78), (12, 64)], 0xB92A2C); p.put(E(62, 62, 5, 3.5, 30), 0xF6E3CF, 3); leaf(p, 70, 82, 22, -20, 0x3F7A3A, .2)
@icon
def bacon(p):
    for k, y in enumerate((26, 44, 62, 80)):
        pts = [(8 + t * 84, y + math.sin(t * 13 + k * 1.3) * 4) for t in np.linspace(0, 1, 16)]; m = S(pts, 7.6); p.put(m, 0xF3CDB4, 5, gloss=.25)
        for d, w in ((-3.6, 2.6), (3.2, 2.9)): p.ink(S([(a, b + d) for a, b in pts], w) * m, 0xB5322B, .92)
@icon
def whole_chickens(p):
    p.put(E(50, 52, 36, 29), 0xF3CFA0, 28, gloss=.2); p.put(E(50, 40, 25, 18), 0xF7DAB2, 17, gloss=.2)
    for s in (-1, 1): p.put(S([(50 + s * 22, 66), (50 + s * 33, 80)], 13, 7), 0xF1C693, 12, gloss=.2); p.put(S([(50 + s * 33, 80), (50 + s * 38, 89)], 4, 4.6), 0xFBF0DC, 4); p.put(E(50 + s * 33, 44, 10, 15, s * 30), 0xEFC38E, 9, gloss=.2)
    p.ink(S(curve((50, 28), (52, 40), (50, 56)), .7), 0xB98448, .6)
@icon
def pork_chops(p):
    for dx, dy in ((9, -8), (-5, 7)): steak(p, [(a + dx, b + dy) for a, b in ((22, 30), (44, 20), (68, 28), (78, 48), (70, 68), (54, 72), (44, 84), (32, 84), (30, 66), (20, 52))], 0xE58E86); p.put(S([(36 + dx, 82 + dy), (38 + dx, 60 + dy), (32 + dx, 42 + dy)], 3.6, 2.6), 0xFBF3E2, 3)
@icon
def hot_dogs(p):
    p.put(RR(50, 62, 88, 30, 14, -8), 0xE3A552, 12, gloss=.2); p.put(RR(50, 50, 96, 19, 9.5, -8), 0xC2492A, 9, gloss=.6); p.put(RR(50, 68, 88, 20, 10, -8), 0xEBB463, 9, gloss=.2)
    p.put(S([(12 + t * 76, 53 - t * 10 + (4.6 if i % 2 else -4.6)) for i, t in enumerate(np.linspace(0, 1, 11))], 1.9), 0xF9CF2C, 2)
@icon
def sausage_links(p):
    P = [(20, 26), (48, 22), (76, 30), (80, 54), (54, 58), (26, 56), (22, 80), (50, 84), (78, 80)]
    for a, b in zip(P, P[1:]): p.put(S([a, b], 1.8), 0x9A4A32, 2)
    for x, y, r in ((22, 28, -10), (50, 22, 2), (77, 36, 60), (64, 58, -12), (34, 56, 8), (24, 76, 40), (54, 84, 0), (80, 80, -20)): m = RR(x, y, 28, 14, 7, r); p.put(m, 0xB9593E, 7, gloss=.45); p.ink(m * np.clip((NOISE[2] - .66) * 12, 0, 1), 0x6A2A1C, .6)
@icon
def smoked_ham(p):
    p.put(S([(74, 32), (88, 16)], 5, 5.5), 0xFBF0DC, 5); p.put(soft(np.maximum(E(44, 56, 37, 31, -30), E(66, 38, 17)), 3), 0xA8502C, 28, gloss=.3)
    u, v = turn(X / K, Y / K, 44, 56, 15); m = E(46, 54, 34, 28, -30); g = np.minimum(np.abs((u + 100) % 13 - 6.5), np.abs((v + 100) % 13 - 6.5)); p.ink(m * np.clip(1 - g * 1.4, 0, 1), 0x5E2412, .7)
    p.put(E(27, 66, 17, 21, -30), 0xF8DCC8, 3); p.put(E(27, 66, 14, 18, -30), 0xEE9C93, 3); p.put(E(27, 65, 4), 0xFBF3E2, 2)
@icon
def baby_back_ribs(p):
    for k in range(7): x = 17 + k * 11; p.put(S([(x, 20 + k), (x + 2, 84 - k)], 3.4), 0xFBF0DC, 3)
    m = soft(poly([(8, 32), (90, 36), (92, 66), (10, 74)]), 3); p.put(m, 0x9C3820, 9, gloss=.45)
    for k in range(6): x = 22 + k * 11; p.ink(S([(x, 34), (x + 1.5, 70)], 1.5) * m, 0x561509, .6)
    p.ink(m * np.clip((NOISE[5] - .66) * 9, 0, 1), 0x4A1006, .6)

# ---- luxury
@icon
def caviar(p):
    p.put(RR(50, 68, 78, 26, 10), 0xC9A34A, 10, gloss=.7); p.put(E(50, 54, 40, 21), 0xE2C06A, 4, gloss=.7); p.put(E(50, 53, 35, 17), 0x15161C, 2)
    r = np.random.default_rng(3)
    for _ in range(95):
        a, d = r.random() * 6.28, math.sqrt(r.random()); p.put(E(50 + 31 * d * math.cos(a), 51 + 14 * d * math.sin(a), 3), 0x33363F, 3, gloss=.95)
    p.text('CAVIAR', 50, 76, 8, 0x3A2A10, 50)
@icon
def black_truffles(p):
    for x, y, r in ((66, 40, 23), (34, 46, 25)): m = soft(np.maximum(E(x, y, r, r * .9), E(x + 9, y + 7, r * .7)), 2); p.put(m * 1, 0x4A372C, 18, gloss=.1); p.ink(m * np.clip((NOISE[2] - .56) * 9, 0, 1), 0x1A110C, .85)
    m = E(56, 68, 25, 21); p.put(m, 0x2C1E17, 3); q = E(56, 68, 22, 18); p.put(q, 0x7A5C46, 1, edge=.05, gloss=0); p.ink(q * np.clip((.05 - np.abs(NOISE[5] - .5)) * 36, 0, 1), 0xEAD9BE, .9)
@icon
def champagne(p):
    bottle(p, 0x1F4A2E, 38, 30, 4, 42, 95, 11, 0xD9B24A, 0xF3E3B4, 'BRUT'); p.put(RR(38, 25, 13, 20, 2), 0xD9B24A, 5, gloss=.8)
    p.put(S([(76, 66), (76, 88)], 1.3), 0xDCE8EE, 1); p.put(E(76, 90, 12, 3.6), 0xDCE8EE, 2); p.put(RR(76, 48, 17, 42, 8), 0xE8F1F4, 6, gloss=.8); p.put(RR(76, 53, 13.5, 30, 6), 0xF4CF63, 5)
    for x, y in ((74, 60), (78, 52), (75, 45), (79, 64)): p.ink(E(x, y, 1.1), 0xFFFFFF)
@icon
def saffron(p):
    jar(p, 0xF1E3CB, 0xC9A34A, w=48, top=28, bot=90); m = RR(50, 66, 42, 40, 7); p.put(m, 0xC8321A, 4, edge=.2); r = np.random.default_rng(5)
    for _ in range(46): x, y, a = 32 + r.random() * 36, 49 + r.random() * 34, r.random() * 3.14; p.put(S([(x - 7 * math.cos(a), y - 7 * math.sin(a)), (x + 7 * math.cos(a), y + 7 * math.sin(a))], .9, .5) * m, (0xE2441C, 0xF27A1E, 0xA01C10)[int(r.random() * 3)], 1, edge=.15, gloss=.1)
    p.put(RR(50, 62, 34, 14, 2), 0xFBF3DC, 1, edge=.1, gloss=0); p.text('SAFFRON', 50, 62, 6.5, 0x7A1E10, 29)
@icon
def aged_parmesan(p):
    p.put(poly([(10, 50), (70, 24), (92, 44), (92, 72), (32, 84), (10, 74)], 1), 0xC48A38, 3); p.put(poly([(14, 50), (70, 27), (90, 44), (34, 58)], .8), 0xF8E09A, 2, gloss=.1); m = poly([(34, 59), (90, 45), (90, 71), (34, 82)], .8); p.put(m, 0xF3D27A, 2, gloss=.1); p.ink(m * np.clip((NOISE[2] - .66) * 12, 0, 1), 0xD0A046, .7)
    p.text('36 MONTHS', 23, 66, 5, 0x5A3410, 17, -20)
    for x, y, r in ((74, 84, 6), (62, 88, 4.5)): p.put(soft(E(x, y, r, r * .8, 20), 1), 0xF6DA8A, 3)
@icon
def dark_chocolate(p):
    p.put(RR(52, 50, 58, 82, 3, 10), 0x4A2816, 3, gloss=.3)
    for i in range(3):
        for j in range(4): u, v = -18 + i * 18, -29 + j * 19.4; a = math.radians(10); p.put(RR(52 + u * math.cos(a) - v * math.sin(a), 50 + u * math.sin(a) + v * math.cos(a), 15.5, 16.5, 2, 10), 0x5E3520, 3, gloss=.45)
    p.put(poly([(16, 52), (76, 62), (71, 97), (10, 87)]), 0x1D1B2E, 2); p.put(poly([(17, 50), (76.5, 60), (76, 64), (16.3, 54)]), 0xD9B24A, 1.5, gloss=.7); p.text('85%', 43, 75, 13, 0xE8C76A, 40, -10)
@icon
def truffle_oil(p): bottle(p, 0xC99A2A, 42, 32, 8, 40, 95, 11, 0x1D1B22, 0xF4E9CE, 'TRUFFLE'); m = soft(np.maximum(E(75, 78, 15, 13), E(80, 82, 11)), 1.5); p.put(m, 0x4A372C, 12, gloss=.1); p.ink(m * np.clip((NOISE[2] - .56) * 9, 0, 1), 0x1A110C, .8)
@icon
def vintage_balsamic(p): p.put(E(50, 70, 27, 25), 0x34141A, 22, gloss=.8); bottle(p, 0x3A161C, 50, 24, 6, 42, 72, 10, 0xD9B24A, 0x3A161C, ''); p.put(E(50, 72, 17, 14), 0xF4E9CE, 2, edge=.15, gloss=0); p.text('1987', 50, 72, 9, 0x5A1820, 24); p.put(RR(50, 33, 14, 5, 1), 0xB01E2A, 2, gloss=.6)

# ---- vendors: round badges
def badge(p, ring, sky, ground, at=66):
    p.put(E(50, 50, 47), ring, 5, gloss=.5); p.put(E(50, 50, 40), sky, 1, edge=.12, gloss=0, tex=.02)
    if ground is not None: p.put(E(50, 50, 40) * np.clip((Y / K - at + (NOISE[14] - .5) * 7) * 3, 0, 1), ground, 1, edge=.02, gloss=0)
@vendor
def sunny_acres(p):
    badge(p, 0x4F9A35, 0x9ED8F2, 0x7DB648, 60)
    for a in range(0, 360, 30): b = math.radians(a); p.put(S([(50 + 17 * math.cos(b), 42 + 17 * math.sin(b)), (50 + 24 * math.cos(b), 42 + 24 * math.sin(b))], 1.8, .8), 0xF9B81F, 1.5)
    p.put(E(50, 42, 15), 0xFBCB2E, 12)
    c = E(50, 50, 40)
    for k in (-26, -13, 0, 13, 26): p.ink(S([(50 + k * .35, 61), (50 + k * 1.5, 92)], .8, 2.4) * c, 0x4A8428, .85)
@vendor
def orchard_lane(p): badge(p, 0xB5332B, 0xCDEBF6, 0x86BB52, 72); p.put(S([(50, 82), (50, 52)], 5, 3.5), 0x7A4E28, 5); p.put(soft(np.maximum(np.maximum(E(36, 44, 17), E(64, 44, 17)), E(50, 31, 19)), 2), 0x4F9A35, 16, gloss=.1); [p.put(E(x, y, 4.6), 0xD5281F, 4) for x, y in ((36, 46), (50, 30), (63, 41), (50, 49), (39, 33), (64, 54))]
@vendor
def green_gate(p):
    badge(p, 0x2F6E3A, 0xE4F2C6, 0x93C75A, 70)
    for x in (24, 37, 50, 63, 76): p.put(poly([(x - 4.5, 34), (x, 28), (x + 4.5, 34), (x + 4.5, 78), (x - 4.5, 78)]), 0x3F8F4B, 2)
    for y in (44, 66): p.put(RR(50, y, 62, 6, 1), 0x2F7A3C, 2)
    leaf(p, 50, 30, 17, -60); leaf(p, 50, 30, 17, -125)
@vendor
def polar_pantry(p):
    badge(p, 0x2F7FB8, 0xBFE6F8, 0xF4FAFD, 70); [p.put(E(x, 32, 8), 0xF7F8F4, 6, gloss=0) for x in (33, 67)]; [p.put(E(x, 33, 4), 0xF0C3C6, 2, gloss=0) for x in (33, 67)]
    p.put(E(50, 50, 26, 24), 0xFBFBF7, 20, gloss=0, edge=.2); p.put(E(50, 59, 12, 9), 0xEDEFEA, 7, gloss=0, edge=.1); p.ink(E(50, 55, 5, 3.4), 0x20242C); [p.ink(E(x, 46, 2.8), 0x20242C) for x in (40, 60)]; p.ink(S(curve((45, 62), (50, 66), (55, 62)), .8), 0x20242C); p.put(RR(50, 78, 42, 8, 4), 0xD5381F, 3, gloss=.1)
@vendor
def frostline(p):
    badge(p, 0x1F3F73, 0x4E9BD6, None)
    for a in range(0, 360, 60):
        b = math.radians(a - 90); f = lambda r, o=0: (50 + r * math.cos(b + o), 50 + r * math.sin(b + o)); p.put(S([(50, 50), f(33)], 2.4), 0xFFFFFF, 2, edge=.12)
        for r, q in ((16, 24), (24, 31)): [p.put(S([f(r), f(q, s)], 1.7), 0xFFFFFF, 2, edge=.12) for s in (-.33, .33)]
@vendor
def butcher_block(p): badge(p, 0x7E2420, 0xF3E3C6, None); p.put(RR(50, 74, 58, 14, 3), 0xC08A4C, 4, gloss=.1); p.put(RR(42, 42, 44, 26, 3, -18), 0xD5DCE2, 3, gloss=.6); p.put(RR(72, 32, 24, 8, 3, -18), 0x5A3420, 4); p.ink(E(28, 40, 2.4), 0x7E2420); p.ink(poly([(22, 56), (62, 43), (63, 47), (24, 60)]), 0xFFFFFF, .7)
@vendor
def prairie_star(p):
    badge(p, 0x8A5A2C, 0xF6B45A, 0x9C5A2A, 70); p.put(poly([(50 + (26 if i % 2 == 0 else 11) * math.cos(math.radians(-90 + i * 36)), 46 + (26 if i % 2 == 0 else 11) * math.sin(math.radians(-90 + i * 36))) for i in range(10)], .8), 0xB5272A, 7, gloss=.5)
    p.put(soft(np.maximum(E(50, 48, 8, 9), RR(50, 42, 24, 4, 2)), .8), 0xFBF3E2, 4, gloss=0); p.ink(E(47, 46, 1.2), 0x3A1A14); p.ink(E(53, 46, 1.2), 0x3A1A14)
@vendor
def gilded_fork(p):
    badge(p, 0xD0A640, 0x231F33, None); p.put(S([(50, 56), (50, 84)], 3, 3.8), 0xE8C76A, 4, gloss=.8); p.put(soft(E(50, 48, 14, 12), .8), 0xE8C76A, 5, gloss=.8)
    for x in (39, 46.3, 53.7, 61): p.put(RR(x, 32, 3.8, 30, 1.9), 0xE8C76A, 2, gloss=.8)
@vendor
def crown_cellar(p): badge(p, 0x5A1C30, 0xE9D8B4, None); p.put(poly([(24, 60), (20, 32), (36, 46), (50, 24), (64, 46), (80, 32), (76, 60)], .7), 0xE0B53E, 5, gloss=.7); p.put(RR(50, 64, 54, 9, 2), 0xC99A2A, 3, gloss=.6); [p.put(E(x, y, 3.4), c, 3, gloss=.9) for x, y, c in ((20, 31, 0xB5272A), (50, 23, 0x2F7FB8), (80, 31, 0xB5272A), (36, 64, 0x3F8F4B), (50, 64, 0xB5272A), (64, 64, 0x3F8F4B))]

def one(a):
    kind, name = a; p = Pic(); (ICONS if kind == 'sku' else VENDORS)[name](p); p.save(os.path.join(OUT if kind == 'sku' else VEN, f'{kind}_{name}.png')); return name
if __name__ == '__main__':
    from concurrent.futures import ProcessPoolExecutor
    todo = [('sku', n) for n in ICONS] + [('vendor', n) for n in VENDORS]
    if sys.argv[1:]: todo = [t for t in todo if t[1] in sys.argv[1:]]
    with ProcessPoolExecutor(4) as ex: print(len(list(ex.map(one, todo))), 'pictures')
