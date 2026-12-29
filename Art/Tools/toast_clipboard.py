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

# paper: an older sheet peeping out under the top one
def sheet(angle, dx, dy, top, bottom, shade):
    m = mask(box(48 + dx, 118 + dy, 512 + dx, 706 + dy, 3)).rotate(angle, Image.BICUBIC, center=(280 * S, 118 * S))
    lay((40, 20, 5), shifted(m, 2, 4).filter(ImageFilter.GaussianBlur(3 * S)), shade)
    lay(fill(top, bottom, noise(2, 2, 7) + noise(90, 90, 8)), m)
    lay((160, 150, 130), edge(m, 1, 1, 1), 0.7)
    return m
sheet(-1.3, 3, 6, (228, 220, 198), (222, 212, 186), 0.4)
top = sheet(0.5, 0, 0, (252, 250, 242), (246, 242, 230), 0.4)

# faint blue notepad lines, printed on the sheet, so they lie as crooked as it does
def ruled(d):
    for y in range(176, 700, 34): d.rectangle([48 * S, y * S, 512 * S, y * S + 3], fill=255)
rules = mask(ruled).rotate(0.5, Image.BICUBIC, center=(280 * S, 118 * S))
lay((92, 148, 214), ImageChops.multiply(rules, top), 0.38)

# dog-eared corner, bottom right
c = lambda pts: mask(lambda d: d.polygon([(x * S, y * S) for x, y in pts], fill=255))
lay((225, 215, 192), ImageChops.multiply(c([(520, 657), (520, 720), (458, 720)]), top))
fold = c([(511, 666), (467, 711), (470, 670)])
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
