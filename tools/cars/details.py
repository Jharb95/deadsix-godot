"""What makes each car that car. The spots given to t.side, t.end, t.top and t.round are places in Muzz's pictures (traced.py says at which size);
plain numbers are meters on the body. K is build.py."""
import math
import numpy as np
from parts import rbox, solid, turn_y, unit
import build_vehicles as B
import finer
from shape import Outline
SIDE = B.SIDE; line = lambda a, b, n=14: np.linspace(a, b, n)


def soft(pts, times=3):
    """Rounds a traced outline: cuts its corners again and again."""
    q = np.array(pts, float)
    for _ in range(times): n = np.roll(q, -1, 0); q = np.stack([q * .8 + n * .2, q * .2 + n * .8], 1).reshape(-1, 2)
    return q


def common(K, c):
    K.arches(c, c.b.arch_r); B.under(c)


def falke(K, c):
    b, m, t, p = c.b, c.m, c.t, c.p; L = b.L
    pane1 = [(.705, .930), (.255, 1.318), (-.345, 1.321), (-.290, .930)]; pane2 = [(-.440, .930), (-.450, 1.321), (-.925, 1.318), (-1.03, 1.235), (-1.205, .995), (-1.195, .940)]
    K.windows(c, [pane1, pane2], (.945, .280, .055), (-1.600, -1.055, .065), trim=.022); c.treat["trim"] = dict(look="plastic")
    K.door(c, "Door_FL", t.side((430, 262), (425, 375), (425, 428), (793, 428), (812, 370), (808, 262)), pane1, .046, ((-.330, .30), (-.405, 1.36), 1))
    common(K, c)
    # hood, with its edge high on the fender, and the trunk
    B.hood(c, .945, 2.005, .70, .69, .035); B.cowl(c, .945)
    m.gap(c.top, Outline([(-1.735, -.64), (-1.735, .64), (-2.6, .64), (-2.6, -.64)], .03), lambda q, n: (n[:, 2] > .55) & (q[:, 0] < -1.6) & (q[:, 2] > .72))
    m.gap(c.end, Outline([(-.64, 1.2), (.64, 1.2), (.64, .82), (.318, .80), (.318, .612), (-.318, .612), (-.318, .80), (-.64, .82)], .012), lambda q, n: (n[:, 0] < -.35) & (n[:, 2] <= .55))
    # the black face: set back between hood and bumper, with four round lamps, slats, and the two upright grilles
    face = K.sym([(0, .765), (.690, .757), (.745, .722), (.745, .625), (.700, .590), (0, .585)]); top = lambda v: .55 - .35 * np.clip((v[:, 1] - .700) / .045, 0, 1); K.clean(c, top, lambda v: (v[:, 0] > 1.2) & (v[:, 2] > .55)); K.piece(c, c.end, face, "face", "black", lambda q, n: (q[:, 0] > 1.2) & (n[:, 0] > top(q)), .02, deep=.034, way=(-1, 0, 0), wall="black")
    for y, z in ((.460, .676), (.638, .670)): finer.round_lamp(K, c, y, z, .064, off=.003, axis=(1, .06, .20))
    if c.far: p.group = "big"
    for z in np.linspace(.602, .728, 8):
        ys = line(.195, .385 + .10 * abs(z - .676) / .071 * .55, 6); q = c.hit(np.stack([ys * 0 + 3, ys, ys * 0 + z], 1), (-1, 0, 0)); c.rod(q + [-.012, 0, 0], np.tile([1., 0, 0], (6, 1)), .008, .006, "plastic")
    o = Outline([(.022, .580), (.176, .580), (.176, .764), (.022, .764)], .028).poly.exterior; r = np.array([o.interpolate(k, normalized=True).coords[0] for k in line(0, 1, 40)])
    q = c.hit(np.stack([r[:, 0] * 0 + 3, r[:, 0], r[:, 1]], 1), (-1, 0, 0)); q[:, 0] = np.interp(r[:, 1], (.580, .764), (q[:, 0].max() - .012, q[:, 0].max() - .030)) + .010; c.rod(q, np.tile([1., 0, 0], (40, 1)), .012, .011, "chrome")
    x = q[:, 0].mean()
    for y in np.linspace(.040, .158, 7): p.box((-.022, -.0035, -.090), (.006, .0035, .090), "black", at=(x, y, .672), turn=turn_y(-.08), mirror=True)
    p.group = "fixed"
    # front bumper: strips, amber turn signals, white driving lamps, two slots, and a lip along the bottom
    K.piece(c, c.front, [(u, z - .022) for u, z in t.round("front", (874, 648), (945, 648), (945, 676), (874, 676))], "f_amber", "amber_rib", K.FACE, .006, deep=.004, wall="black", lid="lens_clear")
    K.piece(c, c.front, t.round("front", (872, 690), (950, 690), (950, 725), (872, 725)), "f_fog", "flute", K.FACE, .008, deep=.028, way=(-.95, -.3, 0), wall="bowl", lid="lens_clear")
    K.piece(c, c.end, K.sym([(0, .420), (.262, .418), (.262, .388), (0, .386)]), "slot1", "mesh", K.FACE, .008, deep=.03, way=(-1, 0, 0), wall="black"); K.piece(c, c.end, K.sym([(0, .325), (.262, .322), (.262, .270), (0, .268)]), "slot2", "mesh", K.FACE, .008, deep=.03, way=(-1, 0, 0), wall="black")
    if c.far: p.group = "big"
    f_ = lambda v: v[:, 0] > 1.2; r_ = lambda v: v[:, 0] < -1.2; s_ = lambda v: v[:, 1] > .5
    c.strip(c.front, [(u, .462) for u in line(0, .555, 12)], .020, .006, "black", 0, f_); c.strip(c.side, [(x, .452) for x in line(1.80, 1.975)], .026, .007, "black", 0, s_)
    c.strip(c.rear, [(u, .487) for u in line(0, .98, 24)], .022, .007, "black", 0, r_); c.strip(c.side, [(x, .487) for x in line(-1.53, -2.05)], .022, .007, "black", 0, s_)
    finer.chin(c, .225, .82, 1.78); finer.joint(c, 1, .47, .56, .80); finer.joint(c, -1, .50, .62, .80)
    p.group = "fixed"
    # side: a flap for a handle, a thin molding
    c.to("Door_FL"); x, z = -.243, .779; q = c.hit([(x, 2, z)], (0, -1, 0))[0]; c.p.box((-.076, -.012, -.022), (.076, .010, .022), "black", .005, at=q); c.p.box((-.070, .006, -.016), (.040, .0135, .010), "plastic", .003, at=q); c.p.lathe([(.009, 0), (.008, .002), (0, .002)], q + [.056, .010, 0], (0, 1, 0), "chrome", 14); c.to("Body")
    A = b.axles; r = b.arch_r + .055; finer.molding(c, "Body", (A[0] - r, .862), .487); finer.molding(c, "Door_FL", (.850, -.345), .487); finer.molding(c, "Body", (-.360, A[1] + r), .487)
    finer.defroster(c, 1.02, 1.27, .50)
    # tail lamps: amber, red, smoked, red, white, as in the picture from behind
    cols = [("amber_rib", 1180, 1216), ("red_rib", 1216, 1262), ("lens_dark", 1262, 1319), ("red_rib", 1319, 1378), ("clear_rib", 1378, 1421)]
    for i, (look, a, e) in enumerate(cols): K.piece(c, c.rear, t.round("rear", (a, 372), (e, 372), (e, 452), (a, 452)), f"tail{i}", "red_rib" if look == "lens_dark" else look, K.BACK, 0, deep=.012, way=(1, 0, 0), wall="black", lid="glass_dark" if look == "lens_dark" else "lens_red" if look == "red_rib" else "lens_clear")
    finer.frame(c, c.rear, Outline(t.round("rear", (1180, 372), (1421, 372), (1421, 452), (1180, 452)), .012), "black", .012, .005, lambda v: v[:, 0] < -1.2)
    for x in (1216, 1262, 1319, 1378): (u, z0), (u1, z1) = t.round("rear", (x, 373), (x, 451)); c.strip(c.rear, [(u + (u1 - u) * k, z0 + (z1 - z0) * k) for k in line(0, 1, 6)], .006, .0035, "black", 0, lambda v: v[:, 0] < -1.2)
    K.piece(c, c.end, K.sym([(0, .785), (.272, .785), (.272, .632), (0, .632)]), "dent", "paint", K.BACK, .012, deep=.014, way=(1, 0, 0), wall="paint")
    q = c.hit([(-3, 0, .803)], (1, 0, 0))[0]; p.box((-.012, -.045, -.007), (.01, .045, .007), "black", .003, at=q)
    # the black spoiler along the edge of the trunk lid
    p.group = "big"; ys = line(0, .735, 16); a = c.hit(np.stack([-1.965 + .05 * (ys / .74) ** 4, ys, ys * 0 + 3], 1), (0, 0, -1)); hi = .050 * (1 - (ys / .80) ** 8)[:, None]; Z = np.array([0, 0, 1.]); X = np.array([1., 0, 0]); xb = c.hit(np.stack([ys * 0 - 3, ys, a[:, 2] - .055], 1), (1, 0, 0))
    G = [a + X * .015 - Z * .004, a - X * .06 + Z * hi * .45, a - X * .125 + Z * hi, a - X * .150 + Z * hi * .92, a - X * .152 + Z * (hi * .55), xb + X * .01]; p.grid(np.stack(G, 1), "plastic", mirror=True); p.grid([[g[-1] for g in G], [np.mean([g[-1] for g in G], 0)] * len(G)], "plastic", mirror=True); p.group = "fixed"
    # two pipes on the right
    for y in (-.415, -.482): p.group = "big"; p.lathe([(.030, .20), (.030, .0), (.0265, -.002), (.026, .02), (.026, .12)], (-2.125, y, .252), (1, 0, 0), "chrome", 20 if not c.far else 8, flip=True); p.lathe([(.026, .10), (0, .10)], (-2.125, y, .252), (1, 0, 0), "under", 12); p.group = "fixed"
    K.mirror(c, .575, .935, (.105, .185, .115), "black"); finer.scuttle(c, .945); B.wipers(c, .945); K.wheels(c, dict(rim=.262, lip=.046, wide=.058, spokes=8, kind="cross", look="rim_dark", ring="lip", disc=.150, cone=1.2), .010)
    eye = (-.300, .355, 1.105); c.driver = eye; floor = .235; K.cabin(c, 0, floor, .50, eye, (-.17, .485), "ribbed", (-.93, .50)); return floor, .92, -1.70


def hoshi(K, c):
    b, m, t, p = c.b, c.m, c.t, c.p; L = b.L; f_ = lambda v: v[:, 0] > 1.2; s_ = lambda v: v[:, 1] > .5
    pane1 = [(.765, .962), (.715, 1.045), (.424, 1.252), (.225, 1.330), (-.200, 1.362), (-.130, .962)]; pane2 = [(-.268, .966), (-.290, 1.366), (-.703, 1.370), (-.915, 1.300), (-1.00, 1.205), (-1.00, .985)]; pane3 = [(-1.022, .985), (-1.022, 1.195), (-1.075, 1.150), (-1.149, 1.070), (-1.144, .990)]
    K.windows(c, [pane1, pane2, pane3], (.955, .265, .060), (-1.535, -1.030, .060), trim=.016); c.treat["trim"] = dict(look="gloss")
    B_ = ((-.182, .30), (-.243, 1.42))
    K.door(c, "Door_FL", t.side((450, 280), (437, 330), (437, 405), (452, 466), (785, 466), (783, 272)), pane1, .046, (*B_, 1)); K.door(c, "Door_RL", t.side((785, 466), (1000, 468), (1020, 420), (1080, 320), (1083, 252), (783, 262)), pane2[:3] + [(-.915, 1.300), (-1.075, 1.150), (-1.145, 1.065), (-1.144, .990)], .042, (*B_, -1))
    common(K, c)
    # hood: its edge runs from the windscreen to the lamps, a vent in the middle and washer jets
    m.gap(c.top, Outline([(x, y) for x, y in ((1.075, 0), (1.03, .40), (.965, .70), (1.06, .776), (1.40, .765), (1.66, .735), (1.90, .620), (2.02, .490), (2.075, .40), (2.105, 0))] + [(x, -y) for x, y in ((2.075, .40), (2.02, .490), (1.90, .620), (1.66, .735), (1.40, .765), (1.06, .776), (.965, .70), (1.03, .40))], .02), lambda q, n: (n[:, 2] > .25) & (q[:, 0] > .8)); B.cowl(c, .955)
    v = t.top("front", (515, 430), (708, 430), (690, 470), (650, 492), (515, 492)); v[0][1] = v[-1][1] = 0; m.region(c.top, Outline(v + [(x, -y) for x, y in v[::-1]], .02), "vent", lambda q, n: (n[:, 2] > .3) & (q[:, 0] > 1.2)); c.treat["vent"] = dict(look="mesh", deep=.030, way=(0, 0, -1), wall="paint")
    V = Outline(v + [(x, -y) for x, y in v[::-1]], .02); finer.frame(c, c.top, V, "paint", .014, .006, lambda q: (q[:, 0] > 1.1) & (q[:, 2] > .6))
    for x in np.linspace(v[0][0] + .03, v[-1][0] - .03, 6): w = max(y for y in line(0, .6, 200) if V(np.array([x]), np.array([y]))[0] < -.002); ys = line(-w, w, 9); q = c.hit(np.stack([ys * 0 + x, ys, ys * 0 + 3], 1), (0, 0, -1)); p.grid(np.stack([q + [.010, 0, -.012], q + [-.012, 0, -.026]], 1), "plastic"); p.grid(np.stack([q + [.010, 0, -.012], q + [-.012, 0, -.026]], 1), "plastic", flip=True)
    for y in (.30,): p.box((-.010, -.012, -.002), (.010, .012, .007), "black", .003, at=c.hit([(1.17, y, 3)], (0, 0, -1))[0], mirror=True)
    # lamps
    R = lambda *q: [(y + L - x, z) for x, y, z in q]          # the picture from the side has the outer end of the lamp, the one from the front the inner end
    K.piece(c, c.front, [(1.095, .692), (1.200, .690), (1.305, .676), (1.278, .614), (1.105, .634)], "f_amber", "amber_rib", K.FACE, .010, deep=.014, way=(-.8, -.6, 0), wall="black", lid="lens_clear")
    lamp = Outline(soft(R((2.151, .448, .580), (2.116, .465, .622), (2.056, .494, .670), (2.0, .543, .698), (1.943, .630, .712), (1.900, .720, .702)) + [(1.095, .628), (1.282, .608), (1.250, .522), (1.10, .532)] + R((2.05, .68, .545), (2.12, .55, .556))), 0)
    def inside(at):
        a = [(.900, .652), (.735, .612), (1.045, .664)]; ax = np.array([.95, .25, 0])
        for (u, z), r, d in ((a[0], .045, .046), (a[1], .031, .038), (a[2], .020, .046)):
            o = at([u], [z], d)[0]; finer.projector(p, o, ax, r, bezel=1.27)
        s = [(.90, .572), (1.02, .566), (1.13, .566), (1.235, .578)]; u, z = np.array(s).T; i = line(0, 3, 14); c.rod(at(np.interp(i, range(4), u), np.interp(i, range(4), z), .010), np.tile(unit(np.array([.75, .65, .1])), (14, 1)), .030, .010, "alloy")
    finer.frame(c, c.front, lamp, "gloss", .007, .0015, f_, grow=-.004); B.lamp(c, c.front, lamp, "f_lamp", K.FACE, .060, (-.95, -.30, 0), "gloss", "lens_clear", inside)
    # grille, slots and openings of the bumper
    g = t.end("front", (742, 612), (722, 655), (690, 690)); K.piece(c, c.end, K.sym([(0, .700)] + g + [(0, .606)]), "grille", "mesh", K.FACE, .012, deep=.045, way=(-1, 0, 0), wall="black")
    o = Outline(K.sym([(0, .700)] + g + [(0, .606)]), .012).poly.exterior; r = np.array([o.interpolate(k, normalized=True).coords[0] for k in line(0, 1, 80)]); q = c.hit(np.stack([r[:, 0] * 0 + 3, r[:, 0], r[:, 1]], 1), (-1, 0, 0)); c.rod(q, np.tile([1., 0, 0], (80, 1)), .010, .006, "gloss", mirror=False, closed=True)
    K.piece(c, c.end, [(.020, .522), (.325, .515), (.325, .478), (.020, .482)], "slot1", "black", K.FACE, .008, deep=.03, way=(-1, 0, 0), wall="black"); K.piece(c, c.end, K.sym([(0, .455), (.312, .452), (.300, .325), (0, .305)]), "intake", "mesh", K.FACE, .016, deep=.05, way=(-1, 0, 0), wall="black")
    K.piece(c, c.front, t.round("front", (799, 766), (908, 735), (917, 758), (880, 785), (800, 802)), "outer", "mesh", K.FACE, .010, deep=.045, way=(-.9, -.35, 0), wall="black")
    t_ = np.linspace(0, 2 * math.pi, 25)[:-1]; K.piece(c, c.end, [(.425 + .058 * math.cos(a), .352 + .058 * math.sin(a)) for a in t_], "tube", "under", K.FACE, 0, deep=.06, way=(-1, 0, 0), wall="under")
    q = c.hit([(3, .425, .352)], (-1, 0, 0))[0]; p.group = "big"; p.lathe([(.072, -.05), (.068, .006), (.062, .014), (.055, .010), (.052, -.02), (.050, -.055)], q, (1, .12, 0), "paint", 32 if not c.far else 10, mirror=True); p.lathe([(.050, -.05), (0, -.05)], q, (1, .12, 0), "under", 16, mirror=True)
    p.group = "fixed"; finer.chin(c, .205, .87, 1.76, .045, .024, .038)
    m.gap(c.side, Outline([(1.940, .75), (1.930, .500)] + t.side((205, 403)) + [(1.6, .3), (1.6, -.1), (2.6, -.1), (2.6, .75)], 0), lambda q, n: (q[:, 1] > .60) & (n[:, 1] > .15) & (q[:, 2] > .45) & (q[:, 2] < .57) & (q[:, 0] > 1.6), .005)
    # side
    f = t.side((1182, 278), (1238, 328)); m.gap(c.side, Outline([(f[0][0], f[0][1]), (f[1][0], f[0][1]), (f[1][0], f[1][1]), (f[0][0], f[1][1])], .03), SIDE, .004)
    a, e = t.side((390, 354), (415, 364)); K.piece(c, c.side, [a, (e[0], a[1]), e, (a[0], e[1])], "marker", "amber_rib", SIDE, .006, deep=.002, wall="black")
    for name, (x, z) in (("Door_FL", np.mean(t.side((690, 305), (760, 308)), 0)), ("Door_RL", np.mean(t.side((993, 292), (1065, 294)), 0))): c.to(name); B.handle(c, x, z, length=.19)
    c.to("Door_FL"); finer.keyhole(c, *(np.mean(t.side((690, 305), (760, 308)), 0) + [-.125, -.004])); c.to("Body"); finer.defroster(c, 1.06, 1.27, .47)
    m.gap(c.side, Outline(t.side((1165, 373), (1240, 361), (1300, 357)) + [(-1.945, .650), (-1.955, .80), (-2.6, .80), (-2.6, 0), (-1.4, 0)], 0), lambda q, n: (q[:, 0] < -1.4) & (q[:, 2] > .5) & (q[:, 2] < .74) & (n[:, 1] > .15), .005)
    # tail: lamps with two red rounds over an amber band, lid, bumper, one big pipe on the right
    lamp = Outline(t.round("rear", (1099, 420), (1212, 420), (1222, 450), (1240, 480), (1257, 507), (1095, 500)), .012)
    def tail(at):
        for x, z, r, look in ((1133, 442, .050, "red_led"), (1187, 446, .050, "red_led"), (1229, 485, .036, "white")):
            (u, zz), = t.round("rear", (x, z)); o = at([u], [zz], .012)[0]; ax = np.array([-1, .28 if x < 1150 else .12, 0]); p.lathe([(r * 1.06, -.01), (r, .005), (r * .92, .002)], o, ax, "chrome", 28, mirror=True); p.lathe([(r * .92 * math.cos(k), .35 * r * math.sin(k)) for k in line(0, math.pi / 2, 6)], o, ax, "red_rib" if look != "white" else "clear_rib", 28, mirror=True)
        s = np.array(t.round("rear", (1100, 488), (1150, 492), (1206, 494))); i = line(0, 2, 12); c.rod(at(np.interp(i, range(3), s[:, 0]), np.interp(i, range(3), s[:, 1]), .012), np.tile(unit(np.array([-.9, .4, 0])), (12, 1)), .046, .008, "amber_rib")
    B.lamp(c, c.rear, lamp, "tail", K.BACK, .034, (.95, -.2, 0), "smoke_rib", "lens_clear", tail)
    r = t.end("rear", (1178, 345), (1215, 415), (1282, 524)); m.gap(c.end, Outline(K.sym([(0, 1.25), (.80, 1.25)] + r + [(0, r[-1][1])]), .02), lambda q, n: (n[:, 0] < -.35) & (n[:, 2] <= .60) & (q[:, 0] < -1.5)); m.gap(c.top, Outline([(-1.71, -.70), (-1.71, .70), (-2.6, .70), (-2.6, -.70)], .03), lambda q, n: (n[:, 2] > .60) & (q[:, 0] < -1.6) & (q[:, 2] > .75))
    K.piece(c, c.end, K.sym([(0, .455), (.250, .455), (.270, .315), (0, .315)]), "dent", "paint", K.BACK, .012, deep=.016, way=(1, 0, 0), wall="paint"); K.piece(c, c.end, K.sym([(0, .262), (.66, .275), (.72, .10), (0, .10)]), "diffuser", "plastic", K.BACK, .02, deep=.03, way=(1, 0, 0), wall="plastic")
    p.group = "big"; q = np.array([-2.235, -.575, .262]); N = 28 if not c.far else 10; p.lathe([(.052, .30), (.052, 0), (.046, -.004), (.045, .03), (.045, .16)], q, (1, 0, .03), "chrome", N, flip=True); p.lathe([(.045, .13), (0, .13)], q, (1, 0, .03), "under", 14)
    # the wing: two shaped feet and a blade with a slight curve
    y = .680; e = t.plane("side", [(1272, 232), (1300, 190), (1322, 158), (1384, 156), (1384, 190), (1366, 231)], y); e = [(q[0], q[1] - .075) if i in (0, 5) else q for i, q in enumerate(e)]; K.slab(p, e, y, y + .026, "paint", .012); zt = max(q[1] for q in e); xs = [q[0] for q in e]; x0, x1 = -2.045, min(xs) + .01
    G = []
    for yy in line(-y - .004, y + .004, 13): k = 1 - (yy / y) ** 2; G.append([(x, yy, zz + .012 * k) for x, zz in ((x0, zt - .050), (x0 - .02, zt - .030), ((x0 + x1) / 2, zt - .014), (x1, zt - .002), (x1 - .004, zt - .012), ((x0 + x1) / 2, zt - .034), (x0, zt - .050))])
    p.grid(G, "paint"); p.grid(G, "paint", flip=True); p.group = "fixed"
    # small fins over the rear window, and the antenna
    for y in (.0, .13, .27, .42): a = c.hit([(-.965 + .06 * (y / .5) ** 2, y, 3)], (0, 0, -1))[0]; K.slab(p, [(a[0] + .045, a[2] - .008), (a[0] - .050, a[2] + .014), (a[0] - .060, a[2] - .030)], a[1] - .002, a[1] + .002, "paint", mirror=y > 0)
    a = c.hit([(-.84, 0, 3)], (0, 0, -1))[0]; p.lathe([(.016, -.004), (.014, .012), (.006, .022), (0, .022)], a, (-.1, 0, 1), "black", 16); p.tube([a + [-.004, 0, .015], a + [-.085, 0, .115]], [.0032, .0022], "black", 6)
    K.mirror(c, .665, 1.000, (.115, .195, .125), "paint"); finer.scuttle(c, .955); B.wipers(c, .955); K.wheels(c, dict(rim=.250, lip=.022, wide=.014, spokes=6, kind="broad", look="rim_dark", ring="rim_gray", disc=.165), .010)
    eye = (-.250, .365, 1.180); c.driver = eye; floor = .235; K.cabin(c, 1, floor, .56, eye, (-.12, .545), "bucket", (-.95, .555)); return floor, .95, -1.65


def kaze(K, c):
    b, m, t, p = c.b, c.m, c.t, c.p; L = b.L; s_ = lambda v: v[:, 1] > .5
    pane1 = [(.700, .842), (.185, 1.160), (-.02, 1.206), (-.545, 1.200), (-.520, .880)]; pane2 = [(-.600, .925), (-.600, 1.183), (-.816, 1.164), (-1.005, 1.012), (-.968, .945)]
    K.windows(c, [pane1, pane2], (.885, .085, .050), (-1.740, -.880, .055), trim=.014); c.treat["trim"] = dict(look="gloss")
    K.door(c, "Door_FL", t.side((462, 215), (455, 260), (460, 345), (485, 385), (825, 385), (860, 335), (883, 250), (875, 192)), pane1, .034, ((-.583, .70), (-.578, 1.3), 1))
    common(K, c)
    h = [(.99, 0), (.95, .40), (.885, .66), (1.02, .752), (1.30, .772), (1.54, .765), (1.72, .720), (1.92, .56), (2.05, .40), (2.115, .25), (2.135, 0)]; m.gap(c.top, Outline(soft(h + [(x, -y) for x, y in h[-2:0:-1]]), 0), lambda q, n: (n[:, 2] > .20) & (q[:, 0] > .8)); B.cowl(c, .885, .70)
    p.box((-.010, -.012, -.002), (.010, .012, .007), "black", .003, at=c.hit([(1.03, .29, 3)], (0, 0, -1))[0], mirror=True)
    # lamps: a square reflector inside, a round projector, an amber one at the outer end, all on black
    lamp = Outline(soft(t.round("front", (660, 551), (686, 522), (705, 502), (800, 482), (860, 452), (900, 443), (918, 452), (922, 480), (914, 507), (890, 530), (850, 541), (800, 546))), 0)
    def inside(at):
        a = t.round("front", (744, 517), (831, 494), (893, 482)); o = at([a[0][0]], [a[0][1]], .036)[0]; T = np.array([[.97, -.24, 0], [.24, .97, 0], [0, 0, 1.]]); p.box((-.03, -.080, -.040), (0, .080, .040), "chrome", .012, at=o, turn=T, mirror=True); p.box((-.004, -.071, -.032), (.004, .071, .032), "flute", .004, at=o, turn=T, mirror=True); p.lathe([(.017, 0), (.0165, .006), (.013, .007), (.012, .003), (.010, .012), (0, .016)], o + T @ np.array([.004, 0, 0]), (.97, .24, 0), "chrome", 20, mirror=True)
        for (u, z), r, look, ax in ((a[1], .030, "bowl", (.9, .4, 0)), (a[2], .030, "amber_rib", (.75, .66, 0))): o = at([u], [z - .004], .046)[0]; finer.projector(p, o, ax, r, look, 1.26)
    finer.frame(c, c.front, lamp, "gloss", .007, .0015, lambda v: v[:, 0] > 1.2, grow=-.004); B.lamp(c, c.front, lamp, "f_lamp", K.FACE, .062, (-.93, -.36, 0), "gloss", "lens_clear", inside)
    # openings, with a ledge under the big one; a black splitter with two rods, and fins on the corners
    K.piece(c, c.end, K.sym([(0, .437), (.380, .428), (.398, .405), (.396, .315), (.385, .300), (0, .300)]), "intake", "mesh", K.FACE, .030, deep=.075, way=(-1, 0, 0), wall="black"); K.piece(c, c.end, K.sym([(0, .300), (.386, .300), (.386, .232), (0, .225)]), "ledge", "paint", K.FACE, .010, deep=.018, way=(-1, 0, -.4), wall="paint")
    K.piece(c, c.front, t.round("front", (778, 662), (800, 636), (888, 622), (893, 645), (880, 670), (850, 688), (785, 690)), "outer", "mesh", K.FACE, .018, deep=.05, way=(-.88, -.45, 0), wall="black")
    K.splitter(c, .100, .112, .060, 1.66)
    ax = t.at("front", [(725, 680)])[0]; q = c.hit([(3, ax[1], .30)], (-1, 0, 0))[0]; n = np.array([1, .05, 0]); p.tube([q + [.0, 0, 0], q + [.045, .012, -.185]], .0042, "chrome", 8, mirror=True)
    for e in (q, q + [.045, .012, -.185]): p.lathe([(.008, -.006), (.008, .006), (0, .007)], e, (1, 0, .2), "steel", 10, mirror=True)
    p.group = "big"; can = lambda x: c.hit([(x, 2, .30)], (0, -1, 0))[0]; P = [can(x) for x in line(1.96, 1.70, 6)]; z = line(.265, .345, 6); I = np.array([[q[0], q[1] - .008, zz] for q, zz in zip(P, z)]); E = I + np.outer(line(.010, .075, 6), [0, 1, .10]); up = np.outer(np.r_[0, np.ones(5)] * .035, [0, 0, 1]); G = np.stack([I, E, E + up], 1); p.grid(G, "black", mirror=True); p.grid(G, "black", mirror=True, flip=True); p.group = "fixed"
    # side: marker, a handle in body color, the seam of the sill
    a, e = t.side((408, 300), (432, 315)); K.piece(c, c.side, [a, (e[0], a[1]), e, (a[0], e[1])], "marker", "amber_rib", SIDE, .006, deep=.002, wall="black"); c.to("Door_FL"); x, z = np.mean(t.side((790, 225), (855, 245)), 0); B.handle(c, x, z, length=.17); finer.keyhole(c, x - .115, z - .004); c.to("Body"); finer.defroster(c, .97, 1.10, .46)
    f = t.side((1330, 240)); m.gap(c.side, Outline([(-2.06, .600), (-2.055, .44), (-1.75, .375)] + [(-1.55, .30), (-1.55, .10), (-2.6, .10), (-2.6, .62)], 0), lambda q, n: (q[:, 0] < -1.5) & (n[:, 1] > .25) & (q[:, 2] > .28), .005)
    # tail: amber over red with a white corner; lid; a wide opening under the bumper with fins; one big pipe on the left
    T = lambda *q: t.round("rear", *q); K.piece(c, c.rear, soft(T((1034, 328), (1060, 321), (1100, 319), (1150, 324), (1182, 334), (1214, 371), (1031, 371)), 2), "tail0", "amber_rib", K.BACK, .010, deep=.016, way=(.95, -.2, 0), wall="black", lid="lens_red")
    K.piece(c, c.rear, soft(T((1031, 377), (1176, 377), (1180, 392), (1204, 421), (1085, 421), (1042, 409), (1031, 402)), 2), "tail1", "red_rib", K.BACK, .010, deep=.016, way=(.95, -.2, 0), wall="black", lid="lens_red"); K.piece(c, c.rear, soft(T((1181, 380), (1220, 380), (1262, 428), (1212, 428), (1184, 396)), 2), "tail2", "clear_rib", K.BACK, .006, deep=.014, way=(.95, -.2, 0), wall="black", lid="lens_clear")
    K.piece(c, c.rear, soft(T((1027, 322), (1060, 315), (1100, 313), (1152, 318), (1187, 329), (1222, 371), (1272, 433), (1082, 433), (1036, 419), (1025, 405)), 1), "tail_edge", "black", K.BACK, .010)
    r = t.end("rear", (1187, 329), (1272, 433)); m.gap(c.end, Outline(K.sym([(0, 1.1), (.70, 1.1), (.70, .84), tuple(r[0]), (r[1][0], r[1][1] - .012), (0, r[1][1] - .012)]), .012), lambda q, n: (n[:, 0] < -.35) & (n[:, 2] <= .60) & (q[:, 0] < -1.6), over=("paint",)); m.gap(c.top, Outline([(-1.80, -.665), (-1.80, .665), (-1.95, .640), (-2.6, .640), (-2.6, -.640), (-1.95, -.640)], .03), lambda q, n: (n[:, 2] > .60) & (q[:, 0] < -1.6))
    K.piece(c, c.end, K.sym([(0, .262), (.640, .256), (.690, .215), (.705, -.1), (0, -.1)]), "diffuser", "black", K.BACK, .02, deep=.20, way=(1, 0, 0), wall="black"); K.piece(c, c.end, K.sym([(0, .400), (.235, .400), (.235, .280), (0, .280)]), "dent", "paint", K.BACK, .012, deep=.010, way=(1, 0, 0), wall="paint")
    p.group = "big"
    for y in (.0, .30, .60): K.slab(p, [(-1.72, .235), (-2.10, .235), (-2.165, .115), (-2.10, .090), (-1.72, .125)], y - .004, y + .004, "black", .01)
    p.grid([[(x, y, z) for y in line(-.68, .68, 2)] for x, z in ((-1.70, .135), (-2.0, .180), (-2.08, .215))], "black"); q = np.array([-2.170, .475, .172]); N = 32 if not c.far else 10; p.lathe([(.074, .40), (.074, 0), (.066, -.004), (.065, .03), (.065, .20)], q, (1, 0, -.05), "chrome", N, flip=True); p.lathe([(.065, .16), (0, .16)], q, (1, 0, -.05), "under", 14); p.group = "fixed"
    # small mirrors on thin arms, wipers front and rear
    was = c.p; c.to("Door_FL"); x, z = .560, .885; y = float(b.cab_side(np.array([x]), np.array([z]))[0]); o = np.array([x, y, z]); c.p.tube([o + [0, -.01, -.02], o + [.02, .06, -.012], o + [.02, .105, .025]], .006, "black", 8); q = o + [.02, .125, .050]; None if c.far else (solid(c.p, lambda X, Y, Z: np.maximum(rbox(X, Y, Z, (0, 0, 0), (.042 - .30 * np.abs(Y) ** 1.6, .076, .041), .030), -.033 - X), ((-.05, .05), (-.09, .09), (-.05, .05)), "black", .0055, at=q), c.p.box((-.0350, -.062, -.029), (-.0325, .062, .029), "chrome", .0012, at=q)); c.p = was
    finer.scuttle(c, .885); B.wipers(c, .885); ys = line(-.06, -.52, 7); v = np.array([c.hit([(-1.665 + .06 * abs(q), q, 3)], (0, 0, -1))[0] for q in ys]); n = m.normals(v); p.tube(v + n * .014, .007, "rubber", 5); p.tube([v[-1] + n[-1] * .004 + [-.07, .02, 0], v[-1] + n[-1] * .022 + [-.03, .03, 0], v[3] + n[3] * .022], [.010, .007, .005], "black", 6)
    K.wheels(c, dict(rim=.262, lip=.040, wide=.012, spokes=10, kind="thin", look="rim_gray", ring="alloy", disc=.165, cone=1.3), .008)
    eye = (-.300, .355, 1.030); c.driver = eye; floor = .195; K.cabin(c, 2, floor, .49, eye, (-.17, .400), "bucket", (-.93, .415)); return floor, .86, -1.75
