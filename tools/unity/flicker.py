"""Finds surfaces of a scene that lie in exactly the same place and face the same way. The graphics card can't decide which one
is in front, so they flicker as you move.

    python3 tools/unity/check.py --play            (once, it builds mini.dll)
    mini.dll scene Downtown /tmp/downtown.json     (or Range, Home)
    python3 tools/unity/flicker.py /tmp/downtown.json

The Trenches has its own: tools/city/flicker.py. A pair inside one model has to be fixed in the model, two different things by
moving one of them a few millimetres. Needs numpy.

    python3 tools/unity/flicker.py --fix MODEL.gltf ...

does that for models: of two parts in the same place, the smaller one (a window frame, a plinth) comes forward by 3 mm.
"""
import collections
import json
import os
import sys

import numpy as np

SAME = 0.0008       # metres: further apart doesn't flicker with our cameras
SPOT = 0.0004       # square metres: smaller ones nobody sees
LIFT = 0.003        # metres: how far --fix moves a surface
files = {}


def model(path):
    """Every part of a mesh in a .gltf: corners, faces, material's name, seen from both sides or not."""
    file, number = path.rsplit("#", 1)
    if file not in files:
        g = json.load(open(file))
        files[file] = g, [open(os.path.join(os.path.dirname(file), b["uri"]), "rb").read() for b in g["buffers"]]
    g, buffers = files[file]

    def read(i):
        a = g["accessors"][i]
        v = g["bufferViews"][a["bufferView"]]
        kind = np.dtype({5120: "i1", 5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]])
        wide = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
        step = v.get("byteStride") or kind.itemsize * wide
        start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
        raw = np.lib.stride_tricks.as_strided(np.frombuffer(buffers[v["buffer"]], np.uint8, offset=start), (a["count"], kind.itemsize * wide), (step, 1))
        out = np.frombuffer(raw.tobytes(), kind).reshape(-1, wide)
        return out / np.iinfo(kind).max if a.get("normalized") else out

    for p in g["meshes"][int(number)]["primitives"]:
        look = g.get("materials", [{}])[p.get("material", 0)]
        yield read(p["attributes"]["POSITION"]) * [-1, 1, 1], read(p["indices"]).reshape(-1, 3)[:, ::-1].astype(int), look.get("name", "?"), look.get("doubleSided", False)


def shared(a, b):
    """The part two flat triangles share."""
    side = lambda p, q, r: (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0])
    turn = 1 if side(*b) > 0 else -1
    left = list(a)
    for i in range(3):
        p, q, keep = b[i], b[(i + 1) % 3], []
        for k, r in enumerate(left):
            s = left[(k + 1) % len(left)]
            f, h = side(p, q, r) * turn, side(p, q, s) * turn
            if f >= 0:
                keep.append(r)
            if (f >= 0) != (h >= 0):
                keep.append(r + (s - r) * (f / (f - h)))
        left = keep
        if len(left) < 3:
            return 0, None
    return sum(abs(side(left[0], left[k], left[k + 1])) for k in range(1, len(left) - 1)) / 2, np.mean(left, 0)


def open_to(point, way, tri, low, high):
    """Can anybody look at this spot from that side? Something right in front of it in every direction means no.
    So does the back of a face, however far: then this is the inside of something hollow."""
    a = np.cross(way, [1, 0, 0] if abs(way[1]) > 0.9 else [0, 1, 0])
    a /= np.linalg.norm(a)
    b = np.cross(way, a)
    start = point + way * 0.002
    if start[1] < -0.01:
        return False                        # under the street
    near = ((high > start - 3) & (low < start + 3)).all(1)
    t = tri[near]
    for side, up in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (0.7, 0.7), (-0.7, -0.7), (0.7, -0.7), (-0.7, 0.7)):
        ray = way + (a * side + b * up) * 0.9
        ray /= np.linalg.norm(ray)
        e1, e2 = t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]
        h = np.cross(ray, e2)
        det = np.einsum("ij,ij->i", e1, h)
        ok = np.abs(det) > 1e-12
        f = 1 / np.where(ok, det, 1)
        s = start - t[:, 0]
        u = f * np.einsum("ij,ij->i", s, h)
        q = np.cross(s, e1)
        v = f * (q @ ray)
        far = f * np.einsum("ij,ij->i", e2, q)
        hit = ok & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (far > 1e-5) & (far < 3)
        if not hit.any():
            return True
        first = np.flatnonzero(hit)[np.argmin(far[hit])]
        if far[first] > 0.7 and np.dot(np.cross(e1[first], e2[first]), ray) < 0:
            return True
    return False


def pairs(tri, owner, double):
    """Every two faces of different owners in the same place: which two, how much they share, where, and from which side."""
    n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    n /= np.linalg.norm(n, axis=1)[:, None]
    # a surface seen from both sides also flickers with one that faces the other way
    flip = (n[:, 0] + n[:, 1] * 1.7 + n[:, 2] * 2.9) < 0
    way = np.where(flip[:, None], -n, n)
    d = np.einsum("ij,ij->i", way, tri[:, 0])
    planes = collections.defaultdict(list)
    keys = np.round(way * 50).astype(int)
    slot = np.floor(d / 0.01).astype(int)
    for i in range(len(tri)):
        planes[(*keys[i], slot[i])].append(i)
        if d[i] - slot[i] * 0.01 < SAME:
            planes[(*keys[i], slot[i] - 1)].append(i)
    low, high = tri.min(1), tri.max(1)
    done = set()
    for all_ in planes.values():
        all_ = np.array(all_)
        if len(all_) < 2 or (owner[all_] == owner[all_[0]]).all():
            continue
        axis = int(np.argmax(high[all_].max(0) - low[all_].min(0) - (high[all_] - low[all_]).mean(0)))
        all_ = all_[np.argsort(low[all_, axis])]
        lows = low[all_, axis]
        for k, i in enumerate(all_):
            near = all_[k + 1:np.searchsorted(lows, high[i, axis])]
            thick = high[near] - low[near] > 1e-3
            near = near[(owner[near] != owner[i]) & (np.abs(d[near] - d[i]) < SAME) & (np.abs(way[near] @ way[i]) > 0.99999)
                        & ((high[near] > low[i] + 1e-4) | ~thick).all(1) & ((low[near] < high[i] - 1e-4) | ~thick).all(1)]
            for j in near:
                if (min(i, j), max(i, j)) in done or flip[i] != flip[j] and not (double[i] or double[j]):
                    continue
                done.add((min(i, j), max(i, j)))
                u = np.cross(way[i], [1, 0, 0] if abs(way[i][1]) > 0.9 else [0, 1, 0])
                u /= np.linalg.norm(u)
                v = np.cross(way[i], u)
                area, mid = shared(np.stack([tri[i] @ u, tri[i] @ v], 1), np.stack([tri[j] @ u, tri[j] @ v], 1))
                if area < SPOT:
                    continue
                at = u * mid[0] + v * mid[1] + way[i] * d[i]
                for side in (1, -1):        # from which side both are drawn. Two that face the same way are only looked at from there
                    if (flip[i] != flip[j] or flip[i] != (side > 0)) and all(double[k] or (flip[k] != (side > 0)) for k in (i, j)):
                        yield i, j, area, at, way[i] * side


def big(tri):
    return np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1) > 2 * SPOT


def look_through(file):
    scene = json.load(open(file))
    corners, owners, doubles = [], [], []
    everything = []             # the tiny faces too: they can hide a spot
    names = []                  # one for each part, by its owner number
    for t in scene["things"]:
        if t["bones"] or t["layer"] not in (0, 8):
            continue
        at = np.array(t["at"]).reshape(4, 3)
        if t["from"]:
            parts = model(t["from"])
        elif t["points"] and t["faces"]:
            parts = [(np.array(t["points"]).reshape(-1, 3), np.array(t["faces"]).reshape(-1, 3), "", False)]
        else:
            continue
        for i, (points, faces, look, double) in enumerate(parts):
            if t["looks"] and t["looks"][min(i, len(t["looks"]) - 1)]:
                look = t["looks"][min(i, len(t["looks"]) - 1)]["name"]
            tri = (points @ at[1:] + at[0])[faces]
            if np.linalg.det(at[1:]) < 0:
                tri = tri[:, ::-1]
            everything.append(tri)
            some = big(tri)
            corners.append(tri[some])
            owners.append(np.full(some.sum(), len(names)))
            doubles.append(np.full(some.sum(), double))
            names.append((t["name"], look))
    tri, owner = np.concatenate(corners), np.concatenate(owners)
    found = collections.defaultdict(list)
    for i, j, area, at, way in pairs(tri, owner, np.concatenate(doubles)):
        a, b = sorted((names[owner[i]], names[owner[j]]))
        if a[1] != b[1] or not a[1]:                            # the same picture twice looks the same
            found[a, b].append((area, at, way))
    print(f"{len(names)} parts, {len(tri)} faces")
    whole = np.concatenate(everything)
    low, high = whole.min(1), whole.max(1)
    shown = []
    for (a, b), spots in found.items():
        spots.sort(key=lambda x: -x[0])
        some = spots[:: max(1, len(spots) // 24)][:24]          # looking at each of them would take too long
        seen = [x for x in some if open_to(x[1], x[2], whole, low, high)]
        if seen:
            shown.append((sum(x[0] for x in spots) * len(seen) / len(some), len(spots), a, b, seen[0]))
    print(f"{len(shown)} pairs in the same place that somebody can see" + (":" if shown else ""))
    for area, count, a, b, (_, at, way) in sorted(shown, key=lambda x: -x[0])[:60]:
        print(f"{area * 1e4:8.0f} cm2, {count:4} spots, at {' '.join(f'{x:.2f}' for x in at)} facing {' '.join(f'{x:.1f}' for x in way)}: "
              f"{a[0]} [{a[1]}] = {b[0]} [{b[1]}]")


def fix(path):
    """Moves the smaller part of every pair in a model forward. Only corners of flat faces that share a spot, so nothing opens up."""
    files.clear()
    g = json.load(open(path))
    at = os.path.join(os.path.dirname(path), g["buffers"][0]["uri"])
    data = bytearray(open(at, "rb").read())
    moved = 0
    for m, mesh in enumerate(g["meshes"]):
        parts = [(p @ np.diag([-1, 1, 1]), f[:, ::-1], double) for p, f, _, double in model(f"{path}#{m}")]     # in the file's own directions
        tris = [p[f] for p, f, _ in parts]
        size = [np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1).sum() for t in tris]
        owner = np.concatenate([np.full(len(t), i) for i, t in enumerate(tris)])
        number = np.concatenate([np.arange(len(t)) for t in tris])
        whole = np.concatenate(tris)
        double = np.concatenate([np.full(len(t), d) for t, (_, _, d) in zip(tris, parts)])
        low, high = whole.min(1), whole.max(1)
        some = np.flatnonzero(big(whole))
        push = [collections.defaultdict(list) for _ in parts]                   # corner: ways it has to go
        for i, j, area, spot, way in pairs(whole[some], owner[some], double[some]):
            i, j = some[i], some[j]
            k = i if size[owner[i]] < size[owner[j]] else j
            if not open_to(spot, way, whole, low, high):
                continue
            n = np.cross(whole[k][1] - whole[k][0], whole[k][2] - whole[k][0])      # its own front. Back to back that's right from both sides
            for corner in parts[owner[k]][1][number[k]]:
                push[owner[k]][corner].append(n / np.linalg.norm(n))
        if high[:, 1].max() - low[:, 1].min() < 0.5:                            # a drain: through the grate you see its bottom, which lies on the street
            bottom = low[:, 1].min()
            up = np.array([0, 0.02 - bottom, 0])                                # open_to doesn't look under the street
            for k in some[(high[some, 1] - bottom < SAME)]:
                corners = whole[k]
                if any(open_to(np.array([1 - a - b, a, b]) @ corners + up, np.array([0.0, 1, 0]), whole + up, low + up, high + up)
                       for a in np.arange(0.05, 1, 0.1) for b in np.arange(0.05, 1 - a, 0.1)):
                    for corner in parts[owner[k]][1][number[k]]:
                        push[owner[k]][corner].append(np.array([0.0, 2, 0]))          # over the lines on the street too
        for i, (p, primitive) in enumerate(zip(push, mesh["primitives"])):
            a = g["accessors"][primitive["attributes"]["POSITION"]]
            v = g["bufferViews"][a["bufferView"]]
            for corner, ways in p.items():
                all_ = []
                for w in ways:
                    if not any(np.dot(w, x) > 0.99 * np.dot(x, x) for x in all_):
                        all_.append(w)
                by = v.get("byteOffset", 0) + a.get("byteOffset", 0) + corner * v.get("byteStride", 12)
                was = np.frombuffer(bytes(data[by:by + 12]), "<f4")
                data[by:by + 12] = (was + sum(all_) * LIFT).astype("<f4").tobytes()
                moved += 1
            points = np.frombuffer(bytes(data), np.uint8)
            start, step = v.get("byteOffset", 0) + a.get("byteOffset", 0), v.get("byteStride", 12)
            q = np.stack([points[start + k:start + k + a["count"] * step - k:step][:a["count"]] for k in range(12)], 1).tobytes()
            q = np.frombuffer(q, "<f4").reshape(-1, 3)
            a["min"], a["max"] = q.min(0).tolist(), q.max(0).tolist()
    if moved:
        open(at, "wb").write(data)
        json.dump(g, open(path, "w"), separators=(",", ":"))
    print(f"{os.path.basename(path)}: {moved} corners moved")


if __name__ == "__main__":
    if sys.argv[1] == "--fix":
        for each in sys.argv[2:]:
            fix(each)
    else:
        look_through(sys.argv[1])
