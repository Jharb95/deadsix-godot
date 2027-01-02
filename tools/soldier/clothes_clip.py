"""Measures where skin comes through clothes, in the game's own poses.

    python3 tools/soldier/clothes_clip.py FRAME.json [FRAME.json ...] [deep=0.002]

The frames are the ones `mini.dll clothes-picture FOLDER` writes: every skinned thing with where its bones are. Each body
and the clothes on it are put in that pose here, and every point of cloth that lies inside skin the game still draws
(skin under a piece is not drawn, see Wardrobe.Cover) is counted, with the bone of the skin it is in. No output line
for a piece means nothing comes through it.
"""
import json
import sys
from collections import Counter

import bpy  # noqa: F401  (brings mathutils)
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def load(path, prim):
    g = json.load(open(path))
    base = path.rsplit("/", 1)[0] + "/"
    bins = [open(base + b["uri"], "rb").read() for b in g["buffers"]]
    kinds = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
    sizes = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

    def read(i):
        a = g["accessors"][i]
        v = g["bufferViews"][a["bufferView"]]
        n = sizes[a["type"]]
        kind = np.dtype(kinds[a["componentType"]])
        start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        stride = v.get("byteStride", 0) or kind.itemsize * n
        raw = np.frombuffer(bins[v["buffer"]], np.uint8, stride * (a["count"] - 1) + kind.itemsize * n, start)
        rows = np.lib.stride_tricks.as_strided(raw, (a["count"], kind.itemsize * n), (stride, 1))
        return np.ascontiguousarray(rows).view(kind).reshape(a["count"], n)
    node = next(n for n in g["nodes"] if "skin" in n and "mesh" in n)
    skin = g["skins"][node["skin"]]
    names = [g["nodes"][j].get("name", "") for j in skin["joints"]]
    binds = read(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
    meshes = [n["mesh"] for n in g["nodes"] if "skin" in n and "mesh" in n]
    out = []
    for p in g["meshes"][meshes[prim] if prim < len(meshes) else meshes[0]]["primitives"]:
        at = p["attributes"]
        w = read(at["WEIGHTS_0"]).astype(float)
        if g["accessors"][at["WEIGHTS_0"]]["componentType"] != 5126:
            w /= np.iinfo(kinds[g["accessors"][at["WEIGHTS_0"]]["componentType"]]).max
        out.append((read(at["POSITION"]).astype(float), read(p["indices"]).reshape(-1, 3).astype(int), read(at["JOINTS_0"]).astype(int), w,
                    read(at["TEXCOORD_1"])[:, 0] if "TEXCOORD_1" in at else None))
    v = np.concatenate([o[0] for o in out])
    shift = np.cumsum([0] + [len(o[0]) for o in out[:-1]])
    f = np.concatenate([o[1] + s for o, s in zip(out, shift)])
    under = np.concatenate([o[4] if o[4] is not None else np.zeros(len(o[0])) for o in out])
    return v, f, np.concatenate([o[2] for o in out]), np.concatenate([o[3] for o in out]), under, names, binds


def posed(thing):
    path, prim = thing["from"].rsplit("#", 1)
    v, f, j, w, under, names, binds = load(path, int(prim))
    flip = np.diag([-1.0, 1, 1, 1])                                    # the game mirrors a glTF left to right
    mats = []
    for i, b in enumerate(thing["bones"]):
        m = np.eye(4)
        m[:3, 3] = b[0:3]
        m[:3, 0], m[:3, 1], m[:3, 2] = b[3:6], b[6:9], b[9:12]
        mats.append(m @ flip @ binds[i])
    mats = np.array(mats)
    h = np.c_[v, np.ones(len(v))]
    p = np.einsum("vk,vkab,vb->va", w, mats[j], h)[:, :3]
    return p, f[:, ::-1], under, names, j[np.arange(len(v)), w.argmax(1)]


def main():
    deep = next((float(a[5:]) for a in sys.argv[1:] if a.startswith("deep=")), 0.002)
    total = 0
    for path in [a for a in sys.argv[1:] if "=" not in a]:
        things = [t for t in json.load(open(path))["things"] if t["bones"] and t["from"]]
        who = -1
        for n, t in enumerate(things):
            if not t["name"].startswith("Body"):
                continue
            who += 1
            if len(t["bones"]) < 60:
                continue
            p, f, under, names, lead = posed(t)
            shown = ((under[f].round().astype(int) & t["hides"]) == 0).any(1)
            tree = BVHTree.FromPolygons([Vector(x) for x in p], f.tolist())
            fn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
            fn /= np.maximum(np.linalg.norm(fn, axis=1), 1e-12)[:, None]
            for c in things[n + 1:]:
                if c["name"].startswith(("Body", "Skin")):
                    break
                if c["name"] in ("Eyebrows", "Eyes") or c["name"].startswith("Hair") or "chain" in c["name"]:
                    continue
                q = posed(c)[0]
                bad = Counter()
                worst = 0.0
                for x in q:
                    at, _, i, d = tree.find_nearest(Vector(x), 0.08)
                    if at is None or not shown[i]:
                        continue
                    depth = -float((x - np.array(at)) @ fn[i])
                    if depth > deep and d > deep:
                        bad[names[lead[f[i, 0]]]] += 1
                        worst = max(worst, d)
                if bad:
                    total += sum(bad.values())
                    print(f"{path.rsplit('/', 1)[-1]:20s} body {who} {c['name']:8s} {sum(bad.values()):5d} points in skin, deepest {worst * 1000:4.1f} mm:",
                          ", ".join(f"{b} {k}" for b, k in bad.most_common(5)))
    print("points of cloth inside drawn skin:", total)


main()
