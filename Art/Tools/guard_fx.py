"""Icons and sounds of the guard patrol (2026-12-25): python Art/Tools/guard_fx.py -> Resources/Guard. Unity picks them up by itself."""
import os, wave
import numpy as np
from PIL import Image, ImageDraw
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_Project", "Resources", "Guard")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(5); R = 44100
S = 6  # drawn six times too big, then shrunk
BLACK, DARK, GREY, YEL, RED, BLUE, BROWN, GREEN, ORANGE = "#26282d", "#555a62", "#aab0b8", "#f7c31e", "#e0342c", "#8fd2f2", "#8a552b", "#46c766", "#f0741a"

def bubble():
    im = Image.new("RGBA", (128 * S, 152 * S)); d = ImageDraw.Draw(im); k = lambda *a: [v * S for v in a]
    edge = "#a3c3ee"
    for box in ((30, 104, 74, 136), (62, 116, 94, 146)): d.ellipse(k(*box), fill=edge)
    d.rounded_rectangle(k(0, 0, 127, 117), 16 * S, fill=edge); d.rounded_rectangle(k(8, 8, 119, 109), 10 * S, fill="white")
    for box in ((46, 114, 68, 134), (72, 124, 90, 142)): d.ellipse(k(*box), fill="white")
    return im, d, k
def line(d, pts, w, c):
    p = [(x * S, y * S) for x, y in pts]; d.line(p, fill=c, width=w * S, joint="curve")
    for x, y in p: d.ellipse([x - w * S / 2, y - w * S / 2, x + w * S / 2, y + w * S / 2], fill=c)
def save(name, im): im.resize((128, 152), Image.LANCZOS).save(os.path.join(OUT, name + ".png"))

im, d, k = bubble()                                                     # radar gun
d.polygon(k(48, 60, 66, 60, 58, 98, 42, 98), fill=DARK); d.rounded_rectangle(k(34, 30, 84, 62), 5 * S, fill=YEL); d.rectangle(k(28, 35, 36, 57), fill=BLACK)
d.polygon(k(84, 36, 104, 26, 104, 66, 84, 56), fill=BLACK); save("IconRadar", im)
im, d, k = bubble()                                                     # salute: a badge star
import math
pts = [v for i in range(10) for v in (64 + math.sin(i * math.pi / 5) * (40 if i % 2 == 0 else 19), 59 - math.cos(i * math.pi / 5) * (40 if i % 2 == 0 else 19))]
d.polygon(k(*pts), fill=YEL); d.ellipse(k(53, 48, 75, 70), fill="#d99a10"); save("IconSalute", im)
im, d, k = bubble()                                                     # notepad and pencil
d.rounded_rectangle(k(30, 24, 82, 98), 4 * S, fill="#2f62b5"); d.rectangle(k(35, 32, 78, 94), fill="#f1f1ea")
for y in (48, 60, 72, 84): d.rectangle(k(41, y, 72, y + 3), fill="#7fb5e8")
for x in range(37, 80, 9): d.rectangle(k(x, 19, x + 3, 33), fill=BLACK)
line(d, [(100, 34), (76, 80)], 10, YEL); d.polygon(k(71.5, 77.5, 80.5, 82.5, 69, 93), fill="#e8c08a"); d.polygon(k(70, 87, 73, 88.5, 69, 93), fill=BLACK); save("IconNotepad", im)
im, d, k = bubble()                                                     # cigarette
d.polygon(k(24, 76, 78, 76, 78, 90, 24, 90), fill="#ecece6"); d.polygon(k(24, 76, 44, 76, 44, 90, 24, 90), fill="#dd9d4c"); d.rectangle(k(78, 76, 90, 90), fill=RED)
line(d, [(86, 66), (78, 54), (92, 44), (84, 28)], 7, "#b9bfc7"); save("IconSmoke", im)
im, d, k = bubble()                                                     # sniffing: a mug with steam
d.ellipse(k(74, 58, 102, 86), fill=RED); d.ellipse(k(81, 65, 95, 79), fill="white"); d.rounded_rectangle(k(34, 52, 84, 98), 6 * S, fill=RED)
for x in (46, 59, 72): line(d, [(x, 44), (x + 5, 37), (x - 2, 30), (x + 3, 21)], 5, "#b9bfc7")
save("IconSniff", im)
im, d, k = bubble()                                                     # nightstick
line(d, [(36, 90), (94, 28)], 14, BLACK); line(d, [(54, 71), (40, 57)], 10, DARK); line(d, [(40, 57), (37, 54)], 15, BLACK); save("IconBaton", im)
im, d, k = bubble()                                                     # sneaking: two eyes looking sideways
for x in (22, 67): d.ellipse(k(x, 30, x + 39, 88), fill=BLACK); d.ellipse(k(x + 4, 34, x + 35, 84), fill="white"); d.ellipse(k(x + 17, 50, x + 34, 72), fill=BLACK)
save("IconSneak", im)
im, d, k = bubble()                                                     # magnifying glass
line(d, [(74, 72), (98, 95)], 13, BROWN); d.ellipse(k(26, 20, 84, 78), fill=DARK); d.ellipse(k(34, 28, 76, 70), fill=BLUE); line(d, [(44, 47), (53, 38)], 5, "white"); save("IconBadge", im)
im, d, k = bubble()                                                     # soda, forbidden
d.polygon(k(42, 42, 86, 42, 80, 98, 48, 98), fill="#f4f3ec")
for x0, x1 in ((50, 57), (64, 71), (78, 84)): d.polygon(k(x0, 42, x1, 42, 64 + (x1 - 64) * .73, 98, 64 + (x0 - 64) * .73, 98), fill=RED)
d.rounded_rectangle(k(38, 34, 90, 44), 3 * S, fill=GREY); line(d, [(66, 34), (69, 20), (80, 17)], 5, RED)
d.ellipse(k(18, 14, 110, 106), outline=RED, width=7 * S); line(d, [(33, 28), (95, 92)], 7, RED); save("IconConfiscate", im)

def t(s): return np.arange(int(R * s)) / R
def hiss(n, lo, hi):
    f = np.fft.rfft(rng.normal(size=n)); q = np.fft.rfftfreq(n, 1 / R); f[(q < lo) | (q > hi)] = 0; x = np.fft.irfft(f, n); return x / np.abs(x).max()
def wav(name, x, peak=.7):
    x = x / np.abs(x).max() * peak; e = int(R * .006); x[:e] *= np.linspace(0, 1, e); x[-e:] *= np.linspace(1, 0, e)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype("<i2").tobytes())
def put(x, at, y): a = int(R * at); n = min(len(y), len(x) - a); x[a:a + n] += y[:n]
q = t(.55); x = np.sin(2 * np.pi * 1850 * q) * ((q < .09) | ((q > .15) & (q < .24)) | (q > .30)); wav("RadarBeep", np.tanh(x * 2), .35)
def knock(f, s=.25): u = t(s); return (np.sin(2 * np.pi * f * u) + .5 * np.sin(2 * np.pi * f * 2.7 * u)) * np.exp(-u * 26) + hiss(len(u), 1500, 7000) * np.exp(-u * 120) * .5
x = np.zeros(int(R * 1.1))
for at, f, g in ((.0, 620, 1), (.21, 700, .7), (.36, 660, .5), (.46, 720, .35), (.53, 690, .22)): put(x, at, knock(f) * g)
wav("BatonDrop", x); wav("BatonSlap", knock(330, .2), .5)
x = np.zeros(int(R * 1.3))
for at in (.0, .32, .64): u = t(.2); put(x, at, hiss(len(u), 700, 4200) * np.sin(np.pi * u / .2) ** 1.5)
wav("Sniff", x, .5)
x = np.zeros(int(R * 1.2))
for i in range(9): u = t(.09); put(x, i * .125, hiss(len(u), 2500, 9000) * np.sin(np.pi * u / .09) * rng.uniform(.5, 1))
wav("Scribble", x, .35)
u = t(.16); wav("Stomp", np.sin(2 * np.pi * 95 * u) * np.exp(-u * 30) + hiss(len(u), 200, 2500) * np.exp(-u * 45) * .5, .7)
u = t(.75); trill = .5 + .5 * np.sin(2 * np.pi * 27 * u); wav("Whistle", (np.sin(2 * np.pi * np.cumsum(2550 + 90 * np.sin(2 * np.pi * 27 * u)) / R) * (.45 + .55 * trill) + .08 * hiss(len(u), 2000, 6000)) * np.minimum(1, (u[-1] - u) * 12), .35)
sheet = Image.new("RGBA", (9 * 134, 152), "#5a6e82")
for i, n in enumerate(("Radar", "Salute", "Notepad", "Smoke", "Sniff", "Baton", "Sneak", "Badge", "Confiscate")): a = Image.open(os.path.join(OUT, f"Icon{n}.png")); sheet.paste(a, (i * 134, 0), a)
if os.environ.get("SHEET"): sheet.save(os.environ["SHEET"])
