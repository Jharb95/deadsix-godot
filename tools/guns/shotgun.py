"""M870 and AA-12, drawn from photographs. Both keep plain metal sights. u = 0 is the trigger, v = 0 the
centre of the barrel, mm. (The Saiga-12 is in ak.py: it is an AK underneath.)"""
from parts import *
import realmat


def m870_marks(side, text, line):
    if side == "L":
        text("870 MAGNUM", 8, -9, 6.2)
        text("12 GA. 2 3/4 OR 3 IN.", 8, -17, 3.4)
        text("SER. D 408122 M", 72, -34, 3.2)
    else:
        text("870", -30, -8, 5)
        for i in range(6):
            line([(30 + i * 13, -30), (40 + i * 15, -36 + i)], .4, 190, True)


def m870():
    realmat.stamps(m870_marks, (-60, 160, -50, 30), 17.2)
    S, F, Y = "phosphate", "black", "polymer"
    # milled steel receiver: flat sides, round top, falling away behind the port
    r = loft([(-58, -16, 90, 25, 38, 5), (-46, -14, 90, 31, 48, 5.5), (-28, -12.5, 90, 33, 55, 6), (0, -11.5, 90, 33.5, 60, 6.5), (152, -11.5, 90, 33.5, 60, 6.5)], S, 72, 1.6)
    cut(r, plate([(28, -13, 7), (106, -13, 7), (106, 11, 7), (28, 11, 7)], 14, "hole", 0, x=17), box(18, 104, -60, -36, 23, "hole", 0))
    set_part("Bolt")
    cyl(27, 107, 12.6, "bare", (1, 0, -1), ch=.6, seg=48)
    plate([(88, -7, 2), (110, -7, 2), (110, 3, 2), (88, 3, 2)], 3, "brushed", .8, x=13.0)
    cyl(-1, .5, 1.8, "hole", (13.2, 62, -1), "x", 0, 18)
    set_part("Body")
    set_part("Lifter")
    plate([(20, -37.5, 2), (103, -37.5, 2), (103, -41, 2), (20, -40.5, 2)], 21, "brushed", .8)                 # shell lifter
    set_part("Body")
    for s in (-1, 1):
        axle(s * 16.6, -26, -26, 3.0, "phosphate"); axle(s * 16.6, 22, -30, 3.0, "phosphate")
        rivet(s * 16.7, 134, -30, 2.4, .5)
    for u in (-6, 22, 112, 138):                                                         # filled scope-mount holes
        screw((0, u, 18.3), "v", 3.0, .4, mat="phosphate", turn=u)
    # trigger plate, guard, safety
    plate([(-54, -34, 3), (62, -36, 3), (58, -47, 4), (-52, -47, 5)], 20, F, 1.8, res=3)
    plate([(-26, -36), (52, -36), (48, -66, 9), (36, -84, 10), (-12, -84, 11), (-22, -66, 8)], 13.5, F, 2.0, res=4,
          holes=[[(-19, -47.5), (45, -47.5), (42, -64, 8), (32, -79, 8), (-9, -79, 8), (-16.5, -65, 7)]])
    cyl(-13, 13, 3.8, "brushed", (0, -20, -42.5), "x", .8, 28)
    cyl(9.6, 10.6, 4.1, "dot_red", (0, -20, -42.5), "x", 0, 28)
    plate([(42, -40, 2), (56, -40, 2), (56, -46, 2), (42, -46, 2)], 24, F, 1.0)                                # action release
    t = [(3, -44), (-7, -44), (-6.6, -52, 6), (-4.6, -59, 8), (-2.8, -66, 6), (2.6, -74, 1.8), (5.8, -74.6, 1.0), (4.2, -70, 4), (1.2, -63, 9), (1.4, -54, 8)]
    plate(t, 8, F, 1.2, res=4)
    empty("Trigger", 0, 1, -62)
    # barrel with its guide ring, magazine tube, extension and clamp
    lathe([(150, 0), (150, 14.6), (166, 14.6), (180, 12.4), (300, 11.4), (600, 10.8), (603, 10.2), (603, 9.3), (560, 9.3), (560, 0)], S, seg=60)
    cyl(558, 562, 9.4, "hole", seg=32, ch=0)
    cyl(150, 446, 12.4, F, (0, 0, -27), seg=52)
    plate(fillet([(-13, -27), (13, -27), (11, -8, 4), (11.4, 0, 4), (-11.4, 0, 4), (-11, -8, 4)]), 26, S, 1.2, x=437, axis="u", res=3)
    tube(424, 450, 15.6, 12, S, (0, 0, -27), ch=1.2, seg=56)
    lathe([(449, 12), (450, 15.4), (468, 15.4), (469, 14.2), (476, 14.2), (476, 13)], S, (0, 0, -27), seg=96, flutes=24, flute_depth=.9, closed=True)
    cyl(470, 566, 13.2, F, (0, 0, -27), ch=1, seg=52)
    lathe([(564, 12), (564, 14.4), (578, 14.4), (581, 12.4), (582, 6), (582, 0)], S, (0, 0, -27), seg=84, flutes=14, flute_depth=1.0)
    plate(fillet([(-13.4, -31, 5), (13.4, -31, 5), (13.8, -8, 6), (13.4, 7, 9), (-13.4, 7, 9), (-13.8, -8, 6)]), 17, F, 1.4, x=540, axis="u", res=3)
    for s in (-1, 1):
        cap_screw((s * 13.2, 540, -13.4), (s, 0, 0), 3.4, 1.8)
    # ghost-ring sight with protective ears, ramp and blade
    plate([(-34, 17), (14, 17), (12, 23.5, 2), (-32, 23.5, 2)], 17, F, 1.4, res=3)
    cap_screw((0, 4, 23), "v", 2.8, 1.4); cap_screw((0, -8, 23), "v", 2.8, 1.4)
    for s in (-1, 1):
        plate([(-32, 20), (-12, 20), (-15, 45, 5), (-26, 45, 5)], 2.8, F, 1.0, x=s * 9.6, res=3)
        cap_screw((s * 10.8, -22, 29), (s, 0, 0), 2.6, 1.2)
    lathe([(-24, 3.5), (-24, 5.8), (-20, 5.8), (-20, 3.5)], F, (0, 0, 36), seg=40, closed=True)
    box(-24, -20, 23, 31.4, 5.4, F, .6)
    plate([(548, 8.5, 1), (598, 8.5, 1), (594, 15, 2), (560, 18, 3)], 10, S, 1.2, res=3)
    plate([(566, 15), (588, 14), (588, 36, 1.4), (582, 36, 1)], 3.2, F, .7)
    for i in range(6):
        v = 19 + i * 2.8
        box(566.6 + (v - 15) * .75, 568.6 + (v - 15) * .75, v, v + 1.1, 3.4, F, .2)
    cyl(-1, .6, 1.5, "dot_white", (0, 580.6, 33.4), (0, -1, .5), 0, 20)
    # ribbed fore-end on twin action bars
    set_part("Pump")
    lathe([(248, 14), (248, 20.5), (252, 22.4), (262, 22.8), (416, 22.8), (426, 21.6), (429, 19.4), (429, 14)], Y, (0, 0, -25.5), seg=88, closed=True)
    for i in range(20):
        u = 262 + i * 7.6
        lathe([(u, 22), (u + .6, 24.2), (u + 1.6, 24.9), (u + 3.6, 24.9), (u + 4.6, 24.2), (u + 5.2, 22)], Y, (0, 0, -25.5), seg=88, closed=True)
    for s in (-1, 1):
        plate(slot(256, 422, -25.5, 3.4), 2.4, Y, 1.0, x=s * 24.4, res=3)
        box(110, 252, -29, -22, 2.6, "brushed", .6, x=s * 13.6)
    lathe([(427, 12.6), (427, 17), (432, 17), (433, 16), (433, 12.6)], F, (0, 0, -25.5), seg=60, closed=True)
    set_part("Body")
    # synthetic pistol-grip stock
    plate([(-50, 8, 10), (-50, -40, 8), (-92, -42, 16), (-150, -38, 20), (-250, -66, 20), (-316, -113, 12), (-352, -115), (-352, 4), (-210, 7, 20), (-110, 8, 20)], 36, Y, 5.5, res=5)
    loft(smooth_secs([(-50, -34, -4, 31, 58, 4), (-55, -56, -13, 31, 47, 3.1), (-64, -82, -18, 32.5, 44, 2.7), (-75, -110, -19, 33, 46, 2.7), (-86, -138, -16, 34, 52, 3.0)], 6), Y, 64, 3.2)
    for s in (-1, 1):
        plate([(-74, -58, 7), (-42, -56, 7), (-66, -126, 7), (-101, -130, 7)], 1.8, "checkered", .8, x=s * 16.2, res=2)
        plate([(-170, -10, 8), (-326, -13, 8), (-326, -92, 9), (-262, -52, 16), (-170, -28, 8)], 2.0, "stippled", .8, x=s * 17.9, res=3)
        rivet(s * 17.4, -112, -12, 3.2, .8)
    cyl(-6, 1, 5, "brushed", (0, -262, -72.5), (0, .55, -1), .8, 28)
    rod([(-7, -262, -76), (-9, -264, -84), (0, -266, -93), (9, -264, -84), (7, -262, -76)], 1.8, "brushed", res=4)
    rubber_pad(-366, 4.6, -116, 36.6, thick=21, pitch=8)
    empty("Attach_Muzzle", 0, 603, 0)
    empty("Grip_R", 0, -64, -84, 18)
    empty("Grip_L", 0, 338, -25)
    empty("Sight", 0, -22, 36)
    empty("Eye", 0, -205, 36.2)


# ------------------------------------------------------------------- AA-12
def aa12_marks(side, text, line):
    if side == "L":
        text("AA-12", -250, 12, 11)
        text("12 GAUGE FULL AUTO", -250, 3, 4.0)
        text("SN 000317", -250, -4, 4.0)
    else:
        text("AA-12", -190, 12, 11)


def aa12_drum(cu=86, cv=-131, r=88):
    """20-round drum. The shells lie along the barrel: the plain grained face looks at the muzzle and the
    ring of shell heads at the shooter."""
    Y = "polymer"
    f, k = cu + 39, cu - 39
    # deep smooth can, open at the back
    lathe([(k + 7, 0), (k + 7, r - 3.2), (k, r - 3.2), (k, r - .8), (k + .8, r), (f - 4, r), (f - 1.2, r - 1.2), (f, r - 4), (f, r - 6), (f - 1, r - 7), (f - 1, 0)], Y, (0, 0, cv), seg=144)
    cyl(k + 6.6, k + 9, r - 3.6, "hole", (0, 0, cv), ch=0, seg=96)
    lathe([(f - 2, r - 7.4), (f - .2, r - 7.8), (f - .2, 17), (f - 2, 16.6)], "stippled", (0, 0, cv), seg=128, closed=True)
    # hub with its keyed hole, and one screw low on the face
    lathe([(f - 3, 16), (f + .8, 16), (f + 1.6, 15), (f + 1.6, 9), (f + .6, 8), (f - 3, 8)], Y, (0, 0, cv), seg=64, closed=True)
    cyl(f - 4, f - .6, 8.6, "hole", (0, 0, cv), ch=0, seg=40)
    box(f - 3, f + 1.0, cv + 6, cv + 10.4, 3.6, "hole", 0)
    screw((0, f - .2, cv - r + 17), "u", 5.0, .9, turn=25)
    # bright retaining band where the back is held on
    lathe([(k + 1.4, r - 1), (k + 1.4, r + 1.0), (k + 2.2, r + 1.6), (k + 6.2, r + 1.6), (k + 7, r + 1.0), (k + 7, r - 1)], "brushed", (0, 0, cv), seg=144, closed=True)
    # shell heads round the edge, one place left empty beside the feed
    for i in range(20):
        if i == 1:
            continue
        a = math.radians(90 + 18 * i)
        x, v = 73 * math.cos(a), cv + 73 * math.sin(a)
        lathe([(k + 6.8, 0), (k + 6.8, 10.6), (k + 2.2, 10.6), (k + 1.6, 10.2), (k + 1.6, 6.2), (k + 2.0, 5.9), (k + 2.0, 3.6), (k + 1.5, 3.3), (k + 1.5, 2.4), (k + 2.1, 2.0), (k + 2.1, 0)], "brass", (x, 0, v), seg=32)
    # the plate that carries the shells round: seven big lightening holes
    pl = lathe([(k + 1.4, 0), (k + 1.4, 60.4), (k + 2, 61), (k + 4, 61), (k + 4, 0)], "aluminium", (0, 0, cv), seg=112)
    cut(pl, *[cyl(k - 4, k + 9, 13.6, "hole", (37 * math.cos(q), 0, cv + 37 * math.sin(q)), ch=0, seg=40) for q in (math.radians(60 * i) for i in range(6))])
    for i in range(6):
        a = math.radians(30 + 60 * i)
        rivet_at = (53 * math.cos(a), 0, cv + 53 * math.sin(a))
        lathe([(k + 2, 2.8), (k + .9, 2.6), (k + .4, 1.6), (k + .3, 0)], "brushed", rivet_at, seg=20)
    # follower bar across the back with its raised edges, and the winding stud
    box(k - .6, k + 2.4, cv - r + 5, cv + 46, 19, Y, .9)
    for x in (-7.4, 7.4):
        box(k - 3.4, k + .4, cv - r + 5, cv + 46, 3.2, Y, .8, x=x)
    lathe([(k + 1, 7), (k - 2.4, 7), (k - 3.2, 6.2), (k - 3.2, 0)], "brushed", (0, 0, cv), seg=40)
    screw((0, k - 3.2, cv), (0, -1, 0), 4.2, .8)


def aa12():
    realmat.stamps(aa12_marks, (-280, 60, -60, 60), 25.3)
    S, Y, F = "bare", "polymer", "black"
    # one long smooth moulded shell: fore-end, receiver and stock in one line
    sh = plate([(-366, 56, 16), (500, 56, 12), (500, -20, 13), (130, -39, 6), (128, -44, 2.5), (44, -44, 2.5), (40, -54, 8), (-92, -54, 10), (-116, -30, 34), (-170, -34, 60), (-366, -92, 18)], 52, Y, 9, res=6)
    cut(sh, plate([(66, 2, 5), (156, 2, 5), (156, 35, 5), (66, 35, 5)], 18, "hole", 0, x=25),
        *[plate([(236, -13, 9), (440, -9, 9), (440, 36, 9), (236, 36, 9)], 5, Y, 1.2, x=s * 26.4, res=4) for s in (-1, 1)])
    for s in (-1, 1):
        # ribbed grip panel let into the fore-end
        pan = plate([(237.5, -11.4, 8), (438.5, -7.5, 8), (438.5, 34.5, 8), (237.5, 34.5, 8)], 2.6, "stippled", .8, x=s * 24.2, res=4)
        # quick-release sling fitting behind it
        lathe([(-s * .5, 5), (s * .8, 5), (s * 1.3, 4.4), (s * 1.3, 0)], S, (s * 25.6, 219, 17), "x", 28)
        lathe([(-s * .5, 5), (s * .8, 5), (s * 1.3, 4.4), (s * 1.3, 0)], S, (s * 25.6, 201, 17), "x", 28)
        plate([(200, 14.4, 1), (220, 14.4, 1), (220, 19.6, 1), (200, 19.6, 1)], 2.6, S, .8, x=s * 26.2)
        # takedown pin at the front, stud at the butt
        lathe([(-s * .5, 7), (s * .9, 7), (s * 2.2, 5.4), (s * 2.6, 3), (s * 2.7, 0)], S, (s * 25.7, 480, 30), "x", 36)
        plate(slot(-356, -340, -8, 3), 2.4, S, .8, x=s * 26.0, res=3)
    # selector: a bright plate with a lever, over the grip on the left
    plate([(-46, -46, 4), (-14, -46, 4), (-14, -18, 4), (-46, -18, 4)], 2, S, .7, x=-26.3, res=3)
    lathe([(0, 7), (-2.4, 7), (-3.2, 6), (-3.2, 0)], S, (-27, -30, -30), "x", 36)
    with group() as g:
        plate([(-33.5, -33, 3), (-8, -32.4, 2.4), (-8, -27.6, 2.4), (-33.5, -27, 3)], 3, S, 1, x=-30.6, res=3)
    move(g.obs, rot=-28, about=(-30, -30))
    axle(26.2, -30, -30, 5, S)
    for s in (-1, 1):
        axle(s * 26.0, 6, -38, 2.6, F)
    # bolt cover in the port on the right
    set_part("Bolt")
    plate([(62, 0, 4), (160, 0, 4), (160, 37, 4), (62, 37, 4)], 4, S, .8, x=21.6)
    plate([(70, 6, 2), (100, 6, 2), (100, 9, 2), (70, 9, 2)], 1.2, S, .4, x=23.8)
    # charging handle: a bent hook standing in its slot on top
    plate([(160, 55, 2), (196, 55, 2), (196, 59, 2), (189, 60, 3), (182, 70, 8), (183, 84, 3), (178, 86, 2.5), (173, 74, 8), (168, 61, 5), (160, 59, 2)], 11, S, 1.5, res=4)
    set_part("Body")
    plate(fillet([(60, -7, 5), (212, -7, 5), (212, 7, 5), (60, 7, 5)]), 1.0, "hole", .2, x=56, axis="v")
    # rear sight: two bright side plates, open in the middle, carrying the aperture
    for s in (-1, 1):
        plate([(-86, 54, 2), (-34, 54, 2), (-44, 104, 8), (-48, 130, 4), (-66, 130, 4), (-68, 104, 8)], 3, S, .9, x=s * 8.4, res=4,
              holes=[[(-73, 64, 5), (-47, 64, 5), (-52, 97, 5), (-64, 97, 5)]])
        cap_screw((s * 9.8, -57, 113), (s, 0, 0), 4.4, 2.2)
        cap_screw((s * 9.8, -78, 60), (s, 0, 0), 2.6, 1.4); cap_screw((s * 9.8, -42, 60), (s, 0, 0), 2.6, 1.4)
    plate([(-90, 55, 1.5), (-28, 55, 1.5), (-28, 59, 1.5), (-90, 59, 1.5)], 22, S, 1)
    lathe([(-59, 3.0), (-59, 5.6), (-55, 5.6), (-55, 3.0)], F, (0, 0, 127), seg=40, closed=True)
    box(-60, -54, 112, 122.4, 14.6, S, .8)
    # front sight tower on the barrel block: round post in front, slotted web behind
    plate([(499, -20, 5), (512, -20, 5), (512, 54, 4), (499, 54, 4)], 30, S, 2, res=3)
    plate([(490, 54, 1), (522, 54, 2), (522, 60, 2), (490, 60, 1)], 18, S, 1.2, res=3)
    cyl(56, 116, 5.4, S, (0, 515, 0), "v", .8, 36)
    plate([(478, 57, 2), (513, 57), (513, 113, 3), (504, 113, 3), (497, 86, 10)], 6.4, S, 1.0, res=4,
          holes=[[(501, 78, 2.6), (508.6, 78, 2.6), (508.6, 104, 2.6), (505, 104, 2.6)]])
    lathe([(114, 4.6), (116, 4.6), (118, 3), (119, 1.7), (127, 1.2), (127.6, 0)], S, (0, 515, 0), "v", 28)
    cyl(-.6, .4, .9, "dot_white", (0, 513.8, 125.6), (0, -1, 0), 0, 14)
    cap_screw((0, 512, 40), "u", 5, 3)
    # folding sling link lying on top behind it
    plate([(474, 55, 1.5), (490, 55, 1.5), (488, 66, 4), (478, 66, 4)], 5, S, 1, res=3)
    rod([(-4, 482, 62), (-9, 470, 62), (-9, 446, 59.6), (0, 438, 59.2), (9, 446, 59.6), (9, 470, 62), (4, 482, 62)], 1.9, S, res=4)
    # loop on the heel of the butt
    plate([(-354, 55, 1.5), (-334, 55, 1.5), (-338, 64, 3), (-350, 64, 3)], 9, S, 1, res=3)
    rod([(-6, -346, 60), (-10, -360, 61), (-7, -372, 58), (7, -372, 58), (10, -360, 61), (6, -346, 60)], 1.7, S, res=4)
    # trigger
    t = [(4, -48), (-7, -48), (-6.6, -55, 6), (-4.6, -62, 8), (-2.8, -69, 6), (2.6, -78, 1.8), (6.2, -78.6, 1.0), (4.4, -73, 4), (1.6, -66, 9), (2, -56, 8)]
    plate(t, 9, S, 1.2, res=4)
    empty("Trigger", 0, 1, -65)
    # swept grip, flowing into the shell
    loft(smooth_secs([(-46, -34, -4, 40, 78, 4), (-49, -56, -14, 34, 53, 3.0), (-58, -86, -21, 33, 45, 2.7), (-69, -114, -18, 34, 49, 2.6), (-76, -140, -10, 35, 55, 2.7), (-78, -164, -3, 35, 55, 3.0)], 6), Y, 64, 3.6)
    for s in (-1, 1):
        plate([(-68, -74, 9), (-40, -72, 9), (-52, -112, 20), (-58, -150, 9), (-94, -150, 12), (-86, -116, 20)], 1.8, "stippled", .8, x=s * 16.6, res=4)
    # the big winter guard: a flat bar from the foot of the grip to the drum, and up in front of the trigger
    plate(fillet([(-74, -172, 2), (30, -206, 6), (37, -206, 3), (42, -60, 2), (37.5, -60, 2), (31.5, -199, 6), (-70, -164.6, 2)]), 13, S, 1.0, res=4)
    cap_screw((0, -62, -167.4), (0, .32, .95), 4.6, 4)
    plate([(28, -214, 2), (52, -224, 2), (54, -219.6, 2), (36, -204, 3)], 20, F, 1.2, res=3)
    # short plain barrel
    lathe([(498, 0), (498, 17), (514, 17), (516, 15.4), (518, 15.4), (518, 11.9), (588, 11.7), (590, 11), (590, 9.4), (540, 9.4), (540, 0)], S, seg=72)
    cyl(541, 545, 9.5, "hole", seg=32, ch=0)
    # magazine catch and drum
    plate([(41, -44, 3), (52, -44, 2), (50, -58, 3), (42, -58, 3)], 18, F, 1.6, res=3)
    set_part("Mag")
    plate([(52, -16, 4), (122, -16, 4), (122, -52, 3), (52, -52, 3)], 33, Y, 2.4, res=4)
    aa12_drum()
    rounds(56, -10, 62, 10.2, 2, shell="shell_red")
    set_part("Body")
    empty("Attach_Muzzle", 0, 590, 0)
    empty("Grip_R", 0, -57, -96, 21)
    empty("Grip_L", 0, 275, -16)
    empty("Sight", 0, -57, 127)
    empty("Eye", 0, -215, 127.2)


GUNS = {"m870": m870, "aa12": aa12}
