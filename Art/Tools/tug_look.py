"""Uncle Tug's warehouse: rust, stains, the faded sign, old roof, cracked asphalt, worn floor (2026-12-27).
python Art/Tools/tug_look.py [outdir]   default: Assets/_Project/Resources/Campaign/Look
Everything is painted from fixed seeds, so a rerun gives the same pictures."""
import sys, os, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
OUT = sys.argv[1] if len(sys.argv) > 1 else "Assets/_Project/Resources/Campaign/Look"
FONT = "Assets/_Project/Resources/Resource_Fonts/WorkSans-Bold.ttf"
os.makedirs(OUT, exist_ok=True)
P = 112          # pixels a metre for the walls
SQ = 1.325

def shade(c, k): return tuple(max(0, min(255, int(v * k))) for v in c)
def mix(a, b, t): return tuple(int(x + (y - x) * t) for x, y in zip(a, b))

def blob(r, cx, cy, w, h, n=11, rough=0.45):
    """A jagged, angular patch."""
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n + r.uniform(-.15, .15); k = r.uniform(1 - rough, 1)
        pts.append((cx + math.cos(a) * w / 2 * k, cy + math.sin(a) * h / 2 * k))
    return pts

class Sheet:
    """Draws with wrap-around left and right, so the picture tiles."""
    def __init__(s, w, h, col): s.im = Image.new("RGB", (w, h), col); s.d = ImageDraw.Draw(s.im); s.w, s.h = w, h
    def poly(s, pts, col):
        for o in (-s.w, 0, s.w): s.d.polygon([(x + o, y) for x, y in pts], fill=col)
    def rect(s, x0, y0, x1, y1, col):
        for o in (-s.w, 0, s.w): s.d.rectangle([x0 + o, y0, x1 + o, y1], fill=col)

def grain(im, seed, amount=5, coarse=9):
    r = np.random.default_rng(seed); a = np.asarray(im).astype(np.float32); h, w = a.shape[:2]
    n = r.normal(0, 1, (h // coarse + 2, w // coarse + 2)); n[:, -2:] = n[:, :2]
    n = np.asarray(Image.fromarray(n.astype(np.float32)).resize((w, h), Image.BICUBIC))
    return Image.fromarray(np.clip(a + (n * amount)[..., None], 0, 255).astype(np.uint8))

METAL = [(116, 138, 152), (108, 130, 146), (124, 146, 158), (101, 122, 138), (118, 137, 147)]
RUST, RUST2, OLD = (174, 88, 54), (138, 66, 44), (132, 118, 100)
CONC = (158, 156, 148)

def metal(s, r, y0, y1, panel, rust=7, scale=1.0):
    x = 0; w = s.w / round(s.w / panel)
    while x < s.w - 1:
        c = shade(r.choice(METAL), r.uniform(.95, 1.04)); s.rect(x, y0, x + w, y1, c)
        yb = r.uniform(y0, y1); s.poly([(x, y0), (x + w, y0), (x + w, yb), (x, yb + r.uniform(-90, 90))], shade(c, r.uniform(1.03, 1.1)))
        x += w
    for _ in range(int(rust * 1.6)):                                   # washed-out brown patches
        cx, cy = r.uniform(0, s.w), r.uniform(y0, y1); s.poly(blob(r, cx, cy, r.uniform(60, 190) * scale, r.uniform(60, 210) * scale, 9), OLD if r.random() < .6 else shade(METAL[3], .9))
    for _ in range(rust):                                              # rust eats along the panels, each one a step higher or lower
        n = r.choice([1, 1, 2, 2, 3]); first = r.randrange(round(s.w / w)); top = r.uniform(y0 - 60, y1 - 160); tall = r.uniform(120, 330) * scale; edge = top + r.uniform(0, 60)
        low = top + tall * r.uniform(.5, 1)
        for i in range(n):
            xa, xb = (first + i) * w, (first + i + 1) * w
            if i == 0: xa += w * r.uniform(0, .5)
            if i == n - 1: xb -= w * r.uniform(0, .5)
            e2, l2 = edge + r.uniform(-50, 50), low + r.uniform(-90, 90) * scale; m = xa + (xb - xa) * r.uniform(.3, .7)
            pts = [(xa, edge), (m, min(edge, e2) - r.uniform(0, 34)), (xb, e2), (xb, l2), (m + r.uniform(4, 18), l2 + r.uniform(-10, 50)), (m, max(low, l2) - r.uniform(20, 90) * scale), (xa + (m - xa) * .5, low + r.uniform(0, 60)), (xa, low)]
            pts = [(px, min(max(py, y0), y1)) for px, py in pts]
            s.poly([(px + 5, min(py + 11, y1)) for px, py in pts], RUST2); s.poly(pts, RUST if r.random() < .75 else mix(RUST, RUST2, .5))
            s.poly(blob(r, (xa + xb) / 2, min(max((edge + low) / 2, y0 + 30), y1 - 30), (xb - xa) * .55, tall * .25, 7), mix(RUST, (206, 124, 82), .55))
            if r.random() < .6:                                        # a run of brown water below it
                q = r.uniform(xa, xb - 12); s.poly([(q, l2 - 20), (q + 12, l2 - 20), (q + 8, min(l2 + r.uniform(60, 200), y1)), (q + 4, min(l2 + r.uniform(60, 200), y1))], mix(METAL[3], OLD, .7))
            edge, low = e2, l2
    x = 0
    while x < s.w - 1:                                                 # the seams go over everything
        s.rect(x - 3, y0, x + 1, y1, (72, 88, 100)); s.rect(x + 2, y0, x + 4, y1, (146, 164, 174)); x += w

def concrete(s, r, y0, y1, chips=True):
    s.rect(0, y0, s.w, y1, CONC)
    for _ in range(s.w // 34): s.poly(blob(r, r.uniform(0, s.w), r.uniform(y0, y1), r.uniform(50, 230), r.uniform(20, 90), 9), shade(CONC, r.uniform(.88, 1.08)))
    for _ in range(s.w // 95):                                         # water marks from the top edge
        x = r.uniform(0, s.w); w = r.uniform(12, 60); h = r.uniform(.3, .95) * (y1 - y0); s.poly([(x, y0), (x + w, y0), (x + w * .8, y0 + h * .7), (x + w * .5, y0 + h), (x + w * .2, y0 + h * .6)], shade(CONC, r.uniform(.72, .84)))
    s.poly([(0, y1), (0, y1 - 30)] + [(x, y1 - r.uniform(14, 46)) for x in range(40, s.w - 20, 60)] + [(s.w, y1 - 30), (s.w, y1)], (122, 116, 98))
    if chips:
        for _ in range(s.w // 260):
            x = r.uniform(0, s.w); s.poly(blob(r, x, y0 + 4, r.uniform(40, 120), r.uniform(30, 80), 8), (126, 122, 114))
    for _ in range(s.w // 300):                                        # cracks
        x, y = r.uniform(60, s.w - 60), y0
        for _ in range(7):
            nx, ny = x + r.uniform(-22, 22), y + (y1 - y0) / 8; s.d.line([x, y, nx, ny], fill=(96, 92, 86), width=3); x, y = nx, ny

def wall(w_m, seed, h_m=9.0, base=2.25, rust=None):
    r = random.Random(seed); w = int(w_m * P); h = int(h_m * P); s = Sheet(w, h, METAL[0]); yb = h - int(base * P)
    metal(s, r, 0, yb, 1.02 * P, rust or int(w_m * .62)); concrete(s, r, yb, h)
    s.rect(0, yb - 7, w, yb - 1, (84, 98, 108)); s.rect(0, yb, w, yb + 4, (186, 184, 176))
    return s

# ── the sides and the back ──
grain(wall(16, 11).im, 1).save(f"{OUT}/TugWall.png")

# ── the front: sign and bricked-up door ──
W = 17 * SQ; f = wall(W, 5, rust=11); r = random.Random(77)
def X(cell): return (cell - 54) * SQ * P          # left edge of a square, 54 = the corner
def Y(m): return f.h - m * P                      # metres above the floor
x0, x1, top = X(55) + 10, X(60) - 24, Y(3.7)      # old dock door
f.d.rectangle([x0 - 22, top - 34, x1 + 22, f.h], fill=(140, 138, 130))
bh, bw = 17, 46
for j, y in enumerate(range(int(top), f.h, bh)):
    for x in range(int(x0) - (bw // 2 if j % 2 else 0), int(x1), bw):
        a, b = max(x, x0), min(x + bw - 3, x1)
        if b - a > 3: f.d.rectangle([a, y, b, y + bh - 3], fill=shade(r.choice([(150, 84, 64), (138, 76, 60), (160, 96, 74), (126, 78, 66)]), r.uniform(.88, 1.1)))
for _ in range(9): f.poly(blob(r, r.uniform(x0 + 20, x1 - 20), r.uniform(top + 20, f.h - 20), r.uniform(30, 90), r.uniform(20, 60), 8), (176, 170, 158))
f.d.rectangle([x0 - 26, top - 40, x1 + 26, top - 12], fill=(112, 108, 102))
sign = Image.new("L", f.im.size, 0); sd = ImageDraw.Draw(sign); cx = (X(55) + X(61)) / 2 - 10
def text(t, y, width):
    size = 20
    while ImageFont.truetype(FONT, size + 2).getlength(t) < width: size += 2
    fo = ImageFont.truetype(FONT, size); sd.text((cx, Y(y)), t, font=fo, fill=255, anchor="mm")
text("TUG DUDLEY", 6.35, 7.2 * P); text("WAREHOUSING", 5.15, 7.0 * P)
wear = np.random.default_rng(3).random((f.h // 5 + 1, f.w // 5 + 1)).astype(np.float32); wear = np.asarray(Image.fromarray(wear).resize(f.im.size, Image.BILINEAR))
big = np.random.default_rng(4).random((f.h // 70 + 2, f.w // 70 + 2)).astype(np.float32); big = np.asarray(Image.fromarray(big).resize(f.im.size, Image.BICUBIC))
a = np.asarray(sign).astype(np.float32) / 255 * np.clip(1.25 - 1.5 * np.clip(big - .45, 0, 1) - .9 * (wear > .80), 0, .9)
rgb = np.asarray(f.im).astype(np.float32); rgb += (np.array([232, 216, 180]) - rgb) * a[..., None]
grain(Image.fromarray(rgb.astype(np.uint8)), 2).save(f"{OUT}/TugFront.png")

# ── inside: old cream paint, short smudged stains from the roof, a scuffed grey skirting ──
def inside_sheet():
    r = random.Random(21); s = Sheet(16 * P // 2, 9 * P // 2, (206, 198, 180)); h = s.h
    for _ in range(60): s.poly(blob(r, r.uniform(0, s.w), r.uniform(0, h), r.uniform(60, 260), r.uniform(50, 180), 9), shade((206, 198, 180), r.uniform(.95, 1.04)))
    stain_a = Image.new("L", (s.w, h), 0); stain_c = Image.new("RGB", (s.w, h), (182, 168, 140))
    da, dc = ImageDraw.Draw(stain_a), ImageDraw.Draw(stain_c)
    top_y = int(h * 0.115)
    for _ in range(18):
        x = r.uniform(0, s.w); w = r.uniform(20, 74); l = r.uniform(.06, .24) * h
        col = shade((182, 168, 140), r.uniform(.92, 1.06)); alpha = r.randint(150, 225)
        for o in (-s.w, 0, s.w):
            # soft upper seepage lobe + slightly fanned, irregular lower smear
            pts = [
                (x + o - w * .12, top_y),
                (x + o + w * 1.12, top_y),
                (x + o + w * r.uniform(.85, 1.18), top_y + l * .52),
                (x + o + w * r.uniform(.62, .95), top_y + l * .88),
                (x + o + w * r.uniform(.35, .65), top_y + l),
                (x + o + w * r.uniform(.05, .38), top_y + l * .85),
                (x + o - w * r.uniform(.05, .20), top_y + l * .48),
            ]
            da.polygon(pts, fill=alpha); dc.polygon(pts, fill=col)
    # Smear vertically & diffuse horizontally so stains look smudged rather than sharp triangles
    stain_a = stain_a.filter(ImageFilter.GaussianBlur(radius=9))
    a_arr = np.asarray(stain_a, dtype=np.float32) / 255.0
    # Soft vertical motion-smear tail & downward fade
    shifted = np.zeros_like(a_arr)
    for dy, wt in ((0, .38), (6, .24), (14, .18), (24, .12), (36, .08)):
        shifted[dy:] += a_arr[:h - dy] * wt
    # Gently taper toward zero well before mid-wall
    yy = np.maximum(0.0, np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None] - 0.115)
    fade = np.clip(1.0 - (yy / 0.28) ** 1.6, 0.0, 1.0)
    mask = Image.fromarray(np.clip(shifted * fade * 255.0, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=3))
    stain_c = stain_c.filter(ImageFilter.GaussianBlur(radius=7))
    s.im = Image.composite(stain_c, s.im, mask); s.d = ImageDraw.Draw(s.im)
    for _ in range(14): s.poly(blob(r, r.uniform(0, s.w), r.uniform(h * .5, h), r.uniform(20, 90), r.uniform(14, 60), 8), (168, 160, 146))
    s.poly([(0, h), (0, h - 60)] + [(x, h - 60 - r.uniform(-5, 7)) for x in range(20, s.w - 10, 30)] + [(s.w, h - 60), (s.w, h)], (134, 134, 128))

    # Hanna-Barbera mid-century gouache watermark mold: crisp rounded tapered-rectangle silhouettes
    # with dry-brush stipple clipped strictly inside (no fuzzy blur, no sharp zig-zag spikes).
    def rounded_taper(cx, y_base, dir_sign, w_top, w_bot, length, radius):
        """Returns points for a 4-corner tapered rectangle (narrower at its far end) with rounded corners."""
        # Clamp corner radius to fit cleanly within the narrower end and length
        r_c = min(radius, w_bot * 0.42, length * 0.35)
        y_far = y_base + dir_sign * length
        # 4 base trapezoid vertices (CCW when dir_sign=1): base-left, base-right, far-right, far-left
        corners = [
            (cx - w_top * 0.5, y_base - dir_sign * 4.0),
            (cx + w_top * 0.5, y_base - dir_sign * 4.0),
            (cx + w_bot * 0.5, y_far),
            (cx - w_bot * 0.5, y_far),
        ]
        # Round only the two outer far corners (and soften the mid transition) for crisp rounded-tab feel
        pts = []
        n = len(corners)
        for i in range(n):
            p_prev = corners[(i - 1) % n]
            p_curr = corners[i]
            p_next = corners[(i + 1) % n]
            if i < 2:
                # Keep seam edge flush
                pts.append(p_curr)
                continue
            v1 = (p_prev[0] - p_curr[0], p_prev[1] - p_curr[1])
            v2 = (p_next[0] - p_curr[0], p_next[1] - p_curr[1])
            l1 = math.hypot(*v1) or 1.0
            l2 = math.hypot(*v2) or 1.0
            u1 = (v1[0] / l1, v1[1] / l1)
            u2 = (v2[0] / l2, v2[1] / l2)
            a_pt = (p_curr[0] + u1[0] * r_c, p_curr[1] + u1[1] * r_c)
            b_pt = (p_curr[0] + u2[0] * r_c, p_curr[1] + u2[1] * r_c)
            for s_t in (0.0, 0.25, 0.5, 0.75, 1.0):
                t = s_t
                mt = 1.0 - t
                qx = mt * mt * a_pt[0] + 2.0 * mt * t * p_curr[0] + t * t * b_pt[0]
                qy = mt * mt * a_pt[1] + 2.0 * mt * t * p_curr[1] + t * t * b_pt[1]
                pts.append((qx, qy))
        return pts

    def hb_band(y_base, dir_sign, max_depth, count, w_min, w_max, col, alpha_lo, alpha_hi, seed_n, grain_freq=3):
        rng_h = np.random.default_rng(seed_n)
        sil = Image.new("L", (s.w, h), 0)
        sd = ImageDraw.Draw(sil)
        # Thin continuous seam ribbon so the edge itself stays anchored
        y0, y1 = (y_base - 2, y_base + 10) if dir_sign > 0 else (y_base - 10, y_base + 2)
        sd.rectangle([0, y0, s.w, y1], fill=255)
        # Overlapping rounded tapered 4-point rectangle tabs
        for i in range(count):
            cx = (i + 0.5 + float(rng_h.uniform(-0.32, 0.32))) * (s.w / count)
            w_top = float(rng_h.uniform(w_min, w_max))
            w_bot = w_top * float(rng_h.uniform(0.48, 0.72))  # narrower at far/lower end
            length = float(rng_h.uniform(max_depth * 0.36, max_depth))
            rad = w_bot * float(rng_h.uniform(0.28, 0.40))
            pts = rounded_taper(cx, y_base, dir_sign, w_top, w_bot, length, rad)
            for o in (-s.w, 0, s.w):
                sd.polygon([(px + o, py) for px, py in pts], fill=255)
        sil_arr = (np.asarray(sil, dtype=np.float32) / 255.0)

        # Dry-brush / sponge stipple texture clipped strictly inside the crisp silhouette
        n_lo = rng_h.random((h // (grain_freq * 5) + 2, s.w // (grain_freq * 5) + 2)).astype(np.float32)
        n_lo[:, -2:] = n_lo[:, :2]
        n_lo = np.asarray(Image.fromarray(n_lo).resize((s.w, h), Image.BICUBIC))
        n_hi = rng_h.random((h // grain_freq + 2, s.w // grain_freq + 2)).astype(np.float32)
        n_hi[:, -2:] = n_hi[:, :2]
        n_hi = np.asarray(Image.fromarray(n_hi).resize((s.w, h), Image.NEAREST))

        stipple = np.clip(0.35 + 0.55 * n_lo + 0.35 * (n_hi > 0.42).astype(np.float32) - 0.25 * (n_hi < 0.18).astype(np.float32), 0.0, 1.0)
        alpha = sil_arr * (alpha_lo + (alpha_hi - alpha_lo) * stipple)
        mask = Image.fromarray(np.clip(alpha * 255.0, 0, 255).astype(np.uint8))
        paint = Image.new("RGB", (s.w, h), col)
        s.im = Image.composite(paint, s.im, mask)
        s.d = ImageDraw.Draw(s.im)

    sk_y = h - 60
    # Anchor top mold right beneath the visible ceiling deck line (roof sits 0.9 m below the 9 m wall top => ~10-11% down)
    top_y = int(h * 0.115)
    # Darken the hidden parapet margin slightly so no bright line peeks above the rafters
    s.rect(0, 0, s.w, top_y, (132, 126, 110))
    # Layer 1: wider, pale translucent watermark tide-ring (hanging visibly below the ceiling line & rising from skirting)
    hb_band(top_y, 1, 74, 15, 38, 78, (124, 114, 92),  0.14, 0.34, 81, grain_freq=3)
    hb_band(sk_y, -1, 56, 17, 34, 68, (118, 110, 88), 0.14, 0.34, 82, grain_freq=3)
    # Layer 2: tighter, darker dry-brush charcoal-olive mold nested inside the seam
    hb_band(top_y, 1, 46, 18, 28, 62, (46, 48, 38),    0.24, 0.58, 83, grain_freq=2)
    hb_band(sk_y, -1, 34, 20, 24, 52, (46, 48, 38),   0.20, 0.50, 84, grain_freq=2)
    # Sparse crisp mid-century stipple flecks right near the visible ceiling & skirting seams
    for _ in range(55):
        cy = r.uniform(top_y + 4, top_y + 52) if r.random() < 0.52 else r.uniform(sk_y - 38, sk_y - 3)
        s.poly(blob(r, r.uniform(0, s.w), cy, r.uniform(4, 13), r.uniform(3, 9), 6, rough=0.4), r.choice([(62, 60, 48), (44, 46, 38)]))
    return grain(s.im, 5, 3)

inside_sheet().save(f"{OUT}/TugInside.png")

# ── roof: 16 x 16 m, the seams run down the slope (across the picture = along the ridge) ──
r = random.Random(33); s = Sheet(1536, 1536, METAL[0]); metal(s, r, 0, 1536, 96, 11, 1.1); grain(s.im, 6).save(f"{OUT}/TugRoof.png")

# ── asphalt, 12 m: brightness only (grey 128 = as it was) ──
def tile_noise(n, cells, seed):
    g = np.random.default_rng(seed).random((cells, cells)).astype(np.float32); g = np.pad(g, 2, mode="wrap")
    k = n / cells; im = Image.fromarray(g).resize((int(k * (cells + 4)),) * 2, Image.BICUBIC); o = int(k * 2); return np.asarray(im)[o:o + n, o:o + n]
N = 1024; r = random.Random(8)
b = 128 + 26 * (tile_noise(N, 5, 1) - .5) + 20 * (tile_noise(N, 23, 2) - .5) + 16 * (tile_noise(N, 200, 3) - .5)
im = Image.fromarray(np.clip(b + 12, 0, 255).astype(np.uint8)); big = Image.new("L", (3 * N, 3 * N)); [big.paste(im, (i * N, j * N)) for i in range(3) for j in range(3)]; d = ImageDraw.Draw(big)
def nine(fn):
    for i in (-1, 0, 1):
        for j in (-1, 0, 1): fn((1 + i) * N, (1 + j) * N)
for _ in range(5):
    pts = blob(r, r.uniform(0, N), r.uniform(0, N), r.uniform(130, 300), r.uniform(110, 240), 8, .25); v = r.choice([96, 104, 160, 166]); nine(lambda ox, oy: d.polygon([(x + ox, y + oy) for x, y in pts], fill=v))
for _ in range(9):                                                     # oil
    pts = blob(r, r.uniform(0, N), r.uniform(0, N), r.uniform(24, 90), r.uniform(24, 90), 12, .3); nine(lambda ox, oy: d.polygon([(x + ox, y + oy) for x, y in pts], fill=74))
def crack(x, y, a, n, w):
    pts = [(x, y)]
    for _ in range(n):
        a += r.uniform(-.7, .7); x += math.cos(a) * 34; y += math.sin(a) * 34; pts.append((x, y))
        if w > 3 and r.random() < .28: crack(x, y, a + r.choice([-1, 1]) * r.uniform(.7, 1.3), r.randint(3, 7), w - 2)
    nine(lambda ox, oy: (d.line([(px + ox + 2, py + oy + 2) for px, py in pts], fill=176, width=w), d.line([(px + ox, py + oy) for px, py in pts], fill=40, width=w)))
for _ in range(9): crack(r.uniform(0, N), r.uniform(0, N), r.uniform(0, 6.3), r.randint(10, 22), 5)
big.crop((N, N, 2 * N, 2 * N)).save(f"{OUT}/TugAsphalt.png")

# ── floor, 10 m: same idea, softer ──
r = random.Random(9); b = 128 + 30 * (tile_noise(N, 4, 7) - .5) + 16 * (tile_noise(N, 30, 8) - .5)
im = Image.fromarray(np.clip(b, 0, 255).astype(np.uint8)); big = Image.new("L", (3 * N, 3 * N)); [big.paste(im, (i * N, j * N)) for i in range(3) for j in range(3)]; d = ImageDraw.Draw(big)
for _ in range(16):
    pts = blob(r, r.uniform(0, N), r.uniform(0, N), r.uniform(40, 220), r.uniform(40, 180), 11, .35); v = r.choice([98, 106, 112, 148, 152]); nine(lambda ox, oy: d.polygon([(x + ox, y + oy) for x, y in pts], fill=v))
for _ in range(4): crack(r.uniform(0, N), r.uniform(0, N), r.uniform(0, 6.3), r.randint(6, 12), 3)
big.crop((N, N, 2 * N, 2 * N)).filter(ImageFilter.GaussianBlur(.8)).save(f"{OUT}/TugFloor.png")

# ── wear, 3 m: rust and grime for door leaves, frames and machines. Alpha = how early a spot shows (white first), so one number grows the dirt ──
N = 768; r = random.Random(41)
g = np.clip(.42 * tile_noise(N, 6, 11) + .30 * tile_noise(N, 26, 12) + .12 * tile_noise(N, 120, 13), 0, .72)
al = Image.fromarray((g * 255).astype(np.uint8)); col = Image.new("RGB", (N, N), (86, 66, 44)); da, dc = ImageDraw.Draw(al), ImageDraw.Draw(col)
def both(pts, c, a):
    for ox in (-N, 0, N):
        for oy in (-N, 0, N): q = [(x + ox, y + oy) for x, y in pts]; dc.polygon(q, fill=c); da.polygon(q, fill=a)
for i in range(34):                                                    # the last ones drawn show first
    a = int(120 + 130 * i / 33); x, y = r.uniform(0, N), r.uniform(0, N); w, h = r.uniform(26, 92), r.uniform(34, 130)
    if i % 3 == 1: both(blob(r, x, y, w * 1.3, h * .8, 9), r.choice([(74, 62, 48), (58, 50, 42), (96, 78, 54)]), a); continue
    for _ in range(r.choice([1, 2, 2])):                               # a run of rusty water below it
        q = r.uniform(x - w * .3, x + w * .3); l = r.uniform(50, 150); both([(q - 5, y), (q + 6, y), (q + 3, y + h * .3 + l), (q, y + h * .3 + l + 14)], (112, 72, 46), max(a - 24, 90))
    pts = blob(r, x, y, w, h, 9); both([(px + 3, py + 6) for px, py in pts], RUST2, a); both(pts, RUST if r.random() < .7 else mix(RUST, RUST2, .5), a); both(blob(r, x, y, w * .4, h * .35, 7), mix(RUST, (206, 124, 82), .55), a)
im = grain(col, 12, 5); im.putalpha(al); im.save(f"{OUT}/TugWear.png")
print("ok")
