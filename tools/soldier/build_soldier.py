"""
Builds the DEAD SIX soldier (the character every player plays as), entirely in Blender.

  MH_DATA=<makehuman/data> python3 build_soldier.py <out_dir> [--stage=mesh] [--preview]

Body, skeleton and skin weights come from the CC0 MakeHuman base (same loader as the
zombies). On top of that: a jacket and trousers whose folds come from a real cloth
simulation, full-finger gloves, boots, a plate carrier with pouches, belt, holster,
knee pads, and a helmet with headset and goggles. Everything is skinned to the same
skeleton, then baked to three texture sets (uniform, gear, head).

Saves <out>/soldier.blend. animate_soldier.py, build_fparms.py and solve_grips.py use it.
"""
import math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = sys.argv[1:]
OUT = os.path.abspath(ARGS[0])
sys.argv = ["build_soldier", "soldier", OUT]          # build_zombie reads the type from argv
sys.path.insert(0, os.path.join(HERE, "..", "zombies"))
import bpy, bmesh
from mathutils import Vector as V, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.noise import fractal, noise as pnoise
import build_zombie as bz

random.seed(41)
scene = None


# ------------------------------------------------------------------ small helpers
def new_obj(name, bm):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for p in me.polygons:
        p.use_smooth = True
    return ob


def activate(ob):
    for o in bpy.context.scene.objects:
        o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob


def apply_mod(ob, kind, **kw):
    m = ob.modifiers.new(kind, kind)
    for k, v in kw.items():
        setattr(m, k, v)
    activate(ob)
    bpy.ops.object.modifier_apply(modifier=m.name)


def smooth_bm(bm, verts, n, f=0.5):
    for _ in range(n):
        bmesh.ops.smooth_vert(bm, verts=verts, factor=f, use_axis_x=True, use_axis_y=True, use_axis_z=True)


def bvh_of(ob, keep=None):
    """Ray-cast tree of an object; keep(centre) can leave parts out (the arms, the other leg)."""
    return BVHTree.FromPolygons([v.co.copy() for v in ob.data.vertices],
                                [tuple(p.vertices) for p in ob.data.polygons if keep is None or keep(p.center)])


def weights_from(src, dst):
    """Copy skin weights from the closest point on another skinned mesh."""
    for g in src.vertex_groups:
        if g.name not in dst.vertex_groups:
            dst.vertex_groups.new(name=g.name)
    m = dst.modifiers.new("wt", "DATA_TRANSFER")
    m.object = src
    m.use_vert_data = True
    m.data_types_verts = {"VGROUP_WEIGHTS"}
    m.vert_mapping = "POLYINTERP_NEAREST"
    activate(dst)
    bpy.ops.object.modifier_apply(modifier="wt")


def move_weights(ob, start, to):
    """Give the weight of every bone whose name begins with `start` to another bone (per side)."""
    names = {g.index: g.name for g in ob.vertex_groups}
    for v in ob.data.vertices:
        for g in [(g.group, g.weight) for g in v.groups]:
            n = names[g[0]]
            if n.startswith(start) and g[1] > 0:
                ob.vertex_groups[g[0]].remove([v.index])
                ob.vertex_groups[f"{to}.{n[-1]}"].add([v.index], g[1], "ADD")


def rigid_weights(ob, table):
    """The whole object follows a few bones: {bone: weight}."""
    ob.vertex_groups.clear()
    ids = list(range(len(ob.data.vertices)))
    for b, w in table.items():
        ob.vertex_groups.new(name=b).add(ids, w, "REPLACE")


def average_weights(src, at, n=24):
    """Average skin weights of the n vertices of src closest to a point."""
    near = sorted(src.data.vertices, key=lambda v: (v.co - at).length_squared)[:n]
    acc = {}
    for v in near:
        for g in v.groups:
            nm = src.vertex_groups[g.group].name
            acc[nm] = acc.get(nm, 0) + g.weight
    top = sorted(acc.items(), key=lambda k: -k[1])[:4]
    s = sum(w for _, w in top)
    return {k: w / s for k, w in top}


# ------------------------------------------------------------------ garments
def region(body, keep, name, cuts=(), subdiv=1, offset=0.01, smooth=4):
    """Copy part of the body surface and turn it into a clean garment shell.
    cuts: (point, normal, test) planes; what's on the normal side is trimmed off."""
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != 0 or not all(keep(v.index, v.co) for v in f.verts)],
                     context="FACES")
    for p, n, test in cuts:
        fs = [f for f in bm.faces if test(f.calc_center_median())]
        geom = list({v for f in fs for v in f.verts}) + list({e for f in fs for e in f.edges}) + fs
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=p, plane_no=n, dist=1e-5)
        dead = [f for f in bm.faces if test(f.calc_center_median()) and (f.calc_center_median() - p).dot(n) > 0]
        bmesh.ops.delete(bm, geom=dead, context="FACES")
    # keep only the biggest connected piece
    seen, best = set(), []
    for f in bm.faces:
        if f in seen:
            continue
        st, isl = [f], []
        seen.add(f)
        while st:
            a = st.pop()
            isl.append(a)
            for e in a.edges:
                for b in e.link_faces:
                    if b not in seen:
                        seen.add(b)
                        st.append(b)
        if len(isl) > len(best):
            best = isl
    bs = set(best)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in bs], context="FACES")
    inner = [v for v in bm.verts if not v.is_boundary]
    smooth_bm(bm, inner, smooth)
    bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * (offset(v.co) if callable(offset) else offset)
    ob = new_obj(name, bm)
    ob.data.materials.clear()
    if subdiv:
        apply_mod(ob, "SUBSURF", levels=subdiv, render_levels=subdiv)
    return ob


def drape(ob, body, frames=30, grow=0.04, pin=None, stiff=8.0):
    """Let the garment settle over the body as cloth (a bit too big, so it folds)."""
    g = ob.vertex_groups.new(name="pin")
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    edge = {v.index for v in bm.verts if v.is_boundary}
    bm.free()
    for v in ob.data.vertices:
        w = 1.0 if v.index in edge else (pin(v.co) if pin else 0.0)
        if w > 0:
            g.add([v.index], w, "REPLACE")
    if not any(m.type == "COLLISION" for m in body.modifiers):
        body.modifiers.new("col", "COLLISION")
    body.collision.thickness_outer = 0.004
    body.collision.cloth_friction = 12
    c = ob.modifiers.new("cloth", "CLOTH")
    s = c.settings
    s.quality = 6
    s.mass = 0.25
    s.tension_stiffness = s.compression_stiffness = stiff
    s.shear_stiffness = stiff * 0.6
    s.bending_stiffness = 0.12
    s.air_damping = 2.0
    s.vertex_group_mass = "pin"
    s.pin_stiffness = 1.0
    s.shrink_min = -grow
    s.shrink_max = -grow
    s.effector_weights.gravity = 0.35
    c.collision_settings.use_collision = True
    c.collision_settings.distance_min = 0.004
    c.collision_settings.collision_quality = 3
    c.collision_settings.use_self_collision = False
    c.point_cache.frame_start, c.point_cache.frame_end = 1, frames
    scn = bpy.context.scene
    for f in range(1, frames + 1):
        scn.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    pts = [v.co.copy() for v in ob.evaluated_get(dg).data.vertices]
    ob.modifiers.remove(c)
    ob.vertex_groups.remove(g)
    scn.frame_set(1)
    for v, p in zip(ob.data.vertices, pts):
        v.co = p
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    smooth_bm(bm, [v for v in bm.verts if not v.is_boundary], 2, 0.4)
    bm.to_mesh(ob.data)
    bm.free()


def push_outside(ob, under, gap):
    """Keep every vertex at least `gap` outside another surface."""
    t = bvh_of(under)
    for v in ob.data.vertices:
        loc, n, _, d = t.find_nearest(v.co)
        if loc is None:
            continue
        s = (v.co - loc).dot(n)
        if s < gap:
            v.co += n * (gap - s)
    ob.data.update()


def hem(ob, depth=0.014, thick=0.004, bead=0.0025):
    """Turn the raw open edges in, so cuffs and collars look like folded cloth."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.normal_update()
    outside = {f: f.normal.copy() for f in bm.faces}
    rim = [v for v in bm.verts if v.is_boundary]
    beside = {v: [e.other_vert(v) for e in v.link_edges if e.is_boundary] for v in rim}
    for _ in range(12):                          # iron the cut edge flat along its own line
        pos = {v: v.co.lerp(sum((o.co for o in beside[v]), V()) / len(beside[v]), 0.5) for v in rim if beside[v]}
        for v, q in pos.items():
            v.co = q
    bm.normal_update()
    inward = {}
    for v in bm.verts:
        if v.is_boundary:
            nb = [e.other_vert(v) for e in v.link_edges if not e.is_boundary]
            d = sum(((o.co - v.co) for o in nb), V())
            inward[v] = (d.normalized() if d.length > 0 else V((0, 0, 1)), v.normal.copy())
    for _ in range(10):
        inward = {v: ((d + sum((inward[o][0] for o in beside[v]), V())).normalized(),
                      (n + sum((inward[o][1] for o in beside[v]), V())).normalized()) for v, (d, n) in inward.items()}
    edges = [e for e in bm.edges if e.is_boundary]
    prev = inward
    for off_in, off_n in ((-0.002, bead), (0.001, -thick), (depth, -thick)):
        r = bmesh.ops.extrude_edge_only(bm, edges=edges)
        nv = [g for g in r["geom"] if isinstance(g, bmesh.types.BMVert)]
        nxt = {}
        for v in nv:
            src = min((e.other_vert(v) for e in v.link_edges if e.other_vert(v) in prev), key=lambda o: (o.co - v.co).length)
            d, n = prev[src]
            base = src.co if prev is inward else src.co
            nxt[v] = (d, n)
            v.co = base + d * off_in + n * off_n
        prev = nxt
        edges = [e for e in bm.edges if e.is_boundary]
    was = {f: n for f, n in outside.items() if f.is_valid}
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if sum(1 if f.normal.dot(n) > 0 else -1 for f, n in was.items()) < 0:     # it can guess an open shell inside out
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    bm.to_mesh(ob.data)
    bm.free()
    for p in ob.data.polygons:
        p.use_smooth = True


# ------------------------------------------------------------------ hard gear pieces
def rbox(size, bevel=0.004, seg=2, taper=1.0, sub=0):
    """Rounded box centred at the origin; taper scales the top (z+) in x and y."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        k = taper if v.co.z > 0 else 1.0
        v.co = V((v.co.x * size[0] * k, v.co.y * size[1] * k, v.co.z * size[2]))
    if sub:
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=sub, use_grid_fill=True)
    sharp = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > 0.6]
    bmesh.ops.bevel(bm, geom=sharp, offset=min(bevel, min(size) * 0.45), segments=seg, profile=0.6, affect="EDGES")
    return bm


def tube(points, r, seg=8, close=False):
    bm = bmesh.new()
    rings = []
    n = len(points)
    for i, p in enumerate(points):
        a = points[(i - 1) % n] if (i > 0 or close) else p
        b = points[(i + 1) % n] if (i < n - 1 or close) else p
        t = (b - a).normalized()
        x = t.cross(V((0, 0, 1)) if abs(t.z) < 0.9 else V((0, 1, 0))).normalized()
        y = t.cross(x)
        rr = r[i] if isinstance(r, (list, tuple)) else r
        rings.append([bm.verts.new(p + (x * math.cos(k / seg * math.tau) + y * math.sin(k / seg * math.tau)) * rr) for k in range(seg)])
    for i in range(n if close else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for k in range(seg):
            bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
    if not close:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def lathe(profile, seg=24):
    """Spin (radius, height) pairs round Z."""
    bm = bmesh.new()
    rings = []
    for r, z in profile:
        rings.append([bm.verts.new((math.cos(k / seg * math.tau) * max(r, 1e-4), math.sin(k / seg * math.tau) * max(r, 1e-4), z)) for k in range(seg)])
    for a, b in zip(rings, rings[1:]):
        for k in range(seg):
            bm.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=2e-4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


class Gear:
    """Collects hard and soft kit pieces, each with a material tag and a weighting."""

    def __init__(self, body):
        self.body = body
        self.parts = []

    def add(self, name, bm, mat, at=None, normal=None, up=(0, 0, 1), roll=0.0, weights="avg", M=None):
        if M is None and at is not None:
            y = -V(normal if normal is not None else (0, -1, 0)).normalized()     # local -Y faces out
            z = (V(up) - y * V(up).dot(y)).normalized()
            x = y.cross(z)
            M = Matrix.Translation(V(at)) @ Matrix((x, y, z)).transposed().to_4x4() @ Matrix.Rotation(roll, 4, "Y")
        if M is not None:
            bm.transform(M)
        ob = new_obj(name, bm)
        ob["mat"] = mat
        if weights == "avg":
            c = sum((v.co for v in ob.data.vertices), V()) / len(ob.data.vertices)
            rigid_weights(ob, average_weights(self.body, c))
        elif weights == "skin":
            weights_from(self.body, ob)
        else:
            rigid_weights(ob, weights)
        self.parts.append(ob)
        return ob


exec(open(os.path.join(HERE, "soldier_gear.py")).read())
exec(open(os.path.join(HERE, "soldier_materials.py")).read())


# ------------------------------------------------------------------ main
def main():
    os.makedirs(OUT, exist_ok=True)
    bz.clear()
    bpy.context.scene.unit_settings.system = "METRIC"
    vs, vts, faces = bz.load_obj()
    bz.shape(vs)
    body, remap, scale, zmin = bz.build_mesh(vs, vts, faces)
    rig = bz.build_rig(body, vs, remap, scale, zmin)
    zmax = bz.write_masks(body, rig)
    parts = dress(body, rig, zmax)
    finish(body, rig, parts, zmax)
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/soldier.blend")
    if "--preview" in ARGS:
        preview(rig)


if __name__ == "__main__":
    main()
