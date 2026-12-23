"""Small real-world hardware shared by the guns: screws, rivets, knurls, grips and sights."""
from gunkit import *
from gunkit import _frame, _finish, _lens

STEEL = "black"


def rivet(x, u, v, r=3.0, h=1.1):
    """Domed rivet head on the side of the gun, sitting in the shallow ring its press leaves."""
    s = 1 if x > 0 else -1
    lathe([(-0.6 * s, r), (0.15 * h * s, r), (0.55 * h * s, r * .86), (0.88 * h * s, r * .55), (h * s, 0)], STEEL, (x, u, v), "x", 20)


def screw(at, axis, r, head=1.2, mat="brushed", turn=20.0, dome=0.35):
    """Slotted screw. The slot is really cut."""
    c = lathe([(-0.8, r * .98), (head * .55, r), (head * .85, r * .93), (head, r * .80), (head + dome, 0)], mat, at, axis, 28)
    b = bpy.data.meshes.new("slot")
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bm.transform(_frame(axis, at) @ Matrix.Rotation(math.radians(turn), 4, "Z") @ Matrix.Translation((0, 0, head + dome)) @ Matrix.Diagonal((r * 2.4, r * .30, head * 1.5, 1)))
    bm.to_mesh(b); bm.free()
    cut(c, _finish(b, mat))
    return c


def cap_screw(at, axis, r, h=2.4, mat="brushed"):
    """Round head with a hexagon socket."""
    c = lathe([(-0.5, r), (h - .5, r), (h, r - .5), (h, 0)], mat, at, axis, 28)
    cut(c, lathe([(h - 1.7, 0), (h - 1.7, r * .56), (h + 1, r * .56), (h + 1, 0)], "hole", at, axis, 6))
    return c


def dot_mount(u, top):
    """Dovetail rail riveted to the left of the receiver; a slim arm clamps to it and carries a
    short rail over the cover. Every bolt that would hold it is there."""
    A = "anodized"
    plate([(u - 58, -23, 2), (u + 52, -23, 2), (u + 52, -7, 2), (u - 58, -7, 2)], 3.2, STEEL, .7, x=-17.4)
    prism([(-23.5, -22), (-18.6, -20.4), (-18.6, -9.6), (-23.5, -8)], u - 56, u + 50, STEEL, .5)
    for du in (-50, -4, 45):
        rivet(-23.5, u + du, -15, 2.6, .8)
    # clamp body
    body = plate([(u - 34, -27, 3), (u + 34, -27, 3), (u + 34, -4, 3), (u + 26, 2, 5), (u - 26, 2, 5), (u - 34, -4, 3)], 6.2, A, 1.3, x=-26.4, res=3,
                 holes=[slot(u - 12, u + 12, -20.5, 2.6)])
    plate([(u - 34, -29, 2), (u + 34, -29, 2), (u + 34, -23.5, 1), (u - 34, -23.5, 1)], 8.5, A, 1.0, x=-23.6)
    for du in (-26, 26):
        cap_screw((-29.4, u + du, -14.5), (-1, 0, 0), 3.8)
    # throw lever with its pivot
    lathe([(0, 6.6), (2.6, 6.6), (3.4, 5.8), (3.4, 0)], A, (-29.2, u, -12), (-1, 0, 0), 32)
    screw((-32.4, u, -12), (-1, 0, 0), 3.4, .7, turn=40)
    plate([(u - 5, -16, 3), (u + 5, -17, 3), (u + 31, -12.5, 3), (u + 32, -8, 3), (u + 4, -7, 4), (u - 5, -8, 3)], 2.6, STEEL, 1.0, x=-31.2, res=3)
    # arm following the curve of the top cover, lightened with two windows
    arm = prism([(-29.4, -6), (-23.4, -6), (-22.4, 14, 14), (-13.4, 33.4, 8), (0, 34.2, 6), (13, 34.2, 2), (13, 38.6, 1), (-14, 38.6, 9), (-27.4, 20, 16)], u - 30, u + 30, A, 1.1)
    for c in (-14.5, 14.5):
        w = plate([(u + c - 9.5, 7, 4), (u + c + 9.5, 7, 4), (u + c + 9.5, 26, 4), (u + c - 9.5, 26, 4)], 30, A, 0, x=-26)
        cut(arm, w)
    # rail, bolted down between the teeth
    rail(u - 38, u + 38, top, A, base=2.2)
    for du in (-25.0, 25.0):
        cap_screw((0, u + du, top - 5.6), "v", 2.6, 2.2)


def red_dot(u, v):
    """Compact tube sight. Returns the height of the dot."""
    A = "anodized"
    c = v + 22.5
    # tube with stepped, chamfered rims and a thin lens ring each end
    lathe([(u - 31, 15.0), (u - 31, 17.6), (u - 30, 18.6), (u - 20.5, 18.6), (u - 19, 17.4), (u - 10, 17.4), (u + 14, 17.4), (u + 15.5, 18.8), (u + 30, 18.8), (u + 31, 17.8), (u + 31, 15.4),
           (u + 27, 15.0), (u + 21, 14.4), (u - 24, 14.4), (u - 28, 14.6)], A, (0, 0, c), "u", 72, closed=True)
    for a in (u - 25.5, u + 20, u + 24.5):                                 # fine grooves
        tube(a - .5, a + .5, 19.0, 17.2, A, (0, 0, c), seg=72, ch=.2)
    tube(u - 29.8, u - 28.4, 15.6, 14.2, "brushed", (0, 0, c), seg=64, ch=.3)
    # saddle that grows out of the tube
    prism([(-13.4, v + 2.6, 1), (13.4, v + 2.6, 1), (13.4, v + 6.4, 2), (9.8, c - 13.6, 4), (-9.8, c - 13.6, 4), (-13.4, v + 6.4, 2)], u - 20, u + 20, A, 1.0)
    for s in (-1, 1):
        plate([(u - 20, v - 5.6, 1.4), (u + 20, v - 5.6, 1.4), (u + 20, v + 5.5, 1.4), (u - 20, v + 5.5, 1.4)], 4.6, A, .9, x=s * 12.6)
        for du in (-13.5, 13.5):
            cap_screw((s * 14.9, u + du, v + .8), (s, 0, 0), 2.9, 1.5)
    lathe([(0, 6.4), (5.4, 6.4), (6.4, 5.4), (6.4, 0)], A, (14.8, u, v + .4), "x", 40)
    screw((21.0, u, v + .4), "x", 4.4, .7, turn=25)
    # battery and brightness turret on the right, knurled, with a coin slot
    lathe([(0, 11.5), (4, 11.5), (5, 10.6), (5, 0)], A, (14.5, u + 1, c), "x", 40)
    cyl(5, 14.5, 10.0, A, (14.5, u + 1, c), "x", .9, 80, flutes=20, flute_depth=.65)
    screw((28.6, u + 1, c), "x", 7.2, .7, mat=A, turn=90)
    # windage cap left, elevation cap on top
    for at, ax in (((0, u + 1, c + 15.5), "v"), ((-15.5, u + 1, c), (-1, 0, 0))):
        lathe([(0, 8.4), (2.2, 8.4), (2.8, 7.6), (2.8, 0)], A, at, ax, 36)
        p = V(at) + V((0, 0, 1) if ax == "v" else (-1, 0, 0)) * 2.6
        cyl(0, 5.0, 6.7, A, tuple(p), ax, .8, 72, flutes=18, flute_depth=.45)
        q = V(at) + V((0, 0, 1) if ax == "v" else (-1, 0, 0)) * 7.5
        screw(tuple(q), ax, 4.0, .5, turn=45)
    _lens("Lens", r=14.5, u=u + 22, v=c)
    empty("Sight", 0, u + 22, c)
    return c


def torx(at, axis, r, h=1.2, mat="brushed"):
    """Low button screw with a small socket."""
    c = lathe([(-.6, r), (h * .4, r), (h, r * .72), (h, 0)], mat, at, axis, 24)
    cut(c, lathe([(h - 1.0, 0), (h - 1.0, r * .42), (h + 1, r * .42), (h + 1, 0)], "hole", at, axis, 6))
    return c


def axle(x, u, v, r, mat="brushed", h=.7):
    """Pin through the gun with a dished end. x is the side it shows on."""
    s = 1 if x > 0 else -1
    lathe([(-.6 * s, r), ((h - .25) * s, r), (h * s, r - .3), (h * s, r * .62), ((h - .4) * s, r * .52), ((h - .4) * s, 0)], mat, (x, u, v), "x", 24)


def both(f):
    for s in (-1, 1):
        f(s)


def panel(pts, w, x, mat, bevel=.6, raise_=.7):
    """A thin textured patch on each side of a grip or stock."""
    for s in (-1, 1):
        plate(pts, raise_ * 2, mat, min(bevel, raise_ * .95), x=s * x, res=2)


def curved_mag(arc, thick, half, mat, ribs_=(), spine=2.4, seg=48, square=12, steps=26, rib_h=1.2, start=0.0):
    """Magazine bent along an arc (cu, cv, r, a0, a1). ribs_: (offset, width, a0, a1)."""
    cu, cv, r, a0, a1 = arc
    at = lambda a, o=0.0: (cu + (r + o) * math.cos(math.radians(a)), cv + (r + o) * math.sin(math.radians(a)))
    loft([(*at(a0 + (a1 - a0) * i / steps), a0 + (a1 - a0) * i / steps, thick, half * 2, square) for i in range(steps + 1)], mat, seg, .8)
    for off, w, b0, b1 in ribs_:
        for s in (-1, 1):
            n = 18
            o = arcband(cu, cv, r + off - w / 2, r + off + w / 2, b0, b1, n)
            o = [(p[0], p[1], w * .48) if i in (0, n, n + 1, 2 * n + 1) else p for i, p in enumerate(o)]
            plate(o, rib_h * 2, mat, rib_h * .95, x=s * thick * .497, res=3)
    if spine:
        plate(arcband(cu, cv, r + half - 1.2, r + half + spine, a0 + (a1 - a0) * .12, a1 - .8, 20), thick * .34, mat, 1.0)
        plate(arcband(cu, cv, r - half - spine * .6, r - half + 1.2, a0 + (a1 - a0) * .12, a1 - .8, 20), thick * .40, mat, .8)
    return at


def floor_plate(u, v, rot, half, w, mat, h=5.0, lip=3.0):
    with group() as g:
        plate([(u - half - lip, v - h * .55, 1), (u + half + lip, v - h * .55, 1), (u + half + lip, v + h * .45, 1), (u - half - lip, v + h * .45, 1)], w, mat, .9)
    move(g.obs, rot=rot, about=(u, v))


def rounds(u, v, length, r, n=2, tilt=.05, shell=None):
    """Top cartridges in a magazine. shell: colour of a shotgun shell's plastic."""
    for i in range(n):
        at = (r * .5 * (1 if i % 2 == 0 else -1) if shell is None else 0, u, v - i * r * 1.35)
        ax = (0, 1, tilt)
        if shell:
            lathe([(0, r * .9), (.8, r * 1.06), (1.6, r), (length * .24, r), (length * .24, 0)], "brass", at, ax, 28)
            lathe([(length * .24, r * .97), (length * .94, r * .97), (length, r * .7), (length * .97, 0)], shell, at, ax, 28)
        else:
            c = length * .68
            lathe([(0, r * .92), (1, r), (1.6, r * .88), (3, r * .88), (3.6, r), (c * .80, r * .95), (c * .90, r * .72), (c, r * .70), (c, 0)], "brass", at, ax, 24)
            lathe([(c - 1, r * .66), (c + (length - c) * .4, r * .62), (c + (length - c) * .8, r * .28), (length, 0)], "copper", at, ax, 24)


def rubber_pad(u, v0, v1, w, thick=15, pitch=7.5, mat="rubber"):
    """Recoil pad: solid front, shallow cross grooves in the face at u, rounded corners."""
    plate([(u + 2.4, v0, 5), (u + thick, v0 + 1, 2), (u + thick, v1 - 1, 2), (u + 2.4, v1, 5)], w, mat, 3.0, res=4)
    n = int((v0 - v1 - 14) / pitch)
    c = (v0 + v1) / 2
    for i in range(n):
        v = c + (i - (n - 1) / 2) * pitch
        with group() as g:
            plate([(-w / 2 + 3, v - pitch * .33, 2.0), (w / 2 - 3, v - pitch * .33, 2.0), (w / 2 - 3, v + pitch * .33, 2.0), (-w / 2 + 3, v + pitch * .33, 2.0)], 4.4, mat, .9, x=u + 2.2, axis="u", res=3)
