"""
Plain blue armbands for the IDF team, tied over the sleeves of the usual soldier. They are a
file of their own (scripts/soldier_looks.gd puts them on), so the same soldier without them
still plays the zombie mode.

  MH_DATA=<makehuman/data> python3 build_armbands.py <out_dir> <dest.gltf>

Uses <out>/soldier_raw.blend from build_soldier.py (add --nobake there, it's much faster).
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
OUT, DEST = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
sys.argv = ["build_plo", OUT]
sys.path.insert(0, HERE)
import build_plo as bp
import bpy
bs = bp.bs
BLUE = (0.075, 0.170, 0.42)

bpy.ops.wm.open_mainfile(filepath=f"{OUT}/soldier_raw.blend")
rig = bpy.data.objects["Armature"]
sleeves = [o for o in rig.children if o.name.split(".")[0] in ("Jacket", "armpocket", "armpatch")]
jacket = bp.join(sleeves, "Jacket")
G = bs.Gear(jacket)
bp.armbands(jacket, rig, G, "blue")
for o in G.parts:
    o.data.materials.append(bp.mat_red("blue", BLUE))
    o.parent = rig
    o.modifiers.new("Armature", "ARMATURE").object = rig
for o in list(rig.children):
    if o not in G.parts:
        bpy.data.objects.remove(o)
band = bs.bake_group(list(G.parts), "BlueArmbands", 512)
bs.activate(band)
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
bpy.ops.export_scene.gltf(filepath=DEST, export_format="GLTF_SEPARATE", export_image_format="JPEG", export_jpeg_quality=90,
                          export_yup=True, export_animations=False, export_skins=True)
print("EXPORTED", DEST)
