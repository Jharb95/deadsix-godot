"""Pictures of shoes from build_shoes.py on a body's legs, drawn by Blender with real light. Not the game's light.

  python3 shoe_look.py <Characters dir> <shoes dir> <man|woman> <out.png> [views=quarter,side] [w=900] [h=600] name name ...

name: a file of the shoes dir without _<sex>.gltf. One row of pictures for each name, one column for each view.
"""
import bpy, os, sys
import numpy as np
from mathutils import Vector

A = sys.argv[1:]
FOLDER, SHOES, SEX, DEST = os.path.abspath(A[0]), os.path.abspath(A[1]), A[2], os.path.abspath(A[3])
OPT = dict(a.split("=", 1) for a in A[4:] if "=" in a)
NAMES = [a for a in A[4:] if "=" not in a]
VIEWS = OPT.get("views", "quarter,side").split(",")
W, H = int(OPT.get("w", 900)), int(OPT.get("h", 600))
SHOTS = {"quarter": ((1.0, -0.95, 0.42), (0.10, 0.0, 0.055), 70), "side": ((1.9, -0.13, 0.13), (0.2, -0.13, 0.075), 95),
         "front": ((0.0, -1.4, 0.35), (0.0, 0.0, 0.06), 70), "back": ((-0.75, 1.05, 0.42), (0.02, 0.0, 0.07), 70),
         "inside": ((-1.9, -0.13, 0.13), (-0.2, -0.13, 0.075), 95), "top": ((0.45, -0.5, 1.3), (0.0, -0.1, 0.0), 70),
         "stand": ((1.6, -2.2, 0.75), (0.0, 0.0, 0.45), 60)}


def scene(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=f"{FOLDER}/{SEX}.gltf")
    for o in list(bpy.data.objects):
        if o.type == "MESH" and o.name.startswith("Icosphere"):
            bpy.data.objects.remove(o)
    body = [o for o in bpy.data.objects if o.type == "MESH"]
    skin = max(body, key=lambda o: len(o.data.vertices))
    bpy.ops.import_scene.gltf(filepath=f"{SHOES}/{name}_{SEX}.gltf")
    cov = np.load(f"{SHOES}/{name}_{SEX}.cover.npy")
    from scipy.spatial import cKDTree
    import bmesh
    me = skin.data
    co = np.array([v.co for v in me.vertices])
    _, near = cKDTree(cov[:, :3]).query(np.stack([co[:, 0], co[:, 2], -co[:, 1]], 1))
    under = cov[near, 3] >= 0
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(under[v.index] for v in f.verts)], context="FACES")
    bm.to_mesh(me); bm.free()
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.device = "CPU"
    scn.cycles.samples = int(OPT.get("samples", 48))
    scn.cycles.use_denoising = True
    scn.render.resolution_x, scn.render.resolution_y = W, H
    scn.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("W"); scn.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.60, 0.62, 0.66, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.32

    def light(loc, energy, size, col=(1, 1, 1)):
        ld = bpy.data.lights.new("L", "AREA"); ld.energy, ld.size, ld.color = energy, size, col
        lo = bpy.data.objects.new("L", ld); scn.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (Vector((0, 0, 0.1)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    light((1.6, -2.2, 2.4), 120, 2.0, (1.0, 0.97, 0.93))
    light((-2.4, -1.2, 1.2), 30, 3.0, (0.86, 0.92, 1.0))
    light((1.2, 2.4, 1.8), 60, 2.5)
    floor = bpy.data.meshes.new("floor"); floor.from_pydata([(-6, -6, -0.02), (6, -6, -0.02), (6, 6, -0.02), (-6, 6, -0.02)], [], [(0, 1, 2, 3)])
    fo = bpy.data.objects.new("floor", floor); scn.collection.objects.link(fo)
    fm = bpy.data.materials.new("floor"); fm.use_nodes = True
    fm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.20, 0.21, 0.23, 1)
    fm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.8
    floor.materials.append(fm)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scn.collection.objects.link(cam); scn.camera = cam
    return scn, cam


from PIL import Image, ImageDraw, ImageFont
rows = []
for name in NAMES:
    scn, cam = scene(name)
    row = []
    for v in VIEWS:
        eye, to, lens = SHOTS[v]
        cam.location = eye
        cam.data.lens = lens
        cam.rotation_euler = (Vector(to) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        scn.render.filepath = f"/tmp/_shoe_{os.getpid()}.png"
        bpy.ops.render.render(write_still=True)
        row.append(Image.open(scn.render.filepath).convert("RGB"))
    rows.append((name, row))
sheet = Image.new("RGB", (W * len(VIEWS), H * len(rows)))
d = ImageDraw.Draw(sheet)
font = ImageFont.truetype(os.path.join(FOLDER, "..", "Fonts", "Oswald-Bold.ttf"), 34)
for j, (name, row) in enumerate(rows):
    for i, im in enumerate(row):
        sheet.paste(im, (i * W, j * H))
    label = OPT.get("label_" + name, name.replace("_", " "))
    d.text((18, j * H + 12), label, font=font, fill=(255, 255, 255), stroke_width=3, stroke_fill=(0, 0, 0))
sheet.save(DEST, quality=92)
print("LOOK", DEST)
