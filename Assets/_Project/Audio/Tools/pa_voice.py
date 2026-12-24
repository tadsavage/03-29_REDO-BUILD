"""Warehouse loudspeaker version of a voice recording: mono, narrow tinny band, light overdrive, hall echoes."""
import array
import math
import sys
import wave

src, dst = sys.argv[1], sys.argv[2]
slow = float(sys.argv[3]) if len(sys.argv) > 3 else 1.0
with wave.open(src) as w:
    rate, channels = w.getframerate(), w.getnchannels()
    raw = array.array("h", w.readframes(w.getnframes()))
x = [sum(raw[i:i + channels]) / channels / 32768 for i in range(0, len(raw), channels)]

# trim the silence at both ends
loud = [i for i, v in enumerate(x) if abs(v) > 0.02]
x = x[max(0, loud[0] - int(0.15 * rate)):min(len(x), loud[-1] + int(0.25 * rate))]


def stretch(sig, factor):
    """Slower without dropping the pitch: overlap-add of 40 ms slices, each lined up with the one before (WSOLA)."""
    n = int(0.04 * rate)
    half, search = n // 2, int(0.012 * rate)
    win = [0.5 - 0.5 * math.cos(2 * math.pi * i / n) for i in range(n)]
    pad = sig + [0.0] * (n + search + half)
    out = [0.0] * (int(len(sig) * factor) + n)
    prev = 0
    for pos in range(0, len(out) - n, half):
        best = int(pos / factor)
        if pos:
            want = pad[prev + half:prev + half + half:6]
            top = None
            for k in range(max(0, best - search), min(len(sig), best + search), 3):
                s = sum(a * b for a, b in zip(want, pad[k:k + half:6]))
                if top is None or s > top:
                    top, pick = s, k
            best = pick if top is not None else len(sig)
        for i, v in enumerate(pad[best:best + n]):
            out[pos + i] += v * win[i]
        prev = best
    return out


if slow != 1.0:
    x = stretch(x, slow)


def biquad(sig, kind, f, q, gain_db=0.0):
    w0 = 2 * math.pi * f / rate
    c, al = math.cos(w0), math.sin(w0) / (2 * q)
    if kind == "hp":
        b, a = [(1 + c) / 2, -(1 + c), (1 + c) / 2], [1 + al, -2 * c, 1 - al]
    elif kind == "lp":
        b, a = [(1 - c) / 2, 1 - c, (1 - c) / 2], [1 + al, -2 * c, 1 - al]
    else:  # peak
        g = 10 ** (gain_db / 40)
        b, a = [1 + al * g, -2 * c, 1 - al * g], [1 + al / g, -2 * c, 1 - al / g]
    b0, b1, b2, a1, a2 = b[0] / a[0], b[1] / a[0], b[2] / a[0], a[1] / a[0], a[2] / a[0]
    x1 = x2 = y1 = y2 = 0.0
    out = []
    for v in sig:
        y = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, v, y1, y
        out.append(y)
    return out


def normalize(sig, peak):
    top = max(map(abs, sig)) or 1.0
    return [v * peak / top for v in sig]


for _ in range(2):
    x = biquad(x, "hp", 450, 0.8)
    x = biquad(x, "lp", 3400, 0.8)
x = biquad(x, "peak", 1700, 1.2, 8)               # horn speaker honk
x = [math.tanh(3.2 * v) for v in normalize(x, 1)]  # overdriven amplifier
x = biquad(x, "hp", 400, 0.7)
x = biquad(x, "lp", 3800, 0.7)

# the hall: a few hard slaps off walls and racking, then a soft washed tail
dry = x + [0.0] * int(1.6 * rate)
wet = list(dry)
for delay, level in ((0.093, 0.34), (0.171, 0.24), (0.287, 0.15)):
    d = int(delay * rate)
    for i in range(d, len(wet)):
        wet[i] += dry[i - d] * level
tail = [0.0] * len(dry)
for delay, fb in ((0.0297, 0.80), (0.0371, 0.78), (0.0411, 0.76), (0.0533, 0.73)):
    d = int(delay * rate)
    buf, low = [0.0] * d, 0.0
    for i, v in enumerate(dry):
        out = buf[i % d]
        low += 0.45 * (out - low)
        buf[i % d] = v + low * fb
        tail[i] += out
tail = biquad(biquad(tail, "hp", 350, 0.7), "lp", 2600, 0.7)
y = normalize([a + 0.09 * b for a, b in zip(wet, tail)], 0.85)
fade = int(0.4 * rate)
for i in range(fade):
    y[len(y) - fade + i] *= 1 - i / fade

with wave.open(dst, "wb") as w:
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(rate)
    w.writeframes(array.array("h", (int(v * 32767) for v in y)).tobytes())
rms = math.sqrt(sum(v * v for v in y) / len(y))
print(f"{len(y) / rate:.1f} s, rms {rms:.3f}")
