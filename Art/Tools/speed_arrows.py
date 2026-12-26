"""Top bar speed pictures: the regular play arrow, coloured by speed (Mr Savage's palette, 2026-12-26).
Run from the project folder: python Art/Tools/speed_arrows.py [output folder]
Sources: Art/SpeedIcons (the first green arrow and yellow pause bars)."""
import colorsys, sys
from PIL import Image

ICONS = "Assets/_Project/Resources/UI/Icons/Tools/"
OUT = (sys.argv[1] if len(sys.argv) > 1 else ICONS).rstrip("/") + "/"
W, H = 360, 252                                   # the button's picture area is 40 x 28
# name: (colour, arrows, height)
SPEEDS = {
    "quarter": ((193, 199, 167), 1, 150),
    "half":    ((255, 174, 201), 1, 190),
    "1x":      ((211, 224, 207), 1, 246),
    "2x":      ((255, 128, 39), 2, 200),
    "5x":      ((255, 8, 30), 3, 190),
    "10x":     ((136, 0, 21), 4, 180),
}
PAUSE = (252, 236, 218)


def load(name):
    im = Image.open(f"Art/SpeedIcons/{name}_source.png").convert("RGBA")
    return im.crop(im.getbbox())


def tinted(src, colour, hues, base):
    """The face takes the new colour and keeps its light and shade; outline and white rim stay.
    hues = the face's hue range in the source, base = its usual brightness there."""
    im = src.copy()
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            if a and s > 0.12 and hues[0] < h < hues[1] and v > 0.3:
                light = (0.3 * r + 0.59 * g + 0.11 * b) / base
                if light <= 1:
                    c = [k * light for k in colour]
                else:                                   # the shine: towards white
                    c = [k + (255 - k) * min(1, (light - 1) * 1.6) for k in colour]
                px[x, y] = tuple(round(k) for k in c) + (a,)
    return im


arrow = load("arrow")
bars = tinted(load("pause"), PAUSE, (0.03, 0.2), 200)
bars = bars.resize((round(bars.width * 215 / bars.height), 215), Image.LANCZOS)
out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
out.alpha_composite(bars, ((W - bars.width) // 2, (H - 215) // 2))
out.save(OUT + "speed_pause.png")

for name, (colour, count, height) in SPEEDS.items():
    a = tinted(arrow, colour, (0.2, 0.5), 155)
    a = a.resize((round(a.width * height / a.height), height), Image.LANCZOS)
    step = 0 if count == 1 else min(round(a.width * 0.62), (W - 4 - a.width) // (count - 1))
    left = (W - a.width - step * (count - 1)) // 2
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    for i in reversed(range(count)):             # the left one on top, so every tip shows
        out.alpha_composite(a, (left + i * step, (H - height) // 2))
    out.save(OUT + f"speed_{name}.png")
