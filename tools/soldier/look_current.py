"""Pictures of a model that is in the game now, in the same studio as build_body.py --look.
  python look_current.py <model.gltf> <out.png>"""
import os, sys
SRC, DST = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
HERE = os.path.dirname(os.path.abspath(__file__))
sys.argv = ["build_body", "male", os.path.dirname(DST)]
sys.path.insert(0, HERE)
import bpy
from mathutils import Vector as V
import build_body as bb
bb.bz.clear()
bpy.ops.import_scene.gltf(filepath=SRC)
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
if rig.animation_data:
    rig.animation_data.action = None
    for t in rig.animation_data.nla_tracks:
        t.mute = True
for b in rig.pose.bones:
    b.matrix_basis.identity()
bpy.context.view_layer.update()
zs = [(o.matrix_world @ V(c)).z for o in bpy.data.objects if o.type == "MESH" for c in o.bound_box]
H = max(zs)
cam = bb.studio((900, 1500))
bb.bz.shoot(cam, (0.0, -5.2, 1.84 * 0.55), (0, 0, 1.84 * 0.5), 70, DST)
bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y = 1000, 1000
c = V((0, -0.1, H - 0.14))
bb.bz.shoot(cam, c + V((0.0, -1.1, 0.0)), c, 100, DST.replace(".png", "_face.png"))
