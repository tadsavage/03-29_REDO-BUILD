"""Sounds of the payday show (laugh tracks, applause, music, cash register), into Assets/_Project/Resources/Payday.
Run from the project root: python Art/Tools/payday_fx.py [other folder]      (needs numpy and scipy)"""
import os, sys, wave
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve, lfilter

R = 32000
OUT = sys.argv[1] if len(sys.argv) > 1 else "Assets/_Project/Resources/Payday"
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(11)


def filt(x, hz, kind, order=2): return sosfilt(butter(order, hz, kind, fs=R, output="sos"), x)
def secs(n): return np.arange(int(n * R)) / R


def add(y, at, x, g=1.0):
    i = int(at * R)
    if i >= len(y): return
    x = x[: len(y) - i]; y[i:i + len(x)] += g * x


def room(x, wet, seconds, dark=3500):
    t = secs(seconds)
    ir = filt(rng.standard_normal(len(t)) * np.exp(-t * 6.9 / seconds), dark, "lowpass")
    return x + wet * fftconvolve(x, ir / np.sqrt((ir ** 2).sum()))[: len(x)]


def save(name, x, peak=.9, fade=.25):
    n = int(fade * R); x = x.copy(); x[-n:] *= np.linspace(1, 0, n) ** 1.5
    x = x / np.abs(x).max() * peak
    with wave.open(f"{OUT}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((x * 32767).astype("<i2").tobytes())
    print(f"{name}: {len(x) / R:.2f} s, rms {np.sqrt((x ** 2).mean()):.3f}")


# ── voices: a buzzing throat through the resonances of a mouth ──
AH = ((780, 90, 1.), (1250, 110, .55), (2600, 170, .22), (3500, 250, .1))
EH = ((580, 80, 1.), (1750, 120, .45), (2500, 170, .25), (3500, 250, .1))
OO = ((400, 80, 1.), (950, 110, .4), (2300, 170, .1))


def mouth(x, vowel, size):
    y = np.zeros_like(x)
    for f, bw, g in vowel:
        r = np.exp(-np.pi * bw / R); th = 2 * np.pi * f * size / R
        y += g * lfilter([1 - r], [1, -2 * r * np.cos(th), r * r], x) * (f / 500)
    return y


def throat(f0):
    ph = np.cumsum(f0) / R; p = ph % 1
    return np.where(p < .6, np.sin(np.pi * p / .6) ** 2, 0) - .3 + .02 * rng.standard_normal(len(p))


def laugh(woman, beats, rate, vowel, loud=1.0):
    """ha-ha-ha: every beat starts with breath, then the voice; pitch and strength sink towards the end."""
    f = rng.uniform(250, 400) if woman else rng.uniform(125, 215)
    size = rng.uniform(1.08, 1.2) if woman else rng.uniform(.92, 1.04)
    n = int((beats / rate + .5) * R); f0 = np.zeros(n) + f; v = np.zeros(n); h = np.zeros(n); at = .02
    for k in range(beats):
        u = k / max(1, beats - 1); d = (1 + .25 * u) * rng.uniform(.93, 1.07) / rate
        i, m = int(at * R), int(d * R); t = np.linspace(0, 1, m)
        a = (1 - .6 * u) * rng.uniform(.8, 1.1) * (.7 if k == 0 else 1)
        f0[i:i + m] = f * (1.18 - .33 * u) * rng.uniform(.96, 1.05) * (1.08 - .16 * t)
        v[i:i + m] = a * np.clip((t - .28) / .1, 0, 1) * np.clip((.78 - t) / .28, 0, 1)
        h[i:i + m] = a * np.clip(t / .1, 0, 1) * np.clip((.42 - t) / .2, 0, 1) + a * .25 * np.clip((t - .7) / .1, 0, 1) * np.clip((1 - t) / .2, 0, 1)
        at += d
    k = np.hanning(int(.008 * R)); k /= k.sum()
    x = throat(np.convolve(f0, k, "same")) * np.convolve(v, k, "same") + .16 * rng.standard_normal(n) * np.convolve(h, k, "same")
    y = mouth(np.diff(x, prepend=0) * 4 + .25 * x, vowel, size)      # the edge of the voice is what carries the "ha"
    return loud * y / (np.abs(y).max() + 1e-9)


def crowd_laugh(length, people, swell, second):
    y = np.zeros(int(length * R))
    for k in range(people):
        woman = rng.random() < .5; near = 1. if k < 5 else rng.uniform(.1, .55)      # five people right by the microphone, the rest behind them
        at = swell * rng.beta(1.6, 2.6) * (.6 if k < 5 else 1)
        for bout in range(2 if rng.random() < second else 1):
            beats = int(rng.integers(4, 11) if bout == 0 else rng.integers(3, 6))
            x = laugh(woman, beats, rng.uniform(4.6, 6.0), AH if rng.random() < .7 else EH, near * (1 if bout == 0 else .5))
            add(y, at, x); at += len(x) / R + rng.uniform(.0, .4)
    return y


def plink(base=2500, length=.6):
    t = secs(length); x = np.zeros_like(t)
    for m, a, d in ((1, 1, 11), (1.52, .7, 15), (2.41, .5, 22), (3.17, .3, 32)): x += a * np.sin(2 * np.pi * base * m * t) * np.exp(-t * d)
    return x * (1 - np.exp(-t * 4000))


# One lonely coin hits the floor, bounces, and the studio audience loses it.
for i, (n, people, swell, second) in enumerate(((4.4, 34, 1.3, .5), (3.6, 22, .9, .3), (5.0, 46, 1.7, .7))):
    y = room(crowd_laugh(n - .75, people, swell, second), .14, .5)
    z = np.zeros(int(n * R)); add(z, .75, y / np.percentile(np.abs(y), 99.8))
    for at, g in ((.30, .55), (.52, .32), (.65, .2), (.73, .12), (.78, .08)): add(z, at, plink(2450 + 60 * i), g * .5)
    save(f"Laugh{i + 1}", np.tanh(z * .9), .85, .7)


# ── applause ──
def clap():
    t = secs(.05); f = rng.uniform(750, 2300)
    x = rng.standard_normal(len(t)) * (np.exp(-t * rng.uniform(110, 230)) + .25 * np.exp(-t * 60))
    return filt(x, [f * .6, min(f * 1.9, 9000)], "bandpass", 1)


def whistle(length):
    t = secs(length); u = t / length
    f = 1750 + 900 * np.sin(np.pi * np.clip(u * 1.25, 0, 1)) + 25 * np.sin(2 * np.pi * 7 * t)
    return np.sin(2 * np.pi * np.cumsum(f) / R) * np.clip(t / .04, 0, 1) * np.clip((length - t) / .1, 0, 1)


def woo(woman):
    d = rng.uniform(.7, 1.3); t = secs(d); u = t / d; f = (rng.uniform(330, 480) if woman else rng.uniform(190, 290))
    return mouth(throat(f * (1 + .5 * np.sin(np.pi * u ** .7))), OO, 1.12 if woman else 1.) * np.clip(t / .08, 0, 1) * np.clip((d - t) / .3, 0, 1)


def applause(length, people, cheers, whistles):
    y = np.zeros(int(length * R))
    for _ in range(people):
        at = .5 * rng.beta(1.2, 3); stop = length * rng.uniform(.62, 1.0); step = 1 / rng.uniform(3.6, 5.6); g = rng.uniform(.25, 1) ** 1.6; c = [clap() for _ in range(3)]
        while at < stop:
            add(y, at, c[rng.integers(3)], g * rng.uniform(.7, 1.1) * min(1, (length - at) / 2.2)); at += step * rng.uniform(.9, 1.1)
    top = np.percentile(np.abs(y), 99.5)
    for _ in range(cheers):
        x = woo(rng.random() < .5); add(y, rng.uniform(.05, length * .55), x / np.abs(x).max(), top * rng.uniform(.25, .6))
    for _ in range(whistles): add(y, rng.uniform(.4, length * .5), whistle(rng.uniform(.45, .7)), top * rng.uniform(.12, .22))
    return room(y, .35, 1.1, 5000)


save("Applause", applause(8.6, 110, 16, 4), .85, 1.4)
save("Claps", applause(3.4, 26, 3, 1), .7, .9)


# ── cash register ──
def bell(f, length=1.3, d=4.):
    t = secs(length)
    return sum(a * np.sin(2 * np.pi * f * m * t) * np.exp(-t * d * k) for m, a, k in ((1, 1, 1), (2.01, .5, 1.5), (3.02, .25, 2.2), (4.3, .15, 4))) * (1 - np.exp(-t * 1500))


def clunk(f, n=.12):
    t = secs(n)
    return (np.sin(2 * np.pi * f * t) + .8 * filt(rng.standard_normal(len(t)), 4500, "lowpass")) * np.exp(-t * 45)


y = np.zeros(int(1.9 * R))
for at, f, g in ((0, 240, .6), (.07, 310, .5), (.13, 200, .8)): add(y, at, clunk(f), g)
add(y, .19, bell(2093), .8); add(y, .19, bell(2637), .5); add(y, .30, clunk(120, .2), .7)
for k in range(9): add(y, .34 + .05 * k + rng.uniform(0, .02), plink(rng.uniform(2300, 3400), .3), .16)
save("ChaChing", room(y, .15, .4), .8)


# ── the band: 132 beats a minute, swinging ──
def brass(notes, d, bright=2800):
    t = secs(d); y = np.zeros(len(t))
    for f in notes:
        for det in (-.004, 0, .0045):
            y += 2 * ((np.cumsum(f * (1 + det) * (1 - .04 * np.exp(-t * 30)) * (1 + .003 * np.sin(2 * np.pi * 5.5 * t) * np.clip(t - .2, 0, 1))) / R + rng.random()) % 1) - 1
    y = filt(np.tanh(filt(y / len(notes), bright, "lowpass") * 1.5), bright * 1.6, "lowpass")
    return y * np.clip(t / .014, 0, 1) * np.clip((d - t) / .05, 0, 1) * (.75 + .25 * np.exp(-t * 6))


def bass(f, d):
    t = secs(d); return (np.sin(2 * np.pi * f * t) + .45 * np.sin(4 * np.pi * f * t) + .2 * np.sin(6 * np.pi * f * t)) * np.exp(-t * 3.5) * np.clip(t / .006, 0, 1) * np.clip((d - t) / .03, 0, 1)


def kick(): t = secs(.28); return np.sin(2 * np.pi * (52 * t + 1.6 * (1 - np.exp(-t * 32)))) * np.exp(-t * 11)
def snare(): t = secs(.2); return .5 * np.sin(2 * np.pi * 190 * t) * np.exp(-t * 28) + .75 * filt(rng.standard_normal(len(t)), 1400, "highpass") * np.exp(-t * 21)
def hat(d=.05): t = secs(d * 4); return filt(rng.standard_normal(len(t)), 7000, "highpass") * np.exp(-t / d)
def crash(): t = secs(2.2); return filt(rng.standard_normal(len(t)), 4500, "highpass") * np.exp(-t * 2.3)


N = lambda m: 440 * 2 ** ((m - 69) / 12)
beat = 60 / 132
def when(b): whole = np.floor(b); return .02 + beat * (whole + (b - whole) * (4 / 3 if b - whole == .5 else 1))      # off-beats are late: swing


def band():
    """Three bars and a last chord: C - F - G7, then up to C."""
    y = np.zeros(int(8.2 * R)); C, F, G = (60, 64, 67, 70), (60, 65, 69, 72), (59, 65, 67, 74)
    hits = [(0, C, .4), (1.5, C, .16), (2.5, C, .16), (3, (63, 67, 70, 75), .3), (4, F, .4), (5.5, F, .16), (6.5, F, .16), (7, (62, 65, 69, 74), .3),
            (8, G, .2), (8.5, G, .16), (9.5, G, .2), (10, (60, 64, 67, 76), .3), (11, (62, 65, 71, 77), .3), (12, (60, 64, 67, 72, 76, 79), 1.7)]
    for b, ch, d in hits: add(y, when(b), brass([N(m) for m in ch], d), .62)
    for b, m in ((0, 84), (.5, 88), (1, 91), (3.5, 91), (4, 89), (4.5, 93), (5, 96), (7.5, 96), (8, 95), (8.5, 98), (9, 95), (9.5, 91), (10, 95), (11, 98), (12, 100), (12.5, 103), (13, 108)): add(y, when(b), bell(N(m), .9, 6), .22)
    for b, m in enumerate((36, 40, 43, 45, 41, 45, 48, 50, 43, 47, 50, 47)): add(y, when(b), bass(N(m), beat * .95), .55)
    add(y, when(12), bass(N(36), 1.8), .8)
    for b in range(12):
        add(y, when(b), kick(), .75 if b % 2 == 0 else .35); add(y, when(b), hat(), .22); add(y, when(b + .5), hat(.03), .16)
        if b % 2: add(y, when(b), snare(), .5)
    for k in range(6): add(y, when(11) + k * beat / 6, snare(), .25 + .07 * k)
    for b in (0, 12): add(y, when(b), crash(), .35)
    add(y, when(12), kick(), 1.); add(y, when(12), snare(), .6)
    return room(y, .2, 1.0)


save("Music", band()[: int(7.8 * R)], .9, .6)
y = np.zeros(int(1.9 * R))
for at, ch, d in ((0, (60, 64, 67), .12), (.15, (60, 64, 67), .12), (.30, (60, 64, 67, 72, 76), .85)): add(y, at, brass([N(m) for m in ch], d), .6)
add(y, .30, kick(), .8); add(y, .30, crash(), .3)
save("Sting", room(y, .22, .8), .8)
