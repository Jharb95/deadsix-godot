"""
Works out how both hands hold every gun, against the gun's real shape.

  python3 solve_grips.py <out_dir> <guns_dir> <dest.json> [gun ...] [--preview]

For each gun: the palm is pressed onto the grip until it touches, every finger joint
curls until the glove meets the metal, and the trigger finger reaches for the trigger.
The result is a small JSON file (wrist position in the gun's space + finger rotations)
that scripts/arm_rig.gd uses for the first-person arms and for other players' soldiers.

A gun file (.glb or .gltf, metres, -Z forward) needs these empties: Grip_R (centre of the pistol
grip, +Y up along it), Grip_L (centre of the handguard), Trigger (front of the trigger).
A mesh called Mag gets a third pose: the left hand holding the magazine for reloads.
"""
import bpy, json, math, os, random, sys
import numpy as np
from mathutils import Vector as V, Matrix as M, Quaternion as Q
from mathutils.bvhtree import BVHTree

ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
OUT, GUNS, DEST = ARGS[:3]
ONLY = ARGS[3:]
PREVIEW = "--preview" in sys.argv
PISTOLS = ("glock", "jericho")
bpy.ops.wm.open_mainfile(filepath=f"{OUT}/fp_arms.blend")
rig = bpy.data.objects["Armature"]
B = rig.data.bones
glove = bpy.data.objects["Gloves"]
G2B = M(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))       # Godot axes -> Blender axes
FWD, UP, RIGHT = V((0, 1, 0)), V((0, 0, 1)), V((1, 0, 0))                # gun directions, Blender axes


def sgn(side):
    return 1 if side == "L" else -1


class Hand:
    """Forward kinematics and skinning for one hand, with the wrist as the root."""

    def __init__(self, side):
        self.side = side
        self.root = f"wrist.{side}"
        self.names = [self.root]
        for b in B[self.root].children_recursive:
            self.names.append(b.name)
        self.par = {n: (B[n].parent.name if n != self.root else None) for n in self.names}
        self.rest = {n: B[n].matrix_local.copy() for n in self.names}
        self.local = {n: self.rest[self.par[n]].inverted() @ self.rest[n] for n in self.names[1:]}
        self.length = {n: B[n].length for n in self.names}
        h = lambda n: B[f"{n}.{side}"].head_local
        kn = (h("finger2-1") + h("finger5-1")) / 2
        F = (kn - h("wrist")).normalized()
        K = (h("finger2-1") - h("finger5-1")).normalized()
        P = (-K).cross(F) if side == "L" else F.cross(-K)
        P = (P - F * P.dot(F)).normalized()                # out of the palm
        K = (K - F * K.dot(F)).normalized()
        self.F, self.K, self.P = F, K, P
        self.palm_pt = h("wrist").lerp(kn, 0.66)
        self.frame = M((F, K, P)).transposed()
        # skin
        gi = {g.index: g.name for g in glove.vertex_groups}
        idx, co, wt = [], [], []
        for v in glove.data.vertices:
            w = {gi[g.group]: g.weight for g in v.groups if g.weight > 0.01}
            if sum(x for n, x in w.items() if n in self.rest) < 0.5:
                continue
            idx.append(v.index)
            co.append((*v.co, 1.0))
            wt.append(w)
        self.idx = idx
        self.co = np.array(co)
        self.W = np.zeros((len(idx), len(self.names)))
        for i, w in enumerate(wt):
            for n, x in w.items():
                self.W[i, self.names.index(n) if n in self.rest else 0] += x
        self.W /= self.W.sum(1, keepdims=True)
        dom = self.W.argmax(1)
        self.dom = dom
        self.palm_v = np.array([i for i in range(len(idx)) if self.names[dom[i]].startswith(("wrist", "metacarpal"))])
        # finger flesh: how far the glove surface is from the bone on the palm side
        self.rad = {}
        for n in self.names:
            if not n.startswith("finger"):
                continue
            a, b = B[n].head_local, B[n].tail_local
            d = (b - a).normalized()
            r = []
            for i in np.where(dom == self.names.index(n))[0]:
                q = V(self.co[i][:3]) - a
                t = q.dot(d)
                if 0.15 * B[n].length < t < 0.9 * B[n].length:
                    r.append((q - d * t).length)
            self.rad[n] = float(np.median(r)) if r else 0.008
        # flexion and spread axes per joint, in the bone's own space
        self.flex, self.spread = {}, {}
        for n in self.names:
            if not n.startswith("finger"):
                continue
            fd = (B[n].tail_local - B[n].head_local).normalized()
            R = self.rest[n].to_3x3().inverted()
            if n.startswith("finger1"):
                tip = (P * 0.75 - K * 0.65).normalized()       # the thumb closes across the palm
                self.flex[n] = (R @ fd.cross(tip)).normalized()
                self.spread[n] = (R @ K).normalized()
            else:
                self.flex[n] = (R @ fd.cross(P)).normalized()
                self.spread[n] = (R @ P).normalized()

    def fk(self, wrist, rot):
        out = {self.root: wrist}
        for n in self.names[1:]:
            m = out[self.par[n]] @ self.local[n]
            if n in rot:
                m = m @ rot[n].to_matrix().to_4x4()
            out[n] = m
        return out

    def finger_fk(self, f, base, rot):
        """Just one finger, from the matrix of its parent."""
        out, m = {}, base
        for j in (1, 2, 3):
            n = f"finger{f}-{j}.{self.side}"
            m = m @ self.local[n]
            if n in rot:
                m = m @ rot[n].to_matrix().to_4x4()
            out[n] = m
        return out

    def skin(self, pose, only=None):
        T = np.array([np.array(pose[n] @ self.rest[n].inverted()) for n in self.names])
        sel = slice(None) if only is None else only
        return np.einsum("vb,bij,vj->vi", self.W[sel], T, self.co[sel])[:, :3]

    def parent_of_finger(self, f):
        return self.par[f"finger{f}-1.{self.side}"]


class Solid:
    """Signed distance to the gun (closed voxel skin, so inside/outside is reliable)."""

    def __init__(self, trees):
        self.trees = trees

    def sd(self, p):
        best = 9.0
        for t in self.trees:
            loc, n, _, d = t.find_nearest(p, 0.12)
            if loc is None:
                continue
            s = d if (V(p) - loc).dot(n) >= 0 else -d
            best = min(best, s)
        return best


def closed_skin(objs, voxel=0.0022):
    vs, fs = [], []
    for o in objs:
        me = o.data
        k = len(vs)
        vs += [o.matrix_world @ v.co for v in me.vertices]
        fs += [tuple(i + k for i in p.vertices) for p in me.polygons]
    me = bpy.data.meshes.new("skin")
    me.from_pydata(vs, [], fs)
    ob = bpy.data.objects.new("skin", me)
    bpy.context.scene.collection.objects.link(ob)
    md = ob.modifiers.new("r", "REMESH")
    md.mode = "VOXEL"
    md.voxel_size = voxel
    dg = bpy.context.evaluated_depsgraph_get()
    e = ob.evaluated_get(dg)
    m2 = e.to_mesh()
    t = BVHTree.FromPolygons([v.co.copy() for v in m2.vertices], [tuple(p.vertices) for p in m2.polygons])
    e.to_mesh_clear()
    bpy.data.objects.remove(ob)
    return t


def orient(hand, F, P):
    """Wrist matrix (at the origin) so the hand points along F with the palm facing P."""
    F = F.normalized()
    P = (P - F * P.dot(F)).normalized()
    K = P.cross(F) if hand.frame.determinant() > 0 else F.cross(P)
    R = M((F, K, P)).transposed() @ hand.frame.inverted()
    return R.to_4x4() @ hand.rest[hand.root].to_3x3().to_4x4()


def press(hand, W, at, P, solid, squeeze=0.0025, start=0.09):
    """Slide the open hand along its palm direction until the palm rests on the gun."""
    off = (W @ hand.rest[hand.root].inverted()) @ hand.palm_pt         # where the palm centre is
    base = M.Translation(at - off)
    pv = hand.palm_v[:: max(1, len(hand.palm_v) // 260)]
    pts = [V(p) for p in hand.skin(hand.fk(W, {}), pv)]
    d = start
    while d > -0.02:
        t = base.translation - P * d
        ds = sorted(solid.sd(p + t) for p in pts)
        if ds[len(ds) // 60] < -squeeze:                              # the deepest couple of percent
            break
        d -= 0.0015
    return M.Translation(base.translation - P * d) @ W, d


FLEX_MAX = {1: 88, 2: 105, 3: 62}


def curl(hand, f, pose, solid, rest_curl=(4, 14, 8), adduct=0.8, grip=0.0012, limit=None, extra=(), like=None):
    """Close one finger, joint by joint, until the glove touches.
    like: joint angles to copy instead, for a finger that lies along its neighbour."""
    s = hand.side
    base = pose[hand.parent_of_finger(f)]
    ns = [f"finger{f}-{j}.{s}" for j in (1, 2, 3)]
    mid = f"finger3-1.{s}"
    a = (B[ns[0]].tail_local - B[ns[0]].head_local).normalized()
    m = (B[mid].tail_local - B[mid].head_local).normalized()
    fp = lambda d: (d - hand.P * d.dot(hand.P)).normalized()
    side_ang = fp(a).cross(fp(m)).dot(hand.P)
    yaw = math.asin(max(-1, min(1, side_ang))) * adduct
    ang = list(rest_curl)

    def rots():
        r = {}
        for j, n in enumerate(ns):
            q = Q(hand.flex[n], math.radians(ang[j]))
            if j == 0:
                q = Q(hand.spread[n], yaw) @ q
            r[n] = q
        return r

    def hit(first):
        fk = hand.finger_fk(f, base, rots())
        for j in range(first, 3):
            n = ns[j]
            L = hand.length[n]
            for t in ((0.35, 0.7, 1.0) if j < 2 else (0.3, 0.6, 0.85)):
                p = fk[n] @ V((0, L * t, 0))
                r = hand.rad[n] * (0.92 if t > 0.8 and j == 2 else 1.0) - grip
                if solid.sd(p) < r:
                    return True
                for c, cr in extra:
                    if (p - c).length < r + cr:
                        return True
        return False
    if like:
        ang = list(like)
        return rots(), ang
    lim = limit or FLEX_MAX
    # open up first if the finger starts inside the gun
    while hit(0) and ang[0] > -35:
        ang[0] -= 3
    for j in range(3):
        while ang[j] < lim[j + 1]:
            ang[j] += 2
            if hit(j):
                ang[j] -= 2
                break
    return rots(), ang


def thumb(hand, pose, solid, toward, rng, extra=(), across=None, below=None, beside=None, straight=1.0):
    """Lay the thumb on the gun, pointing roughly along `toward`.
    across: (point, direction) the tip should get past, so it wraps round a grip.
    below: height the thumb must stay under (pistols: clear of the slide and the sights).
    beside: (point, direction) the thumb must not get past, so it stays on its own side.
    straight: how much pointing along `toward` matters."""
    s = hand.side
    base = pose[hand.parent_of_finger(1)]
    ns = [f"finger1-{j}.{s}" for j in (1, 2, 3)]
    best, br = 1e9, None
    cur = None
    for it in range(420):
        if it < 200 or cur is None:
            a = [rng.uniform(-25, 40), rng.uniform(-30, 30), rng.uniform(-10, 50), rng.uniform(-5, 60)]
        else:
            a = [x + rng.gauss(0, 5) for x in cur]
            a = [max(-30, min(45, a[0])), max(-35, min(35, a[1])), max(-10, min(55, a[2])), max(-5, min(65, a[3]))]
        r = {ns[0]: Q(hand.spread[ns[0]], math.radians(a[1])) @ Q(hand.flex[ns[0]], math.radians(a[0])),
             ns[1]: Q(hand.flex[ns[1]], math.radians(a[2])), ns[2]: Q(hand.flex[ns[2]], math.radians(a[3]))}
        fk = hand.finger_fk(1, base, r)
        cost = 0.0
        for j, n in enumerate(ns):
            L = hand.length[n]
            for t in (0.3, 0.65, 0.95):
                if j == 0 and t < 0.9:
                    continue
                p = fk[n] @ V((0, L * t, 0))
                gap = solid.sd(p) - hand.rad[n]
                for c, cr in extra:
                    gap = min(gap, (p - c).length - cr - hand.rad[n])
                cost += (min(0, gap + 0.001) * 1000) ** 2 * 3 + (max(0, gap) * 1000) ** 2 * (0.05 if j < 2 else 0.12)
        d = (fk[ns[2]] @ V((0, hand.length[ns[2]], 0)) - fk[ns[1]].translation).normalized()
        if below is not None:
            for n in ns[1:]:
                top = (fk[n] @ V((0, hand.length[n], 0))).z + hand.rad[n]
                cost += max(0, top - below) * 9000
        if beside:
            for n in ns[1:]:
                over = (fk[n] @ V((0, hand.length[n], 0)) - beside[0]).dot(beside[1]) + hand.rad[n]
                cost += max(0, over) * 9000
        if across:
            tip = fk[ns[2]] @ V((0, hand.length[ns[2]], 0))
            cost += max(0, 0.016 - (tip - across[0]).dot(across[1])) * 4000
        cost += (1 - d.dot(toward)) * 60 * straight + sum(x * x for x in a) * 0.004
        if cost < best:
            best, br, cur = cost, r, a
    return br, best


def reach_trigger(hand, pose, solid, trig, rng):
    """The trigger finger lies along the frame and its pad rests on the trigger."""
    s = hand.side
    base = pose[hand.parent_of_finger(2)]
    ns = [f"finger2-{j}.{s}" for j in (1, 2, 3)]
    best, br, cur, bd = 1e9, None, None, 0
    for it in range(900):
        if it < 420 or cur is None:
            a = [rng.uniform(-30, 60), rng.uniform(-22, 22), rng.uniform(0, 85), rng.uniform(0, 50)]
        else:
            k = 6 if it < 700 else 2
            a = [x + rng.gauss(0, k) for x in cur]
            a = [max(-35, min(70, a[0])), max(-24, min(24, a[1])), max(0, min(95, a[2])), max(0, min(55, a[3]))]
        r = {ns[0]: Q(hand.spread[ns[0]], math.radians(a[1])) @ Q(hand.flex[ns[0]], math.radians(a[0])),
             ns[1]: Q(hand.flex[ns[1]], math.radians(a[2])), ns[2]: Q(hand.flex[ns[2]], math.radians(a[3]))}
        fk = hand.finger_fk(2, base, r)
        L3 = hand.length[ns[2]]
        axis = (fk[ns[2]].to_3x3() @ hand.flex[ns[2]]).normalized()
        d3 = (fk[ns[2]].to_3x3() @ V((0, 1, 0))).normalized()
        padn = axis.cross(d3)
        pad = fk[ns[2]] @ V((0, L3 * 0.55, 0)) + padn * hand.rad[ns[2]] * 0.9
        dist = (pad - trig).length
        cost = (dist * 1000) ** 2 * 1.0
        for j, n in enumerate(ns):
            for t in (0.25, 0.6, 0.95):
                p = fk[n] @ V((0, hand.length[n] * t, 0))
                g = solid.sd(p) - hand.rad[n] * 0.85
                if j == 2:
                    g += 0.002                                   # the tip has to fit inside the guard
                cost += (min(0, g) * 1000) ** 2 * 1.4
        cost += (1 - padn.dot(-FWD)) * 25 + a[1] ** 2 * 0.02 + max(0, -a[0]) ** 2 * 0.01
        if cost < best:
            best, br, cur, bd = cost, r, a, dist
    return br, bd


def capsules(hand, pose):
    out = []
    for n in hand.names:
        if n.startswith("finger"):
            for t in (0.0, 0.33, 0.66, 1.0):
                out.append((pose[n] @ V((0, hand.length[n] * t, 0)), hand.rad[n]))
    return out


def check(hand, pose, solid):
    """(worst, average) depth of the glove inside the gun, in mm."""
    pts = hand.skin(pose)[::7]
    d = np.array([solid.sd(V(p)) for p in pts])
    inside = d[d < 0]
    return round(float(-d.min() * 1000), 1), round(float((d < -0.003).mean() * 100), 1)


def grip_right(H, solid, grip, trig, rng, pistol):
    up = (grip.to_3x3() @ V((0, 0, 1))).normalized()
    c = grip.translation
    tried = []
    fore = V((-0.30, 0.86, 0.36)).normalized()                      # elbow -> wrist, roughly
    f0 = (FWD - up * FWD.dot(up)).normalized()
    if pistol:
        # one hand: the wrist is right behind the gun, and the palm covers the back of the grip
        fore = V((0.0, 0.93, 0.36)).normalized()
        back = []
        for k in range(-6, 5):
            p = c + up * 0.005 * k
            hit = next((t for t in np.arange(0.06, 0.0, -0.001) if solid.sd(p - f0 * t) < 0), 0.02)
            back.append(p - f0 * hit)
    for yaw in ((-24, -19, -14, -9, -4) if pistol else (15, 27, 39, 50)):
        for lean in (0, 10, 20):
            F = Q(up, math.radians(yaw)) @ f0
            P = (Q(up, math.radians(90)) @ F).normalized()          # palm looks left
            up_f = (Q(P, math.radians(lean)) @ F).normalized()      # let the wrist drop a little
            F = up_f if up_f.z > F.z else (Q(P, math.radians(-lean)) @ F).normalized()
            W = orient(H, F, P)
            for slide in (-0.050, -0.038, -0.026, -0.014, -0.002):
                for high in ((-0.034, -0.026, -0.018, -0.010) if pistol else (-0.024, -0.014, -0.004, 0.006)):
                    Wp, d = press(H, W, c + F * slide + up * high, P, solid)
                    pose = H.fk(Wp, {})
                    kn = pose[f"finger2-1.{H.side}"].translation
                    # the web of the thumb should sit high against the back of the grip
                    web = pose[f"finger1-2.{H.side}"].translation.lerp(kn, 0.35)
                    w = web - c
                    w -= up * w.dot(up)
                    cost = (1 - F.dot(fore)) * (150 if pistol else 40) + (w - (f0 * -0.036 + RIGHT * (0.0 if pistol else 0.006))).length * 1500
                    if pistol:
                        wr = Wp.translation - c
                        cost += abs(wr.x) * 900
                        sk = H.skin(pose, H.palm_v)
                        cost += sum(max(0, np.linalg.norm(sk - np.array(b), axis=1).min() - 0.003) for b in back) / len(back) * 4000
                        # the web stays under the slide
                        cost += max(0, web.z - trig.z - 0.012) * 3000
                    cost += abs((kn - trig).length - 0.066) * 300 + max(0, (kn - trig).dot(UP) - 0.012) * 1500
                    tried.append((cost, len(tried), Wp, yaw, lean, slide, high))
    tried.sort(key=lambda t: t[:2])
    best = None
    for cost, _, Wp, yaw, lean, slide, high in tried[:24]:
        pose = H.fk(Wp, {})
        rot, wrap = {}, 0.0
        for f in (3, 4, 5):
            r, a = curl(H, f, pose, solid)
            rot.update(r)
            wrap += max(0, 100 - a[0] - a[1]) * 0.6 + max(0, a[0] + a[1] - 170) * 0.15      # neither flat nor a fist
        r, bd = reach_trigger(H, pose, solid, trig, rng)
        rot.update(r)
        r, tc = thumb(H, H.fk(Wp, rot), solid, (FWD * 0.95 - UP * 0.12 - RIGHT * 0.1 if pistol else FWD * 0.75 - UP * 0.25 - RIGHT * 0.5).normalized(), rng,
                      across=(c, -RIGHT), below=trig.z + 0.018 if pistol else None, straight=3.0 if pistol else 1.0)
        rot.update(r)
        total = cost + wrap + (bd * 1000) ** 2 * 0.35 + tc * 0.5
        if best is None or total < best[0]:
            best = (total, Wp, rot, dict(yaw=yaw, lean=lean, slide=slide, high=high, trigger_mm=round(bd * 1000, 1)))
    _, Wp, rot, info = best
    return Wp, rot, info


def grip_fore(H, solid, grip, rng):
    """Support hand cradling a handguard: palm under and to the left, thumb forward.
    The hand points well along the barrel, so the forearm can come up from below without bending the wrist hard."""
    f = (grip.to_3x3() @ V((0, 1, 0))).normalized()
    c = grip.translation
    r = f.cross(UP).normalized()
    u = r.cross(f)
    best = None
    for turn in (52, 60, 68):
        for roll in (6, 14, 22):
            P = (u * math.cos(math.radians(roll)) + r * math.sin(math.radians(roll))).normalized()
            s = f.cross(P).normalized()                             # across the gun, over the palm
            F = (s * math.cos(math.radians(turn)) + f * math.sin(math.radians(turn))).normalized()
            W = orient(H, F, P)
            Wp, d = press(H, W, c - F * 0.004, P, solid)
            pose = H.fk(Wp, {})
            rot, tot = {}, 0
            for k in (2, 3, 4, 5):
                rr, a = curl(H, k, pose, solid)
                rot.update(rr)
                tot += abs(a[0] - 45) * 0.3 + abs(a[1] - 50) * 0.3
            fore = V((0.45, 0.86, 0.25)).normalized()
            cost = tot + (1 - F.dot(fore)) * 70
            if best is None or cost < best[0]:
                best = (cost, Wp, rot, turn, roll)
    _, Wp, rot, turn, roll = best
    r_, _ = thumb(H, H.fk(Wp, rot), solid, (f * 0.95 + u * 0.3).normalized(), rng)
    rot = dict(rot)
    rot.update(r_)
    return Wp, rot, dict(turn=turn, roll=roll)


def grip_wrap(H, solid, c, up, rng, extra, yaw=-28, lift=0.0, slide=0.0, thumb_to=None, squeeze=0.0025, below=None, beside=None, drop=0):
    """Left hand closing round something upright from the left (a magazine, or the other hand).
    drop: degrees the wrist sits below the knuckles, so the hand carries on from the forearm."""
    f0 = (FWD - up * FWD.dot(up)).normalized()
    F = Q(up, math.radians(yaw)) @ f0
    P = (Q(up, math.radians(-90)) @ F).normalized()
    F = max((Q(P, math.radians(k * drop)) @ F for k in (-1, 1)), key=lambda v: v.z).normalized()
    W = orient(H, F, P)
    tr = Solid(solid.trees)
    if extra:
        base_sd = tr.sd
        tr.sd = lambda p: min([base_sd(p)] + [(V(p) - c2).length - r2 for c2, r2 in extra])
    Wp, d = press(H, W, c + up * lift + F * slide, P, tr, squeeze)
    pose = H.fk(Wp, {})
    rot = {}
    bend = {}
    for k in (3, 4, 5, 2):
        rr, bend[k] = curl(H, k, pose, solid, extra=extra)
        if k == 2 and drop and sum(bend[2]) < sum(bend[3]) - 25:       # caught on the trigger guard: lie along the middle finger
            rr, _ = curl(H, k, pose, solid, like=bend[3])
        rot.update(rr)
    r_, _ = thumb(H, H.fk(Wp, rot), solid, thumb_to or (FWD * 0.9 + UP * 0.3).normalized(), rng, extra, below=below, beside=beside,
                  straight=5.0 if drop else 1.0)
    rot.update(r_)
    return Wp, rot


def pack(W, rot):
    g = G2B.inverted() @ W                       # Blender -> Godot; the bone's own axes stay the same
    return {"wrist": [round(g[i][j], 5) for i in range(3) for j in range(4)],
            "fingers": {n: [round(q.x, 4), round(q.y, 4), round(q.z, 4), round(q.w, 4)] for n, q in rot.items()}}


def solve(path):
    gid = os.path.basename(path).rsplit(".", 1)[0]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    find = lambda n: next((o for o in new if o.name.split(".")[0] == n), None)
    meshes = [o for o in new if o.type == "MESH" and not o.hide_render]
    solid = Solid([closed_skin(meshes)])
    rng = random.Random(7)
    R, L = Hand("R"), Hand("L")
    pistol = gid in PISTOLS
    gr, gl, tr = (find(n).matrix_world.copy() for n in ("Grip_R", "Grip_L", "Trigger"))
    up = (gr.to_3x3() @ V((0, 0, 1))).normalized()
    out = {}
    Wr, rr, info = grip_right(R, solid, gr, tr.translation, rng, pistol)
    pr = R.fk(Wr, rr)
    out["R"] = pack(Wr, rr)
    if pistol:
        ex = capsules(R, pr)
        rp = [(V(p), 0.002) for p in R.skin(pr, R.palm_v[::40])]
        Wl, rl = grip_wrap(L, solid, gr.translation, up, rng, ex + rp, yaw=-40, lift=-0.050, slide=0.004, drop=34,
                           thumb_to=FWD, below=tr.translation.z + 0.020, beside=(gr.translation - RIGHT * 0.012, RIGHT))
        li = {}
    else:
        Wl, rl, li = grip_fore(L, solid, gl, rng)
    pl = L.fk(Wl, rl)
    out["L"] = pack(Wl, rl)
    print("GRIP", gid, "R", info, "depth", check(R, pr, solid), "| L", li, "depth", check(L, pl, solid))
    mag = find("Mag")
    pm = None
    if mag:
        ms = [o for o in [mag] + list(mag.children_recursive) if o.type == "MESH"]
        pts = [o.matrix_world @ V(b) for o in ms for b in o.bound_box]
        lo = V([min(p[i] for p in pts) for i in range(3)]); hi = V([max(p[i] for p in pts) for i in range(3)])
        c = (lo + hi) / 2
        if not pistol:
            c.z = lo.z + min(0.07, (hi.z - lo.z) * 0.45)
        else:
            c.z = lo.z - 0.01
        Wm, rm = grip_wrap(L, Solid([closed_skin(ms)]), c, UP, rng, [], yaw=-30)
        out["L_mag"] = pack(Wm, rm)
        out["mag_len"] = round(hi.z - lo.z, 4)
        pm = L.fk(Wm, rm)
    if PREVIEW:
        render(gid, new, [(R, pr), (L, pl)])
        if pm:
            render(gid + "_mag", new, [(L, pm)])
    for o in new:
        bpy.data.objects.remove(o)
    return gid, out


def solve_knife(path):
    """Right fist round the knife handle, in the space of the game's knife node."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    place = M.Translation((0, -0.04, 0)) @ M.Rotation(math.pi, 4, "Z") @ M.Scale(0.38, 4)      # same as player.gd
    for o in new:
        if o.parent is None:
            o.matrix_world = place @ o.matrix_world
    bpy.context.view_layer.update()
    solid = Solid([closed_skin([o for o in new if o.type == "MESH"], 0.0015)])
    H, rng = Hand("R"), random.Random(3)
    P = (-RIGHT + UP * 0.15).normalized()
    F = Q(P, 0) @ (FWD * math.cos(math.radians(52)) - UP * math.sin(math.radians(52)))
    W = orient(H, F, P)
    c = V((0, -0.048, 0))
    Wp, _ = press(H, W, c, P, solid, 0.002)
    pose, rot = H.fk(Wp, {}), {}
    for f in (2, 3, 4, 5):
        r, _ = curl(H, f, pose, solid)
        rot.update(r)
    r, _ = thumb(H, H.fk(Wp, rot), solid, (FWD * 0.9 - RIGHT * 0.3).normalized(), rng)
    rot.update(r)
    print("GRIP knife depth", check(H, H.fk(Wp, rot), solid))
    if PREVIEW:
        render("knife", new, [(H, H.fk(Wp, rot))])
    for o in new:
        bpy.data.objects.remove(o)
    return {"R": pack(Wp, rot)}


def render(tag, gun, hands):
    s = bpy.context.scene
    s.render.engine = "CYCLES"; s.cycles.samples = 12; s.cycles.use_denoising = True; s.cycles.device = "CPU"
    s.render.resolution_x, s.render.resolution_y = 640, 480
    if "PV" not in bpy.data.objects:
        s.world = bpy.data.worlds.new("w"); s.world.use_nodes = True
        s.world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.58, 0.62, 1)
        l = bpy.data.objects.new("PVL", bpy.data.lights.new("l", "SUN")); l.data.energy = 3; l.rotation_euler = (0.6, 0.3, 0.4)
        c = bpy.data.objects.new("PV", bpy.data.cameras.new("PV")); s.camera = c
        s.collection.objects.link(l); s.collection.objects.link(c)
    c = bpy.data.objects["PV"]; s.render.threads_mode = "FIXED"; s.render.threads = 2; c.data.clip_start = 0.01
    for n in ("Sleeves", "Gloves"):
        bpy.data.objects[n].hide_render = True
    tmp = []
    for H, pose in hands:
        pts = H.skin(pose)
        mp = {v: i for i, v in enumerate(H.idx)}
        fs = [p for p in glove.data.polygons if all(v in mp for v in p.vertices)]
        me = bpy.data.meshes.new("h"); me.from_pydata([tuple(p) for p in pts], [], [[mp[v] for v in p.vertices] for p in fs])
        uv = me.uv_layers.new(name="UV"); src = glove.data.uv_layers[0].data; k = 0
        for p in fs:
            for li in p.loop_indices:
                uv.data[k].uv = src[li].uv; k += 1
        me.materials.append(glove.data.materials[0])
        for p in me.polygons:
            p.use_smooth = True
        o = bpy.data.objects.new("h", me); s.collection.objects.link(o); tmp.append(o)
    from PIL import Image
    mid = sum((V(p[H.root].translation) for H, p in hands), V()) / len(hands)
    ims = []
    for d in ((-0.5, -0.45, 0.35), (0.62, 0.1, 0.12), (-0.62, 0.12, 0.05), (0.05, 0.3, -0.6)):
        c.location = mid + V(d); c.data.lens = 40
        c.rotation_euler = (-V(d)).to_track_quat("-Z", "Y").to_euler()
        s.render.filepath = f"{OUT}/g_{tag}.png"; bpy.ops.render.render(write_still=True)
        ims.append(Image.open(s.render.filepath).convert("RGB"))
    sheet = Image.new("RGB", (1280, 960))
    for i, im in enumerate(ims):
        sheet.paste(im, ((i % 2) * 640, (i // 2) * 480))
    sheet.save(f"{OUT}/grip_{tag}.png")
    for o in tmp:
        bpy.data.objects.remove(o)


data = json.load(open(DEST)) if os.path.exists(DEST) else {}
for f in sorted(os.listdir(GUNS)):
    if f.endswith((".glb", ".gltf")) and (not ONLY or f.rsplit(".", 1)[0] in ONLY):
        k, v = solve(os.path.join(GUNS, f))
        data[k] = v
if not ONLY or "knife" in ONLY:
    data["knife"] = solve_knife(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../assets/melee/Knife.gltf"))
json.dump(data, open(DEST, "w"), indent=0, sort_keys=True)
print("WROTE", DEST, sorted(data))
