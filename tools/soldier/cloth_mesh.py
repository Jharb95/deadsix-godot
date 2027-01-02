"""What build_clothes.py cuts and sews with: a body read straight from its glTF, meshes as plain arrays, and a glTF written back
that hangs on the same bones. Everything is in the file's own directions: x to the body's left, y up, z to the front. Metres."""
import json, os
import numpy as np
import bpy              # only for the mathutils that comes with it
from mathutils import Vector
from mathutils.bvhtree import BVHTree

TYPES = {5120: "i1", 5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Gltf:
    def __init__(self, path):
        self.path = path
        self.g = json.load(open(path))
        self.raw = bytearray(open(os.path.join(os.path.dirname(path), self.g["buffers"][0]["uri"]), "rb").read())

    def read(self, i):
        a = self.g["accessors"][i]
        v = self.g["bufferViews"][a["bufferView"]]
        assert "byteStride" not in v and "sparse" not in a
        start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(self.raw, TYPES[a["componentType"]], a["count"] * WIDE[a["type"]], start).reshape(a["count"], -1)

    def write(self, i, values):
        a = self.g["accessors"][i]
        v = self.g["bufferViews"][a["bufferView"]]
        start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        data = np.asarray(values, TYPES[a["componentType"]]).tobytes()
        assert len(data) == a["count"] * WIDE[a["type"]] * np.dtype(TYPES[a["componentType"]]).itemsize
        self.raw[start:start + len(data)] = data

    def extra(self, prim, name, values):
        """Gives a mesh one more thing known per point (floats), or writes it again if it has it."""
        if name in prim["attributes"]:
            return self.write(prim["attributes"][name], values)
        values = np.asarray(values, "<f4")
        while len(self.raw) % 4:
            self.raw.append(0)
        self.g["bufferViews"].append({"buffer": 0, "byteOffset": len(self.raw), "byteLength": values.nbytes, "target": 34962})
        self.raw.extend(values.tobytes())
        self.g["accessors"].append({"bufferView": len(self.g["bufferViews"]) - 1, "componentType": 5126, "count": len(values), "type": "VEC%d" % values.shape[1]})
        prim["attributes"][name] = len(self.g["accessors"]) - 1
        self.g["buffers"][0]["byteLength"] = len(self.raw)
        self.changed = True

    def save(self):
        open(os.path.join(os.path.dirname(self.path), self.g["buffers"][0]["uri"]), "wb").write(self.raw)
        if getattr(self, "changed", False):
            json.dump(self.g, open(self.path, "w", newline="\n"), separators=(",", ":"))


    def local(self, n):
        if "matrix" in n:
            return np.array(n["matrix"], float).reshape(4, 4).T
        m = np.eye(4)
        x, y, z, w = n.get("rotation", [0, 0, 0, 1])
        m[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
        m[:3, :3] *= np.array(n.get("scale", [1, 1, 1]))
        m[:3, 3] = n.get("translation", [0, 0, 0])
        return m

    def world(self, i):
        if not hasattr(self, "parent"):
            self.parent = {c: k for k, n in enumerate(self.g["nodes"]) for c in n.get("children", [])}
        m = self.local(self.g["nodes"][i])
        return self.world(self.parent[i]) @ m if i in self.parent else m


class Mesh:
    """Points, triangles, how much each point follows each bone, and anything else known per point (in `a`)."""

    def __init__(self, v, f, w, a=None, mat=None):
        self.v = np.asarray(v, float)
        self.f = np.asarray(f, int).reshape(-1, 3)
        self.w = np.asarray(w, np.float32)
        self.a = dict(a or {})
        self.mat = np.zeros(len(self.f), int) if mat is None else np.asarray(mat, int)
        self.uv = None              # per corner, (faces, 3, 2), once given

    def copy(self):
        m = Mesh(self.v.copy(), self.f.copy(), self.w.copy(), {k: x.copy() for k, x in self.a.items()}, self.mat.copy())
        m.uv = None if self.uv is None else self.uv.copy()
        return m

    # ---- shape
    def normals(self):
        n = np.zeros_like(self.v)
        fn = np.cross(self.v[self.f[:, 1]] - self.v[self.f[:, 0]], self.v[self.f[:, 2]] - self.v[self.f[:, 0]])
        for k in range(3):
            np.add.at(n, self.f[:, k], fn)
        return n / np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]

    def face_normals(self):
        fn = np.cross(self.v[self.f[:, 1]] - self.v[self.f[:, 0]], self.v[self.f[:, 2]] - self.v[self.f[:, 0]])
        return fn / np.maximum(np.linalg.norm(fn, axis=1), 1e-12)[:, None]

    def edges(self):
        e = np.sort(np.concatenate([self.f[:, [0, 1]], self.f[:, [1, 2]], self.f[:, [2, 0]]]), axis=1)
        return np.unique(e, axis=0, return_counts=True)

    def border(self):
        """The points on an open edge."""
        e, n = self.edges()
        on = np.zeros(len(self.v), bool)
        on[e[n == 1].ravel()] = True
        return on

    def loops(self):
        """Every open edge as a closed row of points, in the order the triangles beside it run."""
        nxt = {}
        e, n = self.edges()
        open_ = {tuple(x) for x in e[n == 1]}
        for tri in self.f:
            for k in range(3):
                a, b = int(tri[k]), int(tri[(k + 1) % 3])
                if (min(a, b), max(a, b)) in open_:
                    nxt[a] = b
        out = []
        while nxt:
            start = next(iter(nxt))
            loop = [start]
            at = nxt.pop(start)
            while at != start and at in nxt:
                loop.append(at)
                at = nxt.pop(at)
            out.append(np.array(loop))
        return out

    def smooth(self, rounds, amount=0.5, keep=None, hold_border=True):
        """Every point goes toward the middle of its neighbours. keep: how much of that each point takes (0..1)."""
        e, _ = self.edges()
        edge = self.border() if hold_border else np.zeros(len(self.v), bool)
        k = np.full(len(self.v), amount) if keep is None else amount * keep
        for _ in range(rounds):
            s = np.zeros_like(self.v)
            c = np.zeros(len(self.v))
            np.add.at(s, e[:, 0], self.v[e[:, 1]]); np.add.at(s, e[:, 1], self.v[e[:, 0]])
            np.add.at(c, e[:, 0], 1); np.add.at(c, e[:, 1], 1)
            to = s / np.maximum(c, 1)[:, None]
            if hold_border:         # a point on an edge only slides along it
                both = edge[e[:, 0]] & edge[e[:, 1]]
                s2 = np.zeros_like(self.v); c2 = np.zeros(len(self.v))
                np.add.at(s2, e[both, 0], self.v[e[both, 1]]); np.add.at(s2, e[both, 1], self.v[e[both, 0]])
                np.add.at(c2, e[both, 0], 1); np.add.at(c2, e[both, 1], 1)
                to[edge] = (s2 / np.maximum(c2, 1)[:, None])[edge]
            self.v += (to - self.v) * k[:, None]

    # ---- cutting
    def _mix(self, i, j, t):
        """New points between i and j."""
        t1 = t[:, None]
        v = self.v[i] * (1 - t1) + self.v[j] * t1
        w = self.w[i] * (1 - t1) + self.w[j] * t1
        a = {k: (x[i] * (1 - (t1 if x.ndim > 1 else t)) + x[j] * (t1 if x.ndim > 1 else t)) for k, x in self.a.items()}
        return v, w, a

    def _add(self, v, w, a):
        first = len(self.v)
        if w.shape[1] < self.w.shape[1]:            # a part made before this mesh got bones of its own (see `extra`)
            w = np.concatenate([w, np.zeros((len(w), self.w.shape[1] - w.shape[1]), np.float32)], 1)
        self.v = np.concatenate([self.v, v]); self.w = np.concatenate([self.w, w])
        for k in self.a:
            self.a[k] = np.concatenate([self.a[k], a[k]])
        return first

    def clip(self, field):
        """What's left where field >= 0, cut exactly along field == 0."""
        field = np.asarray(field, float)
        ins = field >= 0
        cut = {}
        pairs, ts = [], []

        def between(i, j):
            key = (i, j) if i < j else (j, i)
            if key not in cut:
                a, b = key
                cut[key] = len(pairs)
                pairs.append(key); ts.append(field[a] / (field[a] - field[b]))
            return -1 - cut[key]            # a place holder until the new points exist

        faces, mats = [], []
        for tri, m in zip(self.f.tolist(), self.mat.tolist()):
            n = ins[tri].sum()
            if n == 3:
                faces.append(tri); mats.append(m)
            elif n:
                k = next(k for k in range(3) if ins[tri[k]] and not ins[tri[k - 1]])
                a, b, c = tri[k], tri[(k + 1) % 3], tri[(k + 2) % 3]
                if n == 1:                  # a is in
                    faces.append([a, between(a, b), between(a, c)]); mats.append(m)
                else:                       # a and b are in (k chosen so that c, before a, is out)
                    p, q = between(b, c), between(a, c)
                    faces += [[a, b, p], [a, p, q]]; mats += [m, m]
        if pairs:
            pr = np.array(pairs)
            first = self._add(*self._mix(pr[:, 0], pr[:, 1], np.array(ts)))
        f = np.array(faces, int).reshape(-1, 3)
        if pairs:
            f = np.where(f < 0, first + (-1 - f), f)
        self.f, self.mat = f, np.array(mats, int)
        self.uv = None
        self.tidy()
        return self

    def divide(self, field, mat, only=None):
        """Sews a panel in: the mesh is cut exactly along field == 0 and stays one piece; where field >= 0 it gets `mat`.
        only: the materials that may change (a list), others are cut but keep theirs."""
        field = np.asarray(field, float)
        ins = field >= 0
        cut = {}
        pairs, ts = [], []

        def between(i, j):
            key = (i, j) if i < j else (j, i)
            if key not in cut:
                a, b = key
                cut[key] = len(pairs)
                pairs.append(key); ts.append(field[a] / (field[a] - field[b]))
            return -1 - cut[key]

        faces, mats = [], []
        for tri, m in zip(self.f.tolist(), self.mat.tolist()):
            to = mat if only is None or m in only else m
            n = ins[tri].sum()
            if n == 3 or n == 0:
                faces.append(tri); mats.append(to if n else m)
                continue
            for side, new in ((ins, to), (~ins, m)):
                c_ = side[tri].sum()
                k = next(k for k in range(3) if side[tri[k]] and not side[tri[k - 1]])
                a, b, c = tri[k], tri[(k + 1) % 3], tri[(k + 2) % 3]
                if c_ == 1:
                    faces.append([a, between(a, b), between(a, c)]); mats.append(new)
                else:
                    p, q = between(b, c), between(a, c)
                    faces += [[a, b, p], [a, p, q]]; mats += [new, new]
        if pairs:
            pr = np.array(pairs)
            first = self._add(*self._mix(pr[:, 0], pr[:, 1], np.array(ts)))
        f = np.array(faces, int).reshape(-1, 3)
        if pairs:
            f = np.where(f < 0, first + (-1 - f), f)
        self.f, self.mat = f, np.array(mats, int)
        self.uv = None
        return self

    def tidy(self):
        """Drops points no triangle uses."""
        used = np.zeros(len(self.v), bool)
        used[self.f.ravel()] = True
        to = np.cumsum(used) - 1
        self.v, self.w = self.v[used], self.w[used]
        self.a = {k: x[used] for k, x in self.a.items()}
        self.f = to[self.f]
        return to, used

    def halve(self):
        """Every triangle becomes four."""
        e = np.sort(np.concatenate([self.f[:, [0, 1]], self.f[:, [1, 2]], self.f[:, [2, 0]]]), axis=1)
        u, inv = np.unique(e, axis=0, return_inverse=True)
        first = self._add(*self._mix(u[:, 0], u[:, 1], np.full(len(u), 0.5)))
        n = len(self.f)
        ab, bc, ca = first + inv[:n], first + inv[n:2 * n], first + inv[2 * n:]
        a, b, c = self.f.T
        self.f = np.concatenate([np.stack([a, ab, ca], 1), np.stack([ab, b, bc], 1), np.stack([ca, bc, c], 1), np.stack([ab, bc, ca], 1)])
        self.mat = np.tile(self.mat, 4)
        if self.uv is not None:
            A, B, C = self.uv[:, 0], self.uv[:, 1], self.uv[:, 2]
            AB, BC, CA = (A + B) / 2, (B + C) / 2, (C + A) / 2
            self.uv = np.concatenate([np.stack([A, AB, CA], 1), np.stack([AB, B, BC], 1), np.stack([CA, BC, C], 1), np.stack([AB, BC, CA], 1)])
        return self

    def grow(self, loop, to, mat=None, a=None):
        """A new row of points, one for each of `loop`, at `to`, joined to the loop with triangles. Gives the new row."""
        first = self._add(to, self.w[loop], {k: (a or {}).get(k, x[loop]) for k, x in self.a.items()})
        new = np.arange(first, first + len(loop))
        i, j = loop, np.roll(loop, -1)
        p, q = new, np.roll(new, -1)
        add = np.concatenate([np.stack([j, i, p], 1), np.stack([j, p, q], 1)])
        old = len(self.f)
        self.f = np.concatenate([self.f, add])
        ref = self.mat[np.nonzero((self.f[:old] == loop[0]).any(1))[0][0]] if mat is None else mat
        self.mat = np.concatenate([self.mat, np.full(len(add), ref)])
        if self.uv is not None:
            self.uv = np.concatenate([self.uv, np.zeros((len(add), 3, 2))])
        return new

    def join(self, other, mat_shift=0):
        first = len(self.v)
        for k in self.a:
            if k not in other.a:
                other.a[k] = np.zeros((len(other.v),) + self.a[k].shape[1:])
        self._add(other.v, other.w, other.a)
        if self.uv is None and other.uv is not None:
            self.uv = np.zeros((len(self.f), 3, 2))
        if self.uv is not None:
            self.uv = np.concatenate([self.uv, other.uv if other.uv is not None else np.zeros((len(other.f), 3, 2))])
        self.f = np.concatenate([self.f, other.f + first])
        self.mat = np.concatenate([self.mat, other.mat + mat_shift])
        return self

    def flip(self):
        self.f = self.f[:, ::-1].copy()
        if self.uv is not None:
            self.uv = self.uv[:, ::-1].copy()
        return self

    def tree(self):
        return BVHTree.FromPolygons([Vector(p) for p in self.v], self.f.tolist())


class Body(Mesh):
    """The bare body out of its file, with its bones."""

    def __init__(self, path):
        self.file = Gltf(path)
        g = self.file.g
        node = max((n for n in g["nodes"] if "mesh" in n), key=lambda n: self.file.g["accessors"][g["meshes"][n["mesh"]]["primitives"][0]["attributes"]["POSITION"]]["count"])
        self.node = node
        prim = g["meshes"][node["mesh"]]["primitives"][0]
        self.prim = prim
        at = prim["attributes"]
        v = self.file.read(at["POSITION"]).astype(float)
        f = self.file.read(prim["indices"]).reshape(-1, 3).astype(int)
        joints = g["skins"][node["skin"]]["joints"]
        self.bones = [g["nodes"][j]["name"] for j in joints]
        self.joints = joints
        jn, jw = self.file.read(at["JOINTS_0"]), self.file.read(at["WEIGHTS_0"]).astype(float)
        if jw.dtype != float:
            jw = jw.astype(float)
        w = np.zeros((len(v), len(joints)), np.float32)
        for k in range(4):
            np.add.at(w, (np.arange(len(v)), jn[:, k]), jw[:, k])
        w /= np.maximum(w.sum(1), 1e-9)[:, None]
        # the file doubles points along the seams of its pictures: here the skin is one piece again. `same` says where each went
        _, first, self.same = np.unique(np.round(v, 5), axis=0, return_index=True, return_inverse=True)
        self.same = self.same.ravel()
        normal = np.zeros((len(first), 3))
        np.add.at(normal, self.same, self.file.read(at["NORMAL"]).astype(float))
        v, w, f = v[first], w[first], self.same[f]
        f = f[(f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])]
        super().__init__(v, f, w)
        self.at = {name: self.file.world(j)[:3, 3] for name, j in zip(self.bones, joints)}
        self.a["n"] = normal / np.maximum(np.linalg.norm(normal, axis=1), 1e-9)[:, None]
        self.others = {n["name"]: self.file.read(g["meshes"][n["mesh"]]["primitives"][0]["attributes"]["POSITION"]).astype(float)
                       for n in g["nodes"] if "mesh" in n and n is not node}
        self.other_faces = {n["name"]: self.file.read(g["meshes"][n["mesh"]]["primitives"][0]["indices"]).reshape(-1, 3).astype(int)
                            for n in g["nodes"] if "mesh" in n and n is not node}

    def other(self, name):
        """Another part of the body (its hair) as a mesh, with its material as the file has it (pictures by file name)."""
        g = self.file.g
        n = next(n for n in g["nodes"] if n.get("name") == name and "mesh" in n)
        prim = g["meshes"][n["mesh"]]["primitives"][0]
        at = prim["attributes"]
        v = self.file.read(at["POSITION"]).astype(float)
        jn, jw = self.file.read(at["JOINTS_0"]), self.file.read(at["WEIGHTS_0"]).astype(float)
        w = np.zeros((len(v), len(self.joints)), np.float32)
        for k in range(4):
            np.add.at(w, (np.arange(len(v)), jn[:, k]), jw[:, k])
        m = Mesh(v, self.file.read(prim["indices"]).reshape(-1, 3).astype(int), w)
        uv = self.file.read(at["TEXCOORD_0"]).astype(float)
        m.uv = np.stack([uv[:, 0], 1 - uv[:, 1]], 1)[m.f]
        mat = json.loads(json.dumps(g["materials"][prim["material"]]))
        pbr = mat.get("pbrMetallicRoughness", {})
        for holder, key in ((pbr, "baseColorTexture"), (pbr, "metallicRoughnessTexture"), (mat, "normalTexture")):
            if key in holder:
                holder[key] = g["images"][g["textures"][holder[key]["index"]]["source"]]["uri"]
        return m, mat

    def share(self, *starts):
        """How much each point follows the bones whose names start like this."""
        cols = [i for i, b in enumerate(self.bones) if b.startswith(starts)]
        return self.w[:, cols].sum(1)

    def weights_at(self, points, tree=None):
        """The bones of the skin nearest to each point."""
        tree = tree or self.tree()
        out = np.zeros((len(points), self.w.shape[1]), np.float32)
        for i, p in enumerate(points):
            loc, _, fi, _ = tree.find_nearest(Vector(p))
            a, b, c = self.f[fi]
            out[i] = self.w[[a, b, c]].T @ bary(np.array(loc), self.v[a], self.v[b], self.v[c])
        return out


def bary(p, a, b, c):
    v0, v1, v2 = b - a, c - a, p - a
    d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1
    den = d00 * d11 - d01 * d01
    if abs(den) < 1e-18:
        return np.array([1.0, 0, 0])
    v = (d11 * d20 - d01 * d21) / den
    w = (d00 * d21 - d01 * d20) / den
    return np.clip(np.array([1 - v - w, v, w]), 0, 1)


def clear(mesh, tree, least, only=None, rounds=1, reach=None):
    """Nothing of the cloth closer to the skin than `least` (a number or one per point), and nothing under it."""
    least = np.broadcast_to(np.asarray(least, float), (len(mesh.v),))
    for _ in range(rounds):
        for i in (range(len(mesh.v)) if only is None else np.nonzero(only)[0]):
            p = Vector(mesh.v[i])
            loc, n, _, d = tree.find_nearest(p)
            if reach is not None and d > reach:
                continue
            inside = (p - loc).dot(n) < 0
            if inside or d < least[i]:
                out = (p - loc).normalized() if d > 1e-6 and not inside else n
                if inside and d > 1e-6:
                    out = n
                mesh.v[i] = loc + out * least[i]


def room(body, tree, far=0.3):
    """How far each point of the skin can go out before it meets skin again: the other thigh, the ribs beside the arm."""
    out = np.full(len(body.v), far)
    n = body.a["n"]
    for i in range(len(body.v)):
        hit = tree.ray_cast(Vector(body.v[i] + n[i] * 0.004), Vector(n[i]), far)
        if hit[0] is not None:
            out[i] = hit[3] + 0.004
    return out


def smoothstep(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def along(p, chain):
    """Where points are along a row of joints: 0 at the first, 1 at the second..., and how far that is in metres from the first."""
    p = np.asarray(p, float)
    best_d = np.full(len(p), 1e9); t = np.zeros(len(p)); run = np.zeros(len(p))
    done = 0.0
    for k in range(len(chain) - 1):
        a, b = chain[k], chain[k + 1]
        ab = b - a
        L = np.linalg.norm(ab)
        s = (p - a) @ ab / (L * L)
        lo = -1e9 if k == 0 else 0
        hi = 1e9 if k == len(chain) - 2 else 1
        sc = np.clip(s, lo, hi)
        d = np.linalg.norm(p - (a + sc[:, None] * ab), axis=1)
        better = d < best_d
        best_d[better] = d[better]; t[better] = k + sc[better]; run[better] = done + sc[better] * L
        done += L
    return t, run


def box_uv(mesh, size, faces=None):
    """Cloth laid flat from the side it mostly faces: `size` metres of it fill the picture once."""
    if mesh.uv is None:
        mesh.uv = np.zeros((len(mesh.f), 3, 2))
    fn = np.abs(mesh.face_normals())
    fn[:, 1] *= 0.8                                    # rather from the front or the side than from above
    ax = fn.argmax(1)
    p = mesh.v[mesh.f]                                 # faces, 3, 3
    for axis, (u, v) in enumerate(((2, 1), (0, 2), (0, 1))):
        sel = ax == axis
        if faces is not None:
            sel &= faces
        mesh.uv[sel, :, 0] = p[sel][:, :, u] / size
        mesh.uv[sel, :, 1] = p[sel][:, :, v] / size


def grid(nu, nv, at, mat=0):
    """A sheet of nu by nv points; at(u, v) with u, v from 0 to 1 gives where each is. UVs are u, v."""
    u, v = np.meshgrid(np.linspace(0, 1, nu), np.linspace(0, 1, nv), indexing="ij")
    pts = np.array([at(a, b) for a, b in zip(u.ravel(), v.ravel())])
    f = []
    for i in range(nu - 1):
        for j in range(nv - 1):
            a, b, c, d = i * nv + j, (i + 1) * nv + j, (i + 1) * nv + j + 1, i * nv + j + 1
            f += [[a, b, c], [a, c, d]]
    m = Mesh(pts, f, np.zeros((len(pts), 1), np.float32), mat=np.full(len(f), mat))
    uv = np.stack([u.ravel(), v.ravel()], 1)
    m.uv = uv[m.f]
    return m


def tube(path, radius, sides=6, mat=0, closed=False, up=(0, 1, 0), flat=1.0, caps=True):
    """A round cord along a row of points."""
    path = np.asarray(path, float)
    n = len(path)
    radius = np.broadcast_to(np.asarray(radius, float), (n,))
    pts, f = [], []
    for i in range(n):
        a = path[(i - 1) % n] if closed or i > 0 else path[i]
        b = path[(i + 1) % n] if closed or i < n - 1 else path[i]
        t = (b - a) / max(np.linalg.norm(b - a), 1e-9)
        s = np.cross(t, up); s /= max(np.linalg.norm(s), 1e-9)
        o = np.cross(s, t)
        for k in range(sides):
            ang = 2 * np.pi * k / sides
            pts.append(path[i] + radius[i] * (np.cos(ang) * s + flat * np.sin(ang) * o))
    rings = n if closed else n - 1
    for i in range(rings):
        for k in range(sides):
            a, b = i * sides + k, i * sides + (k + 1) % sides
            c, d = ((i + 1) % n) * sides + (k + 1) % sides, ((i + 1) % n) * sides + k
            f += [[a, c, b], [a, d, c]]
    if caps and not closed:
        for i, flip in ((0, False), (n - 1, True)):
            c = len(pts); pts.append(path[i])
            for k in range(sides):
                a, b = i * sides + k, i * sides + (k + 1) % sides
                f.append([c, a, b] if not flip else [c, b, a])
    m = Mesh(np.array(pts), f, np.zeros((len(pts), 1), np.float32), mat=np.full(len(f), mat))
    m.uv = np.zeros((len(m.f), 3, 2))
    box_uv(m, 0.05)
    return m


def write(path, body, mesh, materials, name):
    """The piece as a glTF of its own, on a copy of the body's bones. materials: glTF materials; pictures are named by file."""
    src = body.file.g
    keep = set()

    def walk(i):
        keep.add(i)
        for c in src["nodes"][i].get("children", []):
            if "mesh" not in src["nodes"][c]:
                walk(c)
    body.file.world(0)
    top = body.joints[0]
    while top in body.file.parent:
        top = body.file.parent[top]
    walk(top)
    order = sorted(keep)
    to = {old: new for new, old in enumerate(order)}
    nodes = []
    for old in order:
        n = {k: v for k, v in src["nodes"][old].items() if k not in ("mesh", "skin", "children")}
        kids = [to[c] for c in src["nodes"][old].get("children", []) if c in to]
        if kids:
            n["children"] = kids
        nodes.append(n)
    # corners: a point is doubled where its picture place or its material differs
    f, uv = mesh.f, mesh.uv if mesh.uv is not None else np.zeros((len(mesh.f), 3, 2))
    vn = mesh.normals()
    hard = getattr(mesh, "hard", False)          # a sharp edge wherever two materials meet
    top4 = np.argsort(-mesh.w, axis=1)[:, :4]
    w4 = np.take_along_axis(mesh.w, top4, 1).astype(np.float32)
    w4 /= np.maximum(w4.sum(1), 1e-9)[:, None]
    top4 = np.where(w4 > 0, top4, 0)
    blob = bytearray()
    views, accs = [], []

    def put(arr, kind, comp, target=None, minmax=False):
        while len(blob) % 4:
            blob.append(0)
        data = np.ascontiguousarray(arr, TYPES[comp]).tobytes()
        v = {"buffer": 0, "byteOffset": len(blob), "byteLength": len(data)}
        if target:
            v["target"] = target
        blob.extend(data)
        views.append(v)
        a = {"bufferView": len(views) - 1, "componentType": comp, "count": len(arr), "type": kind}
        if minmax:
            a["min"], a["max"] = np.asarray(arr).min(0).tolist(), np.asarray(arr).max(0).tolist()
        accs.append(a)
        return len(accs) - 1

    # bones of the piece's own (mesh.extra: name, the body's bone it hangs on, where it is): the last columns of mesh.w
    binds = body.file.read(src["skins"][body.node["skin"]]["inverseBindMatrices"]).astype(np.float32)
    own = []
    for bone, on, where in getattr(mesh, "extra", []):
        parent = body.joints[body.bones.index(on)]
        world = body.file.world(parent)
        local = np.linalg.inv(world) @ np.append(where, 1.0)
        nodes.append({"name": bone, "translation": [float(x) for x in local[:3]]})
        nodes[to[parent]].setdefault("children", []).append(len(nodes) - 1)
        own.append(len(nodes) - 1)
        move = np.eye(4); move[:3, 3] = local[:3]
        binds = np.concatenate([binds, np.linalg.inv(world @ move).T.reshape(1, 16).astype(np.float32)])
    ibm = put(binds, "MAT4", 5126)
    prims = []
    for m in sorted(set(mesh.mat.tolist())):
        sel = mesh.mat == m
        corner_v = f[sel].ravel()
        corner_uv = np.round(uv[sel].reshape(-1, 2), 5)
        key = np.concatenate([corner_v[:, None].astype(float), corner_uv], 1)
        u, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        vi = corner_v[first]
        if hard:
            part = Mesh(mesh.v, f[sel], mesh.w)
            vn = part.normals()
        at = {"POSITION": put(mesh.v[vi].astype(np.float32), "VEC3", 5126, 34962, True),
              "NORMAL": put(vn[vi].astype(np.float32), "VEC3", 5126, 34962),
              "TEXCOORD_0": put(np.stack([corner_uv[first][:, 0], 1 - corner_uv[first][:, 1]], 1).astype(np.float32), "VEC2", 5126, 34962),
              "JOINTS_0": put(top4[vi].astype(np.uint8), "VEC4", 5121, 34962),
              "WEIGHTS_0": put(w4[vi], "VEC4", 5126, 34962)}
        idx = inv.reshape(-1).astype(np.uint32)
        prims.append({"attributes": at, "indices": put(idx, "SCALAR", 5125 if len(vi) > 65535 else 5123, 34963), "material": m})
    images, textures, mats = [], [], []

    def tex(file):
        if file not in images:
            images.append(file)
        return {"index": images.index(file)}
    for m in materials:
        m = json.loads(json.dumps(m))
        pbr = m.setdefault("pbrMetallicRoughness", {})
        for holder, key in ((pbr, "baseColorTexture"), (pbr, "metallicRoughnessTexture"), (m, "normalTexture"), (m, "occlusionTexture")):
            if isinstance(holder.get(key), str):
                holder[key] = tex(holder[key])
        mats.append(m)
    nodes.append({"name": name, "mesh": 0, "skin": 0})
    nodes[to[top]].setdefault("children", []).append(len(nodes) - 1)
    g = {"asset": {"version": "2.0", "generator": "Dead Six tools/soldier/build_clothes.py"}, "scene": 0, "scenes": [{"nodes": [to[top]]}],
         "nodes": nodes, "meshes": [{"name": name, "primitives": prims}], "materials": mats,
         "skins": [{"inverseBindMatrices": ibm, "joints": [to[j] for j in body.joints] + own, "name": "Armature"}],
         "accessors": accs, "bufferViews": views, "buffers": [{"byteLength": len(blob), "uri": os.path.basename(path)[:-5] + ".bin"}]}
    if images:
        g["images"] = [{"uri": i, "name": os.path.splitext(os.path.basename(i))[0], "mimeType": "image/jpeg" if i.endswith(".jpg") else "image/png"} for i in images]
        g["samplers"] = [{"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497}]
        g["textures"] = [{"sampler": 0, "source": i} for i in range(len(images))]
    json.dump(g, open(path, "w", newline="\n"), separators=(",", ":"))
    open(path[:-5] + ".bin", "wb").write(blob)
    return sum(len(mesh.f[mesh.mat == m]) for m in set(mesh.mat.tolist()))
