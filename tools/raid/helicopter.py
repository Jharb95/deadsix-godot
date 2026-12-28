"""The helicopter that pulls you out of the raid: a UH-60 Black Hawk with both cabin doors open and a rope bar over the left one.
Sizes from the UH-60's published dimensions (body 15.3 m, rotor 16.36 m) and from side pictures of the real thing.
Uses the toolbox of the vehicles (tools/vehicles/shape.py and parts.py). Meters; x = forward, y = left, z = up from the belly.
The origin is on the belly, under the rotor's mast.

    python3 tools/raid/helicopter.py <work folder> <gltfpack cli.js>

Writes unity/Assets/Resources/Raid/helicopter.*: the nodes Body, Rotor and TailRotor (turned by the game), DoorLeft and DoorRight (open;
the game slides them SLIDE metres forward to shut them), one material for the metal, one for the doors' glass, and one for the blur a
camera sees around the turning blades.
"""
import json, math, os, random, subprocess, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "vehicles"))
from shape import Mesh, Outline, curve, smax, smin                    # noqa: E402
import parts                                                         # noqa: E402
from parts import Parts, turn_y, turn_z, unit                        # noqa: E402

OUT = os.path.join(HERE, "..", "..", "unity", "Assets", "Resources", "Raid")
MAST = 5.05                                  # metres from the nose to the mast
HUB, TAIL_HUB = np.array([0, 0, 3.32]), np.array([MAST - 14.62, -.34, 3.12])
ROTOR, TAIL_ROTOR = 8.18, 1.68               # radius
DOOR = (4.45, 6.15, .13, 1.52)               # the cabin's door: from, to (metres from the nose), sill, top
SLIDE = 1.77                                 # how far the doors slide, see Helicopter.Slides in the game
CONE = math.tan(math.radians(3.5))           # in flight the blades bend upwards
ROPE = np.array([MAST - 5.3, 1.62, 1.52])    # where the rope hangs. The game reads it from the node "Rope"

# ---------------------------------------------------------------- the skin
D = lambda pts: [(MAST - d, v) for d, v in pts]
wide = curve(D([(0, .30), (.35, .56), (.9, .84), (1.7, 1.06), (2.6, 1.16), (3.4, 1.18), (7.4, 1.18), (8.3, 1.08), (9.4, .80), (11, .50), (12.5, .34), (14.0, .20), (15.1, .16)]), .2)
top = curve(D([(0, .74), (.35, .90), (.72, 1.08), (1.3, 1.46), (1.8, 1.72), (2.3, 1.80), (3, 1.82), (7.6, 1.82), (8.6, 1.70), (9.4, 1.52), (12.5, 1.08), (13.4, 1.02), (15.1, 1.0)]), .10)
low = curve(D([(0, .50), (.3, .26), (.8, .07), (1.5, .0), (11.2, .0), (11.9, .06), (12.6, .24), (13.75, .52), (15.1, .72)]), .15)
sharp = curve(D([(0, 2.2), (1.2, 2.5), (2.2, 3.6), (3, 5.0), (7.4, 5.0), (9.4, 3.0), (15, 2.4)]), .2)
deck_w = curve(D([(2.1, .45), (2.7, .62), (4.2, .80), (7.4, .80), (8.6, .45), (9.6, .3)]), .15)
deck_t = curve(D([(2.1, 1.70), (2.45, 1.90), (3.1, 2.12), (4.1, 2.32), (5.2, 2.42), (6.8, 2.40), (7.8, 2.16), (8.9, 1.66), (9.6, 1.4)]), .15)


def section(y, z, w, lo, hi, n):
    c, h = (lo + hi) / 2, np.maximum((hi - lo) / 2, .02)
    w = np.maximum(w, .02)
    return (((np.abs(y) / w) ** n + (np.abs(z - c) / h) ** n) ** (1 / n) - 1) * np.minimum(w, h)


def box(x, y, z, a, b, r=.0):
    d = [np.maximum(lo - p, p - hi) for p, lo, hi in zip((x, y, z), a, b)]
    return smax(smax(d[0], d[1], .03), d[2], .03)


def skin(x, y, z):
    x, y, z = np.broadcast_arrays(np.asarray(x, float), np.asarray(y, float), np.asarray(z, float))
    f = section(y, z, wide(x), low(x), top(x), sharp(x))
    f = smax(f, x - (MAST - .02), .5)
    f = smax(f, (MAST - 14.0) - x, .3)
    deck = smax(section(y, z, deck_w(x), 1.1, deck_t(x), 3.2), np.maximum(x - (MAST - 2.12), (MAST - 9.3) - x), .2)
    f = smin(f, deck, .16)
    # the two engines
    e = np.sqrt((np.abs(y) - .93) ** 2 + ((z - 2.03) * 1.04) ** 2) - np.interp(x, [MAST - 7.7, MAST - 7.0, MAST - 5.6, MAST - 5.0], [.30, .37, .39, .345])
    e = smax(e, np.maximum(x - (MAST - 5.0), (MAST - 7.6) - x), .05)
    f = smin(f, e, .10)
    # the fin, leaning back
    t = np.clip((z - .75) / 2.35, -.3, 1.2)
    lead, trail = MAST - (12.95 + 1.35 * t), MAST - (14.45 + .62 * t)
    mid, half = (lead + trail) / 2, (lead - trail) / 2
    q = np.clip((lead - x) / (2 * half), 0, 1)
    thick = .125 * np.sqrt(np.maximum(q, 1e-4)) * (1.75 - 1.62 * q) * (1.05 - .30 * t) + .012
    fin = smax(smax(np.abs(y) - thick, np.abs(x - mid) - half, .03), np.maximum(z - 3.10, .72 - z), .10)
    f = smin(f, fin, .14)
    gear = np.sqrt((x - TAIL_HUB[0]) ** 2 * .42 + (z - TAIL_HUB[2]) ** 2 + (y * 1.05) ** 2) - .215          # the tail rotor's gearbox
    f = smin(f, gear, .07)
    # the cabin inside, open on both sides
    inside = box(x, np.abs(y), z, (MAST - 7.05, -9, .09), (MAST - 4.0, 1.10, 1.60))
    hole = box(x, np.abs(y), z, (MAST - DOOR[1], .9, DOOR[2]), (MAST - DOOR[0], 9, DOOR[3]))
    return smax(f, -np.minimum(inside, hole), .02)


SIDE = lambda m, n: n[:, 1] > .25
flat_side = lambda v: (MAST - v[:, 0], v[:, 2])
flat_top = lambda v: (MAST - v[:, 0], v[:, 1])


def body():
    m = Mesh(skin, ((MAST - 15.25, MAST + .05), (-.03, 1.42), (-.06, 3.42)), .032)
    inner = lambda q: (q[:, 0] > MAST - 7.1) & (q[:, 0] < MAST - 3.95) & (np.abs(q[:, 1]) < 1.128) & (q[:, 2] > .06) & (q[:, 2] < 1.63)
    m.lab[inner(m.mid())] = m.name("liner")
    out = lambda a, n: SIDE(a, n) & (a[:, 1] > .5)
    for i, o in enumerate([[(1.86, 1.13), (2.72, 1.13), (2.72, 1.62), (2.36, 1.66), (2.10, 1.58)],                    # the pilots' doors
                           [(3.16, .92), (3.52, .92), (3.52, 1.60), (3.16, 1.60)], [(3.60, .92), (3.95, .92), (3.95, 1.60), (3.60, 1.60)],
                           [(1.10, .82), (1.62, .60), (1.62, .98), (1.42, 1.02)]]):                                     # the gunners' windows, the chin windows
        m.region(flat_side, Outline(o, .05, .022), "rubber", out)
        m.region(flat_side, Outline(o, .05), "glass", out, over=("rubber",))
    screen = lambda a, n: (n[:, 0] > .12) & (n[:, 2] > .1) & (a[:, 2] > .95)
    front = lambda v: (v[:, 1] + .30 * np.maximum(MAST - 1.0 - v[:, 0], 0), v[:, 2])
    for a, b in ((.045, .60), (.655, 1.20)):                                                                           # the windscreen, in panes
        o = [(a, 1.12), (b, 1.10), (b, 1.60), (a, 1.66)]
        m.region(front, Outline(o, .05, .02), "rubber", screen)
        m.region(front, Outline(o, .05), "glass", screen, over=("rubber",))
    return m


# ---------------------------------------------------------------- everything on it
def tube(p, pts, r, look, n=8, mirror=False): p.tube(np.array(pts, float), r, look, n, mirror=mirror)


def airfoil(p, spans, look, mirror=False):
    """spans: (middle of the leading edge, chord, thickness, the way the chord goes, up)"""
    s = np.array([(0, 0), (.02, .35), (.10, .85), (.28, 1), (.6, .62), (1, .06), (1, -.06), (.6, -.62), (.28, -1), (.10, -.85), (.02, -.35)])
    G = [[np.asarray(a) + np.asarray(c, float) * chord * u + np.asarray(up, float) * thick * .5 * w for u, w in s[::-1]] + [np.asarray(a) + np.asarray(c, float) * chord * s[-1][0] + np.asarray(up, float) * thick * .5 * s[-1][1]] for a, chord, thick, c, up in spans]
    p.grid(G, look, mirror=mirror)
    for g, flip in ((G[0], False), (G[-1], True)):
        f = [(0, i + 1, i) if flip else (0, i, i + 1) for i in range(1, len(s) - 1)]
        p.add(g[:-1], f, look=look, mirror=mirror, flat=True)


def tire(p, at, r, w, side, mirror=False):
    ax = (0, side, 0)
    p.lathe([(r * .55, -w * .42), (r * .86, -w * .5), (r * .97, -w * .36), (r, -w * .15), (r, w * .15), (r * .97, w * .36), (r * .86, w * .5), (r * .55, w * .42)], at, ax, "rubber", 26, flip=side < 0, mirror=mirror)
    p.lathe([(r * .56, w * .44), (r * .52, w * .30), (r * .30, w * .22), (r * .26, w * .46), (0, w * .48)], at, ax, "alloy_dark", 18, flip=side < 0, mirror=mirror)
    p.lathe([(0, -w * .3), (r * .56, -w * .42)], at, ax, "black", 18, flip=side < 0, mirror=mirror)


def things(p):
    x = lambda d: MAST - d
    # wheels: the main ones out on their legs, the small one under the tail
    tire(p, (x(3.95), 1.36, -.02 - .33 + .10), .33, .24, 1, True)
    tube(p, [(x(3.55), .95, .22), (x(3.95), 1.24, -.25)], .065, "steel", 10, True)
    tube(p, [(x(4.32), 1.16, .95), (x(4.15), 1.30, .25), (x(3.99), 1.25, -.16)], [.055, .055, .038], "paint2", 10, True)
    p.box((x(4.36), 1.10, .86), (x(4.24), 1.24, 1.02), "paint2", .03, mirror=True)
    tire(p, (x(12.55), .0, -.42), .20, .15, 1)
    for s in (1, -1): p.box((x(12.60), s * .10 - .012, -.44), (x(12.50), s * .10 + .012, -.16), "steel", .004)
    tube(p, [(x(11.95), 0, .12), (x(12.52), 0, -.18)], .055, "steel", 10)
    tube(p, [(x(12.55), 0, .24), (x(12.55), 0, -.16)], .04, "steel", 10)
    # engines: dark mouths in front, wide exhausts turned outwards behind
    for s in (1, -1):
        p.lathe([(.36, 0), (.385, .06), (.36, .14), (.31, .10), (.27, -.10), (.0, -.12)], (x(5.02), s * .93, 2.03), (1, 0, 0), "black", 26)
        p.lathe([(.0, .30), (.10, .24), (.17, .05), (.19, -.1)], (x(5.05), s * .93, 2.03), (1, 0, 0), "steel", 18)
    for lo, hi, look in (((x(8.55), .60, 1.80), (x(7.45), 1.30, 2.30), "burnt"),): p.box(lo, hi, look, .10, mirror=True)
    p.box((x(8.57), .72, 1.90), (x(8.40), 1.22, 2.20), "under", .02, mirror=True)
    for i in range(4): p.box((x(8.60), .74, 1.93 + i * .075), (x(8.52), 1.20, 1.945 + i * .075), "burnt", mirror=True)
    # the top: covers over the mast, the infrared jammer, whip antennas, wire cutters
    p.lathe([(.42, -.35), (.36, .0), (.24, .20), (.17, .34), (.17, .60)], (0, 0, 2.38), (0, 0, 1), "paint2", 24)
    p.lathe([(.0, .34), (.10, .31), (.15, .22), (.15, .06), (.18, 0), (.18, -.12)][::-1], (x(6.55), 0, 2.42), (0, 0, 1), "gloss", 18)
    for d, z0, z1 in ((2.45, 1.84, 2.18),): p.add([(x(d - .20), -.012, z0), (x(d + .10), -.012, z0 + .06), (x(d - .32), -.012, z1), (x(d - .20), .012, z0), (x(d + .10), .012, z0 + .06), (x(d - .32), .012, z1)], [(0, 2, 1), (3, 4, 5), (0, 1, 4), (0, 4, 3), (1, 2, 5), (1, 5, 4), (2, 0, 3), (2, 3, 5)], look="black", flat=True)
    p.box((x(2.9), -.02, -.24), (x(2.6), .02, .02), "black", .008)
    for d, h in ((8.9, .22), (10.2, .16), (11.0, .16)): p.box((x(d + .06), -.012, -h), (x(d - .06), .012, .02), "black", .005)
    tube(p, [(x(9.6), 0, 1.45), (x(9.75), 0, 2.0)], .008, "black", 5)
    tube(p, [(x(.05), .10, .62), (x(-.40), .10, .60)], [.016, .010], "steel", 6, True)                                   # pitot tubes on the nose
    # searchlight and sensor under the nose
    p.lathe([(.0, -.10), (.11, -.10), (.14, 0), (.13, .08)], (x(1.15), .32, -.02), (0, 0, 1), "black", 16)
    p.lathe([(.0, .0), (.105, .0)], (x(1.13), .32, -.118), (0, 0, -1), "led", 16)
    # the tailplane
    airfoil(p, [((x(13.62), .0, .86), 1.15, .16, (-1, 0, 0), (0, 0, 1)), ((x(13.72), 2.19, .86), .78, .09, (-1, 0, 0), (0, 0, 1))], "paint2", True)
    # lamps: red on the left, green on the right, white behind, a red beacon above and one below
    for s, look in ((1, "lens_red"), (-1, "green")): p.lathe([(.0, .05), (.035, .035), (.045, 0)][::-1], (x(13.98), s * 2.19, .86), (0, s, 0), look, 12)
    p.lathe([(.0, .09), (.045, .07), (.055, 0)][::-1], (x(14.55), 0, 3.30), (0, 0, 1), "red_led", 12)
    p.lathe([(.0, .09), (.05, .07), (.06, 0)][::-1], (x(9.2), 0, .0), (0, 0, -1), "red_led", 12)
    # the doors' rails
    for s in (1, -1):
        p.box((x(7.95), s * 1.185, 1.545), (x(4.42), s * 1.235, 1.60), "steel", .01)
        p.box((x(7.95), s * 1.185, .085), (x(4.42), s * 1.225, .125), "steel", .01)
    # the cabin: floor with rings, bench of red webbing across the back, seats in front, quilted walls, a net behind
    p.box((x(7.02), -1.09, .085), (x(4.02), 1.09, .11), "floor")
    for d in np.arange(4.4, 7.0, .5):
        for y in (-.75, -.25, .25, .75): p.lathe([(.045, 0), (.045, .012), (.028, .014), (.026, .004), (0, .004)], (x(d), y, .11), (0, 0, 1), "steel", 10)
    for y in (-.72, -.24, .24, .72):
        p.box((x(6.95), y - .22, .50), (x(6.50), y + .22, .53), "seat", .01)
        p.box((x(6.99), y - .22, .53), (x(6.95), y + .22, 1.28), "seat", .01)
        for q in (-.21, .21):
            tube(p, [(x(6.50), y + q, .515), (x(6.50), y + q, .12)], .014, "steel", 6)
            tube(p, [(x(6.97), y + q, 1.30), (x(6.97), y + q, .12)], .014, "steel", 6)
        for q in (-.10, .10): p.box((x(6.952), y + q - .022, .54), (x(6.944), y + q + .022, 1.26), "black")
    for y in (-.55, .55):                                                                                             # the pilots' seats, seen from behind
        p.box((x(4.22), y - .25, .30), (x(4.08), y + .25, 1.35), "dash", .05)
        p.box((x(4.20), y - .13, 1.35), (x(4.10), y + .13, 1.56), "dash", .04)
    p.box((x(4.06), -.20, .11), (x(4.02), .20, 1.55), "black")
    for i, y in enumerate((-.35, .05, .40)): p.box((x(4.10), y - .13, 1.38), (x(4.07), y + .13, 1.54), "screen", .004)
    for y in (-.62, .62): tube(p, [(x(6.9), y, 1.585), (x(4.2), y, 1.585)], .018, "steel", 6)
    p.box((x(5.7), -.10, 1.56), (x(5.4), .10, 1.60), "led_red", .01)
    # the bar the rope hangs from, over the left door, with its winch
    p.box((ROPE[0] - .05, .15, 1.555), (ROPE[0] + .05, ROPE[1] + .16, 1.645), "steel", .012)
    p.box((ROPE[0] - .13, 1.20, 1.64), (ROPE[0] + .13, 1.62, 1.90), "black", .05)
    p.lathe([(.0, -.19), (.13, -.19), (.13, -.15), (.09, -.14), (.09, .14), (.13, .15), (.13, .19), (.0, .19)], (ROPE[0], ROPE[1] - .06, 1.74), (1, 0, 0), "steel", 20)
    p.box((ROPE[0] - .19, ROPE[1] - .14, 1.66), (ROPE[0] - .165, ROPE[1] + .02, 1.84), "paint2", .01); p.box((ROPE[0] + .165, ROPE[1] - .14, 1.66), (ROPE[0] + .19, ROPE[1] + .02, 1.84), "paint2", .01)
    p.lathe([(.05, -.05), (.062, -.03), (.062, .03), (.05, .05), (.03, .05), (.03, -.05), (.05, -.05)], ROPE, (0, 0, 1), "steel", 16)
    # hand holds, hinges and tanks nobody will name but everybody would miss
    for s in (1, -1):
        for d in (4.30,): tube(p, [(x(d), s * 1.18, .75), (x(d), s * 1.235, .78), (x(d), s * 1.235, 1.12), (x(d), s * 1.18, 1.15)], .012, "steel", 6)
        for d in (3.02, 4.02): p.box((x(d) - .025, s * 1.165, .50), (x(d) + .025, s * 1.20, .62), "black", .01)
        for i in range(3): p.box((x(8.4 + i * .42), s * float(wide(x(8.4 + i * .42)) - .02), .62), (x(8.16 + i * .42), s * float(wide(x(8.16 + i * .42)) + .012), .92), "black", .01) if i == 1 else None


def door(s):
    """A cabin door with its two windows, slid open: outside against the body. Returns its metal and its glass."""
    p, a, b = Parts(), MAST - DOOR[1] - .03 - SLIDE, MAST - DOOR[1] - .03
    y0, y1 = s * 1.240, s * 1.285
    w = (b - a - .32) / 2
    windows = [(a + .11 + i * (w + .10), a + .11 + i * (w + .10) + w) for i in range(2)]
    z0, z1 = .82, 1.40
    lo, hi = min(y0, y1), max(y0, y1)
    p.box((a, lo, .14), (b, hi, z0), "paint2", .012)
    p.box((a, lo, z1), (b, hi, 1.53), "paint2", .012)
    for q, k in ((a, windows[0][0]), (windows[0][1], windows[1][0]), (windows[1][1], b)): p.box((q, lo, z0 - .01), (k, hi, z1 + .01), "paint2", .006)
    glass = []
    for q, k in windows:
        for u0, u1, v0, v1 in ((q - .022, k + .022, z0 - .022, z0 + .012), (q - .022, k + .022, z1 - .012, z1 + .022), (q - .022, q + .012, z0, z1), (k - .012, k + .022, z0, z1)):
            p.box((u0, lo - .006, v0), (u1, hi + .006, v1), "rubber", .004)
        y = (lo + hi) / 2
        v = np.array([(q, y, z0), (k, y, z0), (k, y, z1), (q, y, z1)]); glass.append((v, np.tile([0, s, 0.], (4, 1)), np.zeros((4, 2)), np.array([(0, 1, 2), (0, 2, 3)]) if s < 0 else np.array([(0, 2, 1), (0, 3, 2)])))
    g = [np.concatenate([q[i] for q in glass]) for i in range(3)] + [np.concatenate([q[3] + 4 * i for i, q in enumerate(glass)])]
    p.box((b - .16, min(y1, y1 + s * .03), .55), (b - .06, max(y1, y1 + s * .03), .60), "black", .01)
    p.box((a + .10, min(y0, y0 - s * .012), .22), (b - .10, max(y0, y0 - s * .012), .74), "liner", .004)      # padded inside
    return p, g


def rotor(p):
    """The head: hub, four arms, dampers, and the blades: 16.4 m across, twisted, bent upwards, with their tips swept back."""
    p.lathe([(.10, -.75), (.11, -.15), (.24, -.12), (.26, .0), (.26, .10), (.17, .14), (.15, .22), (.0, .24)], (0, 0, 0), (0, 0, 1), "steel", 22)
    p.lathe([(.18, -.42), (.36, -.40), (.38, -.36), (.36, -.32), (.18, -.30)], (0, 0, 0), (0, 0, 1), "alloy_dark", 22)
    for i in range(4):
        t = turn_z(i * math.pi / 2)
        k = dict(turn=t)
        for lo, hi, look, bevel in (((.18, -.10, -.05), (.62, .10, .09), "steel", .025), ((.60, -.085, -.045), (1.02, .085, .075), "black", .03), ((1.0, -.12, -.012), (1.35, .12, .035), "alloy_dark", .01)):
            q = Parts(); q.box(lo, hi, look, bevel)
            for key, l in q.of.items():
                for v, n, u, f in l: p.of.setdefault(key, []).append((v @ t.T, n @ t.T, u, f))
        a = lambda *q: tuple(t @ np.array(q, float))
        tube(p, [a(.22, .20, .03), a(.80, .15, .03)], [.05, .035], "steel", 10)
        tube(p, [a(.30, -.17, -.36), a(.62, -.17, -.02)], .022, "steel", 8)
        spans = []
        for q in (1.30, 1.75, 2.6, 4.0, 5.6, 7.0, 7.65, 8.16):
            twist = math.radians(9 - 1.9 * q); back = max(0., q - 7.65) * .36
            spans.append((a(q, .265 - back, .012 + (q - 1.3) * CONE), .53 if q < 7.7 else .46, .055 if q < 2 else .05, t @ np.array([0, -math.cos(twist), -math.sin(twist)]), t @ np.array([0, -math.sin(twist), math.cos(twist)])))
        airfoil(p, spans, "blade")


def tail_rotor(p):
    p.lathe([(.0, .12), (.07, .11), (.09, .04), (.09, -.18)][::-1], (0, 0, 0), (0, 0, 1), "steel", 14)
    for i in range(4):
        t = turn_z(i * math.pi / 2); a = lambda *q: tuple(t @ np.array(q, float))
        airfoil(p, [(a(.05, .06, .03), .12, .04, t @ np.array([0, -1., 0]), (0, 0, 1)), (a(.55, .12, .03), .24, .03, t @ np.array([0, -1., 0]), (0, 0, 1))], "blade")


# ---------------------------------------------------------------- pictures
W, H, PX = 4096, 2048, 256                                    # 256 pixels a metre
SIDE_H, TOP_H = 900, 360                                      # rows: the side, the top, the belly, then the tiles
X0 = MAST - 15.6                                              # metres: the picture's left edge
TILE_Y = SIDE_H + 2 * TOP_H
LOOKS = {"black": ((30, 30, 31), .62, 0), "gloss": ((14, 15, 16), .18, 0), "rubber": ((24, 24, 25), .85, 0), "alloy": ((150, 150, 148), .4, 1), "alloy_dark": ((74, 75, 74), .5, .7), "steel": ((92, 93, 92), .45, .8),
         "glass": ((13, 17, 20), .07, 0), "glass_solid": ((13, 17, 20), .07, 0), "seat": ((92, 26, 22), .9, 0), "dash": ((38, 39, 38), .75, 0), "liner": ((54, 57, 52), .9, 0), "under": ((10, 10, 10), .95, 0), "screen": ((16, 40, 36), .3, 0),
         "lens_red": ((190, 12, 8), .2, 0), "green": ((8, 150, 70), .2, 0), "red_led": ((200, 16, 10), .2, 0), "led_red": ((150, 20, 14), .3, 0), "led": ((235, 236, 230), .15, 0), "burnt": ((44, 38, 34), .8, .3), "paint2": ((60, 62, 53), .72, 0),
         "floor": ((50, 51, 49), .82, .1), "blade": ((34, 35, 35), .7, 0)}
NAMES = list(LOOKS)
parts.TILES = NAMES + ["-"] * (32 - len(NAMES))
parts.GLASS = set()


def noise(w, h, cell, seed, lo=0., hi=1.):
    r = np.random.default_rng(seed); s = Image.fromarray((r.random((max(2, h // cell + 2), max(2, w // cell + 2))) * 255).astype(np.uint8))
    return np.asarray(s.resize((w, h), Image.BICUBIC), np.float32) / 255 * (hi - lo) + lo


def pictures(folder):
    random.seed(4)
    line = Image.new("L", (W, H), 0); g = ImageDraw.Draw(line)               # seams: dark, and dents in the bumps
    rivet = Image.new("L", (W, H), 0); rv = ImageDraw.Draw(rivet)
    soot = Image.new("L", (W, H), 0); so = ImageDraw.Draw(soot)
    U = lambda d: (MAST - d - X0) * PX
    sy = lambda z: SIDE_H - 20 - z * PX
    def seam(pts, y, closed=False, w=3):
        q = [(U(d), y(v)) for d, v in pts]; q = q + q[:1] if closed else q; g.line(q, fill=255, width=w)
        for (a, b), (c, d) in zip(q, q[1:]):
            n = max(1, int(math.hypot(c - a, d - b) / 11)); ex, ey = (c - a) / max(1, math.hypot(c - a, d - b)), (d - b) / max(1, math.hypot(c - a, d - b))
            for i in range(n):
                for o in (8, -8): px, py = a + (c - a) * (i + .5) / n - ey * o, b + (d - b) * (i + .5) / n + ex * o; rv.ellipse((px - 1.6, py - 1.6, px + 1.6, py + 1.6), fill=255)
    rect = lambda a, b, c, d, y, w=3: seam([(a, c), (b, c), (b, d), (a, d)], y, True, w)
    # the side: frames, stringers, doors, hatches
    for d in (.55, 1.05, 2.95, 4.2, 6.35, 7.4, 8.1, 8.8, 9.6, 10.4, 11.3, 12.2, 13.0): seam([(d, .02), (d, float(top(MAST - d)) - .05)], sy)
    for z, a, b in ((.42, 6.35, 12.2), (.95, 6.35, 11.3), (1.35, 6.35, 9.6), (.55, .55, 1.7), (1.78, 2.3, 7.8)): seam([(a, z), (b, z * (1 if z < 1.5 else 1))], sy)
    rect(1.75, 2.86, .22, 1.70, sy, 5); rect(3.06, 4.04, .84, 1.68, sy, 4); rect(3.10, 3.60, .30, .66, sy); rect(8.2, 8.7, .55, .95, sy); rect(9.0, 9.45, .5, .8, sy); rect(10.0, 10.3, .6, .8, sy)
    rect(5.2, 6.2, 1.80, 2.32, sy, 4); rect(6.25, 7.3, 1.80, 2.32, sy, 4); rect(3.0, 4.6, 1.86, 2.2, sy, 4)
    for t in (.2, .5, .8): seam([(12.95 + 1.35 * t + .08, .75 + 2.35 * t), (14.45 + .62 * t - .06, .75 + 2.35 * t)], sy)
    seam([(14.05, .9), (14.75, 2.95)], sy)
    # the top and the belly, half of each: y = 0 is their upper edge
    for k in (0, 1):
        ty = lambda y, k=k: SIDE_H + k * TOP_H + 8 + y * PX
        for d in (.55, 1.05, 2.0, 2.95, 4.2, 5.2, 6.35, 7.4, 8.1, 8.8, 9.6, 10.4, 11.3, 12.2): seam([(d, 0), (d, 1.3)], ty)
        for y in (.32, .85): seam([(2.4, y), (9.6, y)], ty)
        if k: rect(5.0, 5.6, .0, .28, ty, 4); rect(7.0, 7.5, .35, .75, ty); rect(9.0, 9.5, 0, .3, ty)
        else: rect(3.1, 4.4, .0, .6, ty, 4); rect(5.6, 6.6, .0, .6, ty, 4)
    # soot behind the exhausts, along the tail; oil runs down from the engines
    for d in np.linspace(8.3, 12.6, 40):
        r = .30 + (d - 8.3) * .10; so.ellipse((U(d) - r * PX, sy(1.75 - (d - 8.3) * .13) - r * PX * .6, U(d) + r * PX, sy(1.75 - (d - 8.3) * .13) + r * PX * .6), fill=int(150 * (1 - (d - 8.3) / 4.6)))
    for _ in range(60):
        d = random.uniform(4.6, 8.4); z = random.choice((1.80, .95, .42)); l = random.uniform(.1, .5); so.line([(U(d), sy(z)), (U(d + random.uniform(0, .04)), sy(z - l))], fill=random.randint(40, 110), width=random.randint(2, 7))
    for _ in range(70):
        k = random.randint(0, 1); d = random.uniform(2, 11.5); y = random.uniform(0, 1); l = random.uniform(.2, 1.2); q = SIDE_H + k * TOP_H + 8 + y * PX; so.line([(U(d), q), (U(d + l), q + random.uniform(-4, 4))], fill=random.randint(30, 90), width=random.randint(2, 8))
    soot = np.asarray(soot.resize((W // 4, H // 4)).filter(ImageFilter.GaussianBlur(4)).resize((W, H), Image.BILINEAR), np.float32) / 255
    seams_ = np.asarray(line, np.float32) / 255; near = np.asarray(line.filter(ImageFilter.GaussianBlur(9)), np.float32) / 255; riv = np.asarray(rivet, np.float32) / 255
    big, mid, fine = noise(W, H, 420, 1, -1, 1), noise(W, H, 60, 2, -1, 1), noise(W, H, 4, 3, -1, 1)
    base = np.array([60, 62, 53], np.float32)
    tone = 1 + .10 * big + .06 * mid + .035 * fine - .35 * near - .55 * seams_ - .45 * soot + .12 * riv
    dust = np.zeros((H, W), np.float32); yy = np.arange(SIDE_H)[:, None]; dust[:SIDE_H] = np.clip((yy - (SIDE_H - 20 - .55 * PX)) / (.55 * PX), 0, 1) * .16 * (1 + mid[:SIDE_H]); dust[SIDE_H + TOP_H:TILE_Y] = .10 * (1 + mid[SIDE_H + TOP_H:TILE_Y])
    a = base * tone[..., None] * (1 - dust[..., None]) + np.array([104, 94, 76], np.float32) * dust[..., None]
    rough = np.clip(.70 + .06 * mid + .05 * fine + .10 * soot - .10 * big, .35, 1); metal = np.zeros((H, W), np.float32)
    chips = np.clip((mid + fine * .8 + near * 2.2 - 2.05) * 4, 0, 1); a = a * (1 - chips[..., None]) + np.array([112, 112, 106], np.float32) * chips[..., None]; metal += chips * .6
    occ = np.clip(1 - .5 * seams_ - .25 * near, 0, 1)
    bump = -3.0 * near - 5.0 * seams_ + 1.6 * riv + .25 * fine + 1.2 * mid
    # words and marks, drawn small so that nothing reads backwards on the other side: a white bar and a hatch's red frame
    img = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)); g = ImageDraw.Draw(img)
    for d, z in ((1.95, .95), (4.3, .62)):
        g.polygon([(U(d), sy(z)), (U(d + .10), sy(z)), (U(d + .05), sy(z + .09))], outline=(150, 40, 30), width=2)
    g.rectangle((U(11.0), sy(.72), U(10.94), sy(.50)), fill=(26, 27, 24)); g.rectangle((U(12.05), sy(.86), U(11.99), sy(.40)), fill=(150, 128, 40))
    a = np.asarray(img, np.float32).copy()
    th = (H - TILE_Y) / 4
    for i, n in enumerate(NAMES):
        c, r, me = LOOKS[n]; x0, y0 = int(i % 8 * W / 8), int(TILE_Y + i // 8 * th); s = np.s_[y0:int(y0 + th) + 1, x0:x0 + W // 8]; k = .04 if n in ("glass", "glass_solid", "gloss", "led", "screen") else 1
        a[s] = np.array(c, np.float32) * (1 + (.12 * mid[s] + .10 * fine[s] + .10 * big[s])[..., None] * k); rough[s] = np.clip(r + .07 * (mid[s] + fine[s]) * k, .04, 1); metal[s] = me; occ[s] = 1; bump[s] = (fine[s] * .7 + mid[s]) * k
        if n == "seat": bump[s] += np.sin(np.arange(bump[s].shape[1]) * .35)[None] * 1.5
        if n == "liner": q = np.indices(bump[s].shape); bump[s] += -6 * ((q[0] % 27 < 3) | (q[1] % 64 < 3)); a[s] *= (1 - .3 * ((q[0] % 27 < 2) | (q[1] % 64 < 2)))[..., None]
        if n == "floor": q = np.indices(bump[s].shape); bump[s] += 3 * (((q[0] + q[1]) % 12 < 3) & (q[0] % 12 < 8)); 
        if n == "screen": q = np.indices(rough[s].shape); a[s] += np.array([20, 120, 90]) * (((q[0] % 14 < 3) & (np.sin(q[1] * .13 + q[0] // 14) > 0)))[..., None]
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(f"{folder}/helicopter_albedo.jpg", quality=90)
    Image.fromarray((np.dstack([occ, np.clip(rough, 0, 1), np.clip(metal, 0, 1)]) * 255).astype(np.uint8)).resize((2048, 1024), Image.LANCZOS).save(f"{folder}/helicopter_orm.jpg", quality=88)
    dx, dy = np.gradient(bump, axis=1), np.gradient(bump, axis=0); n = np.dstack([-dx * .35, dy * .35, np.ones_like(dx)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8)).save(f"{folder}/helicopter_normal.jpg", quality=90)
    blur(f"{folder}/helicopter_blades.png"); braid(folder)


def blur(path, n=1024):
    """The turning blades as a camera sees them: at 258 turns a minute one sweeps about 14 degrees in half a frame of 1/60 s.
    Left half: the main rotor, a quarter of the disc is one blade. Right half: the small rotor, turning five times as fast."""
    out = Image.new("RGBA", (2 * n, n)); y, x = np.mgrid[0:n, 0:n].astype(np.float32); x, y = (x + .5) / n * 2 - 1, (y + .5) / n * 2 - 1
    r, t = np.hypot(x, y), np.degrees(np.arctan2(y, x)) % 90; t = np.minimum(t, 90 - t)
    for i, (R, chord, sweep, inner) in enumerate(((8.18, .53, 14, .16), (1.68, .25, 62, .18))):
        across = np.degrees(chord / np.maximum(r * R, .2)); lo, hi = np.minimum(sweep, across), np.maximum(sweep, across)
        a = np.clip(((lo + hi) / 2 - t) / lo, 0, 1) * np.minimum(1, across / sweep); a = np.maximum(a, .05 * (r < .985))
        a *= np.clip((r - inner) * 40, 0, 1) * np.clip((.992 - r) * 160, 0, 1); tip = np.clip((r - .955) * 60, 0, 1) * np.clip((.985 - r) * 60, 0, 1) * (i == 0)
        c = np.dstack([34 + 70 * tip, 35 + 66 * tip, 35 + 30 * tip, 255 * np.clip(a * .92, 0, 1)]); out.paste(Image.fromarray(np.clip(c, 0, 255).astype(np.uint8), "RGBA"), (i * n, 0))
    out.save(path)


def braid(folder, w=256, h=512, strands=8, rows=16):
    """The rope: 4.5 cm thick, braided from thick olive yarns that go over and under each other. Once round it, and 25 cm along it."""
    y, x = np.mgrid[0:h, 0:w].astype(np.float32); u, v = (x + .5) / w * strands, (y + .5) / h * rows
    a, b = u + v, u - v; fa, fb = a % 1 - .5, b % 1 - .5; over = (np.floor(a) + np.floor(b)) % 2 == 0
    ra, rb = np.sqrt(np.clip(1 - (fa / .52) ** 2, 0, 1)), np.sqrt(np.clip(1 - (fb / .52) ** 2, 0, 1)); high = np.where(over, ra * (.72 + .28 * np.cos(np.pi * fb)), rb * (.72 + .28 * np.cos(np.pi * fa)))
    yarn = np.where(over, np.sin((a * .5 - b * 4) * np.pi * 2), np.sin((b * .5 + a * 4) * np.pi * 2)); r = np.random.default_rng(5); fuzz = r.standard_normal((h, w)).astype(np.float32)
    deep = np.clip(high, 0, 1); tone = (.35 + .65 * deep) * (1 + .10 * yarn + .07 * fuzz)
    Image.fromarray(np.clip(np.array([92, 90, 66], np.float32) * tone[..., None], 0, 255).astype(np.uint8)).save(f"{folder}/helicopter_rope.jpg", quality=92)
    bump = deep * 7 + yarn * .8; dx, dy = (np.roll(bump, -1, 1) - np.roll(bump, 1, 1)) / 2, (np.roll(bump, -1, 0) - np.roll(bump, 1, 0)) / 2
    n = np.dstack([-dx * .5, dy * .5, np.ones_like(dx)]); n /= np.linalg.norm(n, axis=2, keepdims=True); Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8)).save(f"{folder}/helicopter_rope_normal.jpg", quality=92)


# ---------------------------------------------------------------- putting it together
def tiles_uv(uv):
    """Parts puts its tiles in the upper half of a picture of its own; here they are the lowest rows."""
    return np.stack([uv[:, 0], (TILE_Y + uv[:, 1] * 8 * (H - TILE_Y) / 4) / H], 1)


def painted(v, n, f):
    """The skin's place in the picture: from the side, from above or from below. Triangles that share a point but not a side get their own."""
    c = unit(np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])); k = np.where(np.abs(c[:, 1]) + .15 * np.abs(c[:, 0]) > np.abs(c[:, 2]), 0, np.where(c[:, 2] > 0, 1, 2))
    V, N, UV, F, o = [], [], [], [], 0
    for q in range(3):
        g = f[k == q]
        if not len(g): continue
        u, i = np.unique(g, return_inverse=True); p = v[u]; x = (p[:, 0] - X0) * PX; y = SIDE_H - 20 - p[:, 2] * PX if q == 0 else SIDE_H + (q - 1) * TOP_H + 8 + (1.3 - np.abs(np.abs(p[:, 1]) % 2.6 - 1.3)) * PX
        V.append(p); N.append(n[u]); UV.append(np.stack([x / W, y / H], 1)); F.append(i.reshape(-1, 3) + o); o += len(u)
    return np.concatenate(V), np.concatenate(N), np.concatenate(UV), np.concatenate(F)


def gather(p, extra=()):
    V, N, UV, F, o = [], [], [], [], 0
    olive = NAMES.index("paint2")
    own = [(v, n, uv, f) for l in p.of.values() for v, n, uv, f in l]
    metal = [int(uv[0, 0] * 8) + 8 * int(uv[0, 1] * 8) == olive for _, _, uv, _ in own]                   # olive things take their paint from the skin's picture
    for v, n, uv, f in [painted(v, n, f) if m else (v, n, tiles_uv(uv), f) for (v, n, uv, f), m in zip(own, metal)] + list(extra):
        V.append(v); N.append(n); UV.append(uv); F.append(f + o); o += len(v)
    return [np.concatenate(q) for q in (V, N, UV, F)]


def disc(r, half, cone=0., n=32):
    """The blur, as wide as the blades and bent like them."""
    a = np.arange(n) / n * 2 * math.pi; ring = np.stack([np.cos(a), np.sin(a)], 1) * 1.01
    s = np.concatenate([[[0, 0]], ring]); f = np.array([(0, 1 + i, 1 + (i + 1) % n) for i in range(n)])
    v = np.concatenate([s * r, (.02 + np.linalg.norm(s, axis=1) * r * cone)[:, None]], 1)
    return v, np.tile([0, 0, 1.], (n + 1, 1)), np.stack([(s[:, 0] * .5 + .5) * .5 + half * .5, s[:, 1] * .5 + .5], 1), f


def square():
    s = np.array([(-1, -1), (1, -1), (1, 1), (-1, 1)], float); return np.concatenate([s, np.zeros((4, 1))], 1), np.tile([0, 0, 1.], (4, 1)), s * .5 + .5, np.array([(0, 1, 2), (0, 2, 3)])


def write(folder, nodes):
    b = bytearray(); looks = [
        {"name": "Helicopter", "doubleSided": True, "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicRoughnessTexture": {"index": 1}}, "normalTexture": {"index": 2}, "occlusionTexture": {"index": 1}},
        {"name": "Blades", "doubleSided": True, "alphaMode": "BLEND", "pbrMetallicRoughness": {"baseColorTexture": {"index": 3}, "metallicFactor": 0, "roughnessFactor": .8}},
        {"name": "Rope", "pbrMetallicRoughness": {"baseColorTexture": {"index": 4}, "metallicFactor": 0, "roughnessFactor": .92}, "normalTexture": {"index": 5}},
        {"name": "Glass", "doubleSided": True, "alphaMode": "BLEND", "pbrMetallicRoughness": {"baseColorFactor": [.05, .065, .07, .38], "metallicFactor": 0, "roughnessFactor": .06}}]
    files = ["helicopter_albedo.jpg", "helicopter_orm.jpg", "helicopter_normal.jpg", "helicopter_blades.png", "helicopter_rope.jpg", "helicopter_rope_normal.jpg"]
    g = {"asset": {"version": "2.0", "generator": "tools/raid/helicopter.py"}, "scene": 0, "scenes": [{"nodes": []}], "nodes": [], "meshes": [], "accessors": [], "bufferViews": [], "materials": looks,
         "images": [{"uri": i} for i in files], "textures": [{"source": i, "sampler": int(i > 3)} for i in range(6)], "samplers": [{"magFilter": 9729, "minFilter": 9987, "wrapS": 33071, "wrapT": 33071}, {"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497}]}
    way = lambda a: np.stack([a[:, 1], a[:, 2], a[:, 0]], 1).astype("<f4")            # x forward, y left, z up -> +z forward, +y up
    def put(a, kind, target, comp):
        while len(b) % 4: b.append(0)
        g["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": a.nbytes, "target": target}); b.extend(a.tobytes())
        acc = {"bufferView": len(g["bufferViews"]) - 1, "componentType": comp, "count": a.size if kind == "SCALAR" else len(a), "type": kind}
        if kind == "VEC3": acc.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        g["accessors"].append(acc); return len(g["accessors"]) - 1
    for name, at, turn, prims in nodes:
        node = {"name": name, "translation": way(np.array([at]))[0].tolist()}
        if turn: node["rotation"] = turn
        if prims:
            pr = [{"attributes": {"POSITION": put(way(v), "VEC3", 34962, 5126), "NORMAL": put(way(unit(n)), "VEC3", 34962, 5126), "TEXCOORD_0": put(uv.astype("<f4"), "VEC2", 34962, 5126)}, "indices": put(f.ravel().astype("<u4"), "SCALAR", 34963, 5125), "material": m} for (v, n, uv, f), m in prims]
            g["meshes"].append({"name": name, "primitives": pr}); node["mesh"] = len(g["meshes"]) - 1
        g["nodes"].append(node); g["scenes"][0]["nodes"].append(len(g["nodes"]) - 1)
    g["buffers"] = [{"uri": "helicopter.bin", "byteLength": len(b)}]
    json.dump(g, open(f"{folder}/helicopter.gltf", "w")); open(f"{folder}/helicopter.bin", "wb").write(b)


def main():
    work, tool = sys.argv[1:3]; os.makedirs(work, exist_ok=True)
    pictures(work)
    m = body(); p = Parts(); things(p); extra = []
    for lab in m.names:
        v, n, f = m.take(lab)
        if not len(f): continue
        if lab == "paint":
            q = painted(v, n, f); extra += [q, (q[0] * [1, -1, 1], q[1] * [1, -1, 1], q[2], q[3][:, ::-1])]
        else: p.add(v - (n * .004 if lab == "glass" else 0), f, n, look=lab, mirror=True)
    skin_ = gather(p, extra); r, t = Parts(), Parts(); rotor(r); tail_rotor(t)
    lean = math.radians(20) / 2                                # the small rotor leans over, as on the real one; its axis points to the right (glTF -x)
    flat = square()                                            # only there for its material: the game makes the rope itself
    doors = [("Door" + n, (0, 0, 0), None, [(gather(q), 0), (g, 3)]) for n, (q, g) in (("Left", door(1)), ("Right", door(-1)))]
    a = np.array([0, 0, math.sin(math.radians(90) / 2 - lean), math.cos(math.radians(90) / 2 - lean)])
    write(work, [("Body", (0, 0, 0), None, [(skin_, 0)]), ("Rotor", HUB, None, [(gather(r), 0), (disc(ROTOR, 0, CONE), 1)]), ("TailRotor", TAIL_HUB, a.tolist(), [(gather(t), 0), (disc(TAIL_ROTOR, 1), 1)]), ("Rope", ROPE, None, [(flat, 2)])] + doors)
    print("triangles before:", len(skin_[3]), len(gather(r)[3]), flush=True)
    here = os.path.join(OUT, "helicopter.gltf")
    subprocess.run(["node", tool, "-i", f"{work}/helicopter.gltf", "-o", here, "-si", "0.2", "-se", "0.002", "-noq", "-kn", "-km", "-tr"], check=True)
    got = json.load(open(here))
    for im in got["images"]:
        f = os.path.basename(im["uri"]); im["uri"] = f; Image.open(f"{work}/{f}").save(os.path.join(OUT, f), **({"quality": 88} if f.endswith("jpg") else {}))
    json.dump(got, open(here, "w"), separators=(",", ":"))
    print("triangles:", sum(got["accessors"][q["indices"]]["count"] // 3 for x in got["meshes"] for q in x["primitives"]), [n["name"] for n in got["nodes"]], os.path.getsize(here[:-5] + ".bin") // 1024, "KB")


if __name__ == "__main__":
    main()
