"""
The couch: "Sofa 03" by Fran Calvente, Poly Haven, CC0. Turned to face the front and saved the way the game likes it.
  python3 tools/pieces/couch.py sofa.three-seat.glb assets/props
"""
import json, math, os, sys
import bpy
from PIL import Image
from mathutils import Matrix, Vector

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=sys.argv[1])
obs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
for o in obs:
    o.data.transform(o.matrix_world)
    o.parent = None
    o.matrix_world = Matrix()
for o in [o for o in bpy.context.scene.objects if o.type != "MESH"]:
    bpy.data.objects.remove(o)
pts = [v.co for o in obs for v in o.data.vertices]
lo, hi = (Vector([f(p[i] for p in pts) for i in range(3)]) for f in (min, max))
# the back is the tall side: turn it away from you
mid = (lo + hi) / 2
high = [p.y for p in pts if p.z > lo.z + (hi.z - lo.z) * .85]
turn = 0 if sum(high) / len(high) > mid.y else math.pi
M = Matrix.Scale(1.08, 4) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Translation((-mid.x, -mid.y, -lo.z))
for o in obs:
    o.data.transform(M)
print("SIZE", (hi - lo) * 1.08, "turned" if turn else "as it was", "tris", sum(len(p.vertices) - 2 for o in obs for p in o.data.polygons), [(i.name, tuple(i.size)) for i in bpy.data.images])
bpy.ops.object.select_all(action="SELECT")
bpy.context.view_layer.objects.active = obs[0]
if len(obs) > 1:
    bpy.ops.object.join()
bpy.context.active_object.name = "Body"
bpy.ops.export_scene.gltf(filepath=os.path.join(sys.argv[2], "Couch"), export_format="GLTF_SEPARATE", export_image_format="JPEG", export_jpeg_quality=90, export_yup=True)

# one name for everything, and the see-through fringe as a PNG
d = json.load(open(sys.argv[2] + "/Couch.gltf"))
for i in d["images"]:
    old, new = sys.argv[2] + "/" + i["uri"], i["uri"].replace("sofa_03", "Couch")
    if new.endswith(".webp"):
        new, i["mimeType"] = "Couch_fringe.png", "image/png"
        Image.open(old).save(sys.argv[2] + "/" + new)
        os.remove(old)
    else:
        os.replace(old, sys.argv[2] + "/" + new)
    i["uri"] = new
    i.pop("name")
for t in d["textures"]:
    if "extensions" in t:
        t["source"] = t.pop("extensions")["EXT_texture_webp"]["source"]
d.pop("extensionsUsed", None)
for m in d["materials"]:
    if m.get("alphaMode") == "BLEND":
        m.update(alphaMode="MASK", alphaCutoff=.5)
json.dump(d, open(sys.argv[2] + "/Couch.gltf", "w"), indent=1)
