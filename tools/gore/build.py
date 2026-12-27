"""Cuts the zombies and soldiers of the Unity version into the parts that can be shot off, with torn flesh and bone where they were.

    python3 tools/gore/build.py [walker runner brute boss soldier plo armbands_blue]

Reads the copies that tools/unity/pack.py made (unity/Assets/Resources), so run this again after making those again. Writes
<name>_parts.gltf next to each: the same bones and materials, in pieces that together are exactly the whole model.
Every piece has a node of its own, called <what><limb>_<number>. What is "part" (a piece of the body), "stump" (the wound on the body) or
"end" (the wound on the limb that came off); limb is the number in World/Limb.cs. Needs numpy and pillow.
"""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "unity"))
from paint import paint                                                             # noqa: E402

RES = os.path.join(HERE, "..", "..", "unity", "Assets", "Resources")
MODELS = {"walker": "Zombies", "runner": "Zombies", "brute": "Zombies", "boss": "Zombies",
          "soldier": "Characters", "plo": "Characters", "armbands_blue": "Characters"}

# limb: the bone it's cut in, the bone that one points at, how far along, the bones inside (how far off the middle, how thick; shares of the limb's radius)
ONE, TWO = [(0, 0, 0.27)], [(-0.34, 0.05, 0.19), (0.34, -0.05, 0.17)]
CUTS = {1: ("neck02", "head", 0.15, [(0, 0.12, 0.34)]),
        2: ("upperarm01.L", "lowerarm01.L", 0.60, ONE), 3: ("upperarm01.R", "lowerarm01.R", 0.60, ONE),
        4: ("lowerarm01.L", "wrist.L", 0.42, TWO), 5: ("lowerarm01.R", "wrist.R", 0.42, TWO),
        6: ("upperleg01.L", "lowerleg01.L", 0.52, ONE), 7: ("upperleg01.R", "lowerleg01.R", 0.52, ONE),
        8: ("lowerleg01.L", "foot.L", 0.38, TWO), 9: ("lowerleg01.R", "foot.R", 0.38, TWO)}
FINE = 0.013                    # triangles by the cut get no longer than this, in metres
SOAKED = 0.13                   # how far blood soaked in
AROUND, ALONG = 60, 15          # corners of the torn flesh

KIND = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDE = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def numbers(d, b, i):
    a = d["accessors"][i]
    v = d["bufferViews"][a["bufferView"]]
    t, n = np.dtype(KIND[a["componentType"]]), WIDE[a["type"]]
    step = v.get("byteStride", t.itemsize * n)
    at = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    return np.ndarray((a["count"], n), t, b, at, (step, t.itemsize)).copy()


# ---------------------------------------------------------------- a mesh here: rows of position 0:3, normal 3:6, picture 6:8, color 8:12, weights 12:
class Mesh:
    def __init__(self, look, rows, faces):
        self.look, self.rows, self.faces = look, rows, faces

    def tidy(self):
        used, faces = np.unique(self.faces, return_inverse=True)
        return Mesh(self.look, self.rows[used], faces.reshape(-1, 3))


def finer(m, near):
    """Splits the long triangles close to the cut, so its edge can be ragged."""
    for _ in range(4):
        at = m.rows[:, :3]
        close = near(m.rows)[m.faces].any(1)
        sides = at[m.faces] - at[np.roll(m.faces, -1, 1)]
        split = close & (np.linalg.norm(sides, axis=2).max(1) > FINE)
        if not split.any():
            break
        f = m.faces[split]
        pairs = np.sort(np.stack([f, np.roll(f, -1, 1)], 2).reshape(-1, 2), 1)
        pairs, which = np.unique(pairs, axis=0, return_inverse=True)
        mid = which.reshape(-1, 3) + len(m.rows)
        a, b, c = f.T
        ab, bc, ca = mid.T
        new = np.concatenate([np.stack(x, 1) for x in ((a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca))])
        m = Mesh(m.look, np.concatenate([m.rows, m.rows[pairs].mean(1)]), np.concatenate([m.faces[~split], new]))
    return m


def saw(m, far):
    """far: for each corner, how far past the cut. -> what's before it, what's past it, and the corners on the edge."""
    far = np.where(np.abs(far) < 1e-7, 1e-7, far)
    past = far[m.faces] > 0
    n = past.sum(1)
    mixed = np.flatnonzero((n > 0) & (n < 3))
    rows, count, known, made = [], len(m.rows), {}, []

    def edge(i, j):
        key = (i, j) if i < j else (j, i)
        if key not in known:
            i, j = key
            rows.append(m.rows[i] + (m.rows[j] - m.rows[i]) * (far[i] / (far[i] - far[j])))
            known[key] = count + len(rows) - 1
        return known[key]

    before, after = [], []
    for t in mixed:
        f, p = m.faces[t], past[t]
        i = int(np.flatnonzero(p == (n[t] == 1))[0])               # the corner that's alone on its side
        a, b, c = int(f[i]), int(f[(i + 1) % 3]), int(f[(i + 2) % 3])
        ab, ac = edge(a, b), edge(a, c)
        alone, rest = (after, before) if n[t] == 1 else (before, after)
        alone.append((a, ab, ac))
        rest += [(ab, b, c), (ab, c, ac)]
    every = np.concatenate([m.rows, np.array(rows).reshape(-1, m.rows.shape[1])])
    side = lambda whole, cut: Mesh(m.look, every, np.concatenate([m.faces[n == whole], np.array(cut, int).reshape(-1, 3)]))
    return side(0, before), side(3, after), every[count:]


def ring(values, angles, bins=AROUND):
    """Averages by angle, with the gaps filled in from both sides. -> those, and how much of the circle had something."""
    which = ((angles / (2 * np.pi)) % 1 * bins).astype(int) % bins
    n = np.bincount(which, minlength=bins)
    total = np.bincount(which, values, bins)
    has = np.flatnonzero(n)
    mean = total[has] / n[has]
    x = np.concatenate([has - bins, has, has + bins])
    return np.interp(np.arange(bins), x, np.tile(mean, 3)), len(has) / bins


def smooth(values, times):
    for _ in range(times):
        values = (np.roll(values, 1, 0) + 2 * values + np.roll(values, -1, 0)) / 4
    return values


def grid(rows, cols, closed=True):
    """The triangles of a sheet that goes around."""
    i, j = np.meshgrid(np.arange(rows - 1), np.arange(cols - 1), indexing="ij")
    a = (i * cols + j).ravel()
    return np.concatenate([np.stack([a, a + 1, a + cols], 1), np.stack([a + 1, a + cols + 1, a + cols], 1)])


def shade(at, faces, weld=None):
    """Normals, worked out from the shape. weld: corners with the same number get the same one."""
    n = np.zeros_like(at)
    cross = np.cross(at[faces[:, 1]] - at[faces[:, 0]], at[faces[:, 2]] - at[faces[:, 0]])
    for k in range(3):
        np.add.at(n, faces[:, k], cross)
    if weld is not None:
        total = np.zeros((weld.max() + 1, 3))
        np.add.at(total, weld, n)
        n = total[weld]
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


class Cut:
    def __init__(self, limb, joints, names, kids, size):
        bone, end, share, self.inside = CUTS[limb]
        self.limb, self.size = limb, size
        a, b = joints[bone], joints[end]
        self.at, self.way = a + (b - a) * share, (b - a) / np.linalg.norm(b - a)
        if limb == 1:
            self.way = joints["head"] - joints["neck01"] + [0, 0.02, 0]
            self.way /= np.linalg.norm(self.way)
        self.one = np.cross(self.way, [0, 0, 1.0])
        self.one /= np.linalg.norm(self.one)
        self.two = np.cross(self.way, self.one)
        below = kids(bone)
        self.chain = np.array([n in below for n in names])
        self.rng = np.random.default_rng(100 + limb)

    def along(self, at):
        return (at - self.at) @ self.way

    def angle(self, at):
        d = at - self.at
        return np.arctan2(d @ self.two, d @ self.one) % (2 * np.pi)

    def rag(self, angle, cloth):
        """How uneven it's torn, in metres: cloth in long points, skin in short ones."""
        rng = np.random.default_rng(self.limb * 10 + cloth)
        total = np.zeros_like(angle)
        for waves, power in ((2, 0.35), (3, 0.4), (5, 0.5), (8, 0.5), (13, 0.4), (21, 0.25)):
            x = (angle * waves + rng.random() * 6.28) / (2 * np.pi) % 1
            total += power * (np.abs(x * 2 - 1) * 2 - 1) * rng.uniform(0.6, 1.3)       # points, not waves
        return total * (0.013 if cloth else 0.0085) * self.size

    def split(self, m, hair):
        """-> before, after, edge corners"""
        if hair and self.limb == 1:
            return Mesh(m.look, m.rows, m.faces[:0]), m, m.rows[:0]
        if "apron" in m.look:                               # that stays on, whatever is under it
            return m, Mesh(m.look, m.rows, m.faces[:0]), m.rows[:0]
        cloth = is_cloth(m.look)
        reach = 0.05 * self.size
        m = finer(m, lambda r: (np.abs(self.along(r[:, :3])) < reach) & (r[:, 12:] @ self.chain > 0.3))
        weight = m.rows[:, 12:] @ self.chain
        far = self.along(m.rows[:, :3]) - self.rag(self.angle(m.rows[:, :3]), cloth)
        if self.limb == 1:                                  # everything the skull carries goes along, however low it hangs; collars stay
            far = np.where(weight > 0.97, np.maximum(far, 1e-4) if cloth else far, far)
        return saw(m, np.where(weight > (0.1 if self.limb == 1 and not cloth else 0.4), far, -1.0))

    # ------------------------------------------------------------ the wound
    def outline(self, edges):
        """edges: (look, corners on the edge). The innermost thing that goes most of the way around: skin under cloth, or else the cloth."""
        best = None
        skin = [e for look, e in edges if not is_cloth(look) and "outh" not in look and "air" not in look]      # the head and the body may meet right here
        for look, e in edges + [("skin", np.concatenate(skin) if skin else np.zeros((0, 3)))]:
            if len(e) < 12:
                continue
            p = e[:, :3] - self.at
            r = np.hypot(p @ self.one, p @ self.two)
            mean, share = ring(r, self.angle(e[:, :3]))
            if share > 0.55 and (best is None or mean.mean() < best[0].mean()):
                best = (mean, look, e)
        if best is None:
            return None
        mean, look, e = best
        if not is_cloth(look):                              # a throat or a jaw inside doesn't count: the wound goes to the outside
            for _ in range(3):
                r = np.hypot((e[:, :3] - self.at) @ self.one, (e[:, :3] - self.at) @ self.two)
                far, _ = ring(r, self.angle(e[:, :3]))
                e = e[r > 0.93 * far[(self.angle(e[:, :3]) / (2 * np.pi) * AROUND).astype(int) % AROUND]]
            mean = ring(np.hypot((e[:, :3] - self.at) @ self.one, (e[:, :3] - self.at) @ self.two), self.angle(e[:, :3]))[0]
        p = e[:, :3]
        self.radius = smooth(mean, 1) * (0.93 if is_cloth(look) else 0.995)
        self.rim, _ = ring(self.along(p), self.angle(p))
        self.weights = np.stack([ring(e[:, 12 + j], self.angle(p))[0] for j in range(e.shape[1] - 12)], 1)
        self.middle = self.weights.mean(0)
        self.edges = edges
        self.r = self.radius.mean()
        return self

    def rows(self, at, uv, faces, weights, weld=None):
        return np.concatenate([at, shade(at, faces, weld), uv, np.ones((len(at), 4)), weights], 1)

    def place(self, x, y, z):
        return self.at + x[..., None] * self.one + y[..., None] * self.two + z[..., None] * self.way

    def wound(self, side, here):
        """side: 1 for the wound on the body, which points along the limb; -1 for the one on the limb. here: the pieces it's on."""
        rng, r = self.rng, self.r
        out = []
        # the meat: ropes of muscle, each torn off at its own length, narrowing towards the bone
        n = 6 if r < 0.05 else 8
        mids = (np.arange(n) + rng.uniform(-0.28, 0.28, n)) / n * 2 * np.pi
        long = rng.uniform(0.35, 1.25, n) * min(r, 0.075 * self.size) * (0.8 if side > 0 else 1.0)
        a = np.arange(AROUND) / AROUND * 2 * np.pi
        off = np.abs((a[:, None] - mids[None] + np.pi) % (2 * np.pi) - np.pi)
        near = np.sort(off, 1)
        which = off.argmin(1)
        groove = np.clip(1 - (near[:, 1] - near[:, 0]) * n / 3.2, 0, 1) ** 2             # 1 between two ropes
        length = long[which] * (1 - 0.35 * groove) + rng.uniform(-0.1, 0.1, AROUND) * r
        length = smooth(length, 1)
        s = np.linspace(0, 1, ALONG)[:, None]
        turn = np.minimum(s / 0.68, 1)
        core = 0.30 * r * (1.4 if len(self.inside) > 1 else 1)
        narrow = 1 - 0.40 * turn ** 1.6 - 0.18 * np.sin(np.pi * turn) * groove
        closing = np.clip((s - 0.68) / 0.32, 0, 1)
        radius = self.radius[None] * narrow * (1 - closing) + core * closing
        fibres = rng.normal(0, 0.034, AROUND) + smooth(rng.normal(0, 0.07, AROUND), 1)
        radius *= 1 + fibres[None] * np.sin(np.pi * np.clip(s * 0.9 + 0.05, 0, 1))
        radius *= 1 + rng.normal(0, 0.018, (ALONG, AROUND)) * np.sin(np.pi * np.clip(s, 0, 1))
        high = length[None] * turn - 0.30 * r * closing ** 1.5 + rng.normal(0, 0.016, (ALONG, AROUND)) * r * np.sin(np.pi * s)
        z = self.rim[None] - side * 0.006 * self.size + side * high
        x, y = radius * np.cos(a), radius * np.sin(a)
        close = lambda v: np.concatenate([v, v[:, :1]], 1)
        at = self.place(close(x), close(y), close(z))
        # one lid over the hole in the middle
        lid = self.place(np.full(AROUND + 1, 0.0), np.full(AROUND + 1, 0.0), np.full(AROUND + 1, z[-1].mean() - side * 0.12 * r))
        at = np.concatenate([at, lid[None]]).reshape(-1, 3)
        u = np.tile(np.arange(AROUND + 1) / AROUND * max(1, round(r / 0.05)), ALONG + 1)
        v = np.repeat(np.append(s[:, 0] * 0.93, 0.98), AROUND + 1)
        faces = grid(ALONG + 1, AROUND + 1)
        if side < 0:
            faces = faces[:, ::-1]
        weld = np.arange(len(at)).reshape(-1, AROUND + 1)
        weld[:, -1] = weld[:, 0]
        k = np.repeat(np.append(s[:, 0], 1), AROUND + 1)[:, None]
        own = np.tile(np.concatenate([self.weights, self.weights[:1]]), (ALONG + 1, 1))
        weights = own * (1 - k) + self.middle * k
        out.append(("GoreFlesh", self.rows(at, np.stack([u, v], 1), faces, weights, weld.ravel()), faces))
        out += self.strands(side, a, x, y, z, rng)
        out += self.bones(side, z, core, rng)
        out += self.flaps(side, rng, {m.look for m in here if len(m.faces)})
        return out

    def tube(self, line, thick, sides, uv, side):
        """A thin rope along a line of points."""
        way = np.gradient(line, axis=0)
        way /= np.linalg.norm(way, axis=1, keepdims=True)
        one = np.cross(way, self.one + 0.3 * self.two)
        one /= np.linalg.norm(one, axis=1, keepdims=True)
        two = np.cross(way, one)
        a = np.arange(sides + 1) / sides * 2 * np.pi
        at = line[:, None] + (np.cos(a)[None, :, None] * one[:, None] + np.sin(a)[None, :, None] * two[:, None]) * thick[:, None, None]
        faces = grid(len(line), sides + 1)
        weld = np.arange(at.shape[0] * at.shape[1]).reshape(at.shape[:2])
        weld[:, -1] = weld[:, 0]
        u = np.tile(a / (2 * np.pi), len(line)) * uv[1] + uv[0]
        v = np.repeat(np.linspace(uv[2], uv[3], len(line)), sides + 1)
        at = at.reshape(-1, 3)
        return at, np.stack([u, v], 1), faces, weld.ravel()

    def strands(self, side, a, x, y, z, rng):
        """Sinews and threads of meat that hang out of it."""
        out = []
        for _ in range(11 if side > 0 else 14):
            i, j = rng.integers(3, 11), rng.integers(AROUND)
            start = self.place(x[i, j], y[i, j], z[i, j] - side * 0.004)
            away = np.cos(a[j]) * self.one + np.sin(a[j]) * self.two
            curl = rng.normal(0, 0.5, 3)
            long = rng.uniform(0.35, 1.5) * min(self.r, 0.06 * self.size)
            t = np.linspace(0, 1, 11)[:, None]
            swing = np.sin(t * rng.uniform(3, 7) + rng.random() * 6) * rng.normal(0, 0.10, 3) + np.sin(t * rng.uniform(8, 13)) * rng.normal(0, 0.035, 3)
            line = start + (side * self.way * t * (1 - 0.35 * t) + away * (0.1 * t + rng.uniform(0.0, 0.7) * t ** 2) + curl * 0.6 * t ** 2 + swing * t) * long
            thick = rng.uniform(0.0010, 0.0030) * self.size * (1 - t[:, 0] * 0.6) * (1 + 0.35 * np.sin(t[:, 0] * rng.uniform(5, 14) + rng.random() * 6))
            thick[-1] *= 0.3
            at, uv, faces, weld = self.tube(line, thick, 5, (rng.random(), 0.10, 0.25, 0.9), side)
            out.append(("GoreFlesh", self.rows(at, uv, faces, np.tile(self.middle, (len(at), 1)), weld), faces))
        return out

    def bones(self, side, z, core, rng):
        """Broken off with a jagged, hollow end. More of it shows on the limb than on the body."""
        out, sides, r = [], 18, self.r
        meat = z[-1].mean()
        most = (z.max() if side > 0 else -z.min())
        for ox, oy, thick in self.inside:
            thick *= min(r, 0.062 * self.size)
            tip = side * most + side * min(r, 0.05 * self.size) * (rng.uniform(0.25, 0.5) if side > 0 else rng.uniform(0.9, 1.3))
            a = np.arange(sides) / sides * 2 * np.pi
            slant = rng.random() * 6.28
            jag = (0.8 * np.cos(a - slant) + rng.uniform(-0.55, 0.55, sides)) * thick * 1.2
            levels = np.linspace(0, 1, 9)
            swell = 1 + (0.16 * np.sin(levels * 13) if self.limb == 1 else 0.05 * np.sin(levels * 5 + slant))       # the neck is a stack of small bones
            shape = 1 + 0.07 * np.cos(2 * (a - slant)) + 0.05 * np.cos(3 * a)
            zs = meat - side * 0.012 + (tip - meat) * levels[:, None] + side * jag[None] * levels[:, None] ** 3
            rs = thick * shape[None] * swell[:, None] * rng.uniform(0.95, 1.05, (9, sides))
            inner_z = np.stack([zs[-1] - side * thick * 0.06, zs[-1] - side * thick * 1.0, np.full(sides, zs[-1].mean() - side * thick * 1.3)])
            inner_r = thick * shape[None] * np.array([0.62, 0.55, 0.0])[:, None]
            zs, rs = np.concatenate([zs, inner_z]), np.concatenate([rs, inner_r])
            v = np.append(np.linspace(0.02, 0.79, 9), [0.845, 0.92, 0.99])
            wrap = lambda q: np.concatenate([q, q[:, :1]], 1)
            x, y = ox * r + rs * np.cos(a), oy * r + rs * np.sin(a)
            at = self.place(wrap(x), wrap(y), wrap(zs)).reshape(-1, 3)
            faces = grid(len(v), sides + 1)
            if side < 0:
                faces = faces[:, ::-1]
            weld = np.arange(len(at)).reshape(-1, sides + 1)
            weld[:, -1] = weld[:, 0]
            uv = np.stack([np.tile(np.arange(sides + 1) / sides, len(v)), np.repeat(v, sides + 1)], 1)
            out.append(("GoreBone", self.rows(at, uv, faces, np.tile(self.middle, (len(at), 1)), weld.ravel()), faces))
        return out

    def flaps(self, side, rng, here):
        """Points of skin and cloth that were pulled along and curl away from the wound."""
        out = []
        for look, e in self.edges:
            if len(e) < 12 or look not in here or "outh" in look or "air" in look:
                continue
            angles = self.angle(e[:, :3])
            for _ in range(5 if is_cloth(look) else 4):
                a = angles[rng.integers(len(e))]
                near = np.flatnonzero(np.abs((angles - a + np.pi) % (2 * np.pi) - np.pi) < 0.22)
                if len(near) < 3:
                    continue
                order = near[np.argsort((angles[near] - a + np.pi) % (2 * np.pi))]
                p, q = e[order[0]], e[order[-1]]
                wide = np.linalg.norm(p[:3] - q[:3])
                if wide < 0.006 * self.size or wide > 0.042 * self.size or np.linalg.norm(p[6:8] - q[6:8]) > 0.12:
                    continue
                mid = (p + q) / 2
                away = mid[:3] - self.at
                away -= self.way * (away @ self.way)
                away /= np.linalg.norm(away)
                across = (q[:3] - p[:3]) / wide
                long = rng.uniform(0.7, 1.7) * wide
                bend, lean = rng.uniform(0.15, 0.9), rng.uniform(-0.4, 0.4)
                at, uv = [], []
                for i, t in enumerate(np.linspace(0, 1, 6)):
                    c = mid[:3] - side * self.way * 0.002 + (side * self.way * t + away * bend * t * t + across * lean * t * t) * long
                    w = wide / 2 * (1 - t ** 1.3) * rng.uniform(0.85, 1.1)
                    for k in (-1, 0, 1):
                        at.append(c + across * w * k + away * 0.002 * (k == 0) * (1 - t))
                        uv.append(mid[6:8] + (q[6:8] - p[6:8]) * 0.5 * k * (1 - t))
                at, uv = np.array(at), np.array(uv)
                f = grid(6, 3)
                n = shade(at, f)
                if (n[1] @ away) < 0:
                    f, n = f[:, ::-1], -n
                row = lambda n: np.concatenate([at, n, uv, np.ones((len(at), 4)), np.tile((p[12:] + q[12:]) / 2, (len(at), 1))], 1)
                back = f[:, ::-1] + len(at)
                out.append((look, np.concatenate([row(n), row(-n)]), np.concatenate([f, back])))
                wet = np.concatenate([row(n), row(-n)])                     # both sides are bloody
                wet[:, :3] += wet[:, 3:6] * 0.0009 * self.size
                down = np.repeat(np.linspace(0.02, rng.uniform(0.15, 0.45), 6), 3)
                wet[:, 6:8] = np.stack([a / 6.283 + np.tile([-0.02, 0, 0.02], 12), np.tile(down[::-1], 2)], 1)
                out.append(("GoreBlood", wet, np.concatenate([f, back])))
        return out

    def soaked(self, meshes, side):
        """Blood on what's next to the wound: the same surface once more, a hair further out."""
        out = []
        for m in meshes:
            if "outh" in m.look or "air" in m.look or "apron" in m.look or not len(m.faces):
                continue
            at = m.rows[:, :3]
            far = self.along(at) * -side
            deep = SOAKED * self.size * min(1, 0.45 + self.r / 0.09) * (0.6 if self.limb == 1 else 1)
            ok = (far > -0.05 * self.size) & (far < deep) & (m.rows[:, 12:] @ self.chain > (0.25 if self.limb != 1 else 0.05))
            if self.limb == 1 and side < 0:
                ok &= far < 0.75 * deep
            faces = m.faces[ok[m.faces].all(1)]
            if not len(faces):
                continue
            rows = m.rows[faces.ravel()].copy()
            rows[:, :3] += rows[:, 3:6] * 0.0011 * self.size
            a = (self.angle(rows[:, :3]) / (2 * np.pi)).reshape(-1, 3)
            a = np.where((a.max(1, keepdims=True) - a.min(1, keepdims=True) > 0.5) & (a < 0.5), a + 1, a)
            rows[:, 6] = a.ravel()
            rows[:, 7] = np.clip(far[faces.ravel()] / deep, 0.01, 0.99)
            rows, which = np.unique(rows.round(6), axis=0, return_inverse=True)
            out.append(("GoreBlood", rows, which.reshape(-1, 3)))
        return out


def without_scraps(m, cut):
    """A sleeve that ends just past the cut would leave a loose ring of cloth in the air."""
    if not len(m.faces):
        return m
    spots, same = np.unique(m.rows[:, :3].round(5), axis=0, return_inverse=True)
    f, label = same[m.faces], np.arange(len(spots))
    while True:
        least = label[f].min(1)
        new = label.copy()
        for k in range(3):
            np.minimum.at(new, f[:, k], least)
        new = new[new]
        if (new == label).all():
            break
        label = new
    reach = np.full(len(spots), -1.0)
    np.maximum.at(reach, label[f[:, 0]], cut.along(m.rows[:, :3])[m.faces].max(1))
    return Mesh(m.look, m.rows, m.faces[reach[label[f[:, 0]]] > 0.075 * cut.size])


def is_cloth(look):
    return any(w in look.lower() for w in ("pants", "shirt", "apron", "uniform", "gear", "armband"))


# ---------------------------------------------------------------- writing
class Writer:
    def __init__(self):
        self.b, self.views, self.slots = bytearray(), [], []

    def put(self, data, kind, code, target=None, normal=False, ends=False):
        while len(self.b) % 4:
            self.b.append(0)
        self.views.append({"buffer": 0, "byteOffset": len(self.b), "byteLength": data.nbytes, **({"target": target} if target else {})})
        self.b += data.tobytes()
        a = {"bufferView": len(self.views) - 1, "componentType": code, "count": len(data), "type": kind}
        if normal:
            a["normalized"] = True
        if ends:
            a.update(min=data.min(0).tolist(), max=data.max(0).tolist())
        self.slots.append(a)
        return len(self.slots) - 1

    def mesh(self, rows, faces, uv=True, color=False):
        order = np.argsort(-rows[:, 12:], 1)[:, :4]
        w = np.take_along_axis(rows[:, 12:], order, 1)
        w = w / w.sum(1, keepdims=True) * 255
        whole = np.floor(w)
        left = (255 - whole.sum(1)).astype(int)
        rank = np.argsort(np.argsort(-(w - whole), 1), 1)
        whole += rank < left[:, None]
        order[whole == 0] = 0
        at = {"POSITION": self.put(rows[:, :3].astype(np.float32), "VEC3", 5126, 34962, ends=True),
              "NORMAL": self.put((rows[:, 3:6] / np.maximum(np.linalg.norm(rows[:, 3:6], axis=1, keepdims=True), 1e-9)).astype(np.float32), "VEC3", 5126, 34962)}
        if uv:
            at["TEXCOORD_0"] = self.put(rows[:, 6:8].astype(np.float32), "VEC2", 5126, 34962)
        if color:
            at["COLOR_0"] = self.put((rows[:, 8:12] * 255 + 0.5).astype(np.uint8), "VEC4", 5121, 34962, True)
        at["JOINTS_0"] = self.put(order.astype(np.uint8), "VEC4", 5121, 34962)
        at["WEIGHTS_0"] = self.put(whole.astype(np.uint8), "VEC4", 5121, 34962, True)
        wide = len(rows) > 65535
        return at, self.put(faces.reshape(-1, 1).astype(np.uint32 if wide else np.uint16), "SCALAR", 5125 if wide else 5123, 34963)


def build(name):
    folder = os.path.join(RES, MODELS[name])
    d = json.load(open(os.path.join(folder, name + ".gltf")))
    b = open(os.path.join(folder, d["buffers"][0]["uri"]), "rb").read()
    skin = d["skins"][0]
    names = [d["nodes"][j]["name"] for j in skin["joints"]]
    inverse = numbers(d, b, skin["inverseBindMatrices"])
    joints = {n: np.linalg.inv(m.reshape(4, 4).T.astype(float))[:3, 3] for n, m in zip(names, inverse)}
    called = {n.get("name"): n for n in d["nodes"]}

    def kids(bone):
        got, todo = set(), [called[bone]]
        while todo:
            n = todo.pop()
            got.add(n["name"])
            todo += [d["nodes"][c] for c in n.get("children", [])]
        return got

    size = float(np.linalg.norm(joints["upperleg01.L"] - joints["foot.L"])) / 0.88         # next to the walker
    meshes, plain, colored = [], set(), set()
    for n in d["nodes"]:
        if "mesh" not in n:
            continue
        for p in d["meshes"][n["mesh"]]["primitives"]:
            a = p["attributes"]
            look = d["materials"][p["material"]]["name"]
            at = numbers(d, b, a["POSITION"]).astype(float)
            weights = np.zeros((len(at), len(names)))
            w, j = numbers(d, b, a["WEIGHTS_0"]).astype(float), numbers(d, b, a["JOINTS_0"]).astype(int)
            w /= w.sum(1, keepdims=True)
            for k in range(4):
                np.add.at(weights, (np.arange(len(at)), j[:, k]), w[:, k])
            uv = numbers(d, b, a["TEXCOORD_0"]).astype(float) if "TEXCOORD_0" in a else np.zeros((len(at), 2))
            color = numbers(d, b, a["COLOR_0"]) / 255 if "COLOR_0" in a else np.ones((len(at), 4))
            if "TEXCOORD_0" not in a:
                plain.add(look)
            if "COLOR_0" in a:
                colored.add(look)
            meshes.append(Mesh(look, np.concatenate([at, numbers(d, b, a["NORMAL"]), uv, color, weights], 1), numbers(d, b, p["indices"]).reshape(-1, 3).astype(int)))

    cuts = {limb: Cut(limb, joints, names, kids, size) for limb in CUTS}
    parts, edges = {0: meshes}, {limb: [] for limb in CUTS}
    for limb in CUTS:
        whole = {4: 2, 5: 3, 8: 6, 9: 7}.get(limb, 0)
        before, after = [], []
        for m in parts[whole]:
            one, two, edge = cuts[limb].split(m, "hair" in m.look.lower())
            before.append(one)
            after.append(without_scraps(two, cuts[limb]) if is_cloth(m.look) else two)
            edges[limb].append((m.look, edge))
        parts[whole], parts[limb] = before, after

    pieces = {f"part{limb}": [(m.look, m.rows, m.faces) for m in ms] for limb, ms in parts.items()}
    dress = name.startswith("armbands")
    for limb, c in cuts.items():
        if dress:
            continue
        if not c.outline(edges[limb]):
            raise SystemExit(f"{name}: nothing to cut for limb {limb}")
        whole = {4: 2, 5: 3, 8: 6, 9: 7}.get(limb, 0)
        pieces[f"stump{limb}"] = c.wound(1, parts[whole]) + c.soaked(parts[whole], 1)
        pieces[f"end{limb}"] = c.wound(-1, parts[limb]) + c.soaked(parts[limb], -1)
        print(f"  {name} {limb}: radius {c.r * 100:.1f} cm")

    out = Writer()
    looks = {m["name"]: i for i, m in enumerate(d["materials"])}
    if not dress:
        paint(folder, folder.endswith("Zombies"))
        for look, how in (("GoreFlesh", {}), ("GoreBone", {}), ("GoreBlood", {"alphaMode": "MASK", "alphaCutoff": 0.5})):
            what = look[4:].lower()
            maps = []
            for kind in ("albedo", "normal", "orm"):
                file = f"gore_{what}_{kind}"
                d["images"].append({"name": file, "uri": file + (".png" if file == "gore_blood_albedo" else ".jpg")})
                d["textures"].append({"source": len(d["images"]) - 1, "sampler": 0})
                maps.append(len(d["textures"]) - 1)
            m = {"name": look, "pbrMetallicRoughness": {"baseColorTexture": {"index": maps[0]}}, "doubleSided": what != "bone", **how}
            m["pbrMetallicRoughness"]["metallicRoughnessTexture"] = {"index": maps[2]}
            m["normalTexture"] = {"index": maps[1]}
            looks[look] = len(d["materials"])
            d["materials"].append(m)

    for n in d["nodes"]:
        n.pop("mesh", None)
        n.pop("skin", None)
    d["meshes"], triangles = [], 0
    top = next(n for n in d["nodes"] if n["name"] == "Armature")
    for piece, all_ in pieces.items():
        by = {}
        for look, rows, faces in all_:
            if len(faces):
                by.setdefault(look, []).append(Mesh(look, rows, faces).tidy())
        for k, (look, ms) in enumerate(by.items()):
            start = np.cumsum([0] + [len(m.rows) for m in ms])
            rows, faces = np.concatenate([m.rows for m in ms]), np.concatenate([m.faces + s for m, s in zip(ms, start)])
            at, index = out.mesh(rows, faces, look not in plain, look in colored)
            d["meshes"].append({"name": f"{piece}_{k}", "primitives": [{"attributes": at, "indices": index, "material": looks[look], "mode": 4}]})
            d["nodes"].append({"name": f"{piece}_{k}", "mesh": len(d["meshes"]) - 1, "skin": 0})
            top.setdefault("children", []).append(len(d["nodes"]) - 1)
            triangles += len(faces)
    skin["inverseBindMatrices"] = out.put(inverse.astype(np.float32), "MAT4", 5126)
    d.pop("animations", None)
    d.update(accessors=out.slots, bufferViews=out.views, buffers=[{"uri": f"{name}_parts.bin", "byteLength": len(out.b)}])
    open(os.path.join(folder, f"{name}_parts.bin"), "wb").write(out.b)
    json.dump(d, open(os.path.join(folder, f"{name}_parts.gltf"), "w"), separators=(",", ":"))
    print(f"{name}: {triangles} triangles in {len(d['meshes'])} pieces, {len(out.b) / 1e6:.1f} MB", flush=True)


if __name__ == "__main__":
    for model in sys.argv[1:] or MODELS:
        build(model)
