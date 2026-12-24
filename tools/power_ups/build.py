"""
Builds the five power-ups zombies drop: ammo (Max Ammo), double (Double Points), skull (Instant
Kill), nuke and perk (a free perk, from the boss). Shape only: the gold comes from assets/power_ups/gold.gdshader, and the shading in
the corners is saved in the vertex colours.
  pip install bpy scikit-image fonttools brotli
  python3 tools/power_ups/build.py [ammo] [double] [skull] [nuke] [perk]     --draft DIR for pictures
Blender's axes: z = up, the front faces -y (+Z in Godot). Every model is about 0.5 m across.
"""
import math, os, sys, tempfile
import bpy
import numpy as np

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = os.path.join(ROOT, "assets", "power_ups")
PI = math.pi


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def finish(ob, bevel=0.0, segments=3, smooth=40):
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    if bevel:
        m = ob.modifiers.new("b", "BEVEL")
        m.width, m.segments, m.limit_method, m.angle_limit = bevel, segments, "ANGLE", math.radians(35)
    ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    for mod in list(ob.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(smooth))
    ob.select_set(False)
    return ob


def mesh(verts, faces, **kw):
    me = bpy.data.meshes.new("m")
    me.from_pydata([tuple(map(float, v)) for v in verts], [], [tuple(map(int, f)) for f in faces])
    ob = bpy.data.objects.new("m", me)
    bpy.context.scene.collection.objects.link(ob)
    return finish(ob, **kw)


def box(at, size, bevel=0.006, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=at, rotation=rot)
    ob = bpy.context.object
    ob.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(ob, bevel=bevel)


def lathe(profile, at=(0, 0, 0), rot=(0, 0, 0), n=48, smooth=40):
    """Spins [(radius, height)] around z."""
    verts, faces = [], []
    for r, z in profile:
        verts += [(max(r, 1e-4) * math.cos(2 * PI * i / n), max(r, 1e-4) * math.sin(2 * PI * i / n), z) for i in range(n)]
    for k in range(len(profile) - 1):
        faces += [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for i in range(n)]
    faces += [tuple(range(n)), tuple(range((len(profile) - 1) * n, len(profile) * n))]
    ob = mesh(verts, faces, smooth=smooth)
    ob.location, ob.rotation_euler = at, rot
    return ob


def tube(points, radius, bevel_res=4):
    cu = bpy.data.curves.new("c", "CURVE")
    cu.dimensions, cu.bevel_depth, cu.bevel_resolution, cu.use_fill_caps = "3D", radius, bevel_res, True
    sp = cu.splines.new("POLY")
    sp.points.add(len(points) - 1)
    for p, q in zip(sp.points, points):
        p.co = (*q, 1)
    ob = bpy.data.objects.new("c", cu)
    bpy.context.scene.collection.objects.link(ob)
    return as_mesh(ob)


def as_mesh(ob, **kw):
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.convert(target="MESH")
    return finish(bpy.context.object, **kw)


# ---------------------------------------------------------------- Max Ammo: an open ammo can, full of rounds
def ammo():
    w, d, h, wall = .46, .26, .27, .014
    z0 = -.22
    box((0, 0, z0 + .012), (w - .02, d - .02, .024))
    for s in (-1, 1):
        box((0, s * (d - wall) / 2, z0 + h / 2), (w, wall, h), .005)
        box((s * (w - wall) / 2, 0, z0 + h / 2), (wall, d - wall, h), .005)
        # raised frame and ribs pressed into the long sides
        y = s * (d / 2 + .003)
        for zz in (.035, h - .055):
            box((0, y, z0 + zz), (w - .05, .014, .018), .005)
        for x in (-.19, -.065, .065, .19):
            box((x, y, z0 + h / 2 - .01), (.018, .014, h - .08), .005)
        # carry handles on the ends
        x = s * (w / 2)
        for y in (-.055, .055):
            box((x + s * .008, y, z0 + .185), (.016, .026, .04), .004)
        tube([(x + s * .012, -.055, z0 + .185), (x + s * .042, -.05, z0 + .17), (x + s * .046, 0, z0 + .165),
              (x + s * .042, .05, z0 + .17), (x + s * .012, .055, z0 + .185)], .0085)
        # rolled rim
        box((0, s * (d / 2 + .002), z0 + h), (w + .03, .024, .026), .009)
        box((s * (w / 2 + .002), 0, z0 + h), (.024, d + .02, .026), .009)
    # the rounds, standing point up
    case = [(0, 0), (.026, 0), (.028, .004), (.028, .20), (.0275, .235), (.0195, .262), (.0195, .285),
            (.0185, .287), (.0182, .31), (.0165, .335), (.012, .362), (.006, .380), (0, .386)]
    rng = np.random.default_rng(3)
    for j, y in enumerate((-.076, 0, .076)):
        for i in range(6):
            x = -.17 + i * .068
            lathe(case, (x, y, z0 + .085 + rng.uniform(-.006, .012)), (rng.uniform(-.03, .03), rng.uniform(-.03, .03), 0), 20)


# ---------------------------------------------------------------- Double Points: a fat 2X
def double():
    from fontTools.ttLib import TTFont
    f = TTFont(os.path.join(ROOT, "assets", "fonts", "Oswald-Bold.woff2"))
    f.flavor = None
    path = os.path.join(tempfile.mkdtemp(), "f.ttf")
    f.save(path)
    font = bpy.data.fonts.load(path)
    for ch, x, size in (("2", -.128, .60), ("X", .135, .60)):
        cu = bpy.data.curves.new("t", "FONT")
        cu.body, cu.size, cu.align_x, cu.align_y, cu.font = ch, size, "CENTER", "CENTER", font
        cu.offset, cu.extrude, cu.bevel_depth, cu.bevel_resolution, cu.resolution_u = .006, .052, .016, 4, 12
        ob = bpy.data.objects.new("t", cu)
        bpy.context.scene.collection.objects.link(ob)
        ob.location, ob.rotation_euler = (x, 0, 0), (PI / 2, 0, 0)
        as_mesh(ob, smooth=50)


# ---------------------------------------------------------------- Instant Kill: a skull
def smin(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def skull():
    from skimage.measure import marching_cubes
    # x = right, y = back, z = up; about 1 unit tall, made half as big at the end
    lo, hi, step = np.array([-.52, -.62, -.62]), np.array([.52, .66, .56]), .0095
    ax = [np.arange(lo[i], hi[i], step) for i in range(3)]
    X, Y, Z = np.meshgrid(*ax, indexing="ij")
    A = np.abs(X)                      # both halves are the same

    def ell(c, r):
        p = [(A - c[0]) / r[0], (Y - c[1]) / r[1], (Z - c[2]) / r[2]]
        k0 = np.sqrt(sum(q * q for q in p))
        k1 = np.sqrt(sum((q / s) ** 2 for q, s in zip(p, r))) + 1e-6
        return k0 * (k0 - 1) / k1

    def cap(a, b, ra, rb=None):
        rb = ra if rb is None else rb
        a, b = np.array(a, float), np.array(b, float)
        ab = b - a
        t = np.clip(((A - a[0]) * ab[0] + (Y - a[1]) * ab[1] + (Z - a[2]) * ab[2]) / ab.dot(ab), 0, 1)
        return np.sqrt((A - a[0] - t * ab[0]) ** 2 + (Y - a[1] - t * ab[1]) ** 2 + (Z - a[2] - t * ab[2]) ** 2) - (ra + (rb - ra) * t)

    # braincase
    s = ell((0, .085, .15), (.345, .405, .335))
    s = smin(s, ell((0, -.16, .17), (.29, .25, .25)), .10)                 # forehead
    s = smax(s, -ell((.47, -.13, .06), (.13, .24, .22)), .06)               # hollow temples
    # face
    s = smin(s, cap((.05, -.375, .045), (.235, -.315, .055), .050, .042), .05)      # brow
    s = smin(s, cap((.255, -.30, .05), (.285, -.27, -.13), .038, .045), .04)        # outer edge of the eye
    s = smin(s, cap((.13, -.36, -.17), (.285, -.27, -.15), .050, .052), .05)        # cheekbone
    s = smin(s, cap((.30, -.24, -.14), (.335, .06, -.10), .034, .026), .03)         # and its arch, to the ear
    s = smin(s, ell((0, -.27, -.20), (.185, .17, .17)), .06)                # upper jaw
    s = smin(s, cap((0, -.395, .03), (0, -.435, -.055), .036, .026), .04)     # bridge of the nose
    s = smin(s, ell((.27, .10, -.15), (.055, .08, .11)), .05)               # bone behind the ear
    s = smin(s, ell((0, -.10, -.10), (.215, .24, .20)), .05)                # what's behind the face
    # holes
    eye = ell((.145, -.42, -.055), (.100, .21, .090))
    s = smax(s, -eye, .022)
    nose = smin(ell((.030, -.43, -.185), (.034, .12, .040)), ell((.012, -.43, -.125), (.022, .12, .055)), .015)
    s = smax(s, -nose, .010)
    s = smax(s, -ell((.215, -.33, -.255), (.055, .09, .055)), .04)          # hollow under the cheek
    # lower jaw
    j = cap((.0, -.385, -.515), (.10, -.37, -.505), .055, .055)
    j = smin(j, cap((.10, -.37, -.505), (.265, -.06, -.40), .052, .046), .05)
    j = smin(j, cap((.265, -.06, -.40), (.295, -.01, -.13), .050, .034), .05)
    j = smin(j, cap((.0, -.385, -.435), (.13, -.335, -.43), .036, .034), .04)
    j = smin(j, cap((.13, -.335, -.43), (.20, -.18, -.40), .034, .034), .04)
    s = np.minimum(s, j)
    # teeth: along the curve of the jaw
    ang = np.array([.105, .33, .56, .80, 1.04])
    for k, a in enumerate(ang):
        x, y = .185 * math.sin(a), -.205 - .225 * math.cos(a)
        wide = (.027, .024, .026, .027, .028)[k]
        for top, bot, r in ((-.325, -.362, wide), (-.435, -.395, wide * .92)):
            s = smin(s, cap((x, y + .012, top), (x, y, bot), r * .92, r * .80), .008)
    v, f, _, _ = marching_cubes(s, 0, spacing=(step,) * 3)
    v = (v + lo) * .50
    ob = mesh(v, f[:, ::-1], smooth=180)
    m = ob.modifiers.new("s", "SMOOTH")
    m.factor, m.iterations = .5, 2
    m = ob.modifiers.new("d", "DECIMATE")
    m.ratio = min(1.0, 26000 / len(f))
    finish(ob, smooth=180)


# ---------------------------------------------------------------- Nuke: a fat bomb with a boxed tail
def nuke():
    lie = (0, PI / 2, 0)               # lies along x, nose to the left
    prof = [(0, -.27), (.035, -.268), (.075, -.255), (.112, -.228), (.138, -.19), (.153, -.145), (.158, -.095),
            (.158, -.092), (.163, -.090), (.163, -.072), (.158, -.070), (.156, -.03), (.146, .03), (.128, .09), (.104, .145), (.08, .19), (.066, .22), (.066, .27), (0, .27)]
    lathe(prof, (0, 0, 0), lie, 64)
    lathe([(0, 0), (.022, 0), (.024, .012), (.024, .03), (0, .03)], (-.288, 0, 0), lie, 24)    # fuse in the nose
    lathe([(.147, 0), (.1515, .002), (.1515, .012), (.145, .014)], (.0, 0, 0), lie, 64)
    c, r = .235, .145                  # the tail: fins with a square box around them
    for a in range(4):
        t = a * PI / 2 + PI / 4
        L = r * 1.34
        box((c - .005, math.cos(t) * L / 2, math.sin(t) * L / 2), (.13, L, .010), .003, (t, 0, 0))
        q = a * PI / 2
        box((c + .02, math.cos(q) * r, math.sin(q) * r), (.10, .012, 2 * r + .012), .004, (q, 0, 0))
    for x, n in ((-.081, 12), (.09, 10)):                                                    # rivets
        rad = .164 if x < 0 else .129
        for i in range(n):
            t = 2 * PI * i / n
            bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=6, radius=.0075, location=(x, math.cos(t) * rad, math.sin(t) * rad))
            finish(bpy.context.object)
    # the radiation sign, standing proud of both sides
    for side in (-1, 1):
        verts, faces = [], []

        def shape(pts):
            at = len(verts)
            for depth in (.176, .10):
                verts.extend([(x - .012, side * depth, z) for x, z in pts])
            n = len(pts)
            faces.append(tuple(range(at, at + n)))
            faces.append(tuple(range(at + n, at + 2 * n)))
            faces.extend([(at + i, at + (i + 1) % n, at + n + (i + 1) % n, at + n + i) for i in range(n)])
        shape([(.017 * math.cos(2 * PI * i / 24), .017 * math.sin(2 * PI * i / 24)) for i in range(24)])
        for b in range(3):
            mid = PI / 2 + b * 2 * PI / 3
            arc = [mid - PI / 6 + PI / 3 * i / 10 for i in range(11)]
            shape([(.029 * math.cos(t), .029 * math.sin(t)) for t in arc] + [(.085 * math.cos(t), .085 * math.sin(t)) for t in reversed(arc)])
        mesh(verts, faces, bevel=.0025, segments=2)


# ---------------------------------------------------------------- Free perk (the boss drops it): a combat injector
def perk():
    lean = (0, math.radians(32), 0)
    lathe([(0, -.215), (.044, -.215), (.054, -.205), (.057, -.125), (.066, -.118), (.066, -.098), (.060, -.092), (.060, .130), (.056, .136), (0, .136)], rot=lean)
    lathe([(0, .118), (.064, .118), (.074, .126), (.074, .205), (.068, .222), (.050, .228), (0, .228)], rot=lean)
    lathe([(0, -.30), (.006, -.292), (.008, -.21), (0, -.20)], rot=lean, n=20)
    for h in (-.055, .090):
        lathe([(.058, h - .009), (.065, h - .007), (.065, h + .007), (.058, h + .009)], rot=lean)
    import mathutils
    R = mathutils.Euler(lean).to_matrix()
    for i in range(18):                       # ribs on both ends, so it reads as something you grip
        a = 2 * PI * i / 18
        for r, z, h in ((.0735, .168, .062), (.0555, -.168, .064)):
            box(R @ mathutils.Vector((r * math.cos(a), r * math.sin(a), z)), (.009, .008, h), .002, (R @ mathutils.Matrix.Rotation(a, 3, "Z")).to_euler())
    w, h = .014, .040                         # a cross, standing proud of the sleeve
    ring = [(-w, -h), (w, -h), (w, -w), (h, -w), (h, w), (w, w), (w, h), (-w, h), (-w, w), (-h, w), (-h, -w), (-w, -w)]
    for side in (-1, 1):
        verts = [R @ mathutils.Vector((x, side * d, z + .018)) for d in (.076, .040) for x, z in ring]
        mesh(verts, [tuple(range(12)), tuple(range(12, 24))] + [(i, (i + 1) % 12, 12 + (i + 1) % 12, 12 + i) for i in range(12)], bevel=.002, segments=2)


# ---------------------------------------------------------------- put together, shade the corners, save
def join(name):
    obs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(obs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.object
    ob.name = name
    co = np.array([v.co for v in ob.data.vertices])
    mid = (co.min(0) + co.max(0)) / 2
    for v in ob.data.vertices:
        v.co = v.co - type(v.co)(mid)
    return ob


def shade(ob):
    sc = bpy.context.scene
    sc.render.engine, sc.cycles.samples, sc.cycles.device = "CYCLES", 48, "CPU"
    if sc.world is None:
        sc.world = bpy.data.worlds.new("w")
    sc.world.light_settings.distance = .16
    ob.data.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    mat = bpy.data.materials.new("gold")
    mat.use_nodes = True
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    sc.render.bake.target = "VERTEX_COLORS"
    bpy.ops.object.bake(type="AO")


def save(ob, name):
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + ".glb"), export_format="GLB", use_selection=True,
        export_materials="NONE", export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_texcoords=False, export_animations=False)


def studio(ob):
    """Gold paint, three lights and a camera, for the pictures."""
    sc = bpy.context.scene
    mat = ob.data.materials[0]
    b = mat.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value, b.inputs["Metallic"].default_value, b.inputs["Roughness"].default_value = (.9, .5, .09, 1), 1, .33
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (.35, .38, .42, 1)
    for loc, e, size in (((-1.2, -1.6, 1.6), 70, 1), ((1.6, -.6, .4), 25, .6), ((.3, 1.5, 1.2), 40, .8)):
        l = bpy.data.lights.new("l", "AREA")
        l.energy, l.size = e, size
        o = bpy.data.objects.new("l", l)
        sc.collection.objects.link(o)
        o.location = loc
        o.rotation_euler = (-o.location).to_track_quat("-Z", "Y").to_euler()
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    sc.collection.objects.link(cam)
    sc.camera, cam.data.lens = cam, 70
    sc.cycles.samples, sc.cycles.use_denoising = 32, True
    return sc, cam


def icon(name, sc, cam):
    """The little picture on the screen while a power-up is running."""
    sc.render.resolution_x = sc.render.resolution_y = 160
    sc.render.film_transparent = True
    cam.location = {"nuke": (0, -1.25, .1), "ammo": (.5, -1.3, .45), "double": (0, -1.25, 0), "skull": (0, -1.3, 0), "perk": (0, -1.25, .1)}[name]
    cam.rotation_euler = (-cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, name + "_icon.png")
    bpy.ops.render.render(write_still=True)
    sc.render.film_transparent = False


def draft(name, folder, sc, cam):
    sc.render.resolution_x = sc.render.resolution_y = 420
    for i, a in enumerate((0, 35, 90)):
        a = math.radians(a)
        cam.location = (1.35 * math.sin(a), -1.35 * math.cos(a), .32)
        cam.rotation_euler = (-cam.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(folder, "%s_%d.png" % (name, i))
        bpy.ops.render.render(write_still=True)


ALL = {"ammo": ammo, "double": double, "skull": skull, "nuke": nuke, "perk": perk}
if __name__ == "__main__":
    args = sys.argv[1:]
    folder = args[args.index("--draft") + 1] if "--draft" in args else None
    names = [a for a in args if a in ALL] or list(ALL)
    for n in names:
        clear()
        ALL[n]()
        ob = join(n)
        shade(ob)
        print("BUILT", n, len(ob.data.vertices), "points", tuple(round(d, 3) for d in ob.dimensions))
        save(ob, n)
        stage = studio(ob)
        icon(n, *stage)
        if folder:
            draft(n, folder, *stage)
