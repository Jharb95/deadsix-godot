"""Finds surfaces of the packed city that lie in exactly the same place and look the same way: the graphics card can't decide which of
the two to show, so they flicker ("z-fighting"). Run it after every build, it takes half a minute:

    python3 tools/city/flicker.py city_doors.json [all]

city_doors.json is written by build_city.gd into Godot's user folder. Says WRONG for everything at a doorway (inside, outside and the frame);
with "all" also counts what lies elsewhere. Reads unity/Assets/Resources/City/city.bytes, so it sees what the game shows.
What nobody can see, such as the back of a door frame against its wall, doesn't count. Needs numpy, numba and what draw_city.py needs.
"""
import json
import os
import sys
from collections import defaultdict

import numba
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "unity"))
import draw_city

GAP = 0.0006            # closer together than this counts as the same place. Prints lie 1 to 2 mm in front of what they're on, and that's enough:
                        # Unity's depth is far more exact than that, also from across the street
LEAST = 3e-4            # smaller spots don't count, in square metres
CELL = 1.0
SHUT = 0.171            # how far back a shut door lies in its wall (DEEP in facade.gd): behind it there's nothing to see
FARTHER = (4, 5)        # the simpler versions for further away (MIDFAR and BIGFAR in pack_city.py)


def triangles(c):
    """Every triangle that is drawn up close: its corners, the way it faces, its look, color, and which thing it's part of."""
    out = [[] for _ in range(5)]
    for number, (s, room, group, shadow, m, color) in enumerate(c["things"]):
        if group in FARTHER or shadow & 2:              # parked cars are put in by the game, from other files
            continue
        for sub, look, at, normal, tint, uv, pane, index, stock in c["shapes"][s]:
            i = index.reshape(-1, 3).astype(np.int64)
            t = (at @ m[:, :3].T + m[:, 3]).astype(float)[i]
            n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]) * np.sign(np.linalg.det(m[:, :3]))
            size = np.linalg.norm(n, axis=1)
            k = size > 1e-4
            for o, v in zip(out, (t[k], n[k] / size[k][:, None], np.full(k.sum(), look), (tint.astype(int) * color // 255)[i[k][:, 0]], np.full(k.sum(), number))):
                o.append(v)
    return [np.concatenate(o) for o in out]


@numba.njit(cache=True)
def cell_of(x, y, z):
    return ((int(np.floor(x / CELL)) + 4000) * 1000 + int(np.floor(y / CELL)) + 300) * 8000 + int(np.floor(z / CELL)) + 4000


@numba.njit(cache=True)
def sort_in(tri, key, own):
    """Which cells of the city each triangle is in. Without room to write it down it only counts."""
    k = 0
    for i in range(len(tri)):
        lo, hi = np.empty(3, np.int64), np.empty(3, np.int64)
        for a in range(3):
            lo[a], hi[a] = int(np.floor((tri[i, :, a].min() - GAP) / CELL)), int(np.floor((tri[i, :, a].max() + GAP) / CELL))
        for x in range(lo[0], hi[0] + 1):
            for y in range(lo[1], hi[1] + 1):
                for z in range(lo[2], hi[2] + 1):
                    if len(key):
                        key[k], own[k] = ((x + 4000) * 1000 + y + 300) * 8000 + z + 4000, i
                    k += 1
    return k


@numba.njit(cache=True)
def shared(a, b, n):
    """How much of triangle a lies on b, and the middle of that part."""
    w = np.argmax(np.abs(n))
    u, v = (w + 1) % 3, (w + 2) % 3
    p, q = np.empty((12, 2)), np.empty((12, 2))
    m = 3
    for i in range(3):
        p[i, 0], p[i, 1] = a[i, u], a[i, v]
    turn = np.sign((b[1, u] - b[0, u]) * (b[2, v] - b[0, v]) - (b[1, v] - b[0, v]) * (b[2, u] - b[0, u]))
    for e in range(3):
        x, y = b[e, u], b[e, v]
        dx, dy = b[(e + 1) % 3, u] - x, b[(e + 1) % 3, v] - y
        k = 0
        for i in range(m):
            j = (i + 1) % m
            c, d = turn * (dx * (p[i, 1] - y) - dy * (p[i, 0] - x)), turn * (dx * (p[j, 1] - y) - dy * (p[j, 0] - x))
            if c >= 0:
                q[k] = p[i]
                k += 1
            if (c >= 0) != (d >= 0):
                q[k] = p[i] + (p[j] - p[i]) * (c / (c - d))
                k += 1
        m = k
        if m < 3:
            return 0.0, a[0]
        p[:m] = q[:m]
    size = 0.0
    for i in range(m):
        j = (i + 1) % m
        size += p[i, 0] * p[j, 1] - p[j, 0] * p[i, 1]
    at = np.empty(3)
    at[u], at[v] = p[:m, 0].mean(), p[:m, 1].mean()
    at[w] = a[0, w] - (n[u] * (at[u] - a[0, u]) + n[v] * (at[v] - a[0, v])) / n[w]
    return abs(size) / 2 / abs(n[w]), at


@numba.njit(cache=True)
def pairs(key, own, tri, way, look, color, thing, out, num):
    k = s = 0
    while s < len(key):
        e = s
        while e < len(key) and key[e] == key[s]:
            e += 1
        for x in range(s, e):
            i = own[x]
            for y in range(x + 1, e):
                j = own[y]
                if way[i, 0] * way[j, 0] + way[i, 1] * way[j, 1] + way[i, 2] * way[j, 2] < 0.9998:
                    continue
                if look[i] == look[j] and thing[i] == thing[j] and np.abs(color[i] - color[j]).max() < 3:
                    continue                            # looks exactly the same: nobody can tell which of them is drawn
                far = 0.0
                for q in range(3):
                    far = max(far, abs(way[i, 0] * (tri[j, q, 0] - tri[i, 0, 0]) + way[i, 1] * (tri[j, q, 1] - tri[i, 0, 1]) + way[i, 2] * (tri[j, q, 2] - tri[i, 0, 2])))
                if far > GAP:
                    continue
                size, at = shared(tri[i], tri[j], way[i])
                if size < LEAST or cell_of(at[0], at[1], at[2]) != key[s]:      # a pair can be in many cells, but counts once
                    continue
                if k < len(out):
                    out[k, 0], out[k, 1] = i, j
                    num[k, 0], num[k, 1:] = size, at
                k += 1
        s = e
    return k


@numba.njit(cache=True)
def covers(t, n, q):
    """Does this triangle cover a spot in its own plane?"""
    for a in range(3):
        e, f = t[(a + 1) % 3] - t[a], q - t[a]
        if n[0] * (e[1] * f[2] - e[2] * f[1]) + n[1] * (e[2] * f[0] - e[0] * f[2]) + n[2] * (e[0] * f[1] - e[1] * f[0]) < 0:
            return False
    return True


@numba.njit(cache=True)
def inside(key, own, tri, way, at, n):
    """Is the space right in front of this spot inside something solid? Then the first thing a line from there meets shows its back."""
    near, back = 3.0, False
    start = at + n * 0.004
    c = cell_of(at[0], at[1], at[2])
    for y in range(np.searchsorted(key, c), len(key)):      # something flat against it
        if key[y] != c:
            break
        j = own[y]
        if np.dot(way[j], n) < -0.9998 and abs(np.dot(way[j], at - tri[j, 0])) < 0.001 and covers(tri[j], way[j], at):
            return True
    # a line through the exact middle can slip through between two triangles
    n = n + np.array([0.0131, 0.0173, 0.0117])
    last = -1
    for step in range(31):
        p = start + n * (step * 0.1)
        c = cell_of(p[0], p[1], p[2])
        if c == last:
            continue
        last = c
        for y in range(np.searchsorted(key, c), len(key)):
            if key[y] != c:
                break
            j = own[y]
            d = np.dot(way[j], n)
            if abs(d) < 1e-6:
                continue
            t = np.dot(way[j], tri[j, 0] - start) / d
            if t < 0 or t >= near:
                continue
            if covers(tri[j], way[j], start + n * t):
                near, back = t, d > 0
    return back


@numba.njit(cache=True, parallel=True)
def hidden(key, own, tri, way, spots, ways):
    out = np.zeros(len(spots), np.bool_)
    for i in numba.prange(len(spots)):
        out[i] = inside(key, own, tri, way, spots[i], ways[i])
    return out


def find():
    """Gives back every pair somebody could see: how big, where (Unity's directions), the way it faces, the two looks, the two colors, the two things."""
    c = draw_city.load()
    tri, way, look, color, thing = triangles(c)
    # Unity goes round the corners the other way: turn them, so that they all go counterclockwise as seen from the side they face
    if np.einsum("ij,ij->i", np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), way).mean() < 0:
        tri = tri[:, ::-1].copy()
    n = sort_in(tri, np.empty(0, np.int64), np.empty(0, np.int64))
    key, own = np.empty(n, np.int64), np.empty(n, np.int64)
    sort_in(tri, key, own)
    order = np.argsort(key, kind="stable")
    key, own = key[order], own[order]
    out, num = np.empty((1000000, 2), np.int64), np.empty((1000000, 4))
    n = pairs(key, own, tri, way, look, color, thing, out, num)
    if n > len(out):
        sys.exit(f"{n} pairs: far too many, something big is there twice")
    out, num = out[:n], num[:n]
    k = ~hidden(key, own, tri, way, num[:, 1:].copy(), way[out[:, 0]])
    k &= ~((way[out[:, 0], 1] < -0.9) & (num[:, 2] < 0.6))        # looking down, and no higher than your knees
    out, num = out[k], num[k]
    return num[:, 0], num[:, 1:], way[out[:, 0]], look[out], color[out], thing[out]


def at_doors(doors, at):
    """For each door which spots lie around it, and where, as seen from the door: along it, up and out of it."""
    p = at * [-1, 1, 1]
    for number, (x, y, z, ax, az, a, e, high, thick) in enumerate(doors):
        q = p - [x, y, z]
        u, v = q[:, 0] * ax + q[:, 2] * az, q[:, 2] * ax - q[:, 0] * az
        k = np.nonzero((u > a - 0.3) & (u < e + 0.3) & (q[:, 1] > -0.1) & (q[:, 1] < high + 0.3) & (v > (-thick - 1 if thick else -SHUT)) & (v < 1))[0]
        yield number, k, np.stack([u - a, q[:, 1], v], 1)[k]


def main():
    size, at, way, look, color, thing = find()
    if len(size) and "all" in sys.argv:
        print(f"{len(size)} spots in the whole city, {size.sum():.1f} m2")
    doors = json.load(open(sys.argv[1]))
    found, bad = defaultdict(lambda: [0, 0.0, set(), 0.0, None]), set()
    for number, k, where in at_doors(doors, at):
        for i, w in zip(k, where):
            g = found[tuple(sorted(look[i].tolist())), tuple(np.round(way[i]).astype(int).tolist()) if abs(way[i, 1]) > 0.9 else "side"]
            g[0], g[1] = g[0] + 1, g[1] + size[i]
            g[2].add(number)
            bad.add(number)
            if size[i] > g[3]:
                g[3], g[4] = size[i], f"{w[0]:.2f} along, {w[1]:.3f} up, {w[2]:.2f} out of door {number}, at {' '.join(f'{x:.2f}' for x in at[i])}, colors {color[i].tolist()}"
    for (looks, faces), g in sorted(found.items(), key=lambda q: -len(q[1][2])):
        print(f"WRONG: looks {looks} {faces} in the same place at {len(g[2])} doors, {g[1]:.3f} m2, most: {g[4]}")
    print(f"{len(doors)} doors looked at, {len(bad)} of them flicker")


if __name__ == "__main__":
    main()
