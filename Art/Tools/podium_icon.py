"""The dock's podium icon: Resources/UI/Icons/Hud/bar_awards.png. Run: python Art/Tools/podium_icon.py"""
import pathlib
from PIL import Image, ImageDraw
R = pathlib.Path(__file__).resolve().parents[2]
S = 8; im = Image.new('RGBA', (128 * S, 128 * S)); d = ImageDraw.Draw(im)
def box(x0, y0, x1, y1, fill, r=5): d.rounded_rectangle([v * S for v in (x0, y0, x1, y1)], r * S, fill=fill, outline=(27, 37, 64), width=4 * S)
box(6, 78, 46, 118, (205, 218, 236)); box(82, 88, 122, 118, (222, 146, 88)); box(43, 58, 85, 118, (244, 200, 70))
import math
def star(cx, cy, r, fill):
    p = [(cx + math.sin(i * math.pi / 5) * (r if i % 2 == 0 else r * .45), cy - math.cos(i * math.pi / 5) * (r if i % 2 == 0 else r * .45)) for i in range(10)]
    p = [(x * S, y * S) for x, y in p]; d.polygon(p, fill=fill); d.line(p + p[:2], fill=(27, 37, 64), width=4 * S, joint='curve')
star(64, 31, 25, (255, 255, 255))
d.rectangle([v * S for v in (60, 74, 68, 104)], fill=(27, 37, 64)); d.polygon([(v[0] * S, v[1] * S) for v in ((60, 74), (52, 82), (60, 82))], fill=(27, 37, 64))
im.resize((128, 128), Image.LANCZOS).save(R / 'Assets/_Project/Resources/UI/Icons/Hud/bar_awards.png')
