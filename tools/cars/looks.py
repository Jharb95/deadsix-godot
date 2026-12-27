"""The pictures the cars share: the small looks and the tire (like tools/vehicles/looks.py, plus a row of its own), the repeating
cloths of the cabin, and one sheet with the instruments.      python3 tools/cars/looks.py <folder>"""
import importlib.util, math, os, sys
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter
HERE = os.path.dirname(os.path.abspath(__file__)); import parts                    # adds its row to TILES
sys.modules["parts"] = parts.V; sys.path.insert(1, HERE + "/../vehicles")
_s = importlib.util.spec_from_file_location("vehicle_looks", HERE + "/../vehicles/looks.py"); L = importlib.util.module_from_spec(_s); _s.loader.exec_module(L) ; sys.modules["parts"] = parts
L.LOOK.update(caliper_red=((150, 10, 14), .32, .1), rim_dark=((74, 76, 80), .34, .7), rim_gray=((118, 121, 126), .28, .85), lip=((226, 228, 230), .34, .55), disc=((120, 118, 116), .32, .95), belt=((24, 24, 26), .8, 0), stitch=((120, 118, 112), .8, 0), vent=((12, 12, 13), .55, 0),
              black=((17, 17, 18), .55, 0), under=((9, 9, 9), .9, 0), red_back=((120, 6, 8), .22, .2), liner=((60, 59, 57), .95, 0), alloy=((190, 192, 195), .22, .95), amber_back=((210, 92, 14), .25, .05))
L.LOOK.update({"flute": ((176, 184, 192), .16, .35), "red_rib": ((150, 7, 10), .20, .15), "amber_rib": ((214, 92, 12), .22, .05), "clear_rib": ((205, 210, 214), .16, .30), "brass": ((150, 112, 52), .35, .9), "heater": ((92, 52, 30), .5, .3), "knurl": ((30, 30, 32), .5, 0), "smoke_rib": ((74, 77, 82), .22, .6)})
L.ALPHA.update(glass=120, glass_dark=190, lens_red=60); W = 1024
FONT = lambda n: L.font(n)


def dial(d, x, y, r, lo, hi, step, minor, at, red=None, unit="", color=(232, 234, 236)):
    """A round gauge from 7 o'clock to 5 o'clock."""
    a = lambda v: math.radians(135 + 270 * (v - lo) / (hi - lo)); d.ellipse((x - r, y - r, x + r, y + r), fill=(9, 9, 10), outline=(48, 49, 52), width=max(2, int(r * .035)))
    if red: d.arc((x - r * .93, y - r * .93, x + r * .93, y + r * .93), math.degrees(a(red)), math.degrees(a(hi)), fill=(205, 30, 20), width=int(r * .07))
    v = lo
    while v <= hi + 1e-6:
        big = abs((v - lo) / step - round((v - lo) / step)) < 1e-6; c, s = math.cos(a(v)), math.sin(a(v)); q = .78 if big else .86; d.line((x + c * r * q, y + s * r * q, x + c * r * .93, y + s * r * .93), color, max(1, int(r * (.028 if big else .014))))
        if big: d.text((x + c * r * .62, y + s * r * .62), f"{v:g}", color, font=FONT(int(r * .17)), anchor="mm")
        v += minor
    if unit: d.text((x, y + r * .42), unit, color, font=FONT(int(r * .11)), anchor="mm")
    c, s = math.cos(a(at)), math.sin(a(at)); d.polygon([(x - s * r * .025, y + c * r * .025), (x + c * r * .80, y + s * r * .80), (x + s * r * .025, y - c * r * .025), (x - c * r * .16, y - s * r * .16)], fill=(236, 74, 24)); d.ellipse((x - r * .10, y - r * .10, x + r * .10, y + r * .10), fill=(20, 20, 21))


# the sheet: on top three instrument clusters side by side, under them three consoles. Where each is: PANEL[name] = u, v, width, height
PANEL = {"cluster0": (0, 0, 1 / 3, .30), "cluster1": (1 / 3, 0, 1 / 3, .30), "cluster2": (2 / 3, 0, 1 / 3, .30), "stack0": (0, .30, .30, .70), "stack1": (.30, .30, .30, .70), "stack2": (.60, .30, .30, .70), "gauge": (.90, .30, .10, .20)}


def panel():
    K = 2; S = 2048 * K; im = Image.new("RGB", (S, S // 2), (14, 14, 15)); d = ImageDraw.Draw(im)
    def box(n): u, v, w, h = PANEL[n]; return u * S, v * S / 2, w * S, h * S / 2
    x, y, w, h = box("cluster0"); r = h * .37                                                 # two big dials, a small one on each side
    dial(d, x + w * .34, y + h * .47, r, 0, 160, 20, 10, 0, unit="MPH"); dial(d, x + w * .66, y + h * .47, r, 0, 8, 1, .5, 0, 7.2, "x1000 r/min"); dial(d, x + w * .10, y + h * .60, r * .52, 0, 4, 4, 1, .1); dial(d, x + w * .90, y + h * .60, r * .52, 0, 4, 4, 1, .6)
    x, y, w, h = box("cluster1"); r = h * .42; dial(d, x + w * .50, y + h * .49, r, 0, 9, 1, .5, 0, 7.5, "x1000 r/min"); dial(d, x + w * .80, y + h * .52, r * .80, 0, 180, 20, 10, 0, unit="MPH"); dial(d, x + w * .20, y + h * .40, r * .55, 0, 4, 4, 1, .1); d.rectangle((x + w * .12, y + h * .72, x + w * .29, y + h * .84), fill=(60, 22, 10)); d.text((x + w * .205, y + h * .78), "048213", (250, 130, 50), font=FONT(int(h * .08)), anchor="mm")
    x, y, w, h = box("cluster2"); r = h * .42; dial(d, x + w * .31, y + h * .49, r, 0, 180, 20, 10, 0, unit="MPH"); dial(d, x + w * .69, y + h * .49, r, 0, 9, 1, .5, 0, 7.4, "x1000 r/min"); dial(d, x + w * .07, y + h * .62, r * .42, 0, 4, 4, 1, .1); dial(d, x + w * .93, y + h * .62, r * .42, 0, 4, 4, 1, .6)
    dial(d, *(lambda x, y, w, h: (x + w / 2, y + h / 2, w * .46))(*box("gauge")), -1, 2, 1, .25, -.6, 1.4, "bar")
    for i in range(3):
        x, y, w, h = box(f"stack{i}"); d.rectangle((x, y, x + w, y + h), fill=(24, 24, 25)); m = w * .06
        for q in (0, 1):                                                                   # two air vents
            a, b = x + m + q * (w * .47), y + h * .03; d.rounded_rectangle((a, b, a + w * .41, b + h * .21), int(w * .02), fill=(7, 7, 7), outline=(44, 44, 46), width=6)
            for z in range(7): d.rectangle((a + 12, b + h * .012 + z * h * .028, a + w * .41 - 12, b + h * .012 + z * h * .028 + h * .010), fill=(38, 38, 40))
        b = y + h * .28; d.rounded_rectangle((x + m, b, x + w - m, b + h * .16), int(w * .015), fill=(12, 12, 13), outline=(52, 53, 55), width=5)          # the radio
        d.rectangle((x + w * .27, b + h * .025, x + w * .73, b + h * .085), fill=((44, 14, 6), (6, 26, 34), (8, 34, 16))[i]); d.text((x + w * .5, b + h * .055), ("FM 98.5", "CD 04  2:17", "FM 101.3")[i], ((255, 120, 40), (110, 215, 255), (120, 255, 140))[i], font=FONT(int(h * .038)), anchor="mm")
        for q in range(6): a = x + w * (.27 + q * .078); d.rounded_rectangle((a, b + h * .105, a + w * .068, b + h * .138), 6, fill=(40, 40, 42)); d.text((a + w * .034, b + h * .121), str(q + 1), (170, 172, 175), font=FONT(int(h * .018)), anchor="mm")
        for a in (.165, .835): d.ellipse((x + w * a - w * .06, b + h * .05, x + w * a + w * .06, b + h * .05 + w * .12), fill=(46, 46, 48), outline=(90, 90, 92), width=4)
        b = y + h * .50; d.rounded_rectangle((x + m, b, x + w - m, b + h * .15), int(w * .015), fill=(20, 20, 21), outline=(46, 46, 48), width=5)          # heating: scales around where the knobs sit
        for q in range(3):
            cx, cy, r = x + w * (.21 + .29 * q), b + h * .075, w * .115
            for t in range(9): g = math.radians(150 + t * 30); c, s = math.cos(g), math.sin(g); d.line((cx + c * r * .86, cy + s * r * .86, cx + c * r, cy + s * r), ((90, 150, 230) if q == 0 and t < 4 else (225, 70, 50) if q == 0 and t > 4 else (205, 207, 210)), 7)
        for q in range(5): a = x + w * (.09 + q * .17); d.rounded_rectangle((a, y + h * .69, a + w * .14, y + h * .76), 8, fill=(34, 34, 36), outline=(60, 60, 62), width=4)
        q = x + w * (.09 + 2 * .17 + .07), y + h * .722, w * .035; d.polygon([(q[0], q[1] - q[2]), (q[0] - q[2], q[1] + q[2] * .7), (q[0] + q[2], q[1] + q[2] * .7)], outline=(230, 40, 30), width=8)
        d.rounded_rectangle((x + m, y + h * .79, x + w - m, y + h * .97), int(w * .02), fill=(6, 6, 6), outline=(40, 40, 42), width=5)
    return im.resize((2048, 1024), Image.LANCZOS)


def ribs(out):
    """Fine lines pressed into lamp glass and knobs, drawn over their places in the shared picture."""
    from parts import TILES
    im = {n: np.asarray(Image.open(f"{out}/cars_parts_{n}.jpg")).astype(float).copy() for n in ("albedo", "normal")}; T = L.T; yy, xx = np.mgrid[0:T, 0:T] / T; w = lambda q: np.abs((q % 1) * 2 - 1); r = lambda q: np.sqrt(np.clip(1 - w(q) ** 2, 0, 1))
    how = {"flute": (r(xx * 34) + .25 * r(yy * 9), 1.4, .16), "red_rib": (r(xx * 40) * .7 + r(yy * 40) * .7, 1.0, .30), "amber_rib": (r(xx * 40) * .7 + r(yy * 40) * .7, 1.0, .26), "clear_rib": (r(xx * 40) * .7 + r(yy * 40) * .7, 1.0, .22), "smoke_rib": (r(yy * 22), 1.4, .30), "knurl": (r((xx + yy) * 46), 2.0, .5)}
    for n, (h, k, dark) in how.items():
        i = TILES.index(n); b = np.s_[i // 8 * T:(i // 8 + 1) * T, i % 8 * T:(i % 8 + 1) * T]; h = gaussian_filter(h, .8, mode="wrap"); im["normal"][b] = (L.bump(h, k) * .5 + .5) * 255; m = (h - h.min()) / (h.max() - h.min()); im["albedo"][b] *= (1 - dark + dark * 1.35 * m)[..., None]
    for n, a in im.items(): Image.fromarray(np.clip(a, 0, 255).round().astype(np.uint8)).save(f"{out}/cars_parts_{n}.jpg", quality=92, subsampling=0)


def cloths(out):
    n = 512; rng = np.random.default_rng(3); yy, xx = np.mgrid[0:n, 0:n] / n; N = L.noise; u8 = lambda a: Image.fromarray(np.clip(a, 0, 255).round().astype(np.uint8))
    nor = lambda h, k: u8((L.bump(h, k) * .5 + .5) * 255)
    cells = gaussian_filter((np.abs(N(n, (2.6, 1))) < .33).astype(float), .9, mode="wrap"); nor(-cells + .12 * N(n, (1, 1)), .55).save(f"{out}/cars_grain_normal.jpg", quality=92)          # molded plastic and leather: small islands with creases between
    k = 64; a = np.sin(xx * k * 2 * math.pi) * np.cos(yy * k * math.pi) ; b = np.sin(yy * k * 2 * math.pi) * np.cos(xx * k * math.pi); h = np.where(((xx * k).astype(int) + (yy * k).astype(int)) % 2 == 0, np.abs(np.sin(xx * k * math.pi)), np.abs(np.sin(yy * k * math.pi))); nor(h, 1.1).save(f"{out}/cars_cloth_normal.jpg", quality=92)
    c = 200 + 38 * (h - .6) + 10 * N(n, (.7, 1)); u8(np.dstack([c, c, c * 1.01])).save(f"{out}/cars_cloth.jpg", quality=92)
    a = xx * 14; e = yy * 16; a = a + .5 * (np.floor(e) % 2); u, v = a % 1 - .5, (e % 1 - .5) * .866; q = np.maximum(np.abs(u), np.abs(u) * .5 + np.abs(v) * .866); hole = np.clip((.415 - q) * 40, 0, 1); hole = gaussian_filter(hole, .7, mode="wrap"); nor(gaussian_filter(1 - hole, 1.6, mode="wrap"), 5).save(f"{out}/cars_mesh_normal.jpg", quality=92); u8(np.repeat((4 + 74 * (1 - hole))[..., None], 3, 2)).save(f"{out}/cars_mesh.jpg", quality=92)          # honeycomb
    h = N(n, (1.1, 1), (3, .5)); nor(h, .5).save(f"{out}/cars_carpet_normal.jpg", quality=92); c = 185 + 34 * h; u8(np.dstack([c, c, c])).save(f"{out}/cars_carpet.jpg", quality=92)


if __name__ == "__main__":
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); L.plates = lambda o: None; L.make(out)
    for a in ("albedo.jpg", "normal.jpg", "orm.jpg", "glass.png", "glass_orm.png"): os.replace(f"{out}/vehicle_{a}", f"{out}/cars_parts_{a}")
    ribs(out); cloths(out); panel().save(f"{out}/cars_panel.jpg", quality=93)
