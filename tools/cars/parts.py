"""Pieces only the cars you can own have: soft shapes for the cabin, wheels with a deep rim, and pieces sorted by the part they move with."""
import math, os, sys
import numpy as np
from skimage.measure import marching_cubes
import importlib.util
_s = importlib.util.spec_from_file_location("vehicle_parts", os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "vehicles", "parts.py")); V = importlib.util.module_from_spec(_s); _s.loader.exec_module(V)
TILES, TYRE, SHADE, GLASS, tile, unit, turn_y, turn_z = V.TILES, V.TYRE, V.SHADE, V.GLASS, V.tile, V.unit, V.turn_y, V.turn_z
if "caliper_red" not in TILES: TILES += ["caliper_red", "rim_dark", "rim_gray", "lip", "disc", "belt", "stitch", "vent", "flute", "red_rib", "amber_rib", "clear_rib", "brass", "heater", "knurl", "smoke_rib"]          # the fifth and sixth row of the picture
CLOTH = {"mesh": .16, "grain": .22, "cloth": .16, "carpet": .20, "sky": .25}                    # materials whose picture repeats, and every how many meters


class Parts(V.Parts):
    """single: a part there are two of (a door, a wheel). Its mirror image becomes the other one, so nothing is mirrored in here."""
    single = False
    def add(s, v, f, n=None, look="black", uv=None, flat=False, mirror=False, mat=None):
        if look in CLOTH:
            v = np.asarray(v, float).reshape(-1, 3); f = np.asarray(f, int).reshape(-1, 3)
            if not len(f): return
            c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
            if n is None or flat:
                if flat: n = np.repeat(unit(c), 3, 0); v = v[f].reshape(-1, 3); f = np.arange(len(v)).reshape(-1, 3)
                else:
                    _, i = np.unique(np.round(v, 5), axis=0, return_inverse=True); i = i.ravel(); n = np.zeros_like(v)
                    for k in range(3): np.add.at(n, i[f[:, k]], c)
                    n = unit(n)[i]
            ax = np.abs(c).argmax(1)                                                       # seen from the side it faces most
            for k, (a, b) in enumerate(((1, 2), (0, 2), (0, 1))):
                g = f[ax == k]
                if len(g): u, i = np.unique(g, return_inverse=True); super().add(v[u], i.reshape(-1, 3), n[u], look, v[u][:, [a, b]] / CLOTH[look] * [1, -1], False, mirror and not s.single, look)
            return
        super().add(v, f, n, look, uv, flat, mirror and not s.single, mat)


# ---- soft shapes: a field (inside < 0) made into a mesh
def rbox(x, y, z, c, h, r):
    q = np.stack([np.abs(x - c[0]) - h[0] + r, np.abs(y - c[1]) - h[1] + r, np.abs(z - c[2]) - h[2] + r]); return np.sqrt((np.maximum(q, 0) ** 2).sum(0)) + np.minimum(q.max(0), 0) - r


def tilt(x, z, x0, z0, a): c, s = math.cos(a), math.sin(a); u, w = x - x0, z - z0; return u * c - w * s, u * s + w * c


def solid(p, field, box, look, h=.014, mirror=False, at=(0, 0, 0), lines=()):
    """lines: how far from the middle (y) the looks meet; points move there, so the seam is straight. look: a name, or a function (middles) -> list of (which triangles, name)"""
    ax = [np.arange(a, b + h, h) for a, b in box]; G = np.meshgrid(*ax, indexing="ij"); g = field(*G)
    if g.min() >= 0: return
    v, f, _, _ = marching_cubes(np.pad(g, 1, constant_values=1.).astype(np.float32), 0, spacing=(h,) * 3); v = v + [a[0] - h for a in ax]; e = .002
    def grad(v): x, y, z = v.T; return np.stack([field(x + e, y, z) - field(x - e, y, z), field(x, y + e, z) - field(x, y - e, z), field(x, y, z + e) - field(x, y, z - e)], 1) / (2 * e)
    for _ in range(3): q = grad(v); v = v - q * (field(*v.T) / np.maximum((q * q).sum(1), .1))[:, None].clip(-h / 2, h / 2)
    for l in lines:
        i = np.flatnonzero(np.abs(np.abs(v[:, 1]) - l) <= h * .51); v[i, 1] = np.copysign(l, v[i, 1])
        for _ in range(3): q = grad(v[i]) * [1, 0, 1]; v[i] -= q * (field(*v[i].T) / np.maximum((q * q).sum(1), .2))[:, None].clip(-h / 2, h / 2)
    n = unit(grad(v)); c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    if (c * n[f[:, 0]]).sum() < 0: f = f[:, ::-1]
    was, p.group = p.group, "soft"
    for ok, name in ([(np.ones(len(f), bool), look)] if isinstance(look, str) else look(v[f].mean(1))):
        u, i = np.unique(f[ok], return_inverse=True)
        if len(u): p.add(v[u] + at, i.reshape(-1, 3), n[u], look=name, mirror=mirror)
    p.group = was


def seat(p, x, y, z, style):
    """A front seat; x, y, z: where you sit. style "bucket": one shell up to the head. Otherwise a separate headrest."""
    from finer import seams                                                            # which needs this file itself
    bucket = style == "bucket"
    def groove(y, at): return .007 * np.exp(-((np.abs(y) - at) / .011) ** 2)
    def back(X, Y, Z): a, c = tilt(X, Z, -.235, -.02, -.36); return a, Y, c
    def field(X, Y, Z):
        a, c = tilt(X, Z, 0, 0, .13); f = rbox(a, Y, c, (.03, 0, -.075), (.265, .245, .085), .05); s_ = rbox(a, np.abs(Y), c, (.02, .222, -.030), (.24, .043, .075), .035); f = np.minimum(f, s_) - .012 * np.exp(-((f - s_) / .03) ** 2)
        a, Y, c = back(X, Y, Z); w = .235 - .055 * np.clip((c - .32) / .3, 0, 1) ** 1.5; g = rbox(a, Y * .235 / w, c, (-.02, 0, .30), (.058, .235, .325), .05); s_ = rbox(a, np.abs(Y), c, (.035, .212, .24), (.062, .040, .20), .035); g = np.minimum(g, s_) - .012 * np.exp(-((g - s_) / .03) ** 2)
        hd = rbox(a, Y, c, (-.008, 0, .705 if not bucket else .665), (.050, .130 if not bucket else .118, .085 if not bucket else .115), .045); f = np.minimum(f, g) - .010 * np.exp(-((f - g) / .025) ** 2); f = np.minimum(f, hd) - (.012 * np.exp(-((f - hd) / .03) ** 2) if bucket else 0)
        return f + groove(Y, .160) * (1 - np.clip((c - .47) / .09, 0, 1)) + .006 * np.exp(-((np.minimum(np.abs(c - .14), np.abs(c - .27)) if style != "ribbed" else np.abs((c + .02) % .065 - .0325)) / .010) ** 2) * (np.abs(Y) < .155) * (a > 0) * (c > .05) * (c < .52)
    def look(m):
        mid = (np.abs(m[:, 1]) < .160) & ((m[:, 0] > -.30) | (m[:, 2] > .1)); a, _, c = back(*m.T); mid &= (a > -.03) | (c < .02); return [(mid, "cloth"), (~mid, "grain")]
    solid(p, field, ((-.62, .34), (-.30, .30), (-.20, .86)), look, .0105, at=(x, y, z), lines=(.160,)); seams(p, field, np.array([x, y, z]), style)
    s_ = 1 if y > 0 else -1; p.lathe([(.030, 0), (.028, .016), (.024, .019), (0, .019)], (x - .20, y + s_ * .262, z - .02), (0, s_, 0), "knurl", 24); p.tube([(x + .20, y + s_ * .20, z - .175), (x + .33, y + s_ * .19, z - .165), (x + .33, y - s_ * .10, z - .165), (x + .30, y - s_ * .14, z - .17)], .006, "steel", 8)
    if not bucket:
        for d in (-.05, .05): p.tube([(x - .445, y + d, z + .55), (x - .475, y + d, z + .66)], .006, "chrome", 6)
    p.box((x - .22, y - .21, z - .22), (x + .22, y + .21, z - .12), "black", .01)
    for d in (-.19, .19): p.box((x - .28, y + d - .015, z - .25), (x + .26, y + d + .015, z - .215), "steel")


def wheel(p, r, wide, spec, side=1):
    """One wheel around 0, its outside toward +y. spec: rim (its radius), lip (how deep the polished ring is), spokes, kind, look."""
    N = 28 if p.far else 64; w = wide; rr = spec["rim"]; ax = np.array([0, 1., 0]); o = np.zeros(3); far = p.far; lathe = lambda pr, lk, n=N, flip=False: p.lathe(pr, o, ax, lk, n, flip=flip)
    prof = [(rr - .004, w * .40), (rr + (r - rr) * .30, w * .490), (rr + (r - rr) * .66, w * .490), (r - .011, w * .435), (r, w * .33), (r, -w * .33), (r - .011, -w * .435), (rr, -w * .44)]; vs = [0, .16, .30, .43, .50, .94, 1, 1]
    if far: lathe([prof[0], prof[1], prof[3], prof[4], prof[5], prof[7]], "rubber")
    else:
        P = [[np.array([math.cos(t) * q, h, math.sin(t) * q]) for q, h in prof] for t in np.linspace(0, 2 * math.pi, N + 1)]; k = N // 8; pr = np.array(prof); d = np.gradient(pr, axis=0); q = unit(np.stack([-d[:, 1], d[:, 0]], 1)); q = q if q[4, 0] > 0 else -q
        for a in range(0, N, k):
            G = np.array(P[a:a + k + 1]); uv = np.array([[(TYRE[0] + .004 + i / k * .992, TYRE[1] + .004 + v * .24) for v in vs] for i in range(k + 1)]).reshape(-1, 2); n = []
            for i in range(k + 1): t = 2 * math.pi * (a + i) / N; n += [np.array([math.cos(t) * c, e, math.sin(t) * c]) for c, e in q]
            i, j = [e.ravel() for e in np.meshgrid(np.arange(k), np.arange(len(prof) - 1), indexing="ij")]; b = len(prof); e = [i * b + j, (i + 1) * b + j, (i + 1) * b + j + 1, i * b + j + 1]; f = np.concatenate([np.stack([e[0], e[1], e[2]], 1), np.stack([e[0], e[2], e[3]], 1)]); p.add(G.reshape(-1, 3), f, np.array(n), "rubber", uv)
    face = w * .42; lip = spec["lip"]; look = spec["look"]; inner = rr - spec.get("wide", .018); hub = face - lip
    # the ring: over its edge, down the polished lip to where the spokes start, then the barrel behind them
    lathe([(rr + .002, face - .004), (rr + .001, face + .004), (rr - .007, face + .005), (rr - .012, face - .002), (inner + .004, hub + .012), (inner, hub)], spec["ring"]); lathe([(inner, hub), (inner - .003, hub - .02), (inner - .004, -w * .40)], look if not far else "under")
    lathe([(inner, -w * .36), (0, -w * .36)], "under", 16, True); lathe([(0, -w * .33), (inner, -w * .33)], "under", 16, True)
    if far: lathe([(inner, hub - .02), (.03, hub - .012), (0, hub - .012)], look); return
    # brake: a disc with its hat, and a red caliper toward the rear
    from finer import brake
    brake(p, spec.get("disc", .158), -w * .05)
    def spoke(t0, w0, w1, r0=.040, r1=inner + .002, t1=None, dish=.022, thick=.030):
        G = []; t1 = t0 if t1 is None else t1; a, b = (np.array([math.cos(t) * q, 0, math.sin(t) * q]) for t, q in ((t0, r0), (t1, r1))); d = unit(b - a); s_ = np.array([-d[2], 0, d[0]])
        for q in np.linspace(0, 1, 6):
            h = hub - .004 - dish * (1 - q) ** 1.6 * spec.get("cone", 1); ww = w0 + (w1 - w0) * q + .006 * max(0, q * 6 - 5); m = a + (b - a) * q + ax * h
            G.append([m + s_ * ww * .56 - ax * thick, m + s_ * ww * .5 - ax * .005, m + s_ * (ww * .5 - .004), m - s_ * (ww * .5 - .004), m - s_ * ww * .5 - ax * .005, m - s_ * ww * .56 - ax * thick])
        p.grid(G, look, flip=True)
    n = spec["spokes"]
    for i in range(n):
        t = (i + .25) * 2 * math.pi / n; st = 2 * math.pi / n
        if spec["kind"] == "cross": spoke(t, .017, .013, .055, t1=t + st * .46); spoke(t + st * .0, .017, .013, .055, t1=t - st * .46)          # each hub arm forks, and neighbors meet at the ring
        elif spec["kind"] == "broad": spoke(t, .064, .052)
        else: spoke(t, .024, .019)
    c = .062; h = hub - .004 - .022 * spec.get("cone", 1); lathe([(c, h - .03), (c, h - .003), (c - .004, h), (.034, h + .001), (.032, h + .010), (.028, h + .013), (0, h + .013)], look, 28)
    for i in range(5): t = (i + .5) * 2 * math.pi / 5; p.lathe([(.0085, 0), (.0085, .010), (.006, .013), (0, .013)], np.array([math.cos(t) * .048, h, math.sin(t) * .048]), ax, "lip" if spec["kind"] == "cross" else "steel", 6)
    lathe([(.0335, h + .0095), (.0330, h + .0125), (.0305, h + .0135), (.0290, h + .0125)], "chrome", 32); lathe([(rr - .0135, face - .004), (rr - .0145, face - .007), (rr - .0165, face - .007), (rr - .0175, face - .004)], "under")
    if spec["kind"] == "cross":
        for i in range(24): t = (i + .5) * math.pi / 12; p.lathe([(.0035, 0), (.003, .003), (0, .003)], np.array([math.cos(t) * (inner + .003), hub + .010, math.sin(t) * (inner + .003)]), ax, "steel", 5)
    t = .4; d = np.array([math.cos(t), 0, math.sin(t)]); p.tube([d * (inner + .004) + ax * (hub + .008), d * (inner - .012) + ax * (hub + .030)], .003, "black", 5)
