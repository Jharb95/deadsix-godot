"""Cuts the soldier's walk, jog and sprint out of real motion capture, for scripts/soldier_body.gd.

    git clone https://github.com/una-dinosauria/cmu-mocap <folder>
    pip install numpy scipy
    python tools/soldier/pick_moves.py <folder>          -> assets/characters/moves.json

Same recordings and same method as tools/zombies/pick_mocap.py (read that first). A soldier shouldn't
limp, so the left and right step are averaged into one, and only one leg is written down: the other
does the same thing half a loop later. Every loop starts when the left foot lands and has SAMPLES
samples, so the game can slide from one to the next. Lengths are in leg lengths.
"""
import json, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "zombies"))
from pick_mocap import R, cut, find_loop, load, yaw_of

SAMPLES = 32
# name: recording, shortest and longest loop in seconds
CLIPS = {
    "walk": ("35_01", 0.8, 1.4),
    "jog": ("35_22", 0.5, 1.0),
    "sprint": ("16_45", 0.5, 1.0),
}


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


def main():
    out = {}
    for name, (rec, lo, hi) in CLIPS.items():
        ix, P, turn = load(os.path.join(sys.argv[1], "data", "%03d" % int(rec.split("_")[0]), rec + ".bvh"))
        cost, a, b = find_loop(P, yaw_of(turn[0].apply([0, 0, 1])), lo, hi, 0.0, 99.0)
        c = cut(ix, P, turn, a, b)
        first = int(np.argmax(np.array(c["ankle_L"])[:, 2]))
        s = {k: resample(v, first) for k, v in c.items() if isinstance(v, list)}
        x = np.array([-1.0, 1.0, 1.0])          # mirror image: left and right swap
        g = {"length": (b - a) / 30.0, "stride": c["speed"] * (b - a) / 30.0}
        g["ankle"] = mirrored(s["ankle_L"], s["ankle_R"], x)
        g["heel"] = mirrored(s["heel_L"], s["heel_R"], 1.0)
        g["knee"] = mirrored(s["UpLeg_L"] - s["Leg_L"], s["UpLeg_R"] - s["Leg_R"], x)
        g["hips"] = mirrored(s["hips"], s["hips"], x)
        for part, key in (("upper", "Arm_"), ("fore", "ForeArm_")):
            g[part] = mirrored(s[key + "L"], s[key + "R"], x)
        # turns as small angles: nod forward, turn left, tilt
        for part, key in (("pelvis", "q_Hips"), ("chest", "q_Spine1")):
            v = np.degrees(R.from_quat(s[key]).as_rotvec())
            g[part] = mirrored(v, v, np.array([1.0, -1.0, -1.0]))
        out[name] = {k: np.round(v, 4).tolist() if isinstance(v, np.ndarray) else round(v, 4) for k, v in g.items()}
        out[name]["from"] = "CMU %s, %.2f-%.2f s" % (rec, a / 30, b / 30)
        print(name, out[name]["from"], "length", g["length"], "stride", round(g["stride"], 2), "mismatch", round(cost, 3))
    json.dump(out, open(os.path.join(HERE, "..", "..", "assets", "characters", "moves.json"), "w"), separators=(",", ":"))


main()
