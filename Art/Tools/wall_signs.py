"""The signs over the room doors and the dingy billboards on long walls (2027-01-02).
python Art/Tools/wall_signs.py [outdir]   default: Assets/_Project/Resources/Signs
Fixed seeds: a rerun gives the same pictures. A new billboard = one function here + one line in SignRules.Posters."""
import sys, os, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
OUT = sys.argv[1] if len(sys.argv) > 1 else "Assets/_Project/Resources/Signs"
F = "Assets/_Project/Fonts/Plugins_Fonts/Fredoka,Grandstander,Winky_Rough,Work_Sans/Work_Sans/static/WorkSans-"
MARK = "Assets/_Project/Resources/Resource_Fonts/PermanentMarker-Regular.ttf"
os.makedirs(OUT, exist_ok=True)
W, H = 1024, 512
CREAM, INK, RED, YEL, BLUE, GREEN, RUSTC = (226, 212, 176), (44, 40, 36), (164, 52, 38), (214, 164, 48), (58, 88, 108), (82, 104, 70), (122, 66, 36)

def font(size, face="Black"): return ImageFont.truetype(MARK if face == "Mark" else F + face + ".ttf", size)
def text(d, x, y, s, size, col, wide=None, face="Black", anchor="mm"):
    """One line, made smaller until it is no wider than `wide`."""
    f = font(size, face)
    while wide and size > 12 and d.textlength(s, font=f) > wide: size -= 2; f = font(size, face)
    d.text((x, y), s, font=f, fill=col, anchor=anchor)
def poly(d, pts, c): d.polygon(pts, fill=c)
def rect(d, x0, y0, x1, y1, c, r=0): d.rounded_rectangle([x0, y0, x1, y1], r, fill=c)
def dot(d, x, y, r, c): d.ellipse([x - r, y - r, x + r, y + r], fill=c)
def page(bg): im = Image.new("RGB", (W, H), bg); return im, ImageDraw.Draw(im)
def line(d, pts, c, w):
    d.line(pts, fill=c, width=w, joint="curve")
    for p in (pts[0], pts[-1]): dot(d, *p, w / 2, c)

def noise(w, h, cell, seed):
    r = np.random.default_rng(seed); a = r.random((h // cell + 3, w // cell + 3)).astype(np.float32)
    return np.asarray(Image.fromarray(a).resize((w, h), Image.BICUBIC))

def dingy(im, seed, bolts, torn=True, strength=1.0):
    """Sun-bleached, water-stained, rust runs under the bolts, paint chips, a torn corner."""
    w, h = im.size; r = random.Random(seed); a = np.asarray(im).astype(np.float32)
    grey = a.mean(2, keepdims=True); a = a * .76 + grey * .24                                      # faded
    a = a * .84 + np.array([176, 158, 124], np.float32) * .16
    big, mid, fine = noise(w, h, max(w // 7, 8), seed), noise(w, h, max(w // 26, 4), seed + 1), noise(w, h, 3, seed + 2)
    a *= (1.04 - .30 * strength * np.clip(big * .7 + mid * .5 - .25, 0, 1))[..., None]             # grime in clouds
    a += ((fine - .5) * 15)[..., None]
    yy, xx = np.mgrid[0:h, 0:w]; edge = np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy)) / h
    a *= (1 - .42 * strength * np.clip(1 - edge / .13 + (mid - .5) * .8, 0, 1))[..., None]         # dirty rim
    chip = (noise(w, h, max(w // 90, 3), seed + 3) * .62 + big * .38) > .87 - .10 * strength       # flaked paint
    a[chip] = a[chip] * .25 + np.array([128, 112, 90], np.float32) * .75
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)); o = Image.new("RGBA", im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(o); k = h / 512
    for _ in range(int(9 * strength)):                                                             # water from the top
        x = r.uniform(0, w); q = r.uniform(14, 60) * k; t = r.uniform(.18, .8) * h
        d.polygon([(x, 0), (x + q, 0), (x + q * .8, t * .7), (x + q * .5, t), (x + q * .2, t * .6)], fill=(70, 50, 28, r.randint(24, 58)))
    for x, y in bolts:                                                                             # rust runs
        t = r.uniform(60, 210) * k; q = 9 * k
        d.polygon([(x - q, y), (x + q, y), (x + q * .5, y + t * .7), (x, y + t), (x - q * .6, y + t * .6)], fill=(132, 62, 26, 150)); dot(d, x, y, 17 * k, (120, 58, 28, 190))
    im.paste(o, (0, 0), o.filter(ImageFilter.GaussianBlur(1.6 * k)))
    d = ImageDraw.Draw(im)
    if torn:                                                                                       # a corner has come off and hangs over
        s = r.uniform(70, 120); right = r.random() < .5; X = (lambda v: w - v) if right else (lambda v: v)
        poly(d, [(X(0), h), (X(0), h - s), (X(s * .45), h - s * .62), (X(s * 1.25), h)], (74, 62, 48))
        poly(d, [(X(0), h - s), (X(s * .45), h - s * .62), (X(s * 1.25), h), (X(s * 1.0), h - s * .86)], (196, 182, 150))
        d.line([(X(0), h - s), (X(s * 1.0), h - s * .86), (X(s * 1.25), h)], fill=(120, 104, 80), width=3)
    for x, y in bolts: dot(d, x, y, 8 * k, (92, 78, 66)); dot(d, x - 2 * k, y - 2 * k, 4 * k, (150, 134, 116))
    return im

BOLTS = [(26, 26), (W - 26, 26), (26, H - 26), (W - 26, H - 26), (W // 2, 20), (W // 2, H - 20)]
POSTERS = {}
def poster(f): POSTERS[f.__name__] = f; return f
def head(d, s, bg, fg, h=116): rect(d, 0, 0, W, h, bg); text(d, W / 2, h / 2 + 6, s, 92, fg, W - 110)
def foot(d, s, bg, fg, h=58): rect(d, 0, H - h, W, H, bg); text(d, W / 2, H - h / 2 - 2, s, 32, fg, W - 180, "Bold")

def forklift(d, x, y, k, c):
    p = lambda a, b: (x + a * k, y + b * k)
    rect(d, *p(0, 70), *p(150, 150), c, 10); poly(d, [p(18, 70), p(34, 0), p(112, 0), p(126, 70), p(112, 70), p(100, 12), p(46, 12), p(34, 70)], INK)
    dot(d, *p(70, 32), 15 * k, INK); rect(d, *p(56, 46), *p(86, 76), INK, 6); rect(d, *p(152, -24), *p(168, 152), INK); rect(d, *p(168, 140), *p(246, 150), INK)
    for a in (34, 122): dot(d, *p(a, 152), 25 * k, INK); dot(d, *p(a, 152), 10 * k, CREAM)

def man(d, x, y, k, c, arms=((-46, 62), (46, 62)), legs=((-26, 170), (26, 170))):
    p = lambda a, b: (x + a * k, y + b * k); q = int(22 * k)
    dot(d, *p(0, 0), 25 * k, c); line(d, [p(0, 46), p(0, 100)], c, int(38 * k))
    for a in arms: line(d, [p(0, 40), p(*a)], c, q)
    for a in legs: line(d, [p(0, 100), p(*a)], c, q)

@poster
def Safety_Days():
    im, d = page(CREAM); head(d, "SAFETY FIRST", GREEN, CREAM)
    rect(d, 92, 158, 332, 420, INK, 8); rect(d, 104, 170, 320, 408, (160, 146, 116), 4)
    for a, b in ((122, 188), (302, 188), (122, 390), (302, 390)): dot(d, a, b, 7, INK)
    text(d, 212, 290, "0", 210, (146, 132, 104)); text(d, 660, 222, "DAYS SINCE", 96, INK, 560); text(d, 660, 306, "LAST ACCIDENT", 96, INK, 560)
    text(d, 660, 384, "the number fell off. on Dave.", 44, RED, 540, "Mark"); foot(d, "REPORT ALL FALLING NUMBERS TO YOUR SUPERVISOR", INK, CREAM); return im
@poster
def Safety_Forklift():
    im, d = page(YEL)
    for i in range(-1, 14): poly(d, [(i * 90, H), (i * 90 + 45, H), (i * 90 + 95, H - 54), (i * 90 + 50, H - 54)], INK)
    text(d, W / 2, 84, "LOOK BOTH WAYS", 110, INK, W - 110); forklift(d, 96, 218, 1.35, RED)
    man(d, 500, 246, .95, INK, ((-46, -20), (50, -26)), ((-40, 158), (54, 140)))
    text(d, 782, 226, "THE FORKLIFT", 58, INK, 420); text(d, 782, 304, "DIDN'T.", 104, RED, 400); return im
@poster
def Safety_Back():
    im, d = page(CREAM); head(d, "LIFT WITH YOUR LEGS", BLUE, CREAM)
    line(d, [(186, 220), (250, 282), (196, 300)], RED, 40); dot(d, 166, 184, 30, INK); line(d, [(196, 232), (262, 300)], INK, 40); line(d, [(262, 300), (236, 356), (262, 424)], INK, 26)
    line(d, [(206, 240), (172, 320)], INK, 22); rect(d, 96, 322, 198, 424, (160, 112, 62), 4); rect(d, 140, 322, 154, 424, (196, 156, 100))
    for a in range(5): b = math.radians(-70 + a * 32); line(d, [(292 + 20 * math.cos(b), 268 + 20 * math.sin(b)), (292 + 56 * math.cos(b), 268 + 56 * math.sin(b))], RED, 9)
    text(d, 690, 226, "YOU GET ONE BACK.", 72, INK, 590); text(d, 690, 318, "WE ALREADY HAVE", 56, INK, 590); text(d, 690, 384, "YOUR REPLACEMENT.", 62, RED, 590)
    foot(d, "BEND THE KNEES, NOT THE INSURANCE", INK, CREAM); return im
@poster
def Safety_HardHat():
    im, d = page(GREEN); d.pieslice([78, 130, 408, 460], 180, 360, fill=YEL); rect(d, 50, 288, 436, 326, YEL, 16); rect(d, 222, 118, 264, 292, (232, 190, 84), 14)
    line(d, [(300, 156), (276, 204), (312, 232), (286, 286)], INK, 8); text(d, 244, 388, "(model: Dave)", 40, CREAM, 340, "Mark")
    text(d, 720, 124, "HARD HATS", 104, CREAM, 540); text(d, 720, 220, "SAVE HEADS", 104, CREAM, 540); rect(d, 462, 288, 976, 378, INK, 6)
    text(d, 720, 332, "ASK DAVE. SLOWLY.", 62, YEL, 480); text(d, 720, 430, "THIS IS A HARD HAT AREA. MOSTLY HARD.", 34, CREAM, 520, "Bold"); return im

@poster
def Theft_Gary():
    im, d = page(CREAM); head(d, "WE SEE YOU, GARY.", RED, CREAM, 126)
    poly(d, [(54, 292), (140, 212), (236, 186), (332, 212), (418, 292), (332, 370), (236, 394), (140, 370)], INK); poly(d, [(84, 292), (152, 232), (236, 208), (320, 232), (388, 292), (320, 352), (236, 374), (152, 352)], (236, 228, 204))
    dot(d, 236, 292, 74, BLUE); dot(d, 236, 292, 38, INK); dot(d, 258, 268, 13, (236, 228, 204))
    text(d, 706, 210, "PALLETS DO NOT", 66, INK, 540); text(d, 706, 288, "\"FALL INTO\"", 84, RED, 540); text(d, 706, 364, "YOUR CAR.", 66, INK, 540); foot(d, "LOSS PREVENTION: WE PREVENT GARY", INK, CREAM); return im
@poster
def Theft_Pants():
    im, d = page(BLUE); poly(d, [(110, 96), (354, 96), (376, 440), (262, 440), (234, 236), (206, 440), (88, 440)], (36, 52, 72)); rect(d, 106, 84, 358, 120, RUSTC, 4); rect(d, 214, 80, 252, 124, YEL, 4)
    rect(d, 96, 250, 198, 352, (176, 126, 72), 4); rect(d, 140, 250, 154, 352, (214, 176, 118)); rect(d, 262, 286, 372, 372, (176, 126, 72), 4); rect(d, 310, 286, 324, 372, (214, 176, 118))
    text(d, 702, 112, "IF IT FITS IN", 82, CREAM, 560); text(d, 702, 198, "YOUR PANTS", 100, YEL, 560); text(d, 702, 296, "IT'S STILL", 68, CREAM, 560); text(d, 702, 382, "THEFT.", 126, CREAM, 560)
    text(d, 702, 464, "ALL PANTS ARE SUBJECT TO SEARCH", 32, CREAM, 540, "Bold"); return im
@poster
def Theft_Camera():
    im, d = page(CREAM); poly(d, [(70, 168), (322, 128), (350, 246), (96, 290)], INK); poly(d, [(322, 142), (384, 120), (404, 232), (346, 234)], (96, 92, 84)); dot(d, 366, 182, 30, INK); dot(d, 366, 182, 13, RED)
    line(d, [(196, 270), (196, 372), (70, 372)], INK, 26); rect(d, 44, 318, 76, 426, INK, 4); dot(d, 130, 190, 11, RED); text(d, 318, 348, "AA batteries", 32, RUSTC, 210, "Mark"); text(d, 318, 388, "not included", 32, RUSTC, 210, "Mark")
    text(d, 716, 106, "THE CAMERA", 92, INK, 540); text(d, 716, 190, "IS FAKE.", 92, INK, 540); text(d, 716, 300, "THE FIRING", 92, RED, 540); text(d, 716, 384, "IS REAL.", 92, RED, 540); foot(d, "SMILE ANYWAY  -  LOSS PREVENTION", INK, CREAM); return im
@poster
def Theft_Rat():
    im, d = page(YEL); g = (98, 90, 84)
    d.ellipse([92, 196, 318, 452], fill=g); dot(d, 142, 146, 42, g); dot(d, 262, 146, 42, g); dot(d, 142, 146, 23, (186, 134, 124)); dot(d, 262, 146, 23, (186, 134, 124)); d.ellipse([112, 128, 292, 298], fill=g)
    rect(d, 108, 184, 296, 226, INK, 18); dot(d, 166, 205, 13, CREAM); dot(d, 238, 205, 13, CREAM); dot(d, 170, 206, 6, INK); dot(d, 242, 206, 6, INK); dot(d, 202, 262, 13, (186, 104, 96))
    line(d, [(310, 420), (380, 440), (408, 376)], (186, 134, 124), 13); rect(d, 128, 308, 282, 424, (160, 112, 62), 4); rect(d, 196, 308, 214, 424, (204, 164, 106)); d.ellipse([108, 334, 152, 376], fill=g); d.ellipse([258, 334, 302, 376], fill=g)
    text(d, 704, 104, "\"BORROWING\"", 96, INK, 560); text(d, 704, 190, "WITHOUT ASKING", 74, INK, 560); text(d, 704, 268, "IS CALLED", 60, INK, 560); text(d, 704, 364, "STEALING", 122, RED, 560)
    text(d, 704, 460, "DON'T BE A RAT. WE HAVE ENOUGH RATS.", 34, INK, 560, "Bold"); return im

@poster
def Morale_Teamwork():
    im, d = page(INK); rect(d, 40, 40, W - 40, 330, (170, 104, 58)); dot(d, 800, 250, 92, YEL); poly(d, [(40, 330), (40, 250), (300, 210), (560, 262), (984, 226), (984, 330)], (72, 60, 50)); rect(d, 0, 331, W, H, INK)
    for i, x in enumerate((180, 300, 420, 540)): man(d, x, 140 + (i % 2) * 6, .88, INK, ((-50, 60), (54, 60)) if i else ((-50, 60), (40, -40)))
    rect(d, 590, 236, 700, 322, (150, 104, 58)); text(d, W / 2, 388, "T E A M W O R K", 76, CREAM, W - 160); text(d, W / 2, 454, "because overtime is expensive", 44, YEL, W - 240, "Bold"); return im
@poster
def Morale_HangIn():
    im, d = page(BLUE); rect(d, 50, 56, 470, 76, RUSTC); line(d, [(252, 76), (252, 116)], INK, 10); o = (196, 120, 56)
    line(d, [(212, 84), (222, 200)], o, 26); line(d, [(292, 84), (282, 200)], o, 26); d.ellipse([196, 168, 308, 416], fill=o); dot(d, 252, 178, 62, o); poly(d, [(196, 156), (196, 92), (240, 124)], o); poly(d, [(308, 156), (308, 92), (264, 124)], o)
    for x in (230, 274): dot(d, x, 170, 15, CREAM); dot(d, x, 174, 8, INK)
    poly(d, [(244, 194), (260, 194), (252, 204)], INK); d.arc([236, 206, 268, 232], 180, 360, fill=INK, width=5); line(d, [(226, 400), (220, 458)], o, 24); line(d, [(278, 400), (284, 458)], o, 24); line(d, [(300, 372), (356, 400), (344, 444)], o, 17)
    text(d, 722, 150, "HANG IN", 126, CREAM, 540); text(d, 722, 266, "THERE", 126, CREAM, 540); text(d, 722, 368, "NOBODY ELSE APPLIED.", 52, YEL, 540); text(d, 722, 440, "your break ended 4 minutes ago", 34, CREAM, 520, "Mark"); return im
@poster
def Morale_Dream():
    im, d = page(INK); rect(d, 40, 36, W - 40, 318, (92, 112, 132))
    poly(d, [(40, 318), (260, 120), (400, 242), (560, 74), (800, 318)], (60, 68, 76)); poly(d, [(560, 74), (516, 120), (548, 134), (570, 118), (600, 134), (606, 120)], CREAM); poly(d, [(600, 318), (820, 168), (984, 282), (984, 318)], (74, 82, 88))
    rect(d, 690, 190, 760, 318, (124, 112, 96), 6); dot(d, 725, 222, 25, CREAM); line(d, [(725, 222), (725, 206)], INK, 4); line(d, [(725, 222), (737, 228)], INK, 4); rect(d, 704, 262, 746, 272, INK)
    text(d, W / 2, 382, "D R E A M   B I G", 84, CREAM, W - 200); text(d, W / 2, 452, "then clock back in", 46, YEL, W - 300, "Bold"); return im
@poster
def Morale_Valued():
    im, d = page(CREAM); rect(d, 64, 84, 388, 428, INK, 14); rect(d, 78, 98, 374, 414, (190, 184, 166), 8); rect(d, 78, 98, 374, 158, RED, 6); text(d, 226, 130, "EMPLOYEE", 38, CREAM, 270)
    dot(d, 226, 240, 40, INK); d.pieslice([148, 276, 304, 432], 180, 360, fill=INK); rect(d, 78, 356, 374, 414, CREAM); text(d, 226, 385, "No. 004471-B", 34, INK, 270, "Bold"); rect(d, 196, 70, 256, 88, (150, 140, 120), 6)
    text(d, 704, 106, "YOU ARE", 88, INK, 540); text(d, 704, 190, "A VALUED", 88, INK, 540); rect(d, 452, 246, 956, 344, INK, 4); text(d, 704, 294, "[NAME HERE]", 76, YEL, 470)
    text(d, 704, 396, "YOUR SMILE COSTS US NOTHING.", 40, RED, 540); foot(d, "HUMAN RESOURCES  -  WE HAVE A FORM FOR THAT", INK, CREAM); return im

ROOMS = {"BuyerOffice": ("BUYER'S OFFICE", BLUE), "HrOffice": ("HR OFFICE", GREEN), "BreakRoom": ("BREAK ROOM", RUSTC), "Restroom": ("RESTROOM", (70, 78, 86)), "MaintenanceShop": ("MAINTENANCE SHOP", YEL)}
def room(name, col, seed):
    w, h = 1024, 292; im = Image.new("RGB", (w, h), CREAM); d = ImageDraw.Draw(im); fg = INK if col == YEL else CREAM
    rect(d, 16, 16, w - 16, h - 16, col, 22); d.rounded_rectangle([32, 32, w - 32, h - 32], 14, outline=fg, width=7); text(d, w / 2, h / 2 + 4, name, 170, fg, w - 190)
    return dingy(im, seed, [(58, h // 2), (w - 58, h // 2)], False, .3)

if __name__ == "__main__":
    for i, (n, f) in enumerate(POSTERS.items()): dingy(f(), 100 + i * 7, BOLTS).save(f"{OUT}/{n}.png")
    for i, (n, (t, c)) in enumerate(ROOMS.items()): room(t, c, 500 + i * 7).save(f"{OUT}/Room_{n}.png")
    print(len(POSTERS), "billboards,", len(ROOMS), "door signs")
