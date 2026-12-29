"""
Builds the DEAD SIX base bodies: one woman and one man, in plain underwear, with no outfit.
Outfits and hairstyles are separate models that go on top of these (see README, "Player bodies").

  pip install bpy scipy pillow numpy           (Python 3.11)
  git clone https://github.com/makehumancommunity/makehuman      (CC0 body shapes)
  MH_DATA=makehuman/makehuman/data python tools/soldier/build_body.py female <out_dir> [--look] [--draft]

The body, skeleton and skin weights come from the CC0 MakeHuman base, the same one the soldier
and the zombies stand on, so every animation in the game still fits. What a body looks like is
all in body_looks.py; the painting of the skin is in body_paint.py.
"""
import math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ARGV = sys.argv[:]
KIND = next((a for a in sys.argv[1:] if a in ("female", "male")), "female")
OUT = os.path.abspath(next((a for a in sys.argv[2:] if not a.startswith("--")), f"out/{KIND}"))
LOOK, DRAFT, FLAT = "--look" in sys.argv, "--draft" in sys.argv, "--flat" in sys.argv
os.makedirs(OUT, exist_ok=True)
sys.argv = ["build_zombie", "soldier", OUT]            # build_zombie reads these when it's imported
sys.path.insert(0, os.path.join(HERE, "..", "zombies"))
sys.path.insert(0, HERE)
import bpy, bmesh
from mathutils import Vector as V, Matrix
from mathutils.bvhtree import BVHTree
import build_zombie as bz
import paint
import remodel_kit as kit
from remodel_kit import arr, dominant, unroll
import body_paint
from body_looks import LOOKS

L = LOOKS[KIND]
BIG = 2048
kit.BIG, kit.OUT, kit.KIND = BIG, OUT, KIND
bz.S.update(height=L["height"])
MATS = ["skin", "eye", "teeth", "mouth", "lash"]
KEEP = dict(bz.KEEP)
for side in "lr":
    for k in "12":
        KEEP[f"helper-{side}-eyelashes-{k}"] = "lash"


# ================================================================ shape
def tri(v):
    return {"min": max(0.0, 1 - v * 2), "average": 1 - abs(v - 0.5) * 2, "max": max(0.0, v * 2 - 1)}


def shape(vs):
    """MakeHuman's big sliders (sex, muscle, weight, ideal proportions, bust), then the small ones from body_looks."""
    d = f"{bz.MH}/targets"
    g = {"female": 1.0 - L["gender"], "male": L["gender"]}
    mus, wei = tri(L["muscle"]), tri(L["weight"])
    for gn, gw in g.items():
        for race, rw in L["race"].items():
            bz.apply_target(vs, f"{d}/macrodetails/{race}-{gn}-young.target", gw * rw)
        for mn, mw in mus.items():
            for wn, ww in wei.items():
                w = gw * mw * ww
                bz.apply_target(vs, f"{d}/macrodetails/universal-{gn}-young-{mn}muscle-{wn}weight.target", w)
                bz.apply_target(vs, f"{d}/macrodetails/proportions/{gn}-young-{mn}muscle-{wn}weight-idealproportions.target", w * L["ideal"])
                if gn == "female":
                    for cn, cw in tri(L["cup"]).items():
                        for fn, fw in tri(L["firm"]).items():
                            bz.apply_target(vs, f"{d}/breast/female-young-{mn}muscle-{wn}weight-{cn}cup-{fn}firmness.target", w * cw * fw)
    for name, w in L["shape"].items():
        for n in ([name.replace("*", s) for s in ("l", "r", "left", "right")] if "*" in name else [name]):
            bz.apply_target(vs, f"{d}/{n}.target", w)


def build_mesh(vs, vts, faces):
    to_b = lambda v: V((v[0] * 0.1, -v[2] * 0.1, v[1] * 0.1))     # MakeHuman: decimetres, Y up -> metres, Z up
    polys = [(g, idx, uv) for g, idx, uv in faces if g in KEEP]
    used = sorted({i for _, idx, _ in polys for i in idx})
    remap = {o: n for n, o in enumerate(used)}
    me = bpy.data.meshes.new("Body")
    me.from_pydata([to_b(vs[i]) for i in used], [], [[remap[i] for i in idx] for _, idx, _ in polys])
    uvl = me.uv_layers.new(name="UV")
    li = 0
    for pi, (g, idx, uv) in enumerate(polys):
        me.polygons[pi].material_index = MATS.index(KEEP[g])
        me.polygons[pi].use_smooth = True
        for k in range(len(idx)):
            uvl.data[li].uv = vts[uv[k]] if uv[k] >= 0 else (0, 0)
            li += 1
    me.update()
    ob = bpy.data.objects.new("Body", me)
    bpy.context.scene.collection.objects.link(ob)
    skin = {i for p in me.polygons if p.material_index == 0 for i in p.vertices}
    zs = [me.vertices[i].co.z for i in skin]
    zmin, s = min(zs), L["height"] / (max(zs) - min(zs))
    for v in me.vertices:
        v.co = V((v.co.x, v.co.y, v.co.z - zmin)) * s
    groups = {}
    for (g, idx, _) in polys:
        groups.setdefault(g, set()).update(remap[i] for i in idx)
    return ob, remap, s, zmin, groups


# ================================================================ face landmarks
def landmarks(ob, groups):
    co = arr(v.co for v in ob.data.vertices)
    part = lambda g: co[sorted(groups[g])]
    eye = lambda g: (part(g).min(0) + part(g).max(0)) / 2
    up, lo = part("helper-upper-teeth"), part("helper-lower-teeth")
    eL, eR = eye("helper-l-eye"), eye("helper-r-eye")
    if eL[0] < eR[0]:
        eL, eR = eR, eL
    skin = co[sorted(groups["body"])]
    mid = skin[(np.abs(skin[:, 0]) < 0.004) & (skin[:, 2] > lo[:, 2].min() - 0.03) & (skin[:, 2] < eL[2] + 0.03)]
    # the lip line: in the profile of the face the lips stick out and the line where they meet dips back in
    band = mid[(mid[:, 2] > lo[:, 2].min()) & (mid[:, 2] < up[:, 2].max())]
    front = mid[mid[:, 1] < up[:, 1].min() + 0.004]
    lipz = (up[np.abs(up[:, 0]) < 0.004][:, 2].min() + lo[np.abs(lo[:, 0]) < 0.004][:, 2].max()) / 2
    tip = mid[np.argmin(mid[:, 1])]
    r = float((part("helper-l-eye").max(0) - part("helper-l-eye").min(0)).max() / 2)
    return dict(eyeL=eL, eyeR=eR, eye_r=r, lipz=float(lipz), lipy=float(front[np.abs(front[:, 2] - lipz) < 0.012][:, 1].min()),
                nose=tip, face=(eL[0] - eR[0]) / 0.064)                # face = how big this face is next to an average one


# ================================================================ eyes
def eye_uvs(ob, groups, pts):
    """The eyes get a picture of their own: looked at from the front, the iris in the middle."""
    me = ob.data
    uv = me.uv_layers[0].data
    for p in me.polygons:
        if p.material_index != 1:
            continue
        c = pts["eyeL"] if p.center.x > 0 else pts["eyeR"]
        for li in p.loop_indices:
            d = (np.array(me.vertices[me.loops[li].vertex_index].co) - c) / pts["eye_r"]
            back = d[1] > 0.15
            uv[li].uv = (0.5 + d[0] * 0.5, 0.5 + d[2] * 0.5) if not back else (0.03, 0.03)


# ================================================================ underwear
def shell(body, keep, name, cuts, lift=0.003, smooth=6, sub=1):
    """A piece of cloth cut from the body's own surface: cuts are (point, normal) planes; keep(p) says what stays."""
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != 0], context="FACES")
    for p, n in cuts:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=p, plane_no=n, dist=1e-5)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not keep(f.calc_center_median())], context="FACES")
    seen, best = set(), []
    for f in bm.faces:                               # only the biggest piece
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
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    me.materials.clear()
    if sub:
        m = ob.modifiers.new("s", "SUBSURF")
        m.levels = sub
        m.boundary_smooth = "PRESERVE_CORNERS"
        bpy.context.view_layer.objects.active = ob
        for o in bpy.context.scene.objects:
            o.select_set(o == ob)
        bpy.ops.object.modifier_apply(modifier="s")
    # stretched cloth: it pulls straight over the hollows and lies on the rest
    tree = BVHTree.FromObject(body, bpy.context.evaluated_depsgraph_get())
    bm = bmesh.new()
    bm.from_mesh(me)
    inner = [v for v in bm.verts if not v.is_boundary]
    rim = [v for v in bm.verts if v.is_boundary]
    for _ in range(smooth):
        bmesh.ops.smooth_vert(bm, verts=inner, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        for v in inner:
            loc, n, _, _ = tree.find_nearest(v.co)
            if loc is not None:
                s = (v.co - loc).dot(n)
                if s < lift:
                    v.co += n * (lift - s)
    for v in rim:
        loc, n, _, _ = tree.find_nearest(v.co)
        v.co = loc + n * lift * 0.6
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    so = ob.modifiers.new("t", "SOLIDIFY")
    so.thickness, so.offset = 0.0025, -1
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.scene.objects:
        o.select_set(o == ob)
    bpy.ops.object.modifier_apply(modifier="t")
    for g in body.vertex_groups:
        ob.vertex_groups.new(name=g.name)
    dt = ob.modifiers.new("wt", "DATA_TRANSFER")
    dt.object, dt.use_vert_data, dt.data_types_verts, dt.vert_mapping = body, True, {"VGROUP_WEIGHTS"}, "POLYINTERP_NEAREST"
    bpy.ops.object.modifier_apply(modifier="wt")
    return ob


def underwear(body, rig):
    B = rig.data.bones
    H = L["height"]
    hipL = B["upperleg01.L"].head_local
    co = arr(v.co for v in body.data.vertices)
    crotch = float(co[(np.abs(co[:, 0]) < 0.006) & (co[:, 2] < hipL.z) & (co[:, 2] > hipL.z - 0.2)][:, 2].min())
    U = L["underwear"]
    out = []
    waist = crotch + U["rise"]
    if U["legs"] == "brief":                              # cut high over the hips
        k = U["cut"]
        nL, nR = V((k, 0, -1)).normalized(), V((-k, 0, -1)).normalized()
        c = V((0, 0, crotch - 0.03))
        keep = lambda p: p.z < waist and (p - c).dot(nL) < 0 and (p - c).dot(nR) < 0 and abs(p.x) < 0.3
        cuts = [(V((0, 0, waist)), V((0, 0, 1))), (c, nL), (c, nR)]
    else:                                                 # short legs
        low = crotch - U["leg"]
        keep = lambda p: low < p.z < waist and abs(p.x) < 0.3
        cuts = [(V((0, 0, waist)), V((0, 0, 1))), (V((0, 0, low)), V((0, 0, -1)))]
    out.append(shell(body, keep, "Briefs", cuts))
    out[-1]["band"] = waist
    if U.get("top"):
        T = U["top"]
        sh = B["upperarm01.L"].head_local
        chest = co[(np.abs(co[:, 0]) < 0.12) & (co[:, 2] > sh.z - 0.25) & (co[:, 2] < sh.z - 0.03) & (co[:, 1] < 0)]
        bust = chest[np.argmin(chest[:, 1])]                      # the point of the bust
        under, neck = float(bust[2]) - T["below"], float(bust[2]) + T["neck"]
        arm = [(V((s * (sh.x - T["strap_out"]), 0, sh.z + 0.02)), V((s * 1.0, 0, 0.4)).normalized()) for s in (1, -1)]
        yf = float(bust[1])
        low = [(V((0, yf, neck)), V((s * T["v"], -T["back"], 1)).normalized()) for s in (1, -1)]     # a V, lower in front than behind
        side = [(V((s * T["neck_w"], 0, neck)), V((-s, 0, 0.1)).normalized()) for s in (1, -1)]

        def keep(p):
            if p.z < under or abs(p.x) > sh.x + 0.03:
                return False
            if any((p - c).dot(n) > 0 for c, n in arm):
                return False
            return not all((p - c).dot(n) > 0 for c, n in low + side)
        cuts = [(V((0, 0, under)), V((0, 0, -1)))] + arm + low + side
        out.append(shell(body, keep, "Top", cuts, smooth=10))
        out[-1]["band"] = -under
    for o in out:
        o.parent = rig
        o.modifiers.new("Armature", "ARMATURE").object = rig
    return out


# ================================================================ materials
def occlusion(co, no, bvh, reach, rays=32, seed=1):
    """How open to the light each point is, 0..1 (as in tools/zombies/remodel.py)."""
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


def cloth_painted(o, U, band):
    """Underwear gets pictures of its own, painted like the skin."""
    bz.uv_unwrap(o)
    me = o.data
    co, no = arr(v.co for v in me.vertices), arr(v.normal for v in me.vertices)
    size = BIG // 4
    maps, mask = unroll(o, np.concatenate([co, no], 1), size)
    px = maps[mask]
    c, h, r = body_paint.cloth(px[:, :3], px[:, 3:6], U, band, L["seed"])
    C, Hh, R = (np.zeros((size, size) + s, np.float32) for s in ((3,), (), ()))
    C[mask], Hh[mask], R[mask] = c, h, r
    n = paint.normal_map(Hh, maps[:, :, :3], mask, 1.0)
    k = o.name.lower()
    return image_material(f"Body_{k}", kit.image(f"{k}_albedo", paint.dither(paint.spread(C, mask))),
                          kit.image(f"{k}_orm", paint.orm(paint.spread(R, mask)), True), kit.image(f"{k}_normal", n, True))

def cloth_material(name, col, trim, band):
    """Plain stretch cotton with a ribbed band."""
    m, nt, bsdf = bz.nodes_mat(name)
    Lk = nt.links.new
    co = bz.N(nt, "ShaderNodeTexCoord").outputs["Object"]
    sep = bz.N(nt, "ShaderNodeSeparateXYZ")
    Lk(co, sep.inputs[0])
    edge = bz.N(nt, "ShaderNodeMath", operation="GREATER_THAN")
    if band > 0:
        Lk(sep.outputs["Z"], edge.inputs[0])
        edge.inputs[1].default_value = band - 0.028
    else:
        edge.operation = "LESS_THAN"
        Lk(sep.outputs["Z"], edge.inputs[0])
        edge.inputs[1].default_value = -band + 0.022
    n = bz.N(nt, "ShaderNodeTexNoise", in_Scale=900.0, in_Detail=2.0)
    Lk(co, n.inputs["Vector"])
    base = bz.mix(nt, col, tuple(c * 1.25 + 0.01 for c in col), bz.ramp(nt, n.outputs[0], [(0.35, (0, 0, 0)), (0.7, (1, 1, 1))]))
    c = bz.mix(nt, base, trim, edge.outputs[0])
    Lk(c, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.82
    bsdf.inputs["Sheen Weight"].default_value = 0.4
    rib = bz.N(nt, "ShaderNodeTexWave", wave_type="BANDS", bands_direction="X", in_Scale=260.0)
    Lk(co, rib.inputs["Vector"])
    hm = bz.N(nt, "ShaderNodeMath", operation="MULTIPLY")
    Lk(rib.outputs[1], hm.inputs[0])
    Lk(edge.outputs[0], hm.inputs[1])
    add = bz.N(nt, "ShaderNodeMath", operation="ADD")
    Lk(hm.outputs[0], add.inputs[0])
    Lk(n.outputs[0], add.inputs[1])
    bump = bz.N(nt, "ShaderNodeBump", in_Strength=0.25, in_Distance=0.0015)
    Lk(add.outputs[0], bump.inputs["Height"])
    Lk(bump.outputs[0], bsdf.inputs["Normal"])
    return m


def image_material(name, albedo, orm, normal, skin=False, alpha=False):
    m = kit.material(name, albedo, orm, normal, cutout=False)
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    if skin:
        b.inputs["Subsurface Weight"].default_value = 0.08
        b.inputs["Subsurface Radius"].default_value = (0.9, 0.35, 0.2)
        b.inputs["Subsurface Scale"].default_value = 0.006
    if alpha:
        t = next(n for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image == albedo)
        m.node_tree.links.new(t.outputs[1], b.inputs["Alpha"])
        m.use_backface_culling = False
    return m


def materials(ob, rig, pts, groups):
    me = ob.data
    if FLAT:
        for n, c, r in (("skin", L["tone"], 0.5), ("eye", (0.9, 0.9, 0.88), 0.1), ("teeth", (0.85, 0.82, 0.74), 0.3),
                        ("mouth", (0.4, 0.15, 0.14), 0.4), ("lash", (0.03, 0.025, 0.02), 0.6)):
            me.materials.append(bz.flat_material(n, c, r))
        return
    co, no = arr(v.co for v in me.vertices), arr(v.normal for v in me.vertices)
    m = body_paint.masks(ob, rig, co, no, pts, L)
    bvh = BVHTree.FromObject(ob, bpy.context.evaluated_depsgraph_get())
    m["shade"] = np.clip((occlusion(co, no, bvh, 0.06) - 0.3) / 0.6, 0, 1)
    sh = rig.data.bones["upperarm01.L"].head_local
    for s, k in ((1, "nipL"), (-1, "nipR")):
        ch = co[(co[:, 0] * s > 0.05) & (co[:, 0] * s < 0.15) & (co[:, 2] > sh.z - 0.24) & (co[:, 2] < sh.z - 0.06) & (co[:, 1] < 0)]
        pts[k] = ch[np.argmin(ch[:, 1])] - np.array([0, 0, 0.012 * L["gender"]], np.float32)
    keys = sorted(m)
    maps, mask = unroll(ob, np.concatenate([co, no, np.stack([m[k] for k in keys], 1)], 1), BIG, 0)
    px = maps[mask]
    c, h, r = body_paint.skin(px[:, :3], px[:, 3:6], {k: px[:, 6 + i] for i, k in enumerate(keys)}, pts, L)
    C, Hh, R = (np.zeros((BIG, BIG) + s, np.float32) for s in ((3,), (), ()))
    C[mask], Hh[mask], R[mask] = c, h, r
    n = paint.normal_map(Hh, maps[:, :, :3], mask, 1.0)
    me.materials.append(image_material("Body_skin", kit.image("skin_albedo", paint.dither(paint.spread(C, mask))),
                                       kit.image("skin_orm", paint.orm(paint.spread(R, mask)), True), kit.image("skin_normal", n, True), skin=True))
    a, r, n = body_paint.eye(512, L)
    me.materials.append(image_material("Body_eye", kit.image("eye_albedo", a), kit.image("eye_orm", paint.orm(r), True), kit.image("eye_normal", n, True)))
    b = next(x for x in me.materials[-1].node_tree.nodes if x.type == "BSDF_PRINCIPLED")
    b.inputs["Coat Weight"].default_value = 1.0
    b.inputs["Coat Roughness"].default_value = 0.03
    me.materials.append(bz.flat_material("Body_teeth", (0.86, 0.83, 0.76), 0.3))
    me.materials.append(bz.flat_material("Body_mouth", (0.42, 0.16, 0.15), 0.4))
    me.materials.append(bz.flat_material("Body_lash", L["lash"], 0.6))
    me.materials[-1].node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = L.get("lash_alpha", 0.55)


# ================================================================ pictures
def studio(res):
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    try:
        prefs.compute_device_type = "OPTIX"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = d.type == "OPTIX"
        scn.cycles.device = "GPU"
    except Exception:
        scn.cycles.device = "CPU"
    scn.cycles.samples = 96 if DRAFT else 256
    scn.cycles.use_denoising = True
    scn.cycles.transparent_max_bounces = 24
    scn.render.resolution_x, scn.render.resolution_y = res
    scn.view_settings.view_transform = "Standard"
    scn.view_settings.look = "None"
    w = bpy.data.worlds.new("W")
    scn.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.62, 0.64, 0.66, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.3

    def light(loc, energy, size, col=(1, 1, 1)):
        ld = bpy.data.lights.new("L", "AREA")
        ld.energy, ld.size, ld.color = energy, size, col
        lo = bpy.data.objects.new("L", ld)
        scn.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (V((0, 0, 1.2)) - V(loc)).to_track_quat("-Z", "Y").to_euler()
    light((1.8, -3.0, 2.6), 150, 2.5, (1.0, 0.97, 0.93))
    light((-2.6, -1.8, 1.6), 50, 3.0, (0.86, 0.92, 1.0))
    light((-0.8, 2.6, 2.6), 120, 1.5, (1.0, 0.95, 0.9))
    bm = bmesh.new()                                     # a curved backdrop, so there's no line where floor meets wall
    n = 24
    prof = [(-6.0, 0.0)] + [(2.0 + math.sin(a) * 1.5 - 0.0, 1.5 - math.cos(a) * 1.5) for a in np.linspace(0, math.pi / 2, n)] + [(3.5, 7.0)]
    rows = [[bm.verts.new((x, y, z)) for x in (-9, 9)] for y, z in prof]
    for a, b in zip(rows, rows[1:]):
        bm.faces.new((a[0], a[1], b[1], b[0]))
    me = bpy.data.meshes.new("backdrop")
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    fl = bpy.data.objects.new("backdrop", me)
    scn.collection.objects.link(fl)
    me.materials.append(bz.flat_material("backdrop", (0.66, 0.67, 0.69), 0.9))
    cd = bpy.data.cameras.new("C")
    cam = bpy.data.objects.new("C", cd)
    scn.collection.objects.link(cam)
    scn.camera = cam
    return cam


def look(rig, ob, pts):
    for o in bpy.context.scene.objects:
        if o.type == "MESH" and o.name != "backdrop":
            s = o.modifiers.new("smooth", "SUBSURF")
            s.levels = s.render_levels = 1 if o == ob else 0
    H = L["height"]
    cam = studio((900, 1500))
    for name, loc in (("front", (0.0, -5.2, H * 0.55)), ("side", (-3.6, -3.7, H * 0.55)), ("back", (1.2, 5.0, H * 0.55))):
        bpy.data.objects["backdrop"].hide_render = name == "back"
        bz.shoot(cam, loc, (0, 0, H * 0.5), 70, f"{OUT}/look_{name}.png")
    bpy.data.objects["backdrop"].hide_render = False
    bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y = 1000, 1000
    c = V((0, pts["nose"][1] + 0.06, (pts["eyeL"][2] + pts["lipz"]) / 2 + 0.01))
    bz.shoot(cam, c + V((0.0, -1.1, 0.0)), c, 100, f"{OUT}/look_face.png")
    bz.shoot(cam, c + V((0.62, -0.9, 0.03)), c, 100, f"{OUT}/look_face34.png")
    bz.shoot(cam, c + V((-1.1, 0.06, 0.0)), c + V((0, 0.06, 0)), 100, f"{OUT}/look_faceside.png")


def export(rig, objs, dest):
    """<dest>/body_<kind>.gltf with its pictures, for Unity. Body, underwear and hair stay separate meshes on one skeleton."""
    os.makedirs(dest, exist_ok=True)
    for o in objs:
        bpy.context.view_layer.objects.active = o
        for x in bpy.context.scene.objects:
            x.select_set(x == o)
        bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    for x in bpy.context.scene.objects:
        x.select_set(x in objs or x == rig)
    import json, shutil, tempfile
    tmp = tempfile.mkdtemp()
    bpy.ops.export_scene.gltf(filepath=f"{tmp}/body_{KIND}.gltf", export_format="GLTF_SEPARATE", use_selection=True, export_animations=False,
                              export_image_format="AUTO", export_skins=True, export_yup=True, export_vertex_color="MATERIAL")
    g = json.load(open(f"{tmp}/body_{KIND}.gltf"))
    for m in g["materials"]:                             # the exporter calls every picture "Image": name them after what they are
        pbr = m.get("pbrMetallicRoughness", {})
        for slot, tag in ((pbr.get("baseColorTexture"), "albedo"), (pbr.get("metallicRoughnessTexture"), "orm"), (m.get("normalTexture"), "normal")):
            if slot:
                im = g["images"][g["textures"][slot["index"]]["source"]]
                if not im["uri"].startswith("body_"):
                    name = f"body_{KIND}_{m['name'].split('_', 1)[1]}_{tag}"
                    shutil.copy(f"{tmp}/{im['uri']}", f"{dest}/{name}.{im['uri'].rsplit('.', 1)[1]}")
                    im["uri"], im["name"] = f"{name}.{im['uri'].rsplit('.', 1)[1]}", name
    json.dump(g, open(f"{dest}/body_{KIND}.gltf", "w", newline="\n"), separators=(",", ":"))
    shutil.copy(f"{tmp}/body_{KIND}.bin", f"{dest}/body_{KIND}.bin")
    shutil.rmtree(tmp)
    print("EXPORTED", f"{dest}/body_{KIND}.gltf")


# ================================================================ main
def main():
    bz.clear()
    vs, vts, faces = bz.load_obj()
    shape(vs)
    ob, remap, scale, zmin, groups = build_mesh(vs, vts, faces)
    rig = bz.build_rig(ob, vs, remap, scale, zmin)
    pts = landmarks(ob, groups)
    print("LANDMARKS", {k: (np.round(v, 3).tolist() if hasattr(v, "shape") else round(v, 3)) for k, v in pts.items()})
    eye_uvs(ob, groups, pts)
    bm = bmesh.new()                                  # only the upper lashes: the lower ones read as makeup
    bm.from_mesh(ob.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index == 4 and f.calc_center_median().z < pts["eyeL"][2] + 0.001], context="FACES")
    bm.to_mesh(ob.data)
    bm.free()
    materials(ob, rig, pts, groups)
    wear = underwear(ob, rig)
    U = L["underwear"]
    for o in wear:
        o.data.materials.append(cloth_material(f"Body_{o.name.lower()}", U["color"], U["trim"], o["band"]) if FLAT else cloth_painted(o, U, o["band"]))
    extra = []
    if not FLAT and "--nohair" not in sys.argv:
        import body_hair
        extra = body_hair.make(ob, rig, pts, L)
    print("TRIS", {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in [ob] + wear + extra})
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{KIND}.blend")
    dest = next((a[9:] for a in ARGV if a.startswith("--export=")), None)
    if dest:
        export(rig, [ob] + wear + extra, dest)
    if LOOK:
        look(rig, ob, pts)


if __name__ == "__main__":
    main()
