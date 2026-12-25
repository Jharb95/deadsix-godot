"""Paints every surface you can see from its back side pink. Unity doesn't draw those, so they'd be holes; Blender's pictures hide it.
   python3 tools/vehicles/facing.py <picture out> <file.gltf> ...      one row per file: close-up version, then the far one"""
import json, os, sys
import moderngl
import numpy as np
from PIL import Image

W, H = 480, 300
VIEWS = [(3.4, .5, 4.6), (-3.4, .5, -4.6), (4.6, .35, 0), (0, 3.4, 5)]


def look(eye):
    eye = np.array(eye, float); f = np.array([0, .7, 0]) - eye; f /= np.linalg.norm(f); r = np.cross(f, [0, 1, 0]); r /= np.linalg.norm(r); u = np.cross(r, f)
    v = np.eye(4); v[:3, :3] = r, u, -f; v[:3, 3] = -v[:3, :3] @ eye; n, a, t = .1, 30, np.tan(np.radians(26))
    return np.array([[H / W / t, 0, 0, 0], [0, 1 / t, 0, 0], [0, 0, -(a + n) / (a - n), -2 * a * n / (a - n)], [0, 0, -1, 0]]) @ v


gl = moderngl.create_standalone_context(backend="egl")
p = gl.program("#version 330\nin vec3 q, n; uniform mat4 m; out vec3 N; void main() { N = n; gl_Position = m * vec4(q, 1); }",
               "#version 330\nin vec3 N; out vec4 c; void main() { c = gl_FrontFacing ? vec4(vec3(.25 + .6 * abs(dot(normalize(N), normalize(vec3(.4, .8, .5))))), 1) : vec4(1, 0, .8, 1); }")
screen = gl.framebuffer([gl.texture((W, H), 4)], gl.depth_renderbuffer((W, H))); screen.use(); gl.enable(moderngl.DEPTH_TEST); rows = []
for path in sys.argv[2:]:
    d = json.load(open(path)); b = open(path[:-5] + ".bin", "rb").read()
    def read(i):
        a = d["accessors"][i]; w = {"VEC3": 3, "SCALAR": 1}[a["type"]]
        return np.frombuffer(b, {5126: "<f4", 5123: "<u2", 5125: "<u4"}[a["componentType"]], a["count"] * w, d["bufferViews"][a["bufferView"]]["byteOffset"]).reshape(-1, w)
    for mesh in d["meshes"]:
        q = np.concatenate([np.concatenate([read(x["attributes"][k]) for k in ("POSITION", "NORMAL")], 1)[read(x["indices"]).ravel()] for x in mesh["primitives"] if d["materials"][x["material"]]["name"] != "Glass"])
        points = gl.vertex_array(p, [(gl.buffer(q.astype("f4").tobytes()), "3f 3f", "q", "n")]); row = []
        for eye in VIEWS:
            gl.clear(.55, .6, .65); p["m"].write(look(eye).T.astype("f4").tobytes()); points.render(); row.append(np.frombuffer(screen.read(components=3), np.uint8).reshape(H, W, 3)[::-1])
        rows.append(np.concatenate(row, 1)); pink = (rows[-1] == (255, 0, 204)).all(2).reshape(H, 4, W).sum((0, 2))
        print(os.path.basename(path), mesh["name"], "pink dots per view:", pink.tolist())
Image.fromarray(np.concatenate(rows)).save(sys.argv[1])
