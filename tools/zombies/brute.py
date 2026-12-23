"""
The brute's own body: remodel.py calls this instead of using a plain MakeHuman shape.

  reshape()  big frame on real anatomy: every bone gets its own thickness and length, and the
             skeleton moves along, so all the animations still fit
  veins()    grows veins over the muscles like a tree: thick at the armpit and neck, thin at the ends
  posture()  holds the arms away from the big chest in every animation
  claws()    a curved claw on every fingertip and toe

The numbers are in looks.py (LOOKS["brute"]["build"]).
"""
import json, math
import numpy as np
import bpy, bmesh
from mathutils import Quaternion, Vector as V
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra
from scipy.spatial import cKDTree
import paint
from remodel_kit import arr, dominant

F = np.float32


def edges_of(me):
    e = np.empty(len(me.edges) * 2, np.int32)
    me.edges.foreach_get("vertices", e)
    return e.reshape(-1, 2)


def smooth(x, e, times, factor=0.5):
    """Averages a value (or a position) with its neighbours on the mesh."""
    n = np.zeros(len(x), F)
    np.add.at(n, e.ravel(), 1)
    n = np.maximum(n, 1)
    x = x.astype(F).copy()
    for _ in range(times):
        s = np.zeros_like(x)
        np.add.at(s, e[:, 0], x[e[:, 1]])
        np.add.at(s, e[:, 1], x[e[:, 0]])
        x += factor * (s / (n[:, None] if x.ndim == 2 else n) - x)
    return x


def weights(ob, names):
    W = np.zeros((len(ob.data.vertices), len(names)), F)
    ix = {g.index: names.index(g.name) for g in ob.vertex_groups if g.name in names}
    for v in ob.data.vertices:
        for g in v.groups:
            if g.group in ix:
                W[v.index, ix[g.group]] = g.weight
    return W / np.maximum(W.sum(1, keepdims=True), 1e-6)


def base(name):
    return name[:-2] if name.endswith((".L", ".R")) else name


def rule(table, name):
    """The longest entry in the table that the bone's name starts with."""
    best = max((k for k in table if base(name).startswith(k)), key=len, default=None)
    return table[best] if best else None


# Every muscle: from bone, to bone, then points (how far along, sideways, forward) it runs through, half its width
# and how far it stands out, in metres. Sideways is away from the body's middle.
MUSCLES = [
    # shoulder: three heads
    ("shoulder01", "lowerarm01", [(0.22, 0.6, 1.0), (0.42, 0.5, 0.8), (0.56, 0.6, 0.5)], 0.052, 0.016),
    ("shoulder01", "lowerarm01", [(0.20, 1.0, 0.0), (0.42, 1.0, 0.0), (0.58, 1.0, 0.1)], 0.050, 0.018),
    ("shoulder01", "lowerarm01", [(0.22, 0.6, -1.0), (0.42, 0.6, -0.8), (0.56, 0.8, -0.4)], 0.050, 0.014),
    # biceps, triceps (long and outer), brachialis
    ("upperarm01", "lowerarm01", [(0.42, -0.1, 1.0), (0.66, -0.1, 1.0), (0.86, 0.0, 1.0)], 0.046, 0.020),
    ("upperarm01", "lowerarm01", [(0.32, 0.6, -1.0), (0.52, 0.6, -1.0), (0.68, 0.5, -1.0)], 0.042, 0.011),
    ("upperarm01", "lowerarm01", [(0.35, -0.7, -0.8), (0.60, -0.6, -0.8), (0.76, -0.5, -0.8)], 0.042, 0.008),
    ("upperarm01", "lowerarm01", [(0.68, 1.0, 0.3), (0.86, 1.0, 0.3)], 0.028, 0.009),
    # forearm
    ("lowerarm01", "wrist", [(-0.10, 1.0, 0.5), (0.16, 1.0, 0.6), (0.42, 0.8, 0.8)], 0.036, 0.015),
    ("lowerarm01", "wrist", [(0.05, -0.9, 0.3), (0.26, -0.9, 0.3), (0.50, -0.7, 0.4)], 0.036, 0.012),
    ("lowerarm01", "wrist", [(0.05, 0.6, -1.0), (0.28, 0.5, -1.0), (0.55, 0.4, -1.0)], 0.032, 0.012),
    # thigh: the outer, the middle and the teardrop above the knee; two at the back; one inside
    ("upperleg01", "lowerleg01", [(0.30, 0.9, 0.5), (0.55, 0.9, 0.6), (0.82, 0.8, 0.7)], 0.052, 0.012),
    ("upperleg01", "lowerleg01", [(0.22, 0.2, 1.0), (0.48, 0.1, 1.0), (0.76, 0.0, 1.0)], 0.044, 0.013),
    ("upperleg01", "lowerleg01", [(0.68, -0.7, 0.8), (0.86, -0.7, 0.8)], 0.040, 0.014),
    ("upperleg01", "lowerleg01", [(0.32, 0.5, -1.0), (0.58, 0.5, -1.0), (0.85, 0.7, -0.8)], 0.042, 0.012),
    ("upperleg01", "lowerleg01", [(0.32, -0.4, -1.0), (0.58, -0.4, -1.0), (0.85, -0.6, -0.8)], 0.042, 0.011),
    # calf and shin
    ("lowerleg01", "foot", [(0.12, -0.6, -1.0), (0.28, -0.7, -1.0), (0.42, -0.6, -0.9)], 0.044, 0.017),
    ("lowerleg01", "foot", [(0.10, 0.7, -1.0), (0.24, 0.8, -1.0), (0.36, 0.7, -0.9)], 0.040, 0.014),
    ("lowerleg01", "foot", [(0.12, 0.5, 1.0), (0.32, 0.5, 1.0), (0.55, 0.3, 1.0)], 0.028, 0.008),
]


def fill_pits(co, no, e, deepest=0.0022):
    """Where two muscles meet the skin spans the gap: no holes, and no knife cuts."""
    for _ in range(14):
        up = ((smooth(co, e, 2) - co) * no).sum(1)
        co = co + no * smooth(np.clip(up - deepest, 0, 0.01), e, 1)[:, None]
    return co


def muscles(co, no, J, e, build):
    """Lays the big muscles on the body as soft ridges; the valleys between them do the rest."""
    k = build["muscle"]
    H = co[:, 2].max()
    add = np.zeros(len(co), F)
    tree = cKDTree(co)

    def ridge(pts, r, up):
        """pts: points on the skin, joined into one spindle."""
        pts = np.array(pts)
        best, at = np.full(len(co), 9.0), np.zeros(len(co))
        L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))])
        for a, b, la in zip(pts[:-1], pts[1:], L):
            d = b - a
            t = np.clip((co - a) @ d / (d @ d), 0, 1)
            q = np.linalg.norm(co - (a + t[:, None] * d), axis=1)
            m = q < best
            best[m], at[m] = q[m], (la + t * np.linalg.norm(d))[m]
        belly = 0.72 + 0.28 * np.sin(np.pi * np.clip(at / L[-1], 0, 1)) if L[-1] > 0 else 1.0
        x = np.clip(best / (r * belly), 0, 1.7)
        # round on top, with a small ditch around it
        return up * belly * (np.clip(1 - x * x, 0, 1) ** 0.9 - 0.30 * np.exp(-((x - 1.12) / 0.22) ** 2))

    def skin(p, away):
        """The point on the surface when you leave p in a direction."""
        away = away / np.linalg.norm(away)
        rel = co - p
        t = rel @ away
        off = np.linalg.norm(rel - t[:, None] * away, axis=1)
        ok = (off < 0.035) & (t > 0) & (t < 0.24) & (no @ away > 0.1)
        if not ok.any():
            return co[tree.query(p + away * 0.08)[1]]
        i = np.where(ok)[0]
        return co[i[np.argmin(off[i])]]

    for s, sx in ((".L", 1), (".R", -1)):
        for a, b, path, r, up in MUSCLES:
            A, B = J[a + s], J[b + s]
            ax = (B - A) / np.linalg.norm(B - A)
            out = np.array([sx, 0, 0.0])
            out = out - ax * (out @ ax)
            if np.linalg.norm(out) < 0.4 or a.startswith(("shoulder", "upperarm", "lowerarm")):
                out = np.array([sx * 0.7, 0, 0.7])
                out = out - ax * (out @ ax)
            out /= np.linalg.norm(out)
            fr = np.array([0, -1.0, 0])
            fr = fr - ax * (fr @ ax)
            fr /= np.linalg.norm(fr)
            add += ridge([skin(A + (B - A) * t, out * o + fr * f) for t, o, f in path], r, up * k)
        on = lambda x, z, front=True: skin(np.array([sx * x * H, 0.02, z * H]), np.array([0, -1.0 if front else 1.0, 0]))
        side = lambda y, z: skin(np.array([0, y * H, z * H]) + np.array([sx * 0.06, 0, 0]), np.array([sx, 0.0, 0]))
        # belly: four blocks a side, never quite straight
        for i, (z, x, r, up) in enumerate(((0.692, 0.026, 0.034, 0.010), (0.655, 0.027, 0.034, 0.011), (0.618, 0.026, 0.034, 0.010), (0.572, 0.022, 0.040, 0.007))):
            z += 0.004 * sx * (-1) ** i
            add += ridge([on(x - 0.008, z), on(x + 0.012, z + 0.003)], r, up * k)
        # the fingers of muscle over the ribs, and the sides
        for i in range(4):
            z = 0.735 - 0.026 * i
            add += ridge([side(-0.030 + 0.006 * i, z), side(-0.012 + 0.006 * i, z + 0.014)], 0.020, 0.0075 * k)
        add += ridge([side(0.0, 0.635), side(-0.02, 0.60), side(-0.025, 0.575)], 0.045, 0.010 * k)
        # back: the wide one that makes the V, the cords along the spine, the shoulder blade, the hump beside the neck
        add += ridge([on(0.105, 0.735, False), on(0.085, 0.69, False), on(0.05, 0.63, False)], 0.062, 0.017 * k)
        add += ridge([on(0.022, 0.72, False), on(0.022, 0.65, False), on(0.022, 0.585, False)], 0.030, 0.013 * k)
        add += ridge([on(0.09, 0.80, False), on(0.075, 0.765, False)], 0.045, 0.013 * k)
        add += ridge([on(0.035, 0.80, False), on(0.03, 0.755, False)], 0.042, 0.013 * k)
        nk, sh = J["neck02" + ""], J["upperarm01" + s]
        up_ = np.array([0, 0.25, 1.0])
        add += ridge([skin(nk + (sh - nk) * t - np.array([0, 0, 0.03]), up_ + np.array([sx * 0.4 * (1 - t), 0, 0])) for t in (0.22, 0.45, 0.7)], 0.075, 0.034 * k)
    return co + no * smooth(add, e, 2)[:, None]


def reshape(ob, rig, raw, mh, scale, zmin, build):
    """raw: the MakeHuman points before scaling, for finding the joints."""
    skel = json.load(open(f"{mh}/rigs/default.mhskel"))
    order = []

    def walk(b):
        order.append(b)
        for c in b.children:
            walk(c)
    for b in rig.data.bones:
        if b.parent is None:
            walk(b)
    joint, tail = {}, {}
    for b in order:
        if b.name in skel["bones"]:
            for d, k in ((joint, "head"), (tail, "tail")):
                p = np.mean([raw[i] for i in skel["joints"][skel["bones"][b.name][k]]], 0)
                d[b.name] = np.array([p[0] * 0.1, -p[2] * 0.1, p[1] * 0.1 - zmin]) * scale
    names = [b.name for b in order if b.name in joint]
    # ------------------------------------------------ each bone stretches what hangs on it
    new, mats = {}, {}
    for b in order:
        n = b.name
        if n not in joint:
            continue
        p = b.parent
        while p is not None and p.name not in joint:
            p = p.parent
        h = joint[n]
        new[n] = h.copy() if p is None else mats[p.name][0] @ (h - joint[p.name]) + new[p.name]
        side = 1 if n.endswith(".L") else -1 if n.endswith(".R") else 0
        new[n] = new[n] + np.array(build["move"].get(base(n), (0, 0, 0))) * (side or 1, 1, 1)
        s = rule(build["size"], n) or (1, 1)
        if len(s) == 3:                                 # wide, deep, tall
            M = np.diag(np.array(s, float))
        else:                                           # thick, long
            a = tail[n] - h
            a /= np.linalg.norm(a)
            M = np.eye(3) * s[0] + (s[1] - s[0]) * np.outer(a, a)
        mats[n] = (M, h)
    me = ob.data
    co = arr(v.co for v in me.vertices).astype(np.float64)
    W = weights(ob, names)
    out = np.zeros_like(co)
    for i, n in enumerate(names):
        w = W[:, i]
        on = w > 0
        out[on] += w[on, None] * ((co[on] - joint[n]) @ mats[n][0].T + new[n])
    # the stretch may not leave steps where two bones meet
    e = edges_of(me)
    dom = [names[i] for i in W.argmax(1)]
    soft = np.array([not d.startswith(("head", "jaw", "finger", "metacarpal", "wrist", "toe")) for d in dom], F)
    soft = np.clip(smooth(soft, e, 4) * 2 - 1, 0, 1)
    move = out - co
    out = co + move + (smooth(move, e, build.get("blend", 10)) - move) * soft[:, None]
    # ------------------------------------------------ cut the muscles deeper
    for size, amount in build["cut"]:
        fine = out - smooth(out, e, size)
        z = np.array([rule(build["cut_where"], d) or 0.0 for d in dom], F)
        z = smooth(z, e, 6) * soft
        out = out + np.clip(fine, -0.02, 0.02) * (amount * z)[:, None]
    low = out[:, 2].min()
    out[:, 2] -= low
    flat = lambda x: x - np.array([0, 0, low])
    for v, p in zip(me.vertices, out):
        v.co = p
    # more points where the muscles are, so their edges come out round
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    fine = [d.startswith(("spine", "breast", "clavicle", "shoulder", "upperarm", "lowerarm", "upperleg", "lowerleg", "pelvis", "root", "neck01")) for d in dom]
    es = {e for f in bm.faces if f.material_index == 0 and all(fine[v.index] for v in f.verts) for e in f.edges}
    bmesh.ops.subdivide_edges(bm, edges=list(es), cuts=1, use_grid_fill=True, smooth=0.7)
    bm.to_mesh(me)
    bm.free()
    me.update()
    out = arr(v.co for v in me.vertices).astype(np.float64)
    e = edges_of(me)
    H = float(out[:, 2].max())
    out = muscles(out, arr(v.normal for v in me.vertices), {n: flat(new[n]) for n in new}, e, build)
    for v, p in zip(me.vertices, out):
        v.co = p
    me.update()
    # ------------------------------------------------ lumps under the skin of the back and one shoulder
    no = arr(v.normal for v in me.vertices)
    for p, r, up in build["lumps"]:
        p = np.array(p) * H
        k = np.argmin(np.linalg.norm(out - p, axis=1))
        d = np.linalg.norm(out - out[k], axis=1) / r
        out += no * (np.clip(1 - d * d, 0, 1) ** 1.2 * up)[:, None]
    for v, p in zip(me.vertices, out):
        v.co = p
    me.update()
    body = np.zeros(len(out), F)                        # not the hands, the feet or the face
    for f in me.polygons:
        if f.material_index == 0:
            body[list(f.vertices)] = 1
    dom = [base(d) for d in dominant(ob)]
    body *= np.array([d.startswith(("spine", "breast", "clavicle", "shoulder", "upperarm", "lowerarm", "upperleg", "lowerleg")) for d in dom])
    filled = fill_pits(out, arr(v.normal for v in me.vertices), e)
    out = out + (filled - out) * smooth(body, e, 3)[:, None]
    for v, p in zip(me.vertices, out):
        v.co = p
    me.update()
    # ------------------------------------------------ the skeleton follows
    bpy.context.view_layer.objects.active = rig
    for o in bpy.context.scene.objects:
        o.select_set(o == rig)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = rig.data.edit_bones
    for b in eb:
        b.use_connect = False
    for n in names:
        b = eb[n]
        keep = b.tail - b.head
        b.head = V(flat(new[n]))
        b.tail = b.head + keep
    # the little bones that swing the rags hang around the waist
    ring = out[np.abs(out[:, 2] - build["rags"] * H) < 0.02]
    ring = ring[np.abs(ring[:, 0]) < 0.3 * H * 0.5]
    mid = ring.mean(0)
    flaps = [b.name[:-2] for b in eb if b.name.startswith("flap") and b.name.endswith("_1")]
    old = np.mean([np.array(eb[f + "_1"].head) for f in flaps], 0)
    for f in flaps:
        a, b = eb[f + "_1"], eb[f + "_2"]
        d = np.array(a.head) - old
        d[2] = 0
        d /= np.linalg.norm(d)
        far = ((ring - mid) @ d).max()
        va, vb = V((0, 0, -0.085)), V((0, 0, -0.085))
        a.head = V(mid + d * (far + 0.01))
        a.head.z = build["rags"] * H
        a.tail = a.head + va
        b.head = a.tail
        b.tail = b.head + vb
    bpy.ops.object.mode_set(mode="OBJECT")
    return H


# ================================================================ veins
def veins(ob, rig, co, no, H, seed, spec):
    """Shortest ways over the skin from a few roots to many ends. Ways that meet stay together, like real veins do.
    Returns points along every vein and how thick it is there (metres)."""
    me = ob.data
    rng = np.random.default_rng(seed)
    dom = np.array([base(d) for d in dominant(ob)])
    left = co[:, 0] > 0
    e = edges_of(me)
    mouth = np.zeros(len(co), bool)
    for p in me.polygons:
        if me.attributes["inmouth"].data[p.index].value:
            mouth[list(p.vertices)] = True
    long = np.linalg.norm(co[e[:, 0]] - co[e[:, 1]], axis=1) + 1e-5
    mid = (co[e[:, 0]] + co[e[:, 1]]) / 2
    # MakeHuman has flat spots with no skin between; wandering cost makes them snake
    cost = long * np.exp(paint.noise(mid.astype(F), 14.0, seed) * 1.5 + rng.normal(0, 0.25, len(e)))
    cost[mouth[e].any(1)] *= 50
    tree = cKDTree(co)
    B = lambda n: np.array(rig.data.bones[n].head_local)
    starts = lambda *names: np.array([d.startswith(names) for d in dom])
    jobs = []
    for s, sx, on in ((".L", 1, left), (".R", -1, ~left)):
        ua, la, wr = B("upperarm01" + s), B("lowerarm01" + s), B("wrist" + s)
        front = np.array([0, -0.12, 0])
        pit = tree.query(ua * 0.75 + B("spine01") * 0.25 + front)[1]
        arm = on & starts("upperarm", "lowerarm", "shoulder01")
        fore = on & starts("lowerarm", "wrist", "metacarpal")
        jobs.append((pit, np.where(fore)[0], spec["arm"], np.where(arm)[0]))
        jobs.append((pit, np.where(on & starts("breast", "spine01", "spine02", "clavicle") & (no[:, 1] < 0.2))[0], spec["chest"], None))
        nk = tree.query(B("neck01") + np.array([sx * 0.09, -0.07, 0.0]))[1]
        jobs.append((nk, np.where(on & starts("head") & (co[:, 2] > B("head")[2] + 0.06) & ~mouth & (np.abs(co[:, 0]) > 0.03))[0], spec["head"], None))
        jobs.append((nk, np.where(on & starts("clavicle", "shoulder01", "neck"))[0], spec["neck"], None))
        gr = tree.query(B("upperleg01" + s) + np.array([-sx * 0.02, -0.14, -0.05]))[1]
        jobs.append((gr, np.where(on & starts("lowerleg", "foot"))[0], spec["leg"], np.where(on & starts("upperleg"))[0]))
        jobs.append((tree.query(B("spine02") + np.array([sx * 0.18, 0.14, 0]))[1], np.where(on & starts("spine", "shoulder01") & (no[:, 1] > 0.2))[0], spec["back"], None))
        jobs.append((gr, np.where(on & starts("spine04", "spine05", "root") & (no[:, 1] < 0.0))[0], spec["belly"], None))
    P, R = [], []
    for root, far, count, more in jobs:
        if len(far) == 0 or not count:
            continue
        ends = list(rng.choice(far, count))
        if more is not None and len(more):
            ends += list(rng.choice(more, count // 2 + 1))
        c = cost.copy()
        for part in (ends[:max(3, count // 4)], ends):
            g = coo_matrix((c, (e[:, 0], e[:, 1])), shape=(len(co),) * 2).tocsr()
            _, prev = dijkstra(g, directed=False, indices=root, return_predecessors=True)
            flow = {}
            for t in part:
                k = t
                while prev[k] >= 0:
                    flow[(k, prev[k])] = flow.get((k, prev[k]), 0) + 1
                    k = prev[k]
            used = {tuple(sorted(x)) for x in flow}
            c[[i for i, x in enumerate(map(tuple, np.sort(e, 1))) if x in used]] *= 0.35
        ids = sorted({k for x in flow for k in x})
        ix = {k: i for i, k in enumerate(ids)}
        te = np.array([[ix[a], ix[b]] for a, b in flow])
        fl = np.array(list(flow.values()), F)
        q = smooth(co[ids], te, 7, 0.6)
        th = np.zeros(len(ids), F)
        for (a, b), f in zip(te, fl):
            th[a], th[b] = max(th[a], f), max(th[b], f)
        th = smooth(th, te, 4)
        for a, b in te:
            n = max(2, int(np.linalg.norm(q[a] - q[b]) / 0.0012))
            t = np.linspace(0, 1, n, endpoint=False)[:, None]
            P.append(q[a] * (1 - t) + q[b] * t)
            R.append((th[a] * (1 - t) + th[b] * t)[:, 0])
    P, R = np.concatenate(P).astype(F), np.concatenate(R)
    P += np.stack([paint.noise(P, 26.0, seed + i) for i in range(3)], 1) * 0.0045
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromObject(ob, bpy.context.evaluated_depsgraph_get())
    P = arr(bvh.find_nearest(V(p))[0] for p in P)
    R = np.clip(0.00125 * R ** 0.42 * (1 + 0.25 * paint.noise(P, 60.0, seed + 5)), 0.0009, 0.0046) * spec["thick"]
    R *= np.clip(1 - (P[:, 2] - B("head")[2]) / 0.05, 0.6, 1)                   # finer on the face
    return P, R


def grain(ob, rig):
    """Which way the muscle fibres run: along the limb, and fanning out to the shoulder on the chest and back."""
    dom = dominant(ob)
    co = arr(v.co for v in ob.data.vertices)
    g = np.zeros((len(co), 3), F)
    bones = rig.data.bones
    for i, d in enumerate(dom):
        if d not in bones:
            g[i] = (0, 0, 1)
        elif d.startswith(("spine01", "spine02", "breast", "clavicle", "shoulder01")):
            t = np.array(bones["upperarm01.L" if co[i, 0] > 0 else "upperarm01.R"].head_local) - co[i]
            g[i] = t / (np.linalg.norm(t) + 1e-6)
        elif d.startswith(("spine", "root", "pelvis", "head", "jaw", "neck")):
            g[i] = (0, 0, 1)
        else:
            t = np.array(bones[d].tail_local) - np.array(bones[d].head_local)
            g[i] = t / np.linalg.norm(t)
    e = edges_of(ob.data)
    g = smooth(g, e, 10)
    n = arr(v.normal for v in ob.data.vertices)
    g -= n * (g * n).sum(1, keepdims=True)              # fibres lie in the surface, they don't dive into it
    g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-5)
    g = smooth(g, e, 14)
    return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-5)


# ================================================================ claws
def claws(rig, ob, mouth_ob, uv, spec, seed):
    """A curved, chipped claw out of every fingertip and toe, part of the same mesh and texture as the teeth."""
    rng = np.random.default_rng(seed)
    co = arr(v.co for v in ob.data.vertices)
    dom = np.array(dominant(ob))
    bones = rig.data.bones
    bm = bmesh.new()
    ul = bm.loops.layers.uv.new("UV")
    dl = bm.verts.layers.deform.verify()
    names = [b.name for b in bones if (b.name.startswith("finger") and "-3" in b.name) or (b.name.startswith("toe") and b.name[:-2].endswith("-3" if "toe1" not in b.name else "-2"))]
    H = lambda n: np.array(bones[n].head_local)
    for gi, n in enumerate(names):
        s, toe = n[-2:], n.startswith("toe")
        near = co[dom == n]
        if not len(near):
            continue
        h = H(n)
        ax = np.array(bones[n].tail_local) - h
        ax /= np.linalg.norm(ax)
        t = (near - h) @ ax
        tip = near[t > np.quantile(t, 0.75)]
        r = np.ptp((tip - tip.mean(0)) @ np.linalg.svd(tip - tip.mean(0))[2][0]) * 0.5
        if toe:
            down = np.array([0, 0, -1.0])
        else:
            across = H("finger5-1" + s) - H("finger2-1" + s)
            w = np.array(bones["wrist" + s].tail_local) - H("wrist" + s)
            down = np.cross(across, w) * (1 if s == ".L" else -1)
            if "finger1" in n:
                down = down + across * 1.5 * np.linalg.norm(w)
        down = down - ax * (down @ ax)
        down /= np.linalg.norm(down)
        side = np.cross(ax, down)
        long = (spec["toe"] if toe else spec["finger"]) * rng.uniform(0.85, 1.12)
        wide = min(max(r, 0.004), 0.011) * (0.75 if toe else 0.88)
        at = h + ax * (t.max() - wide * 1.5) - down * wide * 0.25
        rows, K = [], 10
        for i in range(K):
            f = i / (K - 1)
            a = f * spec["curl"] * (0.6 if toe else 1.0)
            c = at + (ax * math.sin(a) + down * (1 - math.cos(a))) / spec["curl"] * long * (1 / (0.6 if toe else 1.0))
            fw = ax * math.cos(a) + down * math.sin(a)
            dn = down * math.cos(a) - ax * math.sin(a)
            th = wide * (1 - f ** 1.7) * (1 + 0.05 * rng.normal())
            ring = []
            for k in range(9):
                b = k / 9 * math.tau
                ring.append(c + side * math.cos(b) * th * 0.86 + dn * math.sin(b) * th * (1.0 if math.sin(b) < 0 else 0.62))
            rows.append(ring)
        R = [[bm.verts.new(p) for p in r_] for r_ in rows]
        for r_ in R:
            for v in r_:
                v[dl][gi] = 1.0
        u0 = rng.random() * 0.7
        for i in range(K - 1):
            for k in range(9):
                j = (k + 1) % 9
                f = bm.faces.new((R[i][k], R[i][j], R[i + 1][j], R[i + 1][k]))
                f.smooth = True
                for l, (x, y) in zip(f.loops, ((k, i), (k + 1, i), (k + 1, i + 1), (k, i + 1))):
                    l[ul].uv = uv("tooth", u0 + 0.25 * abs(x / 4.5 - 1), 1 - 0.8 * y / (K - 1))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new("Claws")
    bm.to_mesh(me)
    bm.free()
    cl = bpy.data.objects.new("Claws", me)
    bpy.context.scene.collection.objects.link(cl)
    for n in names:
        cl.vertex_groups.new(name=n)
    for o in bpy.context.scene.objects:
        o.select_set(o in (cl, mouth_ob))
    bpy.context.view_layer.objects.active = mouth_ob
    bpy.ops.object.join()


def dig(ob, spec):
    """The big wounds are real dents, not only paint."""
    co, no = arr(v.co for v in ob.data.vertices), arr(v.normal for v in ob.data.vertices)
    for i, w in enumerate(spec["flayed"]):
        d = paint.flay_shape(co, w, spec["seed"] + 200 + i * 9)
        inside = np.clip((1.0 - d) / 0.25, 0, 1)
        co -= no * (inside * w["deep"] - np.exp(-((d - 1.1) / 0.12) ** 2) * w["deep"] * 0.25)[:, None]
    for v, p in zip(ob.data.vertices, co):
        v.co = p
    ob.data.update()


# ================================================================ posture
def posture(rig, turns):
    """Turns bones a fixed amount in every animation, because they were made for a thinner body: arms away
    from the chest, back straighter. The amount is written on the skeleton, so building twice doesn't turn twice.
    turns: bone -> (tip forward, out to the side) in degrees."""
    done = json.loads(rig.get("posture", "{}"))
    both = {}
    for n, (tip, out) in turns.items():
        for s in ((".L", 1), (".R", -1)) if n + ".L" in rig.data.bones else (("", 0),):
            both[n + s[0]] = (tip, out * s[1])
    todo = {}
    for n in set(both) | set(done):
        q = [Quaternion((1, 0, 0), math.radians(t)) @ Quaternion((0, -1, 0), math.radians(o)) for t, o in (both.get(n, (0, 0)), done.get(n, (0, 0)))]
        rest = rig.data.bones[n].matrix_local.to_quaternion()
        todo[n] = rest.inverted() @ (q[0] @ q[1].inverted()) @ rest
    for a in bpy.data.actions:
        for layer in a.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    for n, q in todo.items():
                        path = f'pose.bones["{n}"].rotation_quaternion'
                        cs = [bag.fcurves.find(path, index=i) for i in range(4)]
                        if None in cs:                              # this animation didn't move the bone
                            for i in range(4):
                                c = cs[i] or bag.fcurves.new(path, index=i)
                                if not len(c.keyframe_points):
                                    c.keyframe_points.insert(a.frame_range[0], float(i == 0))
                                cs[i] = c
                        times = sorted({k.co.x for c in cs for k in c.keyframe_points})
                        vals, last = [], None
                        for t in times:
                            r = q @ Quaternion([c.evaluate(t) for c in cs]).normalized()
                            if last and last.dot(r) < 0:
                                r.negate()
                            vals.append(r)
                            last = r
                        for i, c in enumerate(cs):
                            c.keyframe_points.clear()
                            c.keyframe_points.add(len(times))
                            c.keyframe_points.foreach_set("co", [x for t, r in zip(times, vals) for x in (t, r[i])])
                            for k in c.keyframe_points:
                                k.interpolation = "LINEAR"
                            c.update()
    rig["posture"] = json.dumps(both)
