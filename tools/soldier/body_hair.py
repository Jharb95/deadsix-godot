"""
Starter hair for the base bodies. Hair is a separate model on the head bone, so another style can replace it.

It is built the way games do long hair (and the way tools/zombies/hair.py does it): strands painted on
see-through strips, a few hundred strips per head in layers, dense ones against the skull, looser locks
over them and single hairs on top. Every strip grows from the scalp, is combed, falls, and slides along
the head. Under it the scalp itself is painted with hair (body_paint.py), so the hairline is soft.

A buzz cut needs no model at all: it is only the paint on the scalp.
The styles are in STYLES below; body_looks.py picks one with `hair`.
"""
import math
import numpy as np
import bpy
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
import paint, hair as zhair
import remodel_kit as kit
import body_paint
from remodel_kit import arr

STRIPS = zhair.STRIPS

STYLES = {
    # a short layered bob with a side part: chin length, shorter and choppier toward the face
    "bob": dict(inner=300, outer=260, stray=36, width=0.021, steps=10, part=0.022, hem=-0.062, layers=0.035, fringe=0.115),
}


def make(body, rig, pts, L):
    S = STYLES.get(L["hair"])
    if not S:
        return []
    me = body.data
    co, no = arr(v.co for v in me.vertices), arr(v.normal for v in me.vertices)
    scalp = body_paint.masks(body, rig, co, no, pts, L)["scalp"]
    sc = pts["face"]
    ez, ey = float(pts["eyeL"][2]), float(pts["eyeL"][1])
    bvh = BVHTree.FromObject(body, bpy.context.evaluated_depsgraph_get())
    ctx = dict(ob=body, m={"scalp": scalp}, co=co, no=no)
    rng = np.random.default_rng(L["seed"] + 100)
    mid = V((0, ey + 0.085 * sc, ez + 0.045 * sc))
    hem = pts["lipz"] + S["hem"] * sc
    layers = [("inner", 0.004, (0, 1, 2)), ("outer", 0.009, (2, 3, 4, 5)), ("stray", 0.013, (4, 5))]
    verts, faces, uvs, cols, nors = [], [], [], [], []
    for key, lift, strips in layers:
        for p, n in zhair.roots(ctx, S[key], rng):
            n = (n * 0.4 + (p - mid).normalized() * 0.6).normalized()
            sx = 1 if p.x > S["part"] + rng.normal(0, 0.004) else -1
            back = min(1.0, max(0.0, (p.y - ey - 0.05 * sc) / (0.07 * sc)))
            front = p.y < ey + 0.04 * sc and p.z > ez + 0.03 * sc
            j = V(rng.normal(0, 1, 3))
            comb = V((sx * 1.0 * (1 - back * 0.8), 0.2 + 0.55 * back, -0.3)) + j * 0.13
            length = max(0.07, (p.z - hem) * 1.12 + 0.035) * (1 - rng.random() ** 2 * S["layers"] / 0.1)
            if front:                                   # the fringe sweeps sideways off the forehead, away from the part
                comb = V((sx * 1.0, -0.1, -0.12)) + j * 0.08
                length = min(length, S["fringe"] * rng.uniform(0.8, 1.15) + abs(p.x - S["part"]) * 0.4)
            if key == "stray":
                length *= rng.uniform(0.6, 1.0)
            d = (n * 0.14 + comb).normalized()
            steps = S["steps"] if key != "stray" else S["steps"] - 2
            ds = length / steps
            off = lift * rng.uniform(0.7, 1.4)
            q = p + n * 0.0005
            line, outw = [q.copy()], [n]
            wob = rng.uniform(0, 6.3, 3)
            for i in range(steps):
                w = V([math.sin(i * 0.9 + wob[k]) for k in range(3)]) * 0.06
                d = (d + V((0, 0, -1)) * (0.40 if not front else 0.16) + w * (i / steps)).normalized()
                q = q + d * ds
                h = bvh.find_nearest(q, 0.12)
                o = outw[-1]
                if h[0] is not None:
                    far = (q - h[0]).dot(h[1])
                    room = min(off, 0.002 + off * (i + 1) / 2.5)
                    if far < room:
                        q = q + h[1] * (room - far)
                    elif q.z > ez - 0.03 * sc and far > room * 1.3:
                        q = q - h[1] * (far - room * 1.3) * 0.8         # hair lies on the skull until it's past the ears
                    d = (d * 0.35 + (q - line[-1]).normalized() * 0.65).normalized()
                    o = (outw[-1] * 0.5 + h[1] * 0.5).normalized() if (q - h[0]).length < 0.05 else outw[-1]
                if (q - mid).xy.length > 0.132 * sc and q.z < ez - 0.05 * sc:   # don't spread out over the shoulders: they move, the hair doesn't
                    break
                if front and q.z < ez + 0.03 * sc and abs(q.x) < 0.064 * sc:    # never over the eyes: the fringe is cut above them
                    break
                line.append(q.copy())
                outw.append(o)
            if len(line) < 3:
                continue
            steps = len(line) - 1
            strip = int(rng.choice(strips))
            wide = S["width"] * sc * rng.uniform(0.75, 1.25) * (1.0 if key != "stray" else 0.8)
            tone = {"inner": 0.62, "outer": 0.95, "stray": 1.0}[key] * rng.uniform(0.85, 1.1)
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
                    nors.append((ball * 0.45 + o * 0.55 + side * s * 0.30).normalized())
                    shade = min(1.0, tone * (0.75 + 0.25 * min(1, f * 3)))
                    cols.append((shade, shade, shade, 1))
                    u = (strip + (0.5 + 0.47 * s * (-1 if flip else 1))) / len(STRIPS)
                    uvs.append((u, 1 - (0.004 + 0.99 * f)))
            for i in range(len(line) - 1):
                a = base + i * 2
                faces.append((a, a + 1, a + 3, a + 2))
    hm = bpy.data.meshes.new("Hair")
    fix = []
    for f in faces:
        a, b, c = (verts[k] for k in f[:3])
        fix.append(f if (b - a).cross(c - a).dot(nors[f[0]] + nors[f[2]]) > 0 else f[::-1])
    hm.from_pydata(verts, [], fix)
    ul = hm.uv_layers.new(name="UV")
    ca = hm.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
    for i, c in enumerate(cols):
        ca.data[i].color = c
    for l in hm.loops:
        ul.data[l.index].uv = uvs[l.vertex_index]
    for p in hm.polygons:
        p.use_smooth = True
    hm.normals_split_custom_set_from_vertices([tuple(n) for n in nors])
    ob = bpy.data.objects.new("Hair", hm)
    bpy.context.scene.collection.objects.link(ob)
    c, a, d = paint.hair_atlas(kit.BIG // 2, L["hair_dark"], L["hair_light"], STRIPS, L["seed"])
    gx = np.gradient(d, axis=1) * 1.2
    n = np.stack([-gx, np.zeros_like(gx), np.ones_like(gx)], 2)
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    rough = 0.68 + 0.2 * (1 - np.clip(d, 0, 1))
    hm.materials.append(kit.material("Hair_" + L["hair"], kit.image("hair_albedo", np.dstack([paint.dither(c), a])),
                                     kit.image("hair_orm", paint.orm(rough), True), kit.image("hair_normal", n * 0.5 + 0.5, True), cutout=True, tint=True))
    ob.vertex_groups.new(name="head").add(range(len(verts)), 1.0, "REPLACE")
    ob.parent = rig
    ob.modifiers.new("Armature", "ARMATURE").object = rig
    return [ob]
