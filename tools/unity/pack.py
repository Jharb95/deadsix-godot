"""Makes the lighter copies of the models, textures and sounds that the Unity version uses.

    npm install gltfpack                                    (in some folder; give it with --gltfpack <folder>)
    godot --headless --path . -s res://tools/unity/dump_animations.gd -- <animations>
    python tools/unity/pack.py --gltfpack <folder> --animations <animations> [guns arms soldiers zombies props things map surfaces sounds data moves raid gate range far]
    python tools/unity/pack.py seams                        (only mends the seams of the copies that are there, the parked cars too)

Models keep their names, bones and markers. They get fewer triangles (KEEP) and smaller pictures (SIZE).
Needs numpy, scipy, pillow and meshoptimizer.
"""
import argparse
import base64
import json
import os
import runpy
import shutil
import struct
import subprocess
import sys
import tempfile

import numpy as np
from PIL import Image
from scipy.spatial import ConvexHull

from pack_city import fewer

HERE = os.path.dirname(os.path.abspath(__file__))
GAME = os.path.join(HERE, "..", "..")
OUT = os.path.join(GAME, "unity", "Assets")

KEEP = {"guns": 0.40, "arms": 0.6, "soldiers": 0.40, "zombies": 0.42, "props": 0.1, "things": 0.3, "map": 1, "raid": 0.35, "range": 0.4, "gate": 0.35}      # share of the triangles
OFF = {"props": 0.0004, "guns": 0.001, "things": 0.005, "range": 0.001, "gate": 0.0004}      # how far the shape may move, as a share of the model's size. A building must keep all its triangles (KEEP 1): 0.02 of it is half a metre
SIZE = {"guns": 2048, "arms": 1024, "soldiers": 1024, "zombies": 1024, "props": 1024, "things": 1024, "map": 1024, "raid": 1024, "range": 2048, "gate": 2048}     # most pixels a picture is wide

GUNS = ["jericho", "glock", "mp5", "uzi", "m4", "ak47", "scar", "rpk", "m870", "saiga", "aa12", "svd", "barrett"]
SCOPED = ["svd", "barrett"]      # you look through these with a picture of their own, the others have a red dot on their glass
ZOMBIES = {"walker": 1.78, "runner": 1.70, "brute": 2.10, "boss": 2.95}     # and how tall each stands
PROPS = ["Container_Red", "Container_Green", "Barrel", "Pallet", "TrafficBarrier_1", "PlasticBarrier", "TrafficCone_1", "Wheels_Stack",
         "TrafficLight_2", "StreetLights", "TrafficBarrier_2", "TrafficCone_2", "FireHydrant", "Couch", "TrashBag_1", "TrashBag_2",
         "Pallet_Broken", "CinderBlock"]
THINGS = {"props/Chest_Special.gltf": "box", "perks/machine.gltf": "machine", "perks/stim.gltf": "stim", "perks/mask.gltf": "mask", "perks/torch.gltf": "torch",
          "press/press.gltf": "press", "armor/vest.gltf": "vest", "armor/plate.gltf": "plate", "melee/Knife.gltf": "knife",
          "power_ups/ammo.glb": "drop_ammo", "power_ups/double.glb": "drop_double", "power_ups/nuke.glb": "drop_nuke",
          "power_ups/skull.glb": "drop_skull", "power_ups/perk.glb": "drop_perk"}
RAID = ["ammo", "bench", "c4", "crate", "door", "drill", "duffel", "garage_door", "hatch", "medical", "rack", "register", "safe", "toolbox", "vault_drill"]
SURFACES = ["concrete", "asphalt", "dirt", "steel", "brick", "tiles"]
OWN_CLIPS = ["Idle", "HitReact", "Death", "Crawl"]      # from inside the model; walks, runs and swings are the baked ones


# ---------------------------------------------------------------- reading glTF
def read(path):
    """-> the description, and its one buffer."""
    if path.endswith(".gltf"):
        d = json.load(open(path))
        if d["buffers"][0]["uri"].startswith("data:"):
            return d, bytearray(base64.b64decode(d["buffers"][0]["uri"].split(",", 1)[1]))
        return d, bytearray(open(os.path.join(os.path.dirname(path), d["buffers"][0]["uri"]), "rb").read())
    raw = open(path, "rb").read()
    n = struct.unpack_from("<I", raw, 12)[0]
    d = json.loads(raw[20:20 + n])
    size = struct.unpack_from("<I", raw, 20 + n)[0]
    return d, bytearray(raw[28 + n:28 + n + size])


KIND = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def numbers(d, b, i):
    a = d["accessors"][i]
    v = d["bufferViews"][a["bufferView"]]
    t, w = np.dtype(KIND[a["componentType"]]), WIDE[a["type"]]
    at = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    step = v.get("byteStride", t.itemsize * w)
    rows = np.lib.stride_tricks.as_strided(np.frombuffer(b, np.uint8, offset=at)[:1], (a["count"], t.itemsize * w), (step, 1)) \
        if step != t.itemsize * w else np.frombuffer(b, np.uint8, a["count"] * t.itemsize * w, at).reshape(a["count"], -1)
    return np.ascontiguousarray(rows).view(t).reshape(a["count"], w)


def add(d, b, data, kind):
    data = np.asarray(data, np.float32).reshape(-1, WIDE[kind])
    while len(b) % 4:
        b.append(0)
    d["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": data.nbytes})
    b += data.tobytes()
    d["accessors"].append({"bufferView": len(d["bufferViews"]) - 1, "componentType": 5126, "count": len(data), "type": kind,
                           "min": data.min(0).tolist(), "max": data.max(0).tolist()})
    return len(d["accessors"]) - 1


# ---------------------------------------------------------------- pictures
def pictures(d, b, source, work, size, prefix=""):
    """Puts every picture of the model in `work`, no bigger than `size`, and points the model at them."""
    for i, im in enumerate(d.get("images", [])):
        if im.get("uri", "").startswith("data:"):
            name = prefix + (im.get("name") or f"picture{i}")
            path = os.path.join(work, "raw")
            open(path, "wb").write(base64.b64decode(im["uri"].split(",", 1)[1]))
        elif "uri" in im:
            path = os.path.join(source, im["uri"])
            name = os.path.splitext(os.path.basename(im["uri"]))[0]
        else:
            v = d["bufferViews"][im.pop("bufferView")]
            im.pop("mimeType", None)
            name = prefix + (im.get("name") or f"picture{i}")
            path = os.path.join(work, "raw")
            open(path, "wb").write(b[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]])
        p = Image.open(path)
        p.load()
        see_through = p.mode in ("RGBA", "LA", "P") and p.convert("RGBA").getextrema()[3][0] < 255
        p = p.convert("RGBA" if see_through else "RGB")
        if max(p.size) > size:
            k = size / max(p.size)
            p = p.resize((round(p.width * k), round(p.height * k)), Image.LANCZOS)
        im["uri"], im["name"] = name + (".png" if see_through else ".jpg"), name
        p.save(os.path.join(work, im["uri"]), **({} if see_through else {"quality": 92, "subsampling": 0}))
    raw = os.path.join(work, "raw")
    if os.path.exists(raw):
        os.remove(raw)


def thin(d, b, share, off):
    """Takes corners away like gltfpack does, but never where the picture would slide over the shape or its seams would melt:
    that tore the prints on street lights, containers and signs."""
    whole = bytes(b)
    for m in d["meshes"]:
        for p in m["primitives"]:
            a = p["attributes"]
            at, normal, uv = (numbers(d, whole, a[k]).astype(np.float32) for k in ("POSITION", "NORMAL", "TEXCOORD_0"))
            index = numbers(d, whole, p["indices"]).reshape(-1)
            size = float(np.ptp(at, axis=0).max())
            left = fewer(at, normal, uv, np.zeros((len(at), 4)), index, len(index) // 3 * share, off * size, 0, 3.0).astype(np.uint32)
            while len(b) % 4:
                b.append(0)
            d["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": left.nbytes})
            b += left.tobytes()
            d["accessors"].append({"bufferView": len(d["bufferViews"]) - 1, "componentType": 5125, "count": len(left), "type": "SCALAR"})
            p["indices"] = len(d["accessors"]) - 1


def pack(d, b, source, folder, name, what, prefix=""):
    """Simplifies the model and writes it as <folder>/<name>.gltf with its .bin and pictures."""
    before = sum(d["accessors"][p["indices"]]["count"] // 3 for m in d["meshes"] for p in m["primitives"])
    work = tempfile.mkdtemp()
    if what == "props":
        thin(d, b, KEEP[what], OFF[what])
    pictures(d, b, source, work, SIZE[what], prefix)
    d["buffers"] = [{"uri": "m.bin", "byteLength": len(b)}]
    open(os.path.join(work, "m.bin"), "wb").write(b)
    json.dump(d, open(os.path.join(work, "m.gltf"), "w"))
    os.makedirs(folder, exist_ok=True)
    out = os.path.join(folder, name + ".gltf")
    fewer = ["-si", str(KEEP[what]), "-se", str(OFF.get(what, 0.02))] if KEEP[what] < 1 and what != "props" else []
    subprocess.run(["node", ARGS.cli, "-i", os.path.join(work, "m.gltf"), "-o", out, *fewer, "-noq", "-kn", "-km", "-tr"], check=True)
    # -tr leaves the pictures alone, with a path to where they were: bring them along
    got = json.load(open(out))
    for im in got.get("images", []):
        file = os.path.basename(im["uri"])
        shutil.copy(os.path.join(work, file), os.path.join(folder, file))
        im["uri"] = file
    for m in got["meshes"]:
        for p in m["primitives"]:
            p["attributes"].pop("COLOR_1", None)        # only the Godot version uses these
            if "material" not in p:
                # glTFast lends every model without a material the same one, and only the first model imported gets to keep it:
                # the others come in broken ("did not import properly"). The game paints the power-ups gold itself
                looks = got.setdefault("materials", [])
                looks.append({"name": name, "pbrMetallicRoughness": {"baseColorFactor": [1, 0.72, 0.25, 1], "roughnessFactor": 0.3}})
                p["material"] = len(looks) - 1
    json.dump(got, open(out, "w"), separators=(",", ":"))
    seams(out)
    got = json.load(open(out))
    faces = sum(got["accessors"][p["indices"]]["count"] // 3 for m in got["meshes"] for p in m["primitives"])
    print(f"{name}: {before} -> {faces} triangles", flush=True)
    shutil.rmtree(work)
    return got


def seams(path):
    """Where a picture is laid mirrored on one side of an edge, the corners on that edge must not be shared. Unity works out one
    direction for the bumps of each corner, and a shared one is wrong for one of the sides: hard triangles in the light."""
    d, b = read(path)
    out, views, slots, changed = bytearray(), [], [], 0

    def put(data, a, target):
        while len(out) % 4:
            out.append(0)
        views.append({"buffer": 0, "byteOffset": len(out), "byteLength": data.nbytes, **({"target": target} if target else {})})
        out.extend(data.tobytes())
        a = {k: v for k, v in a.items() if k not in ("byteOffset", "min", "max")}
        a.update(bufferView=len(views) - 1, count=len(data))
        if a["type"] == "VEC3" and a["componentType"] == 5126:
            a.update(min=data.min(0).tolist(), max=data.max(0).tolist())
        slots.append(a)
        return len(slots) - 1

    done = {}
    keep = lambda i, target=None: done[i] if i in done else done.setdefault(i, put(numbers(d, b, i), d["accessors"][i], target))
    for m in d["meshes"]:
        for p in m["primitives"]:
            a = p["attributes"]
            look = d["materials"][p["material"]] if "material" in p else {}
            twins, faces = [], None
            if "normalTexture" in look and "TEXCOORD_0" in a and "TANGENT" not in a and "targets" not in p:
                faces = numbers(d, b, p["indices"]).astype(np.int64).reshape(-1, 3)
                uv = numbers(d, b, a["TEXCOORD_0"]).astype(float)[faces]
                one, two = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
                mirrored = one[:, 0] * two[:, 1] - two[:, 0] * one[:, 1] < 0
                count = d["accessors"][a["POSITION"]]["count"]
                twins = np.intersect1d(faces[mirrored], faces[~mirrored])
            if not len(twins):
                p["attributes"] = {k: keep(i, 34962) for k, i in a.items()}
                p["indices"] = keep(p["indices"], 34963)
                continue
            changed += len(twins)
            new = np.arange(count)
            new[twins] = count + np.arange(len(twins))
            faces[mirrored] = new[faces[mirrored]]
            p["attributes"] = {k: put(np.concatenate([(n := numbers(d, b, i)), n[twins]]), d["accessors"][i], 34962) for k, i in a.items()}
            wide = count + len(twins) > 65535
            p["indices"] = put(faces.reshape(-1, 1).astype(np.uint32 if wide else np.uint16),
                               {"type": "SCALAR", "componentType": 5125 if wide else 5123}, 34963)
    if not changed:
        return
    for s in d.get("skins", []):
        if "inverseBindMatrices" in s:
            s["inverseBindMatrices"] = keep(s["inverseBindMatrices"])
    for c in d.get("animations", []):
        for s in c["samplers"]:
            s["input"], s["output"] = times(d, slots, keep, s["input"]), keep(s["output"])
    d["accessors"], d["bufferViews"], d["buffers"] = slots, views, [{"uri": os.path.basename(path)[:-5] + ".bin", "byteLength": len(out)}]
    open(path[:-5] + ".bin", "wb").write(out)
    json.dump(d, open(path, "w"), separators=(",", ":"))
    print(f"{os.path.basename(path)}: {changed} corners on mirrored seams", flush=True)


def times(d, slots, keep, i):
    """The times of an animation have to say their first and last."""
    n = keep(i)
    slots[n].update({k: d["accessors"][i][k] for k in ("min", "max") if k in d["accessors"][i]})
    return n


def all_seams():
    for folder, _, files in os.walk(OUT):
        for f in sorted(files):
            if f.endswith(".gltf"):
                seams(os.path.join(folder, f))


# ---------------------------------------------------------------- the models
def guns():
    for g in GUNS:
        src = os.path.join(GAME, "assets", "guns")
        whole, b = read(os.path.join(src, g + ".gltf"))
        glass = lens(whole)
        got = pack(whole, b, src, os.path.join(OUT, "Resources", "Guns"), g, "guns")
        for n in got["nodes"]:
            if n["name"] == "Lens" and g in SCOPED:
                n.pop("mesh", None)
                n["translation"], n["scale"] = glass
            elif n["name"] == "Lens" and "mesh" not in n:
                raise SystemExit(f"{g} lost the glass its red dot is drawn on: lower OFF")
        json.dump(got, open(os.path.join(OUT, "Resources", "Guns", g + ".gltf"), "w"), separators=(",", ":"))


def lens(d):
    """The middle and the radius of the sight glass. A scope has its glass taken away, because the game draws its picture
    there, but it has to know where that is: then the empty Lens node carries these."""
    for n in d["nodes"]:
        if n["name"] == "Lens":
            a = d["accessors"][d["meshes"][n["mesh"]]["primitives"][0]["attributes"]["POSITION"]]
            low, high = np.array(a["min"]), np.array(a["max"])
            return ((low + high) / 2).tolist(), [float(high[0] - low[0]) / 2] * 3


def props():
    src = os.path.join(GAME, "assets", "props")
    for p in PROPS:
        pack(*read(os.path.join(src, p + ".gltf")), src, os.path.join(OUT, "Resources", "Props"), p, "props")


def things():
    """What you buy, use and pick up in zombies mode, and the pictures that go with it."""
    to = os.path.join(OUT, "Resources", "Things")
    for path, name in THINGS.items():
        src = os.path.join(GAME, "assets", path)
        pack(*read(src), os.path.dirname(src), to, name, "things", name + "_")
    cut(os.path.join(to, "box"), 0.272)
    for f in sorted(os.listdir(os.path.join(GAME, "assets", "perks"))) + sorted(os.listdir(os.path.join(GAME, "assets", "power_ups"))):
        if f.startswith(("sign_", "icon_")) and f.endswith(".png") or f.endswith("_icon.png"):
            folder = "perks" if f.startswith(("sign_", "icon_")) else "power_ups"
            p = Image.open(os.path.join(GAME, "assets", folder, f))
            p.thumbnail((512, 512), Image.LANCZOS)
            p.save(os.path.join(to, f))


def blank_timer(path):
    """The C4 was modelled with 00:30 on its timer. In Unity the game lights the numbers itself and counts down (FuseClock.cs), so the
    modelled ones go down into the case, where nobody sees them: they are the only parts that lie as a thin layer on the display."""
    g = json.load(open(path))
    a, i = g["accessors"][g["meshes"][0]["primitives"][0]["attributes"]["POSITION"]], g["accessors"][g["meshes"][0]["primitives"][0]["indices"]]
    va, vi = g["bufferViews"][a["bufferView"]], g["bufferViews"][i["bufferView"]]
    assert a["componentType"] == 5126 and i["componentType"] == 5123 and va.get("byteStride", 12) == 12, "c4.gltf isn't packed the way it was"
    name = os.path.join(os.path.dirname(path), g["buffers"][0]["uri"])
    b = bytearray(open(name, "rb").read())
    at = va.get("byteOffset", 0) + a.get("byteOffset", 0)
    P = np.frombuffer(bytes(b), "<f4", a["count"] * 3, at).reshape(-1, 3).copy()
    I = np.frombuffer(bytes(b), "<u2", i["count"], vi.get("byteOffset", 0) + i.get("byteOffset", 0)).reshape(-1, 3)
    known = {}
    same = [known.setdefault(tuple(np.round(p, 5)), len(known)) for p in P]        # corners at one place belong together
    root = list(range(len(known)))

    def find(x):
        while root[x] != x:
            root[x] = root[root[x]]
            x = root[x]
        return x
    for t in I:
        r = [find(same[k]) for k in t]
        root[r[1]] = root[r[2]] = r[0]
    parts = {}
    for k in range(len(P)):
        parts.setdefault(find(same[k]), []).append(k)
    moved = 0
    for part in parts.values():
        if P[part, 1].min() > 0.0668 and P[part, 1].max() < 0.0680:
            P[part, 1] -= 0.003
            moved += 1
    assert moved in (0, 11), f"the C4's timer has {moved} parts on its display, and not the 11 of 00:30"        # 0: done before
    b[at:at + a["count"] * 12] = P.astype("<f4").tobytes()
    open(name, "wb").write(b)


def raid():
    """What you search in the city and what stands around at home, and the pictures of everything you can carry."""
    src, to = os.path.join(GAME, "assets", "raid"), os.path.join(OUT, "Resources", "Raid")
    for name in RAID:
        pack(*read(os.path.join(src, name + ".gltf")), src, to, name, "raid")
        if name == "c4":
            blank_timer(os.path.join(to, name + ".gltf"))
        if name == "garage_door":
            runpy.run_path(os.path.join(GAME, "tools", "raid", "door_leaf.py"))["split"](os.path.join(to, name + ".gltf"))
    for f in sorted(os.listdir(os.path.join(src, "icons"))):
        if f.endswith(".png"):
            shutil.copy(os.path.join(src, "icons", f), os.path.join(to, "item_" + f))


def gate():
    """The garage doors of the home base."""
    src = os.path.join(GAME, "assets", "raid")
    pack(*read(os.path.join(src, "gate.gltf")), src, os.path.join(OUT, "Resources", "Raid"), "gate", "gate")


def shooting_range():
    src = os.path.join(GAME, "assets", "range")
    for f in sorted(os.listdir(src)):
        if f.endswith(".gltf"):
            pack(*read(os.path.join(src, f)), src, os.path.join(OUT, "Resources", "Range"), f[:-5], "range")


def cut(path, y):
    """Saws a model of one piece in two at this height: "Body" below, "Lid" above."""
    d, b = read(path + ".gltf")
    prim = d["meshes"][0]["primitives"][0]
    names = list(prim["attributes"])
    corners = np.hstack([numbers(d, b, prim["attributes"][n]) for n in names]).astype(np.float64)
    wide = [WIDE[d["accessors"][prim["attributes"][n]]["type"]] for n in names]
    up = sum(wide[:names.index("POSITION")]) + 1
    faces = corners[numbers(d, b, prim["indices"]).reshape(-1, 3).astype(int)]
    out, d["accessors"], d["bufferViews"], d["meshes"], d["nodes"] = bytearray(), [], [], [], []
    for name, side in (("Body", -1), ("Lid", 1)):
        kept = []
        for f in faces:
            high = (f[:, up] - y) * side
            shape = []
            for i in range(3):
                j = (i + 1) % 3
                if high[i] >= 0:
                    shape.append(f[i])
                if (high[i] >= 0) != (high[j] >= 0):
                    shape.append(f[i] + (f[j] - f[i]) * (high[i] / (high[i] - high[j])))
            kept += [p for i in range(1, len(shape) - 1) for p in (shape[0], shape[i], shape[i + 1])]
        points, which = np.unique(np.array(kept, np.float32), axis=0, return_inverse=True)
        at, parts = 0, {}
        for n, w in zip(names, wide):
            v = points[:, at:at + w]
            if n == "NORMAL":
                v = v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-6)
            parts[n] = add(d, out, v, "VEC%d" % w)
            at += w
        which = which.astype(np.uint16)
        d["bufferViews"].append({"buffer": 0, "byteOffset": len(out), "byteLength": which.nbytes})
        out += which.tobytes()
        d["accessors"].append({"bufferView": len(d["bufferViews"]) - 1, "componentType": 5123, "count": which.size, "type": "SCALAR"})
        d["meshes"].append({"name": name, "primitives": [dict(prim, attributes=parts, indices=len(d["accessors"]) - 1)]})
        d["nodes"].append({"name": name, "mesh": len(d["meshes"]) - 1})
    d["scenes"][0]["nodes"] = [0, 1]
    d["buffers"][0]["byteLength"] = len(out)
    open(path + ".bin", "wb").write(out)
    json.dump(d, open(path + ".gltf", "w"), separators=(",", ":"))


def city():
    """The buildings and streets of Downtown."""
    src = os.path.join(GAME, "assets", "downtown")
    for f in ["Street_4WayIntersection", "Street_4Lane", "Sidewalk_NoCurb_3m", "Sidewalk_Planter", "Building_Medium_2_001", "Building_Small_1",
              "Building_Large_2", "Prop_Bollard", "Prop_Planter_Single", "Prop_ManholeCover", "Prop_Drain"]:
        pack(*read(os.path.join(src, f + ".gltf")), src, os.path.join(OUT, "Downtown", "Models"), f, "map")
        if f.startswith(("Building", "Prop_Drain")):             # window arches, door steps and grates that share a place with a wall
            subprocess.run([sys.executable, os.path.join(HERE, "flicker.py"), "--fix", os.path.join(OUT, "Downtown", "Models", f + ".gltf")], check=True)


def surfaces():
    folder = os.path.join(OUT, "Range", "Surfaces")
    os.makedirs(folder, exist_ok=True)
    for name in SURFACES:
        for kind in ["albedo", "normal"]:
            p = Image.open(os.path.join(GAME, "assets", "surfaces", f"{name}_{kind}.jpg")).convert("RGB")
            p.thumbnail((2048, 2048), Image.LANCZOS)
            p.save(os.path.join(folder, f"{name}_{kind}.jpg"), quality=90, subsampling=0)


def people(names, what):
    src = os.path.join(GAME, "assets", "characters")
    for name, to in names.items():
        pack(*read(os.path.join(src, name + ".gltf")), src, os.path.join(OUT, "Resources", "Characters"), to, what)


FAR = {"Characters": (["soldier", "plo"], 0.14), "Guns": (GUNS, 0.08)}       # share of the triangles that are left of the copies in Unity


def far():
    """Very simple versions of people and their guns, for further away. They use the pictures of
    the full ones, and in the game their materials too (World/Far.cs)."""
    for what, (names, keep) in FAR.items():
        folder = os.path.join(OUT, "Resources", what)
        for name in names:
            work = tempfile.mkdtemp()
            d, b = read(os.path.join(folder, name + ".gltf"))
            for n in d["nodes"]:
                if n.get("name") in ("Lens", "Rounds"):
                    n.pop("mesh", None)                         # the glass, and cartridges you only see while loading
            before = sum(d["accessors"][p["indices"]]["count"] // 3 for m in d["meshes"] for p in m["primitives"])
            for im in d.get("images", []):
                shutil.copy(os.path.join(folder, im["uri"]), work)
            d["buffers"] = [{"uri": "m.bin", "byteLength": len(b)}]
            open(os.path.join(work, "m.bin"), "wb").write(b)
            json.dump(d, open(os.path.join(work, "m.gltf"), "w"))
            out = os.path.join(folder, name + "_far.gltf")
            subprocess.run(["node", ARGS.cli, "-i", os.path.join(work, "m.gltf"), "-o", out, "-si", str(keep), "-se", "0.02", "-sp", "-noq", "-km", "-tr",
                            *(["-kn"] if what == "Characters" else [])], check=True)
            got = json.load(open(out))
            for im in got.get("images", []):
                im["uri"] = os.path.basename(im["uri"])
            for m in got["meshes"]:
                for p in m["primitives"]:
                    p["attributes"].pop("COLOR_1", None)
            json.dump(got, open(out, "w"), separators=(",", ":"))
            seams(out)
            got = json.load(open(out))
            after = sum(got["accessors"][p["indices"]]["count"] // 3 for m in got["meshes"] for p in m["primitives"])
            print(f"{name}: {before} -> {after} triangles far away", flush=True)
            shutil.rmtree(work)


def zombies():
    src = os.path.join(GAME, "assets", "zombies")
    data = []
    for kind, tall in ZOMBIES.items():
        d, b = read(os.path.join(src, f"Zombie_{kind}.glb"))
        parts, height = hitboxes(d, b)
        bones = {n.get("name"): i for i, n in enumerate(d["nodes"])}
        d["animations"] = [a for a in d["animations"] if a["name"] in OWN_CLIPS]
        gaits = []
        for a in json.load(open(os.path.join(ARGS.animations, kind + ".json"))):
            times = add(d, b, np.linspace(0, a["length"], a["frames"] + 1), "SCALAR")
            clip = {"name": a["name"], "samplers": [], "channels": []}
            for t in a["tracks"]:
                clip["samplers"].append({"input": times, "interpolation": "LINEAR",
                                         "output": add(d, b, t["values"], "VEC4" if t["rotation"] else "VEC3")})
                clip["channels"].append({"sampler": len(clip["samplers"]) - 1, "target": {
                    "node": bones[t["bone"]], "path": "rotation" if t["rotation"] else "translation"}})
            d["animations"].append(clip)
            if "speed" in a["meta"]:
                gaits.append({"name": a["name"], "speed": a["meta"]["speed"], "steps": a["meta"].get("steps", [])})
        pack(d, b, src, os.path.join(OUT, "Resources", "Zombies"), kind, "zombies", kind + "_")
        data.append({"kind": kind, "scale": tall / height, "gaits": gaits, "parts": parts})
    save("zombies", {"zombies": data})


def part_of(b):
    """Which hitbox a bone's skin belongs to; the same table as _part_of in scripts/zombie.gd."""
    side = b[-2:] if b.endswith((".L", ".R")) else ""
    for start, part in [(("head", "jaw"), "head"), (("neck02", "neck03"), "neck02"), (("neck01",), "neck01"),
                        (("spine01", "spine02", "breast", "clavicle"), "spine01"), (("spine03", "spine04"), "spine04"),
                        (("spine05", "root", "pelvis"), "root"), (("shoulder01", "upperarm"), "upperarm02" + side),
                        (("lowerarm",), "lowerarm01" + side), (("wrist", "finger", "metacarpal"), "wrist" + side),
                        (("upperleg",), "upperleg02" + side), (("lowerleg",), "lowerleg01" + side), (("foot", "toe"), "foot" + side)]:
        if b.startswith(start):
            return part
    return ""


ZONE = {"head": "head", "neck02": "head", "neck01": "body", "spine01": "body", "spine04": "body", "root": "body"}


def hitboxes(d, b, most=48):
    """A tight shape around every body part, in the space of the bone it hangs on. Also how tall the model is."""
    rest, todo = {}, [(i, np.eye(4)) for i in d["scenes"][0]["nodes"]]
    while todo:
        i, m = todo.pop()
        rest[i] = m @ local(d["nodes"][i])
        todo += [(c, rest[i]) for c in d["nodes"][i].get("children", [])]
    named = {n.get("name"): i for i, n in enumerate(d["nodes"])}
    clouds, low, high = {}, 9.0, -9.0
    for n in d["nodes"]:
        if "skin" not in n:
            continue
        skin = d["skins"][n["skin"]]
        inverse = numbers(d, b, skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
        names = [d["nodes"][j]["name"] for j in skin["joints"]]
        for p in d["meshes"][n["mesh"]]["primitives"]:
            at = numbers(d, b, p["attributes"]["POSITION"])
            low, high = min(low, at[:, 1].min()), max(high, at[:, 1].max())
            weights = numbers(d, b, p["attributes"]["WEIGHTS_0"])
            joint = numbers(d, b, p["attributes"]["JOINTS_0"])[np.arange(len(at)), weights.argmax(1)]
            hair = "hair" in (d["meshes"][n["mesh"]].get("name", "") + n.get("name", "")).lower()
            for j in np.unique(joint):
                part = part_of(names[j])
                if part not in named:
                    continue
                move = np.linalg.inv(rest[named[part]]) @ rest[skin["joints"][j]] @ inverse[j]
                q = at[joint == j] @ move[:3, :3].T + move[:3, 3]
                if hair:                                  # long hair hangs past the shoulders: only what's on the skull counts
                    q = q[q[:, 1] >= 0] if part == "head" else q[:0]
                clouds.setdefault(part, []).append(q)
    out = []
    for part, q in clouds.items():
        q = np.concatenate(q)
        if len(q) < 12:
            continue
        q = q[ConvexHull(q).vertices]
        if len(q) > most:                                 # keep the furthest point in each of many directions
            y = 1 - 2 * (np.arange(most) + 0.5) / most
            a = np.arange(most) * np.pi * (3 - 5 ** 0.5)
            r = np.sqrt(1 - y * y)
            q = q[np.unique((np.stack([np.cos(a) * r, y, np.sin(a) * r], 1) @ q.T).argmax(1))]
        mid = q.mean(0)
        q = q + (q - mid) / np.linalg.norm(q - mid, axis=1, keepdims=True) * 0.008
        hull = ConvexHull(q)
        faces = []
        for f, plane in zip(hull.simplices, hull.equations):       # make them all face outwards
            i, j, k = f
            if np.dot(np.cross(q[j] - q[i], q[k] - q[i]), plane[:3]) < 0:
                j, k = k, j
            faces += [int(i), int(j), int(k)]
        out.append({"bone": part, "zone": ZONE.get(part, "limb"), "points": np.round(q, 4).ravel().tolist(), "faces": faces})
    return out, float(high - low)


def local(n):
    if "matrix" in n:
        return np.array(n["matrix"]).reshape(4, 4).T
    x, y, z, w = n.get("rotation", [0, 0, 0, 1])
    m = np.eye(4)
    m[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                          [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                          [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * np.array(n.get("scale", [1, 1, 1]))
    m[:3, 3] = n.get("translation", [0, 0, 0])
    return m


# ---------------------------------------------------------------- the rest
def sounds():
    src, to = os.path.join(GAME, "assets", "sounds"), os.path.join(OUT, "Resources", "Sounds")
    os.makedirs(to, exist_ok=True)
    for folder in [src, os.path.join(src, "guns")]:
        for f in sorted(os.listdir(folder)):
            if f.endswith(".wav"):
                shutil.copy(os.path.join(folder, f), os.path.join(to, f))
    shutil.copy(os.path.join(src, "guns", "CREDITS.md"), os.path.join(to, "CREDITS.md"))


def data():
    """How the hands hold every gun: the same numbers as in the Godot version, as lists that Unity can read."""
    src = os.path.join(GAME, "assets", "characters")
    grips = json.load(open(os.path.join(src, "grips.json"))) | json.load(open(os.path.join(src, "shell_grips.json"))) \
        | json.load(open(os.path.join(src, "stim_grips.json")))
    out = []
    for gun, holds in grips.items():
        poses = []
        for which, h in holds.items():
            if isinstance(h, dict):
                poses.append({"which": which, "wrist": h["wrist"], "bones": list(h["fingers"]),
                              "turns": [v for q in h["fingers"].values() for v in q]})
        out.append({"id": gun, "magLength": holds.get("mag_len", 0.15), "poses": poses})
    save("grips", {"guns": out})


def moves():
    """How a real person walks, jogs and sprints, and the shapes bullets hit on a soldier (the same for every look, to keep it fair)."""
    src = os.path.join(GAME, "assets", "characters")
    gaits = []
    for name, m in json.load(open(os.path.join(src, "moves.json"))).items():
        flat = {k: np.array(v).ravel().tolist() for k, v in m.items() if isinstance(v, list) and k != "knee"}
        gaits.append({"name": name, "stride": m["stride"], **flat})
    save("moves", {"gaits": gaits})
    save("soldier", {"parts": hitboxes(*read(os.path.join(src, "Soldier.gltf")))[0]})


def save(name, what):
    folder = os.path.join(OUT, "Resources", "Data")
    os.makedirs(folder, exist_ok=True)
    json.dump(what, open(os.path.join(folder, name + ".json"), "w"), separators=(",", ":"))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--gltfpack")
    ap.add_argument("--animations")
    ap.add_argument("what", nargs="*")
    ARGS = ap.parse_args()
    if ARGS.what == ["seams"]:
        all_seams()
        raise SystemExit
    if not ARGS.gltfpack:
        ap.error("--gltfpack is needed")
    ARGS.cli = next(p for p in [os.path.join(ARGS.gltfpack, x) for x in ("cli.js", "node_modules/gltfpack/cli.js")] if os.path.exists(p))
    JOBS = {"guns": guns, "zombies": zombies, "props": props, "things": things, "map": city, "surfaces": surfaces, "sounds": sounds, "data": data,
            "moves": moves, "raid": raid, "gate": gate, "range": shooting_range, "arms": lambda: people({"fp_arms": "arms", "plo_arms": "arms_plo"}, "arms"),
            "far": far,
            "soldiers": lambda: people({"Soldier": "soldier", "Plo": "plo", "armbands_blue": "armbands_blue"}, "soldiers")}
    for job in ARGS.what or JOBS:
        JOBS[job]()
    if not ARGS.what or {"soldiers", "far"} & set(ARGS.what):
        import armpits
        armpits.all_of(os.path.join(OUT, "Resources", "Characters"))        # jackets that don't stretch under a raised arm
