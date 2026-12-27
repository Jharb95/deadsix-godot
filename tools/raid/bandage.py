"""The cloth of the bandage you wrap round your arm in raids: a strip of cotton gauze, woven thread by thread, with frayed edges.
Writes unity/Assets/Resources/Things/bandage.* : a flat square with the material on it. The game bends its own strip into
shape every frame (unity/Assets/Scripts/Player/BandageMoves.cs) and only takes the material from here. Needs numpy and Pillow.

    python tools/raid/bandage.py
"""
import json, os
import numpy as np
from PIL import Image, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../unity/Assets/Resources/Things")
W, H = 2048, 512            # 20 cm along the strip, 5 cm across
ALONG, ACROSS = 160, 40     # threads
rng = np.random.default_rng(7)


def noise(w, h, cells_x, cells_y):
    """Soft bumps, 0 to 1, that repeat along the strip."""
    small = rng.random((cells_y, cells_x)).astype(np.float32)
    small = np.concatenate([small[:, -2:], small, small[:, :2]], 1)
    big = np.asarray(Image.fromarray(small).resize((w * (cells_x + 4) // cells_x, h), Image.BICUBIC))
    return np.clip(big[:, 2 * w // cells_x:][:, :w], 0, 1)


y, x = np.mgrid[0:H, 0:W].astype(np.float32)
# no thread runs quite straight, and they aren't equally thick
u = x / W * ALONG + (noise(W, H, 40, 10) - 0.5) * 1.1
v = y / H * ACROSS + (noise(W, H, 40, 10) - 0.5) * 1.0
i, j = np.floor(u).astype(int), np.floor(v).astype(int)
fu, fv = u - i - 0.5, v - j - 0.5
thick_u = (0.36 + 0.16 * rng.random(ALONG + 4))[i % ALONG] + (noise(W, H, 60, 30) - 0.5) * 0.12
thick_v = (0.36 + 0.16 * rng.random(ACROSS + 9))[np.clip(j, 0, ACROSS + 8)] + (noise(W, H, 90, 40) - 0.5) * 0.12
over = np.where((i + j) % 2 == 0, 1.0, -1.0)
round_u = np.sqrt(np.clip(1 - (fu / thick_u) ** 2, 0, 1))         # threads that run across
round_v = np.sqrt(np.clip(1 - (fv / thick_v) ** 2, 0, 1))         # threads that run along
wave_u, wave_v = np.cos(np.pi * fv), np.cos(np.pi * fu)
height = np.maximum(round_u * (0.6 + 0.4 * over * wave_u), round_v * (0.6 - 0.4 * over * wave_v))
fibre = noise(W, H, 512, 256)
height = np.clip(height, 0, 1) * (0.88 + 0.12 * fibre)
crease = noise(W, H, 14, 5) * 0.6 + noise(W, H, 36, 12) * 0.4

# the edges: threads that run across stick out a little, each its own way
edge = np.minimum(y, H - 1 - y) / H * 50                          # millimetres from the edge
ragged = 0.5 + 1.0 * noise(W, H, 26, 2) + np.where(round_u > 0.35, -0.9, 0.6) * rng.random(ALONG)[i % ALONG]
alpha = np.clip((edge - ragged) * 3 + 0.5, 0, 1)

deep = np.clip(height * 1.35, 0, 1)
shade = 0.60 + 0.40 * deep ** 0.7
tone = 0.93 + 0.07 * crease + 0.03 * (fibre - 0.5)
color = np.stack([0.93 * shade * tone, 0.915 * shade ** 1.05 * tone, 0.865 * shade ** 1.16 * tone], -1)
Image.fromarray((np.dstack([np.clip(color, 0, 1), alpha]) * 255).astype(np.uint8)).resize((1024, 256), Image.LANCZOS).save(f"{OUT}/bandage_albedo.png")

bumps = height * 5.0 + crease * 26.0
dx = (np.roll(bumps, -1, 1) - np.roll(bumps, 1, 1)) / 2
dy = np.gradient(bumps, axis=0)
n = np.dstack([-dx * 0.55, dy * 0.55, np.ones_like(dx)])          # green points up in the picture, as glTF wants
n /= np.linalg.norm(n, axis=2, keepdims=True)
Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8)).resize((1024, 256), Image.LANCZOS).save(f"{OUT}/bandage_normal.jpg", quality=93)
orm = np.dstack([0.55 + 0.45 * deep, 0.90 + 0.08 * (1 - deep), np.zeros_like(deep)])
Image.fromarray((orm * 255).astype(np.uint8)).resize((512, 128), Image.LANCZOS).save(f"{OUT}/bandage_orm.jpg", quality=90)

at = np.array([[-.1, 0, -.025], [.1, 0, -.025], [.1, 0, .025], [-.1, 0, .025]], "<f4")
up = np.array([[0, 1, 0]] * 4, "<f4")
uv = np.array([[0, 0], [1, 0], [1, 1], [0, 1]], "<f4")
faces = np.array([0, 2, 1, 0, 3, 2], "<u2")
data = at.tobytes() + up.tobytes() + uv.tobytes() + faces.tobytes()
open(f"{OUT}/bandage.bin", "wb").write(data)
views, start = [], 0
for part, target in ((at, 34962), (up, 34962), (uv, 34962), (faces, 34963)):
    views.append({"buffer": 0, "byteOffset": start, "byteLength": part.nbytes, "target": target})
    start += part.nbytes
json.dump({
    "asset": {"version": "2.0"}, "buffers": [{"uri": "bandage.bin", "byteLength": len(data)}], "bufferViews": views,
    "accessors": [{"bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3", "min": at.min(0).tolist(), "max": at.max(0).tolist()},
                  {"bufferView": 1, "componentType": 5126, "count": 4, "type": "VEC3"}, {"bufferView": 2, "componentType": 5126, "count": 4, "type": "VEC2"},
                  {"bufferView": 3, "componentType": 5123, "count": 6, "type": "SCALAR"}],
    "images": [{"uri": "bandage_albedo.png"}, {"uri": "bandage_orm.jpg"}, {"uri": "bandage_normal.jpg"}],
    "textures": [{"source": 0}, {"source": 1}, {"source": 2}],
    "materials": [{"name": "Gauze", "alphaMode": "MASK", "alphaCutoff": 0.5, "normalTexture": {"index": 2}, "occlusionTexture": {"index": 1},
                   "pbrMetallicRoughness": {"baseColorTexture": {"index": 0}, "metallicRoughnessTexture": {"index": 1}, "metallicFactor": 0}}],
    "meshes": [{"name": "Gauze", "primitives": [{"attributes": {"POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2}, "indices": 3, "material": 0}]}],
    "nodes": [{"name": "Gauze", "mesh": 0}], "scenes": [{"nodes": [0]}], "scene": 0}, open(f"{OUT}/bandage.gltf", "w"), separators=(",", ":"))
