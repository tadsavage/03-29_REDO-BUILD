"""Colonel Chen's EASY GRIP Tools: four wall calendars for the maintenance shop (2026-12-25): python Art/Tools/shop_calendars.py [out folder]
The pictures are Mr Savage's own sheet (shop_calendars.webp); header, dates and slogans are set here. Then in Unity: Tools > Rooms > Build Shop Pieces."""
import calendar, math, os, sys
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, "..", "..")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "_Project", "Resources", "Maintenance")
os.makedirs(OUT, exist_ok=True)
FONTS = os.path.join(ROOT, "Assets", "_Project", "Resources", "Resource_Fonts")
bold = lambda z: ImageFont.truetype(os.path.join(FONTS, "WorkSans-Bold.ttf"), z)
fat = lambda z: ImageFont.truetype(os.path.join(FONTS, "LilitaOne-Regular.ttf"), z)
SHEET = Image.open(os.path.join(HERE, "shop_calendars.webp")).convert("RGB")
W, H, M = 768, 1000, 26
NAVY, RED, CREAM, INK = (34, 58, 84), (178, 34, 30), (245, 236, 212), (38, 34, 32)
PAGES = [("June", 6, (53, 106, 459, 427), "GET A GRIP!", CREAM), ("August", 8, (565, 106, 971, 427), "HANDLES ANY LOAD!", CREAM),
         ("October", 10, (53, 617, 459, 938), "NEVER SLIPS, NEVER QUITS!", CREAM), ("December", 12, (565, 617, 971, 938), "EASY ON COLD HANDS!", (226, 238, 244))]

def fit(d, text, font, wide, size):
    while d.textlength(text, font=font(size)) > wide: size -= 1
    return font(size)
def star(d, x, y, r, c):
    d.polygon([(x + (r if i % 2 == 0 else r * .42) * math.sin(i * math.pi / 5), y - (r if i % 2 == 0 else r * .42) * math.cos(i * math.pi / 5)) for i in range(10)], fill=c)
def lines(d, text, font, wide):
    out = [""]
    for w in text.split():
        t = (out[-1] + " " + w).strip()
        if d.textlength(t, font=font) <= wide: out[-1] = t
        else: out.append(w)
    return out

for name, month, box, slogan, paper in PAGES:
    im = Image.new("RGB", (W, H), paper); d = ImageDraw.Draw(im)
    d.rectangle((M, M, W - M, 206), fill=NAVY)
    d.text((W / 2, 68), "COLONEL CHEN'S", font=fat(60), fill=(250, 206, 70), anchor="mm")
    for x in (M + 62, W - M - 62): star(d, x, 68, 30, (250, 206, 70))
    d.text((W / 2, 150), "EASY GRIP TOOLS", font=fit(d, "EASY GRIP TOOLS", fat, W - 2 * M - 40, 100), fill=(255, 250, 236), anchor="mm")
    wide = W - 2 * M; pic = SHEET.crop(box); tall = round(wide * pic.height / pic.width)
    im.paste(pic.resize((wide, tall), Image.LANCZOS), (M, 206)); y = 206 + tall
    d.rectangle((M, 206, W - M, y), outline=NAVY, width=4)
    d.text((M + 6, y + 12), f"{name.upper()} 1954", font=bold(24), fill=INK)
    rows = calendar.Calendar(firstweekday=6).monthdayscalendar(1954, month); step = min(24, (H - 14 - y - 66) / len(rows))
    for i, c in enumerate("SMTWTFS"): d.text((M + 22 + i * 42, y + 54), c, font=bold(17), fill=RED if i == 0 else INK, anchor="mm")
    for r, week in enumerate(rows):
        for i, n in enumerate(week):
            if n: d.text((M + 22 + i * 42, y + 78 + r * step), str(n), font=bold(20), fill=RED if i == 0 else INK, anchor="mm")
    left, right = M + 312, W - M; f = fat(54); ls = lines(d, slogan, f, right - left)
    while len(ls) * f.size > 118: f = fat(f.size - 2); ls = lines(d, slogan, f, right - left)
    for i, s in enumerate(ls): d.text(((left + right) / 2, y + 74 + (i - (len(ls) - 1) / 2) * f.size * 1.02), s, font=f, fill=RED, anchor="mm")
    d.text(((left + right) / 2, H - 34), "ASK YOUR TOOL MAN FOR THE COLONEL", font=fit(d, "ASK YOUR TOOL MAN FOR THE COLONEL", bold, right - left, 20), fill=INK, anchor="mm")
    im.save(os.path.join(OUT, f"Chen{name}.png"))
