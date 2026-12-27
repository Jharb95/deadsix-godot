"""
Builds the perk machine, the injector you jab into your leg, and the boss's welding mask.
  python3 tools/perks/build.py machine --out assets/perks       (machine, injector, stim, mask or torch; 1 to 4 minutes each, needs: pip install bpy)
  --draft PREFIX   only a quick picture, nothing saved to the game
Same kit as the street objects (tools/pieces/build.py): millimetres, x = right, u = away from you, v = up. The
front faces -u, which is +Z in Godot.

machine   after photos of glass-front snack machines (Wikimedia Commons): a sheet steel cabinet, a big window with wire
          coils on trays, a column on the right with display, keypad, coin slot and lock, and a delivery flap at the bottom.
injector  after the US Army's photo of its own auto-injectors (AutoinjectorMarkI.jpg, public domain): a clear tube with a
          printed sleeve, a dark needle end and a coloured safety cap.
mask      after photos of steel welding helmets: a bent shell with a square window in a raised frame, pivot knobs at the
          temples. Ours is cut from plate and welded together by hand.
The sign, the glass and the coloured caps are separate parts; the game paints those per perk (scripts/perk_machine.gd).
"""
import os, sys, math, random
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "pieces"))
import build as B
from build import K, L, look, slab, text, hexbolt, roughen, dent, Matrix
import bpy, bmesh, clean

W, D, H = 760, 600, 1830          # the whole machine
WIN = (-335, 170, 640, 1500)      # the window: x0, x1, v0, v1
FLAP = (-250, 110, 330, 480)


def machine():
    look("steel", L.painted, (.090, .100, .098), gloss=.46, wear=1.4, rust=1.15, size=.9, foot=.22, dirt=1.0, faded=.35, ao=.2)
    look("inside", L.painted, (.30, .31, .30), gloss=.5, wear=.3, rust=.25, size=.8, foot=0, dirt=.7, faded=.1, ao=.25)
    look("trim", L.aluminium, (.46, .46, .455), foot=.1, dirt=.8, rough=.36, scratches=1.6)
    look("black", L.plastic, (.018, .018, .019), gloss=.42, foot=.05, dirt=.8)
    look("rubber", L.rubber, foot=.05)
    look("zinc", L.galvanized, rust=.5, foot=.1)
    look("wire", L.galvanized, (.50, .51, .52), rust=.15, foot=0, dirt=.3)
    look("white", L.tape, (.60, .60, .57), foot=0)
    look("yellow", L.tape, (.62, .40, .02), foot=0)
    look("clear", L.plastic, (.36, .40, .38), gloss=.2, foot=0, dirt=.2)
    look("sleeve", L.plastic, (.50, .43, .30), gloss=.4, foot=0, dirt=.4)
    look("needle", L.plastic, (.010, .045, .030), gloss=.3, foot=0, dirt=.2)
    look("lcd", L.flat, (.05, .30, .12), .25, dirt=.2, foot=0)
    x0, x1, u0, u1 = -W / 2, W / 2, -D / 2, D / 2
    K.set_part("Body")
    # feet
    for x in (x0 + 60, x1 - 60):
        for u in (u0 + 60, u1 - 60):
            K.cyl(0, 14, 30, "rubber", (x, u, 0), "v", 3, 20)
            K.cyl(12, 62, 12, "zinc", (x, u, 0), "v", 1, 14)
    # cabinet: sides, back, top, bottom; the front is a door 40 deep
    dents = [((x0, -60, 700), 260, (26, 0, 0)), ((x0, 120, 1300), 180, (17, 0, 0)), ((x1, 40, 420), 230, (-30, 0, 0)), ((x1, -90, 1180), 170, (-18, 0, 0))]
    for x, s in ((x0 + 3, 1), (x1 - 3, -1)):
        o = slab(x - 3, x + 3, u0 + 42, u1, 60, H, "steel", 1)
        K.parts[-1] = o
        subdivide_big(o, 55)
        for at, r, deep in dents:
            if (at[0] < 0) == (x < 0):
                dent(o, at, r, deep)
        # two pressed ribs
        for v in (560, 1560):
            K.rod([(x - s * 3, u0 + 80, v), (x - s * 3, u1 - 60, v)], 5, "steel", res=2, smooth=False)
    slab(x0 + 4, x1 - 4, u1 - 6, u1, 60, H, "steel", 1)
    slab(x0, x1, u0 + 42, u1, H - 6, H, "steel", 2)
    slab(x0 + 4, x1 - 4, u0 + 42, u1, 60, 68, "steel", 1)
    # the door: one sheet with holes for the window, the flap and the sign
    wx0, wx1, wv0, wv1 = WIN
    fx0, fx1, fv0, fv1 = FLAP
    r = lambda a, b, c, d, q: [(a, c, q), (b, c, q), (b, d, q), (a, d, q)]
    K.plate(r(x0, x1, 72, H - 2, 14), 40, "steel", 7, [r(wx0, wx1, wv0, wv1, 18), r(fx0, fx1, fv0, fv1, 10), r(x0 + 45, x1 - 45, 1565, 1775, 8)], x=u0 + 20, axis="u", res=3)
    # gasket and aluminium frame round the window, and a frame round the sign
    K.plate(r(wx0 - 16, wx1 + 16, wv0 - 16, wv1 + 16, 26), 12, "trim", 4, [r(wx0 + 6, wx1 - 6, wv0 + 6, wv1 - 6, 14)], x=u0 - 3, axis="u", res=2)
    K.plate(r(wx0 + 2, wx1 - 2, wv0 + 2, wv1 - 2, 16), 10, "rubber", 3, [r(wx0 + 12, wx1 - 12, wv0 + 12, wv1 - 12, 10)], x=u0 + 2, axis="u", res=1)
    K.plate(r(x0 + 33, x1 - 33, 1553, 1787, 14), 10, "trim", 3, [r(x0 + 49, x1 - 49, 1569, 1771, 6)], x=u0 - 2, axis="u", res=2)
    slab(x0 + 46, x1 - 46, u0 + 34, u0 + 40, 1566, 1774, "inside", 0)
    # behind the glass: a light box with trays
    slab(wx0 - 14, wx1 + 14, 170, 176, wv0 - 14, wv1 + 14, "inside", 0)
    for x in (wx0 - 14, wx1 + 14):
        slab(x - 3, x + 3, u0 + 40, 176, wv0 - 14, wv1 + 14, "inside", 0)
    for v in (wv0 - 14, wv1 + 14):
        slab(wx0 - 14, wx1 + 14, u0 + 40, 176, v - 3, v + 3, "inside", 0)
    rnd = random.Random(8)
    cols, cw = 5, (wx1 - wx0 - 20) / 5
    for t in range(4):
        v = wv0 + 28 + t * 208
        slab(wx0 - 8, wx1 + 8, u0 + 78, 168, v - 4, v, "wire", 1)
        slab(wx0 - 8, wx1 + 8, u0 + 72, u0 + 80, v - 22, v + 13, "trim", 2)
        for c in range(cols):
            x = wx0 + 10 + cw * (c + .5)
            slab(x - 24, x + 24, u0 + 69, u0 + 72, v - 18, v + 8, "white", .3)
            text("%s%d" % ("DCBA"[t], c + 1), x - 9, v - 5, 17, u0 + 68.8, "black", .2)
            # the coil
            turns = 5
            pts = [(x + 40 * math.sin(a), u0 + 96 + a / math.tau * 48, v + 46 - 40 * math.cos(a)) for a in (i * math.tau / 12 for i in range(turns * 12 + 1))]
            K.rod(pts, 2.4, "wire", res=1, smooth=False)
            if (t, c) in ((0, 3), (2, 1), (3, 4)):
                continue                       # sold out
            for k in range(rnd.choice((2, 3, 3)) if (t, c) != (1, 0) else 1):
                shelf_injector(x + rnd.uniform(-5, 5), u0 + 110 + k * 48, v + 6, rnd.uniform(-5, 5), rnd.uniform(-4, 4))
    # one that got stuck, leaning on the glass
    shelf_injector(wx0 + 262, u0 + 62, wv0 + 8, 24, -7)
    # the column on the right
    cx = 275
    K.plate(r(cx - 78, cx + 78, 820, 1480, 12), 14, "black", 4, x=u0 - 4, axis="u", res=2)
    K.plate(r(cx - 60, cx + 60, 1380, 1450, 5), 6, "trim", 2, [r(cx - 52, cx + 52, 1388, 1442, 3)], x=u0 - 12, axis="u")
    slab(cx - 53, cx + 53, u0 - 12, u0 - 10, 1387, 1443, "lcd", 0)
    text("INSERT", cx, 1427, 17, u0 - 12.4, "white", .2, font="DejaVuSansMono-Bold")
    text("POINTS", cx, 1404, 17, u0 - 12.4, "white", .2, font="DejaVuSansMono-Bold")
    for row in range(4):
        for col in range(3):
            x, v = cx + (col - 1) * 36, 1330 - row * 34
            slab(x - 14, x + 14, u0 - 18, u0 - 8, v - 13, v + 13, "trim", 3, 2)
            text("123456789*0#"[row * 3 + col], x, v, 16, u0 - 18.3, "black", .2)
    # bill slot and coin slot
    K.plate(r(cx - 52, cx + 52, 1110, 1180, 10), 16, "trim", 5, [K.slot(cx - 36, cx + 36, 1146, 3)], x=u0 - 14, axis="u", res=2)
    slab(cx - 37, cx + 37, u0 - 12, u0 - 8, 1142, 1150, "black", 0)
    for i in range(3):
        K.plate([(cx - 9, 1122 + i * 7), (cx + 9, 1122 + i * 7), (cx, 1127 + i * 7)], 1, "lcd", 0, x=u0 - 22.3, axis="u", res=0)
    K.plate(r(cx - 26, cx + 26, 1020, 1085, 8), 12, "trim", 4, [K.slot(cx - 2.5, cx + 2.5, 1052, 2.4)], x=u0 - 14, axis="u", res=2)
    slab(cx - 3, cx + 3, u0 - 14, u0 - 9, 1036, 1070, "black", 0)
    K.cyl(u0 - 26, u0 - 8, 13, "trim", (cx + 44, 0, 1052), "u", 2, 24)
    # coin cup, sticker, lock
    K.plate(r(cx - 48, cx + 48, 850, 950, 14), 8, "trim", 3, [r(cx - 36, cx + 36, 862, 938, 8)], x=u0 - 13, axis="u", res=2)
    slab(cx - 36, cx + 36, u0 - 10, u0 - 8, 862, 938, "black", 0)
    K.cyl(u0 - 14, u0, 24, "zinc", (cx + 40, 0, 700), "u", 3, 30)
    K.cyl(u0 - 18, u0 - 10, 13, "trim", (cx + 40, 0, 700), "u", 1, 24)
    K.plate(K.slot(-7, 7, 0, 2), 1.5, "black", 0, x=u0 - 18.4, axis="u")
    K.move(K.parts[-1], x=cx + 40, v=700)
    K.rod([(cx - 40, u0 + 2, 740), (cx - 40, u0 - 32, 735), (cx - 40, u0 - 32, 600), (cx - 40, u0 + 2, 595)], 9, "trim", res=3)
    # delivery hatch: frame and the dark inside
    K.plate(r(fx0 - 18, fx1 + 18, fv0 - 18, fv1 + 18, 16), 12, "trim", 4, [r(fx0 + 2, fx1 - 2, fv0 + 2, fv1 - 2, 8)], x=u0 - 3, axis="u", res=2)
    slab(fx0 - 5, fx1 + 5, u0 + 200, u0 + 204, fv0 - 5, fv1 + 60, "black", 0)
    slab(fx0 - 5, fx1 + 5, u0 + 36, u0 + 204, fv0 - 8, fv0 - 2, "black", 0)
    for x in (fx0 - 5, fx1 + 5):
        slab(x - 2, x + 2, u0 + 36, u0 + 204, fv0 - 5, fv1 + 60, "black", 0)
    slab(fx0 - 5, fx1 + 5, u0 + 36, u0 + 204, fv1 + 58, fv1 + 62, "black", 0)
    # vents and warnings low down
    for i in range(9):
        slab(x0 + 80, x1 - 80, u0 - 3, u0 + 4, 112 + i * 17, 119 + i * 17, "black", 1)
    slab(fx1 + 40, fx1 + 200, u0 - .8, u0 + 2, 392, 470, "yellow", .2)
    text("ONE JAB", fx1 + 120, 448, 24, u0 - 1.2, "black", .2)
    text("OUTER THIGH", fx1 + 120, 420, 17, u0 - 1.2, "black", .2)
    text("HOLD 1 SEC", fx1 + 120, 402, 12, u0 - 1.2, "black", .2)
    slab(x0 + 60, x0 + 74, u0 - 5, u0 + 2, 300, 520, "rubber", 2)
    for v in (150, 900, 1650):
        for s in (-1, 1):
            hexbolt((s * (W / 2 - 20), u0, v), "u", 7, "zinc", washer=False)
            K.move(K.parts[-1], u=-10)
    # power cable
    K.rod([(x1 - 120, u1, 180), (x1 - 120, u1 + 26, 170), (x1 - 110, u1 + 20, 60), (x1 - 40, u1 + 10, 10), (x1 + 60, u1 - 10, 8)], 7, "rubber")
    # moving flap, hinged along its top edge
    K.set_part("Flap")
    K.plate(r(fx0 + 4, fx1 - 4, fv0 + 5, fv1 - 4, 8), 6, "steel", 2, x=u0 + 14, axis="u", res=2)
    K.plate(r(fx0 + 60, fx1 - 60, fv0 + 22, fv0 + 52, 6), 5, "black", 2, x=u0 + 9, axis="u")
    text("PUSH", (fx0 + fx1) / 2, fv0 + 37, 20, u0 + 6, "white", .2)
    K._lens("Lens_glass", rect=r(wx0 + 4, wx1 - 4, wv0 + 4, wv1 - 4, 12), u=u0 + 6)
    K._lens("Lens_sign", rect=[(x0 + 46, 1566), (x1 - 46, 1566), (x1 - 46, 1774), (x0 + 46, 1774)], u=u0 + 8)
    K.empty("FlapHinge", 0, u0 + 14, fv1 - 4)


def subdivide_big(o, size):
    B.subdivide(o, size)


def shelf_injector(x, u, v, lean_x=0.0, lean_u=0.0):
    """An injector standing on its needle end, cap up. The caps are their own part so the game can colour them."""
    with K.group() as g:
        K.set_part("Body")
        K.lathe([(0, 9), (3, 10.5), (26, 10.5), (28, 12)], "needle", (0, 0, 0), "v", 14)
        K.cyl(28, 118, 12, "clear", (0, 0, 0), "v", 1, 14)
        K.cyl(46, 100, 12.4, "sleeve", (0, 0, 0), "v", .3, 14)
        K.set_part("Caps")
        K.lathe([(118, 12.5), (121, 13.5), (138, 13), (141, 11), (141, 0)], "clear", (0, 0, 0), "v", 14)
        K.set_part("Body")
    M = Matrix.Translation(K.P(x, u, v)) @ Matrix.Rotation(math.radians(lean_x), 4, "Y") @ Matrix.Rotation(math.radians(lean_u), 4, "X")
    B.place(g.obs, M)


def injector():
    """Needle end at 0, cap at the top. You hold the sleeve."""
    look("clear", L.plastic, (.42, .47, .44), gloss=.16, foot=0, dirt=.25, grain=.3)
    look("fluid", L.plastic, (.40, .36, .16), gloss=.12, foot=0, dirt=0, grain=0)
    look("sleeve", L.plastic, (.54, .46, .31), gloss=.5, foot=0, dirt=.6, grain=.3)
    look("ink", L.flat, (.012, .013, .020), .5, dirt=.1, foot=0)
    look("needle", L.plastic, (.010, .050, .034), gloss=.3, foot=0, dirt=.3)
    look("steel", L.aluminium, foot=0, dirt=.1, rough=.18)
    look("cap", L.plastic, (.60, .60, .60), gloss=.36, foot=0, dirt=.4)
    v = "v"
    K.set_part("Body")
    K.lathe([(0, 5), (0, 8.4), (2, 9.8), (24, 10.2), (26, 11.6), (31, 11.6), (31, 0)], "needle", (0, 0, 0), v, 40, flutes=0)
    for i in range(16):
        a = i * math.tau / 16
        K.cyl(4, 23, .8, "needle", (10 * math.cos(a), 10 * math.sin(a), 0), v, .3, 8)
    K.lathe([(31, 11.0), (33, 11.8), (136, 11.8), (138, 11)], "clear", (0, 0, 0), v, 40)
    K.lathe([(34, 11.95), (43, 11.95)], "fluid", (0, 0, 0), v, 40)
    K.lathe([(46, 11.8), (46, 12.15), (124, 12.15), (124, 11.8)], "sleeve", (0, 0, 0), v, 40)
    K.lathe([(50, 12.2), (54, 12.2)], "ink", (0, 0, 0), v, 40)
    K.lathe([(116, 12.2), (120, 12.2)], "ink", (0, 0, 0), v, 40)
    # the print, wrapped round the tube, reading along it
    for side in (0, 180):
        for s, off, size in (("COMBAT STIMULANT", 4.0, 6.0), ("FOR USE IN THE FIELD ONLY", -.6, 3.1), ("REMOVE CAP. JAB OUTER THIGH.", -4.6, 3.1)):
            o = text(s, 0, 0, size, 0, "ink", .05, space=1.0)
            for p in o.data.vertices:
                along, across = p.co.x * 1000, p.co.z * 1000 + off
                a = math.radians(side) - math.pi / 2 - across / 12.15
                rr = 12.24 - p.co.y * 1000
                p.co = K.P(rr * math.cos(a), rr * math.sin(a), 85 + along)
    K.set_part("Cap")
    K.lathe([(137, 11.5), (138, 13.2), (158, 12.8), (161, 11.4), (161, 0)], "cap", (0, 0, 0), v, 40, flutes=20, flute_depth=.5)
    K.set_part("Needle")
    K.cyl(-22, 2, .75, "steel", (0, 0, 0), v, .3, 12)


def stim():
    """The injector of the Unity version (the Godot one keeps injector). Made for the hand: 40 by 28 mm, a button for the thumb
    under a safety cap you flick off, and a window in which the medicine drains. Studied from the stim in Modern Warfare (2019),
    archive.org youtube-KzXo-f29fWQ at 88 s and youtube-Dae2f9Rs7Ek at 80 s; the shape, colours and print are our own.
    The needle end is at 0, the button on top, the window looks towards you. Fluid shrinks down to v = STIM_FLOOR while
    Stopper slides down with it; the spring behind them is always there. Cap and Fluid are light, the game paints them."""
    look("shell", L.plastic, (.115, .118, .082), gloss=.46, foot=0, dirt=.9, grain=.8)
    look("grip", L.rubber, foot=0)
    look("dark", L.plastic, (.012, .012, .013), gloss=.5, foot=0, dirt=.2)
    look("nose", L.plastic, (.60, .10, .012), gloss=.4, foot=0, dirt=.8, grain=.4)
    look("ink", L.flat, (.50, .49, .42), .55, dirt=.8, foot=0)
    look("steel", L.aluminium, foot=0, dirt=.1, rough=.2)
    look("button", L.plastic, (.50, .50, .48), gloss=.4, foot=0, dirt=.7)
    look("cap", L.plastic, (.60, .60, .60), gloss=.36, foot=0, dirt=.5)
    look("fluid", L.plastic, (.62, .62, .62), gloss=.1, foot=0, dirt=0, grain=0)
    v = "v"
    r = lambda a, b, c, d, q: [(a, c, q), (b, c, q), (b, d, q), (a, d, q)]

    def box(wide, deep, round_):
        """Seen from above, corners rounded: the outline a plate along v takes."""
        out = []
        for cx, cu, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
            for k in range(6):
                a = math.radians(a0 + k * 18)
                out.append((cu * (deep / 2 - round_) + round_ * math.sin(a), cx * (wide / 2 - round_) + round_ * math.cos(a)))
        return out

    def block(outline, v0, v1, mat, bevel):
        return K.plate(outline, v1 - v0, mat, bevel, x=(v0 + v1) / 2, axis="v")

    K.set_part("Body")
    body = block(box(40, 28, 9), 30, 168, "shell", 1.6)
    window = K.plate(r(-10.5, 10.5, 78, 150, 5), 21, "dark", 0, x=-7.5, axis="u")
    K.cut(body, window)
    # ribs down both sides of the lower half, and a pinched waist where the nose starts
    for i in range(11):
        at = 40 + i * 7
        for s in (-1, 1):
            K.plate([(-8, at), (8, at), (8, at + 3.6), (-8, at + 3.6)], 1.8, "shell", .6, x=s * 20.2)
    # the dark well behind the window, and its frame
    K.plate(r(-11, 11, 77.5, 150.5, 5), 1, "dark", 0, x=2.4, axis="u")
    K.plate(r(-13, 13, 75, 153, 7), 1.6, "dark", .5, [r(-10.5, 10.5, 77.5, 150.5, 5)], x=-14, axis="u")
    # the spring and its rod
    K.cyl(76, 152, 1.6, "steel", (0, -4, 0), v, 0, 12)
    turns = 15
    K.rod([(3.6 * math.cos(k * math.tau / 10), -4 + 3.6 * math.sin(k * math.tau / 10), 77 + k * 74 / (turns * 10)) for k in range(turns * 10 + 1)], .65, "steel", res=1)
    # the nose that goes against your leg
    block(box(38, 26, 9), 25, 32, "dark", 1)
    K.loft([(0, 3, 0, 15, 15, 2), (0, 9, 0, 18, 17, 2.4), (0, 20, 0, 32, 23, 3.4), (0, 27, 0, 36, 25, 4.5)], "nose", 40, 1.5)
    K.tube(-1, 5, 5.5, 2.4, "dark", (0, 0, 0), v, .6, 24)
    # on top: three bars, and the well the button sits in
    K.tube(166, 170, 9.6, 8, "dark", (0, 0, 0), v, .5, 32)
    for s in (-1, 1):
        for i in range(2):
            slab(s * (13.2 + i * 3) - .7, s * (13.2 + i * 3) + .7, -7, 7, 166, 169, "dark", .5)
    # the print
    for words, at, size in (("COMBAT STIMULANT", 69.5, 2.9), ("ONE DOSE", 65, 2.5)):
        text(words, 0, at, size, -14.05, "ink", .05, space=1.0)
    for i in range(3):
        a = 57 - i * 6.5
        K.plate([(-6, a), (0, a - 4), (6, a), (6, a - 2.4), (0, a - 6.4), (-6, a - 2.4)], .15, "ink", 0, x=-14.05, axis="u", res=0)
    for words, at, size in (("REMOVE CAP. JAB OUTER THIGH.", 118, 4.2), ("PRESS UNTIL EMPTY.", 110, 4.2)):
        o = text(words, 0, 0, size, 0, "ink", .05, space=1.0)      # up the back
        for p in o.data.vertices:
            p.co = K.P(at - 114 + p.co.z * 1000, 14.05, 100 + p.co.x * 1000)
    K.set_part("Button")
    K.lathe([(150, 7.4), (177, 7.4), (179, 6.2), (179.4, 0)], "button", (0, 0, 0), v, 32, flutes=0)
    K.set_part("Cap")
    cap = block(box(42.5, 30.5, 10), 163.5, 187, "cap", 2.4)
    K.cut(cap, block(box(38.5, 26.5, 8), 150, 183.5, "cap", 0))
    for s in (-1, 1):
        for i in range(4):
            K.plate([(-7, 168 + i * 4), (7, 168 + i * 4), (7, 170 + i * 4), (-7, 170 + i * 4)], 1.2, "cap", .4, x=s * 21.2)
    K.set_part("Fluid")
    K.cyl(STIM_FLOOR, 122, 7.6, "fluid", (0, -4, 0), v, .3, 32)
    K.set_part("Stopper")
    K.lathe([(121.5, 0), (121.5, 8), (124, 8), (125, 7), (127, 7), (128, 8), (130.5, 8), (131, 6), (131, 0)], "dark", (0, -4, 0), v, 32)
    K.set_part("Needle")
    K.cyl(-22, 2, .8, "steel", (0, 0, 0), v, .3, 12)


STIM_FLOOR = 79


# ------------------------------------------------------------------ the boss's mask
# half of it, from the middle to behind the ear, bottom to top: (x, u) in mm
SHELL = [
    (-172, [(0, -120), (38, -113), (64, -72), (74, -14)]),
    (-124, [(0, -132), (54, -124), (92, -66), (100, 34)]),
    (-40, [(0, -146), (72, -138), (114, -62), (119, 74)]),
    (58, [(0, -146), (74, -138), (118, -58), (122, 80)]),
    (116, [(0, -122), (64, -114), (103, -42), (108, 70)]),
    (158, [(0, -62), (52, -56), (84, -8), (88, 56)]),
]


def mask():
    look("plate", scorched)
    look("frame", L.iron, 1.0, (.060, .054, .048), .6)
    look("weld", L.iron, .9, (.10, .085, .070), .4)
    look("leather", L.rubber, (.050, .030, .017), foot=0, rough=.68)
    look("brass", L.iron, 1.0, (.16, .11, .045), .4)
    K.set_part("Body")
    bm = bmesh.new()
    rows = []
    for v, half in SHELL:
        full = [(-x, u) for x, u in half[:0:-1]] + list(half)
        rows.append([bm.verts.new(K.P(x, u, v)) for x, u in full])
    for a, b in zip(rows, rows[1:]):
        for i in range(len(a) - 1):
            bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
    # the lid that closes the top
    v, half = SHELL[-1]
    back = [bm.verts.new(K.P(x, u, v + 12)) for x, u in ((-88, 56), (0, 60), (88, 56))]
    bm.faces.new(rows[-1] + [back[2], back[1], back[0]])
    shell = K._from_bm(bm, "plate")
    hole = slab(-56, 56, -220, -80, -6, 72, "plate", 0)
    m = shell.modifiers.new("s", "SOLIDIFY")
    m.thickness, m.offset, m.use_even_offset = .0045, 0, True
    bpy.context.view_layer.update()
    shell.data = bpy.data.meshes.new_from_object(shell.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    shell.modifiers.clear()
    K.cut(shell, hole)
    B.subdivide(shell, 16)
    roughen(shell, 1.3, 70, 3)
    for at, r_, deep in (((60, -140, -80), 46, (-3, 9, 0)), ((-112, -40, 20), 50, (10, 0, 0)), ((-30, -120, 118), 36, (0, 6, -7)), ((100, -60, 90), 34, (-8, 4, 0))):
        dent(shell, at, r_, deep)
    # weld beads along the seams: many small overlapping scales
    rnd = random.Random(4)

    def bead(p, q, r_=3.6):
        n = max(2, int(math.dist(p, q) / 3.4))
        for i in range(n + 1):
            t = i / n
            c = [p[k] + (q[k] - p[k]) * t + rnd.uniform(-.6, .6) for k in range(3)]
            B.ball(c, r_ * rnd.uniform(.85, 1.15), "weld", (1, 1, .8), 8)
    for s in (-1, 1):
        for (v0, h0), (v1, h1) in zip(SHELL, SHELL[1:]):
            bead((s * h0[1][0], h0[1][1] - 1, v0), (s * h1[1][0], h1[1][1] - 1, v1))
        bead((s * SHELL[1][1][1][0], SHELL[1][1][1][1] - 1, -124), (s * SHELL[1][1][2][0], SHELL[1][1][2][1], -124), 3.2)
        bead((s * 64, -115, 116), (s * 103, -43, 116), 3.2)
    bead((-64, -115, 116), (64, -115, 116), 3.4)
    # window frame, hinged cover plate pushed up, glass
    fr = lambda a, b, c, d, q: [(a, c, q), (b, c, q), (b, d, q), (a, d, q)]
    K.plate(fr(-70, 70, -20, 86, 7), 20, "frame", 2.5, [fr(-52, 52, -2, 68, 3)], x=-152, axis="u", res=2)
    K.plate(fr(-66, 66, -16, 82, 5), 6, "frame", 1.5, [fr(-48, 48, 2, 64, 3)], x=-164, axis="u", res=1)
    for x in (-60, 60):
        for v in (-9, 75):
            hexbolt((x, -166, v), "u", 4.2, "brass", washer=False)
            K.move(K.parts[-1], u=-5)
    K.cyl(-52, 52, 5, "frame", (0, -160, 92), "x", 1, 14)
    # pivots at the temples, and the strap round the back of the head
    for s in (-1, 1):
        K.cyl(s * 117 if s > 0 else -139, s * 139 if s > 0 else -117, 17, "frame", (0, 30, 40), "x", 3, 28)
        K.cyl(s * 136 if s > 0 else -147, s * 147 if s > 0 else -136, 10, "brass", (0, 30, 40), "x", 2, 6)
        for v in (-90, -20, 90):
            hexbolt((s * 112 if v != -90 else s * 104, 40 if v != -90 else 12, v), "x", 4.5, "brass", washer=False)
    pts = [(s * x, u, v) for s, x, u, v in ((-1, 122, 40, 36), (-1, 116, 95, 30), (-1, 70, 142, 24), (1, 0, 156, 22), (1, 70, 142, 24), (1, 116, 95, 30), (1, 122, 40, 36))]
    for dv in range(-12, 13, 4):
        K.rod([(x, u, v + dv) for x, u, v in pts], 2.6, "leather", res=1)
    # five days scratched into the cheek
    for i in range(4):
        slab(-101 + i * 6, -100 + i * 6, -92 - i * 7, -84 - i * 7, -96, -60, "brass", 0)
    K._lens("Lens_glass", rect=fr(-53, 53, -3, 69, 3), u=-150)


def scorched(n):
    """Bare hot-rolled plate: mill scale, rust, straw and blue heat colours along the welds, soot, dried blood."""
    a, b, c, m = L.iron(n, .55, (.115, .105, .095), .75)
    ax = n.m("ABSOLUTE", n.xyz[0])
    seam = n.m("ABSOLUTE", n.m("SUBTRACT", ax, .066))
    heat = n.mul(n.ramp(n.add(seam, n.mul(n.m("SUBTRACT", n.noise(40, 4, .6), .5), .012)), .030, .004), .55)
    tint = n.palette(n.ramp(seam, 0, .030), [(.0, (.08, .10, .17)), (.4, (.13, .08, .15)), (.7, (.24, .14, .05)), (1.0, (.17, .14, .10))])
    a = n.mix(heat, a, tint)
    soot = n.mul(n.ramp(n.noise(9, 5, .65, loc=(2, 0, 1)), .52, .70), .8)
    a = n.mix(soot, a, (.016, .014, .013))
    drip = n.mul(n.ramp(n.noise(34, 4, .6, scale=(1, 1, .10)), .60, .68), n.ramp(n.noise(7, 4, .6, loc=(5, 2, 0)), .50, .62))
    a = n.mix(n.mul(drip, .85), a, (.085, .010, .007))
    b = n.add(b, n.mul(soot, .2))
    return a, b, n.mul(c, n.inv(n.m("MAXIMUM", soot, drip, clamp=True))), m


# ------------------------------------------------------------------ the boss's blowtorch
TORCH_TIP = 38


def torch():
    """A plumber's torch: a disposable gas bottle (70 mm across, 255 tall), a brass valve with a knob, a bent steel tube and a
    burner. Studied from archive.org youtube-alKDbycwwxc at 152 s (green bottle, held right under the valve) and "blowtorch"
    (the flame and the burnt pipe). The flame comes out 232 mm from (0, 0, 212), up at TORCH_TIP degrees."""
    look("tube", L.iron, 1.0, (.30, .285, .26), .35)
    look("paint", L.painted, (.016, .080, .052), gloss=.38, wear=1.5, rust=1.1, foot=0, faded=.5, size=.35)
    look("label", L.flat, (.62, .58, .47), .55, dirt=1.3, foot=0)
    look("ink", L.flat, (.35, .018, .010), .55, dirt=.8, foot=0)
    look("steel", L.galvanized, rust=.8, foot=0)
    look("brass", L.iron, 1.0, (.30, .19, .065), .55)
    look("knob", L.plastic, (.36, .022, .012), gloss=.34, foot=0, dirt=1.2, grain=.4)
    look("burner", L.iron, 1.0, (.13, .115, .105), .6)
    look("straw", L.iron, 1.0, (.155, .112, .066), .55)
    look("blued", L.iron, 1.0, (.068, .064, .092), .55)
    look("soot", L.flat, (.012, .011, .010), .85, dirt=.4, foot=0)
    v, u = "v", "u"
    K.set_part("Body")
    # the bottle: a pressed foot, a seam round the middle, a domed top
    R = 35
    bottle = K.lathe([(-128, 0), (-126, 20), (-132, 26), (-133, 30), (-130, 33.2), (-122, R), (-6, R), (-4, R + .7), (4, R + .7), (6, R), (92, R),
                      (106, 33.5), (117, 29), (125, 22), (130, 14), (131, 0)], "paint", (0, 0, 0), v, 56)
    dent(bottle, (30, -20, -40), 26, (-3.2, 2, 0))
    dent(bottle, (-20, 30, 70), 30, (2, -3.4, 0))
    # the label round the lower half, with print on two sides
    K.lathe([(-116, R), (-116, R + .3), (-46, R + .3), (-46, R)], "label", (0, 0, 0), v, 56)
    K.lathe([(-114, R + .4), (-108, R + .4)], "ink", (0, 0, 0), v, 56)
    K.lathe([(-54, R + .4), (-48, R + .4)], "ink", (0, 0, 0), v, 56)
    for side in (0, 180):
        for s, off, size in (("PROPANE", 6, 15), ("DANGER  HIGHLY FLAMMABLE", -8, 5.2), ("USE WITH TORCH HEAD ONLY", -16, 4)):
            for p in text(s, 0, 0, size, 0, "ink", .05, space=1.0).data.vertices:
                a = math.radians(side) + p.co.x * 1000 / R
                rr = R + .45 - p.co.y * 1000
                p.co = K.P(rr * math.cos(a), rr * math.sin(a), -81 + p.co.z * 1000 + off)
    # the valve
    K.cyl(127, 139, 14, "steel", (0, 0, 0), v, 1, 32)
    K.cyl(137, 153, 15.5, "brass", (0, 0, 0), v, 1.2, 6)
    K.cyl(152, 176, 11.5, "brass", (0, 0, 0), v, 1.2, 32)
    K.cyl(174, 183, 13, "brass", (0, 0, 0), v, 1, 6)
    K.cyl(8, 24, 7, "brass", (0, 0, 164), u, 1, 24)
    K.cyl(20, 25, 9.5, "brass", (0, 0, 164), u, .8, 6)
    K.lathe([(25, 9), (27, 15.5), (30, 17), (42, 17), (45, 15), (46, 0)], "knob", (0, 0, 164), u, 48, flutes=12, flute_depth=1.6)
    K.cyl(9, 19, 5, "steel", (0, 0, 164), "x", .6, 6)
    # the bent tube and the burner: a collar with air holes, then the pipe the flame stands in, blue and brown from the heat.
    # Made level, then tipped up: held by the neck, the bottle leans back while the flame goes straight ahead.
    collar = K.tube(-122, -88, 14, 6, "burner", (0, 0, 0), u, 1.2, 40)
    K.cut(collar, *[K.cyl(-20, 20, 3.6, "burner", (0, -105, 0), "x", 0, 20), K.cyl(-20, 20, 3.6, "burner", (0, -105, 0), v, 0, 20)])
    head = [collar, K.lathe([(-90, 7), (-88, 12), (-84, 12), (-80, 7)], "brass", (0, 0, 0), u, 32)]
    for a, b, r0, r1, m in ((-150, -118, 16.5, 16.5, "burner"), (-172, -150, 17, 16.5, "straw"), (-196, -172, 18.5, 17, "blued"), (-228, -196, 21.5, 18.5, "burner")):
        head.append(K.lathe([(a, r0), (b, r1), (b, r1 - 2.4), (a, r0 - 2.4)], m, (0, 0, 0), u, 44, closed=True))
    head += [K.tube(-232, -225, 23, 18.6, "burner", (0, 0, 0), u, 1, 44), K.cyl(-172, -168, 14.4, "soot", (0, 0, 0), u, .2, 32),
             K.tube(-178, -170, 7, 4, "brass", (0, 0, 0), u, .5, 24)]
    tip = math.radians(TORCH_TIP)
    M = Matrix.Translation(K.P(0, 0, 212)) @ Matrix.Rotation(-tip, 4, "X")
    B.place(head, M)
    out = lambda d: (0, -d * math.cos(tip), 212 + d * math.sin(tip))
    K.rod([(0, 0, 178), (0, 0, 196), (0, 0, 207), out(6), out(16), out(40), out(96)], 6.2, "tube", 5)
    # the strap he hangs it on his belt by
    K.tube(-40, -28, R + 1.8, R - .6, "steel", (0, 0, 0), v, .5, 56)
    K.plate([(R, -39), (R + 9, -39), (R + 9, -84), (R + 11.5, -84), (R + 11.5, -31), (R, -31)], 15, "steel", .6)
    hexbolt((0, R + 11.5, -35), u, 4, "steel")


if __name__ == "__main__":
    a = sys.argv[1:]
    K.reset()
    globals()[a[0]]()
    if "--draft" in a:
        K.preview(a[a.index("--draft") + 1], ("LQ",) if a[0] == "machine" else ("LQ", "R"), (800, 900), 12)
    else:
        name = a[0]
        out = os.path.abspath(a[a.index("--out") + 1])
        K.TONE[name] = 1.0
        K.finish(name, out, {"machine": 4096, "injector": 1024, "stim": 1024, "mask": 2048, "torch": 2048}[name])
        clean.clean(os.path.join(out, name + ".gltf"))
