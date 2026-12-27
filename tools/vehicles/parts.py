"""Everything that isn't the skin: collects pieces per material, and makes wheels, seats, lamps and so on."""
import math
import numpy as np

TILES = ["black", "gloss", "rubber", "alloy", "alloy_dark", "chrome", "steel", "plastic", "mesh", "lens_clear", "lens_red", "lens_amber", "glass", "glass_dark", "led", "bowl",
         "red_back", "red_led", "seat", "dash", "liner", "caliper", "under", "white", "plate", "screen", "frit", "wood", "bed", "amber_back", "blue", "alloy_far"]
SHADE = (0, .75, 1, .25)                    # where the glass picture has the shade under the car
GLASS = {"glass", "glass_dark", "lens_clear", "lens_red", "lens_amber"}
TYRE = (0, .75, 1, .25)                     # where the tire's own picture is: u, v, width, height (in the lower quarter)


def tile(name):
    i = TILES.index(name); return np.array([(i % 8) / 8, (i // 8) / 8]), 1 / 8


def unit(v): return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


class Parts:
    def __init__(s): s.of = {}; s.group = "fixed"; s.far = False          # group: skin and lining get simplified, the rest is made light
    def add(s, v, f, n=None, look="black", uv=None, flat=False, mirror=False, mat=None):
        v = np.asarray(v, float).reshape(-1, 3); f = np.asarray(f, int).reshape(-1, 3)
        if not len(f) or (s.far and s.group == "fixed"): return
        if n is None or flat:
            c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
            if flat: n = np.repeat(unit(c), 3, 0); v = v[f].reshape(-1, 3); uv = None if uv is None else np.asarray(uv)[f].reshape(-1, 2); f = np.arange(len(v)).reshape(-1, 3)
            else:
                _, i = np.unique(np.round(v, 5), axis=0, return_inverse=True); i = i.ravel(); n = np.zeros_like(v)          # points in the same place share their light, so poles and seams don't show
                for k in range(3): np.add.at(n, i[f[:, k]], c)
                n = unit(n)[i]
        mat = mat or ("paint" if look == "paint" else "glass" if look in GLASS else "parts")
        if uv is None and mat != "paint":
            o, w = tile(look); q = np.stack([v[:, 0] * .8 + v[:, 1] * .6, v[:, 2] + .3 * v[:, 1]], 1); lo, hi = q.min(0), q.max(0); uv = o + w * (.12 + .76 * (q - lo) / np.maximum(hi - lo, .3))
        elif uv is None: uv = np.zeros((len(v), 2))
        mat = mat + "@" + s.group; s.of.setdefault(mat, []).append((v, n, np.asarray(uv, float), f))
        if mirror: s.of[mat].append((v * [1, -1, 1], n * [1, -1, 1], np.asarray(uv, float), f[:, ::-1]))
    def grid(s, P, look, closed=False, flip=False, **k):
        P = np.asarray(P, float); a, b = P.shape[:2]; i, j = np.meshgrid(np.arange(a if closed else a - 1), np.arange(b - 1), indexing="ij"); i, j = i.ravel(), j.ravel(); i2 = (i + 1) % a
        q = [i * b + j, i2 * b + j, i2 * b + j + 1, i * b + j + 1]; f = np.concatenate([np.stack([q[0], q[1], q[2]], 1), np.stack([q[0], q[2], q[3]], 1)])
        s.add(P.reshape(-1, 3), f[:, ::-1] if flip else f, look=look, **k)
    def box(s, lo, hi, look, bevel=0., turn=None, at=(0, 0, 0), **k):
        lo, hi = np.minimum(lo, hi).astype(float), np.maximum(lo, hi).astype(float); c, h = (lo + hi) / 2, (hi - lo) / 2; b = min(bevel, h.min() * .95)
        V, F = [], []
        def face(p):
            o = len(V); V.extend(p); m = np.mean(p, 0); nn = np.cross(np.subtract(p[1], p[0]), np.subtract(p[2], p[0])); q = list(range(o, o + len(p)))
            if nn @ m < 0: q = q[::-1]
            F.extend([(q[0], q[i], q[i + 1]) for i in range(1, len(q) - 1)])
        for ax in range(3):
            u, w = (ax + 1) % 3, (ax + 2) % 3
            for sg in (1, -1):
                p = []
                for a_, b_ in ((-1, -1), (1, -1), (1, 1), (-1, 1)): q = np.zeros(3); q[ax] = sg * h[ax]; q[u] = a_ * (h[u] - b); q[w] = b_ * (h[w] - b); p.append(q)
                face(p)
                if b:
                    for sg2 in (1, -1):
                        p = []
                        for e, on in ((1, 0), (-1, 0), (-1, 1), (1, 1)): q = np.zeros(3); q[w] = e * (h[w] - b); q[ax] = sg * (h[ax] - (b if on else 0)); q[u] = sg2 * (h[u] - (0 if on else b)); p.append(q)
                        face(p)
        if b:
            for sx in (1, -1) if b > .01 else ():
                for sy in (1, -1):
                    for sz in (1, -1): g = np.array([sx, sy, sz]); face([g * (h - [0, b, b]), g * (h - [b, 0, b]), g * (h - [b, b, 0])])
        V = np.array(V) + c
        if turn is not None: V = V @ np.asarray(turn).T
        s.add(V + at, F, look=look, flat=True, **k)
    def lathe(s, prof, at, axis, look, n=24, flip=False, **k):
        """prof = (radius, along the axis)"""
        axis = unit(np.asarray(axis, float)); a = unit(np.cross(axis, [0, 0, 1.] if abs(axis[2]) < .9 else [1., 0, 0])); b = np.cross(axis, a)
        P = [[np.asarray(at) + (a * math.cos(t) + b * math.sin(t)) * r + axis * h for r, h in prof] for t in np.linspace(0, 2 * math.pi, n, endpoint=False)]
        s.grid(P, look, closed=True, flip=flip, **k)
    def tube(s, pts, r, look, n=8, **k):
        pts = np.asarray(pts, float); d = unit(np.gradient(pts, axis=0)); up = np.array([0, 0, 1.]) if abs(d[0][2]) < .9 else np.array([1., 0, 0]); r = np.broadcast_to(r, len(pts)); G = []
        for p, t, q in zip(pts, d, r):
            a = unit(np.cross(t, up)); b = np.cross(a, t); G.append([p + (a * math.cos(w) + b * math.sin(w)) * q for w in np.linspace(0, 2 * math.pi, n + 1)])
        s.grid(G, look, **k)


def turn_y(a): c, s = math.cos(a), math.sin(a); return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
def turn_z(a): c, s = math.cos(a), math.sin(a); return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def wheel(p, x, y, r, style, wide=.215, side=1, spin=0., near=True):
    """One wheel, its outside toward side * y. y = the outer face of the tire."""
    N = 12 if p.far else 32; w = wide; rr = r * style.get("rim", .665); o = np.array([x, y - side * w / 2, r]); ax = np.array([0, side, 0.])
    # tire, with its own picture wrapped around it
    if p.far:
        p.lathe([(r * .80, -w * .5), (r, -w * .4), (r, w * .4), (rr, w * .46), (rr * .97, w * .36), (0, w * .30)][1:4], o, ax, "rubber", N)
        p.lathe([(rr, w * .44), (rr * .80, w * .32), (0, w * .30)], o, ax, "steel" if style.get("steel") else "alloy_far", N); p.lathe([(0, -w * .4), (r, -w * .4)], o, ax, "under", N); return
    prof = [(rr - .004, w * .36), (rr + (r - rr) * .30, w * .495), (rr + (r - rr) * .66, w * .495), (r - .012, w * .425), (r, w * .30), (r, -w * .30), (r - .012, -w * .425), (rr, -w * .42)]
    vs = [0, .16, .30, .43, .50, .94, 1, 1]
    P, U = [], []
    for i in range(N + 1):
        t = 2 * math.pi * i / N + spin
        P.append([o + np.array([math.cos(t) * q, 0, math.sin(t) * q]) + ax * h for q, h in prof])
    k = 4                                                   # the picture covers 1/8 of the way round
    for a in range(0, N, k):
        G = np.array(P[a:a + k + 1]); uv = np.array([[(TYRE[0] + .004 + i / k * .992, TYRE[1] + .004 + v * .24) for v in vs] for i in range(k + 1)]).reshape(-1, 2)
        n = []
        for i in range(k + 1):
            t = 2 * math.pi * (a + i) / N + spin; pr = np.array(prof); d = np.gradient(pr, axis=0); q = unit(np.stack([-d[:, 1], d[:, 0]], 1)); q = q if q[4, 0] > 0 else -q
            n += [np.array([math.cos(t) * c, 0, math.sin(t) * c]) + ax * e for c, e in q]
        i, j = np.meshgrid(np.arange(k), np.arange(len(prof) - 1), indexing="ij"); i, j = i.ravel(), j.ravel(); b = len(prof); q = [i * b + j, (i + 1) * b + j, (i + 1) * b + j + 1, i * b + j + 1]
        f = np.concatenate([np.stack([q[0], q[1], q[2]], 1), np.stack([q[0], q[2], q[3]], 1)]); p.add(G.reshape(-1, 3), f if side > 0 else f[:, ::-1], np.array(n), "rubber", uv)
    look = style.get("look", "alloy"); face = w * .40
    lathe = lambda pr, lk, n=N, flip=False: p.lathe([(a, b) for a, b in pr], o, ax, lk, n, flip=flip)
    lathe([(rr + .002, face + .004), (rr - .012, face + .006), (rr - .022, face - .03), (rr - .030, -w * .40)], look)
    lathe([(rr - .03, -w * .12), (.02, -w * .12)], "under", 12)
    lathe([(0, -w * .34), (rr, -w * .34)], "under", 12)          # and closed toward the middle of the car
    lathe([(r * .47, w * .10), (r * .465, w * .115), (r * .20, w * .115)], "steel", 24)          # brake disc
    c0 = spin * 0 + 2.5; P = []
    for t in np.linspace(c0 - .42, c0 + .42, 4): P.append([o + np.array([math.cos(t) * q, 0, math.sin(t) * q]) + ax * h for q, h in ((r * .30, w * .10), (r * .31, w * .19), (r * .47, w * .19), (r * .50, w * .10))])
    p.grid(P, "caliper", flip=side < 0)
    def spoke(t0, width, r0=.045, r1=rr - .012, dish=.03, depth=.035, lean=0.):
        G = []
        for q in np.linspace(0, 1, 4):
            rad = r0 + (r1 - r0) * q; t = t0 + lean * q; d = np.array([math.cos(t), 0, math.sin(t)]); s_ = np.array([-math.sin(t), 0, math.cos(t)]); h = face - dish * (1 - q ** 2.0) + .000; ww = width[0] + (width[1] - width[0]) * q
            m = o + d * rad + ax * h; G.append([m + s_ * ww * .62 - ax * depth, m + s_ * ww * .5 - ax * .004, m + s_ * ww * .38, m - s_ * ww * .38, m - s_ * ww * .5 - ax * .004, m - s_ * ww * .62 - ax * depth])
        p.grid(G, look, flip=side < 0)
    n = style["spokes"]
    if style.get("steel"):                                    # a pressed steel wheel with holes, as on work vans
        lathe([(rr - .012, face - .03), (rr * .86, face - .035), (rr * .80, face - .012), (rr * .62, face - .010), (rr * .56, face - .045), (rr * .34, face - .05), (rr * .30, face - .02), (rr * .24, face - .012), (0, face - .010)], look, 40)
        for i in range(n):
            t = i * 2 * math.pi / n; d = np.array([math.cos(t), 0, math.sin(t)]); p.lathe([(.024, .001), (0, .001)], o + d * rr * .71 + ax * (face - .0095), ax, "under", 12)
        for i in range(6): t = i * math.pi / 3; d = np.array([math.cos(t), 0, math.sin(t)]); p.lathe([(.011, 0), (.010, .018), (0, .02)], o + d * rr * .42 + ax * (face - .05), ax, "steel", 6)
        return
    for i in range(n):
        t = spin + i * 2 * math.pi / n
        if style.get("pair"):
            for q in (-1, 1): spoke(t + q * style["pair"], style["width"], lean=q * style.get("lean", 0))
        else: spoke(t, style["width"])
    lathe([(.075, face - .062), (.066, face - .030), (.034, face - .026), (.030, face - .018), (.0, face - .016)], look, 14)
    for i in range(5): t = spin + (i + .5) * 2 * math.pi / 5; d = np.array([math.cos(t), 0, math.sin(t)]); p.lathe([(.009, 0), (0, .011)], o + d * .055 + ax * (face - .034), ax, "steel", 5)


def seat(p, x, y, z, wide=.50, bench=False):
    k = dict(look="seat"); t = turn_y(-.35)
    def pad(size, at, turn): h = np.array(size) / 2; p.box(-h, h, bevel=.045, turn=turn, at=at, **k)
    pad((.52, wide, .16), (x + .08, y, z + .10), turn_y(-.10)); pad((.15, wide - .04, .60), (x - .26, y, z + .40), t)
    for d in ((-wide * .27, wide * .27) if bench else (0,)): pad((.10, .25, .17), (x - .40, y + d, z + .76), t)
