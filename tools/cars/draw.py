"""Pictures of the cars, drawn in Blender (not the game's own light).
   python3 tools/cars/draw.py <folder> <kind> <out.jpg> <views: fl,rl,side,front,rear,in,seat,back,door,nose,tail,wheel> [near|far|raw]"""
import math, sys
import numpy as np, bpy
from mathutils import Matrix, Vector
from PIL import Image
COLOR = {"falke": (.52, .012, .014), "kaze": (.78, .64, .004), "hoshi": (.075, .078, .085)}
CLOTH = {"mesh": ((.05, .05, .05), "mesh", .45), "grain": ((.040, .040, .042), None, .60), "sky": ((.34, .33, .31), "cloth", .95), "cloth": ((.10, .10, .11), "cloth", .9), "carpet": ((.035, .035, .037), "carpet", 1)}
VIEWS = {"fl": ((5.6, 4.0, 1.6), 52, (0, 0, .58)), "rl": ((-5.6, 4.0, 1.7), 52, (0, 0, .60)), "side": ((0, 11, 1.1), 80, (0, 0, .62)), "front": ((8.5, 0, 1.55), 88, (0, 0, .60)), "rear": ((-8.5, 0, 1.55), 88, (0, 0, .60)), "door": ((-1.0, 3.3, 1.55), 40, (.15, .3, .68)),
         "nose": ((3.7, 1.9, .95), 60, (1.75, .30, .52)), "tail": ((-3.8, 1.9, 1.1), 60, (-1.8, .30, .60)), "wheel": ((2.1, 2.7, .7), 70, (1.3, .8, .36)), "top": ((3.6, 2.8, 4.2), 48, (.2, 0, .6))}
TURN = 60


def load(folder, kind, which, open_):
    d = np.load(f"{folder}/{kind}" + {"raw": "", "near": "_near", "far": "_far"}[which] + ".npz"); img = lambda n, data=False: (lambda i: (setattr(i.colorspace_settings, "name", "Non-Color") if data else None, i)[1])(bpy.data.images.load(f"{folder}/{n}", check_existing=True)); mats = {}
    def mat(m):
        if m in mats: return mats[m]
        mt = mats[m] = bpy.data.materials.new(m); mt.use_nodes = True; nt = mt.node_tree; p = nt.nodes["Principled BSDF"]
        def tex(name, data=False): t = nt.nodes.new("ShaderNodeTexImage"); t.image = img(name, data); return t
        def orm(name): s = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(tex(name, True).outputs[0], s.inputs[0]); nt.links.new(s.outputs[1], p.inputs["Roughness"]); nt.links.new(s.outputs[2], p.inputs["Metallic"])
        def bumps(name): q = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(tex(name, True).outputs[0], q.inputs["Color"]); nt.links.new(q.outputs[0], p.inputs["Normal"])
        if m == "paint": p.inputs["Base Color"].default_value = (*COLOR[kind], 1); p.inputs["Roughness"].default_value = .22; p.inputs["Metallic"].default_value = .5 if kind == "hoshi" else .1; p.inputs["Coat Weight"].default_value = .5
        elif m == "panel": nt.links.new(tex("cars_panel.jpg").outputs[0], p.inputs["Base Color"]); p.inputs["Roughness"].default_value = .35; nt.links.new(nt.nodes["Image Texture"].outputs[0], p.inputs["Emission Color"]); p.inputs["Emission Strength"].default_value = .5
        elif m == "parts": nt.links.new(tex("cars_parts_albedo.jpg").outputs[0], p.inputs["Base Color"]); orm("cars_parts_orm.jpg"); bumps("cars_parts_normal.jpg")
        elif m == "glass": t = tex("cars_parts_glass.png"); nt.links.new(t.outputs[0], p.inputs["Base Color"]); nt.links.new(t.outputs[1], p.inputs["Alpha"]); orm("cars_parts_glass_orm.png"); mt.use_backface_culling = True
        else:
            c, name, r = CLOTH[m]; p.inputs["Base Color"].default_value = (*c, 1); p.inputs["Roughness"].default_value = r; bumps(f"cars_{name or 'grain'}_normal.jpg"); m == "mesh" and nt.links.new(tex("cars_mesh.jpg").outputs[0], p.inputs["Base Color"])
        return mt
    piv = {k[6:]: d[k] for k in d if k.startswith("pivot|")}
    for k in d:
        if not k.endswith("_v"): continue
        k = k[:-2]; node, m = k.split("|"); m = m.split("@")[0]; v, n, u, f = (d[k + "_" + q] for q in "vnuf")
        for side in ((1,) if node in ("Body", "Steering", "Far") else (1, -1)):
            M = Matrix.Identity(4)
            if node in piv:
                at, ax = piv[node][:3], piv[node][3:]
                if node == "Steering": z = Vector(ax); y = Vector((0, 1, 0)); M = Matrix.Translation(Vector(at)) @ Matrix((z, y, z.cross(y))).transposed().to_4x4()
                else: M = Matrix.Translation(Vector(at)); M = M @ Matrix.Rotation(math.radians(-TURN if open_ and side > 0 else 0), 4, "Z") if node.startswith("Door") else M
            me = bpy.data.meshes.new(k); w = v if not node.startswith("Door") else v - piv[node][:3]; me.from_pydata(w * [1, 1, 1], [], f.tolist()); me.shade_smooth(); uv = me.uv_layers.new(); uv.data.foreach_set("uv", np.stack([u[:, 0], 1 - u[:, 1]], 1)[f.ravel()].astype(np.float32).ravel()); me.normals_split_custom_set_from_vertices(n); me.materials.append(mat(m))
            ob = bpy.data.objects.new(k, me); bpy.context.collection.objects.link(ob); ob.matrix_world = (Matrix.Scale(-1, 4, (0, 1, 0)) if side < 0 else Matrix.Identity(4)) @ M
    return d["driver"] if "driver" in d else np.array([-.3, .36, 1.1])


def shoot(folder, kind, out, views, which="raw", size=(760, 475), samples=9):
    bpy.ops.wm.read_factory_settings(use_empty=True); eye = load(folder, kind, which, "door" in views); sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.cycles.transparent_max_bounces = 12; sc.cycles.max_bounces = 3; sc.render.resolution_x, sc.render.resolution_y = size; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.32, .34, .37, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1.5
    def box(at, scale, color, rough=.8, glow=0): bpy.ops.mesh.primitive_cube_add(size=1, location=at); o = bpy.context.object; o.scale = scale; m = bpy.data.materials.new("m"); m.use_nodes = True; p = m.node_tree.nodes["Principled BSDF"]; p.inputs["Base Color"].default_value = (*color, 1); p.inputs["Roughness"].default_value = rough; p.inputs["Emission Color"].default_value = (1, .97, .9, 1); p.inputs["Emission Strength"].default_value = glow; o.data.materials.append(m)
    box((0, 0, -.05), (40, 40, .1), (.10, .10, .105), .45)
    for x in (-3.4, 0, 3.4):
        for y in (-3., -1.1, 1.1, 3.): box((x, y, 4.2), (2.6, .16, .04), (1, 1, 1), .5, 26)
    for y in (-9, 14): box((0, y, 2.5), (30, .2, 5), (.24, .245, .25))
    cam = bpy.data.cameras.new("c"); co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co; cam.clip_start = .02; ims = []
    for v in views:
        e = Vector(eye)
        if v in ("in", "seat", "back"): at, lens, aim = e, 20, e + Vector({"in": (1, -.20, -.36), "seat": (.5, -1, -.45), "back": (-1, -.7, -.45)}[v])
        else: at, lens, aim = VIEWS[v]
        cam.lens = lens; co.location = at; co.rotation_euler = (Vector(aim) - Vector(at)).to_track_quat("-Z", "Y").to_euler(); sc.render.filepath = out + ".png"; sc.view_settings.exposure = 2.2 if v in ("in", "seat", "back") else 0; bpy.ops.render.render(write_still=True); ims.append(Image.open(out + ".png").convert("RGB"))
    k = min(2, len(ims)); S = Image.new("RGB", (size[0] * k, size[1] * -(-len(ims) // k))); [S.paste(q, (i % k * size[0], i // k * size[1])) for i, q in enumerate(ims)]; S.save(out, quality=91)


if __name__ == "__main__": a = sys.argv; shoot(a[1], a[2], a[3], a[4].split(","), a[5] if len(a) > 5 else "raw")
