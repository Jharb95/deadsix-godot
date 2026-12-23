"""Small helpers shared by remodel.py, clothes.py and hair.py."""
import numpy as np
import bpy
import paint

BIG, OUT, KIND = 2048, ".", "walker"          # remodel.py sets these


def arr(vs):
    return np.array([tuple(v) for v in vs], np.float32)


def dominant(ob):
    names = [g.name for g in ob.vertex_groups]
    return [names[max(v.groups, key=lambda g: g.weight).group] if v.groups else "" for v in ob.data.vertices]


# ================================================================ materials
def image(name, a, data=False):
    alpha = a.ndim == 3 and a.shape[2] == 4
    path = f"{OUT}/{KIND}_{name}.{'png' if alpha else 'jpg'}"
    paint.save(path, a, 88 if not data else 86)
    im = bpy.data.images.load(path, check_existing=False)
    im.name = f"{KIND}_{name}"
    if data:
        im.colorspace_settings.name = "Non-Color"
    return im


def material(name, albedo, orm, normal, cutout=False, tint=False):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out, b = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(b.outputs[0], out.inputs[0])

    def tex(im):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = im
        return t
    t = tex(albedo)
    nt.links.new(t.outputs[0], b.inputs["Base Color"])
    if tint:                                   # shade painted on the mesh itself, multiplied in
        vc, mx = nt.nodes.new("ShaderNodeVertexColor"), nt.nodes.new("ShaderNodeMix")
        vc.layer_name = "Col"
        mx.data_type, mx.blend_type = "RGBA", "MULTIPLY"
        mx.inputs[0].default_value = 1
        nt.links.new(t.outputs[0], mx.inputs[6])
        nt.links.new(vc.outputs[0], mx.inputs[7])
        nt.links.new(mx.outputs[2], b.inputs["Base Color"])
    if cutout:
        r = nt.nodes.new("ShaderNodeMath")
        r.operation = "ROUND"                  # the exporter reads this as "cut out", not "see-through"
        nt.links.new(t.outputs[1], r.inputs[0])
        nt.links.new(r.outputs[0], b.inputs["Alpha"])
    if tint:
        b.inputs["Specular IOR Level"].default_value = 0.2           # hair: no grey sheen
    m.use_backface_culling = not cutout
    o = tex(orm)
    sp = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(o.outputs[0], sp.inputs[0])
    nt.links.new(sp.outputs[1], b.inputs["Roughness"])
    nt.links.new(sp.outputs[2], b.inputs["Metallic"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tex(normal).outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], b.inputs["Normal"])
    return m


def unroll(ob, attrs, size, slot=None):
    """Per-vertex values -> texture maps, through the mesh's UVs."""
    me = ob.data
    me.calc_loop_triangles()
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers[0].data.foreach_get("uv", uv)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    tris = np.array([t.loops[:] for t in me.loop_triangles if slot is None or t.material_index == slot])
    return paint.raster(uv.reshape(-1, 2), tris, attrs[vi], size)
