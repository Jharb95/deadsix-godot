"""Keeps a soldier's jacket from being pulled out under the arm when the hands go up.

    python3 tools/unity/armpits.py            every soldier in unity/Assets/Resources/Characters
    python3 tools/unity/armpits.py --check    only says how many points would move

As the models come out of Blender, the hole the sleeve is sewn into sits low on the ribs, a hand's width under the shoulder and
out along the arm. While the arms hang you don't see that. With the hands up, the sleeve side of that seam goes up with the arm
and the other side stays on the ribs, and the cloth between them is pulled into a web from the ribs to the arm, like a glider
suit. Here the bottom of the armhole, and the cloth around it, is moved up into the armpit: right under the shoulder joint, the
one place that hardly moves when the arm turns. Nothing is pulled long from there. Weights and everything else stay as they are.

A soldier's far copy, its pieces and what's worn over it are moved the same way as the soldier itself, so they still fit.
pack.py does this after copying soldiers. After making their pieces again (tools/gore), run it by hand. A file that has had it
says so ("armpits" in its asset), and isn't done twice.
"""
import json
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
FOLDER = os.path.join(HERE, "..", "..", "unity", "Assets", "Resources", "Characters")
ARMPIT = -0.006, -0.060             # metres from the shoulder joint, outwards and up: where the bottom of the armhole comes to lie
POCKET = 0.035, 0.11                # metres around it that come along: all the way, and not at all
PAST = -0.01, 0.06                  # metres along the arm from the seam: from here to here, what the arm holds comes along less and less
DEEP = 0.07, 0.12                   # the same to the front and the back
KINDS = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
COUNT = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def rows(g, data, i):
    """An accessor as an array that writes through to the file's bytes."""
    a = g["accessors"][i]
    view = g["bufferViews"][a["bufferView"]]
    kind = np.dtype(KINDS[a["componentType"]])
    n = COUNT[a["type"]]
    return np.ndarray((a["count"], n), kind, data[view["buffer"]], view.get("byteOffset", 0) + a.get("byteOffset", 0),
                      (view.get("byteStride", kind.itemsize * n), kind.itemsize))


def places(g):
    """Where every node is on the model as it was made."""
    nodes = g["nodes"]
    above = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}

    def own(n):
        if "matrix" in n:
            return np.array(n["matrix"]).reshape(4, 4).T
        x, y, z, w = n.get("rotation", [0, 0, 0, 1])
        m = np.eye(4)
        m[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                              [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                              [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * np.array(n.get("scale", [1, 1, 1]))
        m[:3, 3] = n.get("translation", [0, 0, 0])
        return m

    def whole(i):
        return whole(above[i]) @ own(nodes[i]) if i in above else own(nodes[i])
    return {n.get("name"): whole(i) for i, n in enumerate(nodes)}


def smooth(lo, hi, x):
    k = np.clip((x - lo) / (hi - lo), 0, 1)
    return k * k * (3 - 2 * k)


def skinned(g):
    """Every skinned piece of a file: the names of its bones, and its points, bones and weights as arrays that write through."""
    for node in g["nodes"]:
        if "mesh" not in node or "skin" not in node:
            continue
        if "matrix" in node or "translation" in node or "rotation" in node:
            raise SystemExit("a mesh that isn't where its points say: " + str(node.get("name")))
        names = [g["nodes"][j].get("name", "") for j in g["skins"][node["skin"]]["joints"]]
        if "upperarm01.L" in names:
            for part in g["meshes"][node["mesh"]]["primitives"]:
                if "JOINTS_0" in part["attributes"]:
                    yield names, part["attributes"]


def pulls(names, side, joints, weights):
    """How much of each point goes with this arm, 0..1."""
    arm = [names.index(n + side) for n in ("upperarm01", "upperarm02", "lowerarm01", "lowerarm02") if n + side in names]
    return (weights / 255 * np.isin(joints, arm)).sum(1)


def read(path):
    g = json.load(open(path))
    return g, [bytearray(open(os.path.join(os.path.dirname(path), b["uri"]), "rb").read()) for b in g["buffers"]]


def armholes(path):
    """Where the bottom of each armhole is on this soldier, from the shoulder joint: outwards and up. From the file itself once it has been done."""
    g, data = read(path)
    done = g["asset"].get("extras", {}).get("armpits")
    if done:
        return done
    at = places(g)
    found = {}
    for side in ".L", ".R":
        shoulder, elbow = at["upperarm01" + side][:3, 3], at["lowerarm01" + side][:3, 3]
        along = (elbow - shoulder) / np.linalg.norm(elbow - shoulder)
        down = np.array([-along[1], along[0], 0]) * (1 if along[0] < 0 else -1)         # square to the arm, towards the ribs
        spots = []
        for names, has in skinned(g):
            p, joints, weights = (rows(g, data, has[k]) for k in ("POSITION", "JOINTS_0", "WEIGHTS_0"))
            p = p.astype(float)
            pull = pulls(names, side, joints, weights)
            out = (p[:, 0] - shoulder[0]) * np.sign(shoulder[0])
            # the seam: under the arm, in the middle of the body from front to back, held by the arm and by the back at once
            seam = ((p - shoulder) @ down > 0.04) & (pull > 0.15) & (pull < 0.9) & (np.abs(p[:, 2] - shoulder[2]) < 0.06) & (np.abs(out) < 0.06)
            spots += [[o, h] for o, h in zip(out[seam], p[seam, 1] - shoulder[1])]
        if len(spots) > 3:
            found[side] = [round(float(x), 4) for x in np.median(np.array(spots), 0)]
    return found


def fix(path, holes, write=True):
    """Moves the armholes of one file. holes: from armholes() of the soldier it belongs to. Returns how many points moved."""
    g, data = read(path)
    if not g.get("skins") or g["asset"].get("extras", {}).get("armpits"):
        return 0
    own = armholes(path)        # a copy made from a soldier that was done already: its seam is in the armpit, and it only lost the note
    if own and all(np.hypot(o - ARMPIT[0], h - ARMPIT[1]) < 0.015 for o, h in own.values()):
        return 0
    at = places(g)
    changed = 0
    for names, has in skinned(g):
        points, joints, weights = (rows(g, data, has[k]) for k in ("POSITION", "JOINTS_0", "WEIGHTS_0"))
        p = points.astype(float)
        moved = p.copy()
        for side, (was_out, was_high) in holes.items():
            shoulder = at["upperarm01" + side][:3, 3]
            way = np.sign(shoulder[0])
            out, high = (p[:, 0] - shoulder[0]) * way, p[:, 1] - shoulder[1]
            near = (1 - smooth(*POCKET, np.hypot(out - was_out, high - was_high))) * (1 - smooth(*DEEP, np.abs(p[:, 2] - shoulder[2])))
            # what's further out along the arm than the seam and held by the arm stays where it is: armbands, pockets, and the sleeve under them
            elbow = at["lowerarm01" + side][:3, 3]
            along = (elbow - shoulder) / np.linalg.norm(elbow - shoulder)
            seam = np.array([was_out * way, was_high, 0]) @ along
            near *= 1 - pulls(names, side, joints, weights) * smooth(seam + PAST[0], seam + PAST[1], (p - shoulder) @ along)
            moved[:, 0] += (ARMPIT[0] - was_out) * near * way
            moved[:, 1] += (ARMPIT[1] - was_high) * near
        far = np.abs(moved - p).max(1) > 1e-5
        if far.any():
            changed += int(far.sum())
            points[:] = moved.astype(points.dtype)
            spot = g["accessors"][has["POSITION"]]
            spot["min"], spot["max"] = [float(x) for x in points.min(0)], [float(x) for x in points.max(0)]
    if write and changed:
        g["asset"].setdefault("extras", {})["armpits"] = holes
        with open(path, "w") as f:
            json.dump(g, f, separators=(",", ":"))
        for b, d in zip(g["buffers"], data):
            with open(os.path.join(os.path.dirname(path), b["uri"]), "wb") as f:
                f.write(d)
    return changed


def main_of(name):
    """The soldier a file belongs to."""
    return ("plo" if name.startswith("plo") else "soldier") + ".gltf"


def all_of(folder=FOLDER, write=True):
    names = sorted(n for n in os.listdir(folder) if n.endswith(".gltf") and not n.startswith("arms.") and not n.startswith("arms_"))
    holes = {m: armholes(os.path.join(folder, m)) for m in {main_of(n) for n in names}}         # before any of them is moved
    return {n: fix(os.path.join(folder, n), holes[main_of(n)], write) for n in names}


if __name__ == "__main__":
    for name, moved in all_of(write="--check" not in sys.argv).items():
        print(name, moved, "points")
