"""Clothes for the base bodies (build_base.py): every piece is a file of its own that hangs on the body's bones, one cut for the
man and one for the woman, so the game can put any of them on and take them off (Wardrobe.cs).

  python3 build_clothes.py <Characters dir> [--only=hoodie,pants] [--sex=man]

Reads man.gltf and woman.gltf there. Writes Clothes/<piece>_<man|woman>.gltf, and Data/wardrobe.json beside Characters, and marks
in the bodies which skin each piece covers (see COVER). Needs bpy (for mathutils), numpy; cloth_textures.py makes the weaves.

How it is done, and why (the way shipped games with a wardrobe do it):
  * A piece is cut out of the body's own skin and moved off it. So it has the body's own bones in the body's own amounts: where
    the skin goes, the cloth goes, and cloth under the arm follows the ribs and the arm as the armpit does. That is what keeps a
    shirt from being pulled out into a web when the hands go up: no point of the shirt hangs between two bones that its skin
    doesn't hang between. (Clothes whose weights are painted separately get that web where the sleeve's side of the armhole
    follows the arm and the other side the ribs.)
  * Cloth is not skin: it lies on what points up (shoulders, the top of the arm), hangs from the widest place above it
    (the chest, the seat) and is gathered in ribbed bands at wrists, waist and ankles. See `shell`, `hang`, `band`.
  * Where cloth covers it, the skin isn't drawn at all: nothing can poke through in any pose. Each body point says which
    pieces cover it (TEXCOORD_1.x, a sum of the pieces' numbers), from a little inside each opening.
  * Layers never fight: trousers sit closer than any top at the hips, shoe collars closer than trouser cuffs, and a chain is
    made once for thin tops and once for thick ones.
"""
import json, os, shutil, sys
import numpy as np
import bpy              # only for the mathutils that comes with it
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cloth_mesh import Body, Mesh, clear, room, smoothstep, along, box_uv, grid, tube, write

ARGS = sys.argv[1:]
FOLDER = os.path.abspath(next(a for a in ARGS if not a.startswith("--")))
ONLY = next((a[7:].split(",") for a in ARGS if a.startswith("--only=")), None)
SEXES = [next((a[6:] for a in ARGS if a.startswith("--sex=")), None)] if any(a.startswith("--sex=") for a in ARGS) else ["man", "woman"]
OUT = os.path.join(FOLDER, "Clothes")
TILE = 0.16                 # metres of cloth that one repeat of a weave picture covers

# ---- colours (sRGB, as in a colour picker) and materials


def lin(c):
    c = np.asarray(c, float) / 255
    return [float(x) for x in np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)] + [1.0]


def cloth(name, color, weave="knit", rough=0.92, albedo="cloth_albedo.jpg", both=True):
    return {"name": name, "doubleSided": both, "normalTexture": f"{weave}_normal.jpg",
            "pbrMetallicRoughness": {"baseColorFactor": lin(color), "baseColorTexture": albedo, "metallicFactor": 0, "roughnessFactor": rough}}


def plain(name, color, rough=0.5, metal=0.0, weave=None):
    m = {"name": name, "doubleSided": True, "pbrMetallicRoughness": {"baseColorFactor": lin(color), "metallicFactor": metal, "roughnessFactor": rough}}
    if weave:
        m["normalTexture"] = f"{weave}_normal.jpg"
    return m


class Fit:
    """One body, and the measures every piece is cut from."""

    def __init__(self, sex):
        self.sex = sex
        b = self.body = Body(f"{FOLDER}/{sex}.gltf")
        self.tree = b.tree()
        at = b.at
        self.k = at["head"][1] / 1.683                                  # how big this body is next to the man
        k = self.k
        b.a["arm"] = b.share("upperarm", "lowerarm", "wrist", "finger", "metacarpal")
        b.a["leg"] = b.share("upperleg", "lowerleg", "foot", "toe")
        b.a["head"] = b.share("neck", "head", "jaw")
        b.a["room"] = room(b, self.tree)
        left = b.v[:, 0] > 0
        dw = np.zeros(len(b.v)); run = np.zeros(len(b.v))
        for s, sel in ((".L", left), (".R", ~left)):
            chain = [at["upperarm01" + s], at["lowerarm01" + s], at["wrist" + s]]
            _, r = along(b.v[sel], chain)
            total = np.linalg.norm(chain[1] - chain[0]) + np.linalg.norm(chain[2] - chain[1])
            dw[sel] = total - r; run[sel] = r
        b.a["dw"] = dw                                                   # metres still to go to the wrist, along the arm
        b.a["ds"] = run                                                  # metres from the shoulder joint
        mid = (np.abs(b.v[:, 0]) < 0.012) & (b.v[:, 1] > 0.5 * k) & (b.v[:, 1] < 1.2 * k)
        self.crotch = b.v[mid, 1].min()
        self.hip = at["upperleg01.L"][1]
        self.knee = at["lowerleg01.L"][1]
        self.ankle = at["foot.L"][1]
        self.shoulder = at["upperarm01.L"]
        self.chest = at["spine01"][1] - 0.02 * k                        # where cloth starts to hang from: the fullest part of the chest
        self.neck = at["neck01"]
        self.spine = np.array([0.0, 0.0, at["spine03"][2]])
        self.cover = {}                                                  # piece -> for each body point, how deep under it (metres)
        self.hair = {}                                                   # piece -> hair mesh -> which of its points are under it
        self.tops = {}                                                   # the cloth a chain lies on: thin tops, thick tops
        self.trousers = None

    def over_trousers(self, m):
        """A top hangs over the trousers, never through them: below the waistband it keeps further from the body than they do."""
        k = self.k
        low = smoothstep(self.hip + 0.17 * k, self.hip + 0.07 * k, m.v[:, 1])
        clear(m, self.tree, np.maximum(0.03 * k * low, 0.004), only=low > 0)
        m.smooth(6, 0.5, keep=low)
        clear(m, self.tree, np.maximum(0.024 * k * low, 0.004), only=low > 0)

    def sides(self, m, top):
        """For `hang`: under the arm the cloth goes up into the sleeve, it doesn't hang from the chest there."""
        return np.maximum(smoothstep(0.04, 0.13, m.a["room"]), smoothstep(self.chest - 0.05 * self.k, self.chest - 0.2 * self.k, m.v[:, 1]))

    def skin(self):
        b = self.body
        return Mesh(b.v.copy(), b.f.copy(), b.w.copy(), {k: x.copy() for k, x in b.a.items()})

    # ---- the cuts. Each gives, for points, how far inside the piece they are (metres; under 0 is cut off)
    def neckline(self, p, wide, front=0.0, low=0.09, high=0.035):
        """A round neck hole: `wide` metres across by half, lying further forward by `front`."""
        k = self.k
        d = np.hypot(p[:, 0], (p[:, 2] - self.neck[2] - front * k) * (wide / (wide + front))) - wide * k
        return np.minimum(np.maximum(d, self.neck[1] - low * k - p[:, 1]), self.neck[1] + high * k - p[:, 1])

    def wrists(self, m, keep):
        """Sleeves that end `keep` metres before the wrist."""
        return np.where(m.a["arm"] > 0.2, m.a["dw"] - keep * self.k, 1.0)

    def no_hands(self, m, f):
        return np.where(m.a["arm"] > 0.5, -1.0, f)

    # ---- cloth
    def shell(self, m, off, rest=0.010, rounds=6, least=0.006):
        """Moves cut skin out to where cloth is: `off` metres where it hangs, `rest` where it lies on top of the body."""
        n = m.a["n"]
        up = smoothstep(0.35, 0.85, n[:, 1])
        off = np.asarray(off, float) * (1 - up) + np.minimum(rest, off) * up
        off = np.minimum(off, 0.45 * m.a["room"])
        m.v += n * off[:, None]
        m.smooth(rounds)
        clear(m, self.tree, np.minimum(least, np.maximum(off * 0.7, 0.002)))
        m.a["off"] = off
        return m

    def hang(self, m, sel, a, b, top, decay=0.985, slab=0.015, gain=1.0, even=0.0, span=True, straight=0.0):
        """Cloth hangs from the widest place above it. Around the line a..b, below `top` metres along it, each point is
        pushed out to where the cloth above it is, a little less for every slab further down."""
        ab = b - a
        L = np.linalg.norm(ab); t = ab / L
        ref = np.cross(t, [0, 0, 1.0]); ref /= np.linalg.norm(ref)
        fwd = np.cross(ref, t)
        rel = m.v - a
        s = rel @ t
        rad = rel - s[:, None] * t
        r = np.linalg.norm(rad, axis=1)
        th = np.arctan2(rad @ ref, rad @ fwd)
        S = 36
        use = np.asarray(sel, float) > 0
        lo, hi = s[use].min(), top if top is not None else s[use].max()
        rows = int(np.ceil((s[use].max() - lo) / slab)) + 2
        R = np.zeros((rows, S))
        si = np.clip(((s - lo) / slab).astype(int), 0, rows - 1)
        ti = ((th + np.pi) / (2 * np.pi) * S).astype(int) % S
        np.maximum.at(R, (si[use], ti[use]), r[use])
        for row in R:                                                    # sectors without a point take their neighbours'
            for _ in range(3):
                empty = row == 0
                if not empty.any():
                    break
                row[empty] = np.maximum(np.roll(row, 1), np.roll(row, -1))[empty]
        R = (R + np.roll(R, 1, 1) + np.roll(R, -1, 1)) / 3
        # the line runs a -> b. Along a leg that is down; along the spine (given bottom to top) `down` says which way cloth hangs
        down = -1 if t[1] > 0 else 1
        H = R.copy()
        if span:                    # cloth doesn't go into a hollow: it runs straight from one widest place to the next
            i1 = int(np.clip((hi - lo) / slab, 0, rows - 1)) if top is not None else rows - 1
            rng = range(0, i1 + 1) if down < 0 else range(i1, rows)
            idx = np.array(list(rng))
            for j in range(S):
                hull = []
                for i in idx:
                    while len(hull) >= 2 and (hull[-1][1] - hull[-2][1]) * (i - hull[-2][0]) <= (R[i, j] - hull[-2][1]) * (hull[-1][0] - hull[-2][0]):
                        hull.pop()
                    hull.append((i, R[i, j]))
                hx, hy = zip(*hull)
                H[idx, j] = np.maximum(R[idx, j], np.interp(idx, hx, hy))
            if straight:            # a loose top is cut straight: as wide all the way down as at its widest, but for under the arm
                widest = H[idx].max(0)
                for i in idx:
                    w = float(smoothstep(0.0, straight, abs((i + 0.5) * slab - (hi - lo)))) if top is not None else 1.0
                    H[i] = np.maximum(H[i], H[i] + (widest - H[i]) * 0.3 * w)
            R = H.copy()
        start = int(np.clip((hi - lo) / slab, 0, rows - 1)) if top is not None else (rows - 1 if down < 0 else 0)
        order = range(start - 1, -1, -1) if down < 0 else range(start + 1, rows)
        prev = start
        for i in order:
            H[i] = np.maximum(R[i], H[prev] * decay)
            prev = i
        if even:                    # near its lower edge cloth hangs in one round: it doesn't show the shapes under it
            for i in range(rows):
                w = float(smoothstep(even, even * 0.4, (i + 0.5) * slab if down < 0 else (rows - i - 0.5) * slab))
                if w > 0:
                    wide = np.maximum.reduce([np.roll(H[i], d) for d in range(-3, 4)])
                    wide = sum(np.roll(wide, d) for d in range(-2, 3)) / 5
                    H[i] = H[i] * (1 - w) + np.maximum(H[i], wide) * w
        fs = np.clip((s - lo) / slab - 0.5, 0, rows - 1.001); i0 = fs.astype(int); ft = fs - i0
        fth = (th + np.pi) / (2 * np.pi) * S - 0.5; j0 = np.floor(fth).astype(int); jt = fth - j0
        want = (H[i0, j0 % S] * (1 - jt) + H[i0, (j0 + 1) % S] * jt) * (1 - ft) + (H[i0 + 1, j0 % S] * (1 - jt) + H[i0 + 1, (j0 + 1) % S] * jt) * ft
        below = (s < hi) if down < 0 else (s > hi)
        if top is None:
            below[:] = True
        grow = np.maximum(want * gain - r, 0) * np.asarray(sel, float) * below
        m.v += rad / np.maximum(r, 1e-6)[:, None] * grow[:, None]
        return m

    def ripples(self, m, amount, where, wave=0.034, seed=0.0):
        """Folds where cloth is pushed together: `where` is metres along the limb, `amount` how deep (metres) at each point."""
        n = m.normals()
        th = np.arctan2(n[:, 0], n[:, 2])
        ph = where / wave * 2 * np.pi + 1.6 * np.sin(2 * th + seed) + 0.8 * np.sin(5 * th + 2 * seed)
        m.v += n * (amount * (0.5 + 0.5 * np.sin(ph)))[:, None]

    def band(self, m, loop, rows, mat, least=0.006, tile=TILE, ridges=None):
        """A ribbed band sewn on an open edge. rows: for each new row, a function from the edge's points to the row's."""
        start = m.v[loop]
        step = np.linalg.norm(np.roll(start, -1, 0) - start, axis=1)
        around = step.sum()
        reps = max(1, round(around / tile)) if ridges is None else ridges
        u = np.concatenate([[0], np.cumsum(step)]) / around * reps
        at, v = loop, 0.0
        for row in rows:
            to = row(start)
            far = np.linalg.norm(to - m.v[at], axis=1).mean() / tile
            new = m.grow(at, to, mat)
            if least and row is not rows[-1]:
                clear(m, self.tree, least, only=np.isin(np.arange(len(m.v)), new))
            n = len(loop)
            uv = m.uv[-2 * n:]
            uv[:n, 0, 0] = u[1:]; uv[:n, 1, 0] = u[:-1]; uv[:n, 2, 0] = u[:-1]
            uv[:n, 0, 1] = v; uv[:n, 1, 1] = v; uv[:n, 2, 1] = v + far
            uv[n:, 0, 0] = u[1:]; uv[n:, 1, 0] = u[:-1]; uv[n:, 2, 0] = u[1:]
            uv[n:, 0, 1] = v; uv[n:, 1, 1] = v + far; uv[n:, 2, 1] = v + far
            at, v = new, v + far
        return at

    def toward(self, a, b, shrink, move=0.0, at=None):
        """For `band`: points pulled toward the line a..b (to `shrink` of their distance) and moved `move` metres along it,
        or all put `at` metres along it."""
        t = (b - a) / np.linalg.norm(b - a)

        def row(p):
            rel = p - a
            s = rel @ t
            rad = rel - s[:, None] * t
            s = s + move if at is None else np.full(len(p), at)
            return a + s[:, None] * t + rad * shrink
        return row

    def lay(self, tree, x, y, lift, z=1.0):
        """A point of something sewn on the front: straight back from in front of the body onto `tree`, then `lift` off it."""
        hit = tree.ray_cast(Vector((x, y, z)), Vector((0, 0, -1)), 3.0)
        if hit[0] is None:
            return np.array([x, y, 0.0])
        return np.array(hit[0]) + np.array([0, 0, lift])

    def sewn(self, m, part, mat_shift=0):
        """Adds something made apart: it takes the bones of the skin nearest to it."""
        part.w = self.body.weights_at(part.v, self.tree)
        m.join(part, mat_shift)

    def loop_near(self, m, point):
        loops = m.loops()
        return min(loops, key=lambda l: np.linalg.norm(m.v[l].mean(0) - point))


# ---- the pieces. Each gives its mesh, its materials, and how deep each body point lies under it (for hiding the skin)

def hoodie(F):
    k = F.k
    m = F.skin()
    hem = F.crotch + 0.055 * k
    cut = lambda m: np.minimum.reduce([m.v[:, 1] - hem, F.neckline(m.v, 0.078, front=0.012), F.wrists(m, 0.055)])
    F.cover["hoodie"] = cut(F.body)
    m.clip(cut(m))
    arm = m.a["arm"]
    dw = m.a["dw"]
    off = 0.040 * (1 - arm) + 0.030 * arm
    off = off + 0.010 * arm * np.exp(-((dw - 0.11 * k) / 0.05) ** 2)          # the sleeve pushed up above its cuff
    F.shell(m, off * k, rest=0.011 * k, rounds=7)
    torso = smoothstep(0.3, 0.05, m.a["arm"])
    chest = F.chest
    F.hang(m, torso * F.sides(m, chest), F.spine + [0, hem, 0], F.spine + [0, F.neck[1], 0], top=chest - hem, decay=0.993, even=0.2 * k, straight=0.14 * k)
    m.smooth(2)
    clear(m, F.tree, 0.006)
    m.halve()
    m.smooth(1, 0.35)
    # folds: the sleeve stacked up above the cuff and in the crook of the elbow, the body bagging over its waistband
    arm = m.a["arm"]; dw = m.a["dw"]
    elbow = np.linalg.norm(F.body.at["wrist.L"] - F.body.at["lowerarm01.L"])
    amt = 0.0065 * arm * (np.exp(-((dw - 0.10 * k) / 0.06) ** 2) + 0.7 * np.exp(-((dw - elbow) / 0.05) ** 2))
    F.ripples(m, amt * k, dw, wave=0.036 * k)
    low = (1 - smoothstep(0.3, 0.6, arm)) * np.exp(-((m.v[:, 1] - hem - 0.04 * k) / 0.045) ** 2)
    F.ripples(m, 0.006 * k * low, m.v[:, 1], wave=0.05 * k, seed=1.3)
    clear(m, F.tree, 0.005)
    F.over_trousers(m)
    box_uv(m, TILE)
    # bands: waist, cuffs
    waist = F.loop_near(m, F.spine + [0, hem, 0])
    a, b = F.spine + [0, hem, 0], F.spine + [0, hem - 1, 0]
    F.band(m, waist, [F.toward(a, b, 0.965, at=0.012 * k), F.toward(a, b, 0.945, at=0.03 * k), F.toward(a, b, 0.94, at=0.05 * k), F.toward(a, b, 0.90, at=0.046 * k)], 1, least=0.031 * k)
    for s in (".L", ".R"):
        e, w = F.body.at["lowerarm01" + s], F.body.at["wrist" + s]
        t = (w - e) / np.linalg.norm(w - e)
        cuff = F.loop_near(m, w - t * 0.055 * k)
        F.band(m, cuff, [F.toward(e, w, 0.78, 0.008 * k), F.toward(e, w, 0.66, 0.022 * k), F.toward(e, w, 0.64, 0.048 * k), F.toward(e, w, 0.52, 0.044 * k)], 1, least=0.0055 * k, ridges=3)
    # the hood, lying down behind the neck
    shell_tree = F.tops["thick"] = m.tree()
    collar = F.loop_near(m, F.neck + [0, 0.02, 0])
    m.join(hood(F, m.v[collar], m.w[collar]))
    # the pocket on the belly, and the cords of the hood
    top, bottom = hem + 0.215 * k, hem + 0.035 * k

    def pocket(u, v):
        wide = (0.155 - 0.045 * v ** 1.5) * k
        edge = min(u, 1 - u, v * 1.5, (1 - v) * 1.5)
        return F.lay(shell_tree, (u * 2 - 1) * wide, bottom + (top - bottom) * v, 0.002 + 0.012 * smoothstep(0, 0.12, edge))
    pk = grid(15, 9, pocket)
    box_uv(pk, TILE)
    F.sewn(m, pk)
    for side in (-1, 1):
        x = side * 0.035 * k
        y0 = F.neck[1] - 0.075 * k
        path = [F.lay(shell_tree, x + side * 0.004 * i * k, y0 - 0.025 * i * k, 0.004) for i in range(8)]
        F.sewn(m, tube(path, 0.0028 * k, 5, mat=2))
        F.sewn(m, tube([path[-1] + [0, 0.002, 0], path[-1] - [0, 0.016 * k, -0.001]], 0.0036 * k, 5, mat=3))
    mats = [cloth("Main", (64, 66, 72)), cloth("Main2", (58, 60, 66), "rib"), plain("Cord", (214, 212, 204), 0.85, weave="twill"), plain("Tip", (185, 186, 190), 0.35, 1.0)]
    return m, mats


def hood(F, ring, weights):
    """The hood when it's down: cloth rolled around the back of the neck, hanging in a bag between the shoulders."""
    k = F.k
    c = ring.mean(0)
    K = 10
    pts, f = [], []
    n = len(ring)
    for p in ring:
        out = np.array([p[0] - c[0], 0, p[2] - F.neck[2]])
        out /= max(np.linalg.norm(out), 1e-6)
        phi = abs(np.arctan2(out[0], out[2]))                             # 0 in front, pi behind
        side = smoothstep(0.2 * np.pi, 0.62 * np.pi, phi)
        back = smoothstep(0.6 * np.pi, 0.95 * np.pi, phi)
        rh = (0.008 + 0.024 * side + 0.016 * back) * k
        rv = (0.010 + 0.020 * side + 0.058 * back) * k
        mid = p + out * rh * 0.85 + np.array([0, 0.012 * k * side - rv * 0.62 * back, 0])
        for j in range(K):
            a = 2 * np.pi * j / K
            pts.append(mid + out * rh * np.cos(a) + np.array([0, rv * np.sin(a), 0]))
    for i in range(n):
        for j in range(K):
            a, b = i * K + j, i * K + (j + 1) % K
            d, e = ((i + 1) % n) * K + j, ((i + 1) % n) * K + (j + 1) % K
            f += [[a, b, e], [a, e, d]]
    h = Mesh(np.array(pts), f, np.repeat(weights, K, axis=0))
    if h.normals()[:, 1][np.argmax(h.v[:, 1])] < 0:
        h.flip()
    h.smooth(1, 0.3, hold_border=False)
    box_uv(h, TILE)
    return h


def pants(F):
    k = F.k
    m = F.skin()
    top, bottom = F.hip + 0.05 * k, F.ankle + 0.075 * k
    cut = lambda m: F.no_hands(m, np.minimum(top - m.v[:, 1], m.v[:, 1] - bottom))
    F.cover["pants"] = cut(F.body)
    m.clip(cut(m))
    y = m.v[:, 1]
    off = 0.017 + 0.013 * smoothstep(F.crotch + 0.06 * k, F.crotch - 0.10 * k, y)
    off = off + 0.010 * np.exp(-((y - bottom - 0.05 * k) / 0.045) ** 2)       # bagging over the cuff
    F.shell(m, off * k, rest=0.03, rounds=8)
    for s in (".L", ".R"):
        a, b = F.body.at["upperleg01" + s], F.body.at["foot" + s]
        side = (m.v[:, 0] > 0) == (s == ".L")
        under = smoothstep(F.crotch - 0.02 * k, F.crotch - 0.08 * k, m.v[:, 1]) * side
        F.hang(m, under, a, b, top=(a[1] - F.crotch + 0.09 * k), decay=0.988)
    inner = smoothstep(F.crotch - 0.02 * k, F.crotch - 0.08 * k, m.v[:, 1])
    m.v[:, 0] = np.sign(m.v[:, 0]) * np.maximum(np.abs(m.v[:, 0]), 0.005 * inner)
    m.smooth(2)
    clear(m, F.tree, 0.006)
    m.halve()
    m.smooth(1, 0.35)
    y = m.v[:, 1]
    amt = 0.007 * (np.exp(-((y - bottom - 0.055 * k) / 0.06) ** 2) + 0.5 * np.exp(-((y - F.knee) / 0.06) ** 2) * (m.a["n"][:, 2] < 0.2))
    F.ripples(m, amt * k, y, wave=0.04 * k, seed=0.7)
    clear(m, F.tree, 0.005)
    box_uv(m, TILE)
    mid = np.array([0, top, F.spine[2]])
    F.band(m, F.loop_near(m, mid), [F.toward(mid, mid + [0, 1, 0], 0.985, 0.012 * k), F.toward(mid, mid + [0, 1, 0], 0.975, 0.04 * k), F.toward(mid, mid + [0, 1, 0], 0.93, 0.037 * k)], 1, least=0.009 * k)
    for s in (".L", ".R"):
        a, b = F.body.at["lowerleg01" + s], F.body.at["foot" + s]
        t = (b - a) / np.linalg.norm(b - a)
        cuff = F.loop_near(m, b - t * (bottom - F.ankle))
        F.band(m, cuff, [F.toward(a, b, 0.80, 0.008 * k), F.toward(a, b, 0.70, 0.02 * k), F.toward(a, b, 0.68, 0.046 * k), F.toward(a, b, 0.58, 0.043 * k)], 1, least=0.0125 * k, ridges=4)
    tree = m.tree()
    for side in (-1, 1):                                                  # the cord of the waistband
        path = [F.lay(tree, side * (0.012 + 0.003 * i) * k, top + (0.02 - 0.022 * i) * k, 0.004) for i in range(6)]
        F.sewn(m, tube(path, 0.0028 * k, 5, mat=2))
    F.trousers = m.tree()
    mats = [cloth("Main", (52, 54, 60)), cloth("Main2", (48, 50, 56), "rib"), plain("Cord", (214, 212, 204), 0.85, weave="twill")]
    return m, mats



def hem(F, m, loop, a, b, drops, mat=0, least=0.006, lip=0.9):
    """A plain sewn edge: the cloth goes on to `drops` metres along a..b (from a), then turns under."""
    rows = [F.toward(a, b, 1.0 - 0.004 * i, at=d) for i, d in enumerate(drops)]
    rows.append(F.toward(a, b, lip, at=drops[-1] - 0.004))
    return F.band(m, loop, rows, mat, least=least)


def tee(F):
    """A long, loose T-shirt."""
    k = F.k
    m = F.skin()
    edge = F.crotch + 0.055 * k
    cut = lambda m: np.minimum.reduce([m.v[:, 1] - edge, F.neckline(m.v, 0.070, front=0.016), np.where(m.a["arm"] > 0.2, 0.185 * k - m.a["ds"], 1.0)])
    F.cover["tee"] = cut(F.body)
    m.clip(cut(m))
    arm = m.a["arm"]
    F.shell(m, (0.030 * (1 - arm) + 0.028 * arm) * k, rest=0.006 * k, rounds=6)
    F.hang(m, smoothstep(0.3, 0.05, arm) * F.sides(m, F.chest), F.spine + [0, edge, 0], F.spine + [0, F.neck[1], 0], top=F.chest - edge, decay=0.993, even=0.2 * k, straight=0.14 * k)
    m.smooth(2)
    clear(m, F.tree, 0.005)
    m.halve()
    m.smooth(1, 0.35)
    low = (1 - smoothstep(0.3, 0.6, m.a["arm"])) * smoothstep(edge + 0.22 * k, edge + 0.02 * k, m.v[:, 1])
    F.ripples(m, 0.004 * k * low, m.v[:, 0] * 0.6 + m.v[:, 1] * 0.25, wave=0.06 * k, seed=2.1)       # it hangs in soft upright folds
    clear(m, F.tree, 0.004)
    F.over_trousers(m)
    box_uv(m, TILE)
    F.tops["thin"] = m.tree()
    a = F.spine + [0, edge, 0]
    hem(F, m, F.loop_near(m, a), a, a - [0, 1, 0], [0.025 * k, 0.05 * k, 0.075 * k], least=0.03 * k)
    for s in (".L", ".R"):
        sh, el = F.body.at["upperarm01" + s], F.body.at["lowerarm01" + s]
        t = (el - sh) / np.linalg.norm(el - sh)
        hem(F, m, F.loop_near(m, sh + t * 0.185 * k), sh, el, [0.205 * k, 0.225 * k], least=0, lip=0.97)
    n0 = np.array([0, F.neck[1] - 0.2, F.neck[2] + 0.016 * k])
    F.band(m, F.loop_near(m, F.neck + [0, 0.0, 0]), [F.toward(n0, n0 + [0, 1, 0], 0.93, 0.006 * k), F.toward(n0, n0 + [0, 1, 0], 0.86, 0.013 * k), F.toward(n0, n0 + [0, 1, 0], 0.80, 0.008 * k)], 1, least=0.004 * k, ridges=6)
    return m, [cloth("Main", (236, 236, 232), rough=0.9), cloth("Main2", (228, 228, 224), "rib")]


def jersey(F):
    """A basketball jersey: no sleeves, wide arm holes, a scooped neck, a number."""
    k = F.k
    m = F.skin()
    edge = F.crotch + 0.055 * k
    sh = F.shoulder
    wide = 0.082
    hole = min(0.075 * k, sh[0] - (wide + 0.045) * k)

    def cut(m):
        pit = np.hypot(np.abs(m.v[:, 0]) - sh[0], m.v[:, 1] - (sh[1] - 0.045 * k)) - hole
        arms = np.minimum(pit, (0.22 - m.a["arm"]) * 0.2)
        return np.minimum.reduce([m.v[:, 1] - edge, F.neckline(m.v, wide, front=0.03, low=0.13), arms])
    F.cover["jersey"] = cut(F.body)
    m.clip(cut(m))
    F.shell(m, 0.022 * k, rest=0.005 * k, rounds=6)
    F.hang(m, F.sides(m, 0), F.spine + [0, edge, 0], F.spine + [0, F.neck[1], 0], top=F.chest - edge, decay=0.993, even=0.2 * k, straight=0.14 * k)
    m.smooth(2)
    clear(m, F.tree, 0.005)
    m.halve()
    m.smooth(1, 0.35)
    low = smoothstep(edge + 0.22 * k, edge + 0.02 * k, m.v[:, 1])
    F.ripples(m, 0.004 * k * low, m.v[:, 0] * 0.6 + m.v[:, 1] * 0.25, wave=0.06 * k, seed=0.4)
    clear(m, F.tree, 0.004)
    F.over_trousers(m)
    box_uv(m, TILE * 0.75)
    tree = m.tree()
    a = F.spine + [0, edge, 0]
    hem(F, m, F.loop_near(m, a), a, a - [0, 1, 0], [0.025 * k, 0.05 * k, 0.075 * k], least=0.03 * k)
    # trim around the neck and the arm holes
    n0 = np.array([0, F.neck[1] - 0.2, F.neck[2] + 0.03 * k])
    F.band(m, F.loop_near(m, F.neck + [0, -0.03, 0.03]), [F.toward(n0, n0 + [0, 1, 0], 0.93, 0.004 * k), F.toward(n0, n0 + [0, 1, 0], 0.87, 0.008 * k), F.toward(n0, n0 + [0, 1, 0], 0.84, 0.002 * k)], 1, least=0.004 * k, ridges=6)
    for side in (1, -1):
        c = np.array([side * sh[0], sh[1] - 0.045 * k, sh[2]])
        F.band(m, F.loop_near(m, c), [F.toward(c, c + [0, 0, 1], 0.93), F.toward(c, c + [0, 0, 1], 0.87), F.toward(c, c + [0, 0, 1], 0.82)], 1, least=0, ridges=6)
    # the number, front and back
    for z, turn, y0, tall in ((1.0, 1, F.neck[1] - 0.30 * k, 0.15 * k), (-1.0, -1, F.neck[1] - 0.31 * k, 0.19 * k)):
        def digit(u, v):
            x, y = turn * (u - 0.5) * tall * 0.62, y0 + v * tall
            hit = tree.ray_cast(Vector((x, y, z)), Vector((0, 0, -z)), 3.0)
            return np.array(hit[0]) + np.array([0, 0, z * 0.0025]) if hit[0] is not None else np.array([x, y, 0])
        g = grid(9, 11, digit, mat=2)
        if z < 0:
            g.flip()
        F.sewn(m, g)
    return m, [cloth("Main", (150, 24, 30), "mesh", 0.7, "mesh_albedo.jpg"), cloth("Trim", (238, 238, 234), "rib"),
               {"name": "Number", "doubleSided": True, "alphaMode": "MASK", "alphaCutoff": 0.5,
                "pbrMetallicRoughness": {"baseColorTexture": "number_6.png", "metallicFactor": 0, "roughnessFactor": 0.6}}]


def shorts(F):
    """Basketball shorts, to the knee."""
    k = F.k
    m = F.skin()
    top, bottom = F.hip + 0.05 * k, F.knee + 0.05 * k
    cut = lambda m: F.no_hands(m, np.minimum(top - m.v[:, 1], m.v[:, 1] - bottom))
    F.cover["shorts"] = cut(F.body)
    m.clip(cut(m))
    y = m.v[:, 1]
    F.shell(m, (0.017 + 0.018 * smoothstep(F.crotch + 0.06 * k, F.crotch - 0.08 * k, y)) * k, rest=0.03, rounds=8)
    for s in (".L", ".R"):
        a, b = F.body.at["upperleg01" + s], F.body.at["lowerleg01" + s]
        side = (m.v[:, 0] > 0) == (s == ".L")
        F.hang(m, smoothstep(F.crotch - 0.02 * k, F.crotch - 0.08 * k, m.v[:, 1]) * side, a, b, top=(a[1] - F.crotch + 0.09 * k), decay=0.998)
    inner = smoothstep(F.crotch - 0.02 * k, F.crotch - 0.08 * k, m.v[:, 1])
    m.v[:, 0] = np.sign(m.v[:, 0]) * np.maximum(np.abs(m.v[:, 0]), 0.005 * inner)
    m.smooth(2)
    clear(m, F.tree, 0.006)
    m.halve()
    m.smooth(1, 0.35)
    F.ripples(m, 0.004 * k * smoothstep(F.crotch, F.crotch - 0.1 * k, m.v[:, 1]), m.v[:, 0] * 0.7 + m.v[:, 2] * 0.5, wave=0.06 * k, seed=0.9)
    clear(m, F.tree, 0.005)
    box_uv(m, TILE * 0.75)
    mid = np.array([0, top, F.spine[2]])
    F.band(m, F.loop_near(m, mid), [F.toward(mid, mid + [0, 1, 0], 0.985, 0.012 * k), F.toward(mid, mid + [0, 1, 0], 0.975, 0.04 * k), F.toward(mid, mid + [0, 1, 0], 0.93, 0.037 * k)], 1, least=0.009 * k)
    for s in (".L", ".R"):
        a, b = F.body.at["upperleg01" + s], F.body.at["lowerleg01" + s]
        t = (b - a) / np.linalg.norm(b - a)
        loop = F.loop_near(m, b - t * 0.05 * k)
        F.band(m, loop, [F.toward(a, b, 1.0, 0.012 * k), F.toward(a, b, 1.0, 0.03 * k)], 2, least=0.012 * k)
        F.band(m, F.loop_near(m, b - t * 0.02 * k), [F.toward(a, b, 0.995, 0.012 * k), F.toward(a, b, 0.9, 0.008 * k)], 0, least=0.012 * k)
    F.trousers_short = m.tree()
    return m, [cloth("Main", (150, 24, 30), "mesh", 0.7, "mesh_albedo.jpg"), cloth("Main2", (130, 20, 26), "rib"), cloth("Trim", (238, 238, 234), "mesh", 0.7, "mesh_albedo.jpg")]


def shoes(F):
    """High sneakers. Each is drawn in slices from heel to toe around the foot: a flat sole, a wall of rubber, the upper over
    the top of the foot, and higher around the ankle. The foot inside isn't drawn, so the bare foot's height off the floor
    stays what it was. The game stands every soldier 2 cm above the floor (Soldier.Sole), so the sole goes down that far."""
    k = F.k
    b = F.body
    top = F.ankle + 0.075 * k
    F.cover["shoes"] = F.no_hands(b, top - 0.012 * k - b.v[:, 1])
    whole = None
    DROP = 0.02                                                           # Soldier.Sole: the game stands a soldier this far above the floor
    SOLE = 0.032 * k
    for s in (".L", ".R"):
        A = b.at["foot" + s]
        fwd = b.at["toe2-1" + s] - A
        fwd[1] = 0; fwd /= np.linalg.norm(fwd)
        lat = np.cross([0, 1.0, 0], fwd)
        sel = ((b.v[:, 0] > 0) == (s == ".L")) & (b.v[:, 1] < top + 0.02) & (b.a["leg"] > 0.5)
        p = b.v[sel] - A
        ps, pr, py = p @ fwd, p @ lat, b.v[sel][:, 1]
        n = 30
        at = np.linspace(ps.min() - 0.007 * k, ps.max() + 0.011 * k, n)
        lo, hi, tall = np.zeros(n), np.zeros(n), np.zeros(n)
        for i, x in enumerate(at):
            near = np.abs(ps - x) < 0.013 * k
            if not near.any():
                near = np.abs(ps - x) <= np.abs(ps - x).min() + 0.004
            lo[i], hi[i], tall[i] = pr[near].min(), pr[near].max(), min(py[near].max(), top)
        for _ in range(2):
            for arr in (lo, hi, tall):
                arr[1:-1] = (arr[:-2] + 2 * arr[1:-1] + arr[2:]) / 4
        mid, half = (lo + hi) / 2, (hi - lo) / 2 + 0.007 * k
        high = np.maximum(tall + 0.007 * k + DROP, SOLE + 0.022 * k)
        u = np.linspace(-1, 1, n)
        end = np.sqrt(np.clip(1 - np.clip((np.abs(u) - 0.8) / 0.2, 0, 1) ** 2.2, 0.0, 1))        # rounded at heel and toe
        end = np.maximum(end, 0.12)
        half = half * end
        high = SOLE + (high - SOLE) * (0.45 + 0.55 * end)
        prof = []                                                        # around one slice: (across -1..1, up, which part)
        for sg in (1, -1):
            side = [(0.55, 0.0, 0), (0.94, 0.002, 0), (1.045, 0.007, 0), (1.045, SOLE, 0), (1.0, SOLE + 0.001, 1)]
            side += [(np.cos(t) ** 0.8, SOLE + 0.001 + np.sin(t) ** 0.85, 1) for t in np.radians([22, 45, 68])]
            prof.append([(sg * x, y, part) for x, y, part in side])
        ring = [(0.0, 0.0, 0)] + prof[0] + [(0.0, 1.0 + SOLE + 0.001, 1)] + prof[1][::-1]
        K = len(ring)
        pts = []
        for i in range(n):
            for x, y, part in ring:
                yy = y if y <= SOLE + 0.0011 else SOLE + 0.001 + (y - SOLE - 0.001) * (high[i] - SOLE)
                pts.append(A * [1, 0, 1] + fwd * at[i] + lat * (mid[i] + x * half[i]) + [0, yy - DROP, 0])
        f, mat = [], []
        for i in range(n - 1):
            for j in range(K):
                a, c = i * K + j, i * K + (j + 1) % K
                d, e = (i + 1) * K + j, (i + 1) * K + (j + 1) % K
                f += [[a, c, e], [a, e, d]]
                upper = ring[j][2] == 1 and ring[(j + 1) % K][2] == 1
                part = 0 if not upper else (2 if i < 4 or i > n - 7 else 1)
                mat += [part, part]
        for i, rev in ((0, False), (n - 1, True)):
            c = len(pts); pts.append(np.mean(pts[i * K:(i + 1) * K], axis=0))
            for j in range(K):
                a, d = i * K + j, i * K + (j + 1) % K
                f.append([c, d, a] if not rev else [c, a, d]); mat.append(0)
        shoe = Mesh(np.array(pts), f, np.zeros((len(pts), 1), np.float32), mat=mat)
        fn = shoe.face_normals()
        cen = shoe.v[shoe.f].mean(1) - shoe.v.mean(0)
        if (fn * cen).sum() < 0:
            shoe.flip()
        box_uv(shoe, 0.08)
        # laces over the top of the foot
        ankle = np.argmin(np.abs(at))
        for x in np.linspace(at[ankle] + 0.052 * k, at[-1] - 0.085 * k, 5):
            i = np.argmin(np.abs(at - x))
            c = A * [1, 0, 1] + fwd * at[i] + lat * mid[i] + [0, high[i] - DROP + 0.0012 * k, 0]
            wide = min(0.02 * k, half[i] * 0.5)
            bar = [c + lat * w + [0, -0.0035 * abs(w) / wide, 0] for w in np.linspace(-wide, wide, 5)]
            shoe.join(tube(bar, 0.0024 * k, 5, mat=3))
        whole = shoe if whole is None else whole.join(shoe)
    whole.w = b.weights_at(whole.v, F.tree)
    whole.hard = True
    return whole, [plain("Sole", (236, 234, 228), 0.75), plain("Main", (240, 240, 238), 0.45, weave="leather"), plain("Main2", (28, 28, 30), 0.45, weave="leather"), plain("Lace", (240, 240, 238), 0.8, weave="twill")]


class Head:
    """Where the head is, with or without its hair."""

    def __init__(self, F, hair=True):
        b = F.body
        self.eyes = (b.others["Eyes"].min(0) + b.others["Eyes"].max(0)) / 2
        pts, faces = [b.v], [b.f]
        n = len(b.v)
        if hair:
            for name, v in b.others.items():
                if name.startswith("Hair"):
                    pts.append(v); faces.append(b.other_faces[name] + n); n += len(v)
        from mathutils.bvhtree import BVHTree
        v = np.concatenate(pts)
        self.tree = BVHTree.FromPolygons([Vector(p) for p in v], np.concatenate(faces).tolist())
        skull = b.v[(b.a["head"] > 0.5) & (b.v[:, 1] > self.eyes[1])]
        self.mid = np.array([0, self.eyes[1] + 0.025 * F.k, (skull[:, 2].min() + skull[:, 2].max()) / 2])
        self.top = skull[:, 1].max()

    def out(self, way, lift=0.0, mid=None):
        """The outside of the head in a direction from its middle."""
        mid = self.mid if mid is None else mid
        way = np.asarray(way, float) / np.linalg.norm(way)
        hit = self.tree.ray_cast(Vector(mid + way * 0.6), Vector(-way), 1.0)
        far = 0.6 - hit[3] if hit[0] is not None else 0.09
        return mid + way * (far + lift), far + lift


def cap(F):
    """A flat-brimmed cap. Its crown is measured around this head (and this hair), so it sits on it."""
    k = F.k
    H = Head(F, hair=False)
    S, R = 32, 9
    lift = 0.009 * k
    far = np.zeros((R + 1, S))
    ways = np.zeros((R + 1, S, 3))
    for j in range(S):
        phi = 2 * np.pi * j / S                                           # 0 in front
        front = np.cos(phi)
        low = np.radians(6 + 9 * front - 10 * (1 - abs(front)) * 0 + 14 * (front < 0) * -front * 0)   # the edge: higher over the brow
        low = np.radians(8 + 6 * front)
        for i in range(R + 1):
            el = low + (np.pi / 2 - low) * i / R
            ways[i, j] = [np.sin(phi) * np.cos(el), np.sin(el), np.cos(phi) * np.cos(el)]
            far[i, j] = H.out(ways[i, j])[1]
    # hair under a cap is pressed flat: the cap is as much wider as half the hair is thick
    solid = np.zeros_like(far)
    edge_of = lambda j: np.radians(8 + 6 * np.cos(2 * np.pi * j / S))

    def where(v):
        rel = v - H.mid
        d = np.linalg.norm(rel, axis=1)
        el = np.arcsin(np.clip(rel[:, 1] / d, -1, 1))
        phi = np.arctan2(rel[:, 0], rel[:, 2]) % (2 * np.pi)
        j = np.round(phi / (2 * np.pi) * S).astype(int) % S
        return rel, d, el, j
    hairs = [n for n in F.body.others if n.startswith("Hair")]
    for name in hairs:
        rel, d, el, j = where(F.body.others[name])
        i = np.round((el - edge_of(j)) / (np.pi / 2 - edge_of(j)) * R).astype(int)
        ok = (i >= 0) & (i <= R)
        np.maximum.at(solid, (i[ok], j[ok]), d[ok])
    far = far + 0.5 * np.clip(solid - far, 0, 0.03)
    solid = far.copy()
    for _ in range(3):                                                    # a cap is stiff: no dents, no bumps
        grown = np.maximum.reduce([far, np.roll(far, 1, 1), np.roll(far, -1, 1)])
        grown[1:] = np.maximum(grown[1:], far[:-1]); grown[:-1] = np.maximum(grown[:-1], far[1:])
        far = (np.roll(grown, 1, 1) + 2 * grown + np.roll(grown, -1, 1)) / 4
        far[1:-1] = (far[:-2] + 2 * far[1:-1] + far[2:]) / 4
    far = np.maximum(far, solid) + lift
    far[1:3] += 0.004 * k                                                 # it stands up a little above its band
    pts = (H.mid + ways * far[:, :, None]).reshape(-1, 3)
    f = []
    for i in range(R):
        for j in range(S):
            a, c = i * S + j, i * S + (j + 1) % S
            d, e = (i + 1) * S + j, (i + 1) * S + (j + 1) % S
            f += [[a, c, e], [a, e, d]]
    crown = Mesh(pts, f, np.zeros((len(pts), 1), np.float32))
    if (crown.face_normals() * (crown.v[crown.f].mean(1) - H.mid)).sum() < 0:
        crown.flip()
    box_uv(crown, 0.06)
    # the brim: a stiff sheet, a finger thick, from the front of the edge
    edge = pts[:S]
    span = np.radians(62)

    def brim(under):
        def at(u, v):
            phi = (u * 2 - 1) * span
            j = phi / (2 * np.pi) * S
            j0 = int(np.floor(j)); t = j - j0
            base = edge[j0 % S] * (1 - t) + edge[(j0 + 1) % S] * t
            long = 0.072 * k * (1 - 0.42 * (u * 2 - 1) ** 2) ** 0.5 * 1.0
            p = base + np.array([np.sin(phi) * 0.25, 0, 1.0]) / np.hypot(np.sin(phi) * 0.25, 1) * long * v
            p[1] += -0.010 * k * v - 0.014 * k * (u * 2 - 1) ** 2 * v - (0.004 * k if under else 0) + 0.003 * k
            return p
        return at
    top_, under = grid(17, 6, brim(False), mat=0), grid(17, 6, brim(True), mat=1)
    under.flip()
    box_uv(top_, 0.06); box_uv(under, 0.06)
    crown.join(top_).join(under)
    rim = [brim(False)(u, 1.0) - [0, 0.002 * k, 0] for u in np.linspace(0, 1, 17)]
    crown.join(tube(rim, 0.0022 * k, 4, mat=0))
    tip = H.mid + [0, far[R].mean(), 0]
    crown.join(tube([tip - [0, 0.003, 0], tip + [0, 0.004 * k, 0]], 0.008 * k, 8, mat=0))
    crown.w = np.zeros((len(crown.v), len(F.body.bones)), np.float32)
    crown.w[:, F.body.bones.index("head")] = 1
    if crown.normals()[np.argmax(crown.v[:, 1]), 1] < 0:
        crown.flip()
    mats = [cloth("Main", (24, 24, 27), "twill", 0.85), plain("Under", (52, 110, 70), 0.85, weave="twill")]
    # the hair comes with the cap: the same hair, but what is inside the cap lies flat under it (the body's own isn't drawn)
    for name in hairs:
        hair, look = F.body.other(name)
        rel, d, el, j = where(hair.v)
        i = np.clip(np.round((el - edge_of(j)) / (np.pi / 2 - edge_of(j)) * R).astype(int), 0, R)
        room_ = far[i, j] - 0.006 * k
        inside = smoothstep(-np.radians(9), np.radians(2), el - edge_of(j))
        to = np.minimum(d, room_)
        hair.v = H.mid + rel / d[:, None] * (d + (to - d) * inside)[:, None]
        hair.mat[:] = len(mats)
        for holder, key in ((look.get("pbrMetallicRoughness", {}), "baseColorTexture"), (look, "normalTexture")):
            if key in holder:
                shutil.copy(f"{FOLDER}/{holder[key]}", f"{OUT}/{holder[key]}")
        mats.append(look)
        crown.join(hair)
    return crown, mats


def durag(F):
    """A durag: smooth cloth tight over the hair, tied behind, its tail down the neck."""
    k = F.k
    H = Head(F, hair=False)
    m = F.skin()
    line = lambda p: H.eyes[1] + (0.052 + 0.50 * (p[:, 2] - H.mid[2] - 0.08)) * k + 0.0 * p[:, 0]
    cut = lambda m: np.where(m.a["head"] > 0.3, m.v[:, 1] - line(m.v), -1.0)
    m.clip(cut(m))
    F.shell(m, 0.0075 * k, rest=0.0075 * k, rounds=4, least=0.0065 * k)
    m.smooth(2, 0.5)
    clear(m, F.tree, 0.0065 * k)
    m.v[:, 1] += 0.0025 * k * np.exp(-(m.v[:, 0] / 0.006) ** 2) * (m.a["n"][:, 1] > 0.2) * ~m.border()      # the seam over the middle
    box_uv(m, 0.08)
    c = np.array([0, H.eyes[1], H.mid[2]])
    F.band(m, F.loop_near(m, c), [F.toward(c, c + [0, 1, 0], 1.012, -0.004 * k), F.toward(c, c + [0, 1, 0], 1.012, -0.016 * k), F.toward(c, c + [0, 1, 0], 0.96, -0.014 * k)], 0, least=0.0065 * k)
    # behind: the knot and the tail
    back = H.out([0, -0.28, -1])[0]

    def tail(u, v):
        wide = (0.05 - 0.018 * v) * k
        x = (u * 2 - 1) * wide
        y = back[1] - 0.012 * k - v * 0.15 * k
        hit = F.tree.ray_cast(Vector((x, y, -1.0)), Vector((0, 0, 1)), 3.0)
        z = hit[0][2] if hit[0] is not None else back[2]
        z = min(z, back[2] + 0.012 * k)
        return np.array([x, y, z - (0.012 + 0.03 * v * v) * k - 0.004 * k * np.sin(u * 9 + v * 4)])
    t = grid(7, 9, tail)
    t.flip()
    box_uv(t, 0.08)
    F.sewn(m, t)
    for side in (-1, 1):
        knot = [back + [side * 0.004, -0.010 * k, -0.010 * k], back + [side * 0.022 * k, -0.02 * k, -0.018 * k], back + [side * 0.034 * k, -0.05 * k, -0.016 * k]]
        F.sewn(m, tube(knot, [0.008 * k, 0.006 * k, 0.004 * k], 6, flat=0.45))
    return m, [plain("Main", (22, 22, 26), 0.38)]


def mask(F):
    """A ski mask: knitted, over the whole head and neck, open around the eyes."""
    k = F.k
    H = Head(F, hair=False)
    m = F.skin()
    low = F.neck[1] - 0.012 * k

    def cut(m):
        p = m.v
        eye = (np.hypot((p[:, 0]) / (0.070 * k), (p[:, 1] - H.eyes[1] - 0.006 * k) / (0.027 * k)) - 1) * 0.027 * k
        eye = np.where(p[:, 2] > H.mid[2] + 0.03 * k, eye, 1.0)
        return np.where(m.a["head"] > 0.05, np.minimum(p[:, 1] - low, eye), np.minimum(p[:, 1] - low, 0.02))
    body_cut = cut(F.body)
    F.cover["mask"] = np.where(F.body.v[:, 1] > F.neck[1] + 0.02 * k, body_cut, -1)
    m.clip(cut(m))
    m.clip(np.where(m.a["head"] > 0.3, 1.0, m.v[:, 1] - low))
    F.shell(m, 0.0045 * k, rest=0.0045 * k, rounds=5, least=0.003 * k)
    m.smooth(2, 0.5)
    clear(m, F.tree, 0.003 * k)
    box_uv(m, 0.09)
    c = np.array([0, H.eyes[1] + 0.006 * k, H.mid[2]])
    F.band(m, F.loop_near(m, c + [0, 0, 0.1]), [F.toward(c, c + [0, 0, 1], 0.95, -0.002 * k), F.toward(c, c + [0, 0, 1], 0.93, -0.008 * k)], 1, least=0.0015 * k, ridges=8)
    return m, [cloth("Main", (20, 20, 22), "knit", 0.95), cloth("Main2", (18, 18, 20), "rib", 0.95)]


def chain(F, over):
    """A chain of links around the neck, lying on the chest, with a round pendant. `over`: the top it lies on.
    Behind and beside the neck it lies where it falls on the shoulders; in front it hangs in a U down the chest."""
    k = F.k
    tops = [F.tree] + ([F.tops[over]] if over in F.tops else [])
    cz = F.neck[2] - 0.012 * k
    rx, rz = 0.070 * k, 0.078 * k
    low_y = F.neck[1] - 0.225 * k
    pts, outs = [], []

    def drop(x, z):
        """Where the chain comes to lie at the foot of the neck, seen from above: found from up and outside, under the head."""
        out = np.array([x, 0, z - cz]); out /= np.linalg.norm(out)
        to = np.array([x, F.neck[1] - 0.005 * k, z])
        way = out * 0.8 + np.array([0, 1.0, 0]); way /= np.linalg.norm(way)
        far = 0.0
        for tree in tops:
            hit = tree.ray_cast(Vector(to + way * 0.3), Vector(-way), 0.45)
            if hit[0] is not None:
                far = max(far, 0.3 - hit[3])
        return to + way * far

    def front(x, y):
        z = -1
        for tree in tops:
            hit = tree.ray_cast(Vector((x, y, 0.6)), Vector((0, 0, -1)), 1.0)
            if hit[0] is not None:
                z = max(z, hit[0][2])
        return np.array([x, y, z])
    turn = np.radians(62)                                                  # from straight ahead: where it leaves the shoulders
    for a in np.linspace(turn, 2 * np.pi - turn, 70):                      # around behind the neck
        o = np.array([np.sin(a) * 0.8, 1.0, np.cos(a) * 0.8]); o /= np.linalg.norm(o)
        pts.append(drop(rx * np.sin(a), cz + rz * np.cos(a)) + o * 0.0035 * k); outs.append(o)
    start = pts[-1]                                                        # now on the body's right, in front: down and across
    for t in np.linspace(0, 1, 60)[1:-1]:
        a = np.pi * t
        x = start[0] * np.cos(a)
        y = start[1] - (start[1] - low_y) * np.sin(a) ** 0.8
        pts.append(front(x, y) + [0, 0, 0.0035 * k]); outs.append(np.array([0, 0, 1.0]))
    lowest = len(pts) - 30
    pts, outs = np.array(pts), np.array(outs)
    for _ in range(4):
        pts = (np.roll(pts, 1, 0) + 2 * pts + np.roll(pts, -1, 0)) / 4
        outs = (np.roll(outs, 1, 0) + 2 * outs + np.roll(outs, -1, 0)) / 4
    step = np.linalg.norm(np.roll(pts, -1, 0) - pts, axis=1)
    run = np.concatenate([[0], np.cumsum(step)])
    pitch = 0.0112 * k
    count = int(run[-1] / pitch)
    closed = np.concatenate([pts, pts[:1]]); oc = np.concatenate([outs, outs[:1]])
    parts = []
    A, B, T = 0.0082 * k, 0.0054 * k, 0.002 * k
    for i in range(count):
        d = i * run[-1] / count
        j = min(np.searchsorted(run, d, side="right") - 1, len(pts) - 1)
        t = (d - run[j]) / max(step[j], 1e-9)
        c = closed[j] * (1 - t) + closed[j + 1] * t
        out = oc[j] * (1 - t) + oc[j + 1] * t
        along_ = closed[j + 1] - closed[j]; along_ /= np.linalg.norm(along_)
        out = out - along_ * (out @ along_); out /= np.linalg.norm(out)
        side = np.cross(along_, out)
        tilt = np.radians(38 if i % 2 else -38)
        wide = np.cos(tilt) * side + np.sin(tilt) * out
        thick = np.cross(along_, wide)
        ring = [c + along_ * A * np.cos(a) + wide * B * np.sin(a) for a in np.linspace(0, 2 * np.pi, 8, endpoint=False)]
        link = tube(ring, T, 4, closed=True, up=thick)
        link.v += out * (abs(np.sin(tilt)) * B * 0.6)
        link.rigid = c
        parts.append(link)
    low = pts[lowest]
    out = np.array([0, 0, 1.0])
    c = low + [0, -0.026 * k, 0] + out * 0.002
    disc = []
    rad = 0.019 * k
    for zz, r in ((-0.0022, rad * 0.94), (-0.0022, rad), (0.0022, rad), (0.0022, rad * 0.86), (0.0010, rad * 0.8), (0.0010, 0.0)):
        disc.append((zz * k, r))
    right = np.cross([0, 1.0, 0], out); right /= np.linalg.norm(right)
    dv, df = [], []
    Kd = 16
    for zz, r in disc:
        for a in np.linspace(0, 2 * np.pi, Kd, endpoint=False):
            dv.append(c + out * zz + right * r * np.cos(a) + np.array([0, 1.0, 0]) * r * np.sin(a))
    for i in range(len(disc) - 1):
        for j in range(Kd):
            a, b2, d2, e = i * Kd + j, i * Kd + (j + 1) % Kd, (i + 1) * Kd + j, (i + 1) * Kd + (j + 1) % Kd
            df += [[a, b2, e], [a, e, d2]]
    pend = Mesh(np.array(dv), df, np.zeros((len(dv), 1), np.float32))
    pend.rigid = c
    parts.append(pend)
    bail = tube([low + [0, -0.003 * k, 0] + out * 0.002 + right * 0.0001 + np.array([0, np.cos(a), 0]) * 0.0045 * k + out * np.sin(a) * 0.003 * k for a in np.linspace(0, 2 * np.pi, 8, endpoint=False)], 0.001 * k, 4, closed=True, up=right)
    bail.rigid = c
    parts.append(bail)
    whole = None
    for part in parts:
        w = F.body.weights_at(np.array([part.rigid]), F.tree)
        part.w = np.repeat(w, len(part.v), axis=0)
        part.uv = np.zeros((len(part.f), 3, 2))
        whole = part if whole is None else whole.join(part)
    cen = whole.v[whole.f].mean(1)
    return whole, [plain("Main", (255, 200, 90), 0.24, 1.0)]


PIECES = {"pants": pants, "shorts": shorts, "hoodie": hoodie, "tee": tee, "jersey": jersey, "shoes": shoes, "cap": cap, "durag": durag, "mask": mask,
          "chain": lambda F: chain(F, "thin"), "chain_thick": lambda F: chain(F, "thick")}

# What the game needs to know of each piece: where it's worn, which parts of the body go away with it (besides the skin under
# it), and the colours it comes in (sRGB; the first is the one in the file). `thick`: a chain needs its wider cut over this.
BOOK = [
    dict(name="hoodie", slot="top", label="Hoodie", thick=True, shades=["#40424A", "#16171A", "#7D1F26", "#8D8F94", "#2E4A36", "#C9C4B4"]),
    dict(name="tee", slot="top", label="T-shirt", shades=["#ECECE8", "#16171A", "#7D1F26", "#27406E", "#8D8F94"]),
    dict(name="jersey", slot="top", label="Jersey", shades=["#96181E", "#16171A", "#27406E", "#E9E6DC", "#C8A22C"]),
    dict(name="pants", slot="bottom", label="Sweatpants", shades=["#34363C", "#16171A", "#8D8F94", "#27304A", "#7D1F26"]),
    dict(name="shorts", slot="bottom", label="Shorts", shades=["#96181E", "#16171A", "#27406E", "#8D8F94"]),
    dict(name="shoes", slot="feet", label="Sneakers", shades=["#F0F0EE", "#16171A", "#96181E", "#27406E"]),
    dict(name="cap", slot="hat", label="Cap", without=["Hair"], shades=["#18181B", "#96181E", "#27406E", "#E9E6DC", "#2E4A36"]),
    dict(name="durag", slot="hat", label="Durag", without=["Hair"], shades=["#16161A", "#96181E", "#27406E", "#E9E6DC", "#5B2A82"]),
    dict(name="mask", slot="face", label="Ski mask", without=["Hair", "Eyebrows"], shades=["#141416", "#E9E6DC", "#7D1F26", "#2E4A36"]),
    dict(name="chain", slot="neck", label="Chain", fits=True, shades=["#FFC85A", "#D9DBDF"]),
]
OUTFITS = [      # what each wears: piece, or piece:number of its shade
    dict(name="Block", wears=["hoodie", "pants", "shoes", "cap", "chain"]),
    dict(name="Court", wears=["jersey", "shorts", "shoes:2", "durag", "chain"]),
    dict(name="Corner", wears=["tee", "pants:1", "shoes:1", "chain"]),
    dict(name="Lick", wears=["hoodie:1", "pants:1", "shoes:1", "mask"]),
    dict(name="Heat", wears=["hoodie:2", "shorts:1", "shoes", "durag:1"]),
    dict(name="Fresh", wears=["tee:1", "shorts:3", "shoes", "cap:3", "chain:1"]),
]
SLEEVES = ("hoodie", "tee")         # tops whose sleeves you see on your own arms
MARGIN = {"hoodie": 0.02, "tee": 0.045, "jersey": 0.03, "pants": 0.02, "shorts": 0.05, "shoes": 0.0, "mask": 0.012}


def number(path):
    """The jersey's number, in the game's own lettering."""
    from PIL import Image, ImageDraw, ImageFont
    font = ImageFont.truetype(os.path.join(FOLDER, "..", "Fonts", "Oswald-Bold.ttf"), 400)
    im = Image.new("RGBA", (320, 512), (255, 255, 255, 0))
    d = ImageDraw.Draw(im)
    box = d.textbbox((0, 0), "6", font=font)
    at = ((320 - box[2] - box[0]) / 2, (512 - box[3] - box[1]) / 2)
    d.text(at, "6", font=font, fill=(244, 244, 240, 255), stroke_width=10, stroke_fill=(20, 20, 24, 255))
    im.save(path)


def sleeves(F, arms, m, mats, name):
    """The sleeves of a top on your own arms (<body>_arms.gltf has only the arm bones): what of it follows an arm."""
    arm = m.a["arm"]
    faces = (arm[m.f] >= 0.5).all(1)
    part = Mesh(m.v, m.f[faces], m.w, mat=m.mat[faces])
    part.uv = m.uv[faces]
    part.tidy()
    w = np.zeros((len(part.v), len(arms.bones)), np.float32)
    for i, bone in enumerate(arms.bones):
        w[:, i] = part.w[:, F.body.bones.index(bone)]
    part.w = w / np.maximum(w.sum(1), 1e-9)[:, None]
    return write(f"{OUT}/{name}_{F.sex}_arms.gltf", arms, part, mats, name)


def main():
    from scipy.spatial import cKDTree
    os.makedirs(OUT, exist_ok=True)
    number(f"{OUT}/number_6.png")
    bits = {p["name"]: 1 << i for i, p in enumerate(BOOK)}
    for sex in SEXES:
        F = Fit(sex)
        for name, make in PIECES.items():
            if ONLY and name not in ONLY and not (name == "pants" and ONLY):
                continue
            m, mats = make(F)
            tris = write(f"{OUT}/{name}_{sex}.gltf", F.body, m, mats, name)
            print(f"{name}_{sex}: {tris} triangles, {len(m.v)} points", flush=True)
            if name in SLEEVES:
                arms = Body(f"{FOLDER}/{sex}_arms.gltf")
                print(f"{name}_{sex}_arms: {sleeves(F, arms, m, mats, name)} triangles")
        if ONLY:
            continue
        # which skin each piece covers, written into the body: a point is under a piece from a little inside its openings
        b = F.body
        under = np.zeros(len(b.v))
        for name, deep in F.cover.items():
            under += (deep >= MARGIN[name] * F.k) * bits[name]
        acc = b.prim["attributes"]["TEXCOORD_1"]
        was = b.file.read(acc).copy()
        was[:, 0] = under[b.same]
        was[:, 1] = 0
        b.file.write(acc, was)
        b.file.save()
        # the same for your own arms: each point of them is covered as the nearest point of the body is
        arms = Body(f"{FOLDER}/{sex}_arms.gltf")
        _, near = cKDTree(b.v).query(arms.file.read(arms.prim["attributes"]["POSITION"]))
        arms.file.extra(arms.prim, "TEXCOORD_1", np.stack([under[near], under[near] * 0], 1))
        arms.file.save()
        print(sex, "covered points:", {n: int((F.cover[n] >= MARGIN[n] * F.k).sum()) for n in F.cover})
    if not ONLY:
        book = [dict(p, hides=bits[p["name"]] if p["name"] in MARGIN else 0, arms=p["name"] in SLEEVES) for p in BOOK]
        data = os.path.join(FOLDER, "..", "Data", "wardrobe.json")
        json.dump({"pieces": book, "outfits": OUTFITS}, open(data, "w", newline="\n"), indent=1)
        print("wrote", os.path.normpath(data))


if __name__ == "__main__":
    main()
