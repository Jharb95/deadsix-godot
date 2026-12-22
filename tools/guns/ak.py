"""AK-47 and RPK. u = 0 is the trigger, v = 0 is the centre of the barrel."""
from gunkit import *


def receiver(cover_mat="blued", mat="blued"):
    r = plate([(-78, -40), (-20, -42), (188, -42), (188, -2), (-78, -2)], 32, mat, 1.0)
    cut(r, box(58, 134, -60, -20, 25.5, mat, 0))                                     # magazine well
    # dust cover: rounded top, ribbed, open on the right for the ejection port
    c = prism([(-14.6, -4), (14.6, -4), (15.4, 8, 5), (12.5, 20, 9), (0, 23.5, 20), (-12.5, 20, 9), (-15.4, 8, 5)], -74, 189, cover_mat, 1.0)
    cut(c, box(62, 138, -6, 13.5, 26, mat, 0, x=16))
    for u in (-52, -34, -16, 2, 20, 38):                                              # stamped ribs
        prism([(-15.9, 4), (15.9, 4), (15.9, 8, 5), (12.9, 20.6, 9), (0, 24.1, 20), (-12.9, 20.6, 9), (-15.9, 8, 5)], u, u + 6, cover_mat, .5)
    cyl(-79, -73, 4, "steel", (0, 0, 14), "u", 1, 20)                                 # cover latch button
    box(-80, -74, -40, 6, 28, mat, 2)
    # front trunnion
    box(146, 192, -30, 6, 30, mat, 2.5)
    # rivets
    for u, v in ((172, -12), (172, -32), (150, -34), (-62, -14), (-62, -30), (-8, -36), (34, -34)):
        for s in (-1, 1):
            cyl(-.9, .9, 2.6, mat, (s * 16.2, u, v), "x", .7, 16)
    for s in (-1, 1):                                                                # dimple over the magazine
        plate(slot(76, 116, -30, 5.5), 1.6, mat, .7, x=s * 16)
        pin(-2, -20, 32, 2.6); pin(24, -20, 32, 2.6)
    # selector lever
    plate([(-26, -24, 5), (-10, -26, 5), (4, -14, 4), (112, -6, 3), (116, -1, 1.5), (112, 3, 2), (0, -4, 6), (-24, -8, 6)], 2, mat, .7, x=17.2)
    cyl(-2, 2, 6, mat, (17.4, -14, -16), "x", .8, 24)
    box(84, 90, -4, 1, 6, mat, 1, x=20)
    # trigger guard and magazine catch
    plate([(-24, -40), (-24, -43), (-13, -45, 4), (-10, -76, 8), (42, -76, 8), (50, -52, 5), (62, -46), (62, -42)], 15, mat, .6,
          holes=[[(-15, -42.5), (-11.5, -46, 4), (-7.5, -73.6, 6.5), (40, -73.6, 6.5), (48, -51, 4), (54, -42.5)]])
    plate([(49, -44), (58, -44), (57, -62, 2), (52, -72, 3), (47, -70, 2)], 12, mat, 1.0)
    trigger(0, -56, "steel", 24, 7)
    set_part("Bolt")
    prism([(-9, -3), (12.6, -3), (12.6, 9, 3), (6, 15, 5), (-6, 15, 5), (-9, 9)], 30, 142, "bolt", 1)
    lathe([(0, 4), (3, 5), (18, 4.4), (24, 5.6), (28, 5.4), (30, 3)], "bolt", (12, 128, 4), (1, .12, .10), 20)
    set_part("Body")


def magazine(cu=425, cv=-45, r=330, a1=209.5, half=31, mat="park"):
    """Curved steel magazine with its pressed ribs."""
    set_part("Mag")
    A = lambda a: (cu + r * math.cos(math.radians(a)), cv + r * math.sin(math.radians(a)))
    secs = []
    for i in range(17):
        a = 176.5 + (a1 - 176.5) * i / 16
        u, v = A(a)
        secs.append((u, v, a, 24.5, half * 2, 14))
    loft(secs, mat, 40, 1.2)
    for rr, w in ((-half + 5, 5), (-half + 17, 3.5), (half - 17, 3.5), (half - 5, 5)):
        for s in (-1, 1):
            plate(arcband(cu, cv, r + rr - w / 2, r + rr + w / 2, 183, a1 - 2.0, 18), 2.2, mat, .9, x=s * 12.3, res=2)
    plate(arcband(cu, cv, r + half - 1, r + half + 3.2, 181, a1 - 1, 18), 8, mat, 1.2)
    plate(arcband(cu, cv, r - half - 3.0, r - half + 1, 183, a1 - 1, 18), 6, mat, 1.0)
    # floor plate
    u, v = A(a1)
    with group() as g:
        plate([(u - half - 3, v - 3), (u + half + 3, v - 3), (u + half + 3, v + 2), (u - half - 3, v + 2)], 28.5, mat, 1.2)
        plate(slot(u - 14, u + 14, v - 3.5, 1.2), 14, mat, .5)
    move(g.obs, rot=a1 - 180, about=(u, v))
    # top round showing
    set_part("Body")


def front_end(mz=515, fs=492, hg=(200, 366), gas=(372, 414), wood="wood"):
    """Barrel, gas system, handguards and sights."""
    cyl(180, mz + 6, 7.6, "blued", seg=28)
    # rear sight block and leaf
    plate([(188, -16), (244, -16), (244, 17), (252, 30, 2), (246, 33, 2), (200, 28, 3), (188, 14, 3)], 26, "blued", 2)
    plate([(200, 28.5), (252, 32.5), (253, 35), (199, 31.5)], 13, "blued", .5)
    box(222, 230, 31, 36.5, 20, "blued", 1)
    b = box(196, 200, 28, 37, 13, "blued", .5)
    cut(b, box(190, 206, 34, 40, 2.2, "blued", 0))
    cyl(13, 21, 4, "blued", (0, 196, 12), "x", 1, 20)
    # gas tube with the wooden upper guard
    cyl(240, gas[0] + 8, 9.2, "blued", (0, 0, 22), seg=28)
    tube(hg[1] - 2, hg[1] + 5, 13.5, 8, "blued", (0, 0, 22), ch=1)
    loft(smooth_secs([(252, 22, 90, 34, 29, 2.6), (262, 22.5, 90, 38, 31, 2.7), (315, 22.5, 90, 39, 32, 2.7), (hg[1] - 6, 22, 90, 34, 28, 2.6)]), wood, 40, 2)
    # lower handguard
    lo = loft(smooth_secs([(hg[0], -13, 90, 38, 36, 3.2), (hg[0] + 26, -14.5, 90, 45, 41, 3.0), (hg[0] + 75, -14.5, 90, 49, 42, 2.8),
                           (hg[0] + 125, -13, 90, 45, 38, 2.9), (hg[1] - 2, -10, 90, 37, 31, 3.0)]), wood, 48, 2)
    for s in (-1, 1):
        cut(lo, plate(slot(hg[0] + 34, hg[1] - 38, -17.5, 3.4), 9, wood, 0.6, x=s * 26))
    plate([(hg[1] - 4, -27, 5), (hg[1] + 7, -26, 5), (hg[1] + 7, 11, 3), (hg[1] - 4, 11, 3)], 39, "blued", 4, res=3)
    # gas block, 45 degree port
    g0, g1 = gas
    plate([(g0, -11, 4), (g1, -11, 4), (g1, 7, 3), (g1 - 6, 11, 3), (g1 - 12, 31, 5), (g0 + 2, 31, 3), (g0, 12)], 21, "blued", 3.5, res=3)
    cyl(g0 - 6, g0 + 12, 11, "blued", (0, 0, 22), ch=1)
    rod([(-9, g0 + 14, -14), (-17, g0 + 13, -16), (-19, g0 + 13, -26), (-12, g0 + 13, -30), (-7, g0 + 13, -14)], 1.5, "steel")
    # cleaning rod
    cyl(hg[1], mz - 6, 2.4, "steel", (0, 0, -14.5), seg=14)
    cyl(mz - 6, mz + 6, 3.4, "steel", (0, 0, -14.5), seg=14)
    # front sight
    plate([(fs, -17, 3), (fs + 24, -17, 3), (fs + 24, 9, 3), (fs + 19, 14), (fs + 17, 36, 2), (fs + 5, 36, 2), (fs + 1, 12)], 19, "blued", 3, res=3)
    ear = [(-10.5, 30), (10.5, 30), (13.5, 40, 5), (9.5, 54, 4), (7, 54), (10, 41, 6), (6.5, 34, 3), (-6.5, 34, 3), (-10, 41, 6), (-7, 54), (-9.5, 54, 4), (-13.5, 40, 5)]
    prism(ear, fs + 5, fs + 17, "blued", .7)
    cyl(30, 49, 1.3, "steel_black", (0, fs + 11, 0), "v", .3, 14)
    # muzzle: slant brake
    m = tube(mz, mz + 30, 11, 5, "blued", ch=1)
    k = box(0, 60, -60, 60, 60, "blued", 0)
    move(k, u=mz + 21, rot=26)
    cut(m, k)
    cyl(mz - 2, mz + 10, 4.6, "bore", seg=20, ch=0)
    empty("Attach_Muzzle", 0, mz + 30, 0)


def grip(mat="wood_v"):
    loft(smooth_secs([(-40, -38, -8, 25, 36, 3.4), (-44, -54, -10, 26, 37, 3.2), (-49, -72, -12, 29, 40, 2.8), (-56, -94, -14, 30, 41, 2.8), (-63, -116, -12, 31, 43, 2.9), (-69, -138, -8, 31, 46, 3.0)]), mat, 40, 2)
    cyl(-141.5, -137, 5, "steel", (0, -71, 0), "v", .6, 20)
    empty("Grip_R", 0, -51, -84, 16)


def side_mount(u, top=31):
    """Rail riveted to the left of the receiver and the arm that carries the sight over the cover."""
    plate([(u - 62, -26, 3), (u + 62, -26, 3), (u + 62, -9, 3), (u - 62, -9, 3)], 4, "blued", 1, x=-17.8)
    plate([(u - 34, -31, 4), (u + 40, -31, 4), (u + 40, -6, 5), (u + 34, 14, 6), (u + 34, 29, 3), (u - 34, 29, 3), (u - 34, 14, 6), (u - 40, -6, 5)], 7, "alu", 1.6, x=-23, res=3,
          holes=[slot(u - 18, u + 18, 11, 5.5)])
    plate([(u - 44, 27.5, 3), (u + 44, 27.5, 3), (u + 44, top - 1, 1), (u - 44, top - 1, 1)], 38, "alu", 1.0, x=-7.5)
    for du in (-24, 24):
        hexbolt(-27, u + du, -18, 4.5, "steel", h=3)
    plate([(u - 30, -33, 2), (u + 6, -34, 3), (u + 6, -27, 3), (u - 30, -28, 2)], 3.5, "steel_black", 1, x=-28.4)
    rail(u - 44, u + 44, top + 5.4, "alu")
    return top + 5.4


def ak47():
    receiver()
    magazine()
    front_end()
    grip()
    # wooden stock
    loft(smooth_secs([(-70, -19, 90, 27, 33, 5), (-92, -21, 90, 31, 38, 3.6), (-140, -28, 90, 34, 45, 3.0), (-200, -43, 90, 36, 62, 2.9),
                      (-270, -59, 90, 38, 82, 3.0), (-326, -72, 90, 38, 102, 3.2)]), "wood", 48, 2)
    plate([(-331, -125, 5), (-325, -125), (-325, -22), (-331, -20, 5)], 38, "steel", 1.6, res=3)
    pin(-86, -8, 27, 2.4); pin(-86, -32, 27, 2.4)
    rod([(-15, -262, -92), (-24, -262, -94), (-26, -262, -106), (-20, -262, -112), (-14, -262, -98)], 1.6, "steel")
    top = side_mount(10)
    c = sight_micro(12, top, riser=6)
    empty("Grip_L", 0, 278, -14)
    empty("Eye", 0, -125, c)

def rpk():
    receiver()
    # 75-round drum
    set_part("Mag")
    box(67, 129, -92, -36, 24.5, "park", 1.2)
    plate([(60, -100, 6), (66, -62, 6), (130, -62, 6), (136, -100, 6)], 40, "park", 2)
    cyl(-31, 31, 79, "park", (0, 98, -150), "x", 5, 64)
    for s in (-1, 1):
        cyl(-2, 2, 66, "park", (s * 31, 98, -150), "x", 1.6, 64)
        cyl(-2, 2, 22, "park", (s * 33, 98, -150), "x", 1.6, 40)
        for i in range(8):
            with group() as g:
                plate(slot(98 + 28, 98 + 58, -150, 3.5), 3, "park", 1.2, x=s * 33)
            move(g.obs, rot=45 * i + 22, about=(98, -150))
    plate([(80, -148, 4), (116, -148, 4), (112, -140, 3), (84, -140, 3)], 6, "steel_black", 1.5, x=36)
    set_part("Body")
    front_end(mz=688, fs=655, hg=(200, 372), gas=(378, 420))
    grip()
    # club-foot stock
    loft(smooth_secs([(-70, -19, 90, 27, 33, 5), (-92, -21, 90, 31, 36, 3.6), (-128, -25, 90, 33, 36, 3.0), (-165, -36, 90, 35, 52, 2.8),
                      (-215, -56, 90, 37, 88, 2.9), (-270, -68, 90, 38, 108, 3.0), (-326, -74, 90, 38, 112, 3.2)]), "wood", 48, 2)
    plate([(-331, -131, 5), (-325, -131), (-325, -18), (-331, -16, 5)], 38, "steel", 1.6, res=3)
    pin(-86, -8, 27, 2.4); pin(-86, -32, 27, 2.4)
    # bipod folded back under the barrel
    tube(632, 650, 13, 7, "blued", ch=1)
    box(634, 648, -26, -6, 20, "blued", 2)
    for s in (-1, 1):
        rod([(s * 11, 641, -20), (s * 13, 560, -25), (s * 15, 452, -27)], 4.2, "blued", smooth=False)
        cyl(-3, 3, 7, "blued", (s * 13, 641, -20), "x", 1, 20)
        plate([(462, -34, 3), (462, -21, 3), (444, -18, 3), (436, -31, 3)], 9, "blued", 1.5, x=s * 15.5)
    top = side_mount(10)
    c = sight_reflex(14, top, w=29, h=25)
    empty("Grip_L", 0, 280, -14)
    empty("Eye", 0, -118, c)


GUNS = {"ak47": ak47, "rpk": rpk}
