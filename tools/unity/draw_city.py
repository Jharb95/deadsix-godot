"""Draws the Unity version's loot city without Unity, with the same file, pictures and City.hlsl it uses there.

    python3 tools/unity/draw_city.py OUT.png X Y Z YAW [PITCH] [more pictures, 6 values each]     (Unity's directions, degrees)

It's NOT exactly how it looks in Unity: shadows, reflections, bloom and the finish of the picture are simpler here.
Needs numpy, pillow, moderngl, and glslangValidator and spirv-cross (apt: glslang-tools spirv-cross).
"""
import gzip
import os
import re
import struct
import subprocess
import sys
import tempfile

import moderngl
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
CITY = os.path.join(HERE, "..", "..", "unity", "Assets", "Resources", "City")
REACH = [(0, 1e9), (0, 130), (0, 65), (0, 30), (30, 130), (30, 1e9)]       # the same as in CityMap.cs
MOON = np.array([0.45078957, 0.62108785, 0.64112294])

MAIN = """
#define TEXTURE2D(t) Texture2D<float4> t
#define TEXTURE2D_ARRAY(t) Texture2DArray<float4> t
#define TEXTURE3D(t) Texture3D<float4> t
#define SAMPLER(s) SamplerState s
#define SAMPLE_TEXTURE2D(t, s, uv) t.Sample(s, uv)
#define SAMPLE_TEXTURE2D_LOD(t, s, uv, l) t.SampleLevel(s, uv, l)
#define SAMPLE_TEXTURE2D_ARRAY(t, s, uv, i) t.Sample(s, float3(uv, i))
#define SAMPLE_TEXTURE3D_LOD(t, s, uv, l) t.SampleLevel(s, uv, l)
#include "City.hlsl"
float4 Eye;
float4 Moon;
float4 LampAt[96];
float4 LampTo[96];
float4 LampColor[96];
struct In { float4 cs : SV_Position; float3 at : A; float3 n : B; float4 tint : C; float2 uv : D; nointerpolation float4 more : E; };
float3 Shine(Surf s, float3 v, float3 l, float3 light)
{
    float3 h = normalize(v + l);
    float nl = saturate(dot(s.normal, l)), nh = saturate(dot(s.normal, h)), lh = saturate(dot(l, h));
    float a = max(s.rough * s.rough, 0.002), d = nh * nh * (a * a - 1.0) + 1.00001;
    float3 f0 = lerp(0.04, s.color, s.metal);
    return (s.color * (1.0 - s.metal) * 0.96 + f0 * (a * a / (d * d * max(0.1, lh * lh) * (a * 4.0 + 2.0)))) * light * nl;
}
float4 main(In i) : SV_Target
{
    float3 at = i.at, n = normalize(i.n), v = normalize(Eye.xyz - at), mirror = 0;
    if (Eye.w > 0.5)
        return float4(Heaven(-v, Moon.xyz), 1);
    int look = (int)(i.more.x * 255.0 + 0.5), room = (int)(i.more.y * 255.0 + 0.5), sub = (int)(Moon.w + 0.5);
    Surf s;
    if (sub == 0) s = Look(at, n, i.tint, i.uv, look, room, Eye.xyz);
    else if (sub == 1) s = Window(at, n, i.tint, i.uv, i.more.zw * 12.75, room, Eye.xyz, mirror);
    else if (sub == 2) s = Holed(at, n, i.tint, i.uv, look, room, Eye.xyz);
    else if (sub == 3) { s = Look(at, n, i.tint, i.uv, look, room, Eye.xyz); s.alpha = 0.22; }
    else s = Water(at, room, Eye.xyz, 3.0, mirror);
    clip(s.alpha - (sub == 2 ? 0.4 : 0.0));
    float3 c = s.color * (1.0 - s.metal) * s.light + s.glow + mirror;
    c += lerp(0.04, s.color, s.metal) * (1.0 - s.rough) * SkyLight * s.sky * (sub == 1 || sub == 4 ? 0.0 : 1.0);
    c += Shine(s, v, Moon.xyz, float3(0.62, 0.74, 1.0) * 0.32 * smoothstep(0.5, 0.9, s.sky));
    for (int k = 0; k < 96; k++)
    {
        float3 to = LampAt[k].xyz - at;
        float far = length(to), edge = saturate(1.0 - pow(far / LampAt[k].w, 4.0));
        float cone = LampTo[k].w < -1.0 ? 1.0 : smoothstep(LampTo[k].w, 1.0, dot(-to / far, LampTo[k].xyz));
        c += Shine(s, v, to / far, LampColor[k].rgb * (edge * edge * cone / max(far, 0.5)));
    }
    float fog = 1.0 - exp(-length(Eye.xyz - at) * 0.0028);
    return float4(lerp(c, float3(0.13, 0.18, 0.32), fog), s.alpha);
}
"""
VERTEX = """#version 330
uniform mat4 view;
in vec3 pos; in vec3 normal; in vec4 color; in vec2 uv; in vec4 more;
out vec3 i_at; out vec3 i_n; out vec4 i_tint; out vec2 i_uv; flat out vec4 i_more;
void main() { i_at = vec3(-pos.x, pos.yz); i_n = vec3(-normal.x, normal.yz); i_tint = color; i_uv = uv; i_more = more; gl_Position = view * vec4(pos, 1); }
"""


def fragment():
    work = tempfile.mkdtemp()
    open(work + "/a.hlsl", "w").write(MAIN)
    run = lambda *a: subprocess.run(a, capture_output=True, text=True)
    r = run("glslangValidator", "-D", "-V", "-S", "frag", "-e", "main", "--auto-map-bindings", "--auto-map-locations", "-I" + CITY, "-o", work + "/a.spv", work + "/a.hlsl")
    if not os.path.exists(work + "/a.spv"):
        sys.exit(r.stdout + r.stderr)
    r = run("spirv-cross", work + "/a.spv", "--version", "330", "--no-es", "--no-420pack-extension")
    if r.returncode:
        sys.exit(r.stderr)
    return r.stdout


class Read:
    def __init__(self, data):
        self.b, self.at = data, 0

    def get(self, how):
        v = struct.unpack_from("<" + how, self.b, self.at)
        self.at += struct.calcsize("<" + how)
        return v if len(v) > 1 else v[0]

    def many(self, kind, *shape):
        n = int(np.prod(shape))
        a = np.frombuffer(self.b, kind, n, self.at).reshape(shape)
        self.at += a.nbytes
        return a


def load():
    r = Read(gzip.open(os.path.join(CITY, "city.bytes")).read())
    c = {"version": r.get("i")}
    c["surfaces"], c["models"], looks = r.get("iii")
    c["look"] = r.many(np.float32, looks * 4, 4)
    c["room"] = r.many(np.float32, r.get("i") * 6, 4)
    c["light"] = []
    for _ in range(2):
        w, h, d = r.get("iii")
        c["light"].append(((w, h, d), r.many(np.uint8, 3, w * h * d).T))
    shapes = []
    for _ in range(r.get("i")):
        pieces = []
        for _ in range(r.get("B")):
            sub, look, n, k = r.get("BBii")
            pieces.append((sub, look, r.many(np.float32, n, 3), r.many(np.int8, n, 3), r.many(np.uint8, n, 4), r.many(np.float32, n, 2), r.many(np.uint8, n, 2),
                           r.many(np.uint16 if n < 65536 else np.uint32, k)))
        shapes.append(pieces)
    c["shapes"] = shapes
    c["things"] = [(*r.get("iBBB"), r.many(np.float32, 3, 4), r.many(np.uint8, 4)) for _ in range(r.get("i"))]
    c["lamps"] = r.many(np.float32, r.get("i"), 12)
    return c


def corners(c, eye):
    """Everything you could see from here, for each of the five materials."""
    kind = np.dtype([("pos", "f4", 3), ("normal", "i1", 4), ("color", "u1", 4), ("uv", "f4", 2), ("more", "u1", 4)])
    out = [[] for _ in range(5)]
    for s, room, group, shadow, m, color in c["things"]:
        far = np.linalg.norm(m[:, 3] - eye)
        if not REACH[group][0] <= far < REACH[group][1]:
            continue
        flip = np.linalg.det(m[:, :3]) < 0
        for sub, look, at, normal, tint, uv, pane, index in c["shapes"][s]:
            a = np.zeros(len(at), kind)
            a["pos"] = at @ m[:, :3].T + m[:, 3]
            n = normal.astype(np.float32) @ m[:, :3].T
            a["normal"][:, :3] = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-5) * 127
            a["color"] = tint.astype(np.uint16) * color // 255
            a["uv"], a["more"][:, 0], a["more"][:, 1], a["more"][:, 2:] = uv, look, room, pane
            out[sub].append(a[index.reshape(-1, 3)[:, ::-1].reshape(-1) if flip else index])
    return [np.concatenate(x) if x else None for x in out]


def main():
    c = load()
    gl = moderngl.create_standalone_context(backend="egl")
    size = (1280, 720)
    if "--big" in sys.argv:
        sys.argv.remove("--big")
        size = (1920, 1080)
    code = fragment()
    p = gl.program(vertex_shader=VERTEX, fragment_shader=code)
    # the numbers City.hlsl gets handed are one block of fours
    where, end = {}, 0
    for name, many in re.findall(r"^    (?:vec4|float) (\w+)(?:\[(\d+)\])?;", code[code.index("uniform _Global"):code.index("}", code.index("uniform _Global"))], re.M):
        where[name] = (end, int(many or 1))
        end += int(many or 1)
    numbers = gl.buffer(reserve=end * 16)
    numbers.clear()
    numbers.bind_to_uniform_block(0)

    def put(name, v):
        v = np.asarray(v, np.float32).reshape(-1, 4)
        numbers.write(v[:where[name][1]].tobytes(), where[name][0] * 16)

    units = {}
    def texture(name, t):
        units[name] = (len(units), t)
        t.use(units[name][0])
    def stack(name, files):
        a = np.stack([np.asarray(Image.open(f"{CITY}/{f}.jpg").convert("RGB")) for f in files])
        if name in ("_CitySurfaces", "_CityModels"):
            a = ((np.arange(256) / 255) ** 2.2).astype(np.float16)[a]
            t = gl.texture_array((a.shape[2], a.shape[1], len(a)), 3, a.tobytes(), dtype="f2", alignment=1)
        else:
            t = gl.texture_array((a.shape[2], a.shape[1], len(a)), 3, a.tobytes(), alignment=1)
        t.build_mipmaps()
        t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR)
        t.anisotropy = 8
        texture(name, t)
    stack("_CitySurfaces", [f"surface{i:02}_albedo" for i in range(c["surfaces"])])
    stack("_CitySurfaceDetail", [f"surface{i:02}_detail" for i in range(c["surfaces"])])
    stack("_CityModels", [f"model{i:02}_albedo" for i in range(c["models"])])
    stack("_CityModelDetail", [f"model{i:02}_detail" for i in range(c["models"])])
    for name, f, linear in (("_CityPatches", "patches.png", True), ("_CitySkyPicture", "sky.jpg", False)):
        a = np.asarray(Image.open(f"{CITY}/{f}").convert("RGB"), np.float32) / 255
        a = a if linear else a ** 2.2
        t = gl.texture((a.shape[1], a.shape[0]), 3, a.astype(np.float16).tobytes(), dtype="f2", alignment=1)
        t.build_mipmaps()
        t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR)
        texture(name, t)
    for name, (dims, a) in zip(("_CityOutside", "_CityInside"), c["light"]):
        t = gl.texture3d(dims, 3, a.tobytes(), alignment=1)
        t.filter = (moderngl.LINEAR, moderngl.LINEAR)
        t.repeat_x = t.repeat_y = t.repeat_z = False
        texture(name, t)
    for n in p:
        for name, (unit, _) in units.items():
            if re.search(name + "sampler", n):
                p[n].value = unit
    put("_CityLook", c["look"])
    put("_CityRoom", c["room"])
    frame = gl.framebuffer(gl.texture(size, 4, dtype="f2", samples=0), gl.depth_texture(size))
    args = sys.argv[1:]
    while args:
        to, x, y, z, yaw, pitch = args[:6]
        args = args[6:]
        eye = np.array([float(x), float(y), float(z)])
        a, b = np.radians(float(yaw)), np.radians(float(pitch))
        ahead = np.array([np.sin(a) * np.cos(b), np.sin(b), np.cos(a) * np.cos(b)])
        right = np.array([np.cos(a), 0, -np.sin(a)])
        up = np.cross(ahead, right)
        view = np.eye(4)
        view[:3, :3], view[:3, 3] = [right, up, ahead], -np.array([right @ eye, up @ eye, ahead @ eye])
        tall, near, far = 1 / np.tan(np.radians(60) / 2), 0.05, 600
        lens = np.array([[tall * size[1] / size[0], 0, 0, 0], [0, tall, 0, 0], [0, 0, (far + near) / (far - near), -2 * far * near / (far - near)], [0, 0, 1, 0]])
        p["view"].write((lens @ view).T.astype(np.float32).tobytes())
        flip = np.array([-1, 1, 1])
        l = c["lamps"][np.argsort(np.linalg.norm(c["lamps"][:, :3] - eye, axis=1))][:96]
        put("LampAt", np.concatenate([l[:, :3] * flip, l[:, 10:11]], 1))
        put("LampTo", np.concatenate([l[:, 3:6] * flip, np.where(l[:, 11:] > 0, np.cos(np.radians(l[:, 11:])), -2)], 1))
        put("LampColor", np.concatenate([l[:, 6:9] * l[:, 9:10], l[:, :1]], 1))
        frame.use()
        frame.clear(0, 0, 0, 1)
        gl.disable(moderngl.DEPTH_TEST | moderngl.CULL_FACE | moderngl.BLEND)
        put("Eye", [*(eye * flip), 1])
        put("Moon", [*MOON, 0])
        full = np.array([eye + ahead * 10 + right * i * 60 + up * j * 60 for i, j in ((-1, -1), (3, -1), (-1, 3))], np.float32)
        gl.vertex_array(p, [(gl.buffer(full.tobytes()), "3f", "pos")]).render()
        put("Eye", [*(eye * flip), 0])
        gl.enable(moderngl.DEPTH_TEST | moderngl.CULL_FACE)
        gl.front_face = "cw"
        total = 0
        for sub, v in enumerate(corners(c, eye)):
            if v is None:
                continue
            total += len(v) // 3
            put("Moon", [*MOON, sub])
            (gl.enable if sub >= 3 else gl.disable)(moderngl.BLEND)
            (gl.disable if sub in (2, 3) else gl.enable)(moderngl.CULL_FACE)
            gl.vertex_array(p, [(gl.buffer(np.ascontiguousarray(v["normal"][:, :3].astype(np.float32) / 127).tobytes()), "3f", "normal"),
                                (gl.buffer(v.tobytes()), "3f 4x 4f1 2f 4f1", "pos", "color", "uv", "more")]).render()
        a = np.frombuffer(frame.color_attachments[0].read(), np.float16).reshape(size[1], size[0], 4)[::-1, :, :3].astype(np.float32) * 1.25
        a = np.clip(np.nan_to_num(a), 0, 50)
        a = (a * (2.51 * a + 0.03)) / (a * (2.43 * a + 0.59) + 0.14)
        Image.fromarray(np.round(np.clip(a, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)).save(to)
        print(to, total // 1000, "thousand triangles", gl.error)


if __name__ == "__main__":
    main()
