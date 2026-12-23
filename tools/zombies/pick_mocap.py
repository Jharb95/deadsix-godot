"""Cuts walking and running loops out of real motion capture, for bake_gaits.gd.

    git clone https://github.com/una-dinosauria/cmu-mocap <folder>
    pip install numpy scipy
    python tools/zombies/pick_mocap.py <folder>          -> tools/zombies/mocap.json

The recordings are people (several of them acting as zombies, drunks and people with a hurt leg)
from the Carnegie Mellon motion capture database, which is free to use in any project:
"The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with
funding from NSF EIA-0196217."

For each clip this finds the stretch that repeats best, turns it to walk straight along +Z, closes
the loop, and writes it down as plain directions, so it fits a body of any shape. Lengths are in
leg lengths (hip to ankle), and heights are measured from where the ankle is on a flat foot. Only run it again to use other recordings.
"""
import json, os, sys
import numpy as np
from scipy.spatial.transform import Rotation as R

FPS = 30
# name: recording, shortest and longest loop in seconds, seconds to search between
CLIPS = {
    "zombie_a": ("120_22", 2.2, 4.2, 1.5, 10.0),    # an actor playing a zombie: loose, lurching
    "zombie_b": ("120_22", 1.0, 2.1, 1.5, 10.0),
    "march": ("20_08", 1.0, 1.75, 0.0, 99.0),       # zombie march, arms out
    "limp": ("77_33", 1.0, 3.4, 1.0, 24.0),         # creeping with a limp
    "bad_leg": ("91_25", 1.0, 3.6, 2.0, 24.0),      # dragging a bad leg
    "hurt_leg": ("91_24", 1.0, 3.6, 2.0, 30.0),
    "heavy_a": ("17_08", 1.0, 1.9, 2.0, 50.0),      # a muscular, heavyset person
    "heavy_b": ("17_09", 2.1, 3.6, 2.0, 49.0),
    "run_a": ("09_01", 0.5, 1.2, 0.0, 99.0),
    "run_b": ("16_35", 0.5, 1.2, 0.0, 99.0),
    "run_c": ("127_03", 0.5, 1.2, 1.8, 99.0),       # leaning hard into it
    "run_d": ("104_37", 0.5, 1.2, 0.0, 99.0),
}
SPINE = ["Hips", "LowerBack", "Spine", "Spine1", "Neck", "Neck1", "Head"]
LIMBS = [("Arm", "ForeArm"), ("ForeArm", "Hand"), ("UpLeg", "Leg"), ("Leg", "Foot"), ("Foot", "ToeBase")]


def load(path):
    names, parent, offset, channels, stack, last = [], [], [], [], [], None
    lines = open(path).read().split("\n")
    i = 0
    while True:
        t = lines[i].split()
        i += 1
        if not t:
            continue
        if t[0] in ("ROOT", "JOINT"):
            names.append(t[1])
            parent.append(stack[-1] if stack else -1)
            offset.append(None)
            channels.append(None)
            last = len(names) - 1
        elif t[0] == "End":
            last = None
        elif t[0] == "{":
            stack.append(last)
        elif t[0] == "}":
            stack.pop()
        elif t[0] == "OFFSET" and last is not None:
            offset[last] = [float(x) for x in t[1:]]
        elif t[0] == "CHANNELS":
            channels[last] = t[2:]
        elif t[0] == "MOTION":
            break
    count, dt = int(lines[i].split()[1]), float(lines[i + 1].split()[-1])
    data = np.array([[float(x) for x in l.split()] for l in lines[i + 2:i + 2 + count] if l.strip()])
    offset = np.array(offset)
    pos, rot, k = [], [], 0
    for j, ch in enumerate(channels):
        d = data[:, k:k + len(ch)]
        k += len(ch)
        r = [x for x in range(len(ch)) if "rot" in ch[x]]
        q = R.from_euler("".join(ch[x][0] for x in r), d[:, r], degrees=True)
        if parent[j] < 0:
            pos.append(d[:, :3].copy())
            rot.append(q)
        else:
            p = parent[j]
            pos.append(pos[p] + rot[p].apply(np.repeat(offset[j:j + 1], len(d), 0)))
            rot.append(rot[p] * q)
    ix = {n: j for j, n in enumerate(names)}
    leg = np.linalg.norm(offset[ix["LeftLeg"]]) + np.linalg.norm(offset[ix["LeftFoot"]])
    # frame 0 is a T-pose: every rotation is measured from it. Then thin 120 frames a second to 30.
    step = round(1 / FPS / dt)
    turn = [(q[1::step] * q[0].inv()) for q in rot]
    return ix, np.stack(pos, 1)[1::step] / leg, turn


def yaw_of(v):
    return np.arctan2(v[..., 0], v[..., 2])


def turn_y(a):
    return R.from_rotvec(np.outer(np.atleast_1d(a), [0, 1, 0]))


def find_loop(P, facing, shortest, longest, t0, t1):
    n = len(P)
    hips = P[:, 0]
    w = min(FPS // 2, max(3, n // 4))
    ahead = np.array([hips[min(n - 1, f + w)] - hips[max(0, f - w)] for f in range(n)])
    local = np.einsum("fij,fkj->fki", turn_y(-yaw_of(ahead)).as_matrix(), P - hips[:, None] * [1, 0, 1])
    speed = np.gradient(local, axis=0) * FPS
    best = (1e9, 0, 0)
    for size in range(int(shortest * FPS), int(longest * FPS) + 1):
        for a in range(max(1, int(t0 * FPS)), min(n - 1, int(t1 * FPS)) - size):
            b = a + size
            path = hips[b] - hips[a]
            far = np.hypot(path[0], path[2])
            walked = np.hypot(*np.diff(hips[a:b + 1:5, [0, 2]], axis=0).T).sum()
            if far < 0.25 * size / FPS:
                continue
            bend = abs((yaw_of(ahead[b]) - yaw_of(ahead[a]) + np.pi) % (2 * np.pi) - np.pi)
            aside = abs((np.angle(np.exp(1j * facing[a:b]).mean()) - yaw_of(path) + np.pi) % (2 * np.pi) - np.pi)
            cost = np.sqrt(((local[a] - local[b]) ** 2).sum(-1).mean()) \
                + 0.07 * np.sqrt(((speed[a] - speed[b]) ** 2).sum(-1).mean()) \
                + 0.12 * bend + 0.15 * aside + 0.3 * max(0, walked / far - 1.06)
            if cost < best[0]:
                best = (cost, a, b)
    return best


def cut(ix, P, turn, a, b):
    n = b - a
    k = np.linspace(0, 1, n + 1)
    path = P[b, 0] - P[a, 0]
    face = turn_y([-yaw_of(path)] * (n + 1))
    X = np.einsum("fij,fkj->fki", face.as_matrix(), P[a:b + 1] - P[a, 0] * [1, 0, 1])
    speed = np.hypot(path[0], path[2]) / (n / FPS)
    X[:, :, 2] -= (k * n / FPS * speed)[:, None]
    X[:, :, 0] -= X[:, 0, 0].mean()
    X[:, :, 2] -= X[:, 0, 2].mean()
    X -= (k - 0.5)[:, None, None] * (X[-1] - X[0])[None]          # last frame = first frame

    def close(q):
        err = (q[n] * q[0].inv()).as_rotvec()
        return R.from_rotvec(-(k - 0.5)[:, None] * err) * q

    out = {"speed": speed, "frames": n}
    out["hips"] = (X[:n, ix["LeftUpLeg"]] + X[:n, ix["RightUpLeg"]]) / 2      # between the hip joints
    for s in SPINE:
        q = close(face * turn[ix[s]][a:b + 1])[:n].as_quat()
        out["q_" + s] = q
    ground = np.percentile(np.minimum(X[:, ix["LeftFoot"], 1], X[:, ix["RightFoot"], 1]), 8)
    for side, short in (("Left", "L"), ("Right", "R")):
        for one, two in LIMBS:
            v = X[:n, ix[side + two]] - X[:n, ix[side + one]]
            out["%s_%s" % (one, short)] = v / np.linalg.norm(v, axis=1, keepdims=True)
        foot = X[:n, ix[side + "Foot"]] - [0, ground, 0]
        out["ankle_" + short] = foot
        # how far the toes point down, compared with when that foot is flat on the floor
        tip = np.degrees(np.arcsin(-out["Foot_" + short][:, 1]))
        flat = foot[:, 1] < np.percentile(foot[:, 1], 30)
        out["heel_" + short] = tip - np.median(tip[flat])
    out["hips"][:, 1] -= ground
    return {key: np.round(v, 4).tolist() if isinstance(v, np.ndarray) else v for key, v in out.items()}


def main():
    clips = {}
    for name, (rec, lo, hi, t0, t1) in CLIPS.items():
        path = os.path.join(sys.argv[1], "data", "%03d" % int(rec.split("_")[0]), rec + ".bvh")
        ix, P, turn = load(path)
        cost, a, b = find_loop(P, yaw_of(turn[0].apply([0, 0, 1])), lo, hi, t0, t1)
        clips[name] = cut(ix, P, turn, a, b)
        clips[name]["from"] = "CMU %s, %.2f-%.2f s" % (rec, a / FPS, b / FPS)
        print("%-9s %s  loop %.2f s  %.2f legs/s  mismatch %.3f" % (name, clips[name]["from"], (b - a) / FPS, clips[name]["speed"], cost))
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "mocap.json")
    json.dump(clips, open(out, "w"), separators=(",", ":"))


if __name__ == "__main__":
    main()
