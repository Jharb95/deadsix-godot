"""The small things you only see up close: seals, lamp glass, brakes, belts, stitching, door cards, knobs. K is build.py, c the car.
All of it is in the group "fixed" or "soft", so the version for far away leaves it out."""
import math
import numpy as np
from parts import TILES, rbox, solid, tilt, turn_y, turn_z, unit
line = lambda a, b, n=14: np.linspace(a, b, n)
ring = lambda n: np.linspace(0, 2 * math.pi, n, endpoint=False)


# ---- outside
def frame(c, flat, outline, look, wide, high, where, grow=0., off=0., n=90):
    """A raised edge along an outline drawn on the body: a seal or a bezel."""
    if c.far: return
    r = (outline.grown(grow) if grow else outline).poly.exterior; P = np.array([r.interpolate(i / n, normalized=True).coords[0] for i in range(n + 1)])
    k = 1 if flat is c.top else 0 if flat is c.end else None
    if k is not None and P[:, k].min() < -.01: P = P[:-1]; i = np.flatnonzero((P[:, k] < 0) & (np.roll(P[:, k], -1) >= 0))[0]; P = np.roll(P, -(i + 1), 0); P = P[:np.argmax(P[:, k] < 0)]; P[[0, -1], k] = 0          # both halves are drawn: one is enough
    q = c.on(flat, P[:, 0], P[:, 1], where)
    c.rod(q, c.m.normals(q), wide, high, look, off)


def chin(c, z, reach, back, up=.030, out=.024, down=.036):
    """The lip along the bottom of the front bumper. It gets thinner toward its ends and closes there."""
    ys = line(0, reach, 40); q = c.hit(np.stack([ys * 0 + 3, ys, ys * 0 + z], 1), (-1, 0, 0)); q = q[q[:, 0] > back]; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]; t = line(0, s[-1], 34); q = np.stack([np.interp(t, s, q[:, k]) for k in range(3)], 1)
    d = np.gradient(q, axis=0); n = unit(np.stack([d[:, 1], -d[:, 0], d[:, 0] * 0], 1)); k = np.sqrt(np.clip((s[-1] - t) / .16, 0, 1))[:, None]; Z = np.array([0, 0, 1.])
    G = np.stack([q + Z * up * k - n * .006, q + n * (out - .006) * k + Z * up * .55 * k, q + n * out * k + Z * up * .1, q + n * (out + .002) * k - Z * down * .8 * k, q + n * (out - .006) * k - Z * down * k, q - n * .07 - Z * down * k], 1); was, c.p.group = c.p.group, "big"; c.p.grid(G, "paint", mirror=True, flip=True); c.p.group = was


def joint(c, s, z0, z1, wide):
    """A small rounding between a bumper's flat top and the body behind it: in the sharp corner itself the light runs unevenly. s: 1 front, -1 rear; the corner lies between z0 and z1."""
    if c.far: return
    zs = line(z0, z1, 91); P = []
    for y in line(0, wide, 34):
        x = c.hit(np.stack([zs * 0 + s * 3, zs * 0 + y, zs], 1), (-s, 0, 0))[:, 0] * s; j = np.argmin(np.diff(x))
        if x[max(j - 4, 0)] - x[min(j + 4, 90)] < .012: break
        P.append((s * x[min(j + 3, 90)], y, zs[j]))
    P = np.array(P); d = np.gradient(P, axis=0); n = unit(np.stack([d[:, 1], -d[:, 0], d[:, 0] * 0], 1)) * s; Z = np.array([0, 0, 1.]); k = np.clip((len(P) - 1 - np.arange(len(P))) / 5, 0, 1)[:, None] ** .5; a = line(0, math.pi / 2, 7); c.p.grid(np.stack([P - n * .003 - Z * .004 + n * .030 * k * (1 - math.sin(t)) + Z * .030 * k * (1 - math.cos(t)) for t in a], 1), "paint", mirror=True)


def round_lamp(K, c, u, z, r, off=0., axis=(1, 0, 0)):
    """A round lamp of the eighties: a chrome ring, a deep reflector, and fluted glass with a clear edge."""
    if c.far: return K.lens(c, u, z, r, off=off, axis=axis)
    q = c.hit([(c.b.L + .5, u, z)], (-1, 0, 0))[0] + [off, 0, 0]; ax = unit(np.array(axis, float)); k = dict(mirror=True, n=40); p = c.p
    p.lathe([(r * 1.10, -.035), (r * 1.10, -.002), (r * 1.07, .004), (r * 1.01, .005), (r * .98, .001), (r * .97, -.006)], q, ax, "chrome", **k)
    p.lathe([(r * .97, -.005), (r * .93, -.007), (r * .92, -.008)], q, ax, "black", **k); p.lathe([(r * .92, -.008), (r * .88, -.013), (r * .84, -.010)], q, ax, "chrome", **k)
    p.lathe([(r * .84 * math.cos(t), -.010 + r * .13 * math.sin(t)) for t in line(0, math.pi / 2, 7)], q, ax, "flute", **k); p.lathe([(r * .20, r * .10 - .010), (r * .19, r * .150 - .008), (r * .15, r * .158 - .008), (0, r * .16 - .008)], q, ax, "clear_rib", mirror=True, n=20)
    p.lathe([(r * .98 * math.cos(t), r * .24 * math.sin(t) - .001) for t in line(0, math.pi / 2, 7)], q, ax, "lens_clear", **k)


def projector(p, o, ax, r, look="bowl", bezel=1.42):
    """The round lamps behind a big clear cover: a stepped bezel, a dark throat and the lens."""
    k = dict(n=36, mirror=True); ax = unit(np.array(ax, float))
    if bezel: e = bezel - 1.18; p.lathe([(r * bezel, -.030), (r * (1.18 + e * .92), -.004), (r * (1.18 + e * .67), .003), (r * (1.18 + e * .33), .003), (r * 1.20, -.004), (r * 1.18, -.004)], o, ax, "alloy_dark", **k)
    p.lathe([(r * 1.18, -.004), (r * 1.16, .009), (r * 1.10, .012), (r * 1.04, .010), (r * 1.0, .001)], o, ax, "chrome", **k); p.lathe([(r * math.cos(t), .001 + .42 * r * math.sin(t)) for t in line(0, math.pi / 2, 8)], o, ax, look, **k)


def defroster(c, z0, z1, wide, rows=9):
    """The thin heating lines of the rear window."""
    if c.far: return
    for z in line(z0, z1, rows):
        w = wide * (1 - .32 * (z - z0) / (z1 - z0)); ys = line(0, w, 12); q = c.hit(np.stack([ys * 0 - 3, ys, ys * 0 + z], 1), (1, 0, 0)); c.rod(q, c.m.normals(q), .0022, .0004, "heater", -.0032)


def keyhole(c, x, z):
    q = c.hit([(x, 2, z)], (0, -1, 0))[0]; n = c.m.normals(q[None])[0]; c.p.lathe([(.0115, -.002), (.0112, .002), (.0095, .0032), (.0088, .002), (0, .002)], q, n, "chrome", 20, mirror=True); c.p.box((-.0012, .0015, -.005), (.0012, .0026, .005), "under", at=q, mirror=True)


def molding(c, node, xs, z, look="paint", insert="black", wide=.034, high=.011):
    """The strip along the side at the height of the bumpers, with a black line in it."""
    if c.far or xs[0] <= xs[1]: return
    c.to(node); x = line(*xs, 16); q = c.hit(np.stack([x, x * 0 + 2, x * 0 + z], 1), (0, -1, 0)); n = c.m.normals(q); Z = np.array([0, 0, 1.]); h = wide / 2; k = np.clip(np.minimum(x[0] - x, x - x[-1]) / .010, 0, 1)[:, None]
    G = [q + Z * h, q + Z * h * .8 + n * high * k, q + Z * h * .30 + n * (high + .001) * k, q + Z * h * .28 + n * (high - .002) * k, q - Z * h * .28 + n * (high - .002) * k, q - Z * h * .30 + n * (high + .001) * k, q - Z * h * .8 + n * high * k, q - Z * h]
    for a, e, l in ((0, 4, look), (3, 5, insert), (4, 8, look)): c.p.grid(np.stack(G[a:e], 1), l, mirror=True, flip=True)
    c.to("Body")


# ---- wheels: the brake behind the spokes
def brake(p, R, z, side_look="caliper_red"):
    """A drilled disc with its hat and bolts, and a caliper with a bridge, pads and a bleeder. Around the wheel's own middle, outside toward +y."""
    ax = np.array([0, 1., 0]); o = np.zeros(3); p.group = "brake"
    p.lathe([(R, z - .024), (R, z - .015), (R - .003, z - .014), (R - .003, z - .010), (R, z - .009), (R, z), (R * .58, z)], o, ax, "disc", 56); p.lathe([(R * .58, z), (R * .56, z - .002), (R * .55, z + .020), (R * .53, z + .024), (.02, z + .024)], o, ax, "alloy_dark", 40)
    for k in range(8):
        for i, q in enumerate((.66, .76, .86, .94)): t = 2 * math.pi * (k / 8 + i * .028); d = np.array([math.cos(t), 0, math.sin(t)]); p.lathe([(.0040, 0), (0, 0)], d * R * q + ax * (z + .0006), ax, "under", 8)
    for t in ring(10): p.lathe([(.0050, 0), (.0048, .003), (0, .003)], np.array([math.cos(t) * R * .505, z + .024, math.sin(t) * R * .505]), ax, "steel", 6)
    mid = math.pi - .14; m = z + .002; arc = R * .80
    def field(X, Y, Z):
        q = np.hypot(X, Z); a = np.angle((X + 1j * Z) * np.exp(-1j * mid)) * arc; f = rbox(q, a, Y, (R * .845, 0, m), (R * .215, .078, .040), .014)
        f = np.maximum(f, -rbox(q, a, Y, (R * .80, 0, m - .012), (R * .30, .2, .017), .003))                                   # the slot the disc runs in
        f = np.maximum(f, -rbox(q, np.abs(a), Y, (R * 1.02, .024, m), (R * .16, .017, .024), .006))                                  # windows over the pads
        for s in (-.036, .036): f = np.minimum(f, np.maximum(np.hypot(q - R * .82, a - s) - .024, np.abs(Y - m - .037) - .010) - .002)      # the pistons' housings
        return f
    r = R * 1.1; solid(p, field, ((-r, -R * .30), (z - .06, z + .075), (-R * .62, R * .72)), side_look, .0062)
    d = lambda q, a: np.array([math.cos(mid + a / arc) * q, 0, math.sin(mid + a / arc) * q])
    for s in (-.066, .066): p.lathe([(.0075, 0), (.0072, .006), (.004, .007), (0, .005)], d(R * .72, s) + ax * (m + .039), ax, "steel", 6)
    p.lathe([(.004, 0), (.004, .010), (.0025, .012), (.0025, .017), (0, .017)], d(R * .98, .062) + ax * (m + .026), ax, "brass", 8)
    p.group = "wheel"


# ---- inside
def seams(p, field, at, style):
    """Double stitching along the seat's grooves: down the back and along the cushion. field: the seat's own shape around 0."""
    def meet(P, way):
        P = np.array(P, float); t = np.zeros(len(P))
        for _ in range(70): t += np.clip(field(*(P + np.outer(t, way)).T) * .6, -.01, .05)
        return P + np.outer(t, way)
    s, co = math.sin(-.36), math.cos(-.36)
    for sg in (-1, 1):
        for d in (-.011, .011):
            y = sg * (.160 + d); c = line(.10, .49, 26); a = np.full(26, .30); x = a * co + c * s - .235; z = -a * s + c * co - .02; q = meet(np.stack([x, x * 0 + y, z], 1), np.array([-co, 0, s])); ok = np.r_[True, np.linalg.norm(np.diff(q, axis=0), axis=1) < .05]; q = q[ok]
            p.tube(q + at + np.array([co, 0, -s]) * .0006, .0014, "stitch", 5)
            x = line(.22, -.13, 18); q = meet(np.stack([x, x * 0 + y, x * 0 + .28], 1), np.array([0, 0, -1.])); p.tube(q + at + [0, 0, .0006], .0014, "stitch", 5)


def ribbon(p, pts, across, wide, look, thick=.0014):
    pts = np.array(pts, float); a = unit(np.broadcast_to(np.array(across, float), pts.shape)) * wide / 2; d = unit(np.gradient(pts, axis=0)); n = unit(np.cross(a, d)) * thick
    p.grid(np.stack([pts - a, pts - a + n, pts + a + n, pts + a, pts - a], 1), look)


def scuttle(c, q0, wide=.66):
    """A black strip inside, along the bottom of the windscreen: it hides the seam between the glass and the hood from the driver."""
    if c.far: return
    ys = line(0, wide, 15); G = []
    for d in (-.050, -.015, .03, .08, .15): q = c.hit(np.stack([q0 + d - .20 * (ys / .72) ** 2.4, ys, ys * 0 + 3], 1), (0, 0, -1)); G.append(q - c.m.normals(q) * .013)
    c.p.grid(G, "black", mirror=True)


def belts(K, c, seats, y0, rear_x):
    """A belt on each side: from its ring on the pillar down to the reel, with the tongue on it, and the buckle beside the tunnel."""
    p = c.p; b = c.b; x = min(q[0] for q in c.panes["Door_FL"]) - .045; top = b.belt + .245; low = seats[1] - .20
    y = lambda z, x=x: K.within(c, x, z, .062)
    zs = line(top - .02, low + .03, 12); q = np.array([(x - .02 * i / 11, y(z) - .012, z) for i, z in enumerate(zs)]); ribbon(p, q, (1, 0, 0), .047, "belt"); ribbon(p, q + [0, -.007, 0] + np.outer(np.sin(line(0, math.pi, 12)), [.01, -.012, 0]), (1, .1, 0), .047, "belt")
    for sg in (1, -1):
        m = np.array([1, sg, 1]); a = np.array([x, y(top) - .010, top])
        if sg < 0:                                       # the other side: the same belt again
            for e in (q, q + [0, -.007, 0]): ribbon(p, e * m, (1, 0, 0), .047, "belt")
        p.tube([(a + [math.cos(t) * .034, 0, math.sin(t) * .017]) * m for t in line(0, 2 * math.pi, 17)], .0045, "black", 8); p.lathe([(.013, 0), (.012, .007), (.007, .010), (0, .010)], (a + [0, .006, .022]) * m, (0, -sg, 0), "black", 14)
        t = q[5] + [0, -.012, 0]; p.box((-.031, -.004, -.026), (.031, .004, .012), "black", .003, at=t * m); p.box((-.013, -.0015, -.062), (.013, .0015, -.024), "steel", .001, at=t * m)
        e = q[-1]; p.box((-.045, -.035, -.09), (.045, .012, .02), "black", .010, at=e * m)
        h = np.array([seats[0] - .20, sg * (y0 - .262), seats[1] + .020]); p.box((-.016, -.010, -.15), (.016, .010, -.02), "black", .004, turn=turn_y(-.25), at=h); p.box((-.026, -.013, -.045), (.026, .013, .030), "black", .006, turn=turn_y(-.25), at=h); p.box((-.019, -.008, .027), (.019, .008, .0335), "caliper_red", .002, turn=turn_y(-.25), at=h)
    for sg in (1, -1):
        for d in (.06, .20): h = np.array([rear_x + .02 - .10, sg * d, c.rear_z + .015]); p.box((-.022, -.012, -.02), (.022, .012, .035), "black", .005, turn=turn_y(-.6), at=h); p.box((-.015, -.008, .033), (.015, .008, .038), "caliper_red", .002, turn=turn_y(-.6), at=h)


def door_card(K, c, d, name, mid, long, yy, front, i):
    """What the inside of a door has: a padded cloth panel in a frame, the armrest with its pull, a pocket, switches or a crank, a speaker."""
    b = c.b; zc = b.belt - .165; ys = lambda X, Z: b.side(X, Z) - .072
    def pad(X, Y, Z): f = rbox(X, Y - ys(X, Z), Z, (mid - .02, .004, zc), (long * .37, .024, .062), .020); return f + .004 * np.exp(-((np.abs((X - mid) % .10 - .05)) / .006) ** 2) * (np.abs(Z - zc) < .055)
    box = lambda z0, z1: ((mid - long * .5, mid + long * .5), (yy(mid, zc) - .16, yy(mid, zc) + .06), (z0, z1)); solid(d, pad, box(zc - .08, zc + .08), "cloth", .0085)
    P = [(mid - .02 + math.copysign(abs(math.cos(t)) ** .35, math.cos(t)) * (long * .37 + .004), zc + math.copysign(abs(math.sin(t)) ** .55, math.sin(t)) * .066) for t in line(0, 2 * math.pi, 61)]; d.tube([(x, yy(x, z) - .004, z) for x, z in P], .0036, "plastic", 6)
    # pocket along the bottom
    z0 = b.belt - .50; L = long * (.36 if front else .30); X0 = mid - (.06 if front else 0)
    def pocket(X, Y, Z): f = rbox(X, Y - ys(X, Z), Z, (X0, -.012, z0), (L, .042, .070), .022); g = rbox(X, Y - ys(X, Z), Z, (X0, -.014, z0 + .05), (L - .020, .026, .075), .012); return np.maximum(f, -g)
    solid(d, pocket, box(z0 - .10, z0 + .10), "grain", .0095)
    # switches on the armrest, or a crank
    zr = b.belt - .27 + .031; x = mid + long * .10; y = yy(mid, b.belt - .27) - .020
    if i:
        d.box((-.055, -.024, -.003), (.055, .020, .004), "gloss", .003, at=(x, y, zr))
        for k in (-.034, 0, .034) if front else (0,): d.box((-.012, -.012, 0), (.012, .012, .0055), "black", .003, turn=turn_y(.12), at=(x + k, y - .002, zr + .003)); d.box((-.004, -.0008, .0052), (.004, .0008, .0062), "white", turn=turn_y(.12), at=(x + k, y - .002, zr + .003))
    else:
        x = mid - long * .22; z = b.belt - .345; q = np.array([x, yy(x, z), z]); d.lathe([(.026, 0), (.024, .012), (.012, .020), (0, .020)], q, (0, -1, 0), "black", 24); a = np.array([math.cos(.5), 0, math.sin(.5)]); d.tube([q + [0, -.016, 0], q + a * .05 + [0, -.022, 0], q + a * .095 + [0, -.026, 0]], [.010, .008, .008], "chrome", 10); d.lathe([(.007, 0), (.011, .006), (.012, .022), (.009, .030), (0, .031)], q + a * .095 + [0, -.026, 0], (0, -1, 0), "black", 18)
    if front:
        x = c.speaker[0]; z = c.speaker[1]; q = np.array([x, yy(x, z) - .002, z]); d.lathe([(.088, 0), (.086, .012), (.080, .015), (.075, .012), (.073, .008)], q, (0, -1, 0), "black", 40); d.lathe([(.020, .0105), (.018, .012), (0, .012)], q, (0, -1, 0), "alloy_dark", 20)
        for t in ring(4) + .78: d.lathe([(.004, 0), (.0035, .002), (0, .002)], q + np.array([math.cos(t) * .081, -.0145, math.sin(t) * .081]), (0, -1, 0), "steel", 8)
    # the lock button on the sill
    x = mid - long * .36; z = b.belt + .012; d.lathe([(.0075, 0), (.0070, .003), (.0042, .004), (.0045, .020), (.003, .024), (0, .0245)], (x, yy(x, z - .03) + .020, z), (0, 0, 1), "black", 12)


def dash_bits(K, c, i, floor, dash, top, y0, face, o, T, a, e, rear):
    """Knobs you could turn, vents with frames, a latch, a key in the lock, gauges on the pillar, mats, pedals, grab handles."""
    p = c.p; b = c.b; X = T @ np.array([-1., 0, 0]); at = lambda u, v: o + T @ np.array([0, -u * a, v * e])
    for u in (-.335, .335): p.lathe([(.0165, 0), (.0160, .003), (.0135, .004), (.0128, .015), (.0112, .017), (0, .017)], at(u, .135), X, "knurl", 28); p.lathe([(.0168, .0002), (.0172, .0022), (.0160, .003)], at(u, .135), X, "chrome", 28)
    for q in (-1, 0, 1): c_ = at(q * .29, .5 - .575); p.lathe([(.0245, 0), (.0240, .003), (.0215, .0035), (.0205, .002)], c_, X, "chrome", 32); p.lathe([(.0205, .002), (.0195, .014), (.0175, .017), (0, .017)], c_, X, "knurl", 32); p.box((-.0188, -.0012, .004), (-.0165, .0012, .0165), "white", at=c_, turn=T)
    for u in (-1, 1): p.box((-.004, -.003, -.034), (.0, .003, .034), "chrome", .001, turn=T, at=at(u * .235, .365)); p.box((-.006, -.007, -.004), (0, .007, .004), "black", .002, turn=T, at=at(u * .235, .365))
    G = [at(u, v) + X * .0012 for u, v in ((-.5, -.5), (.5, -.5), (.5, .5), (-.5, .5), (-.5, -.5))]
    for q, w in zip(G[:-1], G[1:]): p.tube([q, w], .0034, "plastic", 6)
    # round vents at the ends, over the square ones
    for sg in (1, -1):
        q = np.array([dash - .012, sg * .60, top - .062]); P = [q + [-.006, .066 * math.copysign(abs(math.cos(t)) ** .4, math.cos(t)), .036 * math.copysign(abs(math.sin(t)) ** .4, math.sin(t))] for t in line(0, 2 * math.pi, 41)]; p.tube(P, .0036, "chrome" if i == 0 else "gloss", 6); p.box((-.020, -.005, -.005), (-.012, .005, .005), "black", .002, at=q)
    # glovebox: latch with a key hole; a slot for the windscreen's warm air; small speakers in the corners
    z = top - .150; x = face(z, -y0); p.box((-.010, -.034, -.010), (.010, .034, .010), "black", .004, at=(x, -y0, z)); p.lathe([(.007, 0), (.006, .002), (0, .002)], (x - .010, -y0, z), (-1, 0, 0), "chrome", 14)
    for y in line(-.42, .42, 22):
        xx = dash + .40 - .10 * (abs(y) / .6) ** 2.4; p.box((-.016, -.0016, -.001), (.016, .0016, .003), "black", at=(xx, y, top - .003))
    p.box((-.020, -.44, -.004), (.020, .44, .0005), "under", at=(dash + .385, 0, top - .003))
    # the shell of the column, and a key with its ring
    q = np.array([dash - .045, y0, top - .125]); S = lambda A, Y, Z: rbox(*(lambda u, w: (u, Y - y0, w))(*tilt(A, Z, q[0], q[2] + .030, .40)), (0, 0, 0), (.075, .048, .044), .024); solid(p, S, ((dash - .16, dash + .07), (y0 - .07, y0 + .07), (top - .19, top - .02)), "grain", .0085)
    k = np.array([dash - .055, y0 - .050, top - .105]); p.lathe([(.013, 0), (.012, .006), (.008, .007), (0, .007)], k, (-.3, -1, 0), "chrome", 18); p.box((-.0012, -.030, -.004), (.0012, 0, .004), "steel", at=k); p.box((-.0035, -.052, -.012), (.0035, -.026, .012), "black", .003, at=k); p.tube([k + [0, -.050 + .010 * math.cos(t), -.022 + .012 * math.sin(t)] for t in line(0, 2 * math.pi, 15)], .0010, "steel", 5); p.box((-.002, -.056, -.066), (.002, -.040, -.034), "caliper_red", .002, at=k)
    # a clear cover over the instruments, with its frame
    R = turn_y(-.12); m = np.array([dash + .030, y0, top - .010]); u, v = .152, .055; W = [m + R @ np.array([0, .5 * 2 * u * math.copysign(abs(math.cos(t)) ** .3, math.cos(t)), 2 * .5 * v * math.copysign(abs(math.sin(t)) ** .4, math.sin(t))]) for t in line(0, 2 * math.pi, 49)]; p.tube(W, .0030, "plastic", 6)
    if i:                                                # extra gauges for the two that are tuned, on top in the middle
        for sg in (1, -1): c.gauge(p, np.array([dash + .135, sg * .038, top + .036]), unit(np.array([-.97, .16, .10])))          # turned toward the driver
    # mats with an edge, pedals with ribs, a rest for the left foot
    for sg in (1, -1):
        for x0, x1, w in ((dash - .30, dash + .27, .165), (rear[0] + .14, rear[0] + .46, .165)):
            P = np.array([((x0 + x1) / 2 + (x1 - x0) / 2 * math.copysign(abs(math.cos(t)) ** .25, math.cos(t)), sg * y0 + w * math.copysign(abs(math.sin(t)) ** .25, math.sin(t)), floor + .010) for t in line(0, 2 * math.pi, 45)]); m = P.mean(0); p.grid(np.stack([P, np.repeat([m], 45, 0)], 1), "carpet"); p.tube(P, .0042, "stitch" if i else "black", 5)
    for y, ww in ((y0 + .115, .030), (y0 - .015, .036), (y0 - .125, .024)):
        q = np.array([dash + .20, y, floor + .15]); Q = turn_y(.45); p.box((-.0085, -ww - .002, -.034), (-.0055, ww + .002, .034), "alloy" if i else "rubber", .002, turn=Q, at=q)
        for z in (-.021, -.007, .007, .021): p.box((-.0115, -ww + .005, z - .0025), (-.0080, ww - .005, z + .0025), "rubber", .001, turn=Q, at=q)
    q = np.array([dash + .21, y0 + .215, floor + .085]); p.box((-.004, -.030, -.085), (.004, .030, .085), "rubber", .003, turn=turn_y(.55), at=q)
    for z in line(-.065, .065, 7): p.box((-.008, -.024, z - .003), (-.003, .024, z + .003), "rubber", .001, turn=turn_y(.55), at=q)
    # above: a lamp between the visors, clips, and a grab handle on each side
    q = c.hit([(dash - .30, 0, 3)], (0, 0, -1))[0] - [0, 0, .042]; p.box((-.040, -.055, -.010), (.040, .055, .010), "plastic", .006, at=q); p.box((-.026, -.040, -.0135), (.026, .040, -.009), "clear_rib", .003, at=q); p.box((-.004, -.008, -.017), (.004, .008, -.012), "black", .002, at=q + [.032, 0, 0])
    for sg in (1, -1):
        xs = line(dash - .46, dash - .66, 9); z = b.H - (.125 if b.H > 1.33 else .115); P = [];
        for j, x in enumerate(xs): t = math.sin(math.pi * j / 8) ** .5; y = K.within(c, x, z, .034); P.append((x, sg * (y - .003 - .034 * t), z - .010 * t))
        p.tube(P, .0085, "grain", 10)


def gauge(K):
    def make(p, g, A):
        p.lathe([(.024, -.045), (.030, -.030), (.031, .004), (.0285, .008), (.0265, .006), (.0260, 0)], g, A, "gloss", 28); z = np.array([0, 0, 1.]); y = unit(np.cross(z, -A)); z = np.cross(-A, y); M = np.stack([-A, y, z], 1); K.sheet(p, "gauge", g + A * .0012, M, .049, .049)
        p.tube([g - [0, 0, .028], g - A * .03 - [0, 0, .060]], .007, "black", 8)
    return make


def wheel_bits(s, R, i):
    """On the steering wheel (its own numbers): thumb rests, stitching along the inside, screws or switches on the spokes, a ring around the middle."""
    P = lambda r, k, h=0.: (h, r * math.sin(k), r * math.cos(k))
    for h in (-.0045, .0045): s.tube([P(R - .0148, k, h) for k in line(0, 2 * math.pi, 73)], .0011, "stitch", 4)
    for sg in (1, -1): k = sg * 1.02; s.tube([P(R - .006 - .006 * math.sin(math.pi * q), k + sg * .34 * (q - .5), -.004) for q in line(0, 1, 9)], [.008, .013, .0155, .0165, .0165, .0165, .0155, .013, .008], "grain", 10)
    s.lathe([(.0285, .0245), (.0282, .0275), (.0262, .0282), (.0245, .0268)], (.022, 0, 0), (-1, 0, 0), "chrome", 32)
    if i:
        for t in ring(6): s.lathe([(.0042, 0), (.0040, .0025), (.0022, .003), (.002, .001), (0, .001)], (.022 - .019, .043 * math.sin(t), .043 * math.cos(t)), (-1, 0, 0), "steel", 10)
    else:
        for sg in (1, -1): s.box((-.004, -.017, -.010), (.004, .017, .010), "black", .003, at=(.004, sg * .098, .0))
