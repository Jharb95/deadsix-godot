"""
Draws the lit signs on top of the perk machines and the little round icons (screen, minimap), all from scratch.
  python3 tools/perks/signs.py          (needs pillow, numpy)
Names and colours must match scripts/perks.gd.
"""
import math, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "assets", "perks")
PERKS = {
    "skin": ("THICK SKIN", "DOUBLE HEALTH", (214, 30, 24)),
    "hands": ("QUICK HANDS", "DOUBLE SPEED RELOADS", (40, 168, 56)),
    "trigger": ("HAIR TRIGGER", "FASTER FIRING", (236, 110, 16)),
    "wind": ("SECOND WIND", "BACK ON YOUR FEET", (36, 124, 226)),
    "legs": ("FRESH LEGS", "MOVE FASTER", (226, 172, 16)),
    "pockets": ("DEEP POCKETS", "ROOM FOR A THIRD GUN", (134, 62, 206)),
}


def font(size, bold=True):
    for p in ("/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf", "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"):
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default(size)


def glyph(kind, n):
    """White on black, n x n, drawn four times too big and shrunk."""
    S = n * 4
    im = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(im)
    u = S / 100
    P = lambda pts: [(x * u, y * u) for x, y in pts]
    if kind == "skin":            # a shield with a cross cut out
        pts = [(50, 10)] + [(50 + 33 * math.sin(t / 10 * math.pi / 2), 10 + 9 * (t / 10)) for t in range(1, 11)] + [(83, 50)]
        pts += [(50 + 33 * math.cos(t / 12 * math.pi / 2), 50 + 40 * math.sin(t / 12 * math.pi / 2)) for t in range(1, 13)]
        pts += [(100 - x, y) for x, y in pts[::-1]]
        d.polygon(P(pts), fill=255)
        d.rectangle([43 * u, 28 * u, 57 * u, 70 * u], fill=0)
        d.rectangle([29 * u, 42 * u, 71 * u, 56 * u], fill=0)
    elif kind == "hands":         # a magazine between two turning arrows
        d.polygon(P([(41, 27), (59, 27), (62, 70), (44, 73)]), fill=255)
        for y in (36, 45, 54):
            d.line(P([(45, y), (57, y - 1)]), fill=0, width=int(3 * u))
        for a0 in (-60, 120):
            d.arc([9 * u, 9 * u, 91 * u, 91 * u], a0, a0 + 118, fill=255, width=int(9 * u))
            a = math.radians(a0 + 118)
            c, s = math.cos(a), math.sin(a)
            at = lambda r, f: (50 + r * c - f * s, 50 + r * s + f * c)
            d.polygon(P([at(24, -2), at(49, -2), at(36.5, 17)]), fill=255)
    elif kind == "trigger":       # three rounds, one behind the other
        for i, x in enumerate((24, 50, 76)):
            top = 14 + 0 * i
            d.polygon(P([(x - 9, 46), (x - 8.4, 34), (x - 5, 22), (x, top), (x + 5, 22), (x + 8.4, 34), (x + 9, 46)]), fill=255)
            d.rectangle([(x - 9) * u, 50 * u, (x + 9) * u, 80 * u], fill=255)
            d.rectangle([(x - 11) * u, 83 * u, (x + 11) * u, 88 * u], fill=255)
    elif kind == "wind":          # a heart with a beat through it
        t = np.linspace(0, 2 * np.pi, 200)
        x = 16 * np.sin(t) ** 3
        y = 13 * np.cos(t) - 5 * np.cos(2 * t) - 2 * np.cos(3 * t) - np.cos(4 * t)
        d.polygon(P(list(zip(50 + x * 2.55, 47 - y * 2.55))), fill=255)
        d.line(P([(2, 52), (32, 52), (39, 38), (48, 68), (57, 28), (64, 52), (98, 52)]), fill=0, width=int(6 * u), joint="curve")
        d.line(P([(0, 52), (9, 52)]), fill=255, width=int(6 * u))
        d.line(P([(91, 52), (100, 52)]), fill=255, width=int(6 * u))
    elif kind == "legs":          # a boot with speed lines
        d.polygon(P([(42, 12), (68, 12), (69, 46), (74, 56), (92, 63), (95, 72), (95, 78), (42, 78)]), fill=255)
        d.rectangle([40 * u, 81 * u, 96 * u, 88 * u], fill=255)
        for y in (28, 36, 44):
            d.line(P([(56, y), (69, y)]), fill=0, width=int(3 * u))
        for y, x in ((24, 14), (44, 4), (64, 14)):
            d.rounded_rectangle([x * u, y * u, 34 * u, (y + 7) * u], 3 * u, fill=255)
    elif kind == "pockets":       # three guns
        for i, y in enumerate((12, 41, 70)):
            d.rectangle([34 * u, y * u, 66 * u, (y + 9) * u], fill=255)
            d.rectangle([66 * u, (y + 2) * u, 94 * u, (y + 6) * u], fill=255)
            d.polygon(P([(34, y + 1), (6, y + 4), (6, y + 16), (12, y + 16), (34, y + 8)]), fill=255)
            d.polygon(P([(52, y + 9), (60, y + 9), (63, y + 20), (55, y + 21)]), fill=255)
            d.polygon(P([(37, y + 9), (43, y + 9), (40, y + 18), (34, y + 18)]), fill=255)
    return im.resize((n, n), Image.LANCZOS)


def noise(w, h, scale, seed):
    rng = np.random.default_rng(seed)
    out = np.zeros((h, w), np.float32)
    amp = 1.0
    for o in range(5):
        s = max(2, int(scale / 2 ** o))
        g = Image.fromarray((rng.random((h // s + 2, w // s + 2)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
        out += (np.asarray(g, np.float32) / 255 - .5) * amp
        amp *= .55
    return out


def sign(kind, seed):
    """A backlit acrylic panel, printed long ago: sun-bleached, scratched, brighter where the tubes are."""
    name, sub, col = PERKS[kind]
    W, H = 1344, 416
    im = Image.new("RGB", (W, H), tuple(int(c * .78) for c in col))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W, 16], fill=(236, 230, 214))
    d.rectangle([0, H - 16, W, H], fill=(236, 230, 214))
    r = 160
    cx, cy = 200, H // 2
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(240, 235, 222))
    d.ellipse([cx - r + 12, cy - r + 12, cx + r - 12, cy + r - 12], fill=tuple(int(c * .55) for c in col))
    g = glyph(kind, 210)
    im.paste((244, 240, 228), (cx - 105, cy - 105), g)
    size = 150
    while font(size).getlength(name) > W - 440:
        size -= 2
    f = font(size)
    x = 392
    d.text((x + 5, 192 + 5), name, font=f, fill=tuple(int(c * .32) for c in col), anchor="ls")
    d.text((x, 192), name, font=f, fill=(248, 244, 232), anchor="ls")
    d.rectangle([x, 222, W - 48, 230], fill=(248, 244, 232))
    s2 = 74
    while font(s2).getlength(sub) > W - 450:
        s2 -= 2
    d.text((x, 322), sub, font=font(s2), fill=(250, 238, 200), anchor="ls")
    a = np.asarray(im, np.float32) / 255
    yy = np.linspace(0, 1, H)[:, None]
    tubes = .74 + .34 * np.exp(-((yy - .28) / .17) ** 2) + .34 * np.exp(-((yy - .74) / .17) ** 2)
    xx = np.linspace(0, 1, W)[None]
    a = a * (tubes * (1 - .30 * np.abs(xx - .5) ** 3 * 8 * .5))[:, :, None]
    fade = np.clip(noise(W, H, 300, seed) * .6 + .1, 0, .3)[:, :, None]
    a = a * (1 - fade) + np.array([.80, .78, .70]) * fade * .8
    grime = np.clip(noise(W, H, 150, seed + 1) * 1.4 - .15 + .5 * np.maximum(np.abs(xx - .5) * 2, np.abs(yy - .5) * 2) ** 8, 0, 1)[:, :, None]
    a = a * (1 - .62 * grime)
    rng = np.random.default_rng(seed)
    sc = Image.new("L", (W, H), 0)
    ds = ImageDraw.Draw(sc)
    for _ in range(46):
        x0, y0, an, ln = rng.uniform(0, W), rng.uniform(0, H), rng.normal(0, .5), rng.uniform(20, 170)
        ds.line([(x0, y0), (x0 + ln * math.cos(an), y0 + ln * math.sin(an))], fill=int(rng.uniform(40, 150)), width=1)
    ds.line([(W - 260, H), (W - 210, 300), (W - 235, 250), (W - 170, 160), (W, 120)], fill=230, width=3)      # a crack
    s = np.asarray(sc.filter(ImageFilter.GaussianBlur(.7)), np.float32)[:, :, None] / 255
    a = a * (1 - s * .55)
    Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).resize((1008, 312), Image.LANCZOS).save(os.path.join(OUT, f"sign_{kind}.png"))


def icon(kind):
    _, _, col = PERKS[kind]
    n = 512
    im = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.ellipse([8, 8, n - 8, n - 8], fill=(18, 18, 20, 255))
    d.ellipse([24, 24, n - 24, n - 24], fill=(232, 228, 216, 255))
    d.ellipse([46, 46, n - 46, n - 46], fill=tuple(int(c * .72) for c in col) + (255,))
    a = np.asarray(im, np.float32).copy()
    y = np.linspace(1.22, .72, n)[:, None, None]
    a[:, :, :3] = np.clip(a[:, :, :3] * y, 0, 255)
    im = Image.fromarray(a.astype(np.uint8), "RGBA")
    g = glyph(kind, 290)
    at = ((n - 290) // 2,) * 2
    im.paste((0, 0, 0, 255), (at[0] + 6, at[1] + 8), g.point(lambda v: v * .5))
    im.paste((250, 247, 238, 255), at, g)
    im.resize((128, 128), Image.LANCZOS).save(os.path.join(OUT, f"icon_{kind}.png"))


for i, k in enumerate(PERKS):
    sign(k, 40 + i * 7)
    icon(k)
