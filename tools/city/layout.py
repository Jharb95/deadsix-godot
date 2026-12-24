"""
The plan of the city: roads, canal, the places to loot, and rows of ordinary buildings along every street.
  python3 tools/city/layout.py                 writes tools/city/layout.json, which build_city.gd builds from
  python3 tools/city/layout.py plan.png        also draws the plan
Meters. x = east, z = south, the middle of the map is 0, 0. A building's front faces +z before it's turned.
"""
import json, math, os, random, sys
from shapely.geometry import LineString, Point, Polygon, box
from shapely.affinity import rotate, translate
from shapely.ops import unary_union

HERE = os.path.dirname(os.path.abspath(__file__))
HALF = (240, 200)
SIDEWALK = 3.6
rnd = random.Random(8)

# name: (width from curb to curb, points)
ROADS = {
    "Harbor Road": (13.5, [(-262, -14), (-205, -24), (-160, -12), (-110, 8), (-48, 22), (0, 41), (55, 38), (110, 12), (175, 12), (212, 30), (262, 46)]),
    "Mill Street": (10, [(-262, -128), (-190, -122), (-140, -104), (-90, -86), (-35, -86), (30, -92), (100, -84), (170, -98), (262, -84)]),
    "Quarry Street": (10, [(-262, 98), (-205, 104), (-150, 98), (-85, 112), (-22, 124), (45, 156), (118, 152), (200, 170), (262, 164)]),
    "Kiln Lane": (9.5, [(-128, -222), (-138, -160), (-140, -104), (-126, -50), (-110, 8), (-112, 60), (-85, 112), (-72, 160), (-78, 222)]),
    "Grand Avenue": (12, [(112, -222), (104, -150), (100, -84), (112, -40), (110, 12), (100, 70), (118, 152), (112, 222)]),
    "Station Street": (8.5, [(30, -92), (47, -45), (42, 0), (55, 38)]),
    "Foundry Street": (9, [(170, -98), (186, -45), (175, 12), (190, 80), (200, 170)]),
}
CANAL = (17, [(-26, -230), (-46, -150), (-30, -86), (-14, -40), (-34, 10), (-52, 60), (-34, 120), (-4, 170), (4, 230)])

# name: x, z, turn, width, depth, floors you can enter, floors in all, look
PLACES = {
    "police": (12, -10, -8, 44, 28, 2, 3, "civic"),
    "bank": (194, -141, -5, 34, 28, 2, 6, "limestone"),
    "hospital": (62, -148, 3, 54, 26, 3, 5, "slab"),
    "apartments": (-86, -120, 8, 40, 16, 4, 5, "brick"),
    "supermarket": (-203, -73, 6, 44, 30, 1, 1, "shed"),
    "construction": (-182, 52, 4, 32, 26, 5, 5, "frame"),
    "club": (-192, 152, 176, 34, 26, 1, 2, "loft"),
    "warehouse": (58, 181, 178, 46, 24, 1, 1, "loft"),
    "hotel": (64, 106, 12, 36, 20, 4, 8, "limestone"),
    "garage": (143, -38, 4, 42, 34, 3, 3, "deck"),
    "autoshop": (225, 118, -84, 26, 14, 1, 1, "loft"),
    "minimart": (155, 111, 4, 20, 11, 1, 1, "shed"),
    "pharmacy": (-110.3, -54, -75, 20, 14, 1, 3, "brick"),
    "electronics": (142, 31, 180, 24, 16, 2, 3, "brick"),
    "cafe": (17, 60, 181, 20, 13, 1, 4, "palebrick"),
    "pawnshop": (-93.6, 57, -86, 18, 13, 1, 3, "brick"),
}
# open ground: name: (kind, polygon)
def lot(x, z, turn, w, d):
    return rotate(box(x - w / 2, z - d / 2, x + w / 2, z + d / 2), -turn, origin=(x, z))
LOTS = {
    "supermarket lot": ("asphalt", lot(-203, -43, 6, 62, 28)), "supermarket back": ("asphalt", lot(-203, -98, 6, 56, 14)),
    "supermarket drive": ("asphalt", lot(-175, -80, 6, 8, 100)),
    "hospital lot": ("asphalt", lot(58, -112, 3, 70, 34)),
    "police yard": ("asphalt", lot(6, -36, -8, 46, 22)), "police drive": ("asphalt", lot(38, -33, -8, 22, 9)),
    "police square": ("paving", lot(17, 18, -8, 46, 28)), "apartment path": ("paving", lot(-82, -101, 8, 14, 24)),
    "park": ("grass", lot(12, -66, -4, 60, 30)),
    "bank plaza": ("paving", lot(195, -115, -5, 52, 24)), "bank drive": ("asphalt", lot(222, -130, -5, 9, 70)),
    "club lot": ("asphalt", lot(-194, 122, 176, 60, 32)), "club drive": ("asphalt", lot(-166, 146, 176, 8, 50)),
    "construction dirt": ("dirt", lot(-182, 44, 4, 76, 74)),
    "construction gate": ("dirt", lot(-190, 84, 4, 12, 36)),
    "freight yard": ("asphalt", lot(62, 162, 178, 88, 14)),
    "gas station": ("asphalt", lot(156, 130, 4, 52, 44)),
    "garage front": ("asphalt", lot(143, -13, 0, 58, 14)), "garage lane": ("asphalt", lot(117.5, -38, 4, 14, 10)),
    "apartment court": ("grass", lot(-90, -146, 8, 56, 26)),
    "hotel drive": ("paving", lot(60, 128, 192, 44, 14)), "hotel lane": ("asphalt", lot(66, 140, 192, 9, 26)),
    "autoshop yard": ("asphalt", lot(210, 118, -84, 34, 26)),
    "triangle": ("grass", lot(78, 68, 10, 34, 34)),
}
EXITS = {
    "West checkpoint": (-226, -20), "East roadblock": (227, 36), "Mill Street gate": (-222, -125), "Hospital road": (110, -186),
    "Canal tunnel": (-37, -186), "Quarry barricade": (222, 167), "South freight gate": (113, 186), "Old mill road": (-77, 186),
}
SPAWNS = [(-232, -70), (-228, 40), (-228, 140), (-120, 188), (-40, 186), (22, 190), (160, 188), (232, -170), (232, 100), (232, 0), (232, -60), (150, -190), (20, -190), (-70, -186), (-180, -186), (-232, -150)]

W, H = HALF
MAP = box(-W, -H, W, H)
strips = {}
roads = {n: LineString(p) for n, (w, p) in ROADS.items()}


def curve(pts):
    """Rounds the corners of a road."""
    for _ in range(3):
        out = [pts[0]]
        for a, b in zip(pts, pts[1:]):
            out += [(a[0] * .75 + b[0] * .25, a[1] * .75 + b[1] * .25), (a[0] * .25 + b[0] * .75, a[1] * .25 + b[1] * .75)]
        pts = out + [pts[-1]]
    return pts


def through(pts, keep):
    """Rounded like curve(), but still goes through the crossings."""
    parts, cur = [], [pts[0]]
    for p in pts[1:]:
        cur.append(p)
        if p in keep:
            parts.append(cur)
            cur = [p]
    if len(cur) > 1:
        parts.append(cur)
    out = []
    for c in parts:
        c = curve(c) if len(c) > 2 else c
        out += c if not out else c[1:]
    return out


all_pts = [p for w, ps in ROADS.values() for p in ps]
cross = {p for p in all_pts if all_pts.count(p) > 1}
lines = {n: LineString(through(p, cross)) for n, (w, p) in ROADS.items()}
road = unary_union([lines[n].buffer(ROADS[n][0] / 2, cap_style="flat") for n in ROADS])
road = road.buffer(5, join_style="round").buffer(-5, join_style="round")        # rounded street corners
canal_line = LineString(curve(CANAL[1]))
canal = canal_line.buffer(CANAL[0] / 2, cap_style="flat")
bank_walk = canal_line.buffer(CANAL[0] / 2 + .4, cap_style="flat")
blocks = MAP.buffer(20).difference(road).difference(bank_walk)
blocks = [b.simplify(.04) for b in (blocks.geoms if hasattr(blocks, "geoms") else [blocks]) if b.area > 60]


clear = {"asphalt": road.buffer(.1), "dirt": road.buffer(.1)}
for n, (k, p) in list(LOTS.items()):
    q_ = p.difference(clear.get(k, road.buffer(SIDEWALK))).difference(canal_line.buffer(CANAL[0] / 2 + 2.2))
    LOTS[n] = (k, max(q_.geoms, key=lambda g: g.area) if hasattr(q_, "geoms") else q_)


def rect(x, z, turn, w, d):
    return rotate(box(x - w / 2, z - d / 2, x + w / 2, z + d / 2), -turn, origin=(x, z))


buildings = []
taken = [road.buffer(SIDEWALK - .15), canal_line.buffer(CANAL[0] / 2 + 3.5)]
for n, (x, z, t, w, d, enter, floors, look) in PLACES.items():
    r = rect(x, z, t, w, d)
    bad = r.intersection(unary_union(taken)).area
    if bad > .5:
        print("!!", n, "stands on something:", round(bad))
    buildings.append(dict(name=n, x=x, z=z, turn=t, w=w, d=d, enter=enter, floors=floors, look=look))
for b in buildings:
    taken.append(rect(b["x"], b["z"], b["turn"], b["w"] + 5, b["d"] + 5))
for k, p in LOTS.values():
    taken.append(p.buffer(.5))
for x, z in list(EXITS.values()) + SPAWNS:
    taken.append(Point(x, z).buffer(5))
busy = unary_union(taken)

DISTRICTS = [  # middle, looks, floors from-to
    ((150, -30), ["limestone", "limestone", "brick", "glass", "palebrick"], (5, 11)), ((60, -140), ["slab", "brick", "palebrick"], (3, 7)),
    ((40, 60), ["brick", "palebrick", "limestone", "brick"], (3, 6)), ((-90, -100), ["brick", "brick", "palebrick"], (3, 5)),
    ((-190, -60), ["palebrick", "slab", "brick"], (2, 4)), ((-150, 120), ["loft", "loft", "brick"], (1, 3)), ((180, 130), ["brick", "loft", "palebrick"], (2, 4))]


def filler(x, z, turn, w, d, count):
    (_, looks, (lo, hi)) = min(DISTRICTS, key=lambda q: math.hypot(q[0][0] - x, q[0][1] - z))
    f = rnd.randint(lo, hi)
    shop = f > 1 and w >= 13 and count % 3 == 0 and MAP.buffer(-9).contains(Point(x, z))
    buildings.append(dict(name=f"house{len(buildings)}", x=round(x, 2), z=round(z, 2), turn=round(turn, 2), w=round(w, 1), d=round(d, 1),
                          enter=1 if shop else 0, floors=f, look=rnd.choice(looks)))


count = 0
for n, line in lines.items():
    half = ROADS[n][0] / 2 + SIDEWALK
    for side in (1, -1):
        s = 4.0
        while s < line.length - 6:
            w, d = rnd.uniform(12, 24), rnd.uniform(12, 17)
            placed = False
            for w2 in (w, 14, 10):
                a, b = line.interpolate(s), line.interpolate(min(s + w2, line.length))
                dx, dz = b.x - a.x, b.y - a.y
                l = math.hypot(dx, dz)
                if l < w2 * .9:
                    break
                nx, nz = -dz / l * side, dx / l * side
                mid = line.interpolate(s + w2 / 2)
                for push in (0, .7, 1.6):
                    o = half + push + d / 2
                    x, z = mid.x + nx * o, mid.y + nz * o
                    turn = math.degrees(math.atan2(-nx, -nz))
                    r = rect(x, z, turn, w2 + .3, d + .5)
                    if not busy.intersects(r) and MAP.buffer(9).contains(r):
                        busy = busy.union(rect(x, z, turn, w2, d + 2))
                        filler(x, z, turn, w2 - .05, d, count)
                        count += 1
                        s += w2 + (rnd.uniform(3.4, 5.0) if rnd.random() < .34 else .25)
                        placed = True
                        break
                if placed:
                    break
            if not placed:
                s += 2.5
# a second row behind the first, so the blocks aren't hollow: back houses and workshops around the alleys
for n, line in lines.items():
    for side in (1, -1):
        s = rnd.uniform(6, 20)
        while s < line.length - 12:
            w, d = rnd.uniform(11, 18), rnd.uniform(10, 14)
            o = ROADS[n][0] / 2 + SIDEWALK + 17 + rnd.uniform(5, 9) + d / 2
            a, b = line.interpolate(s), line.interpolate(s + w)
            l = math.hypot(b.x - a.x, b.y - a.y)
            nx, nz = -(b.y - a.y) / l * side, (b.x - a.x) / l * side
            x, z = (a.x + b.x) / 2 + nx * o, (a.y + b.y) / 2 + nz * o
            turn = math.degrees(math.atan2(-nx, -nz)) + rnd.choice((0, 0, 180))
            r = rect(x, z, turn, w, d)
            if rnd.random() < .62 and not busy.intersects(r.buffer(3.2)) and MAP.buffer(4).contains(r):
                busy = busy.union(r.buffer(.5))
                filler(x, z, turn, w, d, 1)
                buildings[-1]["floors"] = min(buildings[-1]["floors"], rnd.randint(1, 4))
                s += w + rnd.uniform(6, 14)
            else:
                s += 4
# the ring around the map: nothing to enter, just the rest of the city
ring = []
def ring_side(ax, az, bx, bz, turn):
    global busy
    l = math.hypot(bx - ax, bz - az); s = 0
    while s < l:
        w, d = rnd.uniform(14, 28), 16
        x, z = ax + (bx - ax) * (s + w / 2) / l, az + (bz - az) * (s + w / 2) / l
        r = rect(x, z, turn, w, d)
        if not busy.intersects(r.buffer(-.2)):
            _, looks, (lo, hi) = min(DISTRICTS, key=lambda q: math.hypot(q[0][0] - x, q[0][1] - z))
            buildings.append(dict(name=f"edge{len(buildings)}", x=round(x, 2), z=round(z, 2), turn=turn, w=round(w - .1, 1), d=d, enter=0,
                                  floors=rnd.randint(max(lo, 2), hi + 1), look=rnd.choice(looks), edge=True))
            s += w
        else:
            s += 2
E1 = 9
ring_side(-W - 18, -H - E1, W + 18, -H - E1, 0); ring_side(-W - 18, H + E1, W + 18, H + E1, 180)
ring_side(-W - E1, -H, -W - E1, H, 90); ring_side(W + E1, -H, W + E1, H, -90)

inside = unary_union([rect(b["x"], b["z"], b["turn"], b["w"], b["d"]) for b in buildings])
for n, (x, z) in EXITS.items():
    if inside.intersects(Point(x, z).buffer(4)): print("!! exit in a wall:", n)
for p in SPAWNS:
    if inside.intersects(Point(p).buffer(3)): print("!! spawn in a wall:", p)
xy = lambda g: [[round(a, 2), round(b, 2)] for a, b in list(g.exterior.coords)[:-1]]
json.dump(dict(half=HALF, sidewalk=SIDEWALK, roads={n: dict(width=ROADS[n][0], line=[[round(a, 2), round(b, 2)] for a, b in lines[n].coords]) for n in lines},
               crossings=[list(p) for p in sorted(cross)], canal=dict(width=CANAL[0], line=[[round(a, 2), round(b, 2)] for a, b in canal_line.coords]),
               blocks=[xy(b) for b in blocks], lots={n: dict(kind=k, shape=xy(p)) for n, (k, p) in LOTS.items()},
               exits=EXITS, spawns=SPAWNS, buildings=buildings), open(f"{HERE}/layout.json", "w"), indent=0)
print(len(buildings), "buildings,", sum(b["enter"] > 0 for b in buildings), "to go into,", len(blocks), "blocks,", [len(b.interiors) for b in blocks if b.interiors])

if len(sys.argv) > 1:
    from PIL import Image, ImageDraw, ImageFont
    S, P, T = 6, 60, 130
    im = Image.new("RGB", (int(2 * W * S + 2 * P), int(2 * H * S + P + T + 30)), (22, 25, 34)); d = ImageDraw.Draw(im)
    font = lambda n: ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", n)
    q = lambda a: (P + (a[0] + W) * S, T + (a[1] + H) * S)
    def poly(g, c, o=None, w=2):
        g = g.intersection(MAP)
        for k in (g.geoms if hasattr(g, "geoms") else [g]):
            if k.geom_type == "Polygon" and not k.is_empty:
                d.polygon([q(a) for a in k.exterior.coords], fill=c)
                if o: d.line([q(a) for a in k.exterior.coords], fill=o, width=w)
    poly(MAP, (52, 55, 63))
    for b in blocks: poly(b, (98, 98, 96))
    for k, p in LOTS.values(): poly(p, {"grass": (72, 100, 66), "dirt": (116, 94, 70), "asphalt": (70, 72, 78), "paving": (122, 118, 108)}[k])
    poly(canal, (44, 84, 122))
    poly(canal.intersection(road), (52, 55, 63))
    for n, l in lines.items():
        for i in range(0, int(l.length), 7):
            d.line([q(l.interpolate(i).coords[0]), q(l.interpolate(i + 3.5).coords[0])], fill=(206, 184, 96), width=3)
    HOT = {"police", "bank", "club"}
    for b in buildings:
        r = rect(b["x"], b["z"], b["turn"], b["w"], b["d"])
        c = (198, 58, 50) if b["name"] in HOT else (204, 124, 70) if b["name"] in PLACES else (150, 112, 84) if b["enter"] else (66, 66, 74)
        poly(r, c, (18, 18, 22))
    for n, (x, z, *_r) in PLACES.items():
        d.text(q((x, z)), {"minimart": "gas + mini mart", "autoshop": "auto shop", "garage": "parking garage", "club": "strip club"}.get(n, n).upper(), font=font(26 if n in HOT else 20), fill="white", anchor="mm", stroke_width=4, stroke_fill=(15, 15, 20))
    d.text(q((14, -66)), "PARK", font=font(18), fill="white", anchor="mm", stroke_width=3, stroke_fill=(15, 15, 20))
    d.text(q((-50, 62)), "CANAL", font=font(18), fill=(190, 220, 255), anchor="mm", stroke_width=3, stroke_fill=(15, 15, 20))
    for n, k, dy in (("Harbor Road", .27, 0), ("Mill Street", .52, 0), ("Quarry Street", .3, 0), ("Grand Avenue", .62, 0), ("Kiln Lane", .3, 0), ("Foundry Street", .55, 0)):
        l = lines[n]; a, b = l.interpolate(k, normalized=True), l.interpolate(k + .02, normalized=True)
        ang = -math.degrees(math.atan2(b.y - a.y, b.x - a.x)); ang = ang + 180 if ang < -91 else ang
        t = Image.new("RGBA", (330, 44)); ImageDraw.Draw(t).text((165, 22), n, font=font(24), fill=(235, 235, 240, 255), anchor="mm", stroke_width=4, stroke_fill=(40, 42, 50, 255))
        t = t.rotate(ang, expand=True, resample=Image.BICUBIC); c = q((a.x, a.y)); im.paste(t, (int(c[0] - t.width / 2), int(c[1] - t.height / 2)), t)
    for n, (x, z) in EXITS.items():
        a, b = q((x, z)); d.ellipse([a - 21, b - 21, a + 21, b + 21], fill=(56, 188, 92), outline="white", width=4)
        wd = d.textlength(n, font=font(20)); tx = min(max(a, P + wd / 2 + 4), im.width - P - wd / 2 - 4)
        d.text((tx, b + (38 if z < 0 or z < 100 else -38)), n, font=font(20), fill=(180, 255, 196), anchor="mm", stroke_width=4, stroke_fill=(10, 22, 12))
    for p in SPAWNS:
        a, b = q(p); d.polygon([(a, b - 15), (a + 14, b + 11), (a - 14, b + 11)], fill=(88, 168, 255), outline="white")
    d.text((P, 40), "Loot city, new layout", font=font(46), fill="white", anchor="lm")
    d.text((im.width - P, 40), "480 x 400 m", font=font(34), fill=(205, 208, 215), anchor="rm")
    x = P
    for c, t in (((198, 58, 50), "best loot"), ((204, 124, 70), "big places to loot"), ((150, 112, 84), "small shops"), ((66, 66, 74), "closed buildings"), ((56, 188, 92), "ways out"), ((88, 168, 255), "squads arrive")):
        d.rectangle([x, 82, x + 28, 110], fill=c, outline="white"); d.text((x + 40, 96), t, font=font(24), fill="white", anchor="lm"); x += 70 + d.textlength(t, font=font(24))
    im.resize((im.width * 2 // 3, im.height * 2 // 3), Image.LANCZOS).save(sys.argv[1])
