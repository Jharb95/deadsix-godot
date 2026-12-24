"""
The cars parked around the city: sedan, hatchback, SUV and van. No real brand, only the usual proportions of each kind.
  python3 tools/city/cars.py assets/city/props [draft.png]
The body is one skin of cross-sections from bumper to bumper, the cabin a stack of rings from belt line to roof, so
windows, pillars, door gaps and lamps all follow the grid. Meters; x = forward, y = left, z = up. The game gets +z = forward.
"""
import bpy, bmesh, math, os, sys
import numpy as np
from scipy.interpolate import PchipInterpolator as Pchip

CARS = {
    "car_sedan": dict(len=4.72, w=.91, wheel=.33, axles=(1.42, -1.36), low=.19,
        top=[(-2.36, .60), (-2.30, .93), (-2.12, 1.04), (-1.60, 1.06), (.85, 1.00), (1.35, .95), (2.0, .83), (2.24, .72), (2.36, .52)],
        belt=[(-2.36, .56), (-2.1, .88), (-1.2, .90), (.8, .87), (1.6, .82), (2.1, .72), (2.36, .50)],
        cabin=dict(z0=.97, roof=1.45, front=(1.02, .16), back=(-1.78, -1.02), side=(.80, .575), pillars=(-.36, ), rear_pillar=.34),
        doors=(.93, -.36, -1.17)),
    "car_hatch": dict(len=4.15, w=.89, wheel=.32, axles=(1.27, -1.28), low=.19,
        top=[(-2.07, .60), (-2.03, .98), (-1.95, 1.05), (-1.5, 1.05), (.80, 1.03), (1.25, .98), (1.75, .86), (1.96, .74), (2.07, .52)],
        belt=[(-2.07, .60), (-1.9, .93), (-1.1, .93), (.8, .89), (1.4, .83), (1.85, .73), (2.07, .50)],
        cabin=dict(z0=.99, roof=1.50, front=(1.05, .22), back=(-2.00, -1.52), side=(.79, .60), pillars=(-.40, ), rear_pillar=.30),
        doors=(.90, -.40, -1.10)),
    "car_suv": dict(len=4.75, w=.95, wheel=.38, axles=(1.42, -1.40), low=.25,
        top=[(-2.37, .72), (-2.33, 1.10), (-2.25, 1.19), (-1.7, 1.19), (.85, 1.17), (1.35, 1.13), (2.0, 1.03), (2.27, .90), (2.37, .62)],
        belt=[(-2.37, .70), (-2.2, 1.06), (-1.2, 1.06), (.8, 1.03), (1.6, .98), (2.15, .88), (2.37, .62)],
        cabin=dict(z0=1.13, roof=1.76, front=(1.05, .32), back=(-2.30, -2.02), side=(.84, .67), pillars=(-.40, -1.30), rear_pillar=.20),
        doors=(.95, -.40, -1.20)),
    "car_van": dict(len=5.25, w=1.0, wheel=.35, axles=(1.78, -1.50), low=.24,
        top=[(-2.62, .80), (-2.60, 1.12), (-2.5, 1.20), (-1.7, 1.20), (1.45, 1.20), (1.75, 1.16), (2.25, 1.02), (2.52, .84), (2.62, .60)],
        belt=[(-2.62, .76), (-2.5, 1.08), (-1.2, 1.08), (1.2, 1.08), (1.9, 1.0), (2.4, .84), (2.62, .60)],
        cabin=dict(z0=1.16, roof=2.15, front=(1.72, .95), back=(-2.60, -2.54), side=(.945, .85), pillars=(.42, ), rear_pillar=2.5),
        doors=(1.55, .42, -1.05)),
}
MATS = {"car_paint": (.35, .36, .38), "car_black": (.02, .02, .022), "car_glass": (.02, .025, .03), "car_lamp": (.75, .77, .78), "car_tail": (.35, .01, .01),
        "car_metal": (.5, .5, .5), "car_tyre": (.025, .025, .025), "car_plate": (.75, .75, .70)}
NAMES = list(MATS)


class Skin:
    def __init__(s): s.v, s.f, s.m = [], [], []
    def grid(s, P, mat, closed_u=False, flip=False):
        """P[i][j] = points, mat(i, j) = material of the quad after i, j."""
        P = np.asarray(P); n, k = P.shape[:2]; o = len(s.v); s.v += P.reshape(-1, 3).tolist()
        for i in range(n if closed_u else n - 1):
            for j in range(k - 1):
                m = mat(i, j) if callable(mat) else mat
                if m is None: continue
                a, b, c, d = i * k + j, ((i + 1) % n) * k + j, ((i + 1) % n) * k + j + 1, i * k + j + 1
                s.f.append([o + q for q in ((a, b, c, d) if not flip else (d, c, b, a))]); s.m.append(NAMES.index(m))
    def box(s, a, b, m, turn=None):
        c = np.array([[x, y, z] for x in (a[0], b[0]) for y in (a[1], b[1]) for z in (a[2], b[2])]); o = len(s.v); s.v += c.tolist()
        for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)): s.f.append([o + q for q in f]); s.m.append(NAMES.index(m))
    def ob(s, name, smooth=38):
        me = bpy.data.meshes.new(name); me.from_pydata(s.v, [], s.f)
        for n in NAMES: me.materials.append(bpy.data.materials.get(n) or material(n))
        me.polygons.foreach_set("material_index", s.m)
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0004)
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=.0004); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me); bm.free(); me.shade_smooth(); ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
        return ob


def material(n):
    m = bpy.data.materials.new(n); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*MATS[n], 1)
    b.inputs["Roughness"].default_value = {"car_paint": .3, "car_glass": .05, "car_lamp": .1, "car_metal": .25}.get(n, .6); b.inputs["Metallic"].default_value = 1 if n == "car_metal" else 0
    return m


def lines(vals, gaps, w=.007):
    """Grid lines, with a thin pair around every gap."""
    out = [v for v in vals if all(abs(v - g) > .03 for g in gaps)]
    for g in gaps: out += [g - w / 2, g + w / 2]
    return np.array(sorted(out))


def body(c):
    L = c["len"] / 2; W = c["w"]; top = Pchip(*zip(*c["top"])); belt = Pchip(*zip(*c["belt"]))
    plan = Pchip([-L, -L + .05, -L + .22, -L + .7, 0, L - .95, L - .30, L - .08, L], [W * .70, W * .84, W * .935, W * .99, W, W * .985, W * .90, W * .76, W * .60])
    low = Pchip([-L, -L + .35, 0, L - .4, L], [c["low"] + .12, c["low"], c["low"] - .01, c["low"], c["low"] + .04])
    f, b = L - .33, -L + .20
    gaps = list(c["doors"]) + [c["cabin"]["front"][0] + .10]
    xs = lines(np.concatenate([np.linspace(-L, -L + .3, 7), np.linspace(-L + .3, L - .35, 42)[1:-1], np.linspace(L - .35, L, 9)]), gaps)
    is_gap = lambda i, g: abs((xs[i] + xs[i + 1]) / 2 - g) < .004
    rows = []
    for x in xs:
        w, zt, zb, zl = float(plan(x)), float(top(x)), float(belt(x)), float(low(x)); zb = min(zb, zt - .03); m = zl + (zb - zl) * .52
        arch = max(math.exp(-((x - a) / .42) ** 2) for a in c["axles"]) * .018
        s = [(0, zl), (w * .80, zl), (w * .93, zl + .03), (w * .975 + arch, zl + .10), (w * .985 + arch, zl + .16), (w * 1.0 + arch, m - .10), (w * 1.004 + arch, m), (w * .998 + arch, m + (zb - m) * .5), (w * .99 + arch * .7, zb - .035), (w * .985, zb - .012),
             (w * .965, zb + (zt - zb) * .18), (w * .92, zb + (zt - zb) * .45), (w * .845, zb + (zt - zb) * .68), (w * .838, zb + (zt - zb) * .69), (w * .70, zb + (zt - zb) * .87), (w * .45, zt - .006), (w * .2, zt), (0, zt + .002)]
        rows.append([(x, y, z) for y, z in s])
    n = len(rows[0])
    hood = c["cabin"]["front"][0] + .10
    def mat(i, j):
        x = (xs[i] + xs[i + 1]) / 2
        if j < 2: return "car_black"
        if j in (2, 3) : return "car_black" if c is not CARS["car_sedan"] or j == 2 else "car_paint"
        if any(is_gap(i, g) for g in c["doors"]) and 4 <= j <= 8: return "car_black"
        if j == 12 and x > hood and x < L - .22: return "car_black"
        if is_gap(i, hood) and j > 12: return "car_black"
        if j == 12 and x < c["cabin"]["back"][0] - .02 and x > -L + .1: return "car_black"
        if x > L - .42 and 7 <= j <= 9 and x < L - .055: return "car_lamp"
        if x < -L + .26 and 7 <= j <= 9 and x > -L + .03: return "car_tail"
        return "car_paint"
    s = Skin(); s.grid(rows, mat)
    s.grid([[(x, -y, z) for x, y, z in r] for r in rows], mat, flip=True)
    # close the ends
    for e in (0, -1):
        r = rows[e]
        s.grid([[(p[0], p[1], p[2]) for p in r], [(p[0], -p[1], p[2]) for p in r]], lambda i, j: "car_black" if j < 4 else "car_paint", flip=e == 0)
    ob = s.ob("body")
    cut = []
    for a in c["axles"]:
        for sd in (1, -1):
            bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=c["wheel"] + .055, depth=.5, location=(a, sd * (W - .17), c["wheel"] + .01), rotation=(math.pi / 2, 0, 0))
            q = bpy.context.object; q.data.materials.append(bpy.data.materials["car_black"]); cut.append(q)
    for q in cut:
        m = ob.modifiers.new("cut", "BOOLEAN"); m.operation = "DIFFERENCE"; m.object = q; m.solver = "EXACT"; m.material_mode = "TRANSFER"
        bpy.context.view_layer.objects.active = ob; bpy.ops.object.modifier_apply(modifier="cut"); bpy.data.objects.remove(q)
    return ob


def cabin(c):
    k = c["cabin"]; z0, zr = k["z0"], k["roof"]; f0, f1 = k["front"]; b0, b1 = k["back"]; s0, s1 = k["side"]
    levels = [-.06, 0, .05, .075, .25, .5, .72, .90, .925, 1.0]                     # belt to the edge of the roof
    # around the car, starting at the middle of the windshield: which part each column is
    cols = []                                                                        # (kind, position along its edge)
    for u in (0, .35, .7, .925, .955): cols.append(("f", u))
    cols += [("c", .35), ("c", .8)]
    cols += [("s", 0.0), ("s", .018)]
    pil = [(f1 + f0) / 2 - p for p in k["pillars"]]
    edges = []
    long_ = [1 + 4 * i for i in range(len(k["pillars"]) + 1)]                        # the stretches between pillars
    def ring(t):
        x_f = f0 + (f1 - f0) * t + .0; x_b = b0 + (b1 - b0) * t; y = s0 + (s1 - s0) * (max(t, 0) ** 1.15); z = z0 + (zr - .062 - z0) * t
        bow = .16 * (1 - .25 * t); r = .10
        pts = []
        for u in (0, .35, .7, .925, .955): pts.append((x_f + bow * .0 - bow * (u ** 2) * .9, u * (y - r * .6), z))
        a = np.array(pts[-1][:2]); e = np.array((x_f - bow * .9 - r * 1.5, y))
        for u in (.4, .75): m = np.array((x_f - bow * .95 - .02, y - .012)); q = (1 - u) ** 2 * a + 2 * u * (1 - u) * m + u * u * e; pts.append((*q, z))
        start, stop = e[0], x_b + .16
        marks = [start, start - .03]
        for p in k["pillars"]: marks += [p + .055 - .0 * t, p + .035, p - .035, p - .055]
        rp = x_b + k["rear_pillar"] if k["rear_pillar"] < 1 else k["pillars"][-1] - .3
        marks += [rp + .02, rp]
        mid = []
        for q, (a_, b_) in enumerate(zip(marks, marks[1:])):
            mid.append(a_)
            if q in long_: mid += list(np.linspace(a_, b_, 4)[1:-1])
        mid += list(np.linspace(marks[-1], stop, 6))
        for x in mid: pts.append((x, y - .02 * max(0, (x - 0) / 3) ** 2, z))
        e = np.array((stop, y)); g = np.array((x_b - .0, .90 * (y - r * .5)))
        for u in (.4, .75): m = np.array((x_b + .01, y - .005)); q = (1 - u) ** 2 * e + 2 * u * (1 - u) * m + u * u * g; pts.append((*q, z))
        for u in (.90, .87, .6, .3, 0): pts.append((x_b - .05 * (1 - (u / .9) ** 2), u * (y - r * .5), z))
        return pts, marks, len(mid)
    P = [ring(t)[0] for t in levels]; _, marks, nm = ring(.5)
    n = len(P[0]); front = 4; s_from = 7; s_to = 7 + nm - 1
    # which columns between the marks are glass
    base = ring(.5)[0]
    def kind(j):
        if j < 3: return "glass"
        if j == 3: return "trim"
        if j >= n - 4: return "glass" if c is not CARS["car_van"] or j < n - 1 else "trim"
        if j == n - 5: return "trim"
        if j < s_from or j >= s_to: return "paint"
        x = (base[j][0] + base[j + 1][0]) / 2
        if x > marks[1] or x < marks[-1]: return "trim" if x > marks[1] or x > marks[-1] - .0 else "paint"
        if marks[-2] > x > marks[-1]: return "trim"
        for p in k["pillars"]:
            if abs(x - p) < .055: return "trim"
        return "glass"
    lift = zr - (z0 + (zr - .062 - z0))
    # the roof: rings that shrink to the middle line and rise
    last = np.array(P[-1]); mx = (last[:, 0].max() + last[:, 0].min()) / 2
    for q, h in ((.965, .35), (.90, .62), (.75, .84), (.5, .96), (.0, 1.0)):
        r = last.copy(); r[:, 1] = last[:, 1] * q; r[:, 0] = mx + (last[:, 0] - mx) * (1 - (1 - q) * .32); r[:, 2] = last[:, 2] + lift * h; P.append(r)
    def mat(i, j):
        t = i
        if i >= len(levels) - 1: return "car_paint"
        q = kind(j)
        if i <= 1: return "car_paint" if i == 0 else ("car_black" if q != "paint" else "car_paint")
        if i == 2: return "car_black" if q != "paint" else "car_paint"
        if i in (7,): return "car_black" if q != "paint" else "car_paint"
        if i == 8: return "car_paint"
        return {"glass": "car_glass", "trim": "car_black", "paint": "car_paint"}[q]
    s = Skin(); s.grid(P, mat); s.grid([[(x, -y, z) for x, y, z in r] for r in P], mat, flip=True)
    return s.ob("cabin")


def details(c):
    L = c["len"] / 2; W = c["w"]; s = Skin(); lo = c["low"]; zt = dict(c["top"]); zf = c["top"][-2][1]; k = c["cabin"]
    # grille, plates, bumper openings, lamps at the back, handles, mirrors, wipers
    s.box((L - .10, -W * .42, lo + .27), (L + .004, W * .42, zf - .09), "car_black")
    for i in range(5): s.box((L - .02, -W * .41, lo + .29 + i * (zf - .13 - lo - .27) / 5), (L + .012, W * .41, lo + .302 + i * (zf - .13 - lo - .27) / 5), "car_metal")
    s.box((L - .10, -W * .47, lo + .07), (L + .003, W * .47, lo + .18), "car_black")
    s.box((L + .004, -.16, lo + .205), (L + .016, .16, lo + .30), "car_plate"); s.box((-L - .012, -.16, lo + .42), (-L + .02, .16, lo + .52), "car_plate")
    s.box((-L - .004, -W * .56, lo + .13), (-L + .1, W * .56, lo + .22), "car_black")
    zb = c["belt"][1][1]
    for sd in (1, -1):                                                                # lamps around the corner of the tail, and the lid between them
        a, b = sorted((sd * W * .36, sd * W * .70)); s.box((-L - .006, a, zb - .27), (-L + .10, b, zb - .13), "car_tail")
        a, b = sorted((sd * W * .36, sd * W * .43)); s.box((-L - .009, a, zb - .24), (-L + .10, b, zb - .16), "car_lamp")
    s.box((-L - .002, -W * .66, lo + .35), (-L + .1, W * .66, lo + .357), "car_black")
    for sd in (1, -1):
        s.box((L - .13, sd * W * .60 - .06, lo + .10), (L - .03, sd * W * .60 + .06, lo + .17), "car_lamp")
        bz = c["belt"][2][1] - .10
        for d0, d1 in zip(c["doors"], c["doors"][1:]):
            s.box((d1 + .07, sd * (W + .004) - .018, bz), (d1 + .24, sd * (W + .004) + .018, bz + .022), "car_paint")
        x = k["front"][0] - .22; y = sd * (k["side"][0] + .11)
        s.box((x - .04, min(y, y - sd * .12), k["z0"] + .02), (x + .02, max(y, y - sd * .12), k["z0"] + .05), "car_black")
        # mirror: a rounded box
        g = []
        for i in range(9):
            t = i / 8 * math.pi; r = math.sin(t) ** .55
            g.append([(x + .02 - .075 * math.cos(t), y + sd * .07 + .10 * r * math.copysign(abs(math.cos(a)) ** .6, math.cos(a)), k["z0"] + .10 + .075 * r * math.copysign(abs(math.sin(a)) ** .6, math.sin(a))) for a in np.linspace(0, 2 * math.pi, 13)])
        s.grid(g, lambda i, j: "car_metal" if i < 1 else "car_paint")
    return s.ob("details")


def wheels(c):
    r = c["wheel"]; s = Skin(); w = .105
    prof = [(r * .60, -w), (r * .66, -w * 1.02), (r * .93, -w * 1.0), (r * .985, -w * .80), (r, -w * .5), (r, w * .5), (r * .985, w * .80), (r * .93, w * 1.0), (r * .66, w * 1.02), (r * .62, w * .97)]
    rim = [(r * .62, w * .97), (r * .635, w * 1.01), (r * .60, w * .90), (r * .56, w * .3), (r * .54, -w * .5), (0.02, -w * .5)]
    for a in c["axles"]:
        for sd in (1, -1):
            o = np.array((a, sd * (c["w"] - .115), r)); N = 32
            f = lambda pr: [[(o[0] + q * math.cos(t), o[1] + sd * y, o[2] + q * math.sin(t)) for q, y in pr] for t in np.linspace(0, 2 * math.pi, N, endpoint=False)]
            s.grid(f(prof), "car_tyre", closed_u=True); s.grid(f(rim), lambda i, j: "car_metal" if j < 2 else "car_black", closed_u=True)
            for i in range(5):
                t0 = i * 2 * math.pi / 5 + a
                for sg in (-1, 1):
                    P = []
                    for q, y, h in ((r * .10, w * .80, .030), (r * .35, w * .86, .022), (r * .61, w * .92, .026)):
                        t = t0 + sg * .16 * (q / r); rad = np.array((math.cos(t), 0, math.sin(t))); tan = np.array((-math.sin(t), 0, math.cos(t))); m = o + rad * q
                        P.append([m + tan * h + (0, sd * (y - .03), 0), m + tan * h * .8 + (0, sd * y, 0), m - tan * h * .8 + (0, sd * y, 0), m - tan * h + (0, sd * (y - .03), 0)])
                    s.grid(P, "car_metal")
            s.grid([[(o[0] + q * math.cos(t), o[1] + sd * y, o[2] + q * math.sin(t)) for q, y in ((r * .20, w * .70), (r * .17, w * .88), (.001, w * .92))] for t in np.linspace(0, 2 * math.pi, 16, endpoint=False)], "car_metal", closed_u=True)
    return s.ob("wheels")


def make(name, out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    c = CARS[name]; obs = [body(c), cabin(c), details(c), wheels(c)]
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]; bpy.ops.object.join(); ob = bpy.context.object; ob.name = name
    for p in ob.data.polygons: p.use_smooth = True
    ob.data.set_sharp_from_angle(angle=math.radians(32))
    ob.rotation_euler = (0, 0, -math.pi / 2); bpy.ops.object.transform_apply(rotation=True)          # forward = -y, which becomes +z in the game
    for l in list(ob.data.uv_layers): ob.data.uv_layers.remove(l)
    bpy.ops.export_scene.gltf(filepath=f"{out}/{name}.gltf", export_format="GLTF_SEPARATE", use_selection=True, export_texcoords=False, export_yup=True)
    ob.data.calc_loop_triangles(); print(name, len(ob.data.loop_triangles), "triangles", [round(v, 2) for v in ob.dimensions])
    return ob


def draft(ob, path, i):
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = False; sc.render.resolution_x, sc.render.resolution_y = 900, 500
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .62, .75, 1)
    bpy.ops.mesh.primitive_plane_add(size=60); l = bpy.data.lights.new("s", "SUN"); l.energy = 3; l.angle = .2; lo = bpy.data.objects.new("s", l); lo.rotation_euler = (.7, .3, .5); sc.collection.objects.link(lo)
    cam = bpy.data.cameras.new("c"); cam.lens = 50; co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
    from mathutils import Vector
    for n, p in (("f", (4.6, -5.6, 1.9)), ("b", (-4.8, 5.4, 2.2))):
        co.location = p; co.rotation_euler = (Vector((0, 0, .65)) - Vector(p)).to_track_quat("-Z", "Y").to_euler(); sc.render.filepath = f"{path}_{n}.png"; bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    for n in (sys.argv[3].split(",") if len(sys.argv) > 3 else CARS):
        o = make(n, sys.argv[1])
        if len(sys.argv) > 2 and sys.argv[2]: draft(o, f"{sys.argv[2]}_{n}", 0)
