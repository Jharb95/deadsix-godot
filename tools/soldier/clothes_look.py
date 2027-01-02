"""Pictures of a base body wearing pieces from build_clothes.py, drawn by Blender with real light. Not the game's light.

  python3 clothes_look.py <Characters dir> <man|woman> <out.png> [pose=stand|up|run|sit] [views=front,back] [hide=1] piece piece...

The skin each piece covers isn't drawn, as in the game (unless hide=0, to see what would poke through). Needs bpy.
"""
import bpy, json, os, sys
import numpy as np
from math import radians
from mathutils import Matrix, Vector

A = sys.argv[1:]
FOLDER, SEX, DEST = os.path.abspath(A[0]), A[1], os.path.abspath(A[2])
OPT = dict(a.split("=", 1) for a in A[3:] if "=" in a)
PIECES = [a for a in A[3:] if "=" not in a]
POSE = OPT.get("pose", "stand")
VIEWS = OPT.get("views", "front,back").split(",")
W, H = int(OPT.get("w", 620)), int(OPT.get("h", 1000))

bpy.ops.wm.read_factory_settings(use_empty=True)
book = json.load(open(os.path.join(FOLDER, "..", "Data", "wardrobe.json"))) if os.path.exists(os.path.join(FOLDER, "..", "Data", "wardrobe.json")) else {"pieces": []}
known = {p["name"]: p for p in book["pieces"]}


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.type == "MESH" and o.name.startswith("Icosphere"):
            bpy.data.objects.remove(o)
    return [o for o in bpy.data.objects if o not in before]


body = load(f"{FOLDER}/{SEX}.gltf")
hides, gone = 0, set()
thick = any(known.get(p, {}).get("thick") for p in PIECES)
for p in PIECES:
    info = known.get(p, {})
    hides |= info.get("hides", 0)
    gone |= set(info.get("without", []))
    name = p + ("_thick" if info.get("fits") and thick else "")
    load(f"{FOLDER}/Clothes/{name}_{SEX}.gltf")
skin = max((o for o in body if o.type == "MESH"), key=lambda o: len(o.data.vertices))
for o in body:
    if o.type == "MESH" and any(o.name.startswith(g) for g in gone):
        o.hide_render = True
if hides and OPT.get("hide", "1") == "1":
    import bmesh
    for o in body:
        if o != skin:
            continue
        me = o.data
        uv = me.uv_layers[1].data
        under = np.zeros(len(me.vertices), int)
        for l in me.loops:
            under[l.vertex_index] = int(round(uv[l.index].uv[0]))
        bm = bmesh.new(); bm.from_mesh(me)
        dead = [f for f in bm.faces if all(under[v.index] & hides for v in f.verts)]
        bmesh.ops.delete(bm, geom=dead, context="FACES")
        bm.to_mesh(me); bm.free()

rigs = [o for o in bpy.data.objects if o.type == "ARMATURE"]


def turn(name, axis, degrees):
    """Turns a bone about a direction of the room (Blender's: x the body's left, -y its front, z up)."""
    for rig in rigs:
        bpy.context.view_layer.update()
        pb = rig.pose.bones[name]
        at = pb.matrix.translation.copy()
        pb.matrix = Matrix.Translation(at) @ Matrix.Rotation(radians(degrees), 4, Vector(axis)) @ Matrix.Translation(-at) @ pb.matrix
        bpy.context.view_layer.update()


if POSE == "up":                # hands up, as when you give up
    for s, k in ((".L", 1), (".R", -1)):
        turn("upperarm01" + s, (0, 1, 0), -k * 95)
        turn("lowerarm01" + s, (0, 1, 0), -k * 55)
        turn("clavicle" + s, (0, 1, 0), -k * 14)
elif POSE == "down":            # arms hanging
    for s, k in ((".L", 1), (".R", -1)):
        turn("upperarm01" + s, (0, 1, 0), k * 36)
elif POSE == "run":
    turn("upperleg01.L", (1, 0, 0), 55); turn("lowerleg01.L", (1, 0, 0), -70)
    turn("upperleg01.R", (1, 0, 0), -22); turn("lowerleg01.R", (1, 0, 0), -25)
    for s, k in ((".L", 1), (".R", -1)):
        turn("upperarm01" + s, (0, 1, 0), k * 30)
    turn("upperarm01.L", (1, 0, 0), -35); turn("upperarm01.R", (1, 0, 0), 40)
    turn("lowerarm01.L", (1, 0, 0), 60); turn("lowerarm01.R", (1, 0, 0), 75)
    turn("spine03", (1, 0, 0), -8)
elif POSE == "aim":             # both arms forward, as around a gun
    for s, k in ((".L", 1), (".R", -1)):
        turn("upperarm01" + s, (0, 1, 0), k * 25)
        turn("upperarm01" + s, (1, 0, 0), 70)
        turn("upperarm01" + s, (0, 0, 1), -k * 25)
        turn("lowerarm01" + s, (0, 0, 1), -k * 30)
elif POSE == "crouch":
    for s in (".L", ".R"):
        turn("upperleg01" + s, (1, 0, 0), 80); turn("lowerleg01" + s, (1, 0, 0), -110)
    turn("spine05", (1, 0, 0), -25)

scn = bpy.context.scene
scn.render.engine = "CYCLES"
scn.cycles.device = "CPU"
scn.cycles.samples = int(OPT.get("samples", 40))
scn.cycles.use_denoising = True
scn.render.resolution_x, scn.render.resolution_y = W, H
scn.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("W"); scn.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.57, 0.60, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.45


def light(loc, energy, size, col=(1, 1, 1)):
    ld = bpy.data.lights.new("L", "AREA"); ld.energy, ld.size, ld.color = energy, size, col
    lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
    lo.location = loc
    lo.rotation_euler = (Vector((0, 0, 1.1)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()


light((1.8, -3.0, 2.6), 170, 2.5, (1.0, 0.97, 0.93))
light((-2.6, -1.8, 1.6), 60, 3.0, (0.86, 0.92, 1.0))
light((0.5, 3.0, 2.4), 110, 2.5)
floor = bpy.data.meshes.new("floor"); floor.from_pydata([(-6, -6, 0), (6, -6, 0), (6, 6, 0), (-6, 6, 0)], [], [(0, 1, 2, 3)])
fo = bpy.data.objects.new("floor", floor); scn.collection.objects.link(fo)
fm = bpy.data.materials.new("floor"); fm.use_nodes = True
fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.32, 0.33, 0.35, 1)
floor.materials.append(fm)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scn.collection.objects.link(cam); scn.camera = cam
top = 1.86 if SEX == "man" else 1.74
SHOTS = {"front": ((0.9, -4.6, top * 0.62), (0, 0, top * 0.51), 62), "back": ((-1.3, 4.5, top * 0.68), (0, 0, top * 0.51), 62),
         "side": ((4.6, -0.4, top * 0.6), (0, 0, top * 0.51), 62),
         "chest": ((0.45, -1.5, top * 0.86), (0, 0, top * 0.8), 50), "head": ((0.35, -0.95, top * 0.94), (0, 0, top * 0.925), 50),
         "headside": ((1.0, -0.25, top * 0.94), (0, 0, top * 0.925), 50), "headback": ((-0.4, 0.95, top * 0.96), (0, 0, top * 0.92), 50),
         "feet": ((0.75, -1.05, 0.42), (0.02, 0, 0.1), 50), "feetside": ((1.3, 0.25, 0.3), (0.1, -0.03, 0.1), 50),
         "pit": ((-1.4, 1.5, top * 0.8), (0, 0, top * 0.78), 50), "pitfront": ((1.3, -1.7, top * 0.72), (0, 0, top * 0.8), 50),
         "waist": ((0.7, -1.5, top * 0.6), (0, 0, top * 0.53), 50), "hand": ((1.2, -1.2, top * 0.62), (0.45, -0.15, top * 0.62), 40)}
names = []
for v in VIEWS:
    eye, to, lens = SHOTS[v]
    cam.location = eye
    cam.data.lens = lens
    cam.rotation_euler = (Vector(to) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    scn.render.filepath = DEST[:-4] + f"_{v}.png"
    bpy.ops.render.render(write_still=True)
    names.append(scn.render.filepath)
if len(names) > 1:
    from PIL import Image
    ims = [Image.open(n) for n in names]
    sheet = Image.new("RGB", (sum(i.width for i in ims), ims[0].height))
    x = 0
    for i in ims:
        sheet.paste(i, (x, 0)); x += i.width
    sheet.save(DEST)
    for n in names:
        os.remove(n)
else:
    os.replace(names[0], DEST)
print("LOOK", DEST)
