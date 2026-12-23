"""
Texture painting for the zombies, in plain numpy (no Blender in this file).

A mesh is first "unrolled": raster() turns every triangle into the texture pixels it covers, so
each pixel knows where on the zombie it is, in metres. Everything after that is painted on those
points in 3D, which is why veins, dirt and blood run across the seams without a break.

Heights are painted next to the colours and become the normal map (normal_map()).
Colours are sRGB, 0..1, like in a colour picker.
"""
import numpy as np
from scipy import ndimage as ndi
from PIL import Image

F = np.float32


# ---------------------------------------------------------------- mesh -> pixels
def raster(uv, tris, attrs, size):
    """uv: (loops, 2), tris: (n, 3) loop numbers, attrs: (loops, k). Returns (size, size, k) and a mask."""
    out = np.zeros((size, size, attrs.shape[1]), F)
    mask = np.zeros((size, size), bool)
    P = np.empty((len(uv), 2))
    P[:, 0] = uv[:, 0] * size - 0.5
    P[:, 1] = (1 - uv[:, 1]) * size - 0.5
    for t in tris:
        a, b, c = P[t]
        x0, y0 = np.floor(np.minimum(np.minimum(a, b), c)).astype(int)
        x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, size - 1), min(y1, size - 1)
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-9 or x1 < x0 or y1 < y0:
            continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        w0 = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / d
        w1 = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / d
        w2 = 1 - w0 - w1
        m = (w0 >= -0.02) & (w1 >= -0.02) & (w2 >= -0.02)
        if m.any():
            r, k = Y[m], X[m]
            out[r, k] = w0[m, None] * attrs[t[0]] + w1[m, None] * attrs[t[1]] + w2[m, None] * attrs[t[2]]
            mask[r, k] = True
    return out, mask


def spread(img, mask):
    """Fill the empty space between the islands with the nearest painted pixel (no dark seams)."""
    idx = ndi.distance_transform_edt(~mask, return_distances=False, return_indices=True)
    return img[idx[0], idx[1]]


def normal_map(height, pos, mask, strength=1.0):
    """Height in metres -> an OpenGL normal map. pos tells how big a pixel is at each spot."""
    h = spread(height, mask)
    p = spread(pos, mask)
    su = np.linalg.norm(np.roll(p, -1, 1) - np.roll(p, 1, 1), axis=2) / 2
    sv = np.linalg.norm(np.roll(p, -1, 0) - np.roll(p, 1, 0), axis=2) / 2
    mid = float(np.median(su[mask]))
    su, sv = np.clip(su, mid * 0.3, mid * 4), np.clip(sv, mid * 0.3, mid * 4)
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * su) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * sv) * strength
    # neighbours across an island's edge are somewhere else on the body: no slope there
    edge = ~ndi.binary_erosion(mask, iterations=2)
    dx[edge] = 0
    dy[edge] = 0
    n = np.stack([-dx, dy, np.ones_like(dx)], 2)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


# ---------------------------------------------------------------- noise
_TILES = {}


def _tile(seed):
    """A block of smooth noise that repeats without seams: 16 blobs along each side."""
    if seed not in _TILES:
        r = np.random.default_rng(seed).standard_normal((96, 96, 96)).astype(F)
        r = ndi.gaussian_filter(r, 2.4, mode="wrap")
        _TILES[seed] = r / r.std() * 0.42
    return _TILES[seed]


def noise(p, scale, seed=0):
    """Smooth noise, roughly -1..1. scale = blobs per metre (a number, or one per axis)."""
    q = p * np.asarray(scale, F) * 6.0 + np.array([seed * 7.31, seed * 3.17, seed * 5.77], F)
    # turn the grid, so its directions don't line up with the body
    a = np.array([[0.36, 0.48, -0.8], [-0.8, 0.6, 0.0], [0.48, 0.64, 0.6]], F) if np.ndim(scale) == 0 else np.eye(3, dtype=F)
    q = q @ a.T
    return ndi.map_coordinates(_tile(seed % 5), [q[:, 0], q[:, 1], q[:, 2]], order=1, mode="grid-wrap", output=F)


def fbm(p, scale, octaves=4, seed=0, rough=0.5):
    v, amp, tot = 0, 1.0, 0.0
    for i in range(octaves):
        v = v + noise(p, np.asarray(scale) * 2.03 ** i, seed + i) * amp
        tot += amp * amp
        amp *= rough
    return v / tot ** 0.5


def lines(p, scale, width, seed=0, warp=0.0):
    """Thin wandering lines, 0..1: where the noise crosses zero. Veins, cracks, creases."""
    if warp:
        p = p + np.stack([noise(p, np.mean(scale) * 2, seed + 11 + i) for i in range(3)], 1) * warp
    n = np.abs(noise(p, scale, seed))
    return np.clip(1 - n / width, 0, 1)


def step(a, b, x):
    """0 below a, 1 above b, smooth in between (a may be bigger than b)."""
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def blend(c, col, m):
    m = np.asarray(m, F)
    return c + (np.asarray(col, F) - c) * (m[:, None] if m.ndim == 1 else m)


def drips(p, start_z, length, seed, freq=70.0):
    """0..1: blood that ran down from start_z, in separate trickles of different lengths."""
    q = p.copy()
    q[:, 2] *= 0.06
    n = noise(q, freq, seed) * 0.6 + noise(q, freq * 0.4, seed + 3) * 0.6
    reach = length * np.clip(n * 1.1 + 0.15, 0, 1.3)
    down = start_z - p[:, 2]
    return step(0.0, 0.006, down) * step(reach, reach * 0.8 - 0.004, down) * step(0.05, 0.25, n)


# ---------------------------------------------------------------- saving
def dither(a, seed=1):
    return a + (np.random.default_rng(seed).random(a.shape, dtype=F) - 0.5) / 255


def save(path, a, quality=90):
    im = Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8))
    im.save(path, **({"quality": quality, "subsampling": 0} if path.endswith(".jpg") else {}))


def orm(rough, ao=None):
    """glTF packs three greys in one picture: red = shade in the creases, green = roughness, blue = metal."""
    o = np.ones_like(rough) if ao is None else ao
    return np.stack([o, rough, np.zeros_like(rough)], 2)


# ================================================================ skin
RAW, OLD, DARK = (0.42, 0.09, 0.07), (0.285, 0.078, 0.058), (0.13, 0.045, 0.038)      # blood: fresh, dried, black


def wound(p, c, h, rough, center, r, seed, deep=0.004):
    """A torn hole in the skin: ragged pale rim, red meat with strands in it, black in the middle."""
    d = np.linalg.norm(p - np.asarray(center, F), axis=1)
    near = d < r * 2.4
    if not near.any():
        return
    q, dd = p[near], d[near] / r
    dd = dd + fbm(q, 0.9 / r, 4, seed, 0.6) * 0.3
    cc, hh, rr = c[near], h[near], rough[near]
    bruise = step(2.1, 1.0, dd)
    cc = blend(cc, cc * np.array([0.62, 0.45, 0.5], F), bruise * 0.8)
    meat = step(1.02, 0.86, dd)
    strands = lines(q, np.array([5.0, 5.0, 1.2]) / r, 0.3, seed + 2, 0.15 * r)
    red = np.asarray(OLD, F) + (np.asarray(RAW, F) - np.asarray(OLD, F)) * np.clip(0.5 + fbm(q, 3 / r, 3, seed + 5) * 0.6, 0, 1)[:, None]
    red = red + strands[:, None] * np.array([0.15, 0.06, 0.045], F)
    cc = blend(cc, red, meat)
    cc = blend(cc, DARK, step(0.55, 0.15, dd) * 0.85)
    rim = np.exp(-((dd - 1.05) / 0.09) ** 2)
    cc = blend(cc, (0.42, 0.33, 0.25), rim * 0.45)
    hh = hh + rim * deep * 0.35 - step(1.05, 0.5, dd) * deep + strands * meat * deep * 0.2
    rr = rr * (1 - meat) + (0.42 + 0.15 * strands) * meat
    c[near], h[near], rough[near] = cc, hh, rr


def flay_shape(p, w, seed):
    """How far a point is from the middle of a big wound: under 1 = no skin left. w: at, size (x, y, z), ragged."""
    d = np.linalg.norm((p - np.asarray(w["at"], F)) / np.asarray(w["size"], F), axis=1)
    far = d > 2.6
    out = d.astype(F)
    q = p[~far].astype(F)
    if len(q):
        out[~far] += fbm(q, 0.75 / min(w["size"]), 3, seed, 0.6) * 0.34 * w.get("ragged", 1.0)
    return out


def flayed(p, g, c, h, rough, w, seed):
    """Skin torn off a whole area: strings of wet muscle, white sinew, a curled edge of skin with
    fat under it, and small holes eaten into the skin around it."""
    d = flay_shape(p, w, seed)
    near = d < 2.5
    if not near.any():
        return
    q, dd, gg = p[near], d[near], g[near]
    cc, hh, rr = c[near], h[near], rough[near]
    fine = fbm(q, 55.0, 4, seed + 1, 0.62)
    dd = dd + fine * 0.075
    # holes around the wound, fewer further out
    hole = noise(q, 34.0, seed + 2) + 0.35 * noise(q, 90.0, seed + 3)
    dd = np.minimum(dd, 1.0 + (0.62 - hole) * 1.1 + np.clip(dd - 1.0, 0, 9) * 0.75)
    # skin that is still hanging on, in strips
    oq = q - np.asarray(w["at"], F)
    strip = lines(oq - gg * ((oq * gg).sum(1) * 0.6)[:, None], 17.0, 0.13, seed + 4, 0.02) * step(0.25, 0.6, dd)
    dd = np.maximum(dd, strip * 1.25)
    halo = step(2.1, 1.0, dd)
    cc = blend(cc, cc * np.array([0.74, 0.40, 0.40], F), halo * 0.75)
    cc = blend(cc, np.asarray(OLD, F), step(1.45, 1.02, dd + fine * 0.3) * 0.75)
    meat = step(1.0, 0.93, dd)
    # fibres: noise pulled long along the muscle
    o = q - np.asarray(w["at"], F)                      # measured from the wound, or a small turn of the fibres shifts them far
    s = o - gg * ((o * gg).sum(1) * 0.94)[:, None]
    warp = np.stack([noise(q, 22.0, seed + 5 + i) for i in range(3)], 1) * 0.004
    fk = float(np.clip(0.16 / min(w["size"]), 1.5, 3.2))                          # small wounds have finer strings
    f1 = noise(s + warp / fk, 150.0 * fk, seed + 8)
    f2 = noise(s + warp / fk, 330.0 * fk, seed + 9)
    bundle = 1 - np.abs(noise(s + warp * 1.5 / fk, 58.0 * fk, seed + 10))                    # thick cords, dark gaps between them
    gap = step(0.86, 0.98, bundle)
    deep = step(0.9, 0.2, dd)
    tone = np.clip(0.40 + f1 * 0.42 + f2 * 0.30 + fbm(q, 14.0, 3, seed + 11) * 0.30, 0, 1)
    red = np.array([0.13, 0.024, 0.022], F) + (np.array([0.46, 0.105, 0.075], F) - np.array([0.13, 0.024, 0.022], F)) * tone[:, None]
    red = blend(red, (0.56, 0.38, 0.29), step(0.55, 1.1, f1 + fbm(q, 9.0, 3, seed + 12) * 0.6) * 0.42)       # sinew
    red = blend(red, (0.060, 0.012, 0.012), gap * 0.85)
    clot = step(0.25, 0.9, fbm(q, 19.0, 4, seed + 13, 0.6))
    red = blend(red, (0.13, 0.022, 0.022), clot * (0.45 + 0.4 * deep))
    cc = blend(cc, red, meat)
    fat = np.exp(-((dd - 0.955) / 0.035) ** 2) * step(-0.5, 0.5, noise(q, 30.0, seed + 14))
    cc = blend(cc, (0.58, 0.46, 0.30), fat * 0.6)
    lip = np.exp(-((dd - 1.05) / 0.045) ** 2)
    cc = blend(cc, cc * 0.6 + np.array([0.12, 0.09, 0.06], F), lip * 0.5)
    k = w["deep"]
    hh = hh * (1 - meat) + lip * 0.0016 - step(1.02, 0.9, dd) * min(k * 0.35, 0.0028)
    hh = hh + meat * (f1 * 0.0007 + f2 * 0.00025 - gap * 0.0019 + clot * 0.0006)
    rr = rr * (1 - meat) + (0.43 + 0.12 * np.clip(f2, 0, 1) + 0.12 * clot) * meat
    c[near], h[near], rough[near] = cc, hh, rr
    # what ran out of it
    ro = p - np.asarray(w["at"], F)
    S = w["size"]
    dr = drips(p, w["at"][2] - S[2] * 0.55, S[2] * 2.2, seed + 15, max(34.0, 7.0 / S[0])) * step(S[0], S[0] * 0.7, np.abs(ro[:, 0])) * step(S[1] * 1.5, S[1], np.abs(ro[:, 1])) * step(0.98, 1.05, d)
    c[:] = blend(c, np.asarray(OLD, F) * 0.85, dr * 0.85)
    rough[:] = rough * (1 - dr) + 0.38 * dr


def strong(p, n, c, h, rough, tone, m, seed, spec):
    """The brute's skin: thin and tight over the muscles, with thick veins standing out of it."""
    g = np.stack([m["gx"], m["gy"], m["gz"]], 1)
    cav = m["cav"]
    # blood pooled in the valleys between the muscles, stretched pale skin on top of them
    v = step(-0.05, -0.9, cav + fbm(p, 16.0, 3, seed + 70) * 0.25)
    c = blend(c, tone * (0.50, 0.36, 0.40), v * 0.45)
    c = blend(c, tone * (1.22, 1.17, 1.08), step(0.15, 1.0, cav) * 0.55)
    # bruises, purple turning yellow at the edge
    b = fbm(p, 4.2, 4, seed + 71, 0.6)
    c = blend(c, tone * (1.15, 0.98, 0.62), np.exp(-((b - 0.42) / 0.16) ** 2) * 0.45)
    c = blend(c, tone * (0.72, 0.42, 0.55), step(0.5, 1.15, b) * 0.7)
    # dead skin: grey-black, dry and cracked
    dead = step(0.55, 1.0, fbm(p, 6.5, 5, seed + 76, 0.65))
    dry = lines(p, 48.0, 0.16, seed + 77, 0.012) * dead
    c = blend(c, tone * (0.46, 0.38, 0.40), dead * 0.6)
    c = blend(c, (0.12, 0.045, 0.04), dry * 0.7)
    h = h - dry * 0.0007
    # broken little blood vessels
    web = lines(p, 75.0, 0.13, seed + 72, 0.006) * step(0.1, 0.9, fbm(p, 8.0, 3, seed + 73))
    c = blend(c, (0.33, 0.10, 0.12), web * 0.5)
    # stringy muscle showing through the skin
    s = p - g * ((p * g).sum(1) * 0.94)[:, None]
    fib = noise(s, 95.0, seed + 74)
    h = h + fib * 0.00042 * step(-0.4, 0.5, cav + 0.2)
    c = c * (1 + fib * 0.05)[:, None]
    # the veins
    tree, R = spec["veins"]
    d, i = tree.query(p, distance_upper_bound=0.016, workers=-1)
    ok = np.isfinite(d)
    r = np.where(ok, R[np.minimum(i, len(R) - 1)], 1.0)
    x = np.where(ok, d / r, 9.0).astype(F)
    x = x * (1 + noise(p, 150.0, seed + 75) * 0.10)
    up = np.sqrt(np.clip(1 - x * x, 0, 1))
    size = np.clip(r / 0.004, 0, 1.2)
    c = blend(c, c * np.array([0.70, 0.56, 0.66], F), np.exp(-(x / 2.4) ** 2) * 0.60 * np.clip(size * 1.6, 0, 1) * ok)
    c = blend(c, tone * (0.60, 0.52, 0.72), up * (0.40 + 0.25 * size))
    c = blend(c, tone * (0.95, 0.90, 1.10), step(0.75, 1.0, up) * 0.28)
    h = h + up * r * 0.52 - np.exp(-((x - 1.25) / 0.3) ** 2) * r * 0.14 * ok
    # splashes of old blood
    spl = noise(p, 42.0, seed + 78) * 0.75 + noise(p, 115.0, seed + 79) * 0.45 + fbm(p, 3.5, 2, seed + 80) * 0.38
    spl = step(0.80, 0.92, spl)
    c = blend(c, np.asarray(OLD, F) * (0.8 + 0.3 * noise(p, 60.0, seed + 81)[:, None]), spl * 0.85)
    return c, h + spl * 0.0003, rough - up * 0.08 - spl * 0.15


def skin(p, n, tone, m, seed, spec, head):
    """Colour, height (metres) and roughness of the skin at the points p (normals n).
    m: masks per point (shade, hand, foot, scalp, mouth). spec: this zombie's face points and wounds."""
    tone = np.asarray(tone, F)
    c = np.repeat(tone[None], len(p), 0)
    # patches of old blood under the skin, yellow rot, and grey dead areas
    a = fbm(p, 5.0, 5, seed, 0.55)
    b = fbm(p, 9.0, 5, seed + 9, 0.6)
    c = blend(c, tone * (0.68, 0.58, 0.72), step(0.1, 0.95, a) * 0.75)
    c = blend(c, tone * (1.12, 1.06, 0.78), step(0.15, 0.9, b) * 0.55)
    c = blend(c, tone * (1.14, 1.13, 1.12), step(0.25, 1.1, -a) * 0.6)
    c *= 1 + fbm(p, 60.0, 4, seed + 2, 0.65)[:, None] * 0.075
    # liver spots
    s = noise(p, 95.0, seed + 4)
    c = blend(c, tone * (0.6, 0.5, 0.42), step(0.62, 0.8, s) * step(0.0, 0.6, b) * 0.6)
    # veins: a few thick ones and a finer net, stronger where the skin is thin
    thin = step(-0.3, 0.7, fbm(p, 4.0, 2, seed + 6))
    v1 = lines(p, 13.0, 0.075, seed + 1, 0.012) * thin
    v2 = lines(p, 30.0, 0.10, seed + 3, 0.006) * thin
    c = blend(c, tone * (0.5, 0.5, 0.68), np.clip(v1 * 0.55 + v2 * 0.3, 0, 0.7))
    h = v1 * 0.0006 + v2 * 0.0002
    # pores, fine creases, leathery cracks
    pores = np.abs(noise(p, 420.0 if head else 220.0, seed + 5))
    h -= np.clip(0.25 - pores, 0, 1) * 0.0006
    crease = lines(p, (45, 45, 120), 0.22, seed + 7, 0.004)
    h -= crease * 0.00022
    crack = lines(p, 55.0, 0.09, seed + 8, 0.01) * step(0.1, 0.8, fbm(p, 7.0, 3, seed + 12))
    h -= crack * 0.0006
    c = blend(c, tone * (0.52, 0.4, 0.36), crack * 0.55)
    h += fbm(p, 28.0, 3, seed + 13) * 0.0005
    rough = 0.62 + fbm(p, 20.0, 3, seed + 14) * 0.08 + crack * 0.1

    if "veins" in spec:
        c, h, rough = strong(p, n, c, h, rough, tone, m, seed, spec)

    if head:
        L, R, M, hs = spec["eyeL"], spec["eyeR"], spec["mouth"], spec["scale"]
        mid = (L + R) / 2
        front = step(0.2, -0.3, n[:, 1])
        # wrinkles: across the forehead, crow's feet, between the brows, folds beside the mouth
        q = p.copy()
        q[:, 0] *= 0.16
        q[:, 1] *= 0.16
        fore = step(mid[2] + 0.018 * hs, mid[2] + 0.034 * hs, p[:, 2]) * step(mid[2] + 0.085 * hs, mid[2] + 0.055 * hs, p[:, 2]) * front
        w = lines(q, 95.0, 0.3, seed + 20, 0.003) * fore
        h -= w * 0.0011
        c = blend(c, c * 0.72, w * 0.6)
        for e, sx in ((L, 1), (R, -1)):
            o = p - e.astype(F)
            r = np.hypot(o[:, 0], o[:, 2]) + 1e-5
            ang = np.arctan2(o[:, 2], o[:, 0] * sx)
            near = step(-0.03, -0.005, -o[:, 1])
            ray = np.stack([ang * 0.02, r * 0.12, np.full_like(r, sx * 0.3)], 1)
            cf = lines(ray, 190.0, 0.3, seed + 22) * step(0.045 * hs, 0.022 * hs, r) * step(0.012 * hs, 0.017 * hs, r) * front
            h -= cf * 0.0004
            # sunken, bruised sockets with raw rims and a bag under each eye
            sock = step(0.036 * hs, 0.013 * hs, np.hypot(o[:, 0] * 0.85, (o[:, 2] + 0.004 * hs) * 1.05) + fbm(p, 40.0, 3, seed + 23) * 0.004) * near
            c = blend(c, tone * (0.5, 0.36, 0.42), sock * 0.8)
            rim = step(0.0165 * hs, 0.0125 * hs, np.hypot(o[:, 0] * 0.82, o[:, 2] * 1.55)) * near
            c = blend(c, (0.23, 0.08, 0.07), rim * 0.75)
            rough = rough * (1 - rim * 0.5)
            bag = np.exp(-((r - 0.021 * hs) / (0.0022 * hs)) ** 2) * step(0.1, -0.5, np.sin(ang)) * front
            h -= bag * 0.0008
            c = blend(c, c * 0.72, bag * 0.6)
        o = p - M.astype(F)
        # shrivelled, blackened lips with splits in them
        lip = step(1.15, 0.8, np.hypot(o[:, 0] / (0.029 * hs), o[:, 2] / (0.0125 * hs)) + fbm(p, 70.0, 3, seed + 25) * 0.16) * step(0.03, 0.02, o[:, 1])
        c = blend(c, (0.25, 0.11, 0.10), lip * 0.9)
        q = p.copy()
        q[:, 2] *= 0.12
        split = lines(q, 260.0, 0.4, seed + 26) * lip
        h -= split * 0.0008
        c = blend(c, (0.09, 0.02, 0.02), split * 0.6)
        # blood around the mouth, down the chin and the neck
        g = spec["gore"]
        smear = np.hypot(o[:, 0] / (0.04 * hs), (o[:, 2] + 0.012 * hs) / (0.034 * hs)) + fbm(p, 32.0, 5, seed + 27, 0.65) * 0.55
        smear = step(1.15 * g, 0.65 * g, smear) * step(0.075 * hs, 0.05 * hs, o[:, 1])
        run = drips(p, M[2] - 0.004 * hs, 0.17 * g * hs, seed + 28, 60.0) * step(0.05 * hs, 0.03 * hs, np.abs(o[:, 0])) * step(0.12, 0.09, o[:, 1]) * front
        bl = np.clip(smear + run, 0, 1)
        shade = np.asarray(OLD, F) * (1 + fbm(p, 55.0, 3, seed + 29)[:, None] * 0.35)
        c = blend(c, shade, bl * 0.9)
        c = blend(c, DARK, step(0.5, 1.2, fbm(p, 45.0, 3, seed + 30) + bl) * bl * 0.5)
        h += bl * 0.0003
        rough = rough * (1 - bl) + (0.42 + 0.15 * fbm(p, 50.0, 2, seed + 31)) * bl
        # the scalp: dirty, with the stubs of the hair that is still in it
        sc = m["scalp"]
        q = p.copy()
        q[:, 2] *= 0.35
        stub = step(0.05, 0.5, noise(q, 380.0, seed + 32))
        c = blend(c, spec["hair"], sc * (0.72 + 0.26 * stub))
        h += stub * sc * 0.0003
        # brows
        for e in (L, R):
            o = p - (e + np.array([0, 0, 0.0165 * hs])).astype(F)
            sx = np.sign(e[0])
            bz = o[:, 2] - 0.0035 * hs * (1 - ((o[:, 0] * sx - 0.006 * hs) / (0.022 * hs)) ** 2)
            br = step(1.1, 0.5, np.hypot(o[:, 0] / (0.021 * hs), bz / (0.0042 * hs)) + noise(p, 200.0, seed + 33) * 0.35) * front
            q = p.copy()
            q[:, 0] *= 0.4
            c = blend(c, spec["hair"], br * step(-0.2, 0.4, noise(q, 420.0, seed + 34)) * spec.get("brow", 0.75))
        # inside the mouth: near black
        mo = m["mouth"]
        c = blend(c, np.array([0.075, 0.022, 0.022], F) * (1 + noise(p, 90.0, seed + 35)[:, None] * 0.3), mo)
        rough = rough * (1 - mo) + 0.95 * mo              # not shiny: the sky would reflect in there
    else:
        if spec.get("ribs"):
            c, h, rough = ribs(p, n, c, h, rough, spec, seed)
        # hands and feet: grime, dried blood on the hands, black nails
        dirt = np.clip(m["hand"] * 0.8 + m["foot"] + step(0.75, 0.1, p[:, 2]) * 0.5, 0, 1)
        dn = np.clip(0.5 + fbm(p, 26.0, 5, seed + 40, 0.65) * 0.7, 0, 1)
        c = blend(c, (0.17, 0.135, 0.1), dirt * dn * 0.85)
        gl = step(0.55, 1.0, m["hand"] * 0.5 + fbm(p, 20.0, 5, seed + 41, 0.65) * 0.75) * m["hand"]
        c = blend(c, np.asarray(OLD, F) * (1 + noise(p, 60.0, seed + 42)[:, None] * 0.35), gl * 0.85)
        rough = rough + dirt * 0.12 - gl * 0.2
        c = blend(c, (0.1, 0.07, 0.05), m["nail"] * 0.9)
    for i, w in enumerate(spec.get("flayed", ())):
        flayed(p, np.stack([m["gx"], m["gy"], m["gz"]], 1), c, h, rough, w, spec["seed"] + 200 + i * 9)
    for i, (pos, r) in enumerate(spec["wounds"]):
        wound(p, c, h, rough, pos, r, seed + 50 + i * 7, min(0.005, r * 0.16))
        ro = p - np.asarray(pos, F)
        dr = drips(p, pos[2] - r * 0.4, r * 4.5, seed + 90 + i, 2.6 / r) * step(r, r * 0.6, np.abs(ro[:, 0])) * step(r * 1.6, r, np.abs(ro[:, 1]))
        c[:] = blend(c, np.asarray(OLD, F), dr * 0.85)
        rough[:] = rough * (1 - dr) + 0.42 * dr
    if "veins" in spec:
        rough = np.maximum(rough, 0.47)                    # damp, not varnished
    # dirt settles where the light doesn't reach
    sh = m["shade"]
    c = c * (0.42 + 0.58 * sh[:, None]) + np.array([0.02, 0.012, 0.008], F) * (1 - sh[:, None])
    return np.clip(c, 0.01, 0.95), h, np.clip(rough, 0.28, 0.95)


def ribs(p, n, c, h, rough, spec, seed):
    """Skin sunk between the ribs all over the chest, and a torn hole on one side with the bones showing."""
    H = spec["height"]
    ax = np.abs(p[:, 0])
    top, bot = H * 0.775, H * 0.60
    zone = step(top + 0.01, top - 0.03, p[:, 2]) * step(bot - 0.02, bot + 0.03, p[:, 2]) * step(0.17, 0.145, ax)
    slope = np.where(p[:, 1] < 0.02, 0.55, -0.35)
    phase = (p[:, 2] + ax * slope + (p[:, 1] - 0.02) * 0.3 + noise(p, 6.0, seed + 60) * 0.004) / (0.031 * H / 1.78)
    wave = np.cos(phase * 2 * np.pi) * 0.5 + 0.5             # 1 on a rib, 0 between two
    side = step(0.012, 0.045, ax)
    h = h + (wave ** 0.7) * zone * side * 0.0042
    c = blend(c, c * np.array([0.66, 0.6, 0.62], F), (1 - wave) * zone * side * 0.75)
    c = blend(c, c * 1.12, wave ** 3 * zone * side * 0.5)
    # the hole
    q = p - np.asarray(spec["ribs"], F)
    d = np.hypot(q[:, 0] / 0.075, q[:, 2] / 0.105) + fbm(p, 13.0, 5, seed + 61, 0.6) * 0.3
    d = np.where(p[:, 1] < 0.03, d, 9.0)
    hole = step(1.0, 0.93, d)
    flesh = step(1.25, 1.0, d)
    red = np.asarray(RAW, F) * (1 + fbm(p, 45.0, 4, seed + 62)[:, None] * 0.4)
    c = blend(c, red * 0.75, flesh * 0.95)
    c = blend(c, (0.45, 0.35, 0.25), np.exp(-((d - 1.22) / 0.05) ** 2) * 0.5)
    muscle = lines(p @ np.array([[1, 0, 0.8], [0, 1, 0], [-0.8, 0, 1]], F).T, (70, 70, 14), 0.4, seed + 63, 0.004)
    c = blend(c, red * 0.42 + muscle[:, None] * np.array([0.16, 0.035, 0.03], F), hole)
    bone = step(0.42, 0.62, wave + noise(p, 40.0, seed + 64) * 0.05) * hole
    bc = np.array([0.66, 0.56, 0.41], F) * (0.62 + 0.45 * wave[:, None] ** 2) * (1 + fbm(p, 70.0, 4, seed + 65)[:, None] * 0.12)
    bc = blend(bc, OLD, step(0.0, 0.8, fbm(p, 24.0, 4, seed + 66)) * 0.75)
    c = blend(c, c * 0.35, hole * step(0.42, 0.1, wave) * 0.8)
    c = blend(c, bc, bone)
    h = h - step(1.12, 0.92, d) * 0.006 + bone * np.sqrt(np.clip(wave, 0, 1)) * 0.0055 + flesh * muscle * 0.0006
    rough = rough * (1 - flesh) + (0.36 + 0.2 * bone) * flesh
    return c, h, rough


# ================================================================ cloth
def run_lengths(cloth, axis):
    """For every hole pixel: how many pixels to the cloth edge looking one way and the other way along an axis."""
    a = cloth if axis == 0 else cloth.T
    n = a.shape[0]
    i = np.arange(n)[:, None]
    last = np.maximum.accumulate(np.where(a, i, -10 ** 6), 0)
    nxt = np.minimum.accumulate(np.where(a, i, 10 ** 6)[::-1], 0)[::-1]
    d1, d2 = i - last, nxt - i
    return (d1, d2) if axis == 0 else (d1.T, d2.T)


def fray(cloth, island, px, seed, length=0.014, warp_keep=0.5, bridge=0.0):
    """Loose threads along every torn edge. cloth, island: masks; px = metres per pixel.
    bridge: how many of the sideways threads still span a rip, like the white strings in torn jeans."""
    size = cloth.shape[0]
    rng = np.random.default_rng(seed)
    solid = cloth
    out = cloth.copy()
    wob_y = ndi.gaussian_filter1d(rng.standard_normal((size,)), 14) * 9
    for axis, keep in ((0, warp_keep), (1, warp_keep * 0.8)):
        d1, d2 = run_lengths(solid, axis)
        across = np.arange(size)[None, :] if axis == 0 else np.arange(size)[:, None]
        along = np.arange(size)[:, None] if axis == 0 else np.arange(size)[None, :]
        sway = np.round(wob_y[along % size] * np.minimum(np.minimum(d1, d2), 24) / 24).astype(int)
        lane = (across + sway) % size
        # threads are a pixel or two wide, bunched up in places
        on = rng.random(size) < keep * (0.12 + 0.9 * (ndi.gaussian_filter1d(rng.random(size), 5, mode="wrap") > 0.5))
        far = (rng.random(size) ** 2 * length / px * 1.6 + 2).astype(int)
        far2 = (rng.random(size) ** 2 * length / px * 1.6 + 2).astype(int)
        hit = on[lane] & ((d1 < far[lane]) | (d2 < far2[lane]))
        if bridge and axis == 1:
            whole = rng.random(size) < bridge
            hit |= whole[lane] & (d1 + d2 < 0.11 / px)
        out |= hit & island
    return out


def cloth(size, pos, rest, nrm, cav, mask, spec, seed):
    """One garment. pos: where it hangs, rest: where it lay on the body before it was draped (tears,
    pockets and seams follow that one). spec: colour, kind and the tears. Returns albedo+alpha, height, rough."""
    p, q, n = pos[mask], rest[mask], nrm[mask]
    cv = cav[mask]
    base = np.asarray(spec["color"], F)
    px = float(np.median(np.linalg.norm(np.diff(spread(rest, mask), axis=1), axis=2)[mask[:, 1:]]))
    # ------------------------------------------------ where the cloth is gone
    gone = np.full(len(q), -1.0, F)                    # above 0 = no cloth
    rag = fbm(q, 24.0, 5, seed, 0.62)
    for t in spec["tears"]:
        at, along, L, W = (np.asarray(t[0], F), np.asarray(t[1], F), t[2], t[3])
        d = q - at
        along = along / np.linalg.norm(along)
        nn = np.asarray(t[4], F)
        across = np.cross(along, nn)
        a = d @ along / L
        b = d @ across / W
        facing = np.abs(d @ nn) < max(0.06, W * 1.3)
        v = 1 - np.abs(b + rag * 0.35 + noise(q, 9.0, seed + 5) * 0.25) - np.abs(a) ** 2.2 + rag * 0.12
        gone = np.maximum(gone, np.where(facing, v, -1))
    for f in spec.get("cuts", ()):                      # whole areas: hems, open fronts, torn off sleeves
        gone = np.maximum(gone, f(q, rag, seed))
    moth = noise(q, 42.0, seed + 6) * 0.7 + noise(q, 110.0, seed + 7) * 0.35 + fbm(q, 5.0, 2, seed + 8) * 0.3
    gone = np.maximum(gone, moth - spec.get("moth", 1.12))
    g = np.full((size, size), -1.0, F)
    g[mask] = gone
    solid = mask & (g <= 0)
    lab, k = ndi.label(solid)                           # drop crumbs that hang in the air
    if k:
        big = np.bincount(lab.ravel())
        solid &= (big > 0.0006 / px / px)[lab]
    alpha = fray(solid, mask, px, seed + 3, spec.get("fray", 0.014), spec.get("warp", 0.5), spec.get("bridge", 0.0))
    band = int(size * (1 - spec.get("collar", 0)))
    alpha[band:] = solid[band:]                         # the collar strip is stretched: threads would come out as blocks
    edge = ndi.distance_transform_edt(solid | ~mask)[mask] * px       # metres to the nearest hole
    loose = (alpha & ~solid)[mask]
    # ------------------------------------------------ the fabric
    c = np.repeat(base[None], len(q), 0)
    yy, xx = np.mgrid[0:size, 0:size].astype(F)
    X, Y = xx[mask], yy[mask]
    if spec["kind"] == "denim":
        tw = np.sin((X + Y * 0.5) * 2 * np.pi / 4.2) * 0.5
        slub = noise(np.stack([X * 0.35, Y * 0.012, X * 0], 1), 1.0, seed + 9)
        c *= 1 + tw[:, None] * 0.05 + slub[:, None] * 0.09
        h = tw * 0.00010 + slub * 0.00008
    else:
        wv = np.sin(X * 2 * np.pi / 3.4) * 0.3 + np.sin(Y * 2 * np.pi / 3.4) * 0.3
        slub = noise(np.stack([X * 0.3, Y * 0.02, X * 0], 1), 1.0, seed + 9) + noise(np.stack([X * 0.02, Y * 0.3, X * 0], 1), 1.0, seed + 10)
        c *= 1 + wv[:, None] * 0.03 + slub[:, None] * 0.035
        h = wv * 0.00007 + slub * 0.00005
    if "pattern" in spec:
        c = spec["pattern"](c, q)
    # fine wrinkles on top of the draped folds
    wr = fbm(q, (30, 30, 15), 4, seed + 11, 0.55)
    cr = lines(q, (22, 22, 11), 0.14, seed + 12, 0.02)
    fold = 1 - np.abs(noise(q + np.stack([wr, wr, wr], 1) * 0.006, (17, 17, 7.5), seed + 25))          # long soft folds that hang down
    h = h + wr * 0.0014 - cr * 0.0009 + fold ** 3 * 0.0042
    c *= (0.80 + 0.22 * fold)[:, None]
    # sun-bleached and rubbed thin on the ridges, darker in the creases
    ridge = np.clip(cv * 0.9 + wr * 0.18, -1, 1)
    fade = np.asarray(spec["fade"], F)
    worn = step(0.0, 0.8, ridge + fbm(q, 8.0, 4, seed + 13) * 0.5)
    for at, r in spec.get("worn", ()):
        worn = np.maximum(worn, step(1.3, 0.2, np.linalg.norm(q - np.asarray(at, F), axis=1) / r + rag * 0.25))
    c = blend(c, fade, worn * 0.55)
    c *= (1 + np.clip(ridge, -1, 0.3) * 0.38)[:, None]
    for f in spec.get("details", ()):                   # seams, pockets, buttons
        c, h = f(q, c, h, px)
    rough = 0.86 + wr * 0.04
    # ------------------------------------------------ years outside
    dn = fbm(q, 6.0, 6, seed + 14, 0.62)
    c = blend(c, c * np.array([0.66, 0.58, 0.46], F), step(-0.5, 0.9, dn) * 0.8)                          # brown film
    mud = step(0.35, 1.0, fbm(q, 11.0, 5, seed + 15, 0.65) + spec["mud"](q))
    c = blend(c, np.array([0.2, 0.155, 0.11], F) * (1 + noise(q, 80.0, seed + 16)[:, None] * 0.2), mud * 0.82)
    # tide marks where it got wet and dried again
    tide = np.exp(-((fbm(q, 4.5, 3, seed + 17) - 0.25) / 0.035) ** 2)
    c = blend(c, c * np.array([0.62, 0.52, 0.38], F), tide * 0.5)
    # ------------------------------------------------ blood
    stain = np.zeros(len(q), F)
    for at, r in spec["blood"]:
        d = np.linalg.norm((q - np.asarray(at, F)) * np.array([1, 1, 0.8], F), axis=1) / r
        stain = np.maximum(stain, step(1.2, 0.55, d + fbm(q, 12.0, 6, seed + 18, 0.65) * 0.42))
        o = np.abs(q[:, 0] - at[0]) < r * 0.9
        stain = np.maximum(stain, drips(q, at[2] - r * 0.3, r * 2.6, seed + 19, 3.2 / r) * o * (np.abs(q[:, 1] - at[1]) < 0.12))
    # splashes: many small drops, a few bigger ones, ragged and thinner toward the edge
    many = 0.55 * noise(q, 5.0, seed + 22) + 0.25 * noise(q, 260.0, seed + 21)
    spat = np.maximum(step(1.02, 1.30, noise(q, 125.0, seed + 20) + many), step(1.12, 1.45, noise(q, 60.0, seed + 26) + many) * 0.9)
    stain = np.maximum(stain, spat)
    old = np.array([0.225, 0.07, 0.05], F) * (0.8 + 0.4 * base.mean())
    soak = np.clip(stain * (0.72 + 0.35 * fbm(q, 16.0, 5, seed + 24, 0.6)), 0, 1)                      # soaked through in places, a smear in others
    c = c * (1 - soak[:, None] * np.array([0.52, 0.76, 0.80], F))                                       # dried blood is brown, not pink
    c = blend(c, old * (1 + fbm(q, 30.0, 4, seed + 23)[:, None] * 0.3), step(0.25, 0.9, soak) * 0.88)
    c = blend(c, old * 0.62, spat * 0.75)
    ring = np.exp(-((stain - 0.45) / 0.22) ** 2) * (stain > 0.04)
    c = blend(c, (0.1, 0.035, 0.025), ring * 0.3)                                                        # dark dried edge
    rough = rough - step(0.7, 1.0, stain) * 0.2
    # ------------------------------------------------ torn edges: pale threads, thinned cloth, a curled lip
    ed = step(0.012, 0.0, edge)
    c = blend(c, fade * np.array([0.9, 0.86, 0.78], F), ed * 0.42 * (0.6 + 0.4 * rag))
    h += np.exp(-((edge - 0.004) / 0.0025) ** 2) * 0.0011
    c = blend(c, fade * np.array([0.8, 0.75, 0.66], F), loose * 0.75)
    a = np.zeros((size, size), F)
    a[alpha] = 1
    a = np.maximum(ndi.gaussian_filter(a, 0.55), 0)
    H, Rg = np.zeros((size, size), F), np.zeros((size, size), F)
    C = np.zeros((size, size, 3), F)
    H[mask], Rg[mask], C[mask] = h, np.clip(rough, 0.4, 1), np.clip(c, 0.01, 0.95)
    return C, np.clip(a * 1.25, 0, 1), H, Rg


# ================================================================ hair
def hair_atlas(size, dark, light, strips, seed):
    """Strands of hair, painted one by one. strips: [(strands, spread)], left to right; roots at the top.
    Returns albedo (3), alpha and height."""
    ss = 2
    W = size * ss
    al = np.zeros((W, W), F)
    dep = np.zeros((W, W), F)
    col = np.zeros((W, W, 3), F)
    rng = np.random.default_rng(seed)
    dark, light = np.asarray(dark, F), np.asarray(light, F)
    rows = np.arange(W)
    t = rows / W
    cw = W / len(strips)
    for i, (count, spreadw, stray) in enumerate(strips):
        x0 = (i + 0.5) * cw
        locks = rng.uniform(-0.42, 0.42, max(2, count // 14)) * spreadw                 # strands stick together in locks
        order = np.sort(rng.random(count))
        for k in range(count):
            lock = locks[rng.integers(len(locks))]
            root = rng.uniform(-0.46, 0.46) * (0.55 + 0.45 * spreadw)
            free = rng.random() < stray
            tip = lock + rng.normal(0, 0.028) if not free else rng.uniform(-0.45, 0.45)
            s = t ** rng.uniform(0.7, 1.3)
            wave = np.sin(t * rng.uniform(3, 9) + rng.uniform(0, 6.3)) * rng.uniform(0.004, 0.03) * t
            x = x0 + (root * (1 - s) + tip * s + wave) * cw * 0.94
            begin = rng.random() ** 1.5 * 0.07
            end = rng.uniform(0.62, 1.0) if not free else rng.uniform(0.4, 0.95)
            wid = rng.uniform(0.9, 2.1) * ss * size / 1024 * np.clip((end - t) * 9, 0.0, 1)
            tone = np.clip(rng.normal(0.42, 0.24), 0, 1)
            shade = 0.45 + 0.55 * order[k]                                              # the ones on top are lighter
            c = (dark + (light - dark) * tone) * shade
            z = order[k]
            for o in range(-3 * ss, 3 * ss + 1):
                xi = np.floor(x).astype(int) + o
                cover = np.clip(wid + 0.5 - np.abs(xi + 0.5 - x), 0, 1)
                ok = (cover > 0.02) & (t > begin) & (xi > (i * cw + 1)) & (xi < (i + 1) * cw - 1) & (t < end)
                r, xx, cc = rows[ok], xi[ok], cover[ok]
                round_ = 1 - 0.45 * (np.abs(xx + 0.5 - x[ok]) / np.maximum(wid[ok], 0.6)) ** 2
                col[r, xx] += (c * round_[:, None] - col[r, xx]) * cc[:, None]
                dep[r, xx] += (z + round_ * 0.15 - dep[r, xx]) * cc
                al[r, xx] = np.maximum(al[r, xx], cc)
    f = lambda a: a.reshape(size, ss, size, ss, *a.shape[2:]).mean((1, 3))
    a = f(al)
    c = f(col * al[..., None]) / np.maximum(a, 1e-3)[..., None]
    # darker and greasier at the roots; dust toward the tips
    v = np.linspace(0, 1, size, dtype=F)[:, None, None]
    c = c * (0.55 + 0.45 * np.clip(v * 4, 0, 1))
    c = c + (np.array([0.27, 0.22, 0.16], F) - c) * np.clip(v - 0.55, 0, 1) * 0.35
    c = spread(c, a > 0.08)
    d = f(dep)
    return c, np.clip(a * 1.35, 0, 1), d


# ================================================================ eyes, teeth, gums, tongue (one small picture)
def parts_atlas(size, seed, iris=(0.52, 0.56, 0.54)):
    """Four squares: eye (top left), teeth (top right, crown tip at the bottom), gums, tongue."""
    h = size // 2
    y, x = np.mgrid[0:h, 0:h].astype(F) / h
    pts = lambda k: np.stack([x.ravel(), y.ravel(), np.full(h * h, k, F)], 1)
    out, ro, he = np.zeros((size, size, 3), F), np.full((size, size), 0.4, F), np.zeros((size, size), F)
    # eye: yellowed, bloodshot, with a clouded iris
    p = pts(0.1)
    dx, dy = p[:, 0] - 0.5, p[:, 1] - 0.5
    r = np.hypot(dx, dy)
    c = np.repeat(np.array([[0.74, 0.70, 0.60]], F), h * h, 0)
    c = blend(c, (0.52, 0.36, 0.26), step(0.22, 0.48, r + fbm(p, 6.0, 3, seed) * 0.05) * 0.8)
    q = np.stack([np.arctan2(dy, dx) * 0.5, r * 0.5, p[:, 2]], 1)
    ves = np.maximum(lines(q, (9, 5, 1), 0.10, seed + 1, 0.05), lines(q, (18, 9, 1), 0.10, seed + 2, 0.04) * 0.7)
    c = blend(c, (0.45, 0.07, 0.05), ves * step(0.15, 0.3, r) * 0.8)
    ir = step(0.205, 0.185, r)
    fib = noise(np.stack([np.arctan2(dy, dx) * 1.2, r * 0.25, p[:, 2]], 1), 14.0, seed + 3)
    c = blend(c, np.asarray(iris, F) * (1 + fib[:, None] * 0.16), ir)
    c = blend(c, (0.3, 0.33, 0.32), np.exp(-((r - 0.19) / 0.014) ** 2) * 0.75)
    c = blend(c, (0.2, 0.22, 0.22), step(0.075, 0.055, r) * 0.8)
    c = blend(c, (0.72, 0.75, 0.72), step(-0.1, 0.8, fbm(p, 5.0, 4, seed + 4)) * step(0.24, 0.14, r) * 0.4)      # cataract
    out[:h, :h] = c.reshape(h, h, 3)
    ro[:h, :h] = 0.12
    # teeth: brown at the gum, stained, cracked, a thin worn edge
    p = pts(0.4)
    v = p[:, 1]
    c = np.repeat(np.array([[0.60, 0.51, 0.34]], F), h * h, 0)
    c = blend(c, (0.33, 0.2, 0.1), step(0.45, 0.0, v + fbm(p, 9.0, 4, seed + 5) * 0.18) * 0.9)
    c = blend(c, (0.52, 0.4, 0.22), step(0.0, 0.8, fbm(p, (16, 4, 1), 4, seed + 6)) * 0.7)
    c = blend(c, (0.2, 0.05, 0.03), step(0.45, 0.9, fbm(p, 6.0, 5, seed + 7, 0.65)) * 0.85)                      # blood
    ck = lines(p, (22, 5, 1), 0.06, seed + 8, 0.02)
    c = blend(c, (0.22, 0.14, 0.08), ck * 0.6)
    out[:h, h:] = c.reshape(h, h, 3)
    ro[:h, h:] = 0.5
    he[:h, h:] = (-ck).reshape(h, h) * 0.3
    # gums and tongue: dark, wet, bloodless
    for k, (r0, c0, col, sc) in enumerate(((h, 0, (0.28, 0.095, 0.085), 12.0), (h, h, (0.27, 0.11, 0.105), 26.0))):
        p = pts(0.7 + k * 0.2)
        b = fbm(p, sc, 4, seed + 9 + k)
        c = np.asarray(col, F)[None] * (1 + b[:, None] * 0.35)
        c = blend(c, (0.09, 0.03, 0.03), step(0.2, 1.0, fbm(p, 5.0, 4, seed + 12 + k)) * 0.8)
        out[r0:r0 + h, c0:c0 + h] = c.reshape(h, h, 3)
        he[r0:r0 + h, c0:c0 + h] = b.reshape(h, h)
        ro[r0:r0 + h, c0:c0 + h] = 0.55
    gx, gy = np.gradient(he, axis=1) * size * 0.012, np.gradient(he, axis=0) * size * 0.012
    nm = np.stack([-gx, gy, np.ones_like(gx)], 2)
    nm /= np.linalg.norm(nm, axis=2, keepdims=True)
    return np.clip(out, 0.01, 0.95), ro, nm * 0.5 + 0.5
