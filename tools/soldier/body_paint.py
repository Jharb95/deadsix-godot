"""
Skin and eye painting for the base bodies, in plain numpy (see tools/zombies/paint.py for how it works:
every texture pixel knows where on the body it is, in metres, and is painted there).

Clean, healthy skin with no makeup: a little colour in the cheeks, nose, ears, knuckles, knees and elbows,
natural lips, eyebrows drawn hair by hair, and the hair that grows on the scalp.
"""
import numpy as np
import paint
from paint import blend, step, noise, fbm
from remodel_kit import dominant

F = np.float32


def masks(ob, rig, co, no, pts, L):
    """Per-vertex: which part of the body this is."""
    me = ob.data
    dom = dominant(ob)
    m = {}
    m["head"] = np.array([d in ("head", "jaw", "neck03", "neck02") for d in dom], F)
    m["hand"] = np.array([d.startswith(("finger", "metacarpal", "wrist")) for d in dom], F)
    m["foot"] = np.array([d.startswith(("foot", "toe")) for d in dom], F)
    e = np.array([x.vertices[:] for x in me.edges])
    for k in ("hand", "foot", "head"):                       # soft edges
        for _ in range(4 if k == "head" else 8):
            s, c = np.zeros(len(co)), np.zeros(len(co))
            for a, b in ((0, 1), (1, 0)):
                np.add.at(s, e[:, a], m[k][e[:, b]])
                np.add.at(c, e[:, a], 1)
            m[k] = (0.4 * m[k] + 0.6 * s / np.maximum(c, 1)).astype(F)
    # where hair grows: above a hairline that is high on the forehead and drops behind the ears
    sc = pts["face"]
    ez, ey = (pts["eyeL"][2] + pts["eyeR"][2]) / 2, pts["eyeL"][1]
    x, y, z = np.abs(co[:, 0]), co[:, 1], co[:, 2]
    yy = (y - ey) / sc                                         # how far behind the eyes
    # the hairline seen from the side: forehead, temple, sideburn in front of the ear, then the nape
    line = ez + sc * np.interp(yy, [0.03, 0.058, 0.064, 0.082, 0.105, 0.112], [L.get("hairline", 0.05), 0.022, -0.016, -0.016, 0.004, -0.075])
    ear = ((x > 0.076 * sc) | (yy > 0.084)) & (yy > 0.06) & (yy < 0.118) & (np.abs(z - (ez - 0.012 * sc)) < 0.036 * sc)
    line = line + np.where(yy < 0.05, 0.007 * sc * np.clip(x / (0.05 * sc), 0, 1.2) ** 2, 0)     # the corners of the forehead sit a little higher
    low = line
    hd = np.array([d in ("head", "neck03", "neck02") for d in dom])
    m["scalp"] = (np.clip((z - np.minimum(line, low)) / 0.02 + 0.3, 0, 1) * hd * ~ear).astype(F)
    B = rig.data.bones
    for k, b in (("knee", "lowerleg01"), ("elbow", "lowerarm01")):
        d = np.minimum(*(np.linalg.norm(co - np.array(B[f"{b}.{s}"].head_local), axis=1) for s in "LR"))
        m[k] = np.clip(1 - d / 0.085, 0, 1).astype(F)
    return m


def lips_mask(p, pts, L):
    s = pts["face"]
    X, Z = p[:, 0] / s, (p[:, 2] - pts["lipz"]) / s
    w = L.get("lip_w", 0.0228)
    env = np.clip(1 - (np.abs(X) / w) ** 1.7, 0, 1)
    up = L.get("lip_up", 0.0060) * env ** 0.9 - 0.0018 * np.exp(-(X / 0.0042) ** 2) * env
    lo = -L.get("lip_lo", 0.0088) * env ** 0.75
    inside = step(up + 0.0010, up - 0.0006, Z) * step(lo - 0.0012, lo + 0.0006, Z) * step(w, w - 0.003, np.abs(X))
    front = step(pts["lipy"] + 0.03 * s, pts["lipy"] + 0.02 * s, p[:, 1])
    return inside * front, Z


def brow_mask(p, pts, L):
    s = pts["face"]
    ex, ez = pts["eyeL"][0], (pts["eyeL"][2] + pts["eyeR"][2]) / 2
    X = np.abs(p[:, 0])
    x0, x1 = ex - 0.021 * s, ex + 0.027 * s
    t = (X - x0) / (x1 - x0)
    tc = np.clip(t, 0, 1)
    zb = ez + s * (L.get("brow_z", 0.0165) + 0.0034 * np.sin(np.clip(tc / 0.66, 0, 1) * np.pi / 2) - 0.0058 * np.clip((tc - 0.66) / 0.34, 0, 1) ** 1.4)
    th = L["brow_thick"] * s * (1 - 0.78 * np.clip((tc - 0.5) / 0.5, 0, 1)) * (0.75 + 0.25 * step(0.0, 0.2, tc))
    d = np.abs(p[:, 2] - zb)
    m = step(th, th * 0.45, d) * step(-0.03, 0.06, t) * step(1.0, 0.94, t)
    m *= step(pts["eyeL"][1] + 0.035 * s, pts["eyeL"][1] + 0.02 * s, p[:, 1])
    # single hairs: thin streaks that lean outward and up
    q = p.copy()
    q[:, 2] -= X * 0.35
    hairs = noise(q, (160, 60, 1500), 5)
    return np.clip(m * (0.62 + 0.5 * step(-0.35, 0.5, hairs)), 0, 1)


def skin(p, n, m, pts, L):
    """Returns colour, height (metres) and roughness for every pixel."""
    seed, s = L["seed"], pts["face"]
    tone = np.asarray(L["tone"], F)
    warm = tone * np.array([1.03, 0.80, 0.76], F)
    eL, eR = pts["eyeL"], pts["eyeR"]
    ez = (eL[2] + eR[2]) / 2
    head = m["head"]
    c = np.repeat(tone[None], len(p), 0) * (1 + fbm(p, 2.5, 3, seed)[:, None] * 0.03)
    c = blend(c, tone * np.array([0.93, 0.92, 0.94], F), step(0.0, 0.9, fbm(p, 9.0, 3, seed + 3)) * 0.25)

    def blob(center, r):
        return step(1.0, 0.15, np.linalg.norm((p - np.asarray(center, F)) / (np.asarray(r, F) * s), axis=1))
    red = np.zeros(len(p), F)
    for e in (eL, eR):
        red = np.maximum(red, blob((e[0] * 1.3, pts["lipy"] + 0.03, ez - 0.04 * s), (0.042, 0.07, 0.036)) * 0.24)
    red = np.maximum(red, blob(pts["nose"] + np.array([0, 0.006, 0.002], F), (0.02, 0.02, 0.016)) * 0.28)
    red = np.maximum(red, step(0.068 * s, 0.078 * s, np.abs(p[:, 0])) * step(0.05, 0.0, np.abs(p[:, 2] - ez + 0.01)) * 0.5)      # ears
    red = np.maximum(red, blob((0, pts["lipy"] + 0.005, pts["lipz"] - 0.038 * s), (0.02, 0.03, 0.014)) * 0.25)                 # chin
    red *= head
    red = np.maximum(red, m["hand"] * 0.3)
    red = np.maximum(red, m["foot"] * 0.25)
    red = np.maximum(red, np.maximum(m["knee"], m["elbow"]) * 0.4)
    c = blend(c, warm, red)
    # the eye sockets sit a little deeper and darker
    for e in (eL, eR):
        c = blend(c, tone * np.array([0.84, 0.77, 0.78], F), blob((e[0], e[1] - 0.012, e[2] + 0.003 * s), (0.023, 0.03, 0.015)) * 0.38 * head)
    # shade in the creases, and where a man's chest has them, nipples
    c = c * (0.84 + 0.16 * m["shade"])[:, None]
    c = blend(c, warm * 0.8, (1 - m["shade"]) * 0.25)
    for k in ("nipL", "nipR"):
        d = np.linalg.norm(p - pts[k], axis=1)
        c = blend(c, tone * np.array([0.74, 0.56, 0.55], F), step(0.013, 0.007, d + noise(p, 300.0, seed + 12) * 0.002) * 0.8)
    rough = np.full(len(p), 0.64, F) - head * 0.05 + fbm(p, 40.0, 3, seed + 13) * 0.05
    h = noise(p, 700.0, seed + 9) * 0.00005 + noise(p, 260.0, seed + 14) * 0.00004
    # lips
    lm, Z = lips_mask(p, pts, L)
    lm = lm * head
    lc = np.asarray(L["lips"], F)[None] * (1 + noise(p, (60, 60, 700), seed + 4)[:, None] * 0.05)
    c = blend(c, lc, lm * 0.72)
    c = blend(c, np.asarray(L["lips"], F) * 0.55, np.exp(-(Z / 0.0011) ** 2) * lm * 0.6)                  # where they meet
    rough = rough - lm * 0.16
    h = h - lm * np.clip(noise(p, (500, 60, 60), seed + 5), 0, 1) * 0.00012
    # stubble
    if L.get("stubble"):
        jaw = step(pts["nose"][2] - 0.008 * s, pts["nose"][2] - 0.034 * s, p[:, 2]) * step(pts["lipy"] + 0.105 * s, pts["lipy"] + 0.055 * s, p[:, 1])
        jaw *= step(pts["lipz"] - 0.10 * s, pts["lipz"] - 0.055 * s, p[:, 2]) * head * (1 - lm)
        dots = step(0.0, 0.6, noise(p, 1100.0, seed + 6))
        c = blend(c, np.asarray(L["brow"], F) * 1.6, jaw * (0.16 + 0.26 * dots) * L["stubble"])
        rough = rough + jaw * 0.1
    # eyebrows
    bm = brow_mask(p, pts, L) * head
    c = blend(c, np.asarray(L["brow"], F), bm * 0.93)
    rough = rough + bm * 0.2
    h = h + bm * 0.00015
    # scalp: the hair that grows there, cut short. It fades out at the hairline in single hairs
    sm = step(0.35, 0.8, m["scalp"] + fbm(p, 420.0, 2, seed + 7) * 0.16)
    grain = np.clip(0.5 + 0.35 * noise(p, 380.0, seed + 8) + 0.35 * noise(p, 1100.0, seed + 10), 0, 1)
    ez_ = (eL[2] + eR[2]) / 2
    fade = 0.62 + 0.38 * step(ez_ + 0.035 * s, ez_ + 0.085 * s, p[:, 2])                                  # shorter on the sides
    amount = sm * L.get("scalp", 0.9) * (fade if L.get("hair") == "buzz" else 1.0)
    under = 0.35 if L.get("hair") != "buzz" else 1.0                                                      # in the shade under long hair
    c = blend(c, np.asarray(L["hair_dark"], F)[None] * (0.8 + 0.6 * grain[:, None]) * under, amount * (0.85 + 0.15 * grain))
    rough = rough + sm * 0.25
    h = h + sm * grain * 0.00025
    return np.clip(c, 0.01, 0.97), h, np.clip(rough, 0.2, 0.95)


def eye(size, L):
    """The eyeball seen from the front: white, iris, pupil."""
    y, x = np.mgrid[0:size, 0:size].astype(F) / size
    dx, dy = x.ravel() - 0.5, 0.5 - y.ravel()
    r = np.hypot(dx, dy)
    a = np.arctan2(dy, dx)
    p = np.stack([dx, dy, np.zeros_like(dx)], 1)
    ri, rp = L.get("iris_r", 0.25), L.get("pupil_r", 0.085)
    c = np.repeat(np.array([[0.90, 0.885, 0.87]], F), size * size, 0)
    c = blend(c, (0.78, 0.63, 0.60), step(0.3, 0.52, r + fbm(p, 4.0, 3, 2) * 0.03) * 0.7)
    c = blend(c, (0.62, 0.62, 0.66), step(ri + 0.05, ri, r) * 0.35)                           # the iris throws a soft shadow
    iris = np.asarray(L["iris"], F)
    q = np.stack([np.cos(a) * 2.0, np.sin(a) * 2.0, r * 0.6], 1)
    fib = noise(q, 7.0, 3) * 0.6 + noise(np.stack([np.cos(a) * 5, np.sin(a) * 5, r * 0.3], 1), 9.0, 4) * 0.4
    ic = iris[None] * (1.0 + fib[:, None] * 0.45)
    ic = blend(ic, iris * 1.7 + 0.04, np.exp(-((r - rp * 1.5) / (rp * 0.6)) ** 2) * 0.55)       # brighter ring round the pupil
    ic = blend(ic, iris * 0.25, step(ri * 0.78, ri, r) * 0.85)                                   # dark outer ring
    c = blend(c, ic, step(ri + 0.004, ri - 0.006, r))
    c = blend(c, (0.012, 0.012, 0.014), step(rp + 0.004, rp - 0.004, r))
    c = c * (1 - 0.3 * step(0.02, 0.4, dy))[:, None]                                            # the upper lid shades it
    rough = np.full((size, size), 0.12, F)
    n = np.zeros((size, size, 3), F) + np.array([0.5, 0.5, 1.0], F)
    return np.clip(c.reshape(size, size, 3), 0.005, 0.97), rough, n


def cloth(p, n, U, band, seed):
    """Plain stretch cotton with a ribbed band: colour, height and roughness."""
    col, trim = np.asarray(U["color"], F), np.asarray(U["trim"], F)
    knit = noise(p, 900.0, seed + 20)
    c = np.repeat(col[None], len(p), 0) * (1 + knit[:, None] * 0.10 + fbm(p, 12.0, 3, seed + 21)[:, None] * 0.05)
    edge = step(band - 0.030, band - 0.028, p[:, 2]) if band > 0 else step(-band + 0.024, -band + 0.022, p[:, 2])
    ribs = np.sin((p[:, 0] + p[:, 1] * 0.6) * 1500.0) * 0.5 + 0.5
    c = blend(c, trim[None] * (0.88 + 0.12 * ribs[:, None]), edge)
    h = knit * 0.00004 + edge * (ribs * 0.0002 + 0.0003)
    rough = np.full(len(p), 0.86, F) - edge * 0.08
    return np.clip(c, 0.01, 0.97), h, rough
