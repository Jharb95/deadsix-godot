"""Where a spot of Muzz's pictures is on the car: a ray through that pixel, from the camera fit.py found, to where it meets the body.
Spots are given in the enlarged pictures they were read from: SCALE has how much larger those are, and where they start."""
import json, os
import numpy as np
from fit import rays

SCALE = {"falke": {"front": (1.0945 / 4, 0), "rear": (1.0945 / 4, 309), "side": (1 / 3, 0)}, "hoshi": {"front": (1.0083 / 4, 0), "rear": (1.0083 / 4, 265), "side": (1 / 3, 0)},
         "kaze": {"front": (1 / 4, 0), "rear": (1 / 4, 244), "side": (1 / 3, 0)}}


class Trace:
    def __init__(s, name, body):
        s.b, s.k = body, SCALE[name]; s.cams = json.load(open(f"{os.path.dirname(os.path.abspath(__file__))}/measured/{name}.json"))["cameras"]
    def at(s, view, pts):
        """-> points on the body; the left half of the car (y > 0), whichever half was traced."""
        k, off = s.k[view]; p = np.array(pts, float) * k - [off, 0]; q = rays(s.b, view, s.cams[view], p); f = s.b(*q.reshape(-1, 3).T).reshape(q.shape[:2]); out = []
        for a, g in zip(q, f):
            i = np.flatnonzero(g < 0)
            if not len(i): out.append(a[g.argmin()]); continue                  # just past the edge of the car: the nearest spot
            u, v = a[max(i[0] - 1, 0)], a[i[0]]
            for _ in range(24):
                m = (u + v) / 2
                if s.b(*m[:, None])[0] < 0: v = m
                else: u = m
            out.append(v)
        out = np.array(out); out[:, 1] = np.abs(out[:, 1]); return out
    def side(s, *pts): return s.at("side", pts)[:, [0, 2]].tolist()                    # for Car.side
    def end(s, view, *pts): return s.at(view, pts)[:, [1, 2]].tolist()                 # for Car.end
    def top(s, view, *pts): return s.at(view, pts)[:, [0, 1]].tolist()                 # for Car.top
    def round(s, view, *pts):                                                         # for Car.front and Car.rear
        q = s.at(view, pts); return np.stack([q[:, 1] + s.b.L - np.abs(q[:, 0]), q[:, 2]], 1).tolist()
    def plane(s, view, pts, at):
        """Spots on something that stands off the body: `at` is its y for the side view, its x for the others. -> the other two numbers."""
        k, off = s.k[view]; X0, Y0, q, D, h = s.cams[view]; p = np.array(pts, float) * k - [off, 0]; a, c = (X0 - p[:, 0]) / q, (Y0 - p[:, 1]) / q
        if view == "side": t = (D + s.b.w - at) / D; return np.stack([a * t, h + (c - h) * t], 1).tolist()
        sg = 1 if view == "front" else -1; t = (D + s.b.L - sg * at) / D; return np.stack([-sg * a * t, h + (c - h) * t], 1).tolist()
