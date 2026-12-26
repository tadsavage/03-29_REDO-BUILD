"""Builds the skills proposal page: python docs/Skills_Design/build.py  (pictures and fonts go into the one index.html)"""
import base64, io, os
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage as nd
H = os.path.dirname(os.path.abspath(__file__)); R = os.path.join(H, "..", "..")
P = os.path.join(os.environ["USERPROFILE"], "AppData", "LocalLow", "SavageDev", "Warehouse", "Portraits")
FACES = open(os.path.join(H, "faces.txt")).read().split()
def b64(b, m): return f"data:{m};base64," + base64.b64encode(b).decode()
def img(im, f="JPEG", **k): o = io.BytesIO(); im.save(o, f, **k); return b64(o.getvalue(), "image/" + f.lower())
def cut(im):   # the backdrop is smooth (its shadow too), a person's outline is a hard edge: flood in from the top corners
    a = nd.gaussian_filter(np.asarray(im.convert("RGB")).astype(float), (.6, .6, 0)); g = np.zeros(a.shape[:2])
    for ax in (0, 1): d = np.abs(np.diff(a, axis=ax)).max(2); g[tuple(slice(0, n) for n in d.shape)] = np.maximum(g[tuple(slice(0, n) for n in d.shape)], d)
    light = (a.max(2) - a.min(2) < 45) & (a.min(2) > 95); l, n = nd.label((g < 5) & light)
    back = nd.binary_dilation(np.isin(l, [v for v in {l[3, 3], l[3, -4], l[a.shape[0] // 2, 2], l[a.shape[0] // 2, -5], *l[-4][a[-4].min(1) > 165]} if v]), iterations=2)
    l, n = nd.label(nd.binary_opening(~back, iterations=1)); m = l == 1 + np.argmax(nd.sum(l > 0, l, range(1, n + 1)))
    al = Image.fromarray((nd.binary_erosion(m, border_value=1) * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(1)); o = im.convert("RGBA"); o.putalpha(al); return o
V = {}
for i, f in enumerate(FACES):
    im = Image.open(os.path.join(P, f)).convert("RGB")
    V[f"FACE{i}"] = img(im.resize((220, 220)), quality=86)
    V[f"CUT{i}"] = img(cut(im.resize((420, 420))), "PNG")
bg = Image.open(os.path.join(R, "Assets", "Screenshots", "AislePlacards_East.png")).convert("RGB"); w, h = bg.size; bg = bg.crop((int(w * .05), int(h * .07), int(w * .99), int(h * .87))); bg.thumbnail((1500, 1500)); V["BG"] = img(bg, quality=80)
F = os.path.join(R, "Assets", "_Project", "Resources", "Resource_Fonts")
for k, n in (("SEMI", "WorkSans-SemiBold"), ("BOLD", "WorkSans-Bold"), ("LILITA", "LilitaOne-Regular")): V[k] = b64(open(os.path.join(F, n + ".ttf"), "rb").read(), "font/ttf")
if os.environ.get("CUTS"):
    W = Image.new("RGB", (2100, 420), "#305070")
    for i in range(5): c = Image.open(io.BytesIO(base64.b64decode(V[f"CUT{i}"].split(",")[1]))); W.paste(c, (i * 420, 0), c)
    W.save(os.environ["CUTS"])
t = open(os.path.join(H, "template.html"), encoding="utf-8").read().replace("/*DATA*/", open(os.path.join(H, "data.js"), encoding="utf-8").read())
for k, v in V.items(): t = t.replace("{{" + k + "}}", v)
open(os.path.join(H, "index.html"), "w", encoding="utf-8").write(t); print(len(t) // 1024, "KB", "{{" in t)
