"""Makes the bullets in a gun's magazine their own part, "Rounds", so an empty magazine can hide them.

    python tools/guns/split_rounds.py [gun ...]        (build.py runs it after every full build)

The bullets are the separate brass, copper and red-shell pieces of the "Mag" part. Only the .gltf is
rewritten and the list of triangles put in another order: shapes and textures stay the same.
"""
import glob, hashlib, json, os, sys
import numpy as np
from PIL import Image

GUNS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "guns")


def pieces(tri, count):
    """A number for every triangle: which connected piece it belongs to."""
    up = np.arange(count)
    while True:
        low = up[tri].min(1)
        new = up.copy()
        for k in range(3):
            np.minimum.at(new, tri[:, k], low)
        new = new[new]
        if (new == up).all():
            return up[tri[:, 0]]
        up = new


def split(name):
    path = os.path.join(GUNS, name + ".gltf")
    g = json.load(open(path))
    mag = next((n for n in g["nodes"] if n.get("name") == "Mag"), None)
    if mag is None or any(n.get("name") == "Rounds" for n in g["nodes"]):
        return "nothing to do"
    bin_path = os.path.join(GUNS, g["buffers"][0]["uri"])
    data = bytearray(open(bin_path, "rb").read())
    prim = g["meshes"][mag["mesh"]]["primitives"][0]

    def read(i):
        a = g["accessors"][i]
        v = g["bufferViews"][a["bufferView"]]
        start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        size = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
        kind = {5126: "<f4", 5123: "<u2", 5125: "<u4"}[a["componentType"]]
        return np.frombuffer(bytes(data), kind, a["count"] * size, start).reshape(-1, size), start

    points = read(prim["attributes"]["POSITION"])[0]
    uv = read(prim["attributes"]["TEXCOORD_0"])[0]
    index, start = read(prim["indices"])
    tri = index.reshape(-1, 3)
    _, weld = np.unique(points.round(5), axis=0, return_inverse=True)
    piece = pieces(weld.ravel()[tri.astype(int)], len(points))
    image = Image.open(os.path.join(GUNS, name + "_albedo.jpg")).convert("RGB").resize((1024, 1024))
    colour = np.asarray(image).astype(float)
    at = (uv[tri.astype(int)].mean(1) % 1 * 1023).astype(int)
    colour = colour[at[:, 1], at[:, 0]]
    loose = np.zeros(len(tri), bool)
    for p in np.unique(piece):
        r, _, b = colour[piece == p].mean(0)
        loose[piece == p] = r > 90 and b / r < 0.6          # brass, copper or red plastic
    if not loose.any():
        return "no bullets to be seen"
    new = np.concatenate([tri[~loose], tri[loose]]).astype(index.dtype).tobytes()
    data[start:start + len(new)] = new
    first = g["accessors"][prim["indices"]]
    keep = int((~loose).sum()) * 3
    second = dict(first, count=first["count"] - keep, byteOffset=first.get("byteOffset", 0) + keep * index.dtype.itemsize)
    for a in (first, second):
        a.pop("min", None)
        a.pop("max", None)
    first["count"] = keep
    g["accessors"].append(second)
    g["meshes"].append({"name": "Rounds", "primitives": [dict(prim, indices=len(g["accessors"]) - 1)]})
    g["nodes"].append({"name": "Rounds", "mesh": len(g["meshes"]) - 1})
    mag.setdefault("children", []).append(len(g["nodes"]) - 1)
    open(bin_path, "wb").write(data)
    g["asset"].setdefault("extras", {})["geometry"] = hashlib.md5(data).hexdigest()      # so Godot notices the new .bin
    json.dump(g, open(path, "w"), indent=1)
    return "%d triangles of bullets" % loose.sum()


if __name__ == "__main__":
    for gun in sys.argv[1:] or sorted(os.path.basename(f)[:-5] for f in glob.glob(os.path.join(GUNS, "*.gltf"))):
        print(gun, split(gun))
