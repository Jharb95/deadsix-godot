"""
Builds the things you loot in a raid, at real-life size, with the same kit as the street objects (tools/pieces).
  python3 tools/raid/props.py safe --out assets/raid          a container for the city (needs: pip install bpy)
  python3 tools/raid/props.py safe --draft /tmp/x             only a quick picture
  python3 tools/raid/props.py icons assets/raid/icons [name]  the pictures of items in your bag
Millimetres, x = right, u = away from you, v = up. The front faces -u, which is +Z in Godot. The ground is at v = 0.
"""
import sys, os, math, random
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "guns"))
sys.path.insert(0, os.path.join(HERE, "..", "pieces"))
import bpy
from mathutils import Matrix, Vector as V, noise
import gunkit as K
import looks as L
from looks import look, rusty
sys.path.insert(0, os.path.join(HERE, "..", "pieces"))      # looks.py puts the guns first, and they have a build.py too
import build as B
from build import slab, text, hexbolt, roughen, turned, ball
import clean

SANS = "../liberation/LiberationSans-Bold"


def rect(x0, x1, v0, v1, r=0):
    return [(x0, v0, r), (x1, v0, r), (x1, v1, r), (x0, v1, r)] if r else [(x0, v0), (x1, v0), (x1, v1), (x0, v1)]


# ------------------------------------------------------------------ containers in the city
def safe():
    """Burglary-rated store safe: thick plate body, door set into it on two barrel hinges, dial and five-spoke wheel."""
    look("body", L.painted, (.105, .118, .112), gloss=.46, wear=.9, rust=.35, foot=.05, dirt=.7, size=.6)
    look("door", L.painted, (.125, .140, .132), gloss=.42, wear=.8, rust=.25, foot=.04, dirt=.6, size=.6)
    look("chrome", L.aluminium, (.62, .62, .62), rough=.20, brushed=.3)
    look("dial", L.flat, (.018, .018, .020), rough=.30, dirt=.2, foot=.01)
    look("ink", L.flat, (.75, .74, .70), rough=.5, dirt=.2, foot=.01)
    W, H = 280, 800
    slab(-W, W, -200, 270, 26, H, "body", 9, 3)
    # the frame round the door
    K.plate(rect(-W, W, 26, H, 12), 46, "body", 6, [rect(-W + 44, W - 44, 70, H - 44, 8)], x=-218, axis="u", res=3)
    K.plate(rect(-W + 48, W - 48, 74, H - 48, 8), 52, "door", 7, x=-222, axis="u", res=3)
    K.plate(rect(-W + 84, W - 84, 112, H - 84, 10), 7, "door", 3, x=-250, axis="u", res=3)
    for v in (170, 650):
        K.cyl(v - 48, v + 48, 17, "body", (W - 38, -248, 0), "v", 4, 28)
        K.cyl(v + 50, v + 62, 13, "chrome", (W - 38, -248, 0), "v", 4, 24)
        K.cyl(v - 62, v - 50, 13, "chrome", (W - 38, -248, 0), "v", 4, 24)
    # dial
    c = (-92, 0, 520)
    K.lathe([(-256, 58), (-262, 58), (-266, 52), (-267, 46)], "chrome", c, "u", 60)
    K.lathe([(-262, 47), (-272, 45), (-279, 36), (-281, 24), (-300, 22), (-304, 18), (-304, 0)], "dial", c, "u", 60, flutes=0)
    for i in range(50):
        a = 2 * math.pi * i / 50
        r0, r1 = (37, 44) if i % 5 == 0 else (40.5, 44)
        K.rod([(c[0] + r0 * math.sin(a), -279.5 + (r0 - 36) * .55, c[2] + r0 * math.cos(a)), (c[0] + r1 * math.sin(a), -279.5 + (r1 - 36) * .55, c[2] + r1 * math.cos(a))], .7, "ink", res=0, smooth=False)
    K.plate([(c[0] - 6, 584), (c[0] + 6, 584), (c[0], 572)], 3, "ink", .3, x=-257, axis="u")
    # five-spoke wheel
    h = (46, 0, 400)
    K.lathe([(-252, 38), (-262, 36), (-268, 24), (-300, 20), (-318, 24), (-326, 20), (-328, 0)], "chrome", h, "u", 40)
    for i in range(5):
        a = 2 * math.pi * i / 5 + .3
        p = lambda r, u: (h[0] + r * math.sin(a), u, h[2] + r * math.cos(a))
        K.rod([p(12, -312), p(60, -312), p(104, -318)], 7.5, "chrome", res=4)
        ball(p(112, -319), 14, "chrome", seg=20)
    # maker's plate, feet
    K.plate(rect(-60, 60, 672, 704, 4), 2, "chrome", .5, x=-254.5, axis="u")
    text("FIRE RESISTANT 2 HR", 0, 693, 8, -256, "dial", .3, font=SANS)
    text("BODY 1/2 IN  DOOR 1 1/2 IN", 0, 680, 6.5, -256, "dial", .3, font=SANS)
    for x in (-220, 220):
        for u in (-160, 215):
            K.cyl(0, 28, 32, "dial", (x, u, 0), "v", 4, 28)


def ammo_can(x, u, v, yaw, seed, label):
    """One M2A1 can: pressed steel box with a rolled rim, hinged lid, wire bail latch in front, folding carry handle."""
    rnd = random.Random(seed)
    with K.group() as g:
        W, D, H = 76, 140, 168                        # half width, half depth, height to the rim
        slab(-W, W, -D, D, 3, H, "olive", 9, 3)
        for s in (-1, 1):                             # the long ribs pressed into the sides
            for lo, hi in ((38, 60), (108, 130)):
                K.plate([(-D + 22, lo, 9), (D - 22, lo, 9), (D - 22, hi, 9), (-D + 22, hi, 9)], 3, "olive", 1.4, x=s * W, res=2)
        K.plate(rect(-W - 4, W + 4, -D - 4, D + 4, 10) and [(-D - 4, -W - 4, 10), (D + 4, -W - 4, 10), (D + 4, W + 4, 10), (-D - 4, W + 4, 10)], 24, "olive", 4, x=H + 8, axis="v", res=3)
        K.plate([(-D + 14, -W + 12, 8), (D - 14, -W + 12, 8), (D - 14, W - 12, 8), (-D + 14, W - 12, 8)], 4, "olive", 2, x=H + 21, axis="v", res=2)
        for u in (-46, 46):
            slab(-12, 12, u - 6, u + 6, H + 20, H + 31, "olive", 2)
        K.rod([(-9, -46, H + 27), (-9, -40, H + 31), (-9, 40, H + 31), (-9, 46, H + 27)], 3.2, "wire", res=2)
        K.rod([(9, -46, H + 27), (9, -40, H + 31), (9, 40, H + 31), (9, 46, H + 27)], 3.2, "wire", res=2)
        # latch: hinge plate on the body, bail over the lip of the lid, long tab
        slab(-24, 24, -D - 7, -D, 92, 146, "olive", 2)
        K.cyl(-26, 26, 5, "wire", (0, -D - 8, 140), "x", 1, 14)
        K.rod([(-20, -D - 9, 128), (-20, -D - 12, 170), (-16, -D - 11, 182), (16, -D - 11, 182), (20, -D - 12, 170), (20, -D - 9, 128)], 2.6, "wire", res=2)
        K.plate([(-D - 9, 140), (-D - 13, 138), (-D - 14, 76), (-D - 24, 64), (-D - 21, 62), (-D - 10, 74)], 34, "olive", .8, res=1)
        for i, (w, s) in enumerate(label):
            t = text(w, 0, 100 - i * 15, s, 0, "stencil", .35, font=SANS)
            t.data.transform(Matrix.Translation(K.P(0, 0, 0)) @ Matrix.Rotation(math.radians(90), 4, "Z"))
            t.data.transform(Matrix.Translation(K.P(W + .4, 0, 0)))
    turned(g.obs, yaw)
    K.move(g.obs, x=x, u=u, v=v)


def ammo():
    """Four steel ammunition cans, one on its own on top."""
    look("olive", L.painted, (.070, .076, .040), gloss=.52, wear=1.5, rust=.75, foot=.03, size=.32, dirt=.8)
    look("wire", L.galvanized, (.30, .30, .29), rust=.6, foot=.02)
    look("stencil", L.painted, (.62, .50, .10), gloss=.7, wear=2.0, rust=0, size=.2, foot=.02, dirt=.5)
    a = [("200 CARTRIDGES", 17), ("5.56 MM  BALL", 17), ("LOT LC 14 K", 12)]
    b = [("100 CARTRIDGES", 17), ("CAL .50 LINKED", 17), ("LOT 88 F", 12)]
    ammo_can(-195, 10, 0, 4, 1, a)
    ammo_can(-14, -6, 0, -3, 2, b)
    ammo_can(172, 14, 0, 7, 3, a)
    ammo_can(-92, 4, 201, -12, 4, b)


def crate():
    """Wooden supply crate: sawn pine boards on battens, steel corner straps, rope handles, a lid that doesn't quite fit."""
    look("wood", L.wood, "x", grey=.35, dirt=.9)
    look("batten", L.wood, "z", grey=.30, dirt=.9)
    look("steel", L.galvanized, (.30, .30, .29), rust=.8, foot=.05)
    look("rope", L.flat, (.30, .22, .125), rough=.95, foot=.03)
    look("ink", L.painted, (.030, .030, .028), gloss=.8, wear=2.4, rust=0, size=.3, foot=.03)
    X, U, H = 440, 270, 420
    rnd = random.Random(4)
    for s in (-1, 1):                                 # long sides, four boards each
        for i in range(4):
            lo = 14 + i * 100
            j = rnd.uniform(-1.5, 1.5)
            ob = slab(-X + rnd.uniform(-2, 2), X + rnd.uniform(-2, 2), s * U - 11 + j, s * U + 11 + j, lo, lo + 97, "wood", 2.4)
            roughen(ob, 1.2, 180, i + s)
        for x in (-X + 70, 0, X - 70) if s > 0 else (-X + 70, X - 70):
            slab(x - 38, x + 38, s * U + s * 11, s * U + s * 29, 14, H - 8, "batten", 2)
    for s in (-1, 1):                                 # ends, with a rope through a cleat
        for i in range(4):
            lo = 14 + i * 100
            slab(s * X - 11, s * X + 11, -U + 12, U - 12, lo, lo + 97, "wood", 2.4)
        slab(s * X + s * 11, s * X + s * 38, -200, 200, 250, 318, "wood", 3)
        K.rod([(s * (X + 40), -112, 284), (s * (X + 60), -106, 262), (s * (X + 66), -60, 196), (s * (X + 66), 0, 178), (s * (X + 66), 60, 196), (s * (X + 60), 106, 262), (s * (X + 40), 112, 284)], 10, "rope", res=3)
        for u in (-112, 112):
            ball((s * (X + 42), u, 290), 17, "rope", (.8, 1, 1), 14)
    with K.group() as g:                              # lid
        for i in range(5):
            u = -U - 26 + i * 119
            ob = slab(-X - 14 + rnd.uniform(-4, 4), X + 14 + rnd.uniform(-4, 4), u, u + 114, H, H + 22, "wood", 2.4)
            roughen(ob, 1.5, 160, i + 9)
        for x in (-X + 110, X - 110):
            slab(x - 42, x + 42, -U - 10, U + 10, H + 22, H + 42, "wood", 2.4)
    turned(g.obs, .9)
    for x in (-1, 1):
        for u in (-1, 1):
            for v in (60, 330):
                K.plate([(v - 22, 0), (v + 22, 0)] and rect(min(x * X, x * (X - 78)), max(x * X, x * (X - 78)), v - 20, v + 20), 2.5, "steel", .5, x=u * (U + (31 if u else 0)), axis="u")
                slab(x * (X + 12) - 1.5, x * (X + 12) + 1.5, min(u * (U + 31), u * (U - 60)), max(u * (U + 31), u * (U - 60)), v - 20, v + 20, "steel", .5)
                for k in (20, 58):
                    K.cyl(-2, 3, 5, "steel", (x * (X - k), u * (U + 32), v), "u", 1.5, 10)
    slab(-X + 40, X - 40, -U + 30, U - 30, 0, 16, "wood", 2)
    text("SUPPLY", 0, 262, 74, -U - 13, "ink", .4, font=SANS)
    text("HANDLE WITH CARE   NET 40 KG", 0, 160, 27, -U - 13, "ink", .4, font=SANS)


def toolbox():
    """Mechanic's steel toolbox: red body, peaked lid, two draw latches, tube handle."""
    look("red", L.painted, (.42, .020, .014), gloss=.34, wear=1.5, rust=.45, foot=.03, size=.35, faded=.25)
    look("zinc", L.galvanized, (.46, .46, .45), rust=.4, foot=.02)
    look("black", L.rubber, foot=.02)
    X, U, H = 260, 112, 165
    slab(-X, X, -U, U, 4, H, "red", 5, 2)
    for s in (-1, 1):
        K.plate(rect(-X + 28, X - 28, 40, 58, 7), 3, "red", 1.4, x=s * U, axis="u", res=2)
        K.plate(rect(-X + 28, X - 28, 84, 102, 7), 3, "red", 1.4, x=s * U, axis="u", res=2)
    lid = [(-U - 4, H - 6), (U + 4, H - 6), (U + 4, H + 28), (52, H + 78), (-52, H + 78), (-U - 4, H + 28)]
    K.plate(lid, 2 * X + 8, "red", 4, res=3)
    slab(-X - 5, X + 5, -U - 5, U + 5, H - 8, H - 3, "red", 1.5)
    for x in (-92, 92):
        slab(x - 12, x + 12, -14, 14, H + 78, H + 98, "zinc", 3)
        K.cyl(x - 16, x + 16, 5, "zinc", (0, 0, H + 104), "x", 1, 14)
    K.rod([(-92, 0, H + 96), (-90, 0, H + 122), (-74, 0, H + 132), (74, 0, H + 132), (90, 0, H + 122), (92, 0, H + 96)], 6, "zinc", res=3)
    K.cyl(-62, 62, 12, "black", (0, 0, H + 132), "x", 4, 28)
    for x in (-150, 150):
        slab(x - 21, x + 21, -U - 7, -U - 3, H - 62, H - 18, "zinc", 1.5)
        slab(x - 17, x + 17, -U - 15, -U - 9, H - 50, H + 6, "zinc", 2.5)
        K.rod([(x - 13, -U - 13, H - 24), (x - 13, -U - 13, H + 14), (x + 13, -U - 13, H + 14), (x + 13, -U - 13, H - 24)], 2.2, "zinc", res=2, smooth=False)
        slab(x - 18, x + 18, -U - 13, -U - 4, H + 9, H + 22, "zinc", 2)
    slab(-24, 24, -U - 9, -U - 4, H - 40, H + 20, "zinc", 2)
    K.cyl(-14, -9, 7, "black", (0, -U + 3, H - 20), "u", 1, 16)
    for x in (-X + 30, X - 30):
        for u in (-U + 22, U - 22):
            K.cyl(0, 6, 12, "black", (x, u, 0), "v", 2, 16)
    for s in (-1, 1):
        for v in (36, 130):
            hexbolt((s * X, -U + 30, v), (s, 0, 0), 4, "zinc")


def medical():
    """White steel first-aid cabinet standing on the floor, with a green cross (the red one is protected by law)."""
    look("white", L.painted, (.70, .70, .67), gloss=.30, wear=.9, rust=.7, foot=.05, size=.45, faded=.5)
    look("green", L.painted, (.012, .20, .075), gloss=.35, wear=.9, rust=.2, foot=.03, size=.4)
    look("zinc", L.aluminium, (.60, .60, .60), rough=.28)
    look("black", L.rubber, foot=.02)
    X, U, H = 230, 150, 620
    slab(-X, X, -U, U, 26, H, "white", 5, 2)
    K.plate(rect(-X + 5, X - 5, 34, H - 8, 7), 17, "white", 4, x=-U - 11, axis="u", res=3)
    K.plate(rect(-X + 34, X - 34, 63, H - 37, 9), 3.5, "white", 1.8, x=-U - 21, axis="u", res=3)
    a, b, c = 88, 30, 356
    K.plate([(-b, c - a), (b, c - a), (b, c - b), (a, c - b), (a, c + b), (b, c + b), (b, c + a), (-b, c + a), (-b, c + b), (-a, c + b), (-a, c - b), (-b, c - b)], 1.2, "green", .3, x=-U - 23.2, axis="u")
    text("FIRST AID", 0, 210, 40, -U - 22.8, "green", .5, font=SANS)
    for v in (120, 520):
        K.cyl(v - 34, v + 34, 7, "zinc", (-X - 1, -U - 8, 0), "v", 2, 18)
    slab(X - 62, X - 34, -U - 24, -U - 20, 300, 372, "zinc", 3)
    K.rod([(X - 48, -U - 22, 312), (X - 48, -U - 46, 316), (X - 48, -U - 46, 356), (X - 48, -U - 22, 360)], 5, "zinc", res=3)
    K.cyl(-U - 27, -U - 20, 8, "zinc", (X - 48, 0, 286), "u", 1.5, 20)
    for x in (-X + 34, X - 34):
        for u in (-U + 30, U - 30):
            K.cyl(0, 28, 15, "black", (x, u, 0), "v", 3, 20)
    for x in (-X + 40, X - 40):
        slab(x - 26, x + 26, -80, 80, H, H + 1.5, "zinc", .4)


def register():
    """Point-of-sale till: steel cash drawer, slanted keyboard, tilted screen on a neck, receipt printer."""
    look("grey", L.plastic, (.050, .052, .056), (.085, .087, .090), gloss=.50, foot=.01, scuffs=.7, dirt=.4)
    look("drawer", L.painted, (.040, .041, .044), gloss=.50, wear=.8, rust=.1, foot=.01, size=.3, dirt=.5)
    look("key", L.plastic, (.52, .51, .47), gloss=.45, foot=.01, scuffs=.3, dirt=.6)
    look("red", L.plastic, (.45, .03, .02), gloss=.45, foot=.01, scuffs=.3, dirt=.5)
    look("green", L.plastic, (.03, .28, .07), gloss=.45, foot=.01, scuffs=.3, dirt=.5)
    look("glass", L.flat, (.010, .012, .015), rough=.10, dirt=.3, foot=.01)
    look("zinc", L.aluminium, (.6, .6, .6))
    look("paper", L.flat, (.74, .73, .69), rough=.8, dirt=.2, foot=.01)
    slab(-210, 210, -215, 215, 6, 108, "drawer", 4, 2)
    K.plate(rect(-198, 198, 14, 98, 4), 7, "drawer", 2, x=-218, axis="u", res=2)
    K.cyl(-229, -221, 12, "zinc", (0, 0, 60), "u", 2, 28)
    slab(-1.6, 1.6, -231, -227, 53, 67, "glass", .2)
    slab(-70, 70, -224, -221, 80, 84, "glass", .5)
    # body with its slanted top
    K.plate([(-205, 109), (190, 109), (190, 205), (90, 205), (20, 172), (-205, 132)], 390, "grey", 9, res=3)
    tilt = math.degrees(math.atan2(40, 225))
    def on(u):
        return 132 + (u + 205) * 40 / 225
    for r in range(5):
        for c in range(9):
            if c in (5,):
                continue
            x = -165 + c * 40
            u = -180 + r * 38
            mat = "red" if c == 0 and r > 2 else "green" if c == 8 and r < 2 else "key"
            with K.group() as g:
                slab(x - 16, x + 16, u - 15, u + 15, on(u) - 3, on(u) + 9, mat, 3.5, 2)
            for o in g.obs:
                c0 = K.P(x, u, on(u))
                o.data.transform(Matrix.Translation(c0) @ Matrix.Rotation(math.radians(tilt), 4, "X") @ Matrix.Translation(-c0))
    # screen
    K.rod([(-60, 120, 200), (-60, 126, 262), (-60, 96, 300)], 19, "grey", res=4)
    with K.group() as g:
        K.plate(rect(-215, 95, 270, 470, 12), 26, "grey", 6, x=80, axis="u", res=3)
        K.plate(rect(-201, 81, 286, 456, 4), 2, "glass", .3, x=66.4, axis="u")
    K.move(g.obs, rot=-14, about=(80, 300))
    # printer with a strip of paper
    slab(108, 192, 30, 186, 204, 262, "grey", 9, 3)
    K.plate([(96, 262), (98, 262), (86, 306), (62, 330), (61, 329), (84, 305)], 56, "paper", .1, x=150)


def duffel():
    """Black nylon duffel bag, half full: sagging top, zip along it, web handles and end caps."""
    look("nylon", L.flat, (.024, .025, .028), rough=.78, dirt=.8, foot=.05)
    look("web", L.flat, (.040, .040, .042), rough=.88, dirt=.7, foot=.03)
    look("zip", L.flat, (.012, .012, .012), rough=.45, dirt=.3, foot=.01)
    look("zinc", L.aluminium, (.42, .42, .42), rough=.30)
    N, M = 70, 56
    def at(t, a):                                     # t: -1..1 along, a: round it, 0 = top
        x = t * 330
        end = max(0.0, (abs(t) - .86) / .14)
        r = 1 - .16 * end ** 2.2
        sag = .86 + .14 * abs(t) ** 2 - .10 * math.exp(-((t - .15) / .30) ** 2)
        s, c = math.sin(a), math.cos(a)
        w = 158 * r * math.copysign(abs(s) ** .84, s) * (1.06 - .06 * c)
        h = 138 * r * math.copysign(abs(c) ** .80, c)
        v = 134 + h * (sag if c > 0 else 1.0)
        n = V((x / 90, s * 1.7, c * 1.7))
        fold = noise.noise(n * 1.1) * 15 + abs(noise.noise(n * 2.3 + V((4, 1, 2)))) * -17 + noise.noise(V((x / 24, s * 1.2, c * 1.2))) * 5
        k = 1 - .75 * end
        w += s * fold * k * .8
        v += c * fold * k * (1 if c > -.5 else .1)
        return (x + noise.noise(n * 1.7) * 8 * k, w, max(v, 3 + 2 * noise.noise(n)))
    rings = [[at(-1 + 2 * i / N, 2 * math.pi * j / M) for j in range(M)] for i in range(N + 1)]
    K.skin(rings, "nylon")
    top = lambda t, lift, side=0.0: (lambda p: (p[0], p[1], p[2] + lift))(at(t, side))
    K.rod([top(-.80 + 1.6 * i / 40, 1.0) for i in range(41)], 5.5, "zip", res=2)
    for i in range(64):
        p = top(-.79 + 1.58 * i / 63, 6)
        slab(p[0] - 1.7, p[0] + 1.7, p[1] - 5, p[1] + 5, p[2] - 1.5, p[2] + 1.0, "zinc", .3)
    p = top(.58, 9)
    slab(p[0] - 11, p[0] + 11, -6, 6, p[2] - 3, p[2] + 4, "zinc", 1.5)
    K.rod([(p[0] + 10, 0, p[2] + 2), (p[0] + 32, 8, p[2] - 1), (p[0] + 44, 20, p[2] - 5)], 3, "web", res=2)
    # seams at the ends, and the webbing that runs round the bag and becomes the handles
    for t in (-.86, .86):
        K.rod([at(t, 2 * math.pi * j / M) for j in range(M)], 4.0, "web", res=2, cyclic=True)
    def strap(pts, wide=19):
        rows = []
        for i, q in enumerate(pts):
            a_, b_ = V(pts[max(i - 1, 0)]), V(pts[min(i + 1, len(pts) - 1)])
            d = (b_ - a_).normalized()
            up = d.cross(V((1, 0, 0)))
            up = up.normalized() if up.length > .1 else V((0, 0, 1))
            sx = V((1, 0, 0))
            c = V(q)
            rows.append([tuple(c + sx * wide + up * 1.6), tuple(c - sx * wide + up * 1.6), tuple(c - sx * wide - up * 1.6), tuple(c + sx * wide - up * 1.6)])
        K.skin(rows, "web")
    for t in (-.36, .36):
        for s in (1, -1):
            pts = []
            for j in range(26):
                a = s * (.42 + (math.pi - .5) * j / 25)
                q = at(t, a)
                pts.append((q[0], q[1] * 1.022, q[2] + 2.5 * math.cos(a)))
            strap(pts)
    for s, fall in ((-1, 26), (1, -8)):                # two handles, flopped over the top
        a0, a1 = at(-.36, s * .42), at(.36, s * .42)
        pts = []
        for i in range(25):
            k = i / 24
            x = a0[0] + (a1[0] - a0[0]) * k
            arch = math.sin(math.pi * k) ** .7
            u = a0[1] * (1 - .9 * arch) + fall * arch
            pts.append((x, u, a0[2] + 3 + arch * (52 + s * 9) + 4 * math.sin(k * 9)))
        K.rod(pts, 8.5, "web", res=2)


# ------------------------------------------------------------------ the home base
def bench():
    """Workshop bench, 1.8 m: thick laminated beech top, angle-iron legs, a shelf underneath and a small bench vise."""
    look("top", L.wood, "x", light=(.46, .33, .20), dark=(.24, .15, .08), grey=.15, dirt=1.2, foot=.0)
    look("steel", L.painted, (.060, .075, .085), gloss=.45, wear=1.1, rust=.5, foot=.05, size=.6)
    look("zinc", L.galvanized, (.42, .42, .41), rust=.3, foot=.02)
    look("vise", L.painted, (.020, .055, .16), gloss=.42, wear=1.6, rust=.5, foot=.02, size=.3)
    look("jaw", L.aluminium, (.36, .36, .36), rough=.36, foot=.01)
    X, U, H = 900, 330, 860
    rnd = random.Random(3)
    for i in range(8):                                # staves of the top
        u = -U + i * (2 * U / 8)
        slab(-X + rnd.uniform(0, 2), X - rnd.uniform(0, 2), u + .5, u + 2 * U / 8 - .5, H - 45, H, "top", 1.6)
    for s in (-1, 1):
        for t in (-1, 1):
            x, u = s * (X - 90), t * (U - 50)
            slab(x - 25, x + 25, u - t * 25 - 2.5, u - t * 25 + 2.5, 6, H - 45, "steel", .8)
            slab(x - s * 25 - 2.5, x - s * 25 + 2.5, u - 25, u + 25, 6, H - 45, "steel", .8)
            slab(x - 40, x + 40, u - 40, u + 40, 0, 7, "steel", 1.2)
            for v in (140, 200):
                hexbolt((x, u - t * 28, v), (0, -t, 0), 6, "zinc")
        slab(s * (X - 90) - 20, s * (X - 90) + 20, -U + 50, U - 50, H - 90, H - 46, "steel", 1.5)
    for t in (-1, 1):
        slab(-X + 90, X - 90, t * (U - 42) - 4, t * (U - 42) + 4, H - 100, H - 46, "steel", 1.2)
        slab(-X + 90, X - 90, t * (U - 60) - 4, t * (U - 60) + 4, 180, 220, "steel", 1.2)
    for i in range(5):
        u = -U + 62 + i * 108
        roughen(slab(-X + 70, X - 70, u, u + 102, 220, 240, "top", 1.6), 1.2, 200, i)
    # vise at the left end of the front edge
    x = -X + 230
    slab(x - 70, x + 70, -U + 20, -U + 200, H, H + 24, "vise", 5, 2)
    slab(x - 48, x + 48, -U + 40, -U + 170, H + 20, H + 92, "vise", 12, 3)
    slab(x - 78, x + 78, -U + 22, -U + 60, H + 70, H + 152, "vise", 7, 3)
    slab(x - 78, x + 78, -U - 52, -U - 14, H + 70, H + 152, "vise", 7, 3)
    slab(x - 34, x + 34, -U - 60, -U + 60, H + 58, H + 98, "vise", 6, 2)
    slab(x - 74, x + 74, -U + 12, -U + 24, H + 118, H + 154, "jaw", 1)
    slab(x - 74, x + 74, -U - 16, -U - 4, H + 118, H + 154, "jaw", 1)
    K.cyl(-U - 120, -U - 40, 12, "jaw", (x, 0, H + 78), "u", 2, 24)
    K.cyl(-U - 122, -U - 92, 19, "jaw", (x, 0, H + 78), "u", 4, 24)
    K.cyl(x - 92, x + 92, 6.5, "jaw", (0, -U - 107, H + 78), "x", 1, 16)
    for s in (-1, 1):
        ball((x + s * 94, -U - 107, H + 78), 11, "jaw", seg=16)


def rack():
    """Boltless steel shelving, 1.2 m wide and 1.9 m high: slotted posts, four chipboard shelves on beams."""
    look("post", L.painted, (.040, .085, .16), gloss=.44, wear=1.0, rust=.4, foot=.05, size=.6)
    look("beam", L.painted, (.42, .12, .012), gloss=.44, wear=1.0, rust=.3, foot=.02, size=.6)
    look("board", L.wood, "x", light=(.44, .33, .21), dark=(.30, .21, .12), grey=.25, dirt=1.0, foot=.0)
    look("slot", L.flat, (.004, .004, .004), rough=.9, dirt=.0, foot=.0)
    X, U, H = 600, 220, 1900
    for s in (-1, 1):
        for t in (-1, 1):
            x, u = s * X, t * U
            slab(min(x, x - s * 38), max(x, x - s * 38), u - 1.5, u + 1.5, 4, H, "post", .5)
            slab(x - 1.5, x + 1.5, min(u, u - t * 38), max(u, u - t * 38), 4, H, "post", .5)
            slab(x - s * 19 - 24, x - s * 19 + 24, u - t * 19 - 24, u - t * 19 + 24, 0, 6, "slot", 1.5)
            for v in range(60, H - 30, 60):           # the keyholes the beams hook into
                slab(x - s * 19 - 4, x - s * 19 + 4, u + t * 1.0 - 1, u + t * 1.0 + 1, v, v + 18, "slot", .3)
    for v in (160, 720, 1280, 1820):
        for t in (-1, 1):
            slab(-X + 3, X - 3, t * (U - 8) - 4, t * (U - 8) + 4, v - 46, v, "beam", 1.5)
        for s in (-1, 1):
            slab(s * (X - 8) - 4, s * (X - 8) + 4, -U + 4, U - 4, v - 46, v, "beam", 1.5)
        slab(-X + 8, X - 8, -U + 8, U - 8, v - 4, v + 10, "board", 1.0)


def door(paint=(.050, .080, .070), wear=.9, faded=.35):
    """Steel security door in its frame, 1.0 x 2.1 m: pressed panels, three hinges, lever handle, two deadbolts, a peephole."""
    look("frame", L.painted, (.090, .095, .100), gloss=.48, wear=.8, rust=.6, foot=.25, size=1.0)
    look("leaf", L.painted, paint, gloss=.44, wear=wear, rust=.5, foot=.30, size=1.0, faded=faded)
    look("steel", L.aluminium, (.52, .52, .52), rough=.30, foot=.0)
    look("black", L.flat, (.012, .012, .012), rough=.4, foot=.0)
    X, H = 560, 2140
    K.plate(rect(-X, X, 0, H, 3), 110, "frame", 4, [rect(-X + 62, X - 62, -10, H - 62)], x=0, axis="u", res=2)
    K.plate(rect(-X + 66, X - 66, 8, H - 66, 3), 52, "leaf", 4, x=-8, axis="u", res=2)
    for lo, hi in ((130, 860), (1130, 1960)):
        K.plate(rect(-X + 170, X - 170, lo, hi, 14), 7, "leaf", 4, x=-36, axis="u", res=3)
        K.plate(rect(-X + 196, X - 196, lo + 26, hi - 26, 10), 5, "leaf", 3, x=-40, axis="u", res=3)
    for v in (260, 1070, 1880):
        K.cyl(v - 55, v + 55, 13, "steel", (-X + 62, -46, 0), "v", 2, 24)
    x = X - 120
    slab(x - 24, x + 24, -45, -34, 940, 1110, "steel", 4, 2)
    K.rod([(x, -44, 1040), (x, -84, 1040), (x - 14, -92, 1040), (x - 122, -92, 1036)], 9, "steel", res=4)
    K.cyl(-48, -40, 10, "black", (x, 0, 975), "u", 1, 20)
    for v in (1270, 700):
        K.lathe([(-34, 34), (-44, 33), (-50, 27), (-50, 0)], "steel", (x, 0, v), "u", 40)
        slab(x - 1.5, x + 1.5, -52, -49, v - 9, v + 9, "black", .3)
    K.lathe([(-34, 15), (-42, 14), (-44, 9), (-40, 0)], "steel", (0, 0, 1540), "u", 28)
    K.cyl(-41.5, -40, 8, "black", (0, 0, 1540), "u", .3, 20)
    slab(-X + 66, X - 66, -40, 24, 0, 9, "steel", 2)


def garage_door():
    """The same door in red, and above it an enamelled steel sign, 1.04 x 0.28 m, screwed to the wall (which starts at u = 20)."""
    door((.33, .010, .008), wear=1.5, faded=.12)
    look("enamel", L.painted, (.74, .72, .66), gloss=.24, wear=.8, rust=.9, foot=.0, size=.35, dirt=.6, faded=.15)
    look("letter", L.painted, (.40, .014, .011), gloss=.24, wear=.7, rust=.4, foot=.0, size=.35, dirt=.5, faded=.2)
    W, LO, HI = 520, 2215, 2495
    K.plate(rect(-W, W, LO, HI, 22), 7, "enamel", 2.5, x=-8, axis="u", res=4)
    K.plate(rect(-W + 14, W - 14, LO + 14, HI - 14, 14), .8, "letter", .2, [rect(-W + 24, W - 24, LO + 24, HI - 24, 8)], x=-11.7, axis="u", res=4)
    text("GARAGE", 0, (LO + HI) / 2, 250, -11.4, "letter", .5, font=SANS, space=1.04)
    for x in (-W + 44, W - 44):
        for v in (LO + 44, HI - 44):
            K.cyl(-5, 22, 9, "steel", (x, 0, v), "u", .5, 16)              # holds it off the wall
            K.lathe([(-11.4, 13), (-13, 13), (-13.6, 9), (-16, 7.5), (-17, 4), (-17, 0)], "steel", (x, 0, v), "u", 24)
            slab(x - 6, x + 6, -17.4, -16.6, v - 1, v + 1, "black", .1)


# ------------------------------------------------------------------ pictures of items
def _paper(c, r=.8):
    return lambda n: L.flat(n, c, rough=r, dirt=.1, foot=.0)


def cash():
    look("bill", _paper((.33, .37, .28)))
    look("ink", _paper((.075, .115, .075)))
    look("edge", _paper((.50, .52, .44)))
    look("band", _paper((.66, .46, .12)))
    for i, (x, u, yaw) in enumerate(((0, 0, 5), (6, -8, -6), (-5, 5, 14))):
        with K.group() as g:
            z = i * 13
            for k in range(8):
                slab(-78 + (k * 37 % 5) * .3, 78 + (k * 53 % 5) * .3, -33, 33, z + k * 1.5, z + k * 1.5 + 1.35, "edge" if k < 7 else "bill", .2)
            t = z + 12.05
            K.plate([(-29, -73), (29, -73), (29, 73), (-29, 73)], .3, "ink", 0, [[(-27, -71), (27, -71), (27, 71), (-27, 71)]], x=t, axis="v")
            o = K.cyl(t, t + .3, 19, "ink", (0, 0, 0), "v", 0, 40)
            o.data.transform(Matrix.Scale(.8, 4, (1, 0, 0)))
            for sx in (-1, 1):
                for sy in (-1, 1):
                    K.cyl(t, t + .3, 6.5, "ink", (sx * 60, sy * 19, 0), "v", 0, 20)
            slab(-17, 17, -34, 34, z - .4, z + 12.6, "band", .5)
        turned(g.obs, yaw)
        K.move(g.obs, x=x, u=u)


def gold():
    look("gold", lambda n: _metal(n, (.90, .56, .14), .22))
    for x, u, v, yaw in ((0, -22, 0, 0), (4, 24, 0, 3), (2, 2, 29, 78)):
        with K.group() as g:
            K.loft([(0, 0, 90, 60, 1, 14), (0, 28, 90, 46, 1, 14)], "gold") if False else K.skin([[(-62, -20, 0), (62, -20, 0), (62, 20, 0), (-62, 20, 0)], [(-56, -14, 28), (56, -14, 28), (56, 14, 28), (-56, 14, 28)]], "gold")
            for s, y, z in (("FINE GOLD", 0, 7), ("999.9", 0, 0)):
                t = text(s, 0, 0, 7.5, 0, "gold", .5, font=SANS)
                t.data.transform(Matrix.Rotation(math.radians(-90), 4, "X"))
                t.data.transform(Matrix.Translation(K.P(0, 4 if z else -5, 28.3)))
        turned(g.obs, yaw)
        K.move(g.obs, x=x, u=u, v=v)


def _metal(n, c, rough):
    nm = n.bump(n.noise(300, 3), .00006, n.bevel(.0012, 6))
    return c, n.add(rough, n.mul(n.noise(60, 4), .18)), 1.0, nm


def watch():
    look("gold", lambda n: _metal(n, (.86, .60, .26), .18))
    look("steel", lambda n: _metal(n, (.70, .70, .71), .20))
    look("face", L.flat, (.010, .022, .055), rough=.22, dirt=.0)
    for i in range(24):                               # bracelet, a loop lying on its side
        a = math.radians(24 + i * 312 / 23) - math.pi / 2
        x, v = 31 * math.cos(a), 27 * math.sin(a)
        with K.group() as g:
            slab(-3.4, 3.4, -10, -4, -1.6, 1.6, "steel", .8, 2)
            slab(-3.4, 3.4, -3.6, 3.6, -1.9, 1.9, "gold", .8, 2)
            slab(-3.4, 3.4, 4, 10, -1.6, 1.6, "steel", .8, 2)
        for o in g.obs:
            o.data.transform(Matrix.Translation(K.P(x, 0, v)) @ Matrix.Rotation(-(a + math.pi / 2), 4, "Y"))
    with K.group() as g:
        K.lathe([(-5, 17), (-3, 20), (3, 20), (5, 18.5)], "steel", (0, 0, 0), "u", 60)
        K.lathe([(-9, 14.6), (-8.4, 18), (-6, 19.6), (-4, 19.6)], "gold", (0, 0, 0), "u", 60, flutes=0)
        K.cyl(-7, -6, 15, "face", (0, 0, 0), "u", .1, 60)
        for i in range(12):
            a = i * math.pi / 6
            K.cyl(-7.8, -7, 1.0, "gold", (12 * math.sin(a), 0, 12 * math.cos(a)), "u", .2, 12)
        for a, r, w in ((.9, 7, .9), (-1.0, 10.5, .7)):
            K.rod([(0, -8.2, 0), (r * math.sin(a), -8.2, r * math.cos(a))], w * .6, "gold", res=1, smooth=False)
        K.cyl(19, 25, 3, "gold", (0, 0, 0), "x", .5, 20)
    for o in g.obs:
        o.data.transform(Matrix.Translation(K.P(0, 0, 29)) @ Matrix.Rotation(math.radians(-62), 4, "X"))


def jewelry():
    look("gold", lambda n: _metal(n, (.92, .62, .20), .16))
    look("stone", lambda n: _metal(n, (.80, .90, 1.0), .03))
    rnd = random.Random(2)
    for loop, (r, lift) in enumerate(((44, 0), (33, 3))):
        for i in range(int(r * 1.5)):
            a = 2 * math.pi * i / int(r * 1.5)
            c = V(((r + 3 * math.sin(a * 3)) * math.cos(a), (r * .72 + 3 * math.cos(a * 2)) * math.sin(a), 2.5 + lift))
            p = [(3.0 * math.cos(t), 1.9 * math.sin(t), 0) for t in (2 * math.pi * k / 10 for k in range(10))]
            o = K.rod(p, .8, "gold", res=1, cyclic=True)
            o.data.transform(Matrix.Translation(c * K.MM) @ Matrix.Rotation(a + math.pi / 2, 4, "Z") @ Matrix.Rotation(math.radians(20 if i % 2 else 80), 4, "X"))
    with K.group() as g:                              # a ring with a stone
        K.tube(-1.6, 1.6, 10.6, 8.8, "gold", (0, 0, 0), "u", .5, 60)
        K.lathe([(9, 1.5), (11.5, 3.6), (12.5, 4.2)], "gold", (0, 0, 0), "v", 24)
        K.lathe([(9.5, 0), (13.6, 4.9), (14.6, 4.7), (15.6, 2.9), (15.6, 0)], "stone", (0, 0, 0), "v", 8)
    for o in g.obs:
        o.data.transform(Matrix.Translation(K.P(0, -8, 11)) @ Matrix.Rotation(.5, 4, "Z") @ Matrix.Scale(1.35, 4))


def phone():
    look("frame", lambda n: _metal(n, (.30, .31, .33), .30))
    look("glass", L.flat, (.012, .014, .020), rough=.06, dirt=.05)
    look("dot", L.flat, (.05, .06, .09), rough=.05, dirt=.0)
    with K.group() as g:
        K.plate(rect(-36, 36, 0, 148, 11), 7.6, "frame", 2.2, x=0, axis="u", res=4)
        K.plate(rect(-34.4, 34.4, 1.6, 146.4, 9.6), .8, "glass", .3, x=-3.9, axis="u", res=3)
        K.cyl(-4.5, -4.2, 2.4, "dot", (0, 0, 139), "u", .05, 24)
        slab(36, 37, -1.4, 1.4, 90, 106, "frame", .4)
    K.move(g.obs, rot=26, about=(0, 0))


def laptop():
    look("shell", lambda n: _metal(n, (.46, .47, .49), .36))
    look("glass", L.flat, (.012, .014, .018), rough=.10, dirt=.1)
    look("key", L.flat, (.020, .020, .022), rough=.55, dirt=.2)
    K.plate([(-110, -158, 9), (110, -158, 9), (110, 158, 9), (-110, 158, 9)], 13, "shell", 2.5, x=7, axis="v", res=3)
    for r in range(5):
        for c in range(14):
            slab(-140 + c * 20, -123 + c * 20, 82 - r * 21, 99 - r * 21, 13.4, 15.2, "key", 1.0)
    slab(-46, 46, -98, -34, 13.3, 13.7, "shell", .1)
    with K.group() as g:
        K.plate(rect(-158, 158, 0, 218, 9), 6, "shell", 2, x=110, axis="u", res=3)
        K.plate(rect(-153, 153, 6, 212, 5), .8, "glass", .2, x=106.8, axis="u")
    K.move(g.obs, v=14, rot=-18, about=(110, 0))


def wallet():
    look("leather", L.flat, (.110, .046, .020), rough=.52, dirt=.5, foot=.0)
    look("thread", L.flat, (.24, .13, .06), rough=.8, dirt=.2)
    look("bill", _paper((.33, .37, .28)))
    look("card", L.plastic, (.02, .06, .22), gloss=.25, foot=.0, scuffs=.3, dirt=.2)
    slab(-56, 56, -38, 40, 7.5, 9, "bill", .3)
    slab(-50, 52, -36, 43, 9.4, 10.4, "bill", .3)
    for z in (2, 13):
        o = K.plate([(-44, -58, 7), (36, -58, 7), (36, 58, 7), (-44, 58, 7)], 5, "leather", 2.0, x=z + 1.5, axis="v", res=3)
        roughen(o, 1.0, 40, z)
    slab(-30, 48, -52, 8, 9.8, 10.8, "card", .3)
    K.rod([(-54, -40, 17.2), (54, -40, 17.2), (54, 32, 17.2), (-54, 32, 17.2)], .5, "thread", res=0, smooth=False, cyclic=True)


def bandage():
    look("gauze", _paper((.70, .67, .60), .95))
    look("wrap", L.plastic, (.10, .115, .075), gloss=.4, foot=.0, scuffs=.8, dirt=.4)
    K.lathe([(-38, 6), (-38, 24), (-37, 26), (37, 26), (38, 24), (38, 6)], "gauze", (0, 0, 26), "x", 60)
    for i in range(9):                                # the turns of the roll at its end
        K.tube(-38.6, -37, 25 - i * 2.2, 24.2 - i * 2.2, "gauze", (0, 0, 26), "x", .2, 48)
    o = K.plate([(-88, 1), (0, 1), (0, 2.6), (-88, 2.6)], 75, "gauze", .3, res=1)
    B.subdivide(o, 9)
    roughen(o, 2.6, 28, 3)


def medkit():
    look("nylon", L.flat, (.018, .15, .055), rough=.82, dirt=.35, foot=.0)
    look("web", L.flat, (.035, .035, .037), rough=.9, dirt=.3, foot=.0)
    look("white", L.flat, (.74, .74, .71), rough=.7, dirt=.2, foot=.0)
    o = slab(-95, 95, -42, 42, 0, 145, "nylon", 20, 5)
    B.subdivide(o, 12)
    roughen(o, 4.0, 45, 1)
    o = slab(-78, 78, -58, -38, 12, 112, "nylon", 9, 4)
    B.subdivide(o, 12)
    roughen(o, 3.0, 35, 5)
    a, b, c = 32, 11, 62
    K.plate([(-b, c - a), (b, c - a), (b, c - b), (a, c - b), (a, c + b), (b, c + b), (b, c + a), (-b, c + a), (-b, c + b), (-a, c + b), (-a, c - b), (-b, c - b)], 4, "white", .6, x=-61, axis="u")
    K.rod([(-88, -44, 122), (0, -47, 124), (88, -44, 122)], 3.2, "web", res=2)
    K.rod([(-34, 0, 143), (-30, 0, 166), (30, 0, 166), (34, 0, 143)], 5.5, "web", res=3)


def painkillers():
    look("amber", L.plastic, (.62, .20, .015), gloss=.14, foot=.0, scuffs=.2, dirt=.1)
    look("cap", L.plastic, (.72, .72, .70), gloss=.35, foot=.0, scuffs=.3, dirt=.2)
    look("label", _paper((.74, .74, .72)))
    look("ink", _paper((.03, .03, .04)))
    K.lathe([(0, 0), (0, 15), (1.5, 17), (56, 17), (58, 15)], "amber", axis="v", seg=48)
    K.lathe([(8, 17.1), (8, 17.35), (47, 17.35), (47, 17.1)], "label", axis="v", seg=48)
    K.lathe([(57, 15), (57, 19), (59, 19.6), (71, 19.6), (73, 18), (73, 0)], "cap", axis="v", seg=48)
    for i in range(36):
        with K.group() as g:
            slab(-.7, .7, -20.2, -18.8, 59, 71, "cap", .3)
        turned(g.obs, i * 10)
    for i, (s, z) in enumerate((("PAIN RELIEF", 5), ("500 MG", 4), ("24 TABLETS", 3))):
        t = text(s, 0, 36 - i * 8, z, 0, "ink", .15, font=SANS)
        for q in t.data.vertices:
            a = q.co.x * 1000 / 17.4
            r = 17.5 - q.co.y * 1000
            q.co.x, q.co.y = r * math.sin(a) * K.MM, -r * math.cos(a) * K.MM


def _key(c):
    """A flat safe key with a coloured plastic head, on a split ring. It lies on its side."""
    look("head", L.plastic, c, gloss=.42, foot=.0, scuffs=.3, dirt=.15)
    look("brass", lambda n: _metal(n, (.80, .62, .34), .24))
    look("steel", lambda n: _metal(n, (.66, .66, .67), .22))
    look("ink", _paper((.92, .91, .86)))
    flat = lambda pts: [(p[1], p[0], *p[2:]) for p in pts]
    with K.group() as g:
        # the blade, with the cuts that fit the lock
        K.plate(flat([(14, -4), (14, 4), (58, 4), (62, 0), (58, -4), (53, -4), (50, -1.6), (47, -4), (43, -4), (40, -.8), (36, -2.6), (33, -4), (29, -1.4), (25, -4)]), 2.2, "brass", .3, x=3.0, axis="v")
        slab(16, 56, 1.4, 2.4, 1.6, 4.4, "brass", .2)
        K.plate(flat([(-24, -9, 7), (12, -12, 7), (18, -6, 3), (18, 6, 3), (12, 12, 7), (-24, 9, 7)]), 7.0, "head", 1.6, [flat([(-21, -4, 3.5), (-14, -4, 3.5), (-14, 4, 3.5), (-21, 4, 3.5)])], x=3.0, axis="v")
        for x0, x1 in ((-8, 8), (-8, 2)):
            u = 2.4 if x1 == 8 else -2.4
            slab(x0, x1, u - .9, u + .9, 6.4, 6.7, "ink", .1)
    turned(g.obs, 24)
    n = 40
    for r, lift in ((11.5, 0), (12.6, 1.6)):
        pts = [(-26 + r * math.cos(2 * math.pi * k / n), -8 + r * math.sin(2 * math.pi * k / n), 3 + lift + 1.8 * math.cos(2 * math.pi * k / n)) for k in range(n + 1)]
        for a, b in zip(pts, pts[1:]):
            ball(a, 1.1, "steel")


def key_green():
    _key((.03, .42, .10))


def key_purple():
    _key((.27, .05, .50))


def key_gold():
    _key((.85, .50, .03))


def drill():
    """A small magnetic drill, the kind that holds itself on a steel plate: foot, column, motor, chuck and bit."""
    look("paint", L.painted, (.62, .16, .02), gloss=.45, wear=.5, rust=.05, foot=.0, dirt=.5, size=.4)
    look("black", L.plastic, (.025, .025, .028), gloss=.35, foot=.0, scuffs=.5, dirt=.4)
    look("chrome", L.aluminium, (.66, .66, .67), rough=.18, brushed=.3)
    look("steel", lambda n: _metal(n, (.40, .40, .42), .30))
    look("ink", _paper((.85, .84, .80)))
    slab(-38, 38, -80, 62, 0, 46, "black", 5, 3)                # the magnet
    slab(-41, 41, -82, 64, 0, 6, "steel", 1)
    slab(-34, 34, 6, 58, 46, 258, "paint", 6, 3)                # the column
    for x in (-15, 15):
        slab(x - 5, x + 5, -2, 8, 60, 250, "chrome", 1.5)       # the rails the motor slides on
    slab(-30, 30, -22, 2, 120, 226, "black", 4, 2)
    K.lathe([(128, 0), (128, 27), (134, 31), (150, 31), (152, 34), (216, 34), (220, 31), (268, 31), (278, 24), (281, 0)], "paint", (0, -50, 0), "v", seg=48)
    for k in range(5):
        K.cyl(224 + k * 8, 227 + k * 8, 31.6, "black", (0, -50, 0), "v", 0, 48)
    K.lathe([(84, 0), (84, 12), (92, 19), (118, 21), (128, 19), (128, 0)], "chrome", (0, -50, 0), "v", seg=40)
    for k in range(18):
        a = k / 18 * 2 * math.pi
        slab(21.3 * math.cos(a) - .9, 21.3 * math.cos(a) + .9, -50 + 21.3 * math.sin(a) - .9, -50 + 21.3 * math.sin(a) + .9, 96, 116, "steel", .2)
    K.lathe([(0, 0), (14, 5.5), (84, 5.5), (84, 0)], "steel", (0, -50, 0), "v", seg=24)
    for k in range(3):                                          # the wheel that pushes it down
        with K.group() as g:
            K.cyl(20, 92, 4.2, "chrome", (0, 0, 0), "v", .4, 16)
            ball((0, 0, 96), 10, "black")
        for o in g.obs:
            o.data.transform(Matrix.Rotation(math.radians(20 + k * 120), 4, "X"))
        K.move(g.obs, x=52, u=30, v=150)
    K.cyl(34, 60, 15, "chrome", (0, 30, 150), "x", 1, 32)
    slab(-34.4, -33.6, 14, 50, 80, 150, "ink", .1)


def vault_drill():
    """The big one, for the bank: a rail as long as your arm on two magnets, a heavy geared motor in a cage, a diamond core bit, a
    feed wheel, a hose for the cooling water and a battery. After the core and magnetic drills used to open vaults."""
    look("paint", L.painted, (.80, .52, .03), gloss=.45, wear=.55, rust=.05, foot=.0, dirt=.55, size=.5)
    look("black", L.plastic, (.025, .025, .028), gloss=.35, foot=.0, scuffs=.6, dirt=.45)
    look("chrome", L.aluminium, (.66, .66, .67), rough=.18, brushed=.3)
    look("steel", lambda n: _metal(n, (.36, .36, .38), .32))
    look("bit", lambda n: _metal(n, (.62, .60, .55), .26))
    look("red", L.plastic, (.50, .02, .015), gloss=.4, foot=.0, scuffs=.3, dirt=.2)
    look("ink", _paper((.88, .86, .80)))
    for x in (-74, 74):                                         # two magnets, joined by a plate
        slab(x - 36, x + 36, -70, 120, 0, 58, "black", 6, 3)
        slab(x - 39, x + 39, -73, 123, 0, 7, "steel", 1)
        hexbolt_at = [(x, -40), (x, 90)]
        for bx, bu in hexbolt_at:
            K.cyl(58, 66, 9, "chrome", (bx, bu, 0), "v", 1, 6)
    slab(-112, 112, 40, 112, 58, 74, "paint", 4, 3)
    slab(-46, 46, 34, 104, 74, 560, "paint", 8, 3)              # the column, with a rack and two rails
    for x in (-26, 26):
        slab(x - 7, x + 7, 22, 36, 84, 550, "chrome", 1.5)
    slab(-8, 8, 24, 36, 84, 550, "steel", .5)
    for k in range(46):
        slab(-8, 8, 20, 25, 88 + k * 10, 93 + k * 10, "steel", .4)
    slab(-50, 50, 30, 108, 556, 574, "black", 5, 3)
    slab(-58, 58, -10, 26, 236, 400, "black", 6, 3)             # the carriage
    c = (0, -78, 0)
    K.lathe([(204, 0), (204, 44), (214, 52), (262, 52), (266, 58), (384, 58), (390, 52), (470, 52), (486, 40), (490, 0)], "paint", c, "v", seg=64)
    for k in range(7):
        K.cyl(398 + k * 9, 402 + k * 9, 53, "black", c, "v", 0, 64)
    for k in range(20):
        a = k / 20 * 2 * math.pi
        slab(58 * math.cos(a) - 2.4, 58 * math.cos(a) + 2.4, -78 + 58 * math.sin(a) - 2.4, -78 + 58 * math.sin(a) + 2.4, 276, 374, "black", .8)
    K.lathe([(150, 0), (150, 24), (160, 34), (196, 36), (206, 32), (206, 0)], "chrome", c, "v", seg=48)
    # the core bit: a tube with a crown of diamond segments
    K.lathe([(14, 23), (14, 27), (152, 27), (152, 20), (150, 20)], "bit", c, "v", seg=48)
    for k in range(9):
        a = k / 9 * 2 * math.pi
        with K.group() as g:
            slab(20.5, 28.5, -6, 6, -2, 15, "steel", .8)
        for o in g.obs:
            o.data.transform(Matrix.Rotation(a, 4, "Z"))
        K.move(g.obs, x=c[0], u=c[1])
    # the feed wheel on the right
    K.cyl(56, 96, 19, "chrome", (0, 22, 318), "x", 1, 32)
    for k in range(4):
        with K.group() as g:
            K.cyl(16, 128, 5.6, "chrome", (0, 0, 0), "v", .6, 18)
            ball((0, 0, 134), 14, "black")
        for o in g.obs:
            o.data.transform(Matrix.Rotation(math.radians(25 + k * 90), 4, "X"))
        K.move(g.obs, x=84, u=22, v=318)
    # a cage around the motor, which is also the handle you carry it by
    for s in (-1, 1):
        K.rod([(s * 58, 14, 250), (s * 84, -60, 250), (s * 84, -150, 268), (s * 84, -150, 440), (s * 84, -60, 520), (s * 40, 60, 566)], 8, "steel", res=5)
    K.rod([(-84, -150, 356), (84, -150, 356)], 8, "steel", res=2)
    K.cyl(-46, 46, 13, "black", (0, -150, 356), "x", 3, 24)
    # battery and switch box on the column, hoses
    slab(-62, 62, 106, 178, 330, 520, "black", 9, 3)
    slab(-54, 54, 176, 184, 350, 500, "paint", 3, 3)
    K.cyl(520, 532, 12, "red", (30, 142, 0), "v", 2, 24)
    slab(-40, 4, 126, 158, 520, 526, "chrome", 1)
    K.rod([(-62, 140, 380), (-118, 110, 340), (-122, 10, 300), (-88, -50, 262), (-50, -70, 240)], 7, "black", res=10)
    K.rod([(-30, 150, 520), (-60, 120, 600), (-20, 10, 580), (0, -60, 486)], 6, "red", res=10)
    # what it says on it
    slab(-47.0, -46.2, 46, 92, 200, 420, "ink", .1)
    slab(46.2, 47.0, 46, 92, 380, 530, "ink", .1)


def c4():
    """The charge for the bank's front door: three M112 blocks taped side by side, the way the prologue of GTA 5 sticks one to a vault, with an
    electronic timer, two blasting caps and their wires. Lies on its back; on a door u is up. Sizes: M112 is 51 x 279 x 38 mm."""
    look("wrap", L.plastic, (.115, .125, .048), gloss=.42, foot=.0, scuffs=.9, dirt=.45)
    look("ink", _paper((.70, .56, .10)))
    look("tape", L.flat, (.016, .016, .018), rough=.62, dirt=.3, foot=.0)
    look("case", L.plastic, (.028, .029, .032), gloss=.45, foot=.0, scuffs=.8, dirt=.35)
    look("lcd", L.flat, (.10, .012, .008), rough=.16, dirt=.05, foot=.0)
    look("digit", lambda n: _metal(n, (.95, .05, .02), .35))
    look("key", L.plastic, (.22, .23, .24), gloss=.4, foot=.0, scuffs=.4, dirt=.3)
    look("cap", lambda n: _metal(n, (.70, .70, .71), .24))
    look("red", L.plastic, (.55, .018, .012), gloss=.5, foot=.0, scuffs=.2, dirt=.1)
    look("yellow", L.plastic, (.66, .46, .02), gloss=.5, foot=.0, scuffs=.2, dirt=.1)
    look("blue", L.plastic, (.02, .06, .34), gloss=.5, foot=.0, scuffs=.2, dirt=.1)
    look("steel", lambda n: _metal(n, (.42, .42, .44), .32))
    for i in (-1, 0, 1):
        x = i * 52.5
        o = slab(x - 25.5, x + 25.5, -139, 139, 1, 38, "wrap", 5, 4)
        B.subdivide(o, 12)
        roughen(o, .9, 26, 11 + i)
        for u in (-139, 139):                                   # the wrapper is folded shut at the ends
            slab(x - 22, x + 22, u - 1.6, u + 1.6, 10, 30, "wrap", .8)
        for w, u, z in (("CHARGE", 118, 7.2), ("DEMOLITION", 107, 6.2), ("BLOCK M112", 96, 6.2), ("1 1/4 LB", -100, 6.2), ("COMP C-4", -112, 7.2)):
            t = text(w, 0, 0, z, 0, "ink", .25, font=SANS)
            t.data.transform(Matrix.Rotation(math.radians(-90), 4, "X"))      # lying down, read from the front
            K.move([t], x=x, u=u, v=39.0)
    for u in (-74, 74):                                         # tape around the three
        slab(-80.5, 80.5, u - 20, u + 20, .2, 39.6, "tape", 5, 3)
        slab(-80.9, 80.9, u - 3, u + 17, .1, 40.1, "tape", 5, 3)
    # the timer
    slab(-47, 47, -46, 46, 39, 64, "case", 5, 3)
    slab(-43, 43, 6, 41, 63, 66.5, "case", 2.5, 2)
    slab(-37, 37, 10, 37, 66, 67.1, "lcd", 1)
    seg = {"0": "abcdef", "3": "abgcd", ":": ""}
    def digit(ch, x, u, h):
        w, t = h * .52, h * .13
        s = {"a": (0, w, h - t, h), "g": (0, w, h / 2 - t / 2, h / 2 + t / 2), "d": (0, w, 0, t), "f": (0, t, h / 2, h), "e": (0, t, 0, h / 2),
             "b": (w - t, w, h / 2, h), "c": (w - t, w, 0, h / 2)}
        for k in seg[ch]:
            a = s[k]
            slab(x + a[0] + .3, x + a[1] - .3, u + a[2] + .3, u + a[3] - .3, 67.1, 67.7, "digit", .1)
    for ch, x in (("0", -31), ("0", -17), ("3", 6), ("0", 20)):
        digit(ch, x, 14, 19)
    for u in (19, 28):
        slab(-1.6, 1.6, u - 1.6, u + 1.6, 67.1, 67.7, "digit", .1)
    for i in range(4):
        for j in range(3):
            slab(-37 + i * 14, -26 + i * 14, -40 + j * 14, -30 + j * 14, 63, 67.5, "key", 1.4, 2)
    K.cyl(63, 72, 5.2, "red", (31, -12, 0), "v", 1.5, 24)       # the light
    K.cyl(63, 70, 3.4, "steel", (31, -32, 0), "v", .6, 18)      # the switch
    K.rod([(31, -32, 69), (33, -27, 81)], 1.9, "steel", res=2)
    # a cap in each outer block, and the wires
    for s, a, b in ((-1, "red", "blue"), (1, "yellow", "red")):
        x = s * 63
        K.cyl(28, 62, 3.6, "cap", (x, 53, 0), "v", .6, 18)
        K.cyl(60, 67, 4.2, "steel", (x, 53, 0), "v", .8, 18)
        for c, d in ((a, -2.2), (b, 2.2)):
            K.rod([(x + d, 53, 64), (x + d, 55, 84), (s * 60 + d * 2, 38 + d * 3, 92), (s * 58, 18 + d * 3, 74), (s * 45, 12 + d * 3, 54)], 1.5, c, res=8)
    K.rod([(-30, 45, 54), (-34, 62, 66), (-8, 82, 58), (24, 84, 60), (36, 62, 68), (30, 45, 54)], 1.5, "yellow", res=8)


def _tread(n):
    """Diamond plate: worn green-gray paint, rust in the pits, and the raised lozenges walked down to bright steel."""
    col, rg, mt, nm = L.painted(n, (.085, .100, .088), gloss=.50, wear=1.9, rust=1.0, foot=.0, dirt=.9, size=.9, faded=.6)
    g = 1 / .034
    x, y, _ = n.xyz
    a, b = n.mul(n.add(x, 50.0), g), n.mul(n.add(y, 50.0), g)
    p, q = n.m("SUBTRACT", n.m("FRACT", a), .5), n.m("SUBTRACT", n.m("FRACT", b), .5)
    turn = n.m("SUBTRACT", 1.0, n.mul(n.m("MODULO", n.add(n.m("FLOOR", a), n.m("FLOOR", b)), 2.0), 2.0))
    q = n.mul(q, turn)
    along, across = n.mul(n.add(p, q), .7071 / .50), n.mul(n.m("SUBTRACT", p, q), .7071 / .125)
    r = n.add(n.mul(along, along), n.mul(across, across))
    up = n.ramp(n.split(n.geo.outputs["Normal"])[2], .25, .45)
    high = n.mul(n.ramp(r, 1.0, .35), up)
    shoes = n.mul(high, n.ramp(n.noise(5, 5, .6), .30, .62), .85)
    col = n.mix(n.mul(up, n.inv(high), n.ramp(n.noise(9, 6, .7), .42, .66), .75), col, rusty(n))
    col = n.mix(shoes, col, (.36, .345, .325))
    rg = n.add(rg, n.mul(shoes, -.22))
    nm = n.bump(high, .0022, nm)
    return col, rg, n.m("MAXIMUM", mt, n.mul(shoes, .8), clamp=True), nm


def hatch():
    """Steel cellar doors in a sidewalk, 1.0 x 1.3 m, after photos of the ones in New York: two leaves of diamond plate, level with the
    ground in a frame of angle steel, with a rim of concrete around it. Three parts, see Raid/Hatch.cs:
      Frame   stays in the ground
      Leaf    the one on the left, its hinge at x = -505; the other one is the same, turned around
      Bent    the same leaf after the C4, 3 metres to the right so that neither shades the other
    The shaft under it is drawn by Hatch.shader."""
    look("rim", L.concrete, (.30, .29, .27), stains=1.2, foot=.0)
    look("frame", L.painted, (.050, .056, .052), gloss=.5, wear=1.7, rust=1.0, foot=.0, dirt=.9)
    look("tread", _tread)
    look("back", L.painted, (.060, .066, .060), gloss=.55, wear=1.5, rust=1.0, foot=.0, dirt=.8)
    look("steel", L.galvanized, rust=.8, foot=.0)
    look("black", L.flat, (.010, .010, .010), rough=.6, foot=.0)
    ring = lambda x, u: [(-u, -x), (u, -x), (u, x), (-u, x)]
    K.set_part("Frame")
    K.plate(ring(660, 810), 60, "rim", 4, [ring(560, 710)], x=-22, axis="v", res=2)
    K.plate(ring(562, 712), 62, "frame", 2, [ring(511, 661)], x=-16, axis="v", res=2)
    for s in (-1, 1):
        for u in (-470, 0, 470):                                # the hinges' knuckles
            K.cyl(u - 55, u + 55, 9, "steel", (s * 520, 0, 14), "u", 1.5, 18)
        for u in (-685, 685):
            for x in (-400, 0, 400):
                K.lathe([(14, 9), (17, 8), (18.5, 4), (18.5, 0)], "steel", (x + s * 30, u, 0), "v", 16)

    def leaf(x0):
        slab(x0 - 504, x0 - 3, -655, 655, 3, 11, "tread", 1.5)
        obs = []
        for u in (-560, -190, 190, 560):                        # angle steel underneath, so that it carries a truck
            slab(x0 - 480, x0 - 30, u - 4, u + 4, -42, 3.5, "back", 1)
            slab(x0 - 480, x0 - 30, u - 4, u + 36, -46, -40, "back", 1)
        slab(x0 - 484, x0 - 476, -600, 600, -36, 3.4, "back", 1)
        slab(x0 - 30, x0 - 22, -600, 600, -36, 3.4, "back", 1)
        for u in (-62, 62):                                     # the handle, folded down in its cup
            K.cyl(11, 13.5, 11, "steel", (x0 - 62, u, 0), "v", 1, 18)
        K.rod([(x0 - 62, -62, 14.5), (x0 - 84, -56, 14.5), (x0 - 92, -36, 14.5), (x0 - 92, 36, 14.5), (x0 - 84, 56, 14.5), (x0 - 62, 62, 14.5)], 5, "steel", res=6)
        K.lathe([(10.8, 19), (12.4, 18), (12.6, 12), (11.6, 11), (11.6, 0)], "steel", (x0 - 62, 210, 0), "v", 24)      # the keyhole
        slab(x0 - 64, x0 - 60, 203, 217, 11.4, 11.9, "black", .1)
    K.set_part("Leaf")
    leaf(0)
    K.set_part("Bent")
    n = len(K.parts)
    leaf(3000)
    for k, o in enumerate(K.parts[n:]):
        B.subdivide(o, 45)
        for v in o.data.vertices:
            x, u = (v.co.x / K.MM - 2496) / 501, v.co.y / K.MM   # 0 at the hinge, 1 at the edge the C4 sat on
            deep = 150 * max(x, 0) ** 1.7 * math.exp(-(u / 330) ** 2) + 55 * max(x - .25, 0) ** 2 * (abs(u) / 655) ** 3 * (1 if u > 0 else -1.4)
            deep += 9 * noise.noise(V((x * 3, u / 160, 1.7)))
            v.co.z -= deep * K.MM
            v.co.x -= deep * .22 * max(x, 0) * K.MM


def cash_bundle():
    """Ten straps of a hundred notes each, the way they lie on the pallets in the vault, held by two rubber bands."""
    look("bill", _paper((.33, .37, .28)))
    look("ink", _paper((.075, .115, .075)))
    look("edge", _paper((.46, .48, .40)))
    look("band", _paper((.66, .43, .08)))
    look("rubber", L.plastic, (.45, .20, .06), gloss=.3, foot=.0, scuffs=.1, dirt=.1)
    rnd = random.Random(4)
    for i in range(10):
        with K.group() as g:
            z = i * 11.4
            for k in range(5):
                slab(-78 + rnd.uniform(-.6, .6), 78 + rnd.uniform(-.6, .6), -33, 33, z + k * 2.1, z + k * 2.1 + 1.95, "edge" if i < 9 or k < 4 else "bill", .2)
            slab(-16, 16, -33.8, 33.8, z - .3, z + 10.9, "band", .5)
            if i == 9:
                t = z + 10.4
                K.plate([(-29, -73), (29, -73), (29, 73), (-29, 73)], .4, "ink", 0, [[(-27, -71), (27, -71), (27, 71), (-27, 71)]], x=t, axis="v")
                for sx in (-1, 1):
                    o = K.cyl(t, t + .4, 17, "ink", (0, 0, 0), "v", 0, 40)
                    o.data.transform(Matrix.Translation(K.P(sx * 40, 0, 0)) @ Matrix.Scale(.72, 4, (1, 0, 0)))
                    for sy in (-1, 1):
                        K.cyl(t, t + .4, 6, "ink", (sx * 62, sy * 20, 0), "v", 0, 20)
        turned(g.obs, rnd.uniform(-1.6, 1.6))
        K.move(g.obs, x=rnd.uniform(-1.4, 1.4), u=rnd.uniform(-1.2, 1.2))
    for x in (-50, 50):
        K.rod([(x, -34.6, 0), (x, -34.8, 57), (x, -34.6, 114), (x, 0, 115.4), (x, 34.6, 114), (x, 34.8, 57), (x, 34.6, 0), (x, 0, -.8)], 1.5, "rubber", res=2, cyclic=True)


def liquor():
    """A square whiskey bottle."""
    look("glass", L.flat, (.30, .10, .015), rough=.05, dirt=.0, foot=.0)
    look("cap", L.plastic, (.016, .016, .018), gloss=.4, foot=.0, scuffs=.2, dirt=.1)
    look("label", _paper((.78, .72, .58)))
    look("ink", _paper((.03, .025, .02)))
    look("red", _paper((.42, .04, .03)))
    slab(-41, 41, -30, 30, 0, 168, "glass", 9, 4)
    K.lathe([(160, 30), (172, 26), (184, 17), (196, 13.5), (226, 13.5)], "glass", axis="v", seg=48)
    K.lathe([(214, 14.2), (214, 16.4), (250, 16.4), (252, 15), (252, 0)], "cap", axis="v", seg=48)
    slab(-34, 34, -30.8, -29.8, 34, 136, "label", .2)
    slab(-34, 34, -31.0, -30.6, 126, 131, "red", .05)
    slab(-34, 34, -31.0, -30.6, 39, 42, "red", .05)
    for s, v, z in (("OLD MILL", 108, 13), ("STRAIGHT BOURBON", 88, 6), ("WHISKEY", 68, 12), ("AGED 12 YEARS", 52, 5.5)):
        text(s, 0, v, z, -31.2, "ink", .2, font=SANS)


def medicine():
    """Prescription pills: two boxes and a strip."""
    look("card", _paper((.84, .85, .84), .55))
    look("blue", _paper((.03, .22, .46), .5))
    look("ink", _paper((.03, .03, .04)))
    look("foil", L.aluminium, (.72, .72, .73), rough=.25, brushed=.1)
    look("pill", L.plastic, (.80, .80, .78), gloss=.5, foot=.0, scuffs=.0, dirt=.0)
    for k, (x, u, v, yaw) in enumerate(((0, 14, 0, 4), (4, 12, 34, -7))):
        with K.group() as g:
            slab(-62, 62, -26, 26, 0, 33, "card", 1.2)
            slab(-62.2, -30, -26.2, 26.2, .2, 33.2, "blue", 1.2)
            text("REMEDOL", 14, 18, 11, -26.3, "ink", .2, font=SANS)
            text("500 MG", 14, 7, 6.5, -26.3, "ink", .2, font=SANS)
        turned(g.obs, yaw)
        K.move(g.obs, x=x, u=u, v=v)
    with K.group() as g:
        slab(-48, 48, -20, 20, 0, 1.0, "foil", .3)
        for i in range(5):
            for j in range(2):
                K.lathe([(1, 7), (4, 6.4), (6, 4), (6.4, 0)], "pill", (-36 + i * 18, -9 + j * 18, 0), "v", seg=24)
    turned(g.obs, -18)
    K.move(g.obs, x=4, u=-46)


def round_(x, u, v, r, case, bullet, lean=0.0, nose="pointed", yaw=0.0):
    """One cartridge standing up. r: half its width, case and bullet: lengths, all in mm."""
    n = r * (.62 if nose == "pointed" and case > 25 else .94)
    prof = [(0, 0), (0, r), (1.2, r), (1.6, r * .86), (2.6, r * .86), (3.2, r)]
    prof += [(case * .78, r * .96), (case * .87, n * 1.08), (case, n * 1.06)] if n < r * .9 else [(case, r * .98)]
    with K.group() as g:
        K.lathe(prof, "brass", (0, 0, 0), "v", 28)
        if nose == "pointed":
            K.lathe([(case - 1, n)] + [(case + bullet * t, n * (1 - t ** 2.1)) for t in (.15, .3, .45, .6, .75, .88, .96, 1)], "copper", (0, 0, 0), "v", 28)
        else:
            K.lathe([(case - 1, n)] + [(case + bullet * t, n * math.sqrt(max(0, 1 - t ** 2.4))) for t in (.2, .4, .6, .75, .88, .96, 1)], "copper", (0, 0, 0), "v", 28)
    if lean:
        for o in g.obs:
            o.data.transform(Matrix.Rotation(yaw, 4, "Z") @ Matrix.Translation(K.P(0, 0, r)) @ Matrix.Rotation(math.radians(90), 4, "X"))
    K.move(g.obs, x=x, u=u, v=v)


def _ammo(c, words, r, case, bullet, nose="pointed"):
    look("box", _paper(c, .7))
    look("ink", _paper((.03, .03, .03)))
    look("brass", lambda n: _metal(n, (.80, .54, .20), .22))
    look("copper", lambda n: _metal(n, (.72, .33, .16), .26))
    k = 1.0
    w = 46
    slab(-w, w, 6, 50, 0, 62, "box", 1.2)
    slab(-w - .5, w + .5, 5, 51, 40, 63, "box", 1.2)
    text(words[0], 0, 24, 15, 5.8, "ink", .2, font=SANS)
    text(words[1], 0, 51, 7, 4.8, "ink", .2, font=SANS)
    s = 62 / max(62, case + bullet)
    for i in range(4):
        round_(-34 + i * (r * 2 * s + 6), -10 - (i % 2) * 5, 0, r * s, case * s, bullet * s, nose=nose)
    round_(18, -34, 0, r * s, case * s, bullet * s, 1, nose, .9)


def ammo_9mm():
    _ammo((.46, .36, .20), ("9 MM", "50 CARTRIDGES"), 4.9, 19, 10.5, "round")


def ammo_556():
    _ammo((.20, .24, .13), ("5.56", "30 CARTRIDGES"), 4.8, 45, 14)


def ammo_762():
    _ammo((.40, .27, .15), ("7.62", "30 CARTRIDGES"), 5.8, 41, 17)


def ammo_50():
    _ammo((.14, .15, .17), (".50", "5 CARTRIDGES"), 10, 99, 40)


def ammo_12g():
    look("box", _paper((.42, .05, .03), .6))
    look("ink", _paper((.72, .70, .62)))
    look("brass", lambda n: _metal(n, (.80, .54, .20), .24))
    look("hull", L.plastic, (.50, .018, .012), gloss=.30, foot=.0, scuffs=.3, dirt=.1)
    slab(-52, 52, 8, 72, 0, 62, "box", 1.5)
    text("12 GAUGE", 0, 38, 15, 7.6, "ink", .3, font=SANS)
    text("25 SHELLS", 0, 19, 8, 7.6, "ink", .3, font=SANS)
    def shell(x, u, lie=None):
        with K.group() as g:
            K.lathe([(0, 0), (0, 11.2), (1.4, 11.2), (1.6, 10.2), (15, 10.2), (15.6, 9.8)], "brass", (0, 0, 0), "v", 36)
            K.lathe([(15, 10), (56, 10), (58, 9), (57, 6), (54, 0)], "hull", (0, 0, 0), "v", 36)
            for i in range(3):
                with K.group() as h:
                    slab(-9, 9, -.5, .5, 55.5, 58, "hull", .2)
                turned(h.obs, i * 60)
        if lie is not None:
            for o in g.obs:
                o.data.transform(Matrix.Rotation(lie, 4, "Z") @ Matrix.Translation(K.P(0, 0, 11)) @ Matrix.Rotation(math.radians(90), 4, "X"))
        K.move(g.obs, x=x, u=u)
    shell(-38, -14); shell(-10, -18); shell(38, -34, 1.1)


def scrap():
    look("rust", L.iron, .3)
    look("zinc", L.galvanized, rust=.9, foot=.0)
    look("paint", L.painted, (.05, .09, .16), wear=2.4, rust=1.0, size=.2, foot=.0)
    K.lathe([(0, 12), (0, 34), (8, 34), (8, 12)], "rust", (-20, 6, 8), "v", 14, closed=True)
    for i in range(14):
        with K.group() as g:
            slab(-3.4, 3.4, 32, 41, 9, 15, "rust", .8)
        turned(g.obs, i * 360 / 14)
        K.move(g.obs, x=-20, u=6)
    o = slab(-10, 66, -30, 26, 0, 2.4, "paint", .4)
    B.subdivide(o, 8); roughen(o, 7, 40, 2)
    for x, u, yaw in ((30, -20, .4), (44, 8, 1.7), (12, -34, 2.6)):
        with K.group() as g:
            K.cyl(0, 40, 5, "zinc", (0, 0, 0), "u", .8, 20)
            K.cyl(-7, 0, 9.5, "zinc", (0, 0, 0), "u", 1, 6)
            K.cyl(24, 32, 9.5, "zinc", (0, 0, 0), "u", 1, 6)
        for o in g.obs:
            o.data.transform(Matrix.Translation(K.P(x, u, 13)) @ Matrix.Rotation(yaw, 4, "Z"))
    K.rod([(-60, -30, 5), (-20, -36, 5), (10, -20, 14), (50, 30, 10), (62, 40, 8)], 4.5, "rust", res=3)


def electronics():
    look("board", L.flat, (.010, .085, .035), rough=.42, dirt=.2, foot=.0)
    look("chip", L.flat, (.014, .014, .016), rough=.45, dirt=.1, foot=.0)
    look("tin", lambda n: _metal(n, (.66, .66, .66), .28))
    look("gold", lambda n: _metal(n, (.86, .58, .20), .24))
    look("blue", L.plastic, (.02, .06, .28), gloss=.3, foot=.0, scuffs=.1, dirt=.1)
    slab(-70, 70, -48, 48, 0, 1.8, "board", .3)
    rnd = random.Random(6)
    for x, u, a, b in ((-20, 8, 17, 17), (34, -20, 11, 15), (36, 20, 8, 8), (-52, -22, 8, 12)):
        slab(x - a, x + a, u - b, u + b, 1.8, 5, "chip", .4)
        for s in (-1, 1):
            for i in range(int(b * 2 / 3)):
                slab(min(x + s * a, x + s * (a + 3)), max(x + s * a, x + s * (a + 3)), u - b + 1 + i * 3, u - b + 2.2 + i * 3, 1.8, 2.8, "tin", .1)
    for i in range(5):
        x, u = -60 + i * 12, 36
        K.lathe([(1.8, 4.6), (15, 4.6), (16, 4.2), (16, 0)], "blue", (x, u, 0), "v", 24)
        K.cyl(16, 16.3, 3.8, "tin", (x, u, 0), "v", .1, 24)
    for i in range(46):
        x, u = rnd.uniform(-66, 66), rnd.uniform(-44, 28)
        slab(x - 1.6, x + 1.6, u - .9, u + .9, 1.8, 2.9, rnd.choice(("chip", "tin", "gold")), .1)
    for i in range(22):
        slab(8 + i * 2.6, 9.7 + i * 2.6, -48.5, -41, 1.5, 2.1, "gold", .1)


def cloth():
    look("canvas", L.flat, (.17, .165, .115), rough=.95, dirt=.4, foot=.0)
    for i in range(5):
        o = slab(-72 + i, 72 - i * 1.6, -50, 50 - i, i * 9, i * 9 + 8.4, "canvas", 4, 4)
        B.subdivide(o, 7)
        roughen(o, 4.2, 38, i * 3)


def water():
    look("pet", L.flat, (.34, .50, .60), rough=.07, dirt=.0, foot=.0)
    look("cap", L.plastic, (.02, .09, .42), gloss=.35, foot=.0, scuffs=.2, dirt=.1)
    look("label", _paper((.05, .20, .50), .4))
    look("ink", _paper((.76, .78, .80)))
    prof = [(0, 0), (0, 24), (3, 31), (10, 32)]
    for i in range(6):
        z = 20 + i * 11
        prof += [(z, 32), (z + 3, 30.4), (z + 6, 32)]
    prof += [(94, 32), (138, 32), (150, 31), (172, 21), (186, 13.5), (192, 13)]
    K.lathe(prof, "pet", axis="v", seg=56)
    K.lathe([(94, 32.2), (94, 32.6), (138, 32.6), (138, 32.2)], "label", axis="v", seg=56)
    K.lathe([(190, 12), (190, 15), (204, 15), (206, 14), (206, 0)], "cap", axis="v", seg=48)
    t = text("WATER", 0, 115, 15, 0, "ink", .2, font=SANS)
    for q in t.data.vertices:
        a = q.co.x * 1000 / 32.7
        r = 32.8 - q.co.y * 1000
        q.co.x, q.co.y = r * math.sin(a) * K.MM, -r * math.cos(a) * K.MM


def food():
    look("tin", lambda n: _metal(n, (.70, .70, .69), .26))
    look("label", _paper((.44, .055, .025), .5))
    look("ink", _paper((.74, .66, .46)))
    K.lathe([(0, 0), (2, 33), (0, 35), (0, 37), (3, 37), (4, 36)] + [q for i in range(24) for q in ((5 + i * 4, 36), (7 + i * 4, 35.6))] + [(102, 36), (103, 37), (106, 37), (106, 35), (103, 34), (103, 0)], "tin", axis="v", seg=64)
    K.lathe([(9, 36.2), (9, 36.6), (97, 36.6), (97, 36.2)], "label", axis="v", seg=64)
    K.plate([(10, -6, 5), (30, -6, 5), (30, 6, 5), (10, 6, 5)], 1.4, "tin", .5, [K.circle(22, 0, 4)], x=105, axis="v")
    for s, z, v in (("BEEF", 17, 62), ("STEW", 17, 43), ("400 G", 6.5, 24)):
        t = text(s, 0, v, z, 0, "ink", .2, font=SANS)
        for q in t.data.vertices:
            a = q.co.x * 1000 / 36.7
            r = 36.8 - q.co.y * 1000
            q.co.x, q.co.y = r * math.sin(a) * K.MM, -r * math.cos(a) * K.MM


def bag_small():
    _pack((.030, .031, .034), 1.0)


def bag_large():
    _pack((.115, .108, .070), 1.25)


def _pack(c, big):
    """A backpack from the front: two pockets, straps with buckles, a carry loop."""
    look("nylon", L.flat, c, rough=.82, dirt=.4, foot=.0)
    look("web", L.flat, tuple(v * .6 for v in c), rough=.9, dirt=.3, foot=.0)
    look("clip", L.plastic, (.015, .015, .016), gloss=.4, foot=.0, scuffs=.3, dirt=.2)
    H = 440 * big
    def soft(*a, r, amt, seed):
        o = slab(*a, "nylon", r, 5)
        B.subdivide(o, 22)
        roughen(o, amt, 70, seed)
        roughen(o, amt * .5, 26, seed + 3)
    soft(-150, 150, -70, 80, 0, H, r=58, amt=11, seed=1)
    soft(-120, 120, -128, -60, 24, H * .46, r=28, amt=8, seed=2)
    soft(-112, 112, -112, -58, H * .53, H * .86, r=26, amt=8, seed=3)
    if big > 1.1:
        for s in (-1, 1):
            soft(min(s * 140, s * 200), max(s * 140, s * 200), -50, 60, 30, H * .52, r=26, amt=7, seed=5 + s)
    for x in (-78, 78):
        K.rod([(x, -72, H - 12), (x, -100, H * .92), (x, -122, H * .72), (x, -132, H * .50), (x, -138, H * .3), (x, -130, 26)], 7, "web", res=2)
        slab(x - 16, x + 16, -146, -128, H * .47, H * .56, "clip", 4, 2)
    K.rod([(-40, -10, H - 6), (-36, -12, H + 30), (36, -12, H + 30), (40, -10, H - 6)], 8, "web", res=3)
    for v, w, u in ((H * .43, 104, -133), (H * .83, 96, -116)):
        K.rod([(-w, u + 18, v - 12), (-w * .6, u, v), (w * .6, u, v), (w, u + 18, v - 12)], 3, "clip", res=2)


def handcuffs():
    look("steel", lambda n: _metal(n, (.62, .62, .63), .20))
    for s in (-1, 1):
        with K.group() as g:
            K.plate(K.arcband(0, 0, 26, 32, -40, 250, 30), 6, "steel", 1.2, x=4, axis="v")
            K.plate([(-34, -20, 5), (-20, -26, 5), (-20, 22, 5), (-36, 18, 5)], 11, "steel", 2, x=5.5, axis="v")
        turned(g.obs, 90 * s + 20)
        K.move(g.obs, x=s * 46)
    for i in range(3):
        o = K.rod([(5.5 * math.cos(t), 3.6 * math.sin(t), 0) for t in (2 * math.pi * k / 12 for k in range(12))], 1.4, "steel", res=2, cyclic=True)
        o.data.transform(Matrix.Translation(K.P(-8 + i * 8, 0, 6)) @ Matrix.Rotation(math.radians(90 * (i % 2)), 4, "X"))


CONTAINERS = ["safe", "ammo", "crate", "toolbox", "medical", "register", "duffel"]
ITEMS = ["cash", "cash_bundle", "gold", "watch", "jewelry", "phone", "laptop", "wallet", "bandage", "medkit", "painkillers", "ammo_9mm", "ammo_556", "ammo_762", "ammo_12g", "ammo_50",
         "scrap", "electronics", "cloth", "water", "food", "bag_small", "bag_large", "handcuffs", "key_green", "key_purple", "key_gold", "drill", "vault_drill", "c4", "liquor", "medicine"]
GUNS = ["jericho", "glock", "mp5", "uzi", "m4", "ak47", "scar", "rpk", "m870", "saiga", "aa12", "svd", "barrett"]


def picture(path, lo, hi, side=False, size=(256, 256)):
    """The item on nothing, lit like in a shop window."""
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.samples = 40
    scn.cycles.use_denoising = True
    scn.render.film_transparent = True
    scn.render.image_settings.color_mode = "RGBA"
    scn.render.resolution_x, scn.render.resolution_y = size
    scn.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); scn.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.75, .82, .95, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = .55
    c = (lo + hi) / 2
    big = (hi - lo).length
    d = V((1, 0, 0)) if side else V((-.42, -.80, .52)).normalized()
    look_ = lambda o, v: setattr(o, "rotation_euler", v.to_track_quat("-Z", "Y").to_euler())
    for loc, e, s in (((-1.0, -.6, 1.5), 75, .8), ((1.3, -.8, .5), 28, .9), ((.3, 1.4, 1.0), 60, .5)):
        v = V(loc) if not side else V((abs(loc[1]) + .4, loc[0], loc[2]))
        l = bpy.data.lights.new("l", "AREA"); l.energy = e * big * big; l.size = s * big * 1.4
        o = bpy.data.objects.new("l", l); o.location = c + v * big * 1.5
        look_(o, -v); scn.collection.objects.link(o)
    cam = bpy.data.cameras.new("c"); co = bpy.data.objects.new("c", cam); scn.collection.objects.link(co); scn.camera = co
    cam.type = "ORTHO"; cam.clip_start = .0001; cam.clip_end = 100
    co.location = c + d * big * 3
    look_(co, -d)
    bpy.context.view_layer.update()
    # just big enough for everything to fit
    inv = co.matrix_world.inverted()
    pts = [inv @ (o.matrix_world @ q.co) for o in scn.objects if o.type == "MESH" for q in o.data.vertices]
    x0, x1 = min(p.x for p in pts), max(p.x for p in pts)
    y0, y1 = min(p.y for p in pts), max(p.y for p in pts)
    co.location += co.matrix_world.to_3x3() @ V(((x0 + x1) / 2, (y0 + y1) / 2, 0))
    cam.ortho_scale = max(x1 - x0, (y1 - y0) * size[0] / size[1]) * 1.08
    scn.render.filepath = path
    bpy.ops.render.render(write_still=True)


def icons(out, only):
    os.makedirs(out, exist_ok=True)
    for n in only or ITEMS + GUNS + ["vest", "plate"]:
        K.reset()
        if n in ITEMS:
            globals()[n]()
            for o in K.parts:
                K._smooth(o)
        else:
            f = f"guns/{n}" if n in GUNS else f"armor/{n}"
            bpy.ops.import_scene.gltf(filepath=os.path.join(HERE, "..", "..", "assets", f + ".gltf"))
            for o in list(bpy.data.objects):          # the red dot's lens and the like
                if o.type != "MESH":
                    o.hide_render = True
        obs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
        bpy.context.view_layer.update()
        pts = [o.matrix_world @ q.co for o in obs for q in o.data.vertices]
        lo = V([min(p[i] for p in pts) for i in range(3)]); hi = V([max(p[i] for p in pts) for i in range(3)])
        picture(os.path.join(os.path.abspath(out), n + ".png"), lo, hi, n in GUNS, (384, 192) if n in GUNS else (256, 256))
        print("ICON", n, flush=True)


if __name__ == "__main__":
    a = sys.argv[1:]
    if a[0] == "icons":
        icons(a[1], a[2:])
    else:
        K.reset()
        globals()[a[0]]()
        if "--draft" in a:
            K.preview(a[a.index("--draft") + 1], ("LQ",), (600, 600), 10)
        else:
            out = os.path.abspath(a[a.index("--out") + 1])
            os.makedirs(out, exist_ok=True)
            K.TONE[a[0]] = 1.0
            K.finish(a[0], out, 1024 if a[0] in ("toolbox", "ammo") else 2048)
            clean.clean(os.path.join(out, a[0] + ".gltf"))
