"""
Builds what stands on the shooting range, at real-life size.
  python3 tools/range/things.py target_1 [target_2 bench shelter wall signs flag rocks sandbags]     to assets/range (1 to 4 minutes each)
  --draft PREFIX    only a quick picture
Then: python3 tools/unity/pack.py --gltfpack FOLDER range
Needs: pip install bpy scipy pillow. Same kit as tools/pieces/build.py: millimetres, x = right, u = away from you, v = up, the front faces -u.

Muzz (2026-12-27): wooden targets with red markings, on the head and all over the body, a little wider than the white steel ones, the head too.
Real things looked at: man-sized plywood and card targets (about 45 x 75 cm body, 15 to 28 cm head), military range distance boards, railway
sleeper retaining walls and covered firing points.
"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "..", "pieces")]
import bpy, bmesh
from mathutils import Matrix, Vector as V, noise
import build as S          # the street objects' helpers
from build import K, L, clean, look, slab, text, place, sandbag, hexbolt, roughen
import paint

OUT = os.path.join(HERE, "..", "..", "assets", "range")
RED = (.46, .022, .014)
PINE = dict(light=(.44, .30, .175), dark=(.20, .115, .060))


# ------------------------------------------------------------------ what things are made of
def bag_cloth(n, c=(.30, .245, .160)):
    col, b = L.tones(n, c, 6, .75, 1.2)
    w = n.mul(n.m("SINE", n.mul(n.xyz[0], 1500.0)), n.m("SINE", n.mul(n.xyz[2], 1500.0)))
    col, rg, d = L.filth(n, col, .93, 1.0, .10, .03)
    nm = n.bump(n.noise(26, 5, .6), .006, n.bevel(.003, 6), .7)
    return col, rg, 0.0, n.bump(n.add(n.mul(w, .5), .5), .0009, nm)


def marked(n, kind, outline):
    """Plywood with red paint brushed through a stencil, sun and rain on it, and holes from before."""
    file = f"/tmp/range_paint_{kind}.png"
    paint.picture(outline, kind, file)
    col, rg, _, nm = L.wood(n, "z", light=(.56, .39, .225), dark=(.36, .225, .115), grey=.22, dirt=.35, foot=.5)
    t = n.node("ShaderNodeTexImage", extension="CLIP")
    t.image = bpy.data.images.load(file)
    t.image.colorspace_settings.name = "Non-Color"
    n.put(t.inputs[0], n.vec(n.add(n.mul(n.xyz[0], 1000 / paint.WIDE), -paint.X0 / paint.WIDE), n.add(n.mul(n.xyz[2], 1000 / paint.TALL), -paint.V0 / paint.TALL), 0.0))
    s = n.node("ShaderNodeSeparateColor"); n.put(s.inputs[0], t.outputs[0])
    front = n.m("GREATER_THAN", n.mul(n.split(n.geo.outputs["Normal"])[1], -1.0), .5)
    grain = n.noise(240, 5, .7, scale=(1, 1, .07))
    # thin where the brush ran dry, worn off along the grain
    dry = n.add(s.outputs[0], n.mul(n.m("SUBTRACT", grain, .5), .55), n.mul(n.m("SUBTRACT", n.noise(9, 5, .65), .5), .38))
    coat = n.mul(n.ramp(dry, .40, .56), front)
    red = n.mix(n.noise(14, 5, .6), tuple(x * .72 for x in RED), (.60, .045, .026))
    col = n.mix(n.mul(coat, .94), col, red)
    torn, hole = n.mul(s.outputs[2], front), n.mul(s.outputs[1], front)
    col = n.mix(torn, col, n.mix(grain, (.36, .23, .12), (.72, .55, .35)))
    col = n.mix(hole, col, (.010, .008, .006))
    nm = n.bump(n.inv(n.add(hole, n.mul(torn, .35, grain))), .006, nm)
    return col, n.m("MAXIMUM", n.add(n.mul(coat, -.22), rg), n.mul(torn, .95)), 0.0, nm


# ------------------------------------------------------------------ targets
def person():
    half = [(228, 430, 14), (242, 800, 300), (292, 1190, 120), (288, 1345, 105), (130, 1432, 60), (92, 1462, 22), (142, 1530, 60), (140, 1720, 105), (70, 1800, 60)]
    return K.fillet(half + [(-x, v, r) for x, v, r in half[::-1]], 8)


def target(kind):
    outline = person()
    look("ply", marked, kind, outline, ao=.05)
    look("pine", L.wood, "z", **PINE, grey=.5, foot=.12)
    look("beam", L.wood, "y", **PINE, grey=.6, foot=.10)
    look("cross", L.wood, "x", **PINE, grey=.6, foot=.12)
    look("zinc", L.galvanized, rust=.7, foot=.12)
    look("bag", bag_cloth)
    K.set_part("Plate")                 # the part that falls over, around (u 0, v 100)
    ob = K.plate(outline, 18, "ply", 1.2, axis="u", res=1)
    S.subdivide(ob, 90)
    for v in ob.data.vertices:          # a sheet that has been outside a while is never flat
        x, z = v.co.x * 1000, v.co.z * 1000
        v.co.y += (5.5 * math.sin(z / 520 + kind) * (x / 260) + 6 * (x / 280) ** 2 * (1 if kind == 1 else -.6)) / 1000
    for x in (-125, 125):
        slab(x - 24, x + 24, 14, 60, 108, 1330 - (30 if x > 0 else 0), "pine", 2.5)
        for v in (520, 860, 1240):
            K.cyl(-11.5, -9, 7.5, "zinc", (x + 3, 0, v), "u", 1, 14)
    slab(-190, 190, 60, 104, 560, 655, "cross", 2.5)
    for x in (-125, 125):
        slab(x - 32, x + 32, 10, 14, 96, 230, "zinc", .8)
        for v in (150, 205):
            hexbolt((x, 10, v), (0, -1, 0), 6, "zinc")
    K.set_part("Base")
    for x in (-250, 250):
        slab(x - 45, x + 45, -330, 420, 0, 45, "beam", 3)
    slab(-330, 330, -12, 78, 45, 92, "cross", 3)
    K.rod([(-170, 12, 100), (170, 12, 100)], 6, "zinc", res=2, smooth=False)
    for x in (-250, 250):
        hexbolt((x, 33, 92), (0, 0, 1), 7, "zinc")
    top = lambda x, u: 45 * min(1, max(0, (75 - abs(abs(x) - 250)) / 30))
    sandbag(-250, 270, 3 + kind, 400, 230, 105, top, 88)
    sandbag(250, 265, 7 + kind, 400, 230, 105, top, 95)
    sandbag(-248, -205, 11 + kind, 330, 210, 85, top, 84)
    sandbag(252, -210, 15 + kind, 330, 210, 85, top, 92)


def target_1(): target(1)
def target_2(): target(2)


# ------------------------------------------------------------------ the firing point
def bench():
    """A shooting bench of heavy planks, a stool, a sandbag to rest the gun on and a tray of cartridge cases."""
    look("top", L.wood, "y", **PINE, grey=.45, foot=.02)
    look("leg", L.wood, "z", **PINE, grey=.5, foot=.12)
    look("side", L.wood, "x", **PINE, grey=.5, foot=.05)
    look("zinc", L.galvanized, rust=.4, foot=.02)
    look("bag", bag_cloth)
    look("brass", L.flat, (.52, .33, .10), .30, 1.0, dirt=.3, foot=0)
    look("tin", L.painted, (.075, .090, .045), gloss=.5, foot=.02, wear=1.4)
    r = random.Random(4)
    for i in range(6):
        x = -520 + i * 208
        roughen(slab(x - 101, x + 101, -330 + r.uniform(-6, 6), 430 + r.uniform(-6, 6), 770, 810 + r.uniform(-1.5, 1.5), "top", 3), 1.5, 300, i)
        for u in (-240, 340):
            for dx in (-50, 50):
                K.cyl(0, 2.5, 7, "zinc", (x + dx, u, 810), "v", 1, 12)
    for u in (-240, 340):
        slab(-600, 600, u - 22, u + 22, 670, 770, "side", 3)
        for x in (-560, 560):
            slab(x - 45, x + 45, u - 45 + (67 if u < 0 else -67), u + 45 + (67 if u < 0 else -67), 0, 770, "leg", 3)
    for x in (-560, 560):
        slab(x - 22, x + 22, -170, 275, 180, 270, "top", 3)
    slab(-540, 540, 30, 74, 195, 255, "side", 3)
    # stool
    for i in range(2):
        slab(-190, 190, -760 + i * 152, -612 + i * 152, 440, 480, "side", 3)
    for x in (-150, 150):
        for u in (-730, -490):
            slab(x - 32, x + 32, u - 32, u + 32, 0, 440, "leg", 3)
        slab(x - 18, x + 18, -700, -520, 130, 200, "top", 2)
    flat = lambda x, u: 811
    sandbag(-60, 250, 5, 380, 200, 100, flat, 4)
    sandbag(-40, 262, 9, 300, 170, 78, lambda x, u: 900, -7)
    # an ammunition tin and what came out of the guns
    slab(330, 480, 60, 340, 811, 985, "tin", 5, 2)
    slab(326, 484, 54, 346, 985, 1003, "tin", 4, 2)
    K.rod([(405, 130, 1003), (405, 135, 1022), (405, 265, 1022), (405, 270, 1003)], 4, "zinc", res=2)
    slab(385, 425, 46, 56, 900, 990, "zinc", 1.5)
    for i in range(26):
        x, u, a = r.gauss(-380, 70), r.gauss(60, 75), r.uniform(0, 7)
        K.cyl(0, 44, 4.8, "brass", (x, u, 816), (math.cos(a), math.sin(a), 0), .8, 10)


def shelter():
    """One bay of the roof over the firing line: 5 m wide, 7 m deep, corrugated steel on a timber frame. Bays stand side by side."""
    look("post", L.wood, "z", **PINE, grey=.6, foot=.25)
    look("beam", L.wood, "x", **PINE, grey=.55, foot=.01)
    look("rafter", L.wood, "y", **PINE, grey=.55, foot=.01)
    look("roof", L.galvanized, (.36, .37, .375), rust=1.3, foot=.01, dirt=.6)
    look("zinc", L.galvanized, rust=.6, foot=.02)
    look("stone", L.concrete, foot=.2)
    high = lambda u: 3250 - (u + 3500) * .075                # falls away towards the back... u -3500 is the open front
    for x in (-2500, 2500):
        K.set_part("Bay" if x < 0 else "End")           # the right posts only stand at the end of the row
        for u in (-3300, 3300):
            slab(x - 70, x + 70, u - 70, u + 70, 120, high(u) - 330, "post", 5)
            slab(x - 170, x + 170, u - 170, u + 170, -40, 120, "stone", 10)
            slab(x - 76, x + 76, u - 76, u + 76, 121, 260, "zinc", 1)
            for s in (-1, 1):
                a, b = V((x, 0, high(u) - 1050)), V((x - s * 620 if abs(x - s * 620) < 2500 else x, 0, high(u) - 360))
                if (b - a).x:
                    ob = slab(-40, 40, u - 30, u + 30, 0, (b - a).length, "post", 3)
                    place(ob, Matrix.Translation(K.P(a.x, 0, a.z)) @ Matrix.Rotation(math.atan2((b - a).x, (b - a).z), 4, "Y"))
    K.set_part("Bay")
    for u in (-3300, 0, 3300):
        slab(-2500, 2500, u - 45, u + 45, high(u) - 330, high(u) - 130, "beam", 4)
    fall = math.atan(.075)
    with K.group() as g:
        for x in (-2500, 2500):
            K.set_part("Bay" if x < 0 else "End")
            slab(x - 42, x + 42, -3420, 3420, -335, -131, "rafter", 4)
        K.set_part("Bay")
        for x in (-2100, -1260, -420, 420, 1260, 2100):
            slab(x - 25, x + 25, -3560, 3560, -130, 0, "rafter", 3)
        path = []
        n = 34
        for i in range(n * 6 + 1):
            t = i / 6
            path.append((-2500 + 5000 * t / n, 20 + 16 * math.cos(2 * math.pi * t)))
        ring = path + [(x, v - 2.5) for x, v in path[::-1]]
        for a, b, lift in ((-3650, -1200, 6), (-1350, 1250, 3), (1100, 3650, 0)):
            K.plate([(x, v + lift) for x, v in ring], b - a, "roof", .3, x=(a + b) / 2, axis="u", res=0)
        for x in range(-2352, 2400, 294):
            for u in (-3300, -1300, 0, 1200, 3300):
                K.cyl(36, 44, 9, "zinc", (x, u, 0), "v", 2, 8)
    place(g.obs, Matrix.Translation(K.P(0, 0, high(0))) @ Matrix.Rotation(-fall, 4, "X"))


# ------------------------------------------------------------------ the edges
def wall():
    """4 m of retaining wall: railway sleepers lying between steel posts, 1.6 m high, holding back the earth."""
    look("oak", L.wood, "x", light=(.145, .098, .062), dark=(.052, .034, .022), grey=.42, dirt=1.0, foot=.35)
    look("steel", L.painted, (.10, .085, .075), rust=2.0, wear=2.2, gloss=.7)
    r = random.Random(8)
    for i in range(7):
        half = 0 if i % 2 else 700
        ends = [-2000, half - 700 if half else 0, 2000]
        for a, b in zip(ends, ends[1:]):
            q = r.uniform(-9, 9)
            ob = slab(a + 3, b - 3, q, 150, i * 232 + 2, i * 232 + 230, "oak", 9, 2)
            roughen(S.subdivide(ob, 220) or ob, 5, 260, i * 3 + a)
    for x in (-1000, 1000):
        for u in (-34, -4):
            slab(x - 60, x + 60, u - 4, u + 4, 0, 1700, "steel", 1.5)
        slab(x - 4, x + 4, -34, -4, 0, 1700, "steel", .5)


def signs():
    """Boards beside the lanes: 10, 25, 50 and 100 metres, and the rules of the range."""
    look("board", L.painted, (.66, .64, .58), rust=0, wear=1.0, under=(.30, .21, .13), gloss=.6, foot=.3, dirt=.8)
    look("post", L.wood, "z", **PINE, grey=.6, foot=.25)
    look("red", L.painted, RED, rust=0, wear=.8, under=(.35, .2, .15), gloss=.5, foot=.02, dirt=.5)
    look("black", L.painted, (.018, .018, .018), rust=0, wear=.5, under=(.3, .25, .2), gloss=.6, foot=.02, dirt=.4)
    look("zinc", L.galvanized, rust=.6, foot=.02)
    for i, m in enumerate((10, 25, 50, 100)):
        K.set_part(str(m))
        x = i * 1600
        for dx in (-330, 330):
            slab(x + dx - 38, x + dx + 38, 14, 90, -200, 1610, "post", 3)
        for k in range(3):
            roughen(slab(x - 500, x + 500, -10, 13, 1020 + k * 192, 1208 + k * 192, "board", 2.5), 2, 300, i * 5 + k)
            for dx in (-330, 330):
                for v in (1070, 1160):
                    K.cyl(-13, -10, 8, "zinc", (x + dx, 0, v + k * 192), "u", 1, 10)
        text(str(m), x - (60 if m < 100 else 80), 1310, 400, -11, "red", .5, space=.95)
        text("m", x + (235 if m < 100 else 330), 1255, 210, -11, "red", .5)
    K.set_part("Rules")
    x = 6800
    for dx in (-560, 560):
        slab(x + dx - 45, x + dx + 45, 14, 104, -200, 2150, "post", 4)
    slab(x - 700, x + 700, -14, 13, 1000, 2080, "board", 3)
    slab(x - 700, x + 700, -17, -13, 1850, 2080, "red", 1)
    text("RANGE RULES", x, 1962, 150, -17.6, "board", .5)
    for k, s in enumerate(("1  TREAT EVERY GUN AS LOADED", "2  POINT IT DOWN RANGE", "3  FINGER OFF THE TRIGGER", "4  KNOW WHAT IS BEHIND IT", "5  NOBODY PAST THE LINE")):
        text(s, x, 1760 - k * 155, 68, -14.6, "black", .4)


def flag():
    """The red flag that flies while people shoot."""
    look("pole", L.galvanized, rust=.4, foot=.4)
    look("cloth", L.flat, (.50, .020, .016), .85, dirt=.15, foot=0)
    look("rope", L.flat, (.45, .42, .36), .9, foot=0)
    look("stone", L.concrete, foot=.1)
    K.cyl(-50, 90, 190, "stone", (0, 0, 0), "v", 12, 24)
    K.cyl(80, 5600, 30, "pole", (0, 0, 0), "v", 3, 16)
    K.lathe([(5600, 30), (5615, 50), (5650, 58), (5690, 45), (5710, 0)], "pole", (0, 0, 0), "v", 16)
    K.rod([(38, 0, 1100), (44, 6, 3300), (38, 0, 5540)], 4, "rope", res=1)
    bm = bmesh.new()
    n, m = 44, 26
    at = {}
    for i in range(n + 1):
        for j in range(m + 1):
            s, t = i / n, j / m
            x = 46 + 1450 * s * .95
            out = (90 * s ** .7) * math.sin(s * 9.5 + t * 1.3) + 30 * s * math.sin(s * 21 + t * 3)
            at[i, j] = bm.verts.new(K.P(x, out, 5480 - 950 * t - 260 * s ** 1.4 + 26 * math.sin(s * 9 + 1)))
    for i in range(n):
        for j in range(m):
            bm.faces.new((at[i, j], at[i + 1, j], at[i + 1, j + 1], at[i, j + 1]))
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.008)
    K._from_bm(bm, "cloth")


def rocks():
    """Four boulders like the gravel plains under Everest: pale granite, broken and rounded off."""
    def granite(n):
        col, b = L.tones(n, (.27, .255, .235), 5, .7, 1.25)
        speck = n.noise(420, 3, .7)
        col = n.mix(n.ramp(speck, .56, .66), col, (.055, .05, .048))
        col = n.mix(n.ramp(speck, .42, .34), col, (.46, .44, .41))
        moss = n.mul(n.ramp(n.split(n.geo.outputs["Normal"])[2], .1, .8), n.ramp(n.noise(8, 6, .7), .55, .64))
        col = n.mix(n.mul(moss, .7), col, (.16, .13, .055))
        col, rg, d = L.filth(n, col, .88, .7, .16, .08)
        nm = n.bump(n.noise(9, 8, .65), .05, None, .8)
        return col, rg, 0.0, n.bump(n.noise(70, 5, .7), .006, nm)
    look("rock", granite, ao=.2)
    for i in range(4):
        K.set_part(f"Rock{i + 1}")
        g = random.Random(30 + i)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1)
        cuts = [(V((g.gauss(0, 1), g.gauss(0, 1), g.gauss(0, 1))).normalized(), g.uniform(.45, .85)) for _ in range(13)]
        size = (520, 400, 330) if i < 2 else (300, 230, 170)
        for v in bm.verts:
            p = v.co.copy()
            for d, h in cuts:
                over = p.dot(d) - h
                if over > 0:
                    p -= d * over * .93
            p += noise.noise_vector(p * 1.8 + V((i * 9, 0, 0))) * .10 + noise.noise_vector(p * 5 + V((i * 9, 3, 0))) * .035
            v.co = V((p.x * size[0] + i * 2500, p.y * size[1], p.z * size[2] + size[2] * .45)) * K.MM
        K._from_bm(bm, "rock")


def sandbags():
    """A low wall of sandbags to shoot from behind, 2.6 m wide and three high."""
    look("bag", bag_cloth)
    seed = 0
    for row in range(3):
        n = 6 - (row % 2) - (row == 2)
        for i in range(n):
            x = (i - (n - 1) / 2) * 425
            base = row * 88
            sandbag(x, random.Random(seed).uniform(-14, 14), 20 + seed, 455, 270, 112, lambda a, b, h=base: h, random.Random(seed + 50).uniform(-5, 5))
            seed += 1


SIZE = {"shelter": 2048, "flag": 1024}

if __name__ == "__main__":
    a = sys.argv[1:]
    draft = a[a.index("--draft") + 1] if "--draft" in a else None
    for what in [w for w in a if w in globals() and callable(globals()[w])]:
        K.reset()
        random.seed(1)
        globals()[what]()
        if draft:
            K.preview(draft + what, ("LQ",), (900, 900), 12)
            continue
        K.TONE[what] = 1.0
        os.makedirs(OUT, exist_ok=True)
        K.finish(what, os.path.abspath(OUT), SIZE.get(what, 2048))
        clean.clean(os.path.join(os.path.abspath(OUT), what + ".gltf"))
