"""The paint of each vehicle as pictures: road dirt, dust, door seams (seen on the far version, which has no real ones) and the
ambulance's markings. build.py calls it. The cars' own color is not in here, the game multiplies it in.

Cars: one picture from the side, for both sides and the top. Ambulance: a patch for each side, so that words read the right way round."""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter, zoom
from shape import step

FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "fonts", "Oswald-Bold.woff2")
RED, WHITE, DARK = (176, 14, 18), (255, 255, 255), (120, 8, 12)
S = 2048


def flat(kind, b, x, y, z):
    """Cars: one side view. u grows to the front, v downward."""
    return np.stack([.5 + x / (2 * b.L + .16), 1 - z / (b.H + .06)], -1)


# ---- the ambulance's patches: name -> (which numbers, sign of u, u at the left edge, z or x at the top edge, pixels per meter, left, top, width, height)
MAPS = {"left": (0, 2, -1, -2.70, 2.20, 372, 20, 10, 2008, 770), "right": (0, 2, 1, -2.70, 2.20, 372, 20, 800, 2008, 770),
        "rear": (1, 2, -1, -1.02, 2.20, 222, 20, 1590, 453, 444), "front": (1, 2, 1, -1.02, 1.36, 222, 490, 1590, 453, 260),
        "hood": (1, 0, 1, -1.02, 0, 222, 490, 1860, 453, 180), "roof": (0, 1, 1, -2.70, 1.04, 200, 960, 1590, 1080, 420)}


def to(name, u, v):
    """Meters -> pixels of the picture."""
    _, _, sg, u0, v0, k, px, py, w, h = MAPS[name]
    if name == "hood": return px + (u - u0) * k, py + (v - 1.70) * 180
    return px + (sg * u - u0) * k, py + (v0 - v) * k


def place(kind, b, v, n, u, f):
    """Where each point of the paint is in the picture."""
    if kind != "ambulance": return v, n, flat(kind, b, *v.T), f
    m = n[f].mean(1); c = v[f].mean(1); q = np.full(len(f), 5)                                # the roof takes what's left
    q[(m[:, 2] > .30) & (c[:, 0] > 1.66) & (c[:, 2] < 1.30)] = 4; q[(m[:, 0] > .62) & (c[:, 2] < 1.25)] = 3; q[m[:, 0] < -.62] = 2
    q[(np.abs(m[:, 1]) > .62) & (c[:, 1] > 0)] = 0; q[(np.abs(m[:, 1]) > .62) & (c[:, 1] < 0)] = 1
    V, N, U, F, o = [], [], [], [], 0
    for i, name in enumerate(MAPS):
        g = f[q == i]
        if not len(g): continue
        use, j = np.unique(g, return_inverse=True); a, t = MAPS[name][:2]; p = v[use]; x, y = to(name, p[:, a], p[:, t]); V.append(p); N.append(n[use]); U.append(np.stack([x, y], 1) / S); F.append(j.reshape(-1, 3) + o); o += len(use)
    return np.concatenate(V), np.concatenate(N), np.concatenate(U), np.concatenate(F)


def noise(h, w, *scales, seed=4):
    rng = np.random.default_rng(seed); a = np.zeros((h, w))
    for (sy, sx), k in scales: q = gaussian_filter(rng.standard_normal((h, w)), (sy, sx), mode="wrap"); a += k * q / q.std()
    return a


def dirt(b, x, z, r, streaks):
    """0 clean to 1 covered, seen from the side: the sills, behind the wheels, and what the rain left."""
    low = np.exp(-np.maximum(z - b.low - .02, 0) / .13); d = .62 * low * (1 + .5 * r)
    for a in b.axles:
        far = np.hypot(x - a, z - b.wheel) - b.arch_r; back = step((a - x) / .5 + .35); d = d + .42 * np.exp(-np.maximum(far, 0) / .10) * (.35 + back) * (1 + .6 * r) * (z < b.belt)
    d = d + .10 * step((x + b.L) / -.5 + 1) * step((b.belt - z) / .3) + .05 + .035 * r + .05 * np.maximum(streaks, 0)
    return np.clip(d, 0, .85)


def make(out, kind, b, lines):
    (ambulance if kind == "ambulance" else car)(out, kind, b, lines)


def save(out, kind, col, d, rough, metal):
    """Dirt takes the shine off and makes it browner."""
    u8 = lambda a: np.clip(a, 0, 255).round().astype(np.uint8); d3 = d[..., None]
    col = col * (1 - d3 * .75) + col * np.array([.52, .46, .39]) * d3 * .75 + np.array([20, 18, 15]) * d3 * (col.mean(-1, keepdims=True) / 255)
    Image.fromarray(u8(col)).save(f"{out}/car_{kind}_paint.jpg", quality=92, subsampling=0)
    Image.fromarray(u8(np.dstack([np.ones_like(d), np.clip(rough + .55 * d, .03, 1), np.clip(metal * (1 - 1.2 * d), 0, 1)]) * 255)).save(f"{out}/car_{kind}_paint_orm.jpg", quality=92, subsampling=0)


def car(out, kind, b, lines):
    w, h = 1024, 512; x = (np.arange(w)[None] + .5) / w; z = (np.arange(h)[:, None] + .5) / h; x = (x - .5) * (2 * b.L + .16) + np.zeros((h, 1)); z = (1 - z) * (b.H + .06) + np.zeros((1, w))
    d = dirt(b, x, z, noise(h, w, ((3, 3), .5), ((14, 18), 1)), noise(h, w, ((26, 1.2), 1), seed=9))
    big = Image.new("L", (w * 4, h * 4), 0); g = ImageDraw.Draw(big)
    for c in lines: p = flat(kind, b, c[:, 0], 0, c[:, 1]) * [w * 4, h * 4]; g.line([tuple(q) for q in np.concatenate([p, p[:2]])], 255, 7)
    seam = np.asarray(big.resize((w, h), Image.BOX), float) / 255; col = np.full((h, w, 3), 255.) * (1 - .88 * np.clip(seam * 1.3, 0, 1))[..., None]
    save(out, kind, col, d * .62, .17 + .02 * noise(h, w, ((1, 1), 1), seed=3), np.full((h, w), .30))


def ambulance(out, kind, b, lines):
    K = 2; im = Image.new("RGB", (S * K, S * K), (250, 250, 248)); g = ImageDraw.Draw(im); X, Z = np.zeros((S, S)), np.full((S, S), 1.5)
    P = lambda name, *pts: [tuple(K * np.array(to(name, u, v))) for u, v in pts]
    def poly(name, color, *pts): g.polygon(P(name, *pts), fill=color)
    def words(name, text, u, v, high, color, long=None, mirror=False):
        """Letters `high` meters tall with their middle at u, v."""
        k = MAPS[name][5] * K; f = ImageFont.truetype(FONT, 400); l, t, r, bt = f.getbbox(text); q = Image.new("L", (r - l, bt - t)); ImageDraw.Draw(q).text((-l, -t), text, 255, font=f)
        hh = high * k; ww = (long * k) if long else hh * q.width / q.height; hh = high * 180 * K if name == "hood" else hh; q = q.resize((round(ww), round(hh)), Image.LANCZOS)
        if mirror: q = q.transpose(Image.FLIP_LEFT_RIGHT)
        cx, cy = K * np.array(to(name, u, v)); im.paste(color, (round(cx - q.width / 2), round(cy - q.height / 2)), q)
    def emblem(name, u, v, r):
        """A heart with a pulse line in a red disc. Made up, because the real emblems are protected."""
        c = K * np.array(to(name, u, v)); R = r * MAPS[name][5] * K; g.ellipse([*(c - R), *(c + R)], fill=RED); g.ellipse([*(c - R * .93), *(c + R * .93)], fill=WHITE); g.ellipse([*(c - R * .87), *(c + R * .87)], fill=RED)
        t = np.linspace(0, 2 * np.pi, 90); hx = 16 * np.sin(t) ** 3; hy = -(13 * np.cos(t) - 5 * np.cos(2 * t) - 2 * np.cos(3 * t) - np.cos(4 * t)); g.polygon([tuple(c + np.array([a, e - 1.5]) * R * .036) for a, e in zip(hx, hy)], fill=WHITE)
        line = [(-.86, .02), (-.30, .02), (-.20, -.10), (-.10, .02), (-.02, .30), (.08, -.38), (.17, .14), (.24, .02), (.86, .02)]; mid = [tuple(c + np.array(q) * R) for q in line]; g.line(mid, WHITE, round(R * .09), joint="curve"); g.line(mid[1:-1], RED, round(R * .115), joint="curve")
    # the back: slanted stripes that meet in the middle. First, because they run past its edge
    a = .15
    for i in range(-14, 16):
        for sg in (1, -1): q = [(0, .60 + i * a * 2), (sg * 1.1, .60 + i * a * 2 - 1.1), (sg * 1.1, .60 + i * a * 2 - 1.1 + a), (0, .60 + i * a * 2 + a)]; poly("rear", RED, *q)
    x0, y0, w, h = MAPS["rear"][6:]; clean = (250, 250, 248); g.rectangle((0, 0, S * K, (y0 - 6) * K), fill=clean); g.rectangle(((x0 + w + 8) * K, 0, S * K, S * K), fill=clean); poly("rear", clean, (-1.2, 1.245), (1.2, 1.245), (1.2, 2.23), (-1.2, 2.23))
    words("rear", "AMBULANCE", 0, 1.945, .095, RED, .92)
    for name in ("left", "right"):
        # a broad band along the middle with three slashes in front, and a thin line under it
        poly(name, RED, (1.36, .74), (-2.8, .74), (-2.8, 1.115), (1.58, 1.115))
        for i in range(3): a = 1.44 + i * .17; top = (.80, .70, .58)[i]; poly(name, RED, (a, .74), (a + .10 - .02 * i, .74), (a + .10 - .02 * i + .22 * top, .74 + .375 * top), (a + .22 * top, .74 + .375 * top))
        poly(name, RED, (1.30, .665), (-2.8, .665), (-2.8, .695), (1.315, .695))
        words(name, "HARBOR CITY MEDICAL RESPONSE", -1.05, .93, .135, WHITE, 2.35); words(name, "PARAMEDIC", .84, .93, .135, WHITE)
        words(name, "AMBULANCE", -1.71, 1.57, .245, RED, 1.16); emblem(name, -.30, 1.57, .235)
    # above: for mirrors of cars in front, and for whoever looks down from a roof
    words("hood", "AMBULANCE", 0, 2.06, .19, RED, .92, mirror=True); emblem("roof", -1.75, 0, .42); words("roof", "AMBULANCE", -.55, 0, .30, RED)
    col = np.asarray(im.resize((S, S), Image.BOX), float)
    # the same dirt as on the cars, in every patch
    d = np.full((S, S), .05); r = noise(S, S, ((4, 4), .5), ((18, 22), 1)); st = noise(S, S, ((34, 1.4), 1), seed=9)
    for name, (ax, up, sg, u0, v0, k, px, py, w, h) in MAPS.items():
        y, x = np.mgrid[max(0, py - 10):min(S, py + h + 10), max(0, px - 12):min(S, px + w + 12)]; u = sg * ((x - px) / k + u0); v = v0 - (y - py) / k; bx = np.s_[y[0, 0]:y[-1, 0] + 1, x[0, 0]:x[0, -1] + 1]
        if name in ("left", "right"): d[bx] = dirt(b, u, v, r[bx], st[bx])
        elif name in ("rear", "front"): d[bx] = np.clip(.75 * np.exp(-np.maximum(v - .55, 0) / .28) * (1 + .4 * r[bx]) + .06 + .05 * np.maximum(st[bx], 0), 0, .8) if name == "rear" else np.clip(.5 * np.exp(-np.maximum(v - .3, 0) / .2) + .05, 0, 1)
        else: d[bx] = .07 + .04 * r[bx]
    big = Image.new("L", (S * 2, S * 2), 0); g2 = ImageDraw.Draw(big)
    for c in lines:
        for name in ("left", "right"): q = [tuple(2 * np.array(to(name, *p))) for p in np.concatenate([c, c[:2]])]; g2.line(q, 255, 5)
    col = col * (1 - .85 * np.asarray(big.resize((S, S), Image.BOX), float) / 255)[..., None]
    save(out, kind, col, np.clip(d * .8, 0, 1), np.full((S, S), .22), np.full((S, S), 0.))


def plates(out):
    """Eight number plates, handed out by the game so that neighbors differ."""
    from looks import font
    for i, t in enumerate(("7DS 6042", "KRL 2189", "4MB 7715", "HVN 0364", "9TC 5528", "BXR 8107", "2PL 4936", "GWD 1573")):
        w, h = 1024, 512; im = Image.new("RGB", (w, h), (223, 226, 222)); d = ImageDraw.Draw(im); d.rectangle((0, 0, w, 96), fill=(24, 46, 98)); d.text((w / 2, 48), "HARBOR CITY", (235, 238, 240), font=font(62), anchor="mm")
        q = Image.new("L", (1200, 300)); ImageDraw.Draw(q).text((600, 150), t, 255, font=font(215), anchor="mm"); q = q.crop(q.getbbox()).resize((w - 130, 270), Image.LANCZOS); im.paste((22, 34, 74), (65, 146), q); d.rectangle((6, 6, w - 7, h - 7), outline=(120, 126, 136), width=5)
        for x in (90, w - 90): d.ellipse((x - 15, 28, x + 15, 58), fill=(120, 120, 118))
        a = np.asarray(im.resize((512, 256), Image.LANCZOS), float); a = a * (1 - .10 * np.clip(noise(256, 512, ((9, 9), 1), seed=20 + i) + .3, 0, 2))[..., None]; Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(f"{out}/plate_{i}.jpg", quality=92)
