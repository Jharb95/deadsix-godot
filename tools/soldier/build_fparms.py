"""
First-person arms: the soldier's own sleeves and gloves with sharper textures, skinned
to just the arm bones.

  python3 build_fparms.py <out_dir> <dest.gltf> [--fast] [--plo]

Uses <out>/soldier_raw.blend from build_soldier.py, or with --plo <out>/plo_raw.blend from build_plo.py. The poses are not in this file:
scripts/arm_rig.gd bends the arms in the game, using the grips from solve_grips.py.
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = sys.argv[1:]
OUT, DEST = os.path.abspath(ARGS[0]), os.path.abspath(ARGS[1])
sys.argv = ["build_fparms", "soldier", OUT]
sys.path.insert(0, os.path.join(HERE, "..", "zombies"))
import bpy, bmesh, math
from mathutils import Vector as V
import build_zombie as bz

PLO = "--plo" in ARGS
bpy.ops.wm.open_mainfile(filepath=f"{OUT}/{'plo' if PLO else 'soldier'}_raw.blend")
src = open(os.path.join(HERE, "build_soldier.py")).read()
exec(src[src.index("# ------------------------------------------------------------------ small helpers"):src.index("# ------------------------------------------------------------------ garments")])
exec(open(os.path.join(HERE, "soldier_materials.py")).read())

ARM = ("shoulder01", "upperarm", "lowerarm", "wrist", "finger", "metacarpal")
rig = bpy.data.objects["Armature"]
sleeves, gloves = [], []
for o in list(rig.children):
    base = o.name.split(".")[0]
    if base in ("Jacket", "armpocket", "armpatch", "armbandL", "armbandR"):
        sleeves.append(o)
    elif base in ("GloveL", "GloveR") or o.get("glove"):
        if base.startswith(("strap", "tab")):        # the wrist straps cut into the glove when the wrist bends
            bpy.data.objects.remove(o)
        else:
            gloves.append(o)
    else:
        bpy.data.objects.remove(o)
jacket = next(o for o in sleeves if o.name == "Jacket")
names = {g.index: g.name for g in jacket.vertex_groups}
arm_w = [sum(g.weight for g in v.groups if names[g.group].startswith(ARM)) for v in jacket.data.vertices]
bm = bmesh.new()
bm.from_mesh(jacket.data)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if min(arm_w[v.index] for v in f.verts) < 0.6], context="FACES")
bm.to_mesh(jacket.data)
bm.free()
if PLO:
    sys.path.insert(0, HERE)
    sys.argv = ["build_plo", OUT]
    import build_plo
    mats = build_plo.make_plo_materials(detail=True)
else:
    mats = make_materials(detail=True)
for o in sleeves + gloves:
    k = o["mat"]
    o.data.materials.clear()
    o.data.materials.append(mats[k])
size = 1024 if "--fast" in ARGS else 2048
tag = "Plo" if PLO else ""
s = bake_group(sleeves, tag + "Sleeves", size)
g = bake_group(gloves, tag + "Gloves", size)
if PLO:                                      # the uniform is made of far more triangles than arms need
    apply_mod(s, "DECIMATE", ratio=0.5)
# only the arm bones; the shoulders are placed by the game
activate(rig)
bpy.ops.object.mode_set(mode="EDIT")
eb = rig.data.edit_bones
for b in list(eb):
    if not b.name.startswith(ARM[1:]):
        eb.remove(b)
bpy.ops.object.mode_set(mode="OBJECT")
for o in (s, g):
    for vg in list(o.vertex_groups):
        if vg.name not in rig.data.bones:
            o.vertex_groups.remove(vg)
    activate(o)
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
# seen this close, the jacket's wide cuffs make the wrists look broken: draw them in to just clear the glove
for side in "LR":
    e, w = rig.data.bones[f"lowerarm01.{side}"].head_local, rig.data.bones[f"wrist.{side}"].head_local
    d, reach = (w - e).normalized(), (w - e).length
    for v in s.data.vertices:
        t = (v.co - e).dot(d)
        off = v.co - e - d * t
        if (v.co.x > 0) == (w.x > 0) and t > reach - 0.14 and 0.0295 < off.length < 0.12:
            k = max(0.0, min(1.0, (t - reach + 0.13) / 0.09))
            k = 1 - 0.65 * k * k * (3 - 2 * k)
            v.co = e + d * t + off * ((0.0295 + (off.length - 0.0295) * k) / off.length)
bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{tag}fp_arms.blend")
bpy.ops.export_scene.gltf(filepath=DEST, export_format="GLTF_SEPARATE", export_image_format="JPEG", export_jpeg_quality=90,
                          export_yup=True, export_animations=False, export_skins=True, export_tangents=False)
print("EXPORTED", DEST)
