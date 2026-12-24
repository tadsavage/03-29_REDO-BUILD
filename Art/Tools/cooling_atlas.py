"""Paints the cooling unit's texture: 16 flat colours and the two pipe labels. Run from the project root, then Tools > Cooling > Build Cooling Unit."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/_Project/Models/Cooling/CoolingAtlas.png"
FONT = ROOT / "Assets/_Project/Resources/Resource_Fonts/WorkSans-Bold.ttf"
COLOURS = [  # same order as CoolingSetup.Swatch
    (176, 184, 190), (84, 92, 99), (146, 155, 162), (198, 205, 210),
    (62, 69, 76), (48, 54, 60), (150, 159, 166), (222, 80, 60),
    (128, 137, 145), (250, 200, 40), (24, 26, 30), (246, 186, 32),
    (46, 122, 200), (112, 120, 127), (40, 46, 52), (236, 240, 243),
]

img = Image.new("RGB", (512, 512), (236, 240, 243))
d = ImageDraw.Draw(img)
for i, c in enumerate(COLOURS):
    x, y = (i % 8) * 64, (i // 8) * 64
    d.rectangle([x, y, x + 63, y + 63], fill=c)


def label(top, text):
    arrow, gap, size = 74, 24, 88
    while True:  # as big as fits
        font = ImageFont.truetype(str(FONT), size)
        w = d.textlength(text, font=font)
        if w + gap + arrow <= 490:
            break
        size -= 2
    x = (512 - w - gap - arrow) / 2
    d.text((x, top + 64), text, font=font, fill=(24, 26, 30), anchor="lm")
    a = x + w + gap
    d.rectangle([a, top + 55, a + 42, top + 73], fill=(24, 26, 30))
    d.polygon([(a + 38, top + 34), (a + arrow, top + 64), (a + 38, top + 94)], fill=(24, 26, 30))


label(128, "AMMONIA")
label(256, "WATER")
OUT.parent.mkdir(parents=True, exist_ok=True)
img.save(OUT)
print("saved", OUT)
