"""Draws the print kit for the product cases: handling marks, stickers and lettering.
Run from the repo root:  python Art/Tools/case_stamps.py
Writes Assets/_Project/Resources/Cases/CaseStamps.png + CaseStamps.json (read by CaseArt.cs).
Afterwards in Unity: Tools > Cases > Rebuild All Cases."""
import json, math, os, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter

FONTS = 'Assets/_Project/Fonts/Plugins_Fonts/Fredoka,Grandstander,Winky_Rough,Work_Sans/'
WORK = FONTS + 'Work_Sans/static/WorkSans-%s.ttf'
FRED = FONTS + 'Fredoka/static/Fredoka_Condensed-Bold.ttf'
HAND = FONTS + 'Grandstander/static/Grandstander-Bold.ttf'
OUT = 'Assets/_Project/Resources/Cases/'
SS = 4            # supersampling
SIZE = 2048
random.seed(11)
items = []        # (name, image, extra)


def font(path, px): return ImageFont.truetype(path, px)


# ── handling marks: white shape, alpha = ink ────────────────────────────────────────────────────────────
def mark(name, w, h, draw):
    im = Image.new('L', (w * SS, h * SS), 0)
    draw(ImageDraw.Draw(im), lambda *p: [v * SS for v in p])
    im = im.resize((w, h), Image.LANCZOS)
    rgba = Image.new('RGBA', (w, h), (255, 255, 255, 0)); rgba.putalpha(im)
    items.append((name, rgba, {}))


def poly(d, s, pts, fill=255): d.polygon([(x * SS, y * SS) for x, y in pts], fill=fill)


def up(d, s):
    for cx in (42, 118):
        poly(d, s, [(cx - 34, 62), (cx, 8), (cx + 34, 62), (cx + 13, 62), (cx + 13, 124), (cx - 13, 124), (cx - 13, 62)])
    d.rectangle(s(6, 136, 154, 150), fill=255)


def umbrella(d, s):
    d.pieslice(s(10, 26, 150, 166), 180, 360, fill=255)
    for cx in (33, 80, 127): d.ellipse(s(cx - 23.5, 80, cx + 23.5, 112), fill=0)
    d.rectangle(s(75, 88, 85, 134), fill=255)
    d.arc(s(53, 112, 85, 150), 0, 180, fill=255, width=10 * SS)
    for x, y in ((36, 4), (80, 0), (124, 4)): poly(d, s, [(x, y), (x + 6, y + 14), (x - 6, y + 14)])


def glass(d, s):
    poly(d, s, [(40, 6), (120, 6), (112, 66), (92, 88), (68, 88), (48, 66)])
    d.rectangle(s(74, 84, 86, 134), fill=255)
    d.rounded_rectangle(s(46, 132, 114, 148), 6 * SS, fill=255)
    poly(d, s, [(84, 4), (74, 30), (88, 38), (76, 62), (100, 34), (86, 28), (96, 4)], 0)


def nostep(d, s):
    d.rounded_rectangle(s(62, 20, 92, 92), 8 * SS, fill=255)
    poly(d, s, [(62, 70), (92, 70), (126, 92), (132, 112), (62, 112)])
    d.rectangle(s(34, 118, 126, 126), fill=255)
    d.line(s(24, 24, 136, 136), fill=0, width=22 * SS)
    d.line(s(24, 24, 136, 136), fill=255, width=11 * SS)
    d.ellipse(s(5, 5, 155, 155), outline=255, width=12 * SS)


def recycle(d, s):
    for k in range(3):
        a0 = math.radians(-90 + k * 120)
        def p(r, a): return (80 + r * math.cos(a), 88 + r * math.sin(a))
        a, b = a0 + .28, a0 + 1.48
        outer = [p(70, a + (b - a) * i / 14) for i in range(15)]
        inner = [p(45, b - (b - a) * i / 14) for i in range(15)]
        tip = b + .42
        poly(d, s, outer + [p(84, b), p(57, tip), p(30, b)] + inner)


def lift(d, s):                                     # stick person lifting a box, knees bent
    d.ellipse(s(48, 8, 78, 38), fill=255)
    d.line(s(62, 44, 44, 92), fill=255, width=17 * SS)
    d.line(s(44, 92, 82, 104), fill=255, width=14 * SS)
    d.line(s(82, 104, 62, 148), fill=255, width=14 * SS)
    d.line(s(62, 54, 100, 74), fill=255, width=11 * SS)
    d.rectangle(s(96, 52, 146, 98), fill=255); d.rectangle(s(118, 52, 124, 98), fill=0)


def heart(d, s):
    d.ellipse(s(12, 18, 84, 90), fill=255); d.ellipse(s(76, 18, 148, 90), fill=255)
    poly(d, s, [(17, 72), (143, 72), (80, 148)])


def sun(d, s):
    d.ellipse(s(46, 46, 114, 114), fill=255)
    for k in range(8):
        a = k * math.pi / 4
        poly(d, s, [(80 + 74 * math.cos(a), 80 + 74 * math.sin(a)), (80 + 44 * math.cos(a + .2), 80 + 44 * math.sin(a + .2)), (80 + 44 * math.cos(a - .2), 80 + 44 * math.sin(a - .2))])
    d.line(s(20, 20, 140, 140), fill=0, width=20 * SS); d.line(s(20, 20, 140, 140), fill=255, width=10 * SS)


def clamp(d, s):                                    # "stack limit"
    for i in range(3): d.rounded_rectangle(s(38, 14 + i * 40, 122, 48 + i * 40), 4 * SS, outline=255, width=8 * SS)
    d.rectangle(s(20, 140, 140, 150), fill=255)


def corgi(d, s):                                    # brand mark: a corgi head
    for m in (1, -1):                               # big rounded ears, wide apart
        X = lambda x: 80 + m * (x - 80)
        poly(d, s, [(X(10), 22), (X(24), 8), (X(68), 44), (X(26), 92)]); a, b = sorted((X(8), X(30))); d.ellipse(s(a, 6, b, 28), fill=255)
        poly(d, s, [(X(25), 28), (X(50), 50), (X(31), 68)], 0)
    d.ellipse(s(24, 36, 136, 122), fill=255)        # broad forehead and cheeks
    d.ellipse(s(44, 76, 116, 156), fill=255)        # long muzzle
    for m in (1, -1):
        a, b = sorted((80 + m * 20, 80 + m * 35)); d.ellipse(s(a, 70, b, 87), fill=0)
        a, b = sorted((80 + m * 24, 80 + m * 29)); d.ellipse(s(a, 72, b, 77), fill=255)
    d.ellipse(s(66, 98, 94, 116), fill=0)
    d.line(s(80, 114, 80, 126), fill=0, width=4 * SS)
    d.arc(s(56, 108, 80, 132), 10, 120, fill=0, width=4 * SS); d.arc(s(80, 108, 104, 132), 60, 170, fill=0, width=4 * SS)
    d.rounded_rectangle(s(73, 130, 87, 148), 6 * SS, fill=0)


for n, f in dict(up=up, umbrella=umbrella, glass=glass, nostep=nostep, recycle=recycle, lift=lift, heart=heart, sun=sun, stack=clamp, corgi=corgi).items():
    mark(n, 160, 160, f)


# ── stickers: full colour ───────────────────────────────────────────────────────────────────────────────
INK = (38, 36, 36, 255)


def bars(d, x, y, w, h, seed):
    r = random.Random(seed); cx = x
    while cx < x + w - 8:
        b = r.choice((3, 3, 5, 8)); d.rectangle((cx, y, cx + b - 1, y + h), fill=INK); cx += b + r.choice((3, 4, 7))


def qr(d, x, y, n, c, seed):
    r = random.Random(seed)
    for i in range(n):
        for j in range(n):
            if r.random() < .5: d.rectangle((x + i * c, y + j * c, x + i * c + c - 1, y + j * c + c - 1), fill=INK)
    for ox, oy in ((0, 0), (n - 5, 0), (0, n - 5)):
        X, Y = x + ox * c, y + oy * c
        d.rectangle((X, Y, X + 5 * c - 1, Y + 5 * c - 1), fill=INK); d.rectangle((X + c, Y + c, X + 4 * c - 1, Y + 4 * c - 1), fill=(244, 243, 238, 255))
        d.rectangle((X + 2 * c, Y + 2 * c, X + 3 * c - 1, Y + 3 * c - 1), fill=INK)


def sticker(name, w, h, paint, base=(244, 243, 238, 255), r=10, **extra):
    im = Image.new('RGBA', (w, h), base[:3] + (0,))
    d = ImageDraw.Draw(im); d.rounded_rectangle((0, 0, w - 1, h - 1), r, fill=base)
    paint(d, im); items.append((name, im, extra))


def t(d, x, y, s, px, weight='Bold', fill=INK, anchor='la'): d.text((x, y), s, font=font(WORK % weight, px), fill=fill, anchor=anchor)


def ship(d, im):
    t(d, 20, 14, 'FROM', 18); t(d, 20, 36, 'SAVAGE FOODS CO.', 26, 'ExtraBold'); t(d, 20, 66, '1 LOADING DOCK LN', 20, 'SemiBold')
    d.rectangle((0, 100, 480, 105), fill=INK)
    t(d, 20, 114, 'SHIP TO', 18)
    d.rectangle((0, 218, 480, 223), fill=INK)
    bars(d, 24, 238, 300, 76, 5); qr(d, 360, 232, 14, 6, 3)
    d.rectangle((400, 0, 480, 100), fill=INK); t(d, 440, 50, 'P1', 54, 'Black', (244, 243, 238, 255), 'mm')


def lot(d, im):
    d.rectangle((0, 0, 360, 44), fill=(52, 92, 120, 255)); t(d, 180, 23, 'PACKING LABEL', 28, 'ExtraBold', (244, 243, 238, 255), 'mm')
    d.line((16, 128, 344, 128), fill=INK, width=3)
    t(d, 18, 138, 'LOT', 20); t(d, 72, 134, 'A7-0420', 26, 'ExtraBold'); t(d, 230, 138, 'QC', 20); t(d, 270, 130, 'OK', 32, 'Black', (60, 120, 70, 255))
    bars(d, 20, 176, 320, 48, 9)


def upc(d, im):
    bars(d, 22, 16, 256, 84, 21)


def plist(d, im):
    d.rectangle((0, 0, 400, 62), fill=(196, 92, 48, 255)); t(d, 200, 32, 'PACKING LIST ENCLOSED', 28, 'ExtraBold', (246, 244, 238, 255), 'mm')
    for i in range(5): d.rectangle((26, 86 + i * 26, 26 + (330, 300, 345, 220, 270)[i], 94 + i * 26), fill=(150, 148, 144, 255))


def frag(d, im):
    red = (178, 52, 44, 255); w = (246, 244, 238, 255)
    d.rounded_rectangle((8, 8, 411, 191), 8, outline=w, width=5)
    g = next(i for n, i, _ in items if n == 'glass').getchannel('A').resize((120, 120), Image.LANCZOS)
    im.paste(Image.new('RGBA', g.size, w), (22, 40), g)
    t(d, 272, 72, 'FRAGILE', 58, 'Black', w, 'mm'); t(d, 272, 128, 'PLEASE, WE BEG YOU', 20, 'Bold', w, 'mm')


def qc(d, im):
    g = (72, 128, 78, 255)
    d.ellipse((4, 4, 195, 195), outline=g, width=9); d.ellipse((22, 22, 177, 177), outline=g, width=3)
    t(d, 100, 66, 'INSPECTED', 20, 'ExtraBold', g, 'mm'); t(d, 100, 100, 'BY 12', 38, 'Black', g, 'mm'); t(d, 100, 136, 'KIND OF', 23, 'Bold', g, 'mm')


def heavy(d, im):
    for k in range(-6, 24): d.polygon([(k * 40, 30), (k * 40 + 20, 30), (k * 40 + 50, 0), (k * 40 + 30, 0)], fill=INK)
    t(d, 180, 84, 'HEAVY', 62, 'Black', INK, 'mm'); t(d, 180, 134, 'GET A FRIEND', 28, 'ExtraBold', INK, 'mm')


sticker('L_ship', 480, 330, ship, text=[20, 134, 440, 78])
sticker('L_lot', 360, 240, lot, text=[18, 50, 326, 74])
sticker('L_upc', 300, 140, upc, text=[22, 104, 256, 30])
sticker('L_list', 400, 230, plist)
sticker('L_fragile', 420, 200, frag, base=(178, 52, 44, 255))
sticker('L_heavy', 360, 165, heavy, base=(226, 190, 74, 255))
im = Image.new('RGBA', (200, 200), (244, 243, 238, 0)); d = ImageDraw.Draw(im); d.ellipse((0, 0, 199, 199), fill=(244, 243, 238, 255)); qc(d, im); items.append(('L_qc', im, {}))

# ── pack marks and stickers, then the lettering ─────────────────────────────────────────────────────────
sheet = Image.new('RGBA', (SIZE, SIZE), (255, 255, 255, 0))
px = py = 8; row = 0; stamps = []


def place(im):
    global px, py, row
    if px + im.width + 8 > SIZE: px, py, row = 8, py + row + 8, 0
    at = (px, py); sheet.paste(im, at); px += im.width + 8; row = max(row, im.height); return at


for name, im, extra in items:
    x, y = place(im)
    stamps.append(dict(name=name, x=x, y=y, w=im.width, h=im.height, text=extra.get('text', [])))

CHARS = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.,-/&!?\'#$%()+:'
BRIDGE = {'B': [.42], 'D': [.45], 'O': [.5], 'P': [.42], 'Q': [.5], 'R': [.42], '0': [.5], '4': [.62], '6': [.5], '8': [.5], '9': [.5]}
fonts = []
for fname, path, size in (('block', WORK % 'ExtraBold', 120), ('stencil', WORK % 'Black', 120), ('round', FRED, 120), ('hand', HAND, 110)):
    f = font(path, size); asc = f.getbbox('H', anchor='ls'); cap = -asc[1]; glyphs = []
    for c in CHARS:
        l, tp, r, b = f.getbbox(c, anchor='ls'); w, h = r - l + 4, b - tp + 4
        g = Image.new('L', (w, h), 0); gd = ImageDraw.Draw(g); gd.text((2 - l, 2 - tp), c, font=f, fill=255, anchor='ls')
        if fname == 'stencil':
            for k in BRIDGE.get(c, []): gd.rectangle((w * k - 4, 0, w * k + 3, h), fill=0)
        im = Image.new('RGBA', (w, h), (255, 255, 255, 0)); im.putalpha(g)
        x, y = place(im)
        glyphs.append(dict(c=c, x=x, y=y, w=w, h=h, ox=l - 2, oy=-(b + 2), adv=round(f.getlength(c), 2)))
    fonts.append(dict(name=fname, cap=cap, space=round(f.getlength(' '), 2), glyphs=glyphs))

os.makedirs(OUT, exist_ok=True)
used = py + row
print('used height', used, 'of', SIZE)
sheet.save(OUT + 'CaseStamps.png')
json.dump(dict(size=SIZE, stamps=stamps, fonts=fonts), open(OUT + 'CaseStamps.json', 'w'), separators=(',', ':'))
