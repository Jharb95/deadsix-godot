"""
The ground of the city, cut into flat pieces: roads, curbs, sidewalks, yards, lawns, paint on the road, the canal.
  python3 tools/city/ground.py        reads layout.json, writes ground.json, which build_city.gd draws
"""
import json, math, os
import shapely
from shapely.geometry import LineString, Point, Polygon, MultiLineString, box
from shapely.affinity import rotate
from shapely.ops import unary_union, linemerge, substring

HERE = os.path.dirname(os.path.abspath(__file__))
L = json.load(open(f"{HERE}/layout.json"))
W, H = L["half"]
SW = L["sidewalk"]
OUT = box(-W - 24, -H - 24, W + 24, H + 24)
polys = lambda g: [k for k in (g.geoms if hasattr(g, "geoms") else [g]) if k.geom_type == "Polygon" and k.area > .02]
lines_of = lambda g: [k for k in (g.geoms if hasattr(g, "geoms") else [g]) if k.geom_type == "LineString" and k.length > .05]


def tris(g):
    out = []
    for p in polys(g):
        for t in shapely.constrained_delaunay_triangles(p).geoms:
            if t.area < 1e-4: continue
            c = list(t.exterior.coords)[:3]
            if (c[1][0] - c[0][0]) * (c[2][1] - c[0][1]) - (c[1][1] - c[0][1]) * (c[2][0] - c[0][0]) > 0: c.reverse()      # counterclockwise from above
            out += [round(v, 3) for q in c for v in q]
    return out


roads = {n: LineString(r["line"]) for n, r in L["roads"].items()}
width = {n: r["width"] for n, r in L["roads"].items()}
blocks = unary_union([Polygon(b) for b in L["blocks"]]).buffer(0)
canal_line = LineString(L["canal"]["line"])
CW = L["canal"]["width"]
canal = canal_line.buffer(CW / 2, cap_style="flat")
canal = canal.intersection(OUT)
road_all = OUT.difference(blocks.buffer(.01)).difference(canal.buffer(.4)) if False else unary_union([roads[n].buffer(width[n] / 2, cap_style="flat") for n in roads]).buffer(5).buffer(-5)
bridge = road_all.intersection(canal.buffer(.45))
lots = {n: (v["kind"], Polygon(v["shape"]).buffer(0)) for n, v in L["lots"].items()}
houses = {b["name"]: rotate(box(b["x"] - b["w"] / 2, b["z"] - b["d"] / 2, b["x"] + b["w"] / 2, b["z"] + b["d"] / 2), -b["turn"], origin=(b["x"], b["z"])) for b in L["buildings"]}
inside = unary_union([p.buffer(-.1) for p in houses.values()])

# roads lie at 0, everything else 15 cm higher
land = OUT.difference(road_all.buffer(-.02)).difference(canal)
kinds = {"asphalt": [], "grass": [], "dirt": [], "paving": []}
for n, (k, p) in lots.items():
    kinds[k].append(p.intersection(land))
curb_strip = road_all.buffer(.32).difference(road_all)
asph = unary_union(kinds["asphalt"]).buffer(.05).buffer(-.05)
paving = unary_union(kinds["paving"]).difference(asph)
dirt = unary_union(kinds["dirt"]).difference(asph).difference(road_all.buffer(SW))
walk = road_all.buffer(SW).intersection(land).union(canal.buffer(3.0).intersection(land)).difference(asph).difference(curb_strip)
taken = unary_union([asph, paving, dirt, walk, curb_strip])
grass = unary_union(kinds["grass"]).difference(taken)
yard = land.difference(unary_union([taken, grass]))
# some of the ground behind the houses is overgrown
import random
rnd = random.Random(5)
weeds = unary_union([Point(rnd.uniform(-W, W), rnd.uniform(-H, H)).buffer(rnd.uniform(4, 13), 5) for _ in range(150)]).intersection(yard.buffer(-1.2)).difference(unary_union([Point(p).buffer(3) for p in L["spawns"]]))
yard = yard.difference(weeds)
paths = unary_union([])
park = lots["park"][1]
flat = {"asphalt": tris(asph.difference(inside)), "paving": tris(paving.difference(walk).difference(inside)), "dirt": tris(dirt.difference(inside)), "sidewalk": tris(walk.difference(inside)),
        "grass": tris(unary_union([grass, weeds]).difference(inside)), "yard": tris(yard.difference(inside))}
solid_land = tris(land)
road_flat = tris(road_all.difference(canal))
bridge_flat = tris(road_all.intersection(canal))

# curbs: lines along the road's edge, the road on their left; low where cars drive over them
edge = road_all.boundary.intersection(OUT.buffer(-.5)).difference(canal.buffer(.1))
curbs, ramps = [], []
def add(line, to):
    line = line.simplify(.02)
    c = list(line.coords)
    m = line.interpolate(line.length / 2); a = line.interpolate(max(0, line.length / 2 - .1))
    dx, dz = m.x - a.x, m.y - a.y; q = math.hypot(dx, dz) or 1
    if road_all.contains(Point(m.x + dz / q * .2, m.y - dx / q * .2)) is False: c.reverse()
    to.append([[round(x, 3), round(z, 3)] for x, z in c])
drive = asph.buffer(.6)
merged = linemerge([k for k in lines_of(edge)]) if len(lines_of(edge)) > 1 else edge
for k in lines_of(merged):
    for p in lines_of(k.difference(drive)): add(p, curbs)
    for p in lines_of(k.intersection(drive)): add(p, ramps)

# paint
quads = []                                       # [color, x, z, x, z, x, z, x, z]
def strip(line, w, c):
    pts = list(line.coords)
    for a, b in zip(pts, pts[1:]):
        dx, dz = b[0] - a[0], b[1] - a[1]; q = math.hypot(dx, dz)
        if q < .01: continue
        nx, nz = dz / q * w / 2, -dx / q * w / 2
        quads.append([c] + [round(v, 3) for v in (a[0] + nx, a[1] + nz, b[0] + nx, b[1] + nz, b[0] - nx, b[1] - nz, a[0] - nx, a[1] - nz)])
crossings = [Point(p) for p in L["crossings"]]
zebra = []                                       # where the crosswalks are
def reach(n, c):                                 # how far the crossing's middle is from where this road's crosswalk goes
    others = [m for m in roads if m != n and roads[m].distance(c) < 1]
    return max(width[m] for m in others) / 2 + 2.6
for n, l in roads.items():
    stops = []
    for c in crossings:
        if l.distance(c) > 1: continue
        s = l.project(c); r = reach(n, c)
        for sg in (-1, 1):
            q = s + sg * r
            # walk away from the crossing until both ends of the crosswalk are clear of the other road
            for _ in range(24):
                if 6 < q < l.length - 6:
                    p = l.interpolate(q); o = l.interpolate(q + .1); dx, dz = (o.x - p.x) * 10, (o.y - p.y) * 10
                    if all(LineString([(p.x - dz * k * width[n] * .5, p.y + dx * k * width[n] * .5), (p.x - dz * k * (width[n] * .5 + 1.2), p.y + dx * k * (width[n] * .5 + 1.2))]).difference(road_all).length > .9 for k in (-1, 1)): break
                q += sg * .4
            stops.append((q, sg))
            if not (6 < q < l.length - 6): continue
            p = l.interpolate(q)
            if abs(p.x) > W - 4 or abs(p.y) > H - 4: continue
            a = l.interpolate(q - .2); b = l.interpolate(q + .2)
            dx, dz = b.x - a.x, b.y - a.y; k = math.hypot(dx, dz); dx /= k; dz /= k
            half = width[n] / 2 - .5
            zebra.append(LineString([(p.x - dz * half, p.y + dx * half), (p.x + dz * half, p.y - dx * half)]).buffer(1.6, cap_style="flat"))
            i = -half
            while i <= half - .4:                # bars along the road, like American crosswalks
                x, z = p.x - dz * (i + .22), p.y + dx * (i + .22)
                strip(LineString([(x - dx * 1.4, z - dz * 1.4), (x + dx * 1.4, z + dz * 1.4)]), .45, 0)
                i += .95
            far = 2.6 * sg                       # stop line on the side cars arrive from (they drive on the right)
            x, z = p.x + dx * far, p.y + dz * far
            e = -sg
            strip(LineString([(x + dz * e * .25, z - dx * e * .25), (x + dz * e * half, z - dx * e * half)]), .4, 0)
    # the middle lines, not across the crossings
    cut = sorted(stops); s = 0; gaps = []
    for c in crossings:
        if l.distance(c) < 1:
            m = l.project(c); lo = [q for q, g in cut if g < 0 and q < m]; hi = [q for q, g in cut if g > 0 and q > m]
            gaps.append(((max(lo) if lo else m) - 3.2, (min(hi) if hi else m) + 3.2))
    gaps.sort()
    free = []; s = 0
    for a, b in gaps + [(l.length, l.length)]:
        if a > s: free.append((s, a))
        s = max(s, b)
    for a, b in free:
        if b - a < 3: continue
        part = substring(l, a, b)
        if width[n] >= 10:
            for o in (-.13, .13):
                for k in lines_of(part.parallel_offset(abs(o), "left" if o < 0 else "right")): strip(k.simplify(.02), .11, 1)
        else:
            s = 0
            while s < part.length - 1: strip(substring(part, s, min(s + 3, part.length)), .12, 1); s += 9
        if width[n] >= 12:                       # parking lane
            for side in ("left", "right"):
                for k in lines_of(part.parallel_offset(width[n] / 2 - 2.35, side)): strip(k.simplify(.02), .1, 0)

# parking spaces on the lots
def spaces(lot, x0, z0, x1, z1, deep, side):
    l = LineString([(x0, z0), (x1, z1)]); dx, dz = (x1 - x0) / l.length, (z1 - z0) / l.length
    nx, nz = -dz * side, dx * side; s = 0; got = []
    area = lots[lot][1].buffer(.1)
    while s <= l.length:
        a = (x0 + dx * s, z0 + dz * s); b = (a[0] + nx * deep, a[1] + nz * deep)
        if area.contains(LineString([a, b])):
            strip(LineString([a, b]), .1, 0)
            if s + 2.6 <= l.length: got.append([round(a[0] + dx * 1.3 + nx * deep / 2, 2), round(a[1] + dz * 1.3 + nz * deep / 2, 2), round(math.degrees(math.atan2(nx, nz)), 1)])
        s += 2.6
    return got
def around(name, dz, half, side, deep=5.2):      # a row in a building's own space: dz = how far in front of its front wall
    b = next(b for b in L["buildings"] if b["name"] == name); t = math.radians(b["turn"]); z = b["d"] / 2 + dz
    f = lambda x: (b["x"] + x * math.cos(t) + z * math.sin(t), b["z"] - x * math.sin(t) + z * math.cos(t))
    a, c = f(-half), f(half)
    return (*a, *c, deep, side)
parking = []
for lot, args in (("supermarket lot", ("supermarket", 8, 28, 1)), ("supermarket lot", ("supermarket", 23.5, 28, -1)), ("hospital lot", ("hospital", 9, 30, 1)), ("hospital lot", ("hospital", 26, 30, -1)),
                  ("club lot", ("club", 9, 26, 1)), ("club lot", ("club", 26, 26, -1)), ("police yard", ("police", -33, 19, -1)), ("autoshop yard", ("autoshop", 9, 11, 1))):
    parking += spaces(lot, *around(*args))

# street things: spots along the sidewalks
crosswalks = unary_union(zebra)
def parks_well(x, z, dx, dz, nx, nz):             # dx, dz = along the road, nx, nz = to the curb. The whole car, not just its middle
    at = lambda a, c: (x + dx * a + nx * c, z + dz * a + nz * c)
    car = Polygon([at(-2.5, -1), at(2.5, -1), at(2.5, .97), at(-2.5, .97)])
    if not road_all.contains(car) or car.intersects(drive) or crosswalks.distance(car) < 2.5: return False
    return all(not road_all.contains(Point(at(a, 1.9))) for a in (-4.5, -2.5, 0, 2.5, 4.5))      # the curb runs beside all of it: no corner, no side street
# the dice for lamps, trees and parked cars fall as if the dealership weren't there, so the other streets stay as they are
late = Polygon(L["lots"]["dealership lot"]["shape"]).buffer(.6) if "dealership lot" in L["lots"] else None
if late: drive = unary_union([Polygon(v["shape"]).buffer(0) for n, v in L["lots"].items() if v["kind"] == "asphalt" and n != "dealership lot"]).buffer(.05).buffer(-.05).buffer(.6)
spots = {"lamp": [], "tree": [], "park_car": [], "hydrant": [], "bin": [], "pole": []}
busy = unary_union([canal.buffer(4), drive.buffer(1.5)] + [c.buffer(9) for c in crossings] + [Point(p).buffer(6) for p in L["exits"].values()])
def outward(line, s, side, o):
    a, b = line.interpolate(max(0, s - .3)), line.interpolate(min(line.length, s + .3)); q = math.hypot(b.x - a.x, b.y - a.y)
    dx, dz = (b.x - a.x) / q, (b.y - a.y) / q; p = line.interpolate(s)
    nx, nz = -dz * side, dx * side
    return p.x + nx * o, p.y + nz * o, math.degrees(math.atan2(-nx, -nz))          # turn: +z looks at the road
for n, l in roads.items():
    s, k = 14.0, 0
    while s < l.length - 8:
        side = 1 if k % 2 else -1
        x, z, t = outward(l, s, side, width[n] / 2 + .75); p = Point(x, z)
        if abs(x) < W + 4 and abs(z) < H + 4 and not road_all.contains(p) and not canal.buffer(1).contains(p) and not drive.contains(p):
            spots["lamp"].append([round(x, 2), round(z, 2), round(t, 1), round(width[n] * .22, 2)])
        s += 17 if width[n] > 10 else 19; k += 1
    for side in (1, -1):
        s = 8.0
        while s < l.length - 8:
            x, z, t = outward(l, s, side, width[n] / 2 + 1.0); p = Point(x, z)
            if abs(x) < W - 3 and abs(z) < H - 3 and not busy.contains(p) and not road_all.buffer(.4).contains(p) and all(math.hypot(x - q[0], z - q[1]) > 3.4 for q in spots["lamp"]):
                r = rnd.random()
                spots["tree" if r < .34 else "hydrant" if r < .42 else "bin" if r < .56 else "pole" if r < .66 else "none"] = spots.get("tree" if r < .34 else "hydrant" if r < .42 else "bin" if r < .56 else "pole" if r < .66 else "none", []) + [[round(x, 2), round(z, 2), round(t, 1)]]
            s += rnd.uniform(6.5, 9)
        if width[n] >= 9:
            s = 6.0
            while s < l.length - 6:
                x, z, t = outward(l, s, side, width[n] / 2 - 1.15)
                if abs(x) < W - 6 and abs(z) < H - 6 and not busy.contains(Point(x, z)) and rnd.random() < (.40 if width[n] > 11 else .22):
                    ok = False
                    for shift in (0, 1, -1, 2, -2, 3, -3):           # a little further along if it doesn't fit here
                        if not 6 < s + shift < l.length - 6: continue
                        x, z, t = outward(l, s + shift, side, width[n] / 2 - 1.15)
                        nx, nz = -math.sin(math.radians(t)), -math.cos(math.radians(t))
                        if parks_well(x, z, nz, -nx, nx, nz) and all(math.hypot(x - q[0], z - q[1]) > 5.6 for q in spots["park_car"] if q[3]):
                            ok = True; break
                    spots["park_car"].append([round(x, 2), round(z, 2), round(t + 90 * (1 if side > 0 else -1), 1), ok])
                s += 6.2
if late:
    for k, far in (("lamp", 0), ("tree", 1.5), ("hydrant", .5), ("bin", .5), ("pole", .5), ("park_car", 3)):
        # build_city.gd throws its own dice for each car, so cars stay in the list as "no good place"
        spots[k] = [q[:3] + [False] if k == "park_car" and late.distance(Point(q[:2])) < far else q for q in spots[k] if k == "park_car" or late.distance(Point(q[:2])) > far]
print("cars without a good place", sum(not q[3] for q in spots["park_car"]))
print({k: len(v) for k, v in spots.items()}, len(parking), "parking spaces", len(quads), "paint", {k: len(v) // 6 for k, v in flat.items()}, len(curbs), len(ramps))

# canal edges (without the bridges), the road on the bridge
sides = []
for sg in ("left", "right"):
    e = canal_line.parallel_offset(CW / 2, sg)
    sides.append([[[round(x, 3), round(z, 3)] for x, z in k.coords] for k in lines_of(e.intersection(OUT).difference(road_all.buffer(.05)))])
under = tris(canal)
bridge_edges = [[[round(x, 3), round(z, 3)] for x, z in k.coords] for k in lines_of(road_all.boundary.intersection(canal.buffer(.45)))]
json.dump(dict(road=road_flat, bridge=bridge_flat, land=solid_land, flat=flat, curbs=curbs, ramps=ramps, paint=quads, canal_sides=sides, canal_bed=under, bridge_edges=bridge_edges,
               spots=spots, parking=parking), open(f"{HERE}/ground.json", "w"))
