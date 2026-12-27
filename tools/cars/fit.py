"""Moves the points of a body's curves until its outline is the one in the pictures, from the side, the front and the rear at once.
   python3 tools/cars/fit.py falke          writes measured/falke.json, which kinds.py uses from then on
A ray from the camera through a point of the outline must just touch the body: the least its field gets along that ray is 0."""
import json, os, sys
import numpy as np
from scipy.optimize import least_squares
import kinds
from outlines import VIEWS

HERE = os.path.dirname(os.path.abspath(__file__))
FREE = {"hood": .06, "cab": .06, "nose": .05, "tail": .05, "plan": .05, "tuck": .04, "cab_plan": .05}          # how far a point may easily go


def rays(b, view, cam, pts):
    X0, Y0, s, D, h = cam; p = np.array(pts, float); a = (X0 - p[:, 0]) / s; c = (Y0 - p[:, 1]) / s
    if view == "side": o = np.array([0, b.w + D, h]); near = np.stack([a, np.full_like(a, b.w), c], 1); t = np.linspace(D - .1, D + 2 * b.w + .1, 100)
    else:
        sg = 1 if view == "front" else -1; o = np.array([sg * (b.L + D), 0, h]); near = np.stack([np.full_like(a, sg * b.L), -sg * a, c], 1); t = np.linspace(D - .05, D + 2 * b.L, 170)
    d = near - o; return (o + d[:, None] * (t / D)[None, :, None])


def residuals(b, view, cam, pts):
    q = rays(b, view, cam, pts); f = b(*q.reshape(-1, 3).T).reshape(q.shape[:2]); i = f.argmin(1); r = f[np.arange(len(f)), i]; return r


def table(name): return {k: np.array(v[1:], float) for k, v in kinds.POINTS[name].items() if k in FREE}


def body(name, x, base):
    pts = {k: list(v) for k, v in kinds.POINTS[name].items()}; i = 0
    for k, a in base.items(): n = len(a); q = a.copy(); q[:, 1] += x[i:i + n]; i += n; pts[k] = [pts[k][0]] + [tuple(e) for e in q]
    lean = [l + e for l, e in zip(pts["lean"], x[i:i + 4] * [1, 0, 1, 1])]; pts["lean"] = lean; return pts, i + 4


def fit(name):
    base = table(name); n = sum(map(len, base.values())); views = VIEWS[name]; w0 = np.concatenate([np.full(len(a), FREE[k]) for k, a in base.items()] + [np.array([.05, 1, .15, .15])]); cs = np.array([2, 4, 2., 2, .3]); smooth = []
    i = 0
    for a in base.values(): smooth += [(i + j - 1, i + j, i + j + 1) for j in range(1, len(a) - 1)]; i += len(a)
    A = np.array(smooth)
    def unpack(u): return u[:n + 4] * w0, {v: np.array(c[0]) + u[n + 4 + 5 * k:n + 9 + 5 * k] * cs * ([.3, .3, .3, 1, 1] if v == "side" else 1) for k, (v, c) in enumerate(views.items())}
    def fun(u, full=False):
        x, cams = unpack(u); b = kinds.make(name, body(name, x, base)[0]); r = [residuals(b, v, cams[v], c[1]) for v, c in views.items()]
        if full: return r, cams
        # the real car's width is known: that wide over the wheels, a little less at the doors
        zs = np.linspace(.35, .75, 9); wide = np.array([b.side(np.full(9, a), zs).max() - b.w for a in b.axles] + [min(0, b.w - .035 - b.side(np.full(9, 0.), zs).max())]) / .003
        z = u[:n]; return np.concatenate([wide] + [np.clip(q, -.15, .15) / .006 for q in r] + [u * .25, (z[A[:, 0]] - 2 * z[A[:, 1]] + z[A[:, 2]]) * 5.])
    u = np.zeros(n + 4 + 15)
    r = least_squares(fun, u, method="trf", loss="soft_l1", max_nfev=14, x_scale=1.)
    before, _ = fun(u, True); after, cams = fun(r.x, True)
    for v, p, q in zip(views, before, after): print(name, v, "off by %.0f mm before, %.0f mm now, worst %.0f" % (1000 * np.abs(p).mean(), 1000 * np.abs(q).mean(), 1000 * np.abs(q).max()), np.round(cams[v], 2), flush=True)
    pts, _ = body(name, unpack(r.x)[0], base); os.makedirs(HERE + "/measured", exist_ok=True)
    json.dump({"points": {k: [np.round(e, 4).tolist() if np.ndim(e) else round(float(e), 4) for e in v] for k, v in pts.items()}, "cameras": {k: np.round(c, 3).tolist() for k, c in cams.items()}}, open(f"{HERE}/measured/{name}.json", "w"))


if __name__ == "__main__":
    for k in sys.argv[1:]: fit(k)
