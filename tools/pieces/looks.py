"""
What the street objects are made of: painted steel, moulded plastic, reflective tape, rubber, cast iron,
galvanized steel, pine, concrete... Same idea as tools/guns/realmat.py, but at the size of things in a street:
sizes in meters, x = right, y = away from you, z = up, ground at z = 0.
Each look is a function that returns color, roughness, metal and relief; look() wires it up for baking.
"""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "guns"))
import bpy
import realmat

STEEL = (.40, .39, .375)
RUST_DARK, RUST = (.055, .020, .010), (.215, .078, .026)
DIRT = (.105, .082, .060)
GROUND = 0.0           # how far below 0 the ground is, for things whose middle is at 0


def look(name, fn, *a, ao=0.10, **k):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = realmat.Nodes(m)
    col, rg, mt, nm = fn(n, *a, **k)
    orm = n.node("ShaderNodeCombineColor")
    n.put(orm.inputs[0], n.ao(ao, 12)); n.put(orm.inputs[1], n.m("MINIMUM", n.m("MAXIMUM", rg, 0.08), 1.0)); n.put(orm.inputs[2], mt)
    n.put(n.node("ShaderNodeEmission", name="E_col").inputs[0], col)
    n.put(n.node("ShaderNodeEmission", name="E_orm").inputs[0], orm.outputs[0])
    bs = n.node("ShaderNodeBsdfPrincipled", name="E_nrm")
    for key, v in (("Base Color", col), ("Roughness", rg), ("Metallic", mt), ("Normal", nm)):
        n.put(bs.inputs[key], v)
    n.nt.links.new(bs.outputs[0], n.node("ShaderNodeOutputMaterial", name="Out").inputs[0])
    n.node("ShaderNodeTexImage", name="BakeTo")
    return m


# ------------------------------------------------------------------ helpers
def tones(n, c, freq=5, lo=.82, hi=1.15):
    b = n.noise(freq, 6, 0.6, warp=0.5)
    return n.mix(n.ramp(b, .30, .70), tuple(x * lo for x in c), tuple(min(1, x * hi) for x in c)), b


def corner(n, r, lo=.004, hi=.07):
    """1 on outside corners."""
    d = n.node("ShaderNodeVectorMath", operation="DOT_PRODUCT")
    n.put(d.inputs[0], n.bevel(r, 6)); n.put(d.inputs[1], n.geo.outputs["Normal"])
    return n.mul(n.ramp(n.inv(d.outputs["Value"]), lo, hi), n.ramp(n.ao(r * 5, 6), .70, .94))


def filth(n, col, rg, amount=1.0, foot=.16, crease=.05):
    """Dirt splashed up from the street, dust lying on top, and black in the corners."""
    up = n.split(n.geo.outputs["Normal"])[2]
    z = n.add(n.xyz[2], GROUND)
    patchy = n.ramp(n.noise(11, 6, .68), .32, .66)
    splash = n.mul(n.ramp(n.add(z, n.mul(n.m("SUBTRACT", n.noise(17, 5, .7), .5), foot * 1.3)), foot, foot * .05), .75 * amount)
    specks = n.mul(n.ramp(n.noise(170, 3, .6), .60, .70), n.ramp(z, foot * 2.4, 0.0), .7 * amount)
    dust = n.mul(n.ramp(up, .55, .95), patchy, .42 * amount)
    dark = n.mul(n.ramp(n.ao(crease, 12), .84, .36), n.ramp(n.noise(26, 5, .7), .22, .62), .85 * amount)
    col = n.mix(dust, col, (.27, .235, .19))
    col = n.mix(n.m("MAXIMUM", splash, specks, clamp=True), col, DIRT)
    col = n.mix(n.m("MINIMUM", dark, 1.0), col, (.020, .017, .014))
    all_ = n.m("MAXIMUM", n.m("MAXIMUM", splash, dust), dark, clamp=True)
    return col, n.add(rg, n.mul(n.m("SUBTRACT", .92, rg), all_)), all_


def rusty(n):
    a = n.noise(60, 6, .75)
    return n.palette(a, [(.30, RUST_DARK), (.48, (.125, .045, .017)), (.62, RUST), (.80, (.33, .15, .060))])


# ------------------------------------------------------------------ looks
def painted(n, c, gloss=.38, wear=1.0, rust=.6, under=None, dirt=1.0, foot=.16, orange_peel=1.0, faded=.35, size=1.0):
    """Paint on steel or iron: sun-faded, chipped on the corners, rust creeping out of every chip and running down."""
    col, b = tones(n, c, 4 / size)
    grey = sum(c) / 3
    col = n.mix(n.mul(n.ramp(n.noise(2.2 / size, 5, .6), .35, .70), faded), col, tuple(min(1, x * .72 + grey * .22 + .055) for x in c))
    e = corner(n, .004 * size)
    fine = n.noise(95 / size, 5, .7)
    chips = n.mul(e, n.ramp(n.noise(30 / size, 6, .72), .60 - .16 * wear, .66 - .14 * wear))
    pits = n.ramp(n.add(n.noise(13 / size, 7, .74), n.mul(n.m("SUBTRACT", fine, .5), .12)), .715 - .05 * wear, .735 - .05 * wear)
    chip = n.m("MAXIMUM", chips, pits, clamp=True)
    halo = n.m("MAXIMUM", n.mul(e, n.ramp(n.noise(30 / size, 6, .72), .50 - .16 * wear, .62 - .14 * wear)),
               n.ramp(n.noise(13 / size, 7, .74), .655 - .05 * wear, .72 - .05 * wear), clamp=True)
    # water carries the rust down from there
    run = n.mul(n.ramp(n.noise(42 / size, 5, .65, scale=(1, 1, .055)), .56, .76), n.ramp(n.noise(6 / size, 4, .6), .44, .64))
    scr = n.mul(n.scratches(48 / size, 5, .005, .54), .8 * wear)
    r_ = rusty(n)
    col = n.mix(n.mul(run, rust * .75), col, n.mix(.5, col, (.20, .075, .028)))
    col = n.mix(n.mul(halo, rust * .6), col, (.15, .055, .022))
    if under:
        col = n.mix(n.mul(halo, .75), col, under)
    col = n.mix(n.mul(scr, .45), col, tuple(min(1, x * .5 + .22) for x in c))
    bare = n.mix(n.ramp(n.noise(48, 4), .62 - rust * .35, .72 - rust * .35), STEEL, r_)
    col = n.mix(chip, col, bare)
    metal = n.mul(chip, .55 * (1 - rust * .8))
    rg = n.add(gloss, n.mul(n.m("SUBTRACT", b, .5), .30), n.mul(halo, .22), n.mul(chip, .28), n.mul(run, .12))
    col, rg, d = filth(n, col, rg, dirt, foot)
    nm = n.bevel(.0022 * size, 6)
    nm = n.bump(n.noise(210, 2), .00022 * orange_peel, nm)
    nm = n.bump(n.noise(7, 4), .0035, nm, .35)
    nm = n.bump(n.inv(n.add(n.mul(chip, .8), n.mul(chip, fine, .7))), .0011, nm)
    return col, rg, n.mul(metal, n.inv(d)), nm


def cast_paint(n, c, **k):
    """The same on rough sand-cast iron, many coats thick."""
    col, rg, mt, nm = painted(n, c, orange_peel=0.0, **k)
    nm = n.bump(n.noise(150, 4, .62), .0011, nm)
    nm = n.bump(n.noise(34, 4, .6), .0022, nm, .6)
    return col, rg, mt, nm


def iron(n, polish=.6, base=(.075, .062, .053), dirt=.7):
    """Bare cast iron in a street: brown all over, polished bright where wheels and shoes go."""
    col, b = tones(n, base, 9, .7, 1.4)
    col = n.mix(n.ramp(n.noise(24, 6, .7), .40, .68), col, rusty(n))
    up = n.split(n.geo.outputs["Normal"])[2]
    top = n.mul(n.ramp(up, .80, .98), n.ramp(n.ao(.012, 10), .62, .93), n.ramp(n.noise(6, 5, .6), .24, .62), polish)
    top = n.m("MAXIMUM", top, n.mul(corner(n, .0025), polish), clamp=True)
    col = n.mix(top, col, (.33, .305, .28))
    rg = n.add(.80, n.mul(top, -.42), n.mul(n.m("SUBTRACT", b, .5), .15))
    dark = n.mul(n.ramp(n.ao(.03, 12), .82, .30), dirt)
    col = n.mix(dark, col, (.040, .033, .027))
    nm = n.bevel(.0015, 6)
    nm = n.bump(n.noise(260, 4, .65), .0009, nm)
    nm = n.bump(n.noise(60, 3), .0012, nm, .5)
    return col, n.add(rg, n.mul(dark, .2)), n.mul(n.inv(dark), n.add(.35, n.mul(top, .6))), nm


def plastic(n, c, old=None, gloss=.46, dirt=1.0, foot=.16, scuffs=1.0, grain=1.0):
    """Moulded polyethylene: chalky from the sun, scraped pale, tire-black and dirt rubbed in."""
    grey = sum(c) / 3
    old = old or tuple(min(1, x * .80 + grey * .12 + .06) for x in c)
    col, b = tones(n, c, 3.5, .88, 1.08)
    col = n.mix(n.ramp(n.noise(3, 5, .6), .32, .72), col, old)
    e = corner(n, .006)
    rub = n.mul(e, n.ramp(n.noise(38, 5, .7), .40, .62), scuffs)
    col = n.mix(n.mul(rub, .6), col, tuple(min(1, x * .55 + .33) for x in c))
    s1 = n.mul(n.scratches(34, 3, .0045, .52), .7 * scuffs)
    s2 = n.mul(n.scratches(21, 8, .0045, .57), .6 * scuffs)
    col = n.mix(n.mul(s1, .55), col, tuple(min(1, x * .6 + .28) for x in c))
    black = n.mul(n.ramp(n.noise(10, 6, .72, warp=.5), .61, .74), .50 * scuffs)
    col = n.mix(n.m("MAXIMUM", black, n.mul(s2, .7), clamp=True), col, (.045, .038, .034))
    stain = n.mul(n.ramp(n.noise(30, 5, .65, scale=(1, 1, .06)), .52, .74), .38 * dirt)
    col = n.mix(stain, col, tuple(x * .45 + .02 for x in c))
    rg = n.add(gloss, n.mul(n.ramp(n.noise(3, 5, .6), .32, .72), .16), n.mul(black, .15), n.mul(rub, .10))
    col, rg, d = filth(n, col, rg, dirt, foot)
    nm = n.bevel(.004, 6)
    nm = n.bump(n.noise(420, 2), .00022 * grain, nm)
    nm = n.bump(n.noise(9, 3), .0030, nm, .5)
    nm = n.bump(n.inv(n.m("MAXIMUM", s1, s2)), .0005, nm)
    return col, rg, 0.0, nm


def tape(n, c, dirt=.8, foot=.10, cell=.0032):
    """High-intensity reflective sheeting: sealed honeycomb cells, crinkled, scuffed, edges gone grey."""
    col, b = tones(n, c, 6, .90, 1.05)
    cells = n.cells(1 / cell, "DISTANCE_TO_EDGE")["Distance"]
    line = n.ramp(cells, .10, .03)
    col = n.mix(n.mul(line, .30), col, tuple(x * .55 for x in c))
    s = n.mul(n.scratches(40, 12, .0045, .54), .7)
    col = n.mix(n.mul(s, .55), col, (.17, .15, .13))
    worn = n.ramp(n.noise(18, 7, .74), .63, .67)
    col = n.mix(n.mul(worn, .85), col, tuple(x * .42 + .05 for x in c))
    stain = n.mul(n.ramp(n.noise(30, 5, .65, scale=(1, 1, .06)), .50, .74), .40 * dirt)
    col = n.mix(stain, col, tuple(x * .40 + .015 for x in c))
    rg = n.add(.24, n.mul(b, .12), n.mul(worn, .4), n.mul(s, .25))
    col, rg, d = filth(n, col, rg, dirt, foot)
    nm = n.bevel(.001, 6)
    nm = n.bump(n.noise(24, 4, .6), .0010, nm, .5)
    nm = n.bump(n.inv(n.m("MAXIMUM", line, worn)), .00012, nm)
    return col, rg, 0.0, nm


def rubber(n, c=(.022, .021, .021), dirt=1.0, foot=.10, rough=.78):
    col, b = tones(n, c, 8, .8, 1.5)
    grey = n.ramp(n.noise(5, 6, .66), .36, .70)
    col = n.mix(n.mul(grey, .55), col, (.082, .076, .070))
    e = corner(n, .003)
    col = n.mix(n.mul(e, n.ramp(n.noise(50, 5, .7), .4, .62), .6), col, (.13, .12, .11))
    s = n.mul(n.scratches(44, 4, .006, .54), .7)
    col = n.mix(n.mul(s, .5), col, (.14, .13, .12))
    col, rg, d = filth(n, col, n.add(rough, n.mul(grey, .1)), dirt, foot)
    nm = n.bevel(.002, 6)
    nm = n.bump(n.noise(300, 3, .6), .0005, nm)
    # hairline weather cracks
    ck = n.ramp(n.cells(55, "DISTANCE_TO_EDGE")["Distance"], .035, .0)
    nm = n.bump(n.inv(n.mul(ck, n.ramp(n.noise(9, 4), .5, .62))), .0005, nm)
    return col, rg, 0.0, nm


def galvanized(n, c=(.42, .43, .44), rust=.35, dirt=.7, foot=.25):
    """Hot-dip zinc: grey flakes, white bloom, a little rust at the edges."""
    cc = n.node("ShaderNodeSeparateColor")
    n.put(cc.inputs[0], n.cells(62)["Color"])
    flake = cc.outputs[0]
    col = n.mix(flake, tuple(x * .80 for x in c), tuple(x * 1.14 for x in c))
    bloom = n.ramp(n.noise(5, 6, .68), .42, .72)
    col = n.mix(n.mul(bloom, .5), col, (.52, .52, .51))
    r_ = n.mul(n.m("MAXIMUM", n.mul(corner(n, .003), n.ramp(n.noise(26, 6, .7), .52, .62)),
                   n.mul(n.ramp(n.noise(32, 5, .65, scale=(1, 1, .05)), .60, .78), n.ramp(n.noise(4, 4), .5, .66)), clamp=True), rust)
    col = n.mix(r_, col, rusty(n))
    rg = n.add(.42, n.mul(flake, .10), n.mul(bloom, .22), n.mul(r_, .3))
    col, rg, d = filth(n, col, rg, dirt, foot)
    nm = n.bevel(.002, 6)
    nm = n.bump(n.noise(120, 3), .0004, nm)
    return col, rg, n.mul(.85, n.inv(n.m("MAXIMUM", d, r_, clamp=True)), n.inv(n.mul(bloom, .4))), nm


def aluminium(n, c=(.60, .605, .61), dirt=.35, foot=.05, brushed=1.0, scratches=1.0, rough=.34):
    col, b = tones(n, c, 6, .90, 1.06)
    br = n.noise(240, 3, .6, scale=(.03, .03, 1))
    col = n.mix(n.mul(br, .20 * brushed), col, tuple(x * .72 for x in c))
    s = n.mul(n.m("MAXIMUM", n.scratches(18, 3, .008, .44), n.scratches(38, 9, .008, .48)), scratches)
    col = n.mix(n.mul(s, .5), col, (.80, .80, .80))
    e = corner(n, .003)
    rg = n.add(rough, n.mul(n.m("SUBTRACT", b, .5), .30), n.mul(br, .10 * brushed), n.mul(s, -.08))
    col, rg, d = filth(n, col, rg, dirt, foot)
    nm = n.bevel(.002, 6)
    nm = n.bump(br, .00008 * brushed, nm)
    nm = n.bump(n.noise(8, 4), .0022, nm, .5)
    nm = n.bump(n.inv(s), .00025, nm)
    return col, rg, n.mul(.96, n.inv(d)), nm


def concrete(n, c=(.36, .345, .32), pores=1.0, cracks=.6, stains=1.0, foot=.30, coarse=0.0):
    """Cast concrete: cloudy, pin-holed, cracked, rain-stained. coarse = the open grain of a cinder block."""
    col, b = tones(n, c, 2.6, .80, 1.16)
    col = n.mix(n.mul(n.noise(120, 5, .7), .35), col, tuple(x * .72 for x in c))
    sand = n.cells(430)
    sc = n.node("ShaderNodeSeparateColor"); n.put(sc.inputs[0], sand["Color"])
    col = n.mix(n.mul(n.m("GREATER_THAN", sc.outputs[0], .80), .45), col, (.16, .15, .14))
    col = n.mix(n.mul(n.m("LESS_THAN", sc.outputs[0], .12), .40), col, (.58, .55, .50))
    h = n.cells(46, loc=(.1, .3, .2))
    hc = n.node("ShaderNodeSeparateColor"); n.put(hc.inputs[0], h["Color"])
    hole = n.mul(n.ramp(h["Distance"], n.mul(hc.outputs[1], .26), n.mul(hc.outputs[1], .16)), n.m("GREATER_THAN", hc.outputs[0], .62), pores)
    grit = n.ramp(n.noise(330, 3, .55), .50, .36)
    col = n.mix(n.mul(hole, .75), col, (.055, .050, .045))
    warped = n.vec(n.add(n.xyz[0], n.mul(n.noise(7, 5, .7), .16)), n.add(n.xyz[1], n.mul(n.noise(7, 5, .7, loc=(3, 1, 2)), .16)), n.add(n.xyz[2], n.mul(n.noise(7, 5, .7, loc=(5, 2, 7)), .16)))
    v = n.node("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE"); n.put(v.inputs["Vector"], warped); v.inputs["Scale"].default_value = 1.7
    crack = n.mul(n.ramp(v.outputs["Distance"], .010, .002), n.ramp(n.noise(1.9, 3, .5), .50, .60), cracks)
    col = n.mix(n.mul(crack, .85), col, (.040, .035, .030))
    run = n.mul(n.ramp(n.noise(17, 6, .65, scale=(1, 1, .045)), .46, .74), n.ramp(n.noise(2.6, 4), .36, .62), .60 * stains)
    col = n.mix(run, col, (.105, .098, .088))
    e = n.mul(corner(n, .010), n.ramp(n.noise(28, 6, .7), .46, .58))
    col = n.mix(n.mul(e, .6), col, tuple(min(1, x * 1.35) for x in c))
    rg = n.add(.88, n.mul(b, .06))
    col, rg, d = filth(n, col, rg, .8 * stains, foot, .10)
    nm = n.bevel(.006, 6)
    nm = n.bump(n.noise(110, 5, .7), .0018, nm)
    nm = n.bump(n.inv(n.m("MAXIMUM", hole, n.m("MAXIMUM", crack, n.mul(e, .7)))), .004, nm)
    if coarse:
        nm = n.bump(n.inv(grit), .0030 * coarse, nm)
        col = n.mix(n.mul(grit, n.ramp(n.noise(60, 4, .6), .3, .7), .55 * coarse), col, (.13, .123, .113))
    return col, rg, 0.0, nm


def wood(n, along="y", light=(.40, .275, .165), dark=(.17, .098, .050), grey=.55, dirt=.8, foot=.05):
    """Rough-sawn pine left outside. Every board has its own grain. along: which way the boards run."""
    i = "xyz".index(along)
    rnd = n.geo.outputs["Random Per Island"]
    p = [n.add(n.xyz[k], n.mul(rnd, (3.7, 9.1, 5.3)[k])) for k in range(3)]
    q = list(p)
    q[i] = n.mul(p[i], .055)
    src = n.vec(*q)
    j, k = [a for a in range(3) if a != i]
    warp = n.mul(n.m("SUBTRACT", n.noise(3.0, 3, .5, src=n.vec(*[n.mul(p[a], .5) if a == i else p[a] for a in range(3)])), .5), .05)
    # year rings: circles round a heart that lies somewhere below the board
    ry = n.add(p[j], warp, n.mul(n.m("SUBTRACT", rnd, .5), .16))
    rz = n.add(p[k], .05, n.mul(warp, .8))
    ring = n.m("SQRT", n.add(n.mul(n.m("SUBTRACT", n.m("FRACT", ry), .5), n.m("SUBTRACT", n.m("FRACT", ry), .5)), n.mul(rz, rz)))
    band = n.m("FRACT", n.mul(ring, 105.0))
    late = n.mul(n.ramp(band, .35, .92), n.ramp(band, 1.0, .95))
    fibre = n.noise(300, 5, .68, src=src)
    col = n.mix(n.ramp(n.add(n.mul(late, .55), n.mul(fibre, .65)), .30, .95), light, dark)
    col = n.mix(n.mul(rnd, .45), col, tuple(x * .55 for x in light))
    silver = n.mul(n.ramp(n.noise(4, 5, .65), .28, .66), grey)
    col = n.mix(silver, col, n.mix(fibre, (.12, .108, .092), (.36, .335, .30)))
    # knots
    kn = n.node("ShaderNodeTexVoronoi"); kv = [n.mul(p[a], .45) if a == i else p[a] for a in range(3)]
    n.put(kn.inputs["Vector"], n.vec(*kv)); kn.inputs["Scale"].default_value = 5.2
    kc = n.node("ShaderNodeSeparateColor"); n.put(kc.inputs[0], kn.outputs["Color"])
    knot = n.mul(n.ramp(kn.outputs["Distance"], .10, .055), n.m("GREATER_THAN", kc.outputs[0], .60))
    col = n.mix(n.mul(knot, .85), col, (.060, .030, .015))
    split = n.mul(n.ramp(n.noise(75, 3, .6, src=src), .66, .70), n.ramp(n.noise(5, 3), .46, .60))
    col = n.mix(n.mul(split, .9), col, (.026, .020, .015))
    e = n.mul(corner(n, .005), n.ramp(n.noise(34, 5, .7), .42, .60))
    col = n.mix(n.mul(e, .55), col, tuple(min(1, x * 1.25) for x in light))
    col, rg, d = filth(n, col, n.add(.80, n.mul(fibre, .1)), dirt, foot, .04)
    nm = n.bevel(.003, 6)
    nm = n.bump(fibre, .0011, nm)
    nm = n.bump(late, .0006, nm)
    nm = n.bump(n.inv(n.m("MAXIMUM", split, n.mul(knot, .3))), .003, nm)
    return col, rg, 0.0, nm


def film(n, c=(.012, .012, .013)):
    """Thin black garbage bag, stretched tight here and crumpled there."""
    col, b = tones(n, c, 6, .8, 1.5)
    r1 = n.m("ABSOLUTE", n.m("SUBTRACT", n.noise(11, 5, .60, warp=1.4, scale=(1, 1, .42)), .5))
    r2 = n.m("ABSOLUTE", n.m("SUBTRACT", n.noise(31, 5, .62, warp=.9, scale=(1, 1, .5), loc=(4, 2, 9)), .5))
    ridge = n.add(n.mul(n.ramp(r1, .10, 0.0), 1.0), n.mul(n.ramp(r2, .09, 0.0), .45))
    dust = n.mul(n.ramp(n.split(n.geo.outputs["Normal"])[2], .3, .95), n.ramp(n.noise(9, 6, .7), .36, .70), .42)
    col = n.mix(dust, col, (.115, .102, .085))
    col, rg, d = filth(n, col, n.add(.24, n.mul(b, .12), n.mul(dust, .55)), .55, .07)
    nm = n.bevel(.002, 6)
    nm = n.bump(ridge, .012, nm, .9)
    return col, rg, 0.0, nm


def flat(n, c, rough=.6, metal=0.0, dirt=.5, foot=.10):
    col, b = tones(n, c, 14, .86, 1.12)
    col, rg, d = filth(n, col, n.add(rough, n.mul(n.m("SUBTRACT", b, .5), .2)), dirt, foot)
    return col, rg, n.mul(metal, n.inv(d)), n.bump(n.noise(300, 2), .0002, n.bevel(.0015, 6))


def scan(n, folder, name, meters, tint=(1, 1, 1), dirt=.4, foot=.1, rough=1.0, ext=".jpg", maps=("diff", "rough", "nor")):
    """A picture of a real surface laid over the object from all sides (Poly Haven, CC0)."""
    def tex(kind, data):
        t = n.node("ShaderNodeTexImage", projection="BOX")
        t.projection_blend = .15
        t.image = bpy.data.images.load(os.path.join(folder, name % kind), check_existing=True)
        if data:
            t.image.colorspace_settings.name = "Non-Color"
        n.put(t.inputs[0], n.mapped(scale=(1 / meters,) * 3))
        return t.outputs[0]
    d = tex(maps[0], False)
    col = n.mix(1.0, d, tint, "MULTIPLY")
    s = n.node("ShaderNodeSeparateColor"); n.put(s.inputs[0], tex(maps[1], True))
    g = n.node("ShaderNodeRGBToBW"); n.put(g.inputs[0], d)
    col, rg, _ = filth(n, col, n.mul(s.outputs[1], rough), dirt, foot)
    return col, rg, 0.0, n.bump(g.outputs[0], .004, n.bevel(.003, 6))
