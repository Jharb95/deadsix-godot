"""Gets the wheels of a finished car ready for driving. pack.py runs it by itself; for a car that's already in the game:
   python3 tools/cars/wheels.py unity/Assets/Resources/Cars falke kaze hoshi
Brake_FL .. Brake_RR: the calipers, taken out of the wheels, because they steer and bounce along but don't roll.
Blur_FL .. Blur_RR: a disc just outside the spokes with what a turning wheel looks like: at every distance from the axle the colors of the
wheel, mixed all the way around. The game fades it in with speed (Car.cs). Its picture is cars_blur.png, a strip for each car.
Shade, ShadeFar: the soft shadow under the car, taken out of the body, because it has to stay on the road when the car leans or jumps."""
import json, os, sys
import numpy as np
from PIL import Image
STRIPS = ["falke", "kaze", "hoshi"]; WIDE, HIGH = 256, 8                # the picture: from the axle to the end of the spokes, and rows for each car
TYPES = {5123: "<u2", 5125: "<u4", 5126: "<f4"}; SIZES = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}


def read(g, b, i):
    a = g["accessors"][i]; v = g["bufferViews"][a["bufferView"]]; n = SIZES[a["type"]]; x = np.frombuffer(b, TYPES[a["componentType"]], a["count"] * n, v.get("byteOffset", 0) + a.get("byteOffset", 0))
    return x.reshape(-1, n) if n > 1 else x


def pieces(v, f):
    """The number of the loose piece each triangle is part of."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    _, i = np.unique(np.round(v, 5), axis=0, return_inverse=True); g = i.ravel()[f]; n = g.max() + 1
    return connected_components(coo_matrix((np.ones(2 * len(g)), (np.r_[g[:, 0], g[:, 1]], np.r_[g[:, 1], g[:, 2]])), (n, n)), False)[1][g[:, 0]]


def caliper(v, u, f, pic):
    """Which triangles are the caliper: the big red piece, and the bolts and the bleeder on it."""
    p = pieces(v, f); q = u[f].mean(1) % 1; c = pic[(q[:, 1] * (pic.shape[0] - 1)).astype(int), (q[:, 0] * (pic.shape[1] - 1)).astype(int)].astype(float); red = c[:, 0] > 2.2 * np.maximum(c[:, 1], c[:, 2]) + 12
    n = np.bincount(p); share = np.bincount(p, red) / n; big = [i for i in np.argsort(-n) if share[i] > .8 and n[i] > 200][:1]
    assert big, "no red caliper in this wheel"
    main = v[f[p == big[0]]].reshape(-1, 3); lo, hi = main.min(0) - .012, main.max(0) + .012; out = np.abs(main[:, 0]).max() * np.sign(main[np.abs(main[:, 0]).argmax(), 0]); keep = np.zeros(len(n), bool); keep[big[0]] = True
    for i in range(len(n)):
        w = v[f[p == i]].reshape(-1, 3)
        # small, inside its box, and on the outer half of it: the drilled holes of the disc lie deeper
        if n[i] < 120 and (w >= lo).all() and (w <= hi).all() and (np.sign(out) * w[:, 0]).min() > np.sign(out) * main[:, 0].mean(): keep[i] = True
    return keep[p]


def blurred(v, u, f, pic, side, rim, S=520):
    """Looks at the wheel straight from the side. Returns for every distance from the axle the mixed color, and how far out the spokes come."""
    at = v[f]; half = S / 2; scale = half / (rim * 1.02); deep = np.full((S, S), -9.); col = np.zeros((S, S, 3)); lin = (pic.astype(np.float32) / 255) ** 2.2; H, W = pic.shape[:2]
    for t, uv in zip(at, u[f]):
        x, y, d = t[:, 2] * scale + half, t[:, 1] * scale + half, t[:, 0] * side; x0, x1, y0, y1 = max(int(x.min()), 0), min(int(x.max()) + 1, S - 1), max(int(y.min()), 0), min(int(y.max()) + 1, S - 1)
        det = (y[1] - y[2]) * (x[0] - x[2]) + (x[2] - x[1]) * (y[0] - y[2])
        if x1 < x0 or y1 < y0 or abs(det) < 1e-9: continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1)); a = ((y[1] - y[2]) * (X - x[2]) + (x[2] - x[1]) * (Y - y[2])) / det; b = ((y[2] - y[0]) * (X - x[2]) + (x[0] - x[2]) * (Y - y[2])) / det; c = 1 - a - b; D = a * d[0] + b * d[1] + c * d[2]
        ok = (a >= -1e-6) & (b >= -1e-6) & (c >= -1e-6) & (D > deep[y0:y1 + 1, x0:x1 + 1])
        if not ok.any(): continue
        U = (a * uv[0, 0] + b * uv[1, 0] + c * uv[2, 0])[ok] % 1; V = (a * uv[0, 1] + b * uv[1, 1] + c * uv[2, 1])[ok] % 1
        deep[y0:y1 + 1, x0:x1 + 1][ok] = D[ok]; col[y0:y1 + 1, x0:x1 + 1][ok] = lin[(V * (H - 1)).astype(int), (U * (W - 1)).astype(int)]
    r = np.hypot(*np.meshgrid(np.arange(S) - half, np.arange(S) - half)) / scale; q = np.linspace(0, rim, WIDE); mix, far = [], []; front = deep[(deep > -8) & (r < rim)].max()
    for k in q:
        m = (np.abs(r - k) < rim / WIDE * 1.5 + 1 / scale) & (deep > -8); d = deep[m]; shade = np.clip(1 - (front - d) * 7, .25, 1); mix.append((col[m] * shade[:, None]).mean(0)); far.append(np.percentile(d, 97))        # deep inside the wheel it's darker
    return np.array(mix) ** (1 / 2.2), q, np.array(far)


def tools(g, b):
    def put(a, kind_, target, comp):
        while len(b) % 4: b.append(0)
        g["bufferViews"].append({"buffer": 0, "byteOffset": len(b), "byteLength": a.nbytes, "target": target}); b.extend(a.tobytes()); acc = {"bufferView": len(g["bufferViews"]) - 1, "componentType": comp, "count": a.size if kind_ == "SCALAR" else len(a), "type": kind_}
        if kind_ == "VEC3": acc.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        g["accessors"].append(acc); return len(g["accessors"]) - 1
    def mesh(name, v, n, u, f, mat): return {"name": name, "primitives": [{"attributes": {"POSITION": put(v.astype("<f4"), "VEC3", 34962, 5126), "NORMAL": put(n.astype("<f4"), "VEC3", 34962, 5126), "TEXCOORD_0": put(u.astype("<f4"), "VEC2", 34962, 5126)}, "indices": put(f.ravel().astype("<u2"), "SCALAR", 34963, 5123), "material": mat}]}
    return put, mesh


def save(g, b, path):
    # leave out what nothing uses any more
    used = sorted({a for m in g["meshes"] for p in m["primitives"] for a in [*p["attributes"].values(), p["indices"]]}); out = bytearray(); acc, views = [], []; new = {}
    for i in used:
        a = dict(g["accessors"][i]); v = dict(g["bufferViews"][a["bufferView"]]); data = b[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]
        while len(out) % 4: out.append(0)
        v["byteOffset"] = len(out); out.extend(data); a["bufferView"] = len(views); views.append(v); new[i] = len(acc); acc.append(a)
    for m in g["meshes"]:
        for p in m["primitives"]: p["attributes"] = {k: new[i] for k, i in p["attributes"].items()}; p["indices"] = new[p["indices"]]
    g["accessors"], g["bufferViews"] = acc, views; g["buffers"][0]["byteLength"] = len(out); json.dump(g, open(path, "w"), separators=(",", ":")); open(path[:-5] + ".bin", "wb").write(out)


def shade_apart(folder, kind):
    path = f"{folder}/{kind}.gltf"; g = json.load(open(path)); b = bytearray(open(path[:-5] + ".bin", "rb").read()); nodes = g["nodes"]
    if any(n["name"] == "Shade" for n in nodes): return
    put, mesh = tools(g, b)
    for body, name, under in (("Body", "Shade", "Near"), ("Far", "ShadeFar", "Far")):
        m = g["meshes"][next(n for n in nodes if n["name"] == body)["mesh"]]; pr = next(p for p in m["primitives"] if g["materials"][p["material"]]["name"] == "Glass")
        v, n, u = (read(g, b, pr["attributes"][k]).copy() for k in ("POSITION", "NORMAL", "TEXCOORD_0")); f = read(g, b, pr["indices"]).reshape(-1, 3).astype(int); low = v[f][:, :, 1].max(1) < .03; assert low.sum() == 2
        use, i = np.unique(f[low], return_inverse=True); g["meshes"].append(mesh(name, v[use], n[use], u[use], i.reshape(-1, 3), pr["material"])); nodes.append({"name": name, "mesh": len(g["meshes"]) - 1}); next(x for x in nodes if x["name"] == under).setdefault("children", []).append(len(nodes) - 1)
        if low.all(): m["primitives"].remove(pr)
        else:
            use, i = np.unique(f[~low], return_inverse=True); m["primitives"][m["primitives"].index(pr)] = mesh(body, v[use], n[use], u[use], i.reshape(-1, 3), pr["material"])["primitives"][0]
    save(g, b, path); print(kind, "the shadow is a part of its own")


def drive_ready(folder, kind):
    path = f"{folder}/{kind}.gltf"; g = json.load(open(path)); b = bytearray(open(path[:-5] + ".bin", "rb").read()); nodes = g["nodes"]
    if any(n["name"] == "Blur_FL" for n in nodes): print(kind, "was ready already"); return
    images = [i["uri"] for i in g["images"]]; pic = np.array(Image.open(f"{folder}/cars_parts_albedo.jpg").convert("RGB")); near = next(n for n in nodes if n["name"] == "Near")
    put, mesh = tools(g, b)
    def add(name, m, at): g["meshes"].append(m); nodes.append({"name": name, "mesh": len(g["meshes"]) - 1, "translation": at}); near["children"].append(len(nodes) - 1)
    g["images"].append({"uri": "cars_blur.png"}); g["textures"].append({"source": len(images), "sampler": 0}); g["materials"].append({"name": "Blur", "alphaMode": "BLEND", "pbrMetallicRoughness": {"baseColorTexture": {"index": len(g["textures"]) - 1}, "metallicFactor": .35, "roughnessFactor": .42}}); strip = STRIPS.index(kind)
    for w in ("FL", "FR", "RL", "RR"):
        node = next(n for n in nodes if n["name"] == "Wheel_" + w); m = g["meshes"][node["mesh"]]; assert len(m["primitives"]) == 1; pr = m["primitives"][0]; v, n, u = (read(g, b, pr["attributes"][k]).copy() for k in ("POSITION", "NORMAL", "TEXCOORD_0")); f = read(g, b, pr["indices"]).reshape(-1, 3).astype(int); side = 1 if w[1] == "L" else -1
        own = caliper(v, u, f, pic)
        for name, some in (("Brake_" + w, own), ("Wheel_" + w, ~own)):
            use, i = np.unique(f[some], return_inverse=True); new = mesh(name, v[use], n[use], u[use], i.reshape(-1, 3), pr["material"])
            if name[0] == "B": brake = new
            else: g["meshes"][node["mesh"]] = new
        rim = SPECS[kind]          # up to where the spokes end: the polished ring looks the same turning
        mix, q, far = blurred(v, u, f[~own], pic, side, rim)
        # the spokes have to get past the caliper: a little further in if they wouldn't. Where it still comes out, the blur goes around it
        w_ = v[np.unique(f[own])]; at = np.interp(np.hypot(w_[:, 1], w_[:, 2]), q, far); push = float(np.clip((w_[:, 0] * side - at).max() + .010, 0, .014)); t = node["translation"]; add("Brake_" + w, brake, [t[0] - side * push, t[1], t[2]])
        i = np.clip((np.hypot(w_[:, 1], w_[:, 2]) / rim * (WIDE - 1)).astype(int), 0, WIDE - 1); np.maximum.at(far, i, w_[:, 0] * side - push)
        k = np.unique(np.r_[0, np.linspace(0, WIDE - 1, 22).astype(int)]); prof = np.array([far[max(j - 6, 0):j + 7].max() for j in k]) + .003; a = np.linspace(0, 2 * np.pi, 49)
        V = np.array([[(side * d, np.sin(t) * q[j], np.cos(t) * q[j]) for j, d in zip(k, prof)] for t in a]).reshape(-1, 3); s = np.gradient(prof, q[k]); N = np.array([[(side, -np.sin(t) * e, -np.cos(t) * e) for e in s] for t in a]).reshape(-1, 3); N /= np.linalg.norm(N, axis=1)[:, None]
        U = np.array([[((j + .5) / WIDE, (strip + .5) / len(STRIPS)) for j in k] for _ in a]).reshape(-1, 2); c = len(k); F = np.array([[i * c + j, i * c + j + 1, (i + 1) * c + j + 1, i * c + j, (i + 1) * c + j + 1, (i + 1) * c + j] for i in range(48) for j in range(c - 1)]).reshape(-1, 3)
        x = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); F = F[np.abs(x).sum(1) > 0]; x = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); F = np.where((x[:, 0] * side < 0)[:, None], F[:, ::-1], F); add("Blur_" + w, mesh("Blur_" + w, V, N, U, F, len(g["materials"]) - 1), node["translation"])
        print(kind, w, "caliper", own.sum(), "wheel", (~own).sum(), "pushed in", round(push, 3), "blur", len(F), "rim", round(rim, 3), "deep", prof.min().round(3), prof.max().round(3))
        if w == "FL":
            blur = f"{folder}/cars_blur.png"; im = np.array(Image.open(blur).convert("RGBA")) if os.path.exists(blur) else np.zeros((HIGH * len(STRIPS), WIDE, 4), np.uint8); im[strip * HIGH:(strip + 1) * HIGH, :, :3] = np.clip(mix * 255, 0, 255); im[strip * HIGH:(strip + 1) * HIGH, :, 3] = 255; Image.fromarray(im).save(blur)
    save(g, b, path)


SPECS = {"falke": .262 - .058, "kaze": .262 - .012, "hoshi": .250 - .014}          # how far the spokes reach: rim - wide of each car in details.py


if __name__ == "__main__":
    for k in sys.argv[2:]: drive_ready(sys.argv[1], k); shade_apart(sys.argv[1], k)
