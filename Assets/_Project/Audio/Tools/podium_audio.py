"""Sounds of the podium show, into Assets/_Project/Resources/Podium: Mr Savage's narration through a bad loudspeaker (the length of the recording is kept, the show is timed
to it), boat horns, fanfares, a drum roll.   python podium_audio.py recording.wav Assets/_Project/Resources/Podium      (needs numpy and scipy; m4a -> wav first)"""
import sys, wave
import numpy as np
from scipy.signal import butter, sosfilt, resample_poly, fftconvolve

R = 32000
rng = np.random.default_rng(7)
src, out = sys.argv[1], sys.argv[2]


def band(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, hi], "bandpass", fs=R, output="sos"), x)


def low(x, hz, order=2):
    return sosfilt(butter(order, hz, "lowpass", fs=R, output="sos"), x)


def hall(x, wet, seconds, slaps=()):
    """Slaps off the far walls, then a dark tail."""
    n = int(seconds * R)
    x = np.concatenate([x, np.zeros(n)])
    y = x.copy()
    for d, g in slaps:
        k = int(d * R)
        y[k:] += x[:-k] * g
    t = np.arange(n) / R
    ir = low(rng.standard_normal(n) * np.exp(-t * 6.9 / seconds), 2600)
    tail = fftconvolve(x, ir / np.sqrt((ir ** 2).sum()))[: len(x)]
    y = y + wet * tail
    y[-int(.3 * R):] *= np.linspace(1, 0, int(.3 * R))
    return y


def save(name, x, peak):
    x = x / np.abs(x).max() * peak
    with wave.open(f"{out}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R)
        w.writeframes((x * 32767).astype("<i2").tobytes())
    print(f"{name}: {len(x) / R:.2f} s, rms {np.sqrt((x ** 2).mean()):.3f}")


# ── the narrator ──
with wave.open(src) as w:
    rate, ch = w.getframerate(), w.getnchannels()
    v = np.frombuffer(w.readframes(w.getnframes()), "<i2").reshape(-1, ch).mean(1) / 32768
v = resample_poly(v, R, rate)
env = np.sqrt(low(v ** 2, 9, 1).clip(1e-9))
v = v * np.minimum(6.0, (0.16 / env) ** 0.7) * np.clip((env - 0.004) / 0.008, 0, 1)      # every word about as loud
v = band(v, 380, 3300)
v = v + 1.5 * band(v, 1250, 2300, 1)                                                      # the honk of a horn speaker
v = v / np.percentile(np.abs(v), 99.7)
v = 0.72 * np.tanh(4.5 * v) + 0.28 * np.clip(3.4 * v + 0.12, -0.55, 0.8)                   # overdriven and lopsided
v = band(v, 400, 3700)
save("Narration", hall(v, 0.30, 1.4, ((0.115, .36), (0.232, .20), (0.348, .11))), 0.95)


# ── brass and boats ──
def tone(freqs, length, attack, release, bright, bend=0.0, growl=0.0):
    t = np.arange(int(length * R)) / R
    y = np.zeros(len(t))
    for f in freqs:
        for det in (-.0035, 0, .004):
            hz = f * (1 + det) * (1 - bend * np.exp(-t * 14)) * (1 + .0025 * np.sin(2 * np.pi * 5.2 * t) * np.clip(t - .25, 0, 1))
            p = np.cumsum(hz) / R + rng.random()
            y += 2 * (p % 1) - 1
    y *= 1 + growl * np.sin(2 * np.pi * 27 * t)
    y = low(np.tanh(low(y / len(freqs), bright) * 1.4), bright * 1.6)
    return y * np.clip(t / attack, 0, 1) * np.clip((length - t) / release, 0, 1)


def horn(length):
    y = tone((98, 146.8, 196.6), length, .035, .09, 950, .10, .10)
    air = band(rng.standard_normal(len(y)), 500, 2600) * .10 * np.clip(np.arange(len(y)) / (.02 * R), 0, 1) * np.clip((len(y) - np.arange(len(y))) / (.08 * R), 0, 1)
    return y + air


save("HornShort", hall(horn(.24), .22, .7, ((.13, .22),)), .9)
save("HornLong", hall(horn(2.7), .30, 1.8, ((.13, .25), (.29, .15))), .9)


def mix(total, parts):
    y = np.zeros(int(total * R))
    for at, x in parts:
        i = int(at * R); x = x[: len(y) - i]
        y[i:i + len(x)] += x
    return y


def drum(hz=78, length=.6, hit=1.0):
    t = np.arange(int(length * R)) / R
    return hit * (np.sin(2 * np.pi * (hz * t + 1.1 * (1 - np.exp(-t * 26)))) * np.exp(-t * 7) + .25 * low(rng.standard_normal(len(t)), 1800) * np.exp(-t * 45))


def cymbal(length=2.0, level=.35):
    t = np.arange(int(length * R)) / R
    x = rng.standard_normal(len(t))
    return level * (x - low(x, 5200)) * np.exp(-t * 2.6) * np.clip(t / .004, 0, 1)


C, E, G, c, e, g, F, A, f, a, Bb, D = 130.8, 164.8, 196., 261.6, 329.6, 392., 174.6, 220., 349.2, 440., 233.1, 293.7
B = lambda notes, d, br=2600: tone(notes, d, .018, .06, br, .03)
# ta-ta-ta TAAA, up, TAAAA
save("FanfareOpen", hall(mix(2.9, [(0, B((G, c, e), .13)), (.16, B((G, c, e), .13)), (.32, B((G, c, e), .13)), (.48, B((C, G, c, g), .52)), (1.02, B((F, c, f, a), .30)), (1.34, B((C, G, c, e, g), 1.35)),
     (.0, drum(70)), (.48, drum(66, hit=1.3)), (1.34, drum(62, .9, 1.6)), (1.34, cymbal())]), .28, 1.2, ((.14, .2),)), .9)
save("Sting", hall(mix(1.0, [(0, B((G, c, e), .11)), (.14, B((C, G, c, g), .62)), (0, drum(74)), (.14, drum(66, hit=1.4)), (.14, cymbal(.9, .22))]), .25, .8), .85)
big = [(0, B((C, G, c, g), .42)), (.45, B((C, G, c, e), .13)), (.60, B((C, G, c, e), .13)), (.75, B((F, c, f, a), .60)), (1.40, B((D, G, Bb, D * 2), .13)), (1.55, B((D, G, Bb, D * 2), .13)), (1.70, B((F, Bb, D * 2, f * 1), .55)),
       (2.30, B((G, D, g, 493.9), .55)), (2.90, B((C, G, c, e, g, 523.3), 2.2, 3200))]
save("FanfareBig", hall(mix(5.3, big + [(s, drum(64, .8, 1.3)) for s in (0, .75, 1.7, 2.3, 2.6, 2.75, 2.9)] + [(0, cymbal(2.2, .4)), (2.9, cymbal(2.4, .5))]), .30, 1.5, ((.15, .2),)), .92)
hits = np.cumsum(np.linspace(.075, .040, 48)); hits = hits[hits < 2.35]
save("DrumRoll", hall(mix(2.5, [(h, drum(92, .25, .15 + .85 * (h / 2.35) ** 1.6)) for h in hits]), .2, .5), .85)
