extends RefCounted
## The outside of the city's buildings. A building is a box with four sides; every side is rows of openings (windows,
## doors, shopfronts) with walls around them. Floors you can enter get real holes, the others get panes that show a
## room (city_window.gdshader).

const THICK := 0.32                # how thick walls are that you can walk through
const DEEP := 0.17                 # how far panes sit back in the wall
const FRAME := 0.07                # how wide the frame around an open door is

# wall and trim materials, floor heights, windows (w = width, h = height, sill = height above the floor), bay = one per this many meters
const LOOKS := {
	"brick": {"wall": "brick", "trim": "limestone", "fh": 3.4, "gh": 4.1, "bay": 2.9, "w": 1.15, "h": 1.9, "sill": 0.8, "cornice": "metal",
		"tints": [Color(1, 1, 1), Color(0.86, 0.80, 0.78), Color(1.0, 0.90, 0.80), Color(0.78, 0.76, 0.78), Color(1.05, 0.86, 0.78)]},
	"palebrick": {"wall": "palebrick", "trim": "limestone", "fh": 3.3, "gh": 4.0, "bay": 3.1, "w": 1.25, "h": 1.8, "sill": 0.85, "cornice": "stone",
		"tints": [Color(1, 0.96, 0.88), Color(0.92, 0.84, 0.70), Color(0.82, 0.80, 0.76), Color(0.90, 0.74, 0.62)]},
	"limestone": {"wall": "limestone", "trim": "limestone", "fh": 3.7, "gh": 4.8, "bay": 3.3, "w": 1.35, "h": 2.25, "sill": 0.7, "cornice": "big",
		"tints": [Color(1, 0.98, 0.93), Color(0.9, 0.87, 0.80), Color(0.84, 0.84, 0.84)]},
	"civic": {"wall": "limestone", "trim": "limestone", "fh": 4.0, "gh": 4.4, "bay": 4.0, "w": 1.6, "h": 2.3, "sill": 0.9, "cornice": "big",
		"tints": [Color(0.98, 0.96, 0.92)]},
	"slab": {"wall": "slab", "trim": "slab", "fh": 3.5, "gh": 4.0, "bay": 3.0, "w": 2.3, "h": 1.7, "sill": 0.9, "cornice": "flat",
		"tints": [Color(1, 1, 1), Color(0.88, 0.86, 0.82), Color(1.05, 1.02, 0.95)]},
	"glass": {"wall": "steel", "trim": "steel", "fh": 3.7, "gh": 4.8, "bay": 1.6, "w": 1.5, "h": 2.75, "sill": 0.45, "cornice": "flat",
		"tints": [Color(0.20, 0.21, 0.23), Color(0.28, 0.27, 0.25)]},
	"loft": {"wall": "brick", "trim": "slab", "fh": 4.2, "gh": 5.2, "bay": 4.2, "w": 2.7, "h": 2.6, "sill": 1.0, "cornice": "flat",
		"tints": [Color(0.86, 0.80, 0.78), Color(0.72, 0.70, 0.70), Color(1.0, 0.92, 0.84)]},
	"shed": {"wall": "rolled", "trim": "slab", "fh": 4.0, "gh": 6.4, "bay": 6.0, "w": 2.4, "h": 1.1, "sill": 4.4, "cornice": "flat",
		"tints": [Color(0.86, 0.88, 0.88), Color(0.78, 0.84, 0.9)]},
	"showroom": {"wall": "lacquer", "trim": "steel", "fh": 4.0, "gh": 6.6, "bay": 6.0, "w": 2.4, "h": 1.1, "sill": 4.4, "cornice": "flat",
		"tints": [Color(0.84, 0.85, 0.85)]},
}
const BAR := "JIMMY GEEZ"          # every bar has this name, and its sign is always lit
const SHOPS := ["CORNER DELI", "LAUNDROMAT", "RIVERSIDE BOOKS", "HAIR & NAILS", "MILL ST. HARDWARE", "NOODLE HOUSE", "SHOE REPAIR", "PIZZERIA", "LIQUOR",
	"DRY CLEANERS", "TAILOR", "BAKERY", "PHONES & REPAIR", "FLOWERS", "THRIFT STORE", "BARBER", "OPTICIAN", "TAX & NOTARY", "PET SUPPLIES", "BICYCLES",
	"KEBAB GRILL", "RECORDS", "PAINT & TILE", "TATTOO", BAR, "CAMERA SHOP", "BUTCHER", "FURNITURE", "TRAVEL AGENCY", "GYM"]
const PAINTS := [Color(0.10, 0.20, 0.17), Color(0.22, 0.07, 0.07), Color(0.09, 0.12, 0.20), Color(0.10, 0.10, 0.10), Color(0.38, 0.33, 0.24), Color(0.15, 0.22, 0.26), Color(0.32, 0.17, 0.07)]

var kit: RefCounted
var over: RefCounted               # look_over.gd, if somebody wants to know where the walls are
var rng: RandomNumberGenerator
var plan: Array                    # every building in layout.json
var shop_number := 0


func setup(k: RefCounted, buildings: Array) -> void:
	kit = k
	rng = kit.rng
	plan = buildings


# ---------------------------------------------------------------- measuring
func height_of(b: Dictionary) -> float:
	if b["look"] == "deck":
		return 3.2 * b["floors"]
	if b["look"] == "frame":
		return 3.6 * b["floors"]
	var l: Dictionary = LOOKS[b["look"]]
	return l["gh"] + l["fh"] * (b["floors"] - 1)


func floor_at(b: Dictionary, f: int) -> float:
	var l: Dictionary = LOOKS[b["look"]]
	return 0.0 if f == 0 else l["gh"] + l["fh"] * (f - 1)


## The way a side faces: x runs along the wall as you look at it from outside, z out of the wall.
func side(b: Dictionary, s: int) -> Transform3D:
	var w: float = b["w"]
	var d: float = b["d"]
	match s:
		0: return Transform3D(Basis(), Vector3(-w / 2, 0, d / 2))
		1: return Transform3D(Basis(Vector3.UP, PI / 2), Vector3(w / 2, 0, d / 2))
		2: return Transform3D(Basis(Vector3.UP, PI), Vector3(w / 2, 0, -d / 2))
	return Transform3D(Basis(Vector3.UP, -PI / 2), Vector3(-w / 2, 0, -d / 2))


func side_length(b: Dictionary, s: int) -> float:
	return b["w"] if s % 2 == 0 else b["d"]


func frame_of(b: Dictionary) -> Transform3D:
	return Transform3D(Basis(Vector3.UP, deg_to_rad(b["turn"])), Vector3(b["x"], 0.15, b["z"]))


## How high the neighbors stand right against this bit of wall.
func covered(b: Dictionary, s: int, x: float) -> float:
	var p: Vector3 = frame_of(b) * (side(b, s) * Vector3(x, 0, 1.3))
	for o: Dictionary in plan:
		if is_same(o, b) or absf(o["x"] - p.x) > 45 or absf(o["z"] - p.z) > 45:
			continue
		var q := frame_of(o).affine_inverse() * p
		if absf(q.x) < o["w"] / 2 and absf(q.z) < o["d"] / 2:
			return height_of(o)
	return 0.0


# ---------------------------------------------------------------- a wall with holes in it
## holes = [[x0, x1, y0, y1], ...] that don't overlap sideways. real: you can bump into it and it has an inside.
func pierced(m: String, t: Transform3D, x0: float, x1: float, y0: float, y1: float, holes: Array, col: Color, real := false, deep := DEEP) -> void:
	var c := col.srgb_to_linear()
	var face := func(a: float, b: float, lo: float, hi: float) -> void:
		if b - a < 0.002 or hi - lo < 0.002:
			return
		kit.quad(m, t * Vector3(a, lo, 0), t * Vector3(b, lo, 0), t * Vector3(b, hi, 0), t * Vector3(a, hi, 0), c)
		if real:
			kit.solid(t, Vector3(a, lo, -THICK), Vector3(b, hi, 0))
	holes.sort_custom(func(a, b): return a[0] < b[0])
	var x := x0
	for h: Array in holes:
		face.call(x, h[0], y0, y1)
		face.call(h[0], h[1], y0, h[2])
		face.call(h[0], h[1], h[3], y1)
		var z := -THICK if real else -deep
		var k := (col * 0.86).srgb_to_linear()
		var p := func(a: float, b: float, d: float) -> Vector3: return t * Vector3(a, b, d)
		kit.quad(m, p.call(h[0], h[2], 0), p.call(h[0], h[2], z), p.call(h[0], h[3], z), p.call(h[0], h[3], 0), k)
		kit.quad(m, p.call(h[1], h[2], z), p.call(h[1], h[2], 0), p.call(h[1], h[3], 0), p.call(h[1], h[3], z), k)
		kit.quad(m, p.call(h[0], h[3], z), p.call(h[1], h[3], z), p.call(h[1], h[3], 0), p.call(h[0], h[3], 0), k)
		if h[2] > y0 + 0.01:
			kit.quad(m, p.call(h[0], h[2], 0), p.call(h[1], h[2], 0), p.call(h[1], h[2], z), p.call(h[0], h[2], z), k)
		elif real:                       # the threshold: the floor of the room and the sidewalk both stop at the wall
			# it goes a little way under the floor inside, never in the same plane: those flicker
			kit.quad("slab", p.call(h[0], h[2] + 0.012, 0.03), p.call(h[1], h[2] + 0.012, 0.03), p.call(h[1], h[2] + 0.012, z), p.call(h[0], h[2] + 0.012, z), Color(0.42, 0.41, 0.39))
			kit.quad("slab", p.call(h[0], h[2] + 0.012, z), p.call(h[1], h[2] + 0.012, z), p.call(h[1], h[2] + 0.004, z - 0.02), p.call(h[0], h[2] + 0.004, z - 0.02), Color(0.42, 0.41, 0.39))
		x = h[1]
	face.call(x, x1, y0, y1)


func pane(t: Transform3D, x0: float, x1: float, y0: float, y1: float, light: float, shop := false, z := -DEEP) -> void:
	kit.quad("window", t * Vector3(x0, y0, z), t * Vector3(x1, y0, z), t * Vector3(x1, y1, z), t * Vector3(x0, y1, z),
		Color(rng.randf(), rng.randf(), light, 1.0 if shop else 0.0), Vector2(x1 - x0, y1 - y0), Vector2(x1 - x0, y1 - y0))


# ---------------------------------------------------------------- window frames, made once per size
func frame_model(look: String, w: float, h: float) -> String:
	var name := "frame_%s_%d_%d" % [look, roundi(w * 100), roundi(h * 100)]
	kit.model(name, func() -> void:
		var t := Transform3D()
		var bar := func(x0: float, x1: float, y0: float, y1: float, z0: float, z1: float) -> void:
			kit.box("steel", t, Vector3(x0, y0, z0), Vector3(x1, y1, z1), Color.WHITE, "b")
		var e := 0.055
		bar.call(-w / 2, -w / 2 + e, 0, h, 0, 0.06)
		bar.call(w / 2 - e, w / 2, 0, h, 0, 0.06)
		bar.call(-w / 2 + e, w / 2 - e, 0, e, 0, 0.06)
		bar.call(-w / 2 + e, w / 2 - e, h - e, h, 0, 0.06)
		match look:
			"loft":
				var nx := maxi(2, roundi(w / 0.55))
				var ny := maxi(2, roundi(h / 0.55))
				for i in range(1, nx):
					bar.call(-w / 2 + w * i / nx - 0.014, -w / 2 + w * i / nx + 0.014, e, h - e, 0, 0.035)
				for i in range(1, ny):
					bar.call(-w / 2 + e, w / 2 - e, h * i / ny - 0.014, h * i / ny + 0.014, 0, 0.035)
			"slab", "shed", "glass":
				if w > 1.8:
					bar.call(-0.03, 0.03, e, h - e, 0, 0.05)
			_:
				# two sashes, the lower one behind the upper one
				bar.call(-w / 2 + e, w / 2 - e, h * 0.5 - 0.03, h * 0.5 + 0.03, 0, 0.05)
				bar.call(-w / 2 + e, -w / 2 + e + 0.04, h * 0.5, h - e, 0, 0.045)
				bar.call(w / 2 - e - 0.04, w / 2 - e, h * 0.5, h - e, 0, 0.045)
				if w > 1.3:
					bar.call(-0.015, 0.015, h * 0.5, h - e, 0, 0.035)
		return)
	return name


func shards(w: float, h: float) -> String:
	var kind := rng.randi() % 3
	var name := "shards_%d_%d_%d" % [roundi(w * 100), roundi(h * 100), kind]
	kit.model(name, func() -> void:
		var r := RandomNumberGenerator.new()
		r.seed = kind * 71 + int(w * 100)
		var x := -w / 2
		while x < w / 2 - 0.02:
			var n := minf(x + r.randf_range(0.08, 0.3), w / 2)
			kit.tri("glass", Vector3(x, 0.05, 0.02), Vector3(n, 0.05, 0.02), Vector3(r.randf_range(x, n), 0.05 + r.randf_range(0.05, 0.32), 0.02))
			if r.randf() < 0.5:
				kit.tri("glass", Vector3(n, h - 0.05, 0.02), Vector3(x, h - 0.05, 0.02), Vector3(r.randf_range(x, n), h - 0.05 - r.randf_range(0.05, 0.4), 0.02))
			x = n
		for sx: float in [-1.0, 1.0]:
			var y := 0.05
			while y < h - 0.3:
				var n := y + r.randf_range(0.15, 0.4)
				var p := [Vector3(sx * (w / 2 - 0.05), y, 0.02), Vector3(sx * (w / 2 - 0.05), minf(n, h - 0.05), 0.02), Vector3(sx * (w / 2 - 0.05 - r.randf_range(0.03, 0.2)), (y + n) / 2, 0.02)]
				kit.tri("glass", p[0], p[1], p[2])
				y = n
		return)
	return name


## Plywood or planks nailed over a hole.
func boards(t: Transform3D, x0: float, x1: float, y0: float, y1: float, solid := true) -> void:
	var y := y0 - 0.05
	var z := -0.06
	while y < y1:
		z = -0.066 if z == -0.06 else -0.06             # they're a little crooked: where two overlap, one lies on the other
		var h := rng.randf_range(0.16, 0.24)
		var tilt := Transform3D(Basis(Vector3.BACK, rng.randf_range(-0.03, 0.03)), Vector3((x0 + x1) / 2, y + h / 2, z))
		var g := rng.randf_range(0.6, 1.0)
		if rng.randf() < 0.88:
			kit.box("oldwood", t * tilt, Vector3((x0 - x1) / 2 + 0.01, -h / 2, 0), Vector3((x1 - x0) / 2 - 0.01, h / 2, 0.025), Color(g, g * 0.95, g * 0.9))
		y += h + rng.randf_range(0.01, 0.06)
	if solid:
		kit.solid(t, Vector3(x0, y0, -0.1), Vector3(x1, y1, 0))


# ---------------------------------------------------------------- the pieces of a ground floor
## A shopfront between x0 and x1: posts, a low panel, glass, a sign board. walk_in: the door and some panes are gone.
func shopfront(b: Dictionary, t: Transform3D, x0: float, x1: float, top: float, walk_in: bool, light: float, name: String, paint: Color) -> void:
	var g: String = b["name"]
	kit.group(g + "_front", 95.0)
	var wide := x1 - x0
	var panes := maxi(2, roundi(wide / 1.75))
	var door := panes / 2 if panes > 2 else rng.randi() % 2
	var each := wide / panes
	var z := -DEEP
	for i in panes + 1:
		var x := x0 + each * i
		var h := 0.05 if i in [0, panes] else 0.032
		kit.box("steel", t, Vector3(maxf(x - h, x0), 0, z - 0.03), Vector3(minf(x + h, x1), top, z + 0.05), paint, "d")
	kit.box("steel", t, Vector3(x0, top - 0.09, z - 0.03), Vector3(x1, top, z + 0.05), paint)
	kit.box("steel", t, Vector3(x0, 2.32, z - 0.03), Vector3(x1, 2.40, z + 0.05), paint)
	for i in panes:
		var a := x0 + each * i + 0.03
		var c := a + each - 0.06
		if i == door:
			if walk_in and over:
				over.doors.append([t, a, c, 0.0, -THICK - 1.0, 0.0])
			if not walk_in:
				kit.box("steel", t, Vector3(a, 0.0, z - 0.02), Vector3(a + 0.09, 2.32, z + 0.03), paint)
				kit.box("steel", t, Vector3(c - 0.09, 0.0, z - 0.02), Vector3(c, 2.32, z + 0.03), paint)
				kit.box("steel", t, Vector3(a, 0.0, z - 0.02), Vector3(c, 0.25, z + 0.03), paint)
				kit.rod("steel", t, Vector3(a + 0.14, 0.85, z + 0.08), Vector3(a + 0.14, 1.35, z + 0.08), 0.015, -1, Color(0.7, 0.68, 0.6), 6)
			else:
				# the door stands open into the shop
				var hinge: Transform3D = t * Transform3D(Basis(Vector3.UP, deg_to_rad(rng.randf_range(78, 100))), Vector3(a, 0, -THICK - 0.03))
				for q in [[0.0, 0.09, 0.0, 2.28], [each - 0.17, each - 0.08, 0.0, 2.28], [0.0, each - 0.08, 0.0, 0.25], [0.0, each - 0.08, 2.18, 2.28]]:
					kit.box("steel", hinge, Vector3(q[0], q[2], -0.02), Vector3(q[1], q[3], 0.02), paint)
		else:
			kit.box("steel", t, Vector3(a, 0.0, z - 0.02), Vector3(c, 0.42, z + 0.03), paint)
			if walk_in:
				kit.solid(t, Vector3(a - 0.03, 0, z - 0.04), Vector3(c + 0.03, 0.42, z + 0.04), false)
				if rng.randf() < 0.45:
					boards(t, a, c, 0.45, 2.3)
				else:
					kit.put(shards(snappedf(each - 0.06, 0.05), 1.88), t * Transform3D(Basis(), Vector3((a + c) / 2, 0.42, z)))
	if walk_in:
		kit.quad("glass", t * Vector3(x0, 2.40, z), t * Vector3(x1, 2.40, z), t * Vector3(x1, top - 0.09, z), t * Vector3(x0, top - 0.09, z), Color.WHITE)
	else:
		kit.group(g)
		pane(t, x0, x1, 0.0, top, light, true, z - 0.01)
	# the sign board over it
	kit.group(g + "_front", 95.0)
	var sy := top + 0.10
	kit.soft("steel", t, Vector3(x0 - 0.12, sy, 0.0), Vector3(x1 + 0.12, sy + 0.62, 0.11), paint, 0.02)
	kit.box("limestone", t, Vector3(x0 - 0.2, sy + 0.62, 0), Vector3(x1 + 0.2, sy + 0.72, 0.2), Color(0.8, 0.8, 0.78), "b")
	var glows := rng.randf() < 0.4 and light > 0.0
	var made := ("glow_warm" if rng.randf() < 0.6 else "glow_white") if glows else "steel"
	if name == BAR:                                      # after the dice, so every other shop stays as it was
		made = "glow_warm"
	kit.words(made, t * Transform3D(Basis(), Vector3((x0 + x1) / 2, sy + 0.31, 0.12)), name, 0.36, 0.02,
		Color(0.92, 0.88, 0.76), "Oswald-Bold", wide - 0.5)
	if rng.randf() < 0.4:
		var aw: Color = [Color(0.35, 0.09, 0.08), Color(0.08, 0.20, 0.13), Color(0.12, 0.14, 0.24), Color(0.36, 0.30, 0.20)][rng.randi() % 4]
		var n := maxi(1, roundi(wide / 0.5))
		for i in n:
			var a := x0 + wide * i / n
			var c := x0 + wide * (i + 1) / n
			var k: Color = (aw if i % 2 == 0 else Color(0.62, 0.59, 0.52)).srgb_to_linear()
			kit.quad("carpet", t * Vector3(a, 2.55, 1.25), t * Vector3(c, 2.55, 1.25), t * Vector3(c, 3.1, 0.12), t * Vector3(a, 3.1, 0.12), k)
			kit.quad("carpet", t * Vector3(c, 2.54, 1.25), t * Vector3(a, 2.54, 1.25), t * Vector3(a, 3.09, 0.12), t * Vector3(c, 3.09, 0.12), k * 0.6)
			kit.quad("carpet", t * Vector3(a, 2.33, 1.25), t * Vector3(c, 2.33, 1.25), t * Vector3(c, 2.55, 1.25), t * Vector3(a, 2.55, 1.25), k)
			kit.quad("carpet", t * Vector3(c, 2.33, 1.245), t * Vector3(a, 2.33, 1.245), t * Vector3(a, 2.55, 1.245), t * Vector3(c, 2.55, 1.245), k * 0.6)


## The glass front of a showroom, from the ground up. way_in: with sliding doors in the middle, open, under a canopy.
func glass_wall(b: Dictionary, t: Transform3D, x0: float, x1: float, top: float, way_in: bool) -> void:
	var c := Color(0.09, 0.095, 0.10)
	var z := -DEEP
	kit.group(b["name"] + "_front", 160.0)
	var n := maxi(1, roundi((x1 - x0) / 2.1))
	var bars := range(n + 1).map(func(i: int) -> float: return lerpf(x0 + 0.03, x1 - 0.03, float(i) / n))
	var rail := 2.75                       # a bar across at the height of the doors
	var m := (x0 + x1) / 2
	var half := 1.5
	if way_in:
		bars = [x0 + 0.03, m - half - 0.03, m + half + 0.03, x1 - 0.03]
	for x: float in bars:
		kit.box("steel", t, Vector3(x - 0.03, 0, z - 0.08), Vector3(x + 0.03, top, z + 0.06), c, "du")
	for q in [[0.0, 0.1], [rail, rail + 0.06], [top - 0.08, top]]:
		if q[0] == 0.0 and way_in:
			for e in [[x0, m - half], [m + half, x1]]:
				kit.box("steel", t, Vector3(e[0], q[0], z - 0.05), Vector3(e[1], q[1], z + 0.05), c, "d")
		else:
			kit.box("steel", t, Vector3(x0, q[0], z - 0.05), Vector3(x1, q[1], z + 0.05), c)
	var glass := func(a: float, e: float, lo: float, hi: float, deep := 0.0) -> void:
		kit.quad("glass", t * Vector3(a, lo, z - deep), t * Vector3(e, lo, z - deep), t * Vector3(e, hi, z - deep), t * Vector3(a, hi, z - deep), Color.WHITE)
	if not way_in:
		glass.call(x0, x1, 0.1, top - 0.08)
		kit.solid(t, Vector3(x0, 0, z - 0.05), Vector3(x1, top, z + 0.05), false)
		return
	glass.call(x0, x1, rail + 0.06, top - 0.08)
	kit.solid(t, Vector3(x0, rail, z - 0.05), Vector3(x1, top, z + 0.05), false)
	for e in [[x0, m - half], [m + half, x1]]:
		glass.call(e[0], e[1], 0.1, rail)
		kit.solid(t, Vector3(e[0], 0, z - 0.12), Vector3(e[1], rail, z + 0.05), false)
		for x: float in [e[0], e[1] - 0.05]:                          # the door itself, slid behind it
			kit.box("steel", t, Vector3(x, 0.02, z - 0.13), Vector3(x + 0.05, rail - 0.12, z - 0.09), c * 1.6)
		glass.call(e[0], e[1], 0.02, rail - 0.12, 0.11)
	kit.soft("steel", t, Vector3(x0, rail - 0.12, z - 0.2), Vector3(x1, rail + 0.08, z - 0.05), c * 1.4, 0.01)      # the motor
	if over:
		over.doors.append([t, m - half, m + half, 0.0, -THICK - 1.0, 0.0])
	# the canopy, lit from below
	kit.soft("lacquer", t, Vector3(x0 - 0.5, rail + 0.35, -0.1), Vector3(x1 + 0.5, rail + 0.65, 2.2), Color(0.075, 0.08, 0.088), 0.02)
	kit.box("neon_red", t, Vector3(x0 - 0.505, rail + 0.37, 0.0), Vector3(x1 + 0.505, rail + 0.40, 2.205), Color.WHITE, "udb")
	kit.solid(t, Vector3(x0 - 0.5, rail + 0.35, 0.0), Vector3(x1 + 0.5, rail + 0.65, 2.2), false)
	for i in 4:
		var x := lerpf(x0 + 0.3, x1 - 0.3, i / 3.0)
		kit.rod("glow_white", t, Vector3(x, rail + 0.345, 1.2), Vector3(x, rail + 0.35, 1.2), 0.07, -1, Color.WHITE, 14)


## A roller door. up = how far it's open (0 to 1).
func roller(t: Transform3D, x0: float, x1: float, y0: float, y1: float, up := 0.0, col := Color(0.62, 0.64, 0.64), solid := false) -> void:
	var z := -DEEP
	var lo := lerpf(y0, y1 - 0.25, up)
	kit.box("rolled_up", t, Vector3(x0, lo + 0.05, z - 0.05), Vector3(x1, y1, z), col, "dlr")      # its lower edge is inside the bar, its ends in the wall
	kit.box("steel", t, Vector3(x0, lo, z - 0.06), Vector3(x1, lo + 0.09, z + 0.02), Color(0.3, 0.3, 0.3))
	for x: float in [x0, x1 - 0.08]:
		kit.box("steel", t, Vector3(x, y0, z - 0.07), Vector3(x + 0.08, y1, z + 0.04), Color(0.25, 0.25, 0.26))
	if solid:
		kit.solid(t, Vector3(x0, lo, z - 0.06), Vector3(x1, y1, z))


func shut_door(t: Transform3D, x0: float, x1: float, y1: float, col: Color, real := false) -> void:
	var z := -DEEP
	kit.box("steel", t, Vector3(x0, 0, z - 0.05), Vector3(x1, y1, z), Color(0.16, 0.16, 0.16))
	kit.soft("steel", t, Vector3(x0 + 0.06, 0.01, z), Vector3(x1 - 0.06, minf(2.15, y1 - 0.06), z + 0.03), col, 0.008)
	for q in [[0.28, 0.95], [1.1, 1.95]]:
		kit.box("steel", t, Vector3(x0 + 0.2, q[0], z + 0.03), Vector3(x1 - 0.2, q[1], z + 0.038), col * 0.88, "b")
	kit.rod("steel", t, Vector3(x1 - 0.14, 1.02, z + 0.03), Vector3(x1 - 0.14, 1.02, z + 0.09), 0.028, -1, Color(0.75, 0.66, 0.42), 8)
	if y1 > 2.4:
		pane(t, x0 + 0.06, x1 - 0.06, 2.2, y1 - 0.05, 0.6, false, z + 0.005)
	if real:
		kit.solid(t, Vector3(x0, 0, z - 0.1), Vector3(x1, y1, z + 0.02))


## Door leaf left standing open, for doorways you can walk through.
func open_leaf(t: Transform3D, x0: float, x1: float, y1: float, col: Color, m := "steel") -> void:
	var hinge: Transform3D = t * Transform3D(Basis(Vector3.UP, deg_to_rad(rng.randf_range(80, 104))), Vector3(x0 + 0.02, 0, -THICK))
	# it starts a little inside the opening, or a line of light shows between the door and the wall
	kit.soft(m, hinge, Vector3(-0.03, 0.01, -0.022), Vector3(minf(x1 - x0 - 0.05, 1.0), y1 - 0.03, 0.022), col, 0.006)
	for z: float in [-0.022, 0.022]:
		kit.rod("steel", hinge, Vector3(minf(x1 - x0 - 0.05, 1.0) - 0.1, 1.02, z), Vector3(minf(x1 - x0 - 0.05, 1.0) - 0.1, 1.02, z * 4.0), 0.026, -1, Color(0.7, 0.68, 0.62), 8)


## A steel fire door that's locked for good, seen from both sides. Its hinges and its lock can't be reached from the street.
func locked_leaf(t: Transform3D, x0: float, x1: float, y1: float, col: Color) -> void:
	var a := x0 + 0.014
	var e := x1 - 0.014
	var z := -DEEP
	var bare := Color(0.60, 0.61, 0.62)
	kit.soft("steel", t, Vector3(a, 0.02, z - 0.03), Vector3(e, y1 - 0.016, z + 0.03), col * 1.1, 0.006)
	for s: float in [-1.0, 1.0]:
		var f := z + s * 0.03
		var sheet := func(x: float, y: float, xx: float, yy: float, out: float, c: Color) -> void:
			kit.soft("steel", t, Vector3(x, y, minf(f, f + s * out)), Vector3(xx, yy, maxf(f, f + s * out)), c, 0.002)
		sheet.call(a + 0.06, 0.06, e - 0.06, 0.34, 0.003, bare)                  # the plate for boots and trolleys
		sheet.call(a + 0.10, 0.46, e - 0.10, y1 - 0.14, 0.004, col * 0.95)
		sheet.call(e - 0.20, 0.92, e - 0.07, 1.22, 0.008, bare)                  # a plate over the lock
		kit.rod("steel", t, Vector3(e - 0.135, 1.13, f + s * 0.008), Vector3(e - 0.135, 1.13, f + s * 0.020), 0.026, 0.022, Color(0.7, 0.68, 0.62), 16)
		if s < 0:                                                                # a bar to push on the inside
			kit.rod("steel", t, Vector3(a + 0.12, 1.02, f - 0.06), Vector3(e - 0.10, 1.02, f - 0.06), 0.018, -1, bare, 10)
			for x: float in [a + 0.14, e - 0.13]:
				kit.rod("steel", t, Vector3(x, 1.02, f), Vector3(x, 1.02, f - 0.06), 0.014, -1, bare, 8)
		else:
			for y: float in [0.35, y1 - 0.35]:
				kit.rod("steel", t, Vector3(a + 0.012, y - 0.07, f + 0.008), Vector3(a + 0.012, y + 0.07, f + 0.008), 0.013, -1, bare, 10)
	kit.solid(t, Vector3(x0, 0, z - 0.04), Vector3(x1, y1, z + 0.04))
	rng.randf_range(80, 104)        # an open door throws the dice for how far: everything after this one stays the way it was


## A front for a building you can't enter: closed shops, a house door, or garage doors.
func plain_front(b: Dictionary) -> Dictionary:
	var w: float = b["w"]
	if b["look"] == "loft" or b["look"] == "shed":
		var out := []
		var n := maxi(1, int(w / 5.5))
		for i in n:
			out.append(["r", -w / 2 + w * (i + 0.5) / n, 3.4])
		if w / n > 5.6:
			out.append(["P", -w / 2 + w / n - 0.05, 1.1])
		return {0: out}
	if b["look"] == "glass":
		return {}
	if b["floors"] < 2 or rng.randf() < 0.42:
		return {}
	# door beside one or two shops
	var left := rng.randf() < 0.5
	var free := w - 2.6
	var at := -w / 2 + (2.2 if left else 0.4)
	var out := [["P", (-w / 2 + 1.25) if left else (w / 2 - 1.25), 1.25, 2.75]]
	var n := 2 if free > 11 else 1
	for i in n:
		out.append(["C" if rng.randf() < 0.62 else "r", at + free * (i + 0.5) / n, free / n - 0.7])
	return {0: out}


# ---------------------------------------------------------------- a whole building
## front: optional list for the ground floor per side, [[code, middle, width], ...] with codes
##   E sliding doors that stand open, in a high wall of glass, G a high wall of glass
##   D open door, P shut door, B a pair of doors that the game puts in itself (the bank's), L a steel door that's always locked, S walk-in shopfront, C closed shopfront, R open roller door, r shut roller door, W window, w window you can get through
func build(b: Dictionary, ground := {}, name := "", closed_floors_lit := 0.3) -> void:
	var l: Dictionary = LOOKS[b["look"]]
	var g: String = b["name"]
	var tint: Color = l["tints"][rng.randi() % l["tints"].size()]
	b["tint"] = tint
	var paint: Color = PAINTS[rng.randi() % PAINTS.size()]
	var fcol: Color = [Color(0.72, 0.70, 0.64), Color(0.16, 0.17, 0.17), Color(0.36, 0.30, 0.24), Color(0.14, 0.20, 0.18)][rng.randi() % 4]
	if b["look"] in ["loft", "glass", "shed", "slab"]:
		fcol = Color(0.15, 0.155, 0.16)
	var enter: int = b["enter"]
	var high := height_of(b)
	var top := high
	kit.group(g)
	for s in 4:
		var t := side(b, s)
		var long := side_length(b, s)
		var bays := maxi(1, roundi((long - 0.8) / l["bay"]))
		var step: float = (long - 0.8) / bays
		var doorways := []                     # [from, to, how high] of every opening that starts at the ground
		for f: int in b["floors"]:
			var y := floor_at(b, f)
			var h: float = l["gh"] if f == 0 else l["fh"]
			var real := f < enter
			var holes := []
			var after := []                    # what fills the holes
			if f == 0 and ground.has(s):
				for q: Array in ground[s]:
					var x0: float = long / 2 + q[1] - q[2] / 2
					var x1: float = x0 + q[2]
					var y1 := 2.35
					var y0 := 0.0
					match q[0]:
						"S", "C": y1 = 3.0
						"R", "r": y1 = 3.3
						"W", "w":
							y0 = l["sill"] if l["sill"] < 2.0 else 1.0
							y1 = y0 + minf(l["h"], 1.9)
					if q.size() > 3:
						y1 = q[3]
					holes.append([x0, x1, y0, y1])
					after.append([q[0], x0, x1, y0, y1])
			elif f == 0 and not ground.has(s) and enter > 0 and s != 0 and b["look"] != "civic" and not b.get("windows_down", false):
				pass                           # blank sides, so shops have walls for shelves
			else:
				for i in bays:
					var x := 0.4 + step * (i + 0.5)
					if covered(b, s, x) > y + 1.0:
						continue
					if f == 0 and s != 0 and rng.randf() < 0.35:
						continue
					var w: float = minf(l["w"], step - 0.08)       # narrow bays: windows never run into each other
					var y0: float = y + l["sill"] + (0.35 if f == 0 and l["sill"] < 2 else 0.0)
					var y1: float = y0 + l["h"]
					if f == 0 and s == 0 and i == bays / 2 and not real:
						holes.append([x - 0.65, x + 0.65, 0.0, 2.9])
						after.append(["P", x - 0.65, x + 0.65, 0.0, 2.9])
						continue
					holes.append([x - w / 2, x + w / 2, y0, y1])
					after.append(["w" if real else "W", x - w / 2, x + w / 2, y0, y1])
			if f == 0:
				doorways = holes.filter(func(q: Array) -> bool: return q[2] < 0.05).map(func(q: Array) -> Array: return [q[0], q[1], q[3]])
				for a: Array in after:
					for q: Array in doorways:
						if q[0] == a[1]:
							kit.door(t, q[0], q[1], q[2], THICK if real and a[0] in ["D", "B", "S", "R", "E"] else 0.0)
							if a[0] in ["D", "B", "L"]:    # the foot of the wall and the columns stop at the frame, not at the opening
								q[0] -= FRAME
								q[1] += FRAME
			kit.group(g)
			pierced(l["wall"], t, 0, long, y, y + h, holes, tint, real)
			for a: Array in after:
				_fill(b, l, t, a, real, fcol, paint, name, closed_floors_lit)
				if real and a[0] in ["W", "w"] and b.get("sealed", false):       # nobody gets in through a window here
					kit.solid(t, Vector3(a[1], a[3], -DEEP - 0.03), Vector3(a[2], a[4], -DEEP + 0.03), false)
			if real:
				_inside_face(b, t, long, y, h, holes)
		_dress(b, l, t, long, s, tint, doorways)
	_roof(b, l, high, tint)
	if enter < b["floors"]:
		var y := floor_at(b, enter)
		kit.solid(Transform3D(), Vector3(-b["w"] / 2, y, -b["d"] / 2), Vector3(b["w"] / 2, top, b["d"] / 2))
	else:
		kit.solid(Transform3D(), Vector3(-b["w"] / 2, top - 0.25, -b["d"] / 2), Vector3(b["w"] / 2, top, b["d"] / 2))
	if enter < b["floors"]:
		var y := floor_at(b, enter)
		kit.hides(AABB(Vector3(-b["w"] / 2 + 0.3, y, -b["d"] / 2 + 0.3), Vector3(b["w"] - 0.6, top - y, b["d"] - 0.6)))


func _fill(b: Dictionary, l: Dictionary, t: Transform3D, a: Array, real: bool, fcol: Color, paint: Color, name: String, lit: float) -> void:
	var g: String = b["name"]
	var x0: float = a[1]
	var x1: float = a[2]
	var y0: float = a[3]
	var y1: float = a[4]
	var mid := Vector3((x0 + x1) / 2, y0, -DEEP)
	match a[0]:
		"W", "w":
			var w := snappedf(x1 - x0, 0.01)
			var h := snappedf(y1 - y0, 0.01)
			if a[0] == "W":
				kit.group(g)
				pane(t, x0, x1, y0, y1, lit if y0 > 3.5 else lit * 0.6)
			elif y0 > 3.5 or rng.randf() < 0.55:
				kit.group(g + "_front", 95.0)
				var whole := rng.randf() < 0.35
				if not whole and b.get("sealed", false):
					shards(w, h)                # only throws the dice, so every other building stays the way it was
					whole = true
				if whole:
					kit.quad("glass", t * Vector3(x0, y0, -DEEP), t * Vector3(x1, y0, -DEEP), t * Vector3(x1, y1, -DEEP), t * Vector3(x0, y1, -DEEP), Color.WHITE)
					kit.solid(t, Vector3(x0, y0, -DEEP - 0.02), Vector3(x1, y1, -DEEP + 0.02), false)
				else:
					kit.put(shards(w, h), t * Transform3D(Basis(), mid))
			else:
				kit.group(g + "_front", 95.0)
				boards(t, x0, x1, y0, y1)
			kit.group(g + "_frames", 62.0, false)
			kit.put(frame_model(b["look"], w, h), t * Transform3D(Basis(), mid), fcol)
			if a[0] == "W" and y0 > 3.5 and b["look"] in ["brick", "palebrick"] and rng.randf() < 0.13:
				kit.group(g + "_front", 95.0)
				kit.put("window_ac", t * Transform3D(Basis(), mid))
			if b["look"] in ["glass", "shed"]:
				return
			kit.group(g + "_trim", 120.0, false)
			var c: Color = b["tint"] if b["look"] in ["limestone", "civic", "slab"] else Color(0.86, 0.85, 0.80)
			kit.box(l["trim"], t, Vector3(x0 - 0.08, y0 - 0.11, 0), Vector3(x1 + 0.08, y0, 0.075), c, "b")
			if b["look"] in ["brick", "palebrick", "loft"]:
				kit.box(l["trim"], t, Vector3(x0 - 0.12, y1, 0), Vector3(x1 + 0.12, y1 + 0.22, 0.025), c, "b")
			elif b["look"] in ["limestone", "civic"]:
				for x: float in [x0 - 0.17, x1]:
					kit.box(l["trim"], t, Vector3(x, y0, 0), Vector3(x + 0.17, y1, 0.05), c, "bd")
				kit.box(l["trim"], t, Vector3(x0 - 0.2, y1, 0), Vector3(x1 + 0.2, y1 + 0.24, 0.06), c, "b")
				kit.box(l["trim"], t, Vector3(x0 - 0.26, y1 + 0.24, 0), Vector3(x1 + 0.26, y1 + 0.32, 0.15), c, "b")
		"P":
			kit.group(g + "_front", 140.0)
			shut_door(t, x0, x1, y1, paint, real)
			kit.box(l["trim"], t, Vector3(x0 - 0.2, y1, 0), Vector3(x1 + 0.2, y1 + 0.18, 0.12), Color(0.8, 0.8, 0.77), "b")
			kit.box("sidewalk", t, Vector3(x0 - 0.2, 0, 0), Vector3(x1 + 0.2, 0.1, 0.45), Color(0.8, 0.8, 0.8), "bd")
		"D", "B", "L":
			if over and a[0] != "L":
				over.doors.append([t, x0, x1, 0.0, -THICK - 1.0, 0.0])
			kit.group(g + "_front", 95.0)
			match a[0]:
				"D": open_leaf(t, x0, x1, y1, paint)
				"L": locked_leaf(t, x0, x1, y1, paint)
				"B": rng.randf_range(80, 104)             # as many dice as for an open door, see locked_leaf
			# the frame stands out of the wall a little, or it lies in the same plane and flickers
			kit.box("steel", t, Vector3(x0 - 0.07, 0, -0.03), Vector3(x0 + 0.012, y1 + 0.07, 0.03), paint * 0.7, "d")
			kit.box("steel", t, Vector3(x1 - 0.012, 0, -0.03), Vector3(x1 + 0.07, y1 + 0.07, 0.03), paint * 0.7, "d")
			kit.box("steel", t, Vector3(x0 + 0.012, y1 - 0.012, -0.03), Vector3(x1 - 0.012, y1 + 0.07, 0.03), paint * 0.7)
		"S", "C":
			if name == "" or a[0] == "C":
				name = SHOPS[shop_number % SHOPS.size()]
				shop_number += 1
			shopfront(b, t, x0, x1, y1, a[0] == "S", 0.7, name, paint)
		"G", "E":
			glass_wall(b, t, x0, x1, y1, a[0] == "E")
		"R", "r":
			if a[0] == "R" and over:
				over.doors.append([t, x0, x1, 0.0, -THICK - 1.0, 0.0])
			kit.group(g + "_front", 160.0)
			roller(t, x0, x1, y0, y1, 0.86 if a[0] == "R" else 0.0, [Color(0.62, 0.64, 0.64), Color(0.45, 0.50, 0.52), Color(0.60, 0.56, 0.48)][rng.randi() % 3], real)


## The room side of a wall you can walk through.
func _inside_face(b: Dictionary, t: Transform3D, long: float, y: float, h: float, holes: Array) -> void:
	if b["look"] == "none":
		return
	var i: Dictionary = b["inside"]
	var before: int = kit.room
	kit.room = i["room"]
	kit.group(b["name"] + "_in", 120.0)
	var c: Color = i["wall"][1].srgb_to_linear()
	var m: String = i["wall"][0]
	var z := -THICK
	var top := y + h - 0.25
	var face := func(a: float, e: float, lo: float, hi: float) -> void:
		a = maxf(a, THICK)
		e = minf(e, long - THICK)
		hi = minf(hi, top)
		if e - a > 0.002 and hi - lo > 0.002:
			kit.quad(m, t * Vector3(e, lo, z), t * Vector3(a, lo, z), t * Vector3(a, hi, z), t * Vector3(e, hi, z), c)
			if over:
				over.walls.append([t, a, e, lo, hi, z])
	var x := 0.0
	for q: Array in holes:
		face.call(x, q[0], y, top)
		face.call(q[0], q[1], y, q[2])
		face.call(q[0], q[1], q[3], top)
		x = q[1]
	face.call(x, long, y, top)
	kit.room = before


## The strip of stone at the foot of a wall. It stops at every doorway, so the way in is level with the ground.
func _foot(m: String, t: Transform3D, x0: float, x1: float, high: float, out: float, col: Color, doorways: Array) -> void:
	var gaps := doorways.duplicate()
	gaps.sort_custom(func(a: Array, c: Array) -> bool: return a[0] < c[0])
	var x := x0
	for q: Array in gaps + [[x1, x1, 0.0]]:
		if minf(q[0], x1) - x > 0.01:
			kit.box(m, t, Vector3(x, 0, 0), Vector3(minf(q[0], x1), high, out), col, "bd")
		x = maxf(x, q[1])


## Bands, corners, columns, pipes, fire escapes.
func _dress(b: Dictionary, l: Dictionary, t: Transform3D, long: float, s: int, tint: Color, doorways: Array) -> void:
	var g: String = b["name"]
	var top := height_of(b)
	var gh: float = l["gh"]
	kit.group(g)
	match b["look"]:
		"limestone", "civic":
			kit.box("limestone", t, Vector3(-0.09, gh - 0.34, 0), Vector3(long, gh - 0.06, 0.09), tint, "b")
			kit.box("limestone", t, Vector3(-0.17, gh - 0.06, 0), Vector3(long, gh + 0.06, 0.17), tint, "b")
			_foot("limestone", t, -0.07, long, 0.55, 0.07, tint * 0.86, doorways)
			if b["floors"] > 4:
				var y := floor_at(b, b["floors"] - 1)
				kit.box("limestone", t, Vector3(-0.11, y - 0.12, 0), Vector3(long, y + 0.1, 0.11), tint, "b")
		"brick", "palebrick":
			if b["floors"] > 1:
				kit.box(l["trim"], t, Vector3(-0.05, gh - 0.2, 0), Vector3(long, gh, 0.05), Color(0.82, 0.81, 0.77), "b")
			_foot(l["trim"], t, -0.04, 0.0 if b["enter"] > 0 and s == 0 else long, 0.4, 0.04, Color(0.7, 0.69, 0.66), doorways)
		"slab":
			for f in range(1, b["floors"]):
				var y := floor_at(b, f)
				kit.box("slab", t, Vector3(-0.06, y - 0.14, 0), Vector3(long, y + 0.14, 0.06), tint * 0.9, "b")
			var n := maxi(1, roundi((long - 0.8) / l["bay"]))
			for i in n + 1:
				var x: float = 0.4 + (long - 0.8) * i / n
				kit.box("slab", t, Vector3(x - 0.13, gh, 0), Vector3(x + 0.13, top, 0.16), tint, "b")
		"loft":
			var n := maxi(1, roundi((long - 0.8) / l["bay"]))
			for i in n + 1:
				var x: float = clampf(0.4 + (long - 0.8) * i / n, 0.35, long - 0.35)
				var from := 0.0                         # a column over a doorway starts above it
				for q: Array in doorways:
					if x + 0.33 > q[0] and x - 0.33 < q[1]:
						from = maxf(from, q[2] + 0.12)      # not 0.1: there the sign board over a shop starts
				kit.box("brick", t, Vector3(x - 0.33, from, 0), Vector3(x + 0.33, top, 0.1), tint, "bd" if from == 0.0 else "b")
		"glass":
			for f in range(1, b["floors"]):
				var y := floor_at(b, f)
				kit.box("steel", t, Vector3(0, y - 0.10, 0), Vector3(long, y + 0.02, 0.08), tint * 0.8, "b")
			var n := maxi(1, roundi((long - 0.8) / l["bay"]))
			for i in n + 1:
				var x: float = 0.4 + (long - 0.8) * i / n
				kit.box("steel", t, Vector3(x - 0.03, gh, 0), Vector3(x + 0.03, top, 0.13), tint * 1.3, "b")
		"showroom":                                   # aluminium panels with open joints, a dark band above the glass
			for i in range(1, int(long / 2.4)):
				var x: float = long * i / int(long / 2.4)
				if not doorways.any(func(q: Array) -> bool: return x > q[0] - 0.1 and x < q[1] + 0.1):
					kit.box("steel", t, Vector3(x - 0.008, 0, 0), Vector3(x + 0.008, 5.2, 0.003), Color(0.12, 0.12, 0.12), "bdu")
			for y: float in [1.75, 3.5]:
				_foot("steel", t * Transform3D(Basis(), Vector3(0, y, 0)), 0.0, long, 0.016, 0.003, Color(0.12, 0.12, 0.12), doorways)
			kit.box("lacquer", t, Vector3(-0.12, 5.28, 0), Vector3(long, 7.32, 0.12), Color(0.075, 0.08, 0.088), "b")
			for i in range(1, int(long / 2.4)):
				var x: float = long * i / int(long / 2.4)
				kit.box("steel", t, Vector3(x - 0.008, 5.28, 0.12), Vector3(x + 0.008, 7.32, 0.1215), Color(0.02, 0.02, 0.02), "bdu")
			kit.box("lacquer", t, Vector3(-0.125, 5.22, 0), Vector3(long, 5.27, 0.125), Color(0.66, 0.05, 0.045), "b")
		"shed":
			_foot("slab", t, -0.05, 0.0 if b["enter"] > 0 and s == 0 else long, 0.9, 0.05, Color(0.8, 0.8, 0.78), doorways)
	# pipes and a fire escape
	var free := covered(b, s, long * 0.5) < 1.0 and covered(b, s, long * 0.9) < 1.0
	if free and not b["look"] in ["glass", "civic"] and s != 0:
		kit.group(g + "_front", 140.0)
		var x := long - 0.3
		kit.rod("steel", t, Vector3(x, 0.2, 0.09), Vector3(x, top, 0.09), 0.05, -1, Color(0.22, 0.22, 0.21), 8, false)
		if b["look"] in ["brick", "palebrick"] and b["floors"] in [3, 4, 5, 6, 7] and s == 2 and long > 9.0:
			_fire_escape(b, t, long * 0.5)


func _fire_escape(b: Dictionary, t: Transform3D, x: float) -> void:
	var l: Dictionary = LOOKS[b["look"]]
	var fh: float = l["fh"]
	var name := "escape_%d" % roundi(fh * 100)
	var iron := Color(0.10, 0.10, 0.10)
	kit.model(name, func() -> void:
		var q := Transform3D()
		var deep := 1.15
		for i in 12:                        # a floor of slats
			kit.box("steel", q, Vector3(-2.2, -0.03, 0.05 + i * 0.095), Vector3(2.2, 0.0, 0.10 + i * 0.095), Color.WHITE)
		for y: float in [0.5, 1.0]:
			kit.rod("steel", q, Vector3(-2.2, y, deep), Vector3(2.2, y, deep), 0.018, -1, Color.WHITE, 5, false)
			for x2: float in [-2.2, 2.2]:
				kit.rod("steel", q, Vector3(x2, y, 0), Vector3(x2, y, deep), 0.018, -1, Color.WHITE, 5, false)
		for i in 15:
			kit.rod("steel", q, Vector3(-2.2 + 4.4 * i / 14, 0, deep), Vector3(-2.2 + 4.4 * i / 14, 1.0, deep), 0.011, -1, Color.WHITE, 4, false)
		for x2: float in [-2.1, 2.1]:
			kit.rod("steel", q, Vector3(x2, -0.75, 0.0), Vector3(x2, -0.03, deep - 0.1), 0.02, -1, Color.WHITE, 5, false)
		for zz: float in [0.35, 0.9]:       # the steep stairs up to the next one
			kit.box("steel", Transform3D(Basis(Vector3.BACK, atan2(fh, 2.7)), Vector3(-1.5, 0, zz)), Vector3(0, -0.07, -0.015), Vector3(sqrt(fh * fh + 7.29), 0.07, 0.015), Color.WHITE)
		for i in 12:
			kit.box("steel", q, Vector3(-1.5 + 2.7 * i / 12, fh * i / 12, 0.35), Vector3(-1.28 + 2.7 * i / 12, fh * i / 12 + 0.02, 0.9), Color.WHITE))
	kit.group(b["name"] + "_escape", 110.0)
	for f in range(1, b["floors"]):
		var y := floor_at(b, f) + 0.1
		kit.put(name, t * Transform3D(Basis(), Vector3(x, y, 0.02)), iron)


func _roof(b: Dictionary, l: Dictionary, high: float, tint: Color) -> void:
	var w: float = b["w"] / 2
	var d: float = b["d"] / 2
	var g: String = b["name"]
	var r := Rect2(-w, -d, w * 2, d * 2)
	kit.group(g)
	var wall: String = l["wall"]
	var up: float = {"big": 1.0, "metal": 0.9, "stone": 0.8, "flat": 0.6}[l["cornice"]]
	kit.molding(wall, r, high, [Vector2(0, 0), Vector2(0, up)], tint)
	kit.molding(l["trim"], r, high + up, [Vector2(0, 0), Vector2(0.06, 0), Vector2(0.06, 0.09), Vector2(-0.36, 0.09), Vector2(-0.36, -up)], Color(0.75, 0.74, 0.71) if wall != "steel" else tint)
	match l["cornice"]:
		"metal":
			kit.molding("steel", r, high - 0.25, [Vector2(0, 0), Vector2(0.06, 0.04), Vector2(0.08, 0.16), Vector2(0.20, 0.30), Vector2(0.34, 0.40), Vector2(0.42, 0.56), Vector2(0.42, 0.66), Vector2(0, 0.76)], [Color(0.30, 0.19, 0.14), Color(0.17, 0.24, 0.20), Color(0.42, 0.38, 0.30)][rng.randi() % 3])
		"stone":
			kit.molding("limestone", r, high - 0.1, [Vector2(0, 0), Vector2(0.10, 0.02), Vector2(0.10, 0.18), Vector2(0.20, 0.28), Vector2(0.20, 0.38), Vector2(0, 0.44)], Color(0.86, 0.84, 0.78))
		"big":
			kit.molding("limestone", r, high - 0.45, [Vector2(0, 0), Vector2(0.07, 0.0), Vector2(0.07, 0.22), Vector2(0.18, 0.30), Vector2(0.24, 0.46), Vector2(0.50, 0.58), Vector2(0.62, 0.66), Vector2(0.62, 0.84), Vector2(0.70, 0.94), Vector2(0, 1.0)], tint)
	kit.quad("asphalt", Vector3(-w, high + 0.02, d), Vector3(w, high + 0.02, d), Vector3(w, high + 0.02, -d), Vector3(-w, high + 0.02, -d), Color(0.75, 0.73, 0.70, 0.8))
	# what stands on roofs
	kit.group(g + "_roof", 230.0)
	if w > 4 and d > 4:
		# the dice as they were thrown before roofs were laid out: every building after this one would look different without
		var stairs: bool = b["floors"] > 2 and b["look"] != "shed"
		var _x := rng.randf_range(-w + 3, w - 3)
		_x = rng.randf_range(-d + 3, 0)
		for i in rng.randi_range(1, 4):
			_x = rng.randf()
			_x = rng.randi_range(0, 3)
			_x = rng.randf_range(-w + 2, w - 2)
			_x = rng.randf_range(-d + 2, d - 2)
		var tank := false
		if b["look"] in ["brick", "loft", "palebrick"] and b["floors"] >= 4 and rng.randf() < 0.5:
			tank = true
			_x = rng.randf()
			_x = rng.randf_range(-w + 3, w - 3)
			_x = rng.randf_range(1, d - 2.5)
		for i in rng.randi_range(1, 3):
			_x = rng.randf_range(-w + 1, w - 1)
			_x = rng.randf_range(-d + 1, d - 1)
		_on_roof(b, high + 0.02, stairs, tank, wall if wall != "steel" else "slab", tint)
	# the parapet stops you
	if not b.has("edge"):
		for q: Array in [[-w, -d, w, -d + 0.36], [-w, d - 0.36, w, d], [-w, -d + 0.36, -w + 0.36, d - 0.36], [w - 0.36, -d + 0.36, w, d - 0.36]]:
			kit.solid(Transform3D(), Vector3(q[0], high, q[1]), Vector3(q[2], high + up + 0.09, q[3]), false)


## What stands on a flat roof, laid out like on real ones: everything in line with the building, about 3 m from the edge so nobody
## has to work next to a drop, big units in rows with room to walk around them, fans in a line over the bathrooms, pipes at the
## back wall, and a gas pipe on blocks past all the units.
func _on_roof(b: Dictionary, y: float, stairs: bool, tank: bool, wall: String, tint: Color) -> void:
	var r := RandomNumberGenerator.new()
	r.seed = hash(b["name"]) + 7
	var turned: bool = b["d"] > b["w"]
	var t := Transform3D(Basis(Vector3.UP, PI / 2) if turned else Basis(), Vector3(0, y, 0))
	var hx: float = maxf(b["w"], b["d"]) / 2                   # x runs along the longer side from here on
	var hz: float = minf(b["w"], b["d"]) / 2
	var solid: bool = not b.has("edge")
	var taken: Array[Rect2] = []
	var free := func(x: float, z: float, sx: float, sz: float, room := 0.7) -> bool:
		if absf(x) + sx > hx - 0.8 or absf(z) + sz > hz - 0.8:
			return false
		var me := Rect2(x - sx - room, z - sz - room, (sx + room) * 2, (sz + room) * 2)
		return not taken.any(func(o: Rect2) -> bool: return o.intersects(me))
	var put := func(name: String, x: float, z: float, turn := 0.0) -> bool:
		var s: Vector3 = kit.sizes.get(name, Vector3(0.15, 0.6, 0.15))
		var side := absf(fmod(turn, 180.0)) == 90.0
		var sx := s.z if side else s.x
		var sz := s.x if side else s.z
		if not free.call(x, z, sx, sz, 0.9 if name.begins_with("rtu") else 0.3):
			return false
		taken.append(Rect2(x - sx, z - sz, sx * 2, sz * 2))
		var at: Transform3D = t * kit.at(x, 0, z, turn)
		kit.put(name, at)
		if solid and kit.sizes.has(name):
			kit.solid(at, Vector3(-s.x, 0, -s.z), Vector3(s.x, s.y, s.z), false)
		return true
	var end := -1.0 if r.randf() < 0.5 else 1.0                # the stairs come up at this end, at the back
	if stairs:
		var c := Vector2(end * (hx - 3.2), -hz + 2.6)
		_stair_house(t * kit.at(c.x, 0, c.y, 0), wall, tint, solid)
		taken.append(Rect2(c.x - 1.6, c.y - 2.1, 3.2, 4.2))
		taken.append(Rect2(c.x - 0.8, c.y + 2.0, 1.6, 1.6))      # room to open the door
	else:
		put.call("roof_hatch", end * (hx - 2.2), -hz + 2.0)
	if tank:
		var c := Vector2(-end * (hx - 3.0), -hz + 3.0)
		if free.call(c.x, c.y, 1.5, 1.5):
			taken.append(Rect2(c.x - 1.5, c.y - 1.5, 3, 3))
			kit.put("water_tank", t * kit.at(c.x, 0, c.y, 45 if r.randf() < 0.5 else 0))
			if solid:
				kit.solid(t * kit.at(c.x, 0, c.y), Vector3(-1.05, 0, -1.05), Vector3(1.05, 5.6, 1.05), false)
	var homes: bool = b["look"] in ["brick", "palebrick"] and b["floors"] > 2 and b["enter"] <= 1 and hx * hz < 130
	if b["floors"] >= 7 and hx > 6 and hz > 5.5:
		put.call("cooling_tower", -end * (hx - 4.4), 0.6)
	# the big ones
	var area := hx * hz * 4
	var rows: Array = [0.9] if hz < 8.5 else [hz * 0.42, -hz * 0.30]
	var many := clampi(roundi(area * (0.45 if homes else 1.0) / 125.0), 1, 10)
	var each := ceili(float(many) / rows.size())
	var units: Array[Vector2] = []
	var kind := "rtu_big" if not homes and area > 210 else "rtu_small"
	var facing := 0.0 if r.randf() < 0.6 else 180.0
	for z: float in rows:
		var reach := hx - 3.0 - 1.6
		var gap := minf(8.2, reach * 2 / maxf(each - 1, 1))
		for i in each:
			var x := (i - (each - 1) / 2.0) * gap - (end * 1.2 if stairs and each < 3 else 0.0)
			if put.call(kind, x, z, facing):
				units.append(Vector2(x, z))
	# one condenser for each apartment, in a row
	if homes:
		var n := clampi(b["floors"] + r.randi_range(0, 2), 3, 7)
		for i in n:
			put.call("condenser", -end * (hx - 2.6 - i * 1.35 - (3.4 if tank else 0.0)), -hz + 2.4)
	elif b["look"] in ["loft", "shed"]:                        # daylight for the workshop
		for i in clampi(int(hx / 4.0), 1, 4):
			put.call("skylight", (i - (clampi(int(hx / 4.0), 1, 4) - 1) / 2.0) * 4.4, hz - 3.0 if hz < 8.5 else 0.8, 90.0)
	# fans in a line, pipes along the back
	var fans := clampi(roundi(area / 90.0), 1, 5)
	for i in fans:
		put.call("exhaust_fan", (i - (fans - 1) / 2.0) * 2.7 + end * 0.9, hz - 2.1)
	for i in clampi(roundi(hx / 3.0), 2, 6):
		put.call("vent_pipe", -hx + 1.9 + i * (hx * 2 - 3.8) / 5.0 + r.randf_range(-0.5, 0.5), -hz + 1.15)
	# from big buildings the air goes down in ducts
	if units.size() >= 2 and (area > 700 or b["floors"] >= 6 and area > 330):
		for z: float in rows:
			var line := units.filter(func(u: Vector2) -> bool: return absf(u.y - z) < 0.01)
			for i in line.size() - 1:
				if line[i + 1].x - line[i].x < 9.0:
					_duct(t, line[i].x + 1.5, line[i + 1].x - 1.5, z - 0.15, solid)
	# the gas pipe, on wooden blocks
	if units.size() >= 1:
		var side := -1.0 if facing == 0.0 else 1.0
		for z: float in rows:
			var line := units.filter(func(u: Vector2) -> bool: return absf(u.y - z) < 0.01)
			if line.is_empty():
				continue
			var pz := z + side * (1.45 if kind == "rtu_big" else 1.05)
			var a: float = line[0].x - 0.3
			var e: float = line[-1].x + 0.3 if line.size() > 1 else a + 3.0
			kit.rod("steel", t, Vector3(a, 0.17, pz), Vector3(e, 0.17, pz), 0.03, -1, Color(0.62, 0.48, 0.12), 8)
			kit.rod("steel", t, Vector3(e, 0.17, pz), Vector3(e, -0.02, pz), 0.03, -1, Color(0.62, 0.48, 0.12), 8)
			for u: Vector2 in line:
				kit.rod("steel", t, Vector3(u.x - 0.3, 0.17, pz), Vector3(u.x - 0.3, 0.6, pz), 0.022, -1, Color(0.62, 0.48, 0.12), 6)
				kit.rod("steel", t, Vector3(u.x - 0.3, 0.6, pz), Vector3(u.x - 0.3, 0.6, pz - side * 0.6), 0.022, -1, Color(0.62, 0.48, 0.12), 6)
			for i in int((e - a) / 1.8) + 1:
				kit.box("oldwood", t, Vector3(a + 0.1 + i * 1.8, 0, pz - 0.14), Vector3(a + 0.2 + i * 1.8, 0.14, pz + 0.14), Color(0.55, 0.48, 0.40), "d")
	# pavers to walk on, from the door to the units
	if stairs and units.size() > 0:
		var x0 := end * (hx - 3.2)
		var z0 := -hz + 5.1
		var z1: float = rows[0] - 1.6 if rows[0] - 1.6 > z0 else z0
		var pave := func(x: float, z: float) -> void:
			if not taken.any(func(o: Rect2) -> bool: return o.grow(0.25).has_point(Vector2(x, z)) and absf(z - z0) > 0.8):
				kit.box("sidewalk", t, Vector3(x - 0.29, 0, z - 0.29), Vector3(x + 0.29, 0.035, z + 0.29), Color(0.72, 0.71, 0.68), "d")
		for i in int((z1 - z0) / 0.62):
			pave.call(x0, z0 + i * 0.62)
		for i in int(absf(x0 - units[0].x) / 0.62):
			pave.call(x0 - end * i * 0.62, z1)


## Where the stairs come out: a small house with a steel door, a lamp over it and a flat lid.
func _stair_house(t: Transform3D, wall: String, tint: Color, solid: bool) -> void:
	kit.box(wall, t, Vector3(-1.5, 0, -2), Vector3(1.5, 2.6, 2), tint * 0.9, "d")
	kit.box("steel", t, Vector3(-1.62, 2.6, -2.12), Vector3(1.62, 2.72, 2.12), Color(0.34, 0.34, 0.33))
	kit.box("asphalt", t, Vector3(-1.5, 2.72, -2), Vector3(1.5, 2.73, 2), Color(0.7, 0.69, 0.66), "d")
	kit.box("steel", t, Vector3(-0.54, 0.0, 2.0), Vector3(0.54, 2.16, 2.03), Color(0.20, 0.21, 0.21))
	kit.soft("steel", t, Vector3(-0.46, 0.06, 2.0), Vector3(0.46, 2.09, 2.05), Color(0.36, 0.38, 0.37), 0.01)
	kit.box("steel", t, Vector3(-0.42, 0.08, 2.05), Vector3(0.42, 0.32, 2.055), Color(0.52, 0.53, 0.53))
	kit.rod("steel", t, Vector3(0.36, 1.0, 2.09), Vector3(0.22, 1.0, 2.09), 0.012, -1, Color(0.7, 0.7, 0.7), 6)
	kit.rod("steel", t, Vector3(0.36, 1.0, 2.05), Vector3(0.36, 1.0, 2.09), 0.016, -1, Color(0.7, 0.7, 0.7), 6)
	kit.soft("steel", t, Vector3(-0.12, 2.3, 2.0), Vector3(0.12, 2.44, 2.12), Color(0.18, 0.18, 0.18), 0.01)
	kit.box("glow_warm", t, Vector3(-0.09, 2.295, 2.02), Vector3(0.09, 2.3, 2.1))
	for i in 6:                                               # a grille that lets the shaft breathe
		kit.box("steel", t, Vector3(1.5, 1.7 + i * 0.08, -1.2), Vector3(1.52, 1.75 + i * 0.08, -0.4), Color(0.25, 0.25, 0.25))
	if solid:
		kit.solid(t, Vector3(-1.5, 0, -2), Vector3(1.5, 2.72, 2), false)


## A duct between two units, with a flange at every joint, on legs, and a branch down into the building.
func _duct(t: Transform3D, x0: float, x1: float, z: float, solid: bool) -> void:
	var c := Color(0.60, 0.62, 0.63)
	kit.box("steel", t, Vector3(x0, 0.55, z - 0.36), Vector3(x1, 1.05, z + 0.36), c, "lr")
	var n := maxi(1, roundi((x1 - x0) / 1.15))
	for i in n + 1:
		var x := lerpf(x0 + 0.02, x1 - 0.02, float(i) / n)
		kit.box("steel", t, Vector3(x - 0.02, 0.51, z - 0.40), Vector3(x + 0.02, 1.09, z + 0.40), c * 0.88)
		if i % 2 == 1:
			for s: float in [-0.38, 0.38]:
				kit.box("steel", t, Vector3(x + 0.05, 0, z + s - 0.02), Vector3(x + 0.09, 0.55, z + s + 0.02), Color(0.3, 0.3, 0.3))
			kit.box("steel", t, Vector3(x + 0.05, 0.50, z - 0.4), Vector3(x + 0.09, 0.55, z + 0.4), Color(0.3, 0.3, 0.3))
	var m := (x0 + x1) / 2
	kit.box("steel", t, Vector3(m - 0.3, 0.1, z + 0.3), Vector3(m + 0.3, 0.95, z + 0.95), c)
	kit.box("slab", t, Vector3(m - 0.42, 0, z + 0.25), Vector3(m + 0.42, 0.14, z + 1.07), Color(0.62, 0.62, 0.60), "d")
	if solid:
		kit.solid(t, Vector3(x0, 0, z - 0.4), Vector3(x1, 1.09, z + 0.4), false)

