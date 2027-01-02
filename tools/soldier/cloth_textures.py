"""The weave of the clothes: small pictures that repeat, shared by every piece. Colour comes from each piece's own material,
so these are nearly white.

  python3 cloth_textures.py <Characters/Clothes dir>

knit    sweatshirt and T-shirt cloth: rows of little V stitches (a real jersey knit has about 12 to a centimetre; drawn coarser,
        so it still shows at arm's length)
rib     cuffs, waistbands and collars: the same knit in ridges
mesh    basketball jersey: cloth with rows of small holes
twill   caps: diagonal lines
leather shoes: a fine grain
Each has a _normal (the bumps) and the cloth ones share cloth_albedo (slight unevenness, as washed cotton has).
"""
import os, sys
import numpy as np
from PIL import Image

N = 512


def normal_from(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.stack([-dx, dy, np.ones_like(h)], 2)            # y up in the picture = green up, as glTF and Unity want
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(np.uint8(np.clip(n * 0.5 + 0.5, 0, 1) * 255))


def noise(seed, cells):
    """Smooth noise that repeats."""
    r = np.random.default_rng(seed).random((cells, cells))
    x = np.linspace(0, cells, N, endpoint=False)
    i = np.floor(x).astype(int); t = x - i; t = t * t * (3 - 2 * t)
    a = r[i][:, i]; b = r[i][:, (i + 1) % cells]; c = r[(i + 1) % cells][:, i]; d = r[(i + 1) % cells][:, (i + 1) % cells]
    return (a * (1 - t)[None, :] + b * t[None, :]) * (1 - t)[:, None] + (c * (1 - t)[None, :] + d * t[None, :]) * t[:, None]


def fuzz(seed):
    return sum(noise(seed + k, c) * a for k, (c, a) in enumerate(((128, 0.5), (64, 0.3), (16, 0.2))))


def knit(cols=64, rows=48):
    y, x = np.mgrid[0:N, 0:N] / N
    u = (x * cols) % 1; v = (y * rows) % 1
    # each stitch is a V: two slanted legs
    leg = np.abs(np.abs(u - 0.5) * 2 - (0.5 + 0.5 * (v - 0.5)))
    h = np.clip(1 - leg * 2.2, 0, 1) ** 0.8 * (0.75 + 0.25 * np.sin(v * np.pi))
    return h


def rib(cols=24):
    y, x = np.mgrid[0:N, 0:N] / N
    ridge = 0.5 + 0.5 * np.cos(x * cols * 2 * np.pi)
    return ridge ** 0.7 * 0.8 + knit(cols * 4, 64) * 0.2


def mesh():
    y, x = np.mgrid[0:N, 0:N] / N
    rows, cols = 32, 32
    u = (x * cols + 0.5 * (np.floor(y * rows) % 2)) % 1; v = (y * rows) % 1
    hole = np.hypot(u - 0.5, v - 0.5)
    return smooth(0.18, 0.34, hole)


def twill(lines=96):
    y, x = np.mgrid[0:N, 0:N] / N
    return 0.5 + 0.5 * np.sin((x + y) * lines * 2 * np.pi)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def main(out):
    os.makedirs(out, exist_ok=True)
    for name, h, s, rough in (("knit", knit() * 0.8 + fuzz(1) * 0.35, 1.6, 0), ("rib", rib() * 0.9 + fuzz(2) * 0.15, 2.6, 0),
                              ("mesh", mesh() * 0.9 + fuzz(3) * 0.1, 2.2, 0), ("twill", twill() * 0.6 + fuzz(4) * 0.3, 1.2, 0),
                              ("leather", fuzz(5) * 0.7 + noise(9, 256) * 0.3, 1.4, 0)):
        normal_from(h, s).save(f"{out}/{name}_normal.jpg", quality=92)
    # washed cotton: a little lighter and darker in soft patches, and darker in the gaps between stitches
    a = 0.93 + 0.008 * (noise(11, 8) - 0.5) * 2 + 0.035 * (fuzz(12) - 0.5) + 0.05 * (knit() - 0.5)
    Image.fromarray(np.uint8(np.clip(np.stack([a, a, a], 2), 0, 1) * 255)).save(f"{out}/cloth_albedo.jpg", quality=92)
    m = 0.93 + 0.008 * (noise(13, 8) - 0.5) * 2 - 0.25 * (1 - mesh())
    Image.fromarray(np.uint8(np.clip(np.stack([m, m, m], 2), 0, 1) * 255)).save(f"{out}/mesh_albedo.jpg", quality=92)
    print("pictures in", out)


if __name__ == "__main__":
    main(sys.argv[1])
