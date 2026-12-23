"""
The zombies' clothes. Each garment starts as the part of the body it covers, is let out a little,
and is then dropped on the body with Blender's cloth simulation, so the folds are real ones.
The rips are cut out of the texture (paint.cloth), which is what makes thin threads possible.
"""
import math
import numpy as np
import bpy, bmesh
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
from scipy import ndimage as ndi
from scipy.spatial import cKDTree
import paint
from paint import F, blend, fbm, lines, noise, step
import remodel_kit as kit


def place(ctx, where):
    bone, p = where
    if bone is None:
        return np.array(p, F) * ctx["spec"]["height"]
    return np.array(ctx["rig"].data.bones[bone].head_local, F) + np.array(p, F)


def make(ctx, want):
    made = []
    ctx["form"] = form = tailors_dummy(ctx)
    pants = garment(ctx, "Pants", [form])
    if want("pants"):
        made.append(pants)
    if want("shirt"):
        made.append(garment(ctx, "Shirt", [form, pants]))
    if not want("pants"):
        bpy.data.objects.remove(pants)
    bpy.data.objects.remove(form)
    # pull the covered skin in a little, so a knee never pokes through
    ob = ctx["ob"]
    for i, amount in ctx.get("covered", {}).items():
        v = ob.data.vertices[i]
        v.co -= V(ctx["no"][i]) * ctx["looks"].get("tuck", 0.009) * amount
    bare(ctx)
    return made


def bare(ctx):
    """Takes away the skin that nobody can see under whole cloth, so it can't poke through when he bends."""
    ob, co, H = ctx["ob"], ctx["co"], ctx["spec"]["height"]
    gone = np.zeros(len(co), bool)
    for pos, safe in ctx["cloth"]:
        if not safe.any() or safe.all():
            continue
        near_edge, near_cloth = cKDTree(pos[~safe]).query(co)[0], cKDTree(pos[safe]).query(co)[0]
        gone |= (near_cloth < 0.05) & (near_edge > np.where(co[:, 2] < 0.42 * H, 0.016, 0.05))
    gone &= np.isin(np.arange(len(co)), list(ctx["covered"]))
    gone &= co[:, 2] < 0.47 * H                                 # only the legs: the shirts have too many holes to look into
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    dead = {f for f in bm.faces if all(gone[v.index] for v in f.verts)}
    seen = set(dead)
    for first in [f for f in bm.faces if gone[[v.index for v in f.verts]].any()]:      # scraps left over in between go too
        if first in seen:
            continue
        scrap, todo = {first}, [first]
        while todo:
            for e in todo.pop().edges:
                for f in e.link_faces:
                    if f not in scrap and f not in dead:
                        scrap.add(f)
                        todo.append(f)
        seen |= scrap
        if len(scrap) < 40:
            dead |= scrap
    print("HIDDEN SKIN", len(dead), "of", len(bm.faces))
    bmesh.ops.delete(bm, geom=list(dead), context="FACES")
    bm.to_mesh(ob.data)
    bm.free()


def tailors_dummy(ctx):
    """A smoothed copy of the body for the clothes to hang on, so they don't cling to every muscle."""
    ob = ctx["ob"].copy()
    ob.data = ctx["ob"].data.copy()
    ob.modifiers.clear()
    bpy.context.scene.collection.objects.link(ob)
    H, co = ctx["spec"]["height"], ctx["co"]
    dom = kit.dominant(ctx["ob"])
    soft = {i for i, p in enumerate(co) if dom[i].startswith(("spine", "breast", "pelvis", "root", "clavicle", "shoulder", "upperleg", "lowerleg", "upperarm")) and p[2] > 0.1 * H}
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    vs = [bm.verts[i] for i in soft]
    for k in range(ctx["looks"]["shirt"].get("dummy", 45)):
        bmesh.ops.smooth_vert(bm, verts=vs, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    for v in vs:                                       # smoothing shrinks it: give the size back
        n = ctx["no"][v.index]
        v.co += v.normal * (0.002 + max(0.0, min(0.02, float(np.dot(co[v.index] - np.array(v.co), n)))) * 0.75)
    bm.to_mesh(ob.data)
    bm.free()
    return ob


def garment(ctx, name, under):
    ob, rig, H, S = ctx["ob"], ctx["rig"], ctx["spec"]["height"], ctx["looks"][name.lower()]
    me = ob.data
    dom = kit.dominant(ob)
    co = ctx["co"]
    crotch = H * 0.475

    def in_shirt(i):
        b, z = dom[i], co[i, 2]
        if z < H * (S["hem"] - 0.03) or b.startswith("upperleg") or z > H * S.get("top", 1):
            return False
        if b.startswith("lowerarm"):
            return False
        return b.startswith(("spine", "clavicle", "shoulder", "breast", "pelvis", "upperarm", "neck01", "root"))

    def in_pants(i):
        b, z = dom[i], co[i, 2]
        return z > 0.075 and b.startswith(("pelvis", "root", "upperleg", "lowerleg", "spine05", "spine04", "foot")) and z < H * 0.60 and not (b.startswith("foot") and z < 0.1)
    test = in_shirt if name == "Shirt" else in_pants
    keep = {i for i in range(len(co)) if test(i)}
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != 1 or not all(v.index in keep for v in f.verts)], context="FACES")
    covered = ctx.setdefault("covered", {})
    for i in keep:
        # bare skin below a torn edge keeps its size
        s = "L" if co[i, 0] > 0 else "R"
        low = S["cuffs"][s] if "cuffs" in S else S["hem"]
        amount = float(step(low, low + 0.04, co[i, 2] / H))
        if name == "Shirt" and dom[i].startswith("upperarm"):
            a, b = (np.array(rig.data.bones[f"{k}arm01.{s}"].head_local) for k in ("upper", "lower"))
            t = (co[i] - a) @ (b - a) / ((b - a) @ (b - a))
            amount *= float(step(S["sleeve"] - 0.05, S["sleeve"] - 0.35, t))
        knee = np.array(rig.data.bones[f"lowerleg01.{s}"].head_local)
        if name == "Pants" and co[i, 1] > knee[1]:                                    # the hollow of the knee folds outward
            amount *= 1 + 1.6 * float(step(0.11, 0.05, abs(co[i, 2] - knee[2])))
        covered[i] = max(covered.get(i, 0.0), amount)
    if "build" not in ctx["looks"]:                     # the brute's body is fine enough already
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True, smooth=0.6)
    bm.normal_update()
    bvhs = [BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get()) for o in under]
    while len(bvhs) < 2:
        bvhs.append(ctx["bvh"])
    bvhs.append(ctx["bvh"])                    # the real body counts too

    def outside(gap):
        """No part of the cloth may be closer to the body than gap."""
        for v in bm.verts:
            for k, t in enumerate(bvhs):
                hit = t.find_nearest(v.co, 0.08)
                if hit[0] is not None:
                    g = gap if k == 0 else 0.0045 if k == 1 else 0.003
                    d = (v.co - hit[0]).dot(hit[1])
                    if d < g:
                        v.co += hit[1] * (g - d)

    # hang straight instead of following every muscle
    for v in bm.verts:
        v.co += v.normal * S["offset"]
    for _ in range(S.get("loosen", 26)):
        bmesh.ops.smooth_vert(bm, verts=[v for v in bm.verts if not v.is_boundary], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    outside(S["offset"] * 0.6)
    bm.normal_update()
    # ------------------------------------------------ drape
    g = bpy.data.meshes.new(name)
    bm.to_mesh(g)
    ob2 = bpy.data.objects.new(name, g)
    bpy.context.scene.collection.objects.link(ob2)
    for vg in ob.vertex_groups:
        ob2.vertex_groups.new(name=vg.name)
    rest = kit.arr(v.co for v in g.vertices)
    pin = ob2.vertex_groups.new(name="pin")
    top = rest[:, 2].max() if name == "Pants" or "top" in S else H * 0.80
    for i, p in enumerate(rest):
        w = float(np.clip((p[2] - (top - 0.05)) / 0.04, 0, 1)) if name == "Pants" or "top" in S else float(np.clip((p[2] - top) / 0.025, 0, 1))
        if w > 0:
            pin.add([i], w, "REPLACE")
    drape(ob2, under, S)
    dep = bpy.context.evaluated_depsgraph_get()
    ev = ob2.evaluated_get(dep).to_mesh()
    hung = kit.arr(v.co for v in ev.vertices)
    ob2.evaluated_get(dep).to_mesh_clear()
    ob2.modifiers.clear()
    if not np.isfinite(hung).all() or np.abs(hung - rest).max() > 0.25:
        print("CLOTH went wild, using it undraped", name, np.abs(hung - rest).max())
        hung = rest
    for o in under:
        for m in [m for m in o.modifiers if m.type == "COLLISION"]:
            o.modifiers.remove(m)
    bm.verts.ensure_lookup_table()
    for v, p in zip(bm.verts, hung):
        v.co = p
    for _ in range(3):
        outside(0.006 if name == "Pants" else 0.007)
        bmesh.ops.smooth_vert(bm, verts=[v for v in bm.verts if not v.is_boundary], factor=0.18, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    outside(0.005)
    # ------------------------------------------------ UVs: MakeHuman's, blown up to fill the picture
    ul = bm.loops.layers.uv.active
    uv = np.array([l[ul].uv[:] for f in bm.faces for l in f.loops])
    lo, hi = uv.min(0), uv.max(0)
    foot = 0.085 if S.get("collar") else 0.0
    sc = min(0.98 / (hi - lo)[0], (0.98 - foot) / (hi - lo)[1])
    for f in bm.faces:
        f.smooth = True
        f.material_index = 0
        for l in f.loops:
            l[ul].uv = (0.01 + (l[ul].uv[0] - lo[0]) * sc, foot + 0.01 + (l[ul].uv[1] - lo[1]) * sc)
    rl = bm.verts.layers.float_vector.new("rest")
    bm.verts.ensure_lookup_table()
    for v, p in zip(bm.verts, rest):
        v[rl] = p
    if S.get("collar"):
        collar(bm, ul, rl, H, S["collar"], ctx["bvh"])
    bm.normal_update()
    bm.to_mesh(g)
    bm.free()
    g.update()
    # ------------------------------------------------ paint
    pos, nrm = kit.arr(v.co for v in g.vertices), kit.arr(v.normal for v in g.vertices)
    rest = np.array([tuple(d.vector) for d in g.attributes["rest"].data], F)
    maps, mask = kit.unroll(ob2, np.concatenate([pos, rest, nrm, creases(g, pos, nrm)[:, None]], 1), kit.BIG)
    spec = recipe(ctx, name, S, rest)
    C, A, h, R = paint.cloth(kit.BIG, maps[:, :, :3], maps[:, :, 3:6], maps[:, :, 6:9], maps[:, :, 9], mask, spec, ctx["looks"]["seed"] * 3 + len(name))
    n = paint.normal_map(h, maps[:, :, :3], mask, 1.0)
    C = paint.spread(C, mask)
    low = name.lower()
    # fewer shades of colour = a much smaller .png, and nobody can tell
    C = np.round(paint.dither(C) * 63) / 63
    g.materials.clear()
    g.materials.append(kit.material(f"Zombie_{low}", kit.image(f"{low}_albedo", np.dstack([C, A])), kit.image(f"{low}_orm", paint.orm(paint.spread(R, mask)), True),
                                    kit.image(f"{low}_normal", n, True), cutout=True))
    # throw away the triangles that are nothing but hole
    A8 = A > 0.4
    # and remember where the cloth is whole: 8 mm away from any hole
    px = float(np.median(np.linalg.norm(np.diff(paint.spread(maps[:, :, 3:6], mask), axis=1), axis=2)[mask[:, 1:]]))
    room = ndi.distance_transform_edt(A8 | ~mask) * px
    uv = np.empty(len(g.loops) * 2, F)
    g.uv_layers[0].data.foreach_get("uv", uv)
    vi = np.empty(len(g.loops), np.int32)
    g.loops.foreach_get("vertex_index", vi)
    at = np.clip((np.stack([1 - uv[1::2], uv[0::2]], 1) * kit.BIG).astype(int), 0, kit.BIG - 1)
    safe = np.full(len(pos), 9.0, F)
    np.minimum.at(safe, vi, room[at[:, 0], at[:, 1]])
    count = {}
    for p in g.polygons:
        for ed in p.edge_keys:
            count[ed] = count.get(ed, 0) + 1
    safe[[v for ed, n_ in count.items() if n_ == 1 for v in ed]] = 0                # the rim of the garment
    ctx.setdefault("cloth", []).append((pos, safe > 0.008))
    grid = np.add.reduceat(np.add.reduceat(A8.astype(int), np.arange(0, kit.BIG, 4), 0), np.arange(0, kit.BIG, 4), 1)
    k = grid.shape[0]
    bm = bmesh.new()
    bm.from_mesh(g)
    ul = bm.loops.layers.uv.active
    dead = []
    for f in bm.faces:
        u = np.array([l[ul].uv[:] for l in f.loops])
        x0, x1 = (np.clip([u[:, 0].min(), u[:, 0].max()], 0, 0.9999) * k).astype(int)
        y0, y1 = (np.clip([1 - u[:, 1].max(), 1 - u[:, 1].min()], 0, 0.9999) * k).astype(int)
        if not grid[y0:y1 + 1, x0:x1 + 1].any():
            dead.append(f)
    bmesh.ops.delete(bm, geom=list(dead), context="FACES")
    bm.verts.layers.float_vector.remove(bm.verts.layers.float_vector["rest"])
    bm.to_mesh(g)
    bm.free()
    for a in [a.name for a in g.attributes if a.name in ("rest", "inmouth", "ishead")]:
        g.attributes.remove(g.attributes[a])
    ob2.vertex_groups.remove(ob2.vertex_groups["pin"])
    if name == "Shirt":
        flaps(rig, ob2)
    return ob2


def drape(ob, under, S):
    for o in under:
        m = o.modifiers.new("hit", "COLLISION")
        o.collision.thickness_outer = 0.004
        o.collision.thickness_inner = 0.02
        o.collision.cloth_friction = 12
    c = ob.modifiers.new("cloth", "CLOTH")
    s = c.settings
    stiff = 2.2 if S["kind"] != "cotton" else 1.0
    s.quality = 7
    s.mass = 0.25 * stiff
    s.tension_stiffness = s.compression_stiffness = 14 * stiff
    s.shear_stiffness = 6 * stiff
    s.bending_stiffness = 0.25 * stiff
    s.air_damping = 2.0
    s.shrink_min = -S["baggy"]                    # more cloth than body: that's where folds come from
    s.vertex_group_mass = "pin"
    c.collision_settings.collision_quality = 3
    c.collision_settings.distance_min = 0.004
    c.collision_settings.use_self_collision = False
    end = 36
    c.point_cache.frame_start, c.point_cache.frame_end = 1, end
    for f in range(1, end + 1):
        bpy.context.scene.frame_set(f)


def creases(me, pos, nrm):
    """-1 deep in a fold .. 1 on top of one."""
    n = len(pos)
    e = np.array([ed.vertices[:] for ed in me.edges])
    lap, cnt = np.zeros((n, 3), F), np.zeros(n, F)
    for a, b in ((0, 1), (1, 0)):
        np.add.at(lap, e[:, a], pos[e[:, b]] - pos[e[:, a]])
        np.add.at(cnt, e[:, a], 1)
    k = -(lap / np.maximum(cnt, 1)[:, None] * nrm).sum(1)
    for _ in range(2):
        s = np.zeros(n, F)
        for a, b in ((0, 1), (1, 0)):
            np.add.at(s, e[:, a], k[e[:, b]])
        k = 0.4 * k + 0.6 * s / np.maximum(cnt, 1)
    return np.clip(k / (np.percentile(np.abs(k), 92) + 1e-9), -1, 1).astype(F)


def collar(bm, ul, rl, H, kind, body):
    """A folded shirt collar, or the band of a T-shirt, grown out of the neck hole."""
    loops, seen = [], set()
    for e in bm.edges:
        if e.is_boundary and e not in seen:
            ring, v, cur = [], e.verts[0], e
            while cur and cur not in seen:
                seen.add(cur)
                ring.append(v)
                v = cur.other_vert(v)
                cur = next((x for x in v.link_edges if x.is_boundary and x not in seen), None)
            loops.append(ring)
    neck = max((r for r in loops if len(r) > 12), key=lambda r: sum(v[rl].z for v in r) / len(r))
    c = sum((v.co for v in neck), V()) / len(neck)
    if sum((neck[i].co - c).cross(neck[(i + 1) % len(neck)].co - c).z for i in range(len(neck))) < 0:
        neck.reverse()
    start = max(range(len(neck)), key=lambda i: neck[i].co.y)          # the seam sits at the back of the neck
    neck = neck[start:] + neck[:start]
    if kind == "shirt":
        prof = [(0, 0), (-0.003, 0.016), (0.001, 0.030), (0.008, 0.031), (0.016, 0.018), (0.024, 0.000), (0.030, -0.010)]
    else:
        prof = [(0, 0), (-0.002, 0.007), (-0.001, 0.015)]
    dl = bm.verts.layers.deform.verify()
    pts = [v.co.copy() for v in neck]
    for _ in range(6):
        pts = [(pts[i - 1] + pts[i] * 2 + pts[(i + 1) % len(pts)]) / 4 for i in range(len(pts))]
    for v, p in zip(neck, pts):
        v.co = p
    rows = [neck]
    for o, up in prof[1:]:
        r = []
        for v, p in zip(neck, pts):
            d = V((p.x - c.x, p.y - c.y, 0)).normalized()
            point = 1 + (0.9 * max(0, -d.y) ** 6 if kind == "shirt" and up < 0.02 else 0)      # collar points hang lower in front
            q = p + d * o * point + V((0, 0, up - (point - 1) * 0.018))
            h = body.find_nearest(q, 0.06)
            if h[0] is not None and (q - h[0]).dot(h[1]) < 0.004 + max(0, o) * 0.5:
                q = h[0] + h[1] * (0.004 + max(0, o) * 0.5)
            w = bm.verts.new(q)
            w[rl] = v[rl] + V((d.x * o, d.y * o, up))
            for g, x in v[dl].items():
                w[dl][g] = x
            r.append(w)
        rows.append(r)
    n = len(neck)
    for a in range(len(rows) - 1):
        for i in range(n):
            j = (i + 1) % n
            f = bm.faces.new((rows[a][i], rows[a][j], rows[a + 1][j], rows[a + 1][i]))
            f.smooth = True
            for l, (x, y) in zip(f.loops, ((i, a), (i + 1, a), (i + 1, a + 1), (i, a + 1))):
                l[ul].uv = (0.01 + 0.62 * x / n, 0.008 + 0.066 * y / (len(rows) - 1))


# ================================================================ what is sewn on, and what is torn off
def sew(c, h, d, on, px, thread, along):
    """A seam at d = 0: a dip, a raised fold beside it and a row of stitches."""
    h = h - np.exp(-(d / 0.0016) ** 2) * 0.0010 * on + step(0.012, 0.009, d) * step(0.0, 0.001, d) * 0.0007 * on
    c = c * (1 - 0.35 * np.exp(-(d / 0.0018) ** 2) * on)[:, None]
    for s in (0.004, 0.009):
        w = np.exp(-((d - s) / max(0.0008, px * 0.7)) ** 2) * (np.sin(along * 2 * np.pi / 0.0048) > -0.3) * on
        c = blend(c, thread, w * 0.5)
        h = h - w * 0.0003
    return c, h


def recipe(ctx, name, S, rest):
    """Turns the numbers in looks.py into the functions paint.cloth() wants."""
    rig, H = ctx["rig"], ctx["spec"]["height"]
    B = lambda n: np.array(rig.data.bones[n].head_local, F)
    T = [(place(ctx, w), a, l, k, f) for w, a, l, k, f in S["tears"]]
    spec = dict(kind=S["kind"], color=S["color"], fade=S["fade"], tears=T, moth=S["moth"], fray=S["fray"], bridge=S.get("bridge", 0.0),
                blood=[(place(ctx, w), r) for w, r in S["blood"]])
    thread = np.asarray(S["fade"], F) * 0.95
    if "check" in S:
        col = np.asarray(S["check"], F)

        def check(c, q):
            """A faded plaid."""
            u = np.where(np.abs(q[:, 0]) > 0.2, q[:, 1], q[:, 0] + q[:, 1] * 0.5)
            a, b = np.mod(u / 0.052, 1), np.mod(q[:, 2] / 0.052, 1)
            band = lambda t: step(0.0, 0.03, t) * step(0.42, 0.39, t)
            thin = lambda t: step(0.66, 0.68, t) * step(0.74, 0.72, t)
            c = blend(c, col, (band(a) + band(b)) * 0.42)
            return blend(c, (0.5, 0.45, 0.36), np.maximum(thin(a), thin(b)) * 0.4)
        spec["pattern"] = check
    if S.get("collar"):
        spec["collar"] = 0.08
    if name == "Pants":
        hip, knee, ank = {}, {}, {}
        for s in "LR":
            hip[s], knee[s], ank[s] = B(f"upperleg01.{s}"), B(f"lowerleg01.{s}"), B(f"foot.{s}")
        zt = rest[:, 2].max()

        def leg(q):
            """Which leg, and the angle around it (0 = outside, a quarter turn = front)."""
            left = q[:, 0] > 0
            cx, cy = np.zeros(len(q), F), np.zeros(len(q), F)
            for s, m in (("L", left), ("R", ~left)):
                zs = [ank[s][2], knee[s][2], hip[s][2]]
                cx[m] = np.interp(q[m, 2], zs, [ank[s][0], knee[s][0], hip[s][0]])
                cy[m] = np.interp(q[m, 2], zs, [ank[s][1], knee[s][1], hip[s][1]])
            sx = np.where(left, 1, -1)
            return left, np.arctan2(-(q[:, 1] - cy), (q[:, 0] - cx) * sx), np.hypot(q[:, 0] - cx, q[:, 1] - cy)

        def cuffs(q, rag, seed):
            left, _, _ = leg(q)
            p = q.copy()
            p[:, 2] *= 0.08
            sp = np.abs(noise(p, 15.0, seed + 30)) * 1.5 + noise(p, 34.0, seed + 31) * 0.4
            z = np.where(left, S["cuffs"]["L"] + sp * S["spikes"]["L"], S["cuffs"]["R"] + sp * S["spikes"]["R"]) * H
            return np.clip((z - q[:, 2]) / 0.02 + rag * 0.35, -1, 1)

        def details(q, c, h, px):
            left, a, r = leg(q)
            legs = step(H * 0.50, H * 0.47, q[:, 2])
            c, h = sew(c, h, (a - 0.05) * r, step(zt - 0.03, zt - 0.045, q[:, 2]), px, thread, q[:, 2])
            c, h = sew(c, h, (np.abs(a) - np.pi + 0.05) * r, legs, px, thread, q[:, 2])
            band = zt - 0.045 - q[:, 2]
            c, h = sew(c, h, band, np.ones(len(q), F), px, thread, q[:, 0] + q[:, 1])
            h = h + step(0.0, -0.002, band) * 0.0012
            fr = q[:, 1] < hip["L"][1]
            c, h = sew(c, h, q[:, 0] + 0.002, fr * step(H * 0.475, H * 0.485, q[:, 2]), px, thread, q[:, 2])           # fly
            ax = np.abs(q[:, 0])
            pk = np.hypot((ax - H * 0.098) / 1.0, (q[:, 2] - (zt - 0.045)) / 1.35) - 0.062                              # front pockets
            c, h = sew(c, h, pk, fr * (band > 0), px, thread, ax * 1.5)
            bx, bz = np.abs(ax - H * 0.047) - 0.055, np.abs(q[:, 2] - (zt - 0.135)) - 0.062                              # back pockets
            c, h = sew(c, h, -np.maximum(bx, bz + np.maximum(0, bx + 0.055) * 0 ), (~fr) * 1.0, px, thread, q[:, 2] + q[:, 0])
            h = h + step(0.001, -0.001, np.maximum(bx, bz)) * (~fr) * 0.0009
            return c, h
        spec["cuts"], spec["details"] = [cuffs], [details]
        spec["worn"] = [(knee[s] + np.array([0, -0.05, 0], F), 0.085) for s in "LR"] + [(np.array([sx * H * 0.05, 0.12, H * 0.5], F), 0.1) for sx in (-1, 1)]
        spec["mud"] = lambda q: step(0.42 * H, 0.08 * H, q[:, 2]) * 0.95 - 0.12
        return spec
    # ---------------------------------------------------------------- shirt
    sh = {s: (B(f"upperarm01.{s}"), B(f"lowerarm01.{s}")) for s in "LR"}

    def arm(q):
        """How far down the upper arm (0 shoulder .. 1 elbow); below 0 on the chest."""
        t = np.full(len(q), -1.0, F)
        for s, sx in (("L", 1), ("R", -1)):
            a, b = sh[s]
            d = b - a
            on = q[:, 0] * sx > a[0] * sx - 0.03
            t = np.where(on, ((q - a) @ d) / (d @ d), t)
        return t

    def edges(q, rag, seed):
        p = q.copy()
        p[:, 2] *= 0.1
        sp = np.abs(noise(p, 13.0, seed + 30)) * 1.5 + noise(p, 30.0, seed + 31) * 0.4
        z = (S["hem"] - 0.012 + sp * 0.045) * H
        out = (z - q[:, 2]) / 0.02 + rag * 0.35
        if "top" in S:                                        # torn off all around, only the bottom is left
            out = np.maximum(out, (q[:, 2] - (S["top"] - 0.016 - np.abs(noise(p, 11.0, seed + 35)) * 0.035) * H) / 0.02 + rag * 0.35)
        t = arm(q)
        lim = S["sleeve"] - np.abs(noise(q, (20, 20, 20), seed + 32)) * 0.4
        out = np.maximum(out, (t - lim) * 9 + rag * 0.35)
        if S.get("open_front"):
            k = np.clip((H * 0.80 - q[:, 2]) / (H * 0.25), 0, 1)
            w = 0.022 + 0.048 * k ** 0.8
            f = (w + fbm(q, 7.0, 2, seed + 33) * 0.012 - np.abs(q[:, 0] - 0.008)) / 0.012
            out = np.maximum(out, np.where(q[:, 1] < 0.03, f, -1))
        if S.get("placket"):                                  # the top button is gone
            v = np.clip(q[:, 2] - H * 0.775, 0, 1) * 0.55 + 0.002
            out = np.maximum(out, np.where((q[:, 1] < 0.0) & (q[:, 2] > H * 0.775), (v - np.abs(q[:, 0])) / 0.008, -1))
        return np.clip(out, -1, 1)

    def details(q, c, h, px):
        t = arm(q)
        L_ = np.linalg.norm(sh["L"][1] - sh["L"][0])
        c, h = sew(c, h, (t - 0.05) * L_, (t > -0.4) * 1.0, px, thread, q[:, 1] + q[:, 2])                              # sleeve seam
        side = step(0.72 * H, 0.70 * H, q[:, 2])
        c, h = sew(c, h, q[:, 1] - 0.005, side * (np.abs(q[:, 0]) > 0.06), px, thread, q[:, 2])
        fr = q[:, 1] < 0.0
        if S.get("open_front"):
            k = np.clip((H * 0.80 - q[:, 2]) / (H * 0.25), 0, 1)
            d = np.abs(q[:, 0] - 0.008) - (0.022 + 0.048 * k ** 0.8)
            c, h = sew(c, h, 0.032 - d, fr * 1.0, px, thread, q[:, 2])
            bx, on = q[:, 0] - 0.008 + (0.022 + 0.048 * k ** 0.8) + 0.016, fr
        elif S.get("placket"):
            c, h = sew(c, h, 0.016 - np.abs(q[:, 0]), fr * 1.0, px, thread, q[:, 2])
            h = h + step(0.0165, 0.0155, np.abs(q[:, 0])) * fr * 0.0010
            bx, on = q[:, 0], fr
        else:
            on = None
        if on is not None:                                                                                             # buttons
            bz = (np.mod(q[:, 2] / 0.088, 1) - 0.5) * 0.088
            r = np.hypot(bx, bz)
            b = step(0.0062, 0.0055, r) * on * (np.floor(q[:, 2] / 0.088) % 4 != 1)
            c = blend(c, (0.55, 0.5, 0.42), b)
            c = blend(c, (0.12, 0.1, 0.08), step(0.0012, 0.0008, np.hypot(np.abs(bx) - 0.0016, np.abs(bz) - 0.0016)) * b)
            c = c * (1 - 0.4 * np.exp(-((r - 0.0072) / 0.0014) ** 2) * on)[:, None]
            h = h + b * 0.0018
        if S.get("pocket"):
            px_, pz = np.abs(q[:, 0] - H * 0.055) - 0.048, np.abs(q[:, 2] - H * 0.715) - 0.055
            d = np.maximum(px_, pz)
            c, h = sew(c, h, -d, fr * 1.0, px, thread, q[:, 0] + q[:, 2])
            h = h + step(0.001, -0.001, d) * fr * 0.0009
        return c, h
    spec["cuts"], spec["details"] = [edges], [details]
    spec["worn"] = [(sh[s][0] + np.array([0, 0, 0.03], F), 0.07) for s in "LR"]
    spec["mud"] = lambda q: step(0.62 * H, 0.52 * H, q[:, 2]) * 0.45 - 0.2
    return spec


def flaps(rig, shirt):
    """The bottom of the shirt follows the little spring bones that zombie.gd swings."""
    me = shirt.data
    ch = []
    k = 0
    while f"flap{k}_1" in rig.data.bones:
        a, b = rig.data.bones[f"flap{k}_1"], rig.data.bones[f"flap{k}_2"]
        ch.append((a.head_local.copy(), b.head_local.copy(), a.name, b.name))
        k += 1
    if not ch:
        return
    cen = sum((c[0] for c in ch), V()) / len(ch)
    top = sum(c[0].z for c in ch) / len(ch)
    mid = sum(c[1].z for c in ch) / len(ch)
    for c in ch:
        for n in c[2:]:
            shirt.vertex_groups.new(name=n)
    gi = {g.name: g.index for g in shirt.vertex_groups}
    for v in me.vertices:
        if v.co.z > top:
            continue
        amt = min(1.0, (top - v.co.z) / 0.12)
        d = V((v.co.x - cen.x, v.co.y - cen.y, 0)).normalized()
        near = sorted(ch, key=lambda c: -V((c[0].x - cen.x, c[0].y - cen.y, 0)).normalized().dot(d))[:2]
        g = [1 - V((c[0].x - cen.x, c[0].y - cen.y, 0)).normalized().dot(d) + 1e-4 for c in near]
        low = min(1.0, max(0.0, (mid + 0.02 - v.co.z) / 0.04))
        for e in v.groups:
            e.weight *= 1 - amt
        for c, w in ((near[0], g[1] / sum(g)), (near[1], g[0] / sum(g))):
            shirt.vertex_groups[gi[c[2]]].add([v.index], amt * w * (1 - low), "REPLACE")
            shirt.vertex_groups[gi[c[3]]].add([v.index], amt * w * low, "REPLACE")
