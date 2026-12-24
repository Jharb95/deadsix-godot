"""
Builds the zombies that are in the game: body, real mouth, hair, ripped clothes and all textures.

  pip install bpy scipy pillow                (Python 3.13)
  git clone https://github.com/makehumancommunity/makehuman      (CC0 body shapes)
  MH_DATA=makehuman/makehuman/data python tools/zombies/remodel.py walker      (or: brute, runner, boss)

  --draft   half size textures and no .glb, for a quick look
  --look    also save preview pictures

The skeleton and the animations come from the .glb that is in the game now and are not changed, so
bake_swipes.gd doesn't need to run again. Only the meshes and textures are new.
The brute is the exception: brute.py moves his bones, so run bake_swipes.gd after changing his build.
The painting is in paint.py; this file makes the shapes.
"""
import json, math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
KIND = next((a for a in sys.argv[1:] if a in ("walker", "brute", "runner", "boss")), "walker")
DRAFT, LOOK = "--draft" in sys.argv, "--look" in sys.argv
PARTS = next((a[7:].split(",") for a in sys.argv if a.startswith("--only=")), None)     # skin,shirt,pants,hair
OUT = os.environ.get("OUT", f"/tmp/zombies/{KIND}")
GLB = os.path.join(HERE, f"../../assets/zombies/Zombie_{KIND}.glb")
os.makedirs(OUT, exist_ok=True)
sys.argv = ["build_zombie", KIND, OUT]              # build_zombie reads these when it's imported
sys.path.insert(0, HERE)
import bpy, bmesh
from mathutils import Vector as V, Matrix
from mathutils.bvhtree import BVHTree
from scipy.spatial import cKDTree
import build_zombie as bz
import boss_gear, brute, clothes, hair, paint
import remodel_kit as kit
from remodel_kit import arr, dominant, image, material, unroll
from looks import LOOKS

L = LOOKS[KIND]
BIG = 1024 if DRAFT else 2048
kit.BIG, kit.OUT, kit.KIND = BIG, OUT, KIND
bz.S.update(L.get("macro", {}))


# ================================================================ body
def body():
    """The MakeHuman body on the game's own skeleton, with a face that can open its mouth."""
    bz.clear()
    vs, vts, faces = bz.load_obj()
    bz.shape(vs)
    raw = [list(v) for v in vs]
    d = bz.MH + "/targets/"
    for name, w in L["face"].items():
        for n in ([name.replace("*", s) for s in ("l", "r", "left", "right")] if "*" in name else [name]):
            bz.apply_target(vs, f"{d}{n}.target", w)
    # keep the height exactly as it was: the face shapes must not move the feet or the top of the head
    for i in (max(range(len(raw)), key=lambda k: raw[k][1]), min(range(len(raw)), key=lambda k: raw[k][1])):
        vs[i][1] = raw[i][1]
    ob, remap, scale, zmin = bz.build_mesh(vs, vts, faces)
    bpy.ops.import_scene.gltf(filepath=GLB)
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for o in list(bpy.data.objects):
        if o not in (ob, rig):
            bpy.data.objects.remove(o)
    # the hair bones are made new each time (hair.py)
    extra = [b.name for b in rig.data.bones if b.name.startswith("hair")]
    if extra:
        bpy.context.view_layer.objects.active = rig
        bpy.ops.object.mode_set(mode="EDIT")
        for n in extra:
            rig.data.edit_bones.remove(rig.data.edit_bones[n])
        bpy.ops.object.mode_set(mode="OBJECT")
    # MakeHuman's skeleton has lip bones; ours doesn't. Each goes to the bone it hangs on, so the
    # upper lip stays with the skull and the lower lip drops with the jaw.
    bones = json.load(open(bz.MH + "/rigs/default.mhskel"))["bones"]
    weights = json.load(open(bz.MH + "/rigs/default_weights.mhw"))["weights"]
    for name, lst in weights.items():
        while name not in rig.data.bones:
            name = bones[name]["parent"]
        g = ob.vertex_groups.get(name) or ob.vertex_groups.new(name=name)
        for i, w in lst:
            if i in remap:
                g.add([remap[i]], w, "ADD")
    if "build" in L:
        L["height"] = brute.reshape(ob, rig, raw, bz.MH, scale, zmin, L["build"])
        scale *= L["build"]["size"]["head"][0]
        brute.posture(rig, L["posture"])
    parts = {}
    for g, idx, _ in faces:
        if g in bz.KEEP:
            parts.setdefault(g, set()).update(remap[i] for i in idx)
    co = arr(v.co for v in ob.data.vertices)
    pts = {k: co[list(v)] for k, v in parts.items()}
    return ob, rig, pts, scale


def occlusion(co, no, bvh, reach, rays=48, seed=1):
    """How open to the light each point is, 0..1."""
    rng = np.random.default_rng(seed)
    d = rng.standard_normal((rays, 3))
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    out = np.zeros(len(co), np.float32)
    dirs = [V(x) for x in d]
    for i in range(len(co)):
        n = V(no[i])
        o = V(co[i]) + n * 0.0015
        hit = tot = 0.0
        for r in dirs:
            k = r.dot(n)
            if k < 0:
                r, k = -r, -k
            tot += k
            h = bvh.ray_cast(o, r, reach)
            if h[0] is not None:
                hit += k * (1 - h[3] / reach)
        out[i] = 1 - hit / tot
    return out


def finish_skin(ob, rig, pts, scale):
    """Sorts the body into head and body parts, makes the skull rounder, and measures what the painter needs."""
    me = ob.data
    dom = dominant(ob)
    uv = me.uv_layers[0].data
    bm = bmesh.new()
    bm.from_mesh(me)
    ul = bm.loops.layers.uv.active
    bm.verts.ensure_lookup_table()
    # MakeHuman's eyes, teeth and tongue are only stand-ins: see parts() for ours
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != 0], context="FACES")
    mouth_tag = bm.faces.layers.int.new("inmouth")
    head_tag = bm.faces.layers.int.new("ishead")
    headish = ("head", "jaw", "neck01", "neck02", "neck03")
    for f in bm.faces:
        u = sum((l[ul].uv for l in f.loops), V((0, 0))) / len(f.loops)
        hd = all(dom[v.index] in headish for v in f.verts)
        f[mouth_tag] = int(u.x > 0.755 and u.y < 0.145 and hd)
        # on MakeHuman's texture map the left arm reaches into the head's corner
        arm = any(dom[v.index].startswith(("upperarm", "lowerarm", "wrist", "metacarpal", "finger", "shoulder", "clavicle")) for v in f.verts)
        f[head_tag] = int(f[mouth_tag] or (u.x > 0.64 and u.y > 0.145 and not arm) or (u.x < 0.155 and 0.5 < u.y < 0.66 and hd))
    eye_z = pts["helper-l-eye"][:, 2].mean()
    skull = {e for f in bm.faces if f[head_tag] and not f[mouth_tag] and f.calc_center_median().z > eye_z + 0.035 for e in f.edges}
    bmesh.ops.subdivide_edges(bm, edges=list(skull), cuts=1, use_grid_fill=True, smooth=1.0)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    # the head gets a texture of its own: slide its islands apart and blow them up
    for f in bm.faces:
        f.smooth = True
        if not f[head_tag]:
            f.material_index = 1
            continue
        f.material_index = 0
        u = sum((l[ul].uv for l in f.loops), V((0, 0))) / len(f.loops)
        for l in f.loops:
            x, y = l[ul].uv
            if f[mouth_tag]:
                l[ul].uv = (0.56 + (x - 0.755) * 1.4, 0.03 + (y - 0.005) * 1.4)
            elif u.x > 0.6:
                l[ul].uv = (0.01 + (x - 0.638) * 1.42, 0.01 + (y - 0.14) * 1.42)
            else:
                l[ul].uv = (0.56 + (x - 0.005) * 2.6, 0.32 + (y - 0.54) * 2.6)
    bm.to_mesh(me)
    bm.free()
    me.update()
    co, no = arr(v.co for v in me.vertices), arr(v.normal for v in me.vertices)
    dom = dominant(ob)
    bvh = BVHTree.FromObject(ob, bpy.context.evaluated_depsgraph_get())
    m = {"shade": occlusion(co, no, bvh, 0.05)}
    m["shade"] = np.clip((m["shade"] - 0.25) / 0.6, 0, 1)
    m["hand"] = np.array([d.startswith(("finger", "metacarpal", "wrist")) for d in dom], np.float32)
    m["foot"] = np.array([d.startswith(("foot", "toe")) for d in dom], np.float32)
    e = np.array([x.vertices[:] for x in me.edges])
    for k in ("hand", "foot"):                    # fade out toward the arm and the shin
        for _ in range(8):
            s, c = np.zeros(len(co)), np.zeros(len(co))
            for a, b in ((0, 1), (1, 0)):
                np.add.at(s, e[:, a], m[k][e[:, b]])
                np.add.at(c, e[:, a], 1)
            m[k] = (0.4 * m[k] + 0.6 * s / np.maximum(c, 1)).astype(np.float32)
    tips = [rig.data.bones[b.name] for b in rig.data.bones if b.name.startswith("finger") and "-3" in b.name]
    nail = np.zeros(len(co), np.float32)
    ix = {d: i for i, d in enumerate(sorted(set(dom)))}
    di = np.array([ix[d] for d in dom])
    for b in tips:
        near = co[di == ix[b.name]] if b.name in ix else ()
        if len(near):
            h = arr([b.head_local])[0]
            far = near[np.argsort(-np.linalg.norm(near - h, axis=1))[:6]].mean(0)
            r = np.linalg.norm(co - far, axis=1)
            nail = np.maximum(nail, np.clip(1 - r / 0.009, 0, 1) * (di == ix[b.name]))
    m["nail"] = np.clip(nail * 2, 0, 1)
    inside = set()
    for p in me.polygons:
        if p.material_index == 0 and me.attributes["inmouth"].data[p.index].value:
            inside.update(p.vertices)
    m["mouth"] = np.array([float(i in inside) for i in range(len(co))], np.float32)
    # where hair grows
    ez = eye_z
    ey = pts["helper-l-eye"][:, 1].mean()
    x, y, z = np.abs(co[:, 0]), co[:, 1], co[:, 2]
    line = ez + 0.052 * scale - np.maximum(0, y - ey - 0.03) * 0.75
    line = np.where((x > 0.055) & (y < ey + 0.075), np.maximum(line, ez + 0.026), line)
    low = np.where(y > ey + 0.105, ez - 0.085 * scale, line)
    ear = (x > 0.071 * scale) & (np.abs(z - (ez - 0.012)) < 0.04) & (y > ey + 0.05) & (y < ey + 0.115)
    hd = np.array([d in ("head", "neck03", "neck02") for d in dom])
    m["scalp"] = (np.clip((z - np.minimum(line, low)) / 0.012, 0, 1) * hd * ~ear * (1 - m["mouth"])).astype(np.float32)
    ob["scale"] = scale
    return co, no, m, bvh


# ================================================================ teeth, gums, tongue, eyes
def atlas_uv(cell, u, v):
    cx, cy = {"eye": (0, 1), "tooth": (1, 1), "gum": (0, 0), "tongue": (1, 0)}[cell]
    return ((cx + 0.02 + 0.96 * min(1, max(0, u))) / 2, (cy + 0.02 + 0.96 * min(1, max(0, v))) / 2)


def parts(rig, pts, old_tongue):
    """Every tooth is its own little shape, set along the jaw. Uppers follow the skull, lowers the jaw."""
    rng = np.random.default_rng(L["seed"])
    bm = bmesh.new()
    ul = bm.loops.layers.uv.new("UV")
    dl = bm.verts.layers.deform.verify()
    HEAD, JAW = 0, 1

    def grid(rows, cell, bone, closed=True, uvf=None):
        """Skin a stack of rings."""
        R = [[bm.verts.new(p) for p in r] for r in rows]
        n = len(rows[0])
        for r in R:
            for v in r:
                v[dl][bone] = 1.0
        for i in range(len(R) - 1):
            for j in range(n if closed else n - 1):
                k = (j + 1) % n
                f = bm.faces.new((R[i][j], R[i][k], R[i + 1][k], R[i + 1][j]))
                f.smooth = True
                for l, (a, b) in zip(f.loops, ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))):
                    l[ul].uv = atlas_uv(cell, *(uvf(a, b) if uvf else (b / n, 1 - a / (len(R) - 1))))
        return R

    def cap(ring, cell, uv):
        f = bm.faces.new(ring)
        f.smooth = True
        for l in f.loops:
            l[ul].uv = atlas_uv(cell, *uv)

    widths = [8.6, 6.8, 7.8, 7.0, 6.8, 10.0, 9.6]
    lowers = [5.4, 5.9, 6.9, 7.0, 7.1, 11.0, 10.4]
    for upper, w, bone, src in ((True, widths, HEAD, "helper-upper-teeth"), (False, lowers, JAW, "helper-lower-teeth")):
        p = pts[src]
        front = p[np.abs(p[:, 0]) < 0.004]
        a, y0, D = p[:, 0].max() - 0.0085, p[:, 1].min() + 0.0015, np.ptp(p[:, 1]) - 0.004
        zg, zt = (front[:, 2].max() - 0.0065, front[:, 2].min() - 0.0045) if upper else (front[:, 2].min() + 0.0065, front[:, 2].max() + 0.0030)
        th = np.linspace(-1.45, 1.45, 400)
        arch = np.stack([a * np.sign(np.sin(th)) * np.abs(np.sin(th)) ** 0.85, y0 + D * (1 - np.cos(th)) ** 0.9], 1)
        s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(arch, axis=0), axis=1))])
        s -= s[-1] / 2
        at = lambda t: np.array([np.interp(t, s, arch[:, 0]), np.interp(t, s, arch[:, 1])])
        fit = (s[-1] * 0.97) / sum(w)
        up = 1 if upper else -1
        for side in (-1, 1):
            t = 0.0
            for i, ww in enumerate(w):
                wide = ww * fit
                c = t + wide / 2
                t += wide
                if rng.random() < L["lost_teeth"] and i > 0:
                    continue
                m = at(c * side)
                e = at(c * side + 0.0005) - at(c * side - 0.0005)
                tan = V((e[0], e[1], 0)).normalized()
                out = V((tan.y, -tan.x, 0))
                if out.y > 0.3 or out.dot(V((m[0], m[1] - y0 - D, 0))) < 0:
                    out = -out
                tilt = V((0, 0, 1)) + tan * rng.normal(0, 0.09) + out * rng.normal(0.05 * up, 0.07)
                size = abs(zg - zt) * (1.12 if i == 2 else 1.0 if i < 3 else 0.86) * rng.uniform(0.86, 1.05)
                if rng.random() < 0.09:
                    size *= rng.uniform(0.45, 0.75)            # broken off
                fang = L.get("fangs")
                if fang:
                    size *= fang[i] * rng.uniform(0.8, 1.25)
                deep = 0.0056 if i < 2 else 0.0066 if i == 2 else 0.0085
                rows = []
                u0 = rng.random() * 0.75
                for q, (h, sx, sy, off) in enumerate(((-0.25, 0.68, 0.8, -0.0006), (0.08, 0.86, 1.0, 0.0002), (0.45, 0.98, 0.95, 0.0005),
                                                      (0.8, 0.95, 0.66 if i < 3 else 0.95, 0.0002), (1.0, (0.45 if i == 2 else 0.84), 0.3 if i < 3 else 0.7, -0.0004))):
                    if fang:                                   # pointed, and a little apart
                        sx, sy = sx * (0.92, 0.92, 0.80, 0.42, 0.06)[q], sy * (1, 1, 0.95, 0.65, 0.15)[q]
                    ring = []
                    cz = zg + (zt - zg) / abs(zt - zg) * size * h
                    for k in range(8):
                        an = (k + 0.5) / 8 * math.tau
                        cx, cy = math.cos(an), math.sin(an)
                        cx, cy = math.copysign(abs(cx) ** 0.6, cx), math.copysign(abs(cy) ** 0.7, cy)
                        base = V((m[0], m[1], cz)) + tilt * 0 + (tan * tilt.dot(tan) + out * tilt.dot(out)) * (cz - zg)
                        ring.append(base + tan * cx * wide * 0.49 * sx + out * (cy * deep * 0.5 * sy + off))
                    rows.append(ring)
                R = grid(rows, "tooth", bone, uvf=lambda a_, b_: (u0 + 0.22 * abs((b_ % 8) / 4 - 1), 1 - a_ / 4 if fang else a_ / 4))
                cap(R[-1], "tooth", (u0 + 0.1, 0.99))
        # gums: a lumpy band the teeth sit in
        rows = []
        J = 41
        for dz, o in ((0.0085, -0.0052), (0.0065, 0.0010), (0.0022, 0.0030), (-0.0006, 0.0024), (-0.0012, 0.0002), (0.0, -0.0040), (0.0060, -0.0062)):
            r = []
            for j in range(J):
                t = (j / (J - 1) - 0.5) * s[-1] * 1.02
                m = at(t)
                e = at(t + 0.0008) - at(t - 0.0008)
                tan = V((e[0], e[1], 0)).normalized()
                out = V((tan.y, -tan.x, 0))
                if out.dot(V((m[0], m[1] - y0 - D, 0))) < 0:
                    out = -out
                bump = 0.0009 * math.sin(j * 2.4) if dz < 0.004 else 0
                r.append(V((m[0], m[1], zg + up * (dz + bump))) + out * o)
            rows.append(r)
        grid(rows, "gum", bone, closed=False, uvf=lambda a_, b_: (b_ / (J - 1), a_ / 6))
    # tongue: MakeHuman's own, dried up
    tv, tf = old_tongue
    c = tv.mean(0)
    tv = c + (tv - c) * np.array([0.82, 0.86, 0.72]) + np.array([0, 0.004, -0.0025])
    lo, hi = tv.min(0), tv.max(0)
    bv = [bm.verts.new(p) for p in tv]
    for v in bv:
        v[dl][JAW] = 1.0
    for f in tf:
        f = bm.faces.new([bv[i] for i in f])
        f.smooth = True
        for l in f.loops:
            q = (np.array(l.vert.co) - lo) / (hi - lo)
            l[ul].uv = atlas_uv("tongue", q[0], q[1])
    # eyes
    for k in ("helper-l-eye", "helper-r-eye"):
        p = pts[k]
        c, r = (p.min(0) + p.max(0)) / 2, np.ptp(p[:, 0]) / 2
        look = V((rng.normal(0, 0.05), -1, rng.normal(0.02, 0.05))).normalized()
        q = V((0, -1, 0)).rotation_difference(look).to_matrix()
        rows = []
        for i in range(9):
            a_ = i / 8 * 1.75 + 0.02
            bulge = 1.035 if i < 2 else 1.0
            rows.append([V(c) + q @ V((math.sin(a_) * math.cos(b), -math.cos(a_) * bulge, math.sin(a_) * math.sin(b))) * r * 0.985
                         for b in (j / 20 * math.tau for j in range(20))])
        R = grid(rows, "eye", HEAD, uvf=lambda a_, b_: (0.5 + 0.5 * (a_ / 8) * math.cos(b_ / 20 * math.tau), 0.5 + 0.5 * (a_ / 8) * math.sin(b_ / 20 * math.tau)))
        cap(R[0], "eye", (0.5, 0.5))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new("Mouth")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("Mouth", me)
    bpy.context.scene.collection.objects.link(ob)
    ob.vertex_groups.new(name="head")
    ob.vertex_groups.new(name="jaw")
    return ob


def paint_skin(ob, co, no, m, spec):
    old = L["tone"]
    for slot, name in ((0, "head"), (1, "body")):
        keys = ("shade", "hand", "foot", "nail", "scalp", "mouth") + (("gx", "gy", "gz", "cav") if "veins" in spec else ())
        maps, mask = unroll(ob, np.concatenate([co, no, np.stack([m[k] for k in keys], 1)], 1), BIG, slot)
        px = maps[mask]
        c, h, r = paint.skin(px[:, :3], px[:, 3:6], old, {k: px[:, 6 + i] for i, k in enumerate(keys)}, L["seed"], spec, slot == 0)
        C, H, R = (np.zeros((BIG, BIG) + s, np.float32) for s in ((3,), (), ()))
        C[mask], H[mask], R[mask] = c, h, r
        n = paint.normal_map(H, maps[:, :, :3], mask, 1.15)
        ob.data.materials.append(material(f"Zombie_{name}", image(f"{name}_albedo", paint.dither(paint.spread(C, mask))),
                                          image(f"{name}_orm", paint.orm(paint.spread(R, mask)), True), image(f"{name}_normal", n, True)))


# ================================================================ main
def bind(ob, rig):
    for mod in list(ob.modifiers):
        ob.modifiers.remove(mod)
    ob.parent = rig
    ob.modifiers.new("Armature", "ARMATURE").object = rig


def look(rig, objs):
    """Preview pictures in a pose from the game."""
    act = next((a for a in bpy.data.actions if a.name.startswith("Idle")), None)
    ad = rig.animation_data
    for t in ad.nla_tracks:
        t.mute = True
    ad.action = act
    if act and act.slots:
        ad.action_slot = act.slots[0]
    scn = bpy.context.scene
    scn.frame_set(20)
    cam = bz.setup_render((620, 960))
    scn.cycles.samples = 20
    scn.cycles.transparent_max_bounces = 40
    h = L["height"]
    bz.shoot(cam, (1.1, -3.4, 1.1), (0, -0.1, h * 0.5), 50, f"{OUT}/look_front.png")
    bz.shoot(cam, (-1.3, 3.2, 1.3), (0, -0.1, h * 0.5), 50, f"{OUT}/look_back.png")
    bz.shoot(cam, (3.4, -0.9, 1.2), (0, -0.1, h * 0.5), 50, f"{OUT}/look_side.png")
    scn.render.resolution_x, scn.render.resolution_y = 760, 800
    B = rig.pose.bones["head"]
    R = B.matrix.to_3x3() @ rig.data.bones["head"].matrix_local.to_3x3().inverted()
    c = B.head + R @ V((0, -0.05, 0.035))
    bz.shoot(cam, c + R @ V((0.25, -0.72, 0.02)), c, 68, f"{OUT}/look_face.png")
    J = rig.pose.bones["jaw"]
    keep = J.matrix.copy()
    ad.action = None
    ax = (R @ V((1, 0, 0))).normalized()
    J.matrix = Matrix.Translation(J.head) @ Matrix.Rotation(math.radians(20), 4, ax) @ Matrix.Translation(-J.head) @ keep
    bpy.context.view_layer.update()
    bz.shoot(cam, c + R @ V((-0.12, -0.62, -0.02)), c + R @ V((0, 0, -0.02)), 85, f"{OUT}/look_mouth.png")
    J.matrix = keep


def main():
    ob, rig, pts, scale = body()
    tongue = [p for p in ob.data.polygons if p.material_index == 3]
    ids = sorted({i for p in tongue for i in p.vertices})
    where = {v: i for i, v in enumerate(ids)}
    old_tongue = (arr(ob.data.vertices[i].co for i in ids), [[where[i] for i in p.vertices] for p in tongue])
    mouth_ob = parts(rig, pts, old_tongue)
    if "flayed" in L:
        flay = [dict(at=(np.array(pts["helper-upper-teeth"]).mean(0) * (0, 1, 1) if b == "mouth" else np.array(rig.data.bones[b].head_local)) + np.array(p), size=s, deep=d, ragged=r)
                for b, p, s, d, r in L["flayed"]]
        brute.dig(ob, dict(flayed=flay, seed=L["seed"]))
    co, no, m, bvh = finish_skin(ob, rig, pts, scale)
    eye = lambda k: (pts[k].min(0) + pts[k].max(0)) / 2
    up, lo = pts["helper-upper-teeth"], pts["helper-lower-teeth"]
    lipz = (up[np.abs(up[:, 0]) < 0.004][:, 2].min() + lo[np.abs(lo[:, 0]) < 0.004][:, 2].max()) / 2 + 0.001
    mouth = np.array([0, up[:, 1].min() - 0.011, lipz], np.float32)
    H = L["height"]
    spec = dict(eyeL=eye("helper-l-eye"), eyeR=eye("helper-r-eye"), mouth=mouth, scale=scale, height=H, gore=L["gore"], hair=L["hair_dark"],
                ribs=L.get("ribs"), brow=L.get("brow", 0.7),
                wounds=[((np.array(p) * scale + mouth) if where_ == "face" else np.array(p) * H, r) for where_, p, r in L["wounds"]])
    spec["seed"] = L["seed"]
    if "veins" in L:
        P, R = brute.veins(ob, rig, co, no, H, L["seed"], L["veins"])
        spec["veins"] = (cKDTree(P), R)
        spec["flayed"] = flay
        m["gx"], m["gy"], m["gz"] = brute.grain(ob, rig).T
        m["shade"] = 0.3 + 0.7 * m["shade"]
        m["cav"] = clothes.creases(ob.data, co, no)
        brute.claws(rig, ob, mouth_ob, atlas_uv, L["claws"], L["seed"])
    m["scalp"] = L["scalp"](co, m["scalp"], paint)
    ctx = dict(looks=L, ob=ob, rig=rig, co=co, no=no, m=m, bvh=bvh, spec=spec, scale=scale, pts=pts)
    want = lambda k: PARTS is None or k in PARTS
    objs = [ob, mouth_ob]
    if want("skin"):
        paint_skin(ob, co, no, m, spec)
    a, r, n = paint.parts_atlas(512 if DRAFT else 1024, L["seed"], L["iris"])
    mouth_ob.data.materials.append(material("Zombie_mouth", image("mouth_albedo", a), image("mouth_orm", paint.orm(r), True), image("mouth_normal", n, True)))
    if want("hair") and "cards" in L:
        objs += hair.make(ctx)
    if want("pants") or want("shirt"):
        objs += clothes.make(ctx, want)
    if KIND == "boss":
        objs.append(boss_gear.apron(ctx, objs))
    for o in objs:
        bind(o, rig)
    print("TRIS", {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs})
    if LOOK:
        look(rig, objs)
    if not DRAFT:
        export(rig, objs)


def export(rig, objs):
    clean = lambda t: t.name.split(".")[0]
    for o in list(bpy.data.objects):
        if o not in objs and o is not rig:
            bpy.data.objects.remove(o)
    for a in ("inmouth", "ishead"):
        if a in objs[0].data.attributes:
            objs[0].data.attributes.remove(objs[0].data.attributes[a])
    if rig.animation_data:
        rig.animation_data.action = None
        for t in rig.animation_data.nla_tracks:
            t.mute = False
    for p in rig.pose.bones:
        p.matrix_basis.identity()
    for a in bpy.data.actions:                            # no leftovers for bones that are gone
        for layer in a.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    for c in [c for c in bag.fcurves if '"hair' in c.data_path]:
                        bag.fcurves.remove(c)
    keep = {m for o in objs for m in o.data.materials}
    for m in [m for m in bpy.data.materials if m not in keep]:
        bpy.data.materials.remove(m)
    for m in keep:
        m.name = clean(m)
    bpy.ops.export_scene.gltf(filepath=GLB, export_format="GLB", export_animation_mode="NLA_TRACKS", export_image_format="AUTO",
                              export_skins=True, export_yup=True, export_extras="posture" in L, export_optimize_animation_size=True, export_vertex_color="MATERIAL")
    print("EXPORTED", GLB)


if __name__ == "__main__":
    main()
