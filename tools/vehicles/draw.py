"""Pictures of the vehicles, drawn in Blender (not the game's own light).
   python3 tools/vehicles/draw.py <folder with npz and pictures> <kind> <out.jpg> [r,g,b] [views, e.g. fl,side,rl,front]"""
import sys
import numpy as np, bpy
from mathutils import Vector
from PIL import Image

VIEWS = {"side": ((.0, 15, 1.1), 95, .72), "fl": ((6.0, 4.4, 1.75), 50, .66), "rl": ((-6.0, 4.4, 1.9), 50, .68), "front": ((9.5, .5, 1.3), 80, .68), "rear": ((-9.5, .8, 1.4), 80, .70), "high": ((4.5, 4.5, 4.2), 45, .6),
         "nose": ((4.1, 2.2, 1.15), 62, .62), "wheel": ((2.6, 3.0, .75), 70, .42), "tail": ((-4.1, 2.3, 1.25), 62, .7), "in": ((1.9, 3.1, 1.75), 60, 1.0), "foot": ((1.9, 1.7, 1.35), 70, .95)}
AIM = {"nose": (1.7, .35), "wheel": (1.43, .8), "tail": (-1.8, .35), "in": (.2, .2), "foot": (.8, .7)}


def load(folder, kind, color):
    d = np.load(f"{folder}/{kind}.npz")
    img = lambda n, data=False: (lambda i: (setattr(i.colorspace_settings, "name", "Non-Color") if data else None, i)[1])(bpy.data.images.load(f"{folder}/{n}", check_existing=True))
    for m in ("paint", "parts", "glass", "plate"):
        ks = [k[:-2] for k in d if k.endswith("_v") and k[:-2].split("@")[0] == m]
        if not ks: continue
        o = np.cumsum([0] + [len(d[k + "_v"]) for k in ks]); v, n, u = (np.concatenate([d[k + "_" + q] for k in ks]) for q in "vnu"); f = np.concatenate([d[k + "_f"] + a for k, a in zip(ks, o)]); me = bpy.data.meshes.new(m); me.from_pydata(v, [], f.tolist()); me.shade_smooth()
        uv = me.uv_layers.new(); uv.data.foreach_set("uv", np.stack([u[:, 0], 1 - u[:, 1]], 1)[f.ravel()].astype(np.float32).ravel()); me.normals_split_custom_set_from_vertices(n)
        ob = bpy.data.objects.new(m, me); bpy.context.collection.objects.link(ob); mt = bpy.data.materials.new(m); mt.use_nodes = True; nt = mt.node_tree; p = nt.nodes["Principled BSDF"]; me.materials.append(mt)
        def tex(name, data=False): t = nt.nodes.new("ShaderNodeTexImage"); t.image = img(name, data); return t
        if m == "paint":
            name = kind.split("_")[0]; mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.blend_type = "MULTIPLY"; mix.inputs[0].default_value = 1; mix.inputs[7].default_value = (*color, 1); nt.links.new(tex(f"car_{name}_paint.jpg").outputs[0], mix.inputs[6]); nt.links.new(mix.outputs[2], p.inputs["Base Color"])
            s = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(tex(f"car_{name}_paint_orm.jpg", True).outputs[0], s.inputs[0]); nt.links.new(s.outputs[1], p.inputs["Roughness"]); nt.links.new(s.outputs[2], p.inputs["Metallic"])
        elif m == "plate": nt.links.new(tex("plate_0.jpg").outputs[0], p.inputs["Base Color"])
        elif m == "parts":
            nt.links.new(tex("vehicle_albedo.jpg").outputs[0], p.inputs["Base Color"]); s = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(tex("vehicle_orm.jpg", True).outputs[0], s.inputs[0]); nt.links.new(s.outputs[1], p.inputs["Roughness"]); nt.links.new(s.outputs[2], p.inputs["Metallic"])
            q = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(tex("vehicle_normal.jpg", True).outputs[0], q.inputs["Color"]); nt.links.new(q.outputs[0], p.inputs["Normal"])
        else:
            t = tex("vehicle_glass.png"); nt.links.new(t.outputs[0], p.inputs["Base Color"]); nt.links.new(t.outputs[1], p.inputs["Alpha"]); s = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(tex("vehicle_glass_orm.png", True).outputs[0], s.inputs[0]); nt.links.new(s.outputs[1], p.inputs["Roughness"])


def scene(size, samples):
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.cycles.transparent_max_bounces = 12; sc.cycles.max_bounces = 6; sc.render.resolution_x, sc.render.resolution_y = size; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; nt = w.node_tree; g = nt.nodes.new("ShaderNodeValToRGB"); c = nt.nodes.new("ShaderNodeTexCoord"); s = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(c.outputs["Generated"], s.inputs[0]); m = nt.nodes.new("ShaderNodeMapRange"); m.inputs[1].default_value = -1; nt.links.new(s.outputs[2], m.inputs[0]); nt.links.new(m.outputs[0], g.inputs[0]); nt.links.new(g.outputs[0], nt.nodes["Background"].inputs[0])
    r = g.color_ramp; r.elements[0].position = .49; r.elements[0].color = (.10, .095, .09, 1); r.elements[1].position = 1; r.elements[1].color = (.42, .55, .80, 1); e = r.elements.new(.515); e.color = (.16, .16, .15, 1); e = r.elements.new(.56); e.color = (.85, .88, .92, 1)
    bpy.ops.mesh.primitive_plane_add(size=80); mt = bpy.data.materials.new("road"); mt.use_nodes = True; mt.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.09, .09, .092, 1); mt.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .85; bpy.context.object.data.materials.append(mt)
    l = bpy.data.lights.new("sun", "SUN"); l.energy = 3.2; l.angle = .03; l.color = (1, .93, .84); lo = bpy.data.objects.new("sun", l); lo.rotation_euler = (.75, .35, .9); sc.collection.objects.link(lo)
    cam = bpy.data.cameras.new("c"); co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co; return sc, cam, co


def shoot(folder, kind, out, color=(.42, .43, .45), views=("fl", "side", "rl", "front"), size=(800, 480), samples=16):
    bpy.ops.wm.read_factory_settings(use_empty=True); load(folder, kind, color); sc, cam, co = scene(size, samples); ims = []
    long = float(np.abs(np.load(f"{folder}/{kind}.npz")["paint_v" if "near" in kind or "far" in kind else "paint@skin_v"][:, 0]).max()) / 2.36
    for v in views:
        p, lens, z = VIEWS[v]; p = tuple(np.multiply(p, (long, long, 1.12 if long > 1.05 else 1))); ax, ay = AIM.get(v, (0, 0)); cam.lens = lens; co.location = p; co.rotation_euler = (Vector((ax, ay, z)) - Vector(p)).to_track_quat("-Z", "Y").to_euler(); sc.render.filepath = out + ".png"; bpy.ops.render.render(write_still=True); ims.append(Image.open(out + ".png").convert("RGB"))
    k = 2 if len(ims) > 1 else 1; S = Image.new("RGB", (size[0] * k, size[1] * math_ceil(len(ims) / k)))
    for i, q in enumerate(ims): S.paste(q, (i % k * size[0], i // k * size[1]))
    S.save(out, quality=90)


def math_ceil(x): return int(-(-x // 1))


if __name__ == "__main__":
    a = sys.argv; shoot(a[1], a[2], a[3], tuple(map(float, a[4].split(","))) if len(a) > 4 and a[4] else (.42, .43, .45), a[5].split(",") if len(a) > 5 else ("fl", "side", "rl", "front"))
