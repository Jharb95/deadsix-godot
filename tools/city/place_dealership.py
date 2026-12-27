"""
Puts the car dealership in the plan of the city, and takes out the buildings it needs the room of. Run once, on 2026-12-27, with 144 72 -90, after Muzz said yes.
  python3 tools/city/place_dealership.py X Z TURN            shows which buildings would go
  python3 tools/city/place_dealership.py X Z TURN --write city_dice.json    changes layout.json; then go on with ground.py (README.md)
Build the city first: that writes city_dice.json into Godot's user folder, needed so the rooms and shops that stay don't change.
layout.py would throw its dice again and move houses all over the city, so this changes only what it has to.
"""
import json, os, sys
from shapely.geometry import LineString, Polygon, box
from shapely.affinity import rotate, translate
from shapely.ops import unary_union

HERE = os.path.dirname(os.path.abspath(__file__))
W, D, FRONT, BACK = 48, 30, 15, 9                       # the building, the asphalt in front of it, and the lane to the roller door behind it
x, z, turn = map(float, sys.argv[1:4])
L = json.load(open(f"{HERE}/layout.json"))
at = lambda x0, z0, x1, z1: translate(rotate(box(x0, z0, x1, z1), -turn, origin=(0, 0)), x, z)
house = lambda b: rotate(box(b["x"] - b["w"] / 2, b["z"] - b["d"] / 2, b["x"] + b["w"] / 2, b["z"] + b["d"] / 2), -b["turn"], origin=(b["x"], b["z"]))
hall, lot = at(-W / 2, -D / 2, W / 2, D / 2), at(-W / 2 - 1, -D / 2 - BACK, W / 2 + 6, D / 2 + FRONT)
road = unary_union([LineString(r["line"]).buffer(r["width"] / 2, cap_style="flat") for r in L["roads"].values()])
canal = LineString(L["canal"]["line"]).buffer(L["canal"]["width"] / 2 + 2.2)
if hall.buffer(2).intersects(road.buffer(L["sidewalk"]).union(canal)):
    sys.exit("the building would stand on a street or in the canal")
gone = [b for b in L["buildings"] if house(b).intersects(lot.buffer(.5))]
for b in gone:
    print("goes:", b["name"], "floors", b["floors"], "- a shop you can loot" if b["enter"] else "- closed", (round(b["x"]), round(b["z"])))
for n, v in L["lots"].items():
    over = Polygon(v["shape"]).buffer(0).intersection(lot).area
    if over > 1:
        print("overlaps:", n, round(over), "m2")
if "--write" in sys.argv:
    dice = json.load(open(sys.argv[5]))
    names = [b["name"] for b in L["buildings"]] + ["outside"]
    out = {b["name"] for b in gone}
    L["dice"] = {n: dice[n] for i, n in enumerate(names) if n not in out and (i == 0 or names[i - 1] in out or n == "outside")}
    L["buildings"] = [b for b in L["buildings"] if b not in gone]
    L["buildings"].append(dict(name="dealership", x=x, z=z, turn=turn, w=W, d=D, enter=1, floors=1, look="showroom"))
    ground = lot.difference(road.buffer(.1)).difference(canal)
    ground = max(ground.geoms, key=lambda g: g.area) if hasattr(ground, "geoms") else ground
    L["lots"]["dealership lot"] = dict(kind="asphalt", shape=[[round(a, 2), round(b, 2)] for a, b in list(ground.exterior.coords)[:-1]])
    json.dump(L, open(f"{HERE}/layout.json", "w"), indent=0)
