"""
AK-47 (the stamped-receiver pattern everyone pictures), drawn from photographs of a museum rifle.
u = 0 is the trigger, v = 0 is the centre of the barrel, millimetres.
"""
from gunkit import *
from parts import *
import realmat

STEEL = "black"


# ------------------------------------------------------------------ receiver
def receiver():
    # folded sheet steel: rounded lower corners, open underneath for the magazine
    r = prism([(-16, 7), (-16, -31.5, 3.2), (16, -31.5, 3.2), (16, 7)], -96, 158, STEEL, .5)
    cut(r, box(50, 113.5, -50, -4, 25.8, STEEL, 0))
    for s in (-1, 1):                                    # pressed-in dimple over the magazine
        cut(r, plate(slot(70, 91, -13, 4.0), 2.6, STEEL, 1.1, x=s * 16.2, res=3))
    # the ledge the top cover sits on
    for s in (-1, 1):
        box(-90, 129, 5.2, 7.6, 2.2, STEEL, .4, x=s * 16.2)
    # rear trunnion showing behind the cover, and its two-screw tang along the stock
    prism([(-15.5, 7), (-15.5, -30, 3), (15.5, -30, 3), (15.5, 7), (9, 13, 5), (-9, 13, 5)], -97, -86, STEEL, 1.2)
    plate([(-150, -4.6, 1), (-122, -.6, 9), (-94, 1.6), (-94, 5.0), (-122, 2.8, 9), (-150, -1.0, 1)], 13, STEEL, .7, res=2)
    screw((0, -110, 3.4), "v", 4.0, .8, turn=35)
    screw((0, -137, .4), "v", 4.0, .8, turn=-15)
    # doubled plate round the magazine well
    for s in (-1, 1):
        plate([(45, -31.5), (122, -31.5), (122, -26.5, 2), (45, -26.5, 2)], 1.6, STEEL, .5, x=s * 16.3)
    # rivets: front trunnion, trigger guard, rear trunnion
    for u, v in ((144, 0), (133, -23), (151, -23), (-70, -10), (-70, -24), (-88, -17)):
        for s in (-1, 1):
            rivet(s * 16, u, v)
    for u in (30.5, 40):
        for s in (-1, 1):
            rivet(s * 10, u, -31.0, 2.4)
    # hammer and trigger axles, with the retaining groove on their ends; full-auto sear axle
    for u, v, rr in ((-1, -17, 3.4), (25, -17, 3.4), (41, -8, 2.5)):
        for s in (-1, 1):
            lathe([(-.6 * s, rr), (.5 * s, rr), (.75 * s, rr - .35), (.75 * s, rr - 1.2), (.35 * s, rr - 1.35), (.35 * s, 0)], "brushed", (s * 16.1, u, v), "x", 24)
    # serial plate rib and spot welds of the inner rails
    for u in (-52, -30, 8, 32, 108, 122):
        for s in (-1, 1):
            cyl(-.35, .35, 2.1, STEEL, (s * 15.95, u, 2.0), "x", .3, 16)


def _cover_ring(u, top, w=15.7, bottom=6.5, n=30, bump_=0.0):
    """Half-round top cover section."""
    pts = []
    side = bottom + (top - bottom) * .30
    pts += [(w, u, bottom), (w, u, side)]
    for i in range(1, n):
        a = math.pi * i / n
        c, s = math.cos(a), math.sin(a)
        e = 2 / 2.25
        pts.append((math.copysign(abs(c) ** e, c) * (w + bump_), u, side + s ** e * (top - side + bump_)))
    pts += [(-w, u, side), (-w, u, bottom)]
    return pts


def top_cover():
    top = 31.0
    rings = []
    for i in range(13):                                       # rounded, sloping tail
        t = i / 12
        a = t * math.pi / 2
        rings.append((-91 + 25 * (1 - math.cos(a)) * .55 + 25 * t * .45, 9 + (top - 9) * math.sin(a) ** .85, 15.7 - 2.0 * (1 - math.sin(a)), 0.0))
    u = -64.0
    ribs_at = (-44, -20, 4, 28, 52, 76, 100)                  # stiffening ribs pressed across it
    marks = {128.5: 0.0, 126.5: 0.0, 125.5: .55, 119.5: .55, 118.5: 0.0}
    for r0 in ribs_at:
        for d, h in ((-3.6, 0), (-2.9, .16), (-1.9, .50), (-.8, .62), (.8, .62), (1.9, .50), (2.9, .16), (3.6, 0)):
            marks[r0 + d] = h
    for u in sorted(marks):
        rings.append((u, top, 15.7, marks[u]))
    c = skin([_cover_ring(u, t, w, bump_=b) for u, t, w, b in rings], STEEL)
    # ejection port and the slot for the charging handle
    cut(c, plate([(26, -5), (127, -5), (127, 10), (123, 17.5, 5), (72, 17.5, 5), (62, 12.2, 3), (26, 12.2, 2)], 26, STEEL, 0, x=16))
    # long rib low on the left side
    for s in (-1,):
        box(-56, 118, 11.4, 13.4, 1.4, STEEL, .6, x=s * 15.7)
    # recoil-spring button through the back
    lathe([(-4, 4.6), (1.0, 4.6), (2.4, 3.8), (3.0, 2.2), (3.0, 0)], "brushed", (0, -89, 14.5), (0, -1, .25), 24)


def bolt():
    """Bolt carrier with its curved charging handle; slides back with every shot."""
    set_part("Bolt")
    prism([(-9, 4), (12.6, 4), (13.0, 10, 2), (12.0, 17, 3), (6, 21, 5), (-6, 21, 5), (-9, 17)], 14, 74, "bare", .8)
    b = prism([(-9, 4), (11.4, 4), (11.6, 9, 3), (9.8, 17, 4), (5, 20.5, 5), (-5, 20.5, 5), (-9, 17)], 73, 126, "bare", .7)
    cut(b, plate([(82, 6, 1), (104, 6, 3), (112, 11, 2), (112, 13.5, 1), (82, 13.5, 1)], 5, "bare", 0, x=13.0))       # cam cut
    lathe([(80, 0), (80, 5.4), (118, 5.4), (119, 4.8), (123, 4.8), (123, 0)], "brushed", (6.6, 0, 9.4), "u", 24)      # bolt body
    box(106, 121, 9.0, 12.6, 2, "brushed", .4, x=12.0)                                                                    # extractor
    # handle: a swept arm ending in a rounded knob
    secs = []
    for x, u, v, r in ((11, 60, 9.2, 4.7), (16, 60, 9.4, 4.2), (20, 60.6, 10.0, 3.7), (25, 62, 11.4, 3.7), (30, 64.4, 13.2, 4.1), (35, 66.8, 15.0, 4.8), (39, 68.4, 16.3, 5.0), (42, 69.6, 17.2, 4.3), (43.8, 70.3, 17.7, 2.6), (44.4, 70.5, 17.9, .9)):
        secs.append([(x + r * .30 * math.cos(a), u + r * math.cos(a) * 1.1, v + r * math.sin(a)) for a in (2 * math.pi * i / 24 for i in range(24))])
    skin(secs, "bare")
    set_part("Body")


def controls():
    # selector lever: pressed plate with a stiffening bead and a finger tab
    lever = [(-49, -6, 4), (-46, -13.5, 6), (-32, -15.5, 6), (-22, -11.5, 6), (8, -4.4, 4), (58, .4, 2), (68, 1.2, 2), (69, 6.8, 1.5), (56, 6.8, 2), (4, 2.4, 6), (-30, 1.0, 6), (-45, .8, 5)]
    plate(lever, 1.5, STEEL, .55, x=17.7)
    plate([(-16, -7.6, 1), (4, -2.9, 1.2), (52, 2.2, 1.2), (52, 4.4, 1.2), (4, .3, 1.2), (-16, -4.6, 1)], 1.3, STEEL, .6, x=18.4)
    plate([(57, 1.4), (67.5, 2.0), (67.5, 6.0), (57, 6.0)], 6.5, STEEL, .8, x=20.2)
    lathe([(-2, 8.2), (.9, 8.2), (1.6, 7.4), (1.9, 5.0), (1.2, 4.2), (1.2, 0)], STEEL, (17.9, -36, -7.5), "x", 32)
    rivet(-16, -36, -7.5, 5.0, .9)
    # stop the lever clicks against
    rivet(16, 12, -24.5, 2.2, 1.4)
    # trigger guard: a bent strip, riveted on
    plate([(-28, -31), (-28, -33.2, .6), (-20.5, -34, 2.5), (-17.5, -64, 8), (-10, -68.6, 6), (24, -68.6, 7), (29.6, -61, 4), (30.4, -33.2, .6), (46, -33, .6), (46, -31)], 13.5, STEEL, .6,
          holes=[[(-19.5, -32.2, .6), (-16.0, -63, 6.6), (-9.6, -66.8, 5), (23.4, -66.8, 5.5), (27.9, -60.4, 3), (28.8, -32.2, .6)]])
    # magazine catch with its spring and pin
    plate([(33, -31), (47, -31), (48.6, -44, 2), (47, -58, 3), (43.6, -66.5, 2.4), (39.4, -65, 2), (40.6, -52, 4), (36, -45, 3)], 11, STEEL, 1.0, res=3)
    for i in range(6):
        box(44.6, 47.6, -62.5 + i * 2.6, -61.3 + i * 2.6, 11.6, STEEL, .3)
    cyl(-8.2, 8.2, 2.0, "brushed", (0, 40, -38), "x", .4, 18)
    for s in (-1, 1):
        plate([(32, -31), (47, -31), (45, -42, 4), (36, -42, 4)], 1.6, STEEL, .5, x=s * 7.0)
    # trigger, curved and smooth
    t = [(-1.5, -30), (-10, -30), (-9.5, -38, 6), (-6.8, -46, 8), (-5.6, -53, 6), (-1.0, -60.5, 1.8), (2.6, -61.5, 1.0), (1.4, -57, 4), (-1.4, -50, 9), (-2.2, -42, 8)]
    plate(t, 7.4, "bare", 2.0, res=4)
    empty("Trigger", 0, -1, -51)


# ------------------------------------------------------------------ magazine
CU, CV, R, A0, A1 = 291.5, 4.4, 212.0, 183.4, 236.0       # the arc it is bent along


def _mag_at(a, off=0.0):
    a = math.radians(a)
    return CU + (R + off) * math.cos(a), CV + (R + off) * math.sin(a)


def magazine(mat="gunmetal"):
    set_part("Mag")
    half = 29.5
    secs = [(*_mag_at(A0 + (A1 - A0) * i / 30), A0 + (A1 - A0) * i / 30, 24.2, half * 2, 12) for i in range(31)]
    loft(secs, mat, 56, .8)
    # pressed ribs: long ones all the way down, short ones that start lower, like the real pressing
    for off, w, a0, a1, h in ((-23.5, 4.0, 190.5, 233.2, 1.35), (-9.5, 3.8, 193.0, 230.5, 1.35), (4.0, 3.8, 193.0, 230.5, 1.35), (17.5, 4.0, 190.5, 233.2, 1.35)):
        for s in (-1, 1):
            o = arcband(CU, CV, R + off - w / 2, R + off + w / 2, a0, a1, 26)
            o = [(p[0], p[1], 1.9) if i in (0, 26, 27, 53) else p for i, p in enumerate(o)]
            plate(o, h * 2, mat, h * .95, x=s * 12.0, res=3)
    # folded seam down the front, thick spine down the back
    plate(arcband(CU, CV, R - half - 1.6, R - half + 1.5, 188, A1 - .8, 26), 9, mat, 1.0)
    plate(arcband(CU, CV, R + half - 1.5, R + half + 2.6, 187.5, A1 - .8, 26), 7.5, mat, 1.1, res=3)
    # collar at the top, front hook and rear lug
    for s in (-1, 1):
        plate(arcband(CU, CV, R - half + 2, R + half - 2, 185.6, 188.4, 4), 1.6, mat, .6, x=s * 12.3)
    plate([(_mag_at(188, half + 1)[0] - 6, -29), (_mag_at(188, half)[0] + 2, -29), (_mag_at(190, half)[0] + 2, -42), (_mag_at(190, half)[0] - 5, -39, 2)], 9, mat, .8)
    # floor plate: folded lip and the button that locks it
    u, v = _mag_at(A1)
    with group() as g:
        plate([(u - half - 3.4, v - 2.6, 1), (u + half + 3.0, v - 2.6, 1), (u + half + 3.0, v + 2.8, 1), (u - half - 3.4, v + 2.8, 1)], 27.6, mat, .9, res=2)
        plate([(u - half - 1, v - 3.5, .6), (u + half - 2, v - 3.5, .6), (u + half - 2, v - 1), (u - half - 1, v - 1)], 20, mat, .7)
        lathe([(-1.5, 0), (-1.5, 3.2), (-.5, 3.8), (1, 3.8), (1, 0)], "brushed", (0, u + 4, v - 3.6), "v", 20)
    move(g.obs, rot=A1 - 180, about=(u, v))
    # feed lips and the top two rounds, seen when it comes out
    for s in (-1, 1):
        box(56, 108, -1.5, 4.0, 1.6, mat, .5, x=s * 9.6)
        box(56, 100, 2.6, 4.4, 4.0, mat, .5, x=s * 8.2)
    for s, dv in ((1, 0.0), (-1, -7.0)):
        ax = (0, 1, .10)
        lathe([(0, 5.2), (1.2, 5.6), (1.8, 5.0), (3.2, 5.0), (3.8, 5.6), (29, 5.2), (33, 4.3), (38, 4.2), (38, 0)], "brass", (s * 2.6, 54.5, 1.6 + dv), ax, 24)
        lathe([(36, 3.9), (41, 3.9), (46, 3.2), (50.5, 1.9), (53, .8), (53.4, 0)], "copper", (s * 2.6, 54.5, 1.6 + dv), ax, 24)
    set_part("Body")


# ------------------------------------------------------------------ front half
MUZZLE_NUT = [(515.5, 4.6), (515.5, 9.6), (516.5, 10.8), (529, 10.8), (531.5, 9.4), (532.5, 7.8), (532.5, 5.4), (521, 4.6)]


def front(ds=0, wood="laminate", brake=True):
    """ds: how much longer the barrel is than the AK-47's."""
    # barrel in three steps
    lathe([(150, 0), (150, 9.0), (318, 9.0), (320, 8.2), (404, 8.2), (406, 7.6), (514 + ds, 7.6), (514 + ds, 0)], STEEL, seg=40)
    # rear sight block, hollowed under the leaf
    b = plate([(128, 6.5), (127, 31, 1.5), (130, 36.5, 2), (166, 36.5, 5), (190, 31.5, 4), (200, 26, 3), (203, 12, 3), (203, -6, 2), (158, -6), (158, 6.5)], 25, STEEL, 1.6, res=3)
    cut(b, box(133, 178, 32.5, 40, 12.6, STEEL, 0))
    for s in (-1, 1):                                                  # serrated flanks of the sight base
        plate([(133, 11, 2), (155, 11, 2), (155, 28, 3), (133, 28, 3)], 1.4, STEEL, .5, x=s * 12.6)
    # the leaf: a stepped ramp with range marks, notch plate and slider
    with group() as g:
        lf = box(128, 176, 38.6, 41.2, 11.2, STEEL, .4)
        for i in range(8):
            cut(lf, box(137 + i * 4.4, 137.6 + i * 4.4, 40.7, 42, 7.0, STEEL, 0))
        box(149, 158, 37.8, 42.2, 15.5, STEEL, .6)
        for s in (-1, 1):
            cyl(-2, 2, 3.2, STEEL, (s * 8.2, 153.5, 40.0), "x", .5, 20, flutes=10, flute_depth=.25)
        nb = plate([(-6.6, 38.8), (6.6, 38.8), (6.6, 47, 1), (-6.6, 47, 1)], 3.0, STEEL, .3, x=128.6, axis="u")
        cut(nb, box(120, 140, 44.2, 50, 1.9, STEEL, 0))
        cyl(-7.6, 7.6, 1.8, "brushed", (0, 174, 38.8), "x", .3, 16)
    move(g.obs, rot=-3.0, about=(174, 38.8))
    move(g.obs, v=-3.4)
    # lever that locks the gas tube
    lathe([(-1.5, 5.0), (2.4, 5.0), (3.0, 4.2), (3.0, 0)], STEEL, (12.8, 192, 20), "x", 28)
    plate([(188, 23.5, 3), (190, 16.5, 3), (214, 12, 2.5), (215, 16, 2)], 2.6, STEEL, .8, x=14.8, res=2)
    # upper handguard on the gas tube
    loft(smooth_secs([(204, 24.5, 90, 26, 25, 2.9), (209, 25.5, 90, 31, 25.5, 2.8), (222, 26.4, 90, 34.5, 24, 2.6), (258, 26.8, 90, 35.5, 23.5, 2.6), (296, 26.2, 90, 33.5, 22.5, 2.6), (306, 25.6, 90, 30.5, 22, 2.8)], 6), wood, 64, 1.6)
    for u in (203.5, 306.5):                                            # sheet-steel end caps
        loft([(u - 2.2, 25.2, 90, 33 if u > 300 else 30, 25.4, 2.8), (u + 2.2, 25.2, 90, 33 if u > 300 else 30, 25.4, 2.8)], STEEL, 48, .9)
    cyl(198, 372, 9.4, STEEL, (0, 0, 23.5), seg=36)
    # vent slots pressed in the bare part of the tube
    gt = tube(311, 364, 11.4, 7.6, STEEL, (0, 0, 23.5), seg=48, ch=1.4)
    k = []
    for a in (0, 60, 120, 180, 240, 300):
        with group() as h:
            k.append(plate(slot(320, 354, 0, 2.0), 8, STEEL, 0, x=12))
        move(h.obs, roll=a); move(h.obs, v=23.5)
    cut(gt, *k)
    # lower handguard, swelling into the palm
    lo = loft(smooth_secs([(158.5, -6.5, 90, 34, 39, 3.8), (168, -7.0, 90, 40, 41, 3.4), (186, -8.0, 90, 46, 43, 3.0), (212, -8.4, 90, 47.5, 42, 2.8), (238, -7.4, 90, 44.5, 40, 2.8), (270, -5.9, 90, 41, 37.5, 2.9), (298, -5.4, 90, 38.5, 36, 3.0), (309, -5.4, 90, 37, 35, 3.1)], 6), wood, 72, 1.8)
    for s in (-1, 1):                                                  # finger groove along the top edge
        with group() as g:
            gr = loft(smooth_secs([(190, 7.0, 90, 5, 4, 2), (200, 7.0, 90, 9, 8, 2), (280, 7.6, 90, 9, 8, 2), (290, 7.6, 90, 5, 4, 2)], 4), wood, 24, 1)
        move(g.obs, x=s * 24.6)
        cut(lo, gr)
    # retainer band with its rotating lock
    loft([(308.5, -5.0, 90, 40.5, 38.5, 3.2), (319, -5.0, 90, 39, 37, 3.2)], STEEL, 56, 1.4)
    loft([(311.5, -5.0, 90, 41.6, 39.6, 3.2), (315.5, -5.0, 90, 41.4, 39.4, 3.2)], STEEL, 56, .7)
    plate([(311, 8, 2), (316.5, 8, 2), (317.5, -12, 2.5), (310.5, -12, 2.5)], 2.4, STEEL, .8, x=21.2)
    lathe([(-1, 3.2), (1.6, 3.2), (2.2, 2.4), (2.2, 0)], "brushed", (21.4, 313.8, 6), "x", 24)
    # gas block, leaning back to meet the tube
    gb = plate([(360, 13, 2), (360, 33.5, 4), (381, 33.5, 5), (391, 24, 6), (405, 9.5, 4), (406, -9.5, 4), (400, -12, 3), (380, -12, 3), (376, -8, 4), (377, 6, 6), (369, 12.6, 3)], 20.5, STEEL, 3.2, res=4)
    cyl(357, 382, 11.8, STEEL, (0, 0, 23.5), ch=1.6, seg=40)
    lathe([(-1, 3.0), (.9, 3.0), (1.2, 2.4), (.5, 2.0), (.5, 0)], "brushed", (10.6, 384, 14), "x", 20)                      # drilled gas port plug
    for u in (384, 398):
        cyl(-10.8, 10.8, 1.7, "brushed", (0, u, -8.6), "x", .4, 16)
    # sling loop on the left
    rod([(-9, 388, 3), (-15, 388, 2.5), (-18, 388, -2), (-18, 388, -13), (-15, 388, -17), (-10, 388, -16), (-9, 388, -10)], 1.6, "brushed", res=4)
    # bayonet lug and cleaning rod
    plate([(424, -19, 1.5), (440, -19, 1.5), (440, -6), (424, -6)], 9, STEEL, 1.0)
    tube(422, 442, 9.8, 7, STEEL, ch=.8, seg=36)
    lathe([(318, 2.5), (506 + ds, 2.5), (507 + ds, 2.0), (510 + ds, 2.0), (511 + ds, 3.4), (524 + ds, 3.4), (526 + ds, 2.6), (526 + ds, 0)], "brushed", (0, 0, -14.6), "u", 20)
    with group() as tip:
        box(515, 520, -16, -13.2, 7.5, "hole", 0)
        # front sight: base, tower, ears, threaded post
        fs = plate([(489, -8, 3), (491, -18, 3), (507, -18, 3), (514, -10, 3), (515, 9, 3), (511, 14, 4), (509.5, 29, 1), (494.5, 29, 1), (492, 13, 5), (489, 9, 3)], 16.5, STEEL, 2.6, res=4)
        cut(fs, cyl(-12, 12, 4.2, STEEL, (0, 502, 18.5), "x", 0, 28))
        cyl(488.4, 515.6, 11.2, STEEL, ch=1.6, seg=40)
        ear = [(-11.2, 27.5), (11.2, 27.5), (12.6, 36, 8), (9.6, 47.5, 6), (5.6, 51.5, 2), (4.0, 50.0, 1), (8.0, 44, 6), (9.0, 37, 5), (6.4, 31.5, 4), (-6.4, 31.5, 4), (-9.0, 37, 5), (-8.0, 44, 6), (-4.0, 50.0, 1), (-5.6, 51.5, 2), (-9.6, 47.5, 6), (-12.6, 36, 8)]
        er = prism(ear, 495.5, 508.5, STEEL, 1.1)
        # ears narrow toward the top on the side view
        for a, b in ((495.5, -1), (508.5, 1)):
            w = plate([(a + b * 14, 36), (a, 36), (a - b * 3.4, 52), (a - b * 3.4, 60), (a + b * 14, 60)], 40, STEEL, 0)
            cut(er, w)
        lathe([(28, 4.4), (33, 4.4), (33.6, 3.8), (34.4, 1.25), (44, 1.05), (44.3, 0)], STEEL, (0, 502, 0), "v", 24)
        for i in range(4):
            with group() as g:
                box(501.6, 502.4, 31, 34, 10, STEEL, 0)
        for s in (-1, 1):
            cyl(-.8, .8, 2.6, "brushed", (s * 8.4, 497.6, 4), "x", .3, 18)
            cyl(-.8, .8, 1.9, "brushed", (s * 8.4, 506, -13), "x", .3, 18)
        # slant brake: threaded collar, detent notches, slanted scoop
        mz = 515.5
        m = lathe(MUZZLE_NUT if not brake else [(mz, 4.6), (mz, 9.6), (mz + 1.2, 10.8), (mz + 7, 10.8), (mz + 8, 10.0), (mz + 33, 9.6), (mz + 34, 8.8), (mz + 34, 5.6), (mz + 12, 5.6), (mz + 11, 4.6)], STEEL, (0, 0, 0), "u", 48, closed=True)
        if brake:
            k = box(0, 80, -60, 60, 60, STEEL, 0)
            move(k, u=mz + 22, rot=24, about=(0, 0))
            cut(m, k)
        nk = [box(mz - 2, mz + 3.4, -2, 2, 60, STEEL, 0)]
        cut(m, *nk)
        cyl(mz - 3, mz + 11, 4.7, "hole", ch=0, seg=28)
    if ds:
        move(tip.obs, u=ds)
    empty("Attach_Muzzle", 0, 515.5 + (34 if brake else 17) + ds, 0)


# ------------------------------------------------------------------ furniture
def grip(mat="bakelite"):
    # grip, moulded with a flared foot and a beaver-tail lip
    loft(smooth_secs([(-53.5, -31.0, -1, 24.5, 51, 4.4), (-54.8, -38.5, -6, 25.4, 46.5, 3.6), (-57.2, -52, -11.5, 27, 41.5, 3.0), (-61, -69, -14, 29, 40, 2.7), (-65.5, -88, -14, 30, 40.5, 2.7),
                      (-70, -109, -14, 30.5, 42, 2.8), (-73.5, -124, -14, 31.5, 45, 2.9), (-76, -134, -14, 31, 46, 3.0)], 6), mat, 56, 2.4)
    screw((0, -77.2, -135.0), (0, -.24, -1), 5.2, 1.0, turn=30)
    lathe([(-1, 8), (.4, 8), (.8, 7.2), (.8, 0)], STEEL, (0, -76.8, -134.0), (0, -.24, -1), 32)
    empty("Grip_R", 0, -61.5, -76, 13)


def stock(wood="laminate"):
    S = [(-96.5, -15.2, 90, 29.5, 36, 5.5), (-104, -16.0, 90, 31.5, 38, 4.4), (-120, -19.2, 90, 33, 41, 3.4), (-146, -25.0, 90, 33.5, 45.5, 2.9), (-172, -31.0, 90, 34, 50, 2.7),
         (-200, -36.2, 90, 35, 57.5, 2.7), (-240, -41.0, 90, 36.5, 69.5, 2.7), (-285, -46.0, 90, 38, 82, 2.8), (-325.5, -51.0, 90, 38.5, 93, 3.0)]
    loft(smooth_secs(S, 6), wood, 72, 1.2)
    sling_swivel()
    butt_plate(-51, 95)


def sling_swivel():
    with group() as g:
        plate([(-285, -88.5, 2), (-249, -80.5, 2), (-249, -78, 1), (-285, -86, 1)], 11, STEEL, .8)
        screw((0, -279.5, -86.9), (0, .2, -1), 3.6, 1.0, turn=60)
        screw((0, -254.5, -81.4), (0, .2, -1), 3.6, 1.0, turn=10)
        cyl(-8, 8, 2.6, STEEL, (0, -267, -86.5), "x", .5, 18)
        rod([(-8, -267, -86.5), (-14, -268, -88), (-16, -270, -96), (-13, -271, -102), (0, -271.5, -103.5), (13, -271, -102), (16, -270, -96), (14, -268, -88), (8, -267, -86.5)], 1.7, "brushed", res=4)


def butt_plate(cv, h):
    """Steel butt plate: ridged, with a trap door and two screws."""
    bp = loft([(-333, cv - .4, 90, 37.6, h, 3.2), (-330.5, cv - .2, 90, 39.6, h + 1, 3.1), (-325.2, cv, 90, 39.6, h + .4, 3.1)], STEEL, 72, 1.2)
    for i in range(9):
        for v in (cv + h / 2 - 18.5 + i * 2.6 - 21, cv - h / 2 + 5.5 + i * 2.6):
            cut(bp, box(-336, -332.3, v, v + 1.1, 30, STEEL, 0))
    lathe([(0, 11.5), (.7, 11.5), (1.1, 10.6), (1.1, 0)], STEEL, (0, -333, cv - 2), (0, -1, 0), 40)
    screw((0, -333, cv + h * .226), (0, -1, 0), 4.2, .6, turn=70)
    screw((0, -333, cv - h * .263), (0, -1, 0), 4.2, .6, turn=15)


def engravings(side, text, line):
    if side == "L":
        text("★", 143, -11, 6)
        text("1968", 122, -11, 4.2)
        text("ДС 4718", 98, -22.4, 4.4)
        line([(-60, 3.2), (112, 3.2)], .35, 110)
        for u in (-54, -48):
            line([(u, -26), (u + 9, -22)], .25, 130, True)
    else:
        text("АВ", 74, -1.6, 3.6)
        text("ОД", 71, -20.4, 3.6)
        text("4718", -58, -25.5, 3.2)
        # the bright arcs the selector's tab rubs into the receiver
        for r, w, lv in ((99, .9, 255), (101.5, .5, 210), (96.5, .5, 170), (92, .35, 120), (103.4, .3, 130)):
            line([(-36 + r * math.cos(math.radians(a)), -7.5 + r * math.sin(math.radians(a))) for a in np.arange(-10.5, 7.5, .5)], w, lv, True)
        for r in (12.5, 13.6):
            line([(-36 + r * math.cos(math.radians(a)), -7.5 + r * math.sin(math.radians(a))) for a in range(185, 330, 6)], .5, 150, True)


def ak47():
    realmat.stamps(engravings)
    realmat.GRIP_PANEL[:] = [-66.5, -91, 13.5, 12.5, 29]
    receiver()
    top_cover()
    bolt()
    controls()
    magazine()
    front()
    grip()
    stock()
    top = 46.0
    dot_mount(4, top)
    c = red_dot(8, top)
    empty("Grip_L", 0, 236, -8)
    empty("Eye", 0, -125, c)


GUNS = {"ak47": ak47}
