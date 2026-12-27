"""
Builds the street objects of the level builder at real-life size, from photos and standard sizes of real ones.
  python3 tools/pieces/build.py hydrant --out assets/props         (1 to 3 minutes each, needs: pip install bpy)
  --draft PREFIX   only a quick picture, nothing saved to the game
Same kit as the guns (tools/guns/gunkit.py): millimetres, x = right, u = away from you, v = up. The front
faces -u, which is +Z in Godot. The ground is at v = 0. What things are made of: looks.py.
"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "guns"))
import bpy, bmesh
from mathutils import Matrix, Vector as V, noise
import gunkit as K
import clean
import looks as L
from looks import look

SCANS = os.environ.get("SCANS", "/tmp/ref")        # where the pictures of real surfaces are
FONTS = "/usr/share/fonts/truetype/dejavu/"
ORANGE, WHITE = (.78, .115, .012), (.70, .70, .67)


# ------------------------------------------------------------------ helpers
def ring(n, r, a0=0.0):
    return [(r * math.cos(a0 + 2 * math.pi * i / n), r * math.sin(a0 + 2 * math.pi * i / n)) for i in range(n)]


def poly(x, v, r, n, a0=0.0):
    return [(x + a, v + b) for a, b in ring(n, r, a0)]


def text(s, x, v, size, u, mat, deep=.4, font="DejaVuSans-Bold", space=1.05, back=False):
    """Flat letters on a face that looks towards you (or, back=True, away from you)."""
    cu = bpy.data.curves.new("t", "FONT")
    cu.font = bpy.data.fonts.load(FONTS + font + ".ttf", check_existing=True)
    cu.body, cu.size, cu.align_x, cu.align_y = s, size, "CENTER", "CENTER"
    cu.extrude, cu.resolution_u, cu.space_character = deep, 3, space
    ob = bpy.data.objects.new("t", cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob)
    sg = -1 if back else 1
    me.transform(Matrix.Scale(K.MM, 4) @ Matrix(((sg, 0, 0, x), (0, 0, -sg, u), (0, 1, 0, v), (0, 0, 0, 1))))
    return K._finish(me, mat)


def turned(obs, deg, about=(0, 0)):
    """Turn pieces about the upright axis."""
    c = K.P(about[0], about[1], 0)
    M = Matrix.Translation(c) @ Matrix.Rotation(math.radians(deg), 4, "Z") @ Matrix.Translation(-c)
    for o in (obs if isinstance(obs, list) else [obs]):
        o.data.transform(M)
    return obs


def place(obs, M):
    for o in (obs if isinstance(obs, list) else [obs]):
        o.data.transform(M)
    return obs


def hexbolt(at, axis, r, mat, long=0, washer=True):
    """at = (x, u, v) where it sits; the head sticks out along axis."""
    if washer:
        K.cyl(0, r * .3, r * 1.55, mat, at, axis, r * .1, 20)
    K.cyl(r * .3, r * 1.5, r * 1.12, mat, at, axis, r * .15, 6)
    if long:
        K.cyl(r * 1.4, r * 1.5 + long, r * .55, mat, at, axis, r * .1, 12)


def roughen(ob, amount, size, seed=0):
    """Nothing real is perfectly straight: push the points about a little (mm)."""
    for v in ob.data.vertices:
        d = noise.noise_vector(v.co * (1000 / size) + V((seed * 7.3, seed * 3.1, 0)))
        v.co += d * amount * K.MM
    return ob


def dent(ob, at, r, deep):
    """Push in a dent: at and r in mm, deep = (x, u, v)."""
    c, d = K.P(*at), K.P(*deep)
    for v in ob.data.vertices:
        k = (v.co - c).length / (r * K.MM)
        if k < 1:
            v.co += d * (1 - k * k) ** 2
    return ob


def slab(x0, x1, u0, u1, v0, v1, mat, bevel=3, res=1):
    """A plain box from corner to corner."""
    return K.plate([(u0, v0), (u1, v0), (u1, v1), (u0, v1)], x1 - x0, mat, bevel, x=(x0 + x1) / 2, res=res)


def board(x0, x1, u0, u1, v0, v1, mat="wood"):
    """A sawn board with enough points along it to warp."""
    ob = slab(x0, x1, u0, u1, v0, v1, mat, 2.2)
    return ob


# ------------------------------------------------------------------ the objects
def hydrant():
    """American dry-barrel hydrant, after a photo of one in Chicago: bolted flange at the ground, breakaway flange
    above it, two hose nozzles, one big pumper nozzle, caps on chains, a domed bonnet and a five-sided nut."""
    look("red", L.cast_paint, (.36, .022, .014), gloss=.40, wear=1.0, rust=.75, size=.55, foot=.13, faded=.55)
    look("cap", L.cast_paint, (.052, .054, .058), gloss=.40, wear=1.3, rust=.45, size=.45, foot=.08)      # dark grey: asked for by Muzz
    look("iron", L.iron, .25)
    v = "v"
    body = [(0, 118), (22, 118), (26, 114), (27, 86), (34, 78), (60, 74), (232, 74), (240, 80), (246, 104), (249, 108), (264, 108)]
    K.lathe(body, "red", axis=v, seg=56)
    K.lathe([(266, 108), (281, 108), (285, 103), (290, 84), (300, 78), (322, 78), (360, 82), (405, 92), (470, 95), (535, 93), (560, 90), (566, 96), (572, 104), (590, 104)], "red", axis=v, seg=56)
    # bonnet
    K.lathe([(592, 104), (604, 104), (609, 98), (614, 92), (640, 89), (668, 78), (690, 60), (704, 40), (709, 36), (722, 35), (727, 30), (729, 0)], "red", axis=v, seg=56)
    for i in range(8):
        a = math.radians(i * 45 + 22.5)
        for r, lo, hi in ((97, 249, 285), (93, 572, 608)):
            x, u = r * math.cos(a), r * math.sin(a)
            hexbolt((x, u, hi - 4), v, 8.5, "red", washer=False)
            K.cyl(lo - 11, lo + 2, 9.5, "red", (x, u, 0), v, 1, 6)
        x, u = 104 * math.cos(a), 104 * math.sin(a)
        hexbolt((x, u, 24), v, 8, "iron", 6)
    K.cyl(729, 762, 17.5, "red", (0, 0, 0), v, 3, 5)
    K.cyl(724, 733, 27, "red", (0, 0, 0), v, 3, 30)
    # ribs on the bonnet
    for i in range(6):
        with K.group() as g:
            K.plate([(60, 640), (88, 640), (78, 668), (58, 692), (38, 706), (34, 690)], 9, "red", 3)
        turned(g.obs, i * 60)
    # nozzles: pumper to the front, hoses left and right
    def nozzle(ax, r, out):
        with K.group() as g:
            K.lathe([(60, r + 22), (92, r + 9), (out - 26, r + 6), (out - 24, r + 15), (out - 12, r + 15)], "red", (0, 0, 476), "u", 40)
            K.lathe([(out - 10, r + 13), (out - 6, r + 16), (out + 16, r + 16), (out + 21, r + 11), (out + 27, r * .55), (out + 30, 14), (out + 30, 0)], "cap", (0, 0, 476), "u", 40)
            for i in range(4):
                a = i * math.pi / 2 + .4
                K.cyl(out - 4, out + 15, 5, "cap", ((r + 16) * math.cos(a), 0, 476 + (r + 16) * math.sin(a)), "u", 2, 8)
            K.cyl(out + 28, out + 56, 14.5, "cap", (0, 0, 476), "u", 3, 5)
        turned(g.obs, ax)
    nozzle(180, 58, 142)
    nozzle(90, 36, 148)
    nozzle(-90, 36, 148)
    # chains hang from the caps back to the barrel
    def chain(p, q, sag, links):
        P0, P1 = V(p), V(q)
        for i in range(links):
            t = (i + .5) / links
            c = P0.lerp(P1, t) + V((0, 0, -sag * 4 * t * (1 - t)))
            d = ((P1 - P0) / links + V((0, 0, -sag * 4 * (1 - 2 * t) / links))).normalized()
            pts = [(6.2 * math.cos(a) * .62, 9.5 * math.sin(a)) for a in (2 * math.pi * j / 8 for j in range(8))]
            ob = K.rod([(0 if i % 2 else a, b, a if i % 2 else 0) for a, b in pts], 1.7, "iron", res=1, smooth=False, cyclic=True)
            place(ob, Matrix.Translation(c * K.MM) @ V((0, 1, 0)).rotation_difference(d).to_matrix().to_4x4())
    chain((62, -128, 440), (52, -76, 372), 24, 9)
    chain((132, -22, 446), (76, -44, 380), 22, 8)
    chain((-132, -22, 446), (-76, -44, 380), 22, 8)
    # raised maker's marks
    for s, z in (("1987", 215), ("5 1/4", 340)):
        t = text(s, 0, z, 26 if z < 300 else 22, 0, "red", 1.6)
        for vv in t.data.vertices:       # wrap round the barrel
            r = (75 if z < 300 else 80.5) - vv.co.y * 1000
            a = vv.co.x * 1000 / 78
            vv.co.x, vv.co.y = r * math.sin(a) * K.MM, -r * math.cos(a) * K.MM


def cone_1():
    """28-inch highway cone: PVC body on a heavy black base, a 6-inch and a 4-inch reflective collar."""
    look("orange", L.plastic, ORANGE, (.72, .20, .062), gloss=.42, foot=.12, scuffs=1.1)
    look("white", L.tape, (.68, .68, .66), foot=.10)
    look("black", L.rubber, foot=.06)
    # square base with cut corners, recessed feet
    K.plate([(-180, -180, 34), (180, -180, 34), (180, 180, 34), (-180, 180, 34)], 24, "black", 6, x=20, axis="v")
    for x in (-130, 130):
        for u in (-130, 130):
            K.plate([(u - 34, x - 34, 8), (u + 34, x - 34, 8), (u + 34, x + 34, 8), (u - 34, x + 34, 8)], 12, "black", 2, x=6, axis="v")
    K.plate([(-152, -152, 30), (152, -152, 30), (152, 152, 30), (-152, 152, 30)], 8, "orange", 3, x=34, axis="v")
    R = lambda h: 134 + (28 - 134) * (h - 38) / (711 - 38)
    c = [(36, 148), (41, 140), (50, R(50) + 2)] + [(h, R(h)) for h in range(80, 690, 30)] + [(700, 29), (708, 28), (711, 25), (711, 20), (690, 20), (688, 0)]
    ob = K.lathe(c, "orange", axis="v", seg=56)
    dent(ob, (60, -95, 150), 90, (-7, 9, 0))
    for lo, hi in ((330, 482), (533, 634)):
        t = K.lathe([(lo, R(lo) + .2), (lo + .4, R(lo) + 1.6), (hi - .4, R(hi) + 1.6), (hi, R(hi) + .2)], "white", axis="v", seg=56)


def cone_2():
    """Road-work drum: 36 inches tall, 18 to 23 wide in steps, two orange and two white 6-inch bands, tire-ring base."""
    look("orange", L.plastic, ORANGE, (.72, .20, .062), gloss=.44, foot=.15, scuffs=1.2)
    look("tape_o", L.tape, (.80, .105, .010), foot=.10)
    look("white", L.tape, (.68, .68, .66), foot=.10)
    look("black", L.rubber, foot=.08)
    K.lathe([(0, 300), (8, 304), (44, 300), (62, 286), (68, 262), (66, 214), (10, 214)], "black", axis="v", seg=64)
    for i in range(16):
        a = i * math.pi / 8
        with K.group() as g:
            K.plate([(-9, 12, 3), (9, 12, 3), (9, 44, 3), (-9, 44, 3)], 8, "black", 2, x=300)
        turned(g.obs, i * 22.5)
    steps = [(50, 268), (208, 262), (214, 256), (372, 250), (378, 244), (536, 238), (542, 232), (700, 226), (706, 220), (820, 215), (846, 205), (858, 186), (860, 0)]
    prof = [(30, 256), (46, 262), (50, 268)] + steps[1:]
    ob = K.lathe(prof, "orange", axis="v", seg=64)
    dent(ob, (170, -150, 470), 170, (-20, 18, 0))
    for (lo, r0), (hi, r1), m in ((steps[0], steps[1], "tape_o"), (steps[2], steps[3], "white"), (steps[4], steps[5], "tape_o"), (steps[6], steps[7], "white")):
        t = K.lathe([(lo + 4, r0 + .1), (lo + 4.5, r0 + 1.6), (hi - 4.5, r1 + 1.6), (hi - 4, r1 + .1)], m, axis="v", seg=64)
        dent(t, (170, -150, 470), 170, (-20, 18, 0))
    # handle moulded across the top
    for x in (-88, 88):
        K.plate([(-24, 850, 6), (24, 850, 6), (20, 915, 12), (-20, 915, 12)], 34, "orange", 6, x=x)
    K.plate([(-20, 890, 10), (20, 890, 10), (20, 928, 10), (-20, 928, 10)], 210, "orange", 8)
    for x in (-150, 150):
        K.cyl(856, 864, 9, "orange", (x, 60, 0), "v", 2, 12)


def stripes(x0, x1, v0, v1, u, back=False, lean=1):
    """A barricade rail: white sheeting with 6-inch orange stripes at 45 degrees."""
    h = v1 - v0
    f = 1 if back else -1
    slab(x0, x1, u, u + 20, v0, v1, "board", 3)
    fu = u + 20 if back else u
    K.plate([(x0 + 2, v0 + 2), (x1 - 2, v0 + 2), (x1 - 2, v1 - 2), (x0 + 2, v1 - 2)], .8, "white", .1, x=fu + f * .4, axis="u")
    w, x = 152 * math.sqrt(2), x0 - h
    k = 0
    while x < x1:
        q = [(x, v0 + 2), (x + w, v0 + 2), (x + w + h * lean, v1 - 2), (x + h * lean, v1 - 2)]
        if lean < 0:
            q = [(a + h, b) for a, b in q]
        # cut to the board
        q = clip(q, x0 + 2, x1 - 2)
        if len(q) > 2 and k % 2 == 0:
            K.plate(q, .8, "tape_o", .1, x=fu + f * .9, axis="u")
        x += w
        k += 1


def clip(q, lo, hi):
    for sg, lim in ((1, lo), (-1, -hi)):
        out = []
        for a, b in zip(q, q[1:] + q[:1]):
            ina, inb = a[0] * sg >= lim, b[0] * sg >= lim
            if ina:
                out.append(a)
            if ina != inb:
                t = (lim * sg - a[0]) / (b[0] - a[0])
                out.append((lim * sg, a[1] + t * (b[1] - a[1])))
        q = out
        if not q:
            break
    return q


def _barricade_looks():
    look("white", L.tape, (.68, .68, .66), foot=.10)
    look("tape_o", L.tape, (.80, .105, .010), foot=.10)
    look("board", L.plastic, (.62, .62, .59), gloss=.5, foot=.10)
    look("galv", L.galvanized, foot=.12)
    look("bag", L.plastic, (.66, .30, .05), (.55, .33, .13), gloss=.62, foot=.10, scuffs=1.3)
    look("amber", L.plastic, (.80, .28, .010), gloss=.16, foot=.02, scuffs=.4, dirt=.4)
    look("dark", L.plastic, (.020, .020, .022), gloss=.5)


def sandbag(x, u, seed, long=430, wide=230, tall=95, base=0, yaw=0):
    """Filled bag, slumped over whatever it lies on. base: function (x, u) -> height underneath, in mm."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=56, v_segments=28, radius=1)
    for v in bm.verts:
        c = v.co
        sx = math.copysign(abs(c.x) ** .55, c.x)
        sy = math.copysign(abs(c.y) ** .60, c.y)
        sz = c.z
        pinch = 1 - .38 * max(0, abs(sx) - .70) / .30
        h = (sz * .5 + .5) ** .75 * tall * pinch * (1 - .25 * abs(sy) ** 3)
        v.co = V((sx * long / 2, sy * wide / 2 * (1 - .10 * abs(sx) ** 6), h))
        d = noise.noise_vector(v.co * .018 + V((seed * 5.1, 0, 0)))
        v.co += V((d.x * 14, d.y * 14, d.z * 13 * min(1, h / 30)))
        w = noise.noise(V((v.co.x * .045, v.co.y * .014, seed * 3.3)))
        v.co.z += w * 6 * (abs(sx) ** 2) * min(1, h / 20)
    bm.transform(Matrix.Translation((x, u, 0)) @ Matrix.Rotation(math.radians(yaw), 4, "Z"))
    if base:
        for v in bm.verts:
            v.co.z += base(v.co.x, v.co.y)
    bm.transform(Matrix.Scale(K.MM, 4))
    return K._from_bm(bm, "bag")


def barrier_1():
    """Type III barricade: three striped rails bolted to square steel posts on long skids, sandbags holding it down."""
    _barricade_looks()
    for x in (-560, 560):
        tube_box(x - 22, x + 22, -430, 430, 0, 44, "galv")
        tube_box(x - 25, x + 25, -25, 25, 40, 170, "galv")
        tube_box(x - 20, x + 20, -20, 20, 44, 1105, "galv")
        for s in (-1, 1):
            K.plate([(s * 24, 44), (s * 120, 44), (s * 24, 160)], 5, "galv", 1, x=x)
        for i in range(14):                       # punched holes up the post, seen from the back
            K.cyl(19.5, 20.6, 5.5, "dark", (x, 0, 190 + i * 65), "u", .1, 12)
    for v0 in (330, 590, 850):
        stripes(-780, 780, v0, v0 + 203, -42)
        for x in (-560, 560):
            for d in (50, 153):
                hexbolt((x, -43.5, v0 + d), (0, -1, 0), 7, "galv")
                hexbolt((x, 21, v0 + d), "u", 7, "galv", 8)
    skid = lambda x, u: 46 * max(0.0, 1 - (max(0.0, abs(abs(x) - 560) - 30) / 90) ** 2) if abs(abs(x) - 560) < 120 else 0.0
    sandbag(-560, 260, 1, base=skid)
    sandbag(560, 255, 2, base=skid, yaw=6)
    sandbag(565, -290, 4, base=skid, yaw=-5)
    # flashing warning light
    for x in (-560,):
        slab(x - 42, x + 42, -30, 30, 1100, 1200, "bag", 8, 2)
        K.lathe([(-36, 0), (-36, 60), (-30, 76), (-16, 84), (16, 84), (30, 76), (36, 60), (36, 0)], "amber", (x, 0, 1262), "u", 40)
        K.tube(-14, 14, 90, 80, "dark", (x, 0, 1262), "u", 2, 40)


def tube_box(x0, x1, u0, u1, v0, v1, mat, wall=3.5):
    """Square steel tube, open at both ends of its longest side."""
    d = (x1 - x0, u1 - u0, v1 - v0)
    k = d.index(max(d))
    if k == 2:
        o = [(x0, u0, 5), (x1, u0, 5), (x1, u1, 5), (x0, u1, 5)]
        i = [(x0 + wall, u0 + wall, 3), (x1 - wall, u0 + wall, 3), (x1 - wall, u1 - wall, 3), (x0 + wall, u1 - wall, 3)]
        sw = lambda p: [(q[1], q[0], q[2]) for q in p]
        return K.plate(sw(o), v1 - v0, mat, .6, [sw(i)], x=(v0 + v1) / 2, axis="v", res=1)
    if k == 1:
        o = [(x0, v0, 5), (x1, v0, 5), (x1, v1, 5), (x0, v1, 5)]
        i = [(x0 + wall, v0 + wall, 3), (x1 - wall, v0 + wall, 3), (x1 - wall, v1 - wall, 3), (x0 + wall, v1 - wall, 3)]
        return K.plate(o, u1 - u0, mat, .6, [i], x=(u0 + u1) / 2, axis="u", res=1)
    o = [(u0, v0, 5), (u1, v0, 5), (u1, v1, 5), (u0, v1, 5)]
    i = [(u0 + wall, v0 + wall, 3), (u1 - wall, v0 + wall, 3), (u1 - wall, v1 - wall, 3), (u0 + wall, v1 - wall, 3)]
    return K.plate(o, x1 - x0, mat, .6, [i], x=(x0 + x1) / 2, res=1)


def barrier_2():
    """A-frame barricade: a striped I-beam rail dropped into two folding plastic legs."""
    _barricade_looks()
    look("leg", L.plastic, (.64, .64, .61), gloss=.48, foot=.14, scuffs=1.2)
    for x in (-640, 640):
        for s in (-1, 1):
            with K.group() as g:
                K.plate([(-34, 0, 8), (34, 0, 8), (30, 860, 8), (-30, 860, 8)], 62, "leg", 7, [[(-14, 120, 12), (14, 120, 12), (13, 330, 12), (-13, 330, 12)], [(-13, 380, 12), (13, 380, 12), (12, 560, 12), (-12, 560, 12)]], x=x)
                slab(x - 36, x + 36, -38, 38, 0, 22, "dark", 5)
            K.move(g.obs, rot=s * 21, about=(0, 850))
        K.cyl(-44, 44, 10, "galv", (x, 0, 806), "x", 2, 16)
        slab(x - 36, x + 36, -56, 56, 772, 800, "leg", 6)
    slab(-780, 780, -10, 10, 545, 750, "board", 3)
    for u, b in ((-30, False), (10, True)):
        stripes(-780, 780, 545, 750, u, b)


def barrier_plastic():
    """Water-filled road barrier, one meter: two halves of a dog-bone joint, a fill cap, fork-lift slots, a drain plug."""
    look("orange", L.plastic, (.80, .125, .012), (.74, .22, .070), gloss=.46, foot=.14, scuffs=1.25)
    look("black", L.plastic, (.018, .018, .02), gloss=.5)
    look("sheet", L.tape, (.68, .68, .66), foot=.05)
    # a New Jersey profile, seen from the end, pushed along
    half = [(165, 0, 10), (165, 62, 12), (108, 190, 40), (84, 330, 60), (74, 560, 22), (60, 594, 18)]
    prof = [(-x, v, r) for x, v, r in half][::-1] + half
    o = [(u, v, r) for u, v, r in prof]
    ob = K.plate(o[::-1], 960, "orange", 9, res=2)
    ob = subdivide(ob, 45)
    # moulded panels sink in on both sides
    for vv in ob.data.vertices:
        x, u, v = (c * 1000 for c in vv.co)
        for cx in (-300, 0, 300):
            k = min(1, max(0, (118 - abs(x - cx)) / 22)) * min(1, max(0, (v - 215) / 26)) * min(1, max(0, (520 - v) / 26))
            vv.co.y -= math.copysign(13 * k * K.MM, vv.co.y)
        vv.co.y += 5 * math.sin(x * .0055 + 1) * K.MM * (v / 600)
    slots = []
    for x in (-230, 230):
        c = K.plate([(x - 85, -5, 5), (x + 85, -5, 5), (x + 85, 58, 20), (x - 85, 58, 20)], 500, "black", 3, axis="u")
        slots.append(c)
    K.cut(ob, *slots)
    K.tube(585, 604, 46, 34, "orange", (-250, 0, 0), "v", 3, 36)
    K.cyl(588, 616, 37, "black", (-250, 0, 0), "v", 4, 36)
    K.plate([(-34, 612, 2), (34, 612, 2), (34, 626, 5), (-34, 626, 5)], 12, "black", 2, x=0, axis="u")
    K.move(K.parts[-1], x=-250)
    K.cyl(0, 14, 24, "black", (380, -152, 60), (0, -1, .45), 3, 24)
    # joint: knuckles with a pin hole
    for x, vs in ((-500, ((70, 170), (300, 400))), (500, ((180, 290), (410, 520)))):
        for lo, hi in vs:
            K.plate([(-44, x - math.copysign(26, x), 6), (44, x - math.copysign(26, x), 6), (34, x + math.copysign(20, x), 18), (-34, x + math.copysign(20, x), 18)], hi - lo, "orange", 7, [K.circle(0, x, 15, 20)], x=(lo + hi) / 2, axis="v")
    for f in (-1, 1):
        t = K.plate([(-90, 400, 4), (90, 400, 4), (90, 470, 4), (-90, 470, 4)], 1.2, "sheet", .2, x=0, axis="u")
        K.move(t, u=f * 68)


def subdivide(ob, size):
    """Cut long faces up so they can bend. size in mm."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    for _ in range(6):
        long = [e for e in bm.edges if e.calc_length() > size * K.MM]
        if not long:
            break
        bmesh.ops.subdivide_edges(bm, edges=long, cuts=1, use_grid_fill=True)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(ob.data)
    bm.free()
    return ob


def barrel():
    """55-gallon steel drum: 23.5 inches across, 35 tall, two rolling hoops, two threaded plugs in the lid."""
    look("blue", L.painted, (.018, .075, .215), gloss=.36, wear=1.35, rust=1.0, size=.8, foot=.14, faded=.6)
    look("plain", L.galvanized, rust=.9, foot=.02)
    R = 286
    side = [(6, R - 4)]
    p = [(0, R - 12), (0, R + 4), (4, R + 7), (12, R + 7), (16, R + 3), (20, R)]
    hoop = lambda c: [(c - 24, R), (c - 14, R + 3), (c - 7, R + 11), (c, R + 14), (c + 7, R + 11), (c + 14, R + 3), (c + 24, R)]
    small = lambda c: [(c - 10, R), (c, R - 3), (c + 10, R)]
    prof = p + [(60, R)] + small(90) + small(120) + [(200, R)] + hoop(300) + [(380, R), (445, R + 1), (510, R)] + hoop(592) + [(690, R)] + small(770) + small(800) + [(850, R), (868, R), (872, R + 3), (876, R + 7), (884, R + 7), (888, R + 4), (888, R - 2), (884, R - 6), (872, R - 9), (870, R - 16), (870, 200), (872, 120), (870, 0)]
    ob = K.lathe(prof, "blue", axis="v", seg=84)
    subdivide(ob, 60)
    dent(ob, (-200, -230, 450), 150, (26, 30, 0))
    dent(ob, (270, -120, 180), 110, (-20, 8, 0))
    dent(ob, (90, 285, 660), 160, (-6, -30, 0))
    roughen(ob, 2.2, 160, 3)
    K.cyl(868, 884, 38, "plain", (190, 0, 0), "v", 3, 28)
    K.tube(872, 892, 30, 20, "plain", (190, 0, 0), "v", 2, 28)
    K.plate([(-20, 183), (20, 183), (20, 197), (-20, 197)], 10, "plain", 1, x=884, axis="v")
    K.cyl(868, 882, 22, "plain", (-190, 0, 0), "v", 3, 24)
    K.cyl(880, 888, 9, "plain", (-190, 0, 0), "v", 1, 4)


def pallet_boards(broken):
    """GMA pallet: 48 x 40 inches, three notched stringers, seven boards on top and five below, two nails a crossing."""
    rnd = random.Random(5 if broken else 2)
    look("wood", L.wood, "x", foot=.03)
    look("woody", L.wood, "y", foot=.03)
    look("nail", L.iron, .5)
    W, D = 1016, 1219
    for i, x in enumerate((-W / 2 + 19, 0, W / 2 - 19)):
        notch = [(-D / 2, 19), (-D / 2 + 150, 19), (-D / 2 + 170, 56, 14), (-D / 2 + 385, 56, 14), (-D / 2 + 405, 19), (D / 2 - 405, 19), (D / 2 - 385, 56, 14), (D / 2 - 170, 56, 14), (D / 2 - 150, 19), (D / 2, 19), (D / 2, 108), (-D / 2, 108)]
        roughen(K.plate(notch, 38, "woody", 2, x=x, res=1), 1.5, 200, i)
    wide = [140, 89, 89, 100, 89, 89, 140]
    gap = (D - sum(wide)) / 6
    y = -D / 2
    for i, w in enumerate(wide):
        c = y + w / 2
        y += w + gap
        if broken and i == 3:
            continue
        x0, x1 = -W / 2 + rnd.uniform(-6, 4), W / 2 + rnd.uniform(-4, 6)
        if broken and i in (1, 4):
            # snapped off past the middle stringer, in long splinters
            e = 120 if i == 1 else 210
            pts = [(-w / 2, x0), (w / 2, x0)]
            n = 9
            for k in range(n + 1):
                t = w / 2 - w * k / n
                pts.append((t, e + (rnd.uniform(30, 130) if k % 2 else rnd.uniform(-50, 10))))
            ob = K.plate([(c + a, b) for a, b in pts], 17, "wood", 1.4, x=117, axis="v", res=1)
        else:
            ob = slab(x0, x1, c - w / 2, c + w / 2, 108, 126, "wood", 2.2)
        subdivide(ob, 130)
        tip = rnd.uniform(-1, 1)
        for v in ob.data.vertices:
            v.co.z += (4 * tip * (v.co.x / .5) ** 2 + 2 * noise.noise(v.co * 5)) * K.MM * .8
        for x in (-W / 2 + 19, 0, W / 2 - 19):
            for d in (-.28, .28):
                if not (broken and i in (1, 4) and x > 100):
                    K.cyl(0, 1.6, 4.4, "nail", (x + rnd.uniform(-6, 6), c + d * w, 126), "v", .4, 10)
    for i, w in enumerate((140, 89, 89, 89, 140)):
        c = -D / 2 + 70 + (D - 140) * i / 4
        if broken and i == 1:
            continue
        slab(-W / 2, W / 2, c - w / 2, c + w / 2, 2, 19, "wood", 2.2)
    if broken:
        # the pieces that came off
        with K.group() as g:
            ob = slab(-W / 2 + 60, W / 2 - 90, -44, 44, 0, 17, "wood", 2.2)
        turned(g.obs, 24)
        K.move(g.obs, u=20, v=128)
        for o in g.obs:
            o.data.transform(Matrix.Rotation(math.radians(2.5), 4, "Y"))
        with K.group() as g:
            pts = [(-44, 0), (44, 0), (44, 210), (20, 330), (8, 240), (-10, 300), (-30, 190), (-44, 260)]
            K.plate(pts, 17, "wood", 1.4, x=9, axis="v", res=1)
        turned(g.obs, -62)
        K.move(g.obs, x=300, u=-330)


def pallet():
    pallet_boards(False)


def pallet_broken():
    pallet_boards(True)


def cinder():
    """Standard concrete block: 8 x 8 x 16 inches less the joint, two tapered cores, ears at the ends."""
    look("block", L.concrete, (.36, .35, .33), pores=.6, cracks=0.0, stains=.5, foot=.03, coarse=1.0, ao=.12)
    w, d, h = 397, 194, 194
    ear = [(-w / 2, -d / 2, 4), (w / 2, -d / 2, 4), (w / 2, -d / 2 + 34, 4), (w / 2 - 12, -d / 2 + 40, 5), (w / 2 - 12, d / 2 - 40, 5), (w / 2, d / 2 - 34, 4), (w / 2, d / 2, 4),
           (-w / 2, d / 2, 4), (-w / 2, d / 2 - 34, 4), (-w / 2 + 12, d / 2 - 40, 5), (-w / 2 + 12, -d / 2 + 40, 5), (-w / 2, -d / 2 + 34, 4)]
    sw = lambda p: [(q[1], q[0]) + tuple(q[2:]) for q in p]
    holes = [sw([(s * 92 - 72, -62, 26), (s * 92 + 72, -62, 26), (s * 92 + 72, 62, 26), (s * 92 - 72, 62, 26)]) for s in (-1, 1)]
    ob = K.plate(sw(ear), h, "block", 2.5, holes, x=h / 2, axis="v")
    subdivide(ob, 22)
    c = K.P(w / 2, -d / 2, h)
    for v in ob.data.vertices:
        v.co += noise.noise_vector(v.co * 60) * .0011
        k = (v.co - c).length          # one corner knocked off
        if k < .048:
            v.co += (V((-.6, .5, -.6)) * (.048 - k) * .75) + noise.noise_vector(v.co * 130) * .0035


def tires():
    """Three worn 205/65R15 tires: 635 mm across, 205 wide, four grooves, sipes and raised sidewall letters."""
    look("rubber", L.rubber, (.019, .0185, .018), dirt=1.1, foot=.07)
    R, w = 318, 104
    for k, (x, u, tilt) in enumerate(((0, 0, 0), (-32, 16, 1.2), (22, -14, -1.6))):
        with K.group() as g:
            sh = [(-w + 26, 195), (-w + 10, 202), (-w + 4, 222), (-w, 250), (-w + 2, 276), (-w + 9, 296), (-w + 17, 308), (-w + 24, R - 5)]
            tread = []
            for a, b in ((-80, -58), (-50, -25), (-17, 17), (25, 50), (58, 80)):
                tread += [(a, R - abs(a) * .045), (b, R - abs(b) * .045), (b + .6, R - 8), ((b + 7.4) if b < 80 else b + 1, R - 8 if b < 80 else R - 5)]
            other = [(-a, r) for a, r in sh[::-1]]
            inner = [(w - 40, 199), (w - 34, 230), (w - 26, 270), (60, 300), (0, 306), (-60, 300), (-w + 26, 270), (-w + 34, 230), (-w + 40, 199)]
            K.lathe(sh + tread[:-1] + other + inner, "rubber", axis="v", seg=96, closed=True)
            # tread blocks: short grooves cut across the outer ribs, drawn as raised lugs
            n = 60
            for i in range(n):
                for s in (-1, 1):
                    with K.group() as h:
                        K.plate([(-11.5, s * 62), (11.5, s * 62), (13.5, s * 93), (-9.5, s * 93)], 5, "rubber", .8, x=R - 3.6, res=1)
                    for o in h.obs:
                        o.data.transform(Matrix.Rotation(2 * math.pi * (i + (.5 if s > 0 else 0)) / n, 4, "Z"))
            for s, words in ((1, "ROADHAWK  RADIAL"), (1, "205/65R15  94H")):
                a0 = math.pi / 2 if words[0] == "R" else -math.pi / 2
                t = text(words, 0, 0, 24, 0, "rubber", 1.0, space=1.15)
                for v in t.data.vertices:
                    X, Y, Z = (c * 1000 for c in v.co)
                    r, a = 258 + Z, a0 - X / 258
                    v.co = K.P(r * math.cos(a), r * math.sin(a), w - 1.2 - Y)
            K.tube(w - 3, w - .4, 286, 284, "rubber", axis="v", seg=72)
            K.tube(w - 3.5, w - .8, 234, 232, "rubber", axis="v", seg=72)
        # squashed a little by the ones above
        for o in g.obs:
            o.data.transform(Matrix.Rotation(math.radians(47 * k), 4, "Z"))
            o.data.transform(Matrix.Translation(K.P(x, u, w + k * (2 * w - 5))) @ Matrix.Rotation(math.radians(tilt), 4, "Y"))


def bag(x, u, r, h, seed, lean=(0, 0), squash=1.0):
    """A full garbage bag: a sagging sack, folds pulled up to a twisted neck, two rabbit ears on top."""
    bm = bmesh.new()
    seg, rows = 96, 60
    prof = [(0, .55), (.03, .80), (.10, .97), (.22, 1.0), (.38, .95), (.54, .82), (.68, .62), (.79, .40), (.87, .21), (.92, .115), (.945, .10), (.97, .15), (1.0, .23), (1.03, .27)]

    def rad(t):
        for (a, ra), (b, rb) in zip(prof, prof[1:]):
            if t <= b:
                k = (t - a) / (b - a)
                k = k * k * (3 - 2 * k) * .5 + k * .5
                return ra + (rb - ra) * k
        return prof[-1][1]
    rings = []
    for j in range(rows + 1):
        t = 1.03 * j / rows
        z = h * t
        ring_ = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            c, s = math.cos(a), math.sin(a)
            q = V((c * 1.1, s * 1.1, t * 1.6 + seed * 9.7))
            lump = 1 + .20 * noise.noise(q * 1.1) * max(0, 1 - t) ** .3 + .085 * noise.noise(q * 2.7)
            # folds run up into the neck and get sharper towards it
            tw = a + 1.6 * max(0, t - .55)
            f = noise.noise(V((math.cos(tw) * 3.2, math.sin(tw) * 3.2, seed + t * .8)))
            f2 = noise.noise(V((math.cos(tw) * 8, math.sin(tw) * 8, seed * 2 + t)))
            fold = (1 - 2.4 * abs(f)) * .16 + (1 - 2.4 * abs(f2)) * .07
            k = max(0, min(1, (t - .30) / .45))
            rr = r * rad(t) * lump * (1 + fold * k * (1.7 if t > .93 else 1))
            ear = (1 + .8 * math.cos(2 * a + seed)) if t > .955 else 1
            X = c * rr * ear + lean[0] * t * t * r
            Y = s * rr * ear * squash + lean[1] * t * t * r
            ring_.append(bm.verts.new((X, Y, max(0, z + (22 * math.cos(2 * a + seed) * (t - .95) / .08 if t > .95 else 0) + 5 * noise.noise(q * 5) * (1 if t > .05 else 0)))))
        rings.append(ring_)
    for A, B in zip(rings, rings[1:]):
        for i in range(seg):
            bm.faces.new((A[i], A[(i + 1) % seg], B[(i + 1) % seg], B[i]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    bm.transform(Matrix.Scale(K.MM, 4) @ Matrix.Translation((x, u, 0)))
    K._from_bm(bm, "film")
    z = h * .945
    K.tube(-7, 7, r * .125, r * .07, "tie", (x + lean[0] * .89 * r, u + lean[1] * .89 * r, z), "v", 2, 24)


def trash_1():
    look("film", L.film)
    look("tie", L.plastic, (.45, .05, .02), gloss=.35, dirt=.4)
    bag(0, 0, 255, 560, 1, (.10, -.06))


def trash_2():
    look("film", L.film)
    look("tie", L.plastic, (.45, .05, .02), gloss=.35, dirt=.4)
    bag(205, 0, 235, 540, 2, (.22, .1))
    bag(-235, -15, 230, 455, 5, (-.35, -.2), .95)


def bollard():
    """Cast-iron street bollard: fluted shaft, stepped foot bolted to the pavement, round cap."""
    look("black", L.cast_paint, (.016, .018, .019), gloss=.36, wear=.8, rust=.6, size=.5, foot=.14, faded=.35)
    look("iron", L.iron, .3)
    K.lathe([(0, 118), (16, 118), (24, 112), (30, 100), (58, 98), (66, 90), (72, 80), (92, 78), (100, 72)], "black", axis="v", seg=56)
    K.lathe([(98, 71), (112, 67), (640, 58), (652, 62), (660, 62)], "black", axis="v", seg=96, flutes=12, flute_depth=5)
    K.lathe([(655, 60), (662, 72), (676, 76), (688, 72), (694, 62), (712, 58), (722, 64), (730, 78), (744, 84), (756, 82), (764, 72)], "black", axis="v", seg=56)
    K.lathe([(762, 62), (770, 78), (790, 88), (814, 91), (840, 86), (862, 72), (878, 48), (886, 22), (888, 0)], "black", axis="v", seg=56)
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        hexbolt((108 * math.cos(a), 108 * math.sin(a), 15), "v", 7, "iron", 5)


def manhole():
    """Street manhole: a cast frame level with the road and a 26-inch lid with a raised grid, pick holes and lettering."""
    look("lid", L.iron, .75, dirt=.9)
    look("frame", L.iron, .55, dirt=1.1)
    look("tar", L.rubber, (.016, .015, .015), dirt=.7, foot=0.0, rough=.85)
    K.tube(-4, 7, 462, 392, "tar", axis="v", seg=72)
    K.tube(-2, 11, 412, 338, "frame", axis="v", ch=2, seg=72)
    lid = K.cyl(-2, 9, 331, "lid", axis="v", ch=2, seg=72)
    K.tube(6, 13, 330, 316, "lid", axis="v", ch=1.5, seg=72)
    K.tube(6, 13, 236, 226, "lid", axis="v", ch=1.5, seg=64)
    s, g = 34, 45
    for i in range(-8, 9):
        for j in range(-8, 9):
            x, u = i * g, j * g
            if math.hypot(x, u) + 22 < 226 and not (abs(u) < 40 and abs(x) < 190):
                K.plate([(u - s / 2, x - s / 2, 4), (u + s / 2, x - s / 2, 4), (u + s / 2, x + s / 2, 4), (u - s / 2, x + s / 2, 4)], 7, "lid", 1.6, x=9.5, axis="v", res=1)
    flat_text("SEWER", 0, 0, 70, 9, "lid", 4)
    for words, a0, sg in (("CITY  OF  DEAD  SIX", math.pi / 2, -1), ("CAST  IRON  1968", -math.pi / 2, 1)):
        t = flat_text(words, 0, 0, 50, 9, "lid", 4)
        for v in t.data.vertices:
            X, Y = v.co.x * 1000, v.co.y * 1000
            r = 276 + Y * -sg
            a = a0 + sg * X / 276
            v.co.x, v.co.y = r * math.cos(a) * K.MM, r * math.sin(a) * K.MM
    for x in (-290, 290):
        with K.group() as g_:
            K.plate([(-20, x - 10, 9), (20, x - 10, 9), (20, x + 10, 9), (-20, x + 10, 9)], 9, "tar", .5, x=9.4, axis="v")


def flat_text(s, x, u, size, v, mat, deep):
    """Letters lying on the ground, read from the front."""
    ob = text(s, 0, 0, size, 0, mat, deep / 2)
    ob.data.transform(Matrix.Translation(K.P(x, u, v + deep / 2)) @ Matrix.Rotation(-math.pi / 2, 4, "X"))
    return ob


def drain():
    """Storm drain: a 600 mm cast frame and grate, three rows of slots over a dark pit full of leaves."""
    look("iron", L.iron, .7, dirt=1.1, ao=.05)
    look("pit", L.flat, (.006, .006, .006), .95)
    S = 294
    K.plate([(-S, -S, 10), (S, -S, 10), (S, S, 10), (-S, S, 10)], 30, "iron", 3, [[(-S + 32, -S + 32, 6), (S - 32, -S + 32, 6), (S - 32, S - 32, 6), (-S + 32, S - 32, 6)]], x=22, axis="v")
    holes = []
    for i in range(11):
        u = -218 + i * 43.6
        for x in (-164, 0, 164):
            holes.append([(u - 11, x - 66, 11), (u + 11, x - 66, 11), (u + 11, x + 66, 11), (u - 11, x + 66, 11)])
    K.plate([(-S + 36, -S + 36, 5), (S - 36, -S + 36, 5), (S - 36, S - 36, 5), (-S + 36, S - 36, 5)], 26, "iron", 3, holes, x=22, axis="v")
    K.plate([(-S + 30, -S + 30), (S - 30, -S + 30), (S - 30, S - 30), (-S + 30, S - 30)], 2, "pit", .2, x=1, axis="v")


# ------------------------------------------------------------------ containers
def corrugated(p0, p1, v0, v1, mat, out, pitch=278, deep=34, thick=3):
    """A corrugated steel wall standing between two points (x, u). out: which side is the outside (1 = left of p0 to p1)."""
    a, b = V(p0), V(p1)
    d = (b - a).normalized()
    nrm = V((-d.y, d.x)) * out
    n = round((b - a).length / pitch)
    w = (b - a).length / n
    path = []
    for i in range(n):
        for t, k in ((0, 0), (72 / 278, 0), (140 / 278, 1), (211 / 278, 1)):
            path.append(a + d * (i * w + t * w) - nrm * deep * k)
    path.append(b)
    ring_ = [(q.y, q.x) for q in path] + [(q.y - nrm.y * thick, q.x - nrm.x * thick) for q in path[::-1]]
    return K.plate(ring_, v1 - v0, mat, .8, x=(v0 + v1) / 2, axis="v", res=1)


def container(c):
    """20-foot shipping container: corrugated walls, corner castings, two doors with four locking bars, numbers in stencil."""
    k = dict(gloss=.44, rust=1.0, size=2.2, foot=.30, dirt=.9, ao=.25)
    look("skin", L.painted, c, wear=1.25, faded=.75, **k)
    look("frame", L.painted, tuple(x * .80 for x in c), wear=1.6, faded=.5, **k)
    look("bar", L.galvanized, rust=1.0, foot=.2)
    look("seal", L.rubber, foot=.1)
    look("mark", L.painted, (.70, .69, .64), gloss=.55, wear=.35, rust=.1, size=1.2, foot=.2, dirt=.6)
    look("hole", L.flat, (.004, .004, .004), .95)
    look("ply", L.wood, "x", grey=.4)
    X, U, H = 2855, 1220, 2591
    # corner castings and posts
    for x in (-1, 1):
        for u in (-1, 1):
            for v0 in (0, H - 118):
                slab(min(x * X, x * (X - 178)), max(x * X, x * (X - 178)), min(u * U, u * (U - 162)), max(u * U, u * (U - 162)), v0, v0 + 118, "frame", 7, 2)
                K.plate(K.slot(-28, 28, 0, 32), 1.2, "hole", .1, x=0)
                K.move(K.parts[-1], x=x * (X + .3), u=u * (U - 81), v=v0 + 59)
                K.plate(K.slot(-32, 32, 0, 32), 1.2, "hole", .1, x=0, axis="u")
                K.move(K.parts[-1], x=x * (X - 89), u=u * (U + .3), v=v0 + 59)
            slab(min(x * (X - 6), x * (X - 120)), max(x * (X - 6), x * (X - 120)), min(u * (U - 4), u * (U - 70)), max(u * (U - 4), u * (U - 70)), 116, H - 116, "frame", 6, 2)
    # rails
    for u in (-1, 1):
        a, b = sorted((u * (U - 6), u * (U - 66)))
        slab(-X + 170, X - 170, a, b, H - 82, H - 16, "frame", 4)
        slab(-X + 170, X - 170, a, b, 18, 160, "frame", 4)
        for x in (-1030, 1030):                                  # forklift pockets
            K.plate([(x - 175, 34, 6), (x + 175, 34, 6), (x + 175, 140, 6), (x - 175, 140, 6)], 1.5, "hole", .1, x=u * (U - 5.5), axis="u")
            for d in (-181, 181):
                slab(x + d - 6, x + d + 6, min(u * (U - 5), u * (U - 1)), max(u * (U - 5), u * (U - 1)), 30, 146, "frame", 1)
    for x in (-1, 1):
        a, b = sorted((x * (X - 6), x * (X - 100)))
        slab(a, b, -U + 150, U - 150, H - 110, H - 14, "frame", 5)
        slab(a, b, -U + 150, U - 150, 18, 160, "frame", 5)
    # walls
    corrugated((-X + 118, -U + 14), (X - 118, -U + 14), 156, H - 78, "skin", -1)
    corrugated((-X + 118, U - 14), (X - 118, U - 14), 156, H - 78, "skin", 1)
    corrugated((-X + 14, -U + 66), (-X + 14, U - 66), 156, H - 106, "skin", 1, 250, 44)
    # roof: shallow ribs across
    pts = []
    n = 27
    w = (2 * X - 190) / n
    for i in range(n):
        for t, k_ in ((0, 0), (.33, 0), (.42, 1), (.91, 1)):
            pts.append((-X + 95 + (i + t) * w, H - 22 - 20 * k_))
    pts.append((X - 95, H - 22))
    ring_ = pts + [(a, b - 3) for a, b in pts[::-1]]
    K.plate(ring_, 2 * U - 60, "skin", .8, axis="u", res=1)
    slab(-X + 100, X - 100, -U + 40, U - 40, 130, 156, "ply", 1)
    # doors at the +x end
    f = X - 30
    for s in (-1, 1):
        a, b = sorted((s * 6, s * (U - 78)))
        slab(f - 40, f - 4, a, b, 172, H - 122, "skin", 4)
        for v0, v1 in ((230, 780), (840, 1390), (1450, 1930), (1990, 2400)):
            g = K.plate([(a + 70, v0, 10), (b - 70, v0, 10), (b - 70, v1, 10), (a + 70, v1, 10)], 9, "skin", 4, x=f + 0)
        for q in (a - 3, b + 3):
            slab(f - 34, f + 2, q - 7, q + 7, 168, H - 118, "seal", 3)
        for d in (300, 830):
            u = s * d
            K.cyl(150, H - 96, 17, "bar", (f + 38, u, 0), "v", 2, 20)
            for v in (330, 900, 1500, 2100):
                slab(f, f + 52, u - 34, u + 34, v - 26, v + 26, "bar", 5)
            for v in (150, H - 100):
                slab(f + 8, f + 60, u - 32, u + 32, v - 22, v + 22, "bar", 5)
                slab(f - 10, f + 50, u - 60, u - 38, v - 34, v + 34, "frame", 3)
            v = 1130 if d == 300 else 1010
            K.plate([(u - 12, v - 14, 12), (u + s * -440, v - 10, 12), (u + s * -440, v + 12, 12), (u - 12, v + 16, 12)][::1 if s < 0 else -1], 11, "bar", 3, x=f + 60)
            slab(f + 4, f + 66, u + s * -330 - 22, u + s * -330 + 22, v - 36, v - 14, "bar", 3)
        for v in (330, 960, 1600, 2240):
            slab(f - 6, f + 16, min(s * (U - 74), s * (U - 190)), max(s * (U - 74), s * (U - 190)), v - 34, v + 34, "frame", 4)
            K.cyl(v - 60, v + 60, 15, "bar", (f + 12, s * (U - 62), 0), "v", 2, 14)
    # numbers: on the door (which looks to +x) and down both sides
    def on_door(s, u, v, size, **kw):
        t = text(s, 0, 0, size, 0, "mark", .5, **kw)
        place(t, Matrix.Translation(K.P(f + 5.4, u, v)) @ Matrix.Rotation(math.pi / 2, 4, "Z"))
    for i, (a, b) in enumerate((("DSXU 660606 6", 100), ("22G1", 84))):
        on_door(a, 560, 2290 - i * 150, b, font="DejaVuSansMono-Bold", space=.9)
    for i, a in enumerate(("MAX. GROSS  30,480 KG", "            67,200 LB", "TARE         2,230 KG", "             4,920 LB", "CU. CAP.      33.2 CU.M")):
        on_door(a, 560, 1880 - i * 74, 42, font="DejaVuSansMono-Bold", space=.92)
    for sg in (-1, 1):
        for w_, x, size in (("DSXU 660606 6", 1750, 125), ("MUZZLINE", -500, 520)):
            t = text(w_, 0, 0, size, 0, "mark", .6, font="../liberation/LiberationSans-Bold", back=sg > 0)
            drape(t, x * (1 if sg < 0 else 1), 2280 if size < 200 else 1420, sg)


def drape(t, x, v, side):
    """Paint letters onto a corrugated side: every point follows the ribs. side: -1 front, 1 back."""
    X, U = 2855, 1220
    a0, n = -X + 118, round((2 * X - 236) / 278)
    w = (2 * X - 236) / n
    # cut exactly where the wall bends: then every piece lies flat on its rib and no wall comes through
    bm = bmesh.new()
    bm.from_mesh(t.data)
    for i in range(n):
        for bend in (0, .259, .504, .759):
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-7, plane_co=((a0 + (i + bend) * w - x) * K.MM, 0, 0), plane_no=(1, 0, 0))
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(t.data)
    bm.free()
    for q in t.data.vertices:
        q.co.x += x * K.MM
        q.co.z += v * K.MM
        f = ((q.co.x * 1000 - a0) / w) % 1
        k = 0 if f < .259 else (f - .259) / .245 if f < .504 else 1 if f < .759 else 1 - (f - .759) / .241
        q.co.y = (side * (U - 14 - 34 * k + 3.0) + q.co.y * 1000) * K.MM


def container_red():
    container((.27, .030, .018))


def container_green():
    container((.028, .105, .058))


# ------------------------------------------------------------------ street furniture
def street_light():
    """Cobra-head street light: a tapered galvanized pole on a bolted plate, a curved arm, a cast lamp with a photocell."""
    look("galv", L.galvanized, rust=.4, foot=.35)
    look("head", L.cast_paint, (.30, .31, .31), gloss=.45, rust=.1, wear=.4, foot=.02, dirt=.6)
    look("lens", L.flat, (.62, .58, .48), .12, dirt=.25)
    look("dark", L.plastic, (.02, .02, .022), dirt=.4)
    look("num", L.tape, (.62, .52, .06), foot=.02)
    K.plate([(-150, -150, 14), (150, -150, 14), (150, 150, 14), (-150, 150, 14)], 26, "galv", 3, x=33, axis="v")
    for x in (-112, 112):
        for u in (-112, 112):
            K.cyl(0, 86, 12, "galv", (x, u, 0), "v", 2, 14)
            K.cyl(46, 68, 21, "galv", (x, u, 0), "v", 2, 6)
            K.cyl(6, 20, 21, "galv", (x, u, 0), "v", 2, 6)
    K.lathe([(44, 100), (60, 98), (74, 90), (3000, 74), (6060, 56), (6070, 50), (6080, 0)], "galv", axis="v", seg=32)
    K.plate([(-52, 380, 20), (52, 380, 20), (52, 640, 20), (-52, 640, 20)], 6, "galv", 2, x=-93, axis="u")       # hand hole
    hexbolt((0, -96, 510), "u", 7, "galv", washer=False)
    pts = [(0, -30, 5760), (0, -180, 6030), (0, -520, 6330), (0, -1080, 6500), (0, -1700, 6545), (0, -2130, 6535)]
    K.rod(pts, 30, "galv", res=5)
    K.tube(5700, 5830, 74, 58, "galv", axis="v", ch=4)
    K.tube(5950, 6040, 72, 56, "galv", axis="v", ch=4)
    # the head
    secs = [(-2060, 6532, 90, 84, 84, 2), (-2110, 6530, 90, 130, 120, 2.4), (-2200, 6524, 90, 230, 160, 2.8), (-2380, 6518, 90, 330, 176, 3.0), (-2560, 6516, 90, 340, 160, 3.0), (-2700, 6518, 90, 270, 110, 2.6), (-2760, 6520, 90, 150, 50, 2.2)]
    K.loft(K.smooth_secs(secs), "head", 36, 6)
    lens = []
    for r, h in ((1.0, 6466), (.97, 6440), (.86, 6414), (.62, 6396), (.3, 6388)):
        lens.append([(130 * r * math.cos(a), -2510 + 190 * r * math.sin(a), h) for a in (2 * math.pi * i / 32 for i in range(32))])
    K.skin(lens, "lens")
    K.cyl(6590, 6650, 42, "dark", (0, -2330, 0), "v", 8, 24)
    # number plate at eye height
    K.plate([(-34, 1700, 4), (34, 1700, 4), (34, 1960, 4), (-34, 1960, 4)], 2, "num", .3, x=-87, axis="u")
    for i, ch in enumerate("6066"):
        text(ch, 0, 1925 - i * 62, 52, -88.4, "dark", .3)
    K.move(K.parts[-5:], u=2)


def signal(x, u, v, yaw, lit=-1):
    """Three-light traffic signal: 12-inch lenses under visors, on a black back plate."""
    with K.group() as g:
        K.plate([(-190, -560, 30), (190, -560, 30), (190, 560, 30), (-190, 560, 30)], 4, "dark", 1, x=20, axis="u")
        for i, m in enumerate(("lred", "lamber", "lgreen")):
            c = 356 - i * 356
            K.plate([(-172, c - 172, 26), (172, c - 172, 26), (172, c + 172, 26), (-172, c + 172, 26)], 170, "yellow", 12, x=85, axis="u")
            K.tube(-16, 6, 162, 150, "dark", (0, 0, c), "u", 2, 40)
            K.lathe([(-8, 152), (-16, 140), (-26, 105), (-32, 55), (-34, 0)], m, (0, 0, c), "u", 40)
            # visor: a tube cut away underneath
            bm = bmesh.new()
            n = 40
            rows = []
            for r in (158, 155):
                f, b = [], []
                for j in range(n + 1):
                    a = math.radians(-50 + 280 * j / n)
                    q = 1 - max(0, -math.sin(a)) * .5
                    f.append(bm.verts.new(K.P(r * math.cos(a), -230 * q - 6, c + r * math.sin(a))))
                    b.append(bm.verts.new(K.P(r * math.cos(a), 0, c + r * math.sin(a))))
                rows.append((f, b))
            (f0, b0), (f1, b1) = rows
            for j in range(n):
                bm.faces.new((f0[j], f0[j + 1], b0[j + 1], b0[j]))
                bm.faces.new((f1[j], b1[j], b1[j + 1], f1[j + 1]))
                bm.faces.new((f0[j], f1[j], f1[j + 1], f0[j + 1]))
            for j in (0, n):
                bm.faces.new((f0[j], b0[j], b1[j], f1[j]))
            K._from_bm(bm, "dark")
        for c in (-540, 540):
            K.cyl(min(c, c * 1.09), max(c, c * 1.09), 36, "yellow", (0, 85, 0), "v", 4, 20)
    turned(g.obs, yaw)
    K.move(g.obs, x=x, u=u, v=v)


def sign(words, x0, x1, v, u, size):
    """Green street-name blade, white border, both sides."""
    h = 100
    K.plate([(x0, v - h, 16), (x1, v - h, 16), (x1, v + h, 16), (x0, v + h, 16)], 3, "green", .4, x=u, axis="u")
    for f, b in ((-1, False), (1, True)):
        K.plate([(x0 + 8, v - h + 8, 12), (x1 - 8, v - h + 8, 12), (x1 - 8, v + h - 8, 12), (x0 + 8, v + h - 8, 12)], .5, "swhite", .05, [[(x0 + 15, v - h + 15, 9), (x1 - 15, v - h + 15, 9), (x1 - 15, v + h - 15, 9), (x0 + 15, v + h - 15, 9)]], x=u + f * 1.8, axis="u")
        text(words, (x0 + x1) / 2, v, size, u + f * 1.8, "swhite", .25, font="../liberation/LiberationSans-Bold", back=b)


def traffic_light():
    """Corner signal: galvanized pole with a mast arm over the road, two signals, street signs, a walk signal and its button."""
    look("galv", L.galvanized, rust=.4, foot=.35)
    look("yellow", L.painted, (.62, .33, .012), gloss=.42, wear=.5, rust=.25, foot=.02, dirt=.7, faded=.5)
    look("dark", L.plastic, (.018, .018, .02), gloss=.55, foot=.02, dirt=.6)
    look("lred", L.plastic, (.24, .010, .008), gloss=.14, scuffs=.2, dirt=.4, foot=.0)
    look("lamber", L.plastic, (.30, .125, .008), gloss=.14, scuffs=.2, dirt=.4, foot=.0)
    look("lgreen", L.plastic, (.010, .16, .085), gloss=.14, scuffs=.2, dirt=.4, foot=.0)
    look("green", L.tape, (.012, .125, .055), foot=.0)
    look("swhite", L.tape, (.68, .68, .66), foot=.0)
    look("hand", L.flat, (.42, .12, .02), .4, dirt=.2)
    K.plate([(-190, -190, 16), (190, -190, 16), (190, 190, 16), (-190, 190, 16)], 30, "galv", 3, x=35, axis="v")
    for x in (-145, 145):
        for u in (-145, 145):
            K.cyl(0, 100, 15, "galv", (x, u, 0), "v", 2, 14)
            K.cyl(50, 76, 26, "galv", (x, u, 0), "v", 2, 6)
    K.lathe([(48, 130), (62, 126), (78, 112), (4590, 88), (4600, 96), (4620, 90), (4650, 40), (4655, 0)], "galv", axis="v", seg=32)
    # the arm, tapering out over the road
    pts = [(-60, 0, 4270), (-500, 0, 4330), (-1700, 0, 4440), (-3000, 0, 4500), (-4000, 0, 4520)]
    ob = K.rod(pts, 56, "galv", res=5)
    for q in ob.data.vertices:
        x = -q.co.x * 1000
        t = min(1, max(0, x / 4000))
        mid = 4270 + 250 * (1 - (1 - t) ** 2.0)
        q.co.y *= 1 - .45 * t
        q.co.z = (mid + (q.co.z * 1000 - (4270 + 250 * (1 - (1 - t) ** 2.0))) * (1 - .45 * t)) * K.MM
    K.cyl(4170, 4370, 122, "galv", axis="v", ch=6)
    slab(-150, -110, -100, 100, 4170, 4370, "galv", 4)
    for x in (-3650, -2100):
        signal(x, -120, 3880, 0)
        signal(x, 120, 3880, 180)
        slab(x - 25, x + 25, -90, 90, 4380, 4440, "galv", 3)
        K.cyl(4300, 4500, 20, "galv", (x, 0, 0), "v", 2, 16)
    sign("DEAD ST", -1250, -250, 4060, -10, 130)
    for x in (-1100, -400):
        slab(x - 12, x + 12, -8, 8, 4150, 4400, "galv", 2)
    with K.group() as g:
        sign("6TH AVE", 130, 1130, 3560, 0, 130)
        slab(80, 200, -14, 14, 3530, 3590, "galv", 3)
    turned(g.obs, -90)
    # walk signal: a raised hand
    with K.group() as g:
        K.plate([(-205, -205, 24), (205, -205, 24), (205, 205, 24), (-205, 205, 24)], 190, "yellow", 12, x=0, axis="u")
        K.plate([(-168, -168, 10), (168, -168, 10), (168, 168, 10), (-168, 168, 10)], 4, "dark", 1, x=-96, axis="u")
        K.plate([(-190, 170, 4), (190, 170, 4), (190, 182, 4), (-190, 182, 4)], 170, "dark", 2, x=-170, axis="u")
        for x, v0, v1 in ((-56, 10, 100), (-26, 10, 128), (4, 10, 132), (34, 10, 112)):
            K.plate([(x - 12, v0, 4), (x + 12, v0, 4), (x + 12, v1, 11), (x - 12, v1, 11)], 2, "hand", .3, x=-99, axis="u")
        K.plate([(-68, 22, 6), (46, 22, 6), (92, 58, 10), (80, 70, 8), (46, 40, 4), (46, -40, 20), (26, -78, 10), (-46, -78, 10), (-68, -30, 14)], 2, "hand", .3, x=-99.5, axis="u")
        slab(-30, 30, 90, 150, -120, -80, "galv", 3)
        slab(-30, 30, 90, 150, 80, 120, "galv", 3)
    K.move(g.obs, x=0, u=-245, v=2560)
    # push button
    with K.group() as g:
        K.plate([(-65, 0, 20), (65, 0, 20), (65, 210, 20), (-65, 210, 20)], 50, "yellow", 8, x=0, axis="u")
        K.cyl(-40, -22, 27, "galv", (0, 0, 62), "u", 4, 28)
        K.plate([(-48, 108, 4), (48, 108, 4), (48, 196, 4), (-48, 196, 4)], 2, "swhite", .3, x=-26, axis="u")
        text("PUSH", 0, 172, 24, -27.2, "dark", .2)
        text("TO WALK", 0, 140, 17, -27.2, "dark", .2)
    K.move(g.obs, u=-132, v=1000)


def planter():
    """Big precast planter: 2 m square, chamfered, exposed edges, full of dry soil and dead leaves."""
    look("cast", L.concrete, (.38, .365, .335), pores=1.0, cracks=.9, stains=1.0, foot=.16, ao=.25)
    look("soil", L.scan, SCANS, "ground_%s.jpg", 1.3, (.40, .33, .28), dirt=.0, foot=0)
    S, c = 1000, 190
    oct_ = lambda s, k: [(-s + k, -s, 12), (s - k, -s, 12), (s, -s + k, 12), (s, s - k, 12), (s - k, s, 12), (-s + k, s, 12), (-s, s - k, 12), (-s, -s + k, 12)]
    K.plate(oct_(S - 60, c - 20), 70, "cast", 8, [oct_(S - 220, c - 60)], x=35, axis="v")
    ob = K.plate(oct_(S - 22, c), 400, "cast", 14, [oct_(S - 150, c - 40)], x=260, axis="v", res=2)
    subdivide(ob, 130)
    roughen(ob, 3, 300, 2)
    rim = K.plate(oct_(S, c + 6), 142, "cast", 26, [oct_(S - 170, c - 50)], x=529, axis="v", res=3)
    subdivide(rim, 90)
    roughen(rim, 2.5, 200, 5)
    for at in ((900, -960, 598), (-985, 300, 600)):
        q = K.P(*at)
        for v in rim.data.vertices:
            k = (v.co - q).length
            if k < .09:
                v.co += V((-math.copysign(.5, at[0]), .25, -.8)) * (.09 - k) * .6 + noise.noise_vector(v.co * 60) * .006
    mound(S - 140, S - 140, 470, 70, "soil")


def mound(rx, ru, v, high, mat, seed=3, n=44):
    bm = bmesh.new()
    g = [[bm.verts.new((0, 0, 0)) for _ in range(n + 1)] for _ in range(n + 1)]
    for i in range(n + 1):
        for j in range(n + 1):
            x, u = (i / n * 2 - 1) * rx, (j / n * 2 - 1) * ru
            d = max(abs(x) / rx, abs(u) / ru)
            z = v + high * (1 - d * d) * .7 + 26 * noise.noise(V((x * .004, u * .004, seed))) + 9 * noise.noise(V((x * .018, u * .018, seed)))
            g[i][j].co = K.P(x, u, z)
    for i in range(n):
        for j in range(n):
            bm.faces.new((g[i][j], g[i + 1][j], g[i + 1][j + 1], g[i][j + 1]))
    return K._from_bm(bm, mat)


def planter_wide():
    """Sidewalk tree pit: a granite curb, a low iron fence with hoops on top, trodden soil inside."""
    look("curb", L.concrete, (.37, .36, .345), pores=.5, cracks=.5, stains=.8, foot=.08, ao=.15)
    look("fence", L.cast_paint, (.016, .018, .019), gloss=.38, wear=1.3, rust=1.0, size=.45, foot=.10, faded=.4)
    look("soil", L.scan, SCANS, "ground_%s.jpg", 1.3, (.40, .33, .28), dirt=.0, foot=0)
    X, U = 985, 885
    rnd = random.Random(4)
    for s in (-1, 1):
        for i in range(2):
            a, b = sorted((s * U, s * (U - 130)))
            x = -X + i * X
            roughen(subdivide(slab(x + 3, x + X - 3, a, b, 0, 130 + rnd.uniform(-5, 5), "curb", 12, 2), 90), 4, 120, i + s)
        a, b = sorted((s * X, s * (X - 130)))
        for i in range(2):
            l = U - 130
            roughen(subdivide(slab(a, b, -l + i * l + 3, i * l - 3, 0, 130 + rnd.uniform(-5, 5), "curb", 12, 2), 90), 4, 120, i + s * 4)
    mound(X - 110, U - 110, 85, 60, "soil", 8)
    def run(p, q):
        a, b = V(p), V(q)
        n = round((b - a).length / 118)
        for v, w in ((190, 9), (400, 9)):
            K.rod([(a.x, a.y, v), (b.x, b.y, v)], w, "fence", res=2, smooth=False)
        d = (b - a) / n
        for i in range(n):
            c = a + d * (i + .5)
            e = d * .34
            K.rod([(c.x - e.x, c.y - e.y, 128), (c.x - e.x, c.y - e.y, 440), (c.x - e.x * .7, c.y - e.y * .7, 490), (c.x, c.y, 508), (c.x + e.x * .7, c.y + e.y * .7, 490), (c.x + e.x, c.y + e.y, 440), (c.x + e.x, c.y + e.y, 128)], 6.5, "fence", res=1)
    x, u = X - 65, U - 65
    for p, q in (((-x, -u), (x, -u)), ((-x, u), (x, u)), ((-x, -u), (-x, u)), ((x, -u), (x, u))):
        run(p, q)
    for x_ in (-x, x):
        for u_ in (-u, u):
            K.cyl(126, 500, 15, "fence", (x_, u_, 0), "v", 2, 14)
            K.lathe([(500, 15), (506, 21), (520, 24), (536, 20), (544, 8), (546, 0)], "fence", (x_, u_, 0), "v", 16)



# ------------------------------------------------------------------ the lab
def middle(v):
    """Lab boxes have their middle, not their bottom, at 0 (the maps count on it)."""
    K.move(list(K.parts), v=v)


def butterfly(at, yaw, size=1.0):
    """Recessed twist latch in a dished steel plate."""
    with K.group() as g:
        w = 52 * size
        K.plate([(-w, -w, 6), (w, -w, 6), (w, w, 6), (-w, w, 6)], 3, "zinc", .8, [K.slot(-w * .72, w * .72, 0, w * .5)], x=-1.5, axis="u")
        K.plate(K.slot(-w * .74, w * .74, 0, w * .52), 1, "black", .1, x=1.5, axis="u")
        K.cyl(-6, 1, w * .3, "zinc", (0, 0, 0), "u", 1.5, 24)
        K.plate(K.slot(-w * .6, w * .6, 0, w * .17), 5, "zinc", 1.5, x=-7, axis="u")
        for x in (-.84, .84):
            for v in (-.84, .84):
                K.cyl(-4, 0, 4 * size, "zinc", (x * w, 0, v * w), "u", 1, 10)
    turned(g.obs, yaw)
    K.move(g.obs, x=at[0], u=at[1], v=at[2])


def grip(at, yaw, wide=150):
    """Spring handle folded flat in its dish."""
    with K.group() as g:
        w = wide / 2
        K.plate([(-w - 22, -52, 8), (w + 22, -52, 8), (w + 22, 52, 8), (-w - 22, 52, 8)], 3, "zinc", .8, [[(-w, -36, 8), (w, -36, 8), (w, 36, 8), (-w, 36, 8)]], x=-1.5, axis="u")
        K.plate([(-w, -36, 8), (w, -36, 8), (w, 36, 8), (-w, 36, 8)], 1, "black", .1, x=1.5, axis="u")
        K.rod([(-w + 8, -3, 26), (-w + 8, -7, -12), (-w + 26, -9, -24), (w - 26, -9, -24), (w - 8, -7, -12), (w - 8, -3, 26)], 4.5, "zinc", res=2)
        K.cyl(-w * .62, w * .62, 11, "black", (0, -9, -24), "x", 3, 20)
        K.cyl(-w + 2, w - 2, 5, "zinc", (0, -3, 26), "x", 1, 12)
    turned(g.obs, yaw)
    K.move(g.obs, x=at[0], u=at[1], v=at[2])


def ball(at, r, mat, squash=(1, 1, 1), seg=12):
    bm = bmesh.new()
    if r < 10:
        seg = 8
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg // 2, radius=r * K.MM)
    for v in bm.verts:
        v.co = V((v.co.x * squash[0], v.co.y * squash[1], v.co.z * squash[2])) + K.P(*at)
    return K._from_bm(bm, mat)


def crate():
    """Moulded military transit case: thick ribbed plastic, tongue-and-groove lid, steel latches, stacking pads, stencils."""
    L.GROUND = .56
    look("shell", L.plastic, (.085, .092, .062), (.17, .175, .13), gloss=.60, foot=.10, scuffs=1.5, dirt=.8)
    look("zinc", L.galvanized, (.36, .36, .35), rust=.6, foot=.05, dirt=.5)
    look("black", L.rubber, foot=.03)
    look("paint", L.painted, (.60, .59, .52), gloss=.7, wear=2.2, rust=.0, size=.3, foot=.04, dirt=.6)
    look("tag", L.tape, (.62, .40, .02), foot=.04)
    S = 545
    r = lambda a, c: [(-a, -a, c), (a, -a, c), (a, a, c), (-a, a, c)]
    K.plate(r(S - 14, 70), 700, "shell", 34, x=385, axis="v", res=4)
    K.plate(r(S - 14, 70), 330, "shell", 34, x=925, axis="v", res=4)
    K.plate(r(S, 78), 26, "shell", 8, x=727, axis="v", res=4)
    K.plate(r(S, 78), 26, "shell", 8, x=757, axis="v", res=4)
    K.plate(r(S - 16, 70), 8, "black", 1, x=742, axis="v", res=3)
    for y in range(4):
        with K.group() as g:
            for x in (-400, -235, 235, 400):
                K.plate([(x - 44, 110, 18), (x + 44, 110, 18), (x + 40, 640, 18), (x - 40, 640, 18)], 40, "shell", 12, x=-S + 8, axis="u", res=3)
                K.plate([(x - 40, 830, 18), (x + 40, 830, 18), (x + 40, 1020, 18), (x - 40, 1020, 18)], 40, "shell", 12, x=-S + 8, axis="u", res=3)
            for x in (-318, 318):
                slab(x - 52, x + 52, -S - 5, -S + 40, 690, 795, "shell", 8)
        turned(g.obs, y * 90)
        q = V((0, -S - 8))
        for x in (-318, 318):
            a = math.radians(y * 90)
            butterfly((x * math.cos(a) + (S + 7) * math.sin(a), x * math.sin(a) - (S + 7) * math.cos(a), 742), y * 90)
        if y % 2:
            a = math.radians(y * 90)
            grip(((S - 8) * math.sin(a), -(S - 8) * math.cos(a), 480), y * 90, 210)
    for x in (-330, 330):
        for u in (-330, 330):
            K.plate([(x - 130, u - 130, 40), (x + 130, u - 130, 40), (x + 130, u + 130, 40), (x - 130, u + 130, 40)], 36, "shell", 10, x=1100, axis="v", res=3)
            K.plate([(x - 110, u - 110, 40), (x + 110, u - 110, 40), (x + 110, u + 110, 40), (x - 110, u + 110, 40)], 40, "shell", 8, x=20, axis="v", res=3)
    for i, w in enumerate(("LAB ZETA", "FIELD SAMPLES", "GR WT 412 LB")):
        text(w, 0, 560 - i * 66, (58, 42, 34)[i], -S + 13.2, "paint", .5, font="../liberation/LiberationSans-Bold")
        text(w, 0, 560 - i * 66, (58, 42, 34)[i], S - 13.2, "paint", .5, font="../liberation/LiberationSans-Bold", back=True)
    K.plate([(-66, 190, 5), (66, 190, 5), (66, 300, 5), (-66, 300, 5)], 1, "tag", .1, x=-S + 13.4, axis="u")
    text("THIS WAY UP", 0, 210, 15, -S + 12.6, "black", .2)
    for x in (-26, 26):
        K.plate([(x - 6, 226), (x + 6, 226), (x + 6, 258), (x + 18, 258), (x, 288), (x - 18, 258), (x - 6, 258)], 1, "black", 0, x=-S + 12.6, axis="u")
    middle(-560)


def crate_small():
    """Touring flight case: laminated plywood, aluminium edges, steel ball corners, scuffed by years on the road."""
    L.GROUND = .50
    look("lam", L.plastic, (.030, .031, .034), (.11, .11, .11), gloss=.52, foot=.08, scuffs=1.8, dirt=.7)
    look("alu", L.aluminium, foot=.03, dirt=.5, scratches=1.6, rough=.40)
    look("zinc", L.galvanized, (.44, .44, .44), rust=.35, foot=.04, dirt=.4)
    look("black", L.rubber, foot=.03)
    look("paint", L.painted, (.62, .61, .57), gloss=.6, wear=2.0, rust=.0, size=.3, foot=.03, dirt=.5)
    look("red", L.tape, (.42, .022, .016), foot=.03)
    S = 488
    slab(-S + 6, S - 6, -S + 6, S - 6, 18, 994 - 6, "lam", 2)
    def edge(axis, a, b, lo, hi):
        """Double-angle aluminium along one edge."""
        for flat_ in (0, 1):
            w = 38
            c = [a, b]
            sgn = [1 if q > 0 else -1 for q in (a - (500 if axis == "x" else 0) * 0, b)]
            r0 = (min(a, a - sgn[0] * (w if flat_ == 0 else 3)), max(a, a - sgn[0] * (w if flat_ == 0 else 3)))
            r1 = (min(b, b - sgn[1] * (3 if flat_ == 0 else w)), max(b, b - sgn[1] * (3 if flat_ == 0 else w)))
            z = 503
            if axis == "x":
                slab(lo, hi, r0[0], r0[1], r1[0] + z, r1[1] + z, "alu", .8)
            elif axis == "u":
                slab(r0[0], r0[1], lo, hi, r1[0] + z, r1[1] + z, "alu", .8)
            else:
                slab(r0[0], r0[1], r1[0], r1[1], lo + z, hi + z, "alu", .8)
        n = 7
        for i in range(n):
            t = lo + (hi - lo) * (i + 1) / (n + 1)
            for o in (0, 1):
                p = [a - (20 * (1 if a > 0 else -1) if o == 0 else 0), b - (20 * (1 if b > 0 else -1) if o == 1 else 0)]
                ax_free = {"x": ("u", "v"), "u": ("x", "v"), "v": ("x", "u")}[axis]
                q = {axis: t, ax_free[0]: p[0], ax_free[1]: p[1] + (503 if ax_free[1] == "v" else 0)}
                if axis == "v":
                    q["v"] = t + 503
                d = ax_free[1 - o]
                ball((q["x"], q["u"], q["v"]), 5, "zinc", squash=(.5 if d == "x" else 1, .5 if d == "u" else 1, .5 if d == "v" else 1))
    for a in (-S, S):
        for b in (-S, S):
            edge("x", a, b, -S + 2, S - 2)
            edge("u", a, b, -S + 2, S - 2)
            edge("v", a, b, -S + 2, S - 2)
            for z in (503 - S, 503 + S):
                k = [1 if q > 0 else -1 for q in (a, b, z - 503)]
                ball((a - k[0] * 22, b - k[1] * 22, z - k[2] * 22), 40, "zinc")
                for ax in range(3):
                    o = [a, b, z]
                    lo, hi = [0] * 3, [0] * 3
                    for j in range(3):
                        e = (4 if j == ax else 72)
                        q = o[j] + (k[j] * 2.5 if j == ax else 0)
                        lo[j], hi[j] = min(q, q - k[j] * e), max(q, q - k[j] * e)
                    slab(lo[0], hi[0], lo[1], hi[1], lo[2], hi[2], "zinc", 1.2)
    # the lid line
    for y in range(4):
        with K.group() as g:
            slab(-S + 3, S - 3, -S - 2, -S + 6, 690, 716, "alu", 1)
            slab(-S + 3, S - 3, -S - 2, -S + 6, 720, 746, "alu", 1)
            slab(-S + 3, S - 3, -S + 0, -S + 6, 715, 721, "black", 0)
        turned(g.obs, y * 90)
        a = math.radians(y * 90)
        at = lambda x, v, d=0: (x * math.cos(a) + (S - 3 + d) * math.sin(a), x * math.sin(a) - (S - 3 + d) * math.cos(a), v)
        if y % 2 == 0:
            for x in (-270, 270):
                butterfly(at(x, 718, 7), y * 90)
        grip(at(0, 420), y * 90, 160)
    for sd in (-1, 1):
        text("ZETA  06", 0, 250, 84, sd * (S - 5), "paint", .4, font="../liberation/LiberationSans-Bold", back=sd > 0)
    t = K.plate([(-360, 560, 3), (-150, 560, 3), (-150, 610, 3), (-360, 610, 3)], 1, "red", .1, x=-S + 5.4, axis="u")
    text("FRAGILE", -255, 585, 36, -S + 4.6, "paint", .2, font="../liberation/LiberationSans-Bold")
    middle(-500)


def barrel_lab():
    """Liquid nitrogen dewar: a brushed steel tank with a cage ring on posts, valves, a gauge and a roller base."""
    look("steel", L.aluminium, (.50, .50, .49), foot=.06, dirt=.6, rough=.30, scratches=.25)
    look("weld", L.aluminium, (.36, .355, .35), foot=.04, dirt=.7, rough=.45)
    look("brass", L.flat, (.46, .30, .10), .34, 1.0, dirt=.5)
    look("black", L.rubber, foot=.04)
    look("green", L.plastic, (.02, .16, .07), gloss=.4)
    look("redk", L.plastic, (.34, .016, .012), gloss=.4)
    look("label", L.tape, (.62, .63, .62), foot=.03)
    look("blue", L.tape, (.018, .085, .28), foot=.03)
    look("glass", L.flat, (.60, .60, .57), .12, dirt=.2)
    R = 236
    K.lathe([(74, 0), (76, 90), (84, 170), (104, 215), (134, R - 3), (150, R), (452, R), (458, R + 2), (464, R), (806, R), (830, R - 5), (866, 212), (892, 165), (906, 95), (910, 50), (910, 0)], "steel", axis="v", seg=72)
    for v in (150, 806):
        K.tube(v - 5, v + 5, R + 1.6, R - 4, "weld", axis="v", ch=1.4)
    # roller base
    K.tube(48, 84, 248, 226, "weld", axis="v", ch=4)
    for i in range(5):
        a = 2 * math.pi * i / 5 + .3
        x, u = 226 * math.cos(a), 226 * math.sin(a)
        K.cyl(30, 60, 14, "weld", (x, u, 0), "v", 2, 16)
        K.cyl(-13, 13, 28, "black", (x + 6, u, 28), "x", 4, 24)
        slab(x - 12, x + 24, u - 18, u + 18, 44, 54, "weld", 2)
    # the cage ring
    ring_ = [(214 * math.cos(2 * math.pi * i / 24), 214 * math.sin(2 * math.pi * i / 24), 1080) for i in range(24)]
    K.rod(ring_, 15, "steel", res=3, cyclic=True)
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        x, u = 214 * math.cos(a), 214 * math.sin(a)
        K.rod([(x * .96, u * .96, 838), (x, u, 900), (x, u, 1080)], 12, "steel", res=3)
        K.cyl(826, 846, 20, "weld", (x * .96, u * .96, 0), "v", 5, 18)
    # valves
    K.cyl(900, 940, 46, "steel", axis="v", ch=4)
    K.cyl(938, 958, 30, "brass", axis="v", ch=3, seg=6)
    for ang, name, knob in ((20, "LIQUID", "steel"), (140, "GAS", "green"), (250, "VENT", "redk")):
        with K.group() as g:
            K.cyl(20, 118, 9, "brass", (0, 0, 962), "x", 2, 18)
            K.cyl(66, 96, 17, "brass", (0, 0, 962), "x", 3, 6)
            K.cyl(118, 146, 15, "brass", (0, 0, 962), "x", 2, 6)
            K.cyl(146, 160, 11, "brass", (0, 0, 962), "x", 2, 18)
            K.cyl(962, 1012, 7, "brass", (82, 0, 0), "v", 1, 14)
            K.plate(ring_wave(30, 34, 8), 16, knob, 3, x=1018, axis="v")
            K.move(K.parts[-1], x=82)
        turned(g.obs, ang)
    K.cyl(956, 1010, 9, "brass", (0, 0, 0), "v", 2, 14)
    with K.group() as g:
        K.cyl(-18, 14, 36, "steel", (0, 0, 1040), "u", 4, 40)
        K.cyl(-19.5, -17, 31, "glass", (0, 0, 1040), "u", .5, 40)
        for i in range(9):
            a = math.radians(225 - i * 33.75)
            K.rod([(24 * math.cos(a), -20.2, 1040 + 24 * math.sin(a)), (29 * math.cos(a), -20.2, 1040 + 29 * math.sin(a))], .8, "black", res=0, smooth=False)
        K.rod([(-6, -20.6, 1034), (18, -20.6, 1058)], 1.2, "redk", res=0, smooth=False)
    turned(g.obs, -8)
    # wrapped labels
    def wrap(ob):
        subdivide(ob, 24)
        for q in ob.data.vertices:
            r = R + .9 - q.co.y * 1000
            a = q.co.x * 1000 / R
            q.co.x, q.co.y = r * math.sin(a) * K.MM, -r * math.cos(a) * K.MM
    wrap(K.plate([(-150, 500, 10), (150, 500, 10), (150, 740, 10), (-150, 740, 10)], .8, "label", .1, x=0, axis="u"))
    wrap(K.plate([(-150, 676, 8), (150, 676, 8), (150, 740, 8), (-150, 740, 8)], .8, "blue", .1, x=-.6, axis="u"))
    for w, v, size, m in (("LIQUID NITROGEN", 708, 27, "label"), ("REFRIGERATED LIQUID", 652, 17, "black"), ("UN 1977", 612, 40, "black"), ("KEEP UPRIGHT  -  VENT GAS OUTSIDE", 566, 12, "black"), ("CONTACT CAUSES COLD BURNS", 542, 12, "black"), ("180 L", 520, 15, "black")):
        wrap(text(w, 0, v, size, -1.4, m, .2, font="../liberation/LiberationSans-Bold"))


def ring_wave(r0, r1, n):
    """The outline of a valve wheel: lobes all round."""
    return [((r0 + (r1 - r0) * (.5 + .5 * math.cos(n * a))) * math.cos(a), (r0 + (r1 - r0) * (.5 + .5 * math.cos(n * a))) * math.sin(a)) for a in (2 * math.pi * i / 64 for i in range(64))]


def computer():
    """Machine operator's console: a powder-coated steel cabinet with a sloped desk, a screen in its own housing, big buttons."""
    look("body", L.painted, (.42, .43, .42), gloss=.50, wear=.7, rust=.4, size=.5, foot=.10, dirt=.7, faded=.2)
    look("dark", L.painted, (.055, .060, .066), gloss=.48, wear=.8, rust=.3, size=.5, foot=.05, dirt=.6)
    look("black", L.plastic, (.016, .016, .017), gloss=.45, foot=.0, dirt=.5)
    look("screen", L.flat, (.006, .009, .012), .10, dirt=.5, foot=0)
    look("trace", L.flat, (.05, .42, .30), .3, dirt=.1, foot=0)
    look("amber", L.flat, (.60, .26, .02), .3, dirt=.1, foot=0)
    look("redk", L.plastic, (.42, .014, .010), gloss=.32, foot=0)
    look("greenk", L.plastic, (.015, .24, .08), gloss=.32, foot=0)
    look("yellow", L.plastic, (.62, .40, .015), gloss=.4, foot=0)
    look("zinc", L.galvanized, rust=.3, foot=.05)
    look("white", L.tape, (.62, .62, .60), foot=0)
    slab(-300, 300, -200, 240, 0, 90, "dark", 4)
    slab(-330, 330, -235, 265, 90, 860, "body", 9, 3)
    K.plate([(-300, 850, 8), (258, 850, 8), (258, 1010, 8), (120, 1024, 8), (-300, 905, 8)], 660, "body", 7, res=3)
    # door, hinges, lock, louvers
    K.plate([(-270, 130, 10), (270, 130, 10), (270, 820, 10), (-270, 820, 10)], 10, "body", 3, x=-238, axis="u", res=2)
    for v in (220, 730):
        K.cyl(v - 32, v + 32, 7, "zinc", (-276, -240, 0), "v", 1.5, 14)
    K.cyl(-250, -240, 19, "zinc", (225, 0, 480), "u", 2, 24)
    K.plate(K.slot(-12, 12, 0, 4), 2, "black", .1, x=-250.5, axis="u")
    K.move(K.parts[-1], x=225, v=480)
    for i in range(9):
        q = K.plate([(-150, 0, 5), (150, 0, 5), (150, 11, 5), (-150, 11, 5)], 9, "body", 3, x=-243, axis="u")
        K.move(q, v=190 + i * 24)
        q = slab(-146, 146, -246, -240, 188 + i * 24, 191 + i * 24, "black", 0)
    # what sits on the sloped desk
    slope = math.atan2(1024 - 905, 420)
    M = Matrix.Translation(K.P(0, -300, 905)) @ Matrix.Rotation(slope, 4, "X")
    with K.group() as g:                       # u along the slope, v = 0 on the surface
        slab(-300, 300, 24, 400, 0, 3, "dark", 1)
        slab(-205, 145, 50, 185, 3, 16, "black", 4)
        for r_ in range(4):
            n = (13, 13, 12, 7)[r_]
            for c_ in range(n):
                w = 24 if r_ else 24
                x = -196 + c_ * 25.8 + r_ * 4
                if r_ == 3:
                    x = -196 + [0, 27, 54, 200, 227, 254, 281][c_]
                slab(x, x + 23, 58 + (3 - r_) * 30, 84 + (3 - r_) * 30, 15, 24, "body" if (c_ + r_) % 5 else "dark", 2.5)
        slab(-112, 0, 58, 84, 15, 24, "body", 2.5)
        K.lathe([(3, 42), (6, 44), (12, 44), (16, 40), (16, 0)], "yellow", (225, 118, 0), "v", 40)
        K.lathe([(14, 20), (34, 20), (36, 34), (48, 36), (55, 30), (58, 0)], "redk", (225, 118, 0), "v", 40)
        for i, m in enumerate(("greenk", "redk", "yellow", "white", "greenk", "black", "black")):
            x = -255 + i * 76
            K.tube(3, 9, 21, 14, "zinc", (x, 270, 0), "v", 2, 30)
            K.cyl(3, 14 if i < 5 else 30, 15 if i < 5 else 13, m, (x, 270, 0), "v", 2, 28 if i < 5 else 12)
            slab(x - 24, x + 24, 302, 316, 3, 4.2, "white", .2)
        slab(-272, 272, 350, 372, 3, 4.2, "white", .2)
    place(g.obs, M)
    # the screen
    K.cyl(1000, 1130, 32, "dark", (0, 190, 0), "v", 3, 28)
    slab(-90, 90, 130, 250, 1012, 1028, "dark", 5)
    with K.group() as g:
        slab(-340, 340, 0, 95, 0, 460, "body", 12, 3)
        K.plate([(-322, 18, 14), (322, 18, 14), (322, 442, 14), (-322, 442, 14)], 10, "dark", 3, [[(-272, 74, 6), (272, 74, 6), (272, 408, 6), (-272, 408, 6)]], x=-4, axis="u")
        slab(-275, 275, -2, 4, 72, 410, "screen", .3)
        # what the screen shows: charts and a warning
        for i in range(7):
            slab(-255, 255 if i in (0, 6) else 60, -3, -2, 96 + i * 48, 97 + i * 48, "trace", 0)
        rnd = random.Random(6)
        for k, m in ((0, "trace"), (1, "amber")):
            pts = [(-250 + i * 7.6, -3.2, 150 + k * 110 + 26 * math.sin(i * .5 + k) * math.sin(i * .13) + rnd.uniform(-7, 7)) for i in range(41)]
            K.rod(pts, 1.1, m, res=0, smooth=False)
        for i in range(11):
            h = rnd.uniform(20, 90)
            slab(84 + i * 15, 94 + i * 15, -3, -2, 100, 100 + h, "trace" if h < 70 else "amber", 0)
        for i, w in enumerate(("CONTAINMENT", "BREACH  B-06", "SEAL FAILED")):
            text(w, 162, 350 - i * 34, 24, -3.2, "amber", .2, font="DejaVuSansMono-Bold", space=.95)
        for x in (-306, 306):
            for v in (34, 426):
                hexbolt((x, -9, v), "u", 5, "zinc", washer=False)
        for i in range(8):
            slab(-240, 240, 94, 97, 120 + i * 30, 130 + i * 30, "black", 0)
        K.cyl(-14, -8, 5, "greenk", (0, 0, 45), "u", 1, 14)
    place(g.obs, Matrix.Translation(K.P(0, 150, 1118)) @ Matrix.Rotation(math.radians(-12), 4, "X"))


def lab_chest():
    """Expedition aluminium case: beaded sheet panels, extruded edges, cast stacking corners, wire latches."""
    look("sheet", L.aluminium, (.52, .525, .53), foot=.07, dirt=.7, rough=.42, scratches=.6, brushed=.5)
    look("rim", L.aluminium, (.44, .445, .45), foot=.05, dirt=.6, rough=.36, scratches=.6)
    look("cast", L.plastic, (.040, .042, .045), gloss=.6, foot=.05, scuffs=1.4)
    look("zinc", L.galvanized, rust=.4, foot=.03, dirt=.5)
    look("black", L.rubber, foot=.03)
    look("tag", L.tape, (.62, .40, .02), foot=.03)
    look("white", L.tape, (.62, .62, .60), foot=.03)
    X, U, H = 742, 362, 720
    r = lambda x, u, c: [(-u, -x, c), (u, -x, c), (u, x, c), (-u, x, c)]
    K.plate(r(X - 14, U - 14, 40), 560, "sheet", 8, x=300, axis="v", res=3)
    K.plate(r(X - 14, U - 14, 40), 130, "sheet", 8, x=640, axis="v", res=3)
    for v, h in ((28, 34), (560, 22), (588, 22), (702, 26)):
        K.plate(r(X - 4, U - 4, 44), h, "rim", 4, x=v, axis="v", res=3)
    K.plate(r(X - 12, U - 12, 40), 8, "black", 0, x=574, axis="v")
    for sd in (0, 1):
        with K.group() as g:
            for v in (130, 210, 290, 370, 450):          # beads pressed into the sheet
                K.plate(K.slot(-X + 130, X - 130, v, 11), 8, "sheet", 3.6, x=-U + 13, axis="u", res=3)
            for x in (-420, 420):
                slab(x - 34, x + 34, -U - 9, -U + 10, 500, 556, "zinc", 3)
                slab(x - 26, x + 26, -U - 9, -U + 6, 600, 640, "zinc", 3)
                K.rod([(x - 20, -U - 13, 530), (x - 20, -U - 15, 632), (x + 20, -U - 15, 632), (x + 20, -U - 13, 530)], 3.4, "zinc", res=1)
                slab(x - 24, x + 24, -U - 18, -U - 8, 470, 548, "zinc", 3)
        turned(g.obs, sd * 180)
        with K.group() as g:
            for v in (130, 210, 450):
                K.plate(K.slot(-U + 110, U - 110, v, 11), 8, "sheet", 3.6, x=-X + 13, axis="u", res=3)
            for x in (-105, 105):
                slab(x - 26, x + 26, -X - 6, -X + 14, 320, 372, "zinc", 3)
            K.rod([(-105, -X - 12, 346), (-105, -X - 20, 290), (-80, -X - 22, 268), (80, -X - 22, 268), (105, -X - 20, 290), (105, -X - 12, 346)], 6, "zinc", res=2)
            K.cyl(-72, 72, 13, "black", (0, -X - 22, 268), "x", 3, 22)
        turned(g.obs, 90 + sd * 180)
    for x in (-1, 1):
        for u in (-1, 1):
            for v0, v1 in ((8, 86), (650, 730)):
                a, b = sorted((x * (X + 6), x * (X - 74)))
                c, d = sorted((u * (U + 6), u * (U - 74)))
                slab(a, b, c, d, v0, v1, "cast", 15, 3)
    K.plate(r(X - 90, U - 90, 30), 6, "sheet", 2.6, [r(X - 104, U - 104, 22)], x=717, axis="v")
    K.plate([(-110, 210, 6), (110, 210, 6), (110, 400, 6), (-110, 400, 6)], 1, "white", .1, x=-U + 7.4, axis="u")
    K.plate([(-104, 340, 4), (104, 340, 4), (104, 394, 4), (-104, 394, 4)], 1, "tag", .1, x=-U + 6.6, axis="u")
    for w, v, z in (("BIOHAZARD", 367, 28), ("SPECIMEN STORAGE", 316, 17), ("LAB ZETA  B-06", 286, 17), ("DO NOT OPEN", 246, 24)):
        text(w, 0, v, z, -U + 5.8, "black", .2, font="../liberation/LiberationSans-Bold")


def fan():
    """Industrial axial fan lying on its back: a rolled steel duct ring, wire guard, cast blades, motor, junction box."""
    look("ring", L.painted, (.17, .20, .215), gloss=.48, wear=1.1, rust=.8, size=.8, foot=.05, dirt=.9, ao=.2)
    look("blade", L.aluminium, (.30, .30, .30), foot=.02, dirt=1.0, rough=.48, brushed=.3)
    look("motor", L.cast_paint, (.10, .115, .125), gloss=.5, rust=.4, foot=.02)
    look("wire", L.galvanized, rust=.5, foot=.03)
    look("black", L.rubber, foot=.02)
    look("tag", L.tape, (.62, .40, .02), foot=.02)
    K.tube(-48, 352, 742, 734, "ring", axis="v", ch=2, seg=96)
    for v in (-44, 348):
        K.tube(v - 4, v + 4, 836, 736, "ring", axis="v", ch=2, seg=96)
        for i in range(16):
            a = 2 * math.pi * (i + .5) / 16
            hexbolt((792 * math.cos(a), 792 * math.sin(a), v + 4), "v", 9, "wire")
    for i in range(8):
        a = i * 45
        with K.group() as g:
            slab(738, 826, -3, 3, -42, 346, "ring", 1)
        turned(g.obs, a + 11)
    # guard: rings on spokes
    for r in range(90, 760, 48):
        n = 20 if r < 300 else 40
        K.rod([(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), 366 + 26 * (1 - (r / 760) ** 2)) for i in range(n)], 3.2, "wire", res=1, cyclic=True)
    for i in range(8):
        a = math.radians(i * 45 + 5)
        K.rod([(q * math.cos(a), q * math.sin(a), 360 + 26 * (1 - (q / 760) ** 2)) for q in (90, 300, 520, 775)], 4.2, "wire", res=1, smooth=False)
    # motor on its frame, hub and seven twisted blades
    for a in (0, 90):
        with K.group() as g:
            slab(-736, 736, -26, 26, -6, 8, "ring", 2)
            slab(-736, 736, -26, -20, -30, 8, "ring", 1)
        turned(g.obs, a + 30)
    K.cyl(8, 150, 118, "motor", axis="v", ch=12, seg=48)
    for i in range(28):
        with K.group() as g:
            slab(114, 130, -2, 2, 22, 138, "motor", 1)
        turned(g.obs, i * 360 / 28)
    K.lathe([(160, 150), (166, 158), (258, 158), (276, 146), (286, 110), (290, 40), (290, 0)], "blade", axis="v", seg=56)
    for i in range(7):
        rows = []
        for q in range(12):
            t = q / 11
            r = 150 + 566 * t
            w = 150 + 70 * math.sin(math.pi * min(1, t * 1.1))
            tw = math.radians(46 - 26 * t)
            sweep = 60 * t * t
            top, bot = [], []
            for j in range(9):
                s_ = j / 8 * 2 - 1
                y = s_ * w * .62 + sweep
                camber = 16 * (1 - s_ * s_)
                th = 5.5 * math.sqrt(max(0, 1 - s_ * s_)) + .8
                for lst, k in ((top, 1), (bot, -1)):
                    z = camber + k * th
                    lst.append((r, y * math.cos(tw) - z * math.sin(tw), 212 + y * math.sin(tw) + z * math.cos(tw)))
            rows.append(top + bot[::-1])
        turned(K.skin(rows, "blade"), i * 360 / 7)
    with K.group() as g:
        slab(-70, 70, -826, -744, 110, 230, "motor", 6)
        K.rod([(40, -790, 112), (40, -800, 40), (20, -770, -30)], 9, "black", res=2)
        K.plate([(-46, 130, 4), (46, 130, 4), (46, 210, 4), (-46, 210, 4)], 1, "tag", .1, x=-826.6, axis="u")
        text("DANGER", 0, 190, 18, -827.4, "black", .2, font="../liberation/LiberationSans-Bold")
        text("MOVING BLADES", 0, 162, 9.5, -827.4, "black", .2, font="../liberation/LiberationSans-Bold")
    turned(g.obs, -20)


def floor_light():
    """Work light on the floor: a finned aluminium LED flood bar on a tube stand, glass in front, cable at the back."""
    look("case", L.painted, (.030, .032, .035), gloss=.50, wear=.9, rust=.2, size=.4, foot=.03, dirt=.7)
    look("glass", L.flat, (.52, .58, .62), .08, dirt=.25, foot=0)
    look("yellow", L.painted, (.60, .34, .012), gloss=.40, wear=1.4, rust=.6, size=.4, foot=.04)
    look("led", L.flat, (.72, .72, .60), .25, dirt=0, foot=0)
    look("black", L.rubber, foot=.03)
    look("zinc", L.galvanized, rust=.3, foot=.02)
    for x in (-430, 430):
        K.rod([(x, -200, 14), (x, 200, 14)], 14, "yellow", res=2, smooth=False)
        for u in (-200, 200):
            K.cyl(-20 + u, 20 + u, 17, "black", (x, 0, 17), "u", 3, 20)
        K.rod([(x, 0, 14), (x, 0, 130)], 13, "yellow", res=2, smooth=False)
        K.cyl(-36, 36, 22, "zinc", (x + (52 if x > 0 else -52) * .5, 0, 128), "x", 3, 6)
    K.rod([(-430, 0, 14), (430, 0, 14)], 14, "yellow", res=2, smooth=False)
    with K.group() as g:            # lamp looks up and forward
        slab(-405, 405, -62, 62, -22, 22, "case", 6, 2)
        for i in range(40):
            slab(-392 + i * 20, -388 + i * 20, -58, 58, -48, -20, "case", 1)
        K.plate([(-66, -405, 10), (66, -405, 10), (66, 405, 10), (-66, 405, 10)], 10, "case", 3, [[(-50, -388, 5), (50, -388, 5), (50, 388, 5), (-50, 388, 5)]], x=26, axis="v")
        slab(-390, 390, -52, 52, 21, 25, "glass", .3)
        for i in range(24):
            for u in (-24, 24):
                slab(-374 + i * 32.5 - 9, -374 + i * 32.5 + 9, u - 9, u + 9, 24.5, 26, "led", .4)
        for x in (-398, 398):
            for u in (-58, 58):
                K.cyl(30, 35, 5, "zinc", (x * .99, u, 0), "v", 1, 6)
    place(g.obs, Matrix.Translation(K.P(0, 0, 130)) @ Matrix.Rotation(math.radians(35), 4, "X"))
    K.rod([(120, 34, 100), (150, 90, 60), (210, 170, 8), (420, 235, 7), (600, 215, 7), (655, 120, 7)], 6.5, "black", res=2)


def tube_light():
    """Factory ceiling light: a bent steel reflector with two sockets, hung on chains. The tubes are drawn by the game."""
    L.GROUND = 3.0
    look("white", L.painted, (.56, .56, .53), gloss=.42, wear=.7, rust=.8, size=.4, foot=.01, dirt=.8)
    look("zinc", L.galvanized, rust=.5, foot=.01)
    look("sock", L.plastic, (.55, .55, .52), foot=.01, dirt=.5)
    look("black", L.rubber, foot=.01)
    # hangs down from 0, the ceiling
    prof = [(-150, -372), (-62, -322), (-40, -318), (40, -318), (62, -322), (150, -372)]
    K.plate(prof + [(150, -374), (62, -324), (40, -320), (-40, -320), (-62, -324), (-150, -374)][::1], 1240, "white", .4)
    slab(-600, 600, -42, 42, -318, -262, "white", 4)
    for x in (-618, 618):
        K.plate(prof, 2, "white", .3, x=x)
        for u in (-60, 60):
            slab(min(x, x * .957), max(x, x * .957), u - 13, u + 13, -368, -322, "sock", 3)
    for x in (-420, 420):
        K.cyl(-8, 0, 30, "zinc", (x, 0, 0), "v", 2, 24)
        n = 14
        for i in range(n):
            v = -14 - i * (240 / n)
            pts = [(6 * math.cos(a), 12 * math.sin(a)) for a in (2 * math.pi * j / 8 for j in range(8))]
            K.rod([(x + (0 if i % 2 else p), (p if i % 2 else 0), v + q) for p, q in pts], 1.8, "zinc", res=1, smooth=False, cyclic=True)
    K.rod([(80, 0, 0), (80, 4, -60), (92, 12, -160), (60, 0, -262)], 5, "black", res=2)
    K.cyl(-30, 0, 34, "zinc", (80, 0, 0), "v", 3, 8)


def lab_wall():
    """Clean room wall, both sides: enamelled steel panels with sealed joints, a steel kick plate and a bumper rail."""
    look("panel", L.painted, (.56, .575, .57), gloss=.36, wear=.25, rust=.25, size=2.0, foot=.40, dirt=.5, faded=.05, ao=.2)
    look("seal", L.rubber, (.10, .10, .10), foot=.1)
    look("steel", L.aluminium, (.44, .44, .435), foot=.12, dirt=.7, rough=.36, scratches=1.6)
    look("bump", L.plastic, (.15, .165, .175), gloss=.5, foot=0, scuffs=1.8)
    look("band", L.painted, (.36, .030, .022), gloss=.40, wear=.8, rust=.1, foot=0, dirt=.6)
    look("black", L.rubber, foot=.02)
    look("white", L.tape, (.62, .62, .60), foot=0)
    slab(-2150, 2150, -146, 146, 0, 3998, "panel", 1)
    for sd in (0, 1):
        with K.group() as g:
            for i in range(4):
                x = -2000 + i * 1000
                K.plate([(x + 4, 172, 5), (x + 996, 172, 5), (x + 996, 2796, 5), (x + 4, 2796, 5)], 10, "panel", 3, x=-152, axis="u", res=2)
                K.plate([(x + 4, 2804, 5), (x + 996, 2804, 5), (x + 996, 3990, 5), (x + 4, 3990, 5)], 10, "panel", 3, x=-152, axis="u", res=2)
                slab(x - 5, x + 5, -152, -145, 170, 3990, "seal", 0)
                for v in (260, 1500, 2700, 2900, 3900):
                    for dx in (40, 960):
                        K.cyl(-160, -156, 9, "steel", (x + dx, 0, v), "u", 1.5, 14)
            slab(-2000, 2000, -151, -145, 2794, 2806, "seal", 0)
            slab(-2000, 2000, -159, -140, 0, 170, "steel", 3)
            slab(-2000, 2000, -157.6, -150, 1190, 1250, "band", .3)
            K.plate([(-150, 850, 2), (-172, 850, 2), (-188, 872, 14), (-188, 968, 14), (-172, 990, 2), (-150, 990, 2)], 4000, "bump", 2, res=3)
        turned(g.obs, sd * 180)
    text("B-06", -1500, 2300, 210, -157.4, "bump", .3, font="../liberation/LiberationSans-Bold")
    text("B-06", 1500, 2300, 210, 157.4, "bump", .3, font="../liberation/LiberationSans-Bold", back=True)



WHERE = {"hydrant": "FireHydrant", "cone_1": "TrafficCone_1", "cone_2": "TrafficCone_2", "barrier_1": "TrafficBarrier_1", "barrier_2": "TrafficBarrier_2",
         "barrier_plastic": "PlasticBarrier", "barrel": "Barrel", "pallet": "Pallet", "pallet_broken": "Pallet_Broken", "cinder": "CinderBlock",
         "tires": "Wheels_Stack", "trash_1": "TrashBag_1", "trash_2": "TrashBag_2", "bollard": "Prop_Bollard", "manhole": "Prop_ManholeCover", "drain": "Prop_Drain",
         "container_red": "Container_Red", "container_green": "Container_Green", "street_light": "StreetLights", "traffic_light": "TrafficLight_2",
         "planter": "Prop_Planter_Single", "planter_wide": "Sidewalk_Planter",
         "crate": "Prop_Crate4", "crate_small": "Prop_Crate3", "barrel_lab": "Prop_Barrel_Large", "computer": "Prop_Computer", "lab_chest": "Prop_Chest",
         "fan": "Prop_Fan_Small", "floor_light": "Prop_Light_Floor", "tube_light": "TubeLight", "lab_wall": "CleanRoomWall"}
BIG = ("lab_wall", "container_red", "container_green")
SMALL = ("floor_light", "tube_light", "cone_1", "cinder", "bollard", "trash_1", "drain")


if __name__ == "__main__":
    a = sys.argv[1:]
    what = a[0]
    K.reset()
    globals()[what]()
    if "--draft" in a:
        K.preview(a[a.index("--draft") + 1], ("LQ",), (700, 700), 10)
    else:
        name = WHERE.get(what, what)
        K.TONE[name] = 1.0
        K.SAME_SHAPE["Container_Green"] = "Container_Red"
        K.finish(name, os.path.abspath(a[a.index("--out") + 1]), 1024 if what in SMALL else 4096 if what in BIG else 2048)
        clean.clean(os.path.join(os.path.abspath(a[a.index("--out") + 1]), name + ".gltf"))
