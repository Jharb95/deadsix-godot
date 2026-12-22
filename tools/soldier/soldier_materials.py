# Part of build_soldier.py (exec'd from it): procedural materials, texture baking, export prep.

# plain colours for the quick clay-ish preview, and base colours for the baked materials (sRGB)
COL = dict(camo=(0.40, 0.37, 0.27), knit=(0.24, 0.24, 0.19), glove=(0.29, 0.265, 0.215), rubber=(0.055, 0.055, 0.058),
           webbing=(0.36, 0.32, 0.24), nylon=(0.33, 0.30, 0.22), boot=(0.33, 0.25, 0.17), cord=(0.25, 0.21, 0.16),
           helmet=(0.35, 0.33, 0.25), velcro=(0.24, 0.23, 0.18), steel=(0.12, 0.12, 0.125), polymer=(0.10, 0.10, 0.095),
           headset=(0.17, 0.18, 0.14), lens=(0.03, 0.03, 0.035), patch=(0.2, 0.2, 0.17))




# ------------------------------------------------------------------ procedural materials
class Mat:
    """Tiny helper: builds colour / roughness / metal / height step by step."""

    def __init__(self, name, col, rough=0.8, metal=0.0):
        self.m, self.nt, self.bsdf = bz.nodes_mat(name)
        self.co = bz.N(self.nt, "ShaderNodeTexCoord").outputs["Object"]
        self.col = col
        self.rough = self.val(rough)
        self.metal = metal
        self.h = None

    def L(self, a, b):
        self.nt.links.new(a, b)

    def val(self, x):
        n = bz.N(self.nt, "ShaderNodeValue")
        n.outputs[0].default_value = x
        return n.outputs[0]

    def stretch(self, sx, sy, sz):
        n = bz.N(self.nt, "ShaderNodeVectorMath", operation="MULTIPLY")
        self.L(self.co, n.inputs[0])
        n.inputs[1].default_value = (sx, sy, sz)
        return n.outputs[0]

    def noise(self, scale, detail=4.0, rough=0.5, vec=None, offset=0.0, dist=0.0):
        n = bz.N(self.nt, "ShaderNodeTexNoise", in_Scale=scale, in_Detail=detail, in_Roughness=rough, in_Distortion=dist)
        a = bz.N(self.nt, "ShaderNodeVectorMath", operation="ADD")
        self.L(vec or self.co, a.inputs[0])
        a.inputs[1].default_value = (offset, offset * 1.7, -offset)
        self.L(a.outputs[0], n.inputs["Vector"])
        return n.outputs[0]

    def ramp(self, src, lo, hi, a=0.0, b=1.0):
        n = bz.N(self.nt, "ShaderNodeMapRange", interpolation_type="SMOOTHSTEP")
        self.L(src, n.inputs[0])
        for i, v in enumerate((lo, hi, a, b)):
            n.inputs[i + 1].default_value = v
        return n.outputs[0]

    def math(self, op, a, b=None, c=None):
        n = bz.N(self.nt, "ShaderNodeMath", operation=op)
        for i, v in enumerate((a, b, c)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                self.L(v, n.inputs[i])
        return n.outputs[0]

    def tint(self, col, fac):
        self.col = bz.mix(self.nt, self.col, col, fac)

    def add_h(self, src, amount):          # amount in metres
        x = self.math("MULTIPLY", src, amount)
        self.h = x if self.h is None else self.math("ADD", self.h, x)

    def edges(self, col, amount=0.7, rough=None):
        """Worn edges: paint rubbed off where the shape is sharp."""
        g = bz.N(self.nt, "ShaderNodeNewGeometry").outputs["Pointiness"]
        w = self.math("MULTIPLY", self.ramp(g, 0.52, 0.60), self.ramp(self.noise(70, 5), 0.35, 0.62))
        self.tint(col, self.math("MULTIPLY", w, amount))
        if rough is not None:
            self.rough = self.math("ADD", self.rough, self.math("MULTIPLY", w, rough))

    def dirt(self, amount=0.6, low=True):
        d = self.ramp(self.noise(5, 8, 0.65, offset=3.1), 0.42, 0.75, 0.0, amount)
        self.tint((0.27, 0.22, 0.16), d)
        if low:
            sep = bz.N(self.nt, "ShaderNodeSeparateXYZ")
            self.L(self.co, sep.inputs[0])
            z = self.math("ADD", sep.outputs["Z"], self.math("MULTIPLY", self.noise(9, 6, offset=7.0), 0.25))
            self.tint((0.36, 0.30, 0.22), self.ramp(z, 0.55, 0.12, 0.0, 0.7))

    def done(self):
        b = self.bsdf
        if isinstance(self.col, tuple):
            b.inputs["Base Color"].default_value = (*bz.lin(self.col), 1)
        else:
            self.L(self.col, b.inputs["Base Color"])
        self.L(self.rough, b.inputs["Roughness"])
        b.inputs["Metallic"].default_value = self.metal
        if self.h is not None:
            n = bz.N(self.nt, "ShaderNodeBump", in_Strength=1.0, in_Distance=1.0)
            self.L(self.h, n.inputs["Height"])
            self.L(n.outputs[0], b.inputs["Normal"])
        return self.m


def mat_camo(name="camo", detail=False):
    """Mixed-terrain camouflage on ripstop cotton."""
    m = Mat(name, (0.455, 0.405, 0.300), 0.88)
    flat = m.stretch(1.0, 1.0, 1.9)
    m.tint((0.330, 0.345, 0.220), m.ramp(m.noise(7.0, 3, 0.55, flat, 0.0, 0.6), 0.49, 0.54))
    m.tint((0.400, 0.330, 0.225), m.ramp(m.noise(8.5, 3, 0.55, flat, 5.3, 0.6), 0.55, 0.59))
    m.tint((0.215, 0.215, 0.145), m.ramp(m.noise(11.0, 3, 0.6, flat, 9.1, 0.8), 0.585, 0.61))
    m.tint((0.170, 0.130, 0.090), m.ramp(m.noise(15.0, 3, 0.6, flat, 13.7, 1.0), 0.63, 0.65))
    m.tint((0.560, 0.510, 0.400), m.ramp(m.noise(17.0, 3, 0.6, flat, 21.3, 1.0), 0.645, 0.665))
    # sun-bleached and sweat-dark patches, dust near the ground
    m.tint((0.50, 0.46, 0.37), m.ramp(m.noise(3.0, 5, offset=2.0), 0.5, 0.8, 0.0, 0.35))
    m.dirt(0.4)
    # folds pressed into the cloth, finer than the simulated ones
    m.add_h(m.noise(26, 3, 0.5, m.stretch(1, 1, 2.0), 4.0, 1.5), 0.0045)
    m.add_h(m.noise(80, 3, 0.55, None, 8.0, 1.0), 0.0010)
    if detail:                             # first person: you can see the weave up close
        w1 = m.math("SINE", m.math("MULTIPLY", bz_axis(m, 0), 5200))
        w2 = m.math("SINE", m.math("MULTIPLY", bz_axis(m, 2), 5200))
        m.add_h(m.math("MULTIPLY", w1, w2), 0.00006)
        r1 = m.ramp(m.math("SINE", m.math("MULTIPLY", bz_axis(m, 0), 900)), 0.93, 1.0)
        r2 = m.ramp(m.math("SINE", m.math("MULTIPLY", bz_axis(m, 2), 900)), 0.93, 1.0)
        m.add_h(m.math("MAXIMUM", r1, r2), 0.00012)
    return m.done()


def bz_axis(m, i):
    s = bz.N(m.nt, "ShaderNodeSeparateXYZ")
    m.L(m.co, s.inputs[0])
    return s.outputs[i]


def mat_fabric(name, col, rough=0.85, weave=700, h=0.00025, dirt=0.45):
    """Nylon webbing and pouches: coarse weave, faded edges, grime."""
    m = Mat(name, col, rough)
    m.tint(tuple(c * 0.72 for c in col), m.ramp(m.noise(9, 6, 0.6), 0.4, 0.75, 0, 0.7))
    m.dirt(dirt)
    m.edges(tuple(min(1, c * 1.45) for c in col), 0.6)
    w = m.math("MULTIPLY", m.math("SINE", m.math("MULTIPLY", m.math("ADD", bz_axis(m, 0), bz_axis(m, 1)), weave)),
               m.math("SINE", m.math("MULTIPLY", bz_axis(m, 2), weave)))
    m.add_h(w, h)
    m.add_h(m.noise(30, 4, 0.5, None, 3.0, 0.8), 0.0025)
    return m.done()


def mat_hard(name, col, rough, metal=0.0, wear=(0.3, 0.3, 0.3), wear_amt=0.6, grain=0.00015):
    m = Mat(name, col, rough, metal)
    m.tint(tuple(min(1, c * 1.5 + 0.02) for c in col), m.ramp(m.noise(14, 8, 0.7), 0.45, 0.8, 0, 0.35))
    m.dirt(0.35, low=name in ("rubber",))
    m.edges(wear, wear_amt, -0.15)
    sc = m.ramp(m.noise(18, 6, 0.75, m.stretch(1, 1, 7), 1.0, 2.0), 0.66, 0.69)      # scratches
    m.tint(wear, m.math("MULTIPLY", sc, 0.35))
    m.rough = m.math("ADD", m.rough, m.ramp(m.noise(22, 6), 0.3, 0.7, -0.08, 0.10))
    m.add_h(m.noise(900, 2), grain)
    return m.done()


def mat_glove(detail=False):
    """Knit back with a suede-like palm."""
    c = COL["glove"]
    m = Mat("glove", c, 0.86)
    m.tint((0.35, 0.32, 0.26), m.ramp(m.noise(28, 6, 0.6), 0.45, 0.7, 0, 0.55))
    m.tint((0.20, 0.182, 0.148), m.ramp(m.noise(60, 5, 0.6, None, 5.0), 0.5, 0.75, 0, 0.6))
    m.tint((0.18, 0.152, 0.115), m.ramp(m.noise(11, 7, 0.7, None, 9.0), 0.52, 0.8, 0, 0.65))     # grime
    m.edges((0.42, 0.385, 0.32), 0.35)
    m.add_h(m.noise(75, 3, 0.5, None, 1.0, 2.0), 0.0016)        # creases
    m.add_h(m.noise(260, 3, 0.6, None, 4.0), 0.00035)
    if detail:
        w = m.math("MULTIPLY", m.math("SINE", m.math("MULTIPLY", m.math("ADD", bz_axis(m, 0), bz_axis(m, 1)), 4200)),
                   m.math("SINE", m.math("MULTIPLY", bz_axis(m, 2), 4200)))
        m.add_h(w, 0.00008)
    return m.done()


def mat_boot():
    m = Mat("boot", COL["boot"], 0.9)
    m.tint((0.22, 0.165, 0.11), m.ramp(m.noise(16, 7, 0.65), 0.45, 0.75, 0, 0.8))
    m.tint((0.42, 0.35, 0.26), m.ramp(m.noise(6, 7, 0.65, None, 4.0), 0.45, 0.75, 0, 0.7))
    m.edges((0.46, 0.38, 0.28), 0.5)
    m.add_h(m.noise(34, 4, 0.55, m.stretch(0.6, 1, 2.2), 2.0, 1.2), 0.0035)
    m.add_h(m.noise(320, 3), 0.0003)
    return m.done()


def make_materials(detail=False):
    f = {
        "camo": lambda: mat_camo("camo", detail), "glove": lambda: mat_glove(detail), "boot": mat_boot,
        "knit": lambda: mat_fabric("knit", COL["knit"], 0.95, 1600, 0.0003, 0.3),
        "webbing": lambda: mat_fabric("webbing", COL["webbing"], 0.8, 1500, 0.0002),
        "nylon": lambda: mat_fabric("nylon", COL["nylon"]),
        "cord": lambda: mat_fabric("cord", COL["cord"], 0.9, 1800),
        "velcro": lambda: mat_fabric("velcro", COL["velcro"], 0.97, 2400, 0.0005),
        "patch": lambda: mat_fabric("patch", COL["patch"], 0.95, 2400, 0.0004),
        "rubber": lambda: mat_hard("rubber", COL["rubber"], 0.72, 0.0, (0.12, 0.118, 0.112), 0.4),
        "polymer": lambda: mat_hard("polymer", COL["polymer"], 0.55, 0.0, (0.26, 0.25, 0.23), 0.5),
        "steel": lambda: mat_hard("steel", COL["steel"], 0.42, 0.85, (0.55, 0.54, 0.52), 0.8, 0.00005),
        "headset": lambda: mat_hard("headset", COL["headset"], 0.6, 0.0, (0.30, 0.30, 0.25), 0.5),
        "helmet": lambda: mat_hard("helmet", COL["helmet"], 0.78, 0.0, (0.19, 0.175, 0.14), 0.55, 0.0004),
        "lens": lambda: mat_hard("lens", COL["lens"], 0.12, 0.3, (0.1, 0.1, 0.1), 0.1, 0.0),
    }
    return {k: v() for k, v in f.items()}


# ------------------------------------------------------------------ baking
def bake_group(objs, name, size, ao=0.6, margin=0.0025):
    """Join objects, unwrap them together and bake colour / occlusion-rough-metal / normal."""
    import numpy as np
    for o in bpy.context.scene.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = name
    while ob.data.uv_layers:
        ob.data.uv_layers.remove(ob.data.uv_layers[0])
    ob.data.uv_layers.new(name="UV")
    activate(ob)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=margin, area_weight=0.6)
    bpy.ops.object.mode_set(mode="OBJECT")
    arm = [m for m in ob.modifiers if m.type == "ARMATURE"]
    for m in arm:
        m.show_viewport = m.show_render = False
    scn = bpy.context.scene
    scn.render.engine = "CYCLES"
    scn.cycles.device = "CPU"
    scn.render.bake.margin = 6
    out = {}
    slots = [s.material for s in ob.material_slots]

    def target(img):
        for mt in slots:
            n = mt.node_tree.nodes.get("BakeTarget") or mt.node_tree.nodes.new("ShaderNodeTexImage")
            n.name = "BakeTarget"
            n.image = img
            mt.node_tree.nodes.active = n

    def emit(sock):
        """Plug one Principled input into an emission shader, in every slot."""
        for mt in slots:
            nt = mt.node_tree
            b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
            o = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
            e = nt.nodes.get("BakeEmit") or nt.nodes.new("ShaderNodeEmission")
            e.name = "BakeEmit"
            for l in list(e.inputs[0].links):
                nt.links.remove(l)
            if sock is None:
                nt.links.new(b.outputs[0], o.inputs[0])
                continue
            s = b.inputs[sock]
            if s.links:
                nt.links.new(s.links[0].from_socket, e.inputs[0])
            else:
                v = s.default_value
                e.inputs[0].default_value = (*v[:3], 1) if hasattr(v, "__len__") else (v, v, v, 1)
            nt.links.new(e.outputs[0], o.inputs[0])

    def run(kind, tag, samples, srgb=False):
        img = bpy.data.images.new(f"{name}_{tag}", size, size, alpha=False)
        if not srgb:
            img.colorspace_settings.name = "Non-Color"
        target(img)
        scn.cycles.samples = samples
        kw = dict(normal_space="TANGENT") if kind == "NORMAL" else {}
        bpy.ops.object.bake(type=kind, use_clear=True, **kw)
        a = np.empty(size * size * 4, np.float32)
        img.pixels.foreach_get(a)
        return img, a
    emit("Base Color"); col, ca = run("EMIT", "albedo", 1, True)
    emit("Roughness"); r, ra = run("EMIT", "r", 1)
    emit("Metallic"); mt_, ma = run("EMIT", "m", 1)
    emit(None); nrm, _ = run("NORMAL", "normal", 1)
    aoi, aa = run("AO", "ao", 24)
    k = np.clip(aa[0::4], 0, 1)
    shade = (1 - ao) + ao * k
    for i in range(3):
        ca[i::4] *= shade
    col.pixels.foreach_set(ca)
    orm = bpy.data.images.new(f"{name}_orm", size, size, alpha=False)
    orm.colorspace_settings.name = "Non-Color"
    oa = np.ones(size * size * 4, np.float32)
    oa[0::4], oa[1::4], oa[2::4] = k, ra[0::4], ma[0::4]
    orm.pixels.foreach_set(oa)
    for img in (col, orm, nrm):
        img.filepath_raw = f"{OUT}/{img.name}.png"
        img.file_format = "PNG"
        img.save()
    m, nt, b = bz.nodes_mat(name + "Mat")
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = col
    nt.links.new(t.outputs[0], b.inputs["Base Color"])
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = orm
    s = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(t.outputs[0], s.inputs[0])
    nt.links.new(s.outputs[1], b.inputs["Roughness"])
    nt.links.new(s.outputs[2], b.inputs["Metallic"])
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = nrm
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(t.outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], b.inputs["Normal"])
    ob.data.materials.clear()
    ob.data.materials.append(m)
    ob.data.polygons.foreach_set("material_index", [0] * len(ob.data.polygons))
    for md in arm:
        md.show_viewport = md.show_render = True
    print("BAKED", name, len(ob.data.vertices), "verts")
    return ob


def finish(body, rig, parts, zmax):
    mats = make_materials()
    for ob in parts["soft"] + parts["gear"]:
        ob.data.materials.clear()
        ob.data.materials.append(mats[ob["mat"]])
    ec = [parts["eye"], V((-parts["eye"].x, parts["eye"].y, parts["eye"].z))]
    body.data.materials.append(bz.human_skin_material(ec[0], ec[1], parts["mouth"]))
    for n, c in (("Eye", (0.8, 0.78, 0.74)), ("Teeth", (0.8, 0.75, 0.65)), ("Mouth", (0.3, 0.1, 0.1))):
        body.data.materials.append(bz.flat_material(n, c, 0.3))
    for ob in parts["soft"] + parts["gear"]:
        ob.parent = rig
        ob.modifiers.new("Armature", "ARMATURE").object = rig
    # the un-baked version, for the first-person arms (they get their own, sharper textures)
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/soldier_raw.blend")
    if "--nobake" in ARGS:
        return
    uni = [o for o in parts["soft"] + parts["gear"] if o["mat"] in ("camo", "knit")]
    kit = [o for o in parts["soft"] + parts["gear"] if o not in uni]
    fast = 2 if "--fast" in ARGS else 1
    bake_group(uni, "Uniform", 2048 // fast)
    bake_group(kit, "Gear", 2048 // fast)
    body.name = "Head"
    bake_group([body], "Head", 512)


def preview(rig, tag="mesh"):
    cam = bz.setup_render((640, 1000))
    s = bpy.context.scene
    s.cycles.samples = 24
    ims = []
    from PIL import Image
    for i, (loc, tgt, lens) in enumerate((((1.3, -3.3, 1.3), (0, 0, 0.93), 50), ((-1.6, 3.1, 1.3), (0, 0, 0.93), 50),
                                          ((0.45, -0.95, 1.72), (0, -0.05, 1.62), 60), ((0.75, -1.1, 1.35), (0.5, -0.25, 1.09), 90))):
        p = f"{OUT}/pv_{i}.png"
        bz.shoot(cam, loc, tgt, lens, p)
        ims.append(Image.open(p).convert("RGB"))
    sheet = Image.new("RGB", (640 * 4, 1000))
    for i, im in enumerate(ims):
        sheet.paste(im, (640 * i, 0))
    sheet.save(f"{OUT}/preview_{tag}.png")
