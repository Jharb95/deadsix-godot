"""Builds the cars you can own.   python3 tools/cars/build.py <folder> [falke hoshi kaze]
Writes <kind>.npz and <kind>_plain.npz: triangles sorted by the part they move with, by material and by how pack.py may simplify them.
What is on the body was traced in Muzz's pictures: t.side(...), t.round(...) and so on take spots of those (see traced.py)."""
import copy, importlib.util, math, os, sys, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(1, HERE + "/../vehicles")
import kinds, parts, finer
from traced import Trace
from shape import Mesh, Outline, step
from shapely.geometry import LineString, Polygon, box as rect
from shapely.ops import unary_union
own = {k: sys.modules.get(k) for k in ("kinds", "parts")}; sys.modules["parts"] = parts.V; sys.modules["kinds"] = __import__("kinds_of_vehicles")
_s = importlib.util.spec_from_file_location("build_vehicles", HERE + "/../vehicles/build.py"); B = sys.modules["build_vehicles"] = importlib.util.module_from_spec(_s); _s.loader.exec_module(B); sys.modules.update(own)
from parts import Parts, rbox, seat, solid, tilt, turn_y, turn_z, unit, wheel
from looks import PANEL
SIDE, UP = B.SIDE, B.UP


class Car(B.Car):
    def __init__(s, b, h, far):
        super().__init__(b, h, far); s.m.normals = lambda p=None: (lambda g: g / np.linalg.norm(g, axis=1, keepdims=True))(s.m.grad(s.m.v if p is None else p, .007)); s.nodes = {}; s.doors = []; s.to("Body")
    def to(s, node):
        """Pieces made from now on belong to this part of the car."""
        if node not in s.nodes: s.nodes[node] = Parts(); s.nodes[node].far = s.far; s.nodes[node].single = node != "Body"
        s.p = s.nodes[node]; return s.p
    def inner(s, v):
        """The spot of the lining behind a spot of the skin."""
        n = s.m.normals(v); low = step((s.b.belt + .035 - v[:, 2]) / .07)[:, None]; flat_ = step((s.b.belt + .09 - v[:, 2]) / .06)[:, None]; n = np.where(v[:, 1:2] > .3, unit(n * (1 - flat_) + np.array([0, 1., 0]) * flat_), n); return v - n * .026 * (1 - low) - np.array([0, .072, 0]) * low
    def finish(s, floor, front, back):
        """Skin, lining and door frames, sorted into the parts. Between floor and front/back (x) there is a cabin."""
        m = s.m; W = .0065
        for _, o in s.doors:
            for d in (W / 2, -W / 2): m.cut(lambda v: o(*s.side(v)) - d)
        if not s.far: m.cut(lambda v: v[:, 2] - (s.b.belt - .005))
        c = m.mid(); n = m.normals(c); part = np.full(len(m.f), -1); seam = np.zeros(len(m.f), bool); on = (c[:, 1] > .35) & (n[:, 1] > .12)
        for i, (_, o) in enumerate(s.doors): d = o(*s.side(c)); part[on & (d < -W / 2)] = i; seam |= on & (np.abs(d) < W / 2) & (part < 0)
        if s.far: seam[:] = False; part[:] = -1
        glass = m.is_(*[k for k in m.names if k.startswith("pane") or k in ("screen", "back")]); inside = (c[:, 2] > floor + .02) & (c[:, 0] < front) & (c[:, 0] > back) & (n[:, 2] > -.5) & ~glass & ~m.is_("arch")
        for i, name in enumerate(["Body"] + [d[0] for d in s.doors]):
            ok = (part == i - 1) & ~seam
            if not ok.any(): continue
            s.to(name); s.m = q = copy.copy(m); q.f, q.lab = m.f[ok], m.lab[ok]; super().finish(); p = s.p
            if s.far: continue
            f = m.f[ok & inside]; u, k = np.unique(f, return_inverse=True); v = m.v[u]; w = s.inner(v); k = k.reshape(-1, 3); high = (v[k].mean(1)[:, 2] > s.b.belt - .005); p.group = "lining"
            for sel, look in ((high, "sky"), (~high, "grain")): p.add(w, k[sel][:, ::-1], -m.normals(v), look=look, mirror=True)
            # the frame between skin and lining, all around the door
            f = m.f[ok]; e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]); have = set(map(tuple, e.tolist())); e = np.array([g for g in e.tolist() if (g[1], g[0]) not in have]); d = np.min([np.abs(np.abs(o(*s.side(m.v))) - W / 2) for _, o in s.doors], 0) < 4e-4; d &= m.v[:, 1] > .3; e = e[d[e].all(1)]
            u, k = np.unique(e, return_inverse=True); k = k.reshape(-1, 2); a = m.v[u]; z = s.inner(a); L = len(u); F = np.concatenate([np.stack([k[:, 0], k[:, 1], k[:, 1] + L], 1), np.stack([k[:, 0], k[:, 1] + L, k[:, 0] + L], 1)]); nn = np.zeros((L, 3)); wn = np.cross(a[k[:, 1]] - a[k[:, 0]], z[k[:, 0]] - a[k[:, 0]])
            for g in (0, 1): np.add.at(nn, k[:, g], wn)
            p.group = "frame"; p.add(np.concatenate([a, z]), F, np.tile(unit(nn), (2, 1)), look="paint", mirror=True); p.group = "fixed"
        s.m = m
        if not s.far: v, n, f = (lambda f: (lambda u, k: (m.v[u], m.normals(m.v[u]), k.reshape(-1, 3)))(*np.unique(f, return_inverse=True)))(m.f[seam]); s.to("Body"); s.p.group = "frame"; s.p.add(v - n * .020, f, n, look="rubber", mirror=True); s.p.group = "fixed"          # the seal you see in the gap


def arches(c, r, lip=.022):
    """Opens the wheel arches and lines them, following the body's edge."""
    b = c.b; T = np.linspace(-.25, math.pi + .25, 60)
    for a in b.axles: c.m.region(c.side, Outline(np.stack([a + r * np.cos(T), b.wheel + .015 + r * np.sin(T)], 1).tolist() + [(a - r * .97, -.2), (a + r * .97, -.2)], 0), "arch", lambda m, n: m[:, 1] > b.w - .30)
    c.treat["arch"] = dict(deep=lip, way=(0, -1, 0), bare=True, look="paint", wall="paint"); was = c.p.group
    for a in b.axles:
        t = np.linspace(-.30, math.pi + .30, 11 if c.far else 31); R = r + .010; x, z = a + R * np.cos(t), b.wheel + .015 + R * np.sin(t); y1 = c.hit(np.stack([x, x * 0 + 2, np.maximum(z, b.low + .07)], 1), (0, -1, 0))[:, 1] - lip * .8; y0 = b.w - .40
        c.p.group = "big"; c.p.grid(np.stack([np.stack([x, y1, z], 1), np.stack([x, np.full_like(x, y0), z], 1), np.stack([a + .02 * np.cos(t), np.full_like(x, y0), np.full_like(x, b.wheel + .1)], 1)]), "under", mirror=True)
    c.p.group = was


def within(c, x, z, gap=.04):
    """How far out you can go at this place inside the body."""
    y = np.linspace(0, c.b.w, 200); f = c.b(np.full(200, x), y, np.full(200, z)); ok = f < -gap; return float(y[ok].max()) if ok.any() else 0.


def outline(poly):
    o = Outline.__new__(Outline); o.set(poly); return o


def windows(c, *a, **k):
    """The vehicles' own, but the side windows may start a little under the belt line, where the pictures have them."""
    was = c.b.belt; c.b.belt = was - .06; B.windows(c, *a, **k); c.b.belt = was


def door(c, name, low, pane, grow, cut=None, r=.03):
    """low: its outline under the windows; pane: its window; cut: it ends at this line (two spots), toward the front of it (or, with a third entry, the rear)."""
    p = unary_union([Polygon(low).buffer(0), Polygon(pane).buffer(grow, 16)])
    if cut: (x0, z0), (x1, z1), sg = cut; k = (x1 - x0) / (z1 - z0); a, e = x0 + (-1 - z0) * k, x0 + (3 - z0) * k; p = p.intersection(Polygon([(a, -1), (e, 3), (e + sg * 9, 3), (a + sg * 9, -1)]))
    c.panes = {**getattr(c, "panes", {}), name: pane}; p = p.buffer(r, 16).buffer(-2 * r, 16).buffer(r, 16); c.doors.append((name, outline(p))); c.m.lines.append((c.side, c.doors[-1][1]))
    x = max(q[0] for q in low) - .012; z = c.b.belt - .3; c.pivot[name] = ((x, float(c.b.side(np.array([x]), np.array([z]))[0]) - .035, z), None)          # the hinges, at its front edge


def flat(pts, y): return [(x, y, z) for x, z in pts]


def slab(p, pts, y0, y1, look, r=.0, mirror=True, bend=None):
    """A flat piece cut out of a board: its outline in x, z, between two y."""
    c = Outline(pts, r).c if r else np.array(pts, float); n = len(c); F = lambda y: np.stack([c[:, 0], np.full(n, y) if bend is None else y + bend(c), c[:, 1]], 1); G = np.stack([np.concatenate([F(y0), F(y0)[:1]]), np.concatenate([F(y1), F(y1)[:1]])], 1); p.grid(G, look, mirror=mirror)
    from mapbox_earcut import triangulate_float64 as cut
    t = cut(c, np.array([n], np.uint32)).reshape(-1, 3).astype(int)
    for y, s in ((y0, 1), (y1, -1)): v = F(y); nn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])[:, 1].sum(); want = -1 if (y == min(y0, y1)) else 1; p.add(v, t if nn * want > 0 else t[:, ::-1], np.tile([0, want, 0.], (n, 1)), look=look, mirror=mirror)


def lens(c, u, z, r, rim="chrome", bowl="bowl", front=True, depth=.03, glass="lens_clear", off=0., axis=None):
    """A round lamp: a ring, a bowl, a bulb and a domed glass. u, z: where on the body it sits (y and height)."""
    s = 1 if front else -1; q = c.hit([(s * (c.b.L + .5), u, z)], (-s, 0, 0))[0] + [s * off, 0, 0]; ax = np.array([s, 0, 0.]) if axis is None else np.array(axis, float); k = dict(mirror=True, n=32)
    if c.far: c.p.group = "big"; c.p.lathe([(r, 0), (0, .004)], q, ax, "chrome" if front else "red_back", 12, mirror=True); c.p.group = "fixed"; return q
    c.p.lathe([(r * 1.08, -depth), (r * 1.08, 0), (r * 1.02, .005), (r * .97, 0)], q, ax, rim, **k); c.p.lathe([(r * .97, 0)] + [(r * .97 * math.cos(t), -depth * math.sin(t)) for t in np.linspace(.3, math.pi / 2, 6)], q, ax, bowl, **k)
    if bowl == "bowl": c.p.lathe([(r * .16, -depth), (r * .16, -depth * .3), (0, -depth * .2)], q, ax, "chrome", mirror=True, n=12)
    c.p.lathe([(r * .98 * math.cos(t), r * .16 * math.sin(t)) for t in np.linspace(0, math.pi / 2, 6)], q, ax, glass, **k); return q


def piece(c, flat_, pts, name, look, where, r=.012, **how):
    """A patch of the body with another look, or set back (deep)."""
    c.m.region(flat_, Outline(pts, r), name, where, over=how.pop("over", ("paint",))); c.treat[name] = dict(look=look, **how)


def sheet(p, name, at, turn, w, h):
    """A part of the picture with the instruments on a plate: at its middle, facing back (-x) before turning."""
    u, v, a, b = PANEL[name]; P = np.array([(0, w / 2, -h / 2), (0, -w / 2, -h / 2), (0, -w / 2, h / 2), (0, w / 2, h / 2)]) @ np.asarray(turn).T + at; n = np.tile(np.asarray(turn) @ [-1., 0, 0], (4, 1)); e = .002
    p.add(P, [(0, 2, 1), (0, 3, 2)], n, look="black", uv=[(u + e, v + b - e), (u + a - e, v + b - e), (u + a - e, v + e), (u + e, v + e)], mat="panel")


def splitter(c, z0, z1, out, back, look="black", hits=.17):
    """A flat lip under the nose, following it."""
    ys = np.linspace(0, c.b.w - .015, 26); q = c.hit(np.stack([ys * 0 + c.b.L + .6, ys, ys * 0 + hits], 1), (-1, 0, 0)); q = q[q[:, 0] > back]; d = np.gradient(q[:, :2], axis=0); n = unit(np.stack([-d[:, 1], d[:, 0]], 1)); n = np.where((n[:, :1] < 0), -n, n); e = np.concatenate([q[:, :2] + n * out, [[back, c.b.w + out * .5]]]); i = np.concatenate([q[:, :2] - n * .12, [[back, c.b.w - .14]]]); L = np.ones(len(e)); P = lambda a, z: np.stack([a[:, 0], a[:, 1], L * z], 1); m = (z0 + z1) / 2
    c.p.group = "big"; c.p.grid(np.stack([P(i, z1), P(e - .004, z1), P(e, m), P(e - .004, z0), P(i, z0)], 1), look, mirror=True, flip=True); c.p.group = "fixed"


def mirror(c, x, z, size, look, foot=(.05, .09)):
    """Goes with the front door."""
    was = c.p; c.to("Door_FL"); c.p.single = True; B.mirror(c, x, z, size, look); c.p = was


def cabin(c, i, floor, dash, eye, seats, cloth_seat, rear, wheel_r=.185, stalk=(-.36,), lift=0.):
    """Everything inside. i: which instruments; dash: x of the dashboard's edge; eye: the driver's; seats: x, height; rear: x and height of the rear seat."""
    b = c.b; y0 = eye[1]
    if c.far: return
    p = c.to("Body"); top = b.belt + .005 + lift; keep = lambda f, X, Y, Z, d=.034: np.maximum(f, b(X, np.abs(Y), Z) + d); wide = lambda X, Z: b.side(X, Z) - .082
    # dashboard: a long soft body with a hood over the instruments, a slimmer lower part and the middle console growing out of it
    def field(X, Y, Z):
        A = np.abs(Y); f = rbox(X, A, Z, (dash + .27, 0, top - .075), (.285, 1.0, .070), .045); g = rbox(X, A, Z, (dash + .27, 0, top - .22), (.215, 1.0, .20), .06); h = np.maximum(.035 - np.abs(f - g), 0); f = np.minimum(f, g) - h * h / .14
        g = rbox(X, Y, Z, (dash + .085, y0, top + .015), (.130, .185, .070), .045); h = np.maximum(.05 - np.abs(f - g), 0); f = np.minimum(f, g) - h * h / .2
        g = rbox(X, Y, Z, (dash - .05, y0, top - .010), (.105, .160, .062), .030); f = np.maximum(f, -g)                                    # the hollow the instruments sit in
        a, e = tilt(X, Z, dash + .10, top - .22, .10); g = rbox(a, A, e, (.02, 0, 0), (.115, .148, .215), .03); h = np.maximum(.03 - np.abs(f - g), 0); f = np.minimum(f, g) - h * h / .12
        g = rbox(X, Y, Z, (dash - .02, -y0, top - .105), (.048, .22, .004), .003); f = np.maximum(f, -g)                                  # seams of the glovebox
        g = rbox(X, Y, Z, (dash + .02, -y0, top - .285), (.06, .19, .0035), .003); f = np.maximum(f, -g)
        return keep(np.maximum(f, A - wide(X, Z)), X, Y, Z)
    solid(p, field, ((dash - .09, dash + .60), (-b.w, b.w), (floor + .1, top + .12)), "grain", .0135)
    def face(z, y=0.):
        """Where the dashboard starts at this height, seen from the seats."""
        x = np.linspace(dash - .2, dash + .5, 700); f = field(x, np.full(700, y), np.full(700, z)); return x[np.argmax(f < 0)]
    sheet(p, f"cluster{i}", (dash + .040, y0, top - .010), turn_y(-.12), .305, .112)
    a, e = .262, .352; z = top - .205; hi, mid, lo = (face(q) for q in (z + e * .47, z, z - e * .47)); T = turn_y(math.atan2(hi - lo, e * .94)); o = np.array([min((hi + lo) / 2, mid) - .004, 0, z]); sheet(p, f"stack{i}", o, T, a, e)
    c.gauge = finer.gauge(sys.modules[__name__]); c.rear_z = rear[1]; finer.dash_bits(sys.modules[__name__], c, i, floor, dash, top, y0, face, o, T, a, e, rear)
    for sg in (1, -1):                                                              # an air vent at each end
        o2 = np.array([dash - .004, sg * .60, top - .062]); p.box((-.012, -.062, -.032), (.02, .062, .032), "black", .008, at=o2)
        for z in np.linspace(-.022, .022, 5): p.box((-.016, -.054, -.0025), (-.004, .054, .0025), "plastic", at=o2 + [0, 0, z])
    # floor, tunnel, console, lever, handbrake, pedals
    X0, X1 = rear[0] - .10, dash + .42; w = b.w - .115; xs = np.linspace(X0, X1, 9); ys = [0, .10, .135, .16, .30, w - .02, w]; zs = [.17, .165, .13, 0, -.005, 0, .10]
    p.grid([[(x, y, floor + z * (1 if y < .2 else 1)) for y, z in zip(ys, zs)] for x in xs], "carpet", mirror=True, flip=True); p.grid([[(X1 - .10 - .02 * k, y, floor + .01 + .12 * k) for k in range(5)] for y in np.linspace(-w, w, 5)], "carpet")
    def tunnel(X, Y, Z):
        A = np.abs(Y); f = rbox(X, A, Z, ((dash - .42 + dash + .06) / 2, 0, floor + .16), (.245, .105, .115), .025); g = rbox(X, A, Z, (dash - .62, 0, floor + .20), (.20, .085, .125), .03); f = np.minimum(f, g); g = rbox(X, A, Z, (dash - .23, 0, floor + .29), (.085, .062, .025), .02); f = np.maximum(f, -g)
        g = rbox(X, A, Z, (dash - .39, 0, floor + .30), (.045, .045, .06), .03); return np.maximum(f, -g)
    solid(p, tunnel, ((dash - .84, dash + .10), (-.13, .13), (floor + .06, floor + .35)), "grain", .011)
    g = np.array([dash - .23, 0, floor + .262]); p.lathe([(.060, 0), (.052, .018), (.046, .020), (.036, .045), (.030, .048), (.018, .085), (.010, .095)], g, (-.06, 0, 1), "grain", 24); p.tube([g + [-.005, 0, .08], g + [-.012, 0, .155]], .0055, "chrome", 10); p.lathe([(.008, .15), (.019, .158), (.025, .175), (.024, .192), (.015, .205), (0, .208)], g + [-.002, 0, 0], (-.06, 0, 1), "black", 20)
    h = np.array([dash - .56, -.0, floor + .33]); p.tube([h + [-.10, .045, -.03], h + [.06, .045, .055], h + [.145, .045, .075]], [.010, .012, .015], "black", 12); p.lathe([(.009, 0), (.008, .010), (0, .012)], h + [.145, .045, .075], (.95, 0, .2), "chrome", 12)
    for y, ww in ((y0 + .115, .030), (y0 - .015, .036), (y0 - .125, .024)): q = np.array([dash + .20, y, floor + .15]); p.box((-.006, -ww, -.030), (.006, ww, .030), "rubber", .004, turn=turn_y(.45), at=q); p.tube([q, q + [.05, 0, .10], q + [.045, 0, .24]], .006, "steel", 6)
    # seats
    for sg in (1, -1): seat(p, seats[0], sg * y0, seats[1], cloth_seat)
    finer.belts(sys.modules[__name__], c, seats, y0, rear[0]); xr, zr = rear; hw = b.w - .20
    def bench(X, Y, Z):
        A = np.abs(Y); a, e = tilt(X, Z, 0, 0, .10); f = rbox(a, A, e, (.05, 0, -.10), (.25, hw, .10), .05); a, e = tilt(X, Z, -.20, 0, -.42); g = rbox(a, A, e, (-.02, 0, .24), (.07, hw, .30), .05); h = np.maximum(.03 - np.abs(f - g), 0); f = np.minimum(f, g) - h * h / .12
        for y in (.0,): f = f + .010 * np.exp(-((A - y) / .014) ** 2)
        f = f + .007 * np.exp(-((A - .30) / .012) ** 2) - .012 * np.exp(-((A - .31) / .16) ** 4) * 0; return keep(np.maximum(f, A - (b.w - .16 - .10 * step((.12 - Z) / .1))), X + xr, Y, Z + zr, .055)
    solid(p, bench, ((-.62, .34), (-b.w, b.w), (-.22, .62)), lambda m: [((np.abs(m[:, 1]) < .53) & (np.abs(m[:, 1]) > .08), "cloth"), ((np.abs(m[:, 1]) >= .53) | (np.abs(m[:, 1]) <= .08), "grain")], .016, at=(xr, 0, zr), lines=(.08, .53))
    # the shelf behind it, up to the rear window; and a wall that closes the trunk off
    z = b.belt - .02; xs = np.linspace(xr - .85, xr - .30, 5); p.grid([[(x, y, z) for y in np.linspace(0, within(c, x, z), 5)] for x in xs], "carpet", mirror=True, flip=True); p.grid([[(xr - .30, sg * within(c, xr - .30, q, .05), q) for q in np.linspace(floor, z, 8)] for sg in (-1, 1)], "carpet")
    # mirror, sun visors, light
    q = c.hit([(dash - .06, 0, b.H + .3)], (0, 0, -1))[0]; p.box((-.014, -.118, -.032), (.012, .118, .032), "black", .012, at=q - [.055, 0, .105]); sheet_mirror = q - [.0705, 0, .105]; p.box((-.001, -.108, -.025), (.001, .108, .025), "chrome", at=sheet_mirror); p.tube([q - [.045, 0, .10], q - [.02, 0, .035]], .007, "black", 6)
    for sg in (1, -1): q = c.hit([(dash - .19, sg * .36, b.H + .3)], (0, 0, -1))[0]; p.box((-.060, -.145, -.006), (.060, .145, .006), "sky", .005, turn=turn_y(.30 if b.H > 1.3 else .20), at=q - [0, 0, .046])
    # the column with its two stalks; and the steering wheel, a part of its own that turns around z
    tilted = .40; o = np.array([dash - .175, y0, top - .060]); T = turn_y(tilted); ax = T @ [1., 0, 0]; c.pivot["Steering"] = (o, ax)
    p.tube([o + ax * .055, o + ax * .24], [.036, .040], "black", 16); p.lathe([(.036, 0), (0, 0)], o + ax * .055, -ax, "black", 16)
    for sg, up in ((1, .02), (-1, .02)): a = o + ax * .075; p.tube([a + [0, sg * .03, 0], a + [-.012, sg * .10, up], a + [-.020, sg * .165, up * 1.8]], [.006, .0065, .009], "black", 8)
    s = c.to("Steering"); t = np.linspace(0, 2 * math.pi, 49); P = lambda a, h, e: (a, h, e); R = wheel_r                                      # its own numbers: x forward along the column, y left, z up
    s.grid([[P(.0155 * math.sin(e), (R + .0155 * math.cos(e)) * math.sin(k), (R + .0155 * math.cos(e)) * math.cos(k)) for e in np.linspace(0, 2 * math.pi, 13)] for k in t], "grain")
    for k in (math.pi / 2, -math.pi / 2, math.pi): d = np.array([0, math.sin(k), math.cos(k)]); u = np.array([0, d[2], -d[1]]); G = [[np.array([.030 * (1 - q) ** 1.5 + h, 0, 0]) + d * (.035 + (R - .042) * q) + u * e * (.026 - .008 * q) for e, h in ((-1, .003), (-.75, 0), (.75, 0), (1, .003), (.75, .006), (-.75, .006), (-1, .003))] for q in np.linspace(0, 1, 6)]; s.grid(G, "gloss" if i else "grain", flip=True); s.grid(G, "gloss" if i else "grain")
    s.lathe([(.058, -.022), (.058, .010), (.052, .019), (.034, .024), (0, .026)], (.022, 0, 0), (-1, 0, 0), "grain", 28, flip=False); s.lathe([(.058, 0), (0, 0)], (.044, 0, 0), (1, 0, 0), "black", 28); s.lathe([(.024, .0262), (.024, .0285), (.021, .0290), (0, .0290)], (.022, 0, 0), (-1, 0, 0), "black", 24); finer.wheel_bits(s, R, i)
    # doors: armrest, pull, handle, speaker, pocket, window switch
    for name, o3 in c.doors:
        d = c.to(name); xs, zs = np.array(c.panes[name]).T; zz = zs.min(); e = [q for q in c.panes[name] if q[1] < zz + .085]; e = sorted(e); xs = np.linspace(e[0][0] - .03, e[-1][0] + .03, 14); zs = np.interp(xs, *np.array(e).T); yg = c.hit(np.stack([xs, xs * 0 + 2, zs + .02], 1), (0, -1, 0))[:, 1]
        d.grid([[(x, y - a, z + h) for a, h in ((.012, .004), (.018, .016), (.045, .017), (.088, .006), (.100, -.012), (.098, -.05))] for x, y, z in zip(xs, yg, zs)], "grain")
        x0, _, x1, _ = o3.poly.bounds; long = min(x1 - x0, 1.05); mid = (x0 + x1) / 2 + .02; yy = lambda x, z: float(b.side(np.array([x]), np.array([z]))[0]) - .072; F = name.startswith("Door_F")
        def rest(X, Y, Z): yq = yy(mid, b.belt - .27); f = rbox(X, Y, Z, (mid - .02, yq - .012, b.belt - .27), (long * .33, .052, .030), .024); g = rbox(X, Y, Z, (mid + .10, yq - .02, b.belt - .245), (.075, .020, .018), .012); return np.maximum(f, -g)
        solid(d, rest, ((mid - .5, mid + .5), (b.w - .25, b.w), (b.belt - .33, b.belt - .20)), "grain", .009)
        q = np.array([x1 - .22 if F else x1 - .20, 0, b.belt - .13]); q[1] = yy(q[0], q[2]); d.box((-.05, -.010, -.020), (.05, .012, .020), "black", .006, at=q); d.tube([q + [.03, -.012, 0], q + [-.032, -.020, 0]], [.006, .007], "chrome", 8)
        if F: q = np.array([x1 - .19, 0, floor + .20]); c.speaker = q[0], q[2]; q[1] = yy(q[0], q[2]) - .002; d.lathe([(.075, .0065), (0, .0085)], q, (0, -1, 0), "mesh", 36)
        finer.door_card(sys.modules[__name__], c, d, name, mid, long, yy, F, i)
    c.to("Body")


def gap_strip(c, look="black"):
    """The far version has no real gaps; thin dark lines take their place."""
    for f, o in c.m.lines:
        if f is not c.side: continue
        r = o.poly.exterior; k = 34; P = np.array([r.interpolate(i / k, normalized=True).coords[0] for i in range(k + 1)]); q = c.on(f, P[:, 0], P[:, 1], lambda v: v[:, 1] > .4); n = c.m.normals(q); d = unit(np.gradient(q, axis=0)); a = unit(np.cross(d, n)) * .004; q = q + n * .004; c.p.group = "big"; c.p.grid(np.stack([q - a, q + a], 1), look, mirror=True); c.p.group = "fixed"


def wheels(c, spec, pull=.012):
    b = c.b
    for i, a in enumerate(b.axles):
        p = c.to(("Wheel_FL", "Wheel_RL")[i]); p.group = "wheel"; y = b.w - pull; c.pivot[("Wheel_FL", "Wheel_RL")[i]] = ((a, y - b.tire / 2, b.wheel), None); wheel(p, b.wheel, b.tire, spec)
    c.to("Body")


def sym(pts):
    """The left half of an outline, from the middle back to the middle -> both halves."""
    return pts + [(-y, z) for y, z in pts[::-1]]


FACE = lambda q, n: (q[:, 0] > 1.2) & (n[:, 0] > .10)
BACK = lambda q, n: (q[:, 0] < -1.2) & (n[:, 0] < -.10)
def clean(c, limit, where):
    """Cuts the body along the line where it turns away from the front (normal x = limit(points)), so a piece can end there without teeth."""
    if not c.far: c.m.cut(lambda v: np.where(where(v), c.m.normals(v)[:, 0] - limit(v), -1))


def tidy(m, least=2.6e-4):
    """Crumbs of a label (a bit of gap or seal cut off by a corner) take on the label around them."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    F = len(m.f); e = np.sort(np.concatenate([m.f[:, [0, 1]], m.f[:, [1, 2]], m.f[:, [2, 0]]]), 1); t = np.tile(np.arange(F), 3); o = np.lexsort((e[:, 1], e[:, 0])); same = (e[o[1:]] == e[o[:-1]]).all(1); a, b = t[o[:-1][same]], t[o[1:][same]]
    area = np.linalg.norm(np.cross(m.v[m.f[:, 1]] - m.v[m.f[:, 0]], m.v[m.f[:, 2]] - m.v[m.f[:, 0]]), axis=1) / 2
    for _ in range(3):
        k = m.lab[a] == m.lab[b]; n, c = connected_components(coo_matrix((np.ones(k.sum()), (a[k], b[k])), (F, F)), False); small = np.bincount(c, area, n) < least; new = m.lab.copy()
        i = np.concatenate([a[~k], b[~k]]); j = np.concatenate([b[~k], a[~k]]); ok = small[c[i]] & ~small[c[j]]
        for g in np.unique(c[i[ok]]): w = m.lab[j[ok & (c[i] == g)]]; new[c == g] = np.bincount(w).argmax()
        m.lab[:] = new
from details import falke, hoshi, kaze


def build(name, h=.0125, far=False):
    t = time.time(); b = kinds.make(name); c = Car(b, h, far); c.pivot = {}; c.t = Trace(name, b); cut = dict(falke=falke, hoshi=hoshi, kaze=kaze)[name](sys.modules[__name__], c)
    if far: gap_strip(c)
    else: tidy(c.m)
    B.shade(c); c.finish(*cut); out = {}
    for node, p in c.nodes.items():
        for mat, l in p.of.items():
            o = 0; V, N, U, F = [], [], [], []
            for v, n, u, f in l: V.append(v); N.append(n); U.append(u); F.append(f + o); o += len(v)
            k = f"{node}|{mat}"; out.update({k + "_v": np.concatenate(V), k + "_n": np.concatenate(N), k + "_u": np.concatenate(U), k + "_f": np.concatenate(F)})
    for k, (at, ax) in c.pivot.items(): out[f"pivot|{k}"] = np.concatenate([at, (0, 0, 0) if ax is None else ax])
    out["driver"] = np.array(c.driver); print(name, "far" if far else "near", sum(len(v) for k, v in out.items() if k.endswith("_f")), "triangles", round(time.time() - t, 1), "s", flush=True); return out


if __name__ == "__main__":
    os.makedirs(sys.argv[1], exist_ok=True)
    for k in sys.argv[2:] or ("falke", "hoshi", "kaze"):
        for far in (False, True):
            if os.environ.get("ONLY") in (None, "far" if far else "near"): np.savez(f"{sys.argv[1]}/{k}{'_plain' if far else ''}.npz", **build(k, .034 if far else .0125, far))
