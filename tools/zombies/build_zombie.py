"""
Builds a rigged zombie from the CC0 MakeHuman base mesh, entirely in Blender (bpy).

  python3 build_zombie.py <type> <out_dir> [--render]

type: walker | brute | runner
Steps: body shape (MakeHuman macro targets) -> skeleton + skin weights ->
zombie skin/eyes/teeth (procedural, baked to textures) -> torn clothes ->
optional preview renders -> .blend saved for the animation step.
"""
import bpy, bmesh, json, math, os, random, sys
from mathutils import Vector, Matrix, Quaternion
from mathutils.noise import noise as pnoise, fractal

MH = os.environ.get("MH_DATA", "/home/claude/mh/src/makehuman/data")   # a checkout of makehuman/data
TYPE = sys.argv[1] if len(sys.argv) > 1 else "walker"
OUT = sys.argv[2] if len(sys.argv) > 2 else "/home/claude/zbuild/out"
RENDER = "--render" in sys.argv
BAKE = 1024 if "--fast" in sys.argv else 2048
os.makedirs(OUT, exist_ok=True)

# ---------------------------------------------------------------- body specs
SPECS = {
    # gender 1 male / 0 female, age 0.5 = 25 yrs, 1.0 = 90 yrs, muscle/weight 0..1. Colours are sRGB.
    "walker": dict(gender=1.0, age=0.7, muscle=0.25, weight=0.0, race="caucasian", height=1.78, seed=3,
                   skin=(0.44, 0.49, 0.37), shirt=(0.78, 0.71, 0.66), pants=(0.31, 0.39, 0.5), sleeves="short", hair=False,
                   open_shirt=True, ribs=True, lipless=True, shorts=True, blood=2.0),
    "brute":  dict(gender=1.0, age=0.55, muscle=0.9, weight=0.95, race="caucasian", height=1.95, seed=11,
                   skin=(0.37, 0.41, 0.31), shirt=(0.55, 0.52, 0.44), pants=(0.3, 0.24, 0.17), sleeves="none", hair=False,
                   lipless=True, blood=1.3),
    "runner": dict(gender=0.0, age=0.5, muscle=0.35, weight=0.1, race="caucasian", height=1.68, seed=23,
                   skin=(0.47, 0.51, 0.41), shirt=(0.45, 0.16, 0.15), pants=(0.14, 0.16, 0.24), sleeves="short", hair=True),
    # the player: a human soldier (no rot, no tears)
    "soldier": dict(gender=1.0, age=0.55, muscle=0.75, weight=0.45, race="caucasian", height=1.80, seed=41,
                    skin=(0.7, 0.52, 0.42), shirt=(0.3, 0.33, 0.22), pants=(0.44, 0.39, 0.29), sleeves="long",
                    hair="buzz", human=True, tears=False, blood=0.0, shoes=True, vest=True, flaps=False),
}
SPECS["boss"] = SPECS["brute"]          # the boss is the brute, grown further (see looks.py)
S = SPECS[TYPE]
random.seed(S["seed"])


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


# ---------------------------------------------------------------- MakeHuman obj
def load_obj():
    vs, vts, faces = [], [], []
    group = None
    with open(f"{MH}/3dobjs/base.obj") as f:
        for line in f:
            if line.startswith("v "):
                vs.append([float(x) for x in line.split()[1:4]])
            elif line.startswith("vt "):
                vts.append([float(x) for x in line.split()[1:3]])
            elif line.startswith("g "):
                group = line.split()[1]
            elif line.startswith("f "):
                idx, uv = [], []
                for p in line.split()[1:]:
                    a = p.split("/")
                    idx.append(int(a[0]) - 1)
                    uv.append(int(a[1]) - 1 if len(a) > 1 and a[1] else -1)
                faces.append((group, idx, uv))
    return vs, vts, faces


def apply_target(vs, path, w):
    if w <= 0.0001 or not os.path.exists(path):
        return
    with open(path) as f:
        for line in f:
            if line[0] == "#" or not line.strip():
                continue
            p = line.split()
            i = int(p[0])
            vs[i][0] += float(p[1]) * w
            vs[i][1] += float(p[2]) * w
            vs[i][2] += float(p[3]) * w


def macro_weights():
    """MakeHuman's macro modifier blending, simplified."""
    g = {"female": 1.0 - S["gender"], "male": S["gender"]}
    a = S["age"]
    age = {"young": 1.0 - (a - 0.5) * 2, "old": (a - 0.5) * 2} if a >= 0.5 else {"child": 1.0 - a * 2, "young": a * 2}
    def tri(v):
        return {"min": max(0.0, 1 - v * 2), "average": 1 - abs(v - 0.5) * 2, "max": max(0.0, v * 2 - 1)}
    return g, age, tri(S["muscle"]), tri(S["weight"])


def shape(vs):
    g, age, mus, wei = macro_weights()
    d = f"{MH}/targets/macrodetails"
    for gn, gw in g.items():
        for an, aw in age.items():
            apply_target(vs, f"{d}/{S['race']}-{gn}-{an}.target", gw * aw)
            for mn, mw in mus.items():
                for wn, ww in wei.items():
                    apply_target(vs, f"{d}/universal-{gn}-{an}-{mn}muscle-{wn}weight.target", gw * aw * mw * ww)


KEEP = {"body": "skin", "helper-l-eye": "eye", "helper-r-eye": "eye",
        "helper-upper-teeth": "teeth", "helper-lower-teeth": "teeth", "helper-tongue": "mouth"}


def build_mesh(vs, vts, faces):
    to_b = lambda v: Vector((v[0] * 0.1, -v[2] * 0.1, v[1] * 0.1))   # MH: dm, Y-up -> m, Z-up
    used = sorted({i for g, idx, _ in faces if g in KEEP for i in idx})
    remap = {o: n for n, o in enumerate(used)}
    me = bpy.data.meshes.new("Zombie")
    polys = [(g, idx, uv) for g, idx, uv in faces if g in KEEP]
    me.from_pydata([to_b(vs[i]) for i in used], [], [[remap[i] for i in idx] for _, idx, _ in polys])
    uvl = me.uv_layers.new(name="UV")
    li = 0
    mats = ["skin", "eye", "teeth", "mouth"]
    for pi, (g, idx, uv) in enumerate(polys):
        me.polygons[pi].material_index = mats.index(KEEP[g])
        for k in range(len(idx)):
            t = vts[uv[k]] if uv[k] >= 0 else (0, 0)
            uvl.data[li].uv = (t[0], t[1])
            li += 1
    me.update()
    ob = bpy.data.objects.new("Zombie", me)
    bpy.context.scene.collection.objects.link(ob)
    # ground at z=0 and scale to target height
    zs = [v.co.z for v in me.vertices]
    h = max(zs) - min(zs)
    s = S["height"] / h
    for v in me.vertices:
        v.co.z -= min(zs)
    for v in me.vertices:
        v.co *= s
    return ob, remap, s, min(zs)


# ---------------------------------------------------------------- skeleton
GAME_BONES = None   # keep everything; face bones are merged into "head" below

FACE_PREFIX = ("levator", "oculi", "orbicularis", "oris", "risorius", "temporalis", "tongue", "special0", "eye",
               "jaw", "mental", "masseter")


def build_rig(ob, vs_raw, remap, scale, zmin):
    skel = json.load(open(f"{MH}/rigs/default.mhskel"))
    wts = json.load(open(f"{MH}/rigs/default_weights.mhw"))["weights"]
    to_b = lambda v: Vector((v[0] * 0.1, -v[2] * 0.1, v[1] * 0.1 - zmin))

    def joint(name):
        ids = skel["joints"][name]
        c = Vector()
        for i in ids:
            c += to_b(vs_raw[i])
        return c / len(ids) * scale

    def plane_normal(name):
        a, b, c = (joint(n) for n in skel["planes"][name])
        return (b - a).cross(c - b).normalized()

    keep = [b for b in skel["bones"] if not b.startswith(FACE_PREFIX) or b in ("jaw",)]
    arm_data = bpy.data.armatures.new("Armature")
    rig = bpy.data.objects.new("Armature", arm_data)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    eb = {}
    for name in keep:
        b = skel["bones"][name]
        e = arm_data.edit_bones.new(name)
        e.head = joint(b["head"])
        e.tail = joint(b["tail"])
        if (e.tail - e.head).length < 0.002:
            e.tail = e.head + Vector((0, 0, 0.02))
        if b.get("rotation_plane"):
            try:
                e.align_roll(plane_normal(b["rotation_plane"]))
            except Exception:
                pass
        eb[name] = e
    for name in keep:
        p = skel["bones"][name]["parent"]
        while p and p not in eb:
            p = skel["bones"][p]["parent"]
        if p:
            eb[name].parent = eb[p]
    bpy.ops.object.mode_set(mode="OBJECT")

    # weights (face bones -> head)
    vg = {}
    for bone, lst in wts.items():
        target = bone if bone in eb else ("jaw" if bone.startswith(("oris", "mental", "tongue")) and "jaw" in eb else "head")
        if target not in vg:
            vg[target] = ob.vertex_groups.get(target) or ob.vertex_groups.new(name=target)
        g = vg[target]
        for i, w in lst:
            if i in remap:
                g.add([remap[i]], w, "ADD")
    ob.parent = rig
    mod = ob.modifiers.new("Armature", "ARMATURE")
    mod.object = rig
    return rig


# ---------------------------------------------------------------- materials
def lin(c):
    """sRGB 0..1 (what you'd pick in a colour picker) -> linear (what shaders use)."""
    return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def nodes_mat(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    return m, nt, bsdf


def N(nt, kind, **kw):
    n = nt.nodes.new(kind)
    for k, v in kw.items():
        if k.startswith("in_"):
            n.inputs[k[3:].replace("_", " ")].default_value = v
        else:
            setattr(n, k, v)
    return n


def mix(nt, a, b, fac, blend="MIX"):
    m = N(nt, "ShaderNodeMix", data_type="RGBA", blend_type=blend)
    L = nt.links.new
    if isinstance(fac, float):
        m.inputs[0].default_value = fac
    else:
        L(fac, m.inputs[0])
    for slot, v in ((6, a), (7, b)):
        if isinstance(v, tuple):
            m.inputs[slot].default_value = (*lin(v), 1.0)
        else:
            L(v, m.inputs[slot])
    return m.outputs[2]


def ramp(nt, src, stops):
    r = N(nt, "ShaderNodeValToRGB")
    els = r.color_ramp.elements
    els[0].position, els[0].color = stops[0][0], (*stops[0][1], 1)
    els[1].position, els[1].color = stops[-1][0], (*stops[-1][1], 1)
    for p, c in stops[1:-1]:
        e = els.new(p)
        e.color = (*c, 1)
    nt.links.new(src, r.inputs[0])
    return r.outputs[0]


def chest_open(co, zmax):
    """0..1: how far inside the open front of the shirt (the V that shows the ribs) a point is."""
    top, bot = zmax * 0.775, zmax * 0.565
    if co.y > 0.04 or co.z > top + 0.03 or co.z < bot - 0.03:
        return 0.0
    t = min(1.0, max(0.0, (top - co.z) / (top - bot)))
    w = 0.05 + 0.07 * t
    jag = fractal(co * 22.0, 0.5, 2.0, 3) * 0.018
    return min(1.0, max(0.0, (w + jag - abs(co.x)) / 0.02))


_HAIR = {}


def hair_mask(ob, v):
    """0..1 how much a body vertex is inside a short haircut (used for the soldier's buzz cut)."""
    if S.get("hair") != "buzz":
        return 0.0
    if not _HAIR:
        eyes = [p.center for p in ob.data.polygons if p.material_index == 1]
        _HAIR["eye_z"] = sum(e.z for e in eyes) / len(eyes)
        _HAIR["eye_y"] = sum(e.y for e in eyes) / len(eyes)
        _HAIR["groups"] = {i for i, g in enumerate(ob.vertex_groups) if g.name in ("head", "neck03")}
    if not any(g.group in _HAIR["groups"] and g.weight > 0.4 for g in v.groups):
        return 0.0
    c = v.co
    ez, ey = _HAIR["eye_z"], _HAIR["eye_y"]
    line = ez + 0.05 - max(0.0, c.y - ey - 0.03) * 0.75          # hairline: high on the forehead, lower at the back
    if abs(c.x) > 0.06 and c.y < ey + 0.08:
        line = max(line, ez + 0.03)                               # clear the temples / in front of the ears
    if abs(c.x) > 0.075 and abs(c.z - (ez - 0.01)) < 0.035 and ey + 0.05 < c.y < ey + 0.11:
        return 0.0                                                # the ears
    return min(1.0, max(0.0, (c.z - line) / 0.012))


def write_masks(ob, rig):
    """R = chest opened up (ribs), G = unused, B = scraped raw skin (knees, elbows, hands, feet)."""
    me = ob.data
    zmax = max(v.co.z for v in me.vertices)
    spots = []
    for bn, r, end in (("lowerleg01.L", 0.075, "head"), ("lowerleg01.R", 0.075, "head"), ("lowerarm01.L", 0.06, "head"),
                       ("lowerarm01.R", 0.06, "head"), ("finger3-1.L", 0.045, "head"), ("finger3-1.R", 0.045, "head"),
                       ("foot.L", 0.05, "tail"), ("foot.R", 0.05, "tail")):
        if bn in rig.data.bones:
            b = rig.data.bones[bn]
            spots.append((b.head_local if end == "head" else b.tail_local, r))
    attr = me.color_attributes.new("zmask", "FLOAT_COLOR", "POINT")
    for i, v in enumerate(me.vertices):
        ribs = chest_open(v.co, zmax) if S.get("ribs") else 0.0
        raw = 0.0
        for p, r in spots:
            d = (v.co - p).length
            raw = max(raw, min(1.0, max(0.0, (r - d) / (r * 0.6))))
        attr.data[i].color = (ribs, hair_mask(ob, v), raw, 1.0)
        if ribs > 0:
            v.co -= v.normal * 0.012 * ribs        # a sunken cavity under the ribs
    me.update()
    return zmax


def face_points(ob):
    me = ob.data
    eyes = {}
    for p in me.polygons:
        if p.material_index == 1:
            side = "R" if p.center.x < 0 else "L"
            eyes.setdefault(side, []).append(p.center)
    ec = {k: sum(v, Vector()) / len(v) for k, v in eyes.items()}
    mid = (ec["L"] + ec["R"]) / 2
    teeth = [p.center for p in me.polygons if p.material_index == 2]
    front = min(t.y for t in teeth)
    guess = sum(teeth, Vector()) / len(teeth)
    # the real lip line: in the side profile of the face the lips stick out and the line
    # where they meet dips back in - find that dip just around the teeth
    bins = {}
    for v in me.vertices:
        c = v.co
        if abs(c.x) < 0.008 and guess.z - 0.02 < c.z < guess.z + 0.022 and c.y < front:
            k = round(c.z / 0.003)
            bins[k] = min(bins.get(k, 9.0), c.y)
    mouth = guess.copy()
    mouth.y = front - 0.012
    if bins:
        ks = sorted(bins)
        best = max(ks[1:-1] or ks, key=lambda k: bins[k])
        mouth = Vector((0.0, bins[best] - 0.003, best * 0.003))
    print("MOUTH", tuple(round(x, 3) for x in guess), "->", tuple(round(x, 3) for x in mouth))
    return ec["L"], ec["R"], mouth


def human_skin_material(eyeL, eyeR, mouth):
    m, nt, bsdf = nodes_mat("Skin")
    L = nt.links.new
    co = N(nt, "ShaderNodeTexCoord").outputs["Object"]
    base = S["skin"]
    n1 = N(nt, "ShaderNodeTexNoise", in_Scale=5.0, in_Detail=6.0)
    L(co, n1.inputs["Vector"])
    c = mix(nt, base, (base[0] * 1.03, base[1] * 0.86, base[2] * 0.82), ramp(nt, n1.outputs[0], [(0.4, (0, 0, 0)), (0.7, (0.7, 0.7, 0.7))]))  # blotchy redness
    n2 = N(nt, "ShaderNodeTexNoise", in_Scale=90.0, in_Detail=3.0)
    L(co, n2.inputs["Vector"])
    c = mix(nt, c, (base[0] * 0.88, base[1] * 0.82, base[2] * 0.8), ramp(nt, n2.outputs[0], [(0.5, (0, 0, 0)), (0.75, (0.5, 0.5, 0.5))]))  # pores / freckles
    # lips
    d = N(nt, "ShaderNodeVectorMath", operation="DISTANCE"); L(co, d.inputs[0]); d.inputs[1].default_value = mouth
    c = mix(nt, c, (0.62, 0.4, 0.37), ramp(nt, d.outputs["Value"], [(0.008, (0.9, 0.9, 0.9)), (0.016, (0, 0, 0))]))
    # stubble on the jaw and upper lip
    rel = N(nt, "ShaderNodeVectorMath", operation="SUBTRACT"); L(co, rel.inputs[0]); rel.inputs[1].default_value = mouth + Vector((0, 0.04, -0.01))
    sc = N(nt, "ShaderNodeVectorMath", operation="MULTIPLY"); L(rel.outputs[0], sc.inputs[0]); sc.inputs[1].default_value = (1 / 0.07, 1 / 0.07, 1 / 0.05)
    ln = N(nt, "ShaderNodeVectorMath", operation="LENGTH"); L(sc.outputs[0], ln.inputs[0])
    stub = N(nt, "ShaderNodeTexNoise", in_Scale=400.0, in_Detail=1.0); L(co, stub.inputs["Vector"])
    sm = N(nt, "ShaderNodeMath", operation="MULTIPLY")
    L(ramp(nt, ln.outputs["Value"], [(0.75, (1, 1, 1)), (1.05, (0, 0, 0))]), sm.inputs[0])
    L(ramp(nt, stub.outputs[0], [(0.45, (0.25, 0.25, 0.25)), (0.6, (0.85, 0.85, 0.85))]), sm.inputs[1])
    c = mix(nt, c, (0.33, 0.27, 0.24), sm.outputs[0])
    lipmask = ramp(nt, d.outputs["Value"], [(0.008, (1, 1, 1)), (0.014, (0, 0, 0))])
    for e in (eyeL, eyeR):                      # slight shadow under the eyes
        de = N(nt, "ShaderNodeVectorMath", operation="DISTANCE"); L(co, de.inputs[0]); de.inputs[1].default_value = e + Vector((0, -0.004, -0.012))
        c = mix(nt, c, (base[0] * 0.8, base[1] * 0.72, base[2] * 0.75), ramp(nt, de.outputs["Value"], [(0.008, (0.5, 0.5, 0.5)), (0.022, (0, 0, 0))]))
    # buzz cut: short dark hair painted on the scalp
    hm = N(nt, "ShaderNodeVertexColor", layer_name="zmask")
    hs = N(nt, "ShaderNodeSeparateColor"); L(hm.outputs["Color"], hs.inputs[0])
    hn = N(nt, "ShaderNodeTexNoise", in_Scale=600.0, in_Detail=2.0); L(co, hn.inputs["Vector"])
    hmix = N(nt, "ShaderNodeMath", operation="MULTIPLY")
    L(hs.outputs[1], hmix.inputs[0])
    L(ramp(nt, hn.outputs[0], [(0.35, (0.75, 0.75, 0.75)), (0.6, (1, 1, 1))]), hmix.inputs[1])
    c = mix(nt, c, (0.13, 0.1, 0.08), hmix.outputs[0])
    L(c, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.55
    bump = N(nt, "ShaderNodeBump", in_Strength=0.18, in_Distance=0.002)
    L(n2.outputs[0], bump.inputs["Height"]); L(bump.outputs[0], bsdf.inputs["Normal"])
    return m


def skin_material(eyeL, eyeR, mouth, zmax=1.8):
    if S.get("human"):
        return human_skin_material(eyeL, eyeR, mouth)
    m, nt, bsdf = nodes_mat("ZombieSkin")
    L = nt.links.new
    tc = N(nt, "ShaderNodeTexCoord")
    co = tc.outputs["Object"]
    base = S["skin"]
    # large blotches: bruising / lividity
    n1 = N(nt, "ShaderNodeTexNoise", in_Scale=3.0, in_Detail=6.0, in_Roughness=0.6)
    L(co, n1.inputs["Vector"])
    blot = ramp(nt, n1.outputs[0], [(0.38, (0, 0, 0)), (0.62, (1, 1, 1))])
    c = mix(nt, base, (base[0] * 0.55, base[1] * 0.45, base[2] * 0.55), blot)       # purple-grey patches
    n4 = N(nt, "ShaderNodeTexNoise", in_Scale=7.0, in_Detail=5.0, in_Roughness=0.7)
    L(co, n4.inputs["Vector"])
    c = mix(nt, c, (base[0] * 0.72, base[1] * 0.8, base[2] * 0.55), ramp(nt, n4.outputs[0], [(0.5, (0, 0, 0)), (0.7, (0.75, 0.75, 0.75))]))  # yellow-green rot
    # fine mottling
    n2 = N(nt, "ShaderNodeTexNoise", in_Scale=40.0, in_Detail=4.0)
    L(co, n2.inputs["Vector"])
    c = mix(nt, c, (base[0] * 0.8, base[1] * 0.85, base[2] * 0.7), n2.outputs[0], "MULTIPLY") if False else \
        mix(nt, c, (base[0] * 0.78, base[1] * 0.82, base[2] * 0.66), ramp(nt, n2.outputs[0], [(0.45, (0, 0, 0)), (0.7, (0.6, 0.6, 0.6))]))
    # sunken, bruised eye sockets with raw red rims
    for e in (eyeL, eyeR):
        d = N(nt, "ShaderNodeVectorMath", operation="DISTANCE")
        L(co, d.inputs[0]); d.inputs[1].default_value = e + Vector((0, -0.005, -0.004))
        c = mix(nt, c, (0.12, 0.07, 0.08), ramp(nt, d.outputs["Value"], [(0.016, (1, 1, 1)), (0.04, (0, 0, 0))]))
        c = mix(nt, c, (0.28, 0.05, 0.05), ramp(nt, d.outputs["Value"], [(0.011, (0.85, 0.85, 0.85)), (0.016, (0, 0, 0))]))
    # dark, cracked lips
    d = N(nt, "ShaderNodeVectorMath", operation="DISTANCE")
    L(co, d.inputs[0]); d.inputs[1].default_value = mouth + Vector((0, 0.004, 0))
    c = mix(nt, c, (0.2, 0.1, 0.11), ramp(nt, d.outputs["Value"], [(0.012, (0.9, 0.9, 0.9)), (0.026, (0, 0, 0))]))
    # veins: thin voronoi edges, masked by noise so they show in patches
    vor = N(nt, "ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE", in_Scale=22.0)
    warp = N(nt, "ShaderNodeTexNoise", in_Scale=8.0, in_Detail=2.0)
    L(co, warp.inputs["Vector"])
    vv = N(nt, "ShaderNodeVectorMath", operation="ADD")
    L(co, vv.inputs[0]); L(warp.outputs["Color"], vv.inputs[1])
    L(vv.outputs[0], vor.inputs["Vector"])
    vein = ramp(nt, vor.outputs["Distance"], [(0.0, (0.8, 0.8, 0.8)), (0.018, (0, 0, 0))])
    n3 = N(nt, "ShaderNodeTexNoise", in_Scale=2.2, in_Detail=2.0)
    L(co, n3.inputs["Vector"])
    vmask = ramp(nt, n3.outputs[0], [(0.56, (0, 0, 0)), (0.68, (0.7, 0.7, 0.7))])
    vm = N(nt, "ShaderNodeMix", data_type="RGBA", blend_type="MULTIPLY")
    vm.inputs[0].default_value = 1.0
    L(vein, vm.inputs[6]); L(vmask, vm.inputs[7])
    c = mix(nt, c, (0.3, 0.27, 0.36), vm.outputs[2])
    # dirt and grime toward feet and hands (lower z darker)
    sep = N(nt, "ShaderNodeSeparateXYZ")
    L(co, sep.inputs[0])
    low = ramp(nt, sep.outputs["Z"], [(0.0, (0.7, 0.7, 0.7)), (0.6, (0, 0, 0))])
    c = mix(nt, c, (0.2, 0.17, 0.13), low)
    attr = N(nt, "ShaderNodeVertexColor", layer_name="zmask")
    msep = N(nt, "ShaderNodeSeparateColor")
    L(attr.outputs["Color"], msep.inputs[0])
    jit = N(nt, "ShaderNodeTexNoise", in_Scale=30.0, in_Detail=6.0)
    L(co, jit.inputs["Vector"])
    # scraped raw skin on knees, elbows, knuckles, feet
    rn = N(nt, "ShaderNodeTexNoise", in_Scale=14.0, in_Detail=8.0, in_Roughness=0.7)
    L(co, rn.inputs["Vector"])
    rawj = N(nt, "ShaderNodeMath", operation="MULTIPLY")
    L(rn.outputs[0], rawj.inputs[0]); L(msep.outputs[2], rawj.inputs[1])
    raw = ramp(nt, rawj.outputs[0], [(0.22, (0, 0, 0)), (0.45, (1, 1, 1))])
    c = mix(nt, c, (0.33, 0.09, 0.07), raw)
    c = mix(nt, c, (0.2, 0.04, 0.03), ramp(nt, rawj.outputs[0], [(0.4, (0, 0, 0)), (0.6, (0.8, 0.8, 0.8))]))
    bump_extra = []
    if S.get("ribs"):
        # exposed ribcage inside the open shirt
        sepc = N(nt, "ShaderNodeSeparateXYZ"); L(co, sepc.inputs[0])
        ax = N(nt, "ShaderNodeMath", operation="ABSOLUTE"); L(sepc.outputs["X"], ax.inputs[0])
        v = N(nt, "ShaderNodeMath", operation="MULTIPLY_ADD"); L(ax.outputs[0], v.inputs[0]); v.inputs[1].default_value = 0.6
        L(sepc.outputs["Z"], v.inputs[2])
        v2 = N(nt, "ShaderNodeMath", operation="MULTIPLY"); L(v.outputs[0], v2.inputs[0]); v2.inputs[1].default_value = 1.0 / (0.034 * zmax / 1.78)
        fr = N(nt, "ShaderNodeMath", operation="FRACT"); L(v2.outputs[0], fr.inputs[0])
        up = N(nt, "ShaderNodeMapRange", in_From_Min=0.12, in_From_Max=0.3); L(fr.outputs[0], up.inputs[0])
        dn = N(nt, "ShaderNodeMapRange", in_From_Min=0.72, in_From_Max=0.55); L(fr.outputs[0], dn.inputs[0])
        rib = N(nt, "ShaderNodeMath", operation="MULTIPLY"); L(up.outputs[0], rib.inputs[0]); L(dn.outputs[0], rib.inputs[1])
        stern = N(nt, "ShaderNodeMapRange", in_From_Min=0.022, in_From_Max=0.01); L(ax.outputs[0], stern.inputs[0])
        bone = N(nt, "ShaderNodeMath", operation="MAXIMUM"); L(rib.outputs[0], bone.inputs[0]); L(stern.outputs[0], bone.inputs[1])
        ej = N(nt, "ShaderNodeMath", operation="MULTIPLY_ADD")
        L(jit.outputs[0], ej.inputs[0]); ej.inputs[1].default_value = 0.5; L(msep.outputs[0], ej.inputs[2])
        expo = ramp(nt, ej.outputs[0], [(0.55, (0, 0, 0)), (0.75, (1, 1, 1))])
        rim = ramp(nt, ej.outputs[0], [(0.3, (0, 0, 0)), (0.55, (1, 1, 1))])
        c = mix(nt, c, (0.4, 0.08, 0.06), rim)                       # torn red flesh around the hole
        c = mix(nt, c, (0.1, 0.02, 0.02), expo)                      # dark cavity
        bm_ = N(nt, "ShaderNodeMath", operation="MULTIPLY"); L(bone.outputs[0], bm_.inputs[0]); L(expo, bm_.inputs[1])
        bgrime = N(nt, "ShaderNodeTexNoise", in_Scale=60.0, in_Detail=6.0); L(co, bgrime.inputs["Vector"])
        bcol = mix(nt, (0.74, 0.66, 0.52), (0.45, 0.3, 0.22), ramp(nt, bgrime.outputs[0], [(0.4, (0, 0, 0)), (0.7, (1, 1, 1))]))
        c = mix(nt, c, bcol, bm_.outputs[0])
        bump_extra += [(bm_.outputs[0], 1.0), (expo, -0.6)]
    if S.get("lipless"):
        # lips rotted away: bare teeth and dark gums
        rel = N(nt, "ShaderNodeVectorMath", operation="SUBTRACT"); L(co, rel.inputs[0]); rel.inputs[1].default_value = mouth
        sc = N(nt, "ShaderNodeVectorMath", operation="MULTIPLY"); L(rel.outputs[0], sc.inputs[0]); sc.inputs[1].default_value = (1 / 0.027, 0.0, 1 / 0.013)
        ln = N(nt, "ShaderNodeVectorMath", operation="LENGTH"); L(sc.outputs[0], ln.inputs[0])
        rx = N(nt, "ShaderNodeSeparateXYZ"); L(rel.outputs[0], rx.inputs[0])
        # the shape above ignores depth, so without this a second mouth appears on the back of the head
        face = N(nt, "ShaderNodeMapRange", in_From_Min=0.07, in_From_Max=0.05); L(rx.outputs["Y"], face.inputs[0])
        gm = N(nt, "ShaderNodeMath", operation="MULTIPLY"); L(face.outputs[0], gm.inputs[1])
        L(ramp(nt, ln.outputs["Value"], [(0.85, (1, 1, 1)), (1.15, (0, 0, 0))]), gm.inputs[0])
        gum = gm.outputs[0]
        c = mix(nt, c, (0.25, 0.05, 0.05), gum)
        tx = N(nt, "ShaderNodeMath", operation="MULTIPLY"); L(rx.outputs["X"], tx.inputs[0]); tx.inputs[1].default_value = 1 / 0.0072
        tf = N(nt, "ShaderNodeMath", operation="FRACT"); L(tx.outputs[0], tf.inputs[0])
        tooth = N(nt, "ShaderNodeMapRange", in_From_Min=0.06, in_From_Max=0.2); L(tf.outputs[0], tooth.inputs[0])
        gap = N(nt, "ShaderNodeMath", operation="ABSOLUTE"); L(rx.outputs["Z"], gap.inputs[0])
        mid = N(nt, "ShaderNodeMapRange", in_From_Min=0.0012, in_From_Max=0.0028); L(gap.outputs[0], mid.inputs[0])  # dark line between the rows
        tm = N(nt, "ShaderNodeMath", operation="MULTIPLY"); L(tooth.outputs[0], tm.inputs[0]); L(mid.outputs[0], tm.inputs[1])
        inm = N(nt, "ShaderNodeMath", operation="MULTIPLY"); L(face.outputs[0], inm.inputs[1])
        L(ramp(nt, ln.outputs["Value"], [(0.62, (1, 1, 1)), (0.8, (0, 0, 0))]), inm.inputs[0])
        inner = inm.outputs[0]
        tmask = N(nt, "ShaderNodeMath", operation="MULTIPLY"); L(tm.outputs[0], tmask.inputs[0]); L(inner, tmask.inputs[1])
        c = mix(nt, c, (0.68, 0.6, 0.42), tmask.outputs[0])
        bump_extra += [(tmask.outputs[0], 0.6), (gum, -0.4)]
    # wounds + blood: a few blotches at fixed spots (object space)
    wound_spots = [(Vector((random.uniform(-0.18, 0.18), random.uniform(-0.16, 0.0), random.uniform(0.9, 1.5))), random.uniform(0.04, 0.08))
                   for _ in range(3)]
    wound_spots += [(mouth + Vector((0.02, 0.004, -0.006)), 0.011), (mouth + Vector((0.022, -0.004, -0.035)), 0.012)]   # mouth corner, chin drip
    side = random.choice((-1, 1))
    wound_spots += [(mouth + Vector((side * random.uniform(0.04, 0.06), 0.02, random.uniform(0.0, 0.05))), random.uniform(0.014, 0.024))]  # torn cheek / jaw
    if random.random() < 0.6:
        wound_spots += [(mouth + Vector((-side * 0.05, 0.03, 0.11)), 0.018)]          # scalp / temple gash
    wound_spots += [(Vector((sx * 0.3, -0.05, 0.78)), 0.05) for sx in (-1, 1)]   # hands (in rest pose low at sides)
    wsum = None
    for p, r in wound_spots:
        d = N(nt, "ShaderNodeVectorMath", operation="DISTANCE")
        L(co, d.inputs[0])
        d.inputs[1].default_value = p
        nn = N(nt, "ShaderNodeTexNoise", in_Scale=9.0, in_Detail=8.0, in_Roughness=0.75)
        L(co, nn.inputs["Vector"])
        cen = N(nt, "ShaderNodeMath", operation="SUBTRACT"); cen.inputs[1].default_value = 0.5
        L(nn.outputs[0], cen.inputs[0])
        ad = N(nt, "ShaderNodeMath", operation="MULTIPLY_ADD")
        L(cen.outputs[0], ad.inputs[0]); ad.inputs[1].default_value = r * 1.6; L(d.outputs["Value"], ad.inputs[2])
        w = N(nt, "ShaderNodeMapRange", in_From_Min=r * 1.1, in_From_Max=r * 0.4)
        L(ad.outputs[0], w.inputs[0])
        if wsum is None:
            wsum = w.outputs[0]
        else:
            mx = N(nt, "ShaderNodeMath", operation="MAXIMUM")
            L(wsum, mx.inputs[0]); L(w.outputs[0], mx.inputs[1])
            wsum = mx.outputs[0]
    blood = ramp(nt, wsum, [(0.05, (0, 0, 0)), (0.35, (1, 1, 1))])
    c = mix(nt, c, (0.17, 0.02, 0.015), blood)
    core = ramp(nt, wsum, [(0.6, (0, 0, 0)), (0.85, (1, 1, 1))])
    c = mix(nt, c, (0.1, 0.015, 0.015), core)                                    # dark, deep centre
    L(c, bsdf.inputs["Base Color"])
    # roughness: wet blood is shiny
    rr = ramp(nt, wsum, [(0.1, (0.72, 0.72, 0.72)), (0.5, (0.28, 0.28, 0.28))])
    L(rr, bsdf.inputs["Roughness"])
    # bump: mottling + veins raised + wounds sunken
    bump = N(nt, "ShaderNodeBump", in_Strength=0.35, in_Distance=0.004)
    bh = N(nt, "ShaderNodeMath", operation="SUBTRACT")
    L(n2.outputs[0], bh.inputs[0]); L(wsum, bh.inputs[1])
    bh2 = N(nt, "ShaderNodeMath", operation="ADD")
    L(bh.outputs[0], bh2.inputs[0]); L(vm.outputs[2], bh2.inputs[1])
    vb = N(nt, "ShaderNodeMath", operation="MULTIPLY"); vb.inputs[1].default_value = 0.5
    L(bh2.outputs[0], vb.inputs[0])
    for sock, w in bump_extra:
        mm = N(nt, "ShaderNodeMath", operation="MULTIPLY_ADD")
        L(sock, mm.inputs[0]); mm.inputs[1].default_value = w * 1.6; L(vb.outputs[0], mm.inputs[2])
        vb = mm
    L(vb.outputs[0], bump.inputs["Height"])
    L(bump.outputs[0], bsdf.inputs["Normal"])
    return m


def flat_material(name, col, rough=0.5, spec=0.5):
    m, nt, bsdf = nodes_mat(name)
    bsdf.inputs["Base Color"].default_value = (*lin(col), 1)
    bsdf.inputs["Roughness"].default_value = rough
    return m


def eye_material():
    m, nt, bsdf = nodes_mat("ZombieEye")
    L = nt.links.new
    tc = N(nt, "ShaderNodeTexCoord")
    # milky white with a faint washed-out iris: distance from the eye's front point (local Y-)
    g = N(nt, "ShaderNodeTexGradient", gradient_type="SPHERICAL")  # eye
    L(tc.outputs["Object"], g.inputs[0])
    col = ramp(nt, g.outputs[0], [(0.0, lin((0.5, 0.5, 0.45))), (1.0, lin((0.5, 0.5, 0.45)))])
    L(col, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.25
    return m


def cloth_material(name, col, blood=1.0):
    m, nt, bsdf = nodes_mat(name)
    L = nt.links.new
    tc = N(nt, "ShaderNodeTexCoord")
    co = tc.outputs["Object"]
    # weave
    w = N(nt, "ShaderNodeTexWave", wave_type="BANDS", bands_direction="X", in_Scale=180.0)
    L(co, w.inputs["Vector"])
    c = mix(nt, col, tuple(x * 0.8 for x in col), ramp(nt, w.outputs[1], [(0.3, (0, 0, 0)), (0.7, (0.5, 0.5, 0.5))]))
    # dirt
    n = N(nt, "ShaderNodeTexNoise", in_Scale=4.0, in_Detail=8.0)
    L(co, n.inputs["Vector"])
    c = mix(nt, c, (0.22, 0.19, 0.14), ramp(nt, n.outputs[0], [(0.35, (0, 0, 0)), (0.7, (0.9, 0.9, 0.9))]))
    n5 = N(nt, "ShaderNodeTexNoise", in_Scale=14.0, in_Detail=10.0)
    L(co, n5.inputs["Vector"])
    c = mix(nt, c, (0.12, 0.1, 0.08), ramp(nt, n5.outputs[0], [(0.5, (0, 0, 0)), (0.72, (0.6, 0.6, 0.6))]))
    sep = N(nt, "ShaderNodeSeparateXYZ")
    L(co, sep.inputs[0])
    c = mix(nt, c, (0.15, 0.12, 0.09), ramp(nt, sep.outputs["Z"], [(0.05, (0.8, 0.8, 0.8)), (0.45, (0, 0, 0))]))
    # blood splatter
    v = N(nt, "ShaderNodeTexVoronoi", in_Scale=6.0)
    nn = N(nt, "ShaderNodeTexNoise", in_Scale=12.0, in_Detail=6.0)
    L(co, nn.inputs["Vector"])
    va = N(nt, "ShaderNodeVectorMath", operation="ADD")
    L(co, va.inputs[0]); L(nn.outputs["Color"], va.inputs[1])
    L(va.outputs[0], v.inputs["Vector"])
    big = N(nt, "ShaderNodeTexNoise", in_Scale=1.6, in_Detail=3.0)
    L(co, big.inputs["Vector"])
    bm = N(nt, "ShaderNodeMath", operation="MULTIPLY")
    L(ramp(nt, v.outputs["Distance"], [(0.15, (1, 1, 1)), (0.3, (0, 0, 0))]), bm.inputs[0])
    L(ramp(nt, big.outputs[0], [(0.52 - 0.08 * (blood - 1), (0, 0, 0)), (0.6 - 0.08 * (blood - 1), (1, 1, 1))]), bm.inputs[1])
    if blood > 0:
        c = mix(nt, c, (0.17, 0.015, 0.01), bm.outputs[0])
    L(c, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    bump = N(nt, "ShaderNodeBump", in_Strength=0.25, in_Distance=0.002)
    L(w.outputs[1], bump.inputs["Height"])
    L(bump.outputs[0], bsdf.inputs["Normal"])
    return m


def leather_material(col):
    m, nt, bsdf = nodes_mat("ShoesMat")
    L = nt.links.new
    tc = N(nt, "ShaderNodeTexCoord")
    n = N(nt, "ShaderNodeTexNoise", in_Scale=25.0, in_Detail=8.0)
    L(tc.outputs["Object"], n.inputs["Vector"])
    c = mix(nt, col, (0.25, 0.2, 0.15), ramp(nt, n.outputs[0], [(0.4, (0, 0, 0)), (0.75, (0.7, 0.7, 0.7))]))
    L(c, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.6
    bump = N(nt, "ShaderNodeBump", in_Strength=0.3, in_Distance=0.002)
    L(n.outputs[0], bump.inputs["Height"]); L(bump.outputs[0], bsdf.inputs["Normal"])
    return m


# ---------------------------------------------------------------- clothes
SHIRT_BONES = ("spine", "clavicle", "shoulder01", "breast", "pelvis", "neck01")
PANTS_BONES = ("pelvis", "upperleg", "lowerleg")


def dominant_bone(ob, v):
    best, bw = None, 0.0
    for g in v.groups:
        if g.weight > bw:
            best, bw = ob.vertex_groups[g.group].name, g.weight
    return best or ""


def make_clothes(ob, rig):
    clothes = []
    me = ob.data
    dom = [dominant_bone(ob, v) for v in me.vertices]
    sleeves = S["sleeves"]
    zmax = max(v.co.z for v in me.vertices)

    hem_z = zmax * {"brute": 0.54, "soldier": 0.52}.get(TYPE, 0.555)

    def in_shirt(vi):
        b = dom[vi]
        co = me.vertices[vi].co
        if co.z < hem_z:
            return False
        if S.get("open_shirt") and chest_open(co, zmax) > 0.0:
            return False
        if b.startswith("upperleg"):
            return False
        if b.startswith("pelvis"):
            return True
        if b.startswith("upperarm01"):
            return sleeves != "none" or abs(co.x) < 0.2
        if b.startswith("upperarm02"):
            return sleeves == "long"
        if b.startswith("lowerarm"):
            return sleeves == "long"
        if b.startswith("neck"):
            return co.z < zmax * 0.82
        return b.startswith(SHIRT_BONES)

    knee_z = rig.data.bones["lowerleg01.L"].head_local.z

    def in_pants(vi):
        b = dom[vi]
        co = me.vertices[vi].co
        if S.get("shorts") and co.z < knee_z - 0.06:
            # cut off below the knee, with a few long strips hanging down
            if co.z < knee_z - 0.3:
                return False
            cx = 0.1 if co.x > 0 else -0.1
            ang = math.atan2(co.y, co.x - cx)
            strip = fractal(Vector((math.cos(ang) * 2.2, math.sin(ang) * 2.2, 5.0 if co.x > 0 else -5.0)), 0.6, 2.0, 3)
            if strip < 0.28 + (knee_z - 0.06 - co.z) * 1.2:
                return False
        if b.startswith("lowerleg02"):
            return co.z > 0.12
        if b.startswith("pelvis") or b.startswith("spine05"):
            return co.z < zmax * 0.58
        return b.startswith(PANTS_BONES) and co.z > 0.1

    def in_shoes(vi):
        b = dom[vi]
        return b.startswith(("foot", "toe")) or (b.startswith("lowerleg02") and me.vertices[vi].co.z < 0.17)

    pieces = [("Shirt", in_shirt, S["shirt"], 0.013), ("Pants", in_pants, S["pants"], 0.02)]
    if S.get("shoes", False):
        pieces.append(("Shoes", in_shoes, (0.1, 0.085, 0.07), 0.022))
    if S.get("vest"):
        def in_vest(vi):
            b = dom[vi]
            co = me.vertices[vi].co
            return (b.startswith(("spine0", "breast", "clavicle")) and hem_z + 0.05 < co.z < zmax * 0.8
                    and abs(co.x) < 0.19)
        pieces.append(("Vest", in_vest, (0.4, 0.35, 0.25), 0.045))
    covered = set()
    for name, test, col, off in pieces:
        covered |= {i for i in range(len(me.vertices)) if test(i)}
        if TYPE == "brute" and name == "Shirt":
            off = 0.015
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        dead = [f for f in bm.faces if f.material_index != 0 or not all(test(v.index) for v in f.verts)]
        bmesh.ops.delete(bm, geom=dead, context="FACES")
        # soften: clothes don't show every muscle (and shoes lose the toes)
        bm.verts.ensure_lookup_table()
        inner = [v for v in bm.verts if not v.is_boundary]
        for _ in range({"Shoes": 45, "Vest": 4}.get(name, 3)):
            bmesh.ops.smooth_vert(bm, verts=inner, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        if name != "Shoes":
            bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True)
        bm.faces.ensure_lookup_table()
        # tears: remove faces where noise is high, more of them near the hems
        bm.faces.ensure_lookup_table()
        if name == "Shoes":
            sides = [[v for v in bm.verts if v.co.x > 0], [v for v in bm.verts if v.co.x <= 0]]
            pts = [[v.co.copy() for v in side] for side in sides]
            bm.clear()
            for side in pts:
                vv = [bm.verts.new(p) for p in side]
                bmesh.ops.convex_hull(bm, input=vv)
            loose = [v for v in bm.verts if not v.link_faces]
            bmesh.ops.delete(bm, geom=loose, context="VERTS")
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=2, use_grid_fill=True)
            for _ in range(6):
                bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
            bm.normal_update()
            for v in bm.verts:
                v.co += v.normal * 0.012
                v.co.z = max(v.co.z, 0.0)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        boundary = {v for e in bm.edges if e.is_boundary for v in e.verts}
        holes = []
        for f in bm.faces:
            c = f.calc_center_median()
            n = fractal(c * 9.0 + Vector((S["seed"], 0, 0)), 0.6, 2.0, 4)
            near = any(v in boundary for v in f.verts)
            if name != "Shoes" and S.get("tears", True) and n > (0.1 if near else 0.5):
                holes.append(f)
        bmesh.ops.delete(bm, geom=holes, context="FACES")
        # drop little islands left floating by the tears
        bm.faces.ensure_lookup_table()
        loose = [f for f in bm.faces if sum(1 for e in f.edges if e.is_boundary) >= 3]
        bmesh.ops.delete(bm, geom=loose, context="FACES")
        bm.edges.ensure_lookup_table()
        for e in bm.edges:
            if e.is_boundary:
                for v in e.verts:
                    j = fractal(v.co * 40.0, 0.5, 2.0, 2)
                    v.co.z += j * (0.012 if S.get("tears", True) else 0.002)
        # puff out along normals
        bm.normal_update()
        if name != "Shoes":
            for v in bm.verts:
                v.co += v.normal * off
        cm = bpy.data.meshes.new(name)
        bm.to_mesh(cm)
        bm.free()
        co = bpy.data.objects.new(name, cm)
        bpy.context.scene.collection.objects.link(co)
        cm.materials.append(cloth_material(name + "Mat", col, S.get("blood", 1.0)) if name != "Shoes" else leather_material(col))
        # copy skin weights
        for g in ob.vertex_groups:
            co.vertex_groups.new(name=g.name)
        dt = co.modifiers.new("wt", "DATA_TRANSFER")
        dt.object = ob
        dt.use_vert_data = True
        dt.data_types_verts = {"VGROUP_WEIGHTS"}
        dt.vert_mapping = "NEAREST"
        bpy.context.view_layer.objects.active = co
        bpy.ops.object.datalayer_transfer(data_type="VGROUP_WEIGHTS") if False else None
        bpy.ops.object.modifier_apply(modifier="wt")
        so = co.modifiers.new("thick", "SOLIDIFY") if name != "Shoes" else None
        if so is None:
            co.parent = rig
            am = co.modifiers.new("Armature", "ARMATURE"); am.object = rig
            clothes.append(co)
            continue
        so.thickness = 0.004
        so.offset = -1
        bpy.ops.object.modifier_apply(modifier="thick")
        co.parent = rig
        am = co.modifiers.new("Armature", "ARMATURE")
        am.object = rig
        clothes.append(co)
    # tuck the skin under the clothes in a little so it never pokes through when moving
    me.update()
    for i in covered:
        v = me.vertices[i]
        v.co -= v.normal * 0.006
    return clothes


# ---------------------------------------------------------------- shirt flaps (physics bones)
FLAPS = 8


def add_flaps(rig, shirt):
    """Short bone chains around the bottom of the shirt. In the game these swing with
    spring physics (SpringBoneSimulator3D), so the shirt tail sways as the zombie moves."""
    me = shirt.data
    zs = [v.co.z for v in me.vertices]
    hem = min(zs)
    cen = Vector((0, 0, 0))
    ring = [v.co for v in me.vertices if v.co.z < hem + 0.05]
    for c in ring:
        cen += c
    cen /= max(1, len(ring))
    bpy.context.view_layer.objects.active = rig
    for o in bpy.context.scene.objects:
        o.select_set(o == rig)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = rig.data.edit_bones
    parent = eb.get("spine05") or eb.get("root")
    chains = []
    for k in range(FLAPS):
        ang = k / FLAPS * math.tau
        d = Vector((math.sin(ang), -math.cos(ang), 0))
        # find the shirt surface in that direction near the hem
        best, bd = None, 9.0
        for c in ring:
            dd = (Vector((c.x - cen.x, c.y - cen.y, 0)).normalized() - d).length
            if dd < bd:
                best, bd = c, dd
        top = Vector((best.x, best.y, hem + 0.17)) - d * 0.01
        mid = Vector((best.x, best.y, hem + 0.08))
        end = Vector((best.x, best.y, hem - 0.01)) + d * 0.01
        b1 = eb.new(f"flap{k}_1"); b1.head, b1.tail = top, mid; b1.parent = parent
        b2 = eb.new(f"flap{k}_2"); b2.head, b2.tail = mid, end; b2.parent = b1; b2.use_connect = True
        chains.append((d, b1.name, b2.name))
    bpy.ops.object.mode_set(mode="OBJECT")
    for _, n1, n2 in chains:
        for n in (n1, n2):
            shirt.vertex_groups.new(name=n)
    for v in me.vertices:
        h = v.co.z - hem
        if h > 0.17:
            continue
        amt = min(1.0, max(0.0, (0.17 - h) / 0.12))        # 0 at the top of the flap zone, 1 at the hem
        dv = Vector((v.co.x - cen.x, v.co.y - cen.y, 0)).normalized()
        # two nearest chains by angle, blended
        ranked = sorted(chains, key=lambda c: (c[0] - dv).length)[:2]
        d0, d1 = (ranked[0][0] - dv).length, (ranked[1][0] - dv).length
        w0 = d1 / max(d0 + d1, 1e-5)
        lower = 1.0 if h < 0.08 else 0.0
        for (dch, n1, n2), wc in ((ranked[0], w0), (ranked[1], 1 - w0)):
            nm = n2 if lower else n1
            shirt.vertex_groups[nm].add([v.index], amt * wc, "REPLACE")
        # scale down the body weights so everything still adds up to 1
        for g in v.groups:
            if not shirt.vertex_groups[g.group].name.startswith("flap"):
                g.weight *= (1.0 - amt)


# ---------------------------------------------------------------- hair (runner)
def make_hair(ob, rig, eyeL, eyeR, mouth, style="long"):
    """Stringy hair: a cap cut from the scalp of the body mesh, with ragged locks
    hanging down the back to the shoulders."""
    me = ob.data
    eye_z = (eyeL.z + eyeR.z) / 2
    eye_y = (eyeL.y + eyeR.y) / 2
    head_bones = {i for i, g in enumerate(ob.vertex_groups) if g.name in ("head", "neck03", "neck02")}

    def scalp(v):
        if not any(g.group in head_bones and g.weight > 0.5 for g in v.groups):
            return False
        c = v.co
        hairline = eye_z + 0.045 - max(0.0, c.y - eye_y - 0.02) * 0.9     # forehead high, drops toward the ears
        if abs(c.x) > 0.055 and c.y < eye_y + 0.075:
            hairline = max(hairline, eye_z + 0.02)                           # keep temples clear in front of the ears
        return c.z > hairline or (c.y > eye_y + 0.085 and c.z > mouth.z - 0.01)

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    dead = [f for f in bm.faces if f.material_index != 0 or not all(scalp(me.vertices[v.index]) for v in f.verts)]
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * 0.007
    if style == "buzz":
        for v in bm.verts:
            v.co -= v.normal * 0.004          # nearly flat to the scalp
    # ragged locks: extrude the back/side edge downward twice
    bm.edges.ensure_lookup_table()
    if style == "buzz":
        low = []
    else:
        low = None
    if low is None:
        low = [e for e in bm.edges if e.is_boundary and min(v.co.z for v in e.verts) < eye_z - 0.01]
    ext = bmesh.ops.extrude_edge_only(bm, edges=low) if low else {"geom": []}
    newv = [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]
    for v in newv:
        n = fractal(v.co * 45.0, 0.5, 2.0, 3)
        v.co.z -= 0.1 + max(-0.05, n) * 0.12
        v.co.y += 0.012
    bm.edges.ensure_lookup_table()
    e2 = [e for e in bm.edges if e.is_boundary and all(x in newv for x in e.verts)]
    ext2 = bmesh.ops.extrude_edge_only(bm, edges=e2) if e2 else {"geom": []}
    for v in [g for g in ext2["geom"] if isinstance(g, bmesh.types.BMVert)]:
        n = fractal(v.co * 40.0 + Vector((3, 0, 0)), 0.5, 2.0, 3)
        v.co.z -= 0.05 + max(0.0, n) * 0.18
        v.co.y += 0.02
    bm.normal_update()
    hm = bpy.data.meshes.new("Hair")
    bm.to_mesh(hm); bm.free()
    ho = bpy.data.objects.new("Hair", hm)
    bpy.context.scene.collection.objects.link(ho)
    # weights: copy from the body (head/neck)
    for g in ob.vertex_groups:
        ho.vertex_groups.new(name=g.name)
    dt = ho.modifiers.new("wt", "DATA_TRANSFER")
    dt.object = ob; dt.use_vert_data = True; dt.data_types_verts = {"VGROUP_WEIGHTS"}; dt.vert_mapping = "NEAREST"
    bpy.context.view_layer.objects.active = ho
    bpy.ops.object.modifier_apply(modifier="wt")
    so = ho.modifiers.new("thick", "SOLIDIFY"); so.thickness = 0.006; so.offset = 1
    bpy.ops.object.modifier_apply(modifier="thick")
    m, nt, bsdf = nodes_mat("HairMat")
    L = nt.links.new
    tc = N(nt, "ShaderNodeTexCoord")
    w = N(nt, "ShaderNodeTexWave", wave_type="BANDS", bands_direction="X", in_Scale=260.0, in_Distortion=1.5, in_Detail=4.0)
    L(tc.outputs["Object"], w.inputs["Vector"])
    c = mix(nt, (0.09, 0.07, 0.05), (0.2, 0.16, 0.11), ramp(nt, w.outputs[1], [(0.2, (0, 0, 0)), (0.9, (1, 1, 1))]))
    n = N(nt, "ShaderNodeTexNoise", in_Scale=6.0, in_Detail=6.0)
    L(tc.outputs["Object"], n.inputs["Vector"])
    c = mix(nt, c, (0.14, 0.03, 0.02), ramp(nt, n.outputs[0], [(0.58, (0, 0, 0)), (0.7, (0.8, 0.8, 0.8))]))   # dried blood clumps
    L(c, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.6
    bump = N(nt, "ShaderNodeBump", in_Strength=0.5, in_Distance=0.003)
    L(w.outputs[1], bump.inputs["Height"]); L(bump.outputs[0], bsdf.inputs["Normal"])
    hm.materials.append(m)
    for p in hm.polygons:
        p.use_smooth = True
    ho.parent = rig
    am = ho.modifiers.new("Armature", "ARMATURE"); am.object = rig
    return ho


# ---------------------------------------------------------------- baking
def bake_textures(obj, mat, size, tag, normal=True):
    """Bake a procedural material to image textures and rewire it to use them."""
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.device = "CPU"
    scn.cycles.samples = 1
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    imgs = {}
    for kind in ("albedo", "rough") + (("normal",) if normal else ()):
        img = bpy.data.images.new(f"{TYPE}_{tag}_{kind}", size, size, alpha=False)
        if kind != "albedo":
            img.colorspace_settings.name = "Non-Color"
        imgs[kind] = img
    tex = nt.nodes.new("ShaderNodeTexImage")
    nt.nodes.active = tex
    for o in bpy.context.scene.objects:
        o.select_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    # albedo + roughness via emission
    em = nt.nodes.new("ShaderNodeEmission")
    for kind, sock in (("albedo", "Base Color"), ("rough", "Roughness")):
        src = bsdf.inputs[sock]
        for l in list(em.inputs[0].links):
            nt.links.remove(l)
        if src.links:
            nt.links.new(src.links[0].from_socket, em.inputs[0])
        else:
            v = src.default_value
            em.inputs[0].default_value = (*v[:3], 1) if hasattr(v, "__len__") else (v, v, v, 1)
        nt.links.new(em.outputs[0], out.inputs[0])
        tex.image = imgs[kind]
        bpy.ops.object.bake(type="EMIT", margin=8, use_clear=True)
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    if normal:
        tex.image = imgs["normal"]
        bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT", margin=8, use_clear=True)
    nt.nodes.remove(em)
    for kind, img in imgs.items():
        img.filepath_raw = f"{OUT}/{img.name}.png"
        img.file_format = "PNG"
        img.save()
    # rewire: textures drive the BSDF from now on (this is what glTF exports)
    for n in list(nt.nodes):
        if n not in (bsdf, out):
            nt.nodes.remove(n)
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = imgs["albedo"]
    nt.links.new(t.outputs[0], bsdf.inputs["Base Color"])
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = imgs["rough"]
    nt.links.new(t.outputs[0], bsdf.inputs["Roughness"])
    if normal:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = imgs["normal"]
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(t.outputs[0], nm.inputs["Color"])
        nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])


def uv_unwrap(obj):
    bpy.context.view_layer.objects.active = obj
    for o in bpy.context.scene.objects:
        o.select_set(o == obj)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.01)
    bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------- preview pose / render
def aim(rig, name, direction):
    """Point a bone (its head->tail) along a world direction."""
    P = rig.pose.bones
    if name not in P:
        return
    pb = P[name]
    M = rig.matrix_world @ pb.matrix
    cur = (M.to_3x3() @ Vector((0, 1, 0))).normalized()
    q = cur.rotation_difference(Vector(direction).normalized())
    head = M.translation.copy()
    new = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ M
    pb.matrix = rig.matrix_world.inverted() @ new
    bpy.context.view_layer.update()


def pose_preview(rig):
    """A shambling pose, only for the preview pictures."""
    aim(rig, "spine03", (0, -0.25, 1))
    aim(rig, "spine01", (0, -0.2, 1))
    aim(rig, "neck01", (0.05, -0.45, 1))
    aim(rig, "head", (0.25, -0.25, 1))
    for side, sx in (("L", 1), ("R", -1)):
        up = (0.22 * sx, -0.95, -0.2) if side == "R" else (0.3 * sx, -0.8, -0.45)
        aim(rig, f"upperarm01.{side}", up)
        aim(rig, f"upperarm02.{side}", up)
        lo = (0.05 * sx, -1.0, 0.05) if side == "R" else (0.0, -0.9, -0.35)
        aim(rig, f"lowerarm01.{side}", lo)
        aim(rig, f"lowerarm02.{side}", lo)
    aim(rig, "upperleg01.R", (0.02, -0.3, -1)); aim(rig, "upperleg02.R", (0.02, -0.3, -1))
    aim(rig, "lowerleg01.R", (0.0, 0.05, -1)); aim(rig, "lowerleg02.R", (0.0, 0.05, -1))
    aim(rig, "upperleg01.L", (0.05, 0.12, -1)); aim(rig, "upperleg02.L", (0.05, 0.12, -1))
    aim(rig, "lowerleg01.L", (0.0, 0.3, -1)); aim(rig, "lowerleg02.L", (0.0, 0.3, -1))


def setup_render(res=(800, 1100)):
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.device = "CPU"
    scn.cycles.samples = 48
    scn.cycles.use_denoising = True
    scn.render.resolution_x, scn.render.resolution_y = res
    scn.view_settings.view_transform = "AgX"
    w = bpy.data.worlds.new("W"); scn.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.08, 0.09, 0.1, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    def light(loc, energy, size=1.5, col=(1, 1, 1)):
        ld = bpy.data.lights.new("L", "AREA"); ld.energy = energy; ld.size = size; ld.color = col
        lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (Vector((0, 0, 1.2)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    light((2.0, -2.5, 2.6), 420)
    light((-2.5, -1.2, 1.8), 140, col=(0.75, 0.85, 1.0))
    light((0.5, 2.5, 2.4), 300, col=(1.0, 0.9, 0.8))
    pd = bpy.data.meshes.new("floor")
    bmf = bmesh.new(); bmesh.ops.create_grid(bmf, x_segments=1, y_segments=1, size=6); bmf.to_mesh(pd); bmf.free()
    fl = bpy.data.objects.new("floor", pd); scn.collection.objects.link(fl)
    fl.data.materials.append(flat_material("floor", (0.12, 0.12, 0.12), 0.9))
    cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); scn.collection.objects.link(cam)
    scn.camera = cam
    return cam


def shoot(cam, loc, target, lens, path):
    cam.location = loc
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


# ---------------------------------------------------------------- main
def main():
    clear()
    vs, vts, faces = load_obj()
    shape(vs)
    ob, remap, scale, zmin = build_mesh(vs, vts, faces)
    rig = build_rig(ob, vs, remap, scale, zmin / scale if False else zmin)
    zmax = write_masks(ob, rig)
    skin = skin_material(*face_points(ob), zmax=zmax)
    for m in (skin, eye_material(), flat_material("Teeth", (0.5, 0.42, 0.28), 0.4), flat_material("Mouth", (0.18, 0.05, 0.05), 0.35)):
        ob.data.materials.append(m)
    if S.get("human"):
        ob.data.materials[1].node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*lin((0.86, 0.84, 0.8)), 1)
        ob.data.materials.append(flat_material("Iris", (0.28, 0.2, 0.12), 0.2))
        ob.data.materials.append(flat_material("Pupil", (0.02, 0.02, 0.02), 0.15))
        ob.data.materials[2].node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*lin((0.86, 0.82, 0.72)), 1)
        me = ob.data
        cen = {}
        for p in me.polygons:
            if p.material_index == 1:
                cen.setdefault(p.center.x > 0, []).append(p.center)
        cen = {k: sum(v, Vector()) / len(v) for k, v in cen.items()}
        for p in me.polygons:
            if p.material_index == 1:
                d = (p.center - cen[p.center.x > 0]).normalized()
                ang = math.degrees(d.angle(Vector((0, -1, 0))))
                if ang < 11:
                    p.material_index = 5
                elif ang < 27:
                    p.material_index = 4
        print("EYE polys", sum(1 for p in me.polygons if p.material_index in (1, 4, 5)))
    for p in ob.data.polygons:
        p.use_smooth = True
    clothes = make_clothes(ob, rig)
    if S.get("flaps", True):
        add_flaps(rig, next(c for c in clothes if c.name == "Shirt"))
    if S.get("hair") and S["hair"] != "buzz":
        clothes.append(make_hair(ob, rig, *face_points(ob), style="buzz" if S["hair"] == "buzz" else "long"))
    for c in clothes:
        for p in c.data.polygons:
            p.use_smooth = True
    print("BUILD verts", len(ob.data.vertices), "bones", len(rig.data.bones), "clothes", [len(c.data.vertices) for c in clothes])
    if "--nobake" not in sys.argv:
        bake_textures(ob, skin, BAKE, "skin")
        for c in clothes:
            uv_unwrap(c)
            bake_textures(c, c.data.materials[0], BAKE // 2, c.name.lower())
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{TYPE}.blend")
    if RENDER:
        cam = setup_render()
        pose_preview(rig)
        h = S["height"]
        shoot(cam, (1.4, -3.4, h * 0.62), (0, 0, h * 0.52), 50, f"{OUT}/{TYPE}_full.png")
        bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y = 640, 800
        hd = rig.matrix_world @ rig.pose.bones["head"].head
        shoot(cam, hd + Vector((0.3, -0.75, 0.05)), hd + Vector((0, -0.05, 0.06)), 75, f"{OUT}/{TYPE}_face.png")


if __name__ == "__main__":
    main()
