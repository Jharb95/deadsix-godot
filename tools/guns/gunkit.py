"""
Gun-building kit for DEAD SIX (Blender's Python module: pip install bpy).

Every gun is drawn in millimetres on its side view, the way a blueprint is:
  u = forward along the barrel, v = up, x = to the right.
The kit turns those drawings into solid parts, unwraps them, bakes the worn metal / wood /
polymer look into textures, and writes a .gltf the game loads directly.
"""
import bpy, bmesh, math, os, json, hashlib
import numpy as np
import realmat
from mathutils import Vector as V, Matrix

MM = 0.001
parts = []          # finished pieces, each with ob["part"] saying which moving part it belongs to
empties = {}        # name -> (matrix)
_part = "Body"


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts.clear()
    empties.clear()
    set_part("Body")


def set_part(p):
    """Everything made after this belongs to part p (Body, Mag, Bolt, Pump...)."""
    global _part
    _part = p


def P(x, u, v):
    return V((x, u, v)) * MM


# ------------------------------------------------------------------ plumbing
def _finish(me, mat, name="p"):
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.clear()
    me.materials.append(material(mat))
    for p in me.polygons:
        p.material_index = 0
    ob["part"] = _part
    parts.append(ob)
    return ob


def _from_bm(bm, mat):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("p")
    bm.to_mesh(me)
    bm.free()
    return _finish(me, mat)


def fillet(pts, seg=5):
    """[(u, v) or (u, v, radius)] -> points with those corners rounded."""
    out = []
    n = len(pts)
    for i, p in enumerate(pts):
        if len(p) < 3 or p[2] <= 0:
            out.append((p[0], p[1]))
            continue
        c = V((p[0], p[1]))
        a = V(pts[i - 1][:2]) - c
        b = V(pts[(i + 1) % n][:2]) - c
        la, lb = a.length, b.length
        a.normalize(); b.normalize()
        ang = a.angle(b)
        if ang > math.pi - 0.02:
            out.append((p[0], p[1]))
            continue
        t = min(p[2] / math.tan(ang / 2), la * 0.49, lb * 0.49)
        r = t * math.tan(ang / 2)
        ctr = c + (a + b).normalized() * (r / math.sin(ang / 2))
        s, e = c + a * t - ctr, c + b * t - ctr
        a0 = math.atan2(s.y, s.x)
        d = math.atan2(e.y, e.x) - a0
        while d > math.pi: d -= 2 * math.pi
        while d < -math.pi: d += 2 * math.pi
        k = max(2, int(seg * abs(d) / (math.pi / 2)) + 1)
        for j in range(k + 1):
            t_ = a0 + d * j / k
            out.append((ctr.x + r * math.cos(t_), ctr.y + r * math.sin(t_)))
    return out


def circle(u, v, r, n=20):
    return [(u + r * math.cos(2 * math.pi * i / n), v + r * math.sin(2 * math.pi * i / n)) for i in range(n)]


def slot(u0, u1, v, r):
    """A rounded slot outline."""
    return fillet([(u0, v - r, r), (u1, v - r, r), (u1, v + r, r), (u0, v + r, r)])


def arcband(cu, cv, r0, r1, a0, a1, n=14):
    """Side outline of a band following an arc (curved magazines and their ribs). Degrees."""
    A = [math.radians(a0 + (a1 - a0) * i / n) for i in range(n + 1)]
    return [(cu + r0 * math.cos(a), cv + r0 * math.sin(a)) for a in A] + \
           [(cu + r1 * math.cos(a), cv + r1 * math.sin(a)) for a in reversed(A)]


# ------------------------------------------------------------------ solids
def plate(pts, w, mat, bevel=0.8, holes=(), x=0.0, res=2, axis="x"):
    """The side outline `pts`, w thick, edges rounded. holes: outlines cut right through.
    axis "v": pts are (u, x) seen from above and x is the height. "u": pts are (x, v)."""
    cu = bpy.data.curves.new("c", "CURVE")
    cu.dimensions = "2D"
    cu.fill_mode = "BOTH"
    bevel = min(bevel, w * 0.49)
    cu.extrude = max(0.0, w / 2 - bevel)
    cu.bevel_depth = bevel
    cu.offset = -bevel
    cu.bevel_resolution = res
    for k, o in enumerate([pts] + list(holes)):
        o = fillet(o)
        area = sum(o[i - 1][0] * o[i][1] - o[i][0] * o[i - 1][1] for i in range(len(o)))
        if (area > 0) != (k == 0):
            o = o[::-1]
        q = [o[0]]
        for p in o[1:]:
            if (V(p) - V(q[-1])).length > 0.02:
                q.append(p)
        if (V(q[0]) - V(q[-1])).length < 0.02:
            q.pop()
        s = cu.splines.new("POLY")
        s.points.add(len(q) - 1)
        for sp, p in zip(s.points, q):
            sp.co = (p[0], p[1], 0, 1)
        s.use_cyclic_u = True
    tmp = bpy.data.objects.new("c", cu)
    bpy.context.scene.collection.objects.link(tmp)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(tmp)
    if axis == "x":
        M = Matrix(((0, 0, 1, x), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    elif axis == "v":
        M = Matrix(((0, 1, 0, 0), (1, 0, 0, 0), (0, 0, -1, x), (0, 0, 0, 1)))
    else:
        M = Matrix(((1, 0, 0, 0), (0, 0, -1, x), (0, 1, 0, 0), (0, 0, 0, 1)))
    me.transform(Matrix.Scale(MM, 4) @ M)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-6)
    bpy.data.meshes.remove(me)
    return _from_bm(bm, mat)


def prism(pts, u0, u1, mat, bevel=0.6):
    """A front-view outline (x, v) pushed along the barrel from u0 to u1."""
    return plate(pts, abs(u1 - u0), mat, bevel, x=(u0 + u1) / 2, axis="u")


def box(u0, u1, v0, v1, w, mat, bevel=0.6, x=0.0):
    return plate([(u0, v0), (u1, v0), (u1, v1), (u0, v1)], w, mat, bevel, x=x, res=1)


def _frame(axis, at):
    """Local +Z becomes the axis; `at` is (x, u, v)."""
    if isinstance(axis, str):
        axis = {"u": (0, 1, 0), "x": (1, 0, 0), "v": (0, 0, 1)}[axis]
    q = V((0, 0, 1)).rotation_difference(V(axis).normalized())
    return Matrix.Translation(P(*at)) @ q.to_matrix().to_4x4() @ Matrix.Scale(MM, 4)


def lathe(profile, mat, at=(0, 0, 0), axis="u", seg=32, closed=False, flutes=0, flute_depth=0.0):
    """Spin [(along, radius)...]. closed = the profile is a loop (a tube wall)."""
    bm = bmesh.new()
    rings = []
    for a, r in profile:
        if r <= 1e-6:
            rings.append([bm.verts.new((0, 0, a))])
            continue
        ring = []
        for i in range(seg):
            t = 2 * math.pi * i / seg
            rr = r - (flute_depth * max(0.0, math.cos(t * flutes)) if flutes else 0.0)
            ring.append(bm.verts.new((rr * math.cos(t), rr * math.sin(t), a)))
        rings.append(ring)
    pairs = list(zip(rings, rings[1:]))
    if closed:
        pairs.append((rings[-1], rings[0]))
    for A, B in pairs:
        if len(A) == 1 and len(B) == 1:
            continue
        for i in range(seg):
            j = (i + 1) % seg
            if len(A) == 1:
                bm.faces.new((A[0], B[i], B[j]))
            elif len(B) == 1:
                bm.faces.new((A[i], A[j], B[0]))
            else:
                bm.faces.new((A[i], A[j], B[j], B[i]))
    if not closed:
        for R in (rings[0], rings[-1]):
            if len(R) > 1:
                bm.faces.new(R)
    bm.transform(_frame(axis, at))
    return _from_bm(bm, mat)


def cyl(a0, a1, r, mat, at=(0, 0, 0), axis="u", ch=0.5, seg=32, **k):
    ch = min(ch, r * 0.5, abs(a1 - a0) * 0.45)
    return lathe([(a0, r - ch), (a0 + ch, r), (a1 - ch, r), (a1, r - ch)], mat, at, axis, seg, **k)


def tube(a0, a1, ro, ri, mat, at=(0, 0, 0), axis="u", ch=0.4, seg=32, **k):
    ch = min(ch, (ro - ri) * 0.45)
    return lathe([(a0, ri + ch), (a0, ro - ch), (a0 + ch, ro), (a1 - ch, ro), (a1, ro - ch), (a1, ri + ch),
                  (a1 - ch, ri), (a0 + ch, ri)], mat, at, axis, seg, closed=True, **k)


def loft(secs, mat, seg=32, bevel=2.0):
    """Sculpted shapes (stocks, grips). Each section: (u, v, angle, width, depth, squareness[, x]).
    angle: which way `depth` points on the side view, 90 = straight up, 0 = forward.
    squareness: 2 = oval, 4 = rounded box, 10 = nearly a box."""
    S = [tuple(s) + (0.0,) * (7 - len(s)) for s in secs]

    def inset(s, t, b):
        d = V((t[0] - s[0], t[1] - s[1]))
        d = d.normalized() * b * 0.0 if d.length < 1e-6 else d.normalized()
        return d

    def shr(s, k, off):
        return (s[0] + off[0], s[1] + off[1], s[2], max(0.5, s[3] - 2 * k), max(0.5, s[4] - 2 * k), s[5], s[6])
    d0, d1 = inset(S[0], S[1], bevel), inset(S[-1], S[-2], bevel)
    b = bevel
    caps0 = [shr(S[0], b, (0, 0)), shr(S[0], b * 0.3, d0 * b * 0.3), shr(S[0], 0, d0 * b)]
    caps1 = [shr(S[-1], 0, d1 * b), shr(S[-1], b * 0.3, d1 * b * 0.3), shr(S[-1], b, (0, 0))]
    S = caps0 + S[1:-1] + caps1
    bm = bmesh.new()
    rings = []
    for u, v, ang, w, d, n, x in S:
        a = math.radians(ang)
        ring = []
        for i in range(seg):
            t = 2 * math.pi * (i + 0.5) / seg
            c, s = math.cos(t), math.sin(t)
            cx = math.copysign(abs(c) ** (2 / n), c) * w / 2
            cd = math.copysign(abs(s) ** (2 / n), s) * d / 2
            ring.append(bm.verts.new(P(x + cx, u + math.cos(a) * cd, v + math.sin(a) * cd)))
        rings.append(ring)
    for A, B in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((A[i], A[j], B[j], B[i]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    return _from_bm(bm, mat)


def skin(rings, mat):
    """A solid through hand-drawn cross-sections: each ring is the same number of (x, u, v) points."""
    bm = bmesh.new()
    R = [[bm.verts.new(P(*p)) for p in r] for r in rings]
    for A, B in zip(R, R[1:]):
        for i in range(len(A)):
            j = (i + 1) % len(A)
            bm.faces.new((A[i], A[j], B[j], B[i]))
    bm.faces.new(R[0])
    bm.faces.new(R[-1])
    return _from_bm(bm, mat)


def smooth_secs(secs, k=4):
    """Fill in between loft sections with a smooth curve."""
    A = np.array([tuple(s) + (0.0,) * (7 - len(s)) for s in secs], float)
    out = []
    for i in range(len(A) - 1):
        p0, p1, p2, p3 = A[max(i - 1, 0)], A[i], A[i + 1], A[min(i + 2, len(A) - 1)]
        for j in range(k):
            t = j / k
            out.append(tuple(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                                    + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3)))
    out.append(tuple(A[-1]))
    return out


def rod(pts, r, mat, res=3, smooth=True, cyclic=False):
    """Bent wire / rod through (x, u, v) points."""
    cu = bpy.data.curves.new("c", "CURVE")
    cu.dimensions = "3D"
    cu.bevel_depth = r * MM
    cu.bevel_resolution = res
    cu.use_fill_caps = True
    s = cu.splines.new("NURBS" if smooth else "POLY")
    s.points.add(len(pts) - 1)
    for sp, p in zip(s.points, pts):
        sp.co = tuple(P(*p)) + (1,)
    s.use_cyclic_u = cyclic
    if smooth:
        s.order_u = 3
        s.use_endpoint_u = True
        s.resolution_u = 5
    tmp = bpy.data.objects.new("c", cu)
    bpy.context.scene.collection.objects.link(tmp)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(tmp)
    return _finish(me, mat)


# ------------------------------------------------------------------ operations
def cut(ob, *cutters, keep=False):
    """Carve the cutters out of ob."""
    bpy.context.view_layer.update()
    for c in cutters:
        m = ob.modifiers.new("b", "BOOLEAN")
        m.operation = "DIFFERENCE"
        m.solver = "EXACT"
        m.object = c
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    ob.modifiers.clear()
    ob.data = me
    if not keep:
        for c in cutters:
            parts.remove(c)
            bpy.data.objects.remove(c)
    return ob


def move(obs, x=0, u=0, v=0, rot=0.0, about=(0, 0), roll=0.0, yaw=0.0):
    """Shift pieces (mm); rot tips them on the side view about (u, v); roll turns about the barrel axis at v;
    yaw turns about the upright axis at u (90 = what faced right now faces the muzzle)."""
    M = Matrix.Translation(P(x, u, v))
    if yaw:
        c = P(0, about[0], 0)
        M = M @ Matrix.Translation(c) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Translation(-c)
    if rot:
        c = P(0, *about)
        M = M @ Matrix.Translation(c) @ Matrix.Rotation(math.radians(rot), 4, "X") @ Matrix.Translation(-c)
    if roll:
        c = P(0, 0, about[1])
        M = M @ Matrix.Translation(c) @ Matrix.Rotation(math.radians(roll), 4, "Y") @ Matrix.Translation(-c)
    for o in (obs if isinstance(obs, (list, tuple)) else [obs]):
        o.data.transform(M)
    return obs


class group:
    """with group() as g: ... ; g.obs = everything made inside, ready for move()."""
    def __enter__(self):
        self.n = len(parts)
        return self

    def __exit__(self, *a):
        self.obs = parts[self.n:]


def empty(name, x, u, v, tilt=0.0):
    """A marker the game reads. tilt: degrees its +Y (up) leans forward."""
    empties[name] = Matrix.Translation(P(x, u, v)) @ Matrix.Rotation(-math.radians(tilt), 4, "X")


# ------------------------------------------------------------------ common gun furniture
def rail(u0, u1, v, mat="anodized", roll=0.0, about=0.0, w=21.2, base=2.5):
    """Picatinny rail whose top is at height v; roll/about swing it round the barrel to the sides."""
    with group() as g:
        n = int((u1 - u0 - 5) // 10.01)
        lo = v - 5.6
        prism([(-w / 2 + 3, lo - base), (w / 2 - 3, lo - base), (w / 2 - 3, lo + 2.6), (-w / 2 + 3, lo + 2.6)], u0, u1, mat, 0.4)
        k = w / 2
        sec = [(-k + 2.9, v), (-k, v - 2.8), (-k + 2.7, lo + 0.1), (k - 2.7, lo + 0.1), (k, v - 2.8), (k - 2.9, v)]
        s0 = (u0 + u1 - n * 10.01 - 4.78) / 2
        for i in range(n + 1):
            prism(sec, s0 + i * 10.01, s0 + i * 10.01 + 4.78, mat, 0.35)
    if roll:
        move(g.obs, roll=roll, about=(0, about))
    return g.obs


# ------------------------------------------------------------------ sights
def _lens(name, r=None, rect=None, u=0, v=0):
    """Glass, kept out of the baked textures; the game gives it its own material."""
    global _part
    old = _part
    _part = name
    if r:
        ob = lathe([(0, r), (0.01, r)], "glass", (0, u, v), "u", 40)
    else:
        ob = plate(rect, 0.05, "glass", 0.0, x=u, axis="u")
    _part = old
    return ob


# ------------------------------------------------------------------ materials (baked into textures)
def material(name):
    return bpy.data.materials.get(name) or realmat.build(name)


# overall darkness of each finished gun (1 = as painted above)
TONE = {k: 1.0 for k in ("ak47", "rpk", "saiga", "svd", "m4", "scar", "mp5", "uzi", "m870", "aa12", "barrett", "jericho", "glock")}

# texture size, where it isn't 2048
TEX = {k: 4096 for k in TONE if k not in ("jericho", "glock")}


# ------------------------------------------------------------------ finishing
def _smooth(ob):
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(38)
    bm.to_mesh(me)
    bm.free()


def preview(path, views=("R",), size=(1200, 530), samples=8, focus=None):
    """Quick studio picture of the un-baked gun."""
    scn = bpy.context.scene
    for o in parts:
        _smooth(o)
    pts = [v.co for o in parts for v in o.data.vertices]
    lo = V([min(p[i] for p in pts) for i in range(3)])
    hi = V([max(p[i] for p in pts) for i in range(3)])
    render_views(path, lo, hi, views, size, samples, focus)


def render_views(path, lo, hi, views, size, samples, focus=None):
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.samples = samples
    scn.cycles.use_denoising = True
    scn.render.resolution_x, scn.render.resolution_y = size
    scn.view_settings.view_transform = "AgX"
    w = bpy.data.worlds.new("w")
    scn.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.42, .45, .5, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    made = []
    c = (lo + hi) / 2
    for loc, e, s in (((.9, .5, 1.3), 26, .7), ((-1.1, -.4, 1.0), 20, .8), ((.3, -1.3, .5), 12, .5)):
        l = bpy.data.lights.new("l", "AREA"); l.energy = e; l.size = s
        o = bpy.data.objects.new("l", l); o.location = c + V(loc)
        o.rotation_euler = (-V(loc)).to_track_quat("-Z", "Y").to_euler()
        scn.collection.objects.link(o); made.append(o)
    cam = bpy.data.cameras.new("c"); co = bpy.data.objects.new("c", cam)
    scn.collection.objects.link(co); made.append(co); scn.camera = co
    cam.clip_start = 0.001
    asp = size[0] / size[1]
    for vw in views:
        d = {"R": (1, 0, 0), "L": (-1, 0, 0), "RQ": (.75, -.62, .42), "LF": (-.8, .75, .35), "LQ": (.55, -.85, .42), "T": (0.001, 0, 1), "B": (0, -1, .12)}[vw]
        d = V(d).normalized()
        f, span = c, max((hi - lo).y, (hi.z - lo.z) * asp) * 1.06
        if focus:
            f = P(0, focus[0], focus[1]); span = focus[2] * MM
        if vw == "LQ" and not focus:
            span = (hi - lo).length * 1.0
        if vw == "B":
            span = 0.22 if not focus else span
        cam.type = "ORTHO" if vw in "RLT" else "PERSP"
        cam.ortho_scale = span
        cam.lens = 60
        dist = 2.0 if cam.type == "ORTHO" else span * 60 / 36 * 1.02
        co.location = f + d * dist
        co.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        scn.render.filepath = f"{path}_{vw}.png"
        bpy.ops.render.render(write_still=True)
    for o in made:
        bpy.data.objects.remove(o)


SAME_SHAPE = {}          # name -> the finished thing whose shine and relief pictures it can share


def finish(name, dest, tex=2048, preview_to=None, ship_blend=None):
    """Unwrap, bake, split into moving parts and export dest/name.gltf."""
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.use_denoising = False
    glass = [o for o in parts if o["part"].startswith("Lens")]
    solid = [o for o in parts if o not in glass]
    names = sorted({o["part"] for o in solid})
    for o in parts:
        _smooth(o)
    for o in solid:
        a = o.data.attributes.new("part", "INT", "FACE")
        a.data.foreach_set("value", [names.index(o["part"])] * len(o.data.polygons))
    bpy.ops.object.select_all(action="DESELECT")
    for o in solid:
        o.select_set(True)
    bpy.context.view_layer.objects.active = solid[0]
    bpy.ops.object.join()
    ob = solid[0]
    for t, kw in (("TRIANGULATE", {"min_vertices": 5}), ("WEIGHTED_NORMAL", {"keep_sharp": True, "weight": 80})):
        m = ob.modifiers.new("m", t)
        for k, v in kw.items():
            setattr(m, k, v)
        bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.0, area_weight=0.0, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(rotate=True, margin_method="FRACTION", margin=2.5 / tex, shape_method="AABB")
    bpy.ops.object.mode_set(mode="OBJECT")
    os.makedirs(dest, exist_ok=True)
    imgs = {}
    for key, node, typ, smp in (("albedo", "E_col", "EMIT", 4), ("orm", "E_orm", "EMIT", 4), ("normal", "E_nrm", "NORMAL", 4)):
        if key != "albedo" and name in SAME_SHAPE:     # another color of something already made
            imgs[key] = bpy.data.images.load(f"{dest}/{SAME_SHAPE[name]}_{key}.jpg")
            imgs[key].colorspace_settings.name = "Non-Color"
            continue
        if tex > 2048:
            smp = 2 if key == "normal" else 1          # four times the pixels already smooth it
        img = bpy.data.images.new(f"{name}_{key}", tex, tex, alpha=False)
        if key != "albedo":
            img.colorspace_settings.name = "Non-Color"
        for m in ob.data.materials:
            nt = m.node_tree
            nt.nodes["BakeTo"].image = img
            nt.nodes.active = nt.nodes["BakeTo"]
            nt.links.new(nt.nodes[node].outputs[0], nt.nodes["Out"].inputs[0])
        scn.cycles.samples = smp
        scn.render.bake.margin = 6
        bpy.ops.object.bake(type=typ)
        if key == "orm" and tex > 2048:                # half size is plenty for shine, and saves 3 MB a gun
            img.scale(tex // 2, tex // 2)
        img.filepath_raw = f"{dest}/{name}_{key}.jpg"
        img.file_format = "JPEG"
        scn.render.image_settings.quality = 90
        img.save(quality=90)
        imgs[key] = img
        print("BAKED", key, flush=True)
    # the shipped material: just the three textures
    fm = bpy.data.materials.new(name)
    fm.use_nodes = True
    nt = fm.node_tree
    bs = nt.nodes["Principled BSDF"]

    def tx(k):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = imgs[k]
        return t
    nt.links.new(tx("albedo").outputs[0], bs.inputs["Base Color"])
    sp = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(tx("orm").outputs[0], sp.inputs[0])
    nt.links.new(sp.outputs[1], bs.inputs["Roughness"])
    nt.links.new(sp.outputs[2], bs.inputs["Metallic"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tx("normal").outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], bs.inputs["Normal"])
    gg = bpy.data.node_groups.new("glTF Material Output", "ShaderNodeTree")
    gg.interface.new_socket("Occlusion", in_out="INPUT", socket_type="NodeSocketFloat")
    go = nt.nodes.new("ShaderNodeGroup"); go.node_tree = gg
    nt.links.new(sp.outputs[0], go.inputs[0])
    ob.data.materials.clear()
    ob.data.materials.append(fm)
    ob.data.polygons.foreach_set("material_index", [0] * len(ob.data.polygons))
    # one mesh per moving part
    out = []
    ids = np.zeros(len(ob.data.polygons), int)
    ob.data.attributes["part"].data.foreach_get("value", ids)
    for i, n in enumerate(names):
        o = ob if i == len(names) - 1 else ob.copy()
        if o is not ob:
            o.data = ob.data.copy()
            scn.collection.objects.link(o)
        out.append((o, i, n))
    for o, i, n in out:
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        o.data.polygons.foreach_set("select", ids != i)
        if (ids != i).any():
            bpy.ops.object.mode_set(mode="EDIT")
            bpy.ops.mesh.select_mode(type="FACE")
            bpy.ops.object.mode_set(mode="OBJECT")
            o.data.polygons.foreach_set("select", ids != i)
            bpy.ops.object.mode_set(mode="EDIT")
            bpy.ops.mesh.delete(type="FACE")
            bpy.ops.object.mode_set(mode="OBJECT")
        o.data.attributes.remove(o.data.attributes["part"])
        o.name = o.data.name = n
    gm = bpy.data.materials.new("lens")
    gm.use_nodes = True
    b = gm.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (.012, .02, .035, 1)
    b.inputs["Roughness"].default_value = 0.08
    b.inputs["Metallic"].default_value = 0.6
    for o in glass:
        o.name = o.data.name = o["part"]
        o.data.materials.clear()
        o.data.materials.append(gm)
    for n, M in empties.items():
        e = bpy.data.objects.new(n, None)
        e.empty_display_size = 0.02
        e.matrix_world = M
        scn.collection.objects.link(e)
    for o in scn.objects:
        for k in list(o.keys()):
            del o[k]
    bpy.ops.object.select_all(action="DESELECT")
    bpy.ops.export_scene.gltf(filepath=f"{dest}/{name}.gltf", export_format="GLTF_SEPARATE", export_yup=True,
                              export_keep_originals=True, export_animations=False, export_apply=False, export_tangents=False)
    # Godot only re-imports when the .gltf itself changes, so note the geometry's fingerprint in it
    j = json.load(open(f"{dest}/{name}.gltf"))
    j["asset"]["extras"] = {"geometry": hashlib.md5(open(f"{dest}/{name}.bin", "rb").read()).hexdigest()}
    for m in j["materials"]:
        if m["name"] == name:
            t = TONE.get(name, 0.85)
            m["pbrMetallicRoughness"]["baseColorFactor"] = [t, t, t, 1]
    json.dump(j, open(f"{dest}/{name}.gltf", "w"), indent=1)
    tris = sum(len(o.data.loop_triangles) or sum(len(p.vertices) - 2 for p in o.data.polygons) for o in scn.objects if o.type == "MESH")
    print("EXPORTED", name, "tris", tris, "parts", names, "markers", sorted(empties))
    if preview_to:
        pts = [o.matrix_world @ V(c) for o in scn.objects if o.type == "MESH" for c in o.bound_box]
        lo = V([min(p[i] for p in pts) for i in range(3)]); hi = V([max(p[i] for p in pts) for i in range(3)])
        render_views(preview_to, lo, hi, ("R", "RQ"), (1400, 620), 24)
