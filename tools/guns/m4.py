"""M4A1 and SCAR-H, drawn from photographs. u = 0 is the trigger, v = 0 the centre of the barrel, mm."""
from parts import *
from parts import _frame, _lens, _finish
import realmat


def ar_grip(u, v, mat="polymer", patch="checkered", h=100, lean=22, w=29):
    """A2-pattern pistol grip: finger ledge, chequered sides, ribbed back strap, screw underneath.
    (u, v) is the middle of its top."""
    t = math.tan(math.radians(lean))
    c = lambda d: u - d * t
    loft(smooth_secs([(c(-9), v + 9, -2, w - 5, 47, 5.5), (c(6), v - 6, -9, w - 3, 43, 4.2), (c(26), v - 26, -lean, w, 40, 2.8), (c(50), v - 50, -lean, w + .5, 41.5, 2.7),
                      (c(78), v - 78, -lean, w + 1, 44.5, 2.8), (c(h - 4), v - h + 4, -lean + 4, w + 1.5, 49, 3.0)], 6), mat, 60, 2.4)
    # finger ledge
    a = math.radians(-lean)
    f = lambda d, o: (c(d) + o * math.cos(a), v - d + o * math.sin(a))
    plate([(*f(22, 12), 6), (*f(28, 25.5), 5), (*f(34, 26), 5), (*f(44, 12), 8)], w * .62, mat, 6, res=5)
    for s in (-1, 1):
        plate([(*f(18, -13), 5), (*f(16, 9), 5), (*f(h - 20, 13), 6), (*f(h - 12, -15), 6)], 1.5, patch, .65, x=s * (w * .5 - .15), res=2)
    for i in range(16):
        d = 24 + i * 4.0
        with group() as g:
            box(-1, 1, -.8, .8, w * .52, mat, .5)
        move(g.obs, u=f(d, 0)[0] - (20.3 + max(0, d - 50) * .075) * math.cos(a), v=f(d, 0)[1] - (20.3 + max(0, d - 50) * .075) * math.sin(a), rot=lean)
    b = f(h, 0)
    b = f(h - 4, 0)
    lathe([(-2, 8), (.3, 8), (.5, 7.2), (.5, 0)], "hole", (0, *b), (0, -t * .8, -1), 28)
    cap_screw((0, *b), (0, -t * .8, -1), 4.0, 1.2)
    e = f(47, 0)
    empty("Grip_R", 0, e[0], e[1], lean)


def stanag(u, v, depth=62, w=22.5, mat="aluminium", length=125, bend=9):
    """30-round aluminium magazine with its long pressed ribs."""
    set_part("Mag")
    secs = [(u, v + 14, 0, w, depth, 12), (u + .5, v - 24, 1, w, depth, 12)]
    k = 10
    pu, pv, ang = u + .5, v - 24, 1.0
    path = [(pu, pv, ang)]
    for i in range(k):
        ang += bend * 1.55 / k
        st = (length - 24) / k
        pu += st * math.sin(math.radians(ang)); pv -= st * math.cos(math.radians(ang))
        secs.append((pu, pv, ang, w, depth, 12)); path.append((pu, pv, ang))
    loft(secs, mat, 52, .8)
    side = lambda i, o: (path[i][0] + o * math.cos(math.radians(path[i][2])), path[i][1] + o * math.sin(math.radians(path[i][2])))
    for off, wd, i0 in ((-depth * .36, 3.2, 0), (-depth * .12, 8.0, 0), (depth * .15, 8.0, 0), (depth * .38, 3.2, 0)):
        for s in (-1, 1):
            o = [side(i, off - wd / 2) for i in range(i0, k)] + [side(i, off + wd / 2) for i in range(k - 1, i0 - 1, -1)]
            m = len(o)
            o = [(p[0], p[1], wd * .45) if i in (0, m // 2 - 1, m // 2, m - 1) else p for i, p in enumerate(o)]
            plate(o, 1.7, mat, .8, x=s * w * .497, res=3)
    floor_plate(pu, pv, ang, depth / 2, w + 3, mat, 5, 2.2)
    with group() as g:
        plate([(pu - 12, pv - 3.2, 1), (pu + 12, pv - 3.2, 1), (pu + 12, pv - 1), (pu - 12, pv - 1)], w - 6, mat, .5)
    move(g.obs, rot=ang, about=(pu, pv))
    rounds(u - depth / 2 + 3, v + 15, depth - 5, 4.8 if depth < 70 else 6.0, 2)
    set_part("Body")


def holo(u, v):
    """Holographic sight with its hood, buttons, battery cap and clamp. Returns the height of the ring."""
    A = "anodized"
    c = v + 37
    plate([(u - 49, v + 1, 1.5), (u + 48, v + 1, 1.5), (u + 48, v + 13, 5), (u + 40, v + 18.5, 4), (u - 44, v + 18.5, 4), (u - 49, v + 12, 3)], 31, A, 2.0, res=4)
    for s in (-1, 1):
        plate([(u - 46, v - 6, 1.4), (u + 46, v - 6, 1.4), (u + 46, v + 4, 1), (u - 46, v + 4, 1)], 5, A, 1.0, x=s * 12.6)
        plate([(u - 34, v + 6, 2), (u + 16, v + 6, 2), (u + 16, v + 13.5, 2), (u - 34, v + 13.5, 2)], 1.2, A, .5, x=s * 15.5)
        for du in (-9, 13):
            torx((s * 20.4, u + du, v + 21), (s, 0, 0), 2.6)
    # thumb-screw clamp and lever on the right
    lathe([(0, 6.4), (6, 6.4), (7, 5.2), (7, 0)], "brushed", (14.8, u - 24, v - 1), "x", 6)
    lathe([(0, 6.4), (6, 6.4), (7, 5.2), (7, 0)], "brushed", (14.8, u + 24, v - 1), "x", 40)
    plate([(u + 20, v - 4, 3), (u + 28, v - 5, 3), (u + 52, v - 2.5, 3), (u + 52, v + 2, 3), (u + 28, v + 3, 3), (u + 20, v + 2, 3)], 2.6, A, .9, x=20)
    # hood
    h = fillet([(-15.5, c - 11.5, 3), (15.5, c - 11.5, 3), (15.5, c + 13, 4), (-15.5, c + 13, 4)])
    plate(fillet([(-19.2, v + 14), (19.2, v + 14), (19.2, c + 16.2, 6), (-19.2, c + 16.2, 6)]), 46, A, 1.0, holes=[h], x=u + 4, axis="u", res=3)
    # outer guard, open at the sides
    gd = plate(fillet([(-22, v + 10), (22, v + 10), (22, c + 19.5, 8), (-22, c + 19.5, 8)]), 40, A, 1.6, holes=[fillet([(-19.8, v + 6), (19.8, v + 6), (19.8, c + 17.2, 6), (-19.8, c + 17.2, 6)])], x=u + 5, axis="u", res=3)
    cut(gd, plate([(u - 8, c - 9, 5), (u + 18, c - 9, 5), (u + 18, c + 9, 5), (u - 8, c + 9, 5)], 80, A, 0))
    for s in (-1, 1):
        cyl(-1.2, 1.6, 4.4, "rubber", (s * 7.2, u - 49, v + 9.6), (0, -1, 0), .8, 24)
    lathe([(0, 7), (3, 7), (4, 6), (4, 0)], A, (0, u + 47, v + 9), "u", 40)
    screw((0, u + 51, v + 9), "u", 5.4, .4, mat=A)
    cyl(-.3, .4, 1.8, "brushed", (15.5, u - 40, v + 10), "x", .2, 6)
    _lens("Lens", rect=fillet([(-15.6, c - 11.6, 3), (15.6, c - 11.6, 3), (15.6, c + 13.1, 4), (-15.6, c + 13.1, 4)]), u=u + 20)
    empty("Sight", 0, u + 20, c)
    return c


def birdcage(u0, u1, r, bore, mat, slots=(0, 60, 120, 240, 300), w=1.8, rings=True):
    L = u1 - u0
    p = [(u0, bore), (u0, r - .6), (u0 + 1, r)] + ([(u0 + 6, r), (u0 + 7, r - 1), (u0 + 9, r - 1), (u0 + 10, r)] if rings else [])
    fh = lathe(p + [(u1 - 2, r), (u1, r - 1.4), (u1, r * .62), (u1 - 3, r * .60), (u0 + L * .34, r * .60), (u0 + L * .30, bore)], mat, closed=True, seg=60)
    cut(fh, *[move(plate(slot(u0 + L * .38, u1 - 7, 0, w), r, mat, 0, x=r), roll=a - 90) for a in slots])
    cyl(u0 - 2, u0 + L * .3, bore + .2, "hole", seg=28, ch=0)


def m4_marks(side, text, line):
    if side == "L":
        text("M4A1 CARBINE", 86, -31, 3.0)
        text("CAL. 5.56 MM", 86, -36.5, 2.6)
        text("W 218845", 86, -42, 2.8)
        text("SAFE", -58, -27, 1.9); text("SEMI", -39, -20, 1.9); text("AUTO", -17, -27, 1.9)
    else:
        text("SAFE", -20, -36, 1.9); text("SEMI", -39, -28, 1.9); text("AUTO", -58, -36, 1.9)
        for i in range(4):
            line([(96 + i * 4, 9 - i * 5), (102 + i * 5, 5 - i * 5)], .4, 190, True)


def m4():
    realmat.stamps(m4_marks, (-110, 150, -60, 60), 14.3)
    B, S, Y = "anodized", "phosphate", "polymer"
    # upper receiver
    up = prism([(-12.6, -15), (12.6, -15), (13.4, -4, 5), (15.4, 4, 9), (13.4, 16, 6), (9.6, 21), (-9.6, 21), (-13.4, 16, 6), (-15.4, 4, 9), (-13.4, -4, 5)], -88, 127, B, 1.1)
    cut(up, plate([(24, -8.5, 2), (104, -8.5, 2), (104, 11, 3), (24, 11, 3)], 12, "hole", 0, x=15))
    rail(-86, 126, 29.5, B, base=3.4)
    plate([(-86, -15), (-68, -15), (-68, -1, 7), (-86, 1, 3)], 25.4, B, .8)
    # bolt carrier behind the port, gas key slot, cam pin
    set_part("Bolt")
    cyl(20, 108, 12.0, "bare", (0, 0, 1.6), ch=.6, seg=44)
    for i in range(3):
        cyl(-.8, .5, 2.1, "hole", (11.7, 40 + i * 15, 4.0), "x", .1, 18)
    box(84, 104, -1.8, 2.6, 2, "brushed", .5, x=11.8)
    # charging handle
    plate([(-103, -17, 3), (-96, -21, 4), (-88, -13, 3), (-84, -7), (-84, 7), (-88, 13, 3), (-96, 21, 4), (-103, 17, 3)], 7.6, B, 1.5, x=17.5, axis="v", res=3)
    for s in (-1, 1):
        for i in range(4):
            box(-101 + i * 2.2, -100 + i * 2.2, 14.6, 20.4, 5, B, .4, x=s * 17)
    set_part("Body")
    # dust cover hanging open on its rod, brass deflector, forward assist
    plate([(26, -10, 2), (102, -10, 2), (102, -31, 3), (26, -31, 3)], 1.7, S, .6, x=18.2, res=2)
    plate([(32, -14, 3), (96, -14, 3), (96, -27, 3), (32, -27, 3)], 1.4, S, .6, x=17.6, res=2)
    cyl(22, 107, 1.6, S, (17.0, 0, -9.6), seg=16)
    for u in (24, 64, 104):
        cyl(u - 3, u + 3, 2.6, B, (16.2, 0, -9.6), ch=.4, seg=18)
    plate([(24, -4, 2), (24, 15, 5), (10, 9, 6), (4, -5, 4)], 13, B, 4.2, x=13.4, res=5)
    cyl(-18, 13, 8.2, B, (15.0, 0, 4.4), (.10, 1, 0), 2.4, 40)
    lathe([(0, 4.4), (0, 5), (4, 5), (5, 7.0), (10, 7.0), (12, 5.4), (12.4, 0)], S, (13.4, -17, 4.4), (.22, -1, 0), 32)
    # lower receiver with a separate, beaded magazine well
    lo = plate([(-96, 13, 7), (-84, 14, 5), (-82, -15), (120, -15), (126, -23, 5), (122, -34, 4), (110, -38, 3), (110, -76, 2), (36, -86, 2), (36, -57, 5), (30, -52, 3), (-28, -52, 4), (-62, -52, 8), (-74, -42, 12), (-96, -10, 9)], 22.4, B, 1.4, res=3)
    plate([(37, -24, 5), (109, -24, 5), (109, -73, 2), (37, -83, 2)], 27.6, B, 2.2, res=4)
    plate([(34.5, -79.6, 1.5), (111.5, -69.2, 1.5), (111.5, -76, 2), (34.5, -86.6, 2)], 29.8, B, 1.8, res=3)
    lathe([(-97, 13), (-96, 16.6), (-83, 16.6), (-82, 13)], B, (0, 0, -3), seg=48)
    # guard, trigger, pins and controls
    plate([(37, -78, 2), (37, -82.5, 2), (-18, -87, 6), (-28, -80, 5), (-30, -52), (-25, -52), (-24, -76, 5), (-15, -82.4, 5)], 11, B, 1.2, res=3)
    t = [(0, -50), (-9, -50), (-8.6, -56, 6), (-6.2, -63, 8), (-4.4, -70, 6), (.8, -76.4, 1.8), (4.2, -77, 1.0), (2.6, -72.5, 4), (-.4, -66, 9), (-1.0, -58, 8)]
    plate(t, 7.2, S, 1.2, res=4)
    empty("Trigger", 0, 0, -67)
    for s in (-1, 1):
        axle(s * 11.2, 8, -44, 2.2); axle(s * 11.2, -17, -36.5, 2.2)
        axle(s * 11.2, -78, -23, 3.4, S); axle(s * 11.2, 116, -23, 3.4, S)
        plate(slot(112, 121, -23, 4.6), 1.2, B, .5, x=s * 11.4)
    # selector (left lever, right pin end)
    lathe([(0, 6.4), (-1.6, 6.4), (-2.2, 5.6), (-2.2, 0)], S, (-11.2, -39, -32), "x", 32)
    plate([(-44, -35, 3), (-34, -36, 3), (-18, -33.6, 2), (-18, -30, 2), (-34, -28, 3), (-44, -29, 3)], 3.4, S, 1.1, x=-14.6, res=3)
    lathe([(0, 5.0), (1.0, 5.0), (1.4, 4.4), (1.4, 0)], S, (11.2, -39, -32), "x", 28)
    box(-43.4, -34.6, -32.6, -31.4, 1.0, "dot_white", .1, x=12.4)
    # magazine release with its fence, bolt catch
    plate([(18, -46, 5), (36, -46, 5), (36, -30, 5), (18, -30, 5)], 3, B, 1.2, x=12, res=3, holes=[circle(27, -38, 5.4, 28)])
    cyl(-2, 2.6, 4.8, S, (12, 27, -38), "x", .6, 32)
    for i in range(3):
        box(23.4, 30.6, -40.6 + i * 2.2, -39.8 + i * 2.2, .9, S, .2, x=14.7)
    plate([(20, -18, 3), (32, -18, 3), (32, -32, 4), (30, -46, 3), (23, -46, 3), (22, -32, 3)], 3.2, S, 1.1, x=-13, res=3)
    for i in range(5):
        box(22.6, 31, -29 + i * 2.2, -28 + i * 2.2, .9, S, .2, x=-14.8)
    # receiver extension, castle nut, sliding stock
    cyl(-262, -95, 14.6, B, (0, 0, -3), ch=1.6, seg=56)
    lathe([(-107, 13), (-107, 17.6), (-100, 17.6), (-100, 13)], S, (0, 0, -3), seg=72, closed=True, flutes=8, flute_depth=1.6)
    lathe([(-100, 13), (-100, 16.8), (-97, 16.8), (-97, 13)], S, (0, 0, -3), seg=48, closed=True)
    st = plate([(-276, 14, 6), (-124, 14, 9), (-124, -36, 7), (-176, -39, 6), (-222, -58, 12), (-254, -124, 9), (-276, -130, 6)], 27, Y, 5.5, res=5,
               holes=[[(-254, -42, 5), (-232, -44, 8), (-252, -86, 5)]])
    loft([(-122, -6, 90, 38, 42, 3.4), (-128, -6, 90, 43, 46, 3.2), (-240, -6, 90, 43, 45, 3.2), (-262, -8, 90, 38, 42, 3.4)], Y, 60, 2.2)
    for s in (-1, 1):
        for i in range(6):                                           # the two rows of slots along the side
            plate(slot(-228 + i * 17, -215 + i * 17, -13, 2.4), 1.6, Y, .7, x=s * 21.4)
            plate(slot(-228 + i * 17, -215 + i * 17, 1, 2.4), 1.6, Y, .7, x=s * 21.6)
    plate([(-222, -34, 3), (-160, -34, 3), (-160, -46, 5), (-178, -47, 4), (-214, -58, 5)], 14, Y, 2.6, res=4)      # adjustment lever
    cyl(-56, -36, 4.2, S, (0, -168, 0), "v", .8, 24)
    rubber_pad(-290, 16, -134, 32)
    rod([(-7, -262, -124), (-9, -262, -132), (0, -262, -141), (9, -262, -132), (7, -262, -124)], 1.7, "brushed", res=4)
    ar_grip(-42, -56)
    stanag(72, -82)
    # slip ring and ribbed round handguard with its seam
    lathe([(126, 17), (127, 20), (134, 20), (136, 24), (142, 31), (146, 32.4), (149, 31), (149, 17)], B, seg=72, closed=True)
    lathe([(128, 20), (128, 22.6), (133, 22.6), (133, 20)], S, seg=60, closed=True, flutes=24, flute_depth=1.2)
    pr = [(148, 24), (148, 29.5)]
    n = 10
    p = 15.6
    for i in range(n):
        a = 150 + i * p
        pr += [(a, 30.4), (a + 1.2, 33.4), (a + 10.8, 33.4), (a + 12, 30.4), (a + p - .6, 30.4)]
    hg = lathe(pr + [(309, 28), (309, 24)], Y, (0, 0, -2), seg=96, closed=True)
    cut(hg, box(140, 320, -2.7, -1.3, 100, Y, 0), *[move(box(152, 306, 30.8, 40, 1.6, Y, 0), roll=a, about=(0, -2)) for a in (30, 60, 120, 150, 210, 240, 300, 330)])
    for i in range(n - 1):
        for a in (0, 180):
            with group() as g:
                cyl(29.4, 30.8, 3.0, "hole", (0, 164.0 + i * p, 0), "v", 0, 18)
            move(g.obs, roll=a); move(g.obs, v=-2)
    lathe([(308, 12), (308, 31), (312, 32), (314, 30), (315, 12)], S, (0, 0, -2), seg=3 * 24, closed=True)
    # barrel with its stepped grenade-launcher cut
    lathe([(120, 0), (120, 11), (306, 9.6), (376, 9.4), (378, 8.0), (404, 8.0), (406, 7.2), (432, 7.2), (434, 8.6), (488, 8.6), (490, 7.4), (496, 7.4), (496, 0)], S, seg=48)
    # front sight base: forged A-frame, bayonet lug, sling loop
    fs = plate([(319, -12, 3), (378, -12, 3), (378, 11, 3), (366, 14, 3), (367, 58, 2), (353, 63, 2), (350, 58, 2), (324, 14, 6), (319, 11, 3)], 14, S, 2.6, res=4,
               holes=[[(333, 13.5, 2), (359, 13.5, 2), (357.5, 47, 2.4), (353.5, 47, 2.4)]])
    for a in (322, 366):
        cyl(a - 5, a + 10, 12.6, S, ch=1.8, seg=44)
    for s in (-1, 1):
        plate([(350, 48), (367, 48), (368, 70, 4), (351, 70, 4)], 2.8, S, 1.0, x=s * 7.4, res=3)
    lathe([(50, 3.6), (56, 3.6), (57, 1.6), (65, 1.3), (65.4, 0)], S, (0, 359, 0), "v", 24)
    for u in (326, 370):
        both(lambda s: axle(s * 8, u, -10.6, 1.5))
    box(332, 352, -23, -10, 9, S, 1.4)
    rod([(-7, 322, -12), (-13, 322, -15), (-13, 322, -26), (0, 322, -29), (13, 322, -26), (13, 322, -15), (7, 322, -12)], 1.8, "brushed", res=4)
    cyl(140, 352, 2.4, "brushed", (0, 0, 14), seg=16)
    lathe([(486, 7), (486, 10.6), (490, 10.6), (490, 7)], S, closed=True, seg=36)
    birdcage(490, 539, 10.9, 4.0, S)
    # folded rear sight, then the holographic sight
    plate([(-80, 29.5, 1), (-46, 29.5, 1), (-46, 36, 2), (-52, 38.5, 3), (-76, 38.5, 3), (-80, 36, 2)], 23, B, 1.4, res=3)
    cyl(-13.6, 13.6, 3.0, S, (0, -52, 34), "x", .7, 20)
    lathe([(0, 5.4), (4, 5.4), (4.8, 4.4), (4.8, 0)], S, (11, -70, 34), "x", 48, flutes=12, flute_depth=.5)
    tube(-66, -61, 5.8, 1.8, S, (0, 0, 38.8), ch=.5)
    # half-inch riser, so the front sight stays out of the middle of the ring
    rail(-38, 62, 42, B, base=6.4)
    for s in (-1, 1):
        plate([(-36, 23.5, 1.6), (60, 23.5, 1.6), (60, 33, 1.6), (-36, 33, 1.6)], 4.6, B, 1.0, x=s * 12.4)
        for u in (-26, 12, 50):
            cap_screw((s * 14.6, u, 28.4), (s, 0, 0), 3.0, 1.6)
    c = holo(12, 42)
    empty("Attach_Muzzle", 0, 539, 0)
    empty("Grip_L", 0, 230, -12)
    empty("Eye", 0, -118, c)


# ------------------------------------------------------------------ SCAR-H
def scar_marks(side, text, line):
    if side == "L":
        text("MK 17", 112, -26, 4.2)
        text("CAL 7.62x51MM", 104, -36, 2.8)
        text("H1C 04471", 104, -42, 2.8)
        text("S", -44, -22, 2.6); text("1", -30, -13, 2.6); text("A", -16, -22, 2.6)
    else:
        text("S", -10, -22, 2.6); text("1", -28, -12, 2.6); text("A", -46, -22, 2.6)
        for i in range(5):
            line([(66 + i * 14, -12), (72 + i * 15, -17)], .35, 180, True)


def scar():
    realmat.stamps(scar_marks, (-110, 200, -60, 60), 17.6)
    T, A, S = "polymer_tan", "tan_metal", "phosphate"
    # monolithic aluminium upper with stepped flanks
    up = prism([(-16.5, -12), (16.5, -12), (17.4, -8, 2), (17.4, 14, 2), (15.8, 17, 2), (15.8, 25, 2), (17.4, 28, 2), (17.4, 36, 5), (11, 45, 3), (-11, 45, 3), (-17.4, 36, 5), (-17.4, 28, 2), (-15.8, 25, 2), (-15.8, 17, 2), (-17.4, 14, 2), (-17.4, -8, 2)], -86, 362, A, .9)
    cut(up, plate([(28, -3, 5), (208, -3, 5), (208, 12.5, 5), (28, 12.5, 5)], 9, "hole", 0, x=17), plate(slot(120, 208, 5, 4.2), 9, "hole", 0, x=-17))
    rail(-84, 360, 53, A)
    for s in (-1, 1):
        for u in (-76, -60, 222, 240, 350):
            torx((s * 17.2, u, 5), (s, 0, 0), 2.9)
        for u in (-70, 120, 345):
            torx((s * 17.2, u, 32), (s, 0, 0), 2.5)
    set_part("Bolt")
    plate([(34, -1.5, 3), (156, -1.5, 3), (156, 11, 3), (34, 11, 3)], 3.4, "bare", .8, x=14.8)
    cut(parts[-1], box(118, 120, -4, 14, 6, "bare", 0, x=16.4))
    box(124, 150, 1.4, 6.6, 1.4, "brushed", .4, x=16.4)
    # charging handle on the left
    lathe([(0, 6), (4, 6.4), (8, 5.4), (16, 5.0), (22, 6.4), (28, 6.6), (30, 5.0), (30.4, 0)], S, (-15, 186, 5), (-1, .16, .06), 40)
    set_part("Body")
    # rubber plugs either end of the slot, like the photograph
    plate([(18, -4, 5), (44, -4, 4), (40, 5, 4), (44, 13.5, 4), (18, 13.5, 5)], 3.6, "rubber", 1.4, x=17.2, res=3)
    plate([(158, -4, 6), (212, -2, 6), (212, 12, 6), (158, 13.5, 6)], 3.6, "rubber", 1.4, x=17.2, res=3)
    cyl(-1, 1.4, 3, S, (17.6, 186, 5), "x", .4, 24)
    # rails at three, six and nine o'clock
    for s in (90, 270):
        rail(256, 360, 25.0, S, roll=s, about=5, base=1.0)
    rail(182, 360, 24.5, S, roll=180)
    plate([(176, -13), (362, -13), (362, -20, 3), (182, -20, 6)], 26, A, 1.6)
    # polymer lower with flared well
    lo = plate([(-84, -12), (170, -12), (176, -20, 4), (152, -28, 5), (146, -74, 3), (58, -76, 3), (56, -50, 6), (-6, -46), (-50, -46, 8), (-84, -30, 8)], 29, T, 2.2, res=4)
    plate([(60, -20, 5), (147, -20, 5), (144, -70, 3), (60, -73, 3)], 35, T, 3.2, res=5)
    plate([(57, -68, 1.5), (147, -65.5, 1.5), (147, -73, 2), (57, -76, 2)], 37.4, T, 2.0, res=3)
    for s in (-1, 1):
        for i in range(4):
            plate([(74 + i * 17, -34, 3), (84 + i * 17, -34, 3), (84 + i * 17, -62, 3), (74 + i * 17, -62, 3)], 1.8, T, .8, x=s * 17.4, res=3)
        # selector: round boss and lever on both sides
        lathe([(0, 9), (1.4 * s, 9), (2.2 * s, 8), (2.2 * s, 0)], T, (s * 14.2, -28, -22), "x", 40)
        lathe([(0, 5.6), (3.4 * s, 5.6), (4.2 * s, 4.8), (4.2 * s, 0)], S, (s * 14.6, -28, -22), "x", 32)
        plate([(-54, -24.4, 2), (-28, -26, 3), (-20, -24, 3), (-20, -20, 3), (-28, -18, 3), (-54, -20, 2)], 2.8, S, 1.0, x=s * 18.2, res=3)
        # magazine release in its fence
        plate([(36, -40, 5), (58, -40, 5), (58, -18, 5), (36, -18, 5)], 2.8, T, 1.2, x=s * 15.2, res=3, holes=[circle(47, -29, 6.4, 30)])
        cyl(-2, 2, 5.8, S, (s * 15.6, 47, -29), "x", .7, 32)
        axle(s * 14.5, 8, -32, 2.6, S); axle(s * 14.5, 164, -18, 4.0, S); axle(s * 14.5, -72, -22, 4.0, S)
    plate([(58, -70, 3), (58, -75, 2), (52, -84, 6), (-2, -86, 9), (-10, -76, 6), (-10, -46), (-5, -46), (-5, -73, 5), (1, -81.4, 6), (49, -79.6, 5), (52, -72, 4)], 13, T, 1.8, res=3)
    t = [(2, -44), (-8, -44), (-7.6, -51, 6), (-5.4, -58, 8), (-3.6, -66, 6), (1.8, -73, 1.8), (5, -73.6, 1.0), (3.4, -69, 4), (.4, -62, 9), (.6, -52, 8)]
    plate(t, 7.4, S, 1.2, res=4)
    empty("Trigger", 0, 1, -62)
    ar_grip(-32, -50, T, "checkered_tan", h=104, lean=24, w=30)
    # straight 20-round magazine, painted to match
    M = "tan_metal"
    set_part("Mag")
    loft([(103, -50, 0, 25, 84, 14), (103.5, -110, .5, 25, 84, 14), (105, -166, 1.5, 25, 84, 14)], M, 56, 1.0)
    for s in (-1, 1):
        for off, w in ((-31, 5), (-9, 14), (18, 14), (35, 4)):
            plate([(103 + off - w / 2, -82, w * .4), (103 + off + w / 2, -82, w * .4), (105 + off + w / 2, -157, w * .4), (105 + off - w / 2, -157, w * .4)], 2.2, M, 1.0, x=s * 12.3, res=3)
    floor_plate(105, -167, 1.5, 42, 28.4, M, 5, 2.4)
    rounds(64, -46, 74, 6.0, 2)
    set_part("Body")
    # folding stock: hinge, body, sliding cheek rest, butt
    plate([(-108, 44, 4), (-84, 44, 2), (-84, -32, 2), (-108, -36, 4)], 34, T, 2.4, res=4)
    for v in (-22, 34):
        cyl(v - 7, v + 7, 6.4, S, (-17, -97, 0), "v", 1, 28)
    b = plate([(-106, 40, 5), (-196, 40, 10), (-216, 22, 8), (-338, 22, 5), (-338, -126, 6), (-300, -126, 10), (-254, -62, 14), (-240, -42, 10), (-106, -34, 5)], 33, T, 6.5, res=6)
    plate([(-122, 42, 8), (-206, 42, 9), (-218, 24, 6), (-218, 8, 6), (-122, 8, 6)], 37, T, 5, res=5)
    for s in (-1, 1):
        cut(b, plate([(-318, 10, 5), (-236, 10, 5), (-236, -26, 8), (-262, -50, 8), (-304, -108, 7), (-318, -108, 5)], 3.0, T, 1.2, x=s * 16.6, res=3))
        plate(slot(-226, -124, -14, 5), 2.2, T, 1.0, x=s * 16.4, res=3)
        torx((s * 16.6, -250, 2), (s, 0, 0), 3.4); torx((s * 18.4, -134, 26), (s, 0, 0), 3.0)
        cyl(-2, 2, 6, S, (s * 15.4, -300, -32), "x", .8, 28)
        lathe([(-1, 8.6), (.8, 8.6), (1.2, 7.8), (1.2, 5.6), (-.4, 5.4), (-.4, 0)] if s > 0 else [(1, 8.6), (-.8, 8.6), (-1.2, 7.8), (-1.2, 5.6), (.4, 5.4), (.4, 0)], S, (s * 16.6, -146, -20), "x", 36)
    cyl(-23, 23, 5, S, (0, -228, 14), "x", 1, 28)
    rubber_pad(-352, 23, -128, 33)
    # barrel, adjustable gas block with folding sight, three-prong muzzle
    lathe([(350, 0), (350, 13), (372, 13), (374, 10.4), (560, 9.4), (560, 0)], S, seg=48)
    gb = plate([(362, -15, 4), (404, -15, 4), (404, 12, 4), (398, 34, 4), (366, 40, 4), (362, 36, 3)], 24, S, 2.8, res=4)
    cyl(398, 416, 7.6, S, (0, 0, 24), ch=1.6, seg=48, flutes=10, flute_depth=.8)
    both(lambda s: axle(s * 12, 372, -8, 2.0)); both(lambda s: axle(s * 12, 394, -8, 2.0))
    # sight folded down along the block
    plate([(364, 38, 2), (400, 33, 2), (402, 44, 3), (392, 50, 4), (368, 52, 4)], 19, S, 1.8, res=3)
    cyl(-12, 12, 3.4, S, (0, 371, 42), "x", .8, 24)
    box(378, 398, 48, 52.4, 7, S, 1)
    birdcage(556, 612, 11.6, 5.0, S, slots=(0, 72, 144, 216, 288), w=2.4, rings=False)
    lathe([(548, 9), (548, 12.4), (556, 12.4), (557, 11), (557, 9)], S, closed=True, seg=72, flutes=16, flute_depth=.6)
    # folded rear sight + tube red dot
    plate([(-82, 53, 1), (-48, 53, 1), (-48, 59, 2), (-54, 62, 3), (-78, 62, 3), (-82, 59, 2)], 23, S, 1.4, res=3)
    cyl(-13.4, 13.4, 3.0, S, (0, -54, 57.5), "x", .7, 20)
    c = red_dot(18, 53)
    empty("Attach_Muzzle", 0, 612, 0)
    empty("Grip_L", 0, 286, -8)
    empty("Eye", 0, -118, c)


GUNS = {"m4": m4, "scar": scar}
