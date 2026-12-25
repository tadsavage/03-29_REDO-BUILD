"""Icons of the second floor (2026-12-24): the two floor buttons and the deck card. python Art/Tools/floor_icons.py"""
import os
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Project", "Resources", "UI", "Icons")
S = 4                                   # drawn this much bigger, then shrunk
LINE = (52, 40, 78, 255)

def iso(x, y, z): return ((128 + (x - y) * 0.87) * S, (150 + (x + y) * 0.44 - z) * S)

def poly(d, pts, fill): d.polygon([iso(*p) for p in pts], fill=fill, outline=LINE, width=3 * S)

def block(d, x0, y0, x1, y1, z0, z1, top, left, right):
    poly(d, [(x0, y1, z0), (x1, y1, z0), (x1, y1, z1), (x0, y1, z1)], left)
    poly(d, [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], right)
    poly(d, [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], top)

def slab(d, z, on):
    top, left, right = ((255, 201, 40), (224, 150, 24), (196, 122, 16)) if on else ((206, 212, 220), (150, 158, 172), (124, 132, 148))
    block(d, -62, -62, 62, 62, z, z + 13, top, left, right)

def posts(d, z0, z1):
    for x, y in ((-56, 56), (56, -56), (56, 56)): block(d, x - 5, y - 5, x + 5, y + 5, z0, z1, (120, 128, 144), (104, 112, 128), (86, 94, 110))

def rails(d, z):
    for a, b in (((-60, 60), (60, 60)), ((60, 60), (60, -60))):
        for h in (15, 28): d.line([iso(*a, z + h), iso(*b, z + h)], fill=LINE, width=8 * S); d.line([iso(*a, z + h), iso(*b, z + h)], fill=(255, 201, 40), width=4 * S)
        for t in (0, 0.33, 0.66, 1):
            p = (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
            d.line([iso(*p, z), iso(*p, z + 30)], fill=LINE, width=8 * S); d.line([iso(*p, z), iso(*p, z + 30)], fill=(255, 201, 40), width=4 * S)

def finish(img, name):
    """White edge with a navy line round it, like the other drawn icons."""
    a = img.getchannel("A")
    white = a.filter(ImageFilter.MaxFilter(6 * S + 1)); navy = a.filter(ImageFilter.MaxFilter(9 * S + 1))
    out = Image.new("RGBA", img.size, (0, 0, 0, 0))
    out.paste((22, 32, 66, 255), (0, 0), navy); out.paste((255, 255, 255, 255), (0, 0), white); out.alpha_composite(img)
    path = os.path.join(ROOT, name); out.resize((256, 256), Image.LANCZOS).save(path); print(os.path.normpath(path))

def floors(which):
    img = Image.new("RGBA", (256 * S, 256 * S), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    slab(d, -30, which == 0); posts(d, -17, 48); slab(d, 48, which == 1)
    return img

def deck():
    img = Image.new("RGBA", (256 * S, 256 * S), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    posts(d, -45, 10); slab(d, 10, False)
    for t in (-21, 21):
        d.line([iso(t, -62, 23), iso(t, 62, 23)], fill=(150, 158, 172), width=2 * S); d.line([iso(-62, t, 23), iso(62, t, 23)], fill=(150, 158, 172), width=2 * S)
    rails(d, 23)
    return img

if __name__ == "__main__":
    finish(floors(0), "Tools/floor_ground.png"); finish(floors(1), "Tools/floor_second.png"); finish(deck(), "BuildItemsDrawn/item_1002_second_floor_deck.png")
