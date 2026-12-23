"""
Builds the Temper Press, the machine that upgrades your gun.
  python3 tools/press/build.py --out assets/press        (about 3 minutes, needs: pip install bpy)
  --draft PREFIX   only a quick picture of the shape, no textures
Same kit as the guns (tools/guns/gunkit.py): millimetres, x = right, v = up. The front faces -u,
which is +Z in Godot. The floor is at v = 0.

Copied from a real 20-ton workshop press: two channel-iron posts with a row of pin holes, a bolted
double beam on top, a bed resting on pins, a cylinder with a pressure gauge on the front and a return
spring on either side, a hand pump with a yellow handle, and feet with diagonal braces. Changed for the
game: it's wide enough for a rifle to lie across, and the bed is a firebrick hearth with a copper
heating coil in it.
Moving parts: Ram (goes down), Spring (stretches with it), Needle (turns on the gauge), Lever.
"""
import sys, os, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "guns"))
import bpy
import gunkit as K
import realmat

IN = 600            # inside of each post, from the middle
POST = 96           # how wide a post is
TOP = 1880
BED = 800           # top of the bed beams
HEARTH = 872        # where the gun lies
GAUGE = (0, -190, 1500)


# ------------------------------------------------------------------ surfaces, at the size of a machine
def surface(name, base, worn, rough, metal, wear=1.0, rust=0.5, soot=0.0):
    """Paint (or bare metal) that is chipped to steel on the corners, with rust and dirt where parts meet."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = realmat.Nodes(m)
    crease = n.ramp(n.ao(0.070, 14), 0.86, 0.40)
    blotch = n.noise(5, 6, 0.62, warp=0.6)
    fine = n.noise(90, 5, 0.65)
    d = n.node("ShaderNodeVectorMath", operation="DOT_PRODUCT")
    n.put(d.inputs[0], n.bevel(0.0045, 8))
    n.put(d.inputs[1], n.geo.outputs["Normal"])
    edge = n.mul(n.ramp(n.inv(d.outputs["Value"]), 0.004, 0.07), n.ramp(n.ao(0.02, 8), 0.70, 0.94))
    chips = n.mul(edge, n.ramp(n.noise(24, 5, 0.7), 0.40, 0.58), wear)
    dings = n.mul(n.ramp(n.noise(38, 6, 0.72, loc=(3, 1, 2)), 0.655, 0.69), wear)
    bare = n.m("MAXIMUM", chips, dings, clamp=True)
    scr = n.mul(n.scratches(60, 7, 0.008, 0.55), 0.7 * wear)
    # rust creeps out from the chips and sits in the corners, with streaks running down
    streak = n.noise(26, 4, 0.6, scale=(1, 1, 0.07))
    r_ = n.mul(n.m("MAXIMUM", n.mul(crease, n.ramp(n.noise(18, 6, 0.75), 0.46, 0.62)),
                   n.mul(n.ramp(streak, 0.60, 0.74), n.ramp(blotch, 0.44, 0.62), 0.6)), rust)
    col = n.mix(n.ramp(blotch, 0.28, 0.72), tuple(c * 0.72 for c in base), tuple(c * 1.22 for c in base))
    col = n.mix(n.mul(fine, 0.25), col, tuple(c * 1.35 for c in base))
    col = n.mix(n.mul(scr, 0.5), col, worn)
    col = n.mix(bare, col, worn)
    col = n.mix(r_, col, n.mix(fine, (.060, .020, .009), (.19, .062, .022)))
    grime = n.mul(crease, n.ramp(n.noise(14, 5, 0.7), 0.25, 0.62))
    col = n.mix(n.mul(grime, 0.75), col, (.012, .010, .009))
    if soot:
        # burnt black above the hearth
        z = n.ramp(n.m("ABSOLUTE", n.m("SUBTRACT", n.xyz[2], 0.93)), 0.42, 0.05)
        x = n.ramp(n.m("ABSOLUTE", n.xyz[0]), 0.72, 0.40)
        col = n.mix(n.mul(z, x, n.ramp(blotch, 0.2, 0.6), soot), col, (.010, .009, .0085))
    rg = n.add(rough, n.mul(n.m("SUBTRACT", blotch, 0.5), 0.25), n.mul(r_, 0.35), n.mul(grime, 0.25), n.mul(bare, 0.30 - rough))
    mt = n.m("SUBTRACT", n.add(metal, n.mul(bare, 1.0 - metal)), n.add(r_, n.mul(grime, 0.6)), clamp=True)
    nm = n.bevel(0.0025, 8)
    nm = n.bump(fine, 0.00035, nm)
    nm = n.bump(n.inv(bare), 0.0006 if metal < 0.5 else 0.0001, nm)
    nm = n.bump(blotch, 0.004, nm, 0.4)
    orm = n.node("ShaderNodeCombineColor")
    n.put(orm.inputs[0], n.ao(0.12, 14)); n.put(orm.inputs[1], n.m("MAXIMUM", rg, 0.16, clamp=True)); n.put(orm.inputs[2], mt)
    n.put(n.node("ShaderNodeEmission", name="E_col").inputs[0], col)
    n.put(n.node("ShaderNodeEmission", name="E_orm").inputs[0], orm.outputs[0])
    bs = n.node("ShaderNodeBsdfPrincipled", name="E_nrm")
    for k, v in (("Base Color", col), ("Roughness", rg), ("Metallic", mt), ("Normal", nm)):
        n.put(bs.inputs[k], v)
    n.nt.links.new(bs.outputs[0], n.node("ShaderNodeOutputMaterial", name="Out").inputs[0])
    n.node("ShaderNodeTexImage", name="BakeTo")


def surfaces():
    steel = (.46, .45, .435)
    surface("paint", (.050, .066, .062), steel, .46, 0.0, soot=0.75)
    surface("paint2", (.036, .040, .042), steel, .50, 0.0, wear=0.8)
    surface("yellow", (.60, .33, .020), steel, .42, 0.0)
    surface("plain", (.24, .235, .23), (.55, .54, .52), .40, 1.0, rust=0.55)
    surface("chrome", (.56, .56, .57), (.70, .70, .70), .18, 1.0, wear=0.3, rust=0.1)
    surface("spring", (.13, .12, .11), (.50, .48, .45), .38, 1.0, rust=0.5)
    surface("coil", (.55, .22, .10), (.78, .42, .26), .34, 1.0, wear=0.4, rust=0.0)
    surface("brick", (.42, .30, .20), (.55, .43, .31), .92, 0.0, wear=0.8, rust=0.15, soot=0.6)
    surface("hose", (.014, .014, .015), (.05, .05, .05), .62, 0.0, wear=0.2, rust=0.0)
    surface("face", (.70, .69, .62), (.70, .69, .62), .50, 0.0, wear=0.0, rust=0.12)
    surface("ink", (.010, .010, .010), (.010, .010, .010), .60, 0.0, wear=0.0, rust=0.0)
    surface("red", (.42, .020, .012), (.42, .020, .012), .50, 0.0, wear=0.0, rust=0.0)


# ------------------------------------------------------------------ pieces
def bolt(x, v, u, r=15):
    """A hex bolt and washer on a face that looks towards you."""
    K.cyl(u - 3, u + 2, r * 1.45, "plain", (x, 0, v), "u", 0.8, 24)
    K.plate([(x + r * math.cos(a), v + r * math.sin(a)) for a in (math.pi / 6 + i * math.pi / 3 for i in range(6))],
            11, "plain", 1.5, x=u - 8, axis="u", res=1)
    K.cyl(u - 17, u - 12, r * .5, "plain", (x, 0, v), "u", 1, 12)


def text(s, x, v, size, u, mat, deep=1.5):
    cu = bpy.data.curves.new("t", "FONT")
    cu.font = bpy.data.fonts.load("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", check_existing=True)
    cu.body, cu.size, cu.align_x, cu.align_y = s, size, "CENTER", "CENTER"
    cu.extrude, cu.resolution_u, cu.space_character = deep, 3, 1.12
    ob = bpy.data.objects.new("t", cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob)
    from mathutils import Matrix
    me.transform(Matrix.Scale(K.MM, 4) @ Matrix(((1, 0, 0, x), (0, 0, -1, u), (0, 1, 0, v), (0, 0, 0, 1))))
    return K._finish(me, mat)


def beam(x0, x1, v0, v1, u, mat, face):
    """Channel iron lying flat: a web with a lip along both edges. face: which way the lips point."""
    K.plate([(x0, v0), (x1, v0), (x1, v1), (x0, v1)], 10, mat, 2, x=u, axis="u")
    for v in (v0 + 5, v1 - 5):
        K.plate([(x0, v - 5), (x1, v - 5), (x1, v + 5), (x0, v + 5)], 46, mat, 2, x=u + face * 23, axis="u")


def frame():
    for s in (-1, 1):
        x = s * (IN + POST / 2)
        # a post: channel iron with the open side out, and pin holes every 114 mm like the real one
        holes = [K.circle(x, v, 15, 16) for v in range(240, 1640, 114)]
        for u in (-75, 75):
            K.plate([(x - POST / 2, 60), (x + POST / 2, 60), (x + POST / 2, TOP - 20), (x - POST / 2, TOP - 20)], 10, "paint", 2, holes, x=u, axis="u")
        K.box(-80, 80, 60, TOP - 20, 10, "paint", 2, x=x - s * (POST / 2 - 5))
        # foot: angle iron on the floor, and a brace from it up to the post
        K.box(-330, 250, 0, 12, 110, "paint2", 3, x=x)
        K.box(-330, 250, 0, 70, 12, "paint2", 3, x=x + s * 49)
        K.plate([(-300, 14), (-262, 14), (-70, 330), (-70, 390)], 10, "paint2", 2, x=x + s * 30)
        for u in (-285, 205):
            K.cyl(12, 24, 15, "plain", (x - s * 12, u, 0), "v", 2, 6)
        K.box(-86, 86, 40, 62, POST + 6, "paint", 2, x=x)
        for v in (TOP - 130, TOP - 50):
            for d in (-26, 26):
                bolt(x + d, v, -118)
    # top beams, one in front and one behind the posts
    for u, f in ((-100, -1), (100, 1)):
        beam(-IN - POST - 14, IN + POST + 14, TOP - 170, TOP, u - f * 5 + f * 5, "paint", f * 0.3)
    K.box(-96, 96, TOP - 6, TOP + 6, (IN + POST) * 2 + 10, "paint", 2)
    # low tie bar at the back
    K.plate([(-IN - 10, 150), (IN + 10, 150), (IN + 10, 230), (-IN - 10, 230)], 12, "paint2", 2, x=86, axis="u")
    # name plate
    K.plate([(-205, TOP - 138, 10), (205, TOP - 138, 10), (205, TOP - 32, 10), (-205, TOP - 32, 10)], 6, "yellow", 1.5, x=-118, axis="u")
    text("TEMPER", 0, TOP - 73, 62, -121, "ink")
    text("PRESS  20 TON", 0, TOP - 117, 26, -121, "ink")
    for x in (-188, 188):
        K.cyl(-125, -118, 7, "plain", (x, 0, TOP - 85), "u", 1.5, 12)


def bed():
    for u, f in ((-100, -1), (100, 1)):
        beam(-IN - POST - 40, IN + POST + 40, BED - 150, BED, u, "paint", f * 0.3)
    for s in (-1, 1):
        for d in (-24, 24):
            # the pins it rests on
            K.cyl(-150, 150, 14, "plain", (s * (IN + POST / 2) + d * 0, 0, BED - 172), "u", 3, 20) if d > 0 else None
        K.cyl(-162, -150, 22, "plain", (s * (IN + POST / 2), 0, BED - 172), "u", 3, 20)
        K.box(-96, 96, BED - 90, BED - 80, 12, "paint", 2, x=s * 330)
    # hearth: a steel tray with firebricks, and the coil in a channel down the middle
    K.box(-150, 150, BED, BED + 12, 1130, "plain", 2)
    for u in (-146, 146):
        K.box(u - 5, u + 5, BED, BED + 62, 1130, "plain", 2)
    for s in (-1, 1):
        K.box(-150, 150, BED, BED + 62, 10, "plain", 2, x=s * 561)
    n = 5
    w = 1104 / n
    for i in range(n):
        x = -552 + (i + .5) * w
        for u0, u1 in ((-138, -52), (52, 138)):
            K.box(u0 + 1, u1 - 1, BED + 12, HEARTH - 2, w - 5, "brick", 4, x=x)
        K.box(-52, 52, BED + 12, BED + 30, w - 4, "brick", 3, x=x)
    # copper tube, back and forth along the channel, then down to the pump side
    pts = []
    for i in range(29):
        pts.append((-520 + i * 1040 / 28, (-34 if i % 2 else 34), BED + 46))
    K.rod(pts, 8.5, "coil", res=3)
    K.rod([(520, 34, BED + 46), (548, 34, BED + 46), (556, 60, BED + 70), (575, 170, BED + 66), (610, 175, BED - 60), (640, 150, BED - 260), (650, 90, BED - 320)], 8.5, "coil")
    # rests that hold the gun over it
    for s in (-1, 1):
        K.plate([(-60, BED + 30, 2), (60, BED + 30, 2), (60, HEARTH + 14, 5), (34, HEARTH + 14, 5), (14, HEARTH - 6, 6), (-14, HEARTH - 6, 6), (-34, HEARTH + 14, 5), (-60, HEARTH + 14, 5)],
                26, "plain", 2.5, x=s * 250)


def cylinder():
    K.box(-88, 88, TOP - 186, TOP - 164, 250, "paint", 3)
    K.cyl(1330, TOP - 180, 62, "paint2", (0, 0, 0), "v", 6, 40)
    for v in (1330, 1400, 1650):
        K.cyl(v, v + 26, 69, "plain", (0, 0, 0), "v", 4, 40)
    # gauge on the front
    x, u, v = GAUGE
    K.cyl(u + 40, -55, 14, "plain", (x, 0, v), "u", 2, 16)
    K.cyl(u, u + 44, 66, "ink", (x, 0, v), "u", 5, 40)
    K.tube(u - 9, u + 6, 70, 59, "chrome", (x, 0, v), "u", 3, 40)
    K.cyl(u - 2, u + 1, 60, "face", (x, 0, v), "u", 0.2, 40)
    for i in range(11):
        a = math.radians(225 - i * 27)
        r0, r1 = (42, 55) if i % 2 == 0 else (48, 55)
        c, s = math.cos(a), math.sin(a)
        w = 1.8 if i % 2 == 0 else 1.0
        K.plate([(x + c * r0 - s * w, v + s * r0 + c * w), (x + c * r1 - s * w, v + s * r1 + c * w),
                 (x + c * r1 + s * w, v + s * r1 - c * w), (x + c * r0 + s * w, v + s * r0 - c * w)], 1.2, "red" if i > 7 else "ink", 0.1, x=u - 2.6, axis="u", res=1)
    text("TONS", x, v - 30, 13, u - 2.4, "ink", 0.4)
    # spring hooks
    for s in (-1, 1):
        K.cyl(TOP - 215, TOP - 164, 9, "plain", (s * 118, 0, 0), "v", 2, 12)


def coilspring(x, v0, v1, turns=22, r=19, wire=4.2):
    pts = [(x, 0, v1 + 22), (x, 0, v1 + 6)]
    k = 10
    for i in range(turns * k + 1):
        a = 2 * math.pi * i / k
        pts.append((x + r * math.cos(a), r * math.sin(a), v1 - (v1 - v0) * i / (turns * k)))
    pts += [(x, 0, v0 - 6), (x, 0, v0 - 22)]
    K.rod(pts, wire, "spring", res=2)


def ram():
    K.cyl(1215, 1420, 40, "chrome", (0, 0, 0), "v", 3, 36)
    K.cyl(1196, 1232, 60, "plain", (0, 0, 0), "v", 4, 36)
    # the bar the springs pull on
    K.box(-22, 22, 1236, 1252, 280, "plain", 3)
    # wide shoe that comes down on the gun
    K.box(-70, 70, 1150, 1198, 620, "plain", 6)
    K.box(-60, 60, 1132, 1152, 590, "chrome", 5)
    for s in (-1, 1):
        K.plate([(s * 60, 1198), (s * 230, 1198), (s * 60, 1228)], 16, "plain", 2, x=0, axis="u")
        for d in (110, 270):
            bolt(s * d, 1174, -70, 10)


def pump():
    x = IN + POST + 76
    K.box(-70, 70, 1000, 1330, 130, "paint2", 10, x=x)
    K.box(-60, 60, 1330, 1352, 110, "paint2", 5, x=x)
    K.cyl(1352, 1372, 16, "plain", (x + 25, 30, 0), "v", 3, 6)
    K.box(-50, 50, 1080, 1250, 30, "paint", 4, x=x - 72)
    K.cyl(940, 1010, 26, "plain", (x, -30, 0), "v", 4, 24)
    K.cyl(-104, -68, 24, "red", (x, 0, 1270), "u", 5, 24)            # release valve
    for s in (0, 1, 2):
        K.box(-73, -69, 1120 + s * 26, 1130 + s * 26, 80, "ink", 1, x=x)
    # hoses to the cylinder
    K.rod([(x, 20, 1352), (x, 20, 1440), (x - 60, 0, 1560), (x - 200, -130, 1560), (330, -150, 1440), (180, -60, 1420), (60, -20, 1413)], 11, "hose")
    K.rod([(x, -20, 1352), (x + 10, -20, 1500), (x - 60, -20, 1640), (x - 240, -135, 1650), (330, -140, 1610), (170, -40, 1663), (60, 0, 1663)], 9, "hose")


def lever():
    x = IN + POST + 76
    K.cyl(-20, 20, 20, "plain", (x, -30, 960), "x", 3, 24)
    K.rod([(x, -30, 960), (x, -120, 985), (x, -420, 1075)], 13, "yellow", res=4, smooth=False)
    K.rod([(x, -330, 1048), (x, -430, 1078)], 18, "hose", res=4, smooth=False)


def press():
    surfaces()
    K.set_part("Body")
    frame(); bed(); cylinder(); pump()
    K.set_part("Ram")
    ram()
    K.set_part("Spring")
    for s in (-1, 1):
        coilspring(s * 118, 1262, TOP - 224)
    K.set_part("Needle")
    x, u, v = GAUGE
    K.plate([(x - 3.2, v - 14), (x + 3.2, v - 14), (x + 0.8, v + 50), (x - 0.8, v + 50)], 1.6, "red", 0.2, x=u - 5, axis="u", res=1)
    K.cyl(u - 8, u - 3, 6, "plain", (x, 0, v), "u", 1, 16)
    K.set_part("Lever")
    lever()
    K.empty("Hearth", 0, 0, HEARTH)
    K.empty("Gauge", *GAUGE)
    K.empty("LeverPivot", IN + POST + 76, -30, 960)
    K.empty("SpringTop", 0, 0, TOP - 202)


if __name__ == "__main__":
    a = sys.argv[1:]
    K.reset()
    press()
    if "--draft" in a:
        K.preview(a[a.index("--draft") + 1], ("L", "RQ"), (900, 900), 12)
    else:
        K.finish("press", os.path.abspath(a[a.index("--out") + 1]), 2048)
