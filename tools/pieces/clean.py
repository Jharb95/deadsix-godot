"""
Takes out triangles that are so thin they have no area. They can't be seen, but the graphics card can't work out
which way they face and draws a glowing white dot there.
  python3 tools/pieces/clean.py model.gltf ...
"""
import json, os, sys
import numpy as np


def clean(path):
    d = json.load(open(path))
    if d["buffers"][0]["uri"].startswith("data:"):
        return                      # not one of ours
    b_path = os.path.join(os.path.dirname(path), d["buffers"][0]["uri"])
    b = bytearray(open(b_path, "rb").read())
    kinds = {5126: np.float32, 5123: np.uint16, 5125: np.uint32}

    def read(i):
        a = d["accessors"][i]
        v = d["bufferViews"][a["bufferView"]]
        n = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
        at = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(bytes(b), kinds[a["componentType"]], a["count"] * n, at).reshape(-1, n), at

    out = 0
    for m in d["meshes"]:
        for p in m["primitives"]:
            pos, uv = read(p["attributes"]["POSITION"])[0], read(p["attributes"]["TEXCOORD_0"])[0].astype(np.float64)
            tri, at = read(p["indices"])
            tri = tri.reshape(-1, 3)
            area = np.linalg.norm(np.cross(pos[tri[:, 1]] - pos[tri[:, 0]], pos[tri[:, 2]] - pos[tri[:, 0]]), axis=1)
            e, f = uv[tri[:, 1]] - uv[tri[:, 0]], uv[tri[:, 2]] - uv[tri[:, 0]]
            keep = (area > 1e-11) & (np.abs(e[:, 0] * f[:, 1] - e[:, 1] * f[:, 0]) > 1e-12)
            if keep.all():
                continue
            left = tri[keep].tobytes()
            b[at:at + len(left)] = left
            d["accessors"][p["indices"]]["count"] = int(keep.sum()) * 3
            d["bufferViews"][d["accessors"][p["indices"]]["bufferView"]]["byteLength"] = len(left)
            out += int((~keep).sum())
    if out:
        open(b_path, "wb").write(b)
        json.dump(d, open(path, "w"), indent=1)
        print("CLEANED", path, out, "triangles without area")


if __name__ == "__main__":
    for f in sys.argv[1:]:
        clean(f)
