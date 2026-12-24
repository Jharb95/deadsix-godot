# Part of build_plo.py (exec'd from it): what everything is made of, and the baking.
Mat, bz_axis = bs.Mat, bs.bz_axis


def mat_cloth_camo(detail=False):
    """Washed cotton-nylon twill with the printed pattern, cut per panel, with stitched seams."""
    m = Mat("camo", (0.3, 0.3, 0.2), 0.90)
    at = bz.N(m.nt, "ShaderNodeAttribute", attribute_name="panel").outputs["Vector"]
    sc = bz.N(m.nt, "ShaderNodeVectorMath", operation="MULTIPLY")
    m.L(at, sc.inputs[0])
    sc.inputs[1].default_value = (1 / 1.4, 1 / 1.4, 0)
    im = bpy.data.images.load(f"{OUT}/woodland.png", check_existing=True)
    tx = bz.N(m.nt, "ShaderNodeTexImage")
    tx.image = im
    m.L(sc.outputs[0], tx.inputs["Vector"])
    m.col = tx.outputs["Color"]
    # worn: high edges of folds are washed out and paler, hollows keep the dye
    pt = bz.N(m.nt, "ShaderNodeNewGeometry").outputs["Pointiness"]
    wear = m.math("MULTIPLY", m.ramp(pt, 0.505, 0.56), m.ramp(m.noise(120, 5, 0.65), 0.3, 0.7, 0.25, 1.0))
    m.tint((0.55, 0.53, 0.45), m.math("MULTIPLY", wear, 0.30))
    m.tint((0.13, 0.125, 0.10), m.ramp(pt, 0.495, 0.44, 0.0, 0.35))
    m.tint((0.46, 0.45, 0.37), m.ramp(m.noise(4.5, 5, 0.6, offset=2.0), 0.48, 0.8, 0.0, 0.22))
    m.tint((0.16, 0.15, 0.12), m.ramp(m.noise(7.5, 7, 0.65, offset=11.0), 0.52, 0.8, 0.0, 0.32))      # sweat and grease
    xyz = bz.N(m.nt, "ShaderNodeSeparateXYZ")
    m.L(m.co, xyz.inputs[0])
    z = m.math("ADD", xyz.outputs["Z"], m.math("MULTIPLY", m.noise(11, 7, 0.7, offset=7.0), 0.28))
    m.tint((0.40, 0.35, 0.28), m.math("MULTIPLY", m.ramp(z, 0.62, 0.20, 0.0, 0.55), m.ramp(m.noise(40, 6, 0.7), 0.3, 0.7, 0.4, 1.0)))   # street dust
    # seams: a rolled edge and two rows of stitches
    s = bz.N(m.nt, "ShaderNodeSeparateXYZ")
    m.L(at, s.inputs[0])
    d = s.outputs["Z"]
    line = lambda c, w: m.math("SUBTRACT", 1.0, m.ramp(m.math("ABSOLUTE", m.math("SUBTRACT", d, c)), 0.0, w))
    m.tint((0.09, 0.085, 0.07), m.math("MULTIPLY", line(0.0, 0.0016), 0.65))
    dash = m.ramp(m.math("SINE", m.math("MULTIPLY", m.math("ADD", s.outputs["X"], s.outputs["Y"]), 1900)), -0.2, 0.3)
    st = m.math("MULTIPLY", m.math("MAXIMUM", line(0.0030, 0.0011), line(0.0092, 0.0011)), dash)
    m.tint((0.33, 0.34, 0.25), m.math("MULTIPLY", st, 0.55))
    m.add_h(line(0.0, 0.0018), -0.0012)
    m.add_h(line(0.0030, 0.0016), -0.0005)
    m.add_h(line(0.0092, 0.0016), -0.0005)
    pucker = m.math("MULTIPLY", line(0.004, 0.016), m.noise(210, 2, 0.5))
    m.add_h(pucker, 0.0016)
    # small creases that never quite iron out
    r1 = m.math("ABSOLUTE", m.math("SUBTRACT", m.noise(17, 3, 0.55, m.stretch(1, 1, 1.7), 4.0, 1.4), 0.5))
    m.add_h(m.ramp(r1, 0.0, 0.16, 1.0, 0.0), 0.0010)
    r2 = m.math("ABSOLUTE", m.math("SUBTRACT", m.noise(38, 3, 0.55, None, 14.0, 1.2), 0.5))
    m.add_h(m.ramp(r2, 0.0, 0.16, 1.0, 0.0), 0.00022)
    m.add_h(m.noise(95, 3, 0.55, None, 8.0, 0.8), 0.0004)
    k = 4200 if detail else 2000
    tw = m.math("SINE", m.math("MULTIPLY", m.math("ADD", s.outputs["X"], s.outputs["Y"]), k))
    m.add_h(tw, 0.00005 if detail else 0.00007)
    m.rough = m.math("ADD", m.rough, m.math("MULTIPLY", wear, 0.06))
    return m.done()


def mat_wool():
    """Fine black rib knit, a little faded and fuzzy."""
    m = Mat("wool", (0.050, 0.050, 0.054), 0.97)
    # ribs run up the head
    xyz = bz.N(m.nt, "ShaderNodeSeparateXYZ")
    m.L(m.co, xyz.inputs[0])
    a = bz.N(m.nt, "ShaderNodeMath", operation="ARCTAN2")
    m.L(xyz.outputs["X"], a.inputs[0])
    m.L(m.math("MULTIPLY", m.math("ADD", xyz.outputs["Y"], 0.055), -1.0), a.inputs[1])
    ang = m.math("ADD", a.outputs[0], m.math("MULTIPLY", m.noise(12, 2, 0.5), 0.05))
    rib = m.math("SINE", m.math("MULTIPLY", ang, 176))
    row = m.math("SINE", m.math("ADD", m.math("MULTIPLY", xyz.outputs["Z"], 2300), m.math("MULTIPLY", m.math("ABSOLUTE", rib), 1.6)))
    m.add_h(rib, 0.00042)
    m.add_h(row, 0.00013)
    m.add_h(m.noise(34, 4, 0.5, None, 3.0, 0.8), 0.0016)
    m.tint((0.115, 0.115, 0.120), m.ramp(rib, 0.1, 1.0, 0.0, 0.45))
    m.tint((0.16, 0.155, 0.15), m.ramp(m.noise(300, 4, 0.7), 0.55, 0.8, 0.0, 0.5))      # lint
    m.tint((0.13, 0.125, 0.12), m.ramp(m.noise(8, 6, 0.65, offset=6), 0.45, 0.8, 0.0, 0.45))
    return m.done()


def mat_red(name="red", col=RED):
    """Plain woven cotton, creased and slightly dirty. No print."""
    m = Mat(name, col, 0.86)
    lum = lambda k: tuple(min(1.0, c * k + (0.03 if k > 1 else 0)) for c in col)
    m.tint(lum(0.62), m.ramp(m.noise(16, 6, 0.6), 0.42, 0.75, 0.0, 0.55))
    m.tint(lum(1.25), m.ramp(m.noise(23, 5, 0.6, offset=5), 0.52, 0.8, 0.0, 0.35))
    pt = bz.N(m.nt, "ShaderNodeNewGeometry").outputs["Pointiness"]
    m.tint(lum(1.45), m.ramp(pt, 0.51, 0.60, 0.0, 0.35))
    m.tint(lum(0.35), m.ramp(pt, 0.49, 0.42, 0.0, 0.55))
    m.tint((0.20, 0.15, 0.12), m.ramp(m.noise(34, 7, 0.7, offset=9), 0.56, 0.78, 0.0, 0.40))
    w = m.math("MULTIPLY", m.math("SINE", m.math("MULTIPLY", m.math("ADD", bz_axis(m, 0), bz_axis(m, 1)), 2600)),
               m.math("SINE", m.math("MULTIPLY", bz_axis(m, 2), 2600)))
    m.add_h(w, 0.00006)
    r = m.math("ABSOLUTE", m.math("SUBTRACT", m.noise(42, 3, 0.55, m.stretch(0.5, 0.5, 1.6), 2.0, 1.5), 0.5))
    m.add_h(m.ramp(r, 0.0, 0.2, 1.0, 0.0), 0.0005)
    m.add_h(m.noise(120, 3), 0.0005)
    return m.done()


def mat_boot_black():
    """Black leather: scuffed toes, creased ankles, grey street dust."""
    m = Mat("boot", (0.060, 0.057, 0.055), 0.50)
    m.tint((0.030, 0.029, 0.028), m.ramp(m.noise(20, 6, 0.6), 0.45, 0.75, 0, 0.7))
    pt = bz.N(m.nt, "ShaderNodeNewGeometry").outputs["Pointiness"]
    w = m.math("MULTIPLY", m.ramp(pt, 0.505, 0.57), m.ramp(m.noise(60, 6, 0.7), 0.4, 0.65))
    m.tint((0.21, 0.19, 0.17), m.math("MULTIPLY", w, 0.6))
    z = m.math("ADD", bz_axis(m, 2), m.math("MULTIPLY", m.noise(22, 7, 0.7, offset=3.0), 0.10))
    dust = m.math("MULTIPLY", m.ramp(z, 0.17, 0.05), m.ramp(m.noise(48, 7, 0.75), 0.35, 0.7, 0.25, 0.85))
    m.tint((0.33, 0.30, 0.26), m.math("MULTIPLY", dust, 0.65))
    m.rough = m.math("ADD", m.rough, m.math("MULTIPLY", dust, 0.4))
    r = m.math("ABSOLUTE", m.math("SUBTRACT", m.noise(30, 3, 0.55, m.stretch(0.5, 0.7, 2.4), 2.0, 1.2), 0.5))
    m.add_h(m.math("MULTIPLY", m.ramp(r, 0.0, 0.16, -1.0, 0.0), m.ramp(bz_axis(m, 2), 0.07, 0.12, 0.12, 1.0)), 0.0010)
    m.add_h(m.noise(480, 3, 0.6), 0.00035)
    return m.done()


def mat_nylon():
    """Black pack cloth, faded to grey on the corners, with grit in it."""
    m = Mat("nylon", (0.088, 0.088, 0.084), 0.88)
    m.tint((0.135, 0.133, 0.122), m.ramp(m.noise(15, 6, 0.65), 0.42, 0.72, 0, 0.75))
    m.edges((0.27, 0.265, 0.245), 0.55)
    m.tint((0.26, 0.235, 0.20), m.ramp(m.noise(24, 8, 0.75, offset=5.0), 0.55, 0.8, 0.0, 0.5))
    grid = m.math("MULTIPLY", m.math("SINE", m.math("MULTIPLY", m.math("ADD", bz_axis(m, 0), bz_axis(m, 1)), 3300)),
                  m.math("SINE", m.math("MULTIPLY", bz_axis(m, 2), 3300)))
    m.tint((0.20, 0.198, 0.185), m.ramp(grid, 0.2, 1.0, 0.0, 0.16))
    m.add_h(grid, 0.00010)
    r = m.math("ABSOLUTE", m.math("SUBTRACT", m.noise(26, 3, 0.55, m.stretch(1, 1, 1.5), 2.0, 1.2), 0.5))
    m.add_h(m.ramp(r, 0.0, 0.2, 1.0, 0.0), 0.0007)
    m.add_h(m.noise(14, 3), 0.0030)
    return m.done()


def mat_rubber():
    """Boot soles and glove pads: matt black, dusty in the grooves."""
    m = Mat("rubber", (0.050, 0.050, 0.050), 0.82)
    z = m.math("ADD", bz_axis(m, 2), m.math("MULTIPLY", m.noise(30, 6, 0.7, offset=3.0), 0.03))
    m.tint((0.27, 0.25, 0.22), m.math("MULTIPLY", m.ramp(z, 0.045, 0.0, 0.0, 0.6), m.ramp(m.noise(60, 6, 0.7), 0.35, 0.65, 0.3, 1.0)))
    m.edges((0.15, 0.147, 0.14), 0.4)
    m.add_h(m.noise(700, 2), 0.00012)
    return m.done()


def mat_glove_black(detail=False):
    m = Mat("glove", (0.062, 0.062, 0.066), 0.84)
    m.tint((0.115, 0.113, 0.112), m.ramp(m.noise(26, 6, 0.6), 0.45, 0.72, 0, 0.55))
    m.tint((0.028, 0.028, 0.030), m.ramp(m.noise(60, 5, 0.6, None, 5.0), 0.5, 0.75, 0, 0.6))
    m.tint((0.20, 0.185, 0.165), m.ramp(m.noise(13, 7, 0.7, None, 9.0), 0.55, 0.82, 0, 0.45))
    m.edges((0.23, 0.225, 0.22), 0.45)
    m.add_h(m.noise(75, 3, 0.5, None, 1.0, 2.0), 0.0016)
    m.add_h(m.noise(260, 3, 0.6, None, 4.0), 0.00035)
    if detail:
        w = m.math("MULTIPLY", m.math("SINE", m.math("MULTIPLY", m.math("ADD", bz_axis(m, 0), bz_axis(m, 1)), 4200)),
                   m.math("SINE", m.math("MULTIPLY", bz_axis(m, 2), 4200)))
        m.add_h(w, 0.00008)
    return m.done()


def mat_skin(eyes):
    """Skin round the eyes: olive brown, pores, darker lids, lashes and brows painted hair by hair."""
    m = Mat("Skin", (0.60, 0.435, 0.335), 0.52)
    m.tint((0.55, 0.345, 0.27), m.ramp(m.noise(26, 5, 0.6), 0.42, 0.72, 0, 0.6))
    m.tint((0.43, 0.295, 0.225), m.ramp(m.noise(420, 3), 0.5, 0.8, 0, 0.28))
    for e in eyes:
        rel = bz.N(m.nt, "ShaderNodeVectorMath", operation="SUBTRACT")
        m.L(m.co, rel.inputs[0])
        rel.inputs[1].default_value = e
        xyz = bz.N(m.nt, "ShaderNodeSeparateXYZ")
        m.L(rel.outputs[0], xyz.inputs[0])
        X, Z = m.math("MULTIPLY", xyz.outputs["X"], 1.0 if e.x > 0 else -1.0), xyz.outputs["Z"]
        q = m.math("ADD", m.math("POWER", m.math("ABSOLUTE", m.math("DIVIDE", X, 0.021)), 2.0), m.math("POWER", m.math("ABSOLUTE", m.math("DIVIDE", Z, 0.0125)), 2.0))
        m.tint((0.36, 0.225, 0.175), m.ramp(q, 1.5, 0.3, 0.0, 0.75))                    # tired, darker lids
        m.tint((0.33, 0.20, 0.17), m.math("MULTIPLY", m.ramp(m.math("ABSOLUTE", m.math("ADD", Z, 0.0125)), 0.0035, 0.0, 0.0, 0.5), m.ramp(m.math("ABSOLUTE", X), 0.019, 0.006)))
        # shadow of stubble under the brow hairs, which are real strands (brows_and_lashes)
        arch = m.math("SUBTRACT", Z, m.math("ADD", 0.0142, m.math("SUBTRACT", m.math("MULTIPLY", X, 0.36), m.math("MULTIPLY", m.math("POWER", m.math("ABSOLUTE", X), 2.0), 12.0))))
        inb = m.math("MULTIPLY", m.ramp(m.math("ABSOLUTE", arch), 0.0060, 0.0015), m.ramp(m.math("ABSOLUTE", m.math("SUBTRACT", X, 0.002)), 0.026, 0.018))
        m.tint((0.17, 0.115, 0.09), m.math("MULTIPLY", inb, 0.55))
        m.tint((0.42, 0.20, 0.16), m.math("MULTIPLY", m.ramp(q, 1.25, 0.95, 0.0, 0.5), m.ramp(q, 0.55, 0.8)))      # sore red lid edges
    r = m.math("ABSOLUTE", m.math("SUBTRACT", m.noise(110, 3, 0.55, m.stretch(1, 1, 2.4), 2.0, 0.8), 0.5))
    m.add_h(m.ramp(r, 0.0, 0.1, -1.0, 0.0), 0.00011)
    m.add_h(m.noise(900, 2), 0.00006)
    return m.done()


def mat_eye(eyes):
    m = Mat("Eye", (0.72, 0.68, 0.64), 0.10)
    m.tint((0.62, 0.36, 0.32), m.ramp(m.math("ABSOLUTE", m.math("SUBTRACT", m.noise(240, 4, 0.6, None, 1.0, 2.0), 0.5)), 0.035, 0.0, 0.0, 0.45))
    for c in eyes:
        rel = bz.N(m.nt, "ShaderNodeVectorMath", operation="SUBTRACT")
        m.L(m.co, rel.inputs[0])
        rel.inputs[1].default_value = c
        s = bz.N(m.nt, "ShaderNodeSeparateXYZ")
        m.L(rel.outputs[0], s.inputs[0])
        r = m.math("SQRT", m.math("ADD", m.math("POWER", m.math("ABSOLUTE", s.outputs["X"]), 2.0), m.math("POWER", m.math("ABSOLUTE", s.outputs["Z"]), 2.0)))
        near = m.ramp(r, 0.0064, 0.0058)
        m.tint((0.55, 0.42, 0.38), m.ramp(r, 0.0062, 0.0125, 0.0, 0.0))
        m.tint((0.055, 0.035, 0.025), near)
        a = bz.N(m.nt, "ShaderNodeMath", operation="ARCTAN2")
        m.L(s.outputs["X"], a.inputs[0]); m.L(s.outputs["Z"], a.inputs[1])
        rays = m.ramp(m.math("SINE", m.math("ADD", m.math("MULTIPLY", a.outputs[0], 46), m.math("MULTIPLY", m.noise(900, 2), 7))), -0.6, 1.0, 0.45, 1.0)
        m.tint((0.27, 0.155, 0.075), m.math("MULTIPLY", m.ramp(r, 0.0056, 0.0046), rays))
        m.tint((0.012, 0.010, 0.010), m.ramp(r, 0.0026, 0.0022))
    return m.done()


def make_plo_materials(detail=False):
    fab, hard = bs.mat_fabric, bs.mat_hard
    return {k: f() for k, f in {
        "camo": lambda: mat_cloth_camo(detail), "wool": mat_wool, "red": mat_red, "boot": mat_boot_black,
        "glove": lambda: mat_glove_black(detail),
        "webbing": lambda: fab("webbing", (0.085, 0.085, 0.085), 0.78, 3000, 0.0001, 0.22),
        "elastic": lambda: fab("elastic", (0.060, 0.060, 0.060), 0.9, 2400, 0.0002, 0.2),
        "nylon": mat_nylon,
        "cord": lambda: fab("cord", (0.045, 0.045, 0.045), 0.9, 1800, 0.0002, 0.25),
        "rubber": mat_rubber,
        "polymer": lambda: hard("polymer", (0.06, 0.06, 0.06), 0.55, 0.0, (0.22, 0.21, 0.20), 0.45),
        "steel": lambda: hard("steel", (0.105, 0.105, 0.110), 0.44, 0.8, (0.40, 0.39, 0.38), 0.7, 0.00005),
    }.items()}


# ------------------------------------------------------------------ baking
def plug(mats, sock):
    """Show one input of every material as plain light (None: back to normal)."""
    for mt in mats:
        nt = mt.node_tree
        b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        o = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
        if sock is None:
            nt.links.new(b.outputs[0], o.inputs[0])
            continue
        e = nt.nodes.get("BakeEmit") or nt.nodes.new("ShaderNodeEmission")
        e.name = "BakeEmit"
        for l in list(e.inputs[0].links):
            nt.links.remove(l)
        s = b.inputs[sock]
        if s.links:
            nt.links.new(s.links[0].from_socket, e.inputs[0])
        else:
            v = s.default_value
            e.inputs[0].default_value = (*v[:3], 1) if hasattr(v, "__len__") else (v, v, v, 1)
        nt.links.new(e.outputs[0], o.inputs[0])


def bake_onto(high, light, name, size, ao=0.55):
    """Bake the detailed clothes onto their lighter copy: colour, occlusion/roughness/metal, normals."""
    import numpy as np
    from scipy.ndimage import distance_transform_edt
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.device = "CPU"
    for o in high + [light]:
        for md in o.modifiers:
            if md.type == "ARMATURE":
                md.show_viewport = md.show_render = False
    m, nt, b = bz.nodes_mat(name + "Mat")
    light.data.materials.clear()
    light.data.materials.append(m)
    light.data.polygons.foreach_set("material_index", [0] * len(light.data.polygons))
    node = nt.nodes.new("ShaderNodeTexImage")
    nt.nodes.active = node
    mats = {s.material for o in high for s in o.material_slots}
    for o in scn.objects:
        o.hide_render = o.type == "MESH" and o not in high and o is not light
        o.select_set(o in high or o is light)
    bpy.context.view_layer.objects.active = light

    def run(kind, tag, px, samples=1, srgb=False):
        img = bpy.data.images.new(f"{name}_{tag}", px, px, alpha=False)
        if not srgb:
            img.colorspace_settings.name = "Non-Color"
        node.image = img
        scn.cycles.samples = samples
        bpy.ops.object.bake(type=kind, use_clear=True, use_selected_to_active=True, cage_extrusion=0.007, max_ray_distance=0.016,
                            margin=8, normal_space="TANGENT")
        a = np.empty(px * px * 4, np.float32)
        img.pixels.foreach_get(a)
        return img, a.reshape(px, px, 4)
    plug(mats, "Base Color"); col, ca = run("EMIT", "albedo", size, 1, True)
    plug(mats, "Roughness"); _, ra = run("EMIT", "r", size // 2)
    plug(mats, None); nrm, na = run("NORMAL", "normal", size)
    light.visible_shadow = light.visible_diffuse = False      # or it would shade the detailed one from below
    _, aa = run("AO", "ao", size // 2, 24)
    light.visible_shadow = light.visible_diffuse = True
    # rays that hit nothing (inside a hem) left black spots: take the nearest good colour
    # (also where the ray struck the wrong side of the cloth, which shows as a normal pointing inwards)
    miss = (ca[..., :3].max(-1) <= 0) | (na[..., 2] < 0.62)
    near = distance_transform_edt(miss, return_distances=False, return_indices=True)
    ca = ca[near[0], near[1]]
    small = miss[::2, ::2]
    ra[small], aa[small] = 0.9, 0.6
    na[miss] = (0.5, 0.5, 1, 1)
    nrm.pixels.foreach_set(na.ravel())
    k = np.clip(aa[..., 0], 0, 1)
    ca[..., :3] *= ((1 - ao) + ao * np.repeat(np.repeat(k, 2, 0), 2, 1))[..., None]
    col.pixels.foreach_set(ca.ravel())
    orm = bpy.data.images.new(f"{name}_orm", size // 2, size // 2, alpha=False)
    orm.colorspace_settings.name = "Non-Color"
    oa = np.zeros_like(ra)
    oa[..., 0], oa[..., 1], oa[..., 3] = k, ra[..., 0], 1
    orm.pixels.foreach_set(oa.ravel())
    for img in (col, orm, nrm):
        img.filepath_raw = f"{OUT}/{img.name}.png"
        img.file_format = "PNG"
        img.save()
    node.image = col
    nt.links.new(node.outputs[0], b.inputs["Base Color"])
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = orm
    s = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(t.outputs[0], s.inputs[0])
    nt.links.new(s.outputs[1], b.inputs["Roughness"])
    nt.links.new(s.outputs[2], b.inputs["Metallic"])
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = nrm
    n = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(t.outputs[0], n.inputs["Color"])
    nt.links.new(n.outputs[0], b.inputs["Normal"])
    for o in scn.objects:
        o.hide_render = False
    for md in light.modifiers:
        if md.type == "ARMATURE":
            md.show_viewport = md.show_render = True


def join(objs, name):
    for o in bpy.context.scene.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = name
    return ob


def lighter(ob, share):
    """A copy with fewer triangles, still skinned."""
    c = ob.copy()
    c.data = ob.data.copy()
    bpy.context.scene.collection.objects.link(c)
    arm = [m for m in c.modifiers if m.type == "ARMATURE"]
    for m in arm:
        c.modifiers.remove(m)
    if share < 1:
        bs.apply_mod(c, "DECIMATE", ratio=share)
    c.modifiers.new("Armature", "ARMATURE").object = ob.parent
    return c


LIGHTER = {"Jacket": 0.32, "Pants": 0.30, "Mask": 0.40, "Collar": 0.7}


def finish(body, rig, parts):
    subprocess.run([sys.executable, os.path.join(HERE, "woodland.py"), f"{OUT}/woodland.png"], check=True)
    mats = make_plo_materials()
    everything = parts["soft"] + parts["gear"]
    for ob in everything:
        ob.data.materials.clear()
        ob.data.materials.append(mats[ob["mat"]])
        ob.parent = rig
        ob.modifiers.new("Armature", "ARMATURE").object = rig
    eyes = eyeballs(body)
    body.parent = rig
    body.modifiers.new("Armature", "ARMATURE").object = rig
    for h in HAIR:
        h.data.materials.append(bz.flat_material("BrowHair", (0.055, 0.042, 0.036), 0.6))
        bs.rigid_weights(h, {"head": 1.0})
        h.parent = rig
        h.modifiers.new("Armature", "ARMATURE").object = rig
    body.data.materials.append(mat_skin([V((e.x, e.y, e.z)) for e in eyes]))
    body.data.materials.append(mat_eye(eyes))
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/plo_raw.blend")
    if "--preview" in ARGS:
        preview("raw")
    if "--nobake" not in ARGS:
        bake(body, rig)


def bake(body, rig):
    everything = [o for o in rig.children if o.get("mat")]
    # the armbands are baked with the kit, or their red would end up on the sleeve underneath too
    cloth = [o for o in everything if o["mat"] in ("camo", "wool", "red") and not o.name.startswith("armband")]
    kit = [o for o in everything if o not in cloth]
    light = join([lighter(o, LIGHTER.get(o.name, 1.0)) for o in cloth], "Uniform")
    while light.data.uv_layers:
        light.data.uv_layers.remove(light.data.uv_layers[0])
    light.data.uv_layers.new(name="UV")
    bs.activate(light)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0018, area_weight=0.6)
    bpy.ops.object.mode_set(mode="OBJECT")
    bake_onto(cloth, light, "PloUniform", 1024 if "--fast" in ARGS else 4096)
    light.name = light.data.name = "Uniform"
    for o in cloth:
        bpy.data.objects.remove(o)
    if light.data.attributes.get("panel"):
        light.data.attributes.remove(light.data.attributes["panel"])
    g = bs.bake_group(kit, "PloGear", 1024 if "--fast" in ARGS else 2048)
    g.name = g.data.name = "Gear"
    if g.data.attributes.get("panel"):
        g.data.attributes.remove(g.data.attributes["panel"])
    bs.apply_mod(g, "DECIMATE", ratio=0.6)                 # the baked normals keep the shapes round
    h = bs.bake_group([body], "PloHead", 1024)
    h.name = h.data.name = "Head"
    if "--preview" in ARGS:
        preview("baked")


def preview(tag, views=None, size=(620, 1100), samples=20):
    from PIL import Image
    s = bpy.context.scene
    if s.camera is None:
        bz.setup_render(size)
        for o in s.objects:                                # an overcast street, not a studio
            if o.type == "LIGHT":
                o.data.energy *= 0.42
                o.data.size *= 2
    cam = s.camera
    s.render.engine = "CYCLES"
    s.render.resolution_x, s.render.resolution_y = size
    s.cycles.samples = samples
    ims = []
    for i, (loc, tgt, lens) in enumerate(views or (((0.9, -3.5, 1.35), (0, 0, 0.92), 62), ((-1.6, 3.1, 1.45), (0, 0, 0.92), 62),
                                                    ((0.35, -1.0, 1.70), (0, -0.05, 1.60), 72), ((0.45, -1.6, 1.30), (0.05, -0.05, 1.15), 62))):
        p = f"{OUT}/pv_{i}.png"
        bz.shoot(cam, loc, tgt, lens, p)
        ims.append(Image.open(p).convert("RGB"))
    sheet = Image.new("RGB", (size[0] * len(ims), size[1]))
    for i, im in enumerate(ims):
        sheet.paste(im, (size[0] * i, 0))
    sheet.save(f"{OUT}/preview_{tag}.png")
