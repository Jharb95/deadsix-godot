"""RPK and Saiga-12: both grow out of the AK-47's receiver. Same coordinates."""
from parts import *
import ak47 as A
import realmat


def rpk_marks(side, text, line):
    A.engravings(side, lambda s, *a, **k: text({"1968": "1974", "ДС 4718": "РС 0926", "4718": "0926"}.get(s, s), *a, **k), line)


def drum(cu=84, cv=-113, r=75):
    """75-round drum from Muzz's photos: one deep pressed can, tight under the receiver. The
    cartridges lie along the barrel, so the ringed face looks at the muzzle and the back cover, with its rolled
    rim and winding key, at the trigger. Drawn facing right, then turned."""
    M, W = "black", 36.0
    set_part("Mag")
    # short feed tower, hidden in the well, with the collar that the magazine catch holds
    loft([(83, -22, 0, 24, 58, 12), (84, -48, 0, 24, 60, 12)][::-1], M, 48, .8)
    plate([(48, -34, 2), (119, -34, 2), (119, -60, 4), (49, -60, 4)], 40, M, 2.4, res=4)

    turned = group().__enter__()

    def rings(x, h, radii, w):
        """Face profile from the rim to the hub: pressed ridges, each a soft half-round."""
        out = []
        for q in radii:
            out += [(x, q + w), (x + h * .55, q + w * .72), (x + h, q + w * .28), (x + h, q - w * .28), (x + h * .55, q - w * .72), (x, q - w)]
        return out
    face = rings(W, 2.8, (62, 51, 40, 29), 3.6)
    back = rings(W + 1, 2.0, (58, 44), 3.4)
    can = [(-W - 1, 0)] + [(-x, q) for x, q in reversed(back)] + [(-W - 1, r - 6), (-W + .6, r - 1.6), (-W + 2.6, r)]
    can += [(W - 7, r), (W - 3.6, r - 1), (W - 1, r - 3.6), (W, r - 7)] + face + [(W, 18.4), (W - 1.6, 17), (W - 1.6, 0)]
    lathe(can, M, (0, cu, cv), "x", 128)
    # rolled rim where the hinged back cover closes over the can
    lathe([(-W - .6, r - 3), (-W - .8, r + 1.6), (-W + .4, r + 3.6), (-W + 2.4, r + 3.9), (-W + 4.2, r + 2.8), (-W + 4.8, r - 1)], M, (0, cu, cv), "x", 128, closed=True)
    lathe([(-W + 9, r - 1), (-W + 9.4, r + .7), (-W + 11.6, r + .7), (-W + 12, r - 1)], M, (0, cu, cv), "x", 128, closed=True)
    # slotted hub in the middle of the ringed face
    lathe([(W - 2, 11.5), (W + 1.6, 11.5), (W + 2.4, 10.6), (W + 2.4, 0)], M, (0, cu, cv), "x", 56)
    cut(parts[-1], box(cu - 6.5, cu + 6.5, cv - 3, cv + 3, 8, "hole", 0, x=W + 3))
    box(cu - 1.6, cu + 6, cv - 1.8, cv + 1.8, 3, "brushed", .5, x=W + .6)
    # winding key folded flat on the back cover
    lathe([(-W, 13), (-W - 2.6, 13), (-W - 3.6, 12), (-W - 3.6, 0)], M, (0, cu, cv), "x", 56)
    lathe([(0, 6), (-3.4, 6), (-4.2, 5), (-4.2, 0)], "brushed", (-W - 3.4, cu, cv), "x", 32)
    plate([(cu - 17, cv - 4.4, 4.2), (cu + 17, cv - 4.4, 4.2), (cu + 17, cv + 4.4, 4.2), (cu - 17, cv + 4.4, 4.2)], 2.4, "brushed", .9, x=-W - 6.6, res=3)

    def on_wall(angle):
        """Turn pieces drawn at the front of the can round to another place on its wall."""
        return lambda g: move(g.obs, rot=angle, about=(cu, cv))
    e = cu + r
    # spring latches: a bent plate frame standing off the wall, hinged on the can, hooked on the rim
    for angle in (200, 340):
        with group() as g:
            for x0 in (-12, 14):
                plate([(e - 1, cv - 11, 1), (e + 4.6, cv - 11, 2.4), (e + 4.6, cv + 11, 2.4), (e - 1, cv + 11, 1)], 3.4, M, .9, x=x0, res=3)
            for dv in (-9.4, 9.4):
                box(e + 1.4, e + 4.8, cv + dv - 1.9, cv + dv + 1.9, 29, M, .9, x=1)
            plate([(e - 1.4, cv - 13.5, 1.4), (e + 1.6, cv - 13.5, 1.4), (e + 1.6, cv + 13.5, 1.4), (e - 1.4, cv + 13.5, 1.4)], 9, M, .8, x=18, res=3)
            for dv in (-10.6, 10.6):
                rivet_at = (18, e + 1.2, cv + dv)
                lathe([(0, 2.2), (.8, 2), (1.4, 1), (1.5, 0)], M, rivet_at, "u", 16)
            plate([(e + 1.6, cv - 7, 1.4), (e + 6.2, cv - 7, 1.8), (e + 6.2, cv + 7, 1.8), (e + 1.6, cv + 7, 1.4)], 13, M, 1.1, x=-W + 7.6, res=3)
        on_wall(angle)(g)
    # hinge of the back cover at the bottom, with its pin
    with group() as g:
        plate([(e - 1.4, cv - 8, 1.4), (e + 2, cv - 8, 1.4), (e + 2, cv + 8, 1.4), (e - 1.4, cv + 8, 1.4)], 22, M, .8, x=-W + 14, res=3)
        cyl(cv - 10.5, cv + 10.5, 3.2, M, (-W + 2.5, e + 5.4, 0), "v", .5, 24)
        cyl(cv - 13, cv + 13, 1.5, "brushed", (-W + 2.5, e + 5.4, 0), "v", .4, 16)
        plate([(e, cv - 6, 1), (e + 6, cv - 6, 2), (e + 6, cv + 6, 2), (e, cv + 6, 1)], 7, M, .8, x=-W + 5.5, res=3)
    on_wall(270)(g)
    turned.__exit__()
    move(turned.obs, about=(cu, 0), yaw=90)
    rounds(54.5, -20, 56, 5.2, 1)
    set_part("Body")


def rpk():
    realmat.stamps(rpk_marks)
    realmat.GRIP_PANEL[:] = [-66.5, -91, 13.5, 12.5, 29]
    A.receiver()
    # the RPK's bulged front trunnion
    for s in (-1, 1):
        plate([(118, -26, 3), (156, -26, 2), (156, 3, 2), (118, 3, 3)], 5.6, "black", 2.2, x=s * 16.4, res=3)
        for u, v in ((126, -18), (148, -18), (148, -4)):
            rivet(s * 19.1, u, v)
    A.top_cover()
    A.bolt()
    A.controls()
    drum()
    A.front(168, "redwood", brake=False)
    A.grip()
    # club-foot stock
    loft(smooth_secs([(-96.5, -15.5, 90, 29.5, 37, 5.5), (-104, -16, 90, 31.5, 37, 4.4), (-130, -17.5, 90, 33, 37, 3.4), (-158, -20, 90, 34, 40, 3.0), (-178, -26, 90, 35, 51, 2.9), (-196, -36, 90, 36, 71, 2.8),
                      (-214, -45, 90, 37, 88, 2.8), (-240, -50, 90, 38, 98, 2.8), (-285, -53.5, 90, 38.5, 105, 2.9), (-325.5, -56.5, 90, 39, 110, 3.1)], 6), "redwood", 72, 1.2)
    A.butt_plate(-56.5, 112)
    for s in (-1, 1):
        plate([(-262, -74, 4), (-240, -74, 4), (-240, -62, 4), (-262, -62, 4)], 2, "black", .7, x=s * 18.6)
        screw((s * 19.4, -257, -68), (s, 0, 0), 3, .7, turn=15)
        screw((s * 19.4, -245, -68), (s, 0, 0), 3, .7, turn=70)
    # bipod folded back along the barrel
    tube(616, 640, 12.4, 7.4, "black", ch=1.2, seg=44)
    plate([(618, -26, 3), (638, -26, 3), (638, -8), (618, -8)], 17, "black", 1.6)
    cap_screw((0, 628, -26), (0, 0, -1), 3.4)
    for s in (-1, 1):
        lathe([(-3.4, 7), (3.4, 7), (4.2, 6), (4.2, 0)] if s > 0 else [(3.4, 7), (-3.4, 7), (-4.2, 6), (-4.2, 0)], "black", (s * 12.5, 628, -20), "x", 28)
        # pressed U-section legs
        with group() as g:
            lg = plate([(436, -24.6, 3), (628, -24.6, 3), (628, -15.6, 3), (436, -15.6, 3)], 7.4, "black", 1.4, x=s * 13.5)
            cut(lg, plate(slot(446, 612, -20.1, 2.2), 6, "black", 0, x=s * 17.4))
            plate([(424, -28, 3), (444, -28, 3), (444, -12, 3), (430, -12, 5)], 13, "black", 1.6, x=s * 14.4)
        move(g.obs, rot=1.2, about=(628, -20))
    rod([(-12, 470, -21), (0, 470, -24), (12, 470, -21)], 1.6, "brushed")
    dot_mount(4, 46.0)
    c = red_dot(8, 46.0)
    empty("Grip_L", 0, 236, -8)
    empty("Eye", 0, -125, c)


# ------------------------------------------------------------------ Saiga-12
def saiga_marks(side, text, line):
    if side == "L":
        text("САЙГА-12", 122, -10, 4.6)
        text("12 / 76", 134, -22, 3.6)
        text("Н 0204815", -44, 1.0, 2.6)
    else:
        text("12x76", 140, -10, 3.4)
        for r, w, lv in ((99, .8, 230), (102, .5, 190), (96, .4, 140)):
            line([(-36 + r * math.cos(math.radians(a)), -7.5 + r * math.sin(math.radians(a))) for a in np.arange(-10.5, 7.5, .5)], w, lv, True)


def saiga():
    realmat.stamps(saiga_marks)
    S, Y = "black", "polymer"
    # AK receiver with the wider well a shotgun shell needs
    r = prism([(-16, 7), (-16, -31.5, 3.2), (16, -31.5, 3.2), (16, 7)], -96, 158, S, .5)
    cut(r, box(47, 122, -50, -4, 27, S, 0))
    for s in (-1, 1):
        box(-90, 129, 5.2, 7.6, 2.2, S, .4, x=s * 16.2)
        plate([(42, -31.5), (128, -31.5), (128, -22, 3), (42, -22, 3)], 1.8, S, .6, x=s * 16.4)
        for u, v in ((144, 0), (138, -23), (152, -23), (-70, -10), (-70, -24), (-88, -17), (-34, -26)):
            rivet(s * 16, u, v)
        for u, v, rr in ((-1, -17, 3.4), (25, -17, 3.4)):
            axle(s * 16.1, u, v, rr)
        for u in (30.5, 40):
            rivet(s * 10, u, -31, 2.4)
    prism([(-15.5, 7), (-15.5, -30, 3), (15.5, -30, 3), (15.5, 7), (9, 13, 5), (-9, 13, 5)], -97, -86, S, 1.2)
    A.top_cover()
    A.bolt()
    A.controls()
    # moulded magazine, 8 shells
    set_part("Mag")
    arc = (560, -20, 476, 180.5, 204.5)
    at = curved_mag(arc, 25.6, 35, Y, spine=0, square=9, rib_h=1.0)
    for off in (-22, 0, 22):
        for a0, a1 in ((187.5, 193.5), (196, 202)):
            for s in (-1, 1):
                o = arcband(arc[0], arc[1], arc[2] + off - 3, arc[2] + off + 3, a0, a1, 10)
                o = [(p[0], p[1], 2.8) if i in (0, 10, 11, 21) else p for i, p in enumerate(o)]
                plate(o, 2.4, Y, 1.1, x=s * 12.6, res=3)
    loft([(83.5, -28, 0, 28.4, 72, 9), (84.5, -56, 2, 28.4, 73, 9)][::-1], Y, 48, 1.4)
    u, v = at(arc[4])
    floor_plate(u, v, arc[4] - 180, 35, 30, Y, 9, 2)
    rounds(50, -4, 64, 10.3, 2, shell="shell_red")
    set_part("Body")
    # rear sight block and leaf
    b = plate([(128, 6.5), (127, 31, 1.5), (130, 36.5, 2), (166, 36.5, 5), (190, 31.5, 4), (200, 26, 3), (203, 12, 3), (203, -10, 2), (158, -10), (158, 6.5)], 26, S, 1.6, res=3)
    cut(b, box(133, 178, 32.5, 40, 12.6, S, 0))
    with group() as g:
        box(128, 176, 35.2, 37.8, 11.2, S, .4)
        box(149, 158, 34.4, 38.8, 15.5, S, .6)
        nb = plate([(-6.6, 35.4), (6.6, 35.4), (6.6, 45.5, 1), (-6.6, 45.5, 1)], 3.0, S, .3, x=128.6, axis="u")
        cut(nb, box(120, 140, 41.8, 50, 2.6, S, 0))
    # one-piece lacquered handguard with steel caps and cooling slots
    hg = loft(smooth_secs([(162, 1, 90, 38, 56, 3.4), (172, 1, 90, 46, 64, 3.1), (210, 1.5, 90, 49.5, 68, 2.9), (290, 2, 90, 48.5, 66, 2.9), (370, 3, 90, 45.5, 61, 3.0), (400, 3.5, 90, 42.5, 57, 3.2)], 6), "redwood", 80, 2.4)
    for s in (-1, 1):
        for i in range(4):
            cut(hg, plate(slot(206 + i * 46, 236 + i * 46, 12, 3.4), 12, "hole", 0, x=s * 25.5))
        with group() as g:
            gr = loft(smooth_secs([(196, -10, 90, 4, 5, 2), (206, -10, 90, 8, 9, 2), (372, -8, 90, 8, 9, 2), (382, -8, 90, 4, 5, 2)], 4), "redwood", 24, 1)
        move(g.obs, x=s * 27.0)
        cut(hg, gr)
    loft([(399, 3.5, 90, 43.5, 58, 3.2), (408, 3.5, 90, 42, 56, 3.2)], S, 64, 1.6)
    loft([(157, 1, 90, 36, 54, 3.4), (164, 1, 90, 40, 58, 3.4)], S, 64, 1.0)
    # 12 gauge barrel, gas tube and block
    lathe([(150, 0), (150, 13), (420, 12.6), (424, 11.6), (640, 11.4), (640, 0)], S, seg=48)
    cyl(398, 452, 9.6, S, (0, 0, 24), seg=36)
    plate([(436, 13, 3), (436, 34, 4), (456, 34, 5), (468, 24, 6), (482, 12, 4), (484, -13, 4), (478, -16, 3), (446, -16, 3)], 25, S, 3.4, res=4)
    cyl(433, 458, 12, S, (0, 0, 24), ch=1.6, seg=40)
    for s in (-1, 1):
        axle(s * 12.4, 450, -8, 2.0); axle(s * 12.4, 472, -8, 2.0)
    rod([(-12, 468, -2), (-18, 468, -3), (-20, 468, -10), (-18, 468, -18), (-10, 468, -18)], 1.7, "brushed", res=4)
    # front sight tower
    plate([(570, -13, 3), (600, -13, 3), (600, 12, 3), (594, 17, 4), (591, 32, 1), (576, 32, 1), (573, 17, 5), (570, 12, 3)], 20, S, 2.8, res=4)
    cyl(568, 602, 14.6, S, ch=1.8, seg=44)
    ear = [(-11.2, 30.5), (11.2, 30.5), (12.6, 39, 8), (9.6, 50.5, 6), (5.6, 54.5, 2), (4.0, 53.0, 1), (8.0, 47, 6), (9.0, 40, 5), (6.4, 34.5, 4), (-6.4, 34.5, 4), (-9.0, 40, 5), (-8.0, 47, 6), (-4.0, 53.0, 1), (-5.6, 54.5, 2), (-9.6, 50.5, 6), (-12.6, 39, 8)]
    prism(ear, 577, 590, S, 1.1)
    lathe([(31, 4.4), (36, 4.4), (36.6, 3.6), (37, 1.4), (45.4, 1.2), (45.8, 0)], S, (0, 583, 0), "v", 24)
    # muzzle nut
    lathe([(632, 9.6), (632, 13.4), (634, 14.6), (660, 14.6), (662, 13.6), (662, 10.4), (645, 9.4)], S, closed=True, seg=80, flutes=20, flute_depth=.7)
    cyl(630, 645, 9.5, "hole", ch=0, seg=32)
    # lacquered grip with the swell of the photo rifle
    loft(smooth_secs([(-53.5, -31.0, -1, 25, 50, 4.2), (-55, -40, -7, 26, 44, 3.4), (-59, -55, -14, 28, 39, 2.8), (-64, -72, -18, 31, 41, 2.4), (-70, -90, -18, 32.5, 44, 2.4), (-77, -110, -18, 31, 43, 2.5), (-83, -126, -18, 31, 47, 2.7), (-86, -135, -16, 31, 51, 2.9)], 6), "redwood", 60, 2.6)
    screw((0, -86.5, -136.0), (0, -.28, -1), 5.0, 1.0, turn=30)
    empty("Grip_R", 0, -63.5, -77, 16)
    # tubular side-folding stock
    plate([(-122, 6, 4), (-94, 6, 2), (-94, -30, 2), (-122, -30, 6)], 26, S, 2.4, res=3)
    lathe([(-37, 6.4), (13, 6.4)], S, (0, -114, 6), "v", 28)
    axle(13, -106, -4, 3.4); axle(13, -106, -20, 3.4)
    rod([(0, -116, -3), (0, -180, -4), (0, -300, -5), (0, -322, -5)], 8.0, S, res=6, smooth=False)
    rod([(0, -112, -22), (0, -150, -34), (0, -250, -76), (0, -300, -92), (0, -322, -93)], 7.4, S, res=6)
    loft([(-190, 6, 90, 30, 28, 3.6), (-198, 7, 90, 34, 33, 3.2), (-276, 7, 90, 34, 33, 3.2), (-284, 6, 90, 30, 28, 3.6)], "rubber", 48, 2)      # cheek rest
    bt = plate([(-334, 14, 10), (-316, 14, 6), (-314, -108, 6), (-332, -114, 10), (-340, -100, 8), (-340, 0, 10)], 34, "rubber", 5, res=5)
    cut(bt, *[box(-346, -337.5, -98 + i * 11, -93 + i * 11, 40, "rubber", 0) for i in range(10)])
    empty("Attach_Muzzle", 0, 662, 0)
    empty("Grip_L", 0, 262, -4)
    empty("Sight", 0, 128, 45.4)
    empty("Eye", 0, -105, 46.2)


GUNS = {"rpk": rpk, "saiga": saiga}
