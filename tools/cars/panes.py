"""The windows of every car, for bullets: the ones you can own (tools/cars) and the parked ones (tools/vehicles).

    python3 tools/cars/panes.py            run it again after a car's model was made again

It does two things with the finished models in unity/Assets/Resources:
  1. cuts every window out of the glass and makes it a piece of its own, Pane_0, Pane_1 .., so the game can break one. A model that
     has them already is left alone
  2. writes unity/Assets/Scripts/Cars/CarPanes.cs: the flat outline of each window, which way is out, and how big the car is.
     A bullet gets through those outlines and nothing else, see CarGlass.cs
Lamps have glass too. They're told apart by their place in the shared picture: window glass is in its right half.
"""
import json
import os

import numpy as np

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "Assets")
CARS = {"falke": "Cars", "kaze": "Cars", "hoshi": "Cars",
        "car_sedan": "City/Cars", "car_hatch": "City/Cars", "car_suv": "City/Cars", "car_van": "City/Cars", "car_ambulance": "City/Cars"}
SMALLEST = 0.03                         # square metres
WINDOWS = 0.5                           # of the picture's width: window glass is right of this
CORNERS = 8
KINDS = {5121: "u1", 5123: "u2", 5125: "u4", 5126: "f4"}
SIZES = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


class Model:
    def __init__(self, car):
        self.at = f"{ROOT}/Resources/{CARS[car]}/{car}"
        self.g = json.load(open(self.at + ".gltf"))
        self.raw = bytearray(open(self.at + ".bin", "rb").read())
        self.parent = {c: i for i, n in enumerate(self.g["nodes"]) for c in n.get("children", [])}

    def read(self, i):
        a = self.g["accessors"][i]; v = self.g["bufferViews"][a["bufferView"]]
        kind = np.dtype(KINDS[a["componentType"]]); n = SIZES[a["type"]]; size = kind.itemsize * n
        where = v.get("byteOffset", 0) + a.get("byteOffset", 0) + np.arange(a["count"])[:, None] * v.get("byteStride", size) + np.arange(size)
        return np.frombuffer(np.frombuffer(self.raw, "u1")[where].tobytes(), kind).reshape(-1, n)

    def add(self, numbers, kind, target, bounds=False):
        """Puts numbers at the end of the file. Returns their accessor."""
        g = self.g
        numbers = np.ascontiguousarray(numbers)
        while len(self.raw) % 4:
            self.raw.append(0)
        g["bufferViews"].append({"buffer": 0, "byteOffset": len(self.raw), "byteLength": numbers.nbytes, "target": target})
        self.raw += numbers.tobytes()
        a = {"bufferView": len(g["bufferViews"]) - 1, "componentType": next(k for k, v in KINDS.items() if v == numbers.dtype.str[1:]), "count": len(numbers), "type": kind}
        if bounds:
            a["min"], a["max"] = numbers.min(0).tolist(), numbers.max(0).tolist()
        g["accessors"].append(a)
        return len(g["accessors"]) - 1

    def place(self, i):
        """Where a part is in the car. None of the parts with glass is turned."""
        n = self.g["nodes"][i]
        assert "rotation" not in n and "scale" not in n and "matrix" not in n, n["name"]
        return np.array(n.get("translation", [0, 0, 0]), float) + (self.place(self.parent[i]) if i in self.parent else 0)

    def glass(self, i):
        """The glass of a part: (its primitive, corners, normals, picture places, triangles), or None."""
        n = self.g["nodes"][i]
        for p in self.g["meshes"][n["mesh"]]["primitives"] if "mesh" in n else []:
            if self.g["materials"][p["material"]]["name"] == "Glass":
                a = p["attributes"]
                return p, self.read(a["POSITION"]), self.read(a["NORMAL"]), self.read(a["TEXCOORD_0"]), self.read(p["indices"]).reshape(-1, 3).astype(int)
        return None

    def save(self):
        self.g["buffers"][0]["byteLength"] = len(self.raw)
        open(self.at + ".bin", "wb").write(self.raw)
        json.dump(self.g, open(self.at + ".gltf", "w"), separators=(",", ":"))


def loose(spots, tris):
    """Which loose piece each triangle belongs to."""
    same = np.unique(spots.round(3), axis=0, return_inverse=True)[1].ravel()[tris]
    up = list(range(same.max() + 1))

    def top(a):
        while up[a] != a:
            up[a] = up[up[a]]; a = up[a]
        return a

    for a, b, c in same:
        up[top(b)] = top(a); up[top(c)] = top(a)
    return np.array([top(a) for a in same[:, 0]])


def cut(m):
    """Every window becomes a part of its own, under the part it was in."""
    g = m.g
    number = 0
    for i in range(len(g["nodes"])):
        n = g["nodes"][i]
        if not n["name"].startswith(("Body", "Door", "Near")) or m.glass(i) is None:
            continue
        p, spots, normals, places, tris = m.glass(i)
        of = loose(spots, tris)
        stays = np.ones(len(tris), bool)
        for one in np.unique(of):
            mine = of == one
            t = spots[tris[mine]]
            area = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1).sum() / 2
            if area < SMALLEST or places[tris[mine]][..., 0].min() < WINDOWS:
                continue
            stays &= ~mine
            used, again = np.unique(tris[mine], return_inverse=True)
            part = {"attributes": {"POSITION": m.add(spots[used].astype("f4"), "VEC3", 34962, True), "NORMAL": m.add(normals[used].astype("f4"), "VEC3", 34962),
                                   "TEXCOORD_0": m.add(places[used].astype("f4"), "VEC2", 34962)},
                    "indices": m.add(again.reshape(-1).astype("u2"), "SCALAR", 34963), "material": p["material"]}
            g["meshes"].append({"name": f"Pane_{number}", "primitives": [part]})
            g["nodes"].append({"name": f"Pane_{number}", "mesh": len(g["meshes"]) - 1})
            n.setdefault("children", []).append(len(g["nodes"]) - 1)
            number += 1
        if stays.all():
            continue
        if stays.any():
            p["indices"] = m.add(tris[stays].reshape(-1).astype("u4" if tris.max() > 65535 else "u2"), "SCALAR", 34963)
        else:
            g["meshes"][n["mesh"]]["primitives"].remove(p)
    m.parent = {c: i for i, n in enumerate(g["nodes"]) for c in n.get("children", [])}
    return number


def outline(spots, normals):
    """The corners around one window on the plane that fits it best, counted the way Unity does, and the way out."""
    middle = (spots.min(0) + spots.max(0)) / 2
    axes = np.linalg.svd(np.unique(spots.round(3), axis=0) - middle, full_matrices=False)[2]
    flat = sorted(set(map(tuple, ((spots - middle) @ axes[:2].T).round(3))))
    cross = lambda o, a, b: (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    hull = []
    for row in (flat, flat[::-1]):
        side = []
        for p in row:
            while len(side) > 1 and cross(side[-2], side[-1], p) <= 0:
                side.pop()
            side.append(p)
        hull += side[:-1]
    while len(hull) > CORNERS:          # the corner that matters least goes
        lost = [abs(cross(hull[k - 1], hull[k], hull[(k + 1) % len(hull)])) for k in range(len(hull))]
        hull.pop(int(np.argmin(lost)))
    deep = np.median((spots - middle) @ axes[2])
    ring = (middle + np.array(hull) @ axes[:2] + deep * axes[2]) * [-1, 1, 1]           # Unity has x the other way around
    out = axes[2] * np.sign(axes[2] @ normals.mean(0)) * [-1, 1, 1]
    around = sum(np.cross(ring[k] - ring.mean(0), ring[(k + 1) % len(ring)] - ring.mean(0)) for k in range(len(ring)))
    return (ring if around @ out > 0 else ring[::-1]), out


def vec(v):
    return "new Vector3(%sf, %sf, %sf)" % tuple(f"{x:.3f}" for x in v)


def box(low, high):
    low, high = np.array(low, float), np.array(high, float)
    return f"new Bounds({vec((low + high) / 2)}, {vec(high - low)})"


def main():
    out = ["// Made by tools/cars/panes.py from the models. Don't change it by hand.", "using System.Collections.Generic;", "using UnityEngine;", "",
           "namespace DeadSix", "{",
           "    /// <summary>", "    /// The windows of each car, in the car's own space: the corners around every one, counted counterclockwise seen from outside, and the way out.",
           "    /// Number k is the part Pane_k of the model. body: the whole car. lower: what's under the windows, all metal. cabin: the room behind them.", "    /// </summary>",
           "    public class CarPanes", "    {", "        public Vector3[][] corners;", "        public Vector3[] outward;", "        public Bounds body, lower, cabin;", "",
           "        public static readonly Dictionary<string, CarPanes> Of = new Dictionary<string, CarPanes>", "        {"]
    for car in CARS:
        m = Model(car)
        names = {n["name"]: i for i, n in enumerate(m.g["nodes"])}
        if "Pane_0" not in names:
            print(car, "cut into", cut(m), "windows")
            m.save()
            names = {n["name"]: i for i, n in enumerate(m.g["nodes"])}
        rings, outs = [], []
        while f"Pane_{len(rings)}" in names:
            i = names[f"Pane_{len(rings)}"]
            _, spots, normals, _, tris = m.glass(i)
            ring, way = outline(spots[tris].reshape(-1, 3) + m.place(i), normals[tris].reshape(-1, 3))
            rings.append(ring); outs.append(way)
        # how big it is: its paint, without the doors, whose mirrors stick out
        paint = [m.g["accessors"][p["attributes"]["POSITION"]] for n in m.g["nodes"] if n["name"] in ("Body", "Near") and "mesh" in n
                 for p in m.g["meshes"][n["mesh"]]["primitives"] if m.g["materials"][p["material"]]["name"].startswith("Paint")]
        low, high = np.min([a["min"] for a in paint], 0), np.max([a["max"] for a in paint], 0)
        every = np.concatenate(rings)
        belt = every[:, 1].min() - 0.01
        wide = np.abs(every[:, 0]).max() + 0.02
        print(f"{car}: {len(rings)} windows, belt {belt:.2f}, {high - low}")
        out += [f'            ["{car}"] = new CarPanes', "            {",
                f"                body = {box(low, high)},",
                f"                lower = {box((low[0], 0.1, low[2]), (high[0], belt, high[2]))},",
                f"                cabin = {box((-wide, belt, every[:, 2].min() - 0.02), (wide, every[:, 1].max() + 0.08, every[:, 2].max() + 0.02))},",
                "                outward = new[] { " + ", ".join(vec(o) for o in outs) + " },",
                "                corners = new[]", "                {"]
        out += ["                    new[] { " + ", ".join(vec(p) for p in ring) + " }," for ring in rings]
        out += ["                },", "            },"]
    out += ["        };", "    }", "}", ""]
    with open(f"{ROOT}/Scripts/Cars/CarPanes.cs", "w") as f:
        f.write("\n".join(out))


if __name__ == "__main__":
    main()
