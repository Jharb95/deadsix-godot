"""Sneakers for the base bodies: a line of the game's own designs, each a model of its own (Clothes/<design>_<man|woman>.gltf)
that the wardrobe can put on the feet. build_clothes.py calls this for every design in DESIGNS.

  python3 build_shoes.py <Characters dir> <out dir> [design[:colourway] ...]       the designs alone, for pictures (shoe_look.py)

How a shoe is made here, and why:
  * On a last, not on the foot. The shoe is drawn around one straight line from the heel to the toe, with an outline like a
    real outsole (round heel, waist, ball, round toe box). The foot inside isn't drawn, so its toes don't shape anything.
    (The first sneakers followed the outline of the bare foot, toes and all: "toes look crooked", "as if they're socks".)
  * One bone bends the forefoot. Each toe of the body has a bone of its own, and the game turns all five the same way about
    five different places when the heel lifts; a shoe hung on those five came apart at the toes. Here everything ahead of
    the ball follows one of them (toe2-1, the one the game calls the ball), everything behind it the foot.
  * Built in layers as a shoe is: a sole unit (outsole, midsole), an upper from the sole's edge to the collar or the
    ridge of the toe box, panels sewn on top (each stands a little proud, with a bevel that catches light), a padded collar,
    a tongue, laces, a pull tab, and the game's own 6.
  * The designs are the game's own. No real shoe's panels, sole or marks are copied; the 6 and the hexagon are ours.
"""
import json, os, sys
import numpy as np
from scipy.interpolate import PchipInterpolator as Pchip
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cloth_mesh import Mesh, smoothstep, box_uv, tube, write

DROP = 0.02                 # the game stands a body this far above the floor (Soldier.Sole): the soles fill it
EPS = 0.0016                # how wide the bevel at the edge of a sewn-on panel is, metres
MATS = ["Sole", "Outsole", "Main", "Main2", "Trim", "Lining", "Lace", "Mark", "Tongue", "Sole2"]
SOLE, OUTSOLE, MAIN, MAIN2, TRIM, LINING, LACE, MARK, TONGUE, SOLE2 = range(10)


def lin(c):
    c = np.asarray(c, float) / 255
    return [float(x) for x in np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)] + [1.0]


def rgb(hex_):
    return tuple(int(hex_[i:i + 2], 16) for i in (1, 3, 5))


class A(dict):
    """What is known at each point of the upper, by name: a.s, a.g ..."""
    __getattr__ = dict.__getitem__


def sheet(nu, nv, at, mat=0):
    """A sheet of nu by nv points, at(i, j) -> (where, what is known there). UVs run 0..1 along and up."""
    pts, known = [], []
    for i in range(nu):
        for j in range(nv):
            p, a = at(i, j)
            pts.append(p); known.append(a)
    f = []
    for i in range(nu - 1):
        for j in range(nv - 1):
            a, b, c, d = i * nv + j, (i + 1) * nv + j, (i + 1) * nv + j + 1, i * nv + j + 1
            f += [[a, b, c], [a, c, d]]
    m = Mesh(np.array(pts), f, np.zeros((len(pts), 1), np.float32), mat=np.full(len(f), mat))
    for k in (known[0] or {}):
        m.a[k] = np.array([a[k] for a in known], float)
    uv = np.array([[i / (nu - 1), j / (nv - 1)] for i in range(nu) for j in range(nv)])
    m.uv = uv[m.f]
    return m


def weld(m, places=5):
    """Points at the same place become one, and triangles without an area go."""
    key = np.round(m.v, places)
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    inv = inv.ravel()
    f = inv[m.f]
    ok = (f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])
    uv = None if m.uv is None else m.uv[ok]
    m.v, m.w = m.v[first], m.w[first]
    m.a = {k: x[first] for k, x in m.a.items()}
    m.f, m.mat, m.uv = f[ok], m.mat[ok], uv
    return m


def outward(m, centre=None):
    c = m.v.mean(0) if centre is None else centre
    if (m.face_normals() * (m.v[m.f].mean(1) - c)).sum() < 0:
        m.flip()
    return m


# ------------------------------------------------------------------------------------------------ the designs
# Heights are metres above the floor for the man; everything is scaled by the length of the foot.
BASE = dict(
    cut="low",
    back=0.104, side=0.086, front=0.102,        # the collar: at the heel tab, under the ankle bone, where the laces end
    tongue=0.017,                               # how far the tongue stands above the collar's front
    heel_w=0.0425, waist_o=0.0415, waist_i=0.0375, ball_o=0.0535, ball_i=0.0495,     # half widths of the upper at the sole
    toe_from=0.74, toe_round=2.5,               # where the toe box starts to close, and how square it is
    sole_heel=0.034, sole_ball=0.027, spring=0.012, flange=0.004,
    sole="cup",
    vamp=0.665, toe_box=0.034, vamp_h=0.052,     # where the laces start (of the length), height of the toe box and the vamp over the sole
    collar_pad=0.0068, slot=0.0115, laces=7, collar_mat=MAIN,
    panels=[], sole_panels=[], marks=["tongue"], tab=True, strap=None,
    ways={},
)


def toe_cap(s0, lean=0.0):
    return lambda a, M: a.s - s0 * M.L - lean * a.db


def heel_cap(s0, lean=0.0, top=None):
    def f(a, M):
        x = s0 * M.L + lean * a.db - a.s
        return x if top is None else np.minimum(x, top * M.kf - a.db)
    return f


def rand(h, from_=-1.0, to=2.0, rise=0.0, rise_heel=0.0):
    """A band along the sole's edge (a mudguard), h high, higher toward the toe (rise) or the heel (rise_heel)."""
    def f(a, M):
        hh = (h + rise * smoothstep(0.55, 0.95, a.u) + rise_heel * smoothstep(0.35, 0.05, a.u)) * M.kf
        return np.minimum(np.minimum(hh - a.db, a.s - from_ * M.L), to * M.L - a.s)
    return f


def eyestay(w=0.017):
    return lambda a, M: np.minimum(np.minimum(w * M.kf - a.dt, M.s_v + 0.014 * M.kf - a.s), a.s - (M.s_front - 0.018 * M.kf))


def collar(w=0.03, front=0.0):
    return lambda a, M: np.minimum(w * M.kf - a.dt, M.s_front + front * M.kf - a.s)


def band(s0, s1, lean=0.0, outer=None):
    """A band across the side from the sole to the top, between s0 and s1 of the length, leaning back as it rises."""
    def f(a, M):
        x = a.s + lean * a.db
        v = np.minimum(x - s0 * M.L, s1 * M.L - x)
        return v if outer is None else np.minimum(v, a.side * outer * 1.0)
    return f


def hexagon(s0, g0, R, outer=1):
    """A six-sided patch on one side (outer: 1 the outside of the foot, -1 the inside, 0 both)."""
    def f(a, M):
        dx, dy = np.abs(a.s - s0 * M.L), np.abs(a.g - g0 * M.kf)
        v = R * M.kf - np.maximum(dy, dx * 0.866 + dy * 0.5)
        return v if outer == 0 else np.minimum(v, a.side * outer * 1.0)
    return f


def above(g0, slope=0.0, to=None):
    """Everything higher than a line that climbs toward the heel."""
    def f(a, M):
        v = a.g - (g0 * M.kf + slope * (M.L * 0.5 - a.s))
        return v if to is None else np.minimum(v, to * M.L - a.s)
    return f


W, K, G = "#F1F0EC", "#17181B", "#8E9096"
DESIGNS = {
    # A clean low court shoe: one colour of leather, a toe cap, a heel counter, the 6 in a hexagon on the side.
    "court_lo": dict(
        label="Six Court Low", cut="low",
        panels=[(MAIN2, 0.0014, toe_cap(0.815, 0.3)), (MAIN2, 0.0016, eyestay(0.018)),
                (MAIN2, 0.0014, collar(0.016)), (TRIM, 0.0016, heel_cap(0.13, 0.55)), (TRIM, 0.0014, hexagon(0.30, 0.060, 0.021))],
        collar_mat=MAIN2, marks=["tongue", ("hex", 0.30, 0.060, 0.0165)],
        ways={"White": dict(Main=W, Main2="#E9E8E3", Trim=W, Sole=W, Outsole="#DAD8D0", Lace=W, Tongue=W, Lining="#D9D8D4", Mark=G, Sole2=W),
              "Black": dict(Main=K, Main2="#1D1E22", Trim=K, Sole=K, Outsole="#101012", Lace=K, Tongue=K, Lining="#1B1B1E", Mark=G, Sole2=K),
              "Panda": dict(Main=W, Main2=K, Trim=K, Sole=W, Outsole=K, Lace=K, Tongue=W, Lining=K, Mark=W, Sole2=W),
              "Gum": dict(Main=W, Main2=W, Trim="#1F4D3A", Sole=W, Outsole="#B07B45", Lace=W, Tongue=W, Lining="#D9D8D4", Mark=W, Sole2=W)}),
    # A chunky high top: a wide mudguard that climbs over the toe, a heel piece, a padded collar band, the 6 on the ankle.
    "block_hi": dict(
        label="Six Block High", cut="high", back=0.166, side=0.168, front=0.172, tongue=0.03,
        sole="chunk", sole_heel=0.040, sole_ball=0.031, flange=0.0055, collar_pad=0.0088, laces=9, toe_box=0.036,
        panels=[(MAIN2, 0.0016, rand(0.019, rise=0.007, rise_heel=0.034)), (MAIN2, 0.0016, eyestay(0.019)),
                (TRIM, 0.0018, collar(0.034)), (TRIM, 0.0016, hexagon(0.215, 0.118, 0.025))],
        sole_panels=[(SOLE2, lambda a, M: np.minimum(0.40 - a.u - 0.22 * (1 - a.fh), a.fh - 0.25))],
        collar_mat=TRIM, marks=["tongue", ("hex", 0.215, 0.118, 0.020)],
        ways={"Chalk": dict(Main=W, Main2=K, Trim=K, Sole=W, Sole2=K, Outsole=K, Lace=W, Tongue=K, Lining=K, Mark=W),
              "Blood": dict(Main=W, Main2="#A3161D", Trim=K, Sole=W, Sole2="#A3161D", Outsole="#A3161D", Lace=K, Tongue=K, Lining=K, Mark=W),
              "Royal": dict(Main=W, Main2="#23429B", Trim="#23429B", Sole=W, Sole2="#23429B", Outsole="#23429B", Lace=W, Tongue="#23429B", Lining="#1B2B5E", Mark=W),
              "White": dict(Main=W, Main2=W, Trim="#E6E5E0", Sole=W, Sole2=W, Outsole="#DAD8D0", Lace=W, Tongue=W, Lining="#D9D8D4", Mark=G),
              "Black": dict(Main=K, Main2=K, Trim="#1E1F23", Sole=K, Sole2=K, Outsole="#101012", Lace=K, Tongue=K, Lining="#1B1B1E", Mark=G),
              "Taxi": dict(Main=K, Main2="#E2B21C", Trim=K, Sole=W, Sole2="#E2B21C", Outsole=K, Lace="#E2B21C", Tongue=K, Lining=K, Mark="#E2B21C")}),
    # A high top held by a wide strap over the ankle with the 6 on it; the upper is cut in two colours on a slant.
    "strap_hi": dict(
        label="Six Lockdown High", cut="high", back=0.158, side=0.160, front=0.166, tongue=0.028,
        sole="cup", sole_heel=0.036, sole_ball=0.029, flange=0.0045, collar_pad=0.008, laces=8, toe_round=2.9, collar_mat=MAIN2,
        panels=[(MAIN2, 0.0014, above(0.070, 0.42, to=0.62)), (MAIN2, 0.0014, toe_cap(0.80, 0.25)), (MAIN2, 0.0016, eyestay(0.018)),
                (TRIM, 0.0014, rand(0.013))],
        strap=dict(g=0.134, w=0.036),
        marks=["tongue", "strap"],
        ways={"Chalk": dict(Main=W, Main2=K, Trim=W, Sole=W, Sole2=W, Outsole=K, Lace=W, Tongue=K, Lining=K, Mark=W, Strap=K),
              "Ember": dict(Main=K, Main2="#C8451A", Trim=K, Sole=W, Sole2=W, Outsole="#C8451A", Lace=K, Tongue=K, Lining=K, Mark=W, Strap=K),
              "Pine": dict(Main="#E9E6DC", Main2="#1F4D3A", Trim="#E9E6DC", Sole="#E9E6DC", Sole2=W, Outsole="#B07B45", Lace="#E9E6DC", Tongue="#1F4D3A", Lining="#173B2C", Mark="#E9E6DC", Strap="#1F4D3A"),
              "White": dict(Main=W, Main2=W, Trim="#E6E5E0", Sole=W, Sole2=W, Outsole="#DAD8D0", Lace=W, Tongue=W, Lining="#D9D8D4", Mark=G, Strap=W),
              "Black": dict(Main=K, Main2=K, Trim="#1E1F23", Sole=K, Sole2=K, Outsole="#101012", Lace=K, Tongue=K, Lining="#1B1B1E", Mark=G, Strap=K)}),
    # A low top on a thick stepped sole with a coloured wedge, and a broad band over the middle of the foot.
    "wedge_lo": dict(
        label="Six Wedge Low", cut="low", back=0.106, side=0.088, front=0.104,
        sole="chunk", sole_heel=0.042, sole_ball=0.032, flange=0.006, toe_box=0.036, collar_pad=0.009,
        panels=[(MAIN2, 0.0016, band(0.40, 0.555, 0.35)), (TRIM, 0.0014, toe_cap(0.83)), (MAIN2, 0.0016, eyestay(0.018)),
                (TRIM, 0.0016, heel_cap(0.16, 0.5)), (TRIM, 0.0014, collar(0.015))],
        collar_mat=TRIM, sole_panels=[(SOLE2, lambda a, M: np.minimum(0.50 - a.u - 0.30 * (1 - a.fh), a.fh - 0.25))],
        marks=["tongue", ("six", 0.27, 0.066, 0.017)],
        ways={"Chalk": dict(Main=W, Main2=K, Trim=W, Sole=W, Sole2=K, Outsole=K, Lace=W, Tongue=W, Lining=K, Mark=K),
              "Heat": dict(Main=W, Main2="#A3161D", Trim=K, Sole=W, Sole2="#A3161D", Outsole=K, Lace=W, Tongue=K, Lining=K, Mark=K),
              "Grape": dict(Main=K, Main2="#5B2A82", Trim=K, Sole=W, Sole2="#5B2A82", Outsole=K, Lace=W, Tongue=K, Lining=K, Mark=W),
              "White": dict(Main=W, Main2=W, Trim="#E6E5E0", Sole=W, Sole2=W, Outsole="#DAD8D0", Lace=W, Tongue=W, Lining="#D9D8D4", Mark=G),
              "Black": dict(Main=K, Main2=K, Trim="#1E1F23", Sole=K, Sole2=K, Outsole="#101012", Lace=K, Tongue=K, Lining="#1B1B1E", Mark=G)}),
}


def materials(D, way=None):
    col = dict(next(iter(D["ways"].values())))
    if way:
        col.update(D["ways"][way])
    col.setdefault("Strap", col["Trim"])
    leather = lambda n, r=0.5: {"name": n, "doubleSided": True, "normalTexture": "leather_normal.jpg",
                                "pbrMetallicRoughness": {"baseColorFactor": lin(rgb(col[n])), "metallicFactor": 0, "roughnessFactor": r}}
    flat = lambda n, r: {"name": n, "doubleSided": True, "pbrMetallicRoughness": {"baseColorFactor": lin(rgb(col[n])), "metallicFactor": 0, "roughnessFactor": r}}
    knit = lambda n, weave="knit": {"name": n, "doubleSided": True, "normalTexture": f"{weave}_normal.jpg",
                                    "pbrMetallicRoughness": {"baseColorFactor": lin(rgb(col[n])), "metallicFactor": 0, "roughnessFactor": 0.95}}
    mats = [flat("Sole", 0.62), flat("Outsole", 0.85), leather("Main"), leather("Main2"), leather("Trim"), knit("Lining"), knit("Lace", "twill"),
            {"name": "Mark", "doubleSided": True, "alphaMode": "MASK", "alphaCutoff": 0.5,
             "pbrMetallicRoughness": {"baseColorFactor": lin(rgb(col["Mark"])), "baseColorTexture": "six_mark.png", "metallicFactor": 0, "roughnessFactor": 0.6}},
            leather("Tongue", 0.6), flat("Sole2", 0.62), leather("Strap")]
    return mats


STRAP = 10


def mark(path):
    """The line's own mark: the 6 of the game's lettering in a hexagon. White, to be dyed by the material."""
    from PIL import Image, ImageDraw, ImageFont
    font = ImageFont.truetype(os.path.join(os.path.dirname(path), "..", "..", "Fonts", "Oswald-Bold.ttf"), 300)
    im = Image.new("RGBA", (1024, 512), (255, 255, 255, 0))
    d = ImageDraw.Draw(im)
    # left half: the 6 alone. right half: the 6 in a hexagon ring
    for cx, ring in ((256, False), (768, True)):
        if ring:
            pts = [(cx + 236 * np.cos(np.radians(a)), 256 + 236 * np.sin(np.radians(a))) for a in range(0, 360, 60)]
            d.polygon(pts, outline=(255, 255, 255, 255), width=26)
        f = font if not ring else font.font_variant(size=250)
        box = d.textbbox((0, 0), "6", font=f)
        d.text((cx - (box[2] + box[0]) / 2, 256 - (box[3] + box[1]) / 2), "6", font=f, fill=(255, 255, 255, 255))
    im.save(path)


# ------------------------------------------------------------------------------------------------ one shoe
class Last:
    """The left foot of a body, measured: where the shoe goes and how big it is."""

    def __init__(self, F):
        b = F.body
        leg = (b.share("upperleg", "lowerleg", "foot", "toe") > 0.5) & (b.v[:, 0] > 0)
        v = b.v[leg]
        foot = v[v[:, 1] < b.at["foot.L"][1]]
        z0, z1 = foot[:, 2].min(), foot[:, 2].max()
        self.kf = (z1 - z0) / 0.268
        ank = v[(np.abs(v[:, 1] - b.at["foot.L"][1]) < 0.012) & (v[:, 2] < z0 + 0.09 * self.kf)]
        low = foot[foot[:, 1] < foot[:, 1].min() + 0.03]
        ball = low[low[:, 2] > z0 + 0.6 * (z1 - z0)]
        # the line of the shoe: under the ankle behind, a little inside the middle of the toes ahead, straight ahead
        self.cx = 0.5 * (ank[:, 0].min() + ank[:, 0].max()) * 0.6 + 0.5 * (ball[:, 0].min() + ball[:, 0].max()) * 0.4
        self.z0 = z0 - 0.013 * self.kf
        self.L = (z1 - z0) + 0.036 * self.kf
        self.ball = b.at["toe2-1.L"][2] - self.z0
        self.pts = np.stack([v[:, 2] - self.z0, v[:, 0] - self.cx, v[:, 1] + DROP], 1)       # along, out, up
        self.legv = leg
        to = np.cumsum(leg) - 1
        self.tris = to[b.f[leg[b.f].all(1)]]

    def cut(self, g, s0=-1.0, s1=9.0):
        """The leg cut through at a height: its least and most along, and its least and most across."""
        out = []
        for a, b in ((0, 1), (1, 2), (2, 0)):
            pa, pb = self.pts[self.tris[:, a]], self.pts[self.tris[:, b]]
            x = (pa[:, 2] - g) * (pb[:, 2] - g) < 0
            t = (g - pa[x, 2]) / (pb[x, 2] - pa[x, 2])
            out.append(pa[x] + (pb[x] - pa[x]) * t[:, None])
        p = np.concatenate(out)
        p = p[(p[:, 0] > s0) & (p[:, 0] < s1)]
        return p[:, 0].min(), p[:, 0].max(), p[:, 1].min(), p[:, 1].max()

    def world(self, p, side=1):
        p = np.atleast_2d(p)
        return np.stack([side * (self.cx + p[:, 1]), p[:, 2] - DROP, self.z0 + p[:, 0]], 1)


def shoe(F, D, way=None):
    D = dict(BASE, **D)
    M = Last(F)
    kf, L = M.kf, M.L
    high = D["cut"] == "high"
    Hb, Hs, Hf = D["back"] * kf, D["side"] * kf, D["front"] * kf
    # ---- the outline of the upper where it meets the sole, each side from the heel's middle to the toe's middle
    uu = np.linspace(0, 1, 1601)
    heel = np.sqrt(np.clip(1 - np.clip((0.135 - uu) / 0.135, 0, 1) ** 2.0, 0, 1))
    tf = D["toe_from"]
    toe = np.clip(1 - np.clip((uu - tf) / (1 - tf), 0, 1) ** D["toe_round"], 0, 1) ** 0.5
    shift = -0.0035 * kf * smoothstep(0.62, 1.0, uu)                     # the toe's middle sits a little toward the big toe
    half = {}
    for sg, waist, ball in ((1, D["waist_o"], D["ball_o"]), (-1, D["waist_i"], D["ball_i"])):
        pk = 0.66 if sg > 0 else 0.70
        w = Pchip([0, 0.14, 0.40, pk, 0.84, 1.0], np.array([D["heel_w"] * 0.96, D["heel_w"], waist, ball, ball * 0.93, ball * 0.80]) * kf)(uu)
        half[sg] = w * heel * toe
    n, J = 46, 13
    side_t, side_s, side_r = {}, {}, {}
    for sg in (1, -1):
        s_, r_ = uu * L, shift + sg * half[sg]
        d = np.concatenate([[0], np.cumsum(np.hypot(np.diff(s_), np.diff(r_)))])
        side_t[sg], side_s[sg], side_r[sg] = d / d[-1], s_, r_
    at_s = lambda sg, t: float(np.interp(t, side_t[sg], side_s[sg]))
    at_r = lambda sg, t: float(np.interp(t, side_t[sg], side_r[sg]))
    t_of = lambda sg, s: float(np.interp(s, side_s[sg], side_t[sg]))
    # ---- the sole's heights
    spring = lambda u: D["spring"] * kf * smoothstep(0.66, 1.0, u) ** 1.6 + 0.004 * kf * smoothstep(0.10, 0.0, u)
    thick = lambda u: (D["sole_heel"] + (D["sole_ball"] - D["sole_heel"]) * smoothstep(0.22, 0.72, u)) * kf
    feather = lambda u: spring(u) + thick(u)
    # ---- the opening, around the leg where it comes out
    s_back = M.cut(Hb, s1=0.12 * kf)[0] - 0.004 * kf
    s_front = M.cut(Hf, s1=0.20 * kf)[1] + 0.005 * kf
    sc, la = (s_back + s_front) / 2, (s_front - s_back) / 2
    _, _, r0, r1 = M.cut(Hs, s0=s_back, s1=s_front)
    lw, rc = (r1 - r0) / 2 + 0.005 * kf, (r0 + r1) / 2
    lw = min(lw, D["heel_w"] * kf - abs(rc) * 0.5 + 0.004 * kf)
    s_v, s_re = D["vamp"] * L, 0.86 * L
    g_v, g_t = feather(D["vamp"]) + D["vamp_h"] * kf, feather(0.86) + D["toe_box"] * kf
    gtop = Pchip([sc, s_front, s_v, s_re], [Hs, Hf, g_v, g_t])
    slot = D["slot"] * kf
    M.s_front, M.s_v, M.sc, M.rc, M.s_back, M.Hf, M.Hs, M.Hb = s_front, s_v, sc, rc, s_back, Hf, Hs, Hb

    def top_half(st):
        e = lw * np.sqrt(max(1 - ((st - sc) / la) ** 2, 0)) if st < s_front else 0.0
        sl = slot * (1 - smoothstep(s_v - 0.016 * kf, s_v + 0.004 * kf, st)) if st > sc else 0.0
        return max(e, sl)

    def top_mid(st):
        return rc * (1 - smoothstep(sc, s_v, st)) + float(np.interp(st / L, uu, shift)) * smoothstep(sc, s_v, st)

    ref = {sg: abs(float(np.interp(sc, side_s[sg], side_r[sg]))) for sg in (1, -1)}

    def where(sg, t, c):
        """A point of the upper: t along the side's outline (0 heel .. 1 toe), c from the sole's edge (0) to the top (1)."""
        sf, rf = at_s(sg, t), at_r(sg, t)
        uf = sf / L
        gf = feather(uf) + 0.0005
        if sf < sc:
            phi = np.arctan2(rf / ref[sg], (sf - sc) / sc)
            st, rt = sc + la * np.cos(phi), rc + lw * np.sin(phi)
            gt = Hs + (Hb - Hs) * max(0.0, -np.cos(phi)) ** 1.5
        else:
            st = min(sf, s_re)
            rt = top_mid(st) + sg * top_half(st)
            gt = float(gtop(st))
        d = smoothstep(s_front - 0.02 * kf, s_v + 0.01 * kf, sf)                 # 0: a wall up to the collar, 1: a dome over the toes
        ang = c * np.pi / 2
        hf = d * (1 - np.cos(ang) ** 0.85) + (1 - d) * c ** 1.9
        vf = d * np.sin(ang) ** 0.9 + (1 - d) * (0.25 * c + 0.75 * np.sin(ang) ** 1.1)
        bulge = (1 - d) * 0.0035 * kf * np.sin(np.pi * min(c * 1.6, 1.0))        # the heel counter and the padding stand out a little
        nrm = np.array([sf - sc, rf]) if sf < sc else np.array([0.0, sg])
        nrm = nrm / max(np.linalg.norm(nrm), 1e-9)
        s_ = sf + (st - sf) * hf + nrm[0] * bulge
        r_ = rf + (rt - rf) * hf + nrm[1] * bulge
        g_ = gf + (gt - gf) * vf
        ln = np.hypot(np.hypot(st - sf, rt - rf), gt - gf)
        return np.array([s_, r_, g_]), dict(s=s_, u=s_ / L, c=c, g=g_, r=r_, side=float(sg), dt=(1 - c) * ln, db=c * ln, uf=uf)

    ts = np.linspace(0, 1, n)
    up = None
    for sg in (1, -1):
        g = sheet(n, J + 1, lambda i, j, sg=sg: where(sg, ts[i], j / J), mat=MAIN)
        if sg < 0:
            g.flip()
        up = g if up is None else up.join(g)
    weld(up)
    outward(up, np.array([L / 2, 0, 0.05]))
    # ---- panels sewn on top
    panels = D["panels"]
    for mat, lift, fn in panels:
        up.divide(fn(A(up.a), M), mat)
        up.divide(fn(A(up.a), M) + EPS, mat, only=[])
    nrm = up.normals()
    rise = np.zeros(len(up.v))
    for mat, lift, fn in panels:
        rise += lift * kf * (fn(A(up.a), M) > -EPS * 0.5)
    up.v = up.v + nrm * rise[:, None]
    box_uv(up, 0.07)
    shoe = up
    shoe.a = {}

    def add(part, mat=None):
        part.a = {}
        if mat is not None:
            part.mat[:] = mat
        if part.uv is None:
            box_uv(part, 0.07)
        shoe.join(part)

    # ---- the sole unit: rows of its outline from the ground up
    loop = [(1, i) for i in range(n)] + [(-1, i) for i in range(n - 2, 0, -1)]
    P2 = np.array([[at_s(sg, ts[i]), at_r(sg, ts[i])] for sg, i in loop])
    N = len(loop)
    tang = np.roll(P2, -1, 0) - np.roll(P2, 1, 0)
    out = np.stack([tang[:, 1], -tang[:, 0]], 1)
    out /= np.linalg.norm(out, axis=1)[:, None]
    if (out * (P2 - P2.mean(0))).sum() < 0:
        out = -out
    U = P2[:, 0] / L
    fl = D["flange"] * kf
    if D["sole"] == "cup":        # a cupsole: a flat wall with a groove below the top, on a thin outsole
        rows = [(0.0, -0.005, OUTSOLE), (0.0, -0.001, OUTSOLE), (0.10, 0.0005, OUTSOLE), (0.17, 0.0005, OUTSOLE), (0.19, -0.001, SOLE), (0.24, 0.0, SOLE),
                (0.66, 0.0, SOLE), (0.70, -0.0015, SOLE), (0.75, -0.0015, SOLE), (0.79, 0.0, SOLE), (0.97, 0.0, SOLE), (1.02, -0.0025, SOLE), (1.03, -0.006, SOLE)]
    else:                         # a thick stepped sole: a flared outsole, a midsole that leans out, a rim under the upper
        rows = [(0.0, -0.004, OUTSOLE), (0.0, 0.0015, OUTSOLE), (0.13, 0.003, OUTSOLE), (0.19, 0.003, OUTSOLE), (0.21, 0.0005, SOLE), (0.27, 0.001, SOLE),
                (0.60, -0.0005, SOLE), (0.80, -0.002, SOLE), (0.84, -0.0035, SOLE), (0.98, -0.004, SOLE), (1.03, -0.006, SOLE), (1.04, -0.009, SOLE)]
    pts, known, f, mat = [], [], [], []
    for frac, off, _ in rows:
        for j in range(N):
            q = P2[j] + out[j] * (fl + off * kf)
            pts.append([q[0], q[1], spring(U[j]) + frac * thick(U[j])])
            known.append((U[j], frac, loop[j][0]))
    for l in range(len(rows) - 1):
        for j in range(N):
            a_, c_, d_, e_ = l * N + j, l * N + (j + 1) % N, (l + 1) * N + j, (l + 1) * N + (j + 1) % N
            f += [[a_, c_, e_], [a_, e_, d_]]; mat += [rows[l + 1][2]] * 2
    inner = lambda i: (N - i) % N
    for i in range(n - 1):        # the tread
        a_, c_, d_, e_ = i, i + 1, inner(i), inner(i + 1)
        f += [[a_, e_, c_], [a_, d_, e_]]; mat += [OUTSOLE, OUTSOLE]
    sole = Mesh(np.array(pts), f, np.zeros((len(pts), 1), np.float32), mat=mat)
    kn = np.array(known)
    sole.a = dict(u=kn[:, 0], fh=kn[:, 1], side=kn[:, 2])
    weld(sole)
    outward(sole, np.array([L / 2, 0, 0.02]))
    for m_, fn in D["sole_panels"]:
        sole.divide(fn(A(sole.a), M), m_, only=[SOLE])
    sole.hard_faces = True
    box_uv(sole, 0.07)
    add(sole)

    # ---- the padded collar around the opening, thin along the laces, and the lining you look down on
    ring, rad, inside = [], [], []
    for sg, order in ((1, range(n)), (-1, range(n - 1, -1, -1))):
        for i in order:
            p, a = where(sg, ts[i], 1.0)
            sf = at_s(sg, ts[i])
            if sf > s_v - 0.012 * kf or (ring and np.linalg.norm(p - ring[-1]) < 0.002):
                continue
            pad = D["collar_pad"] * kf * (1 - 0.72 * smoothstep(s_front - 0.03 * kf, s_front + 0.004 * kf, p[0]))
            ring.append(p); rad.append(pad)
            inside.append(p)
    cen = np.array([sc, rc, 0])
    ring = np.array(ring)
    pads = np.array(rad)
    lift_ = np.stack([np.zeros(len(ring)), np.zeros(len(ring)), pads * 0.45], 1)
    add(tube(ring + lift_, pads, 8, closed=True, flat=1.15), D["collar_mat"])
    deep = ring.copy(); deep[:, 2] -= 0.022 * kf
    deep[:, :2] = cen[:2] + (deep[:, :2] - cen[:2]) * 0.93
    k_ = len(ring)
    lin_pts = np.concatenate([ring, deep, [[sc, rc, deep[:, 2].min() - 0.004]]])
    lf = []
    for j in range(k_):
        a_, b_ = j, (j + 1) % k_
        lf += [[a_, b_, k_ + b_], [a_, k_ + b_, k_ + a_], [k_ + a_, k_ + b_, 2 * k_]]
    add(Mesh(lin_pts, lf, np.zeros((len(lin_pts), 1), np.float32)), LINING)

    # ---- the tongue, up the front of the leg, and the laces crossed over it
    path = [np.array([x, top_mid(x), float(gtop(x)) - 0.0015 * kf]) for x in np.linspace(s_v + 0.006 * kf, s_front, 8)]
    ext = D["tongue"] * kf
    front_up = M.cut(Hf + ext, s1=0.2 * kf)[1]
    tip = np.array([max(front_up + 0.012 * kf, s_front - ext * 0.75), rc, Hf + ext])
    path += [path[-1] + (tip - path[-1]) * 0.5 + np.array([0.004 * kf, 0, 0]), tip]
    path = np.array(path)
    wide = np.concatenate([np.linspace(0.021, 0.031, len(path) - 1), [0.029]]) * kf
    tongue = tube(path, wide, 12, up=(0.7, 0, 0.7), flat=0.22)
    add(tongue, TONGUE)
    rows_x = np.linspace(s_v - 0.010 * kf, s_front - 0.007 * kf, D["laces"])
    eye = lambda x, sg: np.array([x, top_mid(x) + sg * (top_half(x) + 0.0105 * kf), float(gtop(x)) - 0.0012 * kf])
    over = lambda x, q: np.array([x, top_mid(x) + q * top_half(x), float(gtop(x)) + 0.0050 * kf])
    for x in rows_x:            # straight bars from eyelet to eyelet: they read as laces from any distance
        add(tube([eye(x, -1), over(x, -0.9), over(x, 0), over(x, 0.9), eye(x, 1)], 0.0036 * kf, 6, up=(1, 0, 0), flat=0.4), LACE)

    # ---- a pull tab at the heel
    if D["tab"]:
        p, _ = where(1, 0.0, 1.0)
        base = p + np.array([-0.004 * kf, 0, -0.012 * kf])
        loop_ = [base + np.array([-0.001, 0, 0]), base + np.array([-0.0045, 0, 0.012]) * kf, base + np.array([-0.004, 0, 0.026]) * kf,
                 base + np.array([0.002, 0, 0.030]) * kf, base + np.array([0.005, 0, 0.018]) * kf, base + np.array([0.005, 0, 0.004]) * kf]
        add(tube(loop_, 0.0055 * kf, 6, up=(0, 1, 0), flat=0.14), TRIM)

    # ---- the 6
    def decal(corners, half_u):
        """A flat picture of the mark. corners: grid of points (rows up, columns along). half_u: 0 the bare 6, 1 in its hexagon."""
        nu, nv = corners.shape[:2]
        pts = corners.reshape(-1, 3)
        f = []
        for i in range(nu - 1):
            for j in range(nv - 1):
                a_, b_, c_, d_ = i * nv + j, (i + 1) * nv + j, (i + 1) * nv + j + 1, i * nv + j + 1
                f += [[a_, b_, c_], [a_, c_, d_]]
        m = Mesh(pts, f, np.zeros((len(pts), 1), np.float32), mat=np.full(len(f), MARK))
        uv = np.array([[half_u * 0.5 + 0.5 * i / (nu - 1), j / (nv - 1)] for i in range(nu) for j in range(nv)])
        m.uv = uv[m.f]
        m.a = {}
        shoe.join(m)

    def on_side(sg, s0, g0, size, half_u):
        """The mark on the side of the upper at s0 of the length and g0 above the floor, `size` high."""
        size = size * kf
        t0 = t_of(sg, s0 * L)
        cs = np.linspace(0, 1, 41)
        gs = np.array([where(sg, t0, c)[0][2] for c in cs])
        c_lo, c_hi = np.clip(np.interp([g0 * kf - size / 2, g0 * kf + size / 2], gs, cs), 0.02, 0.98)
        t_a, t_b = t_of(sg, s0 * L + size / 2), t_of(sg, s0 * L - size / 2)          # read from outside: the heel is to the right
        grid_ = np.zeros((7, 7, 3))
        for i, t in enumerate(np.linspace(t_a, t_b, 7)):
            for j, c in enumerate(np.linspace(c_lo, c_hi, 7)):
                p = where(sg, t, c)[0]
                e = 1e-3
                du = where(sg, t + e, c)[0] - where(sg, t - e, c)[0]
                dv = where(sg, t, min(c + e, 1))[0] - where(sg, t, max(c - e, 0))[0]
                nn = np.cross(du, dv); nn /= np.linalg.norm(nn)
                if nn[1] * sg < 0:
                    nn = -nn
                grid_[i, j] = p + nn * 0.0026 * kf
        decal(grid_, half_u)

    for mk in D["marks"]:
        if mk == "tongue":
            a_, b_ = path[-2], path[-1]
            along = (b_ - a_) / np.linalg.norm(b_ - a_)
            face = np.array([along[2], 0, -along[0]])
            if face[0] < 0:
                face = -face
            c0 = a_ + (b_ - a_) * 0.45 + face * (0.030 * 0.22 + 0.0008) * kf
            h_ = 0.016 * kf
            grid_ = np.array([[c0 + np.array([0, 1.0, 0]) * (h_ * (2 * i - 1)) + along * (h_ * (2 * j - 1)) for j in range(2)] for i in range(2)])
            decal(grid_, 1)
        elif mk == "strap":
            pass                    # put on with the strap, below
        else:
            kind, s0, g0, size = mk
            on_side(1, s0, g0, size * 2, 1 if kind == "hex" else 0)

    # ---- a strap over the ankle
    if D["strap"]:
        g0, w_ = D["strap"]["g"] * kf, D["strap"]["w"] * kf
        rows_ = []
        for sg, order in ((1, np.linspace(0.0, 1, 40)), (-1, np.linspace(1, 0.0, 40)[:-1])):
            for q in order:
                # around the upper at that height: from the heel's middle to the front of the ankle, then over the tongue
                t0 = q * t_of(sg, s_front + 0.02 * kf)
                cs = np.linspace(0.2, 1, 33)
                pp = np.array([where(sg, t0, c)[0] for c in cs])
                lo_, hi_ = [], []
                for gg, store in ((g0 - w_ / 2, lo_), (g0 + w_ / 2, hi_)):
                    if gg <= pp[-1, 2]:
                        k0 = int(np.searchsorted(pp[:, 2], gg)); k0 = min(max(k0, 1), len(pp) - 1)
                        fr = (gg - pp[k0 - 1, 2]) / max(pp[k0, 2] - pp[k0 - 1, 2], 1e-9)
                        store.append(pp[k0 - 1] + (pp[k0] - pp[k0 - 1]) * fr)
                    else:       # above the edge here (over the laces): straight across at the edge's distance
                        store.append(np.array([pp[-1, 0], pp[-1, 1], gg]))
                rows_.append((lo_[0], hi_[0], sg))
        # push the part over the laces out to clear the tongue, then lift all of it off the upper
        lo_ = np.array([r[0] for r in rows_]); hi_ = np.array([r[1] for r in rows_])
        mid_ = np.array([sc, rc])
        for arr in (lo_, hi_):
            d2 = arr[:, :2] - mid_
            dist = np.linalg.norm(d2, axis=1)
            fwd_ = smoothstep(s_front - 0.03 * kf, s_front + 0.01 * kf, arr[:, 0])
            need = (la + 0.020 * kf) * fwd_
            dist2 = np.maximum(dist, need) + 0.0032 * kf
            arr[:, :2] = mid_ + d2 / np.maximum(dist, 1e-9)[:, None] * dist2[:, None]
        nq = len(lo_)
        inner_ = []
        for arr in (lo_, hi_):      # its thickness: each edge turns in to the upper
            q_ = arr.copy()
            d2 = q_[:, :2] - mid_
            q_[:, :2] = mid_ + d2 * (1 - 0.0034 * kf / np.maximum(np.linalg.norm(d2, axis=1), 1e-9))[:, None]
            inner_.append(q_)
        pts = np.concatenate([lo_, hi_, inner_[0], inner_[1]])
        f = []
        for j in range(nq):
            k2 = (j + 1) % nq
            f += [[j, k2, nq + k2], [j, nq + k2, nq + j], [2 * nq + j, k2, j], [2 * nq + j, 2 * nq + k2, k2], [nq + j, nq + k2, 3 * nq + k2], [nq + j, 3 * nq + k2, 3 * nq + j]]
        st = Mesh(pts, f, np.zeros((len(pts), 1), np.float32), mat=np.full(len(f), STRAP))
        box_uv(st, 0.07)
        outward(st, np.array([sc, rc, g0]))
        add(st)
        if "strap" in D["marks"]:
            j0 = int(0.42 * 40)
            h_ = w_ * 0.36
            c0 = (lo_[j0] + hi_[j0]) / 2
            al = lo_[j0 - 3] - lo_[j0 + 3]; al /= np.linalg.norm(al)
            upv = hi_[j0] - lo_[j0]; upv /= np.linalg.norm(upv)
            nn = np.cross(upv, al); nn = nn if nn[1] > 0 else -nn
            grid_ = np.array([[c0 + nn * 0.0015 + al * (h_ * (2 * i - 1)) + upv * (h_ * (2 * j - 1)) for j in range(2)] for i in range(2)])
            decal(grid_, 1)

    # ---- which skin it covers: what is lower than its edge there (the front is under the tongue)
    p = M.pts
    phi = np.arctan2((p[:, 1] - rc) / lw, (p[:, 0] - sc) / la)
    edge = np.where(p[:, 0] < sc, Hs + (Hb - Hs) * np.maximum(0, -np.cos(phi)) ** 1.5, gtop(np.clip(p[:, 0], sc, s_re)))
    edge = np.where(p[:, 0] > s_front, Hf, edge)
    cover = np.full(len(F.body.v), -1.0)
    cover[M.legv] = edge - 0.009 * kf - p[:, 2]
    return M, shoe, cover


def pair(F, D, way=None):
    """Both shoes on the body's bones. Gives the mesh, its materials and how deep each point of the skin is under it."""
    M, left, cover = shoe(F, D, way)
    b = F.body
    whole = None
    for side in (1, -1):
        m = left.copy()
        ball = smoothstep(M.ball - 0.022 * M.kf, M.ball + 0.018 * M.kf, m.v[:, 0])
        m.v = M.world(m.v, side)
        if side < 0:
            m.flip()
            mk = m.mat == MARK              # a mirrored 6 isn't a 6
            m.uv[mk, :, 0] = np.where(m.uv[mk, :, 0] >= 0.5, 1.5, 0.5) - m.uv[mk, :, 0]
        w = b.weights_at(m.v, F.tree)
        s = ".L" if side > 0 else ".R"
        feet = [i for i, name in enumerate(b.bones) if name.endswith(s) and (name.startswith("toe") or name == "foot" + s)]
        total = w[:, feet].sum(1)
        w[:, feet] = 0
        w[:, b.bones.index("foot" + s)] = total * (1 - ball)
        w[:, b.bones.index("toe2-1" + s)] = total * ball
        m.w = w
        whole = m if whole is None else whole.join(m)
    both = np.maximum(cover, cover[mirror(b)])
    return whole, materials(dict(BASE, **D), way), both


def mirror(b):
    """For each point of the body, the one across it."""
    if getattr(b, "_mirror", None) is None:
        from scipy.spatial import cKDTree
        b._mirror = cKDTree(b.v).query(b.v * [-1, 1, 1])[1]
    return b._mirror


def main():
    import shutil
    from build_clothes import Fit
    folder, dest = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
    wanted = sys.argv[3:] or [f"{d}:{w}" for d in DESIGNS for w in DESIGNS[d]["ways"]]
    os.makedirs(dest, exist_ok=True)
    mark(os.path.join(folder, "Clothes", "six_mark.png"))
    for tex in ("leather_normal.jpg", "knit_normal.jpg", "twill_normal.jpg", "six_mark.png"):
        shutil.copy(os.path.join(folder, "Clothes", tex), dest)
    for sex in ("man", "woman"):
        F = Fit(sex)
        for word in wanted:
            d, _, way = word.partition(":")
            m, mats, cover = pair(F, DESIGNS[d], way or None)
            name = f"{d}_{way}_{sex}" if way else f"{d}_{sex}"
            tris = write(f"{dest}/{name}.gltf", F.body, m, mats, name)
            np.save(f"{dest}/{name}.cover.npy", np.concatenate([F.body.v, cover[:, None]], 1))
            print(name, tris, "triangles", flush=True)


if __name__ == "__main__":
    main()
