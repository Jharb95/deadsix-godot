"""
Works out how a bare hand's thumb and trigger finger sit on every gun, against the gun's real shape.

  python bare_hands.py all <unity/Assets/Resources> [--look=<dir>] [--only=glock,jericho]
  python bare_hands.py <arms.gltf> <gun.gltf> <grips.json> <gun id> <out prefix> [fit=<file.json>] [views=left,ref,aim] [curl=1.6] [other=L] [arm=<file>] ...

The grips (solve_grips.py, grips.json) were fitted to a gloved hand that keeps its first finger straight along the frame and
its thumb up beside it. A bare hand has its finger on the trigger and its thumb wrapped round the grip, and how far each has
to turn for that depends on the gun and on the size of the hand. This poses the hand exactly as ArmBones.Reach does in the
game (ArmIK.cs: keep the two in step), tries the turns out, and keeps the ones where the pad of the first finger is on the
front of the trigger and the thumb lies on the grip without going into it or into the other fingers.

"all" does every gun for the man's and the woman's arms and writes Data/bare_hands.json: for each gun, for the man's hand
("big") and for the woman's ("small"): thumb in, thumb down, and the three joints of the trigger finger,
in degrees; and how far the whole hand is turned about the grip ("turn", about the line through "about" that runs along "way"). --look also renders each hand from the left and from behind.
"""
import bpy, sys, json, math, os, subprocess
from mathutils import Matrix, Vector, Quaternion as BQ
from mathutils.bvhtree import BVHTree
a = sys.argv[1:]
PISTOLS = ("glock", "jericho")
# as SoldierBody.BareCurl, BareCurlPistol and BareClose
CURL, CURL_PISTOL, CLOSE = 1.6, 1.6, 0.02
# A pistol's grip was fitted with the hand far round its right side: with the wrist straight, the forearm would come from the
# left of the gun, and with the arm where it really is the wrist was bent as far as it goes. A bare hand is turned this many
# degrees about the grip, so the forearm runs back along the gun more, and the heel of the hand still covers the backstrap.
TURN_PISTOL = 12.0

if a[0] == "all":
    res = os.path.abspath(a[1])
    look = next((x[7:] for x in a if x.startswith("--look=")), None)
    guns = [x["id"] for x in json.load(open(res + "/Data/grips.json"))["guns"]
            if any(p["which"] == "R" for p in x["poses"]) and os.path.exists("%s/Guns/%s.gltf" % (res, x["id"]))
            and "Trigger" in open("%s/Guns/%s.gltf" % (res, x["id"])).read()]
    only = next((x[7:].split(",") for x in a if x.startswith("--only=")), None)
    was = {x["id"]: x for x in json.load(open(res + "/Data/bare_hands.json"))["guns"]} if only else {}
    out = []
    for gid in guns:
        if only and gid not in only:
            out.append(was[gid])
            continue
        row = {"id": gid}
        for body, size in (("man", "big"), ("woman", "small")):
            tmp = "%s/Data/_fit.json" % res
            curl = CURL_PISTOL if gid in PISTOLS else CURL
            turn = TURN_PISTOL if gid in PISTOLS else 0.0
            cmd = [sys.executable, __file__, "%s/Characters/%s_arms.gltf" % (res, body), "%s/Guns/%s.gltf" % (res, gid),
                   res + "/Data/grips.json", gid, "%s/%s_%s" % (look or ".", body, gid), "fit=" + tmp, "curl=%s" % curl, "turn=%s" % turn,
                   "views=" + ("left,ref" if look else "none")]
            subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL)
            fit = json.load(open(tmp)); os.remove(tmp)
            row[size] = fit["thumb"] + fit["hook"]
            row.update(turn=turn, about=fit["about"], way=fit["way"])
            print(gid, body, row[size], flush=True)
        out.append(row)
    with open(res + "/Data/bare_hands.json", "w", newline="\n") as f:
        f.write('{"guns":[\n' + ",\n".join(json.dumps(r, separators=(",", ":")) for r in out) + "\n]}\n")
    sys.exit(0)

ARMS, GUN, GRIPS, GID, OUT = a[:5]
OUT = os.path.abspath(OUT)
P = dict(curl=CURL, close=CLOSE, trigger=1.0, turn=0.0, side="R", views="ref,aim,left", other="", ocurl=CURL, oclose=CLOSE, omove="0,0,0")
STR = ("side", "views", "hook", "thumb", "indexin", "fit", "other", "omove", "arm")
for kv in a[5:]:
    k, v = kv.split("="); P[k] = v if k in STR else float(v)
S = P["side"]
# as in ArmBones
C = dict(IndexIn=[(16, 0, 0), (0, 0, 0), (0, 0, 0)], IndexHook=[0, 0, 0], ThumbDown=[(0, 0, 0), (0, 0, 0), (0, 0, 0)],
         SmallHand=0.0809, BigHand=0.1037, MostBent=105.0, MadeFor=0.1154)
if "hook" in P: C["IndexHook"] = [float(x) for x in P["hook"].split(",")]
if "thumb" in P: C["ThumbDown"][0] = tuple(float(x) for x in P["thumb"].split(","))
if "indexin" in P: C["IndexIn"][0] = (float(P["indexin"]), 0, 0)

def q(x, y, z, w): return BQ((w, x, y, z))
def aa(deg, axis): return BQ(Vector(axis).normalized(), math.radians(deg))

g = json.load(open(ARMS))
nodes = g["nodes"]
parent = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
idx = {n.get("name"): i for i, n in enumerate(nodes)}
def local(i, rot=None):
    n = nodes[i]
    r = rot if rot is not None else q(*n.get("rotation", (0, 0, 0, 1)))
    return Matrix.Translation(Vector(n.get("translation", (0, 0, 0)))) @ r.to_matrix().to_4x4()
def below(i, out):
    out.append(i)
    for c in nodes[i].get("children", []): below(c, out)
    return out
order = below(idx["Armature"], [])
rest = {}
for i in order:
    rest[i] = (rest[parent[i]] if i in parent else Matrix.Identity(4)) @ local(i)
F = [idx["finger%d-%d.%s" % (i // 3 + 1, i % 3 + 1, S)] for i in range(15)]
W = idx["wrist." + S]
sub = below(W, [])
fingerRests = [q(*nodes[i]["rotation"]) for i in F]
wr = rest[W]
fingersTo = rest[F[6]].to_translation() - wr.to_translation()
knuckles = rest[F[3]].to_translation() - rest[F[12]].to_translation()
palmWay = fingersTo.cross(knuckles).normalized() * (1 if S == "L" else -1)
bendAbout, outOfPalm, alongHand = [], [], []
for i in F:
    seen = rest[i].to_quaternion().inverted()
    bendAbout.append(seen @ knuckles.normalized()); outOfPalm.append(seen @ palmWay); alongHand.append(seen @ fingersTo.normalized())
Big = min(1, max(0, (fingersTo.length - C["SmallHand"]) / (C["BigHand"] - C["SmallHand"])))

gr = next(x for x in json.load(open(GRIPS))["guns"] if x["id"] == GID)
gp = next(p for p in gr["poses"] if p["which"] == S)
w = gp["wrist"]
wt = Matrix(((w[0], w[1], w[2]), (w[4], w[5], w[6]), (w[8], w[9], w[10]))).to_quaternion()
joints = [BQ() for _ in range(15)]
for k, b in enumerate(gp["bones"]):
    joints[(int(b[6]) - 1) * 3 + int(b[8]) - 1] = q(*gp["turns"][k * 4:k * 4 + 4]).normalized()
wat = Vector((w[3], w[7], w[11]))
# the whole hand, turned about the grip (Grip_R in the gun's file: the middle of the grip, and the way it runs), see ArmBones.Reach
gripNode = next(n for n in json.load(open(GUN))["nodes"] if n.get("name") == "Grip_R")
GRIP_AT = Vector(gripNode["translation"])
GRIP_WAY = q(*gripNode.get("rotation", (0, 0, 0, 1))) @ Vector((0, 1, 0))
if P["turn"]:
    about = aa(P["turn"], GRIP_WAY)
    wt = about @ wt
    wat = GRIP_AT + about @ (wat - GRIP_AT)
turned = wt @ wr.to_quaternion().inverted()
wat = wat + turned @ (fingersTo * (C["MadeFor"] / fingersTo.length - 1) + palmWay * P["close"])

def curled(j, about):
    bent = math.degrees(2 * math.atan2(Vector((j.x, j.y, j.z)).dot(about), j.w))
    bent = (bent + 180) % 360 - 180
    more = max(-C["MostBent"], min(C["MostBent"], bent * P["curl"])) - bent
    return j if abs(bent) > C["MostBent"] else j @ aa(more, about)

def solve_pose():
    rots = {}
    for i in range(15):
        j = joints[i] if P["curl"] == 1 or i < 6 else curled(joints[i], bendAbout[i])
        if P["trigger"] > 0 and i < 6:
            by = Vector(C["ThumbDown"][i] if i < 3 else C["IndexIn"][i - 3]) * P["trigger"]
            j = j @ aa(by.x, bendAbout[i]) @ aa(by.y, outOfPalm[i]) @ aa(by.z, alongHand[i])
        rots[F[i]] = fingerRests[i] @ j
    def fk():
        now = {W: Matrix.Translation(wat) @ wt.to_matrix().to_4x4()}
        for i in sub[1:]:
            now[i] = now[parent[i]] @ local(i, rots.get(i))
        return now
    now = fk()
    if P["trigger"] > 0:
        # Unity: AngleAxis(palm * hook, up) on the world turn, in mirrored axes: the same turn the other way round in these
        up = (now[F[3]].to_translation() - now[F[12]].to_translation()).normalized()
        palm = -1 if S == "R" else 1
        for i in range(3):
            n = F[3 + i]
            newq = aa(-palm * C["IndexHook"][i] * P["trigger"], up) @ now[n].to_quaternion()
            rots[n] = now[parent[n]].to_quaternion().inverted() @ newq
            now = fk()
    return now

def other_hand(side, which):
    """The other hand, on the same gun: as ArmBones.Reach puts a hand that isn't on a trigger. For looking at both together."""
    Fo = [idx["finger%d-%d.%s" % (i // 3 + 1, i % 3 + 1, side)] for i in range(15)]
    Wo = idx["wrist." + side]
    subo = below(Wo, [])
    wro = rest[Wo]
    to = rest[Fo[6]].to_translation() - wro.to_translation()
    kn = rest[Fo[3]].to_translation() - rest[Fo[12]].to_translation()
    palm = to.cross(kn).normalized() * (1 if side == "L" else -1)
    po = next(p for p in gr["poses"] if p["which"] == which)
    wo = po["wrist"]
    wto = Matrix(((wo[0], wo[1], wo[2]), (wo[4], wo[5], wo[6]), (wo[8], wo[9], wo[10]))).to_quaternion()
    js = [BQ() for _ in range(15)]
    for k, b in enumerate(po["bones"]):
        js[(int(b[6]) - 1) * 3 + int(b[8]) - 1] = q(*po["turns"][k * 4:k * 4 + 4]).normalized()
    t = wto @ wro.to_quaternion().inverted()
    at = Vector((wo[3], wo[7], wo[11])) + Vector([float(x) for x in P["omove"].split(",")]) + t @ (to * (C["MadeFor"] / to.length - 1) + palm * P["oclose"])
    was = P["curl"]
    P["curl"] = P["ocurl"]
    rots = {}
    for i in range(15):
        about = rest[Fo[i]].to_quaternion().inverted() @ kn.normalized()
        rots[Fo[i]] = q(*nodes[Fo[i]]["rotation"]) @ (js[i] if P["ocurl"] == 1 or i < 6 else curled(js[i], about))
    P["curl"] = was
    out = {Wo: Matrix.Translation(at) @ wto.to_matrix().to_4x4()}
    for i in subo[1:]:
        out[i] = out[parent[i]] @ local(i, rots.get(i))
    return out, Wo


def chain(now, f):
    pts = [now[F[f * 3 + k]].to_translation() for k in range(3)]
    return pts + [now[F[f * 3 + 2]] @ Vector((0, (pts[2] - pts[1]).length * 0.9, 0))]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=ARMS)
rig = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
mine = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=GUN)
Cv = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))      # glTF axes -> Blender axes
bpy.context.view_layer.update()
vs, fs = [], []
for o in bpy.data.objects:
    if o.type == "MESH" and o not in mine:
        base = len(vs); M = Cv.inverted() @ o.matrix_world
        vs += [M @ v.co for v in o.data.vertices]
        fs += [[base + k for k in p.vertices] for p in o.data.polygons]
tree = BVHTree.FromPolygons(vs, fs)
def depth(p):       # distance to the gun's surface, negative inside
    loc, nrm, _, d = tree.find_nearest(p)
    return d if (p - loc).dot(nrm) >= 0 else -d
R = 0.0095 * fingersTo.length / 0.1175      # half a thumb's thickness

RF = 0.0085 * fingersTo.length / 0.1175     # and half a finger's
trig = Vector(next(n for n in json.load(open(GUN))["nodes"] if n.get("name") == "Trigger")["translation"])
SIDE = 1 if S == "R" else -1                # the trigger hand's palm is on this side of the gun (x)

def seg_dist(p, a_, b_):
    ab = b_ - a_; t = max(0, min(1, (p - a_).dot(ab) / ab.length_squared))
    return (p - (a_ + ab * t)).length

def samples(pts, segs):
    return [(pts[k].lerp(pts[k + 1], t), k) for k in segs for t in (0.25, 0.5, 0.75, 1.0)]

def index_cost(h):
    C["IndexHook"] = list(h)
    pts = chain(solve_pose(), 1)
    pad = pts[2].lerp(pts[3], 0.6)
    target = Vector((-0.001 * SIDE, trig.y, trig.z - RF - 0.0005))
    c = (pad - target).length_squared
    c += 0.5 * max(0, (pts[3].x * -SIDE) - 0.016) ** 2 * 4         # the tip doesn't stick far out of the other side
    c += 2.0 * max(0, pts[3].z - pts[2].z - 0.004) ** 2             # and doesn't point back at the hand much
    for p, k in samples(pts, (0, 1, 2)):
        d = depth(p) - RF * 0.75
        if d < 0: c += (3 if k else 1) * d * d
    return c + 1e-8 * sum(x * x for x in h)

def thumb_cost(xy):
    C["ThumbDown"][0] = (xy[0], xy[1], 0)
    now = solve_pose()
    pts = chain(now, 0); mid = chain(now, 2); ind = chain(now, 1)
    c = 0
    for p, k in samples(pts, (1, 2)):
        d = depth(p)
        c += (1.5 if k == 2 else 1.0) * ((d - R) ** 2 if d > R else 6 * (d - R) ** 2)
        for other in (mid, ind):
            near = min(seg_dist(p, other[n], other[n + 1]) for n in range(3)) - (R + RF) * 0.8
            if near < 0: c += 4 * near * near
    tip = pts[3]
    c += 4 * max(0, tip.x * SIDE + 0.012) ** 2                      # on the far side of the grip from the palm
    c += 0.15 * (seg_dist(tip, mid[2], mid[3]) - (R + RF) * 0.9) ** 2    # resting on the end of the middle finger, under the trigger finger
    c += 0.5 * max(0, tip.z - pts[1].z) ** 2                        # pointing forwards, not back
    c += 3 * max(0, mid[1].y - 0.004 - tip.y) ** 2                  # and not down across the other fingers
    return c

def best(cost, ranges, fine=2):
    import itertools
    grid = min(itertools.product(*[range(a_, b_ + 1, 5) for a_, b_ in ranges]), key=cost)
    return min(itertools.product(*[range(v - 4, v + 5, fine) for v in grid]), key=cost)

if "fit" in P:
    hook = best(index_cost, ((-45, 15), (-15, 60), (0, 75)))
    C["IndexHook"] = list(hook)
    th = best(thumb_cost, ((-50, 50), (-35, 75)))
    C["ThumbDown"][0] = (th[0], th[1], 0)
    print("FIT %s %s Big=%.2f thumb=%s hook=%s costs %.6f %.6f" % (GID, P["fit"], Big, list(th), list(hook), thumb_cost(th), index_cost(hook)))
    if P["fit"] not in ("1", ""):
        json.dump({"gun": GID, "thumb": list(th), "hook": list(hook), "about": [round(x, 4) for x in GRIP_AT],
                   "way": [round(x, 4) for x in GRIP_WAY]}, open(P["fit"], "w"))
now = solve_pose()
for f in (0, 1, 2):
    pts = chain(now, f)
    print("FINGER", f + 1, " ".join("(%.3f %.3f %.3f)" % tuple(p) for p in pts), "depths", " ".join("%.3f" % depth(p) for p in pts))

A = rig.matrix_world
want = {}
wristD = now[W] @ rest[W].inverted()
now2, wristD2 = {}, Matrix.Translation((0, -5, 0))
if P["other"]:
    now2, W2 = other_hand("L" if S == "R" else "R", P["other"])
    wristD2 = now2[W2] @ rest[W2].inverted()
if P.get("arm"):         # every arm bone where the game itself put it (mini.dll pistol-picture writes them down)
    now, now2 = {}, {}
    for name, v in json.load(open(P["arm"])).items():
        now[idx[name]] = Matrix.Translation(v[:3]) @ q(*v[3:]).to_matrix().to_4x4()
for i in order:
    name = nodes[i].get("name")
    if name not in rig.pose.bones: continue
    D = now[i] @ rest[i].inverted() if i in now else now2[i] @ rest[i].inverted() if i in now2 else wristD if name.endswith("." + S) else wristD2
    want[name] = A.inverted() @ Cv @ D @ Cv.inverted() @ A @ rig.data.bones[name].matrix_local
for pb in rig.pose.bones:
    b = pb.bone
    if b.parent:
        pb.matrix_basis = (b.parent.matrix_local.inverted() @ b.matrix_local).inverted() @ want[b.parent.name].inverted() @ want[b.name]
    else:
        pb.matrix_basis = b.matrix_local.inverted() @ want[b.name]
if not P["views"] or P["views"] == "none": sys.exit(0)
sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.samples = 32; sc.cycles.use_denoising = True
try:
    pr = bpy.context.preferences.addons["cycles"].preferences; pr.compute_device_type = "OPTIX"; pr.get_devices()
    for d in pr.devices: d.use = d.type == "OPTIX"
    sc.cycles.device = "GPU"
except Exception as e: print("CPU", e)
sc.render.resolution_x, sc.render.resolution_y = 700, 560
wd = bpy.data.worlds.new("w"); sc.world = wd; wd.use_nodes = True; wd.node_tree.nodes["Background"].inputs[1].default_value = 2.2
wd.node_tree.nodes["Background"].inputs[1].default_value = 1.0
sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 3.0; sc.collection.objects.link(sun)
sun.rotation_euler = Vector((-0.6, 0.5, 1.0)).to_track_quat("Z", "Y").to_euler()      # from the left, behind and above (Blender axes)
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_start = 0.01
def B(v): return (Cv @ Matrix.Translation(Vector(v))).to_translation()
grip = Vector((now[F[6]].to_translation() + now[W].to_translation()) / 2)
V = {  # eye, target (gun space: x right, y up, -z forward), lens
    "ref": ((-0.20, 0.10, 0.30), grip, 60),          # from behind and to the left, like the photos
    "aim": ((0, 0.016, 0.266), (0, -0.03, -0.3), 40),  # down the sights
    "hip": ((-0.15, 0.17, 0.33), grip, 35),
    "left": ((-0.45, 0.0, 0.0), grip, 70),
    "right": ((0.45, 0.0, 0.0), grip, 70),
    "under": ((-0.05, -0.40, 0.10), grip, 70),
    "back": ((-0.13, 0.20, 0.24), grip, 110),         # the back of the hand, close
    "top": ((0.0, 0.45, -0.02), (0, 0, -0.02), 70),
    "front": ((-0.1, 0.02, -0.45), grip, 70),
    "eye": ((0, 0.016, 0.43), (0, -0.05, -0.3), 45),   # down the sights, from where the game's eye is
    "sights": ((0, 0.016, 0.43), (0, -0.05, -0.3), 85),  # the same, closer
    "low": ((0.12, -0.35, -0.25), grip, 70),          # from below, in front and to the right: where the two hands meet
}
for v in P["views"].split(","):
    eye, tgt, lens = V[v]
    cam.location = B(eye); cam.data.lens = lens
    cam.rotation_euler = (B(tgt) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = "%s_%s.png" % (OUT, v)
    bpy.ops.render.render(write_still=True)
