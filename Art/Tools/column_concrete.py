"""Painted concrete for the second floor's columns: light grey, seamless, tinted by the material. Run from anywhere."""
import os
import numpy as np
from PIL import Image

N = 512
rng = np.random.default_rng(24)
f = np.hypot(*np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N))


def noise(size):
    """Seamless clouds, blobs about 1/size of the picture wide, -1..1."""
    n = np.fft.ifft2(np.fft.fft2(rng.standard_normal((N, N))) * np.exp(-(f / size) ** 2)).real
    return n / np.abs(n).max()


img = 0.92 + 0.05 * noise(4) + 0.035 * noise(24) + 0.02 * noise(140)
y, x = np.mgrid[0:N, 0:N]
for _ in range(90):   # air bubbles
    cx, cy, r = rng.integers(N), rng.integers(N), rng.uniform(1.2, 3.6)
    d = np.hypot((x - cx + N / 2) % N - N / 2, (y - cy + N / 2) % N - N / 2)
    img -= 0.28 * np.clip(1.4 - d / r, 0, 1)
g = (np.clip(img, 0, 1) * 255).astype(np.uint8)
out = os.path.join(os.path.dirname(__file__), "../../Assets/_Project/Resources/SecondFloor/ColumnConcrete_Tex.png")
Image.fromarray(np.dstack([g, g, g])).save(out)
