"""SVD Dragunov with its PSO-1 scope, drawn from photographs. u = 0 is the trigger, v = 0 the centre of the barrel, mm."""
from parts import *
from parts import _frame
import ak47 as A
import realmat


def scope_glass(u_rear, r_rear, u_front, r_front, c):
    """Eyepiece and objective lenses. The game looks through "Lens" while aiming."""
    lathe([(0, r_front), (1.5, r_front * .8), (2.2, 0)], "glass", (0, u_front, c), "u", 48)
    g = lathe([(0, r_rear), (.01, r_rear)], "glass", (0, u_rear, c), "u", 64)
    g["part"] = "Lens"
    empty("Sight", 0, u_rear, c)


def turret(at, axis, r, h, marks=True, mat="anodized"):
    """Knurled scope drum with a lock screw and white index marks."""
    lathe([(0, r * .92), (1, r), (h * .28, r), (h * .28 + .6, r * .93)] + [(h * .30, 0)], mat, at, axis, 56)
    M = _frame(axis, at)
    p = tuple(M @ V((0, 0, h * .28)) / MM)
    cyl(0, h * .62, r * .97, mat, p, axis, .9, 88, flutes=22, flute_depth=r * .045)
    q = tuple(M @ V((0, 0, h * .9)) / MM)
    screw(q, axis, r * .52, .6, turn=35)
    if marks:
        for i in range(24):
            a = 2 * math.pi * i / 24
            t = tuple(M @ V((r * math.cos(a), r * math.sin(a), h * .15)) / MM)
            d = M.to_3x3() @ V((math.cos(a), math.sin(a), 0))
            cyl(-.3, .25, .42, "dot_white", t, tuple(d.normalized()), .1, 8)


def marks(side, text, line):
    if side == "L":
        text("★", 206, -14, 6)
        text("1971", 186, -14, 4.2)
        text("ВК 0385", 158, -26, 4.2)
    else:
        text("П", 74, -1, 3.6)
        text("О", 71, -20, 3.6)
        for r, w, lv in ((99, .8, 240), (102, .5, 190), (96, .4, 140)):
            line([(-36 + r * math.cos(math.radians(a)), -7.5 + r * math.sin(math.radians(a))) for a in np.arange(-10.5, 7.5, .5)], w, lv, True)


def svd():
    realmat.stamps(marks, (-110, 240, -50, 50))
    S, W, D = "black", "darkwood", "anodized"
    # milled receiver with lightening cuts
    r = prism([(-16, 7), (-16, -32, 2), (16, -32, 2), (16, 7)], -84, 236, S, .8)
    cut(r, box(100, 194, -60, -4, 25.6, S, 0))
    for s in (-1, 1):
        cut(r, plate([(104, -24, 3), (190, -24, 3), (190, -12, 3), (104, -12, 3)], 2.4, S, .9, x=s * 16.4, res=3))
        box(-78, 206, 5.2, 7.6, 2.2, S, .4, x=s * 16.2)
        for u, v in ((222, 0), (222, -22), (208, -22), (-66, -10), (-66, -24)):
            rivet(s * 16, u, v, 2.8)
        for u, v, rr in ((-1, -17, 3.2), (27, -17, 3.2), (60, -26, 2.6)):
            axle(s * 16.1, u, v, rr)
    # cover: the AK's, longer
    rings = [(-80 + 24 * (1 - math.cos(t * math.pi / 2)) * .55 + 24 * t * .45, 9 + 23.5 * math.sin(t * math.pi / 2) ** .85, 15.7 - 2 * (1 - math.sin(t * math.pi / 2)), 0) for t in (i / 12 for i in range(13))]
    mk = {204.0: 0, 202: 0, 201: .55, 194: .55, 193: 0}
    for r0 in (20, 172):
        for d, h in ((-3.6, 0), (-2.6, .3), (-1.4, .6), (1.4, .6), (2.6, .3), (3.6, 0)):
            mk[r0 + d] = h
    rings += [(u, 32.5, 15.7, mk[u]) for u in sorted(mk)]
    c = skin([A._cover_ring(u, t, w, bump_=b) for u, t, w, b in rings], S)
    cut(c, plate([(56, -5), (196, -5), (196, 10), (192, 18, 5), (96, 18, 5), (84, 12.2, 3), (56, 12.2, 2)], 26, S, 0, x=16))
    with group() as g:                                                   # bolt sits further forward than the AK's
        A.bolt()
    move(g.obs, u=44)
    set_part("Bolt")
    box(160, 194, 6, 17, 17, "bare", .8, x=1)
    set_part("Body")
    lathe([(-4, 4.6), (1.0, 4.6), (2.4, 3.8), (3.0, 0)], "brushed", (0, -78, 14.5), (0, -1, .25), 24)
    A.controls()
    # ten-round magazine, pressed in a waffle pattern
    set_part("Mag")
    P = "black"
    arc = (900, -20, 752.5, 181, 188.6)
    at = curved_mag(arc, 25, 42.5, P, spine=1.6, square=9)
    for i, off in enumerate((-27, 0, 27)):
        for a0, a1 in ((183.0, 185.2), (185.9, 187.9)):
            for s in (-1, 1):
                o = arcband(arc[0], arc[1], arc[2] + off - 9, arc[2] + off + 9, a0, a1, 6)
                o = [(p[0], p[1], 4) if k in (0, 6, 7, 13) else p for k, p in enumerate(o)]
                q = arcband(arc[0], arc[1], arc[2] + off - 5.4, arc[2] + off + 5.4, a0 + .28, a1 - .28, 6)
                q = [(p[0], p[1], 3) if k in (0, 6, 7, 13) else p for k, p in enumerate(q)]
                plate(o, 2.8, P, 1.1, x=s * 12.3, res=3, holes=[q])
    u, v = at(arc[4])
    floor_plate(u, v, arc[4] - 180, 42.5, 29, P, 5.5, 3)
    rounds(104, -2, 76, 6.2, 2)
    set_part("Body")
    # rear sight block, leaf and gas-tube lever
    b = plate([(206, 6.5), (205, 31, 1.5), (208, 37, 2), (240, 37, 4), (248, 32, 3), (248, -12, 2), (236, -12), (236, 6.5)], 26, S, 1.6, res=3)
    cut(b, box(210, 250, 33, 40, 12.6, S, 0))
    with group() as g:
        box(206, 246, 35.6, 38.2, 11.2, S, .4)
        box(224, 233, 34.6, 39.2, 15.5, S, .6)
        nb = plate([(-6.6, 36), (6.6, 36), (6.6, 45, 1), (-6.6, 45, 1)], 3, S, .3, x=206.6, axis="u")
        cut(nb, box(200, 215, 42, 50, 1.9, S, 0))
    # two-piece ventilated handguard between steel caps
    hg = loft(smooth_secs([(250, 8, 90, 37, 52, 3.4), (260, 8.5, 90, 45, 60, 3.0), (330, 9.5, 90, 47, 60, 2.8), (430, 11, 90, 44, 54, 2.8), (530, 12.5, 90, 39.5, 48, 2.9), (545, 13, 90, 37, 45, 3.1)], 6), W, 80, 2.0)
    k = []
    for s in (-1, 1):
        for i in range(3):
            k.append(plate(slot(310 + i * 72, 344 + i * 72, 20, 4.0), 12, "hole", 0, x=s * 23.6))
            k.append(plate(slot(334 + i * 72, 368 + i * 72, 1, 4.0), 12, "hole", 0, x=s * 23.6))
        k.append(box(246, 548, 10.4, 11.4, 6, "hole", 0, x=s * 23.4))
    cut(hg, *k)
    loft([(543, 13, 90, 38.5, 46.5, 3.2), (554, 13.4, 90, 37, 44.5, 3.2)], S, 64, 1.6)
    loft([(245, 8, 90, 36, 52, 3.4), (252, 8, 90, 40, 56, 3.4)], S, 64, 1.0)
    # barrel, gas block, bare gas tube
    lathe([(236, 0), (236, 11), (556, 9.6), (560, 8.8), (782, 8.0), (782, 0)], S, seg=44)
    cyl(548, 650, 8.4, S, (0, 0, 23), seg=36)
    plate([(628, 13, 2), (628, 32, 4), (650, 32, 5), (661, 22, 5), (668, 10, 4), (668, -10, 4), (662, -13, 3), (640, -13, 3), (638, 6, 5)], 21, S, 3.2, res=4)
    cyl(624, 654, 11, S, (0, 0, 23), ch=1.4, seg=40)
    lathe([(0, 7.4), (6, 7.4), (7, 6.2), (7, 0)], S, (0, 654, 23), "u", 48, flutes=12, flute_depth=.6)
    both(lambda s: axle(s * 10.6, 648, -7, 1.8))
    rod([(-9, 664, -5), (-15, 664, -7), (-17, 664, -15), (-12, 664, -22), (0, 664, -24), (12, 664, -22), (17, 664, -15), (15, 664, -7), (9, 664, -5)], 1.6, "brushed", res=4)
    # front sight
    plate([(742, -11, 3), (770, -11, 3), (770, 9, 3), (766, 13, 4), (763, 27, 1), (750, 27, 1), (747, 13, 5), (742, 9, 3)], 16.5, S, 2.6, res=4)
    cyl(741, 772, 11, S, ch=1.6, seg=40)
    ear = [(-11.2, 25.5), (11.2, 25.5), (12.6, 34, 8), (9.6, 45.5, 6), (5.6, 49.5, 2), (4.0, 48.0, 1), (8.0, 42, 6), (9.0, 35, 5), (6.4, 29.5, 4), (-6.4, 29.5, 4), (-9.0, 35, 5), (-8.0, 42, 6), (-4.0, 48.0, 1), (-5.6, 49.5, 2), (-9.6, 45.5, 6), (-12.6, 34, 8)]
    prism(ear, 750, 763, S, 1.1)
    lathe([(26, 4.4), (31, 4.4), (31.6, 3.6), (32, 1.3), (41, 1.1), (41.4, 0)], S, (0, 756.5, 0), "v", 24)
    # long slotted flash hider
    fh = lathe([(774, 7), (775, 10.6), (782, 11.4), (788, 11.4), (790, 10.6), (866, 10.6), (869, 9.4), (869, 6.4), (790, 6.4), (782, 5)], S, closed=True, seg=56)
    cut(fh, *[move(plate(slot(800, 856, 0, 2.4), 12, S, 0, x=9), roll=a) for a in (18, 90, 162, 234, 306)])
    cyl(780, 790, 5.2, "hole", seg=28, ch=0)
    # skeleton stock cut from one board: grip, thumbhole, cheek piece
    st = plate([(-85, 4, 9), (-85, -30.5, 7), (-31, -30.5, 7), (-48, -66, 20), (-66, -117, 8), (-104, -122, 8), (-118, -106, 12), (-250, -124, 20), (-346, -130, 8), (-350, -120), (-350, -8), (-346, 0, 5), (-240, 2), (-150, 3)], 34, W, 6, res=5,
               holes=[[(-112, -22, 16), (-94, -46, 14), (-116, -88, 16), (-214, -98, 18), (-220, -30, 16)], [(-292, -34, 9), (-316, -34, 9), (-318, -84, 9), (-294, -80, 9)]])
    for s in (-1, 1):
        screw((s * 16.8, -96, -8), (s, 0, 0), 4.6, .8, turn=25)
    loft([(-138, 11, 90, 22, 22, 3.2), (-150, 12, 90, 33, 27, 2.8), (-256, 11, 90, 33, 26, 2.8), (-268, 10, 90, 22, 21, 3.2)], "rubber", 56, 3)
    for u in (-166, -240):
        rod([(-17.6, u, 6), (-18.2, u, -16), (0, u, -19.5), (18.2, u, -16), (17.6, u, 6)], 1.6, "brushed", res=3)
    plate([(-362, -132, 7), (-349, -133, 2), (-349, 0, 2), (-362, 0, 7)], 34, "rubber", 4, res=4)
    screw((0, -362, -34), (0, -1, 0), 3.6, .4); screw((0, -362, -100), (0, -1, 0), 3.6, .4, turn=60)
    # side rail and PSO-1 mount
    plate([(-40, -24, 2), (92, -24, 2), (92, -7, 2), (-40, -7, 2)], 3.2, S, .7, x=-17.4)
    prism([(-23.5, -23), (-18.6, -21), (-18.6, -10), (-23.5, -8)], -38, 90, S, .5)
    for u in (-32, 26, 84):
        rivet(-23.5, u, -15.5, 2.6, .8)
    plate([(-8, -28, 3), (72, -28, 3), (72, -4, 3), (64, 4, 6), (0, 4, 6), (-8, -4, 3)], 6.4, D, 1.4, x=-26.6, res=3)
    plate([(-8, -30, 2), (72, -30, 2), (72, -24.5, 1), (-8, -24.5, 1)], 8.5, D, 1, x=-23.8)
    lathe([(0, 7), (3, 7), (3.8, 6), (3.8, 0)], D, (-29.6, 32, -13), (-1, 0, 0), 32)
    screw((-33.2, 32, -13), (-1, 0, 0), 3.6, .7, turn=40)
    plate([(27, -17, 3), (37, -18, 3), (66, -13.5, 3), (67, -9, 3), (36, -8, 4), (27, -9, 3)], 2.6, "brushed", 1, x=-31.8, res=3)
    cc = 77
    arm = prism([(-29.8, -4), (-23.6, -4), (-23, 20, 14), (-15, 42, 8), (8, 46, 4), (8, 58, 3), (-14, 58, 8), (-28.6, 34, 16)], 2, 62, D, 1.4)
    cut(arm, plate([(14, 6, 5), (50, 6, 5), (46, 34, 5), (18, 34, 5)], 40, D, 0, x=-28))
    # scope body: eyepiece, tube, turret block, objective
    lathe([(-88, 18.8), (-88, 21.4), (-85, 22.4), (-62, 22.4), (-60, 21.6), (-46, 21.2), (-34, 17.6), (-30, 16.6), (-30, 13), (-60, 13), (-82, 18.8)], D, (0, 0, cc), closed=True, seg=72)
    eye = [(-128, 19.4), (-130, 22.6), (-126, 24.0)]
    for i in range(5):
        eye += [(-122 + i * 7, 23.2), (-119 + i * 7, 25.2)]
    lathe(eye + [(-86, 23.8), (-82, 23.2), (-82, 21.6), (-90, 19.6)], "rubber", (0, 0, cc), closed=True, seg=72)
    cyl(-34, 152, 15.2, D, (0, 0, cc), ch=1, seg=56)
    lathe([(-20, 15), (-19, 17), (-8, 17), (-7, 15)], D, (0, 0, cc), seg=60)
    plate([(2, cc - 21, 6), (66, cc - 21, 6), (66, cc + 16, 7), (2, cc + 16, 7)], 35, D, 6, res=5)
    lathe([(146, 15), (154, 17), (166, 20.6), (214, 21), (216, 20), (216, 17.8), (200, 17.4), (160, 12)], D, (0, 0, cc), closed=True, seg=72)
    for a in (172, 206):
        tube(a - 1, a + 1, 21.6, 19, D, (0, 0, cc), seg=72, ch=.4)
    turret((0, 36, cc + 14), "v", 13.6, 20)
    turret((16, 36, cc), "x", 13.6, 20)
    cyl(-30, -16, 9.4, D, (0, 48, cc - 3), "x", 1.6, 48, flutes=18, flute_depth=.5)                    # battery housing
    screw((-29.4, 48, cc - 3), (-1, 0, 0), 6.0, .7, mat=D, turn=0)
    for u in (8, 60):
        torx((13, u, cc + 13.5), (.5, 0, 1), 2.2); torx((-13, u, cc + 13.5), (-.5, 0, 1), 2.2)
    scope_glass(-84, 18.6, 206, 17.6, cc)
    empty("Attach_Muzzle", 0, 869, 0)
    empty("Grip_R", 0, -67, -80, 18)
    empty("Grip_L", 0, 372, 8)
    empty("Eye", 0, -146, cc)


GUNS = {"svd": svd}
