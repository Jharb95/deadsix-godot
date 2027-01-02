"""Cuts the walk, jog and sprint of a person running FORWARD out of a game animation library, for Assets/Scripts/Soldiers/Moves.cs.

    git clone https://github.com/J-Ponzo/gltf-universal-animation-library <folder>
    pip install numpy scipy
    python tools/soldier/pick_runs.py <folder>          -> unity/Assets/Resources/Data/runs.json

The library is Quaternius' Universal Animation Library (CC0, quaternius.com), its free part: the runs are made for games, with
the lean, the knee drive and the arm drive that a person measured in a lab (moves.json, see pick_moves.py) doesn't have. The
man and the woman come from the same maker's body pack.

The same numbers as moves.json, so the game mixes the two: every loop starts when the left foot is furthest ahead and has
SAMPLES samples. The left and the right step are averaged into one, and only one side is written down: the other does the
same thing half a loop later. Lengths are in leg lengths, angles in degrees. The clips stay on the spot, so how far a loop
goes ("stride") is measured from how fast the ball of a foot slides back while it's on the ground. Extra here: "knee", the way the thigh
points, and pelvis and chest are the whole turn from standing straight (in moves.json the game adds its own lean): nodded
forward, turned left, tilted.
"""
import json, os, sys
import numpy as np
from scipy.spatial.transform import Rotation as R, Slerp

SAMPLES = 32
FPS = 120
# name: clip, and how much of its lean is kept. The library's own jog is a row of long leaps, more in the air than on the
# ground: for the pace the game's soldiers run at most of the time, its sprint with less lean looks like a person running
CLIPS = {"walk": ("Walk_Loop", 1.0), "jog": ("Sprint_Loop", 0.6), "sprint": ("Sprint_Loop", 1.0)}
STANDS = "A_TPose"


class Gltf:
    def __init__(self, path):
        self.g = json.load(open(path))
        folder = os.path.dirname(path)
        self.data = [open(os.path.join(folder, b["uri"]), "rb").read() for b in self.g["buffers"]]
        self.nodes = self.g["nodes"]
        self.parent = {c: i for i, n in enumerate(self.nodes) for c in n.get("children", [])}

    def numbers(self, i):
        a = self.g["accessors"][i]
        v = self.g["bufferViews"][a["bufferView"]]
        n = {"SCALAR": 1, "VEC3": 3, "VEC4": 4}[a["type"]]
        return np.frombuffer(self.data[v["buffer"]], np.float32, a["count"] * n, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, n).astype(float)

    def clip(self, name):
        """-> seconds, {bone: (where[f, 3], turn[f])} in the world. The last frame is the first one again and is left out."""
        clip = next(a for a in self.g["animations"] if a["name"] == name)
        length = max(self.g["accessors"][s["input"]]["max"][0] for s in clip["samplers"])
        t = np.arange(int(round(length * FPS))) / FPS
        own = {}
        for ch in clip["channels"]:
            s = clip["samplers"][ch["sampler"]]
            x, y = self.numbers(s["input"])[:, 0], self.numbers(s["output"])
            at = np.clip(t, x[0], x[-1])
            if ch["target"]["path"] == "rotation":
                own[ch["target"]["node"], "rotation"] = Slerp(x, R.from_quat(y))(at) if len(x) > 1 else R.from_quat(np.repeat(y, len(t), 0))
            else:
                own[ch["target"]["node"], ch["target"]["path"]] = np.stack([np.interp(at, x, y[:, k]) for k in range(3)], 1)
        world = {}

        def get(i):
            if i not in world:
                n = self.nodes[i]
                p = own.get((i, "translation"), np.repeat([n.get("translation", [0, 0, 0])], len(t), 0))
                q = own.get((i, "rotation"), R.from_quat(np.repeat([n.get("rotation", [0, 0, 0, 1])], len(t), 0)))
                if i in self.parent:
                    pp, pq = get(self.parent[i])
                    p, q = pp + pq.apply(p), pq * q
                world[i] = (np.asarray(p, float), q)
            return world[i]
        return length, {n["name"]: get(i) for i, n in enumerate(self.nodes) if "name" in n}


def resample(v, first):
    """n frames (a loop) -> SAMPLES samples, starting at frame `first`."""
    v = np.asarray(v, float)
    n = len(v)
    at = (first + np.arange(SAMPLES) * n / SAMPLES) % n
    i = np.floor(at).astype(int)
    k = (at - i).reshape(-1, *[1] * (v.ndim - 1))
    return v[i] * (1 - k) + v[(i + 1) % n] * k


def mirrored(left, right, flip):
    """Average of the left side, and the right side half a loop later with `flip` applied."""
    return (left + np.roll(right, -SAMPLES // 2, 0) * flip) / 2


def unit(v):
    return v / np.linalg.norm(v, axis=1, keepdims=True)


def main():
    g = Gltf(os.path.join(sys.argv[1], "glTF", "AnimationLibrary_Godot_Standard.gltf"))
    _, stands = g.clip(STANDS)
    out = []
    for name, (clip, lean) in CLIPS.items():
        length, w = g.clip(clip)
        P = lambda bone: w["DEF-" + bone][0]
        leg = (np.linalg.norm(P("thigh.L") - P("shin.L"), axis=1) + np.linalg.norm(P("shin.L") - P("foot.L"), axis=1)).mean()
        hips = (P("thigh.L") + P("thigh.R")) / 2
        middle = hips.mean(0) * [1, 0, 1]
        ground = np.percentile(np.minimum(P("foot.L")[:, 1], P("foot.R")[:, 1]), 8)
        s, speeds = {}, []
        for side in "LR":
            foot = P("foot." + side) - middle - [0, ground, 0]
            # on the ground: the ball of the foot is down. How fast it slides back there is how fast this person runs
            ball = P("toe." + side)
            down = ball[:, 1] < ball[:, 1].min() + 0.02
            speeds.append(np.median(-np.gradient(ball[:, 2], 1.0 / FPS)[down]))
            tip = np.degrees(np.arcsin(-unit(ball - P("foot." + side))[:, 1]))
            s["ankle_" + side] = foot / leg
            flat = stands["DEF-toe." + side][0][0] - stands["DEF-foot." + side][0][0]
            s["heel_" + side] = tip - np.degrees(np.arcsin(-flat[1] / np.linalg.norm(flat)))       # compared with standing
            s["knee_" + side] = unit(P("shin." + side) - P("thigh." + side))
            s["upper_" + side] = unit(P("forearm." + side) - P("upper_arm." + side))
            s["fore_" + side] = unit(P("hand." + side) - P("forearm." + side))
        s["hips"] = (hips - middle - [0, ground, 0]) / leg
        for part, bone in (("pelvis", "DEF-hips"), ("chest", "DEF-spine.003")):
            # turned left, then nodded forward, then tilted: the order the game puts them together in
            s[part] = (w[bone][1] * stands[bone][1][0].inv()).as_euler("YXZ", degrees=True)[:, [1, 0, 2]]
        first = int(np.argmax(s["ankle_L"][:, 2]))
        s = {k: resample(v, first) for k, v in s.items()}
        x = np.array([-1.0, 1.0, 1.0])          # mirror image: left and right swap
        speed = float(np.mean(speeds))
        one = {"name": name, "stride": speed * length / leg}
        one["ankle"] = mirrored(s["ankle_L"], s["ankle_R"], x)
        one["heel"] = mirrored(s["heel_L"], s["heel_R"], 1.0)
        one["hips"] = mirrored(s["hips"], s["hips"], x)
        for part in ("knee", "upper", "fore"):
            one[part] = mirrored(s[part + "_L"], s[part + "_R"], x)
        for part in ("pelvis", "chest"):        # nod forward, turn left, tilt
            one[part] = mirrored(s[part], s[part], np.array([1.0, -1.0, -1.0]))
            one[part][:, 0] *= lean
        print("%-7s %-13s %.2f s, %.2f m/s, a loop goes %.2f legs, leans %.0f (hips) and %.0f (chest) degrees, hips %.2f..%.2f high" % (
            name, clip, length, speed, one["stride"], one["pelvis"][:, 0].mean(), one["chest"][:, 0].mean(), one["hips"][:, 1].min(), one["hips"][:, 1].max()))
        out.append({k: np.round(v, 4).ravel().tolist() if isinstance(v, np.ndarray) else round(v, 4) if isinstance(v, float) else v for k, v in one.items()})
    here = os.path.dirname(os.path.abspath(__file__))
    json.dump({"gaits": out}, open(os.path.join(here, "..", "..", "unity", "Assets", "Resources", "Data", "runs.json"), "w"), separators=(",", ":"))


main()
