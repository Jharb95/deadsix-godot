"""
Gives the first-person arms of a base body their own, much closer pictures, with the detail a hand has from up close.

  python arms_detail.py <Characters dir> <man|woman> [--look=<dir>]

Run it after arms_from_body.py, which makes <name>_arms.gltf with the whole body's pictures: there a hand is a couple of
hundred dots across, and from where its owner looks at it the skin is flat. This lays the arms' skin out again so that it
fills a picture of its own, the hands closer than the upper arms, carries the body's pictures over, and adds what they are
too coarse to hold: the folds over every knuckle and the creases under it, veins and tendons on the back of the hand, veins
along the forearm, and pores. The folds are worked out from where the finger bones are, so they sit on the joints.

Writes <name>_arms_albedo.jpg, _normal.jpg and _orm.jpg, and points <name>_arms.gltf at them. Needs bpy, numpy, scipy, pillow.
"""
import bpy, json, os, sys
import numpy as np
from mathutils import Vector
from scipy import ndimage
from PIL import Image

FOLDER, NAME = os.path.abspath(sys.argv[1]), sys.argv[2]
LOOK = next((os.path.abspath(a[7:]) for a in sys.argv if a.startswith("--look=")), None)
SIZE = 2048
SOFT = {"man": 1.0, "woman": 0.55}[NAME]        # how much of the veins and tendons shows
PATH = f"{FOLDER}/{NAME}_arms.gltf"
g = json.load(open(PATH))
if any("_arms_" in i["uri"] for i in g["images"]):
    sys.exit(f"{NAME}_arms.gltf already has its own pictures: run arms_from_body.py first")

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=PATH)
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
ob = next(o for o in bpy.data.objects if o.type == "MESH" and o.data.materials)        # the importer adds a ball to show bones with
me = ob.data
rig.data.pose_position = "REST"
bpy.context.view_layer.update()

# ---------------------------------------------------------------- the new layout
old = me.uv_layers[0]
old.name = "old"
me.uv_layers.new(name="new")
me.uv_layers.active = me.uv_layers["new"]
me.uv_layers["old"].active_render = True
names = {gr.index: gr.name for gr in ob.vertex_groups}


def part(v):
    w = {"hand": 0.0, "fore": 0.0, "upper": 0.0}
    for gr in v.groups:
        n = names[gr.group]
        w["upper" if n.startswith("upperarm") else "fore" if n.startswith("lowerarm") else "hand"] += gr.weight
    return max(w, key=w.get)


# pieces of skin that hang together are one island (the file has a corner twice wherever two islands meet)
top = list(range(len(me.vertices)))
def find(i):
    while top[i] != i:
        top[i] = top[top[i]]
        i = top[i]
    return i
for e in me.edges:
    a, b = find(e.vertices[0]), find(e.vertices[1])
    if a != b:
        top[a] = b
# ... or wherever the light falls differently on two sides, and those are still one island: the same place and the same spot in it
same = {}
spot = {l.vertex_index: me.uv_layers["old"].data[l.index].uv for l in me.loops}
for v in me.vertices:
    key = tuple(round(x, 5) for x in (*v.co, *spot[v.index]))
    a, b = find(v.index), find(same.setdefault(key, v.index))
    if a != b:
        top[a] = b
islands = {}
for l in me.loops:
    islands.setdefault(find(l.vertex_index), []).append(l.index)
CLOSER = {"hand": 1.7, "fore": 1.0, "upper": 0.55}
for o in bpy.data.objects:
    o.select_set(o == ob)
bpy.context.view_layer.objects.active = ob
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.select_all(action="SELECT")
bpy.ops.uv.average_islands_scale()
bpy.ops.object.mode_set(mode="OBJECT")
uv = np.zeros(len(me.loops) * 2)
me.uv_layers["new"].data.foreach_get("uv", uv)        # (a layer looked up before a change of mode is gone after it)
uv = uv.reshape(-1, 2)
for loops in islands.values():
    kinds = [part(me.vertices[me.loops[l].vertex_index]) for l in loops]
    k = CLOSER[max(set(kinds), key=kinds.count)]
    mid = uv[loops].mean(0)
    uv[loops] = mid + (uv[loops] - mid) * k
me.uv_layers["new"].data.foreach_set("uv", uv.reshape(-1))
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.uv.pack_islands(margin=0.004, rotate=True)
bpy.ops.object.mode_set(mode="OBJECT")
uv = uv.reshape(-1)
me.uv_layers["new"].data.foreach_get("uv", uv)
uv = uv.reshape(-1, 2)

# ---------------------------------------------------------------- carry the pictures over
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.samples = 4
sc.cycles.device = "CPU"
sc.render.bake.margin = 16
sc.render.bake.margin_type = "EXTEND"
sc.render.bake.use_clear = True
mat = ob.active_material
nt = mat.node_tree
out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
shader = out.inputs[0].links[0].from_socket
which = nt.nodes.new("ShaderNodeUVMap")
which.uv_map = "old"
source = {}
for n in nt.nodes:
    if n.type == "TEX_IMAGE":
        nt.links.new(which.outputs[0], n.inputs[0])
        source[next(k for k in ("albedo", "normal", "orm") if n.image.name.endswith(k) or k in n.image.name)] = n
    if n.type == "NORMAL_MAP":
        n.uv_map = "old"
glow = nt.nodes.new("ShaderNodeEmission")
where = nt.nodes.new("ShaderNodeNewGeometry")
onto = nt.nodes.new("ShaderNodeTexImage")
nt.nodes.active = onto
for n in nt.nodes:
    n.select = n == onto


def bake(what, kind="EMIT", floats=False, colour=False):
    img = bpy.data.images.new("baked_" + str(what)[:20], SIZE, SIZE, alpha=False, float_buffer=floats)
    img.colorspace_settings.name = "sRGB" if colour else "Non-Color"
    onto.image = img
    if kind == "EMIT":
        nt.links.new(what, glow.inputs[0])
        nt.links.new(glow.outputs[0], out.inputs[0])
    else:
        nt.links.new(shader, out.inputs[0])
    bpy.ops.object.bake(type=kind, **({"normal_space": "TANGENT"} if kind == "NORMAL" else {}))
    px = np.zeros(SIZE * SIZE * 4, np.float32)
    img.pixels.foreach_get(px)
    return px.reshape(SIZE, SIZE, 4)[::-1, :, :3].astype(np.float64)        # the top row first, like a picture file


albedo = bake(source["albedo"].outputs[0], colour=True)
orm = bake(source["orm"].outputs[0])
P = bake(where.outputs["Position"], floats=True)
N = bake(where.outputs["Normal"], floats=True)
normal = bake(None, "NORMAL")
# past the edge of every island, whatever is nearest on it: a picture seen from far away is blurred, and would blur the black in
covered = np.abs(P).sum(2) > 0
_, (iy, ix) = ndimage.distance_transform_edt(~covered, return_indices=True)
albedo, orm, P, N, normal = (a[iy, ix] for a in (albedo, orm, P, N, normal))
N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-6)
M = ob.matrix_world
assert (M.to_translation().length < 1e-6) and abs(M.to_scale().x - 1) < 1e-6, "the skin isn't where the bones are"

# ---------------------------------------------------------------- the detail, as heights in metres
rng = np.random.default_rng(7)
h = np.zeros((SIZE, SIZE))                  # the skin's height above where it was
fold = np.zeros((SIZE, SIZE))               # 1 in the bottom of a fold
red = np.zeros((SIZE, SIZE))                # 1 where the skin over a knuckle is redder
vein = np.zeros((SIZE, SIZE))


def soft(n, fine, coarse):
    """noise with grains between `fine` and `coarse` dots across, between about -1 and 1"""
    a = ndimage.gaussian_filter(n, fine) - ndimage.gaussian_filter(n, coarse)
    return a / (a.std() * 2.5)


white = rng.standard_normal((SIZE, SIZE))
grain = soft(white, 0.8, 2.5)
wave = soft(rng.standard_normal((SIZE, SIZE)), 14, 40)
lumps = soft(rng.standard_normal((SIZE, SIZE)), 40, 120)


def step(a, b, x):
    k = np.clip((x - a) / (b - a), 0, 1)
    return k * k * (3 - 2 * k)


def bump(x, wide):
    return np.exp(-(x / wide) ** 2)


def head(bone):
    return np.array(rig.matrix_world @ rig.data.bones[bone].head_local)


for S in ("L", "R"):
    wrist = head("wrist." + S)
    elbow = head("lowerarm01." + S)
    knuckle = {f: head(f"finger{f}-1.{S}") for f in range(1, 6)}
    along = knuckle[3] - wrist
    length = np.linalg.norm(along)
    big = length / 0.1175                   # this hand against the man's
    along /= length
    across = knuckle[2] - knuckle[5]
    # the back of the hand faces this way: as ArmBones.palmWay, the other way round
    back = -np.cross(along, across) * (1 if S == "L" else -1)
    back /= np.linalg.norm(back)
    across = np.cross(back, along)          # from the little finger's side to the first finger's, square to the other two
    rel = P - wrist
    onBack = step(0.1, 0.8, N @ back)
    inPalm = step(0.1, 0.8, -(N @ back))

    # ---- every finger joint: folds over it, creases under it
    for f in range(1, 6):
        for k in (1, 2, 3):
            at = head(f"finger{f}-{k}.{S}")
            # along the finger here: to the next joint, or from the one before (a bone's own tail in an imported file points anywhere)
            way = head(f"finger{f}-{k + 1}.{S}") - at if k < 3 else at - head(f"finger{f}-{k - 1}.{S}")
            way /= np.linalg.norm(way)
            r = P - at
            t = r @ way
            off = np.linalg.norm(r - t[..., None] * way, axis=2)
            thick = (0.0125 if f == 1 else 0.0105) * big
            near = step(thick * 1.3, thick * 0.7, off) * step(0.011 * big, 0.006 * big, np.abs(t))
            if not near.any():
                continue
            first = k == 1 and f > 1                    # the big knuckles: wider, shallower
            t2 = t + wave * 0.0005 * big
            over = np.zeros_like(h)
            for c, deep in ((-0.0024, 0.7), (0.0, 1.0), (0.0023, 0.8)):
                over = np.maximum(over, deep * bump(t2 - c * big * (1.5 if first else 1.0), 0.00060 * big))
            over *= near * onBack * (0.2 if first else 1.0)       # deep ones there read as a dent in the knuckle
            under = np.maximum(bump(t2, 0.00055 * big), 0.6 * bump(t2 - 0.0021 * big, 0.00045 * big)) * near * inPalm * (0.0 if first else 1.0)
            h -= over * 0.00045 * big + under * 0.00050 * big
            fold[:] = np.maximum(fold, np.maximum(over, under))
            if k < 3:
                red[:] = np.maximum(red, bump(off, thick * 1.1) * bump(t, 0.007 * big) * onBack * (1.0 if k == 1 else 0.7))

    # ---- the back of the hand: tendons to the knuckles, veins between them
    s = (rel @ along) / length                          # 0 at the wrist, 1 at the knuckles
    q = (rel @ across) / length
    on = onBack * step(-0.05, 0.1, s) * step(0.97, 0.72, s) * step(0.62, 0.5, np.abs(q))      # gone before the knuckles: a ridge that stops on one leaves a notch
    for f in (2, 3, 4, 5):
        end = (knuckle[f] - wrist) @ across / length
        line = end * (0.25 + 0.75 * s)                  # they fan out from the wrist
        h += on * step(0.25, 0.6, s) * bump((q - line) * length, 0.0024 * big) * 0.00050 * big * SOFT
    for start, end, sway, phase in ((0.05, 0.19, 0.035, 0.3), (-0.02, -0.12, 0.04, 2.1), (-0.10, -0.30, 0.03, 4.0), (0.12, 0.33, 0.025, 5.2)):
        line = start + (end - start) * s + sway * np.sin(s * 7.0 + phase) + lumps * 0.012
        v = on * step(0.0, 0.2, s) * step(0.98, 0.8, s) * bump((q - line) * length, 0.0016 * big)
        h += v * 0.00070 * big * SOFT
        vein[:] = np.maximum(vein, v)

    # ---- the forearm: veins that wander down it
    axis = wrist - elbow
    span = np.linalg.norm(axis)
    axis /= span
    r = P - elbow
    t = (r @ axis) / span
    out_ = r - (t * span)[..., None] * axis
    far = np.linalg.norm(out_, axis=2)
    e1 = back - (back @ axis) * axis
    e1 /= np.linalg.norm(e1)
    e2 = np.cross(axis, e1)
    round_ = np.arctan2(out_ @ e2, out_ @ e1)
    onArm = step(0.12, 0.3, t) * step(1.02, 0.94, t)
    for where_, sway, turns, phase, strong in ((0.5, 0.35, 5.0, 0.0, 1.0), (-0.9, 0.3, 4.0, 1.7, 0.8), (2.3, 0.4, 3.0, 3.1, 0.7), (-2.4, 0.3, 4.5, 4.4, 0.6)):
        line = where_ + sway * np.sin(t * turns + phase) + lumps * 0.12
        gap = (round_ - line + np.pi) % (2 * np.pi) - np.pi
        v = onArm * bump(gap * far, 0.0019 * big) * strong
        h += v * 0.00070 * big * SOFT
        vein[:] = np.maximum(vein, v)

# pores, and the fine cross-hatch a hand's skin has
h += grain * 0.00005

# ---------------------------------------------------------------- into the pictures
# how many metres one dot is, either way, from how far apart the places of neighbouring dots are
dx = np.linalg.norm(np.gradient(P, axis=1), axis=2)
dy = np.linalg.norm(np.gradient(P, axis=0), axis=2)
dx = np.clip(ndimage.gaussian_filter(dx, 2), 5e-5, 2e-3)
dy = np.clip(ndimage.gaussian_filter(dy, 2), 5e-5, 2e-3)
hs = ndimage.gaussian_filter(h, 0.6)
sx = np.gradient(hs, axis=1) / dx
sy = np.gradient(hs, axis=0) / dy               # rows run down the picture, the layout's second way runs up it
n = normal * 2 - 1
n[..., 0] -= sx
n[..., 1] += sy
n /= np.linalg.norm(n, axis=2, keepdims=True)
normal = n * 0.5 + 0.5

fold = ndimage.gaussian_filter(fold, 0.6)
albedo *= (1 - 0.16 * fold)[..., None]
albedo *= (1 + 0.025 * soft(white, 1.5, 6))[..., None]
albedo += (red * 0.5)[..., None] * np.array([0.030, -0.018, -0.016])
albedo += (ndimage.gaussian_filter(vein, 1.5) * SOFT)[..., None] * np.array([-0.022, -0.004, 0.012])
orm[..., 0] *= 1 - 0.35 * fold                                   # less light gets into a fold
orm[..., 1] = np.clip(orm[..., 1] + 0.06 * fold + 0.02 * grain, 0, 1)


def save(a, kind, quality):
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(f"{FOLDER}/{NAME}_arms_{kind}.jpg", quality=quality, subsampling=0)


save(albedo, "albedo", 92)
save(normal, "normal", 95)
save(orm, "orm", 90)

# ---------------------------------------------------------------- the new layout into the file
raw = bytearray(open(f"{FOLDER}/{g['buffers'][0]['uri']}", "rb").read())
prim = g["meshes"][0]["primitives"][0]


def view(i, kind, wide):
    a = g["accessors"][i]
    v = g["bufferViews"][a["bufferView"]]
    start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    return np.frombuffer(bytes(raw), kind, a["count"] * wide, start).reshape(a["count"], wide), start


at, _ = view(prim["attributes"]["POSITION"], "<f4", 3)
was, start = view(prim["attributes"]["TEXCOORD_0"], "<f4", 2)
# the importer keeps the file's corners in the file's order
co = np.zeros(len(me.vertices) * 3)
me.vertices.foreach_get("co", co)
co = co.reshape(-1, 3)
assert len(co) == len(at) and np.abs(np.column_stack([co[:, 0], co[:, 2], -co[:, 1]]) - at).max() < 1e-4, "the corners came in in another order"
moved = np.zeros((len(at), 2), "<f4")
for l in me.loops:
    moved[l.vertex_index] = (uv[l.index][0], 1 - uv[l.index][1])
raw[start:start + moved.nbytes] = moved.tobytes()
open(f"{FOLDER}/{g['buffers'][0]['uri']}", "wb").write(raw)
m = g["materials"][0]
g["images"] = [{"mimeType": "image/jpeg", "name": f"{NAME}_arms_{k}", "uri": f"{NAME}_arms_{k}.jpg"} for k in ("normal", "albedo", "orm")]
g["textures"] = [{"sampler": 0, "source": i} for i in range(3)]
m["normalTexture"] = {"index": 0}
m["pbrMetallicRoughness"]["baseColorTexture"] = {"index": 1}
m["pbrMetallicRoughness"]["metallicRoughnessTexture"] = {"index": 2}
if "occlusionTexture" in m:
    m["occlusionTexture"] = {"index": 2}
json.dump(g, open(PATH, "w", newline="\n"), separators=(",", ":"))
print(NAME, "arms: their own pictures,", len(islands), "islands, a dot is", round(float(np.median(dx)) * 1000, 2), "mm")
if LOOK:
    for a, k in ((albedo, "albedo"), (normal, "normal"), (h[..., None] * 1500 + 0.5 + np.zeros(3), "height")):
        Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).resize((1024, 1024)).save(f"{LOOK}/{NAME}_arms_{k}.jpg", quality=85)
