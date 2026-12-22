"""Jericho 941 and Glock 18."""
from gunkit import *


def irons(rear, front, top, w=22, dots=True):
    """Three-dot notch and blade. Returns the sight line height."""
    b = plate([(rear - 6, top - 1), (rear + 7, top - 1), (rear + 5, top + 6, 1), (rear - 6, top + 6, 1)], w, "steel_black", .7)
    cut(b, box(rear - 12, rear + 12, top + 2.4, top + 12, 3.8, "steel_black", 0))
    plate([(front - 7, top - 1), (front + 6, top - 1), (front + 3, top + 6, 1), (front - 3, top + 6, 1)], 3.4, "steel_black", .4)
    if dots:
        for s in (-1, 1):
            cyl(-.3, .3, 1.1, "white", (s * 5.4, rear - 6.1, top + 3.9), "u", .1, 16)
        cyl(-.3, .3, 1.1, "white", (0, front - 4.4, top + 4), (0, 1, .5), .1, 16)
    return top + 6


def jericho():
    S = "blued"
    # slide: flat sided with a sloped top
    set_part("Bolt")
    sl = prism([(-12.6, -8), (12.6, -8), (13.4, -4, 1), (13.4, 7, 2), (8.5, 14.5, 2), (-8.5, 14.5, 2), (-13.4, 7, 2), (-13.4, -4, 1)], -86, 116, S, 1.0)
    cut(sl, box(8, 50, 2, 20, 15, S, 0, x=9), *[move(box(-80 + i * 5.2, -77.6 + i * 5.2, -7, 9, 3, S, 0, x=s * 14.2), v=0) for i in range(8) for s in (-1, 1)],
        cyl(100, 130, 7.8, S, ch=0, seg=32))
    box(6, 52, 1, 13.2, 17, "bolt", 1, x=2)                                            # barrel hood seen in the port
    sy = irons(-72, 100, 14.3)
    box(-90, -84, -6, 12, 20, "steel_black", 1)
    set_part("Body")
    tube(20, 118, 6.9, 4.6, "steel", ch=.6)
    cyl(108, 113, 4.7, "bore", seg=18, ch=0)
    # frame with a squared dust cover
    plate([(-88, -5), (107, -5), (108, -24, 3), (38, -27, 4), (30, -31), (-28, -32), (-44, -34, 10), (-92, -22, 4), (-96, -10, 3)], 27, S, 1.6, res=3)
    for i in range(3):
        box(58 + i * 14, 64 + i * 14, -27.4, -22, 26, S, .8)
    plate([(-74, -6), (-104, -8, 4), (-108, -18, 4), (-86, -26, 8), (-60, -30)], 20, S, 3, res=3)          # beavertail
    plate([(-84, -4), (-86, 6, 3), (-95, 13, 3), (-104, 10, 3), (-101, 3, 3), (-94, -8)], 8, "steel_black", 1.6)        # hammer
    # grip: steel frame with rubber side panels
    loft(smooth_secs([(-52, -24, -10, 26, 56, 6), (-58, -44, -15, 26, 52, 5), (-66, -72, -17, 27, 51, 4.6), (-75, -100, -17, 27, 53, 4.6), (-80, -119, -10, 27, 55, 5)]), S, 40, 1.5)
    for s in (-1, 1):
        plate([(-40, -34, 5), (-80, -36, 6), (-97, -110, 6), (-60, -112, 6), (-44, -60, 12)], 5, "rubber", 2, x=s * 13.6, res=3)
        for i in range(11):
            vv, uu = -44 - i * 5.8, -62 - i * 1.55
            plate([(uu - 14, vv), (uu + 13, vv), (uu + 12.4, vv - 2.4), (uu - 14.6, vv - 2.4)], 1.8, "rubber", .5, x=s * 16.1)
        cyl(-1, 1, 3, "steel", (s * 16, -70, -76), "x", .5, 20)
        plate([(-84, -10, 2), (-62, -9, 2), (-60, -14, 2), (-82, -17, 2)], 4, "steel_black", 1, x=s * 14.5)
    plate([(-2, -13, 2), (26, -12, 2), (27, -17, 2), (4, -19, 2)], 3, "steel_black", .8, x=-14.6)
    # trigger guard
    plate([(-34, -30), (40, -26), (40, -34, 5), (32, -58, 8), (-10, -62, 9), (-36, -52)], 13, S, 1.5,
          holes=[[(-26, -33, 6), (-24, -50, 8), (-8, -57.5, 6), (28, -54, 6), (35, -34, 4), (30, -31.5, 3)]])
    trigger(0, -44, "steel", 22, 7)
    set_part("Mag")
    with group() as g:
        plate([(-108, -124, 2), (-52, -124, 2), (-52, -117, 1), (-108, -117, 1)], 27, "steel_black", 0.9)
    move(g.obs, rot=-8, about=(-80, -120))
    box(-88, -62, -118, -60, 18, "steel", 1)
    set_part("Body")
    empty("Attach_Muzzle", 0, 118, 0)
    empty("Grip_R", 0, -66, -70, 17)
    empty("Grip_L", 0, -66, -70, 17)
    empty("Sight", 0, -72, sy)
    empty("Eye", 0, -300, sy + 0.6)


def glock():
    S, Y = "steel_black", "polymer"
    set_part("Bolt")
    sl = prism([(-12.75, -8), (12.75, -8), (12.75, 10, 1.5), (10, 13.8, 1.5), (-10, 13.8, 1.5), (-12.75, 10, 1.5)], -78, 108, S, .8)
    cut(sl, box(8, 48, 1.5, 20, 16, S, 0, x=8.5), *[box(-72 + i * 5.4, -69.4 + i * 5.4, -7, 8.5, 3, S, 0, x=s * 13.5) for i in range(7) for s in (-1, 1)],
        box(70, 98, 9, 20, 9, S, 0), cyl(100, 130, 7.6, S, ch=0, seg=32))
    box(6, 50, .5, 12.6, 17, "steel", 1, x=1.6)
    for i in range(4):
        box(72 + i * 6, 75 + i * 6, 6, 8.6, 8, "bore", .2)                              # compensator ports
    sy = irons(-68, 100 - 4, 13.6, 20)
    cyl(-2, 2, 6, "steel", (-13, -58, 1), "x", .8, 24)                                  # full-auto selector
    plate([(-62, -3, 2), (-54, -3, 2), (-50, 9, 2), (-55, 10, 2)], 3, "steel", .8, x=-15)
    set_part("Body")
    tube(20, 114, 6.8, 4.6, "steel", ch=.6)
    cyl(104, 109, 4.7, "bore", seg=18, ch=0)
    cyl(60, 107, 4, "steel", (0, 0, -13), seg=16)
    # polymer frame
    plate([(-80, -6), (104, -6), (104, -21, 3), (36, -24, 5), (30, -28), (-26, -29), (-46, -32, 12), (-86, -22, 6), (-88, -7, 3)], 27, Y, 1.6, res=3)
    box(66, 98, -24, -20, 22, Y, .8)
    loft(smooth_secs([(-50, -20, -10, 26, 54, 5), (-53, -42, -21, 28, 50, 4.4), (-64, -72, -23, 29, 50, 4.2), (-76, -100, -23, 29, 52, 4.4), (-82, -114, -14, 29, 54, 5)]), Y, 40, 1.5)
    for s in (-1, 1):                                                                  # stippled panels, finger grooves
        plate([(-38, -48, 5), (-74, -38, 6), (-97, -98, 6), (-60, -110, 6), (-46, -72, 10)], 1.6, "rubber", .7, x=s * 14.1)
        plate([(-14, -22, 3), (6, -21, 3), (6, -25, 2), (-14, -26, 2)], 2, S, .8, x=s * 12.8)
    plate([(-32, -27), (40, -23), (40, -32, 4), (36, -54, 4), (-8, -58, 8), (-34, -50)], 13, Y, 1.6,
          holes=[[(-24, -30.5, 6), (-22, -46, 8), (-6, -53, 6), (32, -49.5, 4), (35, -30, 4), (30, -28.5, 3)]])
    trigger(0, -41, Y, 21, 7)
    set_part("Mag")
    with group() as g:
        plate([(-113, -134, 3), (-58, -134, 3), (-57, -114, 1), (-109, -114, 1)], 27, Y, 1.0)
    move(g.obs, rot=-14, about=(-82, -118))
    set_part("Body")
    empty("Attach_Muzzle", 0, 114, 0)
    empty("Grip_R", 0, -62, -66, 22)
    empty("Grip_L", 0, -62, -66, 22)
    empty("Sight", 0, -68, sy)
    empty("Eye", 0, -296, sy + 0.6)


GUNS = {"jericho": jericho, "glock": glock}
