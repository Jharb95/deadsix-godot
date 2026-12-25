"""Builds the parked vehicles.   python3 tools/vehicles/build.py <folder> [kind ...]
Writes <kind>.npz (one set of triangles per material); pack.py turns those into the game's files, draw.py takes pictures."""
import math, os, sys, time
import numpy as np
from scipy.interpolate import LinearNDInterpolator, NearestNDInterpolator
from shape import Mesh, Outline, curve, step
from parts import Parts, seat, turn_y, turn_z, unit, wheel
import kinds

SIDE = lambda m, n: n[:, 1] > .30
UP = lambda m, n: n[:, 2] > .55


class Car:
    def __init__(s, b, h=.014, far=False):
        s.b = b; s.p = Parts(); s.p.far = s.far = far; s.m = Mesh(b, ((-b.L - .06, b.L + .06), (-.03, b.w + .08), (.08, b.H + .06)), h); s.treat = {}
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
                    a, b = m.v[e[:, 0]], m.v[e[:, 1]]; na, nb = m.normals(a), m.normals(b); oa, ob = (-na * deep, -nb * deep) if way is None else (np.asarray(way) * deep,) * 2
                    wn = unit(np.cross(b - a, oa)); u, k = np.unique(e, return_inverse=True); k = k.reshape(-1, 2); nn = np.zeros((len(u), 3))
                    for q in (0, 1): np.add.at(nn, k[:, q], wn)
                    top = m.v[u]; bot = top + (-m.normals(top) * deep if way is None else np.asarray(way, float) * deep); L = len(u); F = np.concatenate([np.stack([k[:, 0], k[:, 1], k[:, 1] + L], 1), np.stack([k[:, 0], k[:, 1] + L, k[:, 0] + L], 1)])
                    p.add(np.concatenate([top, bot]), F[:, ::-1], np.tile(-unit(nn), (2, 1)), look=how.get("wall", look), mirror=True)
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
        n = f"pane{i}"; m.region(c.side, Outline(q, r=.03), n, side, over=("trim",)); c.treat[n] = dict(look=tint if i == 0 else rear_tint, deep=.009, wall="rubber")
    for name, (q0, q1, v), look in (("screen", screen, tint), ("back", back, rear_tint)):
        if q0 is None: continue
        w = (lambda mid, n: (n[:, 0] > .08) & (mid[:, 2] > b.belt - .1)) if name == "screen" else (lambda mid, n: (n[:, 0] < -.08) & (mid[:, 2] > b.belt - .1))
        m.region(c.glassy, Outline([(q0, v), (q1, v), (q1, 3), (q0, 3)], .06), name + "_edge", w); c.treat[name + "_edge"] = dict(look="frit")
        d = .045 if name == "screen" else .035; m.region(c.glassy, Outline([(q0 + d * 1.2, v + d), (q1 - d, v + d), (q1 - d, 3), (q0 + d * 1.2, 3)], .05), name, w, over=(name + "_edge",)); c.treat[name] = dict(look=look, deep=.0045)


def arches(c, r, lip=.03):
    """Opens the wheel arches and lines them."""
    b = c.b
    for a in b.axles:
        t = np.linspace(-.25, math.pi + .25, 60); o = Outline(np.stack([a + r * np.cos(t), b.wheel + .015 + r * np.sin(t)], 1).tolist() + [(a - r * .97, -.2), (a + r * .97, -.2)], 0)
        c.m.region(c.side, o, "arch", lambda m, n: m[:, 1] > b.w - .30); 
    c.treat["arch"] = dict(deep=lip, way=(0, -1, 0), bare=True, look="paint", wall=b.arch_look)
    for a in b.axles:                          # the liner: a dark half drum
        t = np.linspace(-.30, math.pi + .30, 25); y1 = float(b.side(np.array([a]), np.array([.7]))[0]) - lip * .7; y0 = b.w - .40; R = r + .012
        ring = lambda y, q: [(a + q * math.cos(k), y, b.wheel + .015 + q * math.sin(k)) for k in t]
        G = np.array([ring(y1, R), ring(y0, R), [(a + .02 * math.cos(k), y0, b.wheel + .1) for k in t]]); c.p.grid(G, "under", mirror=True, flip=True)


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
    f = f[(m.normals(m.v[f].mean(1))[:, 2] > -.5)]; u, i = np.unique(f, return_inverse=True); v = m.v[u]; n = m.normals(v); above = v[:, 2] > b.belt; q = v - n * np.where(above, .022, .055)[:, None]
    i = i.reshape(-1, 3); hi = above[i].all(1); p.group = "lining"; p.add(q, i[hi][:, ::-1], -n, look="liner", mirror=True); p.add(q, i[~hi][:, ::-1], -n, look="dash", mirror=True); p.group = "fixed"
    wi = float(b.w) - .09; p.box((dash_x, -wi, floor - .02), (roof_to or -b.L + .35, wi, floor), "liner")
    y = np.linspace(0, float(b.cab_side(np.array([dash_x]), np.array([b.belt]))[0]) - .03, 7); pr = [(.34, -.02), (.10, .010), (-.02, -.005), (-.09, -.05), (-.10, -.13), (-.03, -.26), (.03, -.45)]
    p.grid([[(dash_x + dx - .12 * (q / .8) ** 2, q, b.belt - .02 + dz) for dx, dz in pr] for q in y], "dash", mirror=True)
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
    p = c.p; b = c.b; y = float(b.cab_side(np.array([x]), np.array([z]))[0]); d, w, h = size; o = np.array([x, y + .022 + w / 2, z + h * .42]); G = []
    for t in np.linspace(0, 1, 6):                                     # front (nose) to back (opening)
        k = math.sin(math.pi / 2 * min(1, t * 1.25)) ** .75 if t < .8 else 1 - .02 * (t - .8) / .2; ring = []
        for a in np.linspace(0, 2 * math.pi, 17):
            ca, sa = math.cos(a), math.sin(a); e = 2 / 3.2; yy = math.copysign(abs(ca) ** e, ca); zz = math.copysign(abs(sa) ** e, sa)
            ring.append(o + np.array([d * (.5 - t) - .035 * (yy + 1) * .5, yy * w / 2 * k, zz * h / 2 * k * (1 - .10 * yy)]))
        G.append(ring)
    p.grid(G, look, mirror=True); back = np.array(G[-1]); mid = back.mean(0); r2 = mid + (back - mid) * .90; r3 = r2 + [.012, 0, 0]
    p.grid([back, r2], "black", mirror=True); p.grid([r2, r3, np.repeat([mid + [.012, 0, 0]], 17, 0)], "chrome", mirror=True)
    p.box((-.045, -.075, -.02), (.03, .055, .014), "black", .012, at=(x - .005, y + .02, z + .004), mirror=True)


def handle(c, x, z, look="paint", length=.20):
    """A pull handle over a scooped hollow."""
    o = Outline([(x - .062, z - .034), (x + .062, z - .034), (x + .062, z + .024), (x - .062, z + .024)], .028); c.m.region(c.side, o, "handle", SIDE); c.treat["handle"] = dict(look="paint" if look != "black" else "black", deep=.022, wall="paint" if look != "black" else "black")
    xs = np.linspace(-.5, .5, 11) * length + x; q = c.hit(np.stack([xs, xs * 0 + 2, np.full(11, z) + .004 * np.cos(np.linspace(-1.5, 1.5, 11))], 1), (0, -1, 0)); n = c.m.normals(q); G = []
    for i, (a, b_) in enumerate(zip(q, n)):
        t = i / 10 * 2 - 1; up = .5 * (1 - abs(t) ** 6) ; hgt = .015 * (1 - .35 * abs(t) ** 4); d = np.cross([1, 0, 0], b_); d = d / np.linalg.norm(d); ring = []
        for k in np.linspace(0, 2 * math.pi, 9): ring.append(a + b_ * (.026 * up + .012 + .009 * math.sin(k)) + d * math.cos(k) * hgt)
        G.append(ring)
    c.p.grid(G, look, mirror=True, flip=True)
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
    from parts import tile
    o, w = tile("plate"); h = np.array([(.153, -.076), (-.153, -.076), (-.153, .076), (.153, .076)]); v = [(x.mean() + s * .009 + math.tan(t) * b, a * s, z + b) for a, b in h]
    uv = [o + w * np.array([.02 + .96 * (0 if i in (1, 2) else 1), .02 + .96 * (1 if i < 2 else 0)]) for i in range(4)]
    c.p.add(v, [(0, 2, 1), (0, 3, 2)] if s > 0 else [(0, 2, 1), (0, 3, 2)], look="plate", uv=uv)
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


def bumper_corner(c, z, x_from, front): pass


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
            o = at([u], [zz], d)[0]; ax = np.array([1, .05, 0]); c.p.lathe([(r * 1.25, -.02), (r * 1.22, .012), (r * 1.02, .012), (r, 0)], o, ax, "chrome", 14, True, mirror=True); c.p.lathe([(r * (1 - k * k) ** .5 if k < 1 else 0, .022 * k) for k in np.linspace(0, 1, 4)], o, ax, "bowl", 14, True, mirror=True)
        if strip: u, zz = np.array(strip).T; t = np.linspace(0, 1, 16); i = np.linspace(0, 1, len(u)); uu, vv = np.interp(t, i, u), np.interp(t, i, zz); q = at(uu, vv, .022); c.rod(q, np.tile([.9, .3, .2], (16, 1)) / .97, .013, .008, "led")
    return inside


def sedan(c):
    b = c.b; m = c.m
    windows(c, [[(.70, 1.015), (.38, 1.205), (.13, 1.335), (-.18, 1.385), (-.15, 1.035)], [(-.27, 1.388), (-.60, 1.375), (-.88, 1.32), (-1.00, 1.105), (-.98, 1.065), (-.24, 1.038)], [(-.935, 1.30), (-1.12, 1.235), (-1.36, 1.115), (-1.06, 1.085)]], (.985, .27, .070), (-1.80, -1.00, .080))
    arches(c, b.arch_r)
    doors = [Outline([(.93, .93), (.90, .60), (.91, .285), (-.20, .285), (-.215, 1.42), (.08, 1.405), (.40, 1.255), (.80, 1.03)], .035), Outline([(-.215, 1.44), (-.20, .285), (-.90, .285), (-.99, .52), (-1.13, .70), (-1.20, .90), (-1.12, 1.08), (-.92, 1.385), (-.62, 1.425)], .035)]
    for d in doors: m.gap(c.side, d, SIDE)
    m.gap(c.side, Outline([(-1.50, .84), (-1.68, .84), (-1.68, .97), (-1.50, .97)], .03), SIDE, .0035)
    hood = [(1.115 - .20 * abs(y / .72) ** 2.4, y) for y in np.linspace(-.76, .76, 21)] + [(2.235 - .30 * abs(y / .74) ** 2.6, y) for y in np.linspace(.70, -.70, 21)]
    m.gap(c.top, Outline(hood, .03), lambda q, n: (n[:, 2] > .3) & (q[:, 0] > .8))
    m.region(c.top, Outline([(1.098 - .20 * abs(y / .72) ** 2.4, y) for y in np.linspace(-.72, .72, 21)] + [(.955 - .30 * abs(y / .72) ** 2.4, y) for y in np.linspace(.72, -.72, 21)], .02), "cowl", lambda q, n: (n[:, 2] > .3) & (q[:, 0] > .6) & (q[:, 2] < 1.06) & (np.abs(q[:, 1]) < .665)); c.treat["cowl"] = dict(look="black", deep=.012)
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
    q = c.on(c.front, [.86], [.352], lambda v: v[:, 0] > 0)[0]; c.p.lathe([(.034, -.02), (.034, .004), (.028, .004), (.027, -.006), (0, -.002)], q + [-.018, -.004, 0], (1, .35, 0), "chrome", 16, True, mirror=True)
    c.strip(c.front, [(.78 + .4 * t, .318 + .035 * t) for t in np.linspace(0, 1, 9)], .012, .006, "chrome", .001, lambda v: v[:, 0] > 0)
    m.region(c.front, Outline([(-.2, .05), (1.25, .05), (1.25, .235), (-.2, .235)], 0), "lip", face); c.treat["lip"] = dict(look="plastic")
    m.gap(c.front, Outline([(-.2, .765), (.60, .765), (1.45, .905), (1.50, .74), (1.60, .60), (1.60, 0), (-.2, 0)], .01), lambda q, n: (q[:, 0] > 1.5) & (q[:, 2] < .74) & (n[:, 2] < .8))
    m.region(c.side, Outline([(-1.05, .0), (1.10, .0), (1.10, .238), (-1.05, .238)], 0), "sill", lambda q, n: q[:, 1] > .5); c.treat["sill"] = dict(look="plastic")
    for x in (-.03, -1.00): handle(c, x, .875)
    mirror(c, .66, .985); wipers(c, .985); plate(c, False, .765); plate(c, True, .50)
    fin(c, -1.0)
    cabin(c, [(.02, False), (-.88, True)], .30, .72, .42, roof_to=-1.75); c.p.box((-1.95, -.70, .93), (-1.15, .70, .95), "liner"); under(c); wheels(c, "ten")


def build(name, h=.021, far=False):
    t = time.time(); b = getattr(kinds, name)(); c = Car(b, h, far); globals()[b.name](c) if name not in globals() else globals()[name](c); c.finish(); out = {}
    for mat, l in c.p.of.items():
        o = 0; V, N, U, F = [], [], [], []
        for v, n, u, f in l: V.append(v); N.append(n); U.append(u); F.append(f + o); o += len(v)
        out.update({mat + "_v": np.concatenate(V), mat + "_n": np.concatenate(N), mat + "_u": np.concatenate(U), mat + "_f": np.concatenate(F)})
    print(name, "far" if far else "", {k[:-2]: len(v) for k, v in out.items() if k.endswith("_f")}, round(time.time() - t, 1), "s", flush=True); return out


if __name__ == "__main__":
    for k in sys.argv[2:]: os.makedirs(sys.argv[1], exist_ok=True); np.savez(f"{sys.argv[1]}/{k}.npz", **build(k)); np.savez(f"{sys.argv[1]}/{k}_plain.npz", **build(k, .045, True))
