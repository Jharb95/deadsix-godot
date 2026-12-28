"""The Falke the way dalbarq1 made it in tools/handling-lab: a wing, the front of a BMW M3 with its round lamps, orange and white lamps, red mirrors, ribbed
rear lamps, a plate, an aerial, the exhaust on the left, and silver wheels with crossed spokes. pack.py runs it by itself; for the car that's in the game:
   python3 tools/cars/e30.py unity/Assets/Resources/Cars
The shapes are in e30.npz, exactly as his E30Nose.cs, E30Wheels.cs and LabCarArt.cs build them, but the badge has six wedges instead of BMW's four. There they're made while you play; here they're part of the
model, so the mirrors open with the doors, the wheels blur at speed and there's a lighter copy for far away. All colors share one small picture."""
import json, os, sys
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from wheels import HIGH, STRIPS, WIDE, blurred, read, save, tools
HERE = os.path.dirname(os.path.abspath(__file__)); CELL, SIZE = 32, 256          # the picture: sixteen plain colors above, the rear lamps below
RIM = .212                                                                       # how far his spokes reach


def smooth(v, f, angle=38):
    """A corner for every side of every face, lit softly where the shape is round and hard where it has an edge."""
    p = v[f].reshape(-1, 3); face = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]); unit = face / np.maximum(np.linalg.norm(face, axis=1, keepdims=True), 1e-12)
    _, at = np.unique(np.round(p, 5), axis=0, return_inverse=True); at = at.ravel(); of = np.repeat(np.arange(len(f)), 3); order = np.argsort(at, kind="stable"); ends = np.flatnonzero(np.diff(at[order])) + 1; n = np.zeros_like(p); least = np.cos(np.radians(angle))
    for g in np.split(order, ends):
        u = unit[of[g]]; n[g] = (u @ u.T > least).astype(float) @ face[of[g]]
    return p, n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def joined(p, n, u):
    x, i = np.unique(np.round(np.concatenate([p, n, u], 1), 5), axis=0, return_inverse=True); return x[:, :3], x[:, 3:6], x[:, 6:], i.reshape(-1, 3)


def pictures(folder, d):
    look, orm = np.zeros((SIZE // 2, SIZE, 3)), np.zeros((SIZE // 2, SIZE, 3)); orm[:, :, 0] = 1
    for i, (r, g, b, gloss, metal) in enumerate(d["colors"]):
        y, x = i // 8 * CELL, i % 8 * CELL; look[y:y + CELL, x:x + CELL] = r, g, b; orm[y:y + CELL, x:x + CELL, 1:] = 1 - gloss, metal
    look[64:] = d["lamps"][::-1] / 255; orm[64:, :, 1:] = .28, .04
    Image.fromarray((np.clip(look, 0, 1) * 255 + .5).astype(np.uint8)).save(f"{folder}/cars_e30.png"); Image.fromarray((orm * 255 + .5).astype(np.uint8)).save(f"{folder}/cars_e30_orm.png"); return (look * 255).astype(np.uint8)


def dress(folder):
    path = f"{folder}/falke.gltf"; g = json.load(open(path)); b = bytearray(open(path[:-5] + ".bin", "rb").read()); nodes = g["nodes"]; name = {n["name"]: n for n in nodes}; mats = [m["name"] for m in g["materials"]]
    if "E30" in mats: print("the falke has it already"); return
    d = np.load(f"{HERE}/e30.npz"); look = pictures(folder, d); put, mesh = tools(g, b); part = lambda n, m: next(p for p in g["meshes"][name[n]["mesh"]]["primitives"] if p["material"] == m)
    for p in ("cars_e30.png", "cars_e30_orm.png"): g["images"].append({"uri": p}); g["textures"].append({"source": len(g["images"]) - 1, "sampler": 0})
    e30 = len(mats); g["materials"].append({"name": "E30", "doubleSided": True, "pbrMetallicRoughness": {"baseColorTexture": {"index": len(g["textures"]) - 2}, "metallicRoughnessTexture": {"index": len(g["textures"]) - 1}}})
    paint, parts, blur = (mats.index(x) for x in ("Paint", "Parts", "Blur"))
    def get(pr): return [read(g, b, pr["attributes"][k]).copy() for k in ("POSITION", "NORMAL", "TEXCOORD_0")] + [read(g, b, pr["indices"]).reshape(-1, 3).astype(int)]
    def change(node, m, v, n, u, f):
        """Another set of faces for this part and material; it's added when there's none."""
        use, i = np.unique(f, return_inverse=True); new = mesh(node, v[use], n[use], u[use], i.reshape(-1, 3), m)["primitives"][0]; assert len(use) < 65535; old = g["meshes"][name[node]["mesh"]]["primitives"]; at = [k for k, p in enumerate(old) if p["material"] == m]
        if at: old[at[0]] = new
        else: old.append(new)
    def more(node, m, v, n, u, f):
        old = [p for p in g["meshes"][name[node]["mesh"]]["primitives"] if p["material"] == m]
        if old: V, N, U, F = get(old[0]); v, n, u, f = np.concatenate([V, v]), np.concatenate([N, n]), np.concatenate([U, u]), np.concatenate([F, f + len(V)])
        change(node, m, v, n, u, f)
    def shape(which):
        """One of his shapes, from Unity's directions (x to the right) to the model's (x to the left), split by what it's made of."""
        v = d[which + "_v"] * [-1, 1, 1]; f = d[which + "_f"][:, ::-1]; c = d[which + "_c"]; ok = np.linalg.norm(np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]), axis=1) > 1e-10; f, c = f[ok], c[ok]; p = np.zeros((len(f) * 3, 3)); n = p.copy()
        for k in np.unique(c): q = np.repeat(c == k, 3); p[q], n[q] = smooth(v, f[c == k])
        u = np.stack([(c % 8 + .5) * CELL / SIZE, (c // 8 + .5) * CELL / (SIZE / 2)], 1).repeat(3, 0)
        if which + "_u" in d: t = d[which + "_u"][f].reshape(-1, 2); u = np.stack([t[:, 0], 1 - t[:, 1] * .5], 1).clip([.5 / SIZE, .5 + .5 / 128], [1 - .5 / SIZE, 1 - .5 / 128])
        return p, n, u, c
    def add(node, s, pick=None, at=(0, 0, 0)):
        p, n, u, c = s; pick = np.ones(len(c), bool) if pick is None else pick
        for m, q in ((paint, pick & (c == 0)), (e30, pick & (c != 0))):
            if q.any(): k = np.repeat(q, 3); v_, n_, u_, f_ = joined(p[k] - at, n[k], u[k]); more(node, m, v_, n_, u_, f_)
    # the exhaust moved to the left: the faces that aren't where they were
    v, n, u, f = get(part("Body", parts)); mid = v[f].mean(1); gone = cKDTree(d["gone"] * [-1, 1, 1]).query(mid)[0] < 6e-4; print("exhaust faces moved", gone.sum()); change("Body", parts, v, n, u, f[~gone]); more("Body", parts, d["pipe_v"] * [-1, 1, 1], d["pipe_n"] * [-1, 1, 1], d["pipe_u"], d["pipe_f"][:, ::-1])
    nose, tail, lamps, wheel = shape("nose"), shape("tail"), shape("lamps"), shape("wheel"); mid = nose[0].reshape(-1, 3, 3).mean(1); cap = (np.abs(mid[:, 0]) > .68) & (mid[:, 1] > .9) & (mid[:, 2] < .75)
    add("Body", nose, ~cap); add("Body", tail); add("Body", lamps)
    for side, door in ((1, "Door_FL"), (-1, "Door_FR")): add(door, nose, cap & (mid[:, 0] * side > 0), name[door]["translation"])          # the mirrors open with the doors
    whole = dict(zip(("p", "n", "u"), wheel)); deep = None
    for w in ("FL", "FR", "RL", "RR"):
        side = 1 if w[1] == "L" else -1; turn = np.array([-1, 1, -1]) if side > 0 else np.array([1, 1, 1]); node = "Wheel_" + w
        v, n, u, f = get(part(node, parts)); old = cKDTree(d["alloy"] * [side, 1, 1]).query(v[f].mean(1))[0] < 6e-4; print(node, "old spokes", old.sum(), "tire", (~old).sum()); assert old.sum() > 3000; change(node, parts, v, n, u, f[~old])
        s = (wheel[0] * turn, wheel[1] * turn, wheel[2], wheel[3]); add(node, s); p = s[0]
        if deep is None:
            mix, q, deep = blurred(p, s[2], np.arange(len(p)).reshape(-1, 3), look, side, RIM); strip = STRIPS.index("falke"); im = np.array(Image.open(f"{folder}/cars_blur.png").convert("RGBA")); im[strip * HIGH:(strip + 1) * HIGH, :, :3] = np.clip(mix * 255, 0, 255); Image.fromarray(im).save(f"{folder}/cars_blur.png")
        # the disc that shows a fast wheel, just outside the new spokes
        k = np.unique(np.linspace(0, WIDE - 1, 22).astype(int)); prof = np.array([deep[max(j - 6, 0):j + 7].max() for j in k]) + .003; a = np.linspace(0, 2 * np.pi, 49); c = len(k)
        V = np.array([[(side * x, np.sin(t) * q[j], np.cos(t) * q[j]) for j, x in zip(k, prof)] for t in a]).reshape(-1, 3); e = np.gradient(prof, q[k]); N = np.array([[(side, -np.sin(t) * z, -np.cos(t) * z) for z in e] for t in a]).reshape(-1, 3); N /= np.linalg.norm(N, axis=1)[:, None]
        U = np.array([[((j + .5) / WIDE, (strip + .5) / len(STRIPS)) for j in k] for _ in a]).reshape(-1, 2); F = np.array([[i * c + j, i * c + j + 1, (i + 1) * c + j + 1, i * c + j, (i + 1) * c + j + 1, (i + 1) * c + j] for i in range(48) for j in range(c - 1)]).reshape(-1, 3)
        x = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); F, x = F[np.abs(x).sum(1) > 0], x[np.abs(x).sum(1) > 0]; F = np.where((x[:, 0] * side < 0)[:, None], F[:, ::-1], F); change("Blur_" + w, blur, V, N, U, F)
        # from afar the wheel is a silver disc
        o = np.array(name[node]["translation"]); r = np.linspace(0, 2 * np.pi, 17); ring = np.array([[side * .112, np.sin(t) * .225, np.cos(t) * .225] for t in r[:-1]]) + o; F = np.array([[0, i, i + 1] for i in range(1, 15)]); F = F if side * np.cross(ring[1] - ring[0], ring[2] - ring[0])[0] > 0 else F[:, ::-1]
        more("Far", e30, ring, np.tile([side, 0., 0.], (16, 1)), np.tile([(d["far"] % 8 + .5) * CELL / SIZE, (d["far"] // 8 + .5) * CELL / 128], (16, 1)), F)
    # from afar: the wing, the lip under the front, the lamps
    big = np.linalg.norm(np.cross(nose[0][1::3] - nose[0][::3], nose[0][2::3] - nose[0][::3]), axis=1) > 6e-4; add("Far", nose, big & ~cap); wing = tail[3] == 0; add("Far", tail, wing); add("Far", lamps)
    save(g, b, path); count = lambda n: sum(g["accessors"][p["indices"]]["count"] // 3 for p in g["meshes"][name[n]["mesh"]]["primitives"]); print("body", count("Body"), "wheel", count("Wheel_FL"), "far", count("Far"), "triangles")


if __name__ == "__main__": dress(sys.argv[1])
