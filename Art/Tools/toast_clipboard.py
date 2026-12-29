"""Draws the clipboard the toast is written on. python Art/Tools/toast_clipboard.py
Everything is measured on a 560 x 760 sheet. Writes Clipboard.png (1.5 times that) and ClipboardNail.png into Resources/Toast.
The hole in the clip is at (280, 44): keep it equal to ToastClipboard.HoleX / HoleY (half of these numbers)."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageChops

OUT = os.path.join(os.path.dirname(__file__), "../../Assets/_Project/Resources/Toast")
W, H, S = 560, 760, 3
rng = np.random.default_rng(7)

def mask(draw_fn, blur=0.0):
    m = Image.new("L", (W * S, H * S), 0)
    draw_fn(ImageDraw.Draw(m))
    return m.filter(ImageFilter.GaussianBlur(blur * S)) if blur else m

def box(x0, y0, x1, y1, r):
    return lambda d: d.rounded_rectangle([x0 * S, y0 * S, x1 * S, y1 * S], r * S, fill=255)

def noise(sx, sy, amount):
    n = Image.fromarray(rng.integers(0, 255, (max(2, H * S // sy), max(2, W * S // sx)), dtype=np.uint8))
    a = np.asarray(n.resize((W * S, H * S), Image.BICUBIC), dtype=np.float32) / 255 - 0.5
    return a[..., None] * amount

def fill(top, bottom, grain=0.0):
    t = np.linspace(0, 1, H * S, dtype=np.float32)[:, None, None]
    a = np.array(top, np.float32) * (1 - t) + np.array(bottom, np.float32) * t
    a = np.repeat(a, W * S, axis=1) + grain
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGB")

img = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))

def lay(color, m, alpha=1.0):
    layer = color.convert("RGBA") if isinstance(color, Image.Image) else Image.new("RGBA", img.size, color + (255,))
    layer.putalpha(m.point(lambda v: int(v * alpha)))
    img.alpha_composite(layer)

def shifted(m, dx, dy):
    o = Image.new("L", m.size, 0); o.paste(m, (int(dx * S), int(dy * S))); return o

def edge(m, w, dx, dy):      # the part of a shape's rim that looks towards (dx, dy)
    return ImageChops.subtract(m, shifted(m, -dx * w, -dy * w))

# board
board = mask(box(20, 74, 540, 738, 26))
lay((0, 0, 0), shifted(board, 5, 9).filter(ImageFilter.GaussianBlur(6 * S)), 0.45)
lay(fill((156, 102, 58), (126, 78, 42), noise(3, 3, 26) + noise(40, 7, 20)), board)
lay((214, 160, 108), edge(board, 3, 0, -1), 0.75)
lay((66, 38, 18), edge(board, 4, 0, 1), 0.8)
lay((66, 38, 18), edge(board, 3, 1, 0), 0.5)

# doodles in ballpoint, on the bare wood round the paper (x 20-540, y 74-738; the paper is x 88-472, y 118-656): somebody was bored
RED, BLUE, GREEN = (150, 8, 16), (8, 26, 112), (4, 74, 34)
inks = {c: Image.new("L", (W * S, H * S), 0) for c in (RED, BLUE, GREEN)}
def pen(c, pts, w=2.8):
    line = []
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = max(1, int(np.hypot(x1 - x0, y1 - y0) / 7))
        line += [(x0 + (x1 - x0) * i / n + rng.normal(0, 0.55), y0 + (y1 - y0) * i / n + rng.normal(0, 0.55)) for i in range(n)]
    line.append(pts[-1])
    ImageDraw.Draw(inks[c]).line([(x * S, y * S) for x, y in line], fill=255, width=int(w * S), joint="curve")
def ring(cx, cy, rx, ry, turns=1.0, grow=0.0, start=0.0):
    a = np.linspace(start, start + turns * 2 * np.pi, int(40 * turns) + 2)
    k = 1 + grow * np.linspace(0, 1, len(a))
    return list(zip(cx + rx * k * np.cos(a), cy + ry * k * np.sin(a)))

# top, beside the clip: a band nobody has heard of
def word(c, x, y, letters, h=19, w=10):
    shapes = {"F": [[(0, 1), (0, 0), (1, 0)], [(0, .5), (.8, .5)]], "O": [[(0, 0), (1, 0), (1, 1), (0, 1), (0, 0)]],
              "R": [[(0, 1), (0, 0), (1, 0), (1, .5), (0, .5), (1, 1)]], "K": [[(0, 0), (0, 1)], [(1, 0), (0, .55), (1, 1)]],
              "L": [[(0, 0), (0, 1), (1, 1)]], "I": [[(.5, 0), (.5, 1)]], "T": [[(0, 0), (1, 0)], [(.5, 0), (.5, 1)]]}
    for i, ch in enumerate(letters):
        for s in shapes[ch]:
            pen(c, [(x + i * (w + 4) + px * w, y + py * h - i * 0.6) for px, py in s], 3.0)
def bolt(c, x, y):
    pen(c, [(x + 9, y), (x, y + 14), (x + 6, y + 14), (x + 1, y + 27), (x + 13, y + 9), (x + 7, y + 9), (x + 13, y), (x + 9, y)], 2.0)
word(RED, 486, 160, "FORK", 17, 8); bolt(RED, 501, 188); word(RED, 486, 224, "LIFT", 17, 8)   # down the right side
def tally(c, x, y):
    for i in range(4): pen(c, [(x + i * 8, y), (x + i * 8 - 2, y + 28)])
    pen(c, [(x - 6, y + 24), (x + 31, y + 5)])
tally(BLUE, 46, 96); tally(BLUE, 42, 300); tally(BLUE, 492, 470)
pen(RED, ring(54, 220, 3, 3, 3.6, 3.6))                                            # spiral
pen(GREEN, [(40, 420), (68, 430), (41, 438), (66, 448), (43, 456), (65, 464), (45, 472)])
pen(RED, [(490 + i * 3.4 + 6 * (i % 2), 360 + (-14 if i % 2 else 14) + rng.integers(-4, 5)) for i in range(11)])   # crossed something out
def loops(c, x, y):      # the round and round of somebody testing a pen
    t = np.linspace(0, 8 * np.pi, 130)
    pen(c, list(zip(x + t * 1.5 - 18 + 10 * np.cos(t), y + 13 * np.sin(t))), 2.4)
loops(BLUE, 52, 570)
loops(GREEN, 506, 592)
# bottom: noughts and crosses
for x in (132, 154): pen(BLUE, [(x, 668), (x - 1, 728)], 2.4)
for y in (688, 708): pen(BLUE, [(112, y), (175, y - 1)], 2.4)
pen(RED, [(115, 671), (127, 684)]); pen(RED, [(127, 671), (115, 684)]); pen(RED, ring(143, 698, 7, 7)); pen(RED, [(159, 712), (172, 725)]); pen(RED, [(172, 712), (159, 725)])
pen(BLUE, ring(143, 678, 7, 6, 1.1)); pen(GREEN, [(250, 700), (275, 686), (268, 710), (295, 688), (290, 712), (318, 692), (322, 706)])
pen(RED, [(380 + i * 5, 698 + (-11 if i % 2 else 11)) for i in range(12)])
for c, m in inks.items():
    m = ImageChops.multiply(m, board)
    lay((255, 226, 184), shifted(m, 1.2, 1.4), 0.4)                                 # the pen dug into the board: this is what makes ink show on brown
    lay(c, m, 0.97)

# paper: an older sheet peeping out under the top one
def sheet(angle, dx, dy, top, bottom, shade):
    m = mask(box(88 + dx, 118 + dy, 472 + dx, 656 + dy, 3)).rotate(angle, Image.BICUBIC, center=(280 * S, 118 * S))
    lay((40, 20, 5), shifted(m, 2, 4).filter(ImageFilter.GaussianBlur(3 * S)), shade)
    lay(fill(top, bottom, noise(2, 2, 7) + noise(90, 90, 8)), m)
    lay((160, 150, 130), edge(m, 1, 1, 1), 0.7)
    return m
sheet(-1.3, 3, 6, (228, 220, 198), (222, 212, 186), 0.4)
top = sheet(0.5, 0, 0, (252, 250, 242), (246, 242, 230), 0.4)

# faint blue notepad lines, printed on the sheet, so they lie as crooked as it does
def ruled(d):
    for y in range(176, 650, 34): d.rectangle([88 * S, y * S, 472 * S, y * S + 3], fill=255)
rules = mask(ruled).rotate(0.5, Image.BICUBIC, center=(280 * S, 118 * S))
lay((92, 148, 214), ImageChops.multiply(rules, top), 0.38)

# dog-eared corner, bottom right
c = lambda pts: mask(lambda d: d.polygon([(x * S, y * S) for x, y in pts], fill=255))
lay((225, 215, 192), ImageChops.multiply(c([(480, 607), (480, 670), (418, 670)]), top))
fold = c([(471, 616), (427, 661), (430, 620)])
lay((60, 40, 20), shifted(fold, -2, -1).filter(ImageFilter.GaussianBlur(2 * S)), 0.35)
lay((236, 229, 210), fold)

# clip: plate with an eye on top, then the jaw that bites the paper
def plate(d):
    d.rounded_rectangle([160 * S, 76 * S, 400 * S, 140 * S], 14 * S, fill=255)
    d.polygon([(x * S, y * S) for x, y in [(196, 92), (246, 34), (314, 34), (364, 92)]], fill=255)
    d.ellipse([(280 - 38) * S, (44 - 38) * S, (280 + 38) * S, (44 + 38) * S], fill=255)
hole = mask(lambda d: d.ellipse([(280 - 15) * S, (44 - 15) * S, (280 + 15) * S, (44 + 15) * S], fill=255))
clip = ImageChops.subtract(mask(plate, 1.5).point(lambda v: 255 if v > 127 else 0), hole)
lay((0, 0, 0), ImageChops.subtract(shifted(clip, 3, 7).filter(ImageFilter.GaussianBlur(4 * S)), hole), 0.45)
steel = np.zeros((H * S, W * S, 3), np.float32)
y = np.arange(H * S, dtype=np.float32)[:, None] / S
v = 176 + 40 * np.exp(-((y - 60) / 22) ** 2) - 34 * np.exp(-((y - 104) / 12) ** 2) + 26 * np.exp(-((y - 122) / 7) ** 2)
steel[...] = v[..., None] * np.array([0.95, 0.99, 1.04]) + noise(60, 1, 14)
lay(Image.fromarray(np.clip(steel, 0, 255).astype(np.uint8), "RGB"), clip)
lay((250, 253, 255), edge(clip, 2.5, 0, -1), 0.85)
lay((58, 64, 72), edge(clip, 3, 0, 1), 0.8)
lay((90, 96, 104), edge(clip, 2, 1, 0), 0.6)
for x in (188, 372):         # rivets
    r = mask(lambda d: d.ellipse([(x - 9) * S, 99 * S, (x + 9) * S, 117 * S], fill=255))
    lay((70, 74, 80), shifted(r, 1, 2), 0.7); lay((196, 202, 208), r); lay((255, 255, 255), edge(r, 3, -1, -1), 0.7)

# masking tape across the clip, 2 inches by 1 (the board is 9 wide), torn off at both ends. The owner's name is written on it
# in the game: its middle is (280, 108), keep it equal to ToastClipboard's TapeX / TapeY
def torn(d):
    left = [(222 + rng.integers(-4, 4), y) for y in range(137, 78, -6)]
    right = [(338 + rng.integers(-4, 4), y) for y in range(79, 138, 6)]
    d.polygon([(x * S, y * S) for x, y in left + right], fill=255)
tape = mask(torn).rotate(2, Image.BICUBIC, center=(280 * S, 108 * S))
lay((40, 30, 10), shifted(tape, 1, 2).filter(ImageFilter.GaussianBlur(1.5 * S)), 0.35)
lay(fill((236, 219, 166), (226, 207, 152), noise(2, 2, 20) + noise(3, 60, 16)), tape, 0.97)
lay((255, 246, 210), edge(tape, 1.5, 0, -1), 0.6)

img.putalpha(ImageChops.subtract(img.getchannel("A"), hole))
img.resize((W * 3 // 2, H * 3 // 2), Image.LANCZOS).save(os.path.join(OUT, "Clipboard.png"))

# nail head, seen from the front
n = 48; a = Image.new("RGBA", (n * S, n * S), (0, 0, 0, 0)); 
sh = Image.new("RGBA", a.size, (0, 0, 0, 0)); ImageDraw.Draw(sh).ellipse([14 * S, 17 * S, 38 * S, 41 * S], fill=(0, 0, 0, 150))
a.alpha_composite(sh.filter(ImageFilter.GaussianBlur(2 * S))); d = ImageDraw.Draw(a)
for r, col in ((12, (62, 60, 62)), (10.5, (124, 122, 126)), (7, (150, 149, 154))):
    d.ellipse([(24 - r) * S, (24 - r) * S, (24 + r) * S, (24 + r) * S], fill=col + (255,))
d.ellipse([17.5 * S, 16.5 * S, 24 * S, 22 * S], fill=(226, 228, 232, 255))
a.resize((n * 3 // 2, n * 3 // 2), Image.LANCZOS).save(os.path.join(OUT, "ClipboardNail.png"))
