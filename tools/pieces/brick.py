"""
The red brick wall: a scan of a real wall, with the colors of another.
  python3 tools/pieces/brick.py <folder with the scans> assets/surfaces     (needs: pip install numpy scipy pillow)
Shape, chips, pebbles and joints come from "Brick wall 13" (Rob Tuytel), a wall of standard American bricks
(8 x 2 3/4 inch with 3/8 inch joints, so the picture is 2.03 m wide). The reds come from "Large red bricks" (Rob Tuytel). Both are from
Poly Haven, CC0. Each brick gets the color of one real brick, so no two neighbors match.
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as nd

src, out = sys.argv[1:3]
N = 3840
wrap = {"mode": "wrap"}


def load(name, mode="RGB", size=None):
    i = Image.open(f"{src}/{name}.jpg").convert(mode)
    return np.asarray(i.resize((size, size), Image.LANCZOS) if size else i)


def small_blur(a, s, k=4):
    """A wide blur, worked out at a quarter of the size."""
    q = nd.gaussian_filter(a[::k, ::k].astype(np.float32), s / k, **wrap)
    return np.array(Image.fromarray(q).resize((a.shape[1], a.shape[0]), Image.BICUBIC))


dif = load("bw13_dif")
r, g, b = (dif[..., i].astype(np.float32) / 255 for i in range(3))
lum = 0.35 * r + 0.5 * g + 0.15 * b
# the joints are browner than the bricks
yellow = nd.gaussian_filter((r - b) / (lum + 0.05), 3.0, **wrap)
soft = nd.gaussian_filter(lum, 3.0, **wrap)
score = soft - 0.55 * yellow
lo, hi = np.percentile(score[::8, ::8], (8, 70))
t = lo + (hi - lo) * 0.5
solid = np.pad(score > t, 40, mode="wrap")             # so nothing odd happens where the picture repeats
solid = nd.binary_opening(solid, iterations=4)
solid = nd.binary_closing(solid, iterations=6)
solid = nd.binary_fill_holes(solid)
core = nd.binary_erosion(solid, iterations=9)[40:-40, 40:-40]
solid = solid[40:-40, 40:-40]
core, n = nd.label(core)
size = np.bincount(core.ravel(), minlength=n + 1)
keep = size > 4000
keep[0] = False
core = np.where(keep[core], core, 0)
# bricks cut by the edge of the picture go on at the other side
join = np.arange(n + 1)
for a, c in ((core[:, 0], core[:, -1]), (core[0], core[-1])):
    for p, q in set(zip(a.tolist(), c.tolist())):
        if p and q:
            join[join == join[q]] = join[p]
core = join[core]
near = nd.distance_transform_edt(core == 0, return_distances=False, return_indices=True)
label = core[near[0], near[1]]
del near, core
ids = np.unique(label)
print("bricks", len(ids), "joints", round(1 - solid.mean(), 3))
mask = np.clip(nd.gaussian_filter(solid.astype(np.float32), 1.6, **wrap), 0, 1)

# ------------------------------------------------------------------ the reds, one per real brick
red = np.asarray(Image.open(f"{src}/red_bricks.png").convert("RGB")).astype(np.float32) / 255
rl = red @ np.array([.35, .5, .15])
isbrick = nd.binary_erosion(nd.binary_opening((red[..., 0] - red[..., 2]) > 0.24, iterations=2), iterations=3)
lab, m = nd.label(isbrick)
pal = [np.median(red[lab == i], axis=0) for i in range(1, m + 1) if (lab == i).sum() > 250]
pal = np.array(pal)
print("reds found", len(pal))
rng = np.random.default_rng(7)
grey = pal @ np.array([.35, .5, .15])
pick = pal[rng.integers(0, len(pal), len(ids))]
g_ = pick @ np.array([.35, .5, .15])
sat = rng.uniform(0.62, 0.90, len(ids))                            # city soot takes some of the orange out
tone = np.clip(rng.normal(0.80, 0.075, len(ids)), 0.60, 0.98)
burnt = rng.random(len(ids)) < 0.045                                # a few came out of the kiln nearly purple
tone[burnt] *= 0.78
sat[burnt] *= 0.75
pick = (g_[:, None] + (pick - g_[:, None]) * sat[:, None]) * tone[:, None]
lut = np.zeros((label.max() + 1, 3), np.float32)
lut[ids] = pick
mean = np.zeros(label.max() + 1, np.float32)
mean[ids] = nd.mean(lum, label, ids)

# ------------------------------------------------------------------ put it together
detail = lum / mean[label]
detail = np.clip(detail, 0.25, 1.9) ** 1.55                       # fired clay shows its pits more than concrete does
fine = nd.gaussian_filter(rng.standard_normal((N, N), np.float32), 1.0, **wrap)
fire = small_blur(rng.standard_normal((N, N), np.float32), 70)
fire /= fire.std()
arm = load("bw13_arm")
ao = arm[..., 0].astype(np.float32) / 255
mort = nd.gaussian_filter(lum, 0.6, **wrap) / float(np.mean(lum[~solid]))
mort = np.clip(mort, 0.4, 1.7) ** 1.3
# joints are pushed in: dark just under every brick, and dirt sits on the lower lip
depth = nd.gaussian_filter(mask, 7, **wrap)
under = np.clip(nd.shift(mask, (9, 0), order=0, **wrap) - mask, 0, 1)
under = nd.gaussian_filter(under, 3.5, **wrap)
soot = small_blur(rng.standard_normal((N, N), np.float32), 160)
soot = np.clip(soot / soot.std() * 0.5 + 0.35, 0, 1)
col = np.empty((N, N, 3), np.uint8)
for c, (mc, dc) in enumerate(zip((.47, .435, .385), (.13, .115, .10))):
    brick = lut[label, c] * detail * (1 + 0.045 * fire) * (1 + 0.05 * fine)
    joint = mc * mort * (1 - 0.35 * soot)
    v = brick * mask + joint * (1 - mask)
    v *= (1 - 0.55 * under) * (0.55 + 0.45 * ao)
    v += (dc - v) * 0.16 * soot * (1.3 - 0.6 * mask)
    col[..., c] = np.clip(v * 255 + 0.5, 0, 255)
del detail, brick, joint, v
Image.fromarray(col).resize((4096, 4096), Image.LANCZOS).save(f"{out}/brick_albedo.jpg", quality=90)
del col

# relief: the scan's own, plus the step down into the joints
nor = load("bw13_nor").astype(np.float32) / 127.5 - 1
step = nd.gaussian_filter(mask, 2.6, **wrap) * 9.0
gx = nd.sobel(step, 1, **wrap) / 8
gy = nd.sobel(step, 0, **wrap) / 8
x = nor[..., 0] * 1.15 - gx
y = nor[..., 1] * 1.15 + gy
z = np.maximum(nor[..., 2], 0.2)
l = np.sqrt(x * x + y * y + z * z)
im = np.stack([np.uint8(np.clip((v / l) * 127.5 + 128, 0, 255)) for v in (x, y, z)], -1)
Image.fromarray(im).resize((4096, 4096), Image.LANCZOS).save(f"{out}/brick_normal.jpg", quality=90)
occ = np.clip(ao * (0.55 + 0.45 * depth) * (1 - 0.5 * under), 0, 1)
rough = np.clip(0.93 - 0.10 * mask * (0.5 + 0.5 * fire.clip(-1, 1)) + 0.03 * fine, 0, 1)
orm = np.stack([np.uint8(occ * 255), np.uint8(rough * 255), np.zeros((N, N), np.uint8)], -1)
Image.fromarray(orm).resize((2048, 2048), Image.LANCZOS).save(f"{out}/brick_orm.jpg", quality=88)
