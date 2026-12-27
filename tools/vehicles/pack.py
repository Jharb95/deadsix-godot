"""Turns the built vehicles into the game's files: a "Near" and a lighter "Far" version in one glTF, sharing one set of pictures.
   python3 tools/vehicles/pack.py <folder with npz> <meshoptimizer folder> <out folder> kind ...
   near = about 42,000 triangles, far = about 2,700. Needs `npm install meshoptimizer` in the meshoptimizer folder."""
import json, os, struct, subprocess, sys, tempfile
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
# two-sided, so that no thin edge turns into a hole from an odd angle
MATS = {"paint": {"name": "Paint", "doubleSided": True, "pbrMetallicRoughness": {"baseColorFactor": [.8, .8, .8, 1], "baseColorTexture": {"index": 5}, "metallicRoughnessTexture": {"index": 6}}},
        "parts": {"name": "Parts", "doubleSided": True, "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicRoughnessTexture": {"index": 1}}, "normalTexture": {"index": 2}},
        "glass": {"name": "Glass", "alphaMode": "BLEND", "pbrMetallicRoughness": {"baseColorTexture": {"index": 3}, "metallicRoughnessTexture": {"index": 4}}},
        "plate": {"name": "Plate", "pbrMetallicRoughness": {"baseColorTexture": {"index": 7}, "metallicFactor": 0, "roughnessFactor": .45}}}
IMAGES = ["vehicle_albedo.jpg", "vehicle_orm.jpg", "vehicle_normal.jpg", "vehicle_glass.png", "vehicle_glass_orm.png", "car_%s_paint.jpg", "car_%s_paint_orm.jpg", "plate_0.jpg"]
BUDGET = {"near": 42000, "far": 2700}


def lighter(tool, d, budget):
    """Fewer triangles where the shape is plain. All materials go in as one mesh, so nothing tears along the borders between them.
    The skin gets as much as the budget leaves; the lining of the cabin is only seen through the glass, so it gets little."""
    work = tempfile.mkdtemp(); names = {k[:-2] for k in d}; info = []; out = {m: [] for m in MATS}; sets = {}; res = {}
    for g in ("shade", "skin", "lining", "wheel", "fixed"):          # the shade first, so that glass is drawn over it
        V, F, o = [], [], 0
        for i, m in enumerate(MATS):
            k = f"{m}@{g}"
            if k not in names: continue
            V.append(np.concatenate([d[k + "_v"], d[k + "_n"], d[k + "_u"], np.full((len(d[k + "_v"]), 1), i)], 1)); F.append(d[k + "_f"] + o); o += len(V[-1])
        if not V: continue
        v, f = np.concatenate(V), np.concatenate(F); v[:, :3] = np.round(v[:, :3], 5) + 0.; _, at, inv = np.unique(np.concatenate([np.round(v[:, :3], 5), np.round(v[:, 3:6], 2), np.round(v[:, 6:8], 3), v[:, 8:]], 1), axis=0, return_index=True, return_inverse=True)
        v = v[at]; f = inv.ravel()[f]; f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]; use, f = np.unique(f, return_inverse=True); v = v[use]; f = f.reshape(-1, 3); sets[g] = v, f          # leftover points would hold the others in place
        if g in ("skin", "lining"): open(f"{work}/{g}.bin", "wb").write(v.astype("<f4").tobytes() + f.astype("<u4").tobytes()); info.append([g, len(v), len(f)])
    if os.environ.get("KEEP_WORK"): print(work, info)
    fixed = {g: len(sets[g][1]) for g in ("wheel", "fixed") if g in sets}
    print("  made light:", fixed, end="  ", flush=True); subprocess.run(["node", f"{HERE}/lighter.mjs", tool, work, json.dumps(info), str(budget - sum(fixed.values())), str(budget)], check=True)
    for g, (v, f) in sets.items():
        if g in ("skin", "lining"): f = np.frombuffer(open(f"{work}/{g}.out", "rb").read(), "<u4").reshape(-1, 3)
        for i, m in enumerate(MATS): out[m].append((v, f[v[f[:, 0], 8] == i]))
    for m, l in out.items():
        V, F, o = [], [], 0
        for v, f in l:
            if len(f): use, i = np.unique(f, return_inverse=True); V.append(v[use]); F.append(i.reshape(-1, 3) + o); o += len(use)
        if V: a = np.concatenate(V); res.update({m + "_v": a[:, :3], m + "_n": a[:, 3:6], m + "_u": a[:, 6:8], m + "_f": np.concatenate(F)})
    return res


def write(path, kind, levels):
    """x forward, y left, z up becomes the game's glTF: +z forward, +y up."""
    b = bytearray(); g = {"asset": {"version": "2.0", "generator": "tools/vehicles"}, "scene": 0, "scenes": [{"nodes": []}], "nodes": [], "meshes": [], "accessors": [], "bufferViews": [], "materials": list(MATS.values()),
                          "images": [{"uri": i % kind if "%" in i else i} for i in IMAGES], "textures": [{"source": i, "sampler": 0} for i in range(len(IMAGES))], "samplers": [{"magFilter": 9729, "minFilter": 9987, "wrapS": 33071, "wrapT": 33071}]}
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
        lv = {}
        for name, b in BUDGET.items(): lv[name.capitalize()] = lighter(tool, dict(np.load(f"{src}/{k}" + ("" if name == "near" else "_plain") + ".npz")), b); np.savez(f"{src}/{k}_{name}.npz", **lv[name.capitalize()])
        write(f"{out}/car_{k}.gltf", k, lv); print(k, {n: {m: len(q[m + "_f"]) for m in MATS if m + "_f" in q} for n, q in lv.items()}, os.path.getsize(f"{out}/car_{k}.bin") // 1024, "KB", flush=True)
