"""Makes the sounds of the level-up show and the trait wheel. Run from the project root: python Art/Tools/levelup_fx.py"""
import os
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt
OUT = "Assets/_Project/Resources/Skills/"; SR = 44100
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(4)
def save(name, x, peak):
    n = int(SR * .03); x[-n:] *= np.linspace(1, 0, n)
    wavfile.write(OUT + name + ".wav", SR, (np.tanh(x / np.abs(x).max() * 1.3) / np.tanh(1.3) * peak * 32767).astype(np.int16))
def T(s): return np.arange(int(SR * s)) / SR
def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], "band", fs=SR, output="sos"), x)
def low(x, f): return sosfilt(butter(2, f, "low", fs=SR, output="sos"), x)
class Track:
    def __init__(s, n): s.x = np.zeros(int(SR * n))
    def add(s, at, g, p): i = int(at * SR); n = min(len(p), len(s.x) - i); s.x[i:i+n] += g * p[:n]
def snare(): t = T(.16); return band(rng.standard_normal(len(t)), 1200, 7500) * np.exp(-t * 30) + .6 * np.sin(2*np.pi*190*t) * np.exp(-t * 45)
def kick(): t = T(.4); return np.sin(2*np.pi*(48*t + 5.5*(1 - np.exp(-t*26)))) * np.exp(-t * 9)
def crash(s=2.2): t = T(s); return band(rng.standard_normal(len(t)), 3500, 14000) * np.exp(-t * 2.4)
def brass(f, s):
    """A little section: three slightly detuned horns whose tone opens as they push."""
    t = T(s); x = np.zeros(len(t)); env = np.minimum(1, t / .035) * np.minimum(1, (s - t) / .06) * (.75 + .25 * np.exp(-t * 7))
    for d in (.996, 1, 1.0045):
        ph = 2*np.pi*f*d*t + .012*f/100*np.sin(2*np.pi*5.4*t) * np.minimum(1, t * 3)
        for k in range(1, 13): x += np.sin(k*ph + d*9) / k**.85 * np.exp(-(k-1) * (.16 + .5*np.exp(-t*30)))
    return x * env
def bell(f, s=1.2, d=5): t = T(s); return sum(a*np.sin(2*np.pi*f*m*t)*np.exp(-t*d*k) for m, a, k in ((1,1,1),(2.01,.5,1.7),(3.03,.25,2.6),(4.6,.12,4)))
N = lambda n: 440 * 2 ** ((n - 69) / 12)
m = Track(7.4)
for k in range(26): m.add(.04 + k * .034, .10 + .45 * (k / 25) ** 1.6, snare())      # drum roll
def hit(at, notes, s, g=1.0):
    for n in notes: m.add(at, .17 * g, brass(N(n), s))
    m.add(at, .15 * g, brass(N(notes[0] - 12), s)); m.add(at, 1.1 * g, kick()); m.add(at, .7 * g, snare())
C, F, G, C2 = (60, 64, 67, 72), (65, 69, 72, 77), (67, 71, 74, 79), (67, 72, 76, 84)
hit(1.00, C, .16); hit(1.20, C, .16); hit(1.40, C, .16); hit(1.62, F, .42); m.add(1.62, .45, crash(1.4))
hit(2.10, G, .20); hit(2.34, G, .34); hit(2.74, C2, 1.45, 1.15); m.add(2.74, .8, crash(2.6))
for k in range(26): m.add(2.8 + k * .068, .13, bell(N([84, 88, 91, 96][k % 4] + (12 if k % 8 > 3 else 0)), .7, 8))   # casino bells
for k in range(14): m.add(4.35 + k * .05, .08 + .03 * k, snare())                      # the build-up to the hit
t = T(1.0); m.add(4.35, .5, np.sin(2*np.pi*(180*t + 330*t*t)) * t * .7)
hit(5.30, (60, 67, 72, 76, 79), 1.5, 1.2); m.add(5.30, 1.0, crash(2.1))
for k, n in enumerate((96, 100, 103, 108)): m.add(5.34 + k * .07, .22, bell(N(n), 1.7, 2.6))
d = int(SR * .031); e = low(m.x, 5200)                                                      # a small room
for k, g in ((1, .22), (2.3, .15), (3.7, .10), (5.9, .07)): i = int(d * k); m.x[i:] += g * e[:-i]
save("LevelUpMusic", m.x, .82)
t = T(.9); w = band(rng.standard_normal(len(t)), 300, 5000); a = (t / .8) ** 2 * (t < .8) + (t >= .8) * np.exp(-(t - .8) * 50)
save("PointWhoosh", w * a + .4 * np.sin(2*np.pi*(120*t + 420*t**2.4)) * a, .6)
g = Track(1.8); t = T(.25); g.add(0, 1.4, band(rng.standard_normal(len(t)), 900, 12000) * np.exp(-t * 28)); g.add(0, 1.2, kick())
for k in range(70):
    at = rng.exponential(.22)
    if at < 1.4: g.add(at + .01, rng.uniform(.06, .34) * np.exp(-at), bell(rng.uniform(2400, 8200), .28, rng.uniform(16, 40)))
save("GlassBreak", g.x, .75)
# the trait wheel: a tick per tile, a happy end, a sad one
t = T(.05); save("WheelTick", band(rng.standard_normal(len(t)), 1500, 6000) * np.exp(-t * 160) + .8 * np.sin(2*np.pi*1150*t) * np.exp(-t * 110), .5)
w = Track(1.6)
for k, n in enumerate((72, 76, 79, 84)): w.add(k * .085, .5, bell(N(n), 1.1, 4))
for n in (60, 64, 67, 72): w.add(.34, .10, brass(N(n), .7))
save("WheelGood", w.x, .7)
w = Track(1.7)
for k, n in enumerate((58, 57, 56)): w.add(k * .27, .3, brass(N(n), .24))
t = T(.75); ph = 2*np.pi*np.cumsum(N(55) * 2 ** (-(t / .75) * 2 / 12) * (1 + .02*np.sin(2*np.pi*6*t))) / SR
w.add(.81, .3, sum(np.sin(k*ph) / k for k in range(1, 9)) * np.minimum(1, t / .03) * np.minimum(1, (.75 - t) / .15))
save("WheelBad", w.x, .6)
