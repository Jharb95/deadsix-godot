"""
Builds the PLO soldier: full woodland camouflage suit, black knitted ski mask, plain red
headband and armbands, black gloves and boots, chest rig with rifle magazines.

  MH_DATA=<makehuman/data> python3 build_plo.py <out_dir> [--nobake | --from-raw] [--preview]

Same body and skeleton as build_soldier.py, so every pose, grip and hitbox fits without
changes. What is different is how the clothes are made: they are cut into panels like the
real thing (the camouflage jumps at every seam), simulated as cloth at four times the
detail, and the fine folds are baked from that onto a lighter copy for the game.
No writing, flags or badges on purpose.

Saves <out>/plo_raw.blend (used for the first-person arms) and <out>/plo.blend.
"""
import math, os, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_soldier as bs
import bpy, bmesh
from mathutils import Vector as V, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.noise import noise as pnoise
bz, OUT, ARGS = bs.bz, bs.OUT, bs.ARGS
RED = (0.50, 0.055, 0.050)


# ------------------------------------------------------------------ cloth
def tube_down(ob, z0, z1, rings, flare):
    """Make the jacket longer: carry its open bottom edge down to z1, over the hips."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    edges = [e for e in bm.edges if e.is_boundary and all(v.co.z < z0 + 0.05 and abs(v.co.x) < 0.3 for v in e.verts)]
    start = {v for e in edges for v in e.verts}
    mid = sum((v.co for v in start), V()) / len(start)
    for k in range(1, rings + 1):
        r = bmesh.ops.extrude_edge_only(bm, edges=edges)
        for v in (g for g in r["geom"] if isinstance(g, bmesh.types.BMVert)):
            out = V((v.co.x - mid.x, v.co.y - mid.y, 0)).normalized()
            v.co += out * flare / rings
            v.co.z += (z1 - z0) / rings
        edges = [g for g in r["geom"] if isinstance(g, bmesh.types.BMEdge)]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(ob.data)
    bm.free()


def seam(ob, coords):
    """Store the cutting pattern on the cloth: metres along the panel (x, y) and metres to the nearest seam (z).
    coords(face centre) -> function(point) -> (x, y, seam)."""
    a = ob.data.attributes.new("panel", "FLOAT_VECTOR", "CORNER")
    for p in ob.data.polygons:
        f = coords(p.center)
        for li in p.loop_indices:
            a.data[li].vector = f(ob.data.vertices[ob.data.loops[li].vertex_index].co)


def around(p, c, axis, front, near=None):
    """Angle of p round an axis, unwrapped to stay close to `near`."""
    side = axis.cross(front)
    d = p - c
    a = math.atan2(d.dot(side), d.dot(front))
    if near is not None:
        while a - near > math.pi:
            a -= math.tau
        while a - near < -math.pi:
            a += math.tau
    return a


def jacket_panels(rig):
    B = rig.data.bones
    arm = {}
    for s in "LR":
        a, b = B[f"upperarm01.{s}"].head_local.copy(), B[f"lowerarm01.{s}"].head_local.copy()
        e = B[f"lowerarm02.{s}"].tail_local.copy()
        arm[s] = (a, b, e)

    def coords(c):
        s = "L" if c.x > 0 else "R"
        sx = 1 if c.x > 0 else -1
        a, b, e = arm[s]
        d = (b - a).normalized()
        edge = (c - a).dot(d) - 0.022                    # the armhole seam runs round the shoulder joint
        if abs(c.x) > 0.17 and edge > 0:
            def f(p, near=[None]):
                low = (p - b).dot((e - b).normalized())
                ax = (e - b).normalized() if low > 0 else d
                o = b if low > 0 else a
                t = (b - a).length + low if low > 0 else (p - a).dot(d)
                fr = V((0, 0, 1)) - ax * ax.z
                fr.normalize()
                cc = (c - b).dot((e - b).normalized())
                ca = around(c, b if cc > 0 else a, (e - b).normalized() if cc > 0 else d,
                            (V((0, 0, 1)) - ((e - b).normalized() if cc > 0 else d) * ((e - b).normalized() if cc > 0 else d).z).normalized())
                an = around(p, o, ax, fr, ca)
                return V((0.35 * sx + an * 0.068, 0.9 - t, min(abs(math.pi - abs(an)) * 0.068, abs((p - a).dot(d) - 0.022))))
            return f
        front = c.y < -0.01 - 0.02 * (c.z > 1.45)

        def g(p):
            x = 0.26 * math.atan2(p.x, 0.10 - p.y if front else p.y + 0.12)       # measured from far behind, so it stays flat
            z = p.z + (p.y + 0.12 if front else 0.075 - p.y) * max(0.0, min(1.0, (p.z - 1.38) / 0.08))   # and on over the shoulder
            sd = min(abs(p.y + 0.01), 0.2)
            d2 = abs((p - a).dot(d) - 0.022) if abs(p.x) > 0.14 else 0.2
            fly = abs(p.x - 0.022) if front else 0.2
            yoke = 0.2 if front else abs(p.z - 1.40)
            if front:                                      # the two front halves are separate pieces of cloth
                return V((0.1 + x + (0.47 if c.x > 0.022 else 0.0), z, min(sd, d2, fly)))
            return V((0.85 + x, z + (0.31 if c.z > 1.40 else 0.0), min(sd, d2, yoke)))
        return g
    return coords


def pants_panels(rig):
    B = rig.data.bones
    leg = {s: (B[f"upperleg02.{s}"].head_local.copy(), B[f"lowerleg02.{s}"].tail_local.copy()) for s in "LR"}

    def coords(c):
        s = "L" if c.x > 0 else "R"
        a, b = leg[s]
        sx = 1 if s == "L" else -1
        mid = lambda z: a.lerp(b, max(0.0, min(1.0, (a.z - z) / (a.z - b.z))))
        front = c.y < mid(c.z).y

        def f(p):
            m = mid(p.z)
            q = p - m
            an = math.atan2(q.x * sx, -q.y if front else q.y)
            return V((0.23 * sx + (0.62 if front else 0.0) + an * 0.085 * sx, p.z + (0.2 if front else 0.75) + 0.11 * sx,
                      min(abs(q.y), abs(p.x) if p.z > 0.82 else 0.2, abs(p.z - 0.475) if front else 0.2, abs(p.z - 0.60) if front else 0.2)))
        return f
    return coords


def flat_panel(ob, at):
    """Small pieces (pockets, flaps, collar): each is its own cut of cloth."""
    cs = [v.co for v in ob.data.vertices]
    c = sum(cs, V()) / len(cs)
    n = sum((p.normal * p.area for p in ob.data.polygons if (p.center - c).dot(p.normal) > 0 and p.normal.dot(V((c.x, c.y, 0))) > 0), V())
    n = n.normalized() if n.length > 0 else V((0, -1, 0))
    x = n.cross(V((0, 0, 1))).normalized()
    lo, hi = min(v.dot(x) for v in cs), max(v.dot(x) for v in cs)
    zl, zh = min(v.z for v in cs), max(v.z for v in cs)
    seam(ob, lambda _: lambda p: V((at[0] + p.dot(x), at[1] + p.z, min(p.dot(x) - lo, hi - p.dot(x), p.z - zl, zh - p.z) + 0.002)))


def ribbon(P, N, gap, thick, close):
    """Thin cloth strip from a grid of points P[i][j] with normals N[i][j]."""
    bm = bmesh.new()
    I, J = len(P), len(P[0])
    top = [[bm.verts.new(P[i][j] + N[i][j] * (gap + (thick if 0 < j < J - 1 else thick * 0.55))) for j in range(J)] for i in range(I)]
    bot = [[bm.verts.new(P[i][j] + N[i][j] * gap) for j in range(J)] for i in range(I)]
    for i in range(I if close else I - 1):
        k = (i + 1) % I
        for j in range(J - 1):
            bm.faces.new((top[i][j], top[k][j], top[k][j + 1], top[i][j + 1]))
            bm.faces.new((bot[i][j], bot[i][j + 1], bot[k][j + 1], bot[k][j]))
        bm.faces.new((top[i][0], bot[i][0], bot[k][0], top[k][0]))
        bm.faces.new((top[i][-1], top[k][-1], bot[k][-1], bot[i][-1]))
    if not close:
        for i in (0, I - 1):
            for j in range(J - 1):
                bm.faces.new((top[i][j], top[i][j + 1], bot[i][j + 1], bot[i][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def wrap(tree, c, axis, front, width, n=72, m=8, tilt=0.0, rumple=0.0018, seed=0.0, far=0.3, puff=0.0):
    """A strip of cloth tied round something: follows the surface, but bridges its hollows, with small creases along it."""
    axis = axis.normalized()
    front = (front - axis * front.dot(axis)).normalized()
    side = axis.cross(front)
    P, N = [], []
    for i in range(n):
        a = math.tau * i / n
        d = front * math.cos(a) + side * math.sin(a)
        row, nr = [], []
        for j in range(m + 1):
            h = (j / m - 0.5) * width * (1 + 0.10 * pnoise(V((math.cos(a) * 2, math.sin(a) * 2, seed + 9)))) + math.cos(a) * tilt
            o = c + axis * h
            hit, *_ = tree.ray_cast(o + d * far, -d, far)
            row.append(((hit - o).dot(d) if hit is not None else 0.05, o))
            nr.append(d)
        P.append(row)
        N.append(nr)
    r = [[P[i][j][0] for j in range(m + 1)] for i in range(n)]
    for _ in range(10):                                    # pulled tight: only ever moves outward
        r = [[max(r[i][j], (r[i - 1][j] + r[(i + 1) % n][j]) / 2 * 0.6 + sum(r[i][max(0, min(m, j + q))] for q in (-1, 0, 1)) / 3 * 0.4)
              for j in range(m + 1)] for i in range(n)]
    pts = []
    for i in range(n):
        a = math.tau * i / n
        row = []
        for j in range(m + 1):
            v = j / m
            crease = pnoise(V((math.cos(a) * 1.6, math.sin(a) * 1.6, v * 5.5 + seed))) + 0.6 * pnoise(V((math.cos(a) * 4, math.sin(a) * 4, v * 9 + seed)))
            row.append(P[i][j][1] + N[i][j] * (r[i][j] + rumple * (1 + crease) + puff * math.sin(v * math.pi)))
        pts.append(row)
    return pts, N


def tail(start, way, length, width, face, seed, n=14, m=4):
    """A loose end of the knotted headband: hangs, twists a little and frays at the tip."""
    P, N = [], []
    p = V(start)
    d = V(way).normalized()
    for i in range(n + 1):
        t = i / n
        d = (d + V((0.10 * pnoise(V((t * 3, seed, 0))), 0.02 * pnoise(V((t * 4, seed, 5))), -0.16))).normalized()
        if i:
            p = p + d * length / n
        w = (V(face).cross(d)).normalized()
        w = Matrix.Rotation(0.55 * math.sin(t * 2.2 + seed), 3, d) @ w
        nn = w.cross(d).normalized()
        ww = width * (0.42 + 0.58 * min(1, t * 3))
        P.append([p + w * ww * (j / m - 0.5) + nn * 0.004 * math.sin(j / m * math.pi * 2 + t * 5 + seed) for j in range(m + 1)])
        N.append([nn] * (m + 1))
    return ribbon(P, N, 0.0, 0.0012, False)


# ------------------------------------------------------------------ what he wears
def ski_mask(body, dom, eye):
    """Knitted balaclava with one wide opening for the eyes. Covers the nose, tucks into the collar."""
    m = bs.region(body, lambda i, c: dom[i].startswith(("neck", "head", "spine01", "jaw", "clavicle")) and c.z > 1.42, "Mask",
                  [(V((0, 0, 1.500)), V((0, 0.40, -1)).normalized(), lambda c: True)], 1, 0.0032, 10)      # higher at the back, where the jacket covers it
    bs.push_outside(m, body, 0.0028)
    bm = bmesh.new()
    bm.from_mesh(m.data)
    # the wool is pulled straight across hollows (nose sides, mouth, ears) instead of sinking into them
    ear = lambda c: max(0.0, 1 - (V((abs(c.x) - 0.082, c.y + 0.035, c.z - eye.z + 0.012)).length / 0.052) ** 2)
    lips = lambda c: max(0.0, 1 - (V((c.x, c.y + 0.15, c.z - eye.z + 0.072)).length / 0.045) ** 2)
    for it in range(90):
        bm.normal_update()
        mv = {}
        for v in bm.verts:
            if v.is_boundary or (it > 34 and ear(v.co) + lips(v.co) < 0.05):
                continue
            q = sum((e.other_vert(v).co for e in v.link_edges), V()) / len(v.link_edges) - v.co
            s = q.dot(v.normal)
            mv[v] = q * 0.5 if s > 0 else (q - v.normal * s * (1 - 0.75 * min(1, ear(v.co) * 1.5 + lips(v.co)))) * 0.5
        for v, q in mv.items():
            v.co += q
    # cut the eye opening: an oval, straighter at the top where the headband sits
    def hole(c):
        x = abs(c.x) / 0.056
        z = c.z - eye.z
        top, bot = 0.0235 * (1 - 0.32 * x * x), -0.0165 * (1 - 0.45 * x * x) + 0.004 * max(0, 1 - abs(c.x) / 0.016)
        return c.y < -0.06 and x < 1 and bot * (1 - x ** 6) < z < top * (1 - x ** 6)
    bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.verts[0].co.y < -0.06 and abs(e.verts[0].co.z - eye.z) < 0.05 and abs(e.verts[0].co.x) < 0.08],
                              cuts=1, use_grid_fill=True)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if hole(f.calc_center_median())], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    # put the cut edge exactly on the curve, then iron it
    rim = [v for v in bm.verts if v.is_boundary and v.co.z > 1.55]
    nb = {v: [e.other_vert(v) for e in v.link_edges if e.is_boundary] for v in rim}
    for v in rim:
        x, z = v.co.x, v.co.z - eye.z - 0.0035
        for k in range(120):                               # walk outwards from the middle to the line
            q = (k + 1) / 60
            if not hole(V((x * q, -0.12, eye.z + 0.0035 + z * q))):
                break
        v.co.x, v.co.z = x * q, eye.z + 0.0035 + z * q
    for _ in range(16):
        new = {v: v.co.lerp((nb[v][0].co + nb[v][1].co) / 2, 0.5) for v in rim if len(nb[v]) == 2}
        for v, q in new.items():
            v.co = q
    near = set(rim)
    for _ in range(3):
        near |= {e.other_vert(v) for v in near for e in v.link_edges}
    bs.smooth_bm(bm, [v for v in near if not v.is_boundary], 8)
    bm.to_mesh(m.data)
    bm.free()
    face = bs.bvh_of(body, lambda c: abs(c.x) < 0.070 and c.y < 0.0)      # the ears underneath are squashed, so they don't count
    for v in m.data.vertices:
        hit, n, _, _ = face.find_nearest(v.co)
        if hit is not None and abs(v.co.x) < 0.068 and v.co.y < -0.02 and (v.co - hit).dot(n) < 0.0022:
            v.co += n * (0.0022 - (v.co - hit).dot(n))
    bs.hem(m, 0.007, 0.0026, 0.0014)
    # loose wrinkles round the neck, where the wool bunches up
    m.data.update()
    for v in m.data.vertices:
        k = max(0.0, min(1.0, (1.575 - v.co.z) / 0.05))
        if k:
            v.co += v.normal * k * 0.0035 * (1 + math.sin(v.co.z * 330 + 2.4 * pnoise(v.co * 14) + v.co.x * 14))
    return m


def collar(jacket, straps):
    """The folded collar: stands up round the neck, then turns over, open at the front."""
    rim = [jacket.data.vertices[i].co.copy() for e in edge_loops(jacket) for i in e if jacket.data.vertices[i].co.z > 1.44 and abs(jacket.data.vertices[i].co.x) < 0.14]
    c = sum(rim, V()) / len(rim)
    ring = {}
    for p in rim:
        ring.setdefault(round(math.degrees(math.atan2(p.x - c.x, -(p.y - c.y))) / 10), []).append(p)

    def base(a):
        k = a / 10
        ks = sorted(ring, key=lambda q: min(abs(q - k), 36 - abs(q - k)))[:3]
        ps = [sum(ring[q], V()) / len(ring[q]) for q in ks]
        r = sum(math.hypot(p.x - c.x, p.y - c.y) for p in ps) / 3
        return r, sum(p.z for p in ps) / 3
    P = []
    n = 60
    for i in range(n + 1):
        a = 14 + (346 - 14) * i / n
        ar = math.radians(a)
        d = V((math.sin(ar), -math.cos(ar), 0))
        r, z = base(a if a < 180 else a - 360)
        f = max(0.0, math.cos(ar))                         # 1 at the front, 0 at the sides
        up = 0.030 + 0.008 * (1 - f)
        lean = 0.016 + 0.006 * (1 - f)                    # it leans in to the neck
        prof = [(-0.002, -0.008), (-lean * 0.6, up * 0.5), (-lean, up * 0.92), (0.004 - lean, up + 0.003), (0.009 - lean, up - 0.002),
                (0.013 - lean * 0.6, up * 0.60), (0.017 - lean * 0.2, up * 0.22), (0.021 + 0.012 * f * f, -0.004 - 0.022 * f * f)]
        w = 0.0022 * pnoise(V((math.cos(ar) * 3, math.sin(ar) * 3, 4)))
        P.append([V((c.x, c.y, z)) + d * (r + q + w * j) + V((0, 0, h)) for j, (q, h) in enumerate(prof)])
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in row] for row in P]
    for i in range(n):
        for j in range(len(vs[0]) - 1):
            bm.faces.new((vs[i][j], vs[i][j + 1], vs[i + 1][j + 1], vs[i + 1][j]))
    ob = bs.new_obj("Collar", bm)
    trees = [bs.bvh_of(o) for o in [jacket] + straps]
    lift = []
    for v in ob.data.vertices:                             # the turned-over part rests on the shoulders and the straps
        j = v.index % len(P[0])
        hits = [t.ray_cast(v.co + V((0, 0, 0.12)), V((0, 0, -1)), 0.2)[0] for t in trees] if j > 2 else []
        lift.append(max([0.0] + [h.z + 0.0045 - v.co.z for h in hits if h is not None]))
    J = len(P[0])
    for _ in range(5):                                     # spread the lift, so it drapes instead of kinking
        lift = [max(q, 0.25 * (lift[max(k - J, 0)] + lift[min(k + J, len(lift) - 1)] + lift[k - 1 if k % J else k] + lift[k + 1 if k % J < J - 1 else k]) * (k % J > 2))
                for k, q in enumerate(lift)]
    for v, q in zip(ob.data.vertices, lift):
        v.co.z += q
    bs.apply_mod(ob, "SOLIDIFY", thickness=0.0022, offset=1.0)
    bs.apply_mod(ob, "SUBSURF", levels=1, render_levels=1)
    for p in ob.data.polygons:
        p.use_smooth = True
    return ob


def edge_loops(ob):
    count = {}
    for p in ob.data.polygons:
        for k in p.edge_keys:
            count[k] = count.get(k, 0) + 1
    return [k for k, n in count.items() if n == 1]


def pocket(tree, S, name, at, size=(1, 1), flap=True):
    """Patch pocket with a flap: puffy at the bottom, flat at the stitched edge."""
    G = bs.GEAR
    o = G.add(name, bs.slab(S, 18, 18, -0.0005, 0.0085, relax=5, edge=0.92), "camo", weights="skin")
    flat_panel(o, at)
    if flap:
        S2 = lambda u, v: S(-0.03 + 1.06 * u, 0.70 + 0.34 * v - 0.05 * (1 - abs(2 * u - 1)) * (1 - v))
        o = G.add(name + "flap", bs.slab(S2, 18, 6, 0.0085, 0.0032, relax=4, edge=0.5), "camo", weights="skin")
        flat_panel(o, (at[0] + 0.3, at[1] + 0.13))


def chest_rig(jacket):
    """Black nylon chest rig: four curved rifle magazines, two small pouches, crossed straps at the back."""
    G = bs.GEAR
    t = bs.bvh_of(jacket, lambda c: abs(c.x) < 0.17 + max(0.0, c.z - 1.36) * 0.6)
    sp = {"spine02": 0.45, "spine01": 0.25, "spine03": 0.30}
    wrap_S = lambda a0, a1, z0, z1: bs.polar(t, V((0, -0.02, 0)), V((0, 0, 1)), V((0, -1, 0)), a0, a1, z0, z1)
    G.add("panel", bs.slab(wrap_S(-68, 68, 1.12, 1.292), 34, 10, 0.004, 0.009, relax=24, edge=0.4), "nylon", weights=sp)
    vt = bs.bvh_of(G.parts[-1])
    P = lambda a, z: bs.polar(vt, V((0, -0.02, 0)), V((0, 0, 1)), V((0, -1, 0)), a, a + 0.01, z, z + 0.001)(0, 0)
    for k, a in enumerate((-40, -13.5, 13.5, 40)):
        p, d = P(a, 1.20)
        j = 0.05 * pnoise(V((k * 3.1, 2, 0)))
        base = bs.frame_at(p, d, V((j, 0, 1)))
        off = lambda x, y, z: base @ Matrix.Translation((x, y, z))
        bm = bs.rbox((0.074, 0.036, 0.142), 0.010, 4, 1.03, sub=5)
        for v in bm.verts:                                 # stuffed cloth, not a box
            k2 = 1 - (abs(v.co.z) / 0.071) ** 2
            v.co.y -= 0.0045 * k2 * (1 if v.co.y < 0 else 0) + 0.0022 * pnoise(v.co * 38 + V((k * 7, 0, 0)))
            v.co.x += 0.0016 * pnoise(v.co * 30 + V((0, k * 5, 3)))
        G.add("pouch", bm, "nylon", M=off(0, -0.0185, -0.006), weights=sp)
        for q in (-0.0105, 0.0105):                        # two curved steel magazines in each
            G.add("mag", curved_mag(), "steel", M=off(0.003 * (k - 1.5), -0.018 + q, 0.070), weights=sp)
        for z in (-0.045, 0.012):
            G.add("band", bs.rbox((0.0765, 0.0395, 0.0055), 0.0024, 2, 1.0, sub=0), "elastic", M=off(0, -0.0195, z), weights=sp)
        G.add("tabx", bs.rbox((0.022, 0.0022, 0.060), 0.0008, 1), "webbing", M=off(0, -0.0425, 0.045), weights=sp)
        G.add("snap", bs.lathe([(0, 0.0022), (0.0045, 0.0018), (0.0062, 0), (0, 0)], 16), "steel",
              M=off(0, -0.0436, 0.026) @ Matrix.Rotation(math.radians(90), 4, "X"), weights=sp)
    for a, w in ((-66, 0.055), (66, 0.062)):
        p, d = P(a, 1.205)
        bm = bs.rbox((w, 0.040, 0.105), 0.012, 4, 0.96, sub=4)
        for v in bm.verts:
            v.co += V((1, 1, 0.4)) * 0.0022 * pnoise(v.co * 34 + V((a, 0, 0)))
        G.add("utility", bm, "nylon", M=bs.frame_at(p + d * 0.019, d, V((0, 0, 1))), weights=sp)
        G.add("uflap", bs.rbox((w + 0.004, 0.044, 0.036), 0.008, 3), "nylon", M=bs.frame_at(p + d * 0.0195 + V((0, 0, 0.040)), d, V((0, 0, 1))), weights=sp)
        G.add("ubuckle", bs.rbox((0.020, 0.006, 0.026), 0.002, 2), "polymer", M=bs.frame_at(p + d * 0.043 + V((0, 0, 0.012)), d, V((0, 0, 1))), weights=sp)
    # straps: over the shoulders, crossed at the back; one round the back
    for s in (1, -1):
        def S(u, v, s=s):
            a = math.radians(-88 + 164 * max(0.0, (u - 0.13) / 0.87))
            x = s * (0.108 - 0.012 * math.cos(a) + (v - 0.5) * 0.044) - s * max(0.0, (a - 0.35)) * 0.085
            c = V((x, -0.02, 1.33 - 0.062 * max(0.0, 1 - u / 0.13)))      # the front end runs down to the rig
            d = V((0, math.sin(a), math.cos(a)))
            hit, *_ = t.ray_cast(c + d * 0.45, -d, 0.45)
            return (hit if hit is not None else c + d * 0.1), d
        G.add("shoulder", bs.slab(S, 44, 4, 0.002, 0.0085, relax=16, edge=0.5), "nylon", weights="skin")
        G.add("shoulderweb", bs.slab(lambda u, v, S=S: S(0.02 + 0.55 * u, 0.24 + 0.52 * v), 26, 2, 0.0106, 0.0018, relax=16), "webbing", weights="skin")
        p, d = S(0.20, 0.5)
        G.add("ladder", bs.rbox((0.036, 0.006, 0.024), 0.002, 2), "polymer", M=bs.frame_at(p + d * 0.0135, d, V((0, 0, 1))), weights="avg")
    G.add("backstrap", bs.slab(wrap_S(66, 294, 1.176, 1.214), 60, 3, 0.002, 0.0035, relax=20), "webbing", weights={"spine03": 0.55, "spine02": 0.45})
    p, d = wrap_S(178, 180, 1.19, 1.2)(0.5, 0.5)
    G.add("backbuckle", bs.rbox((0.066, 0.010, 0.044), 0.004, 3), "polymer", M=bs.frame_at(p + d * 0.010, d, V((0, 0, 1))), weights={"spine03": 0.55, "spine02": 0.45})


def curved_mag():
    """Bottom end of a ribbed, curved rifle magazine, pointing up out of the pouch."""
    bm = bmesh.new()
    prev = None
    n = 10
    for i in range(n + 1):
        t = i / n
        z, y0 = 0.050 * t, 0.0
        x = -0.010 * t * t
        w, d = 0.031, 0.0095
        if i == n:
            w, d = 0.0325, 0.0108
        ring = []
        for k in range(24):
            a = math.tau * k / 24
            cx, cy = math.copysign(abs(math.cos(a)) ** 0.35, math.cos(a)), math.copysign(abs(math.sin(a)) ** 0.35, math.sin(a))
            rib = -0.0014 if k % 4 == 2 and i < n - 1 else 0.0
            ring.append(bm.verts.new((x + cx * w, y0 + cy * (d + rib), z)))
        if prev:
            for k in range(24):
                bm.faces.new((prev[k], prev[(k + 1) % 24], ring[(k + 1) % 24], ring[k]))
        prev = ring
    bm.faces.new(prev)
    return bm


def dress(body, rig):
    B = rig.data.bones
    dom = [bz.dominant_bone(body, v) for v in body.data.vertices]
    eyeL, eyeR, mouth = bz.face_points(body)
    G = bs.GEAR = bs.Gear(body)
    ok2 = ("pelvis", "root", "upperleg", "lowerleg", "spine05", "spine04", "foot")
    # trousers: cut wide and too long, so they pile up on the boots
    fat = lambda c: 0.013 + 0.016 * max(0.0, min(1.0, (0.80 - c.z) / 0.5))
    pants = bs.region(body, lambda i, c: dom[i].startswith(ok2) and c.z > 0.08 and abs(c.x) < 0.33, "Pants",
                      [(V((0, 0, 1.02)), V((0, 0, 1)), lambda c: True), (V((0, 0, 0.185)), V((0, 0, -1)), lambda c: True)], 2, fat, 8)
    bs.drape(pants, body, 50, 0.22, stiff=9.0)
    bs.push_outside(pants, body, 0.005)
    cuts = []
    for s, sx in (("L", 1), ("R", -1)):
        fb = B[f"lowerarm02.{s}"]
        d = (fb.tail_local - fb.head_local).normalized()
        cuts.append((fb.tail_local - d * 0.012, d, lambda c, sx=sx: c.x * sx > 0.4))
    cuts += [(V((0, 0, 0.965)), V((0, 0, -1)), lambda c: abs(c.x) < 0.25 and c.z < 1.1),
             (V((0, -0.02, 1.520)), V((0, -0.35, 1)).normalized(), lambda c: abs(c.x) < 0.12)]
    ok = ("spine", "clavicle", "shoulder", "breast", "upperarm", "lowerarm", "neck", "pelvis", "root", "wrist", "upperleg")
    jacket = bs.region(body, lambda i, c: dom[i].startswith(ok) and c.z > 0.9, "Jacket", cuts, 1, 0.014, 8)
    tube_down(jacket, 0.965, 0.835, 7, 0.022)
    bs.apply_mod(jacket, "SUBSURF", levels=1, render_levels=1)
    pants.modifiers.new("col", "COLLISION")
    pants.collision.thickness_outer = 0.004
    bs.drape(jacket, body, 50, 0.20, stiff=9.0)
    bs.push_outside(jacket, body, 0.004)
    low = bs.bvh_of(pants)
    for v in jacket.data.vertices:
        if v.co.z < 1.0:
            hit, n, _, dist = low.find_nearest(v.co)
            s = (v.co - hit).dot(n)
            if s < 0.005 and dist < 0.06:
                v.co += n * (0.005 - s)
    pants.modifiers.remove(pants.modifiers["col"])
    for ob, k, seed in ((jacket, 1.9, 0.0), (pants, 1.9, 31.0)):
        creases(ob, rig, k, seed)
    for ob in (jacket, pants):
        bs.hem(ob, 0.012, 0.0035, 0.002)
    seam(jacket, jacket_panels(rig))
    seam(pants, pants_panels(rig))
    mask = ski_mask(body, dom, eyeL)
    for ob, m in ((jacket, "camo"), (pants, "camo"), (mask, "wool")):
        bs.weights_from(body, ob)
        ob["mat"] = m
    bs.move_weights(jacket, ("wrist", "metacarpal", "finger"), "lowerarm02")
    spread_weights(jacket, lambda c: max(0.0, 1 - (V((abs(c.x) - 0.215, c.y + 0.01, (c.z - 1.335) * 0.8)).length / 0.15) ** 2), 60)
    skirt_weights(jacket)
    boots = bs.make_boots(body, rig, dom)
    boot_details(boots, rig, G)
    soft = [jacket, pants, mask] + bs.make_gloves(body, rig, dom) + boots
    # button placket, buttons, pockets
    tj = bs.bvh_of(jacket, lambda c: abs(c.x) < 0.2 + max(0.0, c.z - 1.36) * 0.5)
    S = bs.planar(tj, 0.004, 0.040, 0.845, 1.470, -1)
    o = G.add("placket", bs.slab(S, 4, 70, 0.0, 0.0026, relax=4, edge=0.4), "camo", weights="skin")
    flat_panel(o, (0.6, 0.0))
    for a0, z0, z1, w, nm, at in ((0.092, 0.862, 0.985, 0.064, "lowL", (0.2, 0.3)), (-0.092, 0.862, 0.985, 0.064, "lowR", (0.9, 0.7)),
                                  (0.088, 1.295, 1.400, 0.054, "chestL", (0.5, 0.9)), (-0.088, 1.295, 1.400, 0.054, "chestR", (1.2, 0.1))):
        pocket(tj, bs.planar(tj, a0 - w, a0 + w, z0, z1, -1), nm, at)
    for s, sx in (("L", 1), ("R", -1)):
        t = bs.bvh_of(pants, lambda c: c.x * sx > 0.004)
        a, b = B[f"upperleg01.{s}"].head_local, B[f"upperleg02.{s}"].tail_local
        ax = (a - b).normalized()
        S = bs.polar(t, b.lerp(a, 0.42), ax, V((sx, 0.05, 0)), -46, 46, -0.105, 0.085, 0.3)
        pocket(t, S, "cargo" + s, (0.33 * sx, 0.4 + 0.2 * sx))
    armbands(jacket, rig, G, "red")
    chest_rig(jacket)
    col = collar(jacket, [o for o in G.parts if o.name.startswith("shoulder")])
    flat_collar(col)
    col["mat"] = "camo"
    bs.rigid_weights(col, {"spine01": 0.8, "neck01": 0.2})
    soft.append(col)
    headband(mask, eyeL, G)
    skull(body, dom, eyeL)
    eyes = eyeballs(body)
    scowl(body, eyes)
    HAIR.append(brows_and_lashes(body, eyes))
    bs.apply_mod(body, "DECIMATE", ratio=0.2)
    return dict(soft=soft, gear=G.parts, eye=eyeL.copy(), mouth=mouth)


def boot_details(boots, rig, G):
    """Toe cap, heel piece, lace panels with eyelets and a padded top: separate layers of leather on the plain boot."""
    for ob, s, sx in ((boots[0], "L", 1), (boots[1], "R", -1)):
        t = bs.bvh_of(ob)
        f = rig.data.bones[f"foot.{s}"].head_local
        toe = min(v.co.y for v in ob.data.vertices)
        cx = sum(v.co.x for v in ob.data.vertices if v.co.y < toe + 0.05) / max(1, sum(1 for v in ob.data.vertices if v.co.y < toe + 0.05))

        def cap(u, v):                                     # over the toes, from one side of the sole to the other
            a = math.radians(-84 + 168 * u)
            y = toe + 0.004 + (0.070 - 0.012 * math.cos(a) ** 2) * v
            c = V((cx + (f.x - cx) * v * 0.3, y + 0.02 * (1 - v), 0.018))
            d = V((math.sin(a), -0.55 * (1 - v), math.cos(a))).normalized()
            hit, *_ = t.ray_cast(c + d * 0.2, -d, 0.2)
            return (hit if hit is not None else c + d * 0.02), d
        G.add("toecap", bs.slab(cap, 26, 12, -0.0004, 0.0022, relax=5, edge=0.3), "boot", weights="skin")
        S = bs.polar(t, V((f.x, -0.012, 0)), V((0, 0, 1)), V((0, 1, 0)), -72, 72, 0.026, 0.098, 0.25)
        G.add("heel", bs.slab(lambda u, v: S(u, v * (0.62 + 0.38 * math.sin(u * math.pi))), 24, 10, -0.0004, 0.0021, relax=4, edge=0.3), "boot", weights="skin")
        for q in (1, -1):
            S = bs.polar(t, V((f.x, -0.020, 0)), V((0, 0, 1)), V((0, -1, 0)), q * 19, q * 62, 0.078, 0.200, 0.25)
            G.add("lacepanel", bs.slab(S, 10, 18, -0.0003, 0.0020, relax=3, edge=0.3), "boot", weights="skin")
            for k in range(6):
                p, d = S(0.13, 0.08 + k * 0.165)
                M = Matrix.Translation(p + d * 0.0018) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
                G.add("eyelet", bs.lathe([(0.0022, 0.0), (0.0024, 0.0012), (0.0036, 0.0012), (0.0044, 0.0)], 12), "steel", M=M, weights="skin")
        S = bs.polar(t, V((f.x, -0.020, 0)), V((0, 0, 1)), V((0, -1, 0)), 0, 360, 0.182, 0.203, 0.25)
        G.add("boottop", bs.slab(S, 44, 4, 0.0, 0.0052, close_u=True, relax=5, edge=0.6), "boot", weights="skin")


def flat_collar(ob):
    seam(ob, lambda c: lambda p: V((1.05 + math.atan2(p.x, p.y + 0.02 if abs(p.y + 0.02) > 1e-5 else 1e-5) * 0.09, p.z + 0.4, 0.2)))


def spread_weights(ob, where, times):
    """Even out how the cloth follows the bones around a point (the armpit), so it stretches softly over a hand's width
    instead of in a few long strings when the arm comes up. where(point): 0 to 1."""
    import numpy as np
    from scipy.sparse import coo_matrix
    n = len(ob.data.vertices)
    W = np.zeros((n, len(ob.vertex_groups)), np.float32)
    for v in ob.data.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    e = np.array([tuple(x.vertices) for x in ob.data.edges])
    A = coo_matrix((np.ones(len(e) * 2, np.float32), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (n, n)).tocsr()
    deg = np.maximum(np.asarray(A.sum(1)), 1)
    k = np.array([where(v.co) for v in ob.data.vertices], np.float32)[:, None] * 0.8
    for _ in range(times):
        W += (A @ W / deg - W) * k
    for i in np.nonzero(k[:, 0] > 0)[0]:
        w = W[i]
        w[np.argsort(w)[:-4]] = 0                          # the game uses four bones a point
        w /= w.sum()
        for g in range(len(w)):
            if w[g] > 0.004:
                ob.vertex_groups[g].add([int(i)], float(w[g]), "REPLACE")
            else:
                ob.vertex_groups[g].remove([int(i)])


def skirt_weights(jacket):
    """Below the waist the jacket follows the hips first and the thighs only half, so the legs don't drag it apart."""
    names = {g.index: g.name for g in jacket.vertex_groups}
    for v in jacket.data.vertices:
        if v.co.z > 0.97 or abs(v.co.x) > 0.3:
            continue
        k = 0.45 + 0.35 * max(0.0, 1 - abs(v.co.x) / 0.05)         # the middle hangs from the belt
        for g in [(g.group, g.weight) for g in v.groups]:
            if names[g[0]].startswith("upperleg"):
                jacket.vertex_groups[g[0]].add([v.index], g[1] * (1 - k), "REPLACE")
                (jacket.vertex_groups.get("spine05") or jacket.vertex_groups.new(name="spine05")).add([v.index], g[1] * k, "ADD")


def creases(ob, rig, amount, seed):
    """Sharp folds where cloth gets squeezed: inside of the elbow, armpit, crotch, behind the knee, above the boot."""
    B = rig.data.bones
    spots = []
    for s in "LR":
        e = B[f"lowerarm01.{s}"].head_local
        d = (B[f"lowerarm02.{s}"].tail_local - B[f"upperarm01.{s}"].head_local).normalized()
        spots += [(e, d, 0.085, 0.0060), (B[f"lowerarm02.{s}"].tail_local, d, 0.075, 0.0050), (B[f"upperarm02.{s}"].head_local, d, 0.07, 0.0045)]
        k = B[f"lowerleg01.{s}"].head_local
        dn = V((0.05 if s == "L" else -0.05, 0, -1)).normalized()
        spots += [(k, dn, 0.12, 0.0075), (V((k.x * 1.2, -0.02, 0.215)), dn, 0.085, 0.0130), (V((k.x * 0.5, -0.02, 0.83)), dn, 0.08, 0.0060)]
    ob.data.update()
    ns = [v.normal.copy() for v in ob.data.vertices]
    for v, n in zip(ob.data.vertices, ns):
        h = 0.0
        for c, d, r, a in spots:
            q = v.co - c
            t = q.dot(d)
            w = math.exp(-(t / r) ** 2 * 1.6) * max(0.0, 1 - ((q - d * t).length / 0.2) ** 2)
            if w < 0.03:
                continue
            x = t * 34 + 1.9 * pnoise(v.co * 9 + V((seed, 0, 0))) + 1.1 * pnoise(v.co * 21 + V((0, seed, 0)))
            f = abs(math.sin(x * math.pi * 0.5))
            h += a * w * (1 - f ** 0.75) * (0.55 + 0.9 * abs(pnoise(v.co * 7 + V((0, 0, seed)))))
        q = v.co                                           # long slanting folds everywhere, wandering and dying out
        x = (q.z * 15 + q.x * (9 if q.x > 0 else -9) + 2.4 * pnoise(q * 5 + V((seed, 3, 0))) + 0.8 * pnoise(q * 12 + V((0, 3, seed))))
        h += 0.0050 * (1 - abs(math.sin(x * math.pi * 0.5)) ** 0.8) * max(0.0, 0.25 + 1.6 * pnoise(q * 4.5 + V((9, seed, 0))))
        v.co += n * h * amount
    ob.data.update()


def armbands(jacket, rig, G, mat):
    for s, sx in (("L", 1), ("R", -1)):
        a, b = rig.data.bones[f"upperarm02.{s}"].head_local, rig.data.bones[f"upperarm02.{s}"].tail_local
        ax = (a - b).normalized()
        t = bs.bvh_of(jacket, lambda c: (c - b).cross(ax).length < 0.105 and -0.12 < (c - b).dot(ax) < 0.24)
        P, N = wrap(t, a.lerp(b, 0.42), ax, V((0, 0, 1)), 0.066, n=64, m=10, tilt=0.004 * sx, rumple=0.0016, seed=3.0 + sx, far=0.2)
        arm_only(G.add("armband" + s, ribbon(P, N, 0.0008, 0.0018, True), mat, weights="skin"), range(64 * 11 * 2), s)


def arm_only(ob, ids, s):
    """The band moves with the arm alone; where it touches the chest it would otherwise be pulled out in strings."""
    names = {g.index: g.name for g in ob.vertex_groups}
    for i in ids:
        v = ob.data.vertices[i]
        away = 0.0
        for g in [(g.group, g.weight) for g in v.groups]:
            if not names[g[0]].startswith(("upperarm", "lowerarm")):
                away += g[1]
                ob.vertex_groups[g[0]].remove([i])
        if away > 0:
            ob.vertex_groups[f"upperarm02.{s}"].add([i], away, "ADD")


def headband(mask, eye, G):
    t = bs.bvh_of(mask)
    head = {"head": 1.0}
    c = V((0, -0.055, eye.z + 0.056))
    ax = V((0, -0.17, 1)).normalized()
    P, N = wrap(t, c, ax, V((0, -1, 0)), 0.041, n=88, m=8, tilt=0.002, rumple=0.0011, seed=8.0)
    G.add("headband", ribbon(P, N, 0.0005, 0.0015, True), "red", weights=head)
    back = P[44][4]
    kn = bmesh.new()
    bmesh.ops.create_uvsphere(kn, u_segments=24, v_segments=16, radius=1)
    for v in kn.verts:
        q = v.co.copy()
        r = 1 + 0.22 * math.sin(q.x * 7 + q.z * 5) + 0.18 * pnoise(q * 2.2)
        v.co = V((q.x * 0.020, q.y * 0.0105, q.z * 0.0165)) * r
    G.add("knot", kn, "red", M=Matrix.Translation(back + V((0, 0.007, 0))), weights=head)
    G.add("tail1", tail(back + V((0.008, 0.010, -0.004)), (0.5, 0.35, -0.6), 0.165, 0.036, (0, 1, 0), 1.0), "red", weights=head)
    G.add("tail2", tail(back + V((-0.008, 0.012, -0.004)), (-0.4, 0.45, -0.7), 0.125, 0.034, (0, 1, 0), 4.0), "red", weights=head)


# ------------------------------------------------------------------ the angry look
# What an angry face really does (Facial Action Coding System 4 + 5 + 7): the brows come down and in,
# the skin between them bunches into two upright lines, the lower lids tighten, and the eyes stare.
def angry(vs):
    d = f"{bz.MH}/targets/expression/units/caucasian"
    for s in ("left", "right"):
        bz.apply_target(vs, f"{d}/eyebrows-{s}-down.target", 1.0)
        bz.apply_target(vs, f"{d}/eyebrows-{s}-extern-up.target", 0.45)
        bz.apply_target(vs, f"{d}/eye-{s}-opened-up.target", 0.28)
        bz.apply_target(vs, f"{d}/nose-{s}-elevation.target", 0.5)
    bz.apply_target(vs, f"{d}/nose-compression.target", 0.5)
    bz.apply_target(vs, f"{d}/mouth-compression.target", 0.6)


BROW = ((-0.0215, 0.0050), (-0.012, 0.0092), (0.000, 0.0148), (0.012, 0.0190), (0.021, 0.0178), (0.027, 0.0135))      # from the nose outwards, seen from the eye


def brow_line(x):
    for (x0, z0), (x1, z1) in zip(BROW, BROW[1:]):
        if x <= x1 or x1 == BROW[-1][0]:
            t = max(-0.1, min(1.1, (x - x0) / (x1 - x0)))
            return z0 + (z1 - z0) * t
    return BROW[-1][1]


def scowl(body, eyes):
    """Finer skin round the eyes, with the brow pushed down over them and bunched up above the nose."""
    bs.activate(body)
    for m in list(body.modifiers):
        body.modifiers.remove(m)
    bs.apply_mod(body, "SUBSURF", levels=2, render_levels=2)
    me = body.data
    skin = {i for p in me.polygons if p.material_index == 0 for i in p.vertices} - {i for p in me.polygons if p.material_index == 1 for i in p.vertices}
    ez, ex = eyes[0].z, eyes[0].x
    bump = lambda q, w: math.exp(-(q / w) ** 2)
    for i in skin:
        c = me.vertices[i].co
        ax, z = abs(c.x), c.z - ez
        sx = 1 if c.x > 0 else -1
        x = ax - ex                                        # outwards from the pupil
        b = z - brow_line(x)
        ridge = bump(b, 0.0065) * max(0.0, min(1.0, (0.030 - x) / 0.012))
        inner = bump(x + 0.017, 0.012)
        c.y -= ridge * (0.0016 + 0.0030 * inner)           # the ridge hangs over the eye
        c.z -= ridge * 0.0012 * inner
        c.y += bump(b + 0.0085, 0.0040) * 0.0016 * bump(x, 0.02)     # and the lid is tucked in under it
        up = max(0.0, 1 - abs(z - 0.013) / 0.017)
        c.y += up * 0.0023 * bump(ax - 0.0062, 0.0029)     # the two lines between the brows
        c.y -= up * 0.0012 * bump(ax - 0.0110, 0.0035) + up * 0.0012 * bump(ax, 0.0032)
        c.y += 0.0014 * bump(z + 0.0010 + ax * 0.10, 0.0014) * bump(ax, 0.011)          # crease across the top of the nose
        c.y -= 0.0010 * bump(z + 0.0125 + 6 * x * x, 0.0026) * bump(x, 0.014)           # tightened lower lid
    me.update()


def strand(bm, p, way, out, length, width, curl):
    """One hair: three thin, tapering pieces."""
    side = way.cross(out).normalized() * width / 2
    prev = None
    for k in range(4):
        t = k / 3
        q = p + way * length * t + out * curl * t * t
        w = side * (1 - 0.85 * t)
        now = (bm.verts.new(q - w), bm.verts.new(q + w))
        if prev:
            bm.faces.new((prev[0], prev[1], now[1], now[0]))
        prev = now


def brows_and_lashes(body, eyes):
    import random
    rnd = random.Random(7)
    me = body.data
    co = [v.co.copy() for v in me.vertices]
    skin = BVHTree.FromPolygons(co, [tuple(p.vertices) for p in me.polygons if p.material_index == 0])
    ball = BVHTree.FromPolygons(co, [tuple(p.vertices) for p in me.polygons if p.material_index == 1])
    front = V((0, 1, 0))
    bm = bmesh.new()
    for e in eyes:
        sx = 1 if e.x > 0 else -1
        for _ in range(520):
            x = rnd.uniform(-0.0215, 0.026)
            thick = 0.0043 * min(1, (x + 0.026) / 0.008) * (1 - 0.62 * max(0, (x - 0.004) / 0.022))
            z = brow_line(x) + rnd.gauss(0, 0.45) * thick
            hit, n, _, _ = skin.ray_cast(V((e.x + sx * x, e.y - 0.1, e.z + z)), front)
            if hit is None:
                continue
            # by the nose the hairs stand up, further out they lie along the brow
            a = math.radians(74 - 78 * max(0, min(1, (x + 0.021) / 0.030)) + rnd.gauss(0, 11) - (z - brow_line(x)) * 5000)
            way = V((sx * math.cos(a), 0, math.sin(a)))
            way = (way - n * way.dot(n) + n * 0.16).normalized()
            strand(bm, hit - n * 0.0002, way, -n * 0.4, rnd.uniform(0.0055, 0.0085), 0.00036, 0.0012)
        for k in range(110):                               # lashes grow from where lid and eyeball meet
            upper = k < 75
            x = rnd.uniform(-0.0125, 0.0145)
            edge = None
            for q in range(60):
                z = (0.013 - q * 0.0004) if upper else (-0.013 + q * 0.0004)
                o = V((e.x + sx * x, e.y - 0.1, e.z + z))
                h1, h2 = skin.ray_cast(o, front)[0], ball.ray_cast(o, front)[0]
                if h2 is not None and (h1 is None or h2.y < h1.y):
                    edge = V((o.x, h2.y - 0.0006, o.z + (0.0003 if upper else -0.0003)))
                    break
            if edge is None:
                continue
            way = V((sx * x * 28 + rnd.gauss(0, 0.12), -1.0, 0.25 if upper else -0.55)).normalized()
            strand(bm, edge, way, V((0, 0, 1 if upper else -0.3)), rnd.uniform(0.0042, 0.0062) if upper else rnd.uniform(0.0025, 0.0035), 0.00026, 0.0026 if upper else 0.0005)
    return bs.new_obj("Hair", bm)


HAIR = []


def eyeballs(body):
    """The middle of each eyeball."""
    out = []
    for sx in (1, -1):
        vs = {i for p in body.data.polygons if p.material_index == 1 and p.center.x * sx > 0 for i in p.vertices}
        cs = [body.data.vertices[i].co for i in vs]
        out.append(V(tuple((min(c[k] for c in cs) + max(c[k] for c in cs)) / 2 for k in range(3))))
    return out


def skull(body, dom, eye):
    """Only the part of the face you can see through the mask stays."""
    bm = bmesh.new()
    bm.from_mesh(body.data)
    out = []
    for f in bm.faces:
        c = f.calc_center_median()
        seen = c.y < -0.05 and abs(c.x) < 0.075 and abs(c.z - eye.z - 0.003) < 0.045 and all(dom[v.index] == "head" for v in f.verts)
        if f.material_index in (2, 3) or (f.material_index == 0 and not seen):
            out.append(f)
    bmesh.ops.delete(bm, geom=out, context="FACES")
    bm.to_mesh(body.data)
    bm.free()


exec(open(os.path.join(HERE, "plo_materials.py")).read())


def main():
    os.makedirs(OUT, exist_ok=True)
    if "--from-raw" in ARGS:                               # only the textures again
        bpy.ops.wm.open_mainfile(filepath=f"{OUT}/plo_raw.blend")
        bake(bpy.data.objects["Zombie"], bpy.data.objects["Armature"])
        bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/plo.blend")
        return
    bz.clear()
    bpy.context.scene.unit_settings.system = "METRIC"
    vs, vts, faces = bz.load_obj()
    bz.shape(vs)
    angry(vs)
    body, remap, scale, zmin = bz.build_mesh(vs, vts, faces)
    rig = bz.build_rig(body, vs, remap, scale, zmin)
    bz.write_masks(body, rig)
    parts = dress(body, rig)
    finish(body, rig, parts)
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/plo.blend")


if __name__ == "__main__":
    main()
