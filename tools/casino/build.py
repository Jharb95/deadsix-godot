"""Makes the models of the Lucky Six motel: python3 build.py <folder of pictures from README.md> <pictures drawn by prints.js>

Everything goes to unity/Assets/Resources/Hub. Where the tables' cloths, the wheel's bowl and the seats are is also in
unity/Assets/Scripts/Casino (RouletteBall.profile, the Table classes): change both.
"""
import math, os, sys
import numpy as np
from PIL import Image
from shapes import Model, TAU, norm

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '../../unity/Assets/Resources/Hub')
PICS, PRINTS = sys.argv[1:3]
ONLY = sys.argv[3].split(',') if len(sys.argv) > 3 else None

# ------------------------------------------------------------------------------------------------ materials
S = lambda n: {'albedo': f'hub_{n}_albedo.jpg', 'normal': f'hub_{n}_normal.jpg', 'orm': f'hub_{n}_orm.jpg', 'rough': 1., 'metal': 1.}
def P(n, rough, **k): return {'albedo': f'hub_{n}.jpg', 'rough': rough, **k}
def C(r, g, b, rough=.6, metal=0., **k): return {'color': (r, g, b), 'rough': rough, 'metal': metal, **k}

LOOKS = {
    'planks': S('planks'), 'planks_dark': {**S('planks'), 'color': (.42, .33, .27)}, 'floor': S('floor'), 'ceiling': {**S('floor'), 'color': (.42, .33, .27)},
    'walnut': S('walnut'), 'walnut_red': {**S('walnut'), 'color': (1., .62, .50)}, 'sand': S('sand'), 'plaster': S('plaster'), 'plaster_dark': {**S('plaster'), 'color': (.55, .50, .47)},
    'leather': S('leather'), 'leather_black': {**S('leather'), 'color': (.20, .20, .22)}, 'leather_red': {**S('leather'), 'color': (1., .32, .30)}, 'velvet': S('velvet'),
    # the roulette wheel: black metal with a mirror finish and gold, after the picture Muzz chose
    'black_metal': {'color': (.085, .085, .092), 'metal': 1., 'rough': .16}, 'gold': {'color': (1., .77, .34), 'metal': 1., 'rough': .2},
    'brass': {'color': (.80, .56, .25), 'metal': 1., 'rough': .28}, 'steel': {'color': (.56, .57, .58), 'metal': 1., 'rough': .32}, 'black': C(.022, .022, .024, .45), 'mirror': {'color': (.62, .60, .56), 'metal': 1., 'rough': .06},
    'white': C(.80, .78, .72, .5), 'rubber': C(.03, .03, .03, .85), 'iron': C(.05, .05, .055, .5, .6), 'enamel': C(.035, .12, .075, .25), 'cream': C(.72, .66, .52, .35), 'cactus': C(.09, .19, .08, .8), 'mesa': C(.115, .065, .06, 1.),
    'cloth_roulette': P('roulette', .95), 'cloth_blackjack': P('blackjack', .95), 'cloth_poker': P('poker', .95), 'numbers': P('wheel', .32), 'rug': P('rug', .97), 'labels': P('labels', .55),
    'screens': P('screens', .4, glow=(1., 1., 1.)),
    'amber': C(.22, .075, .015, .08), 'green_glass': C(.02, .10, .035, .08), 'clear_glass': C(.42, .47, .47, .06), 'dark_glass': C(.02, .012, .01, .08), 'blue_glass': C(.03, .12, .24, .08),
    # lit tubes: HubBuilder gives these the project's own glowing materials
    'glow_pink': C(1, .16, .42, .5, glow=(1, .16, .42)), 'glow_red': C(1, .10, .06, .5, glow=(1, .10, .06)), 'glow_blue': C(.10, .55, 1, .5, glow=(.10, .55, 1)), 'glow_warm': C(1, .66, .32, .5, glow=(1, .66, .32)), 'glow_green': C(.15, 1, .40, .5, glow=(.15, 1, .40)),
    # the cash machine: powder-coated steel, the dark face around its screen, its plinth, the three colored keys, and two small lights (not called glow_, so a scene built before shows them the same)
    'atm_body': C(.67, .67, .62, .42, .1), 'atm_face': C(.010, .025, .11, .35), 'atm_base': C(.03, .047, .09, .5), 'lit_white': C(.8, .85, 1, .5, glow=(.8, .85, 1.)), 'lit_green': C(.15, 1, .40, .5, glow=(.15, 1, .40)),
    'key_red': C(.52, .022, .013, .4), 'key_yellow': C(.76, .48, .014, .4), 'key_green': C(.02, .28, .07, .4),
}


def pictures():
    os.makedirs(OUT, exist_ok=True)
    def small(im, size): return im.convert('RGB').resize((size, size), Image.LANCZOS)
    def save(im, name, q=88): im.save(os.path.join(OUT, name), quality=q, subsampling=0 if q > 88 else 2)
    for name, folder, stem, size, metal, warm in [
            ('planks', 'brown_planks_04_2k_jpg', ('brown_planks_04_diff_2k', 'brown_planks_04_nor_2k', 'brown_planks_04_rough_2k'), 1024, 0, (.95, .80, .64)),
            ('floor', 'WoodFloor041_2K-JPG', ('WoodFloor041_2K_Color', 'WoodFloor041_2K_Normal', 'WoodFloor041_2K_Roughness'), 2048, 0, (1.05, .86, .70)),
            ('walnut', 'Wood027_2K-JPG', ('Wood027_2K_Color', 'Wood027_2K_Normal', 'Wood027_2K_Roughness'), 1024, 0, (1.25, 1.15, 1.1)),
            ('sand', 'sandstone_cracks_2k_jpg', ('sandstone_cracks_diff_2k', 'sandstone_cracks_nor_2k', 'sandstone_cracks_rough_2k'), 1024, 0, (.78, .72, .66))]:
        a, n, r = (Image.open(os.path.join(PICS, folder, f + '.jpg')) for f in stem)
        c = np.asarray(small(a, size), float) * warm
        save(Image.fromarray(np.clip(c, 0, 255).astype(np.uint8)), f'hub_{name}_albedo.jpg')
        save(small(n, size), f'hub_{name}_normal.jpg', 92)
        rough = np.asarray(small(r, size // 2))[..., 0]
        if name == 'floor': rough = np.clip(rough * .72, 0, 255).astype(np.uint8)       # waxed, and walked on for years
        if name == 'walnut': rough = np.clip(rough * .60, 0, 255).astype(np.uint8)
        save(Image.fromarray(np.stack([np.full_like(rough, 255), rough, np.full_like(rough, metal)], -1)), f'hub_{name}_orm.jpg')
    for name, stem in [('leather', 'fabric.leather'), ('velvet', 'fabric.velvet'), ('plaster', 'wall.plaster-clay')]:
        for i, k in enumerate(('albedo', 'normal', 'orm')):
            im = small(Image.open(os.path.join(PICS, 'fitout', f'{stem}_{i}.webp')), 512)
            if name == 'velvet' and k == 'albedo': im = Image.fromarray((np.asarray(im, float) * (.62, .45, .45)).astype(np.uint8))
            save(im, f'hub_{name}_{k}.jpg', 92 if i == 1 else 88)
    for n in ('chips', 'roulette', 'blackjack', 'poker', 'wheel', 'rug', 'labels', 'screens', 'cards'):
        save(Image.open(os.path.join(PRINTS, f'hub_{n}.png')).convert('RGB'), f'hub_{n}.jpg', 92)       # over 88: colors as fine as the picture, or red numbers blur


# ------------------------------------------------------------------------------------------------ helpers
def label(i):
    x, y = i % 4 / 4, i // 4 / 4
    return (x + .008, y + .008, x + .242, y + .242)
def paper(i): return (i / 4, .5, (i + 1) / 4, 1.)
def screen(i): return (i % 4 / 4 + .002, i // 4 / 2 + .004, (i % 4 + 1) / 4 - .002, (i // 4 + 1) / 2 - .004)

def arc(cx, cz, rx, rz, a, b, n): return [(cx + rx * math.cos(t), cz + rz * math.sin(t)) for t in np.linspace(a, b, n)]


def wall(p, look, a, b, y0, y1, holes=(), tile=1., deep=0., trim=None, seed=0.):
    """A flat wall from a to b (x, z), its front on the right hand walking from b to a... holes: (from, to, low, high) along it.
    deep: how thick the sides of the holes are, going backwards."""
    a, b = np.array(a, float), np.array(b, float)
    long = np.linalg.norm(b - a)
    d = (b - a) / long
    back = np.array([-d[1], d[0]])               # left of the way from a to b, seen from above: away from who looks at it
    at = lambda s, y, q=0.: np.array([a[0] + d[0] * s + back[0] * q, y, a[1] + d[1] * s + back[1] * q])
    cuts = sorted({0., long, *(h[0] for h in holes), *(h[1] for h in holes)})
    for s, t in zip(cuts, cuts[1:]):
        m, y = (s + t) / 2, y0
        for h in sorted([h for h in holes if h[0] <= m <= h[1]], key=lambda h: h[2]) + [(0, 0, y1, y1)]:
            if h[2] - y > .001:
                p.quad(look, at(s, y), at(t, y), at(t, h[2]), at(s, h[2]), (s / tile + seed, -h[2] / tile, t / tile + seed, -y / tile))
            y = h[3]
    if deep:
        for s, t, lo, hi in holes:
            k = trim or look
            p.quad(k, at(s, lo), at(s, lo, deep), at(s, hi, deep), at(s, hi), (0, lo, deep, hi))
            p.quad(k, at(t, lo, deep), at(t, lo), at(t, hi), at(t, hi, deep), (0, lo, deep, hi))
            p.quad(k, at(s, hi, deep), at(t, hi, deep), at(t, hi), at(s, hi), (0, 0, t - s, deep))
            if lo > y0 + .01:
                p.quad(k, at(s, lo), at(t, lo), at(t, lo, deep), at(s, lo, deep), (0, 0, t - s, deep))


def neon(p, look, text, at, high, facing='z-', face='futuram', r=.011, off=.03):
    """Bent glass tubes that write something. at: the middle of the word."""
    from HersheyFonts import HersheyFonts
    f = HersheyFonts(); f.load_default_font(face)
    lines = [np.array(l, float) * (1, -1) for l in f.strokes_for_text(text)]          # the font counts downwards
    q = np.concatenate(lines)
    lo, hi = q.min(0), q.max(0)
    k = high / (hi[1] - lo[1])
    yaw = {'z-': 0, 'x-': 90, 'z+': 180, 'x+': 270}[facing]
    with p.push(at, yaw=yaw):
        for l in lines:
            l = (l - (lo + hi) / 2) * k
            keep = [0] + [i for i in range(1, len(l)) if np.linalg.norm(l[i] - l[i - 1]) > 1e-4]
            l = l[keep]
            if len(l) < 2: continue
            # a tube can't have a sharp corner
            for _ in range(2):
                if len(l) > 2: l = np.concatenate([l[:1], np.stack([l[:-1] * .8 + l[1:] * .2, l[:-1] * .2 + l[1:] * .8], 1).reshape(-1, 2), l[-1:]])
            p.tube(look, [(x, y, -off) for x, y in l], r, 6)
            for x, y in (l[0], l[-1]): p.tube('black', [(x, y, -off), (x, y, 0)], r * 1.05, 6)
    return (hi[0] - lo[0]) * k


# ------------------------------------------------------------------------------------------------ the tables
PAD = [(-.006, -.02), (-.004, .012), (.008, .030), (.030, .042), (.060, .045), (.088, .036), (.106, .016), (.112, -.012), (.104, -.040), (.085, -.055)]    # leather over foam


def roulette_table():
    m = Model('hub_roulette_table'); p = m.part(); Y = .92
    w, d = 1.13, .46
    p.slab([(-w, -d), (w, -d), (w, d), (-w, d)], Y, 'cloth_roulette', lambda x, z: ((x + w) / (2 * w), (d - z) / (2 * d)))
    o = [q for cx, cz, a in [(w - .06, d - .06, 0), (-w + .06, d - .06, 1), (-w + .06, -d + .06, 2), (w - .06, -d + .06, 3)] for q in arc(cx, cz, .06, .06, a * TAU / 4, (a + 1) * TAU / 4, 6)]
    p.ring(o, Y, [(-.03, -.002), (-.03, .024), (-.026, .03), (.0, .034), (.004, .03)], 'walnut_red', .6)
    p.ring(o, Y, [(x + .004, y + .012) for x, y in PAD], 'leather_black', .5)
    p.ring(o, Y, [(.06, -.03), (.086, -.045), (.086, -.075), (.078, -.082), (.078, -.13), (.066, -.145), (.0, -.145)], 'walnut_red', .6)
    p.ring(o, Y, [(.0785, -.098), (.0815, -.100), (.0815, -.112), (.0785, -.114)], 'brass')
    for x in (-.72, .72):                                                   # two broad feet with panels
        p.box('walnut_red', (x, .43, 0), (.44, .70, .56), .6, .012)
        p.box('walnut_red', (x, .045, 0), (.56, .09, .70), .6, .012)
        p.box('walnut_red', (x, .11, 0), (.50, .05, .63), .6, .012)
        for z in (-.281, .281): p.box('walnut', (x, .44, z), (.30, .50, .012), .6, .005)
    p.box('walnut_red', (0, .30, 0), (1.1, .10, .08), .6, .01)
    # the bowl of the wheel: it stands on the cloth. RouletteBall counts its heights from .015 above the cloth
    c = (WHEEL, Y + .015, 0)
    p.lathe('black_metal', [(.368, .078), (.345, .066), (.300, .0528), (.2555, .0400), (.254, .030)], c, 72, .5, 60)
    p.lathe('black_metal', [(.424, -.0155), (.424, .012), (.416, .020), (.416, .092), (.413, .104), (.404, .113), (.392, .114), (.381, .108), (.376, .098), (.374, .086), (.368, .078)], c, 72, .5, 40)
    p.lathe('black_metal', [(.3775, .1025), (.3725, .1005), (.3755, .0985)], c, 72, .5, 90)
    for i in range(8):                                                      # diamonds, as RouletteBall.StudPlace
        a = (i + .5) * TAU / 8
        x, z = math.cos(a) * .302, math.sin(a) * .302
        s = [(-.021, 0), (0, -.0062), (.021, 0), (0, .0062)]
        yaw = -math.degrees(a) + (0 if i % 2 == 0 else 90)
        with p.push((c[0] + x, c[1] + .0533, c[2] + z)):
            with p.push(yaw=yaw):
                q = np.array([[u, .0, v] for u, v in s]); t = np.array([[u * .45, .0095, v * .45] for u, v in s])
                for k in range(4): p.quad('black_metal', q[k], q[(k + 1) % 4], t[(k + 1) % 4], t[k])
                p.quad('black_metal', t[0], t[1], t[2], t[3])
    # what the dealer has there: the marker for the number that won stands on the cloth in the game, the chips behind the cloth
    return m


WHEEL = -.62


def roulette_wheel():
    m = Model('hub_roulette_wheel'); p = m.part('Rotor')
    top = lambda q, t: np.stack([.5 - q[:, :1] * np.sin(t) / .52, .5 - q[:, :1] * np.cos(t) / .52], -1)        # the zero lies towards x
    p.lathe('gold', [(.150, .0304), (.100, .0482), (.052, .0655)], sides=72, tile=.4)
    p.lathe('gold', [(.1585, .0098), (.1575, .024), (.153, .031), (.1495, .0306)], sides=72, sharp=60)
    p.lathe('numbers', [(.2062, .0080), (.158, .0098)], sides=111, uv=top)
    p.lathe('numbers', [(.2525, .0362), (.2085, .0262)], sides=111, uv=top)
    p.lathe('gold', [(.2085, .0262), (.2068, .0256), (.2062, .024), (.2062, .0080)], sides=111, sharp=60)
    p.lathe('gold', [(.2535, .030), (.2538, .0358), (.2525, .0364)], sides=111, sharp=60)
    for i in range(37):                                                     # the walls between the pockets
        a = -math.degrees((i + .5) * TAU / 37)
        with p.push(yaw=a):
            P = [(.156, .024), (.162, .0245), (.200, .0245), (.2064, .0262)]
            t = .0008
            for s in (-1, 1): p.sheet('gold', np.array([[(x, y, s * t) for x, y in P], [(x, .008, s * t) for x, _ in P]]), N=np.full((2, 4, 3), (0, 0, s)))
            p.sheet('gold', np.array([[(x, y, -t) for x, y in P], [(x, y, t) for x, y in P]]), N=np.full((2, 4, 3), (0, 1, 0)))
            # and a rib up the cone from each of them
            R = [(.1495, .0306), (.104, .0468)]; h, t = .0022, .0011
            for s in (-1, 1): p.sheet('gold', np.array([[(x, y + h, s * t) for x, y in R], [(x, y - .001, s * t) for x, y in R]]), N=np.full((2, 2, 3), (0, 0, s)))
            p.sheet('gold', np.array([[(x, y + h, -t) for x, y in R], [(x, y + h, t) for x, y in R]]), N=np.full((2, 2, 3), (0, 1, 0)))
            p.sheet('gold', np.array([[(R[1][0], R[1][1] - .001, t), (R[1][0], R[1][1] - .001, -t)], [(R[1][0], R[1][1] + h, t), (R[1][0], R[1][1] + h, -t)]]), N=np.full((2, 2, 3), (-1, 0, 0)))
    p.lathe('gold', [(.056, .062), (.056, .068), (.050, .073), (.030, .078), (.020, .088), (.016, .102), (.018, .112), (.026, .118), (.026, .124), (.018, .130), (.013, .140), (.012, .158), (.017, .166), (.018, .174), (.012, .182), (.0001, .185)], sides=36, sharp=50)
    for k in range(4):                                                      # the cross the dealer turns it with
        a = k * TAU / 4 + TAU / 8
        x, z = math.cos(a), math.sin(a)
        p.tube('gold', [(x * .012, .121, z * .012), (x * .05, .123, z * .05), (x * .074, .121, z * .074)], [.0055, .0045, .0045], 10)
        p.lathe('gold', [(.0001, -.010), (.006, -.0085), (.0095, -.003), (.0095, .003), (.006, .0085), (.0001, .010)], (x * .080, .121, z * .080), 14, sharp=70)
    return m


def blackjack_outline():
    return [(1.05, .62), (-1.05, .62)] + arc(0, .38, 1.05, 1.0, math.pi, TAU, 41)


def blackjack_table():
    m = Model('hub_blackjack_table'); p = m.part(); Y = .92
    o = blackjack_outline()
    p.slab(o, Y, 'cloth_blackjack', lambda x, z: ((x + 1.05) / 2.10, (.62 - z) / 1.24))
    p.ring(o, Y, PAD, 'leather_black', .5)
    p.ring(o, Y, [(.08, -.05), (.092, -.058), (.092, -.075), (.078, -.085), (.02, -.09), (-.05, -.09)], 'walnut_red', .6)
    p.ring(o, Y, [(-.05, -.085), (-.05, -.17), (-.06, -.18), (-.12, -.18)], 'walnut', .6)
    for x in (-.45, .45):                                                   # turned feet
        p.lathe('walnut_red', [(.05, .14), (.075, .16), (.085, .20), (.07, .25), (.055, .30), (.062, .45), (.085, .60), (.105, .68), (.105, .72), (.085, .745), (.12, .775)], (x, 0, .10), 28, .6)
        for a in range(4):
            q = a * TAU / 4 + TAU / 8
            p.tube('walnut_red', [(x + math.cos(q) * r, y, .10 + math.sin(q) * r) for r, y in [(.03, .20), (.12, .19), (.22, .13), (.30, .06), (.36, .035)]], [.045, .042, .036, .034, .036], 10, tile=.6)
    p.box('walnut_red', (0, .30, .10), (.9, .06, .05), .6, .01)
    p.box('walnut_red', (0, .79, .16), (1.5, .03, .6), .6, .004)
    # the dealer's things: a tray for the chips let into the cloth, the shoe, and where the used cards go
    p.box('black', (0, Y + .004, .50), (.66, .010, .155), 1, .004)
    for i in range(9): p.box('steel', (-.32 + i * .08, Y + .013, .50), (.004, .016, .145), 1, .0015)
    with p.push((.74, Y, .36), yaw=-24):
        p.box('black', (0, .045, .05), (.100, .090, .24), 1, .006)
        p.box('black', (0, .012, -.105), (.100, .024, .08), 1, .005)
        p.box('steel', (0, .093, .05), (.088, .006, .21), 1, .002)
        P = [(-.045, .083, -.071), (.045, .083, -.071), (.045, .022, -.142), (-.045, .022, -.142)]
        p.quad('clear_glass', P[3], P[2], P[1], P[0])
        for s in (-1, 1): p.quad('black', *[(s * .0455, y, z) for y, z in ([(.022, -.142), (.022, -.071), (.083, -.071), (.083, -.071)][::-s])])
    with p.push((-.74, Y, .40), yaw=24):
        p.box('black', (0, .004, 0), (.085, .008, .115), 1, .002)
        for s in (-1, 1): p.box('clear_glass', (s * .040, .045, .02), (.004, .080, .07), 1, .001)
        p.box('clear_glass', (0, .045, .055), (.084, .080, .004), 1, .001)
    # a sign with the lowest and highest bet
    with p.push((-.86, Y, .16), yaw=30):
        p.box('black', (0, .055, 0), (.10, .11, .008), 1, .002)
        p.flat('screens', (0, .055, -.0045), (.09, .10), 'z-', screen(3))
    return m


def poker_outline():
    return arc(.61, 0, .51, .51, -TAU / 4, TAU / 4, 25) + arc(-.61, 0, .51, .51, TAU / 4, TAU * .75, 25)


def poker_table():
    m = Model('hub_poker_table'); p = m.part(); Y = .755
    o = poker_outline()
    p.slab(o, Y, 'cloth_poker', lambda x, z: ((x + 1.12) / 2.24, (.51 - z) / 1.02))
    p.ring(o, Y, PAD, 'leather', .5)
    p.ring(o, Y, [(.08, -.05), (.090, -.058), (.090, -.075), (.075, -.085), (.02, -.09), (-.05, -.09)], 'walnut_red', .6)
    p.ring(o, Y, [(-.05, -.085), (-.05, -.13), (-.06, -.14), (-.12, -.14)], 'walnut', .6)
    for x in (-.55, .55):
        p.lathe('walnut_red', [(.07, .11), (.095, .14), (.105, .19), (.085, .24), (.065, .29), (.075, .40), (.105, .50), (.115, .55), (.10, .58), (.16, .62)], (x, 0, 0), 32, .6)
        for a in range(4):
            q = a * TAU / 4 + TAU / 8
            p.tube('walnut_red', [(x + math.cos(q) * r, y, math.sin(q) * r) for r, y in [(.03, .16), (.12, .155), (.22, .11), (.31, .055), (.37, .035)]], [.05, .047, .040, .036, .038], 10, tile=.6)
    p.box('walnut_red', (0, .24, 0), (1.05, .07, .05), .6, .012)
    p.box('black', (.40, Y + .004, .40), (.30, .010, .095), 1, .004)       # the dealer's tray, beside their place
    for s in [(-.45, -1), (.45, -1), (-.72, 1), (.72, 1)]:                  # brass cup holders in the rail
        p.lathe('brass', [(.041, .044), (.040, .0475), (.034, .0485), (.030, .046), (.030, -.03)], (s[0], Y, s[1] * .565), 24, sharp=70)
        p.lathe('black', [(.030, .012), (.0001, .012)], (s[0], Y, s[1] * .565), 24)
    return m


def cushion(p, look, at, size, r, puff=.02, sides=48, square=.3, tile=.45):
    """A seat: a rounded square, thick in the middle. size: half width, half depth, thickness."""
    n = 2 / square if square else 2
    t = np.linspace(0, TAU, sides + 1)
    f = lambda a: np.sign(a) * np.abs(a) ** (2 / n)
    ox, oz = f(np.cos(t)), f(np.sin(t))
    rings = [(1 - r * .7, 0.), (1 - r * .2, size[2] * .10), (1., size[2] * .35), (1., size[2] * .60), (1 - r * .25, size[2] * .85), (1 - r, size[2]), (.6, size[2] + puff * .7), (.3, size[2] + puff * .95), (.001, size[2] + puff)]
    P = np.array([[(at[0] + size[0] * k * x, at[1] + y, at[2] + size[1] * k * z) for x, z in zip(ox, oz)] for k, y in rings])
    p.sheet(look, P, uv=np.stack([P[..., 0] + P[..., 1] * .3, P[..., 2] + P[..., 1] * .7], -1) / tile, wrap=True, away=(at[0], at[1] - .2, at[2]))


def chair():
    """Faces the way z- looks: whoever sits looks along z+."""
    m = Model('hub_chair'); p = m.part()
    H = .455
    for x in (-1, 1):
        p.tube('walnut', [(x * .205, 0, .205), (x * .212, .2, .212), (x * .215, H - .03, .215)], [.016, .020, .024], 8, tile=.5)
        back = [(x * .20, 0, -.245), (x * .205, .22, -.215), (x * .21, H, -.205), (x * .212, .65, -.235), (x * .205, .86, -.285), (x * .20, .93, -.305)]
        p.tube('walnut', back, [.017, .021, .024, .021, .018, .016], 8, tile=.5)
        p.box('walnut', (x * .213, H - .045, 0), (.026, .06, .42), .5, .006)
        p.tube('walnut', [(x * .207, .17, -.21), (x * .211, .17, .21)], .011, 8, tile=.5)
    p.box('walnut', (0, H - .045, .215), (.42, .06, .026), .5, .006); p.box('walnut', (0, H - .045, -.207), (.42, .06, .026), .5, .006)
    p.tube('walnut', [(-.209, .17, 0), (.209, .17, 0)], .011, 8, tile=.5)
    cushion(p, 'leather_red', (0, H - .02, .005), (.235, .235, .055), .22)
    # the back: padded, bent around you
    u = np.linspace(-1, 1, 15); v = np.linspace(0, 1, 9)
    def face(side):
        P = []
        for b in v:
            y = .575 + b * .345
            z0 = np.interp(y, [.455, .65, .86, .93], [-.205, -.235, -.285, -.305])
            puff = .030 * (1 - (2 * b - 1) ** 6)
            P.append([(a * .195, y, z0 + .010 - .022 * (1 - a * a) + side * (.006 + puff * (1 - a ** 6)) * .55) for a in u])
        return np.array(P)
    p.sheet('leather_red', face(1), tile=.45, away=(0, .75, -1)); p.sheet('leather_red', face(-1), tile=.45, away=(0, .75, 1))
    top = [(a * .20, .935 + .018 * (1 - a * a), -.307 - .022 * (1 - a * a) + .01) for a in u]
    p.tube('walnut', top, .021, 10, tile=.5)
    return m


def stool():
    m = Model('hub_stool'); p = m.part(); H = .70
    p.lathe('brass', [(.215, 0), (.215, .012), (.205, .018), (.10, .030), (.045, .045), (.030, .070), (.028, .10), (.028, H - .06), (.045, H - .03), (.12, H - .012), (.16, H - .008), (.16, H)], sides=36, sharp=40)
    t = np.linspace(0, TAU, 33)[:-1]
    p.tube('brass', [(math.cos(a) * .175, .27, math.sin(a) * .175) for a in t], .010, 10, closed=True)
    for k in range(3):
        a = k * TAU / 3 + .5
        p.tube('brass', [(math.cos(a) * .02, .27, math.sin(a) * .02), (math.cos(a) * .172, .27, math.sin(a) * .172)], .007, 8)
    p.lathe('leather_red', [(.165, H - .004), (.182, H + .002), (.192, H + .018), (.190, H + .034), (.176, H + .048), (.14, H + .056), (.08, H + .060), (.0001, H + .061)], sides=40, sharp=80, uv=lambda q, t: np.stack([q[:, :1] * np.cos(t), q[:, :1] * np.sin(t)], -1) / .45)
    p.lathe('brass', [(.188, H + .003), (.1945, H + .008), (.1945, H + .015), (.188, H + .020)], sides=40, sharp=50)
    return m


# ------------------------------------------------------------------------------------------------ the saloon
W, D, T = 9., 14., 4.2                  # x from -9 to 9, z from 0 to 14, 4.2 high
DOOR, ARCH = (-1.1, 1.1, 2.5), (4.5, 8.0, 2.75)
WINDOWS = [-6.6, -3.4, 3.4, 6.6]
HX0, HX1, HZ0, HZ1, HT = 9.3, 17.3, 1., 11.5, 3.6


def wainscot(p, a, b, holes=()):
    """Panels up to the hip, along the inside of a wall."""
    a, b = np.array(a, float), np.array(b, float)
    long = np.linalg.norm(b - a); d = (b - a) / long
    yaw = -math.degrees(math.atan2(d[1], d[0]))
    runs, s = [], 0.
    for h in sorted(holes): runs.append((s, h[0])); s = h[1]
    runs.append((s, long))
    with p.push((a[0], 0, a[1]), yaw=yaw):
        for s, t in runs:
            m, w = (s + t) / 2, t - s
            if w < .05: continue
            p.box('walnut', (m, .53, -.012), (w, .96, .024), .9, 0, 'z+y-y+', long='y')
            p.box('walnut', (m, .075, -.024), (w, .15, .048), .9, .006, 'z+y-')
            p.box('walnut', (m, 1.03, -.030), (w, .055, .060), .9, .010, 'z+')
            p.box('walnut', (m, .955, -.020), (w, .10, .040), .9, .004, 'z+')
            n = max(round(w / .62), 1)
            for i in range(n + 1): p.box('walnut', (min(max(s + i * w / n, s + .045), t - .045), .53, -.020), (.09, .77, .040), .9, .004, 'z+y-y+', long='y')


def frame(p, at, size, facing, look='walnut', wide=.10, deep=.05):
    w, h = size
    yaw = {'z-': 0, 'x-': 90, 'z+': 180, 'x+': 270}[facing]
    with p.push(at, yaw=yaw):
        for s in (-1, 1): p.box(look, (s * (w + wide) / 2, 0, -deep / 2), (wide, h, deep), .9, .006, 'z+')
        for s in (-1, 1): p.box(look, (0, s * (h + wide) / 2, -deep / 2 - .002), (w + wide * 2 + .03, wide, deep + .004), .9, .006, 'z+')


def saloon():
    m = Model('hub_saloon'); p = m.part()
    # seen from inside. `wall` goes so that its front is towards the room
    wall(p, 'planks', (W, 0), (-W, 0), 0, T, [(W - DOOR[1], W - DOOR[0], 0, DOOR[2])], 2., .3, 'walnut')
    wall(p, 'planks', (-W, 0), (-W, D), 0, T, (), 2., seed=.3)
    wall(p, 'planks', (-W, D), (W, D), 0, T, (), 2., seed=.6)
    wall(p, 'planks', (W, D), (W, 0), 0, T, [(D - ARCH[1], D - ARCH[0], 0, ARCH[2])], 2., .3, 'walnut', seed=.1)
    p.flat('floor', (0, 0, D / 2), (2 * W, D), 'y+', tile=2.4)
    p.flat('floor', (0, 0, -.15), (DOOR[1] - DOOR[0], .3), 'y+', tile=2.4)
    p.flat('floor', (W + .15, 0, (ARCH[0] + ARCH[1]) / 2), (.3, ARCH[1] - ARCH[0]), 'y+', tile=2.4)
    p.quad('ceiling', (-W, T, 0), (W, T, 0), (W, T, D), (-W, T, D), (0, 0, D / 2.4, 2 * W / 2.4)); down(p, 'ceiling')
    wainscot(p, (W, 0), (-W, 0), [(W - DOOR[1] - .12, W - DOOR[0] + .12)])
    wainscot(p, (-W, 0), (-W, 8.2)); wainscot(p, (-6.2, D), (W, D))
    wainscot(p, (W, D), (W, 0), [(D - ARCH[1] - .12, D - ARCH[0] + .12)])
    for i in range(5):                                                      # beams, with braces at the walls
        z = 1.4 + i * 2.8
        p.box('walnut', (0, T - .14, z), (2 * W, .28, .20), .9, .012, 'y+x-x+')
        for s in (-1, 1):
            if s > 0 and ARCH[0] - .2 < z < ARCH[1] + .2: continue          # no post down through the way into the hall
            p.box('walnut', (s * (W - .07), T / 2 + .35, z), (.14, T - 1.35, .18), .9, .010, 'y+' + ('x+' if s > 0 else 'x-'))
            brace(p, s * W, z)
    for x in (-4.2, 4.2): p.box('walnut', (x, T - .33, D / 2), (.16, .12, D), .9, .008, 'z-z+')
    frame(p, (0, DOOR[2] / 2, .0), (DOOR[1] - DOOR[0], DOOR[2]), 'z+', wide=.12)
    frame(p, (W, ARCH[2] / 2, (ARCH[0] + ARCH[1]) / 2), (ARCH[1] - ARCH[0], ARCH[2]), 'x-', wide=.12)
    for x in WINDOWS:
        p.flat('screens', (x, 1.95, .012), (1.5, 1.35), 'z+', screen(6))
        frame(p, (x, 1.95, .004), (1.5, 1.35), 'z+', wide=.09)
        p.box('walnut', (x, 1.95, .03), (.05, 1.35, .03), .9, .004, 'z-')
    # a door nobody opens, for later
    p.box('walnut_red', (-3.4, 1.03, D - .055), (.95, 2.06, .05), .9, .004, 'z+', long='y')
    for y in (.55, 1.50): p.box('walnut', (-3.4, y, D - .085), (.62, .66, .02), .9, .006, 'z+', long='y')
    frame(p, (-3.4, 1.03, D - .03), (.95, 2.06), 'z-', wide=.11, deep=.075)
    p.lathe('brass', [(.0001, -.03), (.02, -.026), (.028, -.01), (.028, .01), (.02, .026), (.0001, .03)], (-3.02, 1.02, D - .13), 16, sharp=80)
    p.box('brass', (-3.4, 1.62, D - .098), (.20, .035, .01), 1, .003)
    return m


def down(p, look):
    """The last piece looks down."""
    q = p.looks[look][-1]
    q[1][:] = (0, -1, 0)


def brace(p, x, z):
    s = -1 if x > 0 else 1
    P = [(x + s * .10, T - 1.25, z), (x + s * .95, T - .30, z)]
    a, b = map(np.array, P)
    mid, long = (a + b) / 2, np.linalg.norm(b - a)
    with p.push(mid, roll=math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))): p.box('walnut', (0, 0, 0), (long, .12, .11), .9, .008, 'x-x+')


def hall():
    """Room for whoever wants to sell something here one day: bare counters, empty shelves."""
    m = Model('hub_hall'); p = m.part()
    z0, z1 = ARCH[0], ARCH[1]
    wall(p, 'plaster', (HX0, HZ0), (HX0, HZ1), 0, HT, [(z0 - HZ0, z1 - HZ0, 0, ARCH[2])], 2.)
    wall(p, 'plaster', (HX0, HZ1), (HX1, HZ1), 0, HT, (), 2.)
    wall(p, 'plaster', (HX1, HZ1), (HX1, HZ0), 0, HT, (), 2.)
    wall(p, 'plaster', (HX1, HZ0), (HX0, HZ0), 0, HT, (), 2.)
    w, d = HX1 - HX0, HZ1 - HZ0
    p.flat('floor', ((HX0 + HX1) / 2, 0, (HZ0 + HZ1) / 2), (w, d), 'y+', tile=2.4)
    p.quad('ceiling', (HX0, HT, HZ0), (HX1, HT, HZ0), (HX1, HT, HZ1), (HX0, HT, HZ1), (0, 0, d / 2.4, w / 2.4)); down(p, 'ceiling')
    wainscot(p, (HX0, HZ0), (HX0, HZ1), [(z0 - HZ0 - .12, z1 - HZ0 + .12)])
    for a, b in [((HX0, HZ1), (HX1, HZ1)), ((HX1, HZ1), (HX1, HZ0)), ((HX1, HZ0), (HX0, HZ0))]: wainscot(p, a, b)
    for z in (3.6, 6.25, 8.9): p.box('walnut', ((HX0 + HX1) / 2, HT - .11, z), (w, .22, .18), .9, .010, 'y+x-x+')
    frame(p, (HX0, ARCH[2] / 2, (z0 + z1) / 2), (z1 - z0, ARCH[2]), 'x+', wide=.12)
    return m


def counter():
    """One place for a trader: they stand between the counter and the shelves, looking along z-."""
    m = Model('hub_counter'); p = m.part()
    p.box('walnut', (0, .48, -.03), (2.4, .84, .50), .9, .006, 'y-')
    p.box('walnut', (0, .05, -.03), (2.34, .10, .44), .9, 0)
    p.box('walnut_red', (0, .945, -.03), (2.52, .055, .64), .9, .014)
    for i in range(4): p.box('walnut_red', (-.885 + i * .59, .49, -.287), (.47, .60, .02), .9, .008, 'z+', long='y')
    return m


def shelves():
    m = Model('hub_shelves'); p = m.part()
    for x in (-1.18, 1.18): p.box('walnut', (x, 1.15, 0), (.04, 2.3, .34), .9, .004)
    for y in (.12, .62, 1.12, 1.62, 2.12): p.box('walnut', (0, y, 0), (2.32, .035, .33), .9, .004, 'x-x+')
    p.flat('walnut', (0, 1.15, .165), (2.32, 2.3), 'z-', tile=.9)
    p.box('walnut_red', (0, 2.33, -.01), (2.48, .08, .40), .9, .012)
    return m


BOTTLES = [  # outline, look, label height range, which label
    ([(.0001, 0), (.034, .002), (.038, .008), (.038, .165), (.034, .185), (.018, .210), (.0145, .225), (.0145, .280), (.0165, .283), (.0165, .300), (.0001, .300)], 'amber', (.04, .13)),
    ([(.0001, 0), (.040, .002), (.043, .010), (.043, .150), (.040, .175), (.020, .195), (.014, .205), (.014, .250), (.018, .252), (.018, .275), (.0001, .275)], 'amber', (.03, .12)),
    ([(.0001, 0), (.033, .002), (.036, .008), (.036, .195), (.030, .220), (.015, .245), (.0135, .300), (.016, .303), (.016, .325), (.0001, .325)], 'clear_glass', (.05, .15)),
    ([(.0001, 0), (.036, .002), (.040, .010), (.036, .150), (.043, .175), (.034, .200), (.015, .220), (.014, .265), (.018, .268), (.018, .290), (.0001, .290)], 'green_glass', (.03, .12)),
    ([(.0001, 0), (.034, .002), (.0375, .008), (.0375, .185), (.026, .215), (.0145, .235), (.0145, .295), (.0165, .298), (.0165, .312), (.0001, .312)], 'dark_glass', (.05, .14)),
    ([(.0001, 0), (.037, .002), (.041, .012), (.041, .140), (.030, .180), (.016, .205), (.0145, .270), (.019, .272), (.019, .300), (.0001, .300)], 'blue_glass', (.03, .115)),
]


def bottle(p, at, kind, which, yaw=0., sides=14):
    o, glass, (lo, hi) = BOTTLES[kind]
    p.lathe(glass, o[:-3], at, sides, .1, 60)
    p.lathe(['brass', 'black', 'leather_red'][which % 3], o[-3:], at, sides, .1, 60)
    r = np.interp((lo + hi) / 2, [y for _, y in o], [x for x, _ in o]) + .0009
    t = np.linspace(-1.1, 1.1, 8) - math.pi / 2 + yaw
    u0, v0, u1, v1 = label(which)
    P = np.array([[(at[0] + math.cos(a) * r, at[1] + y, at[2] + math.sin(a) * r) for a in t] for y in (lo, hi)])
    N = np.array([[(math.cos(a), 0, math.sin(a)) for a in t]] * 2)
    p.sheet('labels', P, N=N, uv=np.stack([np.repeat(np.linspace(u0, u1, 8)[None], 2, 0), np.repeat([[v1], [v0]], 8, 1)], -1))


def glass(p, at, r=.034, h=.09): p.lathe('clear_glass', [(.0001, 0), (r * .82, .001), (r * .85, .006), (r, h), (r * .93, h), (r * .78, .012), (.0001, .010)], at, 14, .1, 60)


def bar():
    """x to the right, its front towards z-. The counter's middle is at 0."""
    m = Model('hub_bar'); p = m.part('Counter'); L = 3.6
    p.box('walnut', (0, .55, 0), (2 * L, .92, .50), .9, 0, 'y-y+')
    p.box('walnut_red', (0, 1.085, -.03), (2 * L + .16, .06, .74), .9, .018)
    p.box('walnut', (0, 1.03, -.03), (2 * L + .08, .05, .66), .9, .010)
    p.box('walnut', (0, .06, -.02), (2 * L + .02, .12, .56), .9, .010, 'y-')
    n = 9
    for i in range(n):
        x = -L + (i + .5) * 2 * L / n
        p.box('walnut_red', (x, .54, -.262), (2 * L / n - .17, .60, .024), .9, .010, 'z+', long='y')
        p.box('walnut', (x, .54, -.270), (2 * L / n - .32, .45, .024), .9, .008, 'z+', long='y')
    for i in range(n + 1): p.box('walnut', (min(max(-L + i * 2 * L / n, -L + .045), L - .045), .56, -.268), (.09, .88, .036), .9, .008, 'z+y-', long='y')
    p.tube('brass', [(-L + .05, .19, -.42), (L - .05, .19, -.42)], .022, 14)                      # the rail for your feet
    for x in np.linspace(-L + .25, L - .25, 6): p.tube('brass', [(x, .19, -.42), (x, .17, -.33), (x, .13, -.26)], .012, 8)
    # the tap
    p.lathe('brass', [(.075, 1.115), (.075, 1.125), (.045, 1.135), (.034, 1.16), (.034, 1.36), (.045, 1.38), (.045, 1.40), (.0001, 1.42)], (-.6, 0, .08), 28, sharp=50)
    p.tube('brass', [(-.86, 1.36, .08), (-.34, 1.36, .08)], .030, 16)
    for x, c in ((-.80, 0), (-.6, 1), (-.40, 2)):
        p.tube('brass', [(x, 1.36, .10), (x, 1.36, .16), (x, 1.345, .185), (x, 1.29, .19)], .011, 10)
        p.tube(['leather_red', 'black', 'cream'][c], [(x, 1.39, .08), (x, 1.44, .075), (x, 1.53, .065), (x, 1.56, .062)], [.012, .016, .021, .014], 12)
        p.lathe('brass', [(.014, 1.375), (.014, 1.395), (.0001, 1.40)], (x, 0, .08), 12)
    p.box('black', (-.6, 1.119, .16), (.56, .012, .16), 1, .004)
    # what stands on it
    for x, z, k in [(1.3, .08, 0), (1.42, .13, 3), (1.55, .06, 5), (2.9, .10, 1)]: bottle(p, (x, 1.115, z), k, (k * 3 + 1) % 8, .3 * k)
    for x, z in [(1.05, .02), (1.12, .12), (.95, .11), (2.6, -.05), (-2.2, .02), (-2.32, .1), (-2.1, .12)]: glass(p, (x, 1.115, z))
    p.lathe('cream', [(.05, 0), (.075, .02), (.085, .05), (.08, .05), (.068, .022), (.0001, .012)], (-1.55, 1.115, -.12), 24, sharp=60)
    p.box('black', (2.15, 1.20, .10), (.30, .17, .30), 1, .012)
    with p.push((2.15, 1.30, .12), pitch=0): p.box('black', (0, .08, 0), (.28, .20, .03), 1, .006); p.flat('screens', (0, .08, .0165), (.25, .17), 'z+', screen(3))

    b = m.part('Back', (0, 0, 2.32))                                                             # against the wall
    b.box('walnut', (0, .45, -.20), (2 * L, .90, .40), .9, .004, 'z+y-')
    b.box('walnut_red', (0, .92, -.21), (2 * L + .06, .05, .46), .9, .012, 'z+')
    for i in range(8):
        x = -L + (i + .5) * 2 * L / 8
        b.box('walnut_red', (x, .46, -.41), (2 * L / 8 - .06, .74, .02), .9, .008, 'z+', long='y')
        b.lathe('brass', [(.0001, -.012), (.011, -.007), (.013, .0), (.011, .007), (.0001, .012)], (x + (.34 if i % 2 == 0 else -.34), .62, -.435), 10, sharp=80)
    b.flat('mirror', (0, 1.75, -.012), (2 * L - .1, 1.6), 'z-')
    for x in (-L, -L / 3, L / 3, L): b.box('walnut', (x, 1.78, -.13), (.09, 1.68, .26), .9, .008, 'z+', long='y')
    b.box('walnut_red', (0, 2.66, -.16), (2 * L + .22, .13, .34), .9, .020, 'z+'); b.box('walnut', (0, 2.56, -.15), (2 * L + .12, .08, .30), .9, .008, 'z+')
    rng = np.random.default_rng(6)
    for k, y in enumerate((.945, 1.42, 1.90)):
        if k: b.box('walnut', (0, y - .016, -.125), (2 * L, .032, .235), .9, .004, 'z+x-x+'); b.tube('glow_warm', [(-L + .06, y - .038, -.225), (L - .06, y - .038, -.225)], .006, 6)
        for s in range(3):
            x, end = -L + 2 * L / 3 * s + .12, -L + 2 * L / 3 * (s + 1) - .10
            while x < end:
                kind = int(rng.integers(6)); which = int(rng.integers(8))
                n = int(rng.integers(1, 4))                                                       # a few of the same beside each other
                for _ in range(n):
                    if x < end: bottle(b, (x, y, -.15 + rng.uniform(-.015, .015)), kind, which, rng.uniform(-.25, .25), 12)
                    x += .098
                x += .02
    b.tube('glow_warm', [(-L + .1, 2.50, -.24), (L - .1, 2.50, -.24)], .009, 6)
    t = m.part('Signs', (0, 0, 2.32))
    t.box('black', (0, 3.32, -.03), (2.1, .84, .05), 1, .012, 'z+')
    neon(t, 'glow_red', 'Jackpot Bar', (0, 3.40, -.055), .36, face='scripts', r=.010)
    t.tube('glow_blue', [(-.85, 3.05, -.085), (.85, 3.05, -.085)], .009, 6)
    for x, s in ((-2.35, 2), (2.35, 3)):
        t.box('black', (x, 3.30, -.10), (1.26, .76, .07), 1, .010); t.box('black', (x, 3.30, -.04), (.3, .3, .08), 1)
        t.flat('screens', (x, 3.30, -.1365), (1.20, .70), 'z-', screen(s))
    return m


def stage():
    """Along the west wall: x from 0 (the wall) to 2.8, z from -2.8 to 2.8."""
    m = Model('hub_stage'); p = m.part(); H, X, Z = .38, 2.8, 2.8
    p.quad('floor', (0, H, -Z), (X, H, -Z), (X, H, Z), (0, H, Z), (0, 0, X / 2.4, 2 * Z / 2.4))
    p.box('walnut', (X - .02, H / 2, 0), (.04, H, 2 * Z), .9, 0, 'x-y-y+'); 
    for s in (-1, 1): p.box('walnut', (X / 2, H / 2, s * (Z - .02)), (X, H, .04), .9, 0, 'y-y+')
    p.box('walnut_red', (X, H - .02, 0), (.07, .06, 2 * Z + .07), .9, .012)
    for s in (-1, 1): p.box('walnut_red', (X / 2, H - .02, s * Z), (X, .06, .07), .9, .012)
    p.tube('glow_pink', [(X + .045, H - .075, -Z + .02), (X + .045, H - .075, Z - .02)], .012, 8)
    for s in (-1, 1): p.tube('glow_pink', [(.05, H - .075, s * (Z + .045)), (X - .02, H - .075, s * (Z + .045))], .012, 8)
    # the curtain: heavy folds, drawn aside a little less at the bottom
    z = np.linspace(-Z + .05, Z - .05, 420); y = np.linspace(H + .015, 3.52, 9)
    def fold(z, h): return .115 * np.sin(z * 21 + .8 * np.sin(z * 2.1)) * (.75 + .25 * h) + .035 * np.sin(z * 47 + 1.3)
    Q = np.array([[(.24 + fold(a, (b - H) / 3.1) * (1.05 - .25 * (b - H) / 3.1), b, a) for a in z] for b in y])
    p.sheet('velvet', Q, uv=np.stack(np.meshgrid(z * 2.4, y * 1.2), -1))
    if p.looks['velvet'][-1][1][:, 0].sum() < 0: p.looks['velvet'][-1][1][:] *= -1
    y = np.linspace(3.10, 3.62, 5)
    Q = np.array([[(.46 + .05 * np.sin(a * 17) + (3.62 - b) * .06, b - .10 * abs(math.sin(a * 2.8)) * (3.62 - b) / .52, a) for a in np.linspace(-Z, Z, 300)] for b in y])
    p.sheet('velvet', Q, uv=np.stack(np.meshgrid(np.linspace(-Z, Z, 300) * 2.4, y * 1.2), -1))
    if p.looks['velvet'][-1][1][:, 0].sum() < 0: p.looks['velvet'][-1][1][:] *= -1
    p.box('walnut_red', (.28, 3.68, 0), (.52, .14, 2 * Z + .16), .9, .016)
    for s in (-1, 1): p.box('walnut_red', (.28, 2.0, s * (Z + .02)), (.50, 3.5, .10), .9, .012)
    # a microphone, and an old amplifier
    p.lathe('iron', [(.14, H), (.14, H + .012), (.03, H + .022), (.012, H + .035), (.010, H + 1.0), (.012, H + 1.01), (.0001, H + 1.012)], (1.75, 0, .1), 20)
    p.tube('iron', [(1.75, H + .98, .1), (1.75, H + 1.42, .1), (1.80, H + 1.46, .1)], .008, 8)
    p.tube('steel', [(1.78, H + 1.455, .1), (1.86, H + 1.485, .1), (1.90, H + 1.50, .1), (1.945, H + 1.517, .1)], [.012, .018, .028, .022], 14)
    p.box('leather_black', (.95, H + .28, 1.7), (.30, .56, .70), .5, .02); p.box('iron', (1.105, H + .22, 1.7), (.012, .36, .60), 1, .004); p.box('brass', (1.106, H + .475, 1.7), (.01, .07, .60), 1, .003)
    for i in range(6): p.lathe('black', [(.0001, -.012), (.013, -.012), (.013, .012), (.0001, .012)], (1.12, H + .475, 1.45 + i * .1), 10)
    return m


def lamp(name, long):
    """Over a table: a shade with its middle at 0, hanging from 1.6 above."""
    m = Model(name); p = m.part()
    if long:
        o = [(1, -.02), (.92, .06), (.55, .13), (.12, .17), (.10, .22), (0.001, .23)]
        t = np.linspace(0, TAU, 49)
        for sgn, look in ((1, 'enamel'), (-1, 'cream')):
            Q = np.array([[(np.sign(math.cos(a)) * (long - .16) * (1 if r > .3 else r / .3) + .16 * r * math.cos(a) if abs(math.cos(a)) > 1e-9 else 0, y - (0 if sgn > 0 else .004), .19 * r * math.sin(a)) for a in t] for r, y in o])
            p.sheet(look, Q, wrap=True)
            q = p.looks[look][-1]
            if (q[1][:, 1].sum() < 0) == (sgn > 0): q[1][:] *= -1
        p.tube('glow_warm', [(-long + .12, .055, 0), (long - .12, .055, 0)], .017, 10)
        for x in (-long * .6, long * .6): p.tube('brass', [(x, .13, 0), (x, 1.6, 0)], .006, 6)
        p.tube('brass', [(-long * .6, .30, 0), (long * .6, .30, 0)], .012, 10)
    else:
        for look, o in (('enamel', [(.23, -.03), (.225, .0), (.18, .06), (.10, .105), (.045, .13), (.04, .19), (.0001, .20)]), ('cream', [(.0001, .10), (.10, .098), (.176, .056), (.221, -.002), (.226, -.029)])):
            p.lathe(look, o, sides=36, sharp=50)
        p.lathe('glow_warm', [(.0001, -.035), (.022, -.028), (.032, -.005), (.028, .02), (.015, .05), (.0001, .06)], sides=16, sharp=80)
        p.tube('black', [(0, .19, 0), (0, 1.6, 0)], .005, 6)
    return m


def small_things():
    out = []
    m = Model('hub_rug'); p = m.part()                                      # 4 x 2.8 m
    p.quad('rug', (-2, .008, -1.4), (2, .008, -1.4), (2, .008, 1.4), (-2, .008, 1.4))
    out.append(m)
    m = Model('hub_posters')                                               # each framed, its middle at 0, looking along z-
    for i, n in enumerate(('Desert', 'Music', 'Rules', 'Hands')):
        p = m.part(n)
        p.flat('labels', (0, 0, -.012), (.52, 1.04), 'z-', paper(i))
        frame(p, (0, 0, 0), (.52, 1.04), 'z-', 'black' if i % 2 else 'walnut_red', .035, .03)
    out.append(m)
    m = Model('hub_atm'); p = m.part()                                     # front to z-; the same machine as "atm" in tools/city/props.gd
    def B(look, a, b, bevel=0.):                                           # a box between two corners, in that file's directions (front to z+)
        a, b = np.array(a, float), np.array(b, float); p.box(look, ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, -(a[2] + b[2]) / 2), np.abs(b - a), 1, bevel)
    def here(at, lean): return p.push((at[0], at[1], -.04 - at[2]), pitch=math.degrees(-lean))
    with p.push((0, 0, -.04)):
        B('atm_base', (-.275, 0, -.34), (.275, .157, .195), .008); B('atm_body', (-.29, .16, -.35), (.29, .78, .22), .018)
        B('atm_body', (-.255, .19, .22), (.255, .75, .2235), .003)                                               # the door of the safe, its lock and handle
        p.tube('steel', [(.2, .47, -.222), (.2, .47, -.236)], .016, 14); B('black', (.1985, .462, .236), (.2015, .478, .2368)); B('iron', (-.2, .44, .222), (-.17, .5, .24), .006)
        B('atm_body', (-.29, .783, -.35), (.29, .88, .36), .014); B('steel', (-.17, .797, .358), (.17, .866, .372), .006)   # the lip, and where the money comes out
        B('black', (-.15, .812, .372), (.15, .84, .3735)); B('iron', (-.148, .822, .3735), (.148, .829, .376)); B('lit_green', (-.15, .849, .372), (.15, .855, .3738))
        B('atm_body', (-.29, .883, -.35), (.29, 1.42, .16), .018)                                                 # the hood: back, cheeks, brow
        for x in (-1, 1): B('atm_body', (x * .265, .883, .158), (x * .2885, 1.418, .25))
        B('atm_body', (-.265, 1.357, .158), (.265, 1.418, .25)); B('atm_face', (-.265, .9, .16), (.265, 1.357, .1635)); B('lit_white', (-.2, 1.352, .17), (.2, 1.3565, .24))
        p.tube('black', [(-.232, 1.318, -.1635), (-.232, 1.318, -.172)], [.014, .011], 12)                         # camera
        B('steel', (.162, 1.2, .161), (.254, 1.262, .186), .006); B('lit_green', (.168, 1.222, .186), (.248, 1.242, .1868)); B('black', (.172, 1.2275, .1868), (.244, 1.2365, .1876))   # card reader
        B('iron', (.162, 1.075, .161), (.254, 1.112, .18), .005); B('black', (.172, 1.09, .18), (.244, 1.097, .1808)); B('white', (.18, 1.083, .1808), (.236, 1.0935, .1812))            # receipt
        B('iron', (-.2, 1.42, -.22), (.2, 1.443, .08)); B('white', (-.275, 1.443, -.06), (.275, 1.66, .12), .01)  # the sign on top
        p.flat('screens', (0, 1.5515, -.1232), (.514, .185), 'z-', (.02, .36, .23, .48))
    with here((0, .88, .36), .44):                                         # the deck: y = out of it, +z = up its slope
        p.box('atm_body', (0, -.045, .10775), (.529, .09, .2155), 1); p.box('steel', (0, .001, .102), (.156, .01, .132), 1, .004)
        for i in range(4):                                                 # the PIN pad, one key each
            for j in range(4):
                look = ('white' if (i < 3 or j == 1) else 'steel') if j < 3 else ('key_red', 'key_yellow', 'key_green', 'iron')[i]
                p.box(look, (-.049 + j * .0282 + (.003 if j == 3 else 0), .0075, .152 - i * .0246), (.030 if j == 3 else .024, .005, .020), 1, .0015)
        for x in (-1, 1): p.box('black', (x * .089, .017, .113), (.008, .033, .126), 1)
        p.box('black', (0, .017, .176), (.17, .033, .008), 1); p.tube('steel', [(-.2, 0, .1), (-.2, .004, .1)], .011, 12)
        for i in range(3): p.box('black', (.1925, .0008, .125 - i * .022), (.085, .0008, .01), 1)
    with here((-.047, 1.165, .168), -.2):                                  # the screen leans back, a key beside each choice
        p.box('black', (0, 0, -.005), (.37, .25, .05), 1, .008); p.flat('screens', (0, 0, -.0335), (.26, .202), 'z-', screen(0))
        for x in (-1, 1):
            for y in (.0155, -.014, -.0435, -.073): p.box('steel', (x * .163, y, -.03125), (.024, .016, .0065), 1, .003)
    out.append(m)
    m = Model('hub_terminal'); p = m.part()                                # where your ride waits, front to z-
    p.box('iron', (0, .03, 0), (.42, .06, .34), 1, .01); p.box('iron', (0, .60, .04), (.16, 1.16, .12), 1, .015)
    with p.push((0, 1.32, 0), pitch=-18): p.box('iron', (0, 0, .03), (.46, .42, .09), 1, .02); p.flat('screens', (0, 0, -.0165), (.39, .35), 'z-', screen(1))
    p.box('glow_green', (0, 1.585, .055), (.40, .02, .05), 1, .006)
    out.append(m)
    return out


# ------------------------------------------------------------------------------------------------ outside
X0, X1 = -27.3, 17.6            # the whole front; the motel's rooms are left of the saloon
FZ, DECK, LOT = -.3, -2.7, -.14 # the front wall, where the porch ends, how high the ground is
def outside():
    m = Model('hub_outside'); p = m.part('Front')
    rooms = [X0 + 1.8 + i * 3.6 for i in range(5)]
    holes = [(DOOR[0] - X0, DOOR[1] - X0, 0, DOOR[2])]
    wall(p, 'planks', (X0, FZ), (X1, FZ), LOT, 3.6, holes, 2.)
    wall(p, 'planks_dark', (-9.6, FZ - .06), (X1, FZ - .06), 3.05, 5.4, (), 2.)                 # the saloon's false front
    p.quad('planks_dark', (-9.6, 3.05, 3), (-9.6, 3.05, FZ - .06), (-9.6, 5.4, FZ - .06), (-9.6, 5.4, 3), (0, 0, 1.6, 1.2)); p.quad('planks_dark', (X1, 0, FZ), (X1, 0, 12), (X1, 5.4, 12), (X1, 5.4, FZ), (0, 0, 6, 2.7))
    p.quad('planks_dark', (X0, 0, 5), (X0, 0, FZ), (X0, 3.6, FZ), (X0, 3.6, 5), (0, 0, 2.6, 1.8))
    p.box('walnut', ((-9.6 + X1) / 2, 5.44, FZ - .06), (X1 + 9.6 + .3, .12, .34), .9, .02)
    p.box('walnut', ((X0 - 9.6) / 2, 3.64, FZ + .02), (-9.6 - X0 + .2, .10, .30), .9, .02)
    # the porch: boards to walk on, posts, a roof
    n = 20
    p.quad('floor', (X0, 0, DECK), (X1, 0, DECK), (X1, 0, FZ), (X0, 0, FZ), (0, 0, (X1 - X0) / 2.4, (FZ - DECK) / 2.4))
    p.box('walnut', ((X0 + X1) / 2, LOT / 2 - .02, DECK), (X1 - X0, -LOT + .04, .05), .9, .008, 'y-')
    posts = np.linspace(X0 + .1, X1 - .1, 14)
    posts = [x if abs(x) > 1.5 else x + math.copysign(1.6 - abs(x), x) for x in posts]
    for x in posts:
        p.box('walnut', (x, 1.33, DECK + .14), (.13, 2.68, .13), .9, .010, 'y-y+', long='y'); p.box('walnut', (x, .10, DECK + .14), (.18, .20, .18), .9, .012, 'y-')
        for s in (-1, 1):
            with p.push((x + s * .26, 2.44, DECK + .14), roll=s * -45): p.box('walnut', (0, 0, 0), (.62, .07, .08), .9, .008)
    p.box('walnut', ((X0 + X1) / 2, 2.72, DECK + .14), (X1 - X0, .16, .12), .9, .010)
    P = [(X0 - .1, 2.76, DECK - .15), (X1 + .1, 2.76, DECK - .15), (X1 + .1, 3.12, FZ), (X0 - .1, 3.12, FZ)]
    p.quad('planks_dark', *P, (0, 0, (X1 - X0) / 2, 1.25)); q = [(x, y - .05, z) for x, y, z in P]; p.quad('ceiling', q[3], q[2], q[1], q[0], (0, 0, (X1 - X0) / 2.4, 1.)); p.looks['ceiling'][-1][1][:] = (0, -.99, .14)
    p.quad('walnut', (X0 - .1, 2.71, DECK - .15), (X1 + .1, 2.71, DECK - .15), (X1 + .1, 2.77, DECK - .15), (X0 - .1, 2.77, DECK - .15), (0, 0, 40, .07))
    for x in np.arange(X0 + 1., X1, 1.9): p.lathe('glow_warm', [(.0001, -.045), (.022, -.035), (.028, -.018), (.020, .004), (.010, .014), (.0001, .015)], (x, 2.61, DECK + .02), 10, sharp=80)   # bulbs along the edge
    # the rooms' doors and windows
    for i, x in enumerate(rooms):
        p.box('enamel', (x - .75, 1.02, FZ - .02), (.92, 2.04, .05), 1, .004, 'z+')
        for y in (.55, 1.48): p.box('enamel', (x - .75, y, FZ - .05), (.62, .66, .02), 1, .006, 'z+')
        frame(p, (x - .75, 1.02, FZ), (.92, 2.04), 'z-', 'cream', .08, .06)
        p.lathe('brass', [(.0001, -.03), (.02, -.026), (.028, -.01), (.028, .01), (.02, .026), (.0001, .03)], (x - .40, 1.0, FZ - .085), 12, sharp=80)
        neon(p, 'brass', str(i + 1), (x - .75, 1.70, FZ - .06), .13, r=.008, off=.008)
        p.flat('screens', (x + .75, 1.45, FZ - .012), (1.30, 1.10), 'z-', screen(4 if i in (1, 4) else 5) if i != 2 else (.505, .505, .745, .995))
        frame(p, (x + .75, 1.45, FZ - .004), (1.30, 1.10), 'z-', 'cream', .08, .06)
        p.box('cream', (x + .75, 1.45, FZ - .03), (.045, 1.10, .03), 1, .004, 'z+')
        p.lathe('glow_warm', [(.05, 0), (.055, .05), (.045, .10), (.0001, .11)], (x, 2.12, FZ - .10), 14, sharp=80); p.box('iron', (x, 2.10, FZ - .07), (.05, .04, .14), 1, .006)
    for x in [*WINDOWS, 11.6, 15.0]:
        p.flat('screens', (x, 1.75, FZ - .012), (1.5, 1.35), 'z-', screen(4))
        frame(p, (x, 1.75, FZ - .004), (1.5, 1.35), 'z-', 'walnut', .10, .06)
        p.box('walnut', (x, 1.75, FZ - .03), (.05, 1.35, .03), .9, .004, 'z+'); p.box('walnut', (x, 1.75, FZ - .028), (1.5, .05, .03), .9, .004, 'z+')
    frame(p, (0, DOOR[2] / 2, FZ), (DOOR[1] - DOOR[0], DOOR[2]), 'z-', 'walnut', .13, .07)
    for s in (-1, 1):                                                       # the doors stand open, against the wall
        with p.push((s * (DOOR[1] + .13), 0, FZ - .06), yaw=0):
            x = s * .56
            p.box('walnut_red', (x, 1.24, -.03), (1.08, 2.46, .05), .9, .006, long='y')
            for y in (.62, 1.80): p.box('walnut', (x, y, -.062), (.78, .92, .02), .9, .008, 'z+', long='y')
            p.tube('brass', [(x + s * .42, 1.0, -.055), (x + s * .42, 1.0, -.10), (x + s * .42, 1.35, -.10), (x + s * .42, 1.35, -.055)], .010, 8)
    # the name over the door
    g = m.part('Sign')
    neon(g, 'glow_red', 'Lucky Six', (0, 4.35, FZ - .10), .80, face='scriptc', r=.022, off=.06)
    neon(g, 'glow_blue', 'SALOON', (5.6, 4.32, FZ - .10), .42, r=.016, off=.05); neon(g, 'glow_blue', 'CASINO', (-5.4, 4.32, FZ - .10), .42, r=.016, off=.05)
    # the tall sign at the road
    with g.push((11.5, LOT, -17)):
        for x in (-1.25, 1.25): g.box('iron', (x, 3.6, 0), (.20, 7.2, .20), 1, .01, 'y-')
        g.box('enamel', (0, 6.1, 0), (3.3, 1.5, .42), 1, .05); g.box('cream', (0, 4.45, 0), (2.9, 1.35, .30), 1, .03)
        for f, s in (('z-', -1), ('z+', 1)):
            neon(g, 'glow_red', 'Lucky Six', (0, 6.32, s * .215), .62, f, 'scriptc', .020, .05); neon(g, 'glow_warm', 'MOTEL', (0, 5.68, s * .215), .30, f, r=.015, off=.05)
            g.flat('screens', (0, 4.45, s * .156), (2.7, 1.2), f, screen(7))
        g.tube('glow_warm', [(-1.62, 5.36, -.23), (1.62, 5.36, -.23)], .012, 6); g.tube('glow_warm', [(-1.62, 6.84, -.23), (1.62, 6.84, -.23)], .012, 6)
    # the ground, logs along the lot, cactuses, and far away the hills
    e = m.part('Ground')
    c = np.linspace(-90, 90, 46)
    R = np.random.default_rng(3)
    def high(x, z):
        far = max(max(X0 - 3 - x, x - X1 - 4, 0), max(-25 - z, z - 14, 0))
        return LOT + min(far * .035, 1.6) * (1 + .6 * math.sin(x * .21 + z * .13) + .35 * math.sin(x * .47 - z * .31))
    e.sheet('sand', np.array([[(x, high(x, z), z) for x in c] for z in c - 6]), uv=np.array([[(x / 3.1, z / 3.1) for x in c] for z in c]))
    if e.looks['sand'][-1][1][:, 1].sum() < 0: e.looks['sand'][-1][1][:] *= -1
    f = m.part('Fence')
    line = [(X0 - 1.5, .5), (X0 - 1.5, -24.0), (X1 + 2.5, -24.0), (X1 + 2.5, .5)]
    for (ax, az), (bx, bz) in zip(line, line[1:]):
        long = math.hypot(bx - ax, bz - az); k = round(long / 2.6)
        for i in range(k + 1):
            x, z = ax + (bx - ax) * i / k, az + (bz - az) * i / k
            f.box('planks_dark', (x, .42, z), (.14, 1.16, .14), 2., .012, 'y-', long='y')
        a = -math.degrees(math.atan2(bz - az, bx - ax))
        for y in (.42, .82):
            with f.push(((ax + bx) / 2, y, (az + bz) / 2), yaw=a): f.box('planks_dark', (0, 0, -.085), (long, .11, .045), 2., .008)
    for x, z, k in [(-20, -28, 1.2), (3, -29, 1.), (24, -9, 1.35), (-33, -12, 1.1), (22, -30, .9), (-8, -33, 1.4), (30, 4, 1.)]:
        y = high(x, z) - .1
        for path, r in [([(0, 0, 0), (0, 1.2, 0), (0, 2.5, 0), (0, 3.0, 0), (0, 3.15, 0)], [.20, .22, .20, .14, .03]), ([(0, 1.1, 0), (.42, 1.15, 0), (.60, 1.35, 0), (.62, 2.0, 0), (.62, 2.25, 0)], [.11, .13, .14, .12, .03]), ([(0, 1.5, 0), (-.40, 1.55, .05), (-.56, 1.75, .05), (-.57, 2.3, .05), (-.57, 2.5, .05)], [.10, .12, .125, .11, .03])]:
            f.tube('cactus', [(x + a * k, y + b * k, z + c_ * k) for a, b, c_ in path], [q * k for q in r], 12)
    far = m.part('Hills')
    a = np.linspace(0, TAU, 181); base = 170.
    h = np.array([5 + 9 * max(0, math.sin(t * 5 + 1)) ** .35 * (math.sin(t * 5 + 1) > 0) + 7 * (math.sin(t * 9 + 2.2) > .35) + 2 * math.sin(t * 13) for t in a]); h[-1] = h[0]
    far.sheet('mesa', np.array([[(math.cos(t) * base * k, y, math.sin(t) * base * k) for t, y in zip(a, hh)] for k, hh in ((1., np.full(181, -4.)), (1.03, h * .6), (1.05, h), (1.2, h))]))
    q = far.looks['mesa'][-1]
    if (q[1][:, 0] * q[0][:, 0] + q[1][:, 2] * q[0][:, 2]).sum() > 0: q[1][:] *= -1
    return m


ALL = {'roulette_table': roulette_table, 'roulette_wheel': roulette_wheel, 'blackjack_table': blackjack_table, 'poker_table': poker_table, 'chair': chair, 'stool': stool, 'saloon': saloon, 'hall': hall, 'counter': counter, 'shelves': shelves,
       'bar': bar, 'stage': stage, 'lamp': lambda: lamp('hub_lamp', 0), 'lamp_long': lambda: lamp('hub_lamp_long', .62), 'small': small_things, 'outside': outside}
if __name__ == '__main__':
    if not ONLY or 'pictures' in ONLY: pictures()
    for n, f in ALL.items():
        if ONLY and n not in ONLY: continue
        for m in (f() if n == 'small' else [f()]): print(f'{m.name}: {m.write(OUT, LOOKS)} triangles')
