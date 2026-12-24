"""
Draws the woodland camouflage cloth for the PLO soldiers: the uniform is "cut" from it.

  python3 woodland.py <out.png>

Our own pattern, drawn the way the real one is built (green ground, big brown and sand
shapes stretched sideways, thin black branches printed on top with small drips), so no
file from anywhere else is in it. It repeats every 1.4 m without a visible edge.
"""
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, zoom

SIZE, METRES = 4096, 1.4
WORK = 2048                                      # the shapes are smooth, so they're worked out at half size
rng = np.random.default_rng(81)
# colours of worn, washed cloth (sRGB)
GREEN, BROWN, SAND, BLACK = (77, 87, 60), (83, 64, 48), (142, 129, 97), (38, 37, 36)


def field(size, stretch=1.0, spread=0.45, tilt=0.0):
    """Smooth random hills that repeat at the edges. size: height of a shape in metres."""
    fy = np.fft.fftfreq(WORK, METRES / WORK)[:, None]
    fx = np.fft.rfftfreq(WORK, METRES / WORK)[None, :]
    a, b = fx * np.cos(tilt) + fy * np.sin(tilt), fy * np.cos(tilt) - fx * np.sin(tilt)
    r = np.hypot(a * stretch, b) * size * 2 + 1e-9
    band = np.exp(-(np.log(r) / spread) ** 2)
    n = np.fft.irfft2(np.fft.rfft2(rng.standard_normal((WORK, WORK), np.float32)) * band, s=(WORK, WORK))
    return (n / n.std()).astype(np.float32)


def top(f, share):
    """How far above the level that covers `share` of the cloth."""
    return f - np.quantile(f[::8, ::8], 1 - share)


rough = field(0.018, 1.3, 0.4)                   # wobbly outlines
brown = top(field(0.105, 2.3, tilt=0.12) + 0.35 * field(0.045, 1.8, 0.4) + 0.08 * rough, 0.40)
sand = top(field(0.080, 2.0, 0.6, -0.15) + 0.45 * field(0.040, 1.8, 0.4) + 0.08 * rough, 0.21)
branch, where = field(0.085, 1.5, 0.5, 0.2), field(0.14, 1.5)
black = 0.42 * np.clip(where + 0.35, 0, 1.3) + 0.05 * rough - np.abs(branch) - 0.02


def up(f):
    k = SIZE // WORK
    return zoom(np.pad(f, 2, mode="wrap"), k, order=1)[2 * k:2 * k + SIZE, 2 * k:2 * k + SIZE]


def ink(f, soft):
    gy, gx = np.gradient(f)
    d = up(gaussian_filter(f / (np.hypot(gx, gy) + 2e-3), 1.2, mode="wrap")) * (SIZE / WORK)      # pixels from the outline
    return np.clip(d / soft + 0.5, 0, 1)[..., None]


# the printing screen bleeds a little into the weave
weave = np.sin(np.arange(SIZE) * 2 * np.pi * 1024 / SIZE)
img = np.empty((SIZE, SIZE, 3), np.float32)
img[:] = GREEN
for f, c in ((brown, BROWN), (sand, SAND), (black, BLACK)):
    k = ink(f, 5.0)
    img += (np.array(c, np.float32) - img) * k
thread = up(field(0.0016, 6.0, 0.6)) + up(field(0.0016, 1 / 6.0, 0.6))      # single threads take the dye differently
img *= (1 + 0.028 * thread)[..., None]
Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).save(sys.argv[1])
