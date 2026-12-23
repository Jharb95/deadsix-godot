"""
Hair the way games do it: strands painted on see-through strips, a few hundred strips per head,
dense ones against the skull, thin ones over them, and single hairs on top to break up the outline.
Every strip grows from the scalp, is combed, falls, and slides along the head and shoulders.
"""
import math
import numpy as np
import bpy, bmesh
from mathutils import Vector as V
import paint
import remodel_kit as kit

#          strands, how wide the lock is, how many strands go their own way
STRIPS = [(190, 1.0, 0.10), (170, 1.0, 0.12), (150, 0.95, 0.15), (110, 0.9, 0.18), (80, 0.8, 0.25), (52, 0.8, 0.35), (20, 0.8, 0.6), (8, 0.9, 0.8)]


def roots(ctx, count, rng):
    """Spots on the scalp, spread evenly."""
    me, sc = ctx["ob"].data, ctx["m"]["scalp"]
    tris, w = [], []
    me.calc_loop_triangles()
    co = ctx["co"]
    for t in me.loop_triangles:
        if t.material_index == 0:
            s = sc[list(t.vertices)].mean()
            if s > 0.35:
                a, b, c = co[list(t.vertices)]
                tris.append(t.vertices[:])
                w.append(np.linalg.norm(np.cross(b - a, c - a)) * s)
    w = np.array(w) / sum(w)
    pts = []
    pick = rng.choice(len(tris), count * 12, p=w)
    r1, r2 = np.sqrt(rng.random(len(pick))), rng.random(len(pick))
    cand = [(co[tris[k][0]] * (1 - a) + co[tris[k][1]] * a * (1 - b) + co[tris[k][2]] * a * b, ctx["no"][tris[k][0]]) for k, a, b in zip(pick, r1, r2)]
    P = np.array([c[0] for c in cand])
    gap = 0.02
    while len(pts) < count and gap > 0.0008:
        for i, p in enumerate(P):
            if len(pts) >= count:
                break
            if not pts or np.min(np.linalg.norm(P[pts] - p, axis=1)) > gap:
                pts.append(i)
        gap *= 0.8
    return [(V(cand[i][0]), V(cand[i][1]).normalized()) for i in pts]


def make(ctx):
    S, L, sc = ctx["looks"]["cards"], ctx["looks"], ctx["scale"]
    rng = np.random.default_rng(L["seed"] + 100)
    body, eye = ctx["bvh"], ctx["spec"]["eyeL"]
    ez, ey = float(eye[2]), float(eye[1])
    mid = V((0, ey + 0.085 * sc, ez + 0.045 * sc))
    layers = [("inner", 0.004, (0, 1, 2)), ("outer", 0.010, (3, 4, 5)), ("stray", 0.014, (5, 6, 7))]
    verts, faces, uvs, cols, nors = [], [], [], [], []
    for lay, (key, lift, strips) in enumerate(layers):
        for p, n in roots(ctx, S[key], rng):
            n = (n * 0.4 + (p - mid).normalized() * 0.6).normalized()
            length = rng.uniform(*S["length"]) * (1.0 if key != "stray" else rng.uniform(0.5, 1.05))
            part = 0.012
            sx = 1 if p.x > part else -1
            back = min(1.0, max(0.0, (p.y - ey - 0.05) / 0.07))
            j = V(rng.normal(0, 1, 3))
            if S["style"] == "part":                       # parted in the middle, falls down both sides
                comb = V((sx * 1.0 * (1 - back * 0.75), 0.25 + 0.5 * back, -0.25)) + j * 0.16
                if p.y < ey + 0.04 and rng.random() < 0.2:
                    comb = V((sx * 0.55, -0.55, -0.4)) + j * 0.1      # some of it hangs in her face
                grav, stick = 0.42, 0.25
            elif S["style"] == "back":                     # thin, greasy, stuck to the head
                comb = V((sx * 0.35, 0.75, -0.2)) + j * 0.3
                grav, stick = 0.30, 0.15
            else:
                comb = V((sx * 0.15, 0.5 if p.z > ez + 0.07 else 0.2, -0.5)) + j * 0.35
                grav, stick = 0.12, 0.35
            d = (n * stick + comb).normalized()
            steps = S["steps"] if key != "stray" else max(3, S["steps"] - 2)
            ds = length / steps
            off = lift * (1.0 if S["style"] == "part" else 0.55) * rng.uniform(0.7, 1.4)
            q = p + n * 0.0005
            line, outw = [q.copy()], [n]
            wob = rng.uniform(0, 6.3, 3)
            for i in range(steps):
                w = V([math.sin(i * 0.9 + wob[k]) for k in range(3)]) * (0.07 if S["style"] == "part" else 0.12)
                d = (d + V((0, 0, -1)) * grav + w * (i / steps)).normalized()
                q = q + d * ds
                h = body.find_nearest(q, 0.12)
                o = outw[-1]
                if h[0] is not None:
                    far = (q - h[0]).dot(h[1])
                    room = min(off, 0.002 + off * (i + 1) / 2.5)
                    if far < room:
                        q = q + h[1] * (room - far)
                    elif q.z > ez - 0.03 * sc and S["style"] != "short" and far > room * 1.3:
                        q = q - h[1] * (far - room * 1.3) * 0.8          # hair lies on the skull until it's past the ears
                    d = (d * 0.35 + (q - line[-1]).normalized() * 0.65).normalized()
                    o = (outw[-1] * 0.5 + h[1] * 0.5).normalized() if (q - h[0]).length < 0.05 else outw[-1]
                line.append(q.copy())
                outw.append(o)
            if S["style"] == "part":                       # don't spread out over the shoulders: the arms move, the hair doesn't
                n_ok = next((i for i, q in enumerate(line) if (q - mid).xy.length > 0.135 * sc), len(line))
                line, outw = line[:max(4, n_ok)], outw[:max(4, n_ok)]
                steps = len(line) - 1
            strip = int(rng.choice(strips))
            wide = S["width"] * sc * rng.uniform(0.75, 1.25) * (1.0 if key != "stray" else 0.8)
            tone = {"inner": 0.65, "outer": 0.95, "stray": 1.0}[key] * rng.uniform(0.8, 1.12)
            tint = V((1, 1, 1))
            if rng.random() < 0.10:
                tint = V((1.0, 0.45, 0.38))                # stuck together with old blood
            flip = rng.random() < 0.5
            base = len(verts)
            for i, (q, o) in enumerate(zip(line, outw)):
                t = (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized()
                side = t.cross(o)
                side = side.normalized() if side.length > 1e-4 else V((1, 0, 0))
                f = i / steps
                ww = wide * (0.75 + 0.35 * math.sin(min(1, f * 1.6) * math.pi * 0.5) - 0.25 * f)
                ball = (q - mid).normalized()
                for s in (-1, 1):
                    verts.append(q + side * s * ww * 0.5 - o * 0.0012 * (key != "stray"))
                    # soft, round shading: mostly the shape of the whole head, a little of the strip itself
                    nors.append((ball * 0.45 + o * 0.55 + side * s * 0.30).normalized())
                    shade = tone * (0.72 + 0.28 * min(1, f * 3))
                    cols.append((*(tint * min(1.0, shade)), 1))
                    u = (strip + (0.5 + 0.47 * s * (-1 if flip else 1))) / len(STRIPS)
                    uvs.append((u, 1 - (0.004 + 0.99 * f)))
            for i in range(len(line) - 1):
                a = base + i * 2
                faces.append((a, a + 1, a + 3, a + 2))
    me = bpy.data.meshes.new("Hair")
    # every strip faces away from the head
    fix = []
    for f in faces:
        a, b, c = (verts[k] for k in f[:3])
        fix.append(f if (b - a).cross(c - a).dot(nors[f[0]] + nors[f[2]]) > 0 else f[::-1])
    me.from_pydata(verts, [], fix)
    ul = me.uv_layers.new(name="UV")
    ca = me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
    for i, c in enumerate(cols):
        ca.data[i].color = c
    for l in me.loops:
        ul.data[l.index].uv = uvs[l.vertex_index]
    for p in me.polygons:
        p.use_smooth = True
    me.normals_split_custom_set_from_vertices([tuple(n) for n in nors])
    ob = bpy.data.objects.new("Hair", me)
    bpy.context.scene.collection.objects.link(ob)
    size = kit.BIG if S["style"] == "part" else kit.BIG // 2
    c, a, d = paint.hair_atlas(size, L["hair_dark"], L["hair_light"], STRIPS, L["seed"])
    gx = np.gradient(d, axis=1) * 1.2
    n = np.stack([-gx, np.zeros_like(gx), np.ones_like(gx)], 2)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    c = np.round(paint.dither(c) * 95) / 95
    rough = 0.62 + 0.2 * (1 - np.clip(d, 0, 1))
    me.materials.append(kit.material("Zombie_hair", kit.image("hair_albedo", np.dstack([c, a])), kit.image("hair_orm", paint.orm(rough), True),
                                     kit.image("hair_normal", n * 0.5 + 0.5, True), cutout=True, tint=True))
    weights(ctx, ob, S.get("bones", 0), ez, mid)
    return [ob]


def weights(ctx, ob, count, ez, mid):
    """Short hair follows the skull. Long hair also gets a few bone chains that zombie.gd swings."""
    rig, sc = ctx["rig"], ctx["scale"]
    hd = ob.vertex_groups.new(name="head")
    if not count:
        hd.add(range(len(ob.data.vertices)), 1.0, "REPLACE")
        return
    top, step = ez - 0.045 * sc, 0.10
    bpy.context.view_layer.objects.active = rig
    for o in bpy.context.scene.objects:
        o.select_set(o == rig)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = rig.data.edit_bones
    chains = []
    co = kit.arr(v.co for v in ob.data.vertices)
    low = co[(co[:, 2] < top) & (co[:, 2] > top - 0.08)]
    for k in range(count):
        a = math.radians(-110 + 220 * k / (count - 1))               # 0 = straight back
        d = V((math.sin(a), math.cos(a), 0))
        rel = low[:, :2] - np.array([mid.x, mid.y])
        near = low[np.argsort(-(rel @ np.array([d.x, d.y])) / np.linalg.norm(rel, axis=1))[:30]].mean(0)
        p = V((near[0], near[1], top))
        b1 = eb.new(f"hair{k}_1")
        b1.head, b1.tail, b1.parent = p, p - V((0, 0, step)), eb["head"]
        b2 = eb.new(f"hair{k}_2")
        b2.head, b2.tail, b2.parent = b1.tail.copy(), p - V((0, 0, step * 2)), b1
        chains.append((d, b1.name, b2.name))
    bpy.ops.object.mode_set(mode="OBJECT")
    g = {n: ob.vertex_groups.new(name=n) for c in chains for n in c[1:]}
    for i, p in enumerate(co):
        amt = min(1.0, max(0.0, (top + 0.01 - p[2]) / 0.06))
        if amt < 1:
            hd.add([i], 1 - amt, "REPLACE")
        if amt > 0:
            d = V((p[0] - mid.x, p[1] - mid.y, 0)).normalized()
            r = sorted(chains, key=lambda c: -c[0].dot(d))[:2]
            e = [1 - c[0].dot(d) + 1e-3 for c in r]
            lo = min(1.0, max(0.0, (top - step + 0.02 - p[2]) / 0.04))
            for c, w in ((r[0], e[1] / sum(e)), (r[1], e[0] / sum(e))):
                g[c[1]].add([i], amt * w * (1 - lo), "REPLACE")
                g[c[2]].add([i], amt * w * lo, "REPLACE")
