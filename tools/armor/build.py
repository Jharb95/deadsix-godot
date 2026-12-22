"""
Builds the body armor and the armor plate that are sold on the walls.
  python3 tools/armor/build.py [vest] [plate] --out assets/armor
  --draft PREFIX   only a quick picture of the shape, no textures
Same kit as the guns (tools/guns/gunkit.py): millimetres, x = right, v = up. The front faces -u,
which is +Z in Godot, so a model hung on a wall looks out of it.
"""
import sys, os, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "guns"))
import bpy
import gunkit as K

K.MATS.update({
    # base colour, worn colour, roughness, metal, worn metal, bump
    "nylon": ((.082, .086, .060), (.17, .17, .13), .88, 0.0, 0.0, 0.9),
    "web": ((.060, .064, .046), (.15, .15, .11), .82, 0.0, 0.0, 0.7),
    "liner": ((.022, .023, .022), (.05, .05, .05), .95, 0.0, 0.0, 0.9),
    "ceramic": ((.030, .034, .040), (.16, .17, .18), .62, 0.0, 0.0, 0.7),
    "blue": ((.015, .13, .42), (.10, .25, .50), .55, 0.0, 0.0, 0.3),
    "label": ((.55, .56, .54), (.40, .40, .38), .70, 0.0, 0.0, 0.2),
})
K.TONE.update({"vest": 1.0, "plate": 1.0})


def slab(pts, u, t, mat, bevel=3.0):
    """A front-view outline (x, v) whose front is at -u, t thick."""
    return K.plate(pts, t, mat, bevel, x=-(u + t / 2), axis="u", res=2)


def rect(x0, x1, v0, v1, r=2.0):
    return [(x0, v0, r), (x1, v0, r), (x1, v1, r), (x0, v1, r)]


def text(s, x, v, size, u, mat):
    cu = bpy.data.curves.new("t", "FONT")
    cu.body, cu.size, cu.align_x, cu.align_y = s, size, "CENTER", "CENTER"
    cu.extrude = 0.25
    cu.resolution_u = 3
    ob = bpy.data.objects.new("t", cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob)
    from mathutils import Matrix
    me.transform(Matrix.Scale(K.MM, 4) @ Matrix(((1, 0, 0, x), (0, 0, -1, -u), (0, 1, 0, v), (0, 0, 0, 1))))
    return K._finish(me, mat)


def edge(pts, u, r, mat):
    """Bound edge that follows an outline."""
    o = K.fillet(pts, 6)
    return K.rod([(x, -u, v) for x, v in o], r, mat, res=2, smooth=False, cyclic=True)


def dice(obs, step=32.0):
    """Cut big flat faces into strips so they can be bent."""
    import bmesh
    from mathutils import Vector
    for ob in obs:
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        xs = [v.co.x for v in bm.verts]
        x = math.ceil(min(xs) / (step * K.MM)) * step * K.MM
        while x < max(xs):
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=Vector((x, 0, 0)),
                                   plane_no=Vector((1, 0, 0)), dist=1e-6)
            x += step * K.MM
        bm.to_mesh(ob.data)
        bm.free()


def bend(obs, radius):
    """Wrap around a chest: the sides curve back."""
    dice(obs)
    R = radius * K.MM
    for ob in obs:
        for v in ob.data.vertices:
            a = v.co.x / R
            d = R - v.co.y
            v.co.x = math.sin(a) * d
            v.co.y = R - math.cos(a) * d


SAPI = [(-125, 0, 26), (125, 0, 26), (125, 215, 26), (72, 305, 22), (-72, 305, 22), (-125, 215, 26)]


def grow(k):
    c = 150
    return [(x * (1 + k / 125), c + (v - c) * (1 + k / 152), r + k * 0.5) for x, v, r in SAPI]


def plate():
    slab(grow(0), 0, 23, "ceramic", 5.0)
    slab(grow(-9), 21.5, 3, "liner", 1.2)
    edge(grow(-4.5), 22.2, 1.5, "ceramic")
    slab(rect(-116, 116, 196, 214, 1), 23.0, 2.2, "blue", .6)
    slab(rect(-62, 62, 70, 142, 4), 23.0, 2.0, "label", .5)
    text("ARMOR PLATE", 0, 126, 15, 25.1, "liner")
    slab(rect(-54, 54, 113.5, 115, .2), 24.6, .7, "liner", .1)
    text("STRIKE FACE", 0, 100, 13, 25.1, "red")
    text("THIS SIDE OUT", 0, 82, 9.5, 25.1, "liner")
    for s in (-1, 1):                                   # corner bumpers
        slab([(s * 127, -2, 24), (s * 127, 46, 8), (s * 110, 46, 6), (s * 74, 16, 14), (s * 74, -2, 5)], -1, 27.5, "rubber", 3)
    bend(K.parts, 420)


def molle(x0, x1, v, u, pitch=38.0, h=25.0):
    """One row of webbing: a strap sewn down every pitch, bulging a little in between."""
    n = round((x1 - x0) / pitch)
    p = (x1 - x0) / n
    slab(rect(x0, x1, v, v + h, 1), u, 1.6, "web", .5)
    for i in range(n):
        a = x0 + i * p
        slab(rect(a + 2.2, a + p - 2.2, v + .4, v + h - .4, 1.5), u + .8, 2.6, "web", 1.2)
        for dv in (3.5, h - 3.5):                       # bar tacks
            slab(rect(a - .8, a + .8, v + dv - 2.5, v + dv + 2.5, 0), u + 1.2, 1.0, "liner", .3)


def buckle(x, v, u, w=30):
    slab(rect(x - w / 2, x + w / 2, v - 17, v + 17, 4), u, 6, "polymer", 1.6)
    slab(rect(x - w / 2 + 4, x + w / 2 - 4, v - 5, v + 3, 1.5), u + 5, 2.6, "polymer", .8)
    for s in (-1, 1):
        slab(rect(x + s * (w / 2) - 3, x + s * (w / 2) + 3, v - 9, v + 6, 2), u + 1, 6, "polymer", 1.2)


def pouch(x, w, v, h, u):
    slab(rect(x - w / 2, x + w / 2, v, v + h, 7), u, 27, "nylon", 6)
    slab(rect(x - w / 2 - 1.5, x + w / 2 + 1.5, v + h * .56, v + h + 5, 8), u + 3, 28, "nylon", 5)
    slab(rect(x - 12.5, x + 12.5, v + h * .34, v + h + 3, 1.5), u + 29.5, 3, "web", .8)
    slab(rect(x - 14, x + 14, v + h * .30, v + h * .44, 3), u + 29, 5.5, "polymer", 1.4)
    edge(rect(x - w / 2 - .5, x + w / 2 + .5, v + h * .56 + 1, v + h + 4, 8), u + 29.5, 1.3, "web")


def vest():
    # back panel first, seen through the neck and past the sides
    back = [(-150, -12, 24), (150, -12, 24), (150, 225, 34), (98, 345, 26), (-98, 345, 26), (-150, 225, 34)]
    slab(back, -96, 18, "nylon", 7)
    edge(back, -80, 2.2, "web")
    slab([(x * .93, v * .97 + 5, r) for x, v, r in back], -78.5, 5, "liner", 2)
    K.rod([(-38, 90, 338), (-34, 84, 372), (0, 80, 384), (34, 84, 372), (38, 90, 338)], 7, "web", res=3)
    # cummerbund wrapping round the sides
    for s in (-1, 1):
        for v in (20, 66, 112):
            K.box(-18, 100, v, v + 38, 7, "nylon", 2.6, x=s * 150)
            K.box(-14, 96, v + 7, v + 31, 4, "web", 1.2, x=s * 154.5)
    # front panel
    front = grow(17)
    slab(front, 0, 30, "nylon", 11)
    edge(front, 15, 3.0, "web")
    slab([(x * .90, 150 + (v - 150) * .92, r) for x, v, r in front], 27, 5, "nylon", 2.4)
    for v in (212, 172, 132):
        molle(-114, 114, v, 31.5)
    # chest panel for a name tape
    slab(rect(-58, 58, 246, 290, 4), 31.5, 3.0, "liner", 1)
    slab(rect(-46, 46, 255, 281, 3), 34, 1.8, "blue", .6)
    text("ARMOR", 0, 268, 17, 35.9, "label")
    # magazine pouches
    for x in (-80, 0, 80):
        pouch(x, 72, 2, 118, 31)
    # shoulder straps, padded, up and over to the back
    from mathutils import Vector
    for s in (-1, 1):
        x = s * 70
        P = [(-27, 262), (-31, 300), (-26, 345), (0, 382), (40, 396), (76, 380), (90, 338), (92, 300)]
        for w, t, dx, mat in ((56, 13, 0, "nylon"), (30, 4, 8.5, "web")):
            secs = []
            for i, (u, v) in enumerate(P):
                a, b = Vector(P[max(i - 1, 0)]), Vector(P[min(i + 1, len(P) - 1)])
                d = (b - a).normalized()
                n = Vector((-d.y, d.x))                # outwards
                c = Vector((u, v)) + n * dx
                secs.append((c.x, c.y, math.degrees(math.atan2(n.y, n.x)), w, t, 6, x))
            K.loft(K.smooth_secs(secs, 4), mat, 20, 1.5)
        buckle(x, 283, 40, 38)
    for v in (39, 85, 131):                            # pull tabs where the cummerbund meets the front
        for s in (-1, 1):
            slab(rect(s * 141 - 12, s * 141 + 12, v - 14, v + 14, 3), 12, 6, "web", 1.6)
    fronts = [o for o in K.parts if max(v.co.y for v in o.data.vertices) < 0.012 and o.data.vertices]
    bend(fronts, 520)


ITEMS = {"vest": vest, "plate": plate}

if __name__ == "__main__":
    a = sys.argv[1:]

    def opt(k, d=None):
        return a[a.index(k) + 1] if k in a else d
    for n in [x for x in a if x in ITEMS] or list(ITEMS):
        K.reset()
        ITEMS[n]()
        if opt("--draft"):
            K.preview(opt("--draft") + n, ("B", "RQ"), size=(700, 700), samples=8, focus=(40, 180, 500))
        else:
            K.finish(n, os.path.abspath(opt("--out", "assets/armor")), int(opt("--tex", 1024)))
