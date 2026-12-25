"""The curves of every kind of vehicle. Proportions were read off photos of real ones (see README); none is a copy of one model."""
import numpy as np
from shape import curve, smax, smin, step


class Body:
    """nose/tail(z): how far the bumper reaches; plan(x): half width; hood(x): height of the lower body along the middle;
    cab(x): the line over windscreen, roof and rear window; tuck(z): how far the side goes in from the widest point."""
    belt = .97; tire = .215; arch_look = "paint"
    crown = .045; cab_crown = .055; r_top = .10; r_end = .10; r_cab = .10; blend = .04; low = .20; bow_f = (.15, .26); bow_r = (.05, .13); glass_bow = .16
    crease = (); swell = .012; arch_r = .40; lean = (.80, .93, .36, .28); cab_plan = None; round_low = .07
    def __init__(s, **k):
        for a, b in k.items(): setattr(s, a, b)
    def side(s, x, z):
        w = s.plan(x) - s.tuck(z)
        for line, wide, deep, x0, x1 in s.crease:        # a fold in the metal: flat above, goes in below (or the other way)
            t = (line(x) - z) / wide; w = w - deep * step(t * .5 + .5) * np.exp(-np.maximum(t - 1, 0) * wide / .22) * step((x - x0) / .35) * step((x1 - x) / .35)
        for a in s.axles:
            d = np.hypot(x - a, (z - s.wheel)); w = w + s.swell * step((s.arch_r + .30 - d) / .30)
        return w
    def lower(s, x, y, z):
        y = np.abs(y); u = y / s.w
        top = (z - (s.hood(x) - s.crown * u ** 2 - s.crown * 1.1 * u ** 6)) * s.steep(x)
        f = smax(top, y - s.side(x, z), s.r_top)
        f = smax(f, x - s.nose(z) + s.bow_f[0] * u ** 2 + s.bow_f[1] * u ** 6, s.r_end)
        f = smax(f, -x + s.tail(z) + s.bow_r[0] * u ** 2 + s.bow_r[1] * u ** 6, s.r_end * .8)
        return smax(f, s.low + s.lift(x) - z, s.round_low)
    def steep(s, x): e = .02; return 1 / np.sqrt(1 + ((s.hood(x + e) - s.hood(x - e)) / (2 * e)) ** 2)
    def lift(s, x): return .05 * step((x - s.L + .55) / .5) + .09 * step((-x - s.L + .6) / .5)
    def cab_side(s, x, z):
        y0, z0, a, b = s.lean; t = z - z0; return y0 - a * t - b * t * t * np.sign(t) - s.cab_plan(x)
    def cabin(s, x, y, z):
        y = np.abs(y); q = x + np.where(x > s.mid, 1, -.75) * s.glass_bow * (y / .7) ** 2.4 * step(np.abs(x - s.mid) / .7)
        e = .02; k = 1 / np.sqrt(1 + ((s.cab(q + e) - s.cab(q - e)) / (2 * e)) ** 2)
        top = (z - s.cab(q) + s.cab_crown * (y / .6) ** 2.2) * k
        return smax(smax(top, (y - s.cab_side(x, z)) * .92, s.r_cab), .82 - z, .02)
    def __call__(s, x, y, z): return smin(s.lower(x, y, z), s.cabin(x, y, z), s.blend)


def sedan():
    L = 2.36
    return Body(name="sedan", L=L, w=.91, H=1.46, wheel=.33, axles=(1.43, -1.37), mid=-.35, low=.20, arch_r=.375,
        hood=curve([(-2.5, 1.04), (-2.34, 1.062), (-2.2, 1.068), (-1.8, 1.062), (-1.2, 1.02), (0, .99), (1.0, .985), (1.4, .945), (1.8, .885), (2.1, .81), (2.28, .73), (2.42, .62)], .06),
        cab=curve([(-2.4, .80), (-2.1, .95), (-1.85, 1.06), (-1.5, 1.225), (-1.15, 1.360), (-.8, 1.430), (-.35, 1.460), (.02, 1.436), (.32, 1.350), (.7, 1.170), (1.06, .985), (1.4, .80)], .08),
        nose=curve([(.15, 2.24), (.24, 2.32), (.34, 2.355), (.5, 2.36), (.62, 2.345), (.74, 2.29), (.85, 2.19), (1, 2.0)], .025),
        tail=curve([(.15, -2.18), (.27, -2.27), (.40, -2.345), (.52, -2.36), (.60, -2.345), (.66, -2.315), (.85, -2.300), (1.0, -2.325), (1.06, -2.345), (1.1, -2.35)], .015),
        plan=curve([(-2.4, .85), (-1.9, .892), (-1.3, .910), (0, .910), (1.0, .908), (1.45, .900), (1.9, .872), (2.4, .81)], .1),
        tuck=curve([(.1, .10), (.2, .070), (.28, .038), (.36, .020), (.5, .008), (.64, 0), (.76, .002), (.84, .012), (.92, .034), (1.0, .066), (1.1, .11)], .02),
        crease=((curve([(-2.4, .90), (-1.4, .855), (0, .815), (1.3, .775), (2.4, .70)]), .026, .017, -2.6, 1.75), (curve([(-2, .47), (0, .40), (1.2, .33)]), -.025, .012, -1.05, 1.1)),
        lean=(.822, .95, .35, .34), cab_plan=curve([(-2.3, .20), (-1.8, .115), (-1.3, .045), (-.7, .008), (-.2, 0), (.4, .014), (.9, .05), (1.3, .09)], .1))
