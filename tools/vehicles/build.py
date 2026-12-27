"""Builds the parked vehicles.   python3 tools/vehicles/build.py <folder> [kind ...]
Writes <kind>.npz (one set of triangles per material); pack.py turns those into the game's files, draw.py takes pictures."""
import math, os, sys, time
import numpy as np
from scipy.interpolate import LinearNDInterpolator, NearestNDInterpolator
from shape import Mesh, Outline, curve, step
from parts import SHADE, Parts, seat, turn_y, turn_z, unit, wheel
import kinds, livery

SIDE = lambda m, n: n[:, 1] > .30
UP = lambda m, n: n[:, 2] > .55


class Car:
    def __init__(s, b, h=.014, far=False):
        s.b = b; s.p = Parts(); s.p.far = s.far = far; s.m = Mesh(b, ((-b.L - .06, b.L + .06), (-.03, b.w + .08), (.08, b.H + .06)), h); s.m.plain = far; s.treat = {}
        b_ = b
        s.side = lambda v: (v[:, 0], v[:, 2])
        s.top = lambda v: (v[:, 0], v[:, 1])
        s.end = lambda v: (v[:, 1], v[:, 2])
        s.front = lambda v: (v[:, 1] + (b_.L - v[:, 0]), v[:, 2])          # unrolled around the corner: across + how far back
        s.rear = lambda v: (v[:, 1] + (b_.L + v[:, 0]), v[:, 2])
        s.glassy = lambda v: (v[:, 0] + np.where(v[:, 0] > b_.mid, 1, -.75) * b_.glass_bow * (np.abs(v[:, 1]) / .7) ** 2.4 * step(np.abs(v[:, 0] - b_.mid) / .7), b_.cab_side(v[:, 0], v[:, 2]) - v[:, 1])
    # ---- points on the body
    def hit(s, start, way):
        """Where a line from outside meets the body."""
        a = np.atleast_2d(np.asarray(start, float)); d = np.broadcast_to(unit(np.asarray(way, float)), a.shape); t = np.zeros(len(a)); f = s.b(*a.T)
        for _ in range(90):
            t = t + np.clip(f * .6, -.01, .12); f = s.b(*(a + d * t[:, None]).T)
        return a + d * t[:, None]
    def on(s, flat, u, v, where=None):
        """The point of the body that has these two flat numbers."""
        q = s.m.v if where is None else s.m.v[where(s.m.v)]; k = np.stack(flat(q), 1); u, v = np.asarray(u, float), np.asarray(v, float)
        a = LinearNDInterpolator(k, q)(u, v); b = NearestNDInterpolator(k, q)(u, v); return np.where(np.isnan(a), b, a)
    # ---- what becomes of each label
    def finish(s):
        m = s.m; p = s.p; p.group = "skin"
        if s.far: m.lab[m.is_("gap", "handle", "dent")] = 0
        for lab in m.names:
            how = dict(s.treat.get(lab, {})); look = how.get("look", "paint" if lab == "paint" else "black"); deep = 0 if s.far and lab != "arch" else how.get("deep", 0)
            if s.far and look in ("glass", "glass_dark"): look = "gloss"
            if s.far and lab == "f_lamp": look = "alloy_far"
            v, n, f = m.take(lab)
            if not len(f): continue
            if how.get("gone"): continue
            if deep:
                way = how.get("way"); off = -n * deep if way is None else np.broadcast_to(np.asarray(way, float) * deep, v.shape)
                e = m.rim(lab)
                if len(e):
                    a, b = m.v[e[:, 0]], m.v[e[:, 1]]; na, nb = m.normals(a), m.normals(b); reach = how.get("reach", deep); oa, ob = (-na * deep, -nb * deep) if way is None else (np.asarray(way) * deep,) * 2
                    wn = unit(np.cross(b - a, oa)); u, k = np.unique(e, return_inverse=True); k = k.reshape(-1, 2); nn = np.zeros((len(u), 3))
                    for q in (0, 1): np.add.at(nn, k[:, q], wn)
                    top = m.v[u]; bot = top + (-m.normals(top) * reach if way is None else np.asarray(way, float) * deep); L = len(u); F = np.concatenate([np.stack([k[:, 0], k[:, 1], k[:, 1] + L], 1), np.stack([k[:, 0], k[:, 1] + L, k[:, 0] + L], 1)])
                    p.add(np.concatenate([top, bot]), F, np.tile(unit(nn), (2, 1)), look=how.get("wall", look), mirror=True)
                lid = how.get("lid")
                if lid: p.add(v - n * .002, f, n, look=lid, mirror=True)
                v = v + off
                if how.get("bare"): continue
            p.add(v, f, n, look=look, mirror=True)
    # ---- pieces laid along the body
    def strip(s, flat, pts, wide, high, look, off=0., where=None, mirror=True, closed=False):
        """A raised strip along a line drawn on the body."""
        q = s.on(flat, *np.array(pts, float).T, where=where); s.rod(q, s.m.normals(q), wide, high, look, off, mirror, closed)
    def rod(s, q, n, wide, high, look, off=0., mirror=True, closed=False):
        d = unit(np.gradient(q, axis=0)); a = unit(np.cross(d, n)); q = q + n * off; w = np.broadcast_to(wide, len(q))[:, None] / 2
        s.p.grid(np.stack([q - a * w, q - a * w * .85 + n * high, q + a * w * .85 + n * high, q + a * w], 1), look, mirror=mirror, flip=True)


def rounded(pts, r, step_=.03):
    c = Outline(pts, r).poly.exterior; k = max(8, int(c.length / step_)); return np.array([c.interpolate(i / k, True).coords[0] for i in range(k + 1)])


def windows(c, panes, screen, back, trim=.016, tint="glass", rear_tint="glass_dark"):
    """panes: outlines from the side. screen/back: (from, to, margin to the pillar, bottom margin) along the glass."""
    m = c.m; b = c.b
    side = lambda mid, n: (n[:, 1] > .30) & (mid[:, 2] > b.belt)
    whole = Outline(np.concatenate(panes), 0).poly.convex_hull if len(panes) == 1 else None
    from shapely.ops import unary_union
    u = unary_union([Outline(q, r=.035).poly.buffer(.5, 48) for q in panes]).buffer(-.5 + trim, 48)
    o = Outline.__new__(Outline); o.set(u); m.region(c.side, o, "trim", side); c.treat["trim"] = dict(look="gloss"); c.dlo = o
    for i, q in enumerate(panes):
        n = f"pane{i}"; m.region(c.side, Outline(q, r=.03), n, side, over=("trim", "paint")); c.treat[n] = dict(look=tint if i == 0 else rear_tint, deep=.009, wall="rubber", reach=.027)
    for name, (q0, q1, v), look in (("screen", screen, tint), ("back", back, rear_tint)):
        if q0 is None: continue
        w = (lambda mid, n: (n[:, 0] > .08) & (mid[:, 2] > b.belt - .1)) if name == "screen" else (lambda mid, n: (n[:, 0] < -.08) & (mid[:, 2] > b.belt - .1))
        m.region(c.glassy, Outline([(q0, v), (q1, v), (q1, 3), (q0, 3)], min(.06, abs(q1 - q0) * .25)), name + "_edge", w); c.treat[name + "_edge"] = dict(look="frit")
        d = .045 if name == "screen" else min(.035, abs(q1 - q0) * .14); m.region(c.glassy, Outline([(q0 + d * 1.2, v + d), (q1 - d, v + d), (q1 - d, 3), (q0 + d * 1.2, 3)], min(.05, abs(q1 - q0) * .15)), name, w, over=(name + "_edge", "paint")); c.treat[name] = dict(look=look, deep=.0045, wall="frit", reach=.027)


def arches(c, r, lip=.03):
    """Opens the wheel arches and lines them."""
    b = c.b
    for a in b.axles:
        t = np.linspace(-.25, math.pi + .25, 60); o = Outline(np.stack([a + r * np.cos(t), b.wheel + .015 + r * np.sin(t)], 1).tolist() + [(a - r * .97, -.2), (a + r * .97, -.2)], 0)
        c.m.region(c.side, o, "arch", lambda m, n: m[:, 1] > b.w - .30); 
    c.treat["arch"] = dict(deep=lip, way=(0, -1, 0), bare=True, look="paint", wall=b.arch_look)
    for a in b.axles:                          # the liner: a dark half drum
        t = np.linspace(-.30, math.pi + .30, 9 if c.far else 25); y1 = float(b.side(np.array([a]), np.array([.7]))[0]) - lip * .7; y0 = b.w - .40; R = r + .012
        ring = lambda y, q: [(a + q * math.cos(k), y, b.wheel + .015 + q * math.sin(k)) for k in t]
        G = np.array([ring(y1, R), ring(y0, R), [(a + .02 * math.cos(k), y0, b.wheel + .1) for k in t]]); c.p.group = "wheel" if c.far else "fixed"; c.p.grid(G, "under", mirror=True); c.p.group = "fixed"          # the far version keeps it too, or the road shows through


def under(c):
    b = c.b; x = np.linspace(-b.L + .12, b.L - .14, 24); z = b.low + b.lift(x) + .012; w = np.array([b.w - .10 if min(abs(q - a) for a in b.axles) > b.arch_r else b.w - .40 for q in x]); w = np.minimum(w, [max(.3, (b.w - .06) * (1 - max(0, abs(q) - b.L + .75) / .95)) for q in x])
    c.p.grid(np.stack([np.stack([x, w * 0, z], 1), np.stack([x, w, z], 1)], 0), "under", mirror=True)
    c.p.tube([(1.0, .1, b.low - .01), (.3, .08, b.low - .015), (-1.0, .10, b.low - .01), (-1.7, .25, b.low + .02)], .03, "steel")
    c.p.box((-b.L + .30, -.35, b.low + .02), (-b.L + .52, .35, b.low + .14), "steel", .05)
    for a in b.axles: c.p.box((a - .05, -b.w + .25, b.wheel - .05), (a + .05, b.w - .25, b.wheel + .05), "under", .02)


def cabin(c, rows, floor, dash_x, seat_z, wheel_y=.37, roof_to=None):
    """What you see through the glass."""
    b = c.b; p = c.p; m = c.m
    if c.far: return
    f = m.f[(m.mid()[:, 2] > floor + .05) & (m.mid()[:, 0] < dash_x + .30) & (m.mid()[:, 0] > (roof_to or -b.L + .10)) & m.is_("paint", "trim", "gap", "handle", "lid", "screen_edge", "back_edge")]
    f = f[(m.normals(m.v[f].mean(1))[:, 2] > -.5)]; u, i = np.unique(f, return_inverse=True); v = m.v[u]; n = m.normals(v); above = v[:, 2] > b.belt; q = np.where(above[:, None], v - n * .022, v - [0, .06, 0])          # below the windows straight inwards, or folds in the metal make it poke out
    i = i.reshape(-1, 3); hi = above[i].all(1); p.group = "lining"; p.add(q, i[hi][:, ::-1], -n, look="liner", mirror=True); p.add(q, i[~hi][:, ::-1], -n, look="dash", mirror=True); p.group = "fixed"
    wi = float(b.w) - .09; p.box((dash_x, -wi, floor - .02), (roof_to or -b.L + .35, wi, floor), "liner")
    y = np.linspace(0, float(b.cab_side(np.array([dash_x]), np.array([b.belt]))[0]) - .03, 7); pr = [(.34, -.02), (.10, .010), (-.02, -.005), (-.09, -.05), (-.10, -.13), (-.03, -.26), (.03, -.45)]
    p.grid([[(dash_x + dx * (.75 if dx > 0 else 1) - .12 * (q / .8) ** 2, q * (1 - .55 * max(dx, 0)), b.belt - .02 + dz) for dx, dz in pr] for q in y], "dash", mirror=True)
    p.box((dash_x - .115, -.13, b.belt - .10), (dash_x - .085, .13, b.belt + .07), "screen", .008)
    p.box((dash_x - .10, wheel_y - .17, b.belt - .02), (dash_x + .06, wheel_y + .17, b.belt + .055), "dash", .03)
    o = np.array([dash_x - .22, wheel_y, b.belt - .07]); T = turn_y(-.42); t = np.linspace(0, 2 * math.pi, 19); p.tube([o + T @ np.array([0, .185 * math.sin(k), .185 * math.cos(k)]) for k in t], .015, "dash", 6)
    p.box((-.03, -.07, -.06), (.03, .07, .05), "dash", .02, turn=T, at=o); p.box((-.012, -.18, -.02), (.012, .18, .015), "dash", .005, turn=T, at=o); p.box((-.012, -.02, -.18), (.012, .02, 0), "dash", .005, turn=T, at=o)
    p.box((dash_x - .85, -.12, floor), (dash_x - .05, .12, floor + .30), "dash", .04); p.tube([(dash_x - .38, 0, floor + .29), (dash_x - .40, 0, floor + .42)], [.012, .024], "gloss", 8)
    for x, bench in rows:
        if bench: seat(p, x, .0, seat_z, 1.24, True)
        else:
            for y in (.37, -.37): seat(p, x, y, seat_z)
    q = c.hit([(dash_x - .02, 0, b.H + .3)], (0, 0, -1))[0]; p.box((-.015, -.12, -.035), (.02, .12, .035), "gloss", .012, at=q - [.10, 0, .10]); p.box((-.008, -.012, 0), (.008, .012, .08), "black", at=q - [.09, 0, .08])


def mirror(c, x, z, size=(.115, .20, .135), look="paint"):
    """A door mirror: a rounded shell with the glass facing back, on a short foot."""
    if c.far: return
    p = c.p; b = c.b; y = float(b.cab_side(np.array([x]), np.array([z]))[0]); d, w, h = size; o = np.array([x, y + .022 + w / 2, z + h * .42]); G = []
    for t in (0, .012, .045, .10, .19, .32, .50, .74, 1):                                # front to back (the opening)
        k = (1 - (1 - t) ** 2.6) ** (1 / 2.2) if t < 1 else .985; ring = []
        for a in np.linspace(0, 2 * math.pi, 25):
            ca, sa = math.cos(a), math.sin(a); e = 2 / 3.2; yy = math.copysign(abs(ca) ** e, ca); zz = math.copysign(abs(sa) ** e, sa)
            ring.append(o + np.array([d * (.5 - t) - .035 * (yy + 1) * .5, yy * w / 2 * k, zz * h / 2 * k * (1 - .10 * yy)]))
        G.append(ring)
    p.grid(G, look, mirror=True); back = np.array(G[-1]); mid = back.mean(0); r2 = mid + (back - mid) * .90; r3 = r2 + [.012, 0, 0]
    p.grid([back, r2], "black", mirror=True); p.grid([r2, r3, np.repeat([mid + [.012, 0, 0]], 25, 0)], "chrome", mirror=True)
    side = np.array(G[5])[[i % 24 for i in range(-5, 6)]]; c.rod(side, unit((side - o) * [1.5, 1, 1]), .012, .003, "amber_back", .0005)          # its turn signal
    p.box((-.045, -.075, -.02), (.03, .055, .014), "black", .012, at=(x - .005, y + .02, z + .004), mirror=True)


def handle(c, x, z, look="paint", length=.20):
    """A pull handle over a scooped hollow."""
    o = Outline([(x - .062, z - .034), (x + .062, z - .034), (x + .062, z + .024), (x - .062, z + .024)], .028); c.m.region(c.side, o, "handle", SIDE); c.treat["handle"] = dict(look="paint" if look != "black" else "black", deep=.022, wall="paint" if look != "black" else "black")
    xs = np.linspace(-.5, .5, 11) * length + x; q = c.hit(np.stack([xs, xs * 0 + 2, np.full(11, z) + .004 * np.cos(np.linspace(-1.5, 1.5, 11))], 1), (0, -1, 0)); n = c.m.normals(q); G = []
    for i, (a, b_) in enumerate(zip(q, n)):
        t = i / 10 * 2 - 1; up = .5 * (1 - abs(t) ** 6) ; hgt = .015 * (1 - .35 * abs(t) ** 4); d = np.cross([1, 0, 0], b_); d = d / np.linalg.norm(d); ring = []
        for k in np.linspace(0, 2 * math.pi, 9): ring.append(a + b_ * (.026 * up + .012 + .009 * math.sin(k)) + d * math.cos(k) * hgt)
        G.append(ring)
    c.p.grid(G, look, mirror=True)
    for r in (0, -1): c.p.add(np.concatenate([[np.mean(G[r], 0)], G[r]]), [(0, i + 1, i + 2) if r == 0 else (0, i + 2, i + 1) for i in range(8)], look=look, mirror=True)


def grille(c, outline, deep=.05, bars=6, look="gloss", bar_h=.011, out=.004, upright=False, frame=None):
    c.m.region(c.end, outline, "grille", lambda m, n: n[:, 0] > .15); c.treat["grille"] = dict(look="mesh", deep=deep, way=(-1, 0, 0), wall="black")
    y0, z0, y1, z1 = outline.poly.bounds
    for z in np.linspace(z0, z1, bars + 2)[1:-1]:
        ys = np.linspace(0, y1, 60); ok = ys[outline(ys, np.full(60, z)) < -.002]
        if len(ok) < 4: continue
        ys = np.linspace(0, ok.max(), 6); q = c.hit(np.stack([ys * 0 + c.b.L + .5, ys, ys * 0 + z], 1), (-1, 0, 0)); q[:, 0] -= out; h = bar_h; g = np.stack([q + [-.035, 0, h * .8], q + [-.004, 0, h], q + [0, 0, h * .2], q + [-.002, 0, -h * .7], q + [-.035, 0, -h * .8]], 1)
        c.p.grid(g, look, mirror=True, flip=True)
    if frame:
        o = outline.poly.exterior; k = int(o.length / .025); r = np.array([o.interpolate(i / k, True).coords[0] for i in range(k)])
        if y0 < 0: r = r[r[:, 0] > -1e-3]; i = np.argmax(np.linalg.norm(np.roll(r, -1, 0) - r, axis=1)); r = np.roll(r, -(i + 1), 0); r = np.concatenate([[(0, r[0, 1])], r, [(0, r[-1, 1])]])
        else: r = np.concatenate([r, r[:1]])
        q = c.hit(np.stack([r[:, 0] * 0 + c.b.L + .5, r[:, 0], r[:, 1]], 1), (-1, 0, 0)); c.rod(q, c.m.normals(q), .022, .010, frame, -.002)


def lamp(c, flat, outline, name, where, deep, way, back, lens, inside=None):
    c.m.gap(flat, outline, where, .006); c.m.region(flat, outline.grown(-.003), name, where); c.treat[name] = dict(look=back, deep=deep, way=way, wall="black", lid=lens)
    if inside: inside(lambda u, v, d: c.on(flat, u, v, lambda q: (q[:, 0] > 0) == (name[0] == "f")) + np.asarray(way) * d)


def plate(c, front, z, y=0.):
    s = 1 if front else -1; q = c.hit([(s * (c.b.L + .5), .10, z - .05), (s * (c.b.L + .5), .10, z + .05)], (-s, 0, 0)); x = q[:, 0] + s * .010; t = math.atan2(x[1] - x[0], .10)
    h = np.array([(.153, -.076), (-.153, -.076), (-.153, .076), (.153, .076)]); v = [(x.mean() + s * .009 + math.tan(t) * b, a * s, z + b) for a, b in h]
    uv = [(0 if i in (1, 2) else 1, 1 if i < 2 else 0) for i in range(4)]
    c.p.add(v, [(0, 2, 1), (0, 3, 2)], look="plate", uv=uv, mat="plate")
    c.p.box((-.006, -.163, -.086), (.004, .163, .086), "black", .004, turn=turn_y(math.atan(math.tan(t))), at=(x.mean(), 0, z))


def b_bow(c, y): return c.b.glass_bow * (abs(y) / .7) ** 2.4


def fin(c, x):
    a = c.hit([(x, 0, 3)], (0, 0, -1))[0]; G = []
    for t in np.linspace(0, 1, 7): G.append([a + [.075 - .17 * u - .055 * t * (1 - u), sd * .017 * (1 - t) ** .7 * math.sin(math.pi * min(1, u * 1.3 + .02) ** .7) , .042 * t ** .8 - .012 - .03 * u * (1 - t) * 0] for sd in (1, -1) for u in (np.linspace(0, 1, 7) if sd > 0 else np.linspace(1, 0, 7))])
    c.p.grid(G, "gloss"); c.p.grid(G, "gloss", flip=True)


def wipers(c, q0, sides=((.62, -.02), (-.02, -.60))):
    for a, b_ in sides:
        ys = np.linspace(a, b_, 7); v = []
        for y in ys: v.append(c.hit([(q0 - .06 - b_bow(c, y), y, 2.5)], (0, 0, -1))[0])
        v = np.array(v); n = c.m.normals(v); c.p.tube(v + n * .014, .0075, "rubber", 5); c.p.tube(np.array([v[1] + n[1] * .004 + [.05, 0, -.01], v[1] + n[1] * .022 + [.02, 0, 0], v[3] + n[3] * .024]), [.010, .008, .005], "black", 5)


def badge(c, z, front, r=.042):
    """A plain ring and disc where a maker's badge would be."""
    s = 1 if front else -1; q = c.hit([(s * (c.b.L + .5), 0, z)], (-s, 0, 0)); n = c.m.normals(q)[0]
    c.p.lathe([(r, -.004), (r, .004), (r * .92, .007), (r * .80, .005)], q[0], n, "chrome", 28); c.p.lathe([(r * .80, .004), (r * .4, .0055), (0, .006)], q[0], n, "gloss", 28)


def belt(c, pts, look="chrome"):
    """The bright strip under the side windows."""
    x, z = np.array(pts).T; t = np.linspace(0, 1, 26); i = np.linspace(0, 1, len(x)); c.strip(c.side, np.stack([np.interp(t, i, x), np.interp(t, i, z)], 1), .017, .006, look, 0, lambda v: v[:, 1] > .4)


def marker(c, x, z):
    c.m.region(c.side, Outline([(x, z), (x + .12, z + .004), (x + .115, z + .028), (x + .004, z + .024)], .008), "marker", lambda q, n: q[:, 1] > .5, over=("paint", "clad", "lip")); c.treat["marker"] = dict(look="amber_back")


def shade(c):
    """The dark under the car, so it stands on the road. A see-through picture just over the ground."""
    b = c.b; x, y = b.L + .28, b.w + .28; o = np.array(SHADE[:2]); w = np.array(SHADE[2:]); c.p.group = "shade"
    c.p.add([(-x, -y, .014), (x, -y, .014), (x, y, .014), (-x, y, .014)], [(0, 1, 2), (0, 2, 3)], look="glass", uv=[o + w * q for q in ((.01, .97), (.99, .97), (.99, .03), (.01, .03))]); c.p.group = "fixed"


def cowl(c, q0, y=.72, z=None):
    """The black panel under the windscreen, between it and the hood."""
    bow = lambda v: .20 * abs(v / .72) ** 2.4; ys = np.linspace(-y, y, 21); z = z or c.b.belt + .09
    c.m.region(c.top, Outline([(q0 + .113 - bow(v), v) for v in ys] + [(q0 - .03 - 1.5 * bow(v), v) for v in ys[::-1]], .02), "cowl", lambda q, n: (n[:, 2] > .3) & (q[:, 0] > .4) & (q[:, 2] < z) & (np.abs(q[:, 1]) < y * .925)); c.treat["cowl"] = dict(look="black", deep=.012)


def hood(c, q0, x1, y0, y1, bow1):
    """Its gap: from under the windscreen (q0) to the nose (x1)."""
    pts = [(q0 + .13 - .20 * abs(y / .72) ** 2.4, y) for y in np.linspace(-y0, y0, 21)] + [(x1 - bow1 * abs(y / y1) ** 2.6, y) for y in np.linspace(y1, -y1, 21)]
    c.m.gap(c.top, Outline(pts, .03), lambda q, n: (n[:, 2] > .3) & (q[:, 0] > q0 - .15))


def tail_bars(c, u0, u1, rows):
    """Lit-up looking lines inside a tail lamp. rows = heights at both ends."""
    def inside(at):
        for z0, z1 in rows: u = np.linspace(u0, u1, 10); c.rod(at(u, np.linspace(z0, z1, 10), .014), np.tile([-1., .2, 0], (10, 1)), .012, .006, "red_led")
    return inside


def pipes(c, ys, x, z, r=.032):
    for y in ys: c.p.tube([(x + .22, y, z), (x, y, z)], r, "chrome", 12, mirror=True); c.p.tube([(x, y, z), (x + .2, y, z)], r * .85, "under", 12, mirror=True, flip=True)


def cladding(c, r, wide, low):
    """Black plastic around the wheels and along the bottom."""
    b = c.b
    from shapely.geometry import Point, box
    from shapely.ops import unary_union
    u = unary_union([Point(a, b.wheel + .015).buffer(r + wide, 24) for a in b.axles] + [box(-b.L - 1, -1, b.L + 1, low)]).buffer(-.03, 16).buffer(.03, 16); o = Outline.__new__(Outline); o.set(u)
    c.m.region(c.side, o, "clad", lambda q, n: (q[:, 1] > .55) & (n[:, 1] > .25)); c.treat["clad"] = dict(look="plastic")


def fog(c, u, z, name="fog"):
    q = c.on(c.front, [u], [z], lambda v: v[:, 0] > 0)[0]; c.p.lathe([(.034, -.02), (.034, .004), (.028, .004), (.027, -.006), (0, -.002)], q + [-.018, -.004, 0], (1, .35, 0), "chrome", 14, mirror=True)


def rails(c, x0, x1, y, high=.045):
    xs = np.linspace(x0, x1, 12); q = c.hit(np.stack([xs, xs * 0 + y - .02 * (np.abs(xs - (x0 + x1) / 2) / 1) ** 2, xs * 0 + 3], 1), (0, 0, -1)); t = np.clip(np.minimum(xs - x0, x1 - xs) / .12, 0, 1) ** .6
    c.p.tube(q + np.outer(high * t - .004, [0, 0, 1]), .014, "gloss", 6, mirror=True)
    for x in (x0 + .5 * (x1 - x0),): a = c.hit([(x, y, 3)], (0, 0, -1))[0]; c.p.box((-.05, -.012, -.01), (.05, .012, high), "gloss", at=a, mirror=True)


ALLOYS = {"ten": dict(spokes=5, pair=.17, width=(.030, .040), lean=.06), "five": dict(spokes=5, width=(.075, .095)), "seven": dict(spokes=7, width=(.036, .055)), "dark": dict(spokes=5, pair=.20, width=(.034, .034), lean=-.06, look="alloy_dark"),
          "six": dict(spokes=6, width=(.070, .100), rim=.63), "steel": dict(spokes=12, steel=True, rim=.62, look="steel")}


def wheels(c, style):
    b = c.b; c.p.group = "wheel"
    for i, a in enumerate(b.axles):
        for s_ in (1, -1): wheel(c.p, a, s_ * (b.w - .012), b.wheel, ALLOYS[style], b.tire, s_, spin=.3 + i * 1.3 + s_ * .4)
    c.p.group = "fixed"


def bulbs_front(c, us, z, r=.036, d=.05, strip=None):
    def inside(at):
        for u, zz in zip(us, z):
            o = at([u], [zz], d)[0]; ax = np.array([1, .05, 0]); c.p.lathe([(r * 1.34, -.02), (r * 1.32, .010), (r * 1.26, .014)], o, ax, "chrome", 24, mirror=True); c.p.lathe([(r * 1.26, .014), (r * 1.04, -.012), (r, -.012)], o, ax, "alloy_dark", 24, mirror=True)
            c.p.lathe([(r * math.cos(k), .026 * math.sin(k) - .012) for k in np.linspace(0, math.pi / 2, 6)], o, ax, "bowl", 24, mirror=True)
        if strip: u, zz = np.array(strip).T; t = np.linspace(0, 1, 16); i = np.linspace(0, 1, len(u)); uu, vv = np.interp(t, i, u), np.interp(t, i, zz); q = at(uu, vv, .022); c.rod(q, np.tile([.9, .3, .2], (16, 1)) / .97, .013, .008, "led")
    return inside


def sedan(c):
    b = c.b; m = c.m
    windows(c, [[(.70, 1.015), (.38, 1.205), (.13, 1.335), (-.18, 1.385), (-.15, 1.035)], [(-.27, 1.388), (-.60, 1.375), (-.88, 1.32), (-1.00, 1.105), (-.98, 1.065), (-.24, 1.038)], [(-.935, 1.30), (-1.12, 1.235), (-1.36, 1.115), (-1.06, 1.085)]], (.985, .27, .070), (-1.80, -1.00, .080))
    arches(c, b.arch_r)
    doors = [Outline([(.93, .93), (.90, .60), (.91, .285), (-.20, .285), (-.215, 1.42), (.08, 1.405), (.40, 1.255), (.80, 1.03)], .035), Outline([(-.215, 1.44), (-.20, .285), (-.90, .285), (-.99, .52), (-1.13, .70), (-1.20, .90), (-1.12, 1.08), (-.92, 1.385), (-.62, 1.425)], .035)]
    for d in doors: m.gap(c.side, d, SIDE)
    m.gap(c.side, Outline([(-1.50, .84), (-1.68, .84), (-1.68, .97), (-1.50, .97)], .03), SIDE, .0035)
    hood(c, .985, 2.235, .76, .70, .30); cowl(c, .985)
    # tail: lid, lamps, bumper
    up = lambda q, n: (n[:, 2] > .62) & (q[:, 0] < -1.7); at_back = lambda q, n: (n[:, 0] < -.35) & (n[:, 2] <= .62)
    m.gap(c.top, Outline([(-1.835, -.66), (-1.835, .66), (-2.6, .66), (-2.6, -.66)], .05), up)
    tail_l = Outline([(.40, .845), (.40, .905), (.62, .945), (1.00, .955), (1.20, .945), (1.10, .86), (.88, .80), (.62, .80)], .022)
    lamp(c, c.rear, tail_l, "tail", lambda q, n: q[:, 0] < -1.6, .030, (1, 0, 0), "red_back", "lens_red", lambda at: [c.rod(at(np.linspace(.47, 1.10, 14), np.interp(np.linspace(.47, 1.10, 14), [.47, .62, 1.10], [z0, z0 + .02 * k, z0 + .025 * k]), .016), np.tile([-1., .2, 0], (14, 1)), .012, .006, "red_led") for z0, k in ((.862, -1.2), (.895, .9))])
    m.gap(c.end, Outline([(-.66, 1.2), (.66, 1.2), (.64, .83), (.55, .655), (-.55, .655), (-.64, .83)], .04), at_back)
    m.region(c.end, Outline([(-.27, .70), (.27, .70), (.25, .83), (-.25, .83)], .02), "dent", at_back); c.treat["dent"] = dict(look="paint", deep=.022, wall="paint")
    m.gap(c.rear, Outline([(-.1, .10), (1.62, .10), (1.62, .60), (1.40, .775), (1.0, .79), (.60, .655), (-.1, .655)], .02), lambda q, n: q[:, 0] < -1.5)
    m.region(c.rear, Outline([(-.2, .1), (1.30, .1), (1.18, .30), (.9, .345), (-.2, .345)], .03), "skirt", lambda q, n: (q[:, 0] < -1.75)); c.treat["skirt"] = dict(look="plastic")
    m.region(c.rear, Outline([(.66, .44), (1.02, .455), (1.00, .485), (.66, .475)], .008), "reflector", lambda q, n: q[:, 0] < -1.8); c.treat["reflector"] = dict(look="red_back", deep=.004)
    for y in (.52, .44): c.p.tube([(-2.10, y, .285), (-2.27, y, .285)], .032, "chrome", 14, mirror=True); c.p.tube([(-2.265, y, .285), (-2.12, y, .285)], .027, "under", 14, mirror=True)
    # nose: lamps, grille, air intakes
    face = lambda q, n: q[:, 0] > 1.55
    lamp(c, c.front, Outline([(.60, .665), (.62, .715), (.95, .775), (1.30, .825), (1.47, .845), (1.36, .775), (1.12, .690), (.86, .640)], .016), "f_lamp", face, .075, (-.95, -.30, 0), "gloss", "lens_clear", bulbs_front(c, (.80, .99), (.692, .722), .034, .055, [(.70, .660), (.90, .668), (1.13, .722), (1.33, .792)]))
    grille(c, Outline([(-.50, .665), (.50, .665), (.56, .60), (.40, .455), (-.40, .455), (-.56, .60)], .035), frame="chrome", bars=6)
    m.region(c.end, Outline([(-.52, .255), (.52, .255), (.46, .375), (-.46, .375)], .03), "intake", lambda q, n: n[:, 0] > .1); c.treat["intake"] = dict(look="mesh", deep=.04, way=(-1, 0, 0), wall="black")
    m.region(c.front, Outline([(.72, .30), (1.20, .34), (1.17, .435), (.86, .40)], .02), "fog", face); c.treat["fog"] = dict(look="black", deep=.03, way=(-.9, -.4, 0), wall="black")
    q = c.on(c.front, [.86], [.352], lambda v: v[:, 0] > 0)[0]; c.p.lathe([(.034, -.02), (.034, .004), (.028, .004), (.027, -.006), (0, -.002)], q + [-.018, -.004, 0], (1, .35, 0), "chrome", 16, mirror=True)
    c.strip(c.front, [(.78 + .4 * t, .318 + .035 * t) for t in np.linspace(0, 1, 9)], .012, .006, "chrome", .001, lambda v: v[:, 0] > 0)
    m.region(c.front, Outline([(-.2, .05), (1.25, .05), (1.25, .235), (-.2, .235)], 0), "lip", face); c.treat["lip"] = dict(look="plastic")
    m.gap(c.front, Outline([(-.2, .765), (.60, .765), (1.45, .905), (1.50, .74), (1.60, .60), (1.60, 0), (-.2, 0)], .01), lambda q, n: (q[:, 0] > 1.5) & (q[:, 2] < .74) & (n[:, 2] < .8))
    m.region(c.side, Outline([(-1.05, .0), (1.10, .0), (1.10, .238), (-1.05, .238)], 0), "sill", lambda q, n: q[:, 1] > .5); c.treat["sill"] = dict(look="plastic")
    for x in (-.03, -1.00): handle(c, x, .875)
    badge(c, .712, True); badge(c, .935, False); belt(c, [(.76, .985), (.70, .998), (-.2, 1.010), (-1.0, 1.040), (-1.10, 1.062)]); marker(c, 1.93, .585)
    mirror(c, .66, .985); wipers(c, .985); plate(c, False, .765); plate(c, True, .50)
    fin(c, -1.0)
    cabin(c, [(.02, False), (-.88, True)], .30, .72, .42, roof_to=-1.75); c.p.box((-1.95, -.70, .93), (-1.15, .70, .95), "liner"); under(c); wheels(c, "ten")


def hatch(c):
    b = c.b; m = c.m; L = b.L
    windows(c, [[(.66, 1.055), (.35, 1.235), (.10, 1.365), (-.20, 1.420), (-.17, 1.072)], [(-.29, 1.424), (-.66, 1.412), (-1.00, 1.365), (-1.04, 1.10), (-.26, 1.075)], [(-1.10, 1.345), (-1.36, 1.275), (-1.50, 1.205), (-1.40, 1.15), (-1.11, 1.105)]], (.955, .245, .070), (-1.975, -1.815, .10))
    arches(c, b.arch_r)
    for d in ([(.86, .97), (.84, .62), (.85, .28), (-.22, .28), (-.235, 1.455), (.04, 1.435), (.36, 1.29), (.76, 1.07)], [(-.235, 1.47), (-.22, .28), (-.84, .28), (-.93, .52), (-1.05, .70), (-1.12, .90), (-1.07, 1.10), (-1.03, 1.41), (-.66, 1.455)]): m.gap(c.side, Outline(d, .035), SIDE)
    m.gap(c.side, Outline([(-1.36, .87), (-1.54, .87), (-1.54, 1.0), (-1.36, 1.0)], .03), SIDE, .0035)
    hood(c, .955, 1.925, .74, .70, .27); cowl(c, .955)
    back = lambda q, n: (n[:, 0] < -.30) & (q[:, 0] < -1.5)
    lamp(c, c.rear, Outline([(.42, .86), (.42, .965), (.70, .99), (1.04, 1.02), (1.10, .96), (1.02, .84), (.72, .815)], .025), "tail", lambda q, n: q[:, 0] < -1.4, .030, (1, 0, 0), "red_back", "lens_red", tail_bars(c, .48, .98, [(.885, .885), (.93, .965)]))
    m.gap(c.end, Outline([(-.66, 1.6), (.66, 1.6), (.70, 1.02), (.66, .82), (.58, .665), (-.58, .665), (-.66, .82), (-.70, 1.02)], .04), back)
    m.region(c.end, Outline([(-.27, .715), (.27, .715), (.25, .85), (-.25, .85)], .02), "dent", back); c.treat["dent"] = dict(look="paint", deep=.020, wall="paint")
    m.gap(c.rear, Outline([(-.1, .10), (1.40, .10), (1.40, .60), (1.18, .79), (.9, .80), (.62, .668), (-.1, .665)], .02), lambda q, n: q[:, 0] < -1.4)
    m.region(c.rear, Outline([(-.2, .1), (1.20, .1), (1.10, .30), (.85, .365), (-.2, .365)], .03), "skirt", lambda q, n: q[:, 0] < -1.62); c.treat["skirt"] = dict(look="plastic")
    m.region(c.rear, Outline([(.64, .43), (.98, .445), (.96, .475), (.64, .465)], .008), "reflector", lambda q, n: q[:, 0] < -1.6); c.treat["reflector"] = dict(look="red_back")
    # the lip over the rear window
    ys = np.linspace(0, .47, 7); a = c.hit(np.stack([ys * 0 - 1.70 + .10 * (ys / .7) ** 2.4, ys, ys * 0 + 3], 1), (0, 0, -1)); G = [a + [.05, 0, -.004], a + [0, 0, .010], a + [-.115, 0, .004], a + [-.125, 0, -.010], a + [-.02, 0, -.030]]; c.p.grid(np.stack(G, 1), "paint", mirror=True); c.p.grid(np.stack([q[-1:].repeat(2, 0) + [[0, 0, 0], [0, .004, 0]] for q in G], 1)[:, :], "paint", mirror=True)
    c.p.box((-.006, -.12, -.008), (.006, .12, .008), "red_back", at=(a[0][0] - .124, 0, a[0][2] - .003)); pipes(c, (.50,), -2.0, .275)
    face = lambda q, n: q[:, 0] > 1.35
    lamp(c, c.front, Outline([(.60, .665), (.60, .735), (.86, .800), (1.14, .850), (1.30, .865), (1.24, .775), (1.05, .690), (.82, .640)], .025), "f_lamp", face, .070, (-.95, -.30, 0), "gloss", "lens_clear", bulbs_front(c, (.76, .96), (.700, .735), .038, .052, [(.67, .672), (.86, .672), (1.05, .718), (1.17, .785)]))
    grille(c, Outline([(-.55, .640), (.55, .640), (.55, .715), (-.55, .715)], .025), bars=2, look="gloss", frame="chrome", deep=.035)
    m.region(c.end, Outline([(-.40, .270), (.40, .270), (.50, .43), (-.50, .43)], .035), "intake", lambda q, n: n[:, 0] > .1); c.treat["intake"] = dict(look="mesh", deep=.04, way=(-1, 0, 0), wall="black")
    m.region(c.front, Outline([(.68, .285), (1.06, .325), (1.05, .45), (.76, .43)], .03), "fog", face); c.treat["fog"] = dict(look="black", deep=.03, way=(-.9, -.4, 0), wall="black"); fog(c, .84, .37)
    m.region(c.front, Outline([(-.2, .05), (1.15, .05), (1.15, .235), (-.2, .235)], 0), "lip", face); c.treat["lip"] = dict(look="plastic")
    m.gap(c.front, Outline([(-.2, .755), (.55, .755), (1.28, .92), (1.34, .74), (1.42, .60), (1.42, 0), (-.2, 0)], .01), lambda q, n: (q[:, 0] > 1.3) & (q[:, 2] < .76) & (n[:, 2] < .8))
    m.region(c.side, Outline([(-1.0, 0), (1.0, 0), (1.0, .235), (-1.0, .235)], 0), "sill", lambda q, n: q[:, 1] > .5); c.treat["sill"] = dict(look="plastic")
    for x in (-.05, -.90): handle(c, x, .915)
    badge(c, .760, True); badge(c, .925, False); belt(c, [(.72, 1.026), (.66, 1.036), (-.2, 1.047), (-1.04, 1.072), (-1.42, 1.122)], "gloss"); marker(c, 1.70, .575)
    mirror(c, .60, 1.025); wipers(c, .955); plate(c, False, .782); plate(c, True, .525); fin(c, -1.48)
    cabin(c, [(.0, False), (-.88, True)], .30, .68, .43, roof_to=-1.85); c.p.box((-1.75, -.62, .97), (-1.22, .62, .985), "liner"); under(c); wheels(c, "five")


def suv(c):
    b = c.b; m = c.m; L = b.L
    windows(c, [[(.70, 1.225), (.36, 1.425), (.10, 1.555), (-.20, 1.612), (-.17, 1.235)], [(-.29, 1.615), (-.70, 1.612), (-1.05, 1.590), (-1.08, 1.250), (-.26, 1.237)], [(-1.17, 1.578), (-1.62, 1.525), (-1.86, 1.455), (-1.66, 1.300), (-1.18, 1.262)]], (.975, .19, .070), (-2.275, -2.10, .10))
    arches(c, b.arch_r); cladding(c, b.arch_r, .058, .46)
    for d in ([(.93, 1.13), (.91, .74), (.92, .36), (-.22, .36), (-.235, 1.65), (.04, 1.625), (.36, 1.48), (.80, 1.24)], [(-.235, 1.665), (-.22, .36), (-.85, .36), (-.93, .62), (-1.06, .84), (-1.135, 1.05), (-1.125, 1.25), (-1.11, 1.63), (-.70, 1.655)]): m.gap(c.side, Outline(d, .035), SIDE, over=("paint", "clad"))
    m.gap(c.side, Outline([(-1.55, 1.0), (-1.73, 1.0), (-1.73, 1.13), (-1.55, 1.13)], .03), SIDE, .0035)
    hood(c, .975, 2.21, .80, .78, .24); cowl(c, .975, .76)
    back = lambda q, n: (n[:, 0] < -.30) & (q[:, 0] < -1.8)
    lamp(c, c.rear, Outline([(.44, 1.045), (.44, 1.115), (.78, 1.125), (1.06, 1.165), (1.25, 1.18), (1.16, 1.06), (1.10, .965), (.82, .955), (.78, 1.035)], .018), "tail", lambda q, n: q[:, 0] < -1.7, .030, (1, 0, 0), "red_back", "lens_red", tail_bars(c, .50, 1.10, [(1.075, 1.09), (1.098, 1.135)]))
    m.gap(c.end, Outline([(-.70, 1.9), (.70, 1.9), (.76, 1.20), (.72, .98), (.62, .77), (-.62, .77), (-.72, .98), (-.76, 1.20)], .04), back)
    m.region(c.end, Outline([(-.28, .83), (.28, .83), (.26, .98), (-.26, .98)], .02), "dent", back); c.treat["dent"] = dict(look="paint", deep=.022, wall="paint")
    m.region(c.rear, Outline([(-.2, .1), (1.42, .1), (1.42, .56), (1.20, .735), (.95, .745), (.60, .765), (-.2, .765)], .03), "skirt", lambda q, n: q[:, 0] < -1.72, over=("paint", "clad")); c.treat["skirt"] = dict(look="plastic")
    m.region(c.rear, Outline([(-.1, .30), (.66, .30), (.58, .43), (-.1, .43)], .03), "guard", lambda q, n: q[:, 0] < -1.8, over=("skirt",)); c.treat["guard"] = dict(look="steel")
    m.region(c.rear, Outline([(.70, .60), (1.02, .60), (1.00, .635), (.70, .635)], .008), "reflector", lambda q, n: q[:, 0] < -1.8, over=("skirt",)); c.treat["reflector"] = dict(look="red_back")
    ys = np.linspace(0, .56, 7); a = c.hit(np.stack([ys * 0 - 2.00 + .10 * (ys / .7) ** 2.4, ys, ys * 0 + 3], 1), (0, 0, -1)); c.p.grid(np.stack([a + [.05, 0, -.004], a + [0, 0, .010], a + [-.145, 0, .002], a + [-.155, 0, -.014], a + [-.03, 0, -.040]], 1), "gloss", mirror=True); c.p.box((-.006, -.12, -.008), (.006, .12, .008), "red_back", at=(a[0][0] - .152, 0, a[0][2] - .006)); pipes(c, (.58,), -2.27, .36, .035)
    face = lambda q, n: q[:, 0] > 1.6
    lamp(c, c.front, Outline([(.62, .895), (.62, .965), (.90, 1.000), (1.20, 1.035), (1.38, 1.05), (1.30, .965), (1.10, .905), (.86, .872)], .016), "f_lamp", face, .070, (-.95, -.30, 0), "gloss", "lens_clear", bulbs_front(c, (.78, .96), (.925, .938), .034, .055, [(.68, .900), (.92, .892), (1.12, .925), (1.27, .985)]))
    grille(c, Outline([(-.54, .72), (.54, .72), (.60, .84), (.54, .955), (-.54, .955), (-.60, .84)], .035), bars=5, frame="gloss", deep=.05)
    m.region(c.front, Outline([(-.2, .05), (1.62, .05), (1.62, .50), (1.34, .585), (1.10, .60), (.84, .55), (.62, .665), (-.2, .665)], .03), "lip", face, over=("paint", "clad")); c.treat["lip"] = dict(look="plastic")
    m.region(c.end, Outline([(-.50, .45), (.50, .45), (.56, .62), (-.56, .62)], .035), "intake", lambda q, n: n[:, 0] > .1, over=("lip",)); c.treat["intake"] = dict(look="mesh", deep=.04, way=(-1, 0, 0), wall="black")
    m.region(c.front, Outline([(-.1, .29), (.72, .29), (.62, .405), (-.1, .405)], .03), "guard2", face, over=("lip",)); c.treat["guard2"] = dict(look="steel")
    m.region(c.front, Outline([(.92, .640), (1.14, .665), (1.10, .80), (.98, .79)], .03), "fog", face); c.treat["fog"] = dict(look="gloss", deep=.03, way=(-.9, -.4, 0), wall="black"); fog(c, 1.03, .715)
    for x in (-.05, -.93): handle(c, x, 1.065)
    badge(c, .985, True, .048); badge(c, 1.055, False, .045); belt(c, [(.66, 1.206), (-.2, 1.211), (-1.1, 1.224), (-1.68, 1.274)]); marker(c, 1.97, .80)
    mirror(c, .64, 1.195, (.125, .215, .155), "gloss"); wipers(c, .975); plate(c, False, .905); plate(c, True, .60); fin(c, -1.72); rails(c, -1.80, .02, .585)
    cabin(c, [(.0, False), (-.92, True)], .42, .70, .60, roof_to=-2.15); c.p.box((-2.05, -.68, 1.10), (-1.30, .68, 1.115), "liner"); under(c); wheels(c, "ten")


def van(c):
    b = c.b; m = c.m; L = b.L; p = c.p
    windows(c, [[(1.50, 1.285), (1.24, 1.535), (1.00, 1.745), (.84, 1.835), (.52, 1.845), (.52, 1.265)]], (1.795, .925, .115), (None, None, 0))
    arches(c, b.arch_r)
    m.gap(c.side, Outline([(1.70, 1.22), (1.60, 1.05), (1.33, .78), (1.32, .33), (.42, .33), (.42, 1.92), (.88, 1.92), (1.08, 1.80), (1.34, 1.58), (1.60, 1.33)], .04), SIDE)
    m.gap(c.side, Outline([(.34, .33), (.34, 1.98), (-.94, 1.98), (-.94, .33)], .05), SIDE)                    # the sliding door, and its rail
    c.strip(c.side, [(x, 1.155) for x in np.linspace(-.98, -2.35, 9)], .030, .006, "black", 0, lambda v: (v[:, 1] > .5) & (v[:, 0] < -.5))
    for i, q in enumerate(([(.24, 1.30), (.24, 1.84), (-.84, 1.84), (-.84, 1.30)], [(-1.06, 1.30), (-1.06, 1.84), (-2.36, 1.84), (-2.36, 1.30)])): m.region(c.side, Outline(q, .07), f"panel{i}", SIDE); c.treat[f"panel{i}"] = dict(look="paint", deep=.011, wall="paint")
    m.region(c.side, Outline([(-2.8, .44), (1.32, .44), (1.32, .60), (-2.8, .60)], .02), "rub", lambda q, n: (q[:, 1] > .5) & (n[:, 1] > .5) & (np.abs(q[:, 0] + 1.52) > b.arch_r + .03)); c.treat["rub"] = dict(look="plastic")
    hood(c, 1.80, 2.47, .80, .76, .24); cowl(c, 1.79, .80, 1.33)
    back = lambda q, n: n[:, 0] < -.45
    for i, sg in enumerate((1, -1)):
        if sg > 0:
            m.gap(c.end, Outline([(-.0001, .66), (.80, .66), (.80, 2.02), (-.0001, 2.02)], .02), back)
            m.region(c.end, Outline([(.10, 1.30), (.70, 1.30), (.68, 1.86), (.10, 1.86)], .05), "back_edge", back); c.treat["back_edge"] = dict(look="frit")
            m.region(c.end, Outline([(.125, 1.325), (.675, 1.325), (.655, 1.835), (.125, 1.835)], .04), "back", back, over=("back_edge", "paint")); c.treat["back"] = dict(look="gloss", deep=.005, wall="rubber")          # blacked out: there is nothing to see in the back
    c.p.box((-.02, -.006, .66), (.004, .006, 2.02), "black", at=(-2.583, 0, 0))
    lamp(c, c.rear, Outline([(.865, .86), (.985, .86), (.985, 1.28), (.865, 1.28)], .02), "tail", lambda q, n: (q[:, 0] < -2.4) , .028, (1, 0, 0), "red_back", "lens_red", lambda at: p.box((-.004, -.035, -.045), (.004, .035, .045), "white", at=at([.925], [.95], .010)[0], mirror=True))
    m.region(c.rear, Outline([(-.2, .1), (1.75, .1), (1.75, .63), (-.2, .63)], .02), "skirt", lambda q, n: q[:, 0] < -1.9); c.treat["skirt"] = dict(look="plastic")
    for z in (.74, 1.94): p.box((-.014, -.03, -.045), (.01, .03, .045), "black", .006, at=c.hit([(-L - .4, .80, z)], (1, 0, 0))[0], mirror=True)
    p.box((-.03, -.022, -.09), (0, .022, .09), "black", .01, at=c.hit([(-L - .4, .10, 1.10)], (1, 0, 0))[0] * [1, -1, 1] + [.004, 0, 0])
    face = lambda q, n: q[:, 0] > 1.8
    lamp(c, c.front, Outline([(.66, .83), (.64, .93), (.92, 1.02), (1.18, 1.10), (1.34, 1.13), (1.30, 1.0), (1.16, .87), (.94, .80)], .03), "f_lamp", face, .075, (-.95, -.30, 0), "gloss", "lens_clear", bulbs_front(c, (.84, 1.05), (.885, .945), .048, .052))
    grille(c, Outline([(-.56, .70), (.56, .70), (.60, .80), (.52, .925), (-.52, .925), (-.60, .80)], .045), bars=4, look="plastic", frame="plastic", bar_h=.016)
    m.region(c.front, Outline([(-.2, .05), (1.75, .05), (1.75, .56), (1.2, .64), (.80, .63), (-.2, .63)], .03), "lip", lambda q, n: q[:, 0] > 2.12 - 0 * q[:, 1]); c.treat["lip"] = dict(look="plastic")
    m.region(c.end, Outline([(-.55, .36), (.55, .36), (.60, .47), (-.60, .47)], .03), "intake", lambda q, n: n[:, 0] > .1, over=("lip",)); c.treat["intake"] = dict(look="mesh", deep=.04, way=(-1, 0, 0), wall="black"); fog(c, .92, .49)
    handle(c, .56, 1.095, "black"); handle(c, .24, 1.095, "black"); mirror(c, 1.36, 1.33, (.13, .20, .30), "plastic"); marker(c, 2.27, .70)
    if b.name == "van": badge(c, .975, True, .05)
    wipers(c, 1.79, ((.70, .04), (-.04, -.68))); plate(c, True, .56); plate(c, False, .52)
    cabin(c, [(.72, False)], .42, 1.52, .72, roof_to=.36); p.box((.34, -.84, .40), (.36, .84, 2.00), "liner"); under(c); wheels(c, "steel")


def ambulance(c):
    """The van with lights and a rear step. Its paint is drawn in livery.py."""
    van(c); p = c.p; p.group = "wheel"                      # stays in the far version
    top = lambda x, y: c.hit([(x, y, 3)], (0, 0, -1))[0]; side = lambda x, z: c.hit([(x, 2, z)], (0, -1, 0))[0]; back = lambda y, z: c.hit([(-4, y, z)], (1, 0, 0))[0]; k = dict(mirror=True)
    # the light bar over the cab: black base on two feet, red ends, a clear middle
    a = top(.55, 0); z = a[2] + .035
    p.box((-.15, -.70, 0), (.15, .70, .035), "black", .012, at=(.55, 0, z)); p.box((-.05, .40, -.09), (.05, .50, .01), "black", at=(.55, 0, z), **k)
    p.box((-.135, .20, .035), (.135, .69, .125), "red_back", .03, at=(.55, 0, z), **k); p.box((-.125, -.19, .035), (.125, .19, .115), "white", .025, at=(.55, 0, z))
    if not c.far:
        p.box((-.142, .195, .034), (.142, .70, .132), "lens_red", .034, at=(.55, 0, z), **k)
        for y in (.29, .45, .61): p.box((.137, -.055, .055), (.146, .055, .105), "chrome", .003, at=(.55, y, z), **k)
    # flashers and work lights high on the sides and the back
    for x, look in ((.10, "red_back"), (-1.00, "white"), (-2.36, "red_back")):
        q = side(x, 1.945); p.box((-.115, -.03, -.048), (.115, .018, .048), "chrome", .010, at=q, **k); p.box((-.098, 0, -.034), (.098, .026, .034), look, .008, at=q, **k)
    q = back(.64, 1.945); p.box((-.018, -.10, -.042), (.03, .10, .042), "chrome", .010, at=q, **k); p.box((-.026, -.084, -.030), (0, .084, .030), "red_back", .008, at=q, **k)
    # flashers in the grille, a step at the back
    q = c.hit([(4, .40, .812)], (-1, 0, 0))[0]; p.box((-.03, -.065, -.026), (.008, .065, .026), "chrome", .006, at=q, **k); p.box((0, -.054, -.018), (.014, .054, .018), "red_back", .004, at=q, **k)
    p.box((-2.79, -.80, .345), (-2.52, .80, .42), "black", .01); p.box((-2.78, -.77, .42), (-2.63, .76, .426), "steel"); p.box((-2.70, .50, .30), (-2.40, .56, .38), "black", **k)
    p.group = "fixed"
    if not c.far:
        for x, y, h in ((-.6, .35, .42), (-1.9, -.3, .16)): a = top(x, y); p.tube([a, a + [0, 0, .03]], .022, "black", 8); p.tube([a + [0, 0, .03], a + [-.05 * h, 0, h]], [.006, .003], "black", 5)
        a = top(-1.1, 0); p.box((-.22, -.20, -.02), (.22, .20, .07), "white", .025, at=a)          # the vent


def build(name, h=.021, far=False, out_dir=None):
    t = time.time(); b = getattr(kinds, name)(); c = Car(b, h, far); globals()[name](c); shade(c); c.finish(); out = {}
    if out_dir: livery.make(out_dir, name, b, [o.c for flat, o in c.m.lines if flat is c.side])
    for mat, l in c.p.of.items():
        if mat.startswith("paint"): l = [livery.place(name, b, *q) for q in l]
        o = 0; V, N, U, F = [], [], [], []
        for v, n, u, f in l: V.append(v); N.append(n); U.append(u); F.append(f + o); o += len(v)
        out.update({mat + "_v": np.concatenate(V), mat + "_n": np.concatenate(N), mat + "_u": np.concatenate(U), mat + "_f": np.concatenate(F)})
    print(name, "far" if far else "", {k[:-2]: len(v) for k, v in out.items() if k.endswith("_f")}, round(time.time() - t, 1), "s", flush=True); return out


if __name__ == "__main__":
    for k in sys.argv[2:]: os.makedirs(sys.argv[1], exist_ok=True); np.savez(f"{sys.argv[1]}/{k}.npz", **build(k, out_dir=sys.argv[1])); np.savez(f"{sys.argv[1]}/{k}_plain.npz", **build(k, .045, True))
