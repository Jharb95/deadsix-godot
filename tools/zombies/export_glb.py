"""Export <type>_anim.blend as a glTF (.glb) for Godot: mesh, skin, textures (JPEG), all animations."""
import bpy, sys
TYPE, OUT, DEST = sys.argv[1], sys.argv[2], sys.argv[3]
bpy.ops.wm.open_mainfile(filepath=f"{OUT}/{TYPE}_anim.blend")
for o in list(bpy.data.objects):
    if o.type not in ("ARMATURE", "MESH") or o.name == "floor":
        bpy.data.objects.remove(o)
rig = bpy.data.objects["Armature"]
for tr in rig.animation_data.nla_tracks:
    tr.mute = False
rig.animation_data.action = None
bpy.ops.export_scene.gltf(filepath=DEST, export_format="GLB", export_animation_mode="NLA_TRACKS",
                          export_image_format="JPEG", export_jpeg_quality=88, export_skins=True,
                          export_apply=False, export_yup=True, export_def_bones=False, export_optimize_animation_size=True)
print("EXPORTED", DEST)
