"""The one set of pictures all vehicles share: 32 small looks, and the tire along the bottom.
   python3 tools/vehicles/looks.py <folder>"""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter, zoom
from parts import TILES

S = 2048; T = S // 8
#            color (as seen), rough, metal, bump
LOOK = {"black": ((20, 20, 21), .62, 0), "gloss": ((9, 9, 10), .12, 0), "rubber": ((17, 17, 17), .85, 0), "alloy": ((176, 178, 181), .30, .9), "alloy_dark": ((52, 53, 56), .30, .85), "chrome": ((215, 217, 220), .10, 1),
        "steel": ((128, 124, 120), .45, .9), "plastic": ((27, 28, 29), .72, 0), "mesh": ((14, 14, 15), .5, 0), "lens_clear": ((40, 44, 48), .03, 0), "lens_red": ((150, 6, 8), .06, 0), "lens_amber": ((210, 90, 8), .06, 0),
        "glass": ((22, 30, 28), .04, 0), "glass_dark": ((7, 8, 9), .04, 0), "led": ((240, 243, 248), .25, 0), "bowl": ((205, 215, 225), .04, .35), "red_back": ((170, 12, 12), .22, .25), "red_led": ((255, 70, 60), .25, 0),
        "seat": ((38, 38, 41), .85, 0), "dash": ((26, 26, 28), .7, 0), "liner": ((92, 90, 86), .95, 0), "caliper": ((95, 92, 88), .5, .6), "under": ((13, 13, 13), .9, 0), "white": ((225, 226, 226), .35, 0), "plate": ((222, 224, 220), .4, 0),
        "screen": ((6, 7, 9), .1, 0), "frit": ((8, 8, 9), .08, 0), "wood": ((104, 78, 52), .8, 0), "bed": ((24, 24, 25), .9, 0), "amber_back": ((205, 98, 20), .2, .1), "blue": ((16, 40, 190), .15, 0), "alloy_far": ((92, 93, 95), .4, .8)}
ALPHA = {"glass": 150, "glass_dark": 228, "lens_clear": 26, "lens_red": 95, "lens_amber": 150}
rng = np.random.default_rng(6)


def noise(n, *scales):
    a = np.zeros((n, n))
    for s, k in scales: q = gaussian_filter(rng.standard_normal((n, n)), s, mode="wrap"); a += k * q / q.std()
    return a


def bump(h, k):
    gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k; gy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * k; n = np.stack([-gx, gy, np.ones_like(h)], -1); return n / np.linalg.norm(n, axis=-1, keepdims=True)


def tire():
    """1/8 of the way round, w x h pixels; from the rim (top) over the side to the tread and round to the inside."""
    w, h = S, S // 4; y = np.arange(h)[:, None] / h / .96; x = np.arange(w)[None] / w; H = np.zeros((h, w)); c = np.full((h, w), 17.); r = np.full((h, w), .82)
    for v, d, k in ((.045, .006, 1.5), (.10, .003, -.8), (.27, .003, .8), (.33, .003, -.8), (.385, .004, 1)): H += k * np.exp(-((y - v) / d) ** 2)
    im = Image.new("L", (w, h)); d = ImageDraw.Draw(im); f = font(44)                                  # raised letters: sizes only, no maker
    d.text((120, 78), "ALL SEASON  M+S", 200, font=f); d.text((1180, 78), "215/55 R17  94V", 200, font=f)
    let = np.asarray(im) / 255.; H += let * 1.2; c += let * 7
    side = (y < .40); H += side * np.where((x * 96) % 1 < .5, .25, 0) * ((y > .345) & (y < .38))
    a = np.abs(y - .72) / .22                                                                          # tread: 0 in the middle, 1 at the edge
    tread = (y > .47) & (y < .97); g = np.zeros((h, w), bool)
    for v in (-.62, -.21, .21, .62): g |= np.abs((y - .72) / .22 - v) < .055
    wob = x * 11 + .35 * np.sin(np.clip((y - .72) / .22, -1.3, 1.3) * 2.2)
    g |= ((wob % 1) < .10) & (a > .66); g |= (((wob + .5) % 1) < .05) & (a < .56) & (a > .26); g |= (((wob * 2) % 1) < .05) & (a > .66)
    g &= tread | ((y > .42) & (y < 1.0) & (a > .66)); gr = gaussian_filter(g.astype(float), 1.4); H -= gr * 5; c -= gr * 11; r += .1 * gr
    worn = tread & ~g; c += worn * 9 * (1 - .2 * a); n = zoom(noise(512, (1, 1), (6, 1)), (1, 4), order=1); c += n * 1.1; dust = np.clip(zoom(noise(512, (20, 1)), (1, 4), order=1) * .4 + .5, 0, 1); c = c[..., None] + dust[..., None] * np.array([10, 9, 7]) * (.6 + .4 * (y < .45))[..., None]
    return np.clip(c, 3, 255), np.clip(r, 0, 1), bump(gaussian_filter(H, .8), .55)


def font(n):
    for p in ("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf"):
        if os.path.exists(p): return ImageFont.truetype(p, n)
    return ImageFont.load_default(n)


def plate():
    im = Image.new("RGB", (T * 4, T * 4), (223, 226, 222)); d = ImageDraw.Draw(im); w = T * 4; d.rectangle((0, 0, w, 190), fill=(24, 46, 98)); d.text((w / 2, 95), "HARBOR CITY", (235, 238, 240), font=font(110), anchor="mm")
    t = Image.new("L", (1500, 420)); ImageDraw.Draw(t).text((750, 210), "7DS 6042", 255, font=font(270), anchor="mm"); t = t.resize((w - 60, 720)); im.paste((22, 34, 74), (30, 210), t)
    for x in (120, w - 120): d.ellipse((x - 22, 30, x + 22, 74), fill=(120, 120, 118))
    return np.asarray(im.resize((T, T), Image.LANCZOS), float)


def make(out):
    col = np.zeros((S, S, 3)); rough = np.ones((S, S)); metal = np.zeros((S, S)); nor = np.zeros((S, S, 3)); nor[..., 2] = 1; al = np.full((S, S), 255.)
    for i, n in enumerate(TILES):
        c, r, m = LOOK[n]; y, x = i // 8 * T, i % 8 * T; b = np.s_[y:y + T, x:x + T]; q = noise(T, (.8, .5), (12, 1)); w = noise(T, (30, 1)); shade = 1 + .035 * q
        c = np.array(c, float) * shade[..., None]; rr = r + .03 * q; mm = np.full((T, T), float(m)); nn = None; yy, xx = np.mgrid[0:T, 0:T]
        if n in ("alloy", "alloy_dark", "chrome", "steel"): d = np.clip(w * .5 + .35, 0, 1) * (.16 if n != "chrome" else .05); c = c * (1 - d[..., None]) + np.array([48, 43, 37]) * d[..., None]; rr = rr + .35 * d; mm = mm * (1 - .6 * d)
        if n in ("plastic", "dash", "bed"): nn = bump(noise(T, (1.2, 1)), .10)
        if n == "seat": nn = bump(np.abs(np.sin(xx / T * math.pi * 24)) ** .3 + .2 * noise(T, (.8, 1)), .35); c *= (1 + .15 * ((xx * 48 // T) % 12 == 0))[..., None]
        if n == "liner": nn = bump(noise(T, (.9, 1)), .12)
        if n == "mesh":                                            # black honeycomb
            a = xx / T * 26; e = yy / T * 26 / .866; a = a + .5 * (np.floor(e) % 2); hole = np.hypot(a % 1 - .5, (e % 1 - .5) * .866) < .40; c = np.where(hole[..., None], 2., 24.); nn = bump(gaussian_filter((~hole).astype(float), 1), 1.5)
        if n in ("red_back", "amber_back"): f = (np.sin(xx / T * math.pi * 60) * np.sin(yy / T * math.pi * 60)); nn = bump(f, .5); c = c * (1 + .25 * f[..., None])
        if n == "plate": c = plate(); nn = bump(gaussian_filter(-c.mean(-1) / 255, 1.5), 2.)
        if n == "wood": c *= (1 + .25 * np.sin(xx / 6 + 3 * w))[..., None]
        col[b], rough[b], metal[b] = c, rr, mm
        if nn is not None: nor[b] = nn
        if n in ALPHA: al[b] = ALPHA[n]
    b = np.s_[S * 3 // 4:]; col[b], rough[b], nor[b] = tire()
    os.makedirs(out, exist_ok=True); u8 = lambda a: np.clip(a, 0, 255).round().astype(np.uint8)
    Image.fromarray(u8(col)).save(f"{out}/vehicle_albedo.jpg", quality=92, subsampling=0); Image.fromarray(u8((nor * .5 + .5) * 255)).save(f"{out}/vehicle_normal.jpg", quality=92, subsampling=0)
    Image.fromarray(u8(np.dstack([np.ones((S, S)), np.clip(rough, .03, 1), np.clip(metal, 0, 1)]) * 255)).save(f"{out}/vehicle_orm.jpg", quality=92, subsampling=0)
    g = np.dstack([col, al])[::8, ::8]; Image.fromarray(u8(g), "RGBA").save(f"{out}/vehicle_glass.png")     # flat colors, so small is enough


if __name__ == "__main__": make(sys.argv[1])
