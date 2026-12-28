"""Turns what build.py made into the game's files: Resources/Cars/<kind>.gltf and .bin, with a node for every part that moves (see Car.cs).
   python3 tools/cars/pack.py <folder with npz> <folder with node_modules> <out folder> kind ...
Needs `npm install meshoptimizer`. About 90,000 triangles up close and 6,000 from afar."""
import json, os, shutil, subprocess, sys, tempfile
import numpy as np
from e30 import dress
from wheels import drive_ready, shade_apart
HERE = os.path.dirname(os.path.abspath(__file__))
PIC = ["cars_parts_albedo.jpg", "cars_parts_orm.jpg", "cars_parts_normal.jpg", "cars_parts_glass.png", "cars_parts_glass_orm.png", "cars_panel.jpg", "cars_grain_normal.jpg", "cars_cloth.jpg", "cars_cloth_normal.jpg", "cars_carpet.jpg", "cars_carpet_normal.jpg", "cars_mesh.jpg", "cars_mesh_normal.jpg"]
T = lambda n: {"index": PIC.index(n)}
def plain(name, color, rough, metal=0, pic=None, bumps=None, **k):
    m = {"name": name, "doubleSided": True, "pbrMetallicRoughness": {"baseColorFactor": [*color, 1], "metallicFactor": metal, "roughnessFactor": rough}, **k}
    if pic: m["pbrMetallicRoughness"]["baseColorTexture"] = T(pic)
    if bumps: m["normalTexture"] = T(bumps)
    return m
def materials(kind):
    metal, rough = {"hoshi": (.45, .26)}.get(kind, (.08, .17)); cloth = {"falke": (.10, .10, .105), "hoshi": (.075, .078, .088), "kaze": (.085, .085, .09)}[kind]; roof = {"falke": (.42, .41, .38), "hoshi": (.15, .15, .15), "kaze": (.16, .16, .165)}[kind]
    return {"paint": plain("Paint", (.8, .8, .8), rough, metal), "parts": {"name": "Parts", "doubleSided": True, "pbrMetallicRoughness": {"baseColorTexture": T(PIC[0]), "metallicRoughnessTexture": T(PIC[1])}, "normalTexture": T(PIC[2])},
            "grain": plain("Grain", (.036, .036, .038), .62, bumps="cars_grain_normal.jpg"), "cloth": plain("Cloth", cloth, .92, pic="cars_cloth.jpg", bumps="cars_cloth_normal.jpg"), "carpet": plain("Carpet", (.055, .055, .058), 1, pic="cars_carpet.jpg", bumps="cars_carpet_normal.jpg"),
            "mesh": plain("Mesh", (1, 1, 1), .45, pic="cars_mesh.jpg", bumps="cars_mesh_normal.jpg"), "sky": plain("Headliner", roof, .95, bumps="cars_cloth_normal.jpg"), "panel": plain("Panel", (1, 1, 1), .4, pic="cars_panel.jpg", emissiveTexture=T("cars_panel.jpg"), emissiveFactor=[.45, .45, .45]),
            "glass": {"name": "Glass", "alphaMode": "BLEND", "pbrMetallicRoughness": {"baseColorTexture": T(PIC[3]), "metallicRoughnessTexture": T(PIC[4])}}}
# how many triangles a group may have at most, and how far it may move: (near), (far)
LIMIT = {"skin": ((38000, .0006), (2600, .06)), "lining": ((3000, .006), None), "frame": ((2500, .002), None), "soft": ((21000, .0012), None), "big": (None, (1500, .02)), "wheel": (None, (1000, .02))}
DOOR = {"skin": (8000, .0006), "lining": (900, .006), "frame": (1200, .002), "soft": (4200, .0014)}


def whole(v, f, least=2e-4):
    """Leaves out loose crumbs: patches smaller than 2 square centimeters."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    _, i = np.unique(np.round(v, 4), axis=0, return_inverse=True); g = i.ravel()[f]; n = g.max() + 1; c = connected_components(coo_matrix((np.ones(2 * len(g)), (np.r_[g[:, 0], g[:, 1]], np.r_[g[:, 1], g[:, 2]])), (n, n)), False)[1][g[:, 0]]
    a = np.linalg.norm(np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]), axis=1) / 2; return np.bincount(c, a)[c] > least


def lighter(tool, d, far):
    """Fewer triangles where the shape is plain; every group of every part on its own, all its materials together so nothing tears."""
    mats = list(materials("falke")); work = tempfile.mkdtemp(); sets = {}; info = []
    names = [k[:-2] for k in d if k.endswith("_v")]; order = {"shade": 0, "skin": 1}
    for node, g in sorted({(k.split("|")[0], k.split("@")[1]) for k in names}, key=lambda q: (order.get(q[1], 2), q)):
        V, F, o = [], [], 0
        for i, m in enumerate(mats):
            k = f"{node}|{m}@{g}"
            if k not in names: continue
            V.append(np.concatenate([d[k + "_v"], d[k + "_n"], d[k + "_u"], np.full((len(d[k + "_v"]), 1), i)], 1)); F.append(d[k + "_f"] + o); o += len(V[-1])
        v, f = np.concatenate(V), np.concatenate(F); v[:, :3] = np.round(v[:, :3], 5) + 0.; _, at, inv = np.unique(np.concatenate([np.round(v[:, :3], 5), np.round(v[:, 3:6], 2), np.round(v[:, 6:8], 3), v[:, 8:]], 1), axis=0, return_index=True, return_inverse=True)
        v = v[at]; f = inv.ravel()[f]; f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]; use, f = np.unique(f, return_inverse=True); v, f = v[use], f.reshape(-1, 3); sets[node, g] = v, f
        lim = LIMIT.get(g, (None, None))[far]; lim = DOOR.get(g, lim) if node.startswith("Door") else lim
        if lim: n = f"{node}-{g}"; open(f"{work}/{n}.bin", "wb").write(v.astype("<f4").tobytes() + f.astype("<u4").tobytes()); info.append([n, len(v), len(f), min(lim[0], len(f)), lim[1]])
    subprocess.run(["node", f"{HERE}/lighter.mjs", tool, work, json.dumps(info)], check=True); out = {}
    for (node, g), (v, f) in sets.items():
        if os.path.exists(f"{work}/{node}-{g}.out"): f = np.frombuffer(open(f"{work}/{node}-{g}.out", "rb").read(), "<u4").reshape(-1, 3)
        for i, m in enumerate(mats):
            q = f[v[f[:, 0], 8] == i]
            if len(q):          # a triangle has to face the way its light does, or it's lit from behind
                w = v[q]; back = (np.cross(w[:, 1, :3] - w[:, 0, :3], w[:, 2, :3] - w[:, 0, :3]) * w[:, :, 3:6].mean(1)).sum(1) < 0; q = np.where(back[:, None], q[:, ::-1], q)
            if len(q) and not far and g in ("skin", "lining") and m in ("paint", "sky", "grain"): q = q[whole(v[:, :3], q)]
            if len(q): use, j = np.unique(q, return_inverse=True); out.setdefault((node, m), []).append((v[use], j.reshape(-1, 3)))
    return {k: (np.concatenate([v for v, _ in l]), np.concatenate([f + o for (_, f), o in zip(l, np.cumsum([0] + [len(v) for v, _ in l]))])) for k, l in out.items()}


def write(path, kind, near, far, pivots, driver):
    """x forward, y left, z up becomes the game's glTF: +z forward, +y up, +x left."""
    mats = materials(kind); keys = list(mats); b = bytearray(); swap = lambda a: np.stack([a[:, 1], a[:, 2], a[:, 0]], 1)
    g = {"asset": {"version": "2.0", "generator": "tools/cars"}, "scene": 0, "scenes": [{"nodes": []}], "nodes": [], "meshes": [], "accessors": [], "bufferViews": [], "materials": list(mats.values()), "images": [{"uri": p} for p in PIC],
         "textures": [{"source": i, "sampler": int(i > 5)} for i in range(len(PIC))], "samplers": [{"magFilter": 9729, "minFilter": 9987, "wrapS": w, "wrapT": w} for w in (33071, 10497)]}
    def put(a, kind_, target, comp):
        while len(b) % 4: b.append(0)
        g["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": a.nbytes, "target": target}); b.extend(a.tobytes()); acc = {"bufferView": len(g["bufferViews"]) - 1, "componentType": comp, "count": a.size if kind_ == "SCALAR" else len(a), "type": kind_}
        if kind_ == "VEC3": acc.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        g["accessors"].append(acc); return len(g["accessors"]) - 1
    def mesh(name, sets, at, flip):
        pr = []
        for m in keys:
            if m not in sets: continue
            v, f = sets[m]; s = np.array([1, -1, 1]) if flip else np.ones(3); q = swap((v[:, :3] - at) * s).astype("<f4"); n = swap(v[:, 3:6] * s).astype("<f4"); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); f = f[:, ::-1] if flip else f; small = len(v) < 65535
            pr.append({"attributes": {"POSITION": put(q, "VEC3", 34962, 5126), "NORMAL": put(n, "VEC3", 34962, 5126), "TEXCOORD_0": put(v[:, 6:8].astype("<f4"), "VEC2", 34962, 5126)}, "indices": put(f.ravel().astype("<u2" if small else "<u4"), "SCALAR", 34963, 5123 if small else 5125), "material": keys.index(m)})
        g["meshes"].append({"name": name, "primitives": pr}); return len(g["meshes"]) - 1
    def node(name, **k): g["nodes"].append({"name": name, **k}); return len(g["nodes"]) - 1
    place = lambda p: [float(p[1]), float(p[2]), float(p[0])]; kids = []; parts = sorted({n for n, _ in near})
    for n in parts:
        sets = {m: q for (a, m), q in near.items() if a == n}
        if n == "Body": kids.append(node(n, mesh=mesh(n, sets, np.zeros(3), False))); continue
        at, ax = pivots[n][:3], pivots[n][3:]
        if n == "Steering": a = np.arctan2(-ax[2], ax[0]); kids.append(node(n, mesh=mesh(n, sets, np.zeros(3), False), translation=place(at), rotation=[float(np.sin(a / 2)), 0, 0, float(np.cos(a / 2))])); continue          # its z runs down the column
        off = at if n.startswith("Door") else np.zeros(3)                         # wheels are made around 0, doors in their place
        for flip, name in ((False, n), (True, n[:-1] + "R")): kids.append(node(name, mesh=mesh(name, sets, off, flip), translation=place(at * ([1, -1, 1] if flip else 1))))
    g["scenes"][0]["nodes"] = [node("Near", children=kids)]; whole = {}
    for (n, m), (v, f) in far.items():
        for flip in (False,) if n == "Body" else (False, True):
            w = v.copy(); w[:, :3] += 0 if n == "Body" else pivots[n][:3]; s = [1, -1, 1] if flip else [1, 1, 1]; w[:, :3] *= s; w[:, 3:6] *= s; whole.setdefault(m, []).append((w, f[:, ::-1] if flip else f))
    whole = {m: (np.concatenate([v for v, _ in l]), np.concatenate([f + o for (_, f), o in zip(l, np.cumsum([0] + [len(v) for v, _ in l]))])) for m, l in whole.items()}
    g["scenes"][0]["nodes"] += [node("Far", mesh=mesh("Far", whole, np.zeros(3), False)), node("Driver", translation=place(driver))]
    g["buffers"] = [{"uri": os.path.basename(path)[:-5] + ".bin", "byteLength": len(b)}]; json.dump(g, open(path, "w"), separators=(",", ":")); open(path[:-5] + ".bin", "wb").write(b)
    count = lambda sets, two=False: sum(len(f) * (2 if two and n not in ("Body", "Steering") else 1) for (n, _), (v, f) in sets.items()); print(kind, "near", count(near, True), "far", count(far, True), "triangles,", len(b) // 1024, "KB", flush=True)


if __name__ == "__main__":
    src, tool, out = sys.argv[1:4]; os.makedirs(out, exist_ok=True)
    for k in sys.argv[4:]:
        n, f = (dict(np.load(f"{src}/{k}{e}.npz")) for e in ("", "_plain")); near, far = lighter(tool, n, 0), lighter(tool, f, 1); piv = {q[6:]: n[q] for q in n if q.startswith("pivot|")}; write(f"{out}/{k}.gltf", k, near, far, piv, n["driver"])
        shutil.copy(f"{src}/cars_parts_albedo.jpg", out); drive_ready(out, k); shade_apart(out, k)          # calipers and wheels that blur, see wheels.py
        if k == "falke": dress(out)          # its wing, front and wheels, see e30.py
        for name, sets in (("near", near), ("far", {q: v for q, v in far.items()})):
            d = {"driver": n["driver"], **{q: n[q] for q in n if q.startswith("pivot|")}}
            for (a, m), (v, t) in sets.items(): d.update({f"{a}|{m}_v": v[:, :3], f"{a}|{m}_n": v[:, 3:6], f"{a}|{m}_u": v[:, 6:8], f"{a}|{m}_f": t})
            np.savez(f"{src}/{k}_{name}.npz", **d)
