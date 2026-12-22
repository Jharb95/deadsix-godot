"""
Realistic gun surfaces, painted by Blender's shader nodes and baked into textures.

  black      blued / phosphated steel: smudged, scratched, worn to bare metal on the edges
  gunmetal   the bluer, greyer finish of a steel magazine
  bare       machined steel (bolt, trigger, pins)
  brushed    darker used steel (cleaning rod, screws)
  anodized   the black aluminium of the red dot and its mount
  laminate   layered birch under amber shellac: the layers are real, so they draw
             contour lines wherever the wood is curved
  bakelite   the swirly red-brown plastic of a Soviet pistol grip, with chequered panels
  phosphate  matte grey-black military finish
  polymer, polymer_tan, tan_metal   moulded plastic, and tan paint over aluminium
  checkered, stippled   grip patches
  redwood, darkwood     the laminate under darker lacquer
  brass, copper, rubber, hole, shell_red, dot_white, dot_red

Everything is measured in metres in the gun's own space: x right, y forward, z up.
Engravings and the scratch the selector lever leaves come from a picture drawn by stamps().
"""
import bpy, math, os, random, tempfile

NAMES = ("black", "gunmetal", "bare", "brushed", "anodized", "laminate", "bakelite", "brass", "copper", "rubber", "hole",
         "aluminium", "phosphate", "polymer", "polymer_tan", "tan_metal", "checkered", "checkered_tan", "stippled", "redwood", "darkwood", "shell_red", "dot_white", "dot_red", "glass")
MM = 0.001


class Nodes:
    """Short names for the shader nodes used below."""

    def __init__(self, m):
        self.nt = m.node_tree
        self.nt.nodes.clear()
        self.tc = self.node("ShaderNodeTexCoord").outputs["Object"]
        self.geo = self.node("ShaderNodeNewGeometry")
        self.xyz = self.split(self.tc)

    def node(self, t, **kw):
        n = self.nt.nodes.new(t)
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def put(self, sock, v):
        if isinstance(v, bpy.types.NodeSocket):
            self.nt.links.new(v, sock)
        elif isinstance(v, tuple) and len(v) == 3 and sock.type == "RGBA":
            sock.default_value = v + (1,)
        elif v is not None:
            sock.default_value = v

    def m(self, op, a, b=None, c=None, clamp=False):
        n = self.node("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, s in enumerate((a, b, c)):
            self.put(n.inputs[i], s)
        return n.outputs[0]

    def mul(self, *a):
        r = a[0]
        for b in a[1:]:
            r = self.m("MULTIPLY", r, b)
        return r

    def add(self, *a):
        r = a[0]
        for b in a[1:]:
            r = self.m("ADD", r, b)
        return r

    def inv(self, a):
        return self.m("SUBTRACT", 1.0, a)

    def split(self, v):
        n = self.node("ShaderNodeSeparateXYZ")
        self.put(n.inputs[0], v)
        return n.outputs

    def vec(self, x, y, z):
        n = self.node("ShaderNodeCombineXYZ")
        for i, s in enumerate((x, y, z)):
            self.put(n.inputs[i], s)
        return n.outputs[0]

    def mapped(self, scale=(1, 1, 1), rot=(0, 0, 0), loc=(0, 0, 0), src=None):
        n = self.node("ShaderNodeMapping")
        self.put(n.inputs[0], src or self.tc)
        n.inputs["Location"].default_value = loc
        n.inputs["Rotation"].default_value = rot
        n.inputs["Scale"].default_value = scale
        return n.outputs[0]

    def noise(self, freq, detail=4, rough=0.55, warp=0.0, **kw):
        n = self.node("ShaderNodeTexNoise")
        self.put(n.inputs["Vector"], self.mapped(**kw) if kw else self.tc)
        n.inputs["Scale"].default_value = freq
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        n.inputs["Distortion"].default_value = warp
        return n.outputs[0]

    def ramp(self, s, lo, hi, a=0.0, b=1.0):
        n = self.node("ShaderNodeMapRange", clamp=True, interpolation_type="SMOOTHSTEP")
        for i, v in enumerate((s, lo, hi, a, b)):
            self.put(n.inputs[i], v)
        return n.outputs[0]

    def mix(self, f, a, b, blend="MIX"):
        n = self.node("ShaderNodeMix", data_type="RGBA", blend_type=blend)
        self.put(n.inputs[0], f)
        self.put(n.inputs[6], a)
        self.put(n.inputs[7], b)
        return n.outputs[2]

    def grey(self, v):
        n = self.node("ShaderNodeCombineColor")
        for i in range(3):
            self.put(n.inputs[i], v)
        return n.outputs[0]

    def palette(self, s, stops):
        n = self.node("ShaderNodeValToRGB")
        e = n.color_ramp.elements
        while len(e) < len(stops):
            e.new(0.5)
        for el, (p, c) in zip(e, stops):
            el.position = p
            el.color = c + (1,)
        self.put(n.inputs[0], s)
        return n.outputs[0]

    def cells(self, freq, feature="F1", **kw):
        n = self.node("ShaderNodeTexVoronoi", feature=feature)
        self.put(n.inputs["Vector"], self.mapped(**kw) if kw else self.tc)
        n.inputs["Scale"].default_value = freq
        return n.outputs

    def ao(self, dist, samples=10, inside=False):
        n = self.node("ShaderNodeAmbientOcclusion", samples=samples, inside=inside)
        n.inputs["Distance"].default_value = dist
        return n.outputs["AO"]

    def bevel(self, r, samples=6):
        n = self.node("ShaderNodeBevel", samples=samples)
        n.inputs["Radius"].default_value = r
        return n.outputs[0]

    def edge(self, r, lo, hi):
        """1 on outside corners, 0 on flats and inside corners."""
        d = self.node("ShaderNodeVectorMath", operation="DOT_PRODUCT")
        self.put(d.inputs[0], self.bevel(r))
        self.put(d.inputs[1], self.geo.outputs["Normal"])
        return self.mul(self.ramp(self.inv(d.outputs["Value"]), lo, hi), self.ramp(self.ao(0.004, 6), 0.72, 0.94))

    def bump(self, h, depth, normal=None, strength=1.0):
        """h: 0..1, depth in metres."""
        n = self.node("ShaderNodeBump")
        n.inputs["Strength"].default_value = strength
        n.inputs["Distance"].default_value = depth
        self.put(n.inputs["Height"], h)
        if normal is not None:
            self.put(n.inputs["Normal"], normal)
        return n.outputs[0]

    def scratches(self, freq, seed, width=0.010, where=0.58):
        """Hair-thin lines running every which way, broken up into patches."""
        out = None
        r = random.Random(seed)
        for a in (r.uniform(.15, .5), r.uniform(-.7, -.25), r.uniform(1.0, 1.5)):
            turned = self.mapped(rot=(a, r.uniform(-.3, .3), 0), loc=(r.random(), r.random(), r.random()))
            n = self.noise(freq * r.uniform(0.8, 1.3), 1, 0.4, warp=0.1, src=turned, scale=(1.0, 0.022, 1.0))
            line = self.ramp(self.m("ABSOLUTE", self.m("SUBTRACT", n, 0.5)), width, width * 0.25)
            # each line lives in its own small patch, so most of the surface stays clean
            patch = self.ramp(self.noise(60, 2, src=turned, scale=(1.0, 0.4, 1.0)), where, where + 0.10)
            s = self.mul(line, patch)
            out = s if out is None else self.m("MAXIMUM", out, s)
        return out


# ------------------------------------------------------------------ engravings
STAMP = {}       # material settings for the gun being built: "R" / "L" -> picture of that side
AREA = (-110, 210, -50, 50)      # u0, u1, v0, v1 covered by those pictures, mm
PX = 12                          # pixels per mm
DEPTH = 16.9                     # nothing further out than this from the middle is engraved, mm


def stamps(draw_side, area=(-110, 210, -50, 50), depth=16.9):
    """draw_side(side, put, line) fills in the two pictures. Red = engraved, green = scraped bright."""
    from PIL import Image, ImageDraw, ImageFont, ImageFilter
    global AREA, DEPTH
    AREA, DEPTH = area, depth
    u0, u1, v0, v1 = AREA
    for side in "RL":
        W, H = (u1 - u0) * PX, (v1 - v0) * PX
        eng, scr = Image.new("L", (W, H), 0), Image.new("L", (W, H), 0)
        # on the left the gun points the other way, so its picture is drawn mirrored
        X = (lambda u: (u - u0) * PX) if side == "R" else (lambda u: (u1 - u) * PX)
        Y = lambda v: (v1 - v) * PX

        def text(s, u, v, h, font="DejaVuSans-Bold", tilt=0.0):
            f = ImageFont.truetype(f"/usr/share/fonts/truetype/dejavu/{font}.ttf", int(h * PX * 1.35))
            t = Image.new("L", (int(f.getlength(s)) + 20, int(h * PX * 2)), 0)
            ImageDraw.Draw(t).text((10, h * PX * 0.2), s, 255, font=f)
            t = t.rotate(tilt, expand=True, resample=Image.BICUBIC)
            eng.paste(255, (int(X(u) - t.width / 2), int(Y(v) - t.height / 2)), t)

        def line(pts, w, level=255, scraped=False):
            ImageDraw.Draw(scr if scraped else eng).line([(X(u), Y(v)) for u, v in pts], level, max(1, int(w * PX)), joint="curve")

        draw_side(side, text, line)
        eng = eng.filter(ImageFilter.GaussianBlur(1.6))
        scr = scr.filter(ImageFilter.GaussianBlur(2.5))
        if side == "L":
            eng, scr = eng.transpose(Image.FLIP_LEFT_RIGHT), scr.transpose(Image.FLIP_LEFT_RIGHT)
        p = os.path.join(tempfile.gettempdir(), f"stamp_{side}_{os.getpid()}.png")
        Image.merge("RGB", (eng, scr, Image.new("L", (W, H), 0))).save(p)
        STAMP[side] = p


def _stamped(n):
    """(engraved, scraped) for this spot on the gun, 0..1."""
    if not STAMP:
        return 0.0, 0.0
    x, y, z = n.xyz[0], n.xyz[1], n.xyz[2]
    u0, u1, v0, v1 = AREA
    uv = n.vec(n.m("DIVIDE", n.m("SUBTRACT", y, u0 * MM), (u1 - u0) * MM), n.m("DIVIDE", n.m("SUBTRACT", z, v0 * MM), (v1 - v0) * MM), 0.0)
    nx = n.split(n.geo.outputs["Normal"])[0]
    e = s = None
    for side, sg in (("R", 1.0), ("L", -1.0)):
        t = n.node("ShaderNodeTexImage", extension="CLIP", interpolation="Cubic")
        t.image = bpy.data.images.load(STAMP[side], check_existing=True)
        t.image.colorspace_settings.name = "Non-Color"
        n.put(t.inputs[0], uv)
        c = n.node("ShaderNodeSeparateColor")
        n.put(c.inputs[0], t.outputs[0])
        # only on the flat side of the receiver, not on parts standing off it
        on = n.mul(n.m("GREATER_THAN", n.mul(nx, sg), 0.8), n.m("LESS_THAN", n.mul(x, sg), DEPTH * MM))
        a, b = n.mul(c.outputs[0], on), n.mul(c.outputs[1], on)
        e, s = (a, b) if e is None else (n.add(e, a), n.add(s, b))
    return e, s


# ------------------------------------------------------------------ the surfaces
def _steel(n, base, worn, rough, metal, edge_amount, scratch, grain, stamped=False, rust=0.5):
    dirt = n.ao(0.010, 12)
    crease = n.ramp(dirt, 0.80, 0.42)
    e = n.edge(0.0010, 0.006, 0.07)
    breakup = n.ramp(n.noise(95, 5, 0.65), 0.34, 0.58)
    fine = n.ramp(n.noise(520, 3, 0.6), 0.34, 0.60)
    wear = n.mul(e, breakup, fine, edge_amount)
    # thin halo round the bare edges where the finish has only thinned
    halo = n.mul(n.edge(0.0026, 0.006, 0.12), n.ramp(n.noise(60, 4), 0.36, 0.66), 0.55 * edge_amount)
    scr = n.mul(n.scratches(420, 5), scratch)
    deep = n.mul(n.scratches(170, 11, 0.006, 0.60), scratch)
    eng, scraped = _stamped(n) if stamped else (0.0, 0.0)
    if stamped:
        scraped = n.mul(scraped, n.ramp(n.noise(700, 3), 0.25, 0.60))
        wear = n.m("MAXIMUM", wear, scraped)
    wear = n.m("MAXIMUM", wear, n.mul(deep, 0.55), clamp=True)
    # large soft areas where hands and holsters polished the finish, and oily smudges
    blotch = n.noise(21, 6, 0.62, warp=0.6)
    smudge = n.ramp(n.noise(48, 6, 0.7, warp=1.2), 0.36, 0.68)
    col = n.mix(n.ramp(blotch, 0.30, 0.70), tuple(c * 0.78 for c in base), tuple(c * 1.25 for c in base))
    speck = n.ramp(n.noise(1500, 2), 0.35, 0.68)
    col = n.mix(n.mul(speck, 0.22), col, tuple(c * 1.7 for c in base))
    col = n.mix(halo, col, tuple((a * 0.72 + b * 0.28) * k for a, b, k in zip(base, worn, (1.06, 1.0, .93))))
    col = n.mix(n.mul(scr, 0.35), col, worn)
    col = n.mix(wear, col, worn)
    # dust and a little rust gather in the corners
    grime = n.mul(crease, n.ramp(n.noise(130, 5, 0.7), 0.34, 0.66))
    col = n.mix(n.mul(grime, 0.55), col, (.050, .040, .030))
    r_ = n.mul(crease, n.ramp(n.noise(210, 6, 0.75), 0.56, 0.70), rust)
    col = n.mix(r_, col, (.115, .038, .014))
    if stamped:
        col = n.mix(n.mul(eng, 0.75), col, (.012, .011, .010))
    rg = n.add(rough - 0.06, n.mul(smudge, 0.15), n.mul(speck, 0.05), n.mul(grime, 0.28), n.mul(r_, 0.3))
    rg = n.m("SUBTRACT", rg, n.mul(wear, max(0.0, rough - 0.27)))
    rg = n.m("SUBTRACT", rg, n.mul(halo, 0.06), clamp=True)
    mt = n.m("SUBTRACT", n.add(metal, n.mul(wear, 1.0 - metal)), n.add(n.mul(grime, 0.55), r_), clamp=True)
    nm = n.bevel(0.00045, 8)
    nm = n.bump(n.noise(1300, 3, 0.6), grain * 0.00010, nm)
    nm = n.bump(n.noise(75, 3), 0.00012, nm, 0.5)                 # sheet metal is never quite flat
    nm = n.bump(n.inv(n.m("MAXIMUM", scr, deep)), 0.00004, nm)
    if stamped:
        nm = n.bump(n.inv(eng), 0.00028, nm)
    return col, rg, mt, nm


def _laminate(n, dark=None):
    x, y, z = n.xyz[0], n.xyz[1], n.xyz[2]
    # birch layers 1.5 mm thick standing on edge: which layer are we in?
    warp = n.add(n.mul(n.m("SUBTRACT", n.noise(9, 3, scale=(1, .5, 1)), 0.5), 0.0050),
                 n.mul(n.m("SUBTRACT", n.noise(45, 3, scale=(1, .25, 1)), 0.5), 0.0011))
    d = n.m("DIVIDE", n.add(x, warp, 0.5), 0.00155)
    layer = n.m("FLOOR", d)
    f = n.m("FRACT", d)
    wn = n.node("ShaderNodeTexWhiteNoise", noise_dimensions="1D")
    n.put(wn.inputs["W"], layer)
    tone = wn.outputs[0]
    glue = n.ramp(n.m("MINIMUM", f, n.inv(f)), 0.10, 0.015)
    # grain, different in every layer
    shift = n.vec(n.mul(x, 0.6), n.add(n.mul(y, 0.050), n.mul(tone, 7.0)), z)
    pores = n.ramp(n.noise(900, 3, 0.6, src=shift), 0.52, 0.72)
    fibre = n.noise(330, 5, 0.65, warp=0.3, src=shift)
    figure = n.noise(42, 5, 0.6, warp=1.1, src=n.vec(x, n.add(n.mul(y, 0.16), n.mul(tone, 0.6)), z))
    t = n.add(n.mul(n.m("SUBTRACT", tone, 0.5), 0.34), n.mul(n.m("SUBTRACT", fibre, 0.5), 0.75),
              n.mul(n.m("SUBTRACT", figure, 0.5), 1.15), 0.50)
    col = n.palette(t, [(0.08, (.060, .0125, .0030)), (0.32, (.165, .039, .0068)), (0.55, (.315, .083, .0130)), (0.80, (.470, .152, .0270)), (1.0, (.58, .225, .050))])
    if dark:
        col = n.mix(1.0, col, dark, "MULTIPLY")
    col = n.mix(n.mul(pores, 0.55), col, (.075, .018, .005))
    col = n.mix(n.mul(glue, 0.42), col, (.065, .016, .005))
    big = n.noise(11, 4, 0.55)
    col = n.mix(n.ramp(big, 0.40, 0.74, 0.0, 0.45), col, (.120, .026, .006))
    # shellac darkens against the steel, and has rubbed through to pale wood on the corners
    crease = n.ramp(n.ao(0.016, 14), 0.88, 0.40)
    col = n.mix(n.mul(crease, 0.80), col, (.022, .0085, .004))
    e = n.edge(0.0022, 0.010, 0.13)
    rub = n.mul(e, n.ramp(n.noise(85, 5, 0.7), 0.42, 0.62), 0.85)
    col = n.mix(rub, col, (.44, .235, .095))
    # knocks: a few crescent dents and hairline scratches with dark in them
    c = n.cells(62, loc=(.3, .1, .7))
    cw = n.node("ShaderNodeSeparateColor")
    n.put(cw.inputs[0], c["Color"])
    pick = n.m("GREATER_THAN", cw.outputs[0], 0.80)
    dent = n.mul(n.ramp(n.add(c["Distance"], n.mul(n.noise(300, 3), 0.12)), 0.20, 0.10), pick)
    scr = n.scratches(230, 23, 0.007, 0.55)
    deep = n.scratches(110, 31, 0.0045, 0.60)
    col = n.mix(n.mul(dent, 0.50), col, (.050, .015, .006))
    col = n.mix(n.mul(scr, 0.35), col, (.52, .26, .10))
    col = n.mix(n.mul(deep, 0.75), col, (.035, .012, .005))
    rg = n.add(0.27, n.mul(n.ramp(n.noise(40, 6, 0.7, warp=1.0), 0.36, 0.68), 0.15), n.mul(rub, 0.30), n.mul(crease, 0.22),
               n.mul(pores, 0.07), n.mul(n.m("MAXIMUM", scr, deep), 0.18), n.mul(dent, 0.15))
    nm = n.bevel(0.0006, 8)
    nm = n.bump(n.noise(16, 3), 0.0007, nm, 0.6)                          # hand sanding
    nm = n.bump(fibre, 0.000045, nm)
    nm = n.bump(n.inv(n.m("MAXIMUM", pores, n.mul(glue, 0.6))), 0.00003, nm)
    nm = n.bump(n.inv(n.m("MAXIMUM", dent, deep)), 0.00016, nm)
    return col, rg, 0.0, nm


def _bakelite(n, panel):
    """panel: (centre u, centre v, lean in degrees, half width, half height) in mm of the chequered patch."""
    x, y, z = n.xyz[0], n.xyz[1], n.xyz[2]
    swirl = n.noise(75, 6, 0.62, warp=3.2)
    flecks = n.noise(330, 4, 0.7, warp=1.5)
    t = n.add(n.mul(swirl, 0.72), n.mul(flecks, 0.42), -0.06)
    col = n.palette(t, [(0.22, (.040, .0060, .0022)), (0.45, (.130, .0200, .0050)), (0.62, (.225, .0400, .0080)), (0.85, (.36, .092, .018))])
    cu, cv, lean, hw, hh = panel
    a = math.radians(lean)
    p, q = n.m("SUBTRACT", y, cu * MM), n.m("SUBTRACT", z, cv * MM)
    along = n.add(n.mul(q, math.cos(a)), n.mul(p, math.sin(a)))
    across = n.m("SUBTRACT", n.mul(p, math.cos(a)), n.mul(q, math.sin(a)))
    nx = n.m("ABSOLUTE", n.split(n.geo.outputs["Normal"])[0])
    # the patch narrows a little toward the bottom
    half = n.add(hw * MM, n.mul(along, 0.045))
    inx = n.m("SUBTRACT", half, n.m("ABSOLUTE", across))
    iny = n.m("SUBTRACT", hh * MM, n.m("ABSOLUTE", along))
    inside = n.m("MINIMUM", inx, iny)
    on = n.mul(n.ramp(inside, 0.0, 0.0006), n.ramp(nx, 0.50, 0.62))
    border = n.mul(n.ramp(n.m("ABSOLUTE", n.m("SUBTRACT", inside, 0.0001)), 0.0007, 0.0002), n.ramp(nx, 0.50, 0.62))
    P = 0.00165
    tri = lambda s: n.mul(n.m("ABSOLUTE", n.m("SUBTRACT", n.m("FRACT", n.m("DIVIDE", n.add(s, 1.0), P)), 0.5)), 2.0)
    d1, d2 = tri(n.add(n.mul(along, 0.52), across)), tri(n.m("SUBTRACT", n.mul(along, 0.52), across))
    diamonds = n.m("MINIMUM", d1, d2)
    cut = n.mul(on, n.ramp(diamonds, 0.42, 0.05))
    col = n.mix(n.mul(cut, 0.75), col, (.028, .008, .004))
    col = n.mix(n.mul(border, 0.5), col, (.040, .010, .004))
    crease = n.ramp(n.ao(0.012, 12), 0.85, 0.40)
    col = n.mix(n.mul(crease, 0.6), col, (.020, .008, .005))
    e = n.mul(n.edge(0.0016, 0.012, 0.13), n.ramp(n.noise(90, 5, 0.7), 0.44, 0.62))
    col = n.mix(n.mul(e, 0.45), col, (.40, .13, .045))
    scr = n.scratches(260, 41, 0.007, 0.52)
    col = n.mix(n.mul(scr, 0.22), col, (.42, .17, .075))
    rg = n.add(0.22, n.mul(n.ramp(n.noise(46, 6, 0.7, warp=1.2), 0.36, 0.68), 0.15), n.mul(on, 0.09), n.mul(cut, 0.25), n.mul(crease, 0.25), n.mul(scr, 0.15))
    nm = n.bevel(0.0007, 8)
    nm = n.bump(n.noise(24, 2), 0.0003, nm, 0.5)
    depth = n.m("SUBTRACT", n.add(n.inv(on), n.mul(on, diamonds)), border)
    nm = n.bump(depth, 0.00036, nm)
    nm = n.bump(n.inv(scr), 0.00003, nm)
    return col, rg, 0.0, nm


def _plastic(n, base, light, rough, metal=0.0, worn=None, pattern=None, stamped=False):
    """Moulded plastic (or paint over aluminium when worn is a metal colour)."""
    crease = n.ramp(n.ao(0.010, 12), 0.80, 0.40)
    e = n.edge(0.0012, 0.008, 0.09)
    patchy = n.ramp(n.noise(85, 5, 0.68), 0.40, 0.62)
    scr = n.scratches(300, 61, 0.008, 0.56)
    deep = n.scratches(150, 67, 0.005, 0.60)
    smudge = n.ramp(n.noise(42, 6, 0.7, warp=1.2), 0.36, 0.68)
    blotch = n.noise(19, 5, 0.6, warp=0.5)
    eng = _stamped(n)[0] if stamped else 0.0
    col = n.mix(n.ramp(blotch, 0.3, 0.7), tuple(c * 0.86 for c in base), tuple(c * 1.15 for c in base))
    polish = n.mul(e, patchy)
    col = n.mix(n.mul(polish, 0.75 if worn is None else 0.4), col, light)
    bare = 0.0
    if worn:
        bare = n.m("MAXIMUM", n.mul(e, n.ramp(n.noise(120, 5, 0.7), 0.50, 0.62), n.ramp(n.noise(500, 3), 0.34, 0.58)), n.mul(deep, 0.8), clamp=True)
        col = n.mix(bare, col, worn)
    col = n.mix(n.mul(scr, 0.30), col, light)
    if not worn:
        col = n.mix(n.mul(deep, 0.35), col, light)
    dust = n.mul(crease, n.ramp(n.noise(120, 5, 0.7), 0.30, 0.66))
    col = n.mix(n.mul(dust, 0.55), col, (.040, .034, .027))
    col = n.mix(n.mul(crease, 0.35), col, (.010, .009, .008))
    if stamped:
        col = n.mix(n.mul(eng, 0.7), col, (.010, .009, .008))
    rg = n.add(rough - 0.05, n.mul(smudge, 0.12), n.mul(dust, 0.20))
    rg = n.m("SUBTRACT", rg, n.mul(polish, 0.13), clamp=True)
    mt = n.add(metal, n.mul(bare, 1.0 - metal)) if worn else metal
    nm = n.bevel(0.0005, 8)
    if pattern == "checkered":
        y, z = n.xyz[1], n.xyz[2]
        P = 0.0016
        tri = lambda s: n.mul(n.m("ABSOLUTE", n.m("SUBTRACT", n.m("FRACT", n.m("DIVIDE", n.add(s, 1.0), P)), 0.5)), 2.0)
        d = n.m("MINIMUM", tri(n.add(n.mul(z, 0.55), n.mul(y, 0.85))), tri(n.m("SUBTRACT", n.mul(z, 0.62), n.mul(y, 0.78))))
        flat = n.m("ABSOLUTE", n.split(n.geo.outputs["Normal"])[0])
        h = n.mix(n.ramp(flat, 0.4, 0.6), (1.0, 1.0, 1.0), n.grey(d))
        col = n.mix(n.mul(n.ramp(d, 0.40, 0.05), 0.6), col, (.008, .007, .006))
        nm = n.bump(h, 0.00034, nm)
    elif pattern == "stippled":
        c = n.cells(620)["Distance"]
        c2 = n.cells(1150, loc=(.2, .7, .1))["Distance"]
        h = n.add(n.ramp(c, 0.55, 0.10, 0.0, 0.8), n.ramp(c2, 0.6, 0.1, 0.0, 0.3))
        col = n.mix(n.mul(n.ramp(h, 0.45, 0.05), 0.5), col, (.008, .007, .006))
        nm = n.bump(h, 0.00030, nm)
    else:
        nm = n.bump(n.noise(1500 if not worn else 1100, 2, 0.6), 0.00007 if not worn else 0.00003, nm)
        nm = n.bump(n.noise(60, 3), 0.00014, nm, 0.5)
    nm = n.bump(n.inv(n.m("MAXIMUM", scr, deep)), 0.00005, nm)
    if stamped:
        nm = n.bump(n.inv(eng), 0.00028, nm)
    return col, rg, mt, nm


GRIP_PANEL = [-60, -84, 12.5, 14.5, 32]


def build(name):
    """The material called name, ready for gunkit's bake (nodes E_col, E_orm, E_nrm, Out, BakeTo)."""
    if name not in NAMES:
        raise KeyError(f"no material called {name}")
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = Nodes(m)
    if name == "black":
        s = _steel(n, (.036, .0375, .041), (.43, .42, .405), .40, 0.72, 1.0, 0.5, 0.8, stamped=True)
    elif name == "gunmetal":
        s = _steel(n, (.070, .083, .098), (.46, .46, .455), .43, 0.80, 1.0, 0.6, 0.9)
    elif name == "bare":
        s = _steel(n, (.40, .395, .385), (.62, .61, .60), .30, 1.0, 0.8, 0.8, 0.5, rust=0.3)
    elif name == "brushed":
        s = _steel(n, (.17, .17, .172), (.52, .51, .50), .36, 1.0, 1.0, 0.7, 0.5)
    elif name == "anodized":
        s = _steel(n, (.024, .0245, .027), (.47, .47, .475), .47, 0.35, 0.60, 0.35, 1.2, rust=0.0, stamped=True)
    elif name == "aluminium":
        s = _steel(n, (.115, .118, .122), (.52, .52, .52), .46, 0.70, 0.9, 0.6, 1.2, rust=0.0)
    elif name == "brass":
        s = _steel(n, (.60, .385, .13), (.80, .60, .30), .27, 1.0, 0.4, 0.5, 0.3, rust=0.1)
    elif name == "copper":
        s = _steel(n, (.56, .245, .12), (.80, .45, .28), .28, 1.0, 0.4, 0.5, 0.3, rust=0.1)
    elif name == "laminate":
        s = _laminate(n)
    elif name == "bakelite":
        s = _bakelite(n, GRIP_PANEL)
    elif name == "redwood":
        s = _laminate(n, (.62, .40, .36))
    elif name == "darkwood":
        s = _laminate(n, (.42, .30, .30))
    elif name == "phosphate":
        s = _steel(n, (.058, .060, .061), (.44, .435, .425), .54, 0.60, 0.85, 0.5, 1.6, stamped=True, rust=0.35)
    elif name == "polymer":
        s = _plastic(n, (.0175, .0175, .0185), (.060, .060, .062), .52, stamped=True)
    elif name == "polymer_tan":
        s = _plastic(n, (.270, .188, .108), (.40, .30, .19), .55, stamped=True)
    elif name == "tan_metal":
        s = _plastic(n, (.245, .170, .096), (.36, .27, .17), .46, 0.25, worn=(.50, .49, .47), stamped=True)
    elif name == "checkered":
        s = _plastic(n, (.0165, .0165, .0175), (.050, .050, .052), .55, pattern="checkered")
    elif name == "checkered_tan":
        s = _plastic(n, (.250, .172, .098), (.36, .27, .17), .58, pattern="checkered")
    elif name == "stippled":
        s = _plastic(n, (.0165, .0165, .0175), (.048, .048, .050), .60, pattern="stippled")
    elif name == "shell_red":
        s = _plastic(n, (.34, .018, .012), (.50, .08, .06), .40)
    elif name in ("dot_white", "dot_red"):
        s = ((.72, .72, .66) if name == "dot_white" else (.60, .018, .012), .45, 0.0, n.bevel(.0002, 4))
    elif name == "glass":
        s = ((.02, .03, .05), .05, 0.0, n.bevel(.0002, 4))
    elif name == "rubber":
        s = ((.016, .016, .017), n.add(.70, n.mul(n.noise(60, 4), .15)), 0.0, n.bump(n.noise(1100, 2), .00006, n.bevel(.0005, 8)))
    else:
        s = ((.004, .004, .004), .85, 0.0, n.bevel(.0004, 4))
    col, rg, mt, nm = s
    orm = n.node("ShaderNodeCombineColor")
    n.put(orm.inputs[0], n.ao(0.028, 14)); n.put(orm.inputs[1], rg); n.put(orm.inputs[2], mt)
    n.put(n.node("ShaderNodeEmission", name="E_col").inputs[0], col)
    n.put(n.node("ShaderNodeEmission", name="E_orm").inputs[0], orm.outputs[0])
    bs = n.node("ShaderNodeBsdfPrincipled", name="E_nrm")
    n.put(bs.inputs["Base Color"], col); n.put(bs.inputs["Roughness"], rg); n.put(bs.inputs["Metallic"], mt); n.put(bs.inputs["Normal"], nm)
    out = n.node("ShaderNodeOutputMaterial", name="Out")
    n.nt.links.new(bs.outputs[0], out.inputs[0])
    n.node("ShaderNodeTexImage", name="BakeTo")
    return m
