"""The base bodies of the players: the man and the woman of Quaternius' Universal Base Characters (CC0), hung on the game's own
skeleton, so every pose, grip and reload the game works out for the soldier fits them too.

  MH_DATA=<makehuman/data> python build_base.py <male|female> <out_dir> <pack_dir> [--export=<dir>] [--look]

<pack_dir> is the unpacked "Universal Base Characters[Standard]". What happens:
  1. the game's skeleton is built as for every soldier (build_body.py), around a MakeHuman body of about the same build
  2. the pack's body comes in standing in a T, with its own skeleton. That skeleton is posed until shoulders, elbows, wrists,
     fingers, hips, knees and ankles are where the game's are, and the mesh is kept in that shape
  3. the pack's skeleton is thrown away. Each point of the body takes its bones from the nearest skin of the MakeHuman body
  4. eyes, eyebrows and hair follow the head
"""
import bpy, os, sys, json, shutil, tempfile
from mathutils import Vector, Matrix

ARGS = sys.argv[:]
KIND = next(a for a in ARGS[1:] if a in ("male", "female"))
PATHS = [a for a in ARGS[2:] if not a.startswith("--") and a != KIND]
OUT, PACK = os.path.abspath(PATHS[0]), os.path.abspath(PATHS[1])
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.argv = ["build_body", KIND, OUT, "--nohair"]
import build_body as bb
bz = bb.bz

FILE = {"male": "Superhero_Male_FullBody", "female": "Superhero_Female_FullBody"}[KIND]
NAME = {"male": "man", "female": "woman"}[KIND]
HAIR = {"male": "Hair_Buzzed", "female": "Hair_Long"}[KIND]
HAIR_TINT = (0.16, 0.10, 0.07, 1)
FINGERS = {"thumb": 1, "index": 2, "middle": 3, "ring": 4, "pinky": 5}


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    keep = [o for o in new if not (o.type == "MESH" and o.name.startswith("Icosphere"))]
    for o in new:
        if o not in keep:                                               # the importer's shape for bones
            bpy.data.objects.remove(o)
    return keep


# How big the pack's hands are made on these bodies: along the hand and its fingers, and across them (and through).
# The pack draws hands larger than life: the man's is 22 cm from the wrist to the tip of the middle finger and 9.4 cm across
# the knuckles, on a body of 1.85 m. Real ones are about 19.3 by 8.5 (a man) and 17.5 by 7.5 (a woman): next to a gun of real
# size, the pack's hand made its grip look like a toy's.
HAND = {"male": (0.89, 0.90), "female": (0.93, 0.88)}[KIND]


def hand_frame(wrist, middle, across):
    """A hand's own directions: across the knuckles (little finger to first), along it (wrist to middle knuckle), and through it."""
    y = (middle - wrist).normalized()
    x = (across - y * across.dot(y)).normalized()
    return Matrix((x, y, x.cross(y))).transposed()


def own_hands_shape(q, rig):
    """The MakeHuman skeleton's hand isn't the pack's: its knuckles are elsewhere and its fingers are other lengths (a woman's
    are a quarter shorter, and narrower set). Moving each of the pack's fingers onto it squeezed them short at their full
    thickness and sheared the skin at the knuckles. So on these bodies the game's skeleton takes the pack's hand, at the size
    in HAND: every knuckle where the pack has it, seen from the wrist, and every finger bone as long. The wrist stays where
    it is and every bone still points the way it did, so the grips, which only turn joints, hold as before."""
    Q = q.matrix_world
    at = lambda b: Q @ q.data.bones[b].head_local
    W = rig.matrix_world
    H = lambda b: W @ rig.data.bones[b].head_local
    long, across = HAND
    size = Matrix.Diagonal((across, long, across))
    put = {}
    for s, S in (("l", "L"), ("r", "R")):
        theirs = hand_frame(at("hand_" + s), at("middle_01_" + s), at("index_01_" + s) - at("pinky_01_" + s))
        ours = hand_frame(H("wrist." + S), H("finger3-1." + S), H("finger2-1." + S) - H("finger5-1." + S))
        for f, n in FINGERS.items():
            first = H("wrist." + S) + ours @ size @ theirs.transposed() @ (at(f"{f}_01_{s}") - at("hand_" + s))
            lens = [(at(f"{f}_0{i + 1}_{s}") - at(f"{f}_0{i}_{s}")).length * long for i in (1, 2)]
            put[f"finger{n}-%d.{S}"] = (W.inverted() @ first, lens)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (first, lens) in put.items():
        b = [rig.data.edit_bones[name % i] for i in (1, 2, 3)]
        way = [(x.tail - x.head).normalized() for x in b]
        lens = lens + [(b[2].tail - b[2].head).length * lens[1] / (b[1].tail - b[1].head).length]
        for i in range(3):
            b[i].use_connect = False
            b[i].head = first if i == 0 else b[i - 1].tail
            b[i].tail = b[i].head + way[i] * lens[i]
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()


def stretch(rot, along, long, across):
    """How much each of a bone's own three directions grows when it is made `long` times as long along `along` and `across`
    times as thick. rot: the bone's directions as it came."""
    out = []
    for i in range(3):
        a = rot.col[i].normalized()
        c = a.dot(along)
        out.append(((long * c) ** 2 + across * across * (1 - c * c)) ** 0.5)
    return Matrix.Diagonal((out[0], out[1], out[2], 1))


def fit(q, rig):
    """Poses the pack's skeleton so its joints are where the game's are."""
    own_hands_shape(q, rig)
    W = rig.matrix_world
    H = lambda b: W @ rig.data.bones[b].head_local
    T = lambda b: W @ rig.data.bones[b].tail_local
    rest = {b.name: (q.matrix_world @ b.head_local, q.matrix_world @ b.tail_local, (q.matrix_world @ b.matrix_local).to_3x3()) for b in q.data.bones}
    hip_q = rest["thigh_l"][0].copy(); hip_q.x = 0
    hip_m = H("upperleg01.L").copy(); hip_m.x = 0
    shift = hip_m - hip_q
    want = {}                                                           # bone: (where its joint goes, where it points to)
    for s, S in (("l", "L"), ("r", "R")):
        ankle = H(f"foot.{S}").copy()
        ankle.z = rest[f"foot_{s}"][0].z                               # soles stay on the ground
        want[f"upperarm_{s}"] = (H(f"upperarm01.{S}"), H(f"lowerarm01.{S}"))
        want[f"lowerarm_{s}"] = (H(f"lowerarm01.{S}"), H(f"wrist.{S}"))
        want[f"hand_{s}"] = (H(f"wrist.{S}"), H(f"finger3-1.{S}"), H(f"finger2-1.{S}") - H(f"finger5-1.{S}"))
        for f, n in FINGERS.items():
            for i in (1, 2, 3):
                want[f"{f}_0{i}_{s}"] = (H(f"finger{n}-{i}.{S}"), T(f"finger{n}-{i}.{S}"))
        want[f"thigh_{s}"] = (H(f"upperleg01.{S}"), H(f"lowerleg01.{S}"))
        want[f"calf_{s}"] = (H(f"lowerleg01.{S}"), ankle)
        want[f"foot_{s}"] = (ankle, None)
    turn = {}                                                           # how far each bone has been turned from how it came
    for b in q.data.bones:
        b.inherit_scale = "NONE"
    bpy.context.view_layer.objects.active = q
    bpy.ops.object.mode_set(mode="POSE")
    for b in q.data.bones:                                              # parents come first
        pb = q.pose.bones[b.name]
        head, tail, rot = rest[b.name]
        R = turn[b.parent.name] if b.parent else Matrix.Identity(3)
        if b.name == "pelvis":
            pb.matrix = q.matrix_world.inverted() @ Matrix.Translation(head + shift) @ rot.to_4x4()
        elif b.name in want:
            w = want[b.name]
            at, to = w[0], w[1]
            grow = Matrix.Identity(4)
            if b.name.startswith("hand"):                               # a hand is measured to the middle knuckle, as in the game
                tail = rest["middle_01_" + b.name[-1]][0]
            finger = b.name[:-5] in FINGERS
            if finger and b.name[-4:-2] != "03":                        # a finger bone is measured to its next joint
                tail = rest[b.name[:-4] + "0%d" % (int(b.name[-3]) + 1) + b.name[-2:]][0]
            if to is not None:
                came = (tail - head).normalized()
                was = R @ came
                R = was.rotation_difference((to - at).normalized()).to_matrix() @ R
                if b.name.startswith("hand"):                           # and the knuckles lie the same way
                    s = b.name[-1]
                    across = rest[f"index_01_{s}"][0] - rest[f"pinky_01_{s}"][0]
                    axis = (to - at).normalized()
                    a = R @ across
                    a = (a - axis * a.dot(axis)).normalized()
                    c = (w[2] - axis * w[2].dot(axis)).normalized()
                    R = a.rotation_difference(c).to_matrix() @ R
                # hands and fingers are made smaller as a whole (HAND); arms and legs only longer or shorter
                thick = HAND[1] if b.name.startswith("hand") or finger else 1.0
                long = HAND[0] if finger else (to - at).length / (tail - head).length
                grow = stretch(rot, came, long, thick)
            pb.matrix = q.matrix_world.inverted() @ Matrix.Translation(at) @ (R @ rot).to_4x4() @ grow
        else:
            turn[b.name] = R
            continue
        turn[b.name] = R
        bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode="OBJECT")
    return shift


def keep_shape(o):
    """The mesh stays as its skeleton holds it now, and lets go of the skeleton."""
    bpy.context.view_layer.objects.active = o
    for x in bpy.context.scene.objects:
        x.select_set(x == o)
    for m in list(o.modifiers):
        if m.type == "ARMATURE":
            bpy.ops.object.modifier_apply(modifier=m.name)
    world = o.matrix_world.copy()
    o.parent = None
    o.matrix_world = world
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    hands = own_hands(o)
    o.vertex_groups.clear()
    return hands


def own_hands(o):
    """How the pack skinned its own hands, under the game's bone names: {vertex: {bone: weight}}.
    Fingers this thin can't borrow their skin from another body's: the nearest skin is often the next finger's."""
    names = {}
    for g in o.vertex_groups:
        part, _, side = g.name.rpartition("_")
        if side not in ("l", "r"):
            continue
        if part == "hand":
            names[g.index] = "wrist." + side.upper()
        elif part[:-3] in FINGERS and part[-2:] in ("01", "02", "03"):
            names[g.index] = "finger%d-%d.%s" % (FINGERS[part[:-3]], int(part[-1]), side.upper())
    hands = {}
    for v in o.data.vertices:
        w = {names[g.group]: g.weight for g in v.groups if g.group in names and g.weight > 0.001}
        if w:
            hands[v.index] = w
    return hands


def blend_wrists(o, rig, reach=0.09, rounds=30):
    """The pack's hand skin meets the borrowed forearm skin in one hard line around the wrist: when the hand turns or bends,
    the skin folds along it, and where the mesh is split there (two corners in one place) it even opens up. Around each wrist,
    every corner's weights become the average of its neighbours', again and again, so the forearm's skin gives way to the hand's
    gradually; corners in one place count as one corner. Finger skin is left alone."""
    me = o.data
    one = {}
    spot = [one.setdefault(tuple(round(c, 5) for c in v.co), v.index) for v in me.vertices]
    near = {}
    for e in me.edges:
        a, c = spot[e.vertices[0]], spot[e.vertices[1]]
        if a != c:
            near.setdefault(a, set()).add(c)
            near.setdefault(c, set()).add(a)
    name = {g.index: g.name for g in o.vertex_groups}
    for side in ("L", "R"):
        at = o.matrix_world.inverted() @ (rig.matrix_world @ rig.data.bones["wrist." + side].head_local)
        members, ws, fixed = {}, {}, set()
        for v in me.vertices:
            if (v.co - at).length > reach:
                continue
            members.setdefault(spot[v.index], []).append(v.index)
        for k, vs in members.items():
            w = {}
            for i in vs:
                for g in me.vertices[i].groups:
                    if g.weight > 0:
                        w[name[g.group]] = w.get(name[g.group], 0.0) + g.weight / len(vs)
            ws[k] = w
            # fingers keep their own skin, and the rim stays as it was so nothing jumps at the edge
            if sum(x for n, x in w.items() if n.startswith("finger")) > 0.05 or (me.vertices[k].co - at).length > reach * 0.85:
                fixed.add(k)
        for _ in range(rounds):
            new = {}
            for k, w in ws.items():
                ns = [ws[j] for j in near.get(k, ()) if j in ws]
                if k in fixed or not ns:
                    continue
                mix = {}
                for n in ns + [w]:
                    for b, x in n.items():
                        mix[b] = mix.get(b, 0.0) + x / (len(ns) + 1)
                new[k] = mix
            ws.update(new)
        for k, w in ws.items():
            if k in fixed and len(members[k]) == 1:
                continue
            total = sum(w.values()) or 1.0
            for i in members[k]:
                for g in list(me.vertices[i].groups):
                    o.vertex_groups[g.group].remove([i])
                for b, x in w.items():
                    if x / total > 0.002:
                        o.vertex_groups[b].add([i], x / total, "REPLACE")


def hang(o, rig, source=None, hands=None):
    """On the game's skeleton: like the nearest skin of the MakeHuman body, or all on the head."""
    if source:
        for g in source.vertex_groups:
            o.vertex_groups.new(name=g.name)
        m = o.modifiers.new("w", "DATA_TRANSFER")
        m.object, m.use_vert_data, m.data_types_verts = source, True, {"VGROUP_WEIGHTS"}
        m.vert_mapping, m.layers_vgroup_select_src, m.layers_vgroup_select_dst = "POLYINTERP_NEAREST", "ALL", "NAME"
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier=m.name)
        for i, own in (hands or {}).items():
            rest = max(0.0, 1.0 - sum(own.values()))
            for g in o.data.vertices[i].groups:
                o.vertex_groups[g.group].add([i], g.weight * rest, "REPLACE")
            for name, w in own.items():
                o.vertex_groups[name].add([i], w, "ADD")
        blend_wrists(o, rig)
    else:
        o.vertex_groups.new(name="head").add(range(len(o.data.vertices)), 1.0, "REPLACE")
    o.parent = rig
    a = o.modifiers.new("Armature", "ARMATURE")
    a.object = rig


def tint(o, col):
    for m in o.data.materials:
        nt = m.node_tree
        b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        l = b.inputs["Base Color"].links
        if l and not m.get("tinted"):
            m["tinted"] = True
            src = l[0].from_socket
            mx = nt.nodes.new("ShaderNodeMix")
            mx.data_type, mx.blend_type = "RGBA", "MULTIPLY"
            mx.inputs[0].default_value = 1
            mx.inputs[7].default_value = col
            nt.links.new(src, mx.inputs[6])
            nt.links.new(mx.outputs[2], b.inputs["Base Color"])


def export(rig, objs, dest):
    os.makedirs(dest, exist_ok=True)
    for o in objs:
        bpy.context.view_layer.objects.active = o
        for x in bpy.context.scene.objects:
            x.select_set(x == o)
        bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    for x in bpy.context.scene.objects:
        x.select_set(x in objs or x == rig)
    tmp = tempfile.mkdtemp()
    bpy.ops.export_scene.gltf(filepath=f"{tmp}/{NAME}.gltf", export_format="GLTF_SEPARATE", use_selection=True, export_animations=False,
                              export_image_format="JPEG", export_jpeg_quality=92, export_skins=True, export_yup=True)
    g = json.load(open(f"{tmp}/{NAME}.gltf"))
    for m in g["materials"]:
        pbr = m.get("pbrMetallicRoughness", {})
        for slot, tag in ((pbr.get("baseColorTexture"), "albedo"), (pbr.get("metallicRoughnessTexture"), "orm"), (m.get("normalTexture"), "normal")):
            if slot:
                im = g["images"][g["textures"][slot["index"]]["source"]]
                if not im["uri"].startswith(NAME + "_"):
                    name = f"{NAME}_{m['name']}_{tag}"
                    ext = im["uri"].rsplit(".", 1)[1]
                    shutil.copy(f"{tmp}/{im['uri']}", f"{dest}/{name}.{ext}")
                    im["uri"], im["name"] = f"{name}.{ext}", name
    json.dump(g, open(f"{dest}/{NAME}.gltf", "w", newline="\n"), separators=(",", ":"))
    shutil.copy(f"{tmp}/{NAME}.bin", f"{dest}/{NAME}.bin")
    shutil.rmtree(tmp)
    print("EXPORTED", f"{dest}/{NAME}.gltf")


def main():
    bz.clear()
    vs, vts, faces = bz.load_obj()
    bb.shape(vs)
    mh, remap, scale, zmin, groups = bb.build_mesh(vs, vts, faces)
    rig = bz.build_rig(mh, vs, remap, scale, zmin)
    new = load(f"{PACK}/Base Characters/Godot - UE/{FILE}.gltf")
    q = next(o for o in new if o.type == "ARMATURE")
    meshes = [o for o in new if o.type == "MESH"]
    shift = fit(q, rig)
    print("SHIFT", [round(v, 3) for v in shift])
    hands = {o: keep_shape(o) for o in meshes}
    bpy.data.objects.remove(q)
    hair = load(f"{PACK}/Hairstyles/Rigged to Head Bone/glTF (Godot -Unreal)/{HAIR}.gltf")
    for o in [x for x in hair if x.type == "MESH"]:
        keep_shape(o)
        o.location = shift
        bpy.ops.object.transform_apply(location=True)
        meshes.append(o)
    for o in [x for x in hair if x.type != "MESH"]:
        bpy.data.objects.remove(o)
    body = max(meshes, key=lambda o: len(o.data.vertices))
    body.name = "Body"
    for o in meshes:
        hang(o, rig, mh if o == body else None, hands.get(o))
        if o.name.startswith(("Hair", "Eyebrows")):
            tint(o, HAIR_TINT)
        for m in o.data.materials:
            m.name = m.name.replace("MI_", "").replace(".001", "")
    print("TRIS", {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes},
          "TOP", round(max((body.matrix_world @ v.co).z for v in body.data.vertices), 3))
    mh.hide_render = True
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{NAME}.blend")
    dest = next((a[9:] for a in ARGS if a.startswith("--export=")), None)
    if dest:
        export(rig, meshes, dest)
    if "--look" in ARGS:
        mh.hide_viewport = True
        mh.hide_set(True)
        cam = bb.studio((900, 1500))
        top = 1.86
        bz.shoot(cam, (0, -5.2, top * 0.52), (0, 0, top * 0.5), 70, f"{OUT}/{NAME}_front.png")
        bz.shoot(cam, (4.2, -3.0, top * 0.55), (0, 0, top * 0.5), 70, f"{OUT}/{NAME}_side.png")
        # arms forward and bent, a knee up: shows whether the skin follows the game's bones
        bpy.context.view_layer.objects.active = rig
        bpy.ops.object.mode_set(mode="POSE")
        from math import radians
        def bend(name, x=0, y=0, z=0):
            pb = rig.pose.bones[name]
            pb.rotation_mode = "XYZ"
            pb.rotation_euler = (radians(x), radians(y), radians(z))
        for s, k in ((".L", 1), (".R", -1)):
            bend("upperarm01" + s, x=-55, z=k * 10)
            bend("lowerarm01" + s, x=70)
            for f in range(1, 6):
                for i in (1, 2, 3):
                    bend(f"finger{f}-{i}{s}", x=35 if f > 1 else 15)
        bend("upperleg01.L", x=-60)
        bend("lowerleg01.L", x=75)
        bend("spine03", x=12)
        bend("neck02", z=25)
        bpy.ops.object.mode_set(mode="OBJECT")
        bz.shoot(cam, (3.0, -4.3, top * 0.6), (0, 0, top * 0.52), 70, f"{OUT}/{NAME}_bent.png")


if __name__ == "__main__":
    main()
