"""The bodies of the cars you can own, as curves measured from Muzz's pictures and the real cars' sizes (see README).
Meters; x = forward, y = left, z = up, x = 0 in the middle of the car's length, z = 0 on the road."""
import json, os, sys
import numpy as np
sys.path.insert(1, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "vehicles"))
from kinds_of_vehicles import Body as Plain                      # tools/vehicles/kinds.py, see below
from shape import curve, smax, smin, step


class Body(Plain):
    """What Plain has, and: blister(x, z) for flared wheel arches, over(body, x, y, z, f) for whatever a car has of its own."""
    flare = (.05, .10, 0.)                       # how far out, how far from the opening it reaches, how much of it stays behind the top
    over = None; top_fall = 0.; roof_r = .10; ends = (1., 1.)
    def side(s, x, z):
        w = s.plan(x) - s.tuck(z)
        for line, wide, deep, x0, x1 in s.crease:
            t = (line(x) - z) / wide; w = w - deep * step(t * .5 + .5) * np.exp(-np.maximum(t - 1, 0) * abs(wide) / .22) * step((x - x0) / .2) * step((x1 - x) / .2)
        out, wide, _ = s.flare
        for a in s.axles:
            d = np.hypot(x - a, np.where(z > s.wheel, z - s.wheel, (z - s.wheel) * .35)); w = w + out * step((s.arch_r + wide - d) / wide)
        return w
    def lower(s, x, y, z):
        f = Plain.lower(s, x, y, z)
        return s.over(s, x, np.abs(y), z, f) if s.over else f
    def cabin(s, x, y, z): return np.maximum(Plain.cabin(s, x, y, z), -x - s.L + .30)          # the rear window's line would go on behind the car


def C(soft, *p): return curve(p, soft)


# First guesses, read off the pictures by eye; the first number of a curve is how softly it bends. fit.py moves the points, see measured/.
# hood: height along the middle; cab: windscreen, roof, rear window; nose, tail: how far they reach at a height; plan: half width;
# tuck: how much narrower at a height; lean: half width, height, slope and bend of the side windows; cab_plan: how the cabin narrows
POINTS = {
    "falke": dict(
        hood=[.03, (-2.3, .915), (-2.13, .925), (-1.9, .945), (-1.5, .955), (-1.0, .935), (0, .925), (.9, .925), (1.3, .895), (1.6, .855), (1.85, .805), (2.02, .760), (2.12, .715), (2.2, .66)],
        cab=[.05, (-2.2, .60), (-1.62, .905), (-1.35, 1.075), (-1.0, 1.290), (-.86, 1.345), (-.6, 1.366), (-.2, 1.370), (.15, 1.355), (.33, 1.315), (.55, 1.180), (.98, .90), (1.3, .70)],
        nose=[.008, (.1, 2.02), (.165, 2.045), (.30, 2.075), (.50, 2.075), (.53, 2.085), (.68, 2.115), (.72, 2.11), (.80, 2.02)],
        tail=[.008, (.1, -2.05), (.26, -2.085), (.32, -2.115), (.54, -2.105), (.60, -2.105), (.90, -2.085), (1.0, -2.07)],
        plan=[.08, (-2.2, .765), (-1.7, .800), (-1.2, .808), (0, .808), (.9, .808), (1.4, .800), (1.8, .778), (2.2, .745)],
        tuck=[.008, (.1, .055), (.16, .030), (.29, .012), (.31, .0), (.46, .0), (.50, .004), (.70, .004), (.735, .010), (.80, .032), (.88, .062), (.95, .09)],
        cab_plan=[.08, (-2.0, .10), (-1.4, .040), (-.9, .012), (-.3, 0), (.2, .006), (.6, .022), (1.0, .045)],
        lean=[.705, .90, .30, .14],
    ),
    "hoshi": dict(
        hood=[.05, (-2.4, 1.045), (-2.2, 1.075), (-1.9, 1.085), (-1.4, 1.03), (-.8, .985), (0, .97), (.8, .965), (1.05, .955), (1.4, .905), (1.7, .835), (1.95, .745), (2.12, .655), (2.25, .56)],
        cab=[.07, (-2.2, .83), (-1.70, 1.075), (-1.35, 1.255), (-1.05, 1.385), (-.75, 1.437), (-.35, 1.450), (.0, 1.430), (.27, 1.360), (.60, 1.190), (1.10, .930), (1.4, .78)],
        nose=[.02, (.1, 2.14), (.17, 2.215), (.30, 2.235), (.45, 2.245), (.56, 2.225), (.64, 2.175), (.75, 2.06), (.85, 1.90)],
        tail=[.02, (.1, -2.10), (.20, -2.17), (.34, -2.225), (.50, -2.245), (.60, -2.235), (.655, -2.195), (.80, -2.175), (1.0, -2.160), (1.1, -2.13)],
        plan=[.08, (-2.3, .795), (-1.8, .845), (-1.2, .855), (0, .850), (.9, .850), (1.4, .845), (1.8, .820), (2.3, .74)],
        tuck=[.015, (.1, .06), (.18, .025), (.28, .010), (.34, .022), (.40, .020), (.50, .008), (.66, 0), (.78, .006), (.88, .028), (.95, .055), (1.05, .10)],
        cab_plan=[.08, (-2.1, .19), (-1.6, .105), (-1.1, .035), (-.6, .005), (-.2, 0), (.3, .012), (.7, .038), (1.1, .07)],
        lean=[.785, .97, .38, .30],
    ),
    "kaze": dict(
        hood=[.06, (-2.4, .87), (-2.2, .925), (-1.9, .975), (-1.5, .985), (-1.0, .94), (-.3, .895), (.4, .890), (.9, .895), (1.2, .865), (1.5, .805), (1.75, .735), (1.95, .655), (2.1, .575), (2.23, .48)],
        cab=[.08, (-2.1, .80), (-1.62, .985), (-1.25, 1.115), (-.85, 1.225), (-.55, 1.270), (-.15, 1.285), (.12, 1.260), (.40, 1.150), (.75, .985), (1.0, .865), (1.3, .72)],
        nose=[.02, (.1, 2.10), (.18, 2.135), (.30, 2.165), (.42, 2.210), (.52, 2.2225), (.60, 2.205), (.68, 2.14), (.78, 1.98)],
        tail=[.02, (.1, -2.10), (.25, -2.135), (.36, -2.175), (.45, -2.215), (.55, -2.2225), (.62, -2.200), (.68, -2.160), (.80, -2.150), (.88, -2.16), (.95, -2.15)],
        plan=[.1, (-2.3, .755), (-1.8, .810), (-1.2, .822), (-.4, .800), (.4, .798), (.9, .812), (1.3, .820), (1.7, .795), (2.3, .69)],
        tuck=[.02, (.1, .02), (.14, .010), (.25, .010), (.32, .018), (.42, .012), (.55, 0), (.66, .002), (.76, .022), (.84, .058), (.92, .115), (1.0, .19)],
        cab_plan=[.1, (-2.0, .21), (-1.5, .115), (-1.0, .040), (-.5, .006), (-.1, 0), (.3, .012), (.7, .045), (1.1, .085)],
        lean=[.705, .875, .33, .42],
    ),
}


def skirt(x, y, z, x0, x1, out, lo, hi, r=.02):
    """A sill that stands out between the wheels."""
    return smax(smax(np.maximum(x0 - x, x - x1), np.maximum(lo - z, z - hi), r), np.maximum(y - out, .45 - y), r)


def falke(p):
    L = 2.1725
    def over(b, x, y, z, f):
        # the panel with lamps and grille stands back between hood edge and bumper; the bumpers stick out as a bar
        bar = smax(smax(x - b.L + .015 + .13 * (y / b.w) ** 2 + .16 * (y / b.w) ** 8, 1.86 - x, .02), np.maximum(z - .505, .30 - z), .03); f = smin(f, smax(bar, y - .825, .05), .008)
        bar = smax(smax(-x - b.L + .008 + .05 * (y / b.w) ** 2 + .10 * (y / b.w) ** 8, 1.80 + x, .02), np.maximum(z - .545, .30 - z), .03); f = smin(f, smax(bar, y - .825, .05), .008)
        return smin(f, skirt(x, y, z, -.80, 1.09, .826, .150, .305), .012)
    return Body(**p, name="falke", L=L, w=.84, H=1.37, wheel=.310, tire=.225, rim=.262, axles=(1.428, -1.137), mid=-.25, low=.165, belt=.905, arch_r=.335, over=over,
        crown=.030, cab_crown=.030, r_top=.035, r_end=.055, r_cab=.075, blend=.018, bow_f=(.055, .10), bow_r=(.035, .06), glass_bow=.07, round_low=.03, flare=(.034, .085, 0),
        ridge=(C(.05, (.9, .28), (1.5, .225), (2.1, .165)), .022, .006, .95, 2.12))


def hoshi(p):
    L = 2.245
    def over(b, x, y, z, f): return smin(f, skirt(x, y, z, -.86, 1.05, .885, .150, .275, .03), .03)
    return Body(**p, name="hoshi", over=over, ridge=(C(.08, (.8, .50), (1.4, .47), (1.9, .43), (2.2, .40)), .06, .009, .85, 2.15), L=L, w=.885, H=1.45, wheel=.318, tire=.235, rim=.268, axles=(1.407, -1.217), mid=-.30, low=.155, belt=.975, arch_r=.350,
        crown=.050, cab_crown=.050, r_top=.075, r_end=.10, r_cab=.10, blend=.035, bow_f=(.17, .20), bow_r=(.09, .10), glass_bow=.15, round_low=.05, flare=(.040, .13, 0),
        crease=((C(.05, (-2.4, .555), (-1, .505), (0, .490), (1, .475), (2, .46)), .012, .012, -.95, 1.05),))


def kaze(p):
    L = 2.2225
    def over(b, x, y, z, f):
        # the sills, and the rear bumper's corners that go out and down behind the wheels
        f = smin(f, skirt(x, y, z, -.85, .94, .872, .112, .235, .02), .02); d = smax(smax(-x - 2.125 + .10 * (y / b.w) ** 2 + .12 * (y / b.w) ** 6, x + 1.60, .05), np.maximum(.105 - z, z - .30), .02)
        return smin(f, smax(d, np.maximum(y - .812 - .20 * (.30 - z), .695 - y), .035), .08)
    return Body(**p, name="kaze", over=over, ridge=(C(.08, (.8, .60), (1.4, .50), (2.1, .34)), .07, .008, .85, 2.05), L=L, w=.8475, H=1.285, wheel=.311, tire=.235, rim=.265, axles=(1.312, -1.213), mid=-.25, low=.125, belt=.875, arch_r=.350,
        crown=.075, cab_crown=.050, r_top=.12, r_end=.12, r_cab=.10, blend=.05, bow_f=(.24, .22), bow_r=(.10, .12), glass_bow=.16, round_low=.03, flare=(.030, .17, 0),
        crease=((C(.05, (-2.3, .80), (-1, .745), (0, .700), (.9, .665), (2, .61)), .035, .012, -2.4, 1.3), (C(.05, (-2, .33), (2, .33)), -.03, .016, -.9, 1.0)))


def make(name, points=None):
    """points: other ones than the measured ones."""
    at = f"{os.path.dirname(os.path.abspath(__file__))}/measured/{name}.json"
    if points is None: points = json.load(open(at))["points"] if os.path.exists(at) else POINTS[name]
    return globals()[name]({k: tuple(v) if k == "lean" else C(v[0], *map(tuple, v[1:])) for k, v in points.items()})
