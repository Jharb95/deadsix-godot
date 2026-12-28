"""Makes the Unity version's lighter copy of the loot city out of what dump_city.gd wrote.

    godot --headless --path . -s res://tools/unity/dump_city.gd -- /tmp/city
    python3 tools/unity/pack_city.py /tmp/city [what: city pictures]

Writes unity/Assets/Resources/City/city.bytes (read by Scripts/City/CityFile.cs) and the pictures next to it.
What makes it lighter than the Godot one:
- models have far fewer triangles, and a second, even simpler version for further away (budget() below);
- everything is drawn with five materials: which picture a corner uses is a number it carries (LOOK), so Unity can melt
  whole blocks together;
- surfaces' texture coordinates are worked out here instead of for every pixel.
Everything is written in Unity's directions: the same as Godot's, with x the other way.
Needs numpy, pillow, meshoptimizer, numba and moderngl.
"""
import ctypes
import gzip
import json
import os
import re
import struct
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = os.path.join(HERE, "..", "..")
OUT = os.path.join(GAME, "unity", "Assets", "Resources", "City")
VERSION = 9
SOLID, WINDOW, CUT, GLASS, WATER = range(5)             # the five materials
SURFACE, PROP, CAR, GLOW, PAINT, CHAIN = range(6)       # what a look is, in CityLook.hlsl
BIG, MID, SMALL, NEAR, MIDFAR, BIGFAR = range(6)        # from how far something is drawn, in CityMap.cs
PANE = 12.75                                            # a window's size is kept as a byte: this many metres at most


def budget(name, tris, many):
    """How many triangles the model keeps up close and further away; no second number: the same everywhere."""
    if not many or tris <= 420 or name.startswith(("vault_", "bank_door", "ramp_", "podium", "halo")):      # there's one vault, and it has to be round; thin bars and rails; round podiums
        return tris, None
    if name.startswith("cabinet_0"):
        return tris, None                               # only one of its three open looks is ever used, and far away it's a box anyway
    for start, near in (("car_", 3400), ("tree_", 2600), ("hydrant", 2600), ("container", 20000), ("tires", 3000),
                        ("planter_0", 2600), ("barrier_a", 2600), ("cone", 1500), ("plant_", 1600)):
        if name.startswith(start):
            return min(near, tris), max(60, min(near, tris) // 5)
    if name.startswith("jewelry"):
        return tris, 700                                # rings and chains: thinned out they turn into splinters
    if name.startswith("glasses"):
        return tris, 200                                # fewer, and a glass is a heap of splinters
    if name.startswith(("bottles", "gondola", "gun_rack", "fridge", "wall_shelf", "clothes_rack", "deposit_boxes", "tool_chest")):
        return min(4400, tris), max(100, min(3200, tris) // 6)      # you stand right in front of these to search them
    if tris <= 2000 or name.startswith("produce_stand"):
        return tris, max(125, tris // 5)                # made in props.gd, with nothing to spare: small labels and keys were gone
    near = int(min(tris, max(500, min(1500, tris * 0.22))))
    return near, near // 4


# What the shelves in the shops hold: part of the building's name, the model, what's on it (Raid/Loot.cs), and how many out of
# ten can be searched. The first line that fits counts. Shops in ordinary houses are told apart by what else stands in them.
SHELVES = [
    ("", "jewelry_counter", "jewelry", 7), ("", "jewelry_wall", "jewelry", 8), ("", "jewelry_pedestal", "jewelry", 10),
    ("pharmacy", "gondola", "medicine", 8), ("", "med_cabinet", "medicine", 7), ("hospital", "wall_shelf", "medicine", 8),
    ("", "bottles", "liquor", 8), ("bank", "deposit_boxes", "deposit", 6), ("", "cash_pallet", "cash", 10), ("", "gun_rack", "guns", 5),
    ("autoshop", "wall_shelf", "tools", 10), ("", "tool_chest", "tools", 5), ("electronics", "wall_shelf", "electronics", 8),
    ("", "fridge", "drinks", 4), ("", "gondola", "groceries", 5), ("", "wall_shelf", "groceries", 5),
    ("", "clothes_rack", "clothes", 5), ("", "cabinet", "drawers", 3),
]
# which key opens which safe: near this place, in Godot's directions
LOCKS = [((27, 0, -12), "purple"), ((32, 4, -3), "drill"), ((189, 0, -147), "gold"), ((197, 0, -147), "gold"), ((189, 0, -146), "drill"),
         ((188, 0, -154), "drill"), ((42, 7, -159), "purple"), ((-176, 0, 160), "purple"), ((-176, 0, 161), "green"), ((35, 0, 191), "green"),
         ((45, 0, 101), "green"), ((46, 12, 105), "drill"), ((81, 12, 106), "green"), ((131, 4, 26), "green"), ((-88, 0, 65), "drill"),
         ((8, 0, -109), "green"), ((93, 0, 192), "green"), ((-76, 0, 92), "purple"),
         ((157, 0, 49), "purple"), ((156, 0, 71), "green")]
RICH = ("bank", "police", "club")                       # the red zones
# what can't be moved in the Unity editor: lamps, whose light is worked out ahead of time, and parts of the building
FIXED = re.compile(r"lamp_(panel|off|bulb|tube|bay)|glow_bulb|light_pendant|canal_lamp|light_line|halo|podium|bars$|vault_door|bank_door|car_(sedan|hatch|suv|van|ambulance)|car_lift|mirror_ball|stage_light")
# these hang on a wall: they don't go along with what stands below them
HANGS = re.compile(r"poster_|art_frame|wall_clock|board$|menu_board|dartboard|guitar|extinguisher|curtain|med_cabinet|aisle_sign|barber_pole|tall_mirror|wall_shelf|show_(poster|tv|paints|wheel)")


def goods(name, shop):
    """What's on this shelf and how often it can be searched, or None. name: building_group_model_number."""
    house, _, model = name.partition("_")
    for where, what, kind, often in SHELVES:
        if where in house and re.search(r"(^|_)" + what + r"(_\d+)*(_(med|tools|tech|cafe|wear))?(_\d+)*$", model):
            if house.startswith("house") and kind == "groceries" and shop.get(house):
                kind = shop[house]
            return kind, often
    return None


# ---------------------------------------------------------------- shapes
def weld(cols, index):
    """Corners that are the same in everything become one."""
    key = np.ascontiguousarray(np.concatenate([np.round(c * k).astype(np.int64) for c, k in cols], 1))
    _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
    index = back.reshape(-1)[index].reshape(-1, 3)
    good = (index[:, 0] != index[:, 1]) & (index[:, 1] != index[:, 2]) & (index[:, 0] != index[:, 2])
    return first, index[good].reshape(-1)


def lay(at, normal, index, look):
    """Lays a picture of a surface over a shape in metres, looking at it from the side it faces. One corner can need two places."""
    tri = index.reshape(-1, 3)
    n = normal[tri].sum(1)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
    side = np.where(np.abs(n[:, 1]) >= 0.6, 0, np.where(np.abs(n[:, 0]) > np.abs(n[:, 2]), np.where(n[:, 0] > 0, 1, 2), np.where(n[:, 2] > 0, 3, 4)))
    right = np.array([[1, 0, 0], [0, 0, -1], [0, 0, 1], [1, 0, 0], [-1, 0, 0]], float)
    up = np.array([[0, 0, -1], [0, 1, 0], [0, 1, 0], [0, 1, 0], [0, 1, 0]], float)
    if look.get("upright"):
        right, up = up, -right
    key = tri.reshape(-1).astype(np.int64) * 5 + np.repeat(side, 3)
    k, new = np.unique(key, return_inverse=True)
    old, side = k // 5, k % 5
    p = at[old]
    uv = np.stack([(p * right[side]).sum(1), -(p * up[side]).sum(1)], 1) / look.get("meters", 2.0)
    return old, new.reshape(-1), uv


def fewer(at, normal, uv, color, index, want, error, loose=0, print_=0.08):
    """loose: 40 also melts corners together whose texture or shading don't quite match, and leaves out the smallest loose bits.
    print_: how much a picture counts that would slide over the shape."""
    from meshoptimizer import simplifier
    f, z, p = simplifier.lib.meshopt_simplifyWithAttributes, ctypes.c_size_t, ctypes.c_void_p      # called directly: the package's own call passes wrong sizes
    f.argtypes, f.restype = [p, p, z, p, z, z, p, z, p, z, p, z, ctypes.c_float, ctypes.c_uint, p], z
    if len(index) // 3 <= 8:
        return index
    index = np.ascontiguousarray(index, np.uint32)
    at = np.ascontiguousarray(at, np.float32)
    more = np.ascontiguousarray(np.concatenate([normal, uv, color], 1), np.float32)
    weights = np.array([0.15] * 3 + [print_] * 2 + [0.25] * 4, np.float32)
    out = np.zeros(len(index), np.uint32)
    size = max(float(np.ptp(at, axis=0).max()), 1e-6)
    n = f(out.ctypes.data, index.ctypes.data, len(index), at.ctypes.data, len(at), 12, more.ctypes.data, more.shape[1] * 4, weights.ctypes.data, len(weights),
          None, int(want) * 3, error / size, loose, None)
    out = out[:n]
    return out


def shape(job):
    """One model or part of a building -> its version for up close and for further away, each a list of pieces."""
    mesh, many, looks, order, folder = job
    raw = np.memmap(os.path.join(folder, "raw.bin"), np.uint8, "r")
    tris = sum(p["indices"] for p in mesh["parts"]) // 3
    near, far = budget(mesh["name"], tris, many)
    out = [[], []]
    for p in mesh["parts"]:
        look = looks[p["look"]]
        if look is None or not p["indices"]:
            continue
        n = p["corners"]
        get = lambda k, w, none: np.array(raw[p[k]:p[k] + n * w * 4]).view(np.float32).reshape(n, w).astype(float) if k in p else np.tile(np.array(none, float), (n, 1))
        at, normal = get("at", 3, 0), get("normal", 3, 0)
        color, uv, pane = get("color", 4, [1, 1, 1, 1]), get("uv", 2, [0, 0]), get("uv2", 2, [0, 0])
        index = np.array(raw[p["index"]:p["index"] + p["indices"] * 4]).view(np.int32)
        color = np.clip(color, 0, 1)
        kind = look["shader"]
        if kind in ("city_surface", "city_paint", "city_water"):
            uv, pane = uv * 0, pane * 0
            if kind == "city_surface" and not many:
                old, index, uv = lay(at, normal, index, look)
                at, normal, color, pane = at[old], normal[old], color[old], pane[old]
        elif kind == "city_car":
            uv, pane = np.stack([at[:, 2] + at[:, 0] * 0.7, at[:, 1]], 1), pane * 0
        elif kind == "plain" and "albedo_tex" not in look:
            uv, pane = uv * 0, pane * 0
        elif kind != "city_window":
            uv, pane = uv * look.get("scale", 1.0), pane * 0
        first, index = weld([(at, 2000), (normal, 60), (color, 255), (uv, 2000), (pane, 100)], index)
        at, normal, color, uv, pane = at[first], normal[first], color[first], uv[first], pane[first]
        if look.get("two_sided") and look["sub"] == SOLID:
            k = len(at)
            index = np.concatenate([index, index.reshape(-1, 3)[:, ::-1].reshape(-1) + k])
            at, normal, color, uv, pane = np.tile(at, (2, 1)), np.concatenate([normal, -normal]), np.tile(color, (2, 1)), np.tile(uv, (2, 1)), np.tile(pane, (2, 1))
        share = len(index) / 3 / max(tris, 1)
        for which, want in ((0, near), (1, far)):
            if want is None:
                continue
            i = index
            if kind != "city_window":
                goal = max(4, want * share) if many else 1
                picture = kind != "city_surface" and "albedo_tex" in look and which == 0      # one picture for the whole model: melting its seams tears it
                i = fewer(at, normal, uv, color, index, goal, 0.012 if not many else 0.03 if which == 0 else 0.30, 0, 1.0 if picture else 0.08)
                if many and not picture and len(i) // 3 > goal * 1.3:
                    i = fewer(at, normal, uv, color, index, goal, 0.05 if which == 0 else 0.30, 40)
                if many and len(i) // 3 > goal * 1.3 and kind == "city_surface":        # branches: every side of a twig has its own corners
                    _, first, back = np.unique(np.round(at * 5000).astype(np.int64), axis=0, return_index=True, return_inverse=True)
                    round_ = np.zeros((len(first), 3))
                    np.add.at(round_, back.reshape(-1), normal)
                    round_ /= np.maximum(np.linalg.norm(round_, axis=1, keepdims=True), 1e-6)
                    i = fewer(at[first], round_, uv[first], color[first], back.reshape(-1)[index], goal, 0.05 if which == 0 else 0.30, 40)
                    i = first[i]
            if not len(i):
                continue
            pa, pn, pc, pu, pp = at, normal, color, uv, pane
            if kind == "city_surface" and many:
                old, i, pu = lay(at, normal, i.astype(np.int64), look)
                pa, pn, pc, pp = at[old], normal[old], color[old], pane[old]
            used, i = np.unique(i, return_inverse=True)
            flat = pa[used] * [-1, 1, 1]
            out[which].append((look["sub"], order[p["look"]], flat.astype(np.float32), np.round(np.clip(pn[used] * [-1, 1, 1], -1, 1) * 127).astype(np.int8),
                               np.round(pc[used] * 255).astype(np.uint8), pu[used].astype(np.float32),
                               np.round(np.clip(pp[used] / PANE, 0, 1) * 255).astype(np.uint8), i.reshape(-1).astype(np.uint32), int(p.get("goods", False))))
    return out if far is not None else [out[0], None]


# ---------------------------------------------------------------- looks
def sort_looks(d):
    """Every material becomes a row of numbers; pictures become a number in one of two stacks (surfaces and models)."""
    stacks = {"surface": [], "model": []}
    for name, l in sorted(d["looks"].items(), key=lambda q: q[0].startswith("uv_")):      # prints last: the others keep their numbers
        kind = l["shader"]
        l["sub"] = {"city_window": WINDOW, "city_paint": CUT, "city_water": WATER}.get(kind, SOLID)
        tint, rough, metal, glow = l.get("tint") or [1, 1, 1, 1], l.get("rough", 1.0), l.get("metal", 0.0), l.get("glow", [0, 0, 0])
        layer, a, b, c, e = 0, SURFACE, 0, 0, 0
        if kind == "city_surface":
            layer = pick(stacks["surface"], l)
            a = SURFACE
            rough, b, c, e = l.get("shine", 1.0), l.get("uneven", 0.3), l.get("streaks", 0.0), l.get("splash", 0.0)
            metal = 1.0
            glow = [l.get("relief", 1.0), 1.0 if l.get("break_up") else 0.0, l.get("meters", 2.0)]
        elif kind == "city_prop" or kind == "plain" and "albedo_tex" in l and name != "uv_chain":
            if l.get("albedo_tex", "").endswith("Couch_fringe.png"):
                d["looks"][name] = None                     # a see-through fringe under two sofas: nobody will miss it
                continue
            layer, a = pick(stacks["model"], l), PROP
            b = float(name.startswith("uv_"))           # prints take the color of the thing they're on
        elif kind == "city_car":
            a, tint = CAR, l["color"]
            b, c = float(bool(l.get("painted"))), l.get("coat", 0.0)
        elif name == "uv_chain":
            a, l["sub"], tint = CHAIN, CUT, [0.42, 0.43, 0.44, 1]
        elif kind == "city_paint":
            a = PAINT
        elif name == "glass":
            a, l["sub"] = GLOW, GLASS
        elif kind == "plain":
            a = GLOW
        l["row"] = [[a, layer, rough, metal], [*tint[:3], b], [c, e, 0, 0], [*glow, 0]]
    order = {}
    for name, l in d["looks"].items():
        if l:
            order[name] = len(order)
    d["looks"]["paint"]["row"][2][2] = order["asphalt"]         # what shows where the paint is gone
    return order, stacks


def pick(stack, l):
    three = (l.get("albedo_tex"), l.get("normal_tex"), l.get("orm_tex"))
    if three not in stack:
        stack.append(three)
    return stack.index(three)


def picture(job):
    """Colors as they are, and one 'detail' picture: how the surface bends (red, green) and how rough it is (blue)."""
    (albedo, normal, orm), size, to = job
    find = lambda p: p.replace("res:/", GAME)
    get = lambda p: np.asarray(Image.open(find(p)).convert("RGB").resize((size, size), Image.LANCZOS), np.float32) / 255
    color = get(albedo) if albedo else np.ones((size, size, 3), np.float32)
    bend = get(normal) if normal else np.full_like(color, 0.5)
    how = get(orm) if orm else np.ones_like(color)
    color = color * (1 - 0.35 * (1 - how[..., :1]))         # the dark in the cracks
    metal = float(how[..., 2].mean())
    save = lambda a, n: Image.fromarray(np.round(np.clip(a, 0, 1) * 255).astype(np.uint8)).save(to + n + ".jpg", quality=88, subsampling=0)
    save(color, "_albedo")
    save(np.stack([bend[..., 0], bend[..., 1], how[..., 1]], -1), "_detail")
    return metal


# ---------------------------------------------------------------- writing
class Out:
    def __init__(self):
        self.parts = []

    def put(self, how, *v):
        self.parts.append(struct.pack("<" + how, *v))

    def words(self, s):
        b = s.encode()
        self.put("B", len(b))
        self.parts.append(b)

    def many(self, a):
        self.parts.append(np.ascontiguousarray(a).tobytes())


def turn_of(b):
    """Three axes (Godot's) -> how it's turned (Unity's), and how big."""
    m = np.array(b, float).reshape(3, 3).T
    size = np.linalg.norm(m, axis=0)
    m = m / size
    if np.linalg.det(m) < 0:
        m[:, 0], size[0] = -m[:, 0], size[0]        # a box is the same mirrored
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2
        q = [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, s / 4]
    else:
        i = int(np.argmax(np.diag(m)))
        j, k = (i + 1) % 3, (i + 2) % 3
        s = np.sqrt(max(1e-9, 1 + m[i, i] - m[j, j] - m[k, k])) * 2
        q = [0, 0, 0, (m[k, j] - m[j, k]) / s]
        q[i], q[j], q[k] = s / 4, (m[j, i] + m[i, j]) / s, (m[k, i] + m[i, k]) / s
    return [q[0], -q[1], -q[2], q[3]], size


def corners(s):
    """Of something solid that isn't a box, in Unity's directions."""
    return ((np.array(s["basis"]).reshape(3, 3).T @ np.array(s["points" if "points" in s else "faces"]).T).T + s["at"]) * [-1, 1, 1]


def furniture(o, d, pieces, things, solids, loot, boxes):
    """Which things, solid boxes and loot belong to each piece of furniture somebody can move in Unity (City/Furniture.cs)."""
    for i, (at, yaw, kind, *_) in enumerate(loot[:boxes]):      # tills, bags and safes are pieces too, with a model of their own
        place = np.eye(4)
        s, c = np.sin(np.radians(yaw)), np.cos(np.radians(yaw))
        place[:3, :3], place[:3, 3] = [[c, 0, s], [0, 1, 0], [-s, 0, c]], at
        pieces.append({"number": len(pieces), "model": "loot_" + kind, "where": "", "place": place, "size": None, "loot": i, "on": -1})
    for p in pieces:
        if "shelf" in p:
            p["loot"] = boxes + p["shelf"]
        p["back"] = np.linalg.inv(p["place"])
    at = np.array([p["place"][:3, 3] for p in pieces])
    of = [-1] * len(solids)                             # the box you bump into, put down in rooms.gd and ground.gd together with the piece
    middle = np.array([s["at"] for s in solids]) * [-1, 1, 1]
    for p in pieces:
        if not p["size"]:
            continue
        want = (p["place"] @ [0, p["size"][1] / 2, 0, 1])[:3]
        for i in np.nonzero(np.abs(middle - want).max(1) < 0.004)[0]:
            if of[i] < 0 and np.allclose(solids[i]["size"], np.array(p["size"]) * [2, 1, 2], atol=0.004):
                of[i] = p["number"]
                break
        else:
            print("nothing solid found for", p["where"], p["model"])
    # what stands on something goes along with it
    big = [p for p in pieces if "low" in p and not re.match(r"rug|doormat|chair|office_chair|stool|sofa|ladder|table_set|glasses", p["model"])]
    for p in pieces:
        if HANGS.match(p["model"]):
            continue
        best = None
        for q in big:
            if q is p or abs(at[p["number"]] - at[q["number"]]).max() > 4:
                continue
            x, y, z = (q["back"] @ [*at[p["number"]], 1])[:3]
            (x0, _, z0), (x1, h, z1) = q["low"], q["high"]
            if x0 < x < x1 and z0 < z < z1 and 0.06 < y < h + 0.12 and (best is None or np.prod(q["high"] - q["low"]) < np.prod(best["high"] - best["low"])):
                best = q
        p["on"] = best["number"] if best else -1
    names = {}
    o.put("i", len(pieces))
    spare = [s for s in d["solids"] if s["of"] == "Spare"]
    for p in pieces:                                    # the name has where it stood in it, so it stays the same when other things are added
        kept = p["where"] == "spare"                    # stands nowhere, but can be added
        name = p["model"] + "@" + ("new" if kept else ",".join(f"{round(v, 2) + 0.0:.2f}" for v in p["place"][:3, 3]))
        names[name] = names.get(name, 0) + 1
        o.words(name if names[name] == 1 else f"{name}#{names[name]}")
        o.words(p["model"])
        o.words(p["where"])
        o.many(p["place"][:3].astype(np.float32))
        o.put("iiB", p["loot"], p["on"], int(kept))
        own = [q for q in (corners(s) for s in spare) if kept and np.abs(q.mean(0) - p["place"][:3, 3]).max() < 15]
        o.put("i", len(own))                            # solid shapes that aren't boxes, around its own 0, 0, 0
        for q in own:
            o.put("i", len(q))
            o.many((p["back"] @ np.c_[q, np.ones(len(q))].T)[:3].T.astype(np.float32))
    o.many(np.array(things, np.int32))
    o.many(np.array(of, np.int32))
    print(len(pieces), "pieces of furniture,", sum(p["on"] >= 0 for p in pieces), "stand on another,", sum(i >= 0 for i in of), "solid boxes belong to them")


def main():
    folder, what = sys.argv[1], sys.argv[2:] or ["city", "pictures"]
    d = json.load(open(os.path.join(folder, "city.json")))
    raw = np.memmap(os.path.join(folder, "raw.bin"), np.uint8, "r")
    os.makedirs(OUT, exist_ok=True)
    order, stacks = sort_looks(d)
    with ProcessPoolExecutor() as pool:
        if "pictures" in what:
            jobs = [(t, 1024, os.path.join(OUT, f"surface{i:02}")) for i, t in enumerate(stacks["surface"])] + \
                   [(t, 512, os.path.join(OUT, f"model{i:02}")) for i, t in enumerate(stacks["model"])]
            metals = list(pool.map(picture, jobs))
            json.dump(metals, open(os.path.join(folder, "metals.json"), "w"))
            print(len(jobs), "pictures")
        if "city" not in what:
            return
        metals = json.load(open(os.path.join(folder, "metals.json")))
        for l in d["looks"].values():
            if l and l["row"][0][0] in (SURFACE, PROP):
                r = l["row"][0]
                r[3] *= round(metals[r[1] + (len(stacks["surface"]) if r[0] == PROP else 0)], 2)
        many = {}
        for it in d["items"]:
            many[it["mesh"]] = many.get(it["mesh"], False) or it["many"]
        shapes = list(pool.map(shape, [(m, many.get(i, False), d["looks"], order, folder) for i, m in enumerate(d["meshes"])], chunksize=8))
    write(d, raw, order, stacks, shapes)
    sys.path.insert(0, os.path.join(HERE, "..", "city"))
    import flicker
    flicker.apart()                                     # surfaces in the same place would flicker


def write(d, raw, order, stacks, shapes):
    o = Out()
    o.put("i", VERSION)
    o.put("iii", len(stacks["surface"]), len(stacks["model"]), len(order))
    for name in order:
        o.many(np.array(d["looks"][name]["row"], np.float32))
    # rooms: the light inside a building you can go into. Number 0 is outside
    rooms, room_of = [np.zeros((6, 4), np.float32)], []
    for l in d["lights"]:
        if l.get("room_from", [0, 0, 0, 0])[3] < 0.5:
            room_of.append(0)
            continue
        room_of.append(len(rooms))
        rooms.append(np.array([l["home"], l["room_from"], l["room_at"] + [0], l["room_cells"] + [0], l.get("lamp_color", [1, 0.66, 0.36]) + [0],
                               l.get("lamp_color_2", [0.78, 0.92, 1.0]) + [0]], np.float32))
    o.put("i", len(rooms))
    o.many(np.stack(rooms))
    for side in ("outside", "inside"):
        v = d["volumes"][side]
        n = int(np.prod(v["size"]))
        o.put("iii", *v["size"])
        if side == "inside":                             # CityLook.hlsl has this size as plain numbers: with an old one, every room is lit by the wrong spot
            look = os.path.join(HERE, "../../unity/Assets/Resources/City/CityLook.hlsl")
            text = open(look, newline="").read()
            fixed, found = re.subn(r"p / float3\(\d+, \d+, \d+\)(?=, 0\)\.rgb;)", "p / float3(%d, %d, %d)" % tuple(v["size"]), text)
            if found != 1:
                raise SystemExit("CityLook.hlsl: where is the size of _CityInside?")
            if fixed != text:
                open(look, "w", newline="").write(fixed)
        o.many(np.array(raw[v["at"]:v["at"] + n * 3]).reshape(-1, 3).T)         # all red, then all green, then all blue
    # shapes
    flat, where = [], {}
    for i, (near, far) in enumerate(shapes):
        for which, pieces in ((0, near), (1, far)):
            if pieces:
                where[i, which] = len(flat)
                flat.append(pieces)
    o.put("i", len(flat))
    for pieces in flat:
        o.put("B", len(pieces))
        for sub, look, at, normal, color, uv, pane, index, stock in pieces:
            o.put("BBBii", sub, look, stock, len(at), len(index))      # stock: 1 is gone once it's looted, 2, 3 and 4 only show then (CityFile.Melt)
            for a in (at, normal, color, uv, pane):
                o.many(a)
            o.many(index.astype(np.uint16) if len(at) < 65536 else index)
    # where they stand
    rows, tris, cars, shelves, moving = [], np.zeros(6), [], [], []
    where_near = lambda mesh: [q[2] for q in flat[where[mesh, 0]]] if (mesh, 0) in where else []
    pieces = {}                                         # furniture you can move: (part of the building, model, which one) -> a dict
    has = lambda house, model: any(i["name"].startswith(house + "_") and model in i["name"] for i in d["items"])
    houses = {i["name"].split("_")[0] for i in d["items"] if i["name"].startswith("house")}
    shop = {h: "tools" if has(h, "workbench") else "clothes" if has(h, "clothes_rack") else None for h in houses}
    size = lambda s: sum(len(p[7]) // 3 for p in flat[s])
    for it in d["items"]:
        places = np.array(raw[it["places"]:it["places"] + it["count"] * 64]).view(np.float32).reshape(-1, 16).astype(float)
        f = np.array(it["frame"]).reshape(4, 3)
        frame = np.eye(4)
        frame[:3, :3], frame[:3, 3] = f[:3].T, f[3]
        m = np.tile(np.eye(4), (len(places), 1, 1))
        m[:, :3, :] = places[:, :12].reshape(-1, 3, 4)
        m = frame @ m
        m[:, 0, :] *= -1
        m[:, :, 0] *= -1                                    # x the other way, both in the model and in the city
        end = it["end"] or 999
        reach = BIG if end >= 160 else MID if end >= 95 else SMALL
        mesh = d["meshes"][it["mesh"]]["name"]
        car = re.match(r"car_(sedan|hatch|suv|van|ambulance)", mesh)
        if car:
            cars += [(car[0], m[k], places[k, 12:15]) for k in range(len(places))]
        if it.get("model") == "podium":                     # CityMap.cs puts a car you can buy on each, this high above its foot
            cars += [("podium", m[k] @ np.array([[1, 0, 0, 0], [0, 1, 0, .21], [0, 0, 1, 0], [0, 0, 0, 1]]), (1, 1, 1)) for k in range(len(places))]
        if it.get("model", "").startswith(("vault_", "bank_door")):        # these move by themselves, see City/VaultDoor.cs and BankDoor.cs
            s = where[it["mesh"], 0]
            tris[NEAR] += size(s) * len(places)
            moving += [(it["model"], s, room_of[it["light"]], m[k, :3], places[k, 12:]) for k in range(len(places))]
            continue
        found = goods(it["name"], shop)
        mine = [None] * len(places)
        if "model" in it and not FIXED.match(it["model"]) and re.search(r"_stuff\d*_|^things_|^spare_", it["name"]):
            part = np.eye(4)
            p = np.array(it["part"]).reshape(4, 3)
            part[:3, :3], part[:3, 3] = p[:3].T, p[3]
            part[0, :] *= -1
            part[:, 0] *= -1
            group = it["name"][:it["name"].rindex("_" + it["model"] + "_")]
            for k in range(len(places)):
                key = group, it["model"], k
                if key not in pieces:
                    pieces[key] = {"number": len(pieces), "model": it["model"], "where": group, "place": m[k] @ np.linalg.inv(part), "size": it.get("size"), "loot": -1, "on": -1, "low": np.full(3, 9e9), "high": np.full(3, -9e9)}
                mine[k] = pieces[key]
                for q in where_near(it["mesh"]):        # how big it is, for what stands on it
                    q = (part @ np.c_[q, np.ones(len(q))].T)[:3].T
                    mine[k]["low"], mine[k]["high"] = np.minimum(mine[k]["low"], q.min(0)), np.maximum(mine[k]["high"], q.max(0))
        if found:
            for k in range(len(places)):
                if mine[k]:
                    mine[k]["shelf"] = len(shelves)
                shelves.append((m[k], it["name"].split("_")[0], *found))
        near, far = where.get((it["mesh"], 0)), where.get((it["mesh"], 1))
        uses = [] if near is None else [(near, reach)] if far is None or reach == SMALL else [(near, NEAR), (far, BIGFAR if reach == BIG else MIDFAR)]
        for s, group in uses:
            tris[group] += size(s) * len(places)
            for k in range(len(places)):
                rows.append((s, room_of[it["light"]], group, int(it["shadow"]) + 2 * bool(car), m[k, :3].astype(np.float32), np.round(np.clip(places[k, 12:], 0, 1) * 255).astype(np.uint8), mine[k]["number"] if mine[k] else -1))
    o.put("i", len(rows))
    for s, room, group, shadow, m, color, _ in rows:
        o.put("iBBB", s, room, group, shadow)
        o.many(m)
        o.many(color)
    o.put("i", len(moving))
    for name, s, room, m, color in moving:
        o.words(name)
        o.put("iBBB", s, room, NEAR, 1)
        o.many(m.astype(np.float32))
        o.many(np.round(np.clip(color, 0, 1) * 255).astype(np.uint8))
    # lamps that light the walls too; the others are already in the baked light
    lamps = [l for l in d["lamps"] if not l["ground_only"]]
    o.put("i", len(lamps))
    for l in lamps:
        o.put("11f", -l["at"][0], *l["at"][1:], -l["to"][0], *l["to"][1:], *l["color"], l["power"], l["reach"])
        o.put("f", l["angle"])
    # what you bump into
    solids = {"size": [], "points": [], "faces": []}
    for s in d["solids"]:
        if s["of"] == "Spare":
            continue                                    # see furniture()
        solids[next(k for k in solids if k in s)].append(s)
    o.put("i", len(solids["size"]))
    for s in solids["size"]:
        q, k = turn_of(s["basis"])
        o.put("10f", -s["at"][0], *s["at"][1:], *q, *(np.array(s["size"]) * k))
    for kind in ("points", "faces"):
        o.put("i", len(solids[kind]))
        for s in solids[kind]:
            p = corners(s)
            o.put("i", len(p))
            o.many(p.astype(np.float32))
    # the raid
    o.put("4f", -d["start"]["at"][0], *d["start"]["at"][1:], -np.degrees(d["start"]["yaw"]) + 180)
    def mark(at, yaw, name, rich=False, lock="", on=True):
        o.put("4f", *at, yaw % 360)
        o.words(name)
        o.put("B", int(rich))
        o.words(lock)
        o.put("B", int(on))

    for group in ("Spawns", "Cops", "Exits"):
        o.put("i", len(d["raid"][group]))
        for m in d["raid"][group]:
            mark([-m["at"][0], *m["at"][1:]], 180 - np.degrees(m["yaw"]), m.get("name", ""))      # Godot looks along -z, Unity along z
    listed = []
    def found(*m):
        listed.append(m)
        mark(*m)
    loot = d["raid"]["Loot"]
    o.put("i", len(loot) + len(shelves))
    left = list(LOCKS)
    for m in loot:                                      # these stand with their backs to a wall and their fronts to z, in both
        lock = ""
        if m["kind"] == "safe":
            lock = "drill"                              # in a building that's newer than the list
            if left:
                best = min(left, key=lambda l: np.linalg.norm(np.subtract(l[0], m["at"])))
                left.remove(best)
                lock = best[1]
        found([-m["at"][0], *m["at"][1:]], -np.degrees(m["yaw"]), m["kind"], bool(m.get("rich")), lock)
    count = {}
    for m, house, kind, often in shelves:
        n = count[kind] = count.get(kind, 0) + 1        # evenly spread, and the same every time
        found(m[:3, 3], np.degrees(np.arctan2(m[0, 2], m[2, 2])), kind, house in RICH, "", n * often // 10 > (n - 1) * often // 10)
    print("shelves", count)
    o.put("i", len(cars))
    for kind, m, color in cars:
        mark(m[:3, 3], np.degrees(np.arctan2(m[0, 2], m[2, 2])), kind)
        o.put("3f", *color)
    # City.unity is built once on somebody's computer, with the loot of that day in it. So this says what has gone since then, and
    # what's new: RaidGame changes those in a scene that's older, and leaves alone what somebody moved there by hand
    was = json.load(open(os.path.join(HERE, "old_loot.json")))
    same = lambda a, kind, b: kind == b[4] and np.linalg.norm(np.subtract(a, b[:3])) < 0.05
    gone = [b for b in was if not any(same(m[0], m[2], b) for m in listed)]
    new = [i for i, m in enumerate(listed) if not any(same(m[0], m[2], b) for b in was)]
    o.put("i", len(gone))
    for b in gone:
        mark(b[:3], b[3], b[4])
    o.put("i", len(new))
    o.many(np.array(new, np.int32))
    print("loot", len(listed), "gone since the first list", len(gone), "new", len(new))
    # what the map shows
    o.put("i", len(d["raid"]["Places"]))
    for m in d["raid"]["Places"]:
        mark([-m["at"][0], *m["at"][1:]], 0, m["kind"], False, m["name"])
    furniture(o, d, list(pieces.values()), [q[-1] for q in rows], solids["size"], listed, len(loot))
    data = b"".join(o.parts)
    small = gzip.compress(data, 7, mtime=0)
    open(os.path.join(OUT, "city.bytes"), "wb").write(small)
    print(f"{len(flat)} shapes, {len(rows)} things, {len(rooms)} rooms, {len(lamps)} lamps, {len(data) / 1e6:.0f} MB, {len(small) / 1e6:.0f} MB packed")
    print("thousand triangles", dict(zip("big mid small near midfar bigfar".split(), np.round(tris / 1000).astype(int).tolist())))


if __name__ == "__main__":
    main()
