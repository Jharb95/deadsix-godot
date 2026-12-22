"""
First-person arms for DEAD SIX, posed around each kind of grip and baked to static meshes.

  python3 build_fparms.py <out_dir> <dest.glb> [--render]

Uses the soldier built by build_zombie.py (same skin, same jacket sleeves). For every
grip: place the body where the player's shoulders are, reach each arm to its grip
(2-bone IK), turn the hand so the palm faces the grip, curl every finger joint until it
touches the grip, then cut the arm out (hand + sleeve) as a mesh whose origin is the
grip's centre. All grip numbers are in Godot's gun space (x right, y up, -z forward).
"""
import bpy, bmesh, math, sys
from mathutils import Vector as V, Matrix, Quaternion

OUT = sys.argv[1] if len(sys.argv) > 1 else "/home/claude/zbuild/out"
DEST = sys.argv[2] if len(sys.argv) > 2 else "/home/claude/zbuild/glb/fp_arms.glb"
bpy.ops.wm.open_mainfile(filepath=f"{OUT}/soldier.blend")
scn = bpy.context.scene
rig = bpy.data.objects["Armature"]
P = rig.pose.bones
B = rig.data.bones
body = bpy.data.objects["Zombie"]
sleeves = bpy.data.objects.get("Shirt")


def g2b(v):
    v = V(v)
    return V((v.x, -v.z, v.y))


def upd():
    bpy.context.view_layer.update()


def head_of(n):
    return P[n].head.copy()


def tail_of(n):
    return P[n].tail.copy()


def reset():
    for pb in P:
        pb.matrix_basis = Matrix.Identity(4)
    upd()


def rot_bone(name, R, pivot=None):
    pb = P[name]
    M = pb.matrix.copy()
    piv = M.translation.copy() if pivot is None else V(pivot)
    pb.matrix = Matrix.Translation(piv) @ R.to_4x4() @ Matrix.Translation(-piv) @ M
    upd()


def aim(name, d):
    pb = P[name]
    M = pb.matrix.copy()
    cur = (M.to_3x3() @ V((0, 1, 0))).normalized()
    q = cur.rotation_difference(V(d).normalized())
    rot_bone(name, q.to_matrix())


def blen(n):
    return B[n].length


def ik_arm(side, target, pole):
    root = head_of(f"upperarm01.{side}")
    l1 = blen(f"upperarm01.{side}") + blen(f"upperarm02.{side}")
    l2 = blen(f"lowerarm01.{side}") + blen(f"lowerarm02.{side}")
    d = target - root
    dist = max(abs(l1 - l2) + 1e-3, min(d.length, (l1 + l2) * 0.995))
    u = d.normalized()
    a = math.acos(max(-1, min(1, (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist))))
    v = V(pole) - u * V(pole).dot(u)
    v.normalize()
    elbow = root + (u * math.cos(a) + v * math.sin(a)) * l1
    for n in (f"upperarm01.{side}", f"upperarm02.{side}"):
        aim(n, elbow - root)
    for n in (f"lowerarm01.{side}", f"lowerarm02.{side}"):
        aim(n, (root + u * dist) - elbow)


def hand_frame(side):
    idx = head_of(f"finger2-1.{side}")
    pky = head_of(f"finger5-1.{side}")
    wr = head_of(f"wrist.{side}")
    knuck = (idx + pky) / 2
    F = (knuck - wr).normalized()                  # wrist -> knuckles
    K = (idx - pky).normalized()                   # pinky -> index
    k = -K
    palm = k.cross(F) if side == "L" else F.cross(k)
    palm = (palm - F * palm.dot(F)).normalized()
    pts = [head_of(f"finger{f}-1.{side}") for f in range(2, 6)] + [wr]
    pc = sum(pts, V()) / len(pts)
    pc = pc * 0.6 + knuck * 0.4
    return K, palm, pc


def frame(a, b):
    """Orthonormal basis (columns) from a main axis a and a second axis b."""
    a = a.normalized()
    b = (b - a * b.dot(a)).normalized()
    c = a.cross(b)
    return Matrix((a, b, c)).transposed()


def dist_to_axis(p, C, A):
    d = p - C
    return (d - A * d.dot(A)).length


def wrap_fingers(side, C, A, r, trigger=False, thumb_wrap=True):
    for f in range(2, 6):
        for j in range(1, 4):
            n = f"finger{f}-{j}.{side}"
            if n not in P:
                continue
            if trigger and f == 2:
                ang = {1: 12, 2: 38, 3: 25}[j]   # index finger resting on the trigger
                K, palm, _ = hand_frame(side)
                fd = (tail_of(n) - head_of(n)).normalized()
                rot_bone(n, Matrix.Rotation(math.radians(ang), 3, fd.cross(palm)))
                continue
            target = r + (0.0085 if j < 3 else 0.007)
            for _ in range(45):
                if dist_to_axis(tail_of(n), C, A) <= target:
                    break
                K, palm, _ = hand_frame(side)
                fd = (tail_of(n) - head_of(n)).normalized()
                rot_bone(n, Matrix.Rotation(math.radians(3.0), 3, fd.cross(palm)))
    if thumb_wrap:
        for j in (2, 3):
            n = f"finger1-{j}.{side}"
            if n not in P:
                continue
            for _ in range(30):
                tl = tail_of(n)
                if dist_to_axis(tl, C, A) <= r + 0.009:
                    break
                hd = head_of(n)
                d = tl - C
                toward = -(d - A * d.dot(A)).normalized()
                fd = (tl - hd).normalized()
                ax = fd.cross(toward)
                if ax.length < 1e-4:
                    break
                rot_bone(n, Matrix.Rotation(math.radians(3.0), 3, ax.normalized()))


def grip_hand(side, C, A, Nd, r, pole, trigger=False, thumb=True, roll_out=0.0):
    """Hand `side` grips a cylinder (centre C, axis A, radius r); Nd = palm -> axis direction."""
    want = frame(A, Nd)
    W = None
    for it in range(5):
        K, palm, pc = hand_frame(side)
        if W is None:
            R = want @ frame(K, palm).inverted()
            rot_bone(f"wrist.{side}", R)
            W = P[f"wrist.{side}"].matrix.to_3x3().copy()
            K, palm, pc = hand_frame(side)
        goal = C - Nd.normalized() * (r + 0.016)
        shift = goal - pc
        if shift.length < 0.002 and it > 0:
            break
        ik_arm(side, head_of(f"wrist.{side}") + shift, pole)
        # keep the hand's orientation fixed in the world while the arm moves
        M = P[f"wrist.{side}"].matrix.copy()
        newM = Matrix.Translation(M.translation) @ W.to_4x4()
        P[f"wrist.{side}"].matrix = newM
        upd()
    wrap_fingers(side, C, A, r, trigger=trigger, thumb_wrap=thumb)


def place_body(eye):
    """Move the whole body so its eyes sit at `eye` (Blender coords)."""
    reset()
    h = B["head"]
    eyes_rest = h.head_local + V((0, -0.07, 0.06))
    off = eye - eyes_rest
    P["root"].matrix = Matrix.Translation(off) @ P["root"].matrix
    upd()


ARM_BONES = ("shoulder01", "upperarm", "lowerarm", "wrist", "finger", "metacarpal")


def cut_arm(side, C, name, keep_dist=0.62):
    """Evaluated (posed) arm of `side` from body + sleeve, moved so C is the origin."""
    deps = bpy.context.evaluated_depsgraph_get()
    bm_out = bmesh.new()
    mats = []
    uv_out = bm_out.loops.layers.uv.new("UV")
    for src in (body, sleeves):
        if src is None:
            continue
        ev = src.evaluated_get(deps)
        me = ev.to_mesh()
        gnames = {g.index: g.name for g in src.vertex_groups}
        dom = []
        for v in src.data.vertices:     # dominant bone from the source (rest) data
            best, bw = "", 0.0
            for g in v.groups:
                if g.weight > bw:
                    best, bw = gnames[g.group], g.weight
            dom.append(best)
        keep_v = [d.startswith(ARM_BONES) and d.endswith("." + side) for d in dom]
        hand = head_of(f"wrist.{side}")
        mat_base = len(mats)
        for m in src.data.materials:
            mats.append(m)
        uvl = me.uv_layers.active
        vmap = {}
        for p in me.polygons:
            if src is body and p.material_index != 0:
                continue
            if not all(keep_v[i] for i in p.vertices):
                continue
            if any((me.vertices[i].co - hand).length > keep_dist for i in p.vertices):
                continue
            vs = []
            for i in p.vertices:
                if i not in vmap:
                    vmap[i] = bm_out.verts.new(me.vertices[i].co - C)
                vs.append(vmap[i])
            try:
                f = bm_out.faces.new(vs)
            except ValueError:
                continue
            f.material_index = mat_base + p.material_index
            f.smooth = True
            for li, loop in zip(p.loop_indices, f.loops):
                loop[uv_out].uv = uvl.data[li].uv
        ev.to_mesh_clear()
    me_out = bpy.data.meshes.new(name)
    bm_out.to_mesh(me_out)
    bm_out.free()
    for m in mats:
        me_out.materials.append(m)
    ob = bpy.data.objects.new(name, me_out)
    return ob


# ------------------------------------------------------------------ the grips (gun space)
# camera/eye relative to the gun grip, from the game's hip position (HIP_POS)
G = lambda x, y, z: g2b((x, y, z))
pieces = []


def tilt(deg):
    """Pistol-grip axis: up, with the top tipped forward."""
    a = math.radians(deg)
    return G(0, math.cos(a), -math.sin(a))


def build(name_r, name_l, eye_from_grip, grip_tilt, left_C, left_kind, r_pole, l_pole, knife=False):
    C_R = G(0, 0, 0)
    place_body(G(*eye_from_grip))
    if knife:
        A = G(0, 0.12, -1).normalized()
        grip_hand("R", C_R, A, G(-1, 0, 0.15).normalized(), 0.014, G(*r_pole), trigger=False)
    else:
        A = tilt(grip_tilt)
        grip_hand("R", C_R, A, G(-0.45, 0, -0.9).normalized(), 0.015, G(*r_pole), trigger=True)
    ob = cut_arm("R", C_R, name_r, keep_dist=0.36)
    pieces.append(ob)
    if name_l:
        C_L = G(*left_C)
        # like real first-person arms: the support arm comes from lower and further out,
        # so the forearm angles down and away instead of pointing back at the camera
        P["root"].matrix = Matrix.Translation(G(-0.07, -0.17, 0.02)) @ P["root"].matrix
        upd()
        if left_kind == "fore":      # under a handguard, fingers up the right side
            grip_hand("L", C_L, G(0, 0, -1), G(0.45, 1, 0).normalized(), 0.022, G(*l_pole), trigger=False)
        else:                        # pistol support hand wrapped round the right fist
            grip_hand("L", C_L, tilt(grip_tilt), G(1, 0, -0.35).normalized(), 0.03, G(*l_pole), trigger=False)
        pieces.append(cut_arm("L", C_L, name_l, keep_dist=0.24))


EYE = (-0.115, 0.125, 0.27)          # eye position seen from the grip (hip fire)
build("R_rifle", "L_rifle", EYE, 18, (0.0, 0.035, -0.3), "fore", (1, -1.2, 0.3), (-0.35, -1.6, -0.1))
build("R_pistol", "L_pistol", (-0.1, 0.105, 0.3), 16, (-0.03, -0.01, 0.0), "cup", (0.8, -1.3, 0.2), (-0.8, -1.3, 0.2))
build("R_knife", None, (-0.12, 0.17, 0.3), 0, None, None, (0.6, -1.4, 0.4), None, knife=True)

for o in list(scn.objects):
    o.hide_set(False)
for o in list(bpy.data.objects):
    if o not in pieces:
        bpy.data.objects.remove(o)
for ob in pieces:
    scn.collection.objects.link(ob)
    print("PIECE", ob.name, len(ob.data.vertices), "verts")

if "--render" in sys.argv:
    import os
    bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/fp_arms.blend")
bpy.ops.export_scene.gltf(filepath=DEST, export_format="GLB", export_image_format="JPEG", export_jpeg_quality=88,
                          export_yup=True, export_apply=False, export_animations=False)
print("EXPORTED", DEST)
