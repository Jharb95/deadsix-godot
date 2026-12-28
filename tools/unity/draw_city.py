"""Draws the Unity version's loot city without Unity, with the same file, pictures and CityLook.hlsl it uses there.

    python3 tools/unity/draw_city.py OUT.png X Y Z YAW [PITCH] [more pictures, 6 values each]     (Unity's directions, degrees)
    --big: larger pictures; --looted: every shelf the way it looks once it's empty; --vault=150: the bank's vault door open this far
    --moment=FILE.json: the bank's doors where `mini.dll bank-picture` had them at that moment

It's NOT exactly how it looks in Unity: shadows, reflections, bloom and the finish of the picture are simpler here.
Needs numpy, pillow, moderngl, and glslangValidator and spirv-cross (apt: glslang-tools spirv-cross).
"""
import gzip
import json
import math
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
SAMPLER(sampler_TrilinearRepeat);
SAMPLER(sampler_LinearClamp);
#include "CityLook.hlsl"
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
    else if (sub == 3) s = Glass(at, n, i.tint, i.uv, look, room, Eye.xyz);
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


def load(raw=None):
    r = Read(raw or gzip.open(os.path.join(CITY, "city.bytes")).read())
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
            sub, look, stock, n, k = r.get("BBBii")
            pieces.append((sub, look, r.many(np.float32, n, 3), r.many(np.int8, n, 3), r.many(np.uint8, n, 4), r.many(np.float32, n, 2), r.many(np.uint8, n, 2),
                           r.many(np.uint16 if n < 65536 else np.uint32, k), stock))
        shapes.append(pieces)
    c["shapes"] = shapes
    c["things"] = [(*r.get("iBBB"), r.many(np.float32, 3, 4), r.many(np.uint8, 4)) for _ in range(r.get("i"))]
    c["moving"] = [(r.many(np.uint8, r.get("B")).tobytes().decode(), r.get("iBBB"), r.many(np.float32, 3, 4), r.many(np.uint8, 4)) for _ in range(r.get("i"))]
    c["lamps"] = r.many(np.float32, r.get("i"), 12)
    r.many(np.float32, r.get("i"), 10)                      # the solid shapes, which aren't drawn
    for _ in range(2):
        for _ in range(r.get("i")):
            r.many(np.float32, r.get("i"), 3)
    r.many(np.float32, 4)
    def text():
        return r.many(np.uint8, r.get("B")).tobytes().decode()
    def marks(colored=False):
        return [(r.many(np.float32, 4), text(), r.get("B"), text(), r.get("B"), r.many(np.float32, 3) if colored else None) for _ in range(r.get("i"))]
    c["loot"], c["cars"] = [marks(i == 4) for i in range(5)][3:]
    return c


CAR = """#version 330
in vec3 at; in vec3 n; in vec2 uv; out vec4 color;
uniform sampler2D albedo, orm, bumps; uniform sampler3D light; uniform vec3 eye, tint, moon; uniform int part; uniform vec4 lampAt[24], lampTo[24], lampColor[24];
vec3 sky(vec3 d) { return mix(vec3(.10, .13, .22), vec3(.035, .06, .15), clamp(d.y * 1.5, 0., 1.)) * smoothstep(-.25, .08, d.y) + vec3(.012); }
void main() {
    vec3 N = normalize(n) * (gl_FrontFacing ? 1. : -1.), V = normalize(eye - at); vec4 a = texture(albedo, uv); vec3 o = part == 3 ? vec3(1, .45, 0) : texture(orm, uv).rgb;      // part: paint, parts, glass, number plate
    a.rgb = pow(a.rgb, vec3(2.2)) * (part == 0 ? tint : vec3(1)); if (part < 2) a.a = 1.;
    if (part == 1) { vec3 b = texture(bumps, uv).xyz * 2. - 1.; vec3 p = dFdx(at), q = dFdy(at); vec2 s = dFdx(uv), t = dFdy(uv); vec3 T = p * t.y - q * s.y, B = q * s.x - p * t.x; float m = sqrt(max(dot(T, T), dot(B, B))); if (m > 0.) N = normalize(N + (T * b.x - B * b.y) / m * sign(s.x * t.y - s.y * t.x)); }
    vec3 cell = (vec3(-at.x, at.y, at.z) + N * vec3(-.5, .5, .5) - vec3(-264, -4, -224)) * .5 / vec3(textureSize(light, 0)), L = texture(light, cell).rgb; L *= L;
    vec3 f0 = mix(vec3(.04), a.rgb, o.b), dif = a.rgb * (1. - o.b), R = reflect(-V, N); float fr = pow(1. - max(dot(N, V), 0.), 5.) * (1. - o.g), r2 = max(o.g * o.g, .03), up = N.y * .35 + .75;
    vec3 around = vec3(.23, .32, .56) * L.r + (vec3(1., .62, .3) * L.g + vec3(.9, .95, 1.) * L.b) * 1.5, c = dif * around * up, shine = (f0 + (1. - f0) * fr) * sky(R) * (1. - o.g * .8) * 1.6;
    for (int k = -1; k < 24; k++) {
        vec3 l = moon, e = vec3(.62, .74, 1.) * .32 * smoothstep(.5, .9, L.r);
        if (k >= 0) { vec3 to = lampAt[k].xyz - at; float d = length(to), g = clamp(1. - pow(d / lampAt[k].w, 4.), 0., 1.); l = to / d; e = lampColor[k].rgb * g * g / max(d, .5) * (lampTo[k].w < -1. ? 1. : smoothstep(lampTo[k].w, 1., dot(-l, lampTo[k].xyz))); }
        vec3 h = normalize(l + V); float nl = max(dot(N, l), 0.), nh = max(dot(N, h), 0.), lh = max(dot(l, h), .1), d = nh * nh * (r2 * r2 - 1.) + 1.00001; c += dif * e * nl; shine += f0 * r2 * r2 / (d * d * lh * lh * (r2 * 4. + 2.)) * e * nl;
    }
    color = vec4(mix(c * a.a + shine, vec3(.13, .18, .32) * a.a, 1. - exp(-length(eye - at) * .0028)), a.a);
}"""
CAR_POINTS = """#version 330
uniform mat4 view, place; in vec3 p; in vec3 q; in vec2 t; out vec3 at; out vec3 n; out vec2 uv;
void main() { at = (place * vec4(p, 1)).xyz; n = mat3(place) * q; uv = t; gl_Position = view * vec4(at, 1); }"""


class Cars:
    """The parked cars, which the game puts in itself. Their light is simpler than everything else's."""
    def __init__(self, gl, c, light):
        self.gl, self.cars, self.models = gl, [k for k in c["cars"] if k[1] != "podium"], {}
        self.p = p = gl.program(vertex_shader=CAR_POINTS, fragment_shader=CAR)
        at = os.path.join(CITY, "Cars")
        def picture(f):
            im = Image.open(os.path.join(at, f))
            t = gl.texture(im.size, len(im.getbands()), im.tobytes(), alignment=1)
            t.build_mipmaps()
            t.anisotropy = 8
            return t
        for unit, name in enumerate(("albedo", "orm", "bumps"), 20):
            p[name].value = unit
        picture("vehicle_normal.jpg").use(22)
        self.pictures = {1: [picture("vehicle_albedo.jpg"), picture("vehicle_orm.jpg")], 2: [picture("vehicle_glass.png"), picture("vehicle_glass_orm.png")]}
        self.pictures |= {("plate", i): [picture(f"plate_{i}.jpg")] for i in range(8)}
        light.use(24)
        p["light"].value = 24
        for kind in {k[1] for k in self.cars} - {"podium"}:
            d = json.load(open(os.path.join(at, kind + ".gltf")))
            b = open(os.path.join(at, kind + ".bin"), "rb").read()
            self.pictures[kind] = [picture(kind + "_paint.jpg"), picture(kind + "_paint_orm.jpg")]
            def read(i, kinds={5126: "<f4", 5123: "<u2", 5125: "<u4"}, wide={"VEC3": 3, "VEC2": 2, "SCALAR": 1}):
                a = d["accessors"][i]
                return np.frombuffer(b, kinds[a["componentType"]], a["count"] * wide[a["type"]], d["bufferViews"][a["bufferView"]]["byteOffset"]).reshape(a["count"], -1)
            for m in d["meshes"]:
                for q in m["primitives"]:
                    i = read(q["indices"]).reshape(-1, 3)[:, ::-1].ravel()   # mirrored below, so the other way round
                    v = np.concatenate([read(q["attributes"][k]) for k in ("POSITION", "NORMAL", "TEXCOORD_0")], 1)[i].astype(np.float32)
                    v[:, [0, 3]] *= -1                      # as Unity reads it
                    self.models.setdefault((kind, m["name"]), []).append((q["material"], gl.vertex_array(p, [(gl.buffer(v.tobytes()), "3f 3f 2f", "p", "q", "t")]), len(i) // 3))

    def draw(self, view, eye, lamps):
        p, gl, total = self.p, self.gl, 0
        p["view"].write(view)
        p["eye"].value, p["moon"].value = tuple(eye), tuple(MOON * [-1, 1, 1])
        gl.enable(moderngl.DEPTH_TEST | moderngl.CULL_FACE)
        for part in (0, 1, 3, 2):
            p["part"].value = part
            (gl.enable if part == 2 else gl.disable)(moderngl.CULL_FACE)          # paint and parts are two-sided
            if part == 2:
                gl.enable(moderngl.BLEND)
                gl.blend_func = moderngl.ONE, moderngl.ONE_MINUS_SRC_ALPHA
            for i, ((x, y, z, yaw), kind, *_, color) in sorted(enumerate(self.cars), key=lambda k: -np.linalg.norm(k[1][0][:3] - eye)):
                far = np.linalg.norm((x, y, z) - eye)
                if far > 230:
                    continue
                s, k = np.sin(np.radians(yaw)), np.cos(np.radians(yaw))
                p["place"].write(np.array([[k, 0, s, x], [0, 1, 0, y], [-s, 0, k, z], [0, 0, 0, 1]], np.float32).T.tobytes())
                p["tint"].value = tuple(color * .8)
                for unit, t in enumerate(self.pictures[kind if part == 0 else ("plate", i % 8) if part == 3 else part], 20):
                    t.use(unit)
                l = lamps[np.argsort(np.linalg.norm(lamps[:, :3] - (x, y, z), axis=1))][:24]
                p["lampAt"].write(np.concatenate([l[:, :3], l[:, 10:11]], 1).astype(np.float32).tobytes())
                p["lampTo"].write(np.concatenate([l[:, 3:6], np.where(l[:, 11:] > 0, np.cos(np.radians(l[:, 11:])), -2)], 1).astype(np.float32).tobytes())
                p["lampColor"].write(np.concatenate([l[:, 6:9] * l[:, 9:10], l[:, :1]], 1).astype(np.float32).tobytes())
                for material, points, n in self.models[kind, "Near" if far < 14 else "Far"]:
                    if material == part:
                        points.render()
                        total += n
        gl.blend_func = moderngl.DEFAULT_BLENDING
        return total


class Showroom(Cars):
    """The cars for sale on the podiums (CityMap.Showroom)."""
    KINDS = {"falke": (.76, .03, .04), "kaze": (.90, .80, .04), "hoshi": (.10, .105, .115)}      # and their paint, as in CarKind.cs

    def __init__(self, gl, c, light):
        self.gl, self.light, self.models = gl, light, {}
        self.stands = [(k[0], list(self.KINDS)[(0, 1, 2, 0, 2, 1)[i % 6]]) for i, k in enumerate(k for k in c["cars"] if k[1] == "podium")]
        self.p = gl.program(vertex_shader=CAR_POINTS, fragment_shader=CAR)
        for name, unit in (("albedo", 25), ("orm", 26), ("bumps", 27), ("light", 28)):
            self.p[name].value = unit
        folder = os.path.join(CITY, "..", "Cars")
        def plain(*color):
            return gl.texture((1, 1), 3, bytes(round(255 * k) for k in color), alignment=1)
        def picture(d, at):
            im = Image.open(os.path.join(folder, d["images"][d["textures"][at["index"]]["source"]]["uri"]))
            t = gl.texture(im.size, len(im.getbands()), im.tobytes(), alignment=1)
            t.build_mipmaps()
            t.anisotropy = 8
            return t
        for kind in {k for _, k in self.stands}:
            d = json.load(open(os.path.join(folder, kind + ".gltf")))
            b = open(os.path.join(folder, kind + ".bin"), "rb").read()
            def read(i, kinds={5126: "<f4", 5123: "<u2", 5125: "<u4"}, wide={"VEC3": 3, "VEC2": 2, "SCALAR": 1}):
                a = d["accessors"][i]
                v = d["bufferViews"][a["bufferView"]]
                return np.frombuffer(b, kinds[a["componentType"]], a["count"] * wide[a["type"]], v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(a["count"], -1)
            looks = []
            for m in d["materials"]:
                r = m["pbrMetallicRoughness"]
                looks.append((0 if m["name"] == "Paint" else 2 if m["name"] == "Glass" else 1,
                              picture(d, r["baseColorTexture"]) if "baseColorTexture" in r else plain(*(k ** (1 / 2.2) for k in r["baseColorFactor"][:3])) if m["name"] != "Paint" else plain(1, 1, 1),
                              picture(d, r["metallicRoughnessTexture"]) if "metallicRoughnessTexture" in r else plain(1, r["roughnessFactor"], r["metallicFactor"]),
                              picture(d, m["normalTexture"]) if "normalTexture" in m else plain(.5, .5, 1)))
            pieces = self.models[kind] = []
            for n in d["nodes"]:
                if "mesh" not in n or n["name"] == "Far":
                    continue
                for q in d["meshes"][n["mesh"]]["primitives"]:
                    v = np.concatenate([read(q["attributes"][k]) for k in ("POSITION", "NORMAL", "TEXCOORD_0")], 1)[read(q["indices"]).ravel()].astype(np.float32)
                    v[:, :3] += n.get("translation", (0, 0, 0))
                    v = v.reshape(-1, 3, 8)[:, ::-1].reshape(-1, 8).copy()
                    v[:, [0, 3]] *= -1
                    pieces.append((*looks[q["material"]], gl.vertex_array(self.p, [(gl.buffer(v.tobytes()), "3f 3f 2f", "p", "q", "t")])))

    def draw(self, view, eye, lamps):
        p, gl = self.p, self.gl
        p["view"].write(view)
        p["eye"].value, p["moon"].value = tuple(eye), tuple(MOON * [-1, 1, 1])
        self.light.use(28)
        gl.enable(moderngl.DEPTH_TEST)
        for part in (0, 1, 2):
            p["part"].value = part
            (gl.enable if part == 2 else gl.disable)(moderngl.CULL_FACE)
            if part == 2:
                gl.enable(moderngl.BLEND)
                gl.blend_func = moderngl.ONE, moderngl.ONE_MINUS_SRC_ALPHA
            for (x, y, z, yaw), kind in sorted(self.stands, key=lambda k: -np.linalg.norm(k[0][:3] - eye)):
                if np.linalg.norm((x, y, z) - eye) > 120:
                    continue
                s, k = np.sin(np.radians(yaw)), np.cos(np.radians(yaw))
                p["place"].write(np.array([[k, 0, s, x], [0, 1, 0, y], [-s, 0, k, z], [0, 0, 0, 1]], np.float32).T.tobytes())
                p["tint"].value = tuple(np.array(self.KINDS[kind]) ** 2.2)
                l = lamps[np.argsort(np.linalg.norm(lamps[:, :3] - (x, y, z), axis=1))][:24]
                p["lampAt"].write(np.concatenate([l[:, :3], l[:, 10:11]], 1).astype(np.float32).tobytes())
                p["lampTo"].write(np.concatenate([l[:, 3:6], np.where(l[:, 11:] > 0, np.cos(np.radians(l[:, 11:])), -2)], 1).astype(np.float32).tobytes())
                p["lampColor"].write(np.concatenate([l[:, 6:9] * l[:, 9:10], l[:, :1]], 1).astype(np.float32).tobytes())
                for which, albedo, orm, bumps, points in self.models[kind]:
                    if which == part:
                        albedo.use(25), orm.use(26), bumps.use(27)
                        points.render()
        gl.blend_func = moderngl.DEFAULT_BLENDING
        return 0


class Containers(Cars):
    """The registers, crates and so on, which the game puts in itself too."""
    def __init__(self, gl, c, light):
        self.gl, self.loot, self.models = gl, c["loot"], {}
        self.p = p = gl.program(vertex_shader=CAR_POINTS, fragment_shader=CAR)
        for name, unit in (("albedo", 25), ("orm", 26), ("bumps", 27), ("light", 28)):
            p[name].value = unit
        self.light = light
        folder = os.path.join(CITY, "..", "Raid")
        for kind in {k[1] for k in self.loot}:
            if not os.path.exists(os.path.join(folder, kind + ".gltf")):
                continue                                    # a shelf: part of the city
            d = json.load(open(os.path.join(folder, kind + ".gltf")))
            b = open(os.path.join(folder, kind + ".bin"), "rb").read()
            def read(i, wide={"VEC3": 3, "VEC2": 2, "SCALAR": 1}):
                a, how = d["accessors"][i], {5126: "<f4", 5123: "<u2", 5125: "<u4"}
                return np.frombuffer(b, how[a["componentType"]], a["count"] * wide[a["type"]], d["bufferViews"][a["bufferView"]].get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(a["count"], -1)
            pictures = []
            for f in ("albedo", "orm", "normal"):
                im = Image.open(os.path.join(folder, f"{kind}_{f}.jpg")).convert("RGB")
                t = gl.texture(im.size, 3, im.tobytes(), alignment=1)
                t.build_mipmaps()
                t.anisotropy = 8
                pictures.append(t)
            pieces = []
            for q in (q for m in d["meshes"] for q in m["primitives"]):
                i = read(q["indices"]).reshape(-1, 3)[:, ::-1].ravel()
                v = np.concatenate([read(q["attributes"][k]) for k in ("POSITION", "NORMAL", "TEXCOORD_0")], 1)[i].astype(np.float32)
                v[:, [0, 3]] *= -1
                pieces.append(gl.vertex_array(p, [(gl.buffer(v.tobytes()), "3f 3f 2f", "p", "q", "t")]))
            self.models[kind] = pictures, pieces

    def draw(self, view, eye, lamps):
        p = self.p
        p["view"].write(view)
        p["eye"].value, p["moon"].value, p["part"].value = tuple(eye), tuple(MOON * [-1, 1, 1]), 1
        self.light.use(28)
        self.gl.enable(moderngl.DEPTH_TEST)
        self.gl.disable(moderngl.CULL_FACE)
        for (x, y, z, yaw), kind, *_ in self.loot:
            if kind not in self.models or np.linalg.norm((x, y, z) - eye) > 60:
                continue
            s, k = np.sin(np.radians(yaw)), np.cos(np.radians(yaw))
            p["place"].write(np.array([[k, 0, s, x], [0, 1, 0, y], [-s, 0, k, z], [0, 0, 0, 1]], np.float32).T.tobytes())
            l = lamps[np.argsort(np.linalg.norm(lamps[:, :3] - (x, y, z), axis=1))][:24]
            p["lampAt"].write(np.concatenate([l[:, :3], l[:, 10:11]], 1).astype(np.float32).tobytes())
            p["lampTo"].write(np.concatenate([l[:, 3:6], np.where(l[:, 11:] > 0, np.cos(np.radians(l[:, 11:])), -2)], 1).astype(np.float32).tobytes())
            p["lampColor"].write(np.concatenate([l[:, 6:9] * l[:, 9:10], l[:, :1]], 1).astype(np.float32).tobytes())
            pictures, pieces = self.models[kind]
            for i, t in enumerate(pictures):
                t.use(25 + i)
            for v in pieces:
                v.render()


def corners(c, eye):
    """Everything you could see from here, for each of the five materials."""
    kind = np.dtype([("pos", "f4", 3), ("normal", "i1", 4), ("color", "u1", 4), ("uv", "f4", 2), ("more", "u1", 4)])
    out = [[] for _ in range(5)]
    for number, (s, room, group, shadow, m, color) in enumerate(c["things"]):
        if shadow & 2 and c["new cars"]:
            continue
        far = np.linalg.norm(m[:, 3] - eye)
        if not REACH[group][0] <= far < REACH[group][1]:
            continue
        flip = np.linalg.det(m[:, :3]) < 0
        for sub, look, at, normal, tint, uv, pane, index, stock in c["shapes"][s]:
            if stock and (stock == 1) == c["looted"] or stock > 1 and number % 3 != stock - 2:      # the game goes by the loot's number
                continue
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
    c["looted"] = "--looted" in sys.argv                    # shelves the way they are once everything is taken
    swung = math.radians(-float(next((a[8:] for a in sys.argv if a.startswith("--vault=")), 0)))     # the bank's door
    moment = next((json.load(open(a[9:]))["things"] for a in sys.argv if a.startswith("--moment=")), None)
    sys.argv = [a for a in sys.argv if a != "--looted" and not a.startswith(("--vault=", "--moment="))]
    hinge = next((m[:, 3] for name, _, m, _ in c["moving"] if name == "vault_door"), None)
    for name, how, m, color in c["moving"]:
        if name.startswith("bank_door"):
            if moment is None and not name.endswith("_bent"):
                c["things"].append((*how, m, color))
            for t in moment or []:
                if t["name"] == name:
                    c["things"].append((*how, np.array(t["at"], np.float32).reshape(4, 3).T[:, [1, 2, 3, 0]], color))
            continue
        turn = np.array([[math.cos(swung), 0, math.sin(swung)], [0, 1, 0], [-math.sin(swung), 0, math.cos(swung)]])
        c["things"].append((*how, np.c_[turn @ m[:, :3], turn @ (m[:, 3] - hinge) + hinge].astype(np.float32), color))
    # the ramps, which stand nowhere (props.gd): --ramp=number,x,y,z,yaw
    for number, x, y, z, yaw in (map(float, a[7:].split(",")) for a in sys.argv if a.startswith("--ramp=")):
        for t in [t for t in c["things"] if t[4][1, 3] < -100 and round((160 - t[4][0, 3]) / 40) == number]:
            k, q = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
            turn = np.array([[k, 0, q], [0, 1, 0], [-q, 0, k]])
            c["things"].append((*t[:4], np.c_[turn @ t[4][:, :3], [x, y, z]].astype(np.float32), t[5]))
    sys.argv = [a for a in sys.argv if not a.startswith("--ramp=")]
    gl = moderngl.create_standalone_context(backend="egl")
    size = (1280, 720)
    if "--big" in sys.argv:
        sys.argv.remove("--big")
        size = (1920, 1080)
    code = fragment()
    p = gl.program(vertex_shader=VERTEX, fragment_shader=code)
    # the numbers CityLook.hlsl gets handed are one block of fours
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
        a = np.stack([np.asarray(Image.open(f"{CITY}/{f}.jpg").convert("RGB"))[::-1] for f in files])         # Unity keeps the bottom row first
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
        a = np.asarray(Image.open(f"{CITY}/{f}").convert("RGB"), np.float32)[::-1] / 255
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
    c["new cars"] = os.path.exists(os.path.join(CITY, "Cars", "car_sedan.gltf"))
    cars = Cars(gl, c, units["_CityOutside"][1]) if c["new cars"] else None
    showroom = Showroom(gl, c, units["_CityOutside"][1])
    containers = Containers(gl, c, units["_CityOutside"][1])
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
            if sub == 2:
                gl.disable(moderngl.BLEND)
                containers.draw((lens @ view).T.astype(np.float32).tobytes(), eye, c["lamps"])
            if sub == 2:
                showroom.draw((lens @ view).T.astype(np.float32).tobytes(), eye, c["lamps"])
            if sub == 2 and cars:
                total += cars.draw((lens @ view).T.astype(np.float32).tobytes(), eye, c["lamps"])
                for unit, t in units.values():
                    t.use(unit)
        a = np.frombuffer(frame.color_attachments[0].read(), np.float16).reshape(size[1], size[0], 4)[::-1, :, :3].astype(np.float32) * 1.25
        a = np.clip(np.nan_to_num(a), 0, 50)
        a = (a * (2.51 * a + 0.03)) / (a * (2.43 * a + 0.59) + 0.14)
        Image.fromarray(np.round(np.clip(a, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)).save(to)
        print(to, total // 1000, "thousand triangles", gl.error)


if __name__ == "__main__":
    main()
