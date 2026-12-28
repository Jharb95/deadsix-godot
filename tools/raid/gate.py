"""
The three garage doors of the home base (Unity version): a sectional door after a photo Muzz sent, a row of four windows on
top and rows of four raised panels below, in aluminium gray, with what you see of such a door from inside: hinges, rollers in
their tracks, the springs on their shaft, cables, handle and lock.
  python3 tools/raid/gate.py --out assets/raid      (needs: pip install bpy; then tools/unity/pack.py ... gate)
  python3 tools/raid/gate.py --draft /tmp/x         only a quick picture
Millimetres, x = right, u = away from you, v = up, as in props.py. The front (-u) is the side you see from inside. Parts:
  Panel    one section with four raised panels, its lower edge at v = 0. The door has four of them
  Window   the top section, also at v = 0. The panes themselves are made in Unity (GarageBuilder), four of PANE
  Handle, Seal   on the lowest section
  Shaft    turns around its own x axis when the door moves: the shaft, its springs and the drums
  Cables   hang from the drums; stretched along v to reach the lowest section
  Fixed    tracks and frame: what stays where it is
"""
import json, math, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from props import K, L, clean, look, rect, slab, turned, V        # also finds the kits
import bmesh, bpy

W, H, DEEP, ROWS = 1450, 530, 45, 5         # half as wide as, one section's height, how thick; GarageBuilder has the same
SIDE, BETWEEN, EDGE = 90, 75, 85            # metal around the panels
PW = (2 * W - 2 * SIDE - 3 * BETWEEN) / 4
XS = [-W + SIDE + i * (PW + BETWEEN) for i in range(4)]
TOP = H * ROWS
SHAFT_U, SHAFT_V = -78, 3085
TRACK_X, TRACK_U, HIGH = 1512, -26, 2935    # where the rollers run, and how high the track is where it lies flat
APART = {"Panel": 0, "Window": 1500, "Handle": -1500, "Seal": -3000, "Fixed": 5000, "Shaft": 7500, "Cables": 9000}      # metres / 1000: so they don't shade each other while baking


def looks():
    def coated(n, c, rough, dirt, brushed=.10, scratches=.03, metal=.55):
        col, rg, _, nm = L.aluminium(n, c, dirt=dirt, foot=0, brushed=brushed, scratches=scratches, rough=rough)
        return col, rg, metal, nm
    look("alu", coated, (.290, .300, .312), .40, .30, ao=.03)
    look("frame", coated, (.150, .156, .163), .45, .45, ao=.05)
    look("zinc", L.galvanized, (.36, .37, .38), rust=.18, dirt=.5, foot=0)
    look("steel", L.aluminium, (.50, .50, .50), rough=.32, foot=0)
    look("spring", L.flat, (.035, .034, .033), rough=.42, metal=.5, foot=0)
    look("black", L.flat, (.014, .014, .014), rough=.62, foot=0)


def holes(grow=0):
    return [rect(x - grow, x + PW + grow, EDGE - grow, H - EDGE + grow, 5) for x in XS]


def hinge(x, wide=62):
    """Over the joint above a section."""
    for lo, hi in ((H - 62, H - 7), (H + 7, H + 62)):
        K.plate(rect(x - wide / 2, x + wide / 2, lo, hi, 7), 2.6, "zinc", .8, x=-1.6, axis="u", res=1)
        for s in (-1, 1):
            K.lathe([(-2.5, 7), (-5.5, 6), (-6.5, 3), (-6.5, 0)], "steel", (x + s * wide * .27, 0, (lo + hi) / 2 + (6 if lo > H else -6)), "u", 10)
    K.cyl(x - wide / 2, x + wide / 2, 6.5, "zinc", (0, -8, H), "x", 1, 12)


def roller(s, v, base):
    """Out to the side, into the track."""
    if base:                                            # the others sit on the hinge below them
        K.plate(rect(s * W - s * 74 if s > 0 else -W + 4, W - 4 if s > 0 else -W + 74, v - 30, v + 30, 5), 2.6, "zinc", .8, x=-1.6, axis="u", res=1)
    K.cyl(min(s * (W - 60), s * TRACK_X), max(s * (W - 60), s * TRACK_X), 5.5, "steel", (0, TRACK_U, v), "x", 1, 10)
    K.cyl(min(s * (W - 62), s * (W - 14)), max(s * (W - 62), s * (W - 14)), 10, "zinc", (0, TRACK_U, v), "x", 1, 12)
    slab(min(s * (W - 60), s * (W - 16)), max(s * (W - 60), s * (W - 16)), TRACK_U, 0, v - 6, v + 6, "zinc", 1)
    K.cyl(TRACK_X - 8 if s > 0 else -TRACK_X - 8, TRACK_X + 8 if s > 0 else -TRACK_X + 8, 21, "black", (0, TRACK_U, v), "x", 3, 20)


def section(windows):
    K.plate(rect(-W, W, 0, H, 0), DEEP, "alu", 5, holes(), x=DEEP / 2, axis="u", res=2)
    if windows:
        for side in (0, 1):                             # the moulding that holds the panes, on both sides
            for x in XS:
                K.plate(rect(x - 16, x + PW + 16, EDGE - 16, H - EDGE + 16, 8), 9, "alu", 3.5, [rect(x + 12, x + PW - 12, EDGE + 12, H - EDGE - 12, 5)], x=DEEP + 1 if side else -1, axis="u", res=2)
                K.plate(rect(x + 9, x + PW - 9, EDGE + 9, H - EDGE - 9, 5), 5, "black", 1, [rect(x + 16, x + PW - 16, EDGE + 16, H - EDGE - 16, 4)], x=DEEP - 8 if side else 8, axis="u", res=1)
    else:
        slab(-W + 20, W - 20, DEEP / 2 - 9, DEEP / 2 + 9, 20, H - 20, "alu", 1)     # the bottom of the grooves
        for x in XS:                                    # the raised fields
            K.plate(rect(x + 15, x + PW - 15, EDGE + 15, H - EDGE - 15, 4), DEEP - 3, "alu", 11, x=DEEP / 2, axis="u", res=3)
    for s in (-1, 1):
        roller(s, H - 44 if windows else 40, windows)
    if not windows:
        for x in [(a + PW + BETWEEN / 2) for a in XS[:3]] + [-W + SIDE / 2 - 4, W - SIDE / 2 + 4]:
            hinge(x)


def sweep(path, profile, mat, x):
    """A profile [(x, away from the wall)] pulled along a path [(u, v)] that lies in one plane."""
    bm = bmesh.new()
    rings = []
    for i, p in enumerate(path):
        a, b = path[max(i - 1, 0)], path[min(i + 1, len(path) - 1)]
        d = V((b[0] - a[0], b[1] - a[1])).normalized()
        n = (-d[1], d[0])                               # to the left of the way: into the room, then down
        rings.append([bm.verts.new(K.P(x + q, p[0] + n[0] * w, p[1] + n[1] * w)) for q, w in profile])
    for a, b in zip(rings, rings[1:]):
        for i in range(len(a)):
            bm.faces.new((a[i - 1], a[i], b[i], b[i - 1]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1][::-1])
    return K._from_bm(bm, mat)


def fixed():
    # a frame around the door, on the wall
    for s in (-1, 1):
        slab(min(s * (W + 6), s * (W + 112)), max(s * (W + 6), s * (W + 112)), 4, 50, 0, TOP + 118, "frame", 4)
    slab(-W - 5, W + 5, 4, 50, TOP + 8, TOP + 118, "frame", 4)
    # the tracks: up, around the bend, and flat under the ceiling
    R = 300
    path = [(TRACK_U, v) for v in (45, 900, 1800, HIGH - R)]
    path += [(TRACK_U - R + R * math.cos(a), HIGH - R + R * math.sin(a)) for a in [math.pi / 2 * i / 10 for i in range(1, 11)]]
    path += [(TRACK_U - R - k, HIGH) for k in (900, 1700, 2450)]
    t = 2.2
    for s in (-1, 1):
        # open towards the door: a C around the rollers
        c = [(-10, 25), (12, 25), (12, -25), (-10, -25), (-10, -25 + t), (12 - t, -25 + t), (12 - t, 25 - t), (-10, 25 - t)]
        sweep(path, [(s * q, w) for q, w in c], "zinc", s * (TRACK_X + 2))
        for v in (260, 1080, 1900, 2560):               # brackets to the frame
            slab(min(s * (TRACK_X + 14), s * (TRACK_X + 17)), max(s * (TRACK_X + 14), s * (TRACK_X + 17)), TRACK_U - 20, 4, v - 28, v + 28, "zinc", .8)
            slab(min(s * (TRACK_X - 4), s * (TRACK_X + 48)), max(s * (TRACK_X - 4), s * (TRACK_X + 48)), 0, 4, v - 28, v + 28, "zinc", .8)
            K.lathe([(0, 7), (-5, 6), (-6, 0)], "steel", (s * (TRACK_X + 33), 0, v), "u", 10)
        for u in (-1500, -2680):                        # hangers from the ceiling
            slab(min(s * (TRACK_X + 14), s * (TRACK_X + 17)), max(s * (TRACK_X + 14), s * (TRACK_X + 17)), u - 18, u + 18, HIGH - 26, 3300, "zinc", .8)
            slab(min(s * (TRACK_X + 14), s * (TRACK_X + 50)), max(s * (TRACK_X + 14), s * (TRACK_X + 50)), u - 18, u + 18, 3296, 3300, "zinc", .8)
    sv, su = SHAFT_V, SHAFT_U                           # what holds the shaft
    for x, wide in ((0, 60), (-W - 40, 5), (W + 40, 5)):
        slab(x - (4 if wide == 60 else 2.5), x + (4 if wide == 60 else 2.5), su - 40, 50, sv - 45, sv + 45, "zinc", 1)
        slab(x - 40, x + 40, 44, 50, sv - 120, sv + 70, "zinc", 1)


def shaft():
    """With its two springs, and a drum at each end."""
    sv, su = SHAFT_V, SHAFT_U
    K.cyl(-W - 70, W + 70, 12.7, "steel", (0, su, sv), "x", 1, 16)
    for s in (-1, 1):
        turns, start, step = 58, 45, 12.5
        pts = [(s * (start + step * i / 8), su + 30 * math.cos(math.tau * i / 8), sv + 30 * math.sin(math.tau * i / 8)) for i in range(turns * 8)]
        K.rod(pts, 5.4, "spring", res=1, smooth=False)
        for at in (start - 25, start + turns * step - 5):
            K.cyl(min(s * at, s * (at + 32)), max(s * at, s * (at + 32)), 27, "zinc", (0, su, sv), "x", 3, 20)
        d = s * (W - 22)
        K.cyl(d - 26, d + 26, 50, "steel", (0, su, sv), "x", 3, 28)
        for e in (-26, 26):
            K.cyl(d + e - 3, d + e + 3, 58, "steel", (0, su, sv), "x", 1.5, 28)


def cables():
    """Behind the rollers, close to the door, down to the lowest section."""
    for s in (-1, 1):
        K.rod([(s * (W - 22), SHAFT_U + 50, SHAFT_V), (s * (W - 8), -12, TOP), (s * (W - 8), -12, 70)], 1.8, "steel", res=1, smooth=False)


def handle():
    for x in (-95, 95):
        K.plate(rect(x - 17, x + 17, 28, 62, 6), 4, "black", 1.2, x=-2, axis="u", res=1)
    K.rod([(-95, -3, 45), (-95, -34, 45), (-80, -46, 45), (80, -46, 45), (95, -34, 45), (95, -3, 45)], 7, "black", res=3)
    # a slide bolt at the side
    x = W - SIDE - 60
    K.plate(rect(x - 62, x + 62, 22, 66, 5), 3, "zinc", 1, x=-1.6, axis="u", res=1)
    K.cyl(x - 70, x + 130, 7, "steel", (0, -13, 44), "x", 1.5, 14)
    for k in (-42, 42):
        slab(x + k - 9, x + k + 9, -23, -2, 33, 55, "zinc", 3)
    K.cyl(-40, -13, 5, "steel", (x, 0, 44), "u", 2, 12)


def seal():
    slab(-W, W, 6, DEEP - 6, -9, 3, "black", 3)


AXIS = (0, SHAFT_V / 1000, -SHAFT_U / 1000)              # in the file


def shift(path):
    """Puts the parts that were kept apart back to where they belong."""
    d = json.load(open(path))
    at = os.path.join(os.path.dirname(path), d["buffers"][0]["uri"])
    b = bytearray(open(at, "rb").read())
    for n in d["nodes"]:
        a = d["accessors"][d["meshes"][n["mesh"]]["primitives"][0]["attributes"]["POSITION"]]
        start = d["bufferViews"][a["bufferView"]].get("byteOffset", 0) + a.get("byteOffset", 0)
        p = np.frombuffer(bytes(b), "<f4", a["count"] * 3, start).reshape(-1, 3).copy()
        p[:, 2] += APART[n["name"]] / 1000              # u is -z in the file
        if n["name"] in ("Shaft", "Cables"):
            p -= np.array(AXIS, "f4")
        b[start:start + p.nbytes] = p.tobytes()
        a.update(min=p.min(0).tolist(), max=p.max(0).tolist())
        print(n["name"], len(p), p.min(0).round(3), p.max(0).round(3))
    open(at, "wb").write(b)
    json.dump(d, open(path, "w"), indent=1)


def layout(path):
    """The whole door out of its parts: Section_1 (the lowest, with Handle and Seal on it) to Section_4, Section_5 with the windows, and Fixed.
    Each section's middle (0, 0, 0) is on the floor side of it, so that it can roll up."""
    d = json.load(open(path))
    mesh = {n["name"]: n["mesh"] for n in d["nodes"]}
    d["nodes"] = [{"name": f"Section_{i + 1}", "mesh": mesh["Panel" if i < ROWS - 1 else "Window"], "translation": [0, i * H / 1000, 0]} for i in range(ROWS)]
    d["nodes"] += [{"name": k, "mesh": mesh[k]} for k in ("Handle", "Seal", "Fixed", "Shaft", "Cables")]
    for n in d["nodes"][-2:]:
        n["translation"] = AXIS
    d["nodes"][0]["children"] = [ROWS, ROWS + 1]
    d["scenes"][0]["nodes"] = [*range(ROWS), ROWS + 2, ROWS + 3, ROWS + 4]
    json.dump(d, open(path, "w"), indent=1)


if __name__ == "__main__":
    K.reset()
    looks()
    draft = "--draft" in sys.argv
    for name, make in (("Panel", lambda: section(False)), ("Window", lambda: section(True)), ("Fixed", fixed), ("Shaft", shaft), ("Cables", cables), ("Handle", handle), ("Seal", seal)):
        K.set_part(name)
        for row in range(4 if draft and name == "Panel" else 1):
            before = len(K.parts)
            make()
            up = row if name == "Panel" else 4 if name == "Window" else 0
            K.move(K.parts[before:], u=0 if draft else APART[name], v=up * H if draft else 0)
    if draft:
        for x in XS:
            slab(x, x + PW, 20, 25, 4 * H + EDGE, 5 * H - EDGE, "black", .5)
        for o in K.parts:
            K._smooth(o)
        # seen from inside the garage
        scn = bpy.context.scene
        scn.render.engine, scn.cycles.samples, scn.cycles.use_denoising = "CYCLES", 24, True
        scn.render.resolution_x, scn.render.resolution_y = 1280, 960
        w = bpy.data.worlds.new("w"); scn.world = w; w.use_nodes = True
        w.node_tree.nodes["Background"].inputs[1].default_value = .6
        slab(-3000, 3000, 50, 60, -10, 3300, "frame", 1)
        slab(-3000, 3000, -6000, 60, -20, -10, "frame", 1)
        for x in (-900, 900):
            l = bpy.data.lights.new("l", "AREA"); l.energy = 90; l.size = 1.5
            o = bpy.data.objects.new("l", l); o.location = K.P(x, -2200, 3200); scn.collection.objects.link(o)
        for i, (eye, to, lens) in enumerate((((700, -5200, 1600), (0, 0, 1550), 35), ((900, -1000, 1500), (1450, 0, 700), 35), ((300, -1700, 2000), (900, 0, 2900), 28))):
            cam = bpy.data.cameras.new("c"); cam.lens = lens
            co = bpy.data.objects.new("c", cam); scn.collection.objects.link(co); scn.camera = co
            co.location = K.P(*eye); co.rotation_euler = (K.P(*to) - K.P(*eye)).to_track_quat("-Z", "Y").to_euler()
            scn.render.filepath = f"{sys.argv[sys.argv.index('--draft') + 1]}_{i}.png"
            bpy.ops.render.render(write_still=True)
    else:
        out = os.path.abspath(sys.argv[sys.argv.index("--out") + 1])
        K.TONE["gate"] = 1.0
        K.finish("gate", out, 2048)
        shift(os.path.join(out, "gate.gltf"))
        clean.clean(os.path.join(out, "gate.gltf"))
        layout(os.path.join(out, "gate.gltf"))
