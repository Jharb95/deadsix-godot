"""Paints torn flesh, broken bone and soaked-in blood for tools/gore/build.py.

What it goes by: the zombie with the torn arm in the trailer of The Giant (Black Ops 3), 62 s in: wet, dark pink-red meat in long
strands towards the bone, thin pale sinews, skin and cloth in ragged points. And how prop makers build a severed arm
(therpf.com, "Realistic articulated severed arm"; Stan Winston School forum, "Gory severed arm prop"): a thin yellow layer of fat under
the skin, ropes of muscle of different thickness, tendons, and bone with blood only near the meat.
"""
import os

import numpy as np
from PIL import Image


def noise(rng, h, w, rows, cols):
    """Smooth noise from 0 to 1 with this many bumps up and across. It repeats without a seam."""
    grid = rng.random((rows, cols))
    y, x = np.arange(h) * rows / h, np.arange(w) * cols / w
    i, j = y.astype(int), x.astype(int)
    a, b = y - i, x - j
    a, b = (a * a * (3 - 2 * a))[:, None], (b * b * (3 - 2 * b))[None]
    at = lambda m, n: grid[(i + m) % rows][:, (j + n) % cols]
    return (at(0, 0) * (1 - a) + at(1, 0) * a) * (1 - b) + (at(0, 1) * (1 - a) + at(1, 1) * a) * b


def layers(rng, h, w, rows, cols, n):
    total, power = np.zeros((h, w)), 0
    for i in range(n):
        total += noise(rng, h, w, rows * 2 ** i, cols * 2 ** i) * 0.55 ** i
        power += 0.55 ** i
    return total / power


def step(x, a, b):
    x = np.clip((x - a) / (b - a), 0, 1)
    return x * x * (3 - 2 * x)


def mix(a, b, k):
    return a + (np.asarray(b, float) - a) * k[..., None]


def bumps(height, strong):
    """A normal map (y up) of a height in pixels."""
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strong
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strong
    n = np.dstack([-dx, dy, np.ones_like(dx)])
    return n / np.linalg.norm(n, axis=2, keepdims=True) * 0.5 + 0.5


def save(folder, name, picture, **how):
    Image.fromarray((np.clip(picture, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(folder, name), **how)


def flesh(folder, rotten):
    """Across: around the limb. Down: from the skin to the bone."""
    rng = np.random.default_rng(5)
    h, w = 512, 1024
    v = np.linspace(0, 1, h)[:, None] * np.ones(w)
    bend = (layers(rng, h, w, 3, 6, 2) - 0.5) * 46                     # the strands aren't straight
    def strands(cols, n):
        f = layers(rng, h, w, 2, cols, n)
        x = (np.arange(w)[None] + bend) % w
        i = x.astype(int)
        return f[np.arange(h)[:, None], i] * (1 - (x - i)) + f[np.arange(h)[:, None], (i + 1) % w] * (x - i)
    thick, fine, hair = strands(16, 2), strands(56, 2), strands(190, 2)
    clots, wet = layers(rng, h, w, 6, 12, 4), layers(rng, h, w, 14, 28, 3)
    height = thick * 9 + fine * 5 + hair * 1.6 + wet * 2.5
    groove = step(0.6 - (thick * 0.55 + fine * 0.45), 0.05, 0.28)
    c = np.ones((h, w, 3)) * ([0.27, 0.052, 0.042] if rotten else [0.42, 0.045, 0.04])
    c = mix(c, [0.47, 0.17, 0.13] if rotten else [0.62, 0.14, 0.11], step(fine, 0.48, 0.8) * 0.75)
    c = mix(c, [0.60, 0.42, 0.31] if rotten else [0.78, 0.52, 0.44], step(hair * 0.6 + fine * 0.4, 0.64, 0.78) * 0.7)      # sinew
    c = mix(c, [0.10, 0.012, 0.012] if rotten else [0.17, 0.008, 0.010], groove * 0.85)
    c = mix(c, [0.075, 0.02, 0.018] if rotten else [0.20, 0.006, 0.008], step(clots, 0.52, 0.72) * (0.85 if rotten else 0.65))
    fat = step(0.085 + (layers(rng, h, w, 4, 22, 3) - 0.5) * 0.22 - v, 0.0, 0.04)
    c = mix(c, [0.54, 0.42, 0.26] if rotten else [0.80, 0.63, 0.45], fat * 0.72)
    c = mix(c, [0.24, 0.03, 0.025], step(wet, 0.42, 0.6) * fat * 0.8)
    height += fat * (3 + layers(rng, h, w, 24, 48, 2) * 7)
    c *= 0.86 + 0.28 * layers(rng, h, w, 40, 80, 2)[..., None]
    save(folder, "gore_flesh_albedo.jpg", c, quality=92, subsampling=0)
    save(folder, "gore_flesh_normal.jpg", bumps(height, 0.42), quality=93, subsampling=0)
    rough = np.clip((0.50 if rotten else 0.45) - 0.18 * step(clots, 0.5, 0.75) + 0.45 * (hair - 0.5) + 0.3 * (wet - 0.5) + 0.1 * fat, 0.12, 1)
    save(folder, "gore_flesh_orm.jpg", np.dstack([1 - groove * 0.6, rough, np.zeros((h, w))]), quality=92, subsampling=0)


def bone(folder, rotten):
    """Across: around the bone. Down: from the meat to the broken end; the last fifth is the inside."""
    rng = np.random.default_rng(8)
    h, w = 512, 256
    v = np.linspace(0, 1, h)[:, None] * np.ones(w)
    grain, spots, big = layers(rng, h, w, 5, 40, 3), layers(rng, h, w, 40, 20, 3), layers(rng, h, w, 5, 4, 4)
    c = np.ones((h, w, 3)) * ([0.60, 0.53, 0.42] if rotten else [0.80, 0.74, 0.64])
    c = mix(c, [0.45, 0.33, 0.20] if rotten else [0.70, 0.55, 0.40], step(grain, 0.45, 0.8) * 0.7)
    runs = layers(rng, h, w, 2, 26, 2)                                      # blood that ran along it
    blood = step(0.62 - v * 0.80 + (runs - 0.5) * 0.9 + (big - 0.5) * 0.9, 0.05, 0.5)
    c = mix(c, [0.24, 0.035, 0.025] if rotten else [0.42, 0.02, 0.018], blood * 0.88)
    c = mix(c, [0.36, 0.06, 0.04], step(spots, 0.6, 0.75) * 0.5)
    inside = step(v, 0.80, 0.83)
    marrow = np.ones((h, w, 3)) * [0.20, 0.03, 0.025]
    marrow = mix(marrow, [0.42, 0.16, 0.10], step(layers(rng, h, w, 50, 24, 3), 0.45, 0.7))
    c = c * (1 - inside[..., None]) + marrow * inside[..., None]
    save(folder, "gore_bone_albedo.jpg", c, quality=92, subsampling=0)
    save(folder, "gore_bone_normal.jpg", bumps(grain * 5 + spots * 3 + inside * spots * 8, 0.22), quality=93, subsampling=0)
    save(folder, "gore_bone_orm.jpg", np.dstack([1 - inside * 0.4, 0.55 - 0.25 * blood, np.zeros((h, w))]), quality=92, subsampling=0)


def blood(folder, rotten):
    """What soaked into the skin and the cloth next to it: thick at the top, then runs, smears and drops. The holes are really cut out."""
    rng = np.random.default_rng(11)
    h, w = 512, 1024
    v = np.linspace(0, 1, h)[:, None] * np.ones(w)
    reach = 0.10 + 0.95 * layers(rng, 1, w, 1, 13, 4)[0] ** 2.0
    cloudy, fine = layers(rng, h, w, 9, 18, 5), layers(rng, h, w, 40, 80, 4)
    soaked = reach[None] - v + (cloudy - 0.5) * 0.55 + (fine - 0.5) * 0.22
    drops = layers(rng, h, w, 34, 68, 2) - 0.61 - v * 0.17
    a = np.clip(0.5 + np.maximum(soaked * 9, drops * 16), 0, 1) * step(1 - v, 0.0, 0.06)
    thick = step(soaked, 0.05, 0.6)
    runs = layers(rng, h, w, 3, 70, 3)
    dark, light = ([0.075, 0.014, 0.011], [0.25, 0.055, 0.036]) if rotten else ([0.17, 0.006, 0.008], [0.42, 0.03, 0.026])
    c = mix(np.ones((h, w, 3)) * light, dark, np.clip(thick * 0.55 + fine * 0.55 + (runs - 0.5) * 0.8, 0, 1))
    save(folder, "gore_blood_albedo.png", np.dstack([c, a]))
    save(folder, "gore_blood_normal.jpg", bumps(fine * 7 + cloudy * 8 + runs * 4 + np.clip(soaked, 0, 0.12) * 40, 0.2), quality=93, subsampling=0)
    rough = np.clip(0.80 - 0.42 * step(thick * 0.6 + cloudy * 0.6, 0.45, 0.85) + (fine - 0.5) * 0.3, 0.2, 1)
    save(folder, "gore_blood_orm.jpg", np.dstack([np.ones((h, w)), rough, np.zeros((h, w))]), quality=92, subsampling=0)


def paint(folder, rotten):
    flesh(folder, rotten)
    bone(folder, rotten)
    blood(folder, rotten)


if __name__ == "__main__":
    import sys
    paint(sys.argv[1], len(sys.argv) > 2)
