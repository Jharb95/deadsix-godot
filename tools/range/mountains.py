"""
Draws the mountains around the shooting range: the real Mount Everest and everything else you see from the hill Kala Patthar.
  python3 tools/range/mountains.py fetch WORK          gets the shape and the colors of the real mountains (about 100 MB, once)
  python3 tools/range/mountains.py draw WORK OUT       writes everest_0..5.jpg (color) and everest_0..5_edge.jpg (where the sky begins)
  python3 tools/range/mountains.py look WORK PICTURE   a quick, small one, on a blue sky
Needs: pip install rasterio numpy scipy numba pillow

The shape: Copernicus DEM GLO-30, (c) DLR e.V. 2010-2014 and (c) Airbus Defence and Space GmbH 2014-2018, provided under COPERNICUS
by the European Union and ESA. Snow, ice and rock: contains modified Copernicus Sentinel-2 data (29 October 2020 and 29 December 2019).
How they should look (nothing copied from them): the photos of Everest on Wikipedia, "Everest kalapatthar.jpg" by Pavel Novak and
"Mt. Everest from Gokyo Ri November 5, 2012 Cropped.jpg".

Straight ahead on the range (+z in Unity) is Everest. Sun and light are the same as in RangeBuilder.cs: change them together.
"""
import math, os, sys, urllib.request
import numpy as np
from numba import njit, prange
from PIL import Image
from scipy import ndimage as nd

HALF, CELL = 16000, 5.0                         # metres: how far the map goes, how fine it is
EYE = (483137.0, 3096737.9)                     # Kala Patthar, in UTM zone 45
SUMMIT = (492600.0, 3095910.0)
AHEAD = math.atan2(SUMMIT[0] - EYE[0], SUMMIT[1] - EYE[1])
SUN = (31.0, -60.0)                             # Unity's angles of the light: down, and to the side
SUNLIGHT = np.array([1.0, 0.92, 0.80], np.float32) * 2.3
SKYLIGHT = np.array([0.34, 0.46, 0.66], np.float32)
HAZE, CLEAR = np.array([0.50, 0.66, 0.90], np.float32), 42000.0
LOW, HIGH = -2.0, 34.0                          # degrees above the horizon that are drawn
BRIGHT = 2.5                                    # white in the pictures is this bright; Mountains.shader multiplies by it
TILES = [(0, 60), (60, 60), (120, 60), (180, 60), (240, 60), (300, 60)]     # from where, how wide, in degrees; 0 is 60 left of straight ahead


def fetch(work):
    import rasterio
    from rasterio.transform import from_origin
    from rasterio.warp import Resampling, reproject
    os.makedirs(work, exist_ok=True)
    n = int(2 * HALF / 10)
    to = dict(dst_transform=from_origin(EYE[0] - HALF, EYE[1] + HALF, 10, 10), dst_crs="EPSG:32645")

    def get(url, kind, how):
        with rasterio.Env(GDAL_DISABLE_READDIR_ON_OPEN="EMPTY_DIR"), rasterio.open(url) as s:
            from rasterio.vrt import WarpedVRT
            with WarpedVRT(s, crs=to["dst_crs"], transform=to["dst_transform"], width=n, height=n, resampling=how, nodata=0) as v:
                return v.read(1).astype(kind)
    out = {}
    for north in (27, 28):
        name = f"Copernicus_DSM_COG_10_N{north}_00_E086_00_DEM"
        part = get(f"https://copernicus-dem-30m.s3.amazonaws.com/{name}/{name}.tif", np.float32, Resampling.cubic)
        out["z"] = np.maximum(out.get("z", 0), part)
    base = "https://sentinel-cogs.s3.us-west-2.amazonaws.com/sentinel-s2-l2a-cogs/45/R/"
    for when, places in (("oct", ("VL/2020/10/S2A_45RVL_20201029_1_L2A", "VM/2020/10/S2A_45RVM_20201029_1_L2A")),
                         ("dec", ("VL/2019/12/S2B_45RVL_20191229_1_L2A", "VM/2019/12/S2B_45RVM_20191229_1_L2A"))):
        for band in ("B04", "B03", "B02", "B11"):
            for p in places:
                part = get(f"{base}{p}/{band}.tif", np.float32, Resampling.bilinear)
                key = f"{when}_{band}"
                out[key] = np.where(out[key] > 0, out[key], part) if key in out else part
            print(when, band, "empty:", float((out[f"{when}_{band}"] == 0).mean()))
    np.savez(os.path.join(work, "everest.npz"), **out)


# ------------------------------------------------------------------ making the ground finer than it was measured
def cloud(n, size, seed):
    """Smooth random bumps about `size` cells wide, from about -2 to 2."""
    k = max(1, int(size / 3))
    r = np.random.default_rng(seed).standard_normal((n // k + 4, n // k + 4)).astype(np.float32)
    r = nd.gaussian_filter(r, size / k / 2.5, mode="wrap")
    r = nd.zoom(r, (n + 3 * k) / r.shape[0], order=1)[:n, :n]
    return r / r.std()


@njit(parallel=True, fastmath=True, cache=True)
def downhill(noise, gx, gy, steps):
    """Smears noise along the way water would run: the grooves and ribs that snow and falling rock cut in a steep face."""
    n = noise.shape[0]
    out = np.zeros_like(noise)
    for j in prange(n):
        for i in range(n):
            total = 0.0
            for way in (-1.0, 1.0):
                x, y = float(i), float(j)
                for _ in range(steps):
                    a, b = min(max(int(x + .5), 0), n - 1), min(max(int(y + .5), 0), n - 1)
                    total += noise[b, a]
                    u, v = gx[b, a], gy[b, a]
                    l = math.sqrt(u * u + v * v) + 1e-6
                    x += way * u / l
                    y += way * v / l
            out[j, i] = total
    return out


@njit(parallel=True, fastmath=True, cache=True)
def shade(z, dx, dy, rise, cell):
    """How much sun reaches every spot: 0 behind a mountain, with a soft edge."""
    n = z.shape[0]
    out = np.ones_like(z)
    for j in prange(n):
        for i in range(n):
            t, low = 3.0, 1.0
            while True:
                x, y = i + dx * t, j + dy * t
                h = z[j, i] + rise * t * cell
                if x < 0 or y < 0 or x >= n - 1 or y >= n - 1 or h > 8850:
                    break
                a, b = int(x), int(y)
                fx, fy = x - a, y - b
                g = (z[b, a] * (1 - fx) + z[b, a + 1] * fx) * (1 - fy) + (z[b + 1, a] * (1 - fx) + z[b + 1, a + 1] * fx) * fy
                low = min(low, .5 + (h - g) / (t * cell * .018))
                if low <= 0:
                    low = 0
                    break
                t += 1.0 + t * .012
            out[j, i] = low
    return out


@njit(parallel=True, fastmath=True, cache=True)
def open_sky(z, cell):
    """The share of the sky every spot sees."""
    n = z.shape[0]
    out = np.zeros_like(z)
    for j in prange(n):
        for i in range(n):
            s = 0.0
            for k in range(12):
                a = k * 2 * math.pi / 12
                dx, dy, top, t = math.cos(a), math.sin(a), 0.0, 2.0
                while t < 160:
                    x, y = int(i + dx * t), int(j + dy * t)
                    if x < 0 or y < 0 or x >= n or y >= n:
                        break
                    top = max(top, (z[y, x] - z[j, i]) / (t * cell))
                    t *= 1.5
                s += 1 - top / math.sqrt(1 + top * top)
            out[j, i] = s / 12
    return out


def smooth(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def ground(work):
    """-> height, normal, colors with the light already on them."""
    d = np.load(os.path.join(work, "everest.npz"))
    n = int(2 * HALF / CELL)
    up = lambda a, order=1: nd.zoom(a, n / a.shape[0], order=order, grid_mode=True, mode="nearest").astype(np.float32)
    raw = nd.gaussian_filter(d["z"], .8)
    raw += 1.1 * (raw - nd.gaussian_filter(raw, 3.5))                 # measured 30 metres apart, every ridge came out a little blunt
    base = up(raw, 3)
    gy, gx = np.gradient(nd.gaussian_filter(base, 4), CELL)
    slope = np.hypot(gx, gy)
    steep = smooth(slope, .45, 1.1)
    # snow: it's bright, and dark in the infrared, in the sun and in the shade alike
    snow = 0
    seen = np.sqrt(1 + gx * gx + gy * gy)
    for when, share, high, side in (("oct", .75, 46.7, 159.8), ("dec", .25, 36.1, 158.7)):
        g, s = d[when + "_B03"], d[when + "_B11"]
        high, side = math.radians(high), math.radians(side)             # where the sun was then: a dusting of snow on dark rock isn't white
        face = np.clip((-gx * math.sin(side) * math.cos(high) + gy * math.cos(side) * math.cos(high) + math.sin(high)) / seen, 0, 1)
        white = smooth(up(g) / 10000 / (face * .95 + .16), .16, .62)
        snow = snow + share * smooth(up((g - s) / (g + s + 1)), .10, .70) * (.25 + .75 * white)
    rng = np.random.default_rng(5)
    grooves = downhill(rng.standard_normal((n, n)).astype(np.float32), gx, gy, 26)
    grooves = nd.gaussian_filter(grooves, .8)
    grooves /= grooves.std()
    wide = downhill(nd.gaussian_filter(rng.standard_normal((n, n)).astype(np.float32), 2.6), gx, gy, 50)
    wide /= wide.std()
    # the layers of the rock, lying almost flat, dipping to the north, bent a little
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32) * CELL
    layer = base - yy * .12 + cloud(n, 160, 1) * 22 + cloud(n, 30, 9) * 5
    ledges = np.sin(layer / 7.5) * .5 + np.sin(layer / 17.0 + 1.3) * .8 + np.sin(layer / 41.0) * .7
    rough = cloud(n, 22, 2) * 5 + cloud(n, 10, 3) * 2.2 + cloud(n, 4.5, 4) * .9
    rock = 1 - snow
    # broken rock: sharp crests between the hollows, big ones made of smaller ones
    crags = sum((.55 - np.abs(cloud(n, w, 20 + i))) * h for i, (w, h) in enumerate(((44, 30), (21, 17), (11, 9), (5.5, 4))))
    z = base + steep * (grooves * (1.1 + 1.5 * rock) + wide * 3.6 + ledges * (.5 + 1.9 * rock)) + rough * (.25 + .75 * rock) * (.3 + .7 * steep) + crags * steep * (.16 + .84 * rock)
    gy, gx = np.gradient(z, CELL)
    fine = np.hypot(gx, gy)
    # it stays on the ledges and in the grooves, and falls off what sticks out: sharp edges instead of the satellite's soft ones
    bias = (nd.gaussian_filter(z, 4) - z) * .055 + (slope - fine) * .55 + cloud(n, 3.0, 6) * .085 + cloud(n, 9, 16) * .07 + grooves * -.05 - ledges * .05
    white = smooth(snow + bias * (.35 + .65 * steep) * 1.25, .36, .50)
    white *= 1 - .85 * smooth(fine, 1.9, 3.0)
    # rock
    lit = np.stack([up(d["oct_" + b]) for b in ("B04", "B03", "B02")], -1) / 10000
    hue = lit / (lit.mean(-1, keepdims=True) + 1e-3)
    near = np.exp(-(((xx - HALF - (SUMMIT[0] - EYE[0])) ** 2 + (yy - HALF + (SUMMIT[1] - EYE[1])) ** 2) / 3000 ** 2))
    tone = (.082 + .034 * ledges / 2 + .020 * cloud(n, 60, 7) + .022 * cloud(n, 4, 8))[..., None]
    col = tone * np.array([1.08, 1.0, .92], np.float32) * (.4 + .6 * np.clip(hue, .7, 1.4))
    band = (smooth(base, 8130, 8190) * (1 - smooth(base, 8420, 8500)) * near)[..., None]         # Everest's Yellow Band
    band = band * .7
    col = col * (1 - band) + band * np.array([.205, .168, .128], np.float32) * (.85 + .25 * ledges[..., None])
    low = (1 - smooth(base, 5250, 5750))[..., None] * (1 - steep[..., None])                   # rubble and dry grass in the valleys
    col = np.clip(col * (1 + .5 * low), .03, .5)
    ice = np.array([.86, .88, .90], np.float32) - .10 * smooth(fine, .9, 1.8)[..., None] * np.array([1.2, .9, .6], np.float32)
    col = col * (1 - white[..., None]) + ice * white[..., None]
    del hue, lit, tone, band, low, ice, ledges, layer, grooves, wide, crags, rough, rock, near, xx, yy, snow, bias, seen, slope, steep, base
    # light
    el, yaw = math.radians(SUN[0]), math.radians(SUN[1] + 180) + AHEAD
    east, north, rise = math.sin(yaw) * math.cos(el), math.cos(yaw) * math.cos(el), math.sin(el)
    face = (-gx * east + gy * north + rise) / np.sqrt(1 + gx * gx + gy * gy)            # rows go south
    sun = shade(z.astype(np.float32), math.sin(yaw), -math.cos(yaw), math.tan(el), CELL)
    sky = open_sky(z.astype(np.float32), CELL)
    bounce = nd.gaussian_filter(np.clip(face, 0, 1) * sun * col.mean(-1), 24)[..., None] * SUNLIGHT * .40
    light = (np.clip(face, 0, 1) * sun)[..., None] * SUNLIGHT + sky[..., None] * SKYLIGHT + (1.1 - sky[..., None]) * bounce
    return z.astype(np.float32), np.concatenate([col * light, white[..., None]], -1).astype(np.float32)


# ------------------------------------------------------------------ looking around
@njit(fastmath=True, cache=True)
def grain(x, y, z):
    """Smooth random numbers in space, 0 to 1, one bump a unit."""
    i, j, k = math.floor(x), math.floor(y), math.floor(z)
    fx, fy, fz = x - i, y - j, z - k
    fx, fy, fz = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy), fz * fz * (3 - 2 * fz)
    s = 0.0
    for a in range(2):
        for b in range(2):
            for c in range(2):
                q = math.sin((i + a) * 127.1 + (j + b) * 311.7 + (k + c) * 74.7) * 43758.5453
                s += (q - math.floor(q)) * (fx if a else 1 - fx) * (fy if b else 1 - fy) * (fz if c else 1 - fz)
    return s


@njit(parallel=True, fastmath=True, cache=True)
def around(z, col, eye, first, wide, across, low, high, down, cell):
    """One strip of the view. Rows go up from low to high degrees. -> color, distance (0: sky)."""
    n = z.shape[0]
    out = np.zeros((down, across, 3), np.float32)
    far = np.zeros((down, across), np.float32)
    mid = n / 2
    for c in prange(across):
        a = first + (c + .5) / across * wide
        dx, dy = math.sin(a) / cell, -math.cos(a) / cell
        row, s = 0, 450.0
        h0, s0 = -9.0, s
        while row < down:
            x, y = mid + dx * s, mid + dy * s
            if x < 1 or y < 1 or x >= n - 2 or y >= n - 2:
                break
            i, j = int(x), int(y)
            fx, fy = x - i, y - j
            g = (z[j, i] * (1 - fx) + z[j, i + 1] * fx) * (1 - fy) + (z[j + 1, i] * (1 - fx) + z[j + 1, i + 1] * fx) * fy
            h = (g - eye - s * s / 1.48e7) / s
            while row < down:
                want = math.tan(low + (row + .5) / down * (high - low))
                if h < want:
                    break
                t = 1.0 if h <= h0 else min(max((want - h0) / (h - h0), 0.0), 1.0)
                q = s0 + (s - s0) * t
                x2, y2 = mid + dx * q, mid + dy * q
                a2, b2 = min(max(int(x2), 0), n - 2), min(max(int(y2), 0), n - 2)
                ex, ey = x2 - a2, y2 - b2
                for k in range(3):
                    out[row, c, k] = (col[b2, a2, k] * (1 - ex) + col[b2, a2 + 1, k] * ex) * (1 - ey) + (col[b2 + 1, a2, k] * (1 - ex) + col[b2 + 1, a2 + 1, k] * ex) * ey
                # what's finer than the map: cracks and layers in the rock, and snow lying in them
                w = (col[b2, a2, 3] * (1 - ex) + col[b2, a2 + 1, 3] * ex) * (1 - ey) + (col[b2 + 1, a2, 3] * (1 - ex) + col[b2 + 1, a2 + 1, 3] * ex) * ey
                e, m, v = x2 * cell, y2 * cell, eye + want * q
                # bent and tilted, so the layers never look ruled
                bend = grain(e / 70, m / 70, v / 60)
                v2 = v + bend * 46 + e * .16 - m * .10
                broad = grain(e / 34 + bend, m / 34, v2 / 24)
                f1, f2, f3 = grain(e / 13, m / 13, v2 / 9), grain(e / 5.5, m / 5.5, v2 / 3.6), grain(e / 2.6, m / 2.6, v2 / 1.7)
                crack = 1 - abs(2 * f1 - 1) * .5 - abs(2 * f2 - 1) * .3 - abs(2 * f3 - 1) * .2         # 1 in the cracks
                # the edge of the snow is frayed by every crack and ledge
                was_w = w
                w = min(max((w + (f1 * .3 + f2 * .4 + f3 * .3 - .5) * 2.1 * (1 - abs(2 * w - 1) * .6) - .22) / .56, 0.0), 1.0)
                level = (out[row, c, 0] + out[row, c, 1] + out[row, c, 2]) / 3 / (.09 + .75 * was_w)          # the light here
                for o in range(3):
                    out[row, c, o] += (w - was_w) * level * .72 * (.95 + .05 * o)
                    out[row, c, o] = max(out[row, c, o], .03)
                rock = (.42 + 1.05 * broad) * (1.28 - .95 * crack * crack) * (.72 + .56 * f3)
                snow = 1 + (f1 - .5) * .13 + (f2 - .5) * .11 + (f3 - .5) * .08
                k = (1 - w) * rock + w * snow
                lay = min(max((f1 * .28 + f2 * .34 + f3 * .38 + broad * .32 + w * .5 - .73) * 5.5, 0.0), 1.0) * (1 - w) * .62
                grey = (out[row, c, 0] + out[row, c, 1] + out[row, c, 2]) / 3
                for o in range(3):
                    was = out[row, c, o]
                    bare = was * .55 + grey * .45 * (.94 + .06 * o)             # the rock is a cold grey, hardly brown
                    out[row, c, o] = was * k * w + (1 - w) * (bare * k * (1 - lay) + lay * min(grey * 5.5, 1.5) * (.98 + .03 * o))
                far[row, c] = q
                row += 1
            h0, s0 = h, s
            s += max(1.5, s * .0004)
    return out, far


def strip(z, col, first, wide, across, down, times=2):
    eye = z[z.shape[0] // 2, z.shape[1] // 2] + 40
    c, far = around(z, col, eye, AHEAD + math.radians(first - 60), math.radians(wide), across * times, math.radians(LOW), math.radians(HIGH), down * times, CELL)
    clear = np.exp(-far / CLEAR)[..., None]
    c = c * clear + HAZE * (1 - clear)
    there = (far > 0).astype(np.float32)
    box = lambda a: a.reshape(down, times, across, times, -1).mean((1, 3))
    edge = box(there)[..., 0]
    c = box(c * there[..., None]) / np.maximum(edge, 1e-4)[..., None]
    # the color goes on a little past the edge, so nothing dark shows there in smaller copies of the picture
    empty = edge < .01
    if empty.any():
        i = nd.distance_transform_edt(empty, return_distances=False, return_indices=True)
        c = c[tuple(i)]
    return c[::-1], edge[::-1]


def code(c):
    c = np.clip(c / BRIGHT, 0, 1)
    c = np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
    return Image.fromarray((c * 255 + .5).astype(np.uint8))


if __name__ == "__main__":
    what, work = sys.argv[1:3]
    if what == "fetch":
        fetch(work)
        sys.exit()
    kept = os.path.join(work, "ground.npz")          # delete it after changing ground()
    if not os.path.exists(kept):
        np.savez(kept, **dict(zip(("z", "col"), ground(work))))
    z, col = (np.load(kept)[k] for k in ("z", "col"))
    if what == "look":
        c, e = strip(z, col, 0, 360, 4320, 432, 1)
        sky = np.array([.16, .33, .70], np.float32) + (np.array([.5, .66, .9], np.float32) - np.array([.16, .33, .70], np.float32)) * np.linspace(0, 1, len(c))[:, None, None] ** 2
        seen = lambda c, e: code((c * e[..., None] + sky[:c.shape[0]] * (1 - e[..., None])) * 1.0)
        seen(c, e).save(sys.argv[3])
        c, e = strip(z, col, 40, 40, 1600, 1440, 1)
        sky = np.array([.16, .33, .70], np.float32) + (np.array([.5, .66, .9], np.float32) - np.array([.16, .33, .70], np.float32)) * np.linspace(0, 1, len(c))[:, None, None] ** 2
        seen(c, e).save(sys.argv[3].replace(".", "_close.", 1))
        sys.exit()
    for i, (first, wide) in enumerate(TILES):
        size = (4096, 2048) if i < 2 else (2048, 1024)
        c, e = strip(z, col, first, wide, *size)
        code(c).save(os.path.join(sys.argv[3], f"everest_{i}.jpg"), quality=91, subsampling=0)
        Image.fromarray((e * 255 + .5).astype(np.uint8)).save(os.path.join(sys.argv[3], f"everest_{i}_edge.jpg"), quality=92)
        print(i, size, flush=True)
