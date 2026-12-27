"""Toolbox for the vehicles: a body is a smooth field (inside < 0) made of a few drawn curves, turned into a mesh.
Panel gaps, windows and lamps are drawn as outlines on it from the side, the front or above, and cut out exactly.
Meters; x = forward, y = left, z = up. Only the left half is made; it is mirrored at the end."""
import numpy as np
from numba import njit, prange
from scipy.interpolate import PchipInterpolator
from scipy.ndimage import gaussian_filter1d
from shapely.geometry import LineString, Polygon
from skimage.measure import marching_cubes


def curve(points, soft=.04):
    """A smooth curve through points, with its corners rounded over about `soft` meters."""
    x, y = np.array(sorted(points), float).T
    t = np.linspace(x[0], x[-1], 1500); v = PchipInterpolator(x, y)(t)
    if soft: v = gaussian_filter1d(v, soft / (t[1] - t[0]), mode="nearest", truncate=3)
    a, b = (v[3] - v[0]) / (t[3] - t[0]), (v[-1] - v[-4]) / (t[-1] - t[-4])
    def f(q):
        q = np.asarray(q, float); r = np.interp(q, t, v)
        return r + np.where(q < t[0], (q - t[0]) * a, 0) + np.where(q > t[-1], (q - t[-1]) * b, 0)
    return f


def smax(a, b, r):
    h = np.maximum(r - np.abs(a - b), 0); return np.maximum(a, b) + h * h / (4 * r)


def smin(a, b, r): return -smax(-a, -b, r)
def step(x): x = np.clip(x, 0, 1); return x * x * (3 - 2 * x)


@njit(parallel=True, fastmath=True, cache=True)
def _sdf(px, py, ax, ay):
    n, m = len(px), len(ax); out = np.empty(n)
    for i in prange(n):
        best = 1e18; inside = False; x, y = px[i], py[i]
        for j in range(m):
            k = j + 1 if j + 1 < m else 0
            ex, ey = ax[k] - ax[j], ay[k] - ay[j]; wx, wy = x - ax[j], y - ay[j]
            t = min(1., max(0., (wx * ex + wy * ey) / (ex * ex + ey * ey + 1e-18)))
            dx, dy = wx - ex * t, wy - ey * t; best = min(best, dx * dx + dy * dy)
            if (ay[j] > y) != (ay[k] > y) and x < ex * (y - ay[j]) / (ay[k] - ay[j]) + ax[j]: inside = not inside
        out[i] = -np.sqrt(best) if inside else np.sqrt(best)
    return out


class Outline:
    """A closed outline with rounded corners. r = one radius for all corners."""
    def __init__(s, pts, r=.02, grow=0., bend=True):
        p = Polygon(pts).buffer(0)
        if r: p = p.buffer(-r, 24).buffer(2 * r, 24).buffer(-r, 24)
        s.set(p.buffer(grow, 24) if grow else p)
    def set(s, p):
        if p.geom_type != "Polygon": p = max(p.geoms, key=lambda g: g.area)
        c = np.array(LineString(p.exterior.coords).simplify(.0003).coords)[:-1]; s.poly, s.c = p, c
    def grown(s, d): o = Outline.__new__(Outline); o.set(s.poly.buffer(d, 24)); return o
    def __call__(s, u, v): return _sdf(np.ascontiguousarray(u, float), np.ascontiguousarray(v, float), s.c[:, 0], s.c[:, 1])


class Mesh:
    """Points, triangles, and one label per triangle. plain = for the far-away version: no gaps and none of the small things."""
    plain = False; small = ("handle", "dent", "trim", "cowl", "sill", "reflector", "fog", "panel0", "panel1", "guard", "guard2", "screen_edge", "back_edge", "rub")
    def __init__(s, field, box, h=.014):
        s.field = field; s.lines = []; ax = [np.arange(a, b + h, h) for a, b in box]
        g = np.empty([len(a) for a in ax], np.float32); X, Z = np.meshgrid(ax[0], ax[2], indexing="ij")
        for j, y in enumerate(ax[1]): g[:, j, :] = field(X, np.full_like(X, y), Z)
        v, f, _, _ = marching_cubes(g, 0, spacing=(h,) * 3)
        s.v = v.astype(float) + [a[0] for a in ax]; s.f = f[:, ::-1].astype(np.int64); s.snap(); s.lab = np.zeros(len(s.f), int); s.names = ["paint"]; s.h = h; s.held = np.zeros(len(s.v), bool)
        s.cut(lambda v: -v[:, 1]); s.keep(s.mid()[:, 1] > 0); s.v[np.abs(s.v[:, 1]) < 1e-6, 1] = 0
        n = np.cross(s.v[s.f[:, 1]] - s.v[s.f[:, 0]], s.v[s.f[:, 2]] - s.v[s.f[:, 0]])
        if (n * s.grad(s.mid())).sum() < 0: s.f = s.f[:, ::-1]
    def grad(s, p, e=.0015):
        x, y, z = p.T; f = s.field
        return np.stack([f(x + e, y, z) - f(x - e, y, z), f(x, y + e, z) - f(x, y - e, z), f(x, y, z + e) - f(x, y, z - e)], 1) / (2 * e)
    def snap(s, n=4, only=None):
        q = s.v if only is None else s.v[only]
        for _ in range(n):
            g = s.grad(q); q = q - g * (s.field(*q.T) / np.maximum((g * g).sum(1), .05))[:, None].clip(-.02, .02)
        if only is None: s.v = q
        else: s.v[only] = q
    def normals(s, p=None): g = s.grad(s.v if p is None else p, .003); return g / np.linalg.norm(g, axis=1, keepdims=True)
    def mid(s): return s.v[s.f].mean(1)
    def keep(s, m):
        s.f, s.lab = s.f[m], s.lab[m] if len(s.lab) == len(m) else s.lab
        u, i = np.unique(s.f, return_inverse=True); s.v, s.held, s.f = s.v[u], s.held[u], i.reshape(-1, 3)
    def cut(s, fn, eps=1e-4):
        """Splits triangles along fn(points) = 0. Points close to the line move onto it first, because slivers can't be simplified."""
        d = fn(s.v); near = np.flatnonzero((np.abs(d) < s.h * .30) & ~s.held)
        if len(near):
            q = s.v[near].copy(); e = 1e-4
            for _ in range(3):
                g = np.stack([fn(q + np.eye(3)[k] * e) - fn(q - np.eye(3)[k] * e) for k in range(3)], 1) / (2 * e); n = s.normals(q); g = g - n * (g * n).sum(1)[:, None]
                q = q - g * (fn(q) / np.maximum((g * g).sum(1), .05))[:, None]; gg = s.grad(q); q = q - gg * (s.field(*q.T) / np.maximum((gg * gg).sum(1), .05))[:, None]
            ok = (np.linalg.norm(q - s.v[near], axis=1) < s.h * .42) & (np.abs(fn(q)) < 3e-5); s.v[near[ok]] = q[ok]; d[near[ok]] = 0; s.held[near[ok]] = True
        d = np.where(np.abs(d) < eps, 0, d); s.held |= d == 0; sg = np.sign(d)[s.f]
        hit = (sg.min(1) < 0) & (sg.max(1) > 0)
        if not hit.any(): return
        f, l = s.f[hit], s.lab[hit]; e = np.sort(np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1)
        e = e[np.sign(d[e[:, 0]]) * np.sign(d[e[:, 1]]) < 0]; e = np.unique(e, axis=0); t = d[e[:, 0]] / (d[e[:, 0]] - d[e[:, 1]])
        nv = s.v[e[:, 0]] + (s.v[e[:, 1]] - s.v[e[:, 0]]) * t[:, None]; at = {(a, b): len(s.v) + i for i, (a, b) in enumerate(e.tolist())}
        out, ol = [], []
        for tri, lab in zip(f.tolist(), l.tolist()):
            ring = []
            for i in range(3):
                a, b = tri[i], tri[(i + 1) % 3]; ring.append((a, d[a]))
                if d[a] * d[b] < 0: ring.append((at[(a, b) if a < b else (b, a)], 0.))
            for sign in (1, -1):
                q = [i for i, w in ring if w * sign >= 0]
                for k in range(1, len(q) - 1): out.append((q[0], q[k], q[k + 1])); ol.append(lab)
        s.v = np.concatenate([s.v, nv]); s.held = np.concatenate([s.held, np.ones(len(nv), bool)]); s.f = np.concatenate([s.f[~hit], np.array(out)]); s.lab = np.concatenate([s.lab[~hit], ol])
    def name(s, n):
        if n not in s.names: s.names.append(n)
        return s.names.index(n)
    def is_(s, *n): return np.isin(s.lab, [s.names.index(q) for q in n if q in s.names])
    def region(s, flat, outline, label, where=None, over=("paint",)):
        """flat(points) -> the two numbers the outline is drawn in. where(mid points, normals) limits it to one side of the car."""
        if s.plain and label in s.small: return
        s.cut(lambda v: outline(*flat(v))); m = s.mid(); ok = (outline(*flat(m)) < 0) & s.is_(*over)
        if where is not None: ok &= where(m, s.normals(m))
        s.lab[ok] = s.name(label); return ok
    def gap(s, flat, outline, where=None, w=.0065, over=("paint",), label="gap"):
        s.lines.append((flat, outline))
        if s.plain: return
        for o in (0, w / 2, -w / 2): s.cut(lambda v: outline(*flat(v)) - o)
        m = s.mid(); ok = (np.abs(outline(*flat(m))) < w / 2) & s.is_(*over)
        if where is not None: ok &= where(m, s.normals(m))
        s.lab[ok] = s.name(label)
    def take(s, *labels):
        """-> points, normals, triangles of these labels"""
        f = s.f[s.is_(*labels)]; u, i = np.unique(f, return_inverse=True); v = s.v[u]; return v, s.normals(v), i.reshape(-1, 3)
    def rim(s, *labels):
        """Edges around these labels (triangle on the left), leaving out the middle of the car."""
        f = s.f[s.is_(*labels)]; e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]); have = set(map(tuple, e.tolist()))
        e = np.array([q for q in e.tolist() if (q[1], q[0]) not in have]); return e[~((s.v[e[:, 0], 1] < 1e-5) & (s.v[e[:, 1], 1] < 1e-5))]
