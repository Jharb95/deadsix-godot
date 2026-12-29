"""
First-person arms for a base body (build_base.py): the body's own skin from the shoulders down, on just the arm bones.

  python arms_from_body.py <Characters dir> <man|woman>

Reads <name>.gltf, writes <name>_arms.gltf and .bin next to it, with the same textures. Needs numpy.
"""
import json, os, sys
import numpy as np

FOLDER, NAME = sys.argv[1], sys.argv[2]
ARM = ("upperarm", "lowerarm", "wrist", "finger", "metacarpal")
KEEP = 0.5          # a corner belongs to the arm when this much of it follows arm bones
TYPES = {5120: "i1", 5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}

g = json.load(open(f"{FOLDER}/{NAME}.gltf"))
raw = open(f"{FOLDER}/{g['buffers'][0]['uri']}", "rb").read()


def read(i):
    a = g["accessors"][i]; v = g["bufferViews"][a["bufferView"]]
    assert "byteStride" not in v and "sparse" not in a
    start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    return np.frombuffer(raw, TYPES[a["componentType"]], a["count"] * WIDE[a["type"]], start).reshape(a["count"], -1)


def local(n):
    m = np.eye(4)
    if "matrix" in n:
        return np.array(n["matrix"], float).reshape(4, 4).T
    x, y, z, w = n.get("rotation", [0, 0, 0, 1])
    m[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                 [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                 [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    m[:3, :3] *= np.array(n.get("scale", [1, 1, 1]))
    m[:3, 3] = n.get("translation", [0, 0, 0])
    return m


def turn(m):
    """a rotation matrix as x, y, z, w"""
    m = m / np.linalg.norm(m, axis=0)
    w = np.sqrt(max(0, 1 + m[0, 0] + m[1, 1] + m[2, 2])) / 2
    if w > 1e-4:
        return [(m[2, 1] - m[1, 2]) / (4 * w), (m[0, 2] - m[2, 0]) / (4 * w), (m[1, 0] - m[0, 1]) / (4 * w), w]
    i = int(np.argmax(np.diag(m[:3, :3]))); j, k = (i + 1) % 3, (i + 2) % 3
    s = np.sqrt(1 + m[i, i] - m[j, j] - m[k, k]) * 2
    q = [0, 0, 0, 0]
    q[i], q[j], q[k], q[3] = s / 4, (m[j, i] + m[i, j]) / s, (m[k, i] + m[i, k]) / s, (m[k, j] - m[j, k]) / s
    return q


nodes = g["nodes"]
parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}


def world(i):
    return (world(parent[i]) if i in parent else np.eye(4)) @ local(nodes[i])


skin = g["skins"][0]
binds = read(skin["inverseBindMatrices"])
arm = [k for k, j in enumerate(skin["joints"]) if nodes[j]["name"].startswith(ARM)]
new_joint = {k: n for n, k in enumerate(arm)}                    # the body's joint -> the arms'
node_of = {skin["joints"][k]: n for k, n in new_joint.items()}  # the body's node -> the arms'

prim = next(m for m, n in ((g["meshes"][n["mesh"]], n) for n in nodes if "mesh" in n) if "Body" in n["name"] or m is g["meshes"][0])["primitives"][0]
at, normal, uv = (read(prim["attributes"][k]) for k in ("POSITION", "NORMAL", "TEXCOORD_0"))
joints, weights = read(prim["attributes"]["JOINTS_0"]).astype(int), read(prim["attributes"]["WEIGHTS_0"]).astype(float)
if weights.dtype != float or weights.max() > 1.5:
    weights = weights / weights.sum(1, keepdims=True)
faces = read(prim["indices"]).reshape(-1, 3).astype(int)

on_arm = np.isin(joints, arm)
kept = (weights * on_arm).sum(1) > KEEP
faces = faces[kept[faces].all(1)]
used = np.unique(faces)
slot = np.full(len(at), -1); slot[used] = np.arange(len(used))
faces = slot[faces]
w = (weights * on_arm)[used]; w /= w.sum(1, keepdims=True)
j = np.vectorize(lambda k: new_joint.get(k, 0))(joints[used]) * (w > 0)
w8 = np.round(w * 255).astype(int)
w8[np.arange(len(w8)), w8.argmax(1)] += 255 - w8.sum(1)          # they have to add up to exactly 255

out = bytearray(); views = []; accessors = []


def put(a, kind, comp, target=None, bounds=False):
    a = np.ascontiguousarray(a.astype(TYPES[comp]))
    while len(out) % 4: out.append(0)
    views.append({"buffer": 0, "byteOffset": len(out), "byteLength": a.nbytes, **({"target": target} if target else {})})
    acc = {"bufferView": len(views) - 1, "componentType": comp, "count": len(a), "type": kind}
    if comp == 5121 and kind == "VEC4" and target and a.max() > 48: acc["normalized"] = True
    if bounds: acc["min"], acc["max"] = a.min(0).tolist(), a.max(0).tolist()
    out.extend(a.tobytes()); accessors.append(acc)
    return len(accessors) - 1


attrs = {"POSITION": put(at[used], "VEC3", 5126, 34962, True), "NORMAL": put(normal[used], "VEC3", 5126, 34962),
         "TEXCOORD_0": put(uv[used], "VEC2", 5126, 34962), "JOINTS_0": put(j, "VEC4", 5121, 34962)}
attrs["WEIGHTS_0"] = put(w8, "VEC4", 5121, 34962); accessors[-1]["normalized"] = True
accessors[attrs["JOINTS_0"]].pop("normalized", None)
indices = put(faces.reshape(-1), "SCALAR", 5125 if len(used) > 65535 else 5123, 34963)
bind = put(binds[arm], "MAT4", 5126)

made = []
for k in arm:
    i = skin["joints"][k]; n = nodes[i]
    node = {"name": n["name"]}
    if parent.get(i) in node_of:
        node.update({key: n[key] for key in ("translation", "rotation") if key in n})
    else:                                   # the top of an arm: where it is in the whole body
        m = world(i)
        node["translation"], node["rotation"] = m[:3, 3].tolist(), [float(x) for x in turn(m[:3, :3])]
    kids = [node_of[c] for c in n.get("children", []) if c in node_of]
    if kids: node["children"] = kids
    made.append(node)
tops = [node_of[skin["joints"][k]] for k in arm if parent.get(skin["joints"][k]) not in node_of]
made.append({"name": "Skin", "mesh": 0, "skin": 0})
made.append({"name": "Armature", "children": [len(made) - 1] + tops})

mat = g["materials"][prim["material"]]
d = {"asset": {"version": "2.0"}, "buffers": [{"uri": f"{NAME}_arms.bin", "byteLength": len(out)}], "bufferViews": views, "accessors": accessors,
     "samplers": g["samplers"], "images": g["images"], "textures": g["textures"], "materials": [mat],
     "meshes": [{"primitives": [{"attributes": attrs, "indices": indices, "material": 0}]}],
     "skins": [{"name": "Armature", "joints": list(range(len(arm))), "inverseBindMatrices": bind}],
     "nodes": made, "scenes": [{"name": "Scene", "nodes": [len(made) - 1]}], "scene": 0}
open(f"{FOLDER}/{NAME}_arms.bin", "wb").write(out)
json.dump(d, open(f"{FOLDER}/{NAME}_arms.gltf", "w", newline="\n"), separators=(",", ":"))
print(NAME, "arms:", len(used), "corners,", len(faces), "faces,", len(arm), "bones")
