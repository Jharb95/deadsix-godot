"""
The boss's welder's apron: split-leg leather, the kind real welders wear (one bib, a separate flap over each thigh, so
he can walk without the leather cutting through his legs), hung on two straps that cross on his back and a belt.

The leather is laid over him the way it would hang: a grid is thrown at his front from straight ahead, stands off the
highest points and falls straight down from there. Each point follows the bones of the skin behind it.
Called by remodel.py; the look (colour, burns, stitches) is painted here too.
"""
import math
import numpy as np
import bpy
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
from scipy import ndimage as ndi
from scipy.spatial import cKDTree
import paint
from paint import F, blend, fbm, lines, step
import remodel_kit as kit

TRUNK = ("spine", "breast", "pelvis", "root", "clavicle", "shoulder")
LEGS = ("upperleg", "lowerleg")


def solid(objs, body, keep):
    """The surface of the body and the clothes on it, only where the strongest bone is one of keep."""
    vs, fs = [], []
    for o in objs:
        dom = kit.dominant(o)
        base = len(vs)
        vs += [v.co.copy() for v in o.data.vertices]
        fs += [[base + i for i in p.vertices] for p in o.data.polygons if all(dom[i].startswith(keep) for i in p.vertices)]
    return BVHTree.FromPolygons(vs, fs)


class Sheet:
    """Pieces of leather collected into one mesh."""

    def __init__(self):
        self.co, self.flat, self.edge, self.uv, self.faces, self.keep = [], [], [], [], [], []

    def grid(self, P, flat, edge, uv, keep):
        """P: rows x columns x 3. flat: where each point lies on the uncut hide, in metres. edge: metres to the rim."""
        r, c = P.shape[:2]
        base = len(self.co)
        self.co += [tuple(p) for p in P.reshape(-1, 3)]
        self.flat += [tuple(p) for p in flat.reshape(-1, 3)]
        self.edge += list(edge.reshape(-1))
        self.uv += [tuple(p) for p in uv.reshape(-1, 2)]
        self.keep += [keep] * (r * c)
        for i in range(r - 1):
            for j in range(c - 1):
                a = base + i * c + j
                self.faces.append((a, a + c, a + c + 1, a + 1))


def hang(bvh, X, Z, gap, back):
    """Depth of a sheet hanging in front of bvh at the grid X, Z (rows go down)."""
    Y = np.full(X.shape, np.nan)
    for i in range(X.shape[0]):
        for j in range(X.shape[1]):
            h = bvh.ray_cast(V((X[i, j], -3, Z[i, j])), V((0, 1, 0)))
            if h[0] is not None:
                Y[i, j] = h[0].y
    Y = np.where(np.isnan(Y) | (Y > back), back, Y)
    skin = Y.copy()
    for i in range(1, len(Y)):
        Y[i] = np.minimum(Y[i], Y[i - 1] + abs(Z[i] - Z[i - 1]) * 0.22)      # leather falls, it doesn't cling
    Y = ndi.gaussian_filter(Y, (2.6, 3.2), mode="nearest")
    for _ in range(3):
        Y = np.minimum(Y, skin - gap)
        Y = ndi.gaussian_filter(Y, 0.8, mode="nearest")
    return np.minimum(Y, skin - gap * 0.8)


def around(bvh, pts, dirs, gap):
    """Points pressed onto the body from outside."""
    out, last = [], None
    for p, d in zip(pts, dirs):
        h = bvh.ray_cast(V(p) + V(d) * 1.5, -V(d))
        q = np.array(h[0]) + np.array(d) * gap if h[0] is not None else last
        out.append(q if q is not None else np.array(p) + np.array(d) * 0.2)
        last = out[-1]
    return ndi.gaussian_filter1d(np.array(out), 1.5, axis=0, mode="nearest")


def apron(ctx, objs):
    rig, H = ctx["rig"], ctx["spec"]["height"]
    at = lambda b: np.array(rig.data.bones[b].head_local)
    body = ctx["ob"]
    trunk, legs = solid(objs, body, TRUNK), solid(objs, body, LEGS + ("pelvis", "root"))
    hip, top = at("upperleg01.L")[2] + 0.01 * H, at("spine01")[2] + 0.02 * H
    side = at("spine03")[1] + 0.02 * H
    S = Sheet()
    # ---------------------------------------------------- the bib
    R, C = 54, 40
    t, s = np.linspace(0, 1, R)[:, None] * np.ones((1, C)), np.ones((R, 1)) * np.linspace(-1, 1, C)
    half = H * (0.082 + 0.082 * step(0.02, 0.62, t))
    X, Z = s * half, top + (hip - 0.045 * H - top) * t
    Z = Z - 0.012 * H * (1 - s ** 2) * step(0.8, 1, t) + 0.006 * H * s ** 2 * step(0.1, 0, t)
    Y = hang(trunk, X, Z, 0.020, side)
    Y += 0.006 * np.sin(s * 9 + 1) * step(0.4, 1, t)
    long, wide = (top - hip + 0.045 * H), H * 0.33
    flat = np.stack([X, Z, np.zeros_like(X)], 2)
    edge = np.minimum(np.minimum(t, 1 - t) * long, (1 - np.abs(s)) * half)
    k = 0.60 / long                                                     # texture per metre, the same for every piece
    S.grid(np.stack([X, Y, Z], 2), flat, edge, np.stack([0.30 + X * k, 0.985 - t * 0.60], 2), TRUNK)
    corners = [np.array([X[1, j], Y[1, j], Z[1, j]]) for j in (2, C - 3)]
    waist = np.array([Y[int(R * .66), 0], Z[int(R * .66), 0]])
    # ---------------------------------------------------- one flap a leg
    R, C = 44, 22
    for n, sd in enumerate(("L", "R")):
        a, b, c = at(f"upperleg01.{sd}"), at(f"lowerleg01.{sd}"), at(f"foot.{sd}")
        z1 = b[2] - (0.10 if sd == "L" else 0.05) * H
        t, s = np.linspace(0, 1, R)[:, None] * np.ones((1, C)), np.ones((R, 1)) * np.linspace(-1, 1, C)
        Z = hip + (z1 - hip) * t
        mid = np.where(Z > b[2], b[0] + (a[0] - b[0]) * (Z - b[2]) / (a[2] - b[2]), b[0] + (c[0] - b[0]) * (b[2] - Z) / (b[2] - c[2]))
        half = H * 0.066 * (1 + 0.10 * t)
        X = mid + s * half
        Y = hang(legs, X, Z, 0.013, b[1] + 0.01 * H)
        Y += 0.005 * np.sin(s * 5 + n * 2) * t
        flat = np.stack([X, Z, np.full_like(X, 1.0 + n)], 2)
        edge = np.minimum(np.minimum(t + 0.2, 1 - t) * (hip - z1), (1 - np.abs(s)) * half)
        S.grid(np.stack([X, Y, Z], 2), flat, edge, np.stack([0.74 + 0.0 * n + (X - mid) * k, 0.985 - n * 0.49 - t * (hip - z1) * k], 2), LEGS)
    # ---------------------------------------------------- straps over the shoulders, crossing on the back, and the belt
    w = 0.013 * H
    c0 = at("spine02")

    def strap(path, dirs, across, v):
        path = np.array(path)
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
        g = np.stack([path + across * o for o in (-w, 0, w)], 1)
        fl = np.stack([np.stack([run, np.full_like(run, o + v), np.full_like(run, 4.0)], 1) for o in (-w, 0, w)], 1)
        ed = np.stack([np.zeros_like(run), np.full_like(run, w), np.zeros_like(run)], 1)
        uv = np.stack([np.stack([0.02 + run / run[-1] * 0.94, np.full_like(run, v + o * 0.018)], 1) for o in (-1, 0, 1)], 1)
        S.grid(g, fl, ed, uv, TRUNK)

    for n, p in enumerate(corners):
        a0 = math.atan2(p[2] - c0[2], p[1] - c0[1])
        a1 = math.atan2(waist[1] - c0[2], 0.12 * H)
        ang = np.linspace(a0, a1, 46)
        xs = np.linspace(p[0], -p[0] * 1.25, 46) * 0.4 + np.where(np.linspace(0, 1, 46) < 0.4, p[0], p[0] + (-p[0] * 2.25) * step(0.4, 1, np.linspace(0, 1, 46))) * 0.6
        dirs = [(0, math.cos(q), math.sin(q)) for q in ang]
        path = around(trunk, [(x, c0[1], c0[2]) for x in xs], dirs, 0.010)
        path[0] = p + np.array([0, -0.004, 0])
        path[1] = (path[0] + path[2]) / 2
        strap(path, dirs, np.array([1.0, 0, 0]), 0.30 - n * 0.06)
    ang = np.linspace(math.radians(-20), math.radians(200), 50)
    dirs = [(math.cos(q), math.sin(q), 0) for q in ang]
    path = around(trunk, [(0, side, waist[1])] * 50, dirs, 0.012)
    strap(path, dirs, np.array([0, 0, 1.0]), 0.18)
    # ---------------------------------------------------- mesh, bones
    me = bpy.data.meshes.new("Apron")
    me.from_pydata(S.co, [], S.faces)
    ob = bpy.data.objects.new("Apron", me)
    bpy.context.scene.collection.objects.link(ob)
    ul = me.uv_layers.new(name="UVMap")
    for loop in me.loops:
        ul.data[loop.index].uv = S.uv[loop.vertex_index]
    for p in me.polygons:
        p.use_smooth = True
    names = [g.name for g in body.vertex_groups]
    groups = {n: ob.vertex_groups.new(name=n) for n in names}
    dom = kit.dominant(body)
    co = ctx["co"]
    for keep in {id(k): k for k in S.keep}.values():
        ids = [i for i, d in enumerate(dom) if d.startswith(keep)]
        tree = cKDTree(co[ids])
        mine = [i for i, k_ in enumerate(S.keep) if k_ is keep]
        dist, near = tree.query(np.array(S.co)[mine], k=6)
        for i, ds, ns in zip(mine, dist, near):
            mix, tot = {}, 0.0
            for d, m in zip(ds, ns):
                f = 1 / (d + 0.01)
                for g in body.data.vertices[ids[m]].groups:
                    if names[g.group].startswith(keep):
                        mix[g.group] = mix.get(g.group, 0) + g.weight * f
                        tot += g.weight * f
            for g, x in sorted(mix.items(), key=lambda q: -q[1])[:4]:
                groups[names[g]].add([i], x / tot, "REPLACE")
    leather(ob, np.array(S.flat, F), np.array(S.edge, F), ctx["looks"]["seed"])
    return ob


def leather(ob, flat, edge, seed):
    g = ob.data
    pos = kit.arr(v.co for v in g.vertices)
    maps, mask = kit.unroll(ob, np.concatenate([pos, flat, edge[:, None]], 1).astype(F), kit.BIG)
    px = maps[mask]
    p3, p, e = px[:, :3], px[:, 3:6] * np.array([1, 1, 0.7], F), px[:, 6]
    bib, strap = px[:, 5] < 0.5, px[:, 5] > 3
    big, mid, fine = fbm(p, 1.6, 4, seed), fbm(p, 9, 4, seed + 3), fbm(p, 60, 3, seed + 5)
    c = np.array([0.062, 0.034, 0.019], F) * (1 + 0.32 * big + 0.20 * mid + 0.10 * fine)[:, None]
    h = -lines(p, 34, 0.10, seed + 7, 0.004) * 0.00035 + fine * 0.00012            # pebbled hide
    r = 0.62 + 0.10 * mid
    # creases where it bends, rubbed pale on top
    cr = lines(p, (3.0, 7.0, 3.0), 0.05, seed + 9, 0.03)
    h -= cr * 0.0012
    rub = step(0.35, 1.3, big + mid * 0.8)
    c = blend(c, (0.125, 0.076, 0.043), rub * 0.6)
    c = c * (1 - 0.45 * cr)[:, None]
    scr = lines(p, (26, 5, 5), 0.018, seed + 13, 0.02) * step(0.2, 0.9, mid)
    c = blend(c, (0.20, 0.14, 0.09), scr * 0.6)
    # soot from the bottom up and round the belly
    soot = step(-0.2, 1.1, fbm(p, 3, 4, seed + 17) + 0.5 * step(0.25, 0.0, e / 0.2) - 0.2)
    c = blend(c, (0.011, 0.0095, 0.0085), soot * 0.8)
    r += soot * 0.18
    # spatter burns: small black craters with a pale hard rim
    rng = np.random.default_rng(seed)
    hole = np.zeros(len(p), F)
    pick = rng.choice(len(p), 130, replace=False)
    for n, i in enumerate(pick):
        rr = rng.uniform(0.003, 0.009) if n > 12 else rng.uniform(0.012, 0.026)
        q = p - p[i]
        near = np.flatnonzero((np.abs(q[:, 0]) < rr * 3) & (np.abs(q[:, 1]) < rr * 3) & (np.abs(q[:, 2]) < 0.1))
        d = np.linalg.norm(q[near, :2], axis=1) / rr * (1 + 0.35 * mid[near])
        c[near] = blend(c[near], (0.012, 0.010, 0.009), step(1.7, 0.7, d))
        c[near] = blend(c[near], (0.15, 0.115, 0.085), np.exp(-((d - 1.05) / 0.14) ** 2) * 0.6)
        h[near] -= step(1.0, 0.5, d) * 0.0015
        h[near] += np.exp(-((d - 1.05) / 0.2) ** 2) * 0.0008
        if n <= 12:
            hole[near] = np.maximum(hole[near], step(0.62, 0.55, d))
    # rim: stitched hem, burnt and nibbled at the bottom
    e2 = e + 0.004 * mid + 0.002 * fine
    along = p[:, 0] + p[:, 1]
    h += step(0.017, 0.014, e) * 0.0012 * ~strap
    stitch = np.exp(-((e - 0.011) / 0.0011) ** 2) * (np.sin(along * 2 * np.pi / 0.0085) > -0.2)
    c = blend(c, (0.24, 0.20, 0.145), stitch * 0.75)
    h -= stitch * 0.0004
    c = blend(c, (0.030, 0.022, 0.016), step(0.006, 0.0, e) * 0.8)
    low = ~strap & ~bib
    bite = low & (e2 < 0.006 + 0.022 * step(0.3, 1.0, fbm(p, 7, 3, seed + 23)))
    hole = np.maximum(hole, bite.astype(F))
    # a pocket on the bib for his welding rods
    if bib.any():
        zc = (p[bib, 1].max() + p[bib, 1].min()) / 2 + 0.12
        dx, dz = np.abs(p[:, 0] - 0.05) - 0.085, np.abs(p[:, 1] - zc) - 0.075
        d = np.maximum(dx, dz)
        on = bib & (d < 0.012)
        h += on * step(0.0, -0.002, d) * 0.0022
        s2 = np.exp(-((d + 0.007) / 0.0011) ** 2) * (np.sin(along * 2 * np.pi / 0.0085) > -0.2) * on
        c = blend(c, (0.24, 0.20, 0.145), s2 * 0.75)
        c = c * (1 - 0.5 * np.exp(-(d / 0.003) ** 2) * on)[:, None]
    # blood, old and thick
    b = step(0.55, 0.95, fbm(p, (6, 2.2, 6), 4, seed + 31)) * ~strap
    c = blend(c, (0.050, 0.007, 0.005), b * 0.9)
    r = r - b * 0.28
    # rivets at the corners of the bib
    metal = np.zeros(len(p), F)
    zt = p[bib, 1].max()
    for x in (-1, 1):
        w = np.abs(p[bib & (p[:, 1] > zt - 0.03), 0]).max()
        d = np.hypot(p[:, 0] - x * (w - 0.026), p[:, 1] - (zt - 0.030))
        m = bib * step(0.0125, 0.0115, d)
        metal = np.maximum(metal, m)
        h += m * np.sqrt(np.clip(1 - (d / 0.0125) ** 2, 0, 1)) * 0.004
    c = blend(c, np.array([0.30, 0.25, 0.19], F), metal)
    r = np.where(metal > 0.5, 0.42 + 0.1 * mid, r)
    B = kit.BIG
    A, H2, Rr, M = (np.zeros((B, B), F) for _ in range(4))
    Cc = np.zeros((B, B, 3), F)
    Cc[mask], H2[mask], Rr[mask], M[mask], A[mask] = np.clip(c, 0.004, 1), h, np.clip(r, 0.2, 0.98), metal, 1 - hole
    n = paint.normal_map(H2, maps[:, :, :3], mask, 1.0)
    Cc = np.round(paint.dither(to_srgb(paint.spread(Cc, mask))) * 63) / 63
    A = np.where(mask, A, paint.spread(A, mask))
    o = paint.orm(paint.spread(Rr, mask))
    o[:, :, 2] = paint.spread(M, mask)
    g.materials.append(kit.material("Zombie_apron", kit.image("apron_albedo", np.dstack([Cc, A])), kit.image("apron_orm", o, True), kit.image("apron_normal", n, True), cutout=True))


def to_srgb(c):
    return np.where(c < 0.0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 1e-6), 1 / 2.4) - 0.055).astype(F)
