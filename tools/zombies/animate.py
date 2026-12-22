"""
Zombie animations, written as code and baked to keyframes in Blender.

  python3 animate.py <type> <out_dir> [--sheet]

Every frame: put the hips somewhere, bend the spine / neck / head, solve the legs so
the feet stay planted (2-bone IK), solve or aim the arms, curl the fingers. Because the
feet are solved per body, the same moves fit the walker, brute and runner.

Movement notes (from animation / film references):
 - the hips lead, the rest of the body hangs and follows like dead weight; knee leads,
   foot drags behind - deliberately irregular, not a human walk cycle
 - quick snap of the forward step, weight drop, slower drag of the trailing foot
 - sloped shoulders, head lolling, eyes/head never "looking around" intelligently
 - avoid stiff Frankenstein arms; one arm reaches, one hangs limp
"""
import bpy, math, sys, os, random
from mathutils import Vector, Matrix, Quaternion

TYPE = sys.argv[1] if len(sys.argv) > 1 else "walker"
OUT = sys.argv[2] if len(sys.argv) > 2 else "/home/claude/zbuild/out"
FPS = 30

bpy.ops.wm.open_mainfile(filepath=f"{OUT}/{TYPE}.blend")
scn = bpy.context.scene
scn.render.fps = FPS
rig = bpy.data.objects["Armature"]
P = rig.pose.bones
B = rig.data.bones
for o in rig.children:
    for m in o.modifiers:
        if m.type == "ARMATURE":
            m.show_viewport = False          # posing is much faster without deforming meshes
for pb in P:
    pb.rotation_mode = "QUATERNION"

ANIM_BONES = [pb for pb in P if not pb.name.startswith("flap")]
V = Vector
STYLE = {
    "walker": dict(lean=30, slump=1.0, walk_T=1.2, heavy=1.0, run_lean=45),
    "brute":  dict(lean=24, slump=1.3, walk_T=1.45, heavy=1.5, run_lean=36),
    "runner": dict(lean=32, slump=0.8, walk_T=1.05, heavy=0.7, run_lean=50),
    "soldier": dict(lean=6, slump=0.0, walk_T=1.05, heavy=0.5, run_lean=14),
}[TYPE]


def upd():
    bpy.context.view_layer.update()


def blen(name):
    return B[name].length if name in B else 0.0


L_THIGH = blen("upperleg01.L") + blen("upperleg02.L")
L_SHIN = blen("lowerleg01.L") + blen("lowerleg02.L")
L_UARM = blen("upperarm01.L") + blen("upperarm02.L")
L_FARM = blen("lowerarm01.L") + blen("lowerarm02.L")
HIP_H = B["root"].head_local.z
ANKLE_H = B["foot.L"].head_local.z
FOOT_X = abs(B["foot.L"].head_local.x)
FOOT_Y = B["foot.L"].head_local.y
SHOULDER = {s: B[f"upperarm01.{s}"].head_local.copy() for s in "LR"}


def reset():
    for pb in P:
        pb.matrix_basis = Matrix.Identity(4)
    upd()


def rotw(name, axis, deg, pivot=None):
    """Rotate a bone (and everything under it) about a world axis."""
    if name not in P or abs(deg) < 1e-4:
        return
    pb = P[name]
    M = pb.matrix.copy()
    piv = M.translation.copy() if pivot is None else V(pivot)
    R = Matrix.Rotation(math.radians(deg), 4, V(axis).normalized())
    pb.matrix = Matrix.Translation(piv) @ R @ Matrix.Translation(-piv) @ M
    upd()


def aim(name, direction, blend=1.0):
    if name not in P:
        return
    pb = P[name]
    M = pb.matrix.copy()
    cur = (M.to_3x3() @ V((0, 1, 0))).normalized()
    want = V(direction).normalized()
    if blend < 1.0:
        want = cur.lerp(want, blend).normalized()
    q = cur.rotation_difference(want)
    head = M.translation.copy()
    pb.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ M
    upd()


def head_of(name):
    return P[name].head.copy()


def tail_of(name):
    return P[name].tail.copy()


def ik(names1, names2, root, target, pole, l1, l2):
    d = target - root
    dist = max(abs(l1 - l2) + 1e-3, min(d.length, (l1 + l2) * 0.999))
    u = d.normalized()
    cos_a = (l1 * l1 + dist * dist - l2 * l2) / (2 * l1 * dist)
    a = math.acos(max(-1.0, min(1.0, cos_a)))
    p = V(pole)
    v = (p - u * p.dot(u))
    if v.length < 1e-6:
        v = V((0, -1, 0))
    v.normalize()
    knee = root + (u * math.cos(a) + v * math.sin(a)) * l1
    for n in names1:
        aim(n, knee - root)
    for n in names2:
        aim(n, (root + u * dist) - knee)


# ---------------------------------------------------------------- body parts
def place_root(off=V(), pitch=0.0, yaw=0.0, roll=0.0, pivot=None):
    """Move/rotate the whole body. pitch + = lean forward, yaw + = turn left, roll + = lean left."""
    pb = P["root"]
    pb.matrix = Matrix.Translation(off) @ pb.matrix
    upd()
    piv = pivot if pivot is not None else head_of("root")
    rotw("root", (0, 0, 1), yaw, piv)
    rotw("root", (1, 0, 0), pitch, piv)
    rotw("root", (0, 1, 0), roll, piv)


def body_axes():
    """Current world axes of the pelvis (so spine bends stay relative to the hips)."""
    M = P["root"].matrix.to_3x3()
    rest = B["root"].matrix_local.to_3x3()
    R = M @ rest.inverted()
    return R @ V((1, 0, 0)), R @ V((0, 1, 0)), R @ V((0, 0, 1))


SPINE = [("spine05", 0.15), ("spine04", 0.2), ("spine03", 0.2), ("spine02", 0.25), ("spine01", 0.2)]


def bend_spine(pitch=0.0, yaw=0.0, roll=0.0):
    x, y, z = body_axes()
    for n, w in SPINE:
        rotw(n, z, yaw * w)
        rotw(n, x, pitch * w)
        rotw(n, y, roll * w)


def bend_neck(pitch=0.0, yaw=0.0, roll=0.0, head_pitch=0.0, head_yaw=0.0, head_roll=0.0):
    x, y, z = body_axes()
    for n in ("neck01", "neck02", "neck03"):
        rotw(n, z, yaw / 3); rotw(n, x, pitch / 3); rotw(n, y, roll / 3)
    rotw("head", z, head_yaw); rotw("head", x, head_pitch); rotw("head", y, head_roll)


_JAW_SIGN = None


def jaw(open_deg):
    global _JAW_SIGN
    if "jaw" not in P:
        return
    ax = P["head"].matrix.to_3x3() @ V((1, 0, 0))
    if _JAW_SIGN is None:
        z0 = tail_of("jaw").z
        rotw("jaw", ax, 10)
        _JAW_SIGN = 1 if tail_of("jaw").z < z0 else -1
        rotw("jaw", ax, -10)
    rotw("jaw", ax, open_deg * _JAW_SIGN)


def slump_shoulders(amount):
    for s, sx in (("L", 1), ("R", -1)):
        d = tail_of(f"clavicle.{s}") - head_of(f"clavicle.{s}")
        aim(f"clavicle.{s}", d.normalized() + V((0, -0.15, -0.35)) * amount)


def leg(side, ankle, pole_fwd=1.0, foot_pitch=0.0, foot_yaw=0.0):
    """Plant the ankle at a world point. foot_pitch + = toes down."""
    root = head_of(f"upperleg01.{side}")
    ik([f"upperleg01.{side}", f"upperleg02.{side}"], [f"lowerleg01.{side}", f"lowerleg02.{side}"],
       root, V(ankle), V((0, -pole_fwd, 0.15)), L_THIGH, L_SHIN)
    fd = V((math.sin(math.radians(foot_yaw)) * (1 if side == "L" else -1), -math.cos(math.radians(foot_pitch)),
            -math.sin(math.radians(foot_pitch)) - 0.35))
    aim(f"foot.{side}", fd)


def arm(side, hand, elbow_out=0.4, wrist_droop=40.0):
    """Hand to a world point; elbow pointing out/back."""
    sx = 1 if side == "L" else -1
    root = head_of(f"upperarm01.{side}")
    ik([f"upperarm01.{side}", f"upperarm02.{side}"], [f"lowerarm01.{side}", f"lowerarm02.{side}"],
       root, V(hand), V((sx * elbow_out, 0.6, -0.2)), L_UARM, L_FARM)
    fdir = (tail_of(f"lowerarm02.{side}") - head_of(f"lowerarm01.{side}")).normalized()
    aim(f"wrist.{side}", fdir + V((0, 0, -1)) * math.tan(math.radians(wrist_droop)) * 0.5)


def arm_fk(side, upper_dir, fore_dir, wrist_droop=40.0):
    aim(f"upperarm01.{side}", upper_dir); aim(f"upperarm02.{side}", upper_dir)
    aim(f"lowerarm01.{side}", fore_dir); aim(f"lowerarm02.{side}", fore_dir)
    aim(f"wrist.{side}", V(fore_dir).normalized() + V((0, 0, -1)) * math.tan(math.radians(wrist_droop)) * 0.5)


def fingers(side, curl):
    """Curl the fingers toward the palm (degrees per joint)."""
    k = head_of(f"finger5-1.{side}") - head_of(f"finger2-1.{side}")
    for f in range(2, 6):
        for j in range(1, 4):
            n = f"finger{f}-{j}.{side}"
            if n not in P:
                continue
            fd = (tail_of(n) - head_of(n)).normalized()
            palm = k.cross(fd) if side == "L" else fd.cross(k)
            rotw(n, fd.cross(palm), curl * (0.7 if j == 1 else 1.0))
    if f"finger1-2.{side}" in P:
        fd = (tail_of(f"finger1-2.{side}") - head_of(f"finger1-2.{side}")).normalized()
        palm = k.cross(fd) if side == "L" else fd.cross(k)
        rotw(f"finger1-2.{side}", fd.cross(palm), curl * 0.5)


def ground_fix(min_z=0.02):
    """Lift the body if any part went under the floor (death, crawl)."""
    pts = []
    for pb in P:
        if pb.name.startswith(("flap", "finger", "metacarpal", "toe", "breast")):
            continue
        pts += [pb.head, pb.tail]
    low = min(p.z for p in pts)
    if low < min_z:
        place_root(V((0, 0, min_z - low)))


# ---------------------------------------------------------------- helpers
def smooth(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def lerp(a, b, t):
    return a + (b - a) * t


def wave(t, freq=1.0, phase=0.0):
    return math.sin((t * freq + phase) * math.tau)


def noise1(t, seed=0.0):
    """Cheap smooth loop-safe noise (sum of sines on whole frequencies)."""
    return (math.sin(t * math.tau * 1 + seed) * 0.5 + math.sin(t * math.tau * 2 + seed * 1.7) * 0.3 +
            math.sin(t * math.tau * 3 + seed * 2.3) * 0.2)


def foot_cycle(p, stance, D, lift, drag=False):
    """Ankle offset (y forward-negative, z up) for gait phase p in [0,1).
    Stance: foot slides back from -D/2 to +D/2 (the body moves forward over it)."""
    p %= 1.0
    if p < stance:
        k = p / stance
        return lerp(-D / 2, D / 2, k), 0.0, 0.0
    k = (p - stance) / (1 - stance)
    if drag:
        e = smooth(k) ** 1.4                   # slow start, then a late scuff forward
        y = lerp(D / 2, -D / 2, e)
        z = lift * math.sin(k * math.pi) * 0.25
        return y, z, 35.0 * math.sin(k * math.pi)   # toes scrape the ground
    e = smooth(min(1.0, k * 1.25))             # the "snap": fast forward, then settle
    y = lerp(D / 2, -D / 2, e)
    z = lift * math.sin(min(1.0, k * 1.15) * math.pi)
    return y, z, -15.0 * math.sin(k * math.pi)


# ---------------------------------------------------------------- the animations
def walk(t, var=0):
    """var 0: shamble, left foot drags, right arm half-reaching
       var 1: heavy side-to-side lurch, both arms hanging dead
       var 2: both arms reaching for you, head jutting forward
       var 3: right leg drags instead, body twisted, left arm reaching"""
    T = STYLE["walk_T"] * (1.12 if var == 1 else 1.0)
    v = 1.05
    stance = 0.62
    D = v * T * stance
    hv = STYLE["heavy"] * (1.6 if var == 1 else 1.0)
    drag_l = var != 3
    yR, zR, pR = foot_cycle(t, stance, D, 0.11 if drag_l else 0.06, drag=not drag_l)
    yL, zL, pL = foot_cycle(t + 0.5, stance, D, 0.06 if drag_l else 0.11, drag=drag_l)
    bad_phase = 0.5 if drag_l else 0.0
    drop = 0.035 * hv * max(0.0, math.cos((t % 0.5) / 0.5 * math.pi * 2) * 0.5 + 0.5) ** 3
    bad = 0.03 * hv * smooth(1 - abs(((t + bad_phase) % 1.0) - 0.1) * 6)
    sway = math.sin(t * math.tau) * 0.035 * (1.8 if var == 1 else 1.0)
    twist = 14 if var == 3 else 0
    place_root(V((sway, 0, -(0.075 + drop + bad))), pitch=4, yaw=wave(t, 1, 0.25) * 7 + twist * 0.4,
               roll=-wave(t) * 5 * hv)
    lean = STYLE["lean"] + (8 if var == 2 else 0) + (-6 if var == 1 else 0)
    bend_spine(pitch=lean + wave(t, 2, 0.1) * 3, yaw=-wave(t, 1, 0.3) * 9 - twist, roll=wave(t, 1, 0.15) * 6 * (1.8 if var == 1 else 1.0))
    slump_shoulders(STYLE["slump"] * (1.3 if var == 1 else 1.0))
    if var == 2:
        bend_neck(pitch=-10 + wave(t, 2, 0.35) * 4, roll=6 * wave(t, 1, 0.4), head_pitch=-12, head_yaw=wave(t, 1, 0.5) * 5)
    elif var == 1:
        bend_neck(pitch=14 + wave(t, 2, 0.35) * 6, roll=-wave(t, 1, 0.45) * 28, head_pitch=6, head_roll=-wave(t, 1, 0.5) * 10)
    else:
        bend_neck(pitch=8 + wave(t, 2, 0.35) * 5, roll=(14 if var == 0 else -14) + wave(t, 1, 0.4) * 6,
                  head_pitch=-4 + wave(t, 2, 0.45) * 4, head_yaw=wave(t, 1, 0.5) * 6 + twist * 0.5, head_roll=6)
    jaw((22 if var == 2 else 9) + 7 * max(0.0, noise1(t, 1.3 + var)))
    leg("R", V((-FOOT_X - 0.02, FOOT_Y + yR, ANKLE_H + zR)), foot_pitch=pR, foot_yaw=0 if drag_l else -12)
    leg("L", V((FOOT_X + 0.03, FOOT_Y + yL, ANKLE_H + zL)), foot_pitch=pL, foot_yaw=12 if drag_l else 0)

    def reach(side, sx, ph, high=0.0):
        r = head_of(f"upperarm01.{side}")
        arm(side, r + V((-sx * 0.04, -0.4 + wave(t, 1, ph) * 0.05, -0.28 + high + wave(t, 2, ph + 0.2) * 0.04)), elbow_out=0.6, wrist_droop=35)

    def hang(side, sx, ph, amt=0.12):
        r = head_of(f"upperarm01.{side}")
        arm(side, r + V((sx * 0.08, wave(t, 1, ph) * amt, -0.6)), elbow_out=0.2, wrist_droop=20)

    if var == 0:
        reach("R", -1, 0.1); hang("L", 1, 0.6)
    elif var == 1:
        hang("R", -1, 0.15, 0.2); hang("L", 1, 0.65, 0.2)
    elif var == 2:
        reach("R", -1, 0.1, 0.1); reach("L", 1, 0.55, 0.06)
    else:
        reach("L", 1, 0.6); hang("R", -1, 0.1)
    fingers("R", 25 if var != 1 else 12); fingers("L", 15 if var not in (2, 3) else 25)


def idle(t):
    hv = STYLE["heavy"]
    place_root(V((math.sin(t * math.tau) * 0.03, 0, -0.06)), pitch=3, roll=-wave(t) * 3 * hv, yaw=wave(t, 1, 0.3) * 6)
    bend_spine(pitch=STYLE["lean"] - 4 + wave(t, 2) * 2.5, yaw=noise1(t, 0.5) * 8, roll=wave(t, 1, 0.2) * 4)
    slump_shoulders(STYLE["slump"])
    # head lolls slowly, then drops
    roll = 16 * noise1(t, 2.0)
    bend_neck(pitch=10 + 6 * noise1(t, 4.0), roll=roll, head_yaw=10 * noise1(t, 5.0), head_pitch=4 * wave(t, 2, 0.3))
    jaw(6 + 14 * max(0.0, noise1(t, 7.0)))
    leg("R", V((-FOOT_X - 0.03, FOOT_Y + 0.08, ANKLE_H)), foot_pitch=0, foot_yaw=8)
    leg("L", V((FOOT_X + 0.05, FOOT_Y - 0.12, ANKLE_H)), foot_pitch=0, foot_yaw=18)
    for s, sx, ph in (("L", 1, 0.0), ("R", -1, 0.35)):
        r = head_of(f"upperarm01.{s}")
        arm(s, r + V((sx * 0.07, -0.08 + wave(t, 1, ph) * 0.06, -0.6)), elbow_out=0.25, wrist_droop=15)
    fingers("R", 20); fingers("L", 20)


def run(t):
    v = 3.4
    T = 0.7
    stance = 0.38
    D = v * T * stance
    yR, zR, pR = foot_cycle(t, stance, D, 0.24)
    yL, zL, pL = foot_cycle(t + 0.5, stance, D, 0.24)
    # heels kick up behind during the swing
    for_r = ((t - stance) % 1.0) / (1 - stance) if (t % 1.0) >= stance else -1
    bob = 0.04 * abs(math.sin(t * math.tau))
    place_root(V((math.sin(t * math.tau) * 0.03, 0, -0.13 + bob)), pitch=6, yaw=wave(t, 1, 0.25) * 10, roll=-wave(t) * 5)
    bend_spine(pitch=STYLE["run_lean"] + wave(t, 2) * 4, yaw=-wave(t, 1, 0.25) * 16, roll=wave(t, 1) * 5)
    slump_shoulders(STYLE["slump"] * 0.6)
    bend_neck(pitch=-12, roll=8 * wave(t, 1, 0.4), head_pitch=-14 + wave(t, 2, 0.3) * 6, head_yaw=wave(t, 1) * 5)
    jaw(22 + 10 * wave(t, 2))
    leg("R", V((-FOOT_X + 0.02, FOOT_Y + yR, ANKLE_H + zR + max(0, yR) * 0.25)), foot_pitch=pR + 10, pole_fwd=1)
    leg("L", V((FOOT_X - 0.02, FOOT_Y + yL, ANKLE_H + zL + max(0, yL) * 0.25)), foot_pitch=pL + 10, pole_fwd=1)
    # arms flail forward, grabbing at you, out of sync with each other
    for s, sx, ph in (("L", 1, 0.0), ("R", -1, 0.45)):
        r = head_of(f"upperarm01.{s}")
        reach = 0.5 + 0.5 * wave(t, 1, ph)
        arm(s, r + V((sx * 0.06 - sx * 0.08 * reach, -0.25 - 0.3 * reach, -0.22 + 0.2 * reach + wave(t, 2, ph) * 0.05)),
            elbow_out=0.7, wrist_droop=10)
    fingers("R", 45); fingers("L", 45)


def plant_feet():
    leg("R", V((-FOOT_X - 0.02, FOOT_Y + 0.12, ANKLE_H)), foot_yaw=8)
    leg("L", V((FOOT_X + 0.02, FOOT_Y - 0.18, ANKLE_H)), foot_yaw=12)


def punch(t):
    """Two clawing swipes: right high-to-low, then left."""
    wind = smooth(t / 0.28)
    hit1 = smooth((t - 0.28) / 0.17)
    hit2 = smooth((t - 0.5) / 0.17)
    back = smooth((t - 0.72) / 0.28)
    lean = STYLE["lean"] + lerp(-6, 0, 1) * wind + 22 * hit1 * (1 - back) + 4 * hit2 * (1 - back) - 10 * back * 0
    place_root(V((0, -0.08 * hit1 * (1 - back), -0.08 - 0.04 * hit1 * (1 - back))), pitch=4)
    bend_spine(pitch=lean - 8 * wind * (1 - hit1), yaw=(14 * wind - 30 * hit1 + 30 * hit2) * (1 - back))
    slump_shoulders(STYLE["slump"] * (1 - hit1 * 0.5))
    bend_neck(pitch=-10 * hit1 * (1 - back), roll=10, head_pitch=-12 * hit1 * (1 - back))
    jaw(10 + 32 * max(hit1 * (1 - hit2 * 0.5), hit2) * (1 - back))
    plant_feet()
    rR = head_of("upperarm01.R")
    up = V((-0.15, 0.05, 0.35))
    down = V((0.18, -0.55, -0.25))
    rest = V((0.02, -0.38, -0.3))
    hand = rest.lerp(up, wind).lerp(down, hit1).lerp(rest, back)
    arm("R", rR + hand, elbow_out=0.8, wrist_droop=-10 * hit1)
    rL = head_of("upperarm01.L")
    upL = V((0.12, 0.0, 0.25))
    downL = V((-0.2, -0.55, -0.2))
    restL = V((0.08, 0.0, -0.6))
    handL = restL.lerp(upL, smooth((t - 0.2) / 0.3)).lerp(downL, hit2).lerp(restL, back)
    arm("L", rL + handL, elbow_out=0.7, wrist_droop=0)
    fingers("R", 55); fingers("L", 55)


def run_attack(t):
    """Lunging grab: both arms shoot out, pull in, bite."""
    reach = smooth(t / 0.3) * (1 - smooth((t - 0.55) / 0.3))
    bite = smooth((t - 0.35) / 0.15) * (1 - smooth((t - 0.75) / 0.25))
    place_root(V((0, -0.15 * reach, -0.12 - 0.05 * reach)), pitch=6)
    bend_spine(pitch=STYLE["run_lean"] + 8 * reach + 10 * bite)
    slump_shoulders(STYLE["slump"] * 0.4)
    bend_neck(pitch=-15 * reach + 15 * bite, head_pitch=-10 * reach + 10 * bite)
    jaw(15 + 35 * bite)
    plant_feet()
    for s, sx in (("L", 1), ("R", -1)):
        r = head_of(f"upperarm01.{s}")
        out = V((-sx * 0.1, -0.62, 0.05))
        pull = V((-sx * 0.12, -0.3, -0.05))
        rest = V((sx * 0.05, -0.3, -0.35))
        h = rest.lerp(out, reach).lerp(pull, bite)
        arm(s, r + h, elbow_out=0.6, wrist_droop=-5)
    fingers("R", 60); fingers("L", 60)


def hit_react(t):
    k = smooth(t / 0.18) * (1 - smooth((t - 0.25) / 0.75))
    place_root(V((0, 0.06 * k, -0.07)), pitch=-6 * k, yaw=8 * k)
    bend_spine(pitch=STYLE["lean"] - 22 * k, yaw=10 * k, roll=-6 * k)
    slump_shoulders(STYLE["slump"])
    bend_neck(pitch=-18 * k, roll=10 + 10 * k, head_pitch=-14 * k)
    jaw(10 + 25 * k)
    plant_feet()
    for s, sx in (("L", 1), ("R", -1)):
        r = head_of(f"upperarm01.{s}")
        rest = V((sx * 0.07, -0.1, -0.58))
        fl = V((sx * 0.35, 0.05, -0.3))
        arm(s, r + rest.lerp(fl, k), elbow_out=0.4)
    fingers("R", 30); fingers("L", 30)


def death(t):
    """Knees buckle, the body pitches forward onto the ground, limbs go slack."""
    buckle = smooth(t / 0.3)
    fall = smooth((t - 0.22) / 0.45) ** 1.3
    settle = smooth((t - 0.67) / 0.25)
    # buckle: hips drop, knees go forward (legs posed with IK while still standing)
    place_root(V((0, -0.05 * buckle, -0.38 * buckle)), pitch=0)
    # legs: knees bend as it buckles, then straighten out behind it as it hits the ground
    bend = buckle * (1 - fall * 0.9)
    if fall < 0.02:
        leg("R", V((-FOOT_X, FOOT_Y + 0.05, ANKLE_H)), foot_pitch=0)
        leg("L", V((FOOT_X, FOOT_Y - 0.05, ANKLE_H)), foot_pitch=0)
    else:
        for s, sx in (("L", 1), ("R", -1)):
            th = V((sx * 0.08 * fall, -0.75 * bend, -1)); sh = V((sx * 0.04 * fall, 0.85 * bend, -1))
            aim(f"upperleg01.{s}", th); aim(f"upperleg02.{s}", th)
            aim(f"lowerleg01.{s}", sh); aim(f"lowerleg02.{s}", sh)
            aim(f"foot.{s}", V((sx * 0.3 * fall, -0.6 + 0.9 * fall, -0.5)))
    # fall forward about the knees
    knees = (head_of("lowerleg01.L") + head_of("lowerleg01.R")) / 2
    rotw("root", (1, 0, 0), 82 * fall, knees)
    bend_spine(pitch=STYLE["lean"] * (1 - fall) + 10 * buckle * (1 - fall), roll=-8 * fall, yaw=12 * settle)
    bend_neck(pitch=25 * (1 - fall) - 20 * fall, roll=10, head_yaw=-55 * settle, head_roll=20 * fall)
    jaw(12 + 18 * buckle)
    # arms: flop out to the sides as it lands
    for s, sx in (("L", 1), ("R", -1)):
        up_ = V((sx * (0.3 + 0.6 * fall), -0.2 - 0.3 * fall, -1 + fall))
        aim(f"upperarm01.{s}", up_); aim(f"upperarm02.{s}", up_)
        fo = V((sx * 0.2, -0.6, -0.8 + 0.5 * fall))
        aim(f"lowerarm01.{s}", fo); aim(f"lowerarm02.{s}", fo)
    fingers("R", 20); fingers("L", 20)
    ground_fix(0.03 + 0.01 * (1 - settle))


def crawl(t):
    """Face-down crawl (also used to climb through vents): arms pull, legs drag."""
    place_root(V((0, 0, -0.55)), pitch=78, roll=wave(t) * 6, yaw=wave(t, 1, 0.25) * 6)
    bend_spine(pitch=-12 + wave(t, 2) * 3, yaw=-wave(t) * 10, roll=wave(t, 1, 0.25) * 6)
    bend_neck(pitch=-35, head_pitch=-25 + wave(t, 2, 0.3) * 5, roll=5 * wave(t))
    jaw(14 + 10 * max(0.0, noise1(t, 3.0)))
    for s, sx in (("L", 1), ("R", -1)):
        th = V((sx * 0.12, 0.6, -0.35)); sh = V((sx * 0.08, 1.0, 0.1 + 0.15 * wave(t, 1, 0.3 if s == "L" else 0.8)))
        aim(f"upperleg01.{s}", th); aim(f"upperleg02.{s}", th)
        aim(f"lowerleg01.{s}", sh); aim(f"lowerleg02.{s}", sh)
        aim(f"foot.{s}", V((0, 0.6, -0.8)))
    ground_fix(0.04)
    # hands: reach ahead, plant, pull back (alternating)
    for s, sx, ph in (("L", 1, 0.0), ("R", -1, 0.5)):
        p = (t + ph) % 1.0
        r = head_of(f"upperarm01.{s}")
        if p < 0.55:          # planted and pulling: hand slides back along the floor
            k = p / 0.55
            hand = V((r.x + sx * 0.12, r.y - 0.5 + 0.55 * k, 0.05))
        else:                 # lift and reach forward
            k = (p - 0.55) / 0.45
            hand = V((r.x + sx * 0.12, r.y + 0.05 - 0.55 * smooth(k), 0.05 + 0.15 * math.sin(k * math.pi)))
        arm(s, hand, elbow_out=0.9, wrist_droop=-30)
    fingers("R", 40); fingers("L", 40)


def rifle_arms(t=0.0, bob=0.0):
    """Holding a rifle at the ready: right hand at the grip by the chest, left hand forward under it."""
    rR = head_of("upperarm01.R")
    rL = head_of("upperarm01.L")
    fwd = V((0, -1, 0))
    grip = rR + V((0.14, -0.17, -0.2 + bob))
    fore = grip + V((0.05, -0.17, 0.07))
    arm("R", grip, elbow_out=0.9, wrist_droop=0)
    arm("L", fore, elbow_out=0.7, wrist_droop=-10)
    fingers("R", 55); fingers("L", 45)


def s_idle(t):
    place_root(V((0, 0, -0.02)), roll=wave(t) * 1.0)
    bend_spine(pitch=STYLE["lean"] + wave(t, 2) * 1.2, yaw=-14)
    bend_neck(pitch=-4, head_yaw=12 + wave(t, 1, 0.3) * 3)
    leg("R", V((-FOOT_X - 0.03, FOOT_Y + 0.1, ANKLE_H)), foot_yaw=10)
    leg("L", V((FOOT_X + 0.02, FOOT_Y - 0.12, ANKLE_H)), foot_yaw=14)
    rifle_arms(t, wave(t, 2) * 0.006)


def s_walk(t):
    """Combat jog (the game's normal move speed, 4.6 m/s)."""
    T = 0.72
    v = 4.6
    stance = 0.23
    D = v * T * stance
    yR, zR, pR = foot_cycle(t, stance, D, 0.17)
    yL, zL, pL = foot_cycle(t + 0.5, stance, D, 0.17)
    bob = 0.04 * abs(math.sin(t * math.tau))
    place_root(V((math.sin(t * math.tau) * 0.02, 0, -0.06 + bob)), pitch=3, yaw=wave(t, 1, 0.25) * 6, roll=-wave(t) * 2)
    bend_spine(pitch=STYLE["lean"] + 6, yaw=-wave(t, 1, 0.25) * 7)
    bend_neck(pitch=-5)
    leg("R", V((-FOOT_X + 0.02, FOOT_Y + yR, ANKLE_H + zR + max(0, yR) * 0.25)), foot_pitch=pR + 5)
    leg("L", V((FOOT_X - 0.02, FOOT_Y + yL, ANKLE_H + zL + max(0, yL) * 0.25)), foot_pitch=pL + 5)
    rifle_arms(t, -bob * 0.4)


def s_run(t):
    """Sprint (7 m/s), rifle held low across the body."""
    v = 7.0
    T = 0.62
    stance = 0.19
    D = v * T * stance
    yR, zR, pR = foot_cycle(t, stance, D, 0.22)
    yL, zL, pL = foot_cycle(t + 0.5, stance, D, 0.22)
    bob = 0.05 * abs(math.sin(t * math.tau))
    place_root(V((math.sin(t * math.tau) * 0.025, 0, -0.08 + bob)), pitch=4, yaw=wave(t, 1, 0.25) * 8, roll=-wave(t) * 3)
    bend_spine(pitch=STYLE["run_lean"], yaw=-wave(t, 1, 0.25) * 10)
    bend_neck(pitch=-16)
    leg("R", V((-FOOT_X + 0.02, FOOT_Y + yR, ANKLE_H + zR + max(0, yR) * 0.3)), foot_pitch=pR + 8)
    leg("L", V((FOOT_X - 0.02, FOOT_Y + yL, ANKLE_H + zL + max(0, yL) * 0.3)), foot_pitch=pL + 8)
    rifle_arms(t, -bob * 0.3)


def s_crouch(t):
    """Low on the back knee, gun up."""
    place_root(V((0, 0.02, -0.40)), pitch=6, roll=wave(t) * 0.8)
    bend_spine(pitch=14 + wave(t, 2) * 1.2, yaw=-10)
    bend_neck(pitch=-10, head_yaw=8 + wave(t, 1, 0.3) * 3)
    leg("R", V((-FOOT_X - 0.05, FOOT_Y + 0.30, ANKLE_H + 0.07)), foot_yaw=12, foot_pitch=42)
    leg("L", V((FOOT_X + 0.03, FOOT_Y - 0.20, ANKLE_H)), foot_yaw=10)
    rifle_arms(t, wave(t, 2) * 0.006)


def s_crouch_walk(t):
    """Creeping forward at crouch speed (2.5 m/s)."""
    T, v, stance = 0.80, 2.5, 0.42
    D = v * T * stance
    yR, zR, pR = foot_cycle(t, stance, D, 0.10)
    yL, zL, pL = foot_cycle(t + 0.5, stance, D, 0.10)
    bob = 0.02 * abs(math.sin(t * math.tau))
    place_root(V((math.sin(t * math.tau) * 0.02, 0, -0.34 + bob)), pitch=10, yaw=wave(t, 1, 0.25) * 5, roll=-wave(t) * 2)
    bend_spine(pitch=20, yaw=-8 - wave(t, 1, 0.25) * 5)
    bend_neck(pitch=-16, head_yaw=6)
    leg("R", V((-FOOT_X - 0.01, FOOT_Y + yR, ANKLE_H + zR)), foot_pitch=pR + 5)
    leg("L", V((FOOT_X + 0.01, FOOT_Y + yL, ANKLE_H + zL)), foot_pitch=pL + 5)
    rifle_arms(t, -bob * 0.4)


def s_down(t):
    """Downed: on both knees, folded over, one hand on the wound and one on the ground."""
    br = wave(t, 2)
    place_root(V((0, 0.10, -0.47)), pitch=16 + br * 1.0, roll=5 + wave(t) * 1.5)
    bend_spine(pitch=30 + br * 2.0, yaw=8, roll=4)
    bend_neck(pitch=14, head_pitch=8 + br * 2, head_roll=6 + wave(t, 1, 0.2) * 3)
    for s, sx in (("R", -1), ("L", 1)):
        leg(s, V((sx * (FOOT_X + 0.03), FOOT_Y + 0.42, ANKLE_H + 0.02)), pole_fwd=1.0, foot_pitch=80)
    sh = head_of("upperarm01.L")
    arm("L", V((sh.x + 0.06, sh.y - 0.16, 0.13)), elbow_out=0.8, wrist_droop=-30)
    c = head_of("spine03")
    arm("R", c + V((-0.02, -0.20, 0.0)), elbow_out=1.0, wrist_droop=0)
    fingers("R", 25); fingers("L", 12)


ANIMS = [
    # name, function, seconds, loop
    ("Idle", idle, 3.0, True),
    ("Walk", walk, STYLE["walk_T"], True),
    ("Walk2", lambda t: walk(t, 1), STYLE["walk_T"] * 1.12, True),
    ("Walk3", lambda t: walk(t, 2), STYLE["walk_T"], True),
    ("Walk4", lambda t: walk(t, 3), STYLE["walk_T"], True),
    ("Run", run, 0.7, True),
    ("Punch", punch, 1.0, False),
    ("Run_Attack", run_attack, 0.8, False),
    ("HitReact", hit_react, 0.45, False),
    ("Death", death, 1.6, False),
    ("Crawl", crawl, 1.2, True),
]


def bake(name, fn, secs, loop):
    """Pose every frame with no action attached (so nothing re-applies old keys
    while posing), remember the results, then write them all as keyframes."""
    n = max(2, round(secs * FPS))
    rig.animation_data_create()
    rig.animation_data.action = None
    for tr in rig.animation_data.nla_tracks:
        tr.mute = True                       # earlier animations must not play underneath
    frames = []
    for f in range(n + 1):
        t = f / n
        if loop:
            t = t % 1.0 if f < n else 0.0
        reset()
        fn(t)
        frames.append({pb.name: (pb.rotation_quaternion.copy(), pb.location.copy()) for pb in ANIM_BONES})
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data.action = act
    prev = {}
    for f, pose in enumerate(frames):
        for pb in ANIM_BONES:
            q, loc = pose[pb.name]
            if pb.name in prev and prev[pb.name].dot(q) < 0:
                q = -q
            prev[pb.name] = q
            pb.rotation_quaternion = q
            pb.keyframe_insert("rotation_quaternion", frame=f + 1)
            if pb.name == "root":
                pb.location = loc
                pb.keyframe_insert("location", frame=f + 1)
    tr = rig.animation_data.nla_tracks.new()
    tr.name = name
    tr.strips.new(name, 1, act)
    tr.mute = True
    rig.animation_data.action = None
    print("ANIM", name, n + 1, "frames")


def contact_sheet(names, frames_each=6):
    """Low-res renders of a few frames per animation, for checking by eye."""
    for o in rig.children:
        for m in o.modifiers:
            if m.type == "ARMATURE":
                m.show_viewport = True
    s = bpy.context.scene
    s.render.engine = "CYCLES"; s.cycles.device = "CPU"; s.cycles.samples = 6; s.cycles.use_denoising = False
    s.render.resolution_x, s.render.resolution_y = 300, 420
    s.view_settings.view_transform = "Standard"
    if s.world is None:
        w = bpy.data.worlds.new("W"); s.world = w
    s.world.use_nodes = True
    s.world.node_tree.nodes["Background"].inputs[0].default_value = (0.5, 0.52, 0.55, 1)
    s.world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    sun = bpy.data.lights.new("S", "SUN"); sun.energy = 3.0
    so = bpy.data.objects.new("S", sun); s.collection.objects.link(so); so.rotation_euler = (0.7, 0.2, 0.5)
    cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); s.collection.objects.link(cam); s.camera = cam
    cd.lens = 42
    import numpy as np
    from PIL import Image
    rows = []
    for name in names:
        act = bpy.data.actions[name]
        rig.animation_data.action = act
        for tr in rig.animation_data.nla_tracks:
            tr.mute = True
        s.frame_set(int(act.frame_range[0]) + 1); s.frame_set(int(act.frame_range[0]))
        f0, f1 = act.frame_range
        row = []
        for i in range(frames_each):
            fr = int(f0 + (f1 - f0) * i / frames_each)
            s.frame_set(fr)
            side = "--side" in sys.argv
            cam.location = V((2.7, -0.2, 0.9)) if side else V((1.25, -2.25, 1.15))
            if name in ("Death", "Crawl"):
                cam.location = V((2.4, -2.0, 1.6))
            cam.rotation_euler = (V((0, -0.1, 0.8 if name not in ("Death", "Crawl") else 0.3)) - cam.location).to_track_quat("-Z", "Y").to_euler()
            s.render.filepath = f"/tmp/cs_{name}_{i}.png"
            bpy.ops.render.render(write_still=True)
            row.append(Image.open(s.render.filepath).convert("RGB"))
        rows.append(row)
    W, H = 300, 420
    sheet = Image.new("RGB", (W * frames_each, H * len(rows)))
    for r, row in enumerate(rows):
        for c, im in enumerate(row):
            sheet.paste(im, (c * W, r * H))
    sheet.save(f"{OUT}/{TYPE}_sheet_{'_'.join(names)}{'_side' if '--side' in sys.argv else ''}.png")


if TYPE == "soldier":
    ANIMS = [("Idle", s_idle, 3.0, True), ("Walk", s_walk, 0.72, True), ("Run", s_run, 0.62, True),
             ("Crouch", s_crouch, 3.0, True), ("CrouchWalk", s_crouch_walk, 0.80, True), ("Down", s_down, 2.6, True)]
only = [a for a in sys.argv[3:] if not a.startswith("--")]
for name, fn, secs, loop in ANIMS:
    if only and name not in only:
        continue
    bake(name, fn, secs, loop)
reset()
for o in rig.children:
    for m in o.modifiers:
        if m.type == "ARMATURE":
            m.show_viewport = True
bpy.ops.wm.save_as_mainfile(filepath=f"{OUT}/{TYPE}_anim.blend")
if "--sheet" in sys.argv:
    contact_sheet(only or ["Walk", "Run"], 6)
