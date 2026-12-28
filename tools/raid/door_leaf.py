"""Cuts the red garage door of the Unity version loose from its frame, so that it can swing open.

    python tools/raid/door_leaf.py [unity/Assets/Resources/Raid/garage_door.gltf]

pack.py runs this by itself after it has made its lighter copy. The model is in one piece until then. Afterwards it has
  Frame   the frame, the doorstep and the sign
  Leaf    what swings; its middle (0, 0, 0) is the hinge, and it opens towards -z, away from the side with the sign
The other side of the door gets the same panels, handle and locks, and the hinges, which are on the side a door opens to.
"""
import json
import os
import sys

import numpy as np

HINGE = (-.498, 0, -.030)       # metres, in the model
FRONT, BACK = .034, -.018       # of the leaf itself, without panels and handles
HERE = os.path.dirname(os.path.abspath(__file__))
MODEL = os.path.join(HERE, "..", "..", "unity", "Assets", "Resources", "Raid", "garage_door.gltf")


def islands(points, faces):
    """A number for each corner: the same one for everything that hangs together."""
    _, same = np.unique(points.round(5), axis=0, return_inverse=True)
    same = same.ravel()
    up = list(range(same.max() + 1))

    def top(x):
        while up[x] != x:
            up[x] = up[up[x]]
            x = up[x]
        return x
    for a, b, c in same[faces]:
        up[top(b)] = top(a)
        up[top(c)] = top(a)
    return np.array([top(x) for x in same])


def split(path):
    d = json.load(open(path))
    if len(d["nodes"]) > 1:
        return print(os.path.basename(path), "is in two parts already")
    binary = os.path.join(os.path.dirname(path), d["buffers"][0]["uri"])
    raw = open(binary, "rb").read()

    def numbers(i):
        a = d["accessors"][i]
        v = d["bufferViews"][a["bufferView"]]
        kind, n = {5126: "f4", 5123: "u2", 5125: "u4"}[a["componentType"]], {"VEC3": 3, "VEC2": 2, "SCALAR": 1}[a["type"]]
        return np.frombuffer(raw, kind, a["count"] * n, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, n)
    p = d["meshes"][0]["primitives"][0]
    points, normals, uvs = (numbers(p["attributes"][k]) for k in ("POSITION", "NORMAL", "TEXCOORD_0"))
    faces = numbers(p["indices"]).reshape(-1, 3).astype(int)
    island = islands(points, faces)

    frame, leaf, both, hinges = [], [], [], []
    for k in np.unique(island):
        mine = points[island == k]
        lo, hi = mine.min(0), mine.max(0)
        if lo[1] > 2.1 or hi[1] < .02 or hi[0] - lo[0] > 1.05:
            frame.append(k)                             # the sign, the doorstep, the frame
        elif lo[0] < -.5:
            hinges.append(k)
        else:
            leaf.append(k)
            if lo[2] > BACK + .03:                      # sits on the front
                both.append(k)
    assert len(hinges) == 3 and len(leaf) - len(both) == 1, "the door has changed: look at its parts again"

    def take(which, other=False):
        f = faces[np.isin(island[faces[:, 0]], which)]
        used, f = np.unique(f, return_inverse=True)
        f = f.reshape(-1, 3)
        at, n = points[used].copy(), normals[used].copy()
        if other:                                       # the same on the other side
            at[:, 2] = FRONT + BACK - at[:, 2]
            n[:, 2] *= -1
            f = f[:, ::-1]
        return at, n, uvs[used], f

    def together(parts):
        start = np.cumsum([0] + [len(x[0]) for x in parts])
        return [np.concatenate([x[i] for x in parts]) for i in range(3)] + [np.concatenate([x[3] + s for x, s in zip(parts, start)])]
    a = together([take(frame)])
    b = together([take(leaf), take(both, True), take(hinges, True)])
    b[0] = b[0] - np.array(HINGE, "f4")

    out, views, accessors, meshes = bytearray(), [], [], []

    def put(x, kind, target, box=False):
        x = np.ascontiguousarray(x, {5126: "<f4", 5123: "<u2"}[kind])
        views.append({"buffer": 0, "byteOffset": len(out), "byteLength": x.nbytes, "target": target})
        accessors.append({"bufferView": len(views) - 1, "componentType": kind, "count": x.size if x.shape[1] == 3 and kind == 5123 else len(x),
                          "type": "SCALAR" if kind == 5123 else f"VEC{x.shape[1]}"})
        if box:
            accessors[-1].update(min=x.min(0).tolist(), max=x.max(0).tolist())
        out.extend(x.tobytes() + b"\0" * (-x.nbytes % 4))
        return len(accessors) - 1
    for name, (at, n, uv, f) in (("Frame", a), ("Leaf", b)):
        assert len(at) < 65536
        meshes.append({"name": name, "primitives": [{"attributes": {"POSITION": put(at, 5126, 34962, True), "NORMAL": put(n, 5126, 34962), "TEXCOORD_0": put(uv, 5126, 34962)},
                                                     "indices": put(f, 5123, 34963), "material": p["material"]}]})
        print(f"{name}: {len(f)} triangles, {at.min(0).round(3)} to {at.max(0).round(3)}")
    d.update(meshes=meshes, accessors=accessors, bufferViews=views, nodes=[{"name": "Frame", "mesh": 0}, {"name": "Leaf", "mesh": 1, "translation": list(HINGE)}])
    d["scenes"][0]["nodes"] = [0, 1]
    d["buffers"][0]["byteLength"] = len(out)
    open(binary, "wb").write(out)
    json.dump(d, open(path, "w"), separators=(",", ":"))


if __name__ == "__main__":
    split(sys.argv[1] if len(sys.argv) > 1 else MODEL)
