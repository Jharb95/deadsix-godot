# Part of build_soldier.py (exec'd from it): the uniform and all the kit.

def slab(S, nu, nv, gap, thick, close_u=False, relax=2, edge=0.35, outline=None):
    """A padded panel lying on a surface. S(u, v) -> (point, outward normal), u and v 0..1.
    gap: distance from the surface; edge: how much the rim is thinned (pillow look)."""
    P0, N0 = [], []
    for i in range(nu + (0 if close_u else 1)):
        row, nrow = [], []
        for j in range(nv + 1):
            u, v = i / nu, j / nv
            if outline:
                u, v = outline(u, v)
            p, n = S(u, v)
            row.append(p); nrow.append(n)
        P0.append(row); N0.append(nrow)
    I, J = len(P0), nv + 1
    for _ in range(relax):                       # relax the path, never letting it sink inwards
        Q = [[p.copy() for p in r] for r in P0]
        for i in range(I):
            for j in range(J):
                nb = []
                if close_u or 0 < i < I - 1:
                    nb += [P0[(i - 1) % I][j], P0[(i + 1) % I][j]]
                if 0 < j < J - 1:
                    nb += [P0[i][j - 1], P0[i][j + 1]]
                if nb:
                    d = sum(nb, V()) / len(nb) - P0[i][j]
                    n = N0[i][j]
                    s = d.dot(n)
                    Q[i][j] = P0[i][j] + d * 0.5 + (n * (-0.5 * s) if s < 0 else V())
        P0 = Q
    bm = bmesh.new()
    top, bot = [], []
    for i in range(I):
        a, b = [], []
        for j in range(J):
            rim = (not close_u and i in (0, I - 1)) or j in (0, J - 1)
            t = thick * (1 - edge) if rim else thick
            a.append(bm.verts.new(P0[i][j] + N0[i][j] * (gap + t)))
            b.append(bm.verts.new(P0[i][j] + N0[i][j] * gap))
        top.append(a); bot.append(b)
    for i in range(I if close_u else I - 1):
        k = (i + 1) % I
        for j in range(J - 1):
            bm.faces.new((top[i][j], top[k][j], top[k][j + 1], top[i][j + 1]))
            bm.faces.new((bot[i][j], bot[i][j + 1], bot[k][j + 1], bot[k][j]))
        bm.faces.new((top[i][0], bot[i][0], bot[k][0], top[k][0]))
        bm.faces.new((top[i][-1], top[k][-1], bot[k][-1], bot[i][-1]))
    if not close_u:
        for i in (0, I - 1):
            for j in range(J - 1):
                bm.faces.new((top[i][j], top[i][j + 1], bot[i][j + 1], bot[i][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def polar(tree, axis_pt, axis, front, a0, a1, h0, h1, far=0.45):
    """Surface sampler: rays from outside towards an axis. u = angle a0..a1 (degrees from
    `front`, turning round `axis`), v = height h0..h1 along the axis."""
    axis = V(axis).normalized()
    front = (V(front) - axis * V(front).dot(axis)).normalized()
    side = axis.cross(front)

    def S(u, v):
        a = math.radians(a0 + (a1 - a0) * u)
        d = front * math.cos(a) + side * math.sin(a)
        c = V(axis_pt) + axis * (h0 + (h1 - h0) * v)
        hit, n, _, _ = tree.ray_cast(c + d * far, -d, far)
        return (hit if hit is not None else c + d * 0.08), d
    return S


def planar(tree, x0, x1, z0, z1, sign):
    """Surface sampler: rays along Y onto the chest (sign -1) or back (+1)."""
    def S(u, v):
        x, z = x0 + (x1 - x0) * u, z0 + (z1 - z0) * v
        hit, n, _, _ = tree.ray_cast(V((x, sign * 0.6, z)), V((0, -sign, 0)), 0.7)
        n = V((n.x * 0.6, sign * abs(n.y), n.z * 0.3)).normalized() if hit is not None else V((0, sign, 0))
        return (hit if hit is not None else V((x, sign * 0.1, z))), n
    return S


def hand_axes(rig, side):
    B = rig.data.bones
    h = lambda n: B[f"{n}.{side}"].head_local
    knuck = (h("finger2-1") + h("finger5-1")) / 2
    F = (knuck - h("wrist")).normalized()
    K = (h("finger2-1") - h("finger5-1")).normalized()
    palm = (-K).cross(F) if side == "L" else F.cross(-K)
    return F, K, (palm - F * palm.dot(F)).normalized()


def make_gloves(body, rig, dom):
    B = rig.data.bones
    out = []
    for side in "LR":
        fore = B[f"lowerarm02.{side}"]
        d = (fore.tail_local - fore.head_local).normalized()
        wr = fore.tail_local
        ob = region(body, lambda i, c: dom[i].endswith("." + side) and dom[i].startswith(("wrist", "finger", "metacarpal", "lowerarm02")),
                    f"Glove{side}", cuts=[(wr - d * 0.05, -d, lambda c: True)], subdiv=1, smooth=1,
                    offset=lambda c: 0.0016)
        hem(ob, 0.01, 0.002, 0.001)
        weights_from(body, ob)
        ob["mat"] = "glove"
        out.append(ob)
        F, K, palm = hand_axes(rig, side)
        back = -palm
        t = bvh_of(ob)

        def on_back(p):
            hit, n, _, _ = t.ray_cast(p + back * 0.05, -back, 0.08)
            return hit if hit is not None else p
        for f in range(2, 6):
            b1, b2 = B[f"finger{f}-1.{side}"], B[f"finger{f}-2.{side}"]
            w = {2: 0.0148, 3: 0.0152, 4: 0.0145, 5: 0.0125}[f]
            for bone, a, L in ((b1, 0.55, 0.021), (b2, 0.5, 0.0135)):       # padded finger segments
                fd = (bone.tail_local - bone.head_local).normalized()
                c = on_back(bone.head_local.lerp(bone.tail_local, a))
                n = (back - fd * back.dot(fd)).normalized()
                bm = rbox((w, 0.0045, L), 0.0018, 2, 0.88)
                M = frame_at(c + n * 0.0002, n, fd)
                g = GEAR.add(f"pad{f}{side}", bm, "rubber", M=M, weights={bone.name: 1.0})
                g["glove"] = 1
            k = on_back(b1.head_local)                                          # moulded knuckle
            bm = bmesh.new()
            bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=8, radius=1)
            for v in bm.verts:
                v.co = V((v.co.x * w * 0.56, v.co.y * 0.0042, v.co.z * 0.0115))
            g = GEAR.add(f"knuckle{f}{side}", bm, "rubber", M=frame_at(k, back, F), weights={b1.name: 0.5, f"metacarpal{f-1}.{side}": 0.5})
            g["glove"] = 1
        # strap across the back of the wrist
        S = polar(t, wr + F * 0.004, d, back, -75, 75, -0.011, 0.011, 0.07)
        g = GEAR.add(f"strap{side}", slab(S, 14, 3, 0.0004, 0.0022, relax=3), "webbing", weights="skin")
        g["glove"] = 1
        S = polar(t, wr + F * 0.004, d, back, -28, 20, -0.0085, 0.0085, 0.07)
        g = GEAR.add(f"tab{side}", slab(S, 8, 3, 0.0028, 0.0018, relax=2), "rubber", weights="skin")
        g["glove"] = 1
    return out


def frame_at(p, out, up):
    """Matrix with local -Y pointing `out`, local Z along `up`."""
    y = -V(out).normalized()
    z = (V(up) - y * V(up).dot(y)).normalized()
    return Matrix.Translation(p) @ Matrix((y.cross(z), y, z)).transposed().to_4x4()


def make_boots(body, rig, dom):
    out = []
    for side, sx in (("L", 1), ("R", -1)):
        ob = region(body, lambda i, c: c.x * sx > 0 and c.z < 0.3, f"Boot{side}",
                    cuts=[(V((0, 0, 0.215)), V((0, 0, 1)), lambda c: True)], subdiv=0, smooth=2, offset=0.009)
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        # rounded toe box: hull of the front of the foot, joined with the rest by a voxel remesh
        front = [v.co.copy() for v in bm.verts if v.co.z < 0.085]
        heel = [v.co.copy() for v in bm.verts if v.co.y > -0.03]
        for pts in (front, heel):
            tmp = bmesh.new()
            for p in pts:
                tmp.verts.new(p)
            r = bmesh.ops.convex_hull(tmp, input=tmp.verts[:])
            bmesh.ops.delete(tmp, geom=[v for v in tmp.verts if not v.link_faces], context="VERTS")
            m = bpy.data.meshes.new("t"); tmp.to_mesh(m); tmp.free()
            bm.from_mesh(m)
        bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
        bm.to_mesh(ob.data); bm.free()
        apply_mod(ob, "REMESH", mode="VOXEL", voxel_size=0.0055)
        bm = bmesh.new(); bm.from_mesh(ob.data)
        smooth_bm(bm, bm.verts[:], 14)
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=V((0, 0, 0.205)), plane_no=V((0, 0, 1)), clear_outer=True)
        bm.normal_update()
        for v in bm.verts:
            v.co += v.normal * 0.004
            v.co.z = max(v.co.z, 0.0)
        bm.to_mesh(ob.data); bm.free()
        hem(ob, 0.01, 0.006, 0.003)
        for p in ob.data.polygons:
            p.use_smooth = True
        weights_from(body, ob)
        ob["mat"] = "boot"
        out.append(ob)
        # sole: footprint outline, a midsole step and a lugged outsole
        foot = [v.co for v in ob.data.vertices if v.co.z < 0.03]
        hull = hull2d([(p.x, p.y) for p in foot])
        hull = resample(hull, 56)
        cen = V((sum(p[0] for p in hull) / 56, sum(p[1] for p in hull) / 56, 0))
        bm = bmesh.new()
        rings = []
        for grow, z in ((-0.012, 0.024), (0.003, 0.024), (0.005, 0.014), (0.004, 0.004), (0.006, 0.002), (0.005, -0.018), (-0.004, -0.02)):
            ring = []
            for k, p in enumerate(hull):
                q = V((p[0], p[1], 0)); a = V((*hull[k - 1], 0)); b = V((*hull[(k + 1) % 56], 0))
                t = (b - a).normalized(); n = V((t.y, -t.x, 0))
                if n.dot(q - cen) < 0:
                    n = -n
                lug = -0.0035 if (z < 0.0 and k % 4 < 2 and grow > 0) else 0
                ring.append(bm.verts.new(q + n * (grow + lug) + V((0, 0, z))))
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            for k in range(56):
                bm.faces.new((a[k], a[(k + 1) % 56], b[(k + 1) % 56], b[k]))
        bm.faces.new(rings[0]); bm.faces.new(rings[-1][::-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        GEAR.add(f"sole{side}", bm, "rubber", weights="skin")
        # laces and a tongue line up the front
        t = bvh_of(ob)
        cx = rig.data.bones[f"foot.{side}"].head_local.x
        for k in range(7):
            z = 0.07 + k * 0.02
            pts = []
            for u in range(9):
                a = -34 + 68 * u / 8
                d = V((math.sin(math.radians(a)), -math.cos(math.radians(a)), 0.35 if z < 0.11 else 0.05)).normalized()
                c = V((cx, -0.02, z + (u / 8 - 0.5) * 0.012 * (1 if k % 2 else -1)))
                hit, *_ = t.ray_cast(c + d * 0.25, -d, 0.3)
                if hit:
                    pts.append(hit + d * 0.0015)
            if len(pts) > 3:
                GEAR.add(f"lace{side}{k}", tube(pts, 0.0023, 6), "cord", weights="skin")
    return out


def hull2d(pts):
    pts = sorted(set((round(a, 4), round(b, 4)) for a, b in pts))
    def half(ps):
        h = []
        for p in ps:
            while len(h) > 1 and (h[-1][0] - h[-2][0]) * (p[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (p[0] - h[-2][0]) <= 0:
                h.pop()
            h.append(p)
        return h[:-1]
    return half(pts) + half(pts[::-1])


def resample(poly, n):
    seg = [math.dist(poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly))]
    tot, out, i, acc = sum(seg), [], 0, 0.0
    for k in range(n):
        d = tot * k / n
        while acc + seg[i] < d:
            acc += seg[i]; i += 1
        f = (d - acc) / seg[i]
        a, b = poly[i], poly[(i + 1) % len(poly)]
        out.append((a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f))
    return out


def make_helmet(body, eye_z):
    head = {"head": 1.0}
    c = V((0, -0.05, eye_z + 0.018))
    R = V((0.104, 0.127, 0.125))

    def zcut(a):                       # rim height by azimuth (0 = front, 180 = back)
        k = abs((a + 180) % 360 - 180)
        pts = [(0, 0.028), (35, 0.026), (62, 0.012), (75, 0.020), (105, 0.020), (120, -0.02), (150, -0.045), (180, -0.05)]
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            if k <= x1:
                t = (k - x0) / (x1 - x0)
                t = t * t * (3 - 2 * t)
                return y0 + (y1 - y0) * t + eye_z
        return eye_z

    def shell(a, el, grow=0.0):        # a: azimuth, el: elevation (degrees)
        ar, er = math.radians(a), math.radians(el)
        ce = math.copysign(abs(math.cos(er)) ** 0.9, math.cos(er))
        d = V((math.sin(ar) * ce, -math.cos(ar) * ce, math.sin(er)))
        p = c + V((d.x * (R.x + grow), d.y * (R.y + grow), d.z * (R.z + grow)))
        n = V((d.x / R.x, d.y / R.y, d.z / R.z)).normalized()
        return p, n

    def rim_el(a):
        s = max(-0.95, min(0.95, (zcut(a) - c.z) / R.z))
        return math.degrees(math.asin(s))

    def S(u, v):
        a = 360 * u
        return shell(a, 89 - (89 - rim_el(a)) * v)
    GEAR.add("helmet", slab(S, 64, 18, -0.004, 0.009, close_u=True, relax=0, edge=0.2), "helmet", weights=head)
    # rubber edge trim
    rim = [shell(360 * k / 72, rim_el(360 * k / 72))[0] for k in range(72)]
    GEAR.add("trim", tube(rim, 0.0042, 6, close=True), "rubber", weights=head)

    def patch(a0, a1, e0, e1, gap, th, mat, nu=14, nv=6, name="patch"):
        GEAR.add(name, slab(lambda u, v: shell(a0 + (a1 - a0) * u, e0 + (e1 - e0) * v), nu, nv, 0.005 + gap, th, relax=0), mat, weights=head)
    patch(-16, 16, 20, 48, 0, 0.004, "rubber", name="shroud")
    patch(-9, 9, 26, 40, 0.004, 0.005, "steel", 6, 4, "mount")
    for s in (1, -1):
        patch(s * 58, s * 118, 12, 21, 0, 0.0075, "rubber", 18, 4, "rail")
        patch(s * 62, s * 114, 15, 18, 0.0075, 0.003, "rubber", 18, 2, "rail2")
        patch(s * 60, s * 112, 34, 60, 0, 0.0018, "velcro", name="velcro")
    patch(140, 220, 8, 40, 0, 0.0018, "velcro", name="velcro_b")
    patch(-28, 28, 62, 86, 0, 0.0018, "velcro", 12, 6, "velcro_t")
    patch(166, 194, -4, 6, 0, 0.011, "rubber", 6, 3, "dial")
    # small light on the left rail
    p, n = shell(66, 17)
    g = lathe([(0, -0.026), (0.0085, -0.026), (0.0085, 0.012), (0.0105, 0.016), (0.0105, 0.028), (0.008, 0.028), (0.007, 0.025), (0, 0.025)], 16)
    GEAR.add("light", g, "rubber", M=Matrix.Translation(p + n * 0.024) @ V((0.12, -1, 0)).to_track_quat("Z", "Y").to_matrix().to_4x4(), weights=head)

    # headset cups over the ears, with a boom mic
    tb = bvh_of(body)
    for s in (1, -1):
        e = V((s * 0.083, -0.047, eye_z - 0.016))
        cup = lathe([(0, 0.030), (0.020, 0.030), (0.027, 0.026), (0.030, 0.018), (0.031, 0.008), (0.034, 0.006), (0.035, -0.004), (0.031, -0.010), (0, -0.010)], 28)
        for v in cup.verts:
            v.co.y *= 1.22
        GEAR.add("cup", cup, "headset", M=Matrix.Translation(e) @ V((s, 0, 0)).to_track_quat("Z", "Y").to_matrix().to_4x4(), weights=head)
        GEAR.add("cuparm", tube([e + V((s * 0.024, 0, 0.02)), e + V((s * 0.03, 0.0, 0.034)), e + V((s * 0.031, 0, 0.052))], 0.0035, 6), "steel", weights=head)
    m = V((0.098, -0.075, eye_z - 0.035))
    GEAR.add("mic_arm", tube([m, V((0.092, -0.115, eye_z - 0.052)), V((0.068, -0.155, eye_z - 0.060)), V((0.042, -0.180, eye_z - 0.060))], 0.0022, 6), "rubber", weights=head)
    mic = bmesh.new(); bmesh.ops.create_uvsphere(mic, u_segments=12, v_segments=8, radius=0.0085)
    GEAR.add("mic", mic, "velcro", M=Matrix.Translation((0.036, -0.183, eye_z - 0.060)), weights=head)

    # ballistic glasses: one curved lens with a frame, sitting off the brow
    def G(u, v):
        a = math.radians(-66 + 132 * u)
        nose = max(0.0, 1 - abs(u - 0.5) / 0.09)
        lo = -0.021 + 0.016 * nose + 0.012 * max(0, abs(u - 0.5) * 2 - 0.55)
        hi = 0.017 - 0.010 * max(0, abs(u - 0.5) * 2 - 0.6)
        p = V((math.sin(a) * 0.077, -0.078 - math.cos(a) * 0.088, eye_z + lo + (hi - lo) * v))
        return p, V((math.sin(a), -math.cos(a), 0.05)).normalized()
    GEAR.add("lens", slab(G, 30, 8, 0.0, 0.0022, relax=0, edge=0.2), "lens", weights=head)
    for v0 in (0.0, 1.0):
        pts = [G(k / 30, v0)[0] + G(k / 30, v0)[1] * 0.001 for k in range(31)]
        GEAR.add("frame", tube(pts, 0.0021 if v0 else 0.0012, 6), "rubber", weights=head)
    for s in (0.0, 1.0):
        p = G(s, 0.7)[0]
        sx = 1 if s else -1
        GEAR.add("temple", tube([p, V((sx * 0.080, -0.075, eye_z + 0.004)), V((sx * 0.081, -0.045, eye_z + 0.002))], 0.0024, 6), "rubber", weights=head)


def make_vest(body, jacket, eye_z):
    t = bvh_of(jacket, lambda c: abs(c.x) < 0.17 + max(0.0, c.z - 1.36) * 0.6)
    sp = {"spine02": 0.5, "spine01": 0.3, "spine03": 0.2}

    def sapi(u, v):                    # plate outline: the top corners are cut off
        k = max(0.0, (v - 0.72) / 0.28)
        return 0.5 + (u - 0.5) * (1 - 0.30 * k), v
    for name, sg, z0, z1, w in (("front", -1, 1.115, 1.425, 0.142), ("back", 1, 1.105, 1.435, 0.145)):
        S = planar(t, -w, w, z0, z1, sg)
        GEAR.add("plate_" + name, slab(S, 20, 22, 0.004, 0.034, relax=30, edge=0.45, outline=sapi), "nylon", weights=sp)
    vt = bvh_of(GEAR.parts[-2]); vb = bvh_of(GEAR.parts[-1])
    # webbing rows
    for tree, sg, rows in ((vt, -1, (1.150, 1.188, 1.226, 1.264, 1.302)), (vb, 1, (1.14, 1.178, 1.216, 1.254, 1.292, 1.33))):
        for z in rows:
            GEAR.add("molle", slab(planar(tree, -0.132, 0.132, z - 0.0125, z + 0.0125, sg), 22, 2, 0.0003, 0.0022, relax=1), "webbing", weights=sp)
    # cummerbund round the ribs, both sides
    for s in (1, -1):
        for z in (1.135, 1.185, 1.235):
            S = polar(t, V((0, -0.03, z)), V((0, 0, 1)), V((0, -1, 0)), s * 48, s * 134, -0.021, 0.021)
            GEAR.add("cumm", slab(S, 18, 3, 0.004, 0.012, relax=6), "nylon", weights={"spine03": 0.55, "spine02": 0.45})
    # shoulder straps
    for s in (1, -1):
        def S(u, v, s=s):
            a = math.radians(-62 + 124 * u)          # 0 = straight up; front to back over the shoulder
            c = V((s * (0.112 + (v - 0.5) * 0.052 - 0.012 * math.cos(a)), -0.02, 1.36))
            d = V((0, math.sin(a), math.cos(a)))
            hit, *_ = t.ray_cast(c + d * 0.4, -d, 0.4)
            return (hit if hit is not None else c + d * 0.1), d
        GEAR.add("strap", slab(S, 26, 4, 0.004, 0.013, relax=20), "nylon", weights="skin")
    sag = lambda p, tree, sg: tree.ray_cast(V((p[0], sg * 0.6, p[1])), V((0, -sg, 0)), 0.7)

    def pouch(x, z, size, mat, tree=vt, sg=-1, bev=0.007, taper=1.0, name="pouch", lift=0.0, out=None):
        hit, n, *_ = sag((x, z), tree, sg)
        n = V((n.x * 0.5, n.y, 0)).normalized()
        return GEAR.add(name, rbox(size, bev, 3, taper, sub=0), mat, at=hit + n * (size[1] / 2 + lift), normal=n, weights=sp), hit, n
    # three rifle mag pouches with the mags showing
    for x in (-0.088, 0.0, 0.088):
        _, hit, n = pouch(x, 1.178, (0.076, 0.034, 0.118), "nylon")
        GEAR.add("mag", rbox((0.064, 0.024, 0.075), 0.004, 2), "polymer", at=hit + n * 0.017 + V((0, 0, 0.078)), normal=n, weights=sp)
        GEAR.add("magbase", rbox((0.068, 0.029, 0.011), 0.003, 2), "rubber", at=hit + n * 0.017 + V((0, 0, 0.118)), normal=n, weights=sp)
        GEAR.add("pull", rbox((0.018, 0.0025, 0.05), 0.001, 1), "webbing", at=hit + n * 0.0355 + V((0, 0, 0.04)), normal=n, weights=sp)
        for dz in (-0.03, 0.005):
            GEAR.add("band", rbox((0.078, 0.036, 0.012), 0.004, 2), "webbing", at=hit + n * 0.0178 + V((0, 0, dz)), normal=n, weights=sp)
    # admin pouch, flap and a flag-sized patch on the chest
    _, hit, n = pouch(0.0, 1.352, (0.15, 0.02, 0.07), "nylon")
    GEAR.add("flap", rbox((0.154, 0.005, 0.032), 0.002, 2), "nylon", at=hit + n * 0.0215 + V((0, 0, 0.018)), normal=n, weights=sp)
    GEAR.add("patch", rbox((0.075, 0.003, 0.022), 0.001, 1), "velcro", at=hit + n * 0.0215 + V((0, 0, -0.016)), normal=n, weights=sp)
    # radio on the left side with an antenna, medical pouch on the right
    for s, size, nm in ((1, (0.066, 0.042, 0.13), "radio"), (-1, (0.088, 0.05, 0.12), "medic")):
        S = polar(t, V((0, -0.03, 1.19)), V((0, 0, 1)), V((0, -1, 0)), s * 84, s * 84.01, 0, 0.001)
        p, d = S(0, 0)
        GEAR.add(nm, rbox(size, 0.008, 3), "nylon", at=p + d * (size[1] / 2 + 0.014), normal=d, weights={"spine03": 0.5, "spine02": 0.5})
        GEAR.add(nm + "_strap", rbox((size[0] * 0.3, size[1] + 0.005, size[2] + 0.005), 0.007, 2), "webbing", at=p + d * (size[1] / 2 + 0.014), normal=d, weights={"spine03": 0.5, "spine02": 0.5})
        if s == 1:
            q = p + d * 0.035 + V((0, 0, 0.07))
            GEAR.add("radio_top", rbox((0.054, 0.03, 0.03), 0.004, 2), "polymer", at=q, normal=d, weights={"spine03": 0.5, "spine02": 0.5})
            b = q + V((0, 0.016, 0.012))
            GEAR.add("antenna", tube([b, b + V((0, 0.004, 0.06)), b + V((0.004, 0.02, 0.15)), b + V((0.004, 0.045, 0.22))], [0.0055, 0.005, 0.0032, 0.0028], 8), "rubber", weights={"spine02": 1.0})
    # back panel pack
    _, hit, n = pouch(0.0, 1.245, (0.20, 0.062, 0.25), "nylon", vb, 1, 0.016, 0.92, "pack")
    pouch(0.0, 1.20, (0.165, 0.028, 0.12), "nylon", vb, 1, 0.012, 1.0, "pack2", lift=0.058)
    for x in (-0.07, 0.07):
        GEAR.add("packstrap", rbox((0.02, 0.066, 0.256), 0.014, 2), "webbing", at=hit + n * 0.032 + V((x, 0, 0)), normal=n, weights=sp)
    GEAR.add("drag", tube([V((-0.035, hit.y, 1.43)), V((-0.03, hit.y + 0.012, 1.462)), V((0.03, hit.y + 0.012, 1.462)), V((0.035, hit.y, 1.43))], 0.0065, 8), "webbing", weights=sp)


def make_belt(body, pants, rig):
    t = bvh_of(pants)
    tr = bvh_of(pants, lambda c: c.x < -0.004)
    w = {"root": 0.5, "spine05": 0.5} if "root" in rig.data.bones else "skin"
    S0 = lambda h0, h1, a0=0, a1=360: polar(t, V((0, -0.02, 1.0)), V((0, 0, 1)), V((0, -1, 0)), a0, a1, h0, h1)
    GEAR.add("belt", slab(S0(-0.024, 0.024), 60, 3, 0.003, 0.008, close_u=True, relax=8), "nylon", weights=w)
    GEAR.add("belt2", slab(S0(-0.012, 0.012), 60, 2, 0.011, 0.003, close_u=True, relax=8), "webbing", weights=w)
    p, d = S0(0, 0.001)(0, 0)
    GEAR.add("buckle", rbox((0.05, 0.012, 0.04), 0.004, 2), "polymer", at=p + d * 0.018, normal=d, weights=w)

    def on(a, size, mat, dz=-0.02, bev=0.007, extra=0.0, name="bp"):
        p, d = S0(0, 0.001)(a / 360.0, 0)
        d = V((d.x, d.y, 0)).normalized()
        return GEAR.add(name, rbox(size, bev, 3), mat, at=p + d * (size[1] / 2 + 0.013 + extra) + V((0, 0, dz)), normal=d, weights=w), p, d
    for a in (38, 55):
        _, p, d = on(a, (0.036, 0.026, 0.085), "nylon", -0.018)
        GEAR.add("pmag", rbox((0.026, 0.017, 0.03), 0.003, 2), "steel", at=p + d * 0.026 + V((0, 0, 0.034)), normal=d, weights=w)
    on(118, (0.10, 0.055, 0.12), "nylon", -0.035, 0.014)
    on(150, (0.075, 0.04, 0.09), "nylon", -0.02, 0.010)
    on(215, (0.09, 0.05, 0.10), "nylon", -0.025, 0.012)
    # holster on the right thigh, with a pistol in it
    leg = {"upperleg02.R": 0.75, "upperleg01.R": 0.25}
    B = rig.data.bones
    a, b = B["upperleg01.R"].head_local, B["upperleg02.R"].tail_local
    ax = (a - b).normalized()
    c = b.lerp(a, 0.66)
    for h in (-0.03, 0.03):
        S = polar(tr, c, ax, V((-1, 0, 0)), 0, 360, h - 0.012, h + 0.012, 0.3)
        GEAR.add("legstrap", slab(S, 40, 2, 0.002, 0.003, close_u=True, relax=4), "webbing", weights="skin")
    p, d = polar(tr, c, ax, V((-1, -0.1, 0)), 0, 1, 0, 0.01, 0.3)(0, 0)
    base = frame_at(p, d, ax)
    piece = lambda nm, bm, mat, off: GEAR.add(nm, bm, mat, M=base @ Matrix.Translation(V(off)), weights=leg)
    piece("holster_plate", rbox((0.085, 0.008, 0.15), 0.004, 2), "polymer", (0, -0.008, 0.01))
    piece("holster", rbox((0.05, 0.036, 0.15), 0.008, 3, 1.12), "polymer", (0, -0.03, -0.005))
    piece("slide", rbox((0.03, 0.026, 0.05), 0.003, 2), "steel", (0.006, -0.03, 0.088))
    g = rbox((0.036, 0.026, 0.075), 0.006, 3)
    g.transform(Matrix.Rotation(math.radians(68), 4, "Y"))
    piece("pgrip", g, "rubber", (0.045, -0.03, 0.085))
    piece("drop", rbox((0.045, 0.006, 0.13), 0.002, 2), "webbing", (0, -0.008, 0.14))


def make_pads(body, pants, jacket, rig):
    B = rig.data.bones
    for s in "LR":
        t = bvh_of(pants, lambda c: c.x * (1 if s == "L" else -1) > 0.004)
        k = B[f"lowerleg01.{s}"].head_local + V((0, 0, -0.012))
        w = {f"upperleg02.{s}": 0.45, f"lowerleg01.{s}": 0.55}
        S = polar(t, k, V((0, 0, 1)), V((0, -1, 0)), -72, 72, -0.082, 0.082, 0.25)
        oval = lambda u, v: (0.5 + (u - 0.5) * (1 - 0.35 * abs(v - 0.5) * 2 * abs(v - 0.5) * 2), v)
        GEAR.add("knee", slab(S, 18, 14, 0.002, 0.012, relax=20, outline=oval), "nylon", weights=w)
        S = polar(t, k, V((0, 0, 1)), V((0, -1, 0)), -50, 50, -0.058, 0.058, 0.25)
        GEAR.add("kneecap", slab(S, 16, 12, 0.013, 0.010, relax=26, edge=0.7, outline=oval), "polymer", weights=w)
        for h in (-0.055, 0.06):
            S = polar(t, k, V((0, 0, 1)), V((0, -1, 0)), 0, 360, h - 0.009, h + 0.009, 0.25)
            GEAR.add("kstrap", slab(S, 36, 2, 0.002, 0.003, close_u=True, relax=5), "webbing", weights="skin")
        # cargo pocket on the outside of the thigh (left only: the holster is on the right)
        if s == "L":
            a, b = B["upperleg01.L"].head_local, B["upperleg02.L"].tail_local
            ax = (a - b).normalized()
            c = b.lerp(a, 0.5)
            S = polar(t, c, ax, V((1, -0.1, 0)), -48, 48, -0.09, 0.075, 0.3)
            GEAR.add("cargo", slab(S, 14, 12, 0.0, 0.014, relax=6, edge=0.6), "camo", weights="skin")
            S = polar(t, c, ax, V((1, -0.1, 0)), -50, 50, 0.045, 0.085, 0.3)
            GEAR.add("cargoflap", slab(S, 14, 4, 0.010, 0.007, relax=6, edge=0.5), "camo", weights="skin")
    # shoulder pockets with a velcro patch
    t = bvh_of(jacket)
    for s, sx in (("L", 1), ("R", -1)):
        a, b = B[f"upperarm02.{s}"].head_local, B[f"upperarm02.{s}"].tail_local
        ax = (a - b).normalized()
        c = a.lerp(b, 0.3)
        out = V((sx, 0, 0.9))
        S = polar(t, c, ax, out, -42, 42, -0.055, 0.045, 0.2)
        GEAR.add("armpocket", slab(S, 12, 10, 0.0, 0.007, relax=6, edge=0.6), "camo", weights="skin")
        S = polar(t, c, ax, out, -30, 30, -0.035, 0.012, 0.2)
        GEAR.add("armpatch", slab(S, 10, 5, 0.0075, 0.0018, relax=6), "patch", weights="skin")


def dress(body, rig, zmax):
    global GEAR
    B = rig.data.bones
    dom = [bz.dominant_bone(body, v) for v in body.data.vertices]
    eyeL, eyeR, mouth = bz.face_points(body)
    GEAR = Gear(body)
    # a hidden, undivided copy of the bare body is what the cloth collides with
    cuts = []
    for s, sx in (("L", 1), ("R", -1)):
        fb = B[f"lowerarm02.{s}"]
        d = (fb.tail_local - fb.head_local).normalized()
        cuts.append((fb.tail_local - d * 0.012, d, lambda c, sx=sx: c.x * sx > 0.4))
    cuts += [(V((0, 0, 0.955)), V((0, 0, -1)), lambda c: abs(c.x) < 0.25 and c.z < 1.1),
             (V((0, -0.02, 1.528)), V((0, -0.35, 1)).normalized(), lambda c: abs(c.x) < 0.12)]
    ok = ("spine", "clavicle", "shoulder", "breast", "upperarm", "lowerarm", "neck", "pelvis", "root", "wrist", "upperleg")
    jacket = region(body, lambda i, c: dom[i].startswith(ok) and c.z > 0.9, "Jacket", cuts, 1, 0.010, 6)
    drape(jacket, body, 32, 0.13, stiff=4.0)
    push_outside(jacket, body, 0.004)
    ok2 = ("pelvis", "root", "upperleg", "lowerleg", "spine05", "spine04", "foot")
    pants = region(body, lambda i, c: dom[i].startswith(ok2) and c.z > 0.08 and abs(c.x) < 0.33, "Pants",
                   [(V((0, 0, 1.02)), V((0, 0, 1)), lambda c: True), (V((0, 0, 0.17)), V((0, 0, -1)), lambda c: True)], 1, 0.014, 8)
    drape(pants, body, 32, 0.12, stiff=4.0)
    push_outside(pants, body, 0.005)
    hem(jacket); hem(pants)
    gaiter = region(body, lambda i, c: dom[i].startswith(("neck", "head", "spine01", "jaw")) and 1.44 < c.z < eyeL.z, "Gaiter",
                    [(V((0, -0.15, eyeL.z - 0.036)), V((0, -0.42, 1)).normalized(), lambda c: True),
                     (V((0, 0, 1.485)), V((0, 0, -1)), lambda c: True)], 1, 0.004, 26)
    push_outside(gaiter, body, 0.0035)
    hem(gaiter, 0.008, 0.002, 0.001)
    for ob, m in ((jacket, "camo"), (pants, "camo"), (gaiter, "knit")):
        weights_from(body, ob)
        ob["mat"] = m
    move_weights(jacket, ("wrist", "metacarpal", "finger"), "lowerarm02")      # cuffs stay with the forearm
    soft = [jacket, pants, gaiter]
    soft += make_gloves(body, rig, dom)
    soft += make_boots(body, rig, dom)
    make_vest(body, jacket, eyeL.z)
    make_belt(body, pants, rig)
    make_pads(body, pants, jacket, rig)
    make_helmet(body, eyeL.z)
    # everything under the clothes goes: it can never poke through, and there's less to draw
    bm = bmesh.new(); bm.from_mesh(body.data)
    zg = eyeL.z - 0.075
    hide = [f for f in bm.faces if (f.material_index == 0 and not (all(dom[v.index] == "head" or dom[v.index].startswith("jaw") for v in f.verts)
            and f.calc_center_median().z > zg and f.calc_center_median().z < eyeL.z + 0.06 and f.calc_center_median().y < 0.0)) or f.material_index in (2, 3)]
    bmesh.ops.delete(bm, geom=hide, context="FACES")
    bm.to_mesh(body.data); bm.free()
    return dict(soft=soft, gear=GEAR.parts, eye=eyeL.copy(), mouth=mouth, gaiter_z=eyeL.z - 0.045)
