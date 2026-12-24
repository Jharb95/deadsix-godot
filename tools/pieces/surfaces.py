"""
The other surfaces of the level builder: road, sidewalk, concrete, floor tiles and dirt.
  python3 tools/pieces/surfaces.py <folder with the scans> assets/surfaces [asphalt sidewalk concrete tiles dirt treadplate labtiles steel road_paint chain_link trims patches]
Road:     "Asphalt 02" (Rob Tuytel), a real cracked road.
Sidewalk: "Concrete floor 03" (Matterfield and Rob Tuytel), real brushed concrete, cut into slabs with tooled edges.
Dirt:     "Forest ground 03" (Rob Tuytel). All from Poly Haven, CC0.
Concrete and tiles are painted by numbers: the marks real ones have, at the size they really are.
"""
import sys, glob
import numpy as np
from PIL import Image
from scipy import ndimage as nd

src, out = sys.argv[1:3]
wrap = {"mode": "wrap"}


def scan(name, size, mode="RGB"):
    return np.asarray(Image.open(glob.glob(f"{src}/{name}.[jp]*g")[0]).convert(mode).resize((size, size), Image.LANCZOS)).astype(np.float32) / 255


def cloud(n, slope, seed, lo=1, hi=None, stretch=(1, 1), small=None):
    """Soft noise that repeats without a seam. slope: how much stronger the big shapes are. Mean 0, spread 1."""
    m = small or n
    r = np.random.default_rng(seed)
    fy = (np.fft.fftfreq(m) * m)[:, None] * stretch[1]
    fx = (np.fft.rfftfreq(m) * m)[None] * stretch[0]
    k = np.sqrt(fx * fx + fy * fy)
    k[0, 0] = 1
    s = np.fft.rfft2(r.standard_normal((m, m), np.float32)) * k ** -slope * (k >= lo) * (k < (hi or m))
    a = np.fft.irfft2(s, (m, m)).astype(np.float32)
    a = (a - a.mean()) / a.std()
    if m != n:
        p = 8
        a = np.pad(a, p, mode="wrap")
        k = n // m
        a = np.array(Image.fromarray(a).resize((a.shape[1] * k, a.shape[0] * k), Image.BICUBIC))[p * k:-p * k, p * k:-p * k]
    return a


def step(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def normal(h, strength):
    """h: height in pixels' worth; + is towards you."""
    x = -nd.sobel(h, 1, **wrap) / 8 * strength
    y = nd.sobel(h, 0, **wrap) / 8 * strength
    l = np.sqrt(x * x + y * y + 1)
    return np.stack([np.uint8(np.clip(v / l * 127.5 + 128, 0, 255)) for v in (x, y, np.ones_like(x))], -1)


def save(name, col, nor, ao, rough, q=90, metal=None):
    Image.fromarray(np.uint8(np.clip(col, 0, 1) * 255 + .5)).save(f"{out}/{name}_albedo.jpg", quality=q)
    Image.fromarray(nor).save(f"{out}/{name}_normal.jpg", quality=q)
    o = np.stack([np.uint8(np.clip(v, 0, 1) * 255) for v in (ao, rough, np.zeros_like(ao) if metal is None else metal)], -1)
    n = min(2048, o.shape[0])
    Image.fromarray(o).resize((n, n), Image.LANCZOS).save(f"{out}/{name}_orm.jpg", quality=88)
    print(name, "done", flush=True)


def pebbly(lum, fine=1.0, broad=2.5):
    """A guess at the height of a stony surface from its picture: stones stand up, gaps are dark."""
    d = lum - nd.gaussian_filter(lum, 24, **wrap)
    return nd.gaussian_filter(d, .8, **wrap) * fine + nd.gaussian_filter(d, 3.0, **wrap) * broad


def asphalt():
    c = scan("asphalt02_dif", 4096)
    lum = c @ np.array([.35, .5, .15], np.float32)
    ro = scan("asphalt02_rou", 4096, "L")
    h = pebbly(lum, 7, 16)
    crack = step(ro - nd.gaussian_filter(ro, 40, **wrap), .10, .22) * (nd.gaussian_filter(lum, 3, **wrap) < .22)
    h -= nd.gaussian_filter(crack.astype(np.float32), 3, **wrap) * 5
    ao = 1 - .8 * step(-(lum - nd.gaussian_filter(lum, 10, **wrap)), .03, .16)
    save("asphalt", c * .92, normal(h, 1.0), ao, .62 + .36 * ro)


def sidewalk():
    N = 4096
    base = scan("cfloor3_dif", N // 2)
    grey = (base @ np.array([.35, .5, .15], np.float32))[..., None]
    base = grey + (base - grey) * .42                    # the pebbles keep a little of their color
    base = base / base.mean() * np.array([.485, .472, .445], np.float32)
    col = np.empty((N, N, 3), np.float32)
    h = np.empty((N, N), np.float32)
    H = N // 2
    turn = [lambda a: a, lambda a: a[:, ::-1], lambda a: a[::-1], lambda a: a[::-1, ::-1]]
    for i, tone in enumerate((1.0, .93, 1.05, .97)):
        y, x = divmod(i, 2)
        s = turn[i](base) * tone
        col[y * H:y * H + H, x * H:x * H + H] = s
        h[y * H:y * H + H, x * H:x * H + H] = pebbly(s @ np.array([.35, .5, .15], np.float32), 5, 9)
    # joints pressed in with an edging tool: a smooth border, then a rounded groove
    g = np.abs((np.arange(N) + H / 2) % H - H / 2).astype(np.float32)
    wob = cloud(N, 1.6, 4, 3, 200, small=1024) * 1.2
    d = np.minimum(g[None] + wob, g[:, None] + wob)
    groove = 1 - step(d, 2.5, 9)
    border = 1 - step(d, 62, 70)
    smooth = nd.uniform_filter(col, (9, 9, 0), **wrap)
    col += (smooth * 1.06 - col) * (border * .75)[..., None]
    h = h * (1 - .75 * border) - groove * 16 - 2.0 * border
    # cracks wander across two of the slabs
    crack = np.zeros((N, N), np.float32)
    r = np.random.default_rng(11)
    for x0, y0, x1, y1 in ((60, 1500, 1980, 420), (2700, 4090, 3420, 2052), (1130, 960, 1400, 60)):
        t = np.linspace(0, 1, 1500)
        w = np.cumsum(r.standard_normal(1500)); w -= t * w[-1]; w *= 2.6
        dx, dy = x1 - x0, y1 - y0
        l = np.hypot(dx, dy)
        px, py = x0 + dx * t - dy / l * w, y0 + dy * t + dx / l * w
        for k in range(3):
            crack[np.clip(py + k % 2, 0, N - 1).astype(int), np.clip(px + k // 2, 0, N - 1).astype(int)] = 1
    crack = np.clip(nd.gaussian_filter(nd.maximum_filter(crack, 3), 1.1) * 1.5, 0, 1)
    h -= crack * 9
    # years of feet, gum and leaks
    big = cloud(N, 1.5, 21, 1, 300, small=1024)
    stain = step(cloud(N, 1.7, 5, 2, 400, small=1024), .8, 1.9)
    col *= (1 + .055 * big - .22 * stain)[..., None]
    gum = np.zeros((N, N), np.float32)
    yy, xx = np.mgrid[-40:41, -40:41]
    for _ in range(46):
        a, b, rr, s = r.integers(60, N - 60), r.integers(60, N - 60), r.uniform(9, 17), r.uniform(.7, 1.35)
        blob = 1 - step(np.hypot(xx, yy * s) + 2.5 * np.sin(3 * np.arctan2(yy, xx) + rr), rr - 2, rr + 2)
        gum[a - 40:a + 41, b - 40:b + 41] = np.maximum(gum[a - 40:a + 41, b - 40:b + 41], blob * r.uniform(.55, 1))
    col += (np.array([.17, .165, .16], np.float32) - col) * (gum * .72)[..., None]
    h = h * (1 - .8 * gum) + gum * 2.2
    dark = np.maximum(groove * .72, crack * .85)
    col += (np.array([.13, .115, .095], np.float32) - col) * dark[..., None]
    moss = groove * step(cloud(N, 1.4, 8, 3, 400, small=1024), .3, 1.4)
    col += (np.array([.16, .20, .075], np.float32) - col) * (moss * .7)[..., None]
    save("sidewalk", col, normal(h, 1.0), 1 - .75 * dark, .90 - .10 * gum + 0 * h, 90)


def concrete():
    """Poured wall: 2 m plywood forms, tie holes, air bubbles, the pale and dark clouds of real cement."""
    N = 4096                         # 4 m
    mm = N / 4000
    c1 = cloud(N, 1.45, 1, 1, 500, small=1024)
    c2 = cloud(N, 1.0, 2, 4, 1000, stretch=(1, .35), small=2048)
    fine = cloud(N, .35, 3, 100)
    tone = 1 + .060 * c1 + .035 * c2 + .022 * fine
    H = N // 2
    r = np.random.default_rng(5)
    for y in range(2):
        for x in range(2):
            tone[y * H:y * H + H, x * H:x * H + H] *= (1.02, .955, .975, 1.035)[y * 2 + x]
    # every form leaked a little along its edges
    g = np.abs((np.arange(N) + H / 2) % H - H / 2).astype(np.float32)
    wob = cloud(N, 1.8, 9, 2, 300, small=1024) * 1.4
    dv, dh = g[None] + wob, g[:, None] + wob
    d = np.minimum(dv, dh)
    seam = 1 - step(d, 1.2, 4)
    fin = np.exp(-((d - 6) / 4.0) ** 2) * step(cloud(N, 1.2, 12, 6, 400, small=1024), .2, 1.3)
    leak = np.exp(-d / (34 * mm)) * step(cloud(N, 1.3, 14, 3, 400, small=1024), -.4, 1.5)
    tone *= 1 - .16 * leak
    h = c2 * .5 + fine * .10 - seam * 7 + fin * 6
    dark = seam * .55
    # wood grain of the plywood, barely there
    grain = cloud(N, .9, 17, 8, 900, stretch=(.05, 1), small=2048)
    tone *= 1 + .014 * grain
    h += grain * .10
    # air bubbles
    holes = np.zeros((N, N), np.float32)
    many = r.random((N, N)) < 1.15e-4
    dens = cloud(N, 1.3, 30, 2, 60, small=512)
    many &= dens > r.normal(0, .8, (N, N))
    ys, xs = np.nonzero(many)
    yy, xx = np.mgrid[-14:15, -14:15]
    for a, b in zip(ys, xs):
        if 15 < a < N - 15 and 15 < b < N - 15:
            rr = min(9.5, .9 + r.exponential(1.5))
            s = r.uniform(.65, 1.0)
            v = 1 - step(np.hypot(xx * s, yy), rr - .8, rr + .8)
            q = holes[a - 14:a + 15, b - 14:b + 15]
            np.maximum(q, v, out=q)
    # tie holes, four to a form, patched with mortar or left open
    yy, xx = np.mgrid[-60:61, -60:61]
    rad = np.hypot(xx, yy)
    patch = np.zeros((N, N), np.float32)
    for y in range(2):
        for x in range(2):
            for a in (.25, .75):
                for b in (.25, .75):
                    cy, cx = int((y + a) * H), int((x + b) * H)
                    s = np.s_[cy - 60:cy + 61, cx - 60:cx + 61]
                    if r.random() < .45:
                        holes[s] = np.maximum(holes[s], 1 - step(rad, 11, 13))
                        h[s] -= 16 * (1 - step(rad, 9, 14))
                    else:
                        k = 1 - step(rad + 2 * np.sin(5 * np.arctan2(yy, xx)), 14, 17)
                        patch[s] = np.maximum(patch[s], k)
                        h[s] -= 3 * np.exp(-((rad - 15) / 2) ** 2)
                    h[s] -= 1.5 * np.exp(-((rad - 27) / 2.5) ** 2)
                    tone[s] *= 1 - .10 * np.exp(-((rad - 27) / 4) ** 2)
    # rain runs down from them
    runs = np.zeros(N, np.float32)
    drip = step(cloud(N, 1.1, 41, 6, 500, stretch=(1, 14), small=2048), 1.3, 3.0)
    tone *= 1 - .16 * drip
    # thin cracks
    crack = np.zeros((N, N), np.float32)
    for x0, y0, x1, y1 in ((400, 2060, 1500, 3700), (3000, 30, 2500, 1500), (1500, 3700, 1420, 4080)):
        t = np.linspace(0, 1, 2600)
        w = np.cumsum(r.standard_normal(2600)); w -= t * w[-1]; w *= 1.5
        l = np.hypot(x1 - x0, y1 - y0)
        px, py = x0 + (x1 - x0) * t - (y1 - y0) / l * w, y0 + (y1 - y0) * t + (x1 - x0) / l * w
        crack[np.clip(py, 0, N - 1).astype(int), np.clip(px, 0, N - 1).astype(int)] = 1
    crack = np.clip(nd.gaussian_filter(crack, 1.0) * 2.6, 0, 1)
    h -= holes * 5 + crack * 5
    dark = np.maximum(np.maximum(dark, holes * .72), crack * .75)
    col = np.array([.470, .458, .432], np.float32) * tone[..., None]
    warm = step(cloud(N, 1.6, 51, 1, 200, small=1024), .6, 2.2)
    col *= 1 - warm[..., None] * np.array([.02, .06, .13], np.float32)
    col *= 1 + (patch * .10)[..., None]
    col += (np.array([.12, .11, .10], np.float32) - col) * dark[..., None]
    save("concrete", col, normal(nd.gaussian_filter(h, .7, **wrap), .8), 1 - .7 * dark, .84 + .03 * c1 + .02 * fine, 90)


def tiles():
    """Old shop floor: half-meter stone tiles, waxed once, worn dull where people walked, some of them cracked."""
    N, k = 4096, 4                   # 2 m, 4 x 4 tiles
    T = N // k
    r = np.random.default_rng(8)
    vein = cloud(N, 1.25, 1, 2, 1200, small=2048)
    ridge = 1 - np.abs(cloud(N, 1.35, 2, 2, 500, stretch=(1, .55), small=1024))
    pits = step(cloud(N, .6, 6, 40, 1400, stretch=(.35, 1), small=2048), 2.0, 2.7)
    col = np.empty((N, N, 3), np.float32)
    h = np.zeros((N, N), np.float32)
    a, b = np.array([.60, .545, .455], np.float32), np.array([.42, .355, .275], np.float32)
    f = np.clip(.42 + .17 * vein - .30 * step(ridge, .82, 1.0), 0, 1)
    sheen = np.empty((N, N), np.float32)
    for y in range(k):
        for x in range(k):
            s = np.s_[y * T:y * T + T, x * T:x * T + T]
            oy, ox = r.integers(0, N, 2)
            q = np.roll(f, (oy, ox), (0, 1))[s] if (x + y) % 2 else np.roll(f, (oy, ox), (0, 1)).T[s]
            col[s] = (b + (a - b) * q[..., None]) * r.uniform(.90, 1.06)
            gx, gy = r.normal(0, .0035, 2)          # no two lie exactly level
            yy, xx = np.mgrid[:T, :T]
            h[s] = xx * gx + yy * gy
            sheen[s] = r.uniform(-.03, .05)
    g = np.abs((np.arange(N) + T / 2) % T - T / 2).astype(np.float32)
    d = np.minimum(g[None], g[:, None]) + cloud(N, 1.0, 9, 20, 700, small=2048) * .9
    gap = 1 - step(d, 4.5, 7)
    lip = 1 - step(d, 7, 14)
    crack = np.zeros((N, N), np.float32)
    for x0, y0, x1, y1 in ((1024, 300, 2040, 800), (1600, 580, 1740, 20), (2080, 3070, 2900, 4090), (30, 2500, 1020, 2320)):
        t = np.linspace(0, 1, 2000)
        w = np.cumsum(r.standard_normal(2000)); w -= t * w[-1]; w *= .8
        l = np.hypot(x1 - x0, y1 - y0)
        crack[np.clip(y0 + (y1 - y0) * t + (x1 - x0) / l * w, 0, N - 1).astype(int), np.clip(x0 + (x1 - x0) * t - (y1 - y0) / l * w, 0, N - 1).astype(int)] = 1
    crack = np.clip(nd.gaussian_filter(crack, 1.1) * 3, 0, 1)
    dirt = step(cloud(N, 1.5, 12, 1, 400, small=1024), .1, 2.0)
    scuff = step(np.abs(cloud(N, 1.0, 14, 8, 900, stretch=(.12, 1), small=2048)), 2.3, 3.2)
    col *= (1 - .20 * dirt - .10 * scuff)[..., None]
    dark = np.maximum(np.maximum(crack * .8, pits * .5), lip * .25)
    col += (np.array([.15, .125, .10], np.float32) - col) * dark[..., None]
    grout = np.array([.235, .215, .185], np.float32) * (1 + .12 * cloud(N, .5, 15, 60, small=2048))[..., None]
    col += (grout - col) * gap[..., None]
    h2 = -gap * 9 - lip * 2 - crack * 4 - pits * 2.5 + .10 * vein
    n = normal(h2, .9).astype(np.float32)
    gx, gy = np.gradient(h, axis=1), np.gradient(h, axis=0)
    ok = (np.abs(gx) < .02) & (np.abs(gy) < .02)
    n[..., 0] -= gx * ok * 127; n[..., 1] += gy * ok * 127
    save("tiles", col, np.uint8(np.clip(n, 0, 255)), 1 - .7 * np.maximum(gap, crack), .30 + sheen + .30 * dirt + .22 * scuff + .5 * gap + .02 * vein, 90)


def dirt():
    c = scan("ground_diff", 2048)
    lum = (c @ np.array([.35, .5, .15], np.float32))[..., None]
    c = lum + (c - lum) * .75
    n = np.uint8(scan("ground_nor", 2048) * 255)
    save("dirt", c * .85, n, scan("ground_ao", 2048, "L"), scan("ground_rough", 2048, "L"))


def treadplate():
    """Steel tread plate: raised diamonds at right angles, worn bright on top, rust and grease in between, 1 m sheets."""
    N = 2048                         # 2 m
    p = N / 32                       # diamonds are 62 mm apart
    y, x = np.mgrid[:N, :N].astype(np.float32)
    h = np.zeros((N, N), np.float32)
    for k in (0, 1):
        # on a grid turned 45 degrees every second diamond is turned the other way
        a, b = x + k * p / 2, y + k * p / 2
        a, b = (a + p / 2) % p - p / 2, (b + p / 2) % p - p / 2
        u, v = ((a + b), (a - b)) if k else ((a - b), (a + b))
        u, v = u / np.sqrt(2), v / np.sqrt(2)
        h = np.maximum(h, step(1 - (np.abs(u) / (p * .33)) ** 1.6 - np.abs(v) / (p * .115), 0, .45))
    d = np.minimum(np.abs((x + N / 4) % (N / 2) - N / 4), np.abs((y + N / 4) % (N / 2) - N / 4))
    seam = 1 - step(d, 1.2, 2.6)
    h *= step(d, 5, 9)
    big, mid = cloud(N, 1.5, 3, 1, 300, small=1024), cloud(N, 1.1, 4, 6, 900)
    scr = step(np.abs(cloud(N, .9, 6, 20, 900, stretch=(.08, 1))), 2.2, 3.2) + step(np.abs(cloud(N, .9, 7, 20, 900, stretch=(1, .1))), 2.4, 3.4)
    rust = step(big + .7 * mid, 1.5, 3.2) * (1 - .8 * h)
    grime = (1 - h) * step(mid + .8 * big, -1.2, 1.6) * .75
    col = np.array([.50, .495, .48], np.float32) * (1 + .05 * mid + .16 * h + .10 * scr)[..., None]
    col += (np.array([.20, .185, .165], np.float32) - col) * grime[..., None]
    col += (np.array([.27, .165, .105], np.float32) - col) * (rust * .7)[..., None]
    col += (np.array([.05, .045, .04], np.float32) - col) * seam[..., None]
    for sx in (.02, .48, .52, .98):                       # countersunk screws at the corners
        for sy in (.02, .48, .52, .98):
            r = np.hypot(x - sx * N, y - sy * N)
            ring = np.exp(-((r - 9) / 1.3) ** 2)
            h = np.where(r < 11, 0, h) - ring * .5
            col *= (1 - .6 * ring)[..., None]
    save("treadplate", col, normal(h * 3.6 - seam * 3 + .04 * mid, .9), 1 - .5 * grime - .4 * seam, .34 - .10 * h + .30 * grime + .5 * rust + .03 * mid, 90, .55 * np.clip(1 - rust - grime * .6 - seam, 0, 1))


def labtiles():
    """Raised computer-room floor: half-meter steel tiles with speckled laminate, black edge strips, a few with air slots."""
    N = 4096                         # 4 m, 8 x 8 tiles
    T = N // 8
    r = np.random.default_rng(3)
    speck = cloud(N, .25, 5, 200)
    grain = cloud(N, .6, 6, 60, 1500, small=2048)
    col = np.array([.60, .605, .595], np.float32) * (1 + .035 * grain)[..., None]
    col *= (1 - .30 * step(speck, 1.7, 2.6) + .10 * step(-speck, 1.9, 2.7))[..., None]
    h = .06 * grain
    sheen = np.empty((N, N), np.float32)
    yy, xx = np.mgrid[:T, :T].astype(np.float32)
    slot = np.zeros((T, T), np.float32)                  # perforated tile: rows of slots
    a, b = (xx - 40) % 36 - 18, (yy - 46) % 84 - 42
    q = np.maximum(np.abs(a) - 6, np.hypot(a, np.maximum(np.abs(b) - 26, 0)) - 6)
    slot = (1 - step(q, -1, 1)) * (xx > 40) * (xx < T - 40) * (yy > 46) * (yy < T - 46)
    holes = np.zeros((N, N), np.float32)
    for y in range(8):
        for x in range(8):
            s = np.s_[y * T:y * T + T, x * T:x * T + T]
            col[s] *= r.uniform(.93, 1.04)
            sheen[s] = r.uniform(-.04, .05)
            if (x, y) in ((2, 1), (3, 1), (6, 5), (6, 6)):
                holes[s] = slot
    g = np.abs((np.arange(N) + T / 2) % T - T / 2).astype(np.float32)
    d = np.minimum(g[None], g[:, None])
    gap, strip = 1 - step(d, 1.2, 2.4), 1 - step(d, 7, 8.5)
    dirt = step(cloud(N, 1.5, 12, 1, 500, small=1024), .2, 2.1)
    path = step(cloud(N, 1.3, 13, 2, 700, small=1024), .7, 2.4)
    scuff = step(np.abs(cloud(N, 1.0, 14, 8, 900, stretch=(.10, 1), small=2048)), 2.4, 3.3)
    heel = step(cloud(N, 1.2, 15, 24, 700, stretch=(1, .3), small=2048), 2.4, 3.3)
    col *= (1 - .22 * dirt - .10 * path)[..., None]
    col += (np.array([.17, .165, .16], np.float32) - col) * (np.maximum(scuff * .30, heel * .65))[..., None]
    col += (np.array([.075, .075, .078], np.float32) - col) * (strip * .92)[..., None]
    col *= (1 - .97 * np.maximum(gap, holes))[..., None]
    save("labtiles", col, normal(h - 6 * gap - 9 * holes - .8 * strip, .8), 1 - .8 * np.maximum(gap, holes), .30 + sheen + .30 * dirt + .22 * scuff + .15 * strip + .5 * holes, 90)


def steel():
    """Black painted steel for rails, posts and brackets: brush marks, chips down to rust."""
    N = 1024                         # 1 m
    a, b, c = cloud(N, 1.2, 1, 2), cloud(N, .9, 2, 8), cloud(N, .8, 3, 30)
    chip = step(a * .5 + b * .8 + c * .5, 1.9, 2.1)
    bleed = step(a * .5 + b * .8 + c * .2, 1.1, 2.1)
    col = np.array([.125, .13, .135], np.float32) * (1 + .08 * b + .05 * c)[..., None]
    col += (np.array([.21, .12, .07], np.float32) - col) * (bleed * .5)[..., None]
    col += ((np.array([.36, .19, .10], np.float32) * (1 + .25 * c)[..., None]) - col) * chip[..., None]
    save("steel", col, normal(.35 * c + .3 * b - 2.2 * chip, .8), 1 - .3 * chip, .46 + .05 * b + .4 * chip + .2 * bleed)


def road_paint():
    """One worn white line, 2.4 m x 16 cm, thick thermoplastic paint with holes worn through it (see-through picture)."""
    W, H = 1536, 128
    a = cloud(2048, 1.2, 1, 4, small=1024)[:H, :W]
    b = cloud(2048, .55, 2, 60)[:H, :W]
    y, x = np.mgrid[:H, :W].astype(np.float32)
    edge = np.minimum(np.minimum(x, W - 1 - x), np.minimum(y, H - 1 - y))
    solid = step(edge + 1.6 * a + .8 * b, 5, 7) * (1 - step(a * .75 + b * .8, 1.15, 1.35))
    lines = np.zeros((H, W), np.float32)
    for k, x0 in enumerate((210, 520, 930, 1290)):          # it cracks across
        w = np.cumsum(np.random.default_rng(k).standard_normal(H)) * .9
        lines += np.exp(-((x - x0 - w[:, None]) / 1.3) ** 2)
    solid *= 1 - step(lines, .4, .7)
    col = np.array([.74, .73, .68], np.float32) * (1 + .05 * a + .07 * b)[..., None]
    col *= (1 - .28 * step(a, .1, 1.8))[..., None]
    im = np.dstack([np.clip(col, 0, 1), solid])
    Image.fromarray(np.uint8(im * 255 + .5)).save(f"{out}/road_paint.png")
    print("road_paint done")


def chain_link():
    """Chain link fence: 4 mm galvanized wire woven into 50 mm diamonds, 20 cm of it (see-through picture)."""
    N = 512
    y, x = np.mgrid[:N, :N].astype(np.float32) / N * 4        # in diamonds
    out_a, out_c, out_h = np.zeros((N, N), np.float32), np.zeros((N, N), np.float32), np.full((N, N), -9, np.float32)
    for k, q in ((0, x + y), (1, x - y)):
        t = (x - y if k == 0 else x + y)
        d = (q + .5) % 1 - .5
        wire = .056
        top = np.cos(t * np.pi + np.floor(q + .5) * np.pi) * (1 if k == 0 else -1)      # over one, under the next
        inside = np.abs(d) < wire
        h = np.sqrt(np.clip(1 - (d / wire) ** 2, 0, 1)) + top * .8
        win = inside & (h > out_h)
        out_h[win] = h[win]
        out_a = np.maximum(out_a, 1 - step(np.abs(d), wire * .75, wire * 1.15))
        shade = .30 + .34 * np.sqrt(np.clip(1 - (d / wire) ** 2, 0, 1)) + .10 * top
        out_c[win] = shade[win]
    spots = step(cloud(N, 1.1, 5, 2), .8, 2.2)
    col = out_c[..., None] * np.array([.98, 1.0, 1.02], np.float32)
    col += (np.array([.27, .15, .08], np.float32) - col) * (spots * .7)[..., None]
    col[out_h < -5] = (.36, .35, .34)
    Image.fromarray(np.uint8(np.clip(np.dstack([col, out_a]), 0, 1) * 255 + .5)).save(f"{out}/chain_link.png")
    print("chain_link done")


def trims():
    """The two pictures all moldings, sills, curbs and doors of the city are cut from: same bands in the same places
    as the old hand-painted ones, but of weathered stone, concrete, painted steel and dark wood."""
    N, old = 2048, out + "/../downtown/"
    def rows(name, mode="RGB"):
        a = np.asarray(Image.open(old + name).convert(mode)).astype(np.float32) / 255
        a = np.median(a, axis=1, keepdims=True)                              # what each row is, without its blotches
        return np.repeat(a, N // a.shape[0], 0) * np.ones((1, N, 1), np.float32)
    con = scan("cfloor3_dif", N)
    con = (con @ np.array([.35, .5, .15], np.float32))
    con = con / nd.gaussian_filter(con, 120, **wrap)
    big, mid, fine = cloud(N, 1.5, 61, 2, 300, small=1024), cloud(N, 1.1, 62, 6, 900), cloud(N, .5, 63, 80)
    drip = step(cloud(N, 1.1, 64, 6, 700, stretch=(1, 14)), .9, 2.8)
    rust = step(big * .6 + mid * .8, 1.5, 2.3)
    for new, name in (("trim_concrete", "T_MetalConcrete"), ("trim_stone", "T_Trim")):
        c, o = rows(name + "_BaseColor.png"), rows(name + "_ORM.png")
        n = rows(name + "_Normal.png") * 2 - 1
        lum = c.mean(-1, keepdims=True)
        stone = (lum[..., 0] > .33)[..., None].astype(np.float32)
        if name == "T_Trim":                                                  # yellow plaster becomes limestone
            shade = lum / np.median(lum[lum > .33])
            c = stone * shade * np.array([.62, .585, .52], np.float32) + (1 - stone) * c * .62
        else:
            shade = lum / np.median(lum[lum > .33])
            c = stone * shade * np.array([.50, .485, .455], np.float32) + (1 - stone) * lum * np.array([.62, .64, .66], np.float32)
        tone = con * (1 + .05 * big + .03 * mid)
        a = c * tone[..., None] * (1 - .28 * drip)[..., None]
        b = c * (1 + .05 * mid + .05 * fine)[..., None]
        if name != "T_Trim":
            b += (np.array([.24, .125, .07], np.float32) * (1 + .15 * fine)[..., None] - b) * (rust * .85)[..., None]
        col = stone * a + (1 - stone) * b
        st = stone[..., 0]
        h = st * pebbly(np.clip(con * .45, 0, 1), 5, 9) + (1 - st) * (.25 * fine - 1.2 * rust * (name != "T_Trim"))
        d = normal(h, 1.0).astype(np.float32) / 127.5 - 1
        n[..., :2] += d[..., :2]
        n /= np.linalg.norm(n, axis=-1, keepdims=True)
        save(new, col, np.uint8(np.clip(n * 127.5 + 128, 0, 255)), o[..., 0], st * (.82 + .03 * mid) + (1 - st) * (.48 + .35 * rust + .04 * mid), 90)


def patches():
    """Four kinds of soft noise that maps/materials/surface.gdshader lays over everything."""
    n = [cloud(512, s, 70 + i, 1, 120) for i, s in enumerate((1.6, 1.5, 1.2, 1.7))]
    Image.fromarray(np.uint8(np.clip(np.dstack(n) * .17 + .5, 0, 1) * 255)).save(f"{out}/patches.png")
    print("patches done")


for w in sys.argv[3:] or ["asphalt", "sidewalk", "concrete", "tiles", "dirt", "treadplate", "labtiles", "steel", "road_paint", "chain_link", "trims", "patches"]:
    globals()[w]()
