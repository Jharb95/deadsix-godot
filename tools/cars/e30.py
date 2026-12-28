"""The Falke the way dalbarq1 made it in tools/handling-lab: a wing, the front of a BMW M3 with its round lamps, orange and white lamps, red mirrors, ribbed
rear lamps, a plate, an aerial, the exhaust on the left, and silver wheels with crossed spokes. pack.py runs it by itself; for the car that's in the game:
   python3 tools/cars/e30.py unity/Assets/Resources/Cars
The shapes are in e30.npz, exactly as his E30Nose.cs, E30Wheels.cs and LabCarArt.cs build them, but the badge has six wedges instead of BMW's four. There they're made while you play, on top of the old car; here the old lamps, spoiler and mirrors come off first, and what lies on the bumper follows its shape (front). Here they're part of the
model, so the mirrors open with the doors, the wheels blur at speed and there's a lighter copy for far away. All colors share one small picture."""
import json, os, sys
import numpy as np
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
from wheels import HIGH, STRIPS, WIDE, blurred, pieces, read, save, tools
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


# what his parts take the place of: loose pieces of the body that lie inside one of these boxes, on either side
OLD = (((.38, .59, 1.98), (.72, .75, 2.11)),            # headlamps
       ((.55, .305, 1.95), (.75, .475, 2.11)),          # turn signals and driving lamps
       ((-.01, .44, 2.09), (.50, .48, 2.18)),           # the strip along the bumper
       ((-.75, .87, -2.13), (.75, 1.03, -1.89)))        # the black spoiler


def front(V):
    """What he put on the bumper, laid onto it: V are corners of its paint. Lamps with ribs, a rubber strip, a black box behind each half of the grille, and a seal along the ragged edge below the rear window."""
    P, F, C = [], [], []
    def skin(x0, x1, y0, y1, px, py):
        # the paint around here as one smooth surface, also where there's a hole in it
        a = V[(np.abs(V[:, 0]) > x0) & (np.abs(V[:, 0]) < x1) & (V[:, 1] > y0) & (V[:, 1] < y1) & (V[:, 2] > 1.9)]; terms = lambda x, y: np.stack([(x / .5) ** i * ((y - y0) / (y1 - y0)) ** j for i in px for j in py], -1); x, y, z = np.abs(a[:, 0]), a[:, 1], a[:, 2]; w = np.ones(len(a))
        for _ in range(8): k = np.linalg.lstsq(terms(x, y) * w[:, None], z * w, rcond=None)[0]; w = np.where(terms(x, y) @ k - z > .004, .02, 1.)          # deeper than the rest: the wall of an opening
        return lambda x, y: terms(np.abs(x), y) @ k
    def slab(z, x0, x1, y0, y1, low, high, color, cut=0., n=None):
        """Stands this far above the surface, from low to high. cut: how much narrower its face is than its foot."""
        n = n or max(1, int(np.ceil(abs(x1 - x0) / .012))); x, y = np.linspace(x0, x1, n + 1), np.array([y0, y1]); e = 1e-3
        def ring(up, c):
            X, Y = np.meshgrid(np.clip(x, min(x0, x1) + c, max(x0, x1) - c), np.clip(y, y0 + c, y1 - c), indexing="ij"); N = np.stack([-(z(X + e, Y) - z(X - e, Y)) / 2 / e, -(z(X, Y + e) - z(X, Y - e)) / 2 / e, np.ones_like(X)], -1); N /= np.linalg.norm(N, axis=-1, keepdims=True); return np.stack([X, Y, z(X, Y)], -1) + N * up
        a, b = ring(low, 0), ring(high, cut); q = []
        for i in range(n): q += [(b[i, 0], b[i + 1, 0], b[i + 1, 1], b[i, 1]), (a[i, 0], a[i + 1, 0], b[i + 1, 0], b[i, 0]), (b[i, 1], b[i + 1, 1], a[i + 1, 1], a[i, 1])]
        q += [(a[0, 0], b[0, 0], b[0, 1], a[0, 1]), (b[n, 0], a[n, 0], a[n, 1], b[n, 1])]
        for t in q: o = len(P) * 4; P.append(t); F.extend([(o, o + 1, o + 2), (o, o + 2, o + 3)] if x1 > x0 else [(o, o + 2, o + 1), (o, o + 3, o + 2)]); C.extend([color] * 2)
    lamp = skin(.50, .80, .29, .50, range(4), range(3)); band = skin(-1, .60, .425, .495, (0, 2, 4), range(2))
    for s in (1, -1):
        def on(x0, x1, *k, **o): slab(*k[:1], s * x0, s * x1, *k[1:], **o)
        for y0, y1, glass, ribs, look, wide in ((.4045, .4735, 6, 11, 6, .0022), (.3095, .405, 4, 17, 3, .0017)):
            on(.555, .745, lamp, y0, y1, -.012, .003, 1 if glass == 6 else 2, cut=.0012); on(.5605, .7395, lamp, y0 + .0055, y1 - .0055, .002, .0055, glass, cut=.0015)
            for i in range(ribs): x = .5605 + .179 * (i + .7) / (ribs + .4); on(x - wide, x + wide, lamp, y0 + .010, y1 - .010, .005, .0072, 5 if glass == 6 and i == ribs // 2 else look, cut=.0006, n=1)
        on(0, .553, band, .452, .470, -.006, .005, 1, cut=.0015)
    def quad(t, color): o = len(P) * 4; P.append(t); F.extend([(o, o + 1, o + 2), (o, o + 2, o + 3)]); C.extend([color] * 2)
    for s in (1, -1):
        ring = [(s * x, y) for x, y in ((.050, .577), (.148, .577), (.167, .594), (.170, .745), (.155, .764), (.045, .764), (.029, .745), (.031, .594))][::s]
        for a, e in zip(ring, ring[1:] + ring[:1]): quad([(*a, 2.0), (*e, 2.0), (*e, 2.066), (*a, 2.066)], 0); quad([(*a, 2.066), (*e, 2.066), (s * .1, .67, 2.066), (s * .1, .67, 2.066)], 1)
    a = V[(np.abs(V[:, 0]) < .62) & (V[:, 2] > -1.70) & (V[:, 2] < -1.53) & (V[:, 1] > .93)]; terms = lambda x, z: np.stack([x ** i * (z + 1.6) ** j for i in (0, 2, 4) for j in (0, 1)], -1); k = np.linalg.lstsq(terms(a[:, 0], a[:, 2]), a[:, 1], rcond=None)[0]; x = np.linspace(-.578, .578, 41); z = -1.606 + .135 * x ** 2
    at = lambda i, w, up: (x[i], terms(x[i], z[i] + w) @ k + up, z[i] + w)
    for i in range(40):
        for (w0, h0), (w1, h1) in (((0, -.003), (.002, .0016)), ((.002, .0016), (.020, .0016)), ((.020, .0016), (.022, -.003))): quad([at(i, w0, h0), at(i, w1, h1), at(i + 1, w1, h1), at(i + 1, w0, h0)], 1)
    return np.array(P).reshape(-1, 3), np.array(F), np.array(C)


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
    paint, parts, blur = (mats.index(x) for x in ("Paint", "Parts", "Blur")); liner = mats.index("Headliner")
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
    # the old parts that his take the place of
    paint_at = get(part("Body", paint))[0]
    for m in {p["material"] for p in g["meshes"][name["Body"]["mesh"]]["primitives"]}:
        v, n, u, f = get(part("Body", m)); q = pieces(v, f); t = v[f]; k = q.max() + 1; lo, hi = np.full((k, 3), 9.), np.full((k, 3), -9.); np.minimum.at(lo, q, t.min(1)); np.maximum.at(hi, q, t.max(1)); off = np.zeros(k, bool)
        for a, b_ in OLD:
            for s in (1, -1): x0, x1 = (lo[:, 0], hi[:, 0]) if s > 0 else (-hi[:, 0], -lo[:, 0]); off |= (x0 > a[0]) & (x1 < b_[0]) & (lo[:, 1:] > a[1:]).all(1) & (hi[:, 1:] < b_[1:]).all(1)
        if off.any(): print(mats[m], "old pieces off", off.sum(), "faces", off[q].sum()); change("Body", m, v, n, u, f[~off[q]])
    for side, door in ((1, "Door_FL"), (-1, "Door_FR")):          # the old mirror, except its glass and foot
        at = np.array(name[door]["translation"])
        for m in {p["material"] for p in g["meshes"][name[door]["mesh"]]["primitives"]}:
            v, n, u, f = get(part(door, m)); t = (v + at)[f]; o = np.array([side * .795, .983, .522]); off = (np.abs(t - o) < (.115, .072, .12)).all((1, 2)) & (t[:, :, 2].mean(1) > .531)
            if off.any(): print(door, mats[m], "old mirror", off.sum()); p_ = v + at; k = (np.abs(p_ - o) < (.115, .072, .06)).all(1); v = np.where(k[:, None], (p_ - o) * (.965, .955, 1) + o - at, v); change(door, m, v, n, u, f[~off])
    # beside the windscreen the black panel climbed over the fender and the pillar, sunk in, with a ragged edge: up with it and red
    for node in ("Body", "Door_FL", "Door_FR"):
        at = np.array(name[node].get("translation", [0, 0, 0])); v, n, u, f = get(part(node, parts)); r, c = f[:, [0, 1]].ravel(), f[:, [1, 2]].ravel()
        lab = connected_components(coo_matrix((np.ones(len(r)), (r, c)), (len(v), len(v))))[1][f[:, 0]]; t = np.abs((v + at)[f]) if node == "Body" else (v + at)[f] * ((1, 1, 1) if node == "Door_FL" else (-1, 1, 1)); off = np.zeros(len(f), bool); red = []
        for k in np.unique(lab):
            q = lab == k; w = t[q].reshape(-1, 3)
            if (w.min(0) > (.53, .875, .655)).all() and (w.max(0) < (.68, 1.01, .965)).all() and np.ptp(w[:, 2]) > .05: off |= q; red += [q] if np.linalg.norm(n[f[q]].mean((0, 1))) > .7 else []
        edge = v[np.unique(f[off & ~np.any(red, 0)])]; near = cKDTree(edge)
        for q in red:
            o, i = np.unique(f[q], return_inverse=True); p_ = v[o] + n[o] * .012; j, k = near.query(p_); p_ = np.where((j < .004)[:, None], edge[k], p_); more(node, paint, p_, n[o], np.zeros((len(o), 2)), i.reshape(-1, 3))
        print(node, "red beside the windscreen", sum(q.sum() for q in red)); change(node, parts, v, n, u, f[~off])
    v, n, u, f = get(part("Body", liner)); t = v[f]; q = (np.abs(t[:, :, 0]) > .45).all(1) & (t[:, :, 1] < .97).all(1) & (t[:, :, 2] > .80).any(1); print("lining under the windscreen", q.sum()); change("Body", liner, v, n, u, f[~q])          # it showed as a pale spot in the corner
    nose, tail, lamps, wheel = shape("nose"), shape("tail"), shape("lamps"), shape("wheel"); mid = nose[0].reshape(-1, 3, 3).mean(1); cap = (np.abs(mid[:, 0]) > .68) & (mid[:, 1] > .9) & (mid[:, 2] < .75)
    p_, f_, c_ = front(paint_at); ok = np.linalg.norm(np.cross(p_[f_[:, 1]] - p_[f_[:, 0]], p_[f_[:, 2]] - p_[f_[:, 0]]), axis=1) > 1e-10; f_, c_ = f_[ok], c_[ok]; q = [smooth(p_, f_[c_ == k]) for k in np.unique(c_)]; c_ = np.concatenate([np.full(len(a) // 3, k) for (a, _), k in zip(q, np.unique(c_))]); bumper = np.concatenate([a for a, _ in q]), np.concatenate([a for _, a in q]), np.stack([(c_ % 8 + .5) * CELL / SIZE, (c_ // 8 + .5) * CELL / 128], 1).repeat(3, 0), c_
    add("Body", bumper); add("Body", nose, ~cap); add("Body", tail); add("Body", lamps)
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
    big = np.linalg.norm(np.cross(nose[0][1::3] - nose[0][::3], nose[0][2::3] - nose[0][::3]), axis=1) > 6e-4; add("Far", nose, big & ~cap); add("Far", bumper, bumper[3] != 3); wing = tail[3] == 0; add("Far", tail, wing); add("Far", lamps)
    save(g, b, path); count = lambda n: sum(g["accessors"][p["indices"]]["count"] // 3 for p in g["meshes"][name[n]["mesh"]]["primitives"]); print("body", count("Body"), "wheel", count("Wheel_FL"), "far", count("Far"), "triangles")


if __name__ == "__main__": dress(sys.argv[1])
