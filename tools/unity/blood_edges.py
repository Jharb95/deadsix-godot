"""The red edges of the screen when you're nearly dead: python tools/unity/blood_edges.py

Studied from Call of Duty: Modern Warfare 2 (2009): a clear middle, a red haze that gets thicker towards the edges, dark
clots in it, and out-of-focus drops as if they were on your eye, some of them catching the light.
Needs numpy, scipy and Pillow. Writes unity/Assets/Resources/Hud/blood_edges.png.
"""
import pathlib

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

OUT = pathlib.Path(__file__).resolve().parents[2] / 'unity/Assets/Resources/Hud/blood_edges.png'
WIDE, TALL = 1024, 512                  # stretched over the whole screen, so a pixel is wider or higher than it looks
SHAPE = 16 / 9 / (WIDE / TALL)          # that makes a round drop round again

rng = np.random.default_rng(12)
yy, xx = np.mgrid[0:TALL, 0:WIDE].astype(float)
u, v = xx / (WIDE - 1) * 2 - 1, yy / (TALL - 1) * 2 - 1


def smooth(a, low, high):
    t = np.clip((a - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def noise(size):
    n = sum(gaussian_filter(rng.standard_normal((TALL, WIDE)), size / k, mode='nearest') * size / k / k ** 0.7 for k in (1, 2, 4))
    return (n - n.mean()) / n.std()


# how far out: 0 in the middle, 1 halfway along an edge, more in the corners
out = (np.abs(u) ** 2.6 + np.abs(v) ** 2.6 * 0.92) ** (1 / 2.6)
color, alpha = np.zeros((TALL, WIDE, 3)), np.zeros((TALL, WIDE))


def over(c, a):
    """Lays c over what's there."""
    global color, alpha
    a = np.clip(a, 0, 1)
    both = a + alpha * (1 - a)
    color = (np.asarray(c) * a[..., None] + color * (alpha * (1 - a))[..., None]) / np.maximum(both, 1e-6)[..., None]
    alpha = both


cloud = noise(34)
haze = smooth(out + 0.13 * cloud, 0.50, 1.10)
over((0.50, 0.035, 0.025), 0.66 * haze)
clot = smooth(noise(20) + 2.3 * (out - 0.86), 0.75, 2.0)
over((0.20, 0.004, 0.006), 0.66 * clot * smooth(out, 0.62, 0.95))


def drop(x, y, r, c, a, long=1.0, turn=0.0, soft=0.5):
    """Out of focus: nearly flat inside, a bit brighter at the rim, soft at the edge."""
    reach = int(r * max(long, 1) * 1.8 + 4)
    x0, x1, y0, y1 = max(0, int(x) - reach), min(WIDE, int(x) + reach), max(0, int(y) - reach), min(TALL, int(y) + reach)
    if x0 >= x1 or y0 >= y1:
        return
    dx, dy = (xx[y0:y1, x0:x1] - x) * SHAPE, yy[y0:y1, x0:x1] - y
    a1, a2 = dx * np.cos(turn) + dy * np.sin(turn), -dx * np.sin(turn) + dy * np.cos(turn)
    d = np.hypot(a1 / long, a2) / r
    d *= 1 + 0.07 * np.sin(2 * np.arctan2(a2, a1) + x) * smooth(d, 0, 0.6)
    inside = 1 - smooth(d, 1 - soft, 1 + soft)
    part = a * inside * (0.80 + 0.20 * smooth(d, 0.4, 0.95))
    old = alpha[y0:y1, x0:x1]
    both = part + old * (1 - part)
    color[y0:y1, x0:x1] = (np.asarray(c) * part[..., None] + color[y0:y1, x0:x1] * (old * (1 - part))[..., None]) / np.maximum(both, 1e-6)[..., None]
    alpha[y0:y1, x0:x1] = both


def places(n, low):
    """Where drops lie: hardly any in the middle, and in groups."""
    group = noise(26)
    chance = smooth(out, low, 1.0) * np.clip(0.55 + 0.6 * group, 0.03, 2)
    at = rng.choice(chance.size, n, p=(chance / chance.sum()).ravel())
    return [(i % WIDE + rng.random(), i // WIDE + rng.random()) for i in at]


for x, y in places(70, 0.6):            # dark and big, behind the others
    drop(x, y, rng.uniform(7, 19), (0.30, 0.012, 0.012), rng.uniform(.35, .65), rng.uniform(1, 1.7), rng.uniform(0, 3.1), 0.7)
for x, y in places(230, 0.5):
    drop(x, y, 1.6 + 7.5 * rng.random() ** 2.2, (rng.uniform(.60, .84), rng.uniform(.03, .10), rng.uniform(.02, .07)), rng.uniform(.4, .8),
         rng.uniform(1, 1.35), rng.uniform(0, 3.1))
for x, y in places(85, 0.52):           # these catch the light
    drop(x, y, 2.4 + 5.5 * rng.random() ** 1.6, (0.98, rng.uniform(.36, .66), rng.uniform(.32, .58)), rng.uniform(.45, .75), rng.uniform(1, 1.9), rng.uniform(-.5, .5), 0.5)

color = np.where(alpha[..., None] < 0.004, (0.5, 0.035, 0.025), color)       # nothing there: still red, or dark rims would show
picture = np.concatenate([color, alpha[..., None]], -1)
picture[..., 3] += (rng.random((TALL, WIDE)) - 0.5) / 255                  # no visible steps in the haze
Image.fromarray((np.clip(picture, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA').save(OUT)
