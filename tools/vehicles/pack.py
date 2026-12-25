"""Turns the built vehicles into the game's files: a "Near" and a lighter "Far" version in one glTF, sharing one set of pictures.
   python3 tools/vehicles/pack.py <folder with npz> <gltfpack folder> <out folder> kind ...
   near = about 24,000 triangles, far = about 1,500. Needs `npm install gltfpack meshoptimizer` in the gltfpack folder."""
import json, os, struct, subprocess, sys, tempfile
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
MATS = {"paint": {"name": "Paint", "pbrMetallicRoughness": {"baseColorFactor": [.8, .8, .8, 1], "metallicFactor": .25, "roughnessFactor": .28}},
        "parts": {"name": "Parts", "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicRoughnessTexture": {"index": 1}}, "normalTexture": {"index": 2}},
        "glass": {"name": "Glass", "alphaMode": "BLEND", "pbrMetallicRoughness": {"baseColorTexture": {"index": 3}, "metallicFactor": 0, "roughnessFactor": .05}}}
IMAGES = ["vehicle_albedo.jpg", "vehicle_orm.jpg", "vehicle_normal.jpg", "vehicle_glass.png"]
BUDGET = {"near": 24000, "far": 1500}


def lighter(tool, d, budget):
    """Fewer triangles where the shape is plain. Runs meshoptimizer over all materials with one shared error limit."""
    work = tempfile.mkdtemp(); info = []
    for m in MATS:
        if m + "_v" not in d: continue
        v, n, u, f = d[m + "_v"].astype("<f4"), d[m + "_n"].astype("<f4"), d[m + "_u"].astype("<f4"), d[m + "_f"].astype("<u4")
        key = np.concatenate([np.round(v, 5), np.round(n, 2), np.round(u, 4)], 1); _, at, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); v, n, u, f = v[at], n[at], u[at], inv.ravel()[f].astype("<u4")
        f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]; open(f"{work}/{m}.bin", "wb").write(v.tobytes() + n.tobytes() + u.tobytes() + f.tobytes()); info.append([m, len(v), len(f)])
    subprocess.run(["node", f"{HERE}/lighter.mjs", tool, work, json.dumps(info), str(budget)], check=True); out = {}
    for m, k, _ in info:
        raw = open(f"{work}/{m}.out", "rb").read(); f = np.frombuffer(raw, "<u4").reshape(-1, 3); a = np.frombuffer(open(f"{work}/{m}.bin", "rb").read(), "<f4", k * 8); v, n, u = a[:k * 3].reshape(-1, 3), a[k * 3:k * 6].reshape(-1, 3), a[k * 6:].reshape(-1, 2)
        use, i = np.unique(f, return_inverse=True); out.update({m + "_v": v[use], m + "_n": n[use], m + "_u": u[use], m + "_f": i.reshape(-1, 3)})
    return out


def write(path, levels):
    """x forward, y left, z up becomes the game's glTF: +z forward, +y up."""
    b = bytearray(); g = {"asset": {"version": "2.0", "generator": "tools/vehicles"}, "scene": 0, "scenes": [{"nodes": []}], "nodes": [], "meshes": [], "accessors": [], "bufferViews": [], "materials": list(MATS.values()),
                          "images": [{"uri": i} for i in IMAGES], "textures": [{"source": i, "sampler": 0} for i in range(4)], "samplers": [{"magFilter": 9729, "minFilter": 9987, "wrapS": 33071, "wrapT": 33071}]}
    def put(a, kind, target, comp):
        while len(b) % 4: b.append(0)
        g["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": a.nbytes, "target": target}); b.extend(a.tobytes()); acc = {"bufferView": len(g["bufferViews"]) - 1, "componentType": comp, "count": a.size if kind == "SCALAR" else len(a), "type": kind}
        if kind == "VEC3": acc.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        g["accessors"].append(acc); return len(g["accessors"]) - 1
    for name, d in levels.items():
        pr = []
        for i, m in enumerate(MATS):
            if m + "_v" not in d or not len(d[m + "_f"]): continue
            q = lambda a: np.stack([a[:, 1], a[:, 2], a[:, 0]], 1).astype("<f4"); v, n, f = q(d[m + "_v"]), q(d[m + "_n"]), d[m + "_f"]; n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); small = len(v) < 65535
            pr.append({"attributes": {"POSITION": put(v, "VEC3", 34962, 5126), "NORMAL": put(n, "VEC3", 34962, 5126), "TEXCOORD_0": put(d[m + "_u"].astype("<f4"), "VEC2", 34962, 5126)}, "indices": put(f.ravel().astype("<u2" if small else "<u4"), "SCALAR", 34963, 5123 if small else 5125), "material": i})
        g["meshes"].append({"name": name, "primitives": pr}); g["nodes"].append({"name": name, "mesh": len(g["meshes"]) - 1}); g["scenes"][0]["nodes"].append(len(g["nodes"]) - 1)
    g["buffers"] = [{"uri": os.path.basename(path)[:-5] + ".bin", "byteLength": len(b)}]; json.dump(g, open(path, "w"), separators=(",", ":")); open(path[:-5] + ".bin", "wb").write(b)


if __name__ == "__main__":
    src, tool, out = sys.argv[1:4]; os.makedirs(out, exist_ok=True)
    for k in sys.argv[4:]:
        d = dict(np.load(f"{src}/{k}.npz")); lv = {}
        for name, b in BUDGET.items(): lv[name.capitalize()] = lighter(tool, d if name == "near" else lv["Near"], b); np.savez(f"{src}/{k}_{name}.npz", **lv[name.capitalize()])
        write(f"{out}/{k}.gltf", lv); print(k, {n: {m: len(q[m + "_f"]) for m in MATS if m + "_f" in q} for n, q in lv.items()}, os.path.getsize(f"{out}/{k}.bin") // 1024, "KB", flush=True)
