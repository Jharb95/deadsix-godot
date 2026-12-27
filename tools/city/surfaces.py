"""
The walls, floors and sky of the city map.
  python3 tools/city/surfaces.py <folder with the scans> assets/city/surfaces [showroom]        showroom: only the car dealership's
Everything comes from Poly Haven scans (CC0), found in the npm packages fitout-assets and aframe-enviropacks:
limestone "Marble 01", pale brick "Whitewashed brick", board concrete "Concrete slab wall", plaster "White plaster 02",
oak "Oak wood planks", old wood "WoodFloor041" (ambientCG), tile "Interior tiles", terrazzo "Terrazzo tiles",
carpet "Poly wool herringbone", garage floor "Smooth concrete floor", grass "Aerial grass rock", bark "Bark brown 02",
sky "Winter lake 01". The ceiling tiles and the rolled steel are painted by numbers.
Also writes one material file per surface into maps/city/materials.
"""
import os, sys
import numpy as np
from PIL import Image
from scipy import ndimage as nd

src, out = sys.argv[1:3]
MATS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../maps/city/materials")
FIT, ENV = f"{src}/fit", f"{src}/npm/aframe-enviropacks/package/asset"
wrap = {"mode": "wrap"}


def rgb(path, size=None):
    im = Image.open(path).convert("RGB")
    return im.resize((size, size), Image.LANCZOS) if size else im


def grey(im, keep, bright=1.0):
    """Takes some of the color out, so the city can tint it. keep = how much color stays."""
    a = np.asarray(im).astype(np.float32) / 255
    l = (a @ np.array([.35, .5, .15], np.float32))[..., None]
    return Image.fromarray(np.uint8(np.clip((l + (a - l) * keep) * bright, 0, 1) * 255 + .5))


def even(im, much=.6, wide=60):
    """Takes out the big light and dark blotches that would show up as a repeating pattern."""
    a = np.asarray(im).astype(np.float32)
    k = 4
    low = nd.gaussian_filter(a[::k, ::k], (wide / k, wide / k, 0), **wrap)
    low = np.asarray(Image.fromarray(np.uint8(low.clip(0, 255))).resize(im.size, Image.BICUBIC)).astype(np.float32)
    return Image.fromarray(np.uint8(np.clip(a - (low - a.mean((0, 1))) * much, 0, 255)))


def material(name, meters, **more):
    keys = dict(meters=meters, uneven=.2) | more
    t = [f'[ext_resource type="Shader" path="res://maps/city/city_surface.gdshader" id="1"]']
    for i, k in enumerate(("albedo", "normal", "orm")):
        t.append(f'[ext_resource type="Texture2D" path="res://assets/{more.get("at", "city/surfaces")}/{more.get("file", name)}_{k}.jpg" id="{i + 2}"]')
    t.append('[ext_resource type="Texture2D" path="res://assets/surfaces/patches.png" id="5"]')
    p = "\n".join(f"shader_parameter/{k} = {str(v).lower() if isinstance(v, bool) else v}" for k, v in keys.items() if k not in ("at", "file"))
    open(f"{MATS}/{name}.tres", "w").write(
        '[gd_resource type="ShaderMaterial" format=3]\n\n' + "\n".join(t) + '\n\n[resource]\nshader = ExtResource("1")\n'
        'shader_parameter/albedo_tex = ExtResource("2")\nshader_parameter/normal_tex = ExtResource("3")\n'
        'shader_parameter/orm_tex = ExtResource("4")\nshader_parameter/patches = ExtResource("5")\n' + p + "\n")


def scan(name, folder, meters, keep=1.0, bright=1.0, flat=0.0, calm=1.0, **more):
    """One of the fitout-assets surfaces: 512 x 512, enlarged a little so the edges of the stones stay sharp up close."""
    c = rgb(f"{FIT}/{folder}/baseColor_1.jpg", 1024)
    if flat:
        c = even(c, flat, 40)
    if calm < 1:                               # softer: the differences in it made smaller
        a = np.asarray(c).astype(np.float32); m = a.mean((0, 1)); c = Image.fromarray(np.uint8(np.clip(m + (a - m) * calm, 0, 255)))
    grey(c, keep, bright).save(f"{out}/{name}_albedo.jpg", quality=91)
    rgb(f"{FIT}/{folder}/normal_1.jpg", 1024).save(f"{out}/{name}_normal.jpg", quality=91)
    o = rgb(f"{FIT}/{folder}/occlusion_1.jpg", 512)
    if calm < 1:
        o = np.asarray(o).astype(np.float32); o[..., 0] = 225 + (o[..., 0] - o[..., 0].mean()) * calm * .4; o = Image.fromarray(np.uint8(np.clip(o, 0, 255)))
    o.save(f"{out}/{name}_orm.jpg", quality=88)
    material(name, meters, **more)


def normal(h, strength):
    x = -nd.sobel(h, 1, **wrap) / 8 * strength
    y = nd.sobel(h, 0, **wrap) / 8 * strength
    l = np.sqrt(x * x + y * y + 1)
    return Image.fromarray(np.stack([np.uint8(np.clip(v / l * 127.5 + 128, 0, 255)) for v in (x, y, np.ones_like(x))], -1))


def painted(name, col, h, strength, ao, rough, metal, meters, **more):
    n = h.shape[0]
    Image.fromarray(np.uint8(np.clip(col, 0, 1) * 255 + .5)).save(f"{out}/{name}_albedo.jpg", quality=91)
    normal(h, strength).save(f"{out}/{name}_normal.jpg", quality=91)
    o = np.stack([np.uint8(np.clip(np.broadcast_to(v, (n, n)), 0, 1) * 255) for v in (ao, rough, metal)], -1)
    Image.fromarray(o).resize((n // 2, n // 2), Image.LANCZOS).save(f"{out}/{name}_orm.jpg", quality=88)
    material(name, meters, **more)


def cloud(n, slope, seed, lo=1, hi=None):
    r = np.random.default_rng(seed)
    fy, fx = (np.fft.fftfreq(n) * n)[:, None], (np.fft.rfftfreq(n) * n)[None]
    k = np.sqrt(fx * fx + fy * fy); k[0, 0] = 1
    a = np.fft.irfft2(np.fft.rfft2(r.standard_normal((n, n))) * k ** -slope * (k >= lo) * (k < (hi or n)), (n, n))
    return ((a - a.mean()) / a.std()).astype(np.float32)


def ceiling():
    """Office ceiling: 60 cm mineral fiber tiles full of pinholes, in a white steel grid. Some have a brown water stain."""
    n = 1024                                     # 2 x 2 tiles, 1.2 m
    g = np.abs((np.arange(n) + 256) % 512 - 256).astype(np.float32)
    d = np.minimum(g[None], g[:, None])
    grid = np.clip((13 - d) / 1.5, 0, 1)
    lip = np.clip((18 - d) / 2, 0, 1) - grid
    pin = np.clip(cloud(n, .3, 1, 60) - 1.9, 0, 1) + np.clip(cloud(n, .8, 2, 30, 200) - 2.2, 0, 1)
    pin = np.clip(pin * (1 - grid) * 1.3, 0, 1)
    col = np.array([.70, .69, .655], np.float32) * (1 + .025 * cloud(n, 1.2, 3))[..., None]
    y, x = np.mgrid[:n, :n]
    r = np.hypot(x - 350, y - 720) + 26 * cloud(n, 1.6, 4, 2, 60)
    stain = np.exp(-((r - 95) / 9) ** 2) * .14 + (r < 95) * .05
    col += (np.array([.40, .27, .13], np.float32) - col) * (stain * (1 - grid))[..., None]
    col *= (1 - .72 * pin - .30 * lip)[..., None]
    painted("ceiling", col, -pin * 3 - lip * 3 + grid * 2, 1, 1 - .5 * lip - .5 * pin, .93 - .4 * grid, 0, 1.2, uneven=.1)


def rolled():
    """Trapezoid steel sheet for roller doors, warehouse walls and roofs: ribs every 20 cm."""
    n = 1024                                     # 2 m
    x = np.arange(n) / n * 10 % 1
    prof = np.clip((np.abs(x - .5) - .16) / .10, 0, 1).astype(np.float32)
    h = np.broadcast_to(prof, (n, n)) * 9 + .15 * cloud(n, .8, 5, 8)
    rust = np.clip(cloud(n, 1.3, 6, 2) * .7 + cloud(n, .7, 7, 20) * .5 - 1.35, 0, 1)
    col = np.array([.56, .565, .56], np.float32) * (1 + .05 * cloud(n, 1.4, 8))[..., None] * (1 - .20 * (1 - prof))[None, :, None]
    col += (np.array([.30, .165, .09], np.float32) - col) * (rust * .8)[..., None]
    painted("rolled", col, h, 1, .75 + .25 * prof[None], .42 + .45 * rust, .5 * (1 - rust), 2.0, uneven=.25, streaks=.5)


def painted_steel():
    """Smooth painted steel: lockers, frames, doors, machines. A few scratches and dull patches; the city picks the color."""
    n = 1024                                     # 1 m
    a, b = cloud(n, 1.3, 11, 2), cloud(n, .9, 12, 12)
    scr = np.zeros((n, n), np.float32)
    r = np.random.default_rng(3)
    for _ in range(46):
        x0, y0, t = r.uniform(0, n), r.uniform(0, n), r.uniform(0, 6.28)
        l = int(r.exponential(60) + 12)
        s = np.arange(l)
        scr[(y0 + np.sin(t) * s).astype(int) % n, (x0 + np.cos(t) * s).astype(int) % n] = r.uniform(.3, 1)
    scr = np.clip(nd.gaussian_filter(scr, .7) * 2, 0, 1)
    chip = np.clip((a * .4 + b - 2.7) * 3, 0, 1)
    col = np.full((n, n, 3), .62, np.float32) * (1 + .03 * a + .02 * b)[..., None]
    col += (np.array([.30, .27, .25], np.float32) - col) * (np.maximum(scr * .4, chip * .8))[..., None]
    painted("steel", col, -scr * .8 - chip * 1.5 + .06 * b, 1, 1 - .3 * chip, .40 + .07 * a + .25 * chip + .1 * scr, .0, 1.0, uneven=.12)


def showfloor():
    """The floor of a car showroom: polished porcelain, 1.2 m tiles with joints of 3 mm, hardly any two the same shade."""
    n = 1024                                     # 2 x 2 tiles, 2.4 m
    g = np.abs((np.arange(n) + 256) % 512 - 256).astype(np.float32)
    d = np.minimum(g[None], g[:, None])
    joint = np.clip(1.4 - d, 0, 1)
    veins = np.exp(-(cloud(n, 1.7, 31, 1, 90) / .05) ** 2) * np.clip(cloud(n, 1.5, 32, 1, 12), 0, 1)
    tile = np.array([[0, .018], [.012, -.014]], np.float32)[(np.arange(n) // 512)[:, None], (np.arange(n) // 512)[None]]
    col = np.array([.66, .66, .65], np.float32) * (1 + tile + .018 * cloud(n, 1.4, 33) + .012 * cloud(n, .6, 34, 40) - .05 * veins)[..., None]
    col += (np.array([.33, .33, .33], np.float32) - col) * (joint * .85)[..., None]
    painted("showfloor", col, -joint * 1.2, 1, 1 - .3 * joint, .13 + .015 * cloud(n, 1.2, 35) + .5 * joint, 0, 2.4, uneven=.02)


def showroom():
    """What only the car dealership uses. lacquer: smooth, shiny paint without a scratch, on the pictures of the plaster."""
    showfloor()
    material("lacquer", 2.6, file="plaster", uneven=.0, relief=.0, shine=.32)


if sys.argv[3:] == ["showroom"]:                 # these need no scans
    showroom()
    sys.exit()


def big(name, folder, f, meters, keep=1.0, bright=1.0, size=2048, **more):
    p = lambda k: f"{ENV}/{folder}/{f}_{k}.jpg"
    find = lambda *ks: next(p(k) for k in ks if os.path.exists(p(k)))
    grey(rgb(find("diff_2k", "Color"), size), keep, bright).save(f"{out}/{name}_albedo.jpg", quality=89)
    rgb(find("nor_2k", "Normal"), size).save(f"{out}/{name}_normal.jpg", quality=89)
    ro = rgb(find("rough_2k", "Roughness"), 1024).convert("L")
    ao = rgb(find("ao_2k", "AmbientOcclusion"), 1024).convert("L")
    Image.merge("RGB", (ao, ro, Image.new("L", ro.size))).save(f"{out}/{name}_orm.jpg", quality=88)
    material(name, meters, **more)


scan("limestone", "wall_stone", 2.4, .55, 1.0, uneven=.2, streaks=.45, splash=.5)
scan("palebrick", "wall_brick-white", 2.2, .8, .95, uneven=.2, streaks=.4, splash=.5)
scan("slab", "wall_concrete", 2.6, .5, .82, uneven=.22, streaks=.5, splash=.6)
scan("plaster", "wall_plaster-white", 2.6, .25, 1.22, .95, .3, uneven=.04, splash=.15, relief=.18)
scan("oak", "floor_oak", 1.8, .85, .85, uneven=.15)
scan("floortile", "floor_tile", 1.5, .55, 1.0, uneven=.15)
scan("terrazzo", "floor_terrazzo", 3.2, .25, 1.2, .5, .5, uneven=.12, shine=.55)
scan("paving", "floor_stone", 2.2, .5, .95, uneven=.25)
scan("carpet", "floor_carpet-wool", 1.0, .5, 1.0, uneven=.2)
scan("garagefloor", "floor_concrete", 3.0, .06, 1.9, .5, uneven=.3)
scan("veneer", "wall_walnut", 1.6, .9, .9, uneven=.05)
big("oldwood", "WoodFloor041_2K-JPG", "WoodFloor041_2K", 2.4, .8, 1.15, uneven=.15)
big("grass", "aerial_grass_rock_2k_jpg", "aerial_grass_rock", 5.0, .55, .62, uneven=.35, break_up=True)
big("bark", "bark_brown_02_2k_jpg", "bark_brown_02", 1.2, .45, .9, 1024, uneven=.1)
big("planks", "brown_planks_04_2k_jpg", "brown_planks_04", 1.6, .7, 1.0, 1024, uneven=.15)
ceiling(); rolled(); painted_steel(); showroom()
# the surfaces the other maps already have, in the city's light
for name, kw in {"brick": dict(meters=2.03, uneven=.22, streaks=.4, splash=.6), "concrete": dict(meters=4.0, uneven=.22, streaks=.5, splash=.7),
                 "asphalt": dict(meters=2.7, uneven=.4, break_up=True), "sidewalk": dict(meters=4.0, uneven=.25),
                 "dirt": dict(meters=2.4, uneven=.35, break_up=True), "tiles": dict(meters=2.0, uneven=.15)}.items():
    material(name, at="surfaces", file=name, **kw)
material("rolled_up", .9, file="rolled", upright=True)
material("card", 3.0, file="plaster", uneven=.05, relief=.45)
# only the sky, not the frozen lake under it
sky = Image.open(f"{ENV}/backstops/winter_lake_01.jpg").convert("RGB")
sky.crop((0, 0, 8192, 2048)).save(f"{out}/sky.jpg", quality=88)
print("done")
