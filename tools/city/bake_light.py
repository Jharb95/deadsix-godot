"""
Works out the light that isn't a lamp you can see: how much sky reaches every spot, and lamplight bounced off walls.
  python3 tools/city/bake_light.py <city_for_light.json> <out folder>
build_city.gd writes city_for_light.json into the game's user folder; pack_light.gd turns the result into maps/city/light_*.res.
"""
import json, math, sys, time
import numpy as np
from numba import njit, prange

D = json.load(open(sys.argv[1])); OUT = sys.argv[2]
FROM, CELL, SHAPE = np.array([-264., -4., -224.]), 2.0, (264, 24, 224)
VOX_ = VOX = 0.5                                            # the city as little cubes: is something there?
VS = tuple(int(n * CELL / VOX) for n in SHAPE)
t0 = time.time()
solids = np.array(D["solids"], np.float64)
city = np.zeros(VS, np.uint8)


@njit(parallel=True, cache=True)
def fill(grid, frm, vox, solids, grow):
    nx, ny, nz = grid.shape
    for k in range(len(solids)):
        s = solids[k]; h = s[12:15] / 2 + grow
        ex = np.array([abs(s[0 + i]) * h[0] + abs(s[3 + i]) * h[1] + abs(s[6 + i]) * h[2] for i in range(3)])
        lo = np.zeros(3, np.int64); hi = np.zeros(3, np.int64); n = (nx, ny, nz)
        for i in range(3):
            lo[i] = max(0, int(math.floor((s[9 + i] - ex[i] - frm[i]) / vox))); hi[i] = min(n[i] - 1, int(math.floor((s[9 + i] + ex[i] - frm[i]) / vox)))
        for x in prange(lo[0], hi[0] + 1):
            for y in range(lo[1], hi[1] + 1):
                for z in range(lo[2], hi[2] + 1):
                    dx = frm[0] + (x + .5) * vox - s[9]; dy = frm[1] + (y + .5) * vox - s[10]; dz = frm[2] + (z + .5) * vox - s[11]
                    if abs(dx * s[0] + dy * s[1] + dz * s[2]) <= h[0] and abs(dx * s[3] + dy * s[4] + dz * s[5]) <= h[1] and abs(dx * s[6] + dy * s[7] + dz * s[8]) <= h[2]:
                        grid[x, y, z] = 1


fill(city, FROM, VOX, solids, VOX * .3)
# the ground, except where the canal is
city[:, :int((0 - FROM[1]) / VOX), :] = np.where(np.zeros((1, 1, 1), bool), 0, 1)
canal = json.load(open(__file__.replace("bake_light.py", "layout.json")))["canal"]
line = np.array(canal["line"]); zz = FROM[2] + (np.arange(VS[2]) + .5) * VOX
cx = np.interp(zz, line[:, 1], line[:, 0]); xx = FROM[0] + (np.arange(VS[0]) + .5) * VOX
open_ = np.abs(xx[:, None] - cx[None]) < canal["width"] / 2 + .3
city[:, 1:int((0 - FROM[1]) / VOX), :][np.broadcast_to(open_[:, None, :], (VS[0], int((0 - FROM[1]) / VOX) - 1, VS[2]))] = 0
fill(city, FROM, VOX, solids[(solids[:, 10] < 0)], .05) if (solids[:, 10] < 0).any() else None
print("cubes", round(time.time() - t0, 1), city.mean())


def sphere(n):
    i = np.arange(n) + .5; p = np.arccos(1 - 2 * i / n); t = math.pi * (1 + 5 ** .5) * i
    return np.stack([np.cos(t) * np.sin(p), np.cos(p), np.sin(t) * np.sin(p)], 1)


@njit(cache=True)
def march(grid, p0, p1, p2, d, far):
    """How far you can see (in cubes) from p, or -1 when you see out of the block."""
    nx, ny, nz = grid.shape; s = .75
    while s < far:
        x = p0 + d[0] * s; y = p1 + d[1] * s; z = p2 + d[2] * s
        if y >= ny: return -1.
        if x < 0 or z < 0 or x >= nx or z >= nz or y < 0: return -1. if y >= 0 and d[1] > 0 else s
        if grid[int(x), int(y), int(z)]: return s
        s += .8
    return -1.


@njit(parallel=True, cache=True)
def outside(grid, shape, k, dirs, lamps, far):
    """R sky, G lamplight that has bounced once, B lamplight straight from street lamps."""
    X, Y, Z = shape; out = np.zeros((X, Y, Z, 3), np.float32); n = len(dirs)
    for x in prange(X):
        near = np.zeros(400, np.int64)
        for z in range(Z):
            c = 0
            for i in range(len(lamps)):
                if abs(lamps[i, 0] / k - x) < 14 and abs(lamps[i, 2] / k - z) < 14 and c < 400: near[c] = i; c += 1
            for y in range(Y):
                p0, p1, p2 = (x + .5) * k, (y + .5) * k, (z + .5) * k
                if grid[int(p0), int(p1), int(p2)]:
                    # inside something: step up out of it a little, so the cell isn't black where it touches the street
                    if y + 1 < Y and not grid[int(p0), min(grid.shape[1] - 1, int(p1 + k * .5)), int(p2)]: p1 += k * .5
                    else: out[x, y, z, 0] = -1; continue
                sky = 0.; low = 0.; w = 0.
                for i in range(n):
                    d = dirs[i]; s = march(grid, p0, p1, p2, d, 220.)
                    if d[1] > -.05:
                        w += 1
                        if s < 0: sky += 1
                        else: sky += .13                       # facades aren't black either
                    elif s < 0 or s > 0: low += 0
                out[x, y, z, 0] = sky / w
                b = 0.
                for q in range(c):
                    l = lamps[near[q]]; d0 = l[0] - p0; d1 = l[1] - p1; d2 = l[2] - p2; r = math.sqrt(d0 * d0 + d1 * d1 + d2 * d2) + 1e-6
                    if r > 44: continue
                    d = np.array([d0 / r, d1 / r, d2 / r]); s = march(grid, p0, p1, p2, d, r - 1.5)
                    m = r * VOX_
                    if s < 0 or s >= r - 2.5:
                        if d[1] > .22: b += l[3] * min(1., (d[1] - .22) * 2.2) / (1.2 + m * m * .09)
                out[x, y, z, 2] = b
    return out


pass
street = np.array([[*((np.array(l[:3]) - FROM) / VOX), l[3]] for l in D["street"]] or [[0, 0, 0, 0]], np.float64)
o = outside(city, SHAPE, CELL / VOX, sphere(96), street, 220.)
print("outside", round(time.time() - t0, 1))


def spread(a, bad, times=2):
    """Cells inside walls get their neighbors' light, so no dark edges show where a wall cuts a cell."""
    a = a.copy(); good = ~bad
    for _ in range(times):
        s = np.zeros_like(a); n = np.zeros(good.shape, np.float32); g = np.where(good[..., None], a, 0)
        for ax in range(3):
            for sh in (1, -1):
                q = np.roll(g, sh, ax); m = np.roll(good, sh, ax).astype(np.float32); s += q; n += m
        new = ~good & (n > 0); a[new] = s[new] / n[new][:, None]; good |= new
    a[~good] = 0
    return a


bad = o[..., 0] < 0
o = spread(np.maximum(o, 0), bad, 3)
# bounced street light: blurred, from what falls on the ground and walls
from scipy import ndimage as nd
g = o[..., 2] * .35
o[..., 1] = nd.gaussian_filter(g, (2.2, 1.6, 2.2)) * .55
for p in D["glass"]: pass


@njit(parallel=True, cache=True)
def room(grid, fine, k, dirs, lamps, sky_of, last):
    """One pass for a room block: grid = cubes of 25 cm lined up with the walls, last = light of the pass before."""
    X, Y, Z = last.shape[:3]; out = np.zeros((X, Y, Z, 3), np.float32); n = len(dirs)
    for x in prange(X):
        for y in range(Y):
            for z in range(Z):
                p0, p1, p2 = (x + .5) * k, (y + .5) * k, (z + .5) * k
                if grid[int(p0), int(p1), int(p2)] and grid[int(p0 + .8) if p0 + .8 < grid.shape[0] else int(p0), int(p1), int(p2)] and grid[int(p0), int(p1), int(p2 + .8) if p2 + .8 < grid.shape[2] else int(p2)]:
                    out[x, y, z, 0] = -1; continue
                r0 = 0.; r1 = 0.; r2 = 0.
                for i in range(n):
                    d = dirs[i]; s = march(grid, p0, p1, p2, d, 400.)
                    if s < 0 or (s > 0 and not (0 <= p0 + d[0] * s < grid.shape[0] and 0 <= p2 + d[2] * s < grid.shape[2] and 0 <= p1 + d[1] * s < grid.shape[1])):
                        r0 += max(.12, min(1., .35 + d[1] * 2)) if d[1] > -.12 else .06          # out through a window: street and sky
                    else:
                        q = max(0., s - 1.2); a = min(X - 1, max(0, int((p0 + d[0] * q) / k))); b = min(Y - 1, max(0, int((p1 + d[1] * q) / k))); c = min(Z - 1, max(0, int((p2 + d[2] * q) / k)))
                        v = last[a, b, c]
                        if v[0] >= 0: r0 += v[0] * .5; r1 += v[1] * .52; r2 += v[2] * .52
                out[x, y, z, 0] = r0 / n; out[x, y, z, 1] = r1 / n; out[x, y, z, 2] = r2 / n
                for q in range(len(lamps)):
                    l = lamps[q]; d0 = l[0] - p0; d1 = l[1] - p1; d2 = l[2] - p2; r = math.sqrt(d0 * d0 + d1 * d1 + d2 * d2) + 1e-6; m = r * fine
                    if m > l[5] * 1.8: continue
                    d = np.array([d0 / r, d1 / r, d2 / r]); s = march(grid, p0, p1, p2, d, max(0., r - 2.2))
                    if s < 0 or s >= r - 2.2:
                        e = l[3] * .9 / (.6 + m * m * .55) * max(0., 1 - (m / (l[5] * 1.8)) ** 2)
                        if l[4] > .5: out[x, y, z, 2] += e
                        else: out[x, y, z, 1] += e
    return out


sx, sy, sz = D["size"]
inn = np.zeros((sx, sy, max(sz, 1), 3), np.float32)
dirs = sphere(80)
lamps = D["lamps"]
for i, r in enumerate(D["rooms"]):
    f = np.array(r["frame"]); B = f[:9].reshape(3, 3); org = f[9:]; frm = np.array(r["from"]); n = r["cells"]; fine = .25; k = 2.
    grid = np.zeros(tuple(int(c * 2) for c in n), np.uint8)
    mid = org + (frm + np.array(n) * .25) @ B
    near = solids[np.linalg.norm(solids[:, 9:12] - mid, axis=1) < np.linalg.norm(np.array(n) * .5) * .5 + np.linalg.norm(solids[:, 12:15], axis=1) / 2 + 1].copy()
    # into the room's own space
    m = near.copy()
    for a in range(3): m[:, a * 3:a * 3 + 3] = near[:, a * 3:a * 3 + 3] @ B.T
    m[:, 9:12] = (near[:, 9:12] - org) @ B.T
    fill(grid, frm, fine, m, fine * .3)
    grid[:, :max(0, int((0.0 - frm[1]) / fine)), :] = 1
    mine = [l for l in lamps if l[6] == i]
    la = np.array([[*((np.array(l[:3]) - org) @ B.T / fine - frm / fine), l[3], l[4], l[5]] for l in mine] or [[0, 0, 0, 0, 0, .1]], np.float64)
    last = np.zeros((*n, 3), np.float32)
    for go in range(3): last = room(grid, fine, k, dirs, la, 0, last)
    last = spread(np.maximum(last, 0), last[..., 0] < 0, 3)
    a, b, c = (int(v) for v in r["at"])
    inn[a:a + n[0], b:b + n[1], c:c + n[2]] = last
print("inside", round(time.time() - t0, 1), inn.shape)
for name, v in (("outside", o), ("inside", inn)):
    q = np.uint8(np.clip(np.sqrt(np.clip(v, 0, 1)), 0, 1) * 255 + .5)
    np.ascontiguousarray(q.transpose(2, 1, 0, 3)).tofile(f"{OUT}/{name}.raw")        # slices of z, rows of y
    open(f"{OUT}/{name}.txt", "w").write(" ".join(str(s) for s in q.shape[:3]))
    print(name, [round(float(x), 3) for x in v.reshape(-1, 3).mean(0)], [round(float(x), 2) for x in v.reshape(-1, 3).max(0)])
