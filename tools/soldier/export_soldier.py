"""Export <out>/soldier_anim.blend (mesh, skeleton, animations) for Godot.
  python3 export_soldier.py <out_dir> <dest.gltf>"""
import bpy, os, sys
OUT, DEST = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
bpy.ops.wm.open_mainfile(filepath=f"{OUT}/soldier_anim.blend")
for o in list(bpy.data.objects):
    if o.type not in ("ARMATURE", "MESH") or o.name == "floor":
        bpy.data.objects.remove(o)
rig = bpy.data.objects["Armature"]
for o in rig.children:                       # Godot skins with four bones per vertex
    bpy.context.view_layer.objects.active = o
    for x in bpy.context.scene.objects:
        x.select_set(x == o)
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
for tr in rig.animation_data.nla_tracks:
    tr.mute = False
rig.animation_data.action = None
bpy.ops.export_scene.gltf(filepath=DEST, export_format="GLTF_SEPARATE", export_animation_mode="NLA_TRACKS",
                          export_image_format="JPEG", export_jpeg_quality=90, export_skins=True,
                          export_apply=False, export_yup=True, export_def_bones=False, export_optimize_animation_size=True)
print("EXPORTED", DEST)
