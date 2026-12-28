extends RefCounted
## The insides of every building you can go into, and where the loot is. Positions are in the building's own space:
## 0,0 is its middle, +z the street side. turn: 0 looks to the street, 90 to +x, 180 to the back, -90 to -x.

const T := 0.32                    # thickness of the outer walls
const SLAB := 0.25
const STAIR := 3.5                 # width of a staircase

const WHITE_WALL := ["plaster", Color(0.92, 0.91, 0.87)]

var kit: RefCounted
var over: RefCounted               # look_over.gd
var facade: RefCounted
var props: RefCounted
var ground: RefCounted
var plan: Dictionary
var rng: RandomNumberGenerator
var loot: Array = []               # [Transform3D in the city, kind, rich]
var cops: Array = []
var ajar: Array = []               # the doors that stand open: hang_doors()
var places: Array = []             # [Transform3D, kind, name]: what the map shows
var b: Dictionary                  # the building being furnished
var f := 0                         # its floor
var y := 0.0
var top := 0.0                     # the ceiling
var wm: Array = WHITE_WALL         # wall material and color of partitions
var dark := false                  # power is out: fewer lamps
var _shop := 0


func setup(k: RefCounted, fa: RefCounted, pr: RefCounted, gr: RefCounted, pl: Dictionary) -> void:
	kit = k
	facade = fa
	props = pr
	ground = gr
	plan = pl
	rng = kit.rng


# ---------------------------------------------------------------- the toolbox
func grp(name: String, far := 120.0, shadow := true) -> void:
	kit.group("%s_%s%s" % [b["name"], name, "" if f == 0 else str(f)], far, shadow, f > 0)


## Puts a thing down, with something to bump into if it's big.
func p(name: String, x: float, z: float, turn := 0.0, col := Color.WHITE, up := 0.0) -> void:
	grp("stuff", 62.0)
	var t: Transform3D = kit.at(x, y + up, z, turn)
	kit.put(name, t, col)
	over.things.append([name, t, y])
	if kit.sizes.has(name):
		var s: Vector3 = kit.sizes[name]
		kit.solid(t, Vector3(-s.x, 0, -s.z), Vector3(s.x, s.y, s.z), false)


func row(name: String, x0: float, z0: float, x1: float, z1: float, n: int, turn := 0.0, col := Color.WHITE) -> void:
	for i in n:
		var k := 0.5 if n == 1 else float(i) / (n - 1)
		p(name, lerpf(x0, x1, k), lerpf(z0, z1, k), turn, col)


## Small things stand on a low bench: only what's heavy or always on the floor stays there.
func l(kind: String, x: float, z: float, turn := 0.0, rich := false, up := 0.0) -> void:
	if up == 0.0 and kind in ["duffel", "toolbox", "ammo", "medical"]:
		p("low_bench", x, z, turn)
		up = 0.45
	if up == 0.0 and kind == "safe":                       # Muzz: "anywhere there's a safe that belongs a table under it"
		p("safe_table", x, z, turn)
		up = 0.5
	loot.append([kit.frame * kit.at(x, y + up, z, turn), kind, rich])
	over.loot.append([kit.at(x, y + up, z, turn), kind])


## A thing on a wall or on a table, that nobody bumps into.
func on(name: String, x: float, z: float, turn: float, up: float) -> void:
	p(name, x, z, turn, Color.WHITE, up)


## A small plant on a stand.
func plant(x: float, z: float) -> void:
	p("plant_stand", x, z)
	on("plant_floor_02", x, z, 0, 0.42)


## A picture on the wall, this many times as big as the small ones (50 x 70 cm).
func art(which: int, x: float, z: float, turn: float, up := 1.75, big := 1.8) -> void:
	grp("stuff", 62.0)
	var t: Transform3D = kit.at(x, y + up, z, turn) * Transform3D(Basis.from_scale(Vector3(big, big, 1)), Vector3.ZERO)
	kit.put("poster_%d" % which, t)
	over.things.append(["poster_%d" % which, t, y])


func cop(x: float, z: float, turn := 0.0) -> void:
	cops.append(kit.frame * kit.at(x, y, z, turn))


## Hangs the doors that stand open, once everything has its place: on the side where they don't cut through anything.
func hang_doors() -> void:
	for d: Array in ajar:
		var t: Transform3D = d[1]
		var best := Transform3D()
		var least := INF
		for way: Array in [[d[8], d[7]], [-d[8], d[7]], [d[8], 88.0], [-d[8], 88.0], [d[8], 100.0], [-d[8], 100.0], [d[8], 168.0], [-d[8], 168.0]]:
			var hinge: Transform3D = t * Transform3D(Basis(Vector3.UP, deg_to_rad(way[1] * way[0])), Vector3(d[2] + 0.05, 0, -way[0] * d[5]))
			var hits: float = over.in_the_way(hinge, d[3], d[6])
			if hits < least:
				least = hits
				best = hinge
		kit.now = d[0]
		var end := best * Vector3(d[3], 0, 0)
		over.leaves.append([Vector2(best.origin.x, best.origin.z), Vector2(end.x, end.z), d[6]])
		kit.soft("veneer", best, Vector3(0, 0.01, -0.02), Vector3(d[3], d[4], 0.02), Color(0.75, 0.66, 0.56), 0.005)
		for z: float in [-1.0, 1.0]:
			kit.rod("steel", best, Vector3(d[3] - 0.09, 1.0, z * 0.02), Vector3(d[3] - 0.09, 1.0, z * 0.08), 0.024, -1, Color(0.7, 0.68, 0.62), 8)
		if least > 0.0:
			over._say("a door that cuts %.2f m into something" % least, best)
	ajar.clear()


## An inside wall. doors = [[how far along, width, kind], ...] kinds: "" just the opening, "d" a door standing open.
func w(x0: float, z0: float, x1: float, z1: float, doors := [], thick := 0.14, m: Array = []) -> void:
	if m.is_empty():
		m = wm
	var lx: float = b["w"] / 2 - T
	var lz: float = b["d"] / 2 - T
	x0 = clampf(x0, -lx, lx)
	x1 = clampf(x1, -lx, lx)
	z0 = clampf(z0, -lz, lz)
	z1 = clampf(z1, -lz, lz)
	var a := Vector3(x0, y, z0)
	var e := Vector3(x1, y, z1)
	var long := a.distance_to(e)
	var d := (e - a) / long
	var t := Transform3D(Basis(d, Vector3.UP, d.cross(Vector3.UP)), a)
	var h := top - y
	var q := thick / 2
	for o: Array in doors:
		o[1] = maxf(o[1], 1.56)                     # narrower, and the bots can't get through
	doors.sort_custom(func(i, j): return i[0] < j[0])
	var x := 0.0
	for o: Array in doors + [[long + 1.0, 0.0, ""]]:
		var s: float = minf(o[0] - o[1] / 2, long)
		if s - x > 0.01:
			grp("walls", 0.0 if thick > 0.3 else 130.0)
			kit.box(m[0], t, Vector3(x, 0, -q), Vector3(s, h, q), m[1], "du")
			# the skirting goes around the end of a wall; at a door it stops at the frame
			kit.box("oak", t, Vector3(x - (0.014 if x == 0.0 else 0.0), 0, -q - 0.014), Vector3(s + (0.014 if s >= long else 0.0), 0.1, q + 0.014), Color(0.35, 0.32, 0.3),
				"d" + ("" if x == 0.0 else "l") + ("" if s >= long else "r"))
			kit.solid(t, Vector3(x, 0, -q), Vector3(s, h, q))
			for side: float in [-q, q]:
				over.walls.append([t, x, s, 0.0, h, side])
		if s >= long:
			break
		var e2: float = o[0] + o[1] / 2
		var dh: float = o[3] if o.size() > 3 else 2.15
		grp("walls", 130.0)
		kit.box(m[0], t, Vector3(s, dh, -q), Vector3(e2, h, q), m[1], "ulr")
		kit.solid(t, Vector3(s, dh, -q), Vector3(e2, h, q))
		var c := Color(0.42, 0.36, 0.30)
		for k in [] if o[2] == "raw" else [[s, s + 0.05, 0.0, dh - 0.05], [e2 - 0.05, e2, 0.0, dh - 0.05], [s, e2, dh - 0.05, dh]]:
			kit.box("oak", t, Vector3(k[0], k[2], -q - 0.02), Vector3(k[1], k[3], q + 0.02), c, "d" if k[2] == 0.0 else "")
		kit.door(t * Transform3D(Basis(), Vector3(0, 0, q)), s, e2, dh, thick)
		if dh > 1.8:
			over.doors.append([Transform3D(t.basis, Vector3(t.origin.x, 0, t.origin.z)), s, e2, y, -q - 0.8, q + 0.8])
		if o[2] == "d":
			grp("stuff", 62.0)
			var side := 1.0 if rng.randf() < 0.5 else -1.0
			ajar.append([kit.now, t, s, minf(o[1] - 0.1, 1.0), dh - 0.06, q, y, rng.randf_range(82, 112), side])
		x = e2


static func cut(rects: Array, h: Array) -> Array:      # rects = [[x0, z0, x1, z1, ...], ...] without the hole h
	var out := []
	for r: Array in rects:
		var x0: float = maxf(r[0], h[0])
		var z0: float = maxf(r[1], h[1])
		var x1: float = minf(r[2], h[2])
		var z1: float = minf(r[3], h[3])
		if x1 - x0 < 0.01 or z1 - z0 < 0.01:
			out.append(r)
			continue
		var rest: Array = r.slice(4)
		for q in [[r[0], r[1], r[2], z0], [r[0], z1, r[2], r[3]], [r[0], z0, x0, z1], [x1, z0, r[2], z1]]:
			if q[2] - q[0] > 0.01 and q[3] - q[1] > 0.01:
				out.append(q + rest)
	return out


## The hole a staircase needs in the floor above. s = [x, z where you step on, direction, from floor, to floor]
func hole(s: Array, rise: float) -> Array:
	var long := rise / 2 * 1.55 + 1.35
	return [s[0], minf(s[1], s[1] + s[2] * long), s[0] + STAIR, maxf(s[1], s[1] + s[2] * long)]


## Two flights with a landing. Walls on three sides.
func stair(s: Array, y0: float, y1: float, m := "terrazzo", closed := true) -> void:
	var rise := y1 - y0
	var run := rise / 2 * 1.55
	var h := hole(s, rise)
	var dir: float = s[2]
	var mid := y0 + rise / 2
	var c := Color(0.72, 0.71, 0.68)
	grp("walls", 130.0)
	var steps := maxi(8, roundi(rise / 2 / 0.17))
	var t := Transform3D(Basis(Vector3.RIGHT, Vector3.UP, Vector3(0, 0, dir)), Vector3(s[0], 0, s[1]))
	if dir < 0:                                             # keep it a turn, not a mirror
		t = Transform3D(Basis(Vector3.UP, PI), Vector3(s[0] + STAIR, 0, s[1]))
	var hw := STAIR / 2 - 0.05
	for i in steps:
		var a := y0 + rise / 2 * (i + 1) / steps
		var z := run * i / steps
		var z2 := run * (i + 1) / steps
		kit.box(m, t, Vector3(0.02, a - rise / 2 / steps - 0.16, z), Vector3(hw, a, z2 + 0.02), c)
		var a2 := mid + rise / 2 * (i + 1) / steps
		kit.box(m, t, Vector3(STAIR - hw, a2 - rise / 2 / steps - 0.16, run - z2 - 0.02), Vector3(STAIR - 0.02, a2, run - z), c)
	kit.box(m, t, Vector3(0.02, mid - 0.2, run), Vector3(STAIR - 0.02, mid, run + 1.35), c)
	kit.solid(t, Vector3(0, mid - 0.2, run), Vector3(STAIR, mid, run + 1.35))
	for q in [[0.0, hw + 0.05, y0, mid, 0.0, run], [STAIR - hw - 0.05, STAIR, y1, mid, 0.0, run]]:
		var pts := PackedVector3Array()
		for x: float in [q[0], q[1]]:
			for e in [Vector3(x, q[2], q[4]), Vector3(x, q[3], q[5]), Vector3(x, q[2] - 0.3, q[4]), Vector3(x, q[3] - 0.3, q[5])]:
				pts.append(t * e)
		kit.slope(pts)
	# handrail between the flights
	var iron := Color(0.12, 0.12, 0.12)
	kit.rod("steel", t, Vector3(hw, y0 + 0.95, 0), Vector3(hw, mid + 0.95, run), 0.022, -1, iron, 7)
	kit.rod("steel", t, Vector3(STAIR - hw, y1 + 0.95, 0), Vector3(STAIR - hw, mid + 0.95, run), 0.022, -1, iron, 7)
	for i in 9:
		var k := i / 8.0
		kit.rod("steel", t, Vector3(hw, lerpf(y0, mid, k), run * k), Vector3(hw, lerpf(y0, mid, k) + 0.95, run * k), 0.012, -1, iron, 5)
		kit.rod("steel", t, Vector3(STAIR - hw, lerpf(y1, mid, k), run * k), Vector3(STAIR - hw, lerpf(y1, mid, k) + 0.95, run * k), 0.012, -1, iron, 5)
	if closed:
		var far: float = h[3] if dir > 0 else h[1]
		var near: float = s[1]
		w(h[0] - 0.07, near, h[0] - 0.07, far)
		w(h[2] + 0.07, near, h[2] + 0.07, far)
		if absf(absf(far) - (b["d"] / 2 - T)) > 0.2:
			w(h[0] - 0.14, far, h[2] + 0.14, far)


## On the top floor: walls around the hole, and a rail where there's no next flight.
func stair_end(s: Array, rise: float, closed := true) -> void:
	var h := hole(s, rise)
	var dir: float = s[2]
	var far: float = h[3] if dir > 0 else h[1]
	if closed:
		w(h[0] - 0.07, s[1], h[0] - 0.07, far)
		w(h[2] + 0.07, s[1], h[2] + 0.07, far)
		if absf(absf(far) - (b["d"] / 2 - T)) > 0.2:
			w(h[0] - 0.14, far, h[2] + 0.14, far)
	else:
		for q in [[h[0], h[1], h[0], h[3]], [h[2], h[1], h[2], h[3]], [h[0], far, h[2], far]]:
			rail(q[0], q[1], q[2], q[3])
	if dir > 0:
		rail(h[0], s[1], h[0] + STAIR / 2 - 0.05, s[1])
	else:
		rail(h[2] - STAIR / 2 + 0.05, s[1], h[2], s[1])


func rail(x0: float, z0: float, x1: float, z1: float, col := Color(0.12, 0.12, 0.12)) -> void:
	grp("stuff", 62.0)
	var a := Vector3(x0, y, z0)
	var e := Vector3(x1, y, z1)
	var n := maxi(1, roundi(a.distance_to(e) / 0.14))
	for h: float in [0.1, 1.02]:
		kit.rod("steel", Transform3D(), a + Vector3(0, h, 0), e + Vector3(0, h, 0), 0.022, -1, col, 6)
	for i in n + 1:
		var q := a.lerp(e, float(i) / n)
		kit.rod("steel", Transform3D(), q + Vector3(0, 0.0 if i % 8 == 0 else 0.1, 0), q + Vector3(0, 1.02, 0), 0.018 if i % 8 == 0 else 0.009, -1, col, 5)
	var d := (e - a).normalized()
	kit.solid(Transform3D(Basis(d, Vector3.UP, d.cross(Vector3.UP)), a), Vector3(0, 0, -0.04), Vector3(a.distance_to(e), 1.05, 0.04), false)


## Lamps in a grid under the ceiling. on = how many still work.
func lights(x0: float, z0: float, x1: float, z1: float, kind := "lamp_panel", step := 4.0, on := 0.7, power := 1.0) -> void:
	var nx := maxi(1, roundi((x1 - x0) / step))
	var nz := maxi(1, roundi((z1 - z0) / step))
	var lit := 0
	for i in nx:
		for j in nz:
			var x := x0 + (x1 - x0) * (i + 0.5) / nx
			var z := z0 + (z1 - z0) * (j + 0.5) / nz
			var works := rng.randf() < on or (i == nx - 1 and j == nz - 1 and lit == 0)
			var model := kind
			if not works:
				model = {"lamp_panel": "lamp_off", "lamp_tube": "lamp_off", "lamp_bulb": "", "lamp_bay": ""}[kind]
			if model != "":
				grp("stuff", 62.0)
				kit.put(model, kit.at(x, top, z, 90.0 if kind == "lamp_tube" and nx < nz else 0.0))
			if works:
				lit += 1
				var drop: float = {"lamp_panel": 0.25, "lamp_tube": 0.25, "lamp_bulb": 0.85, "lamp_bay": 1.2}[kind]
				var s: float = {"lamp_panel": 1.5, "lamp_tube": 1.4, "lamp_bulb": 1.3, "lamp_bay": 4.0}[kind]
				kit.lamp(Vector3(x, top - drop, z), s * power, kind != "lamp_bulb", 14.0 if kind == "lamp_bay" else 8.0)
			else:                                                # a little light all the same: nobody should have to feel their way
				kit.lamp(Vector3(x, top - 0.9, z), 0.3 * power, true, 7.0)


func neon(x: float, z: float, up: float, power := 1.0, white := false) -> void:
	kit.lamp(Vector3(x, y + up, z), power, white, 7.0)


## Big letters on the front.
func letters(text: String, x: float, up: float, z: float, high: float, m := "glow_white", col := Color.WHITE, side := 0, font := "Oswald-Bold", board := Color(0, 0, 0, 0)) -> void:
	var keep: int = kit.room
	kit.room = -1
	kit.group(b["name"] + "_sign", 260.0)
	var t: Transform3D = facade.side(b, side)
	t = t * Transform3D(Basis(), Vector3(facade.side_length(b, side) / 2 + x, up, z))
	if board.a > 0:
		var wide: float = kit.words_wide(text, high, font) + high * 1.1            # half a letter of room on both sides
		kit.soft("steel", t, Vector3(-wide / 2, -high * 0.8, -0.16), Vector3(wide / 2, high * 0.8, -0.01), board, 0.02)
	kit.words(m, t, text, high, 0.05, col, font)
	kit.room = keep


## Floors, ceilings, stairs and outer walls of one building. rects[f] = [[x0, z0, x1, z1, material, color], ...]
func shell(ground_floor: Dictionary, rects: Array, stairs: Array, wall_m: Array, name := "", ceil := ["ceiling", Color(1, 1, 1)], stair_m := "terrazzo") -> void:
	var hw: float = b["w"] / 2
	var hd: float = b["d"] / 2
	var n: int = b["enter"]
	var high: float = facade.floor_at(b, n)
	kit.indoors(Vector3(-hw, 0, -hd), Vector3(hw, high, hd))
	var r: int = kit.room
	b["inside"] = {"room": r, "wall": wall_m}
	wm = wall_m
	kit.room = -1
	f = 0
	facade.build(b, ground_floor, name)
	kit.room = r
	for i in n:
		_storey(i, high)
		var fl: Array = [[-hw + T, -hd + T, hw - T, hd - T] + rects[mini(i, rects.size() - 1)][0].slice(4)] if rects[mini(i, rects.size() - 1)].size() == 1 else rects[i]
		# a floor stops at the outer walls: in a doorway it would lie in the same plane as the threshold, and the two flicker
		fl = fl.map(func(q: Array) -> Array: return [maxf(q[0], -hw + T), maxf(q[1], -hd + T), minf(q[2], hw - T), minf(q[3], hd - T)] + q.slice(4))
		var slab := [[-hw + 0.05, -hd + 0.05, hw - 0.05, hd - 0.05]]
		var ce := [[-hw + T, -hd + T, hw - T, hd - T]]
		for s: Array in stairs:
			if i > s[3] and i <= s[4]:
				var h := hole(s, facade.floor_at(b, i) - facade.floor_at(b, i - 1))
				fl = cut(fl, h)
				slab = cut(slab, h)
			if i >= s[3] and i < s[4]:
				ce = cut(ce, hole(s, facade.floor_at(b, i + 1) - facade.floor_at(b, i)))
		grp("floor", 0.0 if i == 0 else 160.0, i > 0)
		for q: Array in fl:
			kit.quad(q[4], Vector3(q[0], y + 0.012, q[3]), Vector3(q[2], y + 0.012, q[3]), Vector3(q[2], y + 0.012, q[1]), Vector3(q[0], y + 0.012, q[1]), (q[5] as Color).srgb_to_linear())
		for q: Array in ce:
			kit.quad(ceil[0], Vector3(q[0], top, q[1]), Vector3(q[2], top, q[1]), Vector3(q[2], top, q[3]), Vector3(q[0], top, q[3]), (ceil[1] as Color).srgb_to_linear())
		if i > 0:
			for q: Array in slab:
				kit.solid(Transform3D(), Vector3(q[0], y - SLAB, q[1]), Vector3(q[2], y, q[3]))
		for s: Array in stairs:
			if i >= s[3] and i < s[4]:
				stair(s, y, facade.floor_at(b, i + 1), stair_m)
			elif i == s[4]:
				stair_end(s, y - facade.floor_at(b, i - 1))
			if i > s[3] and i <= s[4]:              # the edge of the floor where the stairs come up
				grp("walls", 130.0)
				var h := hole(s, y - facade.floor_at(b, i - 1))
				kit.box("slab", Transform3D(), Vector3(h[0], y - SLAB, s[1] - 0.02), Vector3(h[2], y + 0.013, s[1] + 0.02), Color(0.7, 0.7, 0.68))
				# and on the other three sides, or you look into the hollow floor between the wall below and the wall above
				var far: float = clampf(h[3] if s[2] > 0 else h[1], -hd + T, hd - T)
				for x: float in [h[0] - 0.07, h[2] + 0.07]:
					x = clampf(x, -hw + T, hw - T)
					kit.box(wm[0], Transform3D(), Vector3(x - 0.07, y - SLAB, minf(s[1], far)), Vector3(x + 0.07, y + 0.012, maxf(s[1], far)), wm[1])
				kit.box(wm[0], Transform3D(), Vector3(h[0] - 0.14, y - SLAB, far - 0.07), Vector3(h[2] + 0.14, y + 0.012, far + 0.07), wm[1])
	# above the highest floor you can enter: something solid for the light, the rest is done by facade.build
	_storey(0, high)


func _storey(i: int, high: float) -> void:
	f = i
	y = facade.floor_at(b, i)
	top = (facade.floor_at(b, i + 1) if i + 1 < b["enter"] else high) - SLAB


func up_to(i: int) -> void:
	_storey(i, facade.floor_at(b, b["enter"]))


# ---------------------------------------------------------------- which is which
const NAMES := {"police": "Police station", "bank": "Ramo's Bank", "hospital": "Hospital", "apartments": "Apartments", "supermarket": "Supermarket",
	"construction": "Building site", "club": "Grandma's strip club", "warehouse": "Warehouse", "hotel": "Hotel", "garage": "Parking garage", "autoshop": "Car repair",
	"minimart": "Gas station", "pharmacy": "Pharmacy", "electronics": "Electronics store", "cafe": "Cafe", "pawnshop": "Pawn shop", "dealership": "Car dealership"}
const SMALL := [["laundry", "Laundry"], ["grocery", "Grocery store"], ["clothes", "Clothes store"], ["barber", "Barber"], ["books", "Book store"],
	["hardware", "Hardware store"], ["bar", "Jimmy Geez"], ["restaurant", "Restaurant"], ["office", "Office"], ["jewelry", "Jewelry store"]]
const JEWELER := "house79"          # this one sells jewelry, whatever its turn says
const THIRD_BAR := "house87"        # was closed until Muzz wanted a real bar in it; takes no turn, so every other shop stays what it was


func build(what: Dictionary) -> void:
	b = what
	f = 0
	if NAMES.has(b["name"]):
		places.append([kit.frame, b["name"], NAMES[b["name"]]])
	match b["name"]:
		"police": police()
		"bank": bank()
		"hospital": hospital()
		"apartments": apartments()
		"supermarket": supermarket()
		"construction": construction()
		"club": club()
		"warehouse": warehouse()
		"hotel": hotel()
		"garage": garage()
		"autoshop": autoshop()
		"minimart": minimart()
		"pharmacy": pharmacy()
		"electronics": electronics()
		"cafe": cafe()
		"pawnshop": pawnshop()
		"dealership": dealership()
		_: small_shop()


# ---------------------------------------------------------------- red zone: the police station
func police() -> void:
	b["windows_down"] = true
	var tile := ["terrazzo", Color(0.62, 0.61, 0.57)]
	var lino := ["floortile", Color(0.55, 0.58, 0.60)]
	shell({0: [["D", 0.0, 2.6, 2.9], ["W", -19.6, 1.6], ["w", -15.7, 1.6], ["W", -11.8, 1.6], ["W", -7.9, 1.6], ["W", 7.9, 1.6], ["w", 11.8, 1.6], ["W", 15.7, 1.6], ["w", 19.6, 1.6]],
			2: [["D", 3.0, 1.6], ["R", -10.0, 2.4, 2.8]], 1: [["D", 0.0, 1.5], ["W", 7.7, 1.6], ["W", -7.7, 1.6]], 3: [["D", 0.0, 1.5], ["W", 7.7, 1.6]]},
		[[[-22, -2, 22, 14] + tile, [-22, -14, 22, -2] + ["garagefloor", Color(0.72, 0.73, 0.72)]], [[-22, -14, 22, 14] + lino]],
		[[1.98, -8.9, -1.0, 0, 1]], ["plaster", Color(0.78, 0.80, 0.78)], "")
	# ground floor
	var brick := ["concrete", Color(0.95, 0.95, 0.92)]
	w(-99, 1.94, 99, 1.94, [[5.0, 1.5, "d"], [21.7, 2.6, ""], [31.0, 1.5, "d"], [39.0, 1.5, "d"]])
	w(-99, -1.94, 99, -1.94, [[13.7, 1.5, "d"], [20.0, 1.6, ""], [25.45, 1.6, ""], [31.0, 1.5, "d"], [39.5, 1.5, "d"]], 0.2, brick)
	w(-5.89, 1.94, -5.89, 99, [[5.0, 1.5, "d"]])
	w(5.89, 1.94, 5.89, 99, [[5.0, 1.5, "d"]])
	# lobby
	p("reception", 0, 5.6, 0)
	p("computer", -0.8, 5.15, 180, Color.WHITE, 0.77)
	p("computer", 0.8, 5.15, 180, Color.WHITE, 0.77)
	p("office_chair", -0.7, 4.4, 10)
	p("office_chair", 0.9, 4.35, -14)
	p("waiting_seats", -5.45, 11.6, 90)
	p("waiting_seats", 5.45, 11.6, -90)
	p("vending", -5.35, 8.8, 90)
	p("board", 5.78, 9.2, -90, Color.WHITE, 1.0)
	p("plant_floor_tall", 5.2, 13.1)
	l("register", 0.0, 5.76, 180, true, 1.1)
	on("phone", 0.0, 5.12, 180, 0.77)
	p("doormat", 0, 12.7)
	for s: float in [-1.0, 1.0]:
		p("waiting_seats", 3.2 * s, 13.2, 180)
	p("rug_1", 0, 8.0)
	art(1, -3.6, 2.02, 0, 1.8)
	art(0, 4.4, 2.02, 0, 1.8)
	on("poster_3", -5.81, 10.4, 90, 1.65)
	on("wall_clock", 2.6, 2.02, 0, 2.5)
	on("extinguisher", -5.81, 4.0, 90, 1.1)
	p("water_cooler", -5.6, 2.35, 90)
	p("trash_bin", -5.5, 13.2)
	lights(-5.5, 2.2, 5.5, 13.4, "lamp_panel", 3.6, 0.8)
	# corridor
	lights(-21, -1.6, 21, 1.6, "lamp_tube", 5.0, 0.6)
	p("cabinet", -9.0, 1.55, 180)
	p("cabinet", 12.0, 1.55, 180)
	# desks where the officers work (right)
	for i in 3:
		for j in 2:
			var x := 9.4 + i * 4.6
			var z := 5.6 + j * 4.4
			p("desk", x, z, 0)
			p("computer", x, z - 0.1, 180, Color.WHITE, 0.75)
			p("papers", x + 0.4, z, 30, Color.WHITE, 0.75)
			p("office_chair", x, z - 0.85, rng.randf_range(-18, 18))
	row("cabinet", 20.9, 3.0, 20.9, 4.6, 4, -90)
	p("board", 14, 13.62, 180, Color.WHITE, 1.1)
	for q in [[9.4, 5.6], [18.6, 5.6], [14.0, 10.0]]:
		on("phone", q[0] - 0.55, q[1] + 0.1, 20, 0.75)
		on("desk_lamp", q[0] + 0.62, q[1] - 0.2, 0, 0.75)
	p("copier", 6.35, 10.6, 90)
	p("trash_bin", 11.6, 6.4)
	on("poster_1", 5.97, 12.2, 90, 1.65)
	on("wall_clock", 11.6, 2.02, 0, 2.4)
	l("duffel", 21.2, 9.8, -90, true)
	l("ammo", 6.5, 3.0, 90, true)
	lights(6, 2.2, 21.6, 13.4, "lamp_panel", 4.0, 0.65)
	# briefing room (left)
	for i in 4:
		for j in 3:
			if rng.randf() < 0.8:
				p("chair_shell_stacking", -17.6 + i * 1.5, 5.0 + j * 1.8, -90 + rng.randf_range(-20, 20))
	p("table_work", -9.0, 7.4, 90)
	on("coffee_pot", -9.0, 7.0, 90, 0.75)
	p("floor_lamp", -21.0, 12.9)
	p("board", -6.0, 10.6, -90, Color.WHITE, 1.1)
	row("bookcase", -20.0, 2.24, -19.0, 2.24, 2, 0)
	l("crate", -7.0, 13.0, 180, true)
	lights(-21.6, 2.2, -6, 13.4, "lamp_panel", 4.4, 0.6)
	# cells (back left)
	w(-5.89, -99, -5.89, -1.94, [], 0.2, brick)
	for i in 4:
		var x := -21.68 + i * 3.4
		if i > 0:
			w(x, -99, x, -8.6, [], 0.2, brick)
		p("bunk", x + 1.7, -13.2, 0)
		p("toilet", x + 0.55, -10.6, 90)
		for c in [[0.6, 1.0], [3.03, 0.6]]:                  # bars, with the door slid open
			grp("stuff", 62.0)
			var at: Transform3D = kit.at(x + c[0], y, -8.6) * Transform3D(Basis.from_scale(Vector3(c[1], 1, 1)), Vector3.ZERO)
			kit.put("bars", at)
			kit.solid(at.orthonormalized(), Vector3(-0.55 * c[1], 0, -0.03), Vector3(0.55 * c[1], 2.6, 0.03), false)
		grp("walls", 130.0)
		kit.box("concrete", kit.at(0, y, -8.6), Vector3(x, 2.55, -0.1), Vector3(x + 3.4, top - y, 0.1), Color(0.9, 0.9, 0.88))
		kit.solid(kit.at(0, y, -8.6), Vector3(x, 2.55, -0.1), Vector3(x + 3.4, top - y, 0.1))
		kit.lamp(Vector3(x + 1.7, top - 0.5, -11.2), 0.8, true, 5.0)
		p("lamp_tube", x + 1.7, -11.2, 0, Color.WHITE, top - y)
	w(-8.08, -99, -8.08, -8.6, [], 0.2, brick)
	l("duffel", -10.4, -9.6, 0, true)
	l("medical", -6.4, -7.5, -90, true)
	p("table_work", -14.0, -3.0, 0)
	p("chair_shell_stacking", -14.6, -4.0, 20)
	lights(-21.6, -8.4, -6, -2.2, "lamp_tube", 5.0, 0.7)
	# locker room and the back door
	row("locker", -5.0, -13.38, -3.6, -13.38, 2, 0, Color.WHITE)
	row("locker", -5.42, -11.8, -5.42, -4.6, 7, 90)
	p("street_bench", -2.4, -7.6, 90)
	l("duffel", -0.2, -4.0, -90, true)
	lights(-5.6, -13, 1.6, -2.4, "lamp_tube", 4.5, 0.75)
	w(1.84, -8.9, 1.84, -1.94)
	# evidence room
	w(5.7, -99, 5.7, -1.94, [], 0.2, brick)
	w(13.75, -99, 13.75, -1.94, [], 0.2, brick)
	for i in 3:
		row("shelf_steel_frame", 7.0, -11.6 + i * 2.9, 10.6, -11.6 + i * 2.9, 5, 0)
		p("boxes_%d" % i, 7.4 + i * 1.2, -11.6 + i * 2.9, 10, Color.WHITE, 0.35)
	row("boxes_1", 12.9, -9.5, 12.9, -6.0, 3, -90)
	l("crate", 13.0, -3.0, -90, true)
	l("duffel", 6.6, -3.2, 90, true)
	lights(6, -13.4, 13.5, -2.2, "lamp_tube", 4.6, 0.5)
	# armory
	row("gun_rack", 15.2, -13.4, 21.0, -13.4, 4, 0)
	row("gun_rack", 21.4, -11.4, 21.4, -7.4, 3, -90)
	p("table_work", 17.6, -8.2, 90)
	l("drill", 17.6, -8.4, 90, false, 0.75)
	p("crate_wood", 14.6, -10.6, 90)
	l("ammo", 14.4, -7.4, 90, true)
	l("ammo", 21.0, -4.4, -90, true)
	l("safe", 14.4, -4.4, 90, true)
	lights(14, -13.4, 21.6, -2.2, "lamp_panel", 4.0, 0.9)
	cop(-2.6, 8.6, 180)
	cop(2.6, 8.6, 180)
	cop(-3.4, 11.0, 180)
	cop(3.0, 11.0, 180)
	cop(0.0, 9.6, 180)
	cop(8.0, 11.6, 180)
	# upstairs
	up_to(1)
	w(-99, 1.94, 99, 1.94, [[6.0, 1.5, "d"], [17.0, 1.5, "d"], [27.5, 1.5, "d"], [38.0, 1.5, "d"]])
	w(-99, -1.94, 99, -1.94, [[5.0, 1.5, "d"], [14.0, 1.5, "d"], [25.4, 2.2, ""], [32.0, 1.5, "d"], [40.0, 1.5, "d"]])
	for x: float in [-9.82, 1.96, 13.75]:
		w(x, 1.94, x, 99)
	for x: float in [-13.75, -1.96, 5.89, 13.75]:
		w(x, -99, x, -1.94)
	lights(-21, -1.6, 21, 1.6, "lamp_tube", 5.5, 0.55)
	for q in [[-15.8, 6.0], [-19.0, 9.6], [-12.6, 9.8], [-6.6, 5.6], [-3.0, 9.2], [5.6, 6.0], [10.0, 9.4]]:
		p("desk", q[0], q[1], 0)
		p("computer", q[0], q[1] - 0.1, 180, Color.WHITE, 0.75)
		p("papers", q[0] - 0.4, q[1], 60, Color.WHITE, 0.75)
		p("office_chair", q[0] + 0.2, q[1] - 0.9, rng.randf_range(-18, 18))
	p("desk", 17.8, 7.4, 180)                               # the chief's office
	p("chair_arm_modern", 17.8, 8.8, 180)
	p("sofa_two_seat", 14.6, 11.0, 90)
	p("rug_0", 17.8, 9.6)
	on("table_lamp", 17.2, 7.3, 0, 0.75)
	on("phone", 18.35, 7.45, 180, 0.75)
	p("floor_lamp", 14.3, 12.7)
	p("copier", -13.2, 2.45, 0)
	on("poster_0", -9.74, 11.0, 90, 1.65)
	on("wall_clock", -2.6, 2.02, 0, 2.4)
	on("poster_2", 2.04, 9.0, 90, 1.65)
	row("bookcase", 20.6, 2.24, 19.5, 2.24, 2, 0)
	p("art_frame_landscape", 13.86, 6.6, 90, Color.WHITE, 1.4)
	l("safe", 21.2, 4.4, -90, true)
	l("crate", -21.2, 4.4, 90, true)
	l("toolbox", 2.4, 12.6, 90, true)
	for q in [[-21, 2.4, -10], [-9.4, 2.4, 1.6], [2.3, 2.4, 13.4], [14, 2.4, 21.4]]:
		lights(q[0], 2.4, q[2], 13.2, "lamp_panel", 4.4, 0.55)
	row("locker", -21.0, -13.38, -16.2, -13.38, 5, 0)
	l("medical", -21.2, -4.6, 90, true)
	lights(-21, -13, -14, -2.4, "lamp_tube", 5, 0.6)
	for i in 3:                                             # records
		row("cabinet", -12.4, -12.4 + i * 3.0, -4.0, -12.4 + i * 3.0, 12, 0 if i % 2 else 180)
	l("duffel", -2.5, -3.6, -90, true)
	lights(-13.4, -13, -2.2, -2.4, "lamp_tube", 5, 0.4)
	p("table_work", 9.8, -8.0, 0)                           # interview room
	p("chair_shell_stacking", 9.8, -9.0, 0)
	p("chair_shell_stacking", 9.6, -7.0, 180)
	neon(9.8, -8, 2.6, 1.2, true)
	p("lamp_tube", 9.8, -8, 0, Color.WHITE, top - y)
	p("kitchen", 17.6, -13.35, 0)
	p("home_fridge", 20.9, -13.3, 0)
	p("table_cafe_round", 18.0, -8.0)
	on("table_set", 18.0, -8.0, 30, 0.747)
	on("microwave", 18.5, -13.3, 0, 0.92)
	on("coffee_pot", 17.4, -13.3, 0, 0.92)
	on("tv", 13.83, -9.0, 90, 1.8)
	p("trash_bin", 19.4, -13.3)
	p("chair_dining", 17.1, -8.0, 90)
	p("chair_dining", 18.9, -8.2, -90)
	l("crate", 14.4, -4.0, 90, true)
	lights(14, -13, 21.5, -2.4, "lamp_panel", 4.4, 0.7)
	# outside: columns, steps, lamps
	kit.room = -1
	kit.group("police_front2", 0.0)
	var t: Transform3D = facade.side(b, 0) * Transform3D(Basis(), Vector3(22, 0, 0))
	for x: float in [-6.6, -3.6, 3.6, 6.6]:
		kit.rod("limestone", t, Vector3(x, 0.35, 2.4), Vector3(x, 7.0, 2.4), 0.42, 0.36, Color(0.95, 0.93, 0.88), 22)
		kit.box("limestone", t, Vector3(x - 0.55, 0, 1.85), Vector3(x + 0.55, 0.35, 2.95), Color(0.92, 0.9, 0.85))
		kit.box("limestone", t, Vector3(x - 0.52, 7.0, 1.88), Vector3(x + 0.52, 7.25, 2.92), Color(0.92, 0.9, 0.85))
		kit.solid(t, Vector3(x - 0.42, 0, 1.98), Vector3(x + 0.42, 7, 2.82))
	kit.box("limestone", t, Vector3(-7.6, 7.25, 0), Vector3(7.6, 8.35, 3.0), Color(0.95, 0.93, 0.88))
	kit.box("limestone", t, Vector3(-7.9, 8.35, 0), Vector3(7.9, 8.6, 3.3), Color(0.9, 0.88, 0.83))
	kit.solid(t, Vector3(-7.6, 7.25, 0), Vector3(7.6, 8.4, 3.0))
	kit.words("glow_white", t * Transform3D(Basis(), Vector3(0, 7.8, 3.01)), "POLICE", 0.72, 0.06, Color.WHITE)
	for x: float in [-2.2, 2.2]:
		kit.rod("steel", t, Vector3(x, 0, 0.5), Vector3(x, 2.1, 0.5), 0.05, -1, Color(0.08, 0.08, 0.08), 8)
		kit.rod("neon_blue", t, Vector3(x, 2.1, 0.5), Vector3(x, 2.5, 0.5), 0.17, 0.17, Color.WHITE, 16)
		real_light(t * Vector3(x, 2.4, 0.9), Color(0.25, 0.5, 1.0), 1.6, 8.0)


## A lamp outside that lights everything, not baked.
func real_light(at: Vector3, col: Color, power: float, reach: float) -> void:
	var o := OmniLight3D.new()
	o.name = "Glow"
	o.light_color = col
	o.light_energy = power
	o.omni_range = reach
	o.distance_fade_enabled = true
	o.distance_fade_begin = 70.0
	o.distance_fade_length = 25.0
	kit.root.get_node("Lamps").add_child(o)
	o.owner = kit.root
	o.position = kit.frame * at


# ---------------------------------------------------------------- red zone: the bank
func bank() -> void:
	b["windows_down"] = true
	b["sealed"] = true                # the front door is the only way in, and it takes C4: see City/BankDoor.cs
	var marble := ["terrazzo", Color(0.86, 0.82, 0.74)]
	shell({0: [["B", 0.0, 2.6, 3.0], ["W", -14.9, 1.35], ["W", -11.6, 1.35], ["w", -8.3, 1.35], ["W", -5.0, 1.35], ["W", 5.0, 1.35], ["W", 8.3, 1.35], ["w", 11.6, 1.35], ["W", 14.9, 1.35]],
			2: [["L", -8.0, 1.5]], 1: [["W", -8.5, 1.35], ["W", -5.1, 1.35], ["L", 6.2, 1.5]], 3: [["W", 8.5, 1.35], ["W", 5.1, 1.35]]},
		[[[-17, -3.4, 17, 14] + marble, [-17, -14, 17, -3.4] + ["carpet", Color(0.48, 0.53, 0.61)]], [[-17, -14, 17, 14] + ["carpet", Color(0.53, 0.48, 0.43)]]],
		[[9.96, -8.3, -1.0, 0, 1]], ["plaster", Color(0.93, 0.88, 0.76)], "", ["plaster", Color(0.95, 0.93, 0.88)])
	var vault := ["slab", Color(0.72, 0.72, 0.70)]
	# the hall
	for x: float in [-9.96, -3.3, 3.3, 9.96]:
		grp("walls", 0.0)
		kit.rod("limestone", Transform3D(), Vector3(x, 0.3, 7.6), Vector3(x, top - 0.35, 7.6), 0.40, 0.36, Color(0.9, 0.86, 0.76), 24)
		kit.box("limestone", Transform3D(), Vector3(x - 0.5, 0, 7.1), Vector3(x + 0.5, 0.3, 8.1), Color(0.55, 0.5, 0.42))
		kit.box("limestone", Transform3D(), Vector3(x - 0.52, top - 0.35, 7.08), Vector3(x + 0.52, top, 8.12), Color(0.9, 0.86, 0.76))
		kit.solid(Transform3D(), Vector3(x - 0.4, 0, 7.2), Vector3(x + 0.4, top, 8.0))
	row("teller", -9.0, 2.2, 9.0, 2.2, 13, 0)
	row("teller_desk", -9.0, 1.5, 9.0, 1.5, 13, 0)
	for i in 5:
		p("computer", -7.6 + i * 3.8, 1.42, 180, Color.WHITE, 0.745)
		on("phone", -7.05 + i * 3.8, 1.42, 180, 0.745)
		p("office_chair", -7.4 + i * 3.8, 0.6, rng.randf_range(-18, 18))
	for i in 4:
		p("rope_post", -4.8 + i * 1.6, 5.0)
		p("rope_post", -4.8 + i * 1.6, 6.3)
	row("atm", -16.3, 4.2, -16.3, 6.6, 3, 90)
	p("sofa_three_seat", 15.9, 10.0, -90)
	p("table_coffee_rect", 14.4, 10.0, 0)
	p("sofa_two_seat", 14.2, 12.9, 180)
	p("plant_floor_tall", 16.0, 12.9)
	p("plant_floor_tall", -16.0, 12.9)
	p("table_side_tall", -12.0, 11.6)
	p("desk", -13.0, 9.4, 90)
	p("chair_arm_modern", -14.4, 9.4, 90)
	l("register", -5.7, 1.5, 180, true, 0.745)
	l("register", 5.7, 1.5, 180, true, 0.745)
	on("table_lamp", -12.0, 11.6, 0, 0.76)
	p("rug_0", 14.4, 10.4, 90)
	p("floor_lamp", 16.2, 8.0)
	on("desk_lamp", -13.1, 8.9, 90, 0.75)
	on("phone", -13.0, 9.9, 90, 0.75)
	p("doormat", 0, 12.8)
	p("rug_0", 0, 9.6, 90)
	for x: float in [-6.6, 6.6]:                            # tables to write at
		p("table_work", x, 8.6, 0)
		on("papers", x - 0.4, 8.6, 20, 0.75)
		on("desk_lamp", x + 0.5, 8.6, 0, 0.75)
		plant(x, 12.2)
	for x: float in [-10.6, -8.6, 9.4, 14.2]:               # between the doors
		art(int(absf(x)) % 3, x, -3.13, 0, 1.9, 2.0)
	on("wall_clock", 1.2, -3.13, 0, 2.7)
	for x: float in [2.6, 4.4]:
		on("poster_%d" % int(x / 2.0), x, -3.13, 0, 1.75)
	p("trash_bin", -9.9, 6.6)
	for x: float in [-13.2, -6.6, 0.0, 6.6, 13.2]:
		for z: float in [4.8, 10.6]:
			p("light_pendant_industrial", x, z, 0, Color.WHITE, top - y - 1.5)
			if rng.randf() < 0.8:
				kit.lamp(Vector3(x, top - 1.6, z), 2.0, false, 9.0)
	lights(-16, -3, 16, 1.6, "lamp_panel", 5.0, 0.7)
	# the vault: thick walls and the round door
	w(-99, -3.4, 99, -3.4, [[4.0, 1.5, "d"], [13.2, 3.0, "raw", 3.04], [24.2, 1.5, "d"], [28.6, 1.6, ""]], 0.5, vault)
	w(-6.64, -99, -6.64, -3.4, [], 0.5, vault)
	w(3.6, -99, 3.6, -3.4, [], 0.5, vault)
	vault_hole(-3.48, vault)
	row("deposit_boxes", -5.6, -13.36, 2.5, -13.36, 6, 0)
	row("deposit_boxes", -6.08, -11.9, -6.08, -8.0, 3, 90)
	row("deposit_boxes", 3.04, -11.9, 3.04, -8.0, 3, -90)
	p("cash_pallet", -3.2, -9.6, 5)
	p("cash_pallet", 0.6, -10.2, -12)
	p("table_work", -1.4, -7.2, 0)
	l("safe", -5.9, -6.0, 90, true)
	l("safe", 2.85, -6.0, -90, true)
	l("safe", -5.9, -4.7, 90, true)
	l("duffel", 2.8, -4.6, -90, true)
	lights(-6, -13.2, 3, -4, "lamp_tube", 4.4, 1.0, 1.2)
	# manager, stairs, back office
	p("desk", -12.0, -9.0, 0)
	p("computer", -12.0, -9.1, 180, Color.WHITE, 0.75)
	p("chair_arm_modern", -12.0, -10.3, 0)
	row("bookcase", -15.8, -13.4, -12.4, -13.4, 4, 0)
	p("cabinet_wood_modern", -7.4, -9.6, -90)
	p("rug_0", -12.0, -7.4)
	on("table_lamp", -12.55, -9.05, 0, 0.75)
	on("phone", -11.45, -8.95, 180, 0.75)
	on("tv", -6.9, -6.6, -90, 1.8)
	plant(-16.0, -4.6)
	l("safe", -7.4, -12.6, -90, true)
	lights(-16.4, -13.2, -7, -4, "lamp_panel", 4.6, 0.7)
	w(9.8, -8.3, 9.8, -3.4)
	p("desk", 6.6, -12.6, 0)
	row("cabinet", 4.3, -9.4, 4.3, -7.6, 4, 90)
	l("crate", 9.2, -5.4, -90, true)
	lights(4, -13.2, 16, -4, "lamp_tube", 4.6, 0.6)
	# upstairs
	up_to(1)
	w(-99, 0.0, 99, 0.0, [[4.0, 1.5, "d"], [15.0, 2.0, ""], [28.4, 2.0, ""]])
	w(-99, -3.4, 99, -3.4, [[6.0, 1.5, "d"], [17.0, 1.5, "d"], [28.6, 2.0, ""]])
	w(-6.64, 0.0, -6.64, 99, [[6.0, 1.5, "d"]])
	w(6.64, 0.0, 6.64, 99, [[6.0, 1.5, "d"]])
	w(-6.64, -99, -6.64, -3.4)
	w(6.64, -99, 6.64, -3.4)
	lights(-16, -3.2, 16, -0.2, "lamp_tube", 5.5, 0.6)
	for q in [[-14.0, 6.0], [-10.0, 10.0], [10.0, 6.0], [14.0, 10.0], [-13.0, -8.6], [-9.6, -11.6], [1.8, -8.6], [-3.0, -11.0]]:
		p("desk", q[0], q[1], 0)
		p("computer", q[0], q[1] - 0.1, 180, Color.WHITE, 0.75)
		p("office_chair", q[0], q[1] - 0.9, rng.randf_range(-18, 18))
	p("table_work", -1.6, 8.0, 0, Color.WHITE)
	p("table_work", 0.3, 8.0, 0, Color.WHITE)
	on("coffee_pot", -2.0, 8.05, 0, 0.75)
	on("phone", 0.6, 8.0, 0, 0.75)
	on("tv", -6.56, 10.4, 90, 1.7)
	on("wall_clock", 2.0, 0.08, 0, 2.5)
	p("copier", 7.05, 1.2, 90)
	p("water_cooler", 6.95, 2.3, 90)
	for q in [[-14.0, 6.0], [10.0, 6.0], [14.0, 10.0], [-13.0, -8.6]]:
		on("desk_lamp", q[0] + 0.6, q[1] - 0.2, 0, 0.75)
		on("phone", q[0] - 0.55, q[1] + 0.1, 0, 0.75)
	on("poster_1", -6.72, 9.8, -90, 1.7)
	on("poster_0", 6.72, 9.8, 90, 1.7)
	for i in 4:
		p("chair_dining", -2.0 + i * 1.0, 7.2, rng.randf_range(-15, 15))
		p("chair_dining", -2.0 + i * 1.0, 8.8, 180 + rng.randf_range(-15, 15))
	l("crate", -16.2, 1.6, 90, true)
	l("duffel", 16.2, 1.6, -90, true)
	l("toolbox", 5.9, -13.0, -90, true)
	for q in [[-16, -7], [-6, 6], [7, 16]]:
		lights(q[0], 0.4, q[1], 13.2, "lamp_panel", 4.6, 0.55)
	lights(-16, -13, 6, -3.8, "lamp_panel", 5.0, 0.45)
	# the front door, as it is and as it lies in the hall afterwards. Both are lit by where they are then
	var hangs := Vector3(0, 0, b["d"] / 2 - facade.DEEP)
	for s: String in ["l", "r"]:
		var hinge := Transform3D(Basis(), hangs + Vector3(-1.3 if s == "l" else 1.3, 0, 0))
		grp("stuff", 62.0)
		kit.put("bank_door_%s_bent" % s, hinge)
		var inside: int = kit.room
		kit.room = -1
		kit.group(b["name"] + "_doors", 130.0)
		kit.put("bank_door_" + s, hinge)
		kit.room = inside
	letters("RAMO'S BANK", 0, 4.78 - 0.62, 0.14, 0.55, "steel", Color(0.62, 0.50, 0.25))
	letters("BANK", 15.2, 9.6, 0.5, 0.8, "glow_white", Color.WHITE, 0, "Oswald-Bold", Color(0.05, 0.10, 0.18))


## The round hole for the vault door, in what fills the square opening in the wall: closed all the way around, from both
## sides, and just as round to walk through.
func vault_hole(x: float, wall: Array) -> void:
	var r: float = props.VAULT_R
	var o := Vector3(x, props.VAULT_AT.y, 0)
	var front := -3.15
	var behind := -3.65
	var frame := Color(0.62, 0.63, 0.64)
	var at := func(a: float, far: float, z: float) -> Vector3: return o + Vector3(cos(a) * far, sin(a) * far, z)
	var edge := func(a: float, z: float) -> Vector3:             # where a line from the middle meets the square
		var c := cos(a)
		var s := sin(a)
		return at.call(a, minf(1.5 / maxf(absf(c), 1e-5), (3.04 - o.y if s > 0 else o.y) / maxf(absf(s), 1e-5)), z)
	var turns := [atan2(3.04 - o.y, 1.5), atan2(3.04 - o.y, -1.5), TAU + atan2(-o.y, -1.5), TAU + atan2(-o.y, 1.5)]
	for i in 64:
		turns.append(TAU * i / 64)
	turns.sort()
	turns.append(TAU)
	grp("walls", 0.0)
	for i in turns.size() - 1:
		var a: float = turns[i]
		var e: float = turns[i + 1]
		if e - a < 0.001:
			continue
		kit.quad(wall[0], at.call(a, r, front), edge.call(a, front), edge.call(e, front), at.call(e, r, front), wall[1].srgb_to_linear())
		kit.quad(wall[0], edge.call(a, behind), at.call(a, r, behind), at.call(e, r, behind), edge.call(e, behind), wall[1].srgb_to_linear())
		var na := Vector3(-cos(a), -sin(a), 0)
		var ne := Vector3(-cos(e), -sin(e), 0)
		kit.quad("steel", at.call(e, r, front), at.call(e, r, behind), at.call(a, r, behind), at.call(a, r, front), Color(0.5, 0.51, 0.52).srgb_to_linear(), Vector2.ONE, Vector2.ZERO, [ne, ne, na, na])
		var pts := PackedVector3Array()
		for z: float in [front, behind]:
			pts.append_array([at.call(a, r, z), edge.call(a, z), edge.call(e, z), at.call(e, r, z)])
		kit.slope(pts)
		for q in [[front, 1.0, 1.485], [behind, -1.0, r]]:           # a raised ring around it on both sides
			var z0: float = q[0]
			var z1: float = q[0] + q[1] * 0.045
			var pa: Array = [at.call(a, q[2], z1), at.call(a, 1.7, z1), at.call(e, 1.7, z1), at.call(e, q[2], z1)]
			var rim: Array = [at.call(a, 1.7, z1), at.call(a, 1.73, z0), at.call(e, 1.73, z0), at.call(e, 1.7, z1)]
			var lip: Array = [at.call(a, q[2], z0), at.call(a, q[2], z1), at.call(e, q[2], z1), at.call(e, q[2], z0)]
			for f4: Array in [pa, rim, lip]:
				if q[1] < 0.0:
					f4.reverse()
				kit.quad("steel", f4[0], f4[1], f4[2], f4[3], frame.srgb_to_linear())
		kit.quad("steel", at.call(a, r, front + 0.004), at.call(a, 1.5, front + 0.004), at.call(e, 1.5, front + 0.004), at.call(e, r, front + 0.004), Color(0.5, 0.51, 0.52).srgb_to_linear())
	for z: float in [front, behind - 0.014]:                      # the skirting board goes on up to the ring
		for s: float in [-1.0, 1.0]:
			kit.box("oak", Transform3D(), Vector3(x + minf(s * 0.98, s * 1.5), 0, z), Vector3(x + maxf(s * 0.98, s * 1.5), 0.1, z + 0.014), Color(0.35, 0.32, 0.3), "d")
	for i in 28:
		var a := TAU * (i + 0.5) / 28
		if o.y + sin(a) * 1.6 > 0.05:
			kit.rod("steel", Transform3D(), at.call(a, 1.59, front + 0.045), at.call(a, 1.59, front + 0.07), 0.035, 0.028, Color(0.8, 0.8, 0.8), 6)
			kit.rod("steel", Transform3D(), at.call(a, 1.57, behind - 0.045), at.call(a, 1.57, behind - 0.07), 0.035, 0.028, Color(0.8, 0.8, 0.8), 6)
	# the hinge's post stands on the wall
	var hinge: Vector3 = Vector3(x, 0, front) + Vector3(-props.VAULT_AT.x, 0, props.VAULT_WALL)
	for h: float in [0.3, 2.62]:
		kit.soft("steel", Transform3D(), hinge + Vector3(-0.09, h - 0.07, -props.VAULT_WALL), hinge + Vector3(0.09, h + 0.07, 0.07), frame, 0.015)
	kit.rod("steel", Transform3D(), hinge + Vector3(0, 0, 0), hinge + Vector3(0, 0.12, 0), 0.12, 0.08, frame, 20)
	grp("stuff", 62.0)
	kit.put("vault_door", Transform3D(Basis(), hinge))
	for n in ["vault_wheel", "vault_bolts"]:
		kit.put(n, Transform3D(Basis(), hinge + props.VAULT_AT))


# ---------------------------------------------------------------- red zone: the strip club (stage, bar, booths; nobody in it)
func club() -> void:
	shell({0: [["D", 2.1, 1.8, 2.5]], 1: [["D", 8.0, 1.5]], 2: [["D", 10.0, 1.5]], 3: []},
		[[[-17, -4.2, 17, 13] + ["oldwood", Color(0.42, 0.36, 0.34)], [-17, -13, 17, -4.2] + ["carpet", Color(0.35, 0.16, 0.21)]]], [],
		["plaster", Color(0.42, 0.30, 0.38)], "", ["slab", Color(0.30, 0.28, 0.32)])
	kit.rooms[-1]["warm"] = Vector3(6.0, 1.9, 3.6)
	kit.rooms[-1]["white"] = Vector3(2.4, 2.4, 4.0)
	# entrance
	w(-2.0, 8.4, 8.3, 8.4, [[3.0, 2.0, ""]])
	w(-2.0, 8.4, -2.0, 99)
	w(8.3, 8.4, 8.3, 99, [[2.6, 1.5, "d"]])
	p("counter", 6.3, 10.6, -90, Color(0.4, 0.3, 0.3))
	p("counter", 6.3, 9.6, -90, Color(0.4, 0.3, 0.3))
	l("register", 6.3, 10.3, 90, true, 1.045)
	on("card_reader", 6.2, 9.5, -90, 1.045)
	p("clothes_rack", 5.0, 12.35, 0)
	neon(3, 10.5, 2.6, 0.7)
	# the stage: a runway with two poles, neon around the edge
	grp("walls", 0.0)
	for r in [[-9.0, -4.0, 3.0, 0.2], [-4.6, 0.2, -1.4, 6.4]]:
		kit.box("oak", Transform3D(), Vector3(r[0], 0, r[1]), Vector3(r[2], 0.75, r[3]), Color(0.16, 0.13, 0.13), "d")
		kit.solid(Transform3D(), Vector3(r[0], 0, r[1]), Vector3(r[2], 0.75, r[3]))
	for i in 2:                                             # steps up to it
		kit.wall("oak", Transform3D(), Vector3(1.0, 0, 0.2), Vector3(2.8, 0.5 - i * 0.25, 0.55 + i * 0.35), Color(0.16, 0.13, 0.13), "db")
	for e in [[-9.0, 0.2, -4.6, 0.2], [-1.4, 0.2, 3.0, 0.2], [-4.6, 0.2, -4.6, 6.4], [-1.4, 0.2, -1.4, 6.4], [-4.6, 6.4, -1.4, 6.4], [-9.0, -4.0, -9.0, 0.2], [3.0, -4.0, 3.0, 0.2]]:
		kit.box("neon_pink", Transform3D(), Vector3(minf(e[0], e[2]) - 0.02, 0.66, minf(e[1], e[3]) - 0.02), Vector3(maxf(e[0], e[2]) + 0.02, 0.70, maxf(e[1], e[3]) + 0.02))
	for q in [[-3.0, 4.6], [-3.0, -1.6]]:
		kit.rod("mirror", Transform3D(), Vector3(q[0], 0.75, q[1]), Vector3(q[0], top, q[1]), 0.025, -1, Color.WHITE, 12)
	var red := Color(0.24, 0.03, 0.05)
	for i in 48:                                            # the curtain behind the stage
		var a := Vector3(-9.0 + i * 0.25, 0.75, -3.95 + 0.07 * sin(i * 1.7))
		var c := Vector3(-9.0 + (i + 1) * 0.25, 0.75, -3.95 + 0.07 * sin((i + 1) * 1.7))
		kit.quad("carpet", a, c, Vector3(c.x, top, c.z), Vector3(a.x, top, a.z), red.srgb_to_linear() * (0.7 + 0.5 * cos(i * 1.7)))
	for x: float in [-10.2, 4.2]:
		p("speaker", x, -3.4, 0)
	for x: float in [-7.0, -3.0, 1.0]:
		p("stage_light", x, 1.6, 0, Color.WHITE, top - y)
		kit.lamp(Vector3(x, top - 0.9, 0.6), 1.6, false, 8.0)
	p("mirror_ball", -3.0, 2.4, 0, Color.WHITE, top - y - 1.2)
	for z: float in [2.0, 3.6, 5.2]:
		p("stool_bar_metal", -5.6, z, 90)
		if z != 3.6: p("stool_bar_metal", -0.4, z, -90)
	# the bar on the right
	row("bar_front", 11.0, 0.4, 11.0, 6.4, 7, -90)
	row("bottles", 16.4, 0.8, 16.4, 6.0, 4, -90)
	row("stool_bar_metal", 9.9, 0.8, 9.9, 6.0, 5, 90)
	neon(13.6, 3.6, 2.2, 1.3)
	neon(9.0, 3.4, 2.8, 0.8)
	l("register", 11.0, 4.9, 90, true, 1.1)
	on("glasses", 11.0, 1.6, 90, 1.1)
	on("glasses", 11.0, 3.2, 90, 1.1)
	on("card_reader", 10.9, 5.6, -90, 1.1)
	l("crate", 15.9, -0.8, -90, true)
	# booths on the left
	for i in 3:
		var z := 0.0 + i * 4.0
		p("booth", -16.1, z + 0.6, 90, Color(1, 1, 1))
		p("table_cafe_round", -14.6, z + 0.6)
		on("glasses", -14.6, z + 0.6, 20 + i * 50, 0.747)
		neon(-14.6, z + 0.6, 1.9, 0.5)
	p("dj_desk", -12.0, -2.8, 10)
	l("duffel", -16.3, 11.6, 90, true)
	for q in [[-9.5, 6.6], [-9.2, 9.8], [-5.6, 9.4], [6.2, 3.2], [5.6, 6.0]]:
		p("table_cafe_round", q[0], q[1])
		p("chair_dining", q[0] - 0.95, q[1], 90 + rng.randf_range(-25, 25))
		p("chair_dining", q[0] + 0.95, q[1] + 0.1, -90 + rng.randf_range(-20, 20))
	# the back: office with the safe, dressing room, storage
	w(-99, -4.2, 99, -4.2, [[1.6, 1.5, "d"], [23.5, 1.8, ""], [29.6, 1.5, "d"]], 0.2)
	w(-8.3, -99, -8.3, -4.2, [[5.6, 1.5, "d"]])
	w(4.15, -99, 4.15, -4.2, [[5.6, 1.5, "d"]])
	w(9.6, -99, 9.6, -4.2)
	for i in 5:                                             # mirrors with bulbs
		p("desk", -6.9 + i * 2.0, -12.2, 0, Color(0.6, 0.5, 0.5))
		on("toiletries", -6.95 + i * 2.0, -12.35, 0, 0.75)
		grp("stuff", 62.0)
		kit.box("mirror", Transform3D(), Vector3(-7.5 + i * 2.0, 0.95, -12.66), Vector3(-6.3 + i * 2.0, 2.0, -12.64), Color.WHITE)
		for j in 6:
			kit.put("glow_bulb", kit.at(-7.5 + i * 2.0 + j * 0.24, 2.08, -12.62))
		if i % 2 == 0:
			kit.lamp(Vector3(-6.9 + i * 2.0, 1.9, -12.0), 0.9, false, 5.0)
	row("locker", -7.8, -10.45, -7.8, -7.85, 3, 90)
	p("sofa_two_seat", 0.0, -5.0, 180)
	p("clothes_rack", -4.0, -8.4, 20)
	l("duffel", -6.4, -4.85, 180, true)
	l("medical", 3.6, -11.2, -90, true)
	p("desk", -13.4, -9.4, 0)
	p("computer", -13.4, -9.5, 180, Color.WHITE, 0.75)
	p("chair_arm_modern", -13.4, -10.8, 0)
	p("sofa_two_seat", -9.0, -11.0, -90)
	p("rug_0", -12.6, -8.2)
	on("table_lamp", -13.95, -9.5, 0, 0.75)
	on("phone", -12.85, -9.3, 180, 0.75)
	on("tv", -8.42, -5.6, -90, 1.8)
	p("cabinet", -16.2, -12.3, 0)
	l("safe", -16.3, -6.4, 90, true)
	l("safe", -16.3, -7.8, 90, true)
	l("crate", -11.2, -12.3, 0, true)
	neon(-12.6, -8.2, 2.5, 1.5)
	p("lamp_bulb", -12.6, -8.2, 0, Color.WHITE, top - y)
	for i in 3:
		p("barrel", 12.0 + i * 0.8, -12.0, 0)
		p("boxes_%d" % i, 10.4 + i * 0.1, -8.0 - i * 1.2, i * 5)
	l("crate", 16.2, -11.4, -90, true)
	p("workbench", 15.2, -4.75, 180)
	l("drill", 15.5, -4.8, 180, false, 0.9)
	p("mop_bucket", 10.1, -12.2, 30)
	l("toolbox", 10.1, -6.2, 90, true)
	p("lamp_tube", 13, -8.4, 0, Color.WHITE, top - y)
	neon(13, -8.4, 2.8, 1.2, true)
	neon(6.8, -8.4, 2.8, 0.9, true)
	p("lamp_tube", 6.8, -8.4, 0, Color.WHITE, top - y)
	# outside: the sign everyone sees from the road
	letters("GRANDMA'S", 2.1, 4.65, 0.25, 1.05, "neon_pink", Color.WHITE, 0, "Oswald-Bold", Color(0.03, 0.02, 0.03))
	letters("LIVE SHOWS  -  OPEN LATE", 2.1, 3.36, 0.25, 0.32, "neon_blue", Color.WHITE, 0, "Oswald-Bold", Color(0.03, 0.02, 0.03))
	kit.room = -1
	var t: Transform3D = facade.side(b, 0) * Transform3D(Basis(), Vector3(17 + 2.1, 0, 0))
	kit.group("club_front2", 200.0)
	kit.soft("steel", t, Vector3(-2.4, 2.62, 0), Vector3(2.4, 2.72, 2.6), Color(0.04, 0.03, 0.04), 0.02)
	for e in [[-2.4, 2.42, 2.58, 2.6], [2.4, 2.42, 2.58, 2.6]]:
		kit.rod("steel", t, Vector3(e[0], 0, 2.5), Vector3(e[0], 2.62, 2.5), 0.04, -1, Color(0.5, 0.4, 0.2), 8)
	kit.box("neon_pink", t, Vector3(-2.42, 2.65, 2.6), Vector3(2.42, 2.69, 2.63))
	real_light(t * Vector3(0, 3.6, 2.6), Color(1.0, 0.2, 0.55), 3.0, 13.0)


# ---------------------------------------------------------------- hospital
func hospital() -> void:
	b["windows_down"] = true
	var tile := ["floortile", Color(0.74, 0.78, 0.76)]
	shell({0: [["D", 0.0, 3.0, 2.5], ["D", 17.7, 1.6]], 1: [["D", 0.0, 1.5]], 2: [["D", 10.3, 1.5]], 3: [["D", 0.0, 1.5]]},
		[[[-27, -13, 27, 13] + tile]], [[5.91, -7.6, -1.0, 0, 2], [-23.64, -7.6, -1.0, 0, 2]], ["plaster", Color(0.84, 0.89, 0.86)])
	# ground: emergency, pharmacy, scanner
	w(-99, 3.15, 99, 3.15, [[7.0, 1.6, ""], [15.0, 1.6, ""], [26.7, 3.0, ""], [38.0, 1.6, "d"], [47.0, 1.6, "d"]])
	w(-99, 0.0, 99, 0.0, [[4.8, 1.8, ""], [11.5, 1.6, "d"], [21.0, 1.6, "d"], [34.4, 1.8, ""], [41.0, 1.6, "d"], [49.0, 1.6, "d"]])
	w(-5.91, 3.15, -5.91, 99, [[5.0, 1.6, ""]])
	w(5.91, 3.15, 5.91, 99, [[7.6, 1.6, "d"]])
	w(14.78, 3.15, 14.78, 99)
	lights(-26, 0.3, 26, 2.9, "lamp_tube", 6.0, 0.6)
	p("reception", -2.6, 6.2, 0)
	p("computer", -3.2, 5.75, 180, Color.WHITE, 0.77)
	on("phone", -1.9, 5.75, 180, 0.77)
	on("tv", 5.83, 7.6, -90, 2.0)
	p("water_cooler", 5.6, 4.4, -90)
	on("poster_3", -1.9, 3.23, 0, 1.7)
	on("wall_clock", -3.4, 3.23, 0, 2.5)
	p("doormat", 0, 11.9)
	p("trash_bin", 5.5, 12.4)
	on("extinguisher", 1.2, 0.08, 0, 1.1)
	p("waiting_seats", 5.4, 8.2, -90)
	p("waiting_seats", 3.0, 7.4, 180)
	plant(-5.2, 12.2)
	lights(-5.6, 3.4, 5.6, 12.4, "lamp_panel", 4.0, 0.8)
	for i in 6:
		var x := -24.9 + i * 3.2
		p("hospital_bed", x, 11.2, 180)
		if i < 5: p("curtain", x + 1.6, 11.2, 90)
		p("drip_stand", x + 0.8, 12.0)
		if i % 2 == 0: p("monitor_stand", x - 0.75, 12.0, 180)
		else: p("bedside", x - 0.78, 12.4, 180)
	l("medical", -26.2, 6.0, 90)
	l("medical", -6.4, 11.9, -90)
	p("med_cabinet", -21.2, 3.5, 0)
	p("med_cabinet", -14.4, 3.5, 0)
	lights(-26.4, 3.4, -6.2, 12.4, "lamp_panel", 4.4, 0.65)
	row("wall_shelf_1_med", 7.0, 12.4, 13.2, 12.4, 5, 180)
	row("counter", 7.6, 5.4, 10.6, 5.4, 4, 0)
	l("medical", 14.2, 10.0, -90, true)
	l("medical", 6.5, 9.0, 90, true)
	lights(6.2, 3.4, 14.4, 12.4, "lamp_panel", 4.4, 0.7)
	p("scanner", 20.8, 7.6, 0)
	p("med_cabinet", 26.3, 11.0, -90)
	l("medical", 26.1, 5.2, -90)
	lights(15.2, 3.4, 26.4, 12.4, "lamp_panel", 5.0, 0.6)
	for x: float in [-20.0, -11.82, 5.77, 9.7, 17.73]:
		w(x, -99, x, 0.0)
	p("table_work", -16.0, -6.4, 90)                         # morgue-like storage and labs
	row("med_cabinet", -19.0, -12.4, -13.0, -12.4, 5, 0)
	l("medical", -12.5, -4.0, -90)
	for i in 4:
		row("shelf_steel_frame", -10.0 + i * 3.4, -11.5 if i > 0 else -10.2, -10.0 + i * 3.4, -5.0, 6 if i > 0 else 5, 90)      # room at the back door
	l("crate", 5.0, -11.6, -90)
	l("toolbox", -11.1, -2.0, 90)
	p("desk", 13.4, -7.0, 0)
	p("computer", 13.4, -7.1, 180, Color.WHITE, 0.75)
	on("phone", 13.95, -7.0, 0, 0.75)
	on("desk_lamp", 12.8, -7.15, 0, 0.75)
	p("copier", 16.3, -12.3)
	p("med_cabinet", 17.2, -9.0, -90)
	l("medical", 10.3, -11.8, 90)
	p("hospital_bed", 22.4, -7.0, 90)
	p("monitor_stand", 20.4, -9.0, 40)
	l("medical", 18.3, -11.8, 90)
	for q in [[-19.6, -12], [-11.4, 5.4], [10, 17.4], [18, 26.4]]:
		lights(q[0], -12.4, q[1], -0.4, "lamp_panel", 5.0, 0.5)
	# wards upstairs
	for i in [1, 2]:
		up_to(i)
		w(-99, 3.15, 99, 3.15, [[5.0, 1.6, "d"], [13.0, 1.6, "d"], [20.0, 1.6, "d"], [31.0, 1.6, "d"], [40.0, 1.6, "d"], [49.0, 1.6, "d"]])
		w(-99, 0.0, 99, 0.0, [[4.8, 1.8, ""], [12.0, 1.6, "d"], [24.0, 1.6, "d"], [34.4, 1.8, ""], [41.0, 1.6, "d"], [49.0, 1.6, "d"]])
		for x: float in [-17.73, -8.87, 0.0, 8.87, 17.73]:
			w(x, 3.15, x, 99)
			var c: float = x - 4.4
			p("hospital_bed", c - 1.6, 11.3, 180)
			p("bedside", c - 2.4, 12.4, 180)
			on("poster_%d" % (int(x + 20) % 3), x - 0.08, 6.6, -90, 1.7)
			if rng.randf() < 0.7: p("hospital_bed", c + 1.7, 11.3 - rng.randf() * 1.5, 180 + rng.randf_range(-15, 15))
			p("curtain", c, 11.4, 90)
			p("drip_stand", c - 0.7, 12.0)
			lights(x - 8.4, 3.5, x - 0.4, 12.4, "lamp_panel", 4.4, 0.45)
		p("hospital_bed", 22.0, 8.0, 90)
		for x: float in [-20.0, -8.87, 5.77, 9.7, 17.73]:
			w(x, -99, x, 0.0)
		lights(-26, 0.3, 26, 2.9, "lamp_tube", 7.0, 0.5)
		for q in [[-19.6, -9.2], [-8.5, 5.4], [10, 17.4], [18, 26.4]]:
			lights(q[0], -12.4, q[1], -0.4, "lamp_panel", 5.5, 0.4)
		p("desk", -14.0, -7.0, 0)
		p("cabinet", -9.4, -5.0, -90)
		row("locker", -4.0, -12.4, 0.0, -12.4, 5, 0)
		p("kitchen", 13.4, -12.35, 0)
		on("microwave", 14.3, -12.3, 0, 0.92)
		on("coffee_pot", 13.2, -12.3, 0, 0.92)
		on("table_set", 13.4, -7.4, 40, 0.747)
		on("phone", -13.45, -6.9, 0, 0.75)
		on("desk_lamp", -14.6, -7.1, 0, 0.75)
		on("extinguisher", 1.2, 0.08, 0, 1.1)
		p("table_cafe_round", 13.4, -7.4)
		p("sofa_three_seat", 22.4, -12.0, 0)
		if i == 1:
			l("medical", -26.2, 4.2, 90)
			l("duffel", 26.2, -3.0, -90)
			l("medical", -9.4, -11.6, -90)
		else:
			l("medical", 26.2, 4.2, -90, true)
			l("safe", -19.4, -11.8, 90, true)
			l("medical", 4.8, -4.0, -90)
	letters("HOSPITAL", -14, 12.6, 0.3, 1.2, "glow_white", Color.WHITE, 0, "Oswald-Bold", Color(0.05, 0.12, 0.2))
	letters("EMERGENCY", 0, 3.35, 0.35, 0.55, "neon_red", Color.WHITE, 0, "Oswald-Bold", Color(0.75, 0.75, 0.73))
	kit.room = -1
	real_light(Vector3(0, 3.2, 15.5), Color(1.0, 0.45, 0.35), 2.0, 10.0)


# ---------------------------------------------------------------- homes
func apartments() -> void:
	var wood := ["oak", Color(0.72, 0.62, 0.52)]
	b["windows_down"] = true
	shell({0: [["D", -1.4, 1.8, 2.5]], 2: [["D", 0.0, 1.5]], 1: [], 3: []}, [[[-20, -8, 20, 8] + wood]], [[1.4, -3.0, -1.0, 0, 3]], ["plaster", Color(0.80, 0.74, 0.62)], "", ["plaster", Color(0.86, 0.84, 0.78)])
	for i in 4:
		up_to(i)
		wm = ["plaster", [Color(0.80, 0.74, 0.62), Color(0.62, 0.70, 0.66), Color(0.76, 0.66, 0.60), Color(0.70, 0.70, 0.74)][i]]
		# the landing, and two homes on each side
		w(-2.8, -99, -2.8, 99, [[6.2, 1.1, "d"], [11.5, 1.4, "d"]])
		w(5.6, -99, 5.6, 99, [[6.2, 1.1, "d"], [11.5, 1.4, "d"]])
		lights(-2.6, -2.0, 5.2, 7.2, "lamp_bulb", 5.0, 0.8)
		for s: float in [-1.0, 1.0]:
			var x0 := -2.8 if s < 0 else 5.6                 # its door side
			var far := 19.6 * s
			var mid: float = -11.2 if s < 0 else 11.2
			w(minf(x0, far), 0.0, maxf(x0, far), 0.0, [[(3.0 if s > 0 else 14.0), 1.4, "d"]])
			w(mid, 0.0, mid, 99, [[3.0, 1.4, "d"]])
			w(mid, -99, mid, 0.0, [[4.5, 1.4, "d"]])
			var k := s
			# living room by the door, kitchen behind, bedrooms at the end
			var c := (x0 + mid) / 2
			p(["sofa_two_seat", "sofa_three_seat", "couch", "sofa_two_seat"][i], c, 6.9, 180)
			p("table_coffee_rect", c, 5.2, 90)
			p("rug_%d" % ((i + (1 if s > 0 else 0)) % 3), c, 5.1)
			p("tv_table", 10.35 if s > 0 else -8.5, 0.3, 0)
			on("poster_%d" % [0, 4, 2, 1][(i + (2 if s > 0 else 0)) % 4], mid - 0.08 * k, 4.7, -90 * k, 1.65)
			if i % 2 == 1: p("floor_lamp", x0 + 0.5 * k, 7.0)
			p("bookcase", mid - 0.35 * k, 6.2, -90 * k)
			if i % 2 == 0: p("plant_floor_tall", x0 + 0.6 * k, 6.9)
			p("kitchen", c, -7.3, 0)
			p("home_fridge", c + 1.7, -7.25, 0)
			if i != 1: on("microwave", c + 0.9, -7.25, 0, 0.92)
			on("coffee_pot", c - 0.2, -7.25, 0, 0.92)
			on("table_set", c - 0.6, -3.4, 60 * i, 0.747)
			p("trash_bin", c - 1.5, -7.2)
			p("table_cafe_round", c - 0.6, -3.4)
			p("chair_dining", c - 1.5, -3.4, 90)
			p("chair_dining", c + 0.4, -3.6, -90)
			var e := (mid + far) / 2
			p("bed_home", e, 6.4, 180)
			plant(far - 0.6 * k, 0.8)
			p("rug_%d" % ((i + 2) % 3), e, 4.7)
			p("table_side_tall", e + 1.1, 7.2)
			on("table_lamp", e + 1.1, 7.2, 0, 0.76)
			p("tall_mirror", mid + 0.08 * k, 5.4, 90 * k)
			on("poster_%d" % ((i * 2 + 1) % 3), mid + 0.08 * k, -6.4, 90 * k, 1.65)
			p("wardrobe", far - 0.45 * k, 2.4, -90 * k)
			p("bed_home", e, -6.4, 0)
			p("cabinet_wood_modern", mid + 0.5 * k, -1.0, 90 * k)
			lights(minf(x0, mid) + 0.3, 0.4, maxf(x0, mid) - 0.3, 7.4, "lamp_bulb", 7.0, 0.65)
			lights(minf(x0, mid) + 0.3, -7.4, maxf(x0, mid) - 0.3, -0.4, "lamp_bulb", 7.0, 0.55)
			lights(minf(far, mid) + 0.3, 0.4, maxf(far, mid) - 0.3, 7.4, "lamp_bulb", 7.0, 0.4)
			lights(minf(far, mid) + 0.3, -7.4, maxf(far, mid) - 0.3, -0.4, "lamp_bulb", 7.0, 0.4)
			var kinds := ["duffel", "crate", "medical", "safe", "toolbox", "duffel", "crate", "safe"]
			var q: int = i * 2 + (0 if s < 0 else 1)
			if q != 4:
				l(kinds[q], far - 0.45 * k, -3.4, -90 * k, i == 3)
	letters("MILL COURT", -1.4, 3.25, 0.12, 0.34, "steel", Color(0.7, 0.6, 0.35))


# ---------------------------------------------------------------- shops and big halls
func supermarket() -> void:
	shell({0: [["S", -6.2, 5.6, 3.0], ["S", 0.0, 5.6, 3.0], ["S", 6.2, 5.6, 3.0]], 1: [["D", -9.0, 1.5]], 2: [["R", 12.0, 3.4, 3.4], ["D", -6.0, 1.5]], 3: []},
		[[[-22, -8.76, 22, 15] + ["floortile", Color(0.80, 0.79, 0.74)], [-22, -15, 22, -8.76] + ["garagefloor", Color(0.8, 0.8, 0.8)]]], [], ["plaster", Color(0.86, 0.87, 0.84)], "ENTRANCE", ["ceiling", Color(0.8, 0.8, 0.8)])
	for i in 7:
		for j in 6:
			if (i == 2 and j == 3) or (i == 5 and j == 1):
				continue
			p("gondola_%d" % (rng.randi() % 3), -16.8 + i * 4.0, -5.6 + j * 2.02, 90)
	row("fridge", -21.2, -6.6, -21.2, 5.4, 10, 90)
	for i in 5:
		p("checkout", -10.0 + i * 3.0, 9.2, 0)
	row("wall_shelf_0", 21.4, -6.0, 21.4, 3.0, 6, -90)
	row("counter", 15.0, 10.4, 19.0, 10.4, 5, 0)
	p("vending", 18.6, 14.2, 180)
	l("register", -10.05, 10.12, -90, false, 0.88)
	l("register", -1.05, 10.12, -90, false, 0.88)
	l("register", 17.0, 10.4, 180, false, 1.045)
	on("phone", 16.0, 10.3, 180, 1.045)
	for i in [1, 2, 4]:
		on("till", -10.05 + i * 3.0, 10.12, 90, 0.88)
	for i in 5:
		on("card_reader", -9.82 + i * 3.0, 9.65, 90, 0.88)
		on("aisle_sign", -14.8 + i * 4.0, 5.9, 0, 4.4)
	for i in 4:
		p("cart", -15.4 + i * 0.75, 13.8, 180)
	p("basket_stack", -11.4, 13.9)
	p("basket_stack", 11.4, 13.9)
	for q in [[-17.6, 9.3, 180], [-15.9, 9.3, 180], [-17.6, 10.4, 0], [-15.9, 10.4, 0]]:
		p("produce_stand", q[0], q[1], q[2])
	on("poster_3", 21.66, 11.7, -90, 1.7)
	on("poster_0", 21.66, 10.8, -90, 1.7)
	on("wall_clock", 21.66, 12.6, -90, 2.6)
	for x: float in [-6.2, 0.0, 6.2]:
		p("doormat", x, 13.4)
	p("trash_bin", 10.4, 14.0)
	l("crate", 21.3, 6.4, -90)
	l("crate", -21.2, 8.0, 90)
	lights(-21, -8, 21, 14, "lamp_bay", 7.0, 0.65, 0.9)
	w(-99, -8.76, 99, -8.76, [[8.0, 1.8, ""], [33.0, 2.2, ""]])
	w(3.09, -99, 3.09, -8.76, [[3.0, 1.6, "d"]])
	for i in 4:
		p("pallet", -18.0 + i * 4.0, -12.6, i * 9)
		p("boxes_%d" % (i % 3), -18.0 + i * 4.0, -12.6, i * 13, Color.WHITE, 0.13)
	row("shelf_steel_frame", 8.4, -14.3, 10.6, -14.3, 4, 0)
	p("workbench", 13.0, -14.2, 0)
	l("drill", 12.6, -14.15, 0, false, 0.9)
	p("hand_truck", 3.4, -10.2, 90)
	p("mop_bucket", 20.9, -14.2, 200)
	on("extinguisher", 3.17, -12.8, 90, 1.1)
	l("crate", -21.2, -11.0, 90)
	l("toolbox", 21.2, -11.6, -90)
	l("duffel", 3.7, -13.8, 90)
	lights(-21, -14.4, 21, -9, "lamp_tube", 7.0, 0.5, 1.3)
	letters("HARBOR FOODS", 0, 5.0, 0.3, 1.1, "neon_red", Color.WHITE, 0, "Oswald-Bold", Color(0.75, 0.74, 0.70))


func warehouse() -> void:
	shell({0: [["R", -12.0, 4.2, 3.9], ["r", -4.0, 4.2, 3.9], ["R", 6.0, 4.2, 3.9], ["D", 14.0, 1.5]], 1: [["D", 6.0, 1.5]], 2: [["D", 16.0, 1.5]], 3: [["r", 0.0, 4.0, 3.9]]},
		[[[-23, -12, 23, 12] + ["garagefloor", Color(0.75, 0.75, 0.73)]]], [], ["brick", Color(0.9, 0.86, 0.82)], "", ["rolled", Color(0.6, 0.6, 0.6)])
	for i in 4:
		for j in 3:
			if i == 2 and j == 1: continue
			p("pallet_rack", -18.0 + j * 2.86, -8.6 + i * 4.3, 0)
	for i in 3:
		p("pallet_rack", 0.6 + i * 2.86, -8.6, 0)
		if i < 2: p("pallet_rack", 0.6 + i * 2.86, -4.0, 0)
	for q in [[2, 2, 10], [4.4, 1.2, 80], [8.4, 3.6, 0], [0.2, 6.2, 20]]:
		p("crate_wood", q[0], q[1], q[2])
	p("crate_wood", 2.1, 2.0, 25, Color.WHITE, 0.9)
	w(12.4, -99, 12.4, 0.2, [[4.0, 1.5, "d"]])
	w(12.4, 0.2, 99, 0.2, [[6.0, 1.5, "d"]])
	p("desk", 18.6, -6.0, 0)
	p("computer", 18.6, -6.1, 180, Color.WHITE, 0.75)
	p("office_chair", 18.6, -7.0, 20)
	row("cabinet", 14.0, -11.2, 15.6, -11.2, 4, 0)
	on("phone", 19.15, -5.95, 0, 0.75)
	on("desk_lamp", 18.0, -6.15, 0, 0.75)
	on("poster_3", 12.48, -4.4, 90, 1.65)
	on("wall_clock", 16.0, 0.12, 180, 2.4)
	p("water_cooler", 12.7, -10.4, 90)
	p("workbench", 19.0, 11.2, 180)
	l("drill", 19.3, 11.15, 180, false, 0.9)
	p("hand_truck", 12.8, 3.4, 90)
	p("hand_truck", -2.2, 10.9, 160)
	on("extinguisher", 12.32, -4.4, -90, 1.1)
	l("safe", 22.2, -10.4, -90, true)
	l("crate", 22.2, -2.2, -90)
	l("crate", -22.2, -10.6, 90)
	l("ammo", -22.2, 9.6, 90)
	l("toolbox", 11.8, -10.8, -90)
	l("duffel", 22.2, 5.2, -90)
	l("crate", -8.0, 11.2, 180)
	lights(-22, -11, 12, 11, "lamp_bay", 7.5, 0.6, 1.1)
	lights(13, -11, 22, 0, "lamp_tube", 5, 0.8, 1.2)
	lights(13, 0.6, 22, 11, "lamp_bay", 8, 1.0)
	letters("CANAL ST. FREIGHT", 0, 4.75, 0.12, 0.7, "steel", Color(0.85, 0.83, 0.76))


func hotel() -> void:
	b["windows_down"] = true
	var carpet := ["carpet", Color(0.58, 0.22, 0.21)]
	shell({0: [["D", 0.0, 2.6, 2.9]], 2: [["D", -6.4, 1.5]], 1: [], 3: []}, [[[-18, 0, 18, 10] + ["terrazzo", Color(0.78, 0.70, 0.58)], [-18, -10, 18, 0] + carpet], [[-18, -10, 18, 10] + carpet]] + [[[-18, -10, 18, 10] + carpet], [[-18, -10, 18, 10] + carpet]],
		[[-1.75, -4.7, -1.0, 0, 3]], ["plaster", Color(0.86, 0.79, 0.64)], "", ["plaster", Color(0.93, 0.9, 0.82)])
	p("reception", -7.0, 2.6, 0)
	p("reception", -9.8, 2.6, 0)
	p("computer", -8.4, 2.15, 180, Color.WHITE, 0.77)
	row("bookcase", -11.0, 0.24, -6.0, 0.24, 5, 0, Color(0.7, 0.6, 0.5))
	for q in [[9.6, 6.6, 90], [13.6, 6.6, -90]]:
		p("sofa_three_seat", q[0], q[1], q[2])
	p("table_coffee_rect", 11.6, 6.6, 0)
	p("rug_0", 11.6, 6.6, 90)
	p("floor_lamp", 16.9, 4.6)
	p("doormat", 0, 8.8)
	p("rug_0", 0, 5.6, 90)
	p("rug_0", 0, 2.8, 90)
	p("plant_floor_tall", 5.6, 0.7)
	p("plant_floor_tall", 13.8, 0.6)
	art(1, 7.2, 0.09, 0, 2.1, 2.2)
	art(0, 9.8, 0.09, 0, 2.1, 2.2)
	art(2, 15.4, 0.09, 0, 2.1, 2.2)
	p("luggage_cart", -4.6, 8.3, 10)
	on("key_board", -8.4, 0.09, 0, 2.5)
	on("wall_clock", -5.5, 0.09, 0, 2.6)
	on("phone", -7.4, 2.15, 180, 0.77)
	on("table_lamp", -6.1, 2.6, 0, 1.1)
	on("table_lamp", -15.6, 5.9, 0, 0.76)
	on("poster_0", 17.66, 6.8, -90, 1.8)
	on("poster_1", -17.66, 7.2, 90, 1.8)
	p("chair_lounge_midcentury", 11.6, 3.8, 0)
	p("plant_floor_tall", 17.0, 9.0)
	p("plant_floor_tall", -17.0, 9.0)
	p("chair_arm_modern", -15.6, 7.2, 90)
	p("table_side_tall", -15.6, 5.9)
	w(-99, 0.0, 99, 0.0, [[5.0, 1.5, "d"], [17.7, 3.4, "", 2.6], [30.0, 1.5, "d"]])
	w(-4.8, -99, -4.8, 0.0, [[7.2, 1.5, "d"]])
	w(4.8, -99, 4.8, 0.0, [[7.2, 1.5, "d"]])
	l("register", -9.8, 2.76, 180, false, 1.1)
	l("safe", -17.2, -8.6, 90, true)
	l("crate", 17.2, -8.4, -90)
	p("desk", -11.0, -5.0, 0)
	row("cabinet", -15.0, -9.2, -13.4, -9.2, 4, 0)
	p("kitchen", 8.0, -9.3, 0)
	p("kitchen", 11.0, -9.3, 0)
	p("table_work", 10.0, -5.6, 0)
	on("microwave", 8.9, -9.25, 0, 0.92)
	on("coffee_pot", 10.8, -9.25, 0, 0.92)
	on("glasses", 9.5, -5.6, 0, 0.75)
	on("desk_lamp", -11.6, -5.1, 0, 0.75)
	on("phone", -10.4, -5.0, 0, 0.75)
	p("copier", -5.2, -9.2)
	for x: float in [-12.0, -4.0, 4.0, 12.0]:
		p("light_pendant_industrial", x, 5.6, 0, Color.WHITE, top - y - 1.5)
		kit.lamp(Vector3(x, top - 1.6, 5.6), 1.8, false, 9.0)
	lights(-17, -9.4, -5, -0.4, "lamp_panel", 5, 0.6)
	lights(5, -9.4, 17, -0.4, "lamp_tube", 5, 0.6)
	lights(-4.6, -4.4, 4.6, -0.4, "lamp_bulb", 5, 1.0)
	for i in range(1, 4):
		up_to(i)
		w(-99, 1.0, 99, 1.0, [[3.0, 1.3, "d"], [9.6, 1.3, "d"], [15.4, 1.3, "d"], [22.0, 1.3, "d"], [28.6, 1.3, "d"]])
		w(-99, -1.2, 99, -1.2, [[4.0, 1.3, "d"], [10.6, 1.3, "d"], [17.7, 3.4, "", 2.6], [24.6, 1.3, "d"], [31.0, 1.3, "d"]])
		lights(-17, -1.0, 17, 0.8, "lamp_bulb", 5.0, 0.7)
		for x: float in [-11.2, -4.8, 1.6, 8.0]:
			w(x, 1.0, x, 99)
		for x: float in [-11.2, -4.8, 4.8, 11.2]:
			w(x, -99, x, -1.2)
		for q in [[-14.4, 1], [-8.0, 1], [-1.6, 1], [4.8, 1], [12.0, 1], [-14.4, -1], [-8.0, -1], [8.0, -1], [14.4, -1]]:
			var x: float = q[0]
			var s: float = q[1]
			p("bed_home", x - 0.6, 7.9 * s if s > 0 else -7.9, 180 if s > 0 else 0)
			p("rug_%d" % ((i + int(absf(x))) % 2), x - 0.6, 5.9 * s)
			on("poster_%d" % [0, 1, 2][(i + int(absf(x))) % 3], x + (1.5 if s > 0 or x > 0 else -1.5), 1.08 if s > 0 else -1.28, 0 if s > 0 else 180, 1.65)
			if rng.randf() < 0.75:
				p("table_side_tall", x + 0.6, 9.0 * s)
				on("table_lamp", x + 0.6, 9.0 * s, 0, 0.76)
			if rng.randf() < 0.6: p("chair_lounge_midcentury", x + 1.8, 5.2 * s, -60)
			if rng.randf() < 0.7: p("wardrobe", x - 2.6 if x > 0 else x + 2.55, 4.6 * s, 90 if x > 0 else -90)
			lights(x - 2.6, 1.4 if s > 0 else -9.2, x + 2.6, 9.2 if s > 0 else -1.6, "lamp_bulb", 8.0, 1.0, [1.0, 0.8, 0.35][rng.randi() % 3])
		if i == 1:
			l("duffel", -17.2, 2.2, 90)
			l("medical", 17.2, 3.2, -90)
		elif i == 2:
			l("duffel", 17.2, -4.2, -90)
			l("crate", -17.2, 3.2, 90)
		else:
			l("safe", -17.2, -4.4, 90, true)
			l("safe", 17.2, 3.2, -90, true)
			l("duffel", 4.0, 9.1, 180, true, 0.62)
	letters("GRAND CANAL HOTEL", 0, 4.18, 0.14, 0.5, "steel", Color(0.70, 0.58, 0.3))
	# the tall sign on the roof
	letters("HOTEL", 0, 33.4, -1.0, 2.6, "neon_red")


func autoshop() -> void:
	shell({0: [["R", -8.4, 3.8, 3.6], ["R", -3.4, 3.8, 3.6], ["r", 1.6, 3.8, 3.6], ["D", 5.6, 1.4], ["C", 9.4, 4.4]], 2: [["D", 6.0, 1.5]], 1: [], 3: []},
		[[[-13, -7, 13, 7] + ["garagefloor", Color(0.62, 0.62, 0.60)]]], [], ["brick", Color(0.95, 0.94, 0.9)], "OFFICE", ["rolled", Color(0.55, 0.55, 0.55)])
	for x: float in [-8.4, -3.4]:
		p("car_lift", x, 0.4)
	car_in("car_sedan", -8.4, 0.4, 0, 1.55)
	car_in("car_van", 1.4, -0.6, 180)
	w(4.2, -99, 4.2, 99, [[3.4, 1.5, "d"], [9.6, 1.4, "d"]])
	for x: float in [-9.0, -4.0]:                           # the back door is between them
		p("workbench", x, -6.3)
	p("tool_chest", -12.3, -2.0, 90)
	p("tool_chest", -12.3, 2.4, 90)
	p("tires", -12.2, 5.8)
	p("tires", -11.3, 5.9, 40)
	p("tires", 3.5, 5.8, 20)
	p("barrel", 3.6, -6.0)
	p("counter", 7.6, 0.6, 0)
	p("counter", 8.6, 0.6, 0)
	l("register", 8.2, 0.6, 180, false, 1.045)
	on("coffee_pot", 7.4, 0.6, 0, 1.045)
	on("card_reader", 8.75, 0.7, 0, 1.045)
	on("wall_clock", 4.28, 0.2, 90, 2.3)
	on("poster_2", 12.66, 1.2, -90, 1.65)
	p("waiting_seats", 12.3, 3.2, -90)
	p("plant_floor_tall", 12.0, 5.8)
	p("rug_1", 9.8, 3.4, 90)
	on("extinguisher", 4.12, 0.2, -90, 1.1)
	l("drill", -9.3, -6.2, 0, false, 0.9)
	p("paint_cans", 1.8, -6.3)
	p("ladder", -12.66, -5.0, 90)
	p("trash_bin", 6.4, 0.6)
	p("cabinet", 12.2, -3.0, -90)
	row("wall_shelf_1_tools", 9.4, -6.4, 11.0, -6.4, 2, 0)
	l("toolbox", -12.2, 0.2, 90)
	l("toolbox", 0.4, -6.3, 0)
	l("crate", 12.2, -5.6, -90)
	lights(-12.4, -6.4, 4, 6.4, "lamp_tube", 4.6, 0.75, 1.6)
	lights(4.4, -6.4, 12.4, 6.4, "lamp_tube", 5, 0.8, 1.2)
	letters("FOUNDRY AUTO REPAIR", 0, 4.6, 0.12, 0.6, "neon_amber", Color.WHITE, 0, "Oswald-Bold", Color(0.04, 0.05, 0.08))


func car_in(kind: String, x: float, z: float, turn: float, up := 0.0) -> void:
	grp("stuff", 90.0)
	var t: Transform3D = kit.at(x, y + up, z, turn)
	kit.put(kind, t, ground.CAR_COLORS[rng.randi() % ground.CAR_COLORS.size()])
	for s: Array in kit.car_shapes[kind]:
		kit.solid(t, s[0], s[1], false)


func minimart() -> void:
	shell({0: [["S", -3.0, 6.0, 3.0], ["S", 4.0, 6.0, 3.0]], 2: [["D", 6.0, 1.4]], 1: [], 3: []}, [[[-10, -6, 10, 6] + ["floortile", Color(0.8, 0.8, 0.76)]]], [], ["plaster", Color(0.88, 0.88, 0.84)], "GAS N GO")
	for i in 3:
		p("gondola_%d" % i, -5.4 + i * 2.7, 0.6, 90)
	p("fridge", -8.4, -4.75)                                # the way to the back door is between them
	row("fridge", -4.56, -4.75, -2.0, -4.75, 3, 0)
	row("counter", 6.4, 1.0, 6.4, 3.0, 3, -90)
	l("register", 6.4, 2.0, 90, false, 1.045)
	on("card_reader", 6.25, 2.6, -90, 1.045)
	on("gum_rack", 6.3, 1.0, -90, 1.045)
	p("counter", -9.3, 0.4, 90)
	on("coffee_machine", -9.4, 0.4, 90, 1.045)
	on("menu_board", -9.67, 0.4, 90, 1.75)
	p("basket_stack", -7.0, 5.1)
	p("doormat", -3.0, 5.0)
	art(2, 0.6 + 2.53, -3.4, -90)
	p("wall_shelf_1", 5.2, -1.62)
	p("doormat", 4.0, 5.0)
	on("wall_clock", 5.0, -1.82, 0, 2.4)
	on("poster_3", 7.4, -1.82, 0, 1.65)
	p("trash_bin", 0.6, 5.1)
	p("mop_bucket", 3.7, -5.0, 40)
	p("wall_shelf_0", 9.4, 2.4, -90)
	w(3.2, -1.9, 99, -1.9, [[3.0, 1.4, "d"]])
	w(3.2, -99, 3.2, -1.9)
	p("vending", -9.3, 3.8, 90)
	p("atm", -9.35, 2.4, 90)
	l("crate", 9.2, -4.4, -90)
	l("medical", -9.2, -3.0, 90)
	lights(-9.4, -5, 9.4, 5, "lamp_panel", 3.6, 0.8, 1.8)


func pharmacy() -> void:
	shell({0: [["S", -4.6, 6.0], ["S", 3.4, 6.0], ["P", 8.4, 1.2, 2.7]], 2: [["D", 6.0, 1.4]], 1: [], 3: []}, [[[-10, -7, 10, 7] + ["floortile", Color(0.82, 0.84, 0.82)]]], [], ["plaster", Color(0.90, 0.92, 0.88)], "HARBOR PHARMACY")
	for i in 4:
		p("gondola_%d_med" % (i % 3), -6.6 + i * 3.4, 2.6, 90)
	row("counter", -5.0, -1.6, 4.0, -1.6, 10, 0)
	l("register", 0.4, -1.6, 180, false, 1.045)
	on("card_reader", 1.2, -1.45, 0, 1.045)
	on("phone", -0.6, -1.6, 180, 1.045)
	on("poster_3", -4.4, -3.88, 0, 1.65)
	on("poster_0", -3.4, -3.88, 0, 1.65)
	on("wall_clock", 0.4, -3.88, 0, 2.4)
	p("water_cooler", 9.45, 5.6, -90)
	p("basket_stack", 0.0, 6.0)
	p("doormat", -4.6, 5.9)
	p("waiting_seats", 9.3, 0.8, -90)
	art(0, 9.66, 4.4, -90)
	p("doormat", 3.4, 5.9)
	w(-99, -3.96, 99, -3.96, [[8.0, 1.5, ""], [15.6, 1.4, "d"]])
	row("med_cabinet", -9.4, -0.4, -9.4, 4.0, 5, 90)
	row("shelf_steel_frame", -8.6, -6.3, -7.2667, -6.3, 3, 0)      # the back door is between them
	p("shelf_steel_frame", -4.6, -6.3)
	l("medical", 9.2, -1.0, -90, true)
	l("medical", -9.2, -5.4, 90, true)
	l("medical", 9.2, 2.6, -90)
	lights(-9.4, -3.8, 9.4, 6.4, "lamp_panel", 4.0, 0.7, 1.4)
	lights(-9.4, -6.6, 9.4, -4.1, "lamp_tube", 6.0, 0.7)
	letters("+", -9.2, 5.4, 0.7, 1.6, "neon_green", Color.WHITE)


func electronics() -> void:
	shell({0: [["S", -6.4, 7.6], ["S", 3.0, 8.0]], 2: [["D", 9.0, 1.4]], 1: [], 3: []}, [[[-12, -8, 12, 8] + ["carpet", Color(0.38, 0.42, 0.48)]], [[-12, -8, 12, 8] + ["carpet", Color(0.48, 0.45, 0.42)]]],
		[[8.0, -3.0, -1.0, 0, 1]], ["plaster", Color(0.80, 0.82, 0.86)], "VOLT ELECTRONICS")
	for i in 3:
		for j in 2:
			p("table_work", -7.6 + i * 4.4, 1.6 + j * 3.2, 0)
			for k in 3:
				if rng.randf() < 0.6: p("computer", -8.2 + i * 4.4 + k * 0.6, 1.6 + j * 3.2, 180 if k % 2 else 0, Color.WHITE, 0.75)
	row("counter", -4.0, -2.4, 1.0, -2.4, 6, 0)
	l("register", -1.4, -2.4, 180, false, 1.045)
	on("card_reader", -0.6, -2.25, 0, 1.045)
	for i in 5:                                             # a wall of televisions behind the counter
		on("tv", -3.8 + i * 1.3, -4.48, 0, 1.75)
	on("tv", 11.66, 5.2, -90, 1.75)
	on("tv", 11.66, 6.5, -90, 1.75)
	p("tv_table", 11.3, -0.6, -90)
	for i in 3:
		for j in 2:
			on("phone", -6.95 + i * 4.4, 1.75 + j * 3.2, 0, 0.75)
	p("doormat", 3.0, 6.9)
	row("wall_shelf_2_tech", 4.0, -4.26, 5.6, -4.26, 2, 0)
	p("tv_table", 8.6, 1.6, 180)
	p("tv_table", 8.6, 1.95, 0)
	row("wall_shelf_2_tech", -11.4, -1.0, -11.4, 5.0, 4, 90)
	w(-99, -4.56, 7.8, -4.56, [[6.0, 1.5, "d"]])
	row("shelf_steel_frame", -10.8, -7.2, -10.05, -7.2, 2, 0)      # the back door is between them
	row("shelf_steel_frame", -7.8, -7.2, -4.8, -7.2, 5, 0)
	p("boxes_1", 1.0, -6.4, 20)
	l("crate", 6.9, -6.8, -90)
	l("crate", 11.2, 2.0, -90)
	lights(-11.4, -4.2, 11.4, 7.4, "lamp_panel", 4.0, 0.65, 1.4)
	lights(-11.4, -7.4, 7.6, -4.8, "lamp_tube", 6.0, 0.6)
	up_to(1)
	w(-99, 0.0, 6.0, 0.0, [[4.0, 1.4, "d"], [13.0, 1.4, "d"]])
	w(-2.9, 0.0, -2.9, 99)
	for q in [[-8.6, 4.0], [-6.0, -4.0], [0.8, 4.6], [1.2, -4.4]]:
		p("table_work", q[0], q[1], 0)
		p("computer", q[0], q[1], 180, Color.WHITE, 0.75)
		p("office_chair", q[0], q[1] - 0.9, rng.randf_range(-18, 18))
	for q in [[-8.6, 4.0], [-6.0, -4.0], [0.8, 4.6]]:
		on("desk_lamp", q[0] - 0.65, q[1] - 0.15, 0, 0.75)
	l("drill", -5.35, -4.0, 180, false, 0.75)
	p("copier", -2.5, 0.45)
	on("poster_1", -2.82, 5.4, 90, 1.65)
	p("tool_chest", -11.3, -5.6, 90)
	l("toolbox", -11.2, -2.6, 90)
	l("safe", 11.2, 5.4, -90, true)
	lights(-11.4, -7.4, 7.4, 7.4, "lamp_tube", 5.0, 0.6, 1.2)


func cafe() -> void:
	shell({0: [["S", -4.4, 6.4], ["S", 3.6, 6.4], ["P", 8.6, 1.2, 2.7]], 2: [["D", -6.0, 1.4]], 1: [], 3: []}, [[[-10, -7, 10, 7] + ["tiles", Color(0.9, 0.86, 0.8)]]], [], ["palebrick", Color(0.86, 0.80, 0.72)], "CORNER CAFE", ["plaster", Color(0.3, 0.28, 0.26)])
	for q in [[-7.6, 4.2], [-4.6, 3.4], [-1.6, 4.4], [1.4, 3.4], [4.6, 4.2], [-7.8, 0.8]]:
		p("table_cafe_round", q[0], q[1])
		on("table_set", q[0], q[1], q[0] * 40.0, 0.747)
		p("chair_dining", q[0] - 0.95, q[1], 90 + rng.randf_range(-20, 20))
		p("chair_dining", q[0] + 0.95, q[1], -90 + rng.randf_range(-20, 20))
	row("counter", -3.4, -0.9, 3.6, -0.9, 8, 0, Color(0.7, 0.55, 0.45))
	l("register", 2.6, -0.9, 180, false, 1.045)
	on("card_reader", 3.3, -0.75, 0, 1.045)
	on("coffee_machine", -2.6, -0.9, 180, 1.045)
	on("pastry_case", 0.6, -0.86, 0, 1.045)
	on("glasses", -1.6, -0.9, 0, 1.045)
	on("menu_board", -1.1, -2.97, 0, 2.1)
	on("menu_board", 1.1, -2.97, 0, 2.1)
	on("poster_2", -9.66, 2.4, 90, 1.7)
	on("poster_0", -9.66, 4.6, 90, 1.7)
	on("wall_clock", 5.0, -2.97, 0, 2.3)
	on("microwave", 1.8, -5.8, 0, 0.92)
	p("doormat", 3.6, 5.9)
	p("plant_floor_tall", 9.0, 5.8)
	art(2, 9.66, 1.6, -90)
	art(1, 9.66, 3.4, -90)
	p("trash_bin", 6.6, 6.1)
	w(-99, -3.05, 99, -3.05, [[4.2, 1.4, ""], [16.6, 1.4, "d"]])
	row("wall_shelf_1_cafe", -2.6, -2.75, 2.6, -2.75, 3, 0)
	p("fridge", -9.2, -1.4, 90)
	row("stool_bar_metal", -2.4, 0.4, 1.8, 0.4, 4, 180)
	p("kitchen", -2.0, -5.85, 0)
	p("kitchen", 0.9, -5.85, 0)
	l("crate", 9.2, -4.6, -90)
	l("medical", -9.2, -5.4, 90)
	for i in 5:
		p("light_pendant_industrial", -7.0 + i * 3.4, 2.4, 0, Color.WHITE, top - y - 1.5)
		if i != 1: kit.lamp(Vector3(-7.0 + i * 3.4, top - 1.55, 2.4), 1.2, false, 7.0)
	lights(-9.4, -6, 9.4, -3.3, "lamp_tube", 6.0, 0.8)


func pawnshop() -> void:
	shell({0: [["S", -3.6, 5.4], ["S", 2.8, 5.4], ["P", 7.6, 1.2, 2.7]], 2: [["D", 5.0, 1.4]], 1: [], 3: []}, [[[-9, -7, 9, 7] + ["oldwood", Color(0.6, 0.52, 0.45)]]], [], ["plaster", Color(0.66, 0.62, 0.48)], "GOLD & PAWN", ["plaster", Color(0.7, 0.68, 0.6)])
	for i in 8:                                             # glass counters, and a wooden one where you pay
		p("counter" if i == 5 else "jewelry_counter_%d" % (i % 3), -4.0 + i, 0.2)
	l("register", 1.0, 0.2, 180, false, 1.045)
	on("phone", 0.65, 0.2, 180, 1.045)
	for i in 3:
		p("jewelry_wall_%d" % (i % 2), -8.4, 1.4 + i * 1.6, 90)
	on("table_lamp", -3.9, 0.2, 0, 1.045)
	for i in 3:
		on("guitar", 2.5 + i * 0.75, -2.97, 0, 2.3)
		on("wall_clock", 8.66, 0.6 + i * 0.55, -90, 1.9 + 0.35 * (i % 2))
	on("tv", -3.2, -2.97, 0, 1.8)
	p("jewelry_wall_1", -1.4, -2.76)
	p("bookcase", 1.4, -2.75, 0)
	p("jewelry_pedestal", 5.4, 3.0)
	p("jewelry_pedestal", -5.6, 4.4)
	p("rug_0", -1.0, 3.4)
	art(0, -8.66, -0.6, 90)
	p("floor_lamp", 8.2, 5.2)
	p("tall_mirror", 8.66, -1.6, -90)
	p("cabinet_wood_modern", 8.2, 3.2, -90)
	w(-99, -3.05, 99, -3.05, [[3.6, 1.4, ""], [14.2, 1.4, "d"]])
	row("shelf_steel_frame", -2.4, -5.9, 1.8, -5.9, 7, 0)
	l("safe", 8.2, -4.6, -90, true)
	l("ammo", -8.2, -4.4, 90)
	lights(-8.4, -2.8, 8.4, 6, "lamp_bulb", 4.0, 0.8, 1.3)
	lights(-8.4, -6, 8.4, -3.3, "lamp_tube", 6.0, 0.7)


func dealership() -> void:
	var d: RefCounted = load("res://tools/city/dealership.gd").new()
	d.setup(self)
	d.build()


## The shops in ordinary houses: nine kinds, in turn.
func small_shop() -> void:
	var hw: float = b["w"] / 2
	var hd: float = b["d"] / 2
	var third: bool = b["name"] == THIRD_BAR
	var kind := 9 if b["name"] == JEWELER else 6 if third else _shop % 9
	places.append([kit.frame, SMALL[kind][0], SMALL[kind][1]])
	if third:
		facade.shop_number += 1                          # the name its closed front used
	else:
		_shop += 1
	var names := [["WASH & DRY", "COIN LAUNDRY", "LAUNDROMAT"], ["CORNER DELI", "MILL ST. GROCERY", "24H MARKET"], ["THRIFT STORE", "SECOND CHANCE CLOTHES", "TAILOR"], ["BARBER", "HAIR & NAILS", "CLEAN CUTS"],
		["RIVERSIDE BOOKS", "OLD TOWN BOOKS", "COMICS & BOOKS"], ["KILN LANE HARDWARE", "PAINT & TOOLS", "HARDWARE"], [facade.BAR, facade.BAR, facade.BAR], ["NOODLE HOUSE", "PIZZERIA", "GRILL HOUSE"], ["TRAVEL AGENCY", "TAX & NOTARY", "INSURANCE"], ["GOLD & DIAMONDS", "GOLD & DIAMONDS", "GOLD & DIAMONDS"]]
	var floors := [["floortile", Color(0.74, 0.76, 0.76)], ["floortile", Color(0.72, 0.68, 0.6)], ["oak", Color(0.75, 0.66, 0.58)], ["tiles", Color(0.85, 0.85, 0.85)], ["oldwood", Color(0.7, 0.6, 0.5)], ["garagefloor", Color(0.75, 0.74, 0.7)],
		["oldwood", Color(0.48, 0.40, 0.34)], ["tiles", Color(0.9, 0.82, 0.74)], ["carpet", Color(0.54, 0.58, 0.61)], ["tiles", Color(0.80, 0.78, 0.75)]]
	var walls := [["tiles", Color(0.95, 0.97, 0.97)], ["plaster", Color(0.85, 0.84, 0.76)], ["plaster", Color(0.72, 0.70, 0.78)], ["plaster", Color(0.62, 0.74, 0.74)], ["plaster", Color(0.50, 0.56, 0.48)], ["plaster", Color(0.80, 0.78, 0.7)],
		["veneer", Color(0.55, 0.48, 0.42)], ["plaster", Color(0.78, 0.52, 0.36)], ["plaster", Color(0.82, 0.82, 0.8)], ["plaster", Color(0.80, 0.78, 0.74)]]
	var wide := minf(b["w"] - 3.6, 9.5)
	var front := [["S", 1.0, wide], ["P", -hw + 1.05, 1.15, 2.6]]
	var back: bool = facade.covered(b, 2, hw) < 1.0
	var sides := {0: front, 1: [], 2: [["D", hw - 2.0, 1.4]] if back else [], 3: []}
	shell(sides, [[[-hw, -hd, hw, hd] + floors[kind]]], [], walls[kind], names[kind][(_shop / 9) % 3], ["ceiling", Color(0.9, 0.9, 0.88)] if kind != 6 else ["plaster", Color(0.3, 0.26, 0.22)])
	var ix := hw - T
	var iz := hd - T
	var zb := -hd + 4.2                                      # wall to the back room
	w(-99, zb, 99, zb, [[ix * 2 - 1.6, 1.4, "d"]])
	var warm := kind in [2, 4, 6, 7, 9]
	lights(-ix, zb, ix, iz, "lamp_bulb" if warm else "lamp_panel", 4.0, 0.75, 1.3)
	lights(-ix, -iz, ix, zb, "lamp_tube", 7.0, 0.7)
	# back room
	var past := 2.4 if back else 0.0                         # keep the back door free
	row("shelf_steel_frame", -ix + 1.2 + past, -iz + 0.3, -ix + 4.2 + past, -iz + 0.3, 5, 0)
	p("boxes_%d" % (kind % 3), 0.4 + past / 3, -iz + 0.5, 6)
	p("mop_bucket", ix - 0.5, -iz + 0.5, 200)
	on("extinguisher", ix - 2.8, zb + 0.08, 0, 1.1)
	var goods: String = ["duffel", "crate", "duffel", "medical", "crate", "toolbox", "ammo", "crate", "safe", "safe"][kind]
	l(goods, -ix + 0.45, zb - 1.3, 90)
	p("doormat", 1.0, iz - 0.9)
	# where you pay: x of the counter, and how far it stands from the wall behind it
	var pay: Array = [[4.4, 2.2], [], [4.3, 2.2], [4.6, 2.2], [3.4, 2.2], [ix + 0.6, 2.2], [], [4.4, 2.4], [], []][kind]
	if not pay.is_empty():
		var cx: float = -ix + pay[0]
		var cz: float = zb + pay[1]
		if kind != 7:
			p("counter", cx - 0.5, cz, 0)
			p("counter", cx + 0.5, cz, 0)
		l("register", cx + (0.35 if kind != 7 else 0.6), cz, 180, false, 1.045)
		on("card_reader", cx + (-0.2 if kind != 7 else 1.15), cz + 0.15, 0, 1.045)
	# the shop: counters stay clear of the way from the door (x = 1) to the back door (right)
	var d := iz - zb                                         # depth of the shop
	match kind:
		0:
			row("washer", -ix + 0.42, zb + 2.6, -ix + 0.42, iz - 1.4, int((d - 4.0) / 0.72) + 1, 90)
			row("washer", ix - 0.42, zb + 2.8, ix - 0.42, iz - 1.4, int((d - 4.2) / 0.72) + 1, -90)
			p("street_bench", 0.0, (zb + iz) / 2, 90)
			p("vending", -ix + 2.4, zb + 0.55, 0)
			p("laundry_basket", -ix + 1.15, zb + 3.6, 80)
			on("laundry_basket", 0.0, (zb + iz) / 2 + 0.4, 95, 0.46)
			on("wall_clock", -ix + 4.6, zb + 0.08, 0, 2.3)
			on("poster_3", -ix + 3.6, zb + 0.08, 0, 1.65)
			p("trash_bin", -ix + 0.4, zb + 0.5)
		1:
			for i in 2:
				p("gondola_%d" % i, -ix + 2.9 + i * 2.5, (zb + iz) / 2 + 0.3, 90)
			row("fridge", -ix + 1.6, zb + 0.5, -ix + 4.2, zb + 0.5, 3, 0)
			p("counter", ix - 2.0, iz - 2.0, -90)
			p("counter", ix - 2.0, iz - 3.0, -90)
			l("register", ix - 2.0, iz - 2.4, 90, false, 1.045)
			on("card_reader", ix - 2.15, iz - 3.0, -90, 1.045)
			on("gum_rack", ix - 2.15, iz - 1.75, -90, 1.045)
			p("basket_stack", -0.4, iz - 0.6)
			p("produce_stand", -ix + 1.2, iz - 0.9, 180)
			on("poster_2", -ix + 0.01, (zb + iz) / 2, 90, 1.7)
			on("wall_clock", ix - 0.01, iz - 2.5, -90, 2.3)
		2:
			for i in 3:
				p("clothes_rack", -ix + 2.0 + (i % 2) * 2.4, zb + 2.6 + i * 1.6, 90 * (i % 2))
			row("wall_shelf_2_wear", ix - 0.3, zb + 3.0, ix - 0.3, iz - 1.4, 2, -90)
			p("tall_mirror", -ix + 0.01, iz - 1.3, 90)
			p("rug_1", -1.4, iz - 2.6, 90)
			on("poster_0", -ix + 0.01, zb + 3.6, 90, 1.7)
			on("poster_2", -ix + 3.6, zb + 0.08, 0, 1.75)
			p("floor_lamp", -ix + 0.5, zb + 0.5)
		3:
			var n := 3
			for i in n:
				var z := zb + 2.8 + i * 1.9
				if z > iz - 1.2: break
				p("barber_chair", -ix + 1.9, z, -90)
				grp("stuff", 62.0)
				kit.box("mirror", Transform3D(), Vector3(-ix + 0.01, 1.0, z - 0.5), Vector3(-ix + 0.03, 2.0, z + 0.5))
				kit.box("oak", Transform3D(), Vector3(-ix, 0.8, z - 0.6), Vector3(-ix + 0.35, 0.86, z + 0.6), Color(0.6, 0.55, 0.5))
				on("toiletries", -ix + 0.18, z, 90, 0.86)
			p("waiting_seats", ix - 0.4, (zb + iz) / 2 + 0.6, -90)
			on("poster_4", ix - 0.01, (zb + iz) / 2 + 0.1, -90, 1.7)
			on("poster_1", ix - 0.01, (zb + iz) / 2 + 1.1, -90, 1.7)
			on("menu_board", -ix + 4.6, zb + 0.08, 0, 1.5)
			on("barber_pole", -ix + 6.1, zb + 0.08, 0, 1.8)
			p("trash_bin", -ix + 0.4, zb + 1.6)
		4:
			row("bookcase", -ix + 0.25, zb + 2.6, -ix + 0.25, iz - 1.0, int((d - 3.6) / 1.05) + 1, 90)
			row("bookcase", ix - 0.25, zb + 3.0, ix - 0.25, iz - 1.0, int((d - 4.0) / 1.05) + 1, -90)
			row("bookcase", -1.6, zb + 3.0, -1.6, iz - 2.4, 3, 90)
			p("table_cafe_round", 1.8, iz - 3.0)
			p("decor_books", 1.8, iz - 3.0, 30, Color.WHITE, 0.76)
			p("rug_0", 1.8, iz - 3.0)
			p("floor_lamp", 2.8, iz - 2.4)
			on("poster_0", -ix + 3.0, zb + 0.08, 0, 1.7)
			on("poster_1", -ix + 3.9, zb + 0.08, 0, 1.7)
		5:
			for i in 2:
				p("gondola_%d_tools" % (i + 1), -ix + 2.8 + i * 2.6, (zb + iz) / 2 + 0.4, 90)
			p("workbench", -ix + 3.4, zb + 0.5, 0)
			l("drill", -ix + 3.0, zb + 0.55, 0, false, 0.9)
			p("paint_cans", -ix + 0.4, iz - 1.4, 90)
			p("ladder", -ix + 0.01, zb + 2.7, 90)
			p("hand_truck", -ix + 1.4, zb + 0.6, 10)
			on("wall_clock", 0.6, zb + 0.08, 0, 2.3)
			row("wall_shelf_1_tools", ix - 0.3, zb + 3.2, ix - 0.3, iz - 1.4, 2, -90)
		6:
			row("bar_front", -ix + 2.6, zb + 2.6, -ix + 2.6, iz - 2.0, maxi(2, int(d - 4.6)), 90, Color(1, 1, 1))
			row("bottles", -ix + 0.3, zb + 3.2, -ix + 0.3, iz - 2.4, 2, 90)
			row("stool_bar_metal", -ix + 3.7, zb + 3.0, -ix + 3.7, iz - 2.4, 3, -90)
			p("table_cafe_round", ix - 1.8, iz - 2.4)
			p("chair_dining", ix - 0.9, iz - 2.4, -90)
			neon(-ix + 1.4, (zb + iz) / 2, 2.2, 0.7)
			l("register", -ix + 2.6, (zb + iz) / 2 + 0.2, -90, false, 1.1)
			on("glasses", -ix + 2.55, zb + 2.8, 90, 1.1)
			on("dartboard", -ix + 6.2, zb + 0.08, 0, 1.73)
			on("tv", -ix + 4.4, zb + 0.08, 0, 2.1)
			on("guitar", ix - 0.01, (zb + iz) / 2, -90, 2.4)
			on("poster_4", ix - 0.01, (zb + iz) / 2 + 1.2, -90, 1.7)
			if third:                                        # not as wide as the other two: two more places to sit in the middle and by the window
				p("table_cafe_round", -0.4, 1.6)
				on("table_set", -0.4, 1.6, 40, 0.747)
				p("chair_dining", -0.4, 0.65, 0)
				p("chair_dining", -0.4, 2.55, 180)
				p("chair_dining", ix - 2.7, iz - 2.4, 90)
				on("glasses", ix - 1.8, iz - 2.4, 20, 0.747)
		7:
			for i in 3:
				var q := Vector2(-ix + 2.0 + (i % 2) * 3.0, iz - 2.0 - (i / 2) * 2.4)
				p("table_cafe_round", q.x, q.y)
				on("table_set", q.x, q.y, i * 70, 0.747)
				p("chair_dining", q.x - 0.95, q.y, 90)
				p("chair_dining", q.x + 0.95, q.y, -90)
			row("counter", -ix + 2.4, zb + 2.4, -ix + 5.4, zb + 2.4, 4, 0)
			on("coffee_machine", -ix + 2.5, zb + 2.4, 180, 1.045)
			on("pastry_case", -ix + 3.6, zb + 2.44, 0, 1.045)
			on("menu_board", -ix + 5.9, zb + 0.08, 0, 1.6)
			on("poster_2", -ix + 0.01, iz - 2.6, 90, 1.7)
			on("poster_0", -ix + 0.01, iz - 1.5, 90, 1.7)
			p("kitchen", -ix + 3.6, zb + 0.35, 0)
		8:
			for i in 2:
				var x := -ix + 2.4 + i * 3.2
				p("desk", x, (zb + iz) / 2, 0)
				p("computer", x, (zb + iz) / 2 - 0.1, 180, Color.WHITE, 0.75)
				p("office_chair", x, (zb + iz) / 2 - 0.9, 15)
				p("chair_shell_stacking", x, (zb + iz) / 2 + 1.0, 180)
				on("phone", x - 0.55, (zb + iz) / 2 + 0.05, 180, 0.75)
				on("desk_lamp", x + 0.6, (zb + iz) / 2 - 0.15, 0, 0.75)
				p("rug_1", x, (zb + iz) / 2 + 0.3)
			p("water_cooler", -ix + 0.4, zb + 0.4)
			p("copier", -ix + 1.4, zb + 0.45)
			on("wall_clock", -ix + 2.6, zb + 0.08, 0, 2.3)
			on("poster_1", -ix + 3.8, zb + 0.08, 0, 1.7)
			on("poster_0", -ix + 4.8, zb + 0.08, 0, 1.7)
			p("trash_bin", -ix + 0.4, iz - 1.0)
			row("cabinet", ix - 0.35, zb + 3.0, ix - 0.35, zb + 4.4, 3, -90)
			p("plant_floor_tall", ix - 0.6, iz - 1.2)
		9:
			# glass counters in an L with the staff behind them, lit cases along the walls, the best pieces in the middle
			var n := int(d - 4.6)
			for i in n:
				p("jewelry_counter_%d" % (i % 3), -ix + 2.5, zb + 3.1 + i, 90)
			for i in 3:
				p("jewelry_counter_%d" % ((i + 1) % 3) if i != 1 else "counter", -ix + 2.7 + i, zb + 2.3)
			l("register", -ix + 3.8, zb + 2.3, 180, false, 1.045)
			on("card_reader", -ix + 3.4, zb + 2.42, 0, 1.045)
			on("jewelry_bust_0", -ix + 2.7, zb + 2.3, 40, 1.045)
			on("jewelry_bust_1", -ix + 2.5, zb + 3.1 + n * 0.5, 90, 1.045)
			for i in int((d - 3.6) / 1.55):
				p("jewelry_wall_%d" % (i % 2), -ix + 0.21, zb + 2.6 + i * 1.55, 90)
			for i in 3:
				p("jewelry_wall_%d" % ((i + 1) % 2), -ix + 1.9 + i * 1.55, zb + 0.29)
			for i in int((d - 4.6) / 1.55):
				p("jewelry_wall_%d" % (i % 2), ix - 0.21, zb + 3.9 + i * 1.55, -90)
			p("rug_0", 1.0, (zb + iz) / 2 + 0.6, 90)
			p("jewelry_pedestal", -1.6, iz - 2.2)
			p("jewelry_pedestal", 3.6, iz - 2.2)
			p("jewelry_pedestal", 3.6, zb + 3.4)
			art(2, ix - 0.01, zb + 1.9, -90)
			art(1, ix - 0.01, iz - 1.0, -90)
			p("chair_arm_modern", -ix + 3.9, (zb + iz) / 2, -90)
			p("plant_floor_tall", ix - 0.6, iz - 0.8)

	# wider shops have more in them: along the back wall, and in the middle on the right
	var x := -ix + (8.6 if kind == 7 else 7.4)
	while x < ix - 3.6:
		match kind:
			0: p("washer", x, zb + 0.44, 0)
			1: p("wall_shelf_%d" % (int(x + 20) % 2), x, zb + 0.3, 0)
			2, 5: p("wall_shelf_2_wear" if kind == 2 else "wall_shelf_1_tools", x, zb + 0.3, 0)
			4: p("bookcase", x, zb + 0.26, 0)
			6, 7:
				p("booth", x + 0.3, zb + 0.5, 0)
				p("table_cafe_round", x + 0.3, zb + 1.4)
				on("table_set", x + 0.3, zb + 1.4, x * 70, 0.747)
			8: p("bookcase", x, zb + 0.26, 0, Color(0.8, 0.75, 0.7))
			9: p("jewelry_wall_%d" % (int(x + 20) % 2), x, zb + 0.29, 0)
			3: art(int(x + 20) % 3, x + 0.6, zb + 0.08, 0)
		x += [0.72, 1.55, 1.55, 2.0, 1.05, 1.55, 2.3, 2.3, 1.05, 1.55][kind]
	x = 3.6
	while x < ix - 3.3:
		var z := (zb + iz) / 2 + 0.4
		match kind:
			0: p("street_bench", x, z, 90)
			1, 5: p("gondola_%d%s" % [int(x) % 3, "_tools" if kind == 5 else ""], x, z, 90)
			2: p("clothes_rack", x, z, 90)
			3:
				p("barber_chair", x, z, 180)
				p("rug_2", x, z)
			4:
				for s: float in [-1.0, 1.0]:
					row("bookcase", x + 0.19 * s, z - 0.5, x + 0.19 * s, z + 0.5, 2, 90 * s)
			6, 7:
				p("table_cafe_round", x, z)
				on("glasses" if kind == 6 else "table_set", x, z, x * 50, 0.747)
				for s: float in [-1.0, 1.0]:
					p("chair_dining", x + 0.85 * s, z, -90 * s)
			8:
				p("table_coffee_rect", x, z)
				p("chair_lounge_midcentury", x, z - 1.4, 0)
				p("chair_lounge_midcentury", x, z + 1.4, 180)
				p("rug_0", x, z, 90)
		x += 3.0


# ---------------------------------------------------------------- open buildings: the parking garage and the building site
func _open(levels: int, high: float, stairs: Array, holes: Array, edge: float, slab_m: Array, col_step: Vector2, roof: bool) -> void:
	var hw: float = b["w"] / 2
	var hd: float = b["d"] / 2
	kit.indoors(Vector3(-hw - 1, 0, -hd - 1), Vector3(hw + 1, high * levels + (0.5 if roof else 3.0), hd + 1))
	wm = ["slab", Color(0.8, 0.8, 0.78)]
	for i in levels + (1 if roof else 0):
		f = i
		y = high * i
		top = y + high - 0.3
		var fl := [[-hw, -hd, hw, hd]]
		var ce := [[-hw, -hd, hw, hd]]
		for s: Array in stairs:
			if i > s[3] and i <= s[4]: fl = cut(fl, hole(s, high))
			if i >= s[3] and i < s[4]: ce = cut(ce, hole(s, high))
		for h: Array in holes:
			if h[4] == i: fl = cut(fl, h)
			if h[4] == i + 1: ce = cut(ce, h)
		grp("floor", 0.0)
		for q: Array in fl:
			kit.quad(slab_m[0], Vector3(q[0], y + 0.012, q[3]), Vector3(q[2], y + 0.012, q[3]), Vector3(q[2], y + 0.012, q[1]), Vector3(q[0], y + 0.012, q[1]), (slab_m[1] as Color).srgb_to_linear())
			if i > 0:
				kit.solid(Transform3D(), Vector3(q[0], y - 0.3, q[1]), Vector3(q[2], y, q[3]))
				kit.box("slab", Transform3D(), Vector3(q[0], y - 0.3, q[1]), Vector3(q[2], y + 0.012, q[3]), Color(0.8, 0.8, 0.77), "ud")
		if i < levels - (0 if roof else 1):
			for q: Array in ce:
				kit.quad("slab", Vector3(q[0], top, q[1]), Vector3(q[2], top, q[1]), Vector3(q[2], top, q[3]), Vector3(q[0], top, q[3]), Color(0.42, 0.42, 0.40))
			var nx := roundi((hw * 2 - 1.0) / col_step.x)
			var nz := roundi((hd * 2 - 1.0) / col_step.y)
			for a in nx + 1:
				for c in nz + 1:
					var x := -hw + 0.5 + (hw * 2 - 1.0) * a / nx
					var z := -hd + 0.5 + (hd * 2 - 1.0) * c / nz
					var free := true
					for h: Array in holes:
						if h[4] in [i, i + 1] and x > h[0] - 0.4 and x < h[2] + 0.4 and z > h[1] - 0.4 and z < h[3] + 0.4: free = false
					for s: Array in stairs:
						var h := hole(s, high)
						if x > h[0] - 0.4 and x < h[2] + 0.4 and z > h[1] - 2.0 and z < h[3] + 2.0: free = false
					if free:
						kit.box("slab", Transform3D(), Vector3(x - 0.27, y, z - 0.27), Vector3(x + 0.27, top, z + 0.27), Color(0.85, 0.85, 0.82), "ud")
						kit.solid(Transform3D(), Vector3(x - 0.27, y, z - 0.27), Vector3(x + 0.27, top, z + 0.27))
		for s: Array in stairs:
			if i >= s[3] and i < s[4]: stair(s, y, y + high, "slab", false)
			elif i == s[4]: stair_end(s, high, false)
		if edge > 0.0 and i > 0:
			for q in [[Vector3(-hw, 0, hd - 0.15), Vector3(hw, 0, hd - 0.15)], [Vector3(-hw, 0, -hd + 0.15), Vector3(hw, 0, -hd + 0.15)], [Vector3(-hw + 0.15, 0, -hd), Vector3(-hw + 0.15, 0, hd)], [Vector3(hw - 0.15, 0, -hd), Vector3(hw - 0.15, 0, hd)]]:
				var d: Vector3 = (q[1] - q[0]).normalized()
				kit.wall("slab", Transform3D(Basis(d, Vector3.UP, d.cross(Vector3.UP)), Vector3(0, y, 0)), Vector3((q[0] as Vector3).dot(d), -0.3, (q[0] as Vector3).dot(d.cross(Vector3.UP)) - 0.12), Vector3((q[1] as Vector3).dot(d), edge, (q[0] as Vector3).dot(d.cross(Vector3.UP)) + 0.12), Color(0.86, 0.85, 0.80))
	f = 0


func drive(x0: float, x1: float, z0: float, z1: float, y0: float, y1: float) -> void:       # a ramp for cars
	kit.group(b["name"] + "_floor", 0.0)
	kit.quad("garagefloor", Vector3(x0, y0 if z0 > z1 else y1, maxf(z0, z1)), Vector3(x1, y0 if z0 > z1 else y1, maxf(z0, z1)), Vector3(x1, y1 if z0 > z1 else y0, minf(z0, z1)), Vector3(x0, y1 if z0 > z1 else y0, minf(z0, z1)), Color(0.45, 0.45, 0.44))
	kit.quad("slab", Vector3(x0, (y1 if z0 > z1 else y0) - 0.3, minf(z0, z1)), Vector3(x1, (y1 if z0 > z1 else y0) - 0.3, minf(z0, z1)), Vector3(x1, (y0 if z0 > z1 else y1) - 0.3, maxf(z0, z1)), Vector3(x0, (y0 if z0 > z1 else y1) - 0.3, maxf(z0, z1)), Color(0.4, 0.4, 0.38))
	var pts := PackedVector3Array()
	for x: float in [x0, x1]:
		pts.append_array([Vector3(x, y0, z0), Vector3(x, y1, z1), Vector3(x, y0 - 0.3, z0), Vector3(x, y1 - 0.3, z1)])
	kit.slope(pts)
	for x: float in [x0 + 0.1, x1 - 0.1]:                     # low walls along it
		var a := Vector3(x, y0, z0)
		var e := Vector3(x, y1, z1)
		for s: float in [-0.1, 0.1]:
			var lo := [a + Vector3(s, 0, 0), e + Vector3(s, 0, 0)]
			if (s < 0) == (z0 > z1): lo.reverse()
			kit.quad("slab", lo[0] - Vector3(0, 0.3, 0), lo[1] - Vector3(0, 0.3, 0), lo[1] + Vector3(0, 0.9, 0), lo[0] + Vector3(0, 0.9, 0), Color(0.6, 0.6, 0.56))
		for o: Array in [[a, signf(z0 - z1)], [e, signf(z1 - z0)]]:         # its two ends
			var r := Vector3(0.1 * o[1], 0, 0)
			kit.quad("slab", o[0] - r - Vector3(0, 0.3, 0), o[0] + r - Vector3(0, 0.3, 0), o[0] + r + Vector3(0, 0.9, 0), o[0] - r + Vector3(0, 0.9, 0), Color(0.6, 0.6, 0.56))
		var t := [a + Vector3(0, 0.9, 0), e + Vector3(0, 0.9, 0)]
		if z0 < z1: t.reverse()
		kit.quad("slab", t[0] + Vector3(-0.1, 0, 0), t[0] + Vector3(0.1, 0, 0), t[1] + Vector3(0.1, 0, 0), t[1] + Vector3(-0.1, 0, 0), Color(0.6, 0.6, 0.56))


func garage() -> void:
	b["enter"] = 0
	var H := 3.2
	# up on the right, then on the left
	_open(2, H, [[-17.0, -11.4, -1.0, 0, 2]], [[14.6, -7.0, 20.6, 11.0, 1], [-20.6, -7.0, -14.6, 11.0, 2]], 1.05, ["garagefloor", Color(0.72, 0.72, 0.70)], Vector2(8.2, 8.2), true)
	drive(14.6, 20.6, 11.0, -7.0, 0.0, H)
	drive(-20.6, -14.6, 11.0, -7.0, H, H * 2)
	for i in 3:
		f = i
		y = H * i
		top = y + H - 0.3
		for r in 2:
			for k in 9:
				var x := -10.6 + k * 2.65
				var z := 12.6 if r == 0 else -13.6
				grp("floor", 0.0)
				kit.box("plaster", Transform3D(), Vector3(x - 1.37, y + 0.013, z - 2.5), Vector3(x - 1.27, y + 0.016, z + 2.5), Color(0.85, 0.85, 0.8), "dlrfb")
				if rng.randf() < 0.42 and not (i == 0 and r == 0):
					car_in(["car_sedan", "car_hatch", "car_suv", "car_van"][rng.randi() % (4 if i == 0 else 3)], x, z, 0 if rng.randf() < 0.5 else 180)
		if i < 2:
			for x: float in [-8.0, 0.0, 8.0]:
				for z: float in [-10.0, 0.0, 10.0]:
					if rng.randf() < 0.7:
						p("lamp_tube", x, z, 0, Color.WHITE, top - y)
						kit.lamp(Vector3(x, top - 0.3, z), 1.8, true, 10.0)
	f = 0
	y = 0
	l("toolbox", 20.4, -15.6, -90)
	p("workbench", 17.4, -16.2)
	l("drill", 17.0, -16.15, 0, false, 0.9)
	p("paint_cans", 15.6, -16.3)
	p("tires", 19.0, -16.1)
	l("crate", -20.4, -15.6, 90)
	f = 1
	y = H
	l("duffel", 20.4, -14.6, -90)
	f = 2
	y = H * 2
	l("crate", 20.3, 15.4, -90)
	l("ammo", 20.3, -15.4, -90, true)
	f = 0
	y = 0
	kit.room = -1
	kit.group("garage_sign", 260.0)
	kit.box("slab", Transform3D(), Vector3(-21, 2.9, 16.9), Vector3(21, 3.25, 17.02), Color(0.85, 0.84, 0.8))
	kit.words("glow_white", Transform3D(Basis(), Vector3(4, 4.0, 17.02)), "PARKING", 0.8, 0.05)
	kit.words("neon_green", Transform3D(Basis(), Vector3(17.5, 2.55, 16.8)), "OPEN", 0.3, 0.03)


func construction() -> void:
	b["enter"] = 0
	var H := 3.6
	_open(5, H, [[-1.75, -4.0, -1.0, 0, 4]], [[5.5, 3.0, 11.0, 8.5, 2], [5.5, 3.0, 11.0, 8.5, 3]], 0.0, ["concrete", Color(0.95, 0.94, 0.9)], Vector2(5.0, 5.0), false)
	for i in 5:
		f = i
		y = H * i
		top = y + H - 0.3
		if i > 0:                                            # boards and rails at the edges
			for q in [[-16, 12.9, 16, 12.9], [-16, -12.9, 16, -12.9], [-15.9, -13, -15.9, 13], [15.9, -13, 15.9, 13]]:
				rail(q[0], q[1], q[2], q[3], Color(0.55, 0.42, 0.10))
			if i in [2, 3]:
				for q in [[5.4, 2.9, 11.1, 2.9], [5.4, 8.6, 11.1, 8.6], [5.4, 2.9, 5.4, 8.6], [11.1, 2.9, 11.1, 8.6]]:
					rail(q[0], q[1], q[2], q[3], Color(0.55, 0.42, 0.10))
		if i < 4:                                            # some brick walls are already up
			var br := ["brick", Color(1, 0.95, 0.9)]
			w(-15.6, -8.0, -6.0, -8.0, [[4.5, 1.5, ""]], 0.22, br)
			if i < 3: w(4.0, -7.0, 15.6, -7.0, [[7.0, 1.6, ""]], 0.22, br)
			if i < 2: w(-6.0, 4.0, -6.0, 12.6, [[4.0, 1.6, ""]], 0.22, br)
		for k in 3:
			p(["brick_stack", "pallet", "boxes_1", "cement_mixer", "crate_wood", "pallet_broken"][(k + i * 2) % 6], [-12.0, 7.0, 13.0][k], [3.0, -3.2, 10.8][k] , rng.randf() * 90)
		if i < 4 and i != 1:
			for x: float in [-9.0, 9.0]:
				p("lamp_bulb", x, 0.0, 0, Color.WHITE, top - y)
				kit.lamp(Vector3(x, top - 0.8, 0.0), 1.8, false, 10.0)
		if i in [1, 3]:                                      # a bench to work at
			p("workbench", -11.0, -12.2)
			l("drill", -11.4, -12.15, 0, false, 0.9)
			p("paint_cans", -8.8, -12.3)
		if i < 4:
			p("ladder", -7.0, -7.88)
		if i == 4:                                           # starter bars for the next columns
			for x: float in [-15.0, -5.0, 5.0, 15.0]:
				for z: float in [-12.0, 0.0, 12.0]:
					for e in [Vector2(-0.15, -0.15), Vector2(0.15, -0.15), Vector2(0.15, 0.15), Vector2(-0.15, 0.15)]:
						grp("stuff", 90.0)
						kit.rod("steel", Transform3D(), Vector3(x + e.x, y, z + e.y), Vector3(x + e.x, y + 1.2, z + e.y), 0.012, -1, Color(0.3, 0.14, 0.07), 5)
			p("rebar", 9.0, -4.0, 80)
	for q in [[0, "toolbox", -15.0, -11.6, 90, false], [1, "toolbox", 15.0, -11.4, -90, false], [2, "crate", -15.0, -11.6, 90, false], [3, "ammo", -15.0, 10.6, 90, false], [4, "crate", 0.0, 11.9, 180, true], [4, "duffel", -15.0, -10.0, 90, true]]:
		f = q[0]
		y = H * f
		l(q[1], q[2], q[3], q[4], q[5])
	f = 0
	y = 0
	kit.room = -1
	# scaffolding on the street side, a crane, and the yard
	kit.group("construction_out", 150.0)
	for i in 7:
		for k in 5:
			kit.put("scaffold", kit.at(-14.4 + i * 2.4, k * 2.0, 14.0))
	kit.solid(Transform3D(), Vector3(-15.6, 0, 13.5), Vector3(1.2, 10, 14.5), false)
	kit.group("crane", 0.0)
	var yel := Color(0.62, 0.42, 0.06)
	var c := Vector3(23.0, 0, -6.0)
	var lattice := func(a: Vector3, e: Vector3, r: float, n: int) -> void:
		var d := (e - a).normalized()
		var u := d.cross(Vector3.UP if absf(d.y) < 0.9 else Vector3.RIGHT).normalized()
		var v := u.cross(d)
		var corner := [u * r + v * r, -u * r + v * r, -u * r - v * r, u * r - v * r]
		for k in 4:
			kit.rod("steel", Transform3D(), a + corner[k], e + corner[k], 0.07, -1, yel, 5, false)
			for i in n:
				var s := a.lerp(e, float(i) / n)
				var g := a.lerp(e, float(i + 1) / n)
				kit.rod("steel", Transform3D(), s + corner[k], g + corner[(k + 1) % 4], 0.035, -1, yel, 4, false)
	lattice.call(c, c + Vector3(0, 34, 0), 0.75, 20)
	var j := c + Vector3(0, 34.6, 0)
	var dir := Vector3(-0.92, 0, 0.39).normalized()
	lattice.call(j, j + dir * 36, 0.55, 24)
	lattice.call(j, j - dir * 11, 0.55, 8)
	kit.box("concrete", Transform3D(Basis(Vector3.UP, atan2(-dir.z, dir.x)), j - dir * 10), Vector3(-1.2, -2.6, -0.8), Vector3(1.2, -0.4, 0.8), Color(0.8, 0.8, 0.78))
	kit.soft("steel", Transform3D(), j + Vector3(-0.9, -0.6, 0.9), j + Vector3(0.9, 1.5, 2.6), Color(0.7, 0.7, 0.68), 0.05)
	kit.rod("steel", Transform3D(), j + Vector3(0, 0, 0), j + Vector3(0, 6, 0), 0.12, -1, yel, 6)
	kit.rod("steel", Transform3D(), j + Vector3(0, 6, 0), j + dir * 24 + Vector3(0, 0.5, 0), 0.03, -1, Color(0.2, 0.2, 0.2), 5)
	kit.rod("steel", Transform3D(), j + Vector3(0, 6, 0), j - dir * 10 + Vector3(0, 0.5, 0), 0.03, -1, Color(0.2, 0.2, 0.2), 5)
	kit.rod("steel", Transform3D(), j + dir * 27 - Vector3(0, 0.5, 0), j + dir * 27 - Vector3(0, 13, 0), 0.03, -1, Color(0.2, 0.2, 0.2), 5)
	kit.box("neon_red", Transform3D(), j + Vector3(-0.1, 6.0, -0.1), j + Vector3(0.1, 6.25, 0.1))
	kit.box("concrete", Transform3D(), c + Vector3(-2.4, 0, -2.4), c + Vector3(2.4, 0.5, 2.4), Color(0.9, 0.9, 0.88))
	kit.solid(Transform3D(), c + Vector3(-2.4, 0, -2.4), c + Vector3(2.4, 0.5, 2.4))
	kit.solid(Transform3D(), c + Vector3(-0.9, 0, -0.9), c + Vector3(0.9, 14, 0.9), false)


# ---------------------------------------------------------------- around the big places
func outside() -> void:
	kit.body("Yards")
	f = 0
	var here := func(name: String) -> Transform3D:
		for q: Dictionary in plan["buildings"]:
			if q["name"] == name:
				return facade.frame_of(q)
		return Transform3D()
	var put := func(from: Transform3D, name: String, x: float, z: float, turn := 0.0) -> void:
		ground.small(name, from * kit.at(x, 0, z, turn))
	var spot := func(from: Transform3D, kind: String, x: float, z: float, turn := 0.0, rich := false) -> void:
		loot.append([from * kit.at(x, 0, z, turn), kind, rich])
	# the gas station: a canopy with lights, two rows of pumps
	var g: Transform3D = here.call("minimart")
	kit.group("gas", 220.0)
	kit.soft("steel", g, Vector3(-9.0, 4.7, 9.5), Vector3(9.0, 5.35, 18.5), Color(0.75, 0.75, 0.72), 0.03)
	kit.box("neon_red", g, Vector3(-9.02, 4.85, 9.48), Vector3(9.02, 4.98, 18.52), Color.WHITE, "ud")
	kit.solid(g, Vector3(-9, 4.7, 9.5), Vector3(9, 5.35, 18.5))
	kit.words("neon_red", g * Transform3D(Basis(), Vector3(0, 5.05, 18.53)), "GAS N GO", 0.4, 0.03)
	for x: float in [-5.6, 5.6]:
		kit.box("steel", g, Vector3(x - 0.2, 0, 13.8), Vector3(x + 0.2, 4.7, 14.2), Color(0.7, 0.7, 0.68))
		kit.solid(g, Vector3(x - 0.2, 0, 13.8), Vector3(x + 0.2, 4.7, 14.2))
		kit.box("sidewalk", g, Vector3(x - 0.8, 0, 11.2), Vector3(x + 0.8, 0.15, 16.8), Color(0.9, 0.9, 0.88), "d")
		for z: float in [12.2, 15.8]:
			ground.small("gas_pump", g * kit.at(x, 0.15, z, 90))
		kit.group("gas", 220.0)
	for x: float in [-6.0, 0.0, 6.0]:
		for z: float in [11.6, 16.4]:
			kit.box("glow_white", g, Vector3(x - 0.5, 4.68, z - 0.3), Vector3(x + 0.5, 4.70, z + 0.3))
		kit.enter(g)
		kit.room = -1
		real_light(Vector3(x, 4.2, 14.0), Color(0.86, 0.94, 1.0), 4.0, 12.0)
		kit.enter(Transform3D())
	ground.car(g * kit.at(-2.6, 0, 13.6, 5), "car_suv")
	ground.car(g * kit.at(8.2, 0, 12.4, 184), "car_sedan")
	# alleys behind the big places: dumpsters, pallets, containers
	var m: Transform3D = here.call("supermarket")
	put.call(m, "dumpster", -8.0, -16.4, 180)
	put.call(m, "dumpster", -5.6, -16.4, 180)
	put.call(m, "pallet", 2.0, -17.6, 20)
	put.call(m, "container_green", 18.0, -20.6, 4)
	spot.call(m, "crate", 13.9, -20.4, -90)
	var h: Transform3D = here.call("hospital")
	# ambulances: one at the door, and three in a row left of it, backed up to the wall. On the right is a side door
	ground.rng.randi()                  # a van with a color of its own stood here: the same dice for everything after it
	ground.car(h * kit.at(-4.8, 0, 16.0, 94), "car_ambulance")
	for x: float in [-19.0, -15.9, -12.8]:
		ground.car(h * kit.at(x, 0, 16.7, 0), "car_ambulance")
	put.call(h, "barrier_a", -9.0, 16.2, 12)
	put.call(h, "barrier_b", 6.6, 17.0, -8)
	spot.call(h, "medical", -8.0, 13.8, 0)
	var q: Transform3D = here.call("police")
	for x: float in [-15.0, -9.0, 10.0, 16.0]:
		put.call(q, "jersey", x, 18.6, 4)
	ground.car(q * kit.at(12.8, 0, 21.6, 70), "car_suv")
	ground.car(q * kit.at(-12.0, 0, 21.0, 112), "car_sedan")
	spot.call(q, "ammo", 8.6, 14.9, 0, true)
	put.call(q, "trash_a", 9.0, -15.0, 10)
	var e: Transform3D = here.call("bank")
	ground.car(e * kit.at(-6.0, 0, 21.0, 80), "car_van")
	for x: float in [-12.0, -8.4, 8.4, 12.0]:
		put.call(e, "planter", x, 17.2)
	spot.call(e, "duffel", 9.4, 14.9, 0, true)
	var c: Transform3D = here.call("club")
	put.call(c, "dumpster", -12.0, -14.6, 180)
	for x: float in [-9.4, 7.4]:
		put.call(c, "planter", x, 14.4)
	# where you line up: along the wall to the left of the door, then in under the canopy; the way out is on the right
	for x: float in [-7.3, -5.6, -3.9, -2.2]:
		put.call(c, "velvet_rope", x, 14.75)
	put.call(c, "velvet_post", -0.5, 14.75)
	for x: float in [0.2, 4.0]:
		put.call(c, "velvet_rope", x, 17.9, 90)
		put.call(c, "velvet_post", x, 16.2)
	# the parking lot starts right here: no car gets closer than this
	for i in 12:
		put.call(c, "bollard_steel", -6.7 + i * 1.6, 19.4)
	for x: float in [-7.6, 11.8]:
		for z: float in [18.0, 16.4]:
			put.call(c, "bollard_steel", x, z)
	spot.call(c, "duffel", 14.0, 14.0, 0, true)
	var r: Transform3D = here.call("warehouse")
	put.call(r, "pallet", 0.6, 13.6, 10)
	put.call(r, "pallet_broken", 1.2, 14.8, 50)
	spot.call(r, "crate", 1.0, 12.7, 0)
	# the building site's yard
	var y2: Transform3D = here.call("construction")
	for i in 3:
		put.call(y2, "brick_stack", -24.0 + i * 1.6, -14.0, 5)
	put.call(y2, "container_red", 26.0, 12.0, 90)
	put.call(y2, "sandpile", -24.0, 6.0)
	put.call(y2, "rebar", -20.0, -20.0, 85)
	put.call(y2, "cement_mixer", -21.0, 3.0, 40)
	put.call(y2, "cinder", -20.0, 8.0, 20)
	put.call(y2, "barrel", 22.0, 6.0)
	spot.call(y2, "toolbox", 24.4, 12.0, -90)
	# containers and wrecks where squads arrive, for cover
	var sp: Array = plan["spawns"]
	for i in sp.size():
		var a := Vector2(sp[i][0], sp[i][1])
		var turn := rng.randf() * 360
		var off := a.direction_to(Vector2.ZERO) * 6.5
		var name: String = ["container_red", "container_green", "dumpster", "jersey"][i % 4]
		if free_at(a + off, 4.0):
			ground.small(name, kit.at(a.x + off.x, ground.UP, a.y + off.y, turn))
	# lamps on the squares, yards and parking lots
	for n: String in plan["lots"]:
		var shape := PackedVector2Array()
		for q2: Array in plan["lots"][n]["shape"]:
			shape.append(Vector2(q2[0], q2[1]))
		var box := Rect2(shape[0], Vector2.ZERO)
		for q2 in shape:
			box = box.expand(q2)
		var inside: Array = Geometry2D.offset_polygon(shape, -1.6)
		var nx := maxi(1, roundi(box.size.x / 19.0))
		var nz := maxi(1, roundi(box.size.y / 19.0))
		for i in nx * nz:
			var mid := box.position + box.size * Vector2((i % nx + 0.5) / nx, (i / nx + 0.5) / nz)
			for k in 40:                                    # the nearest free place to where it should be
				var a := mid + Vector2.from_angle(k * 2.4) * sqrt(k) * 1.1
				if inside.any(func(s): return Geometry2D.is_point_in_polygon(a, s)) and free_at(a, 1.0) and not on_road(a, 1.0) and ground.put_down.all(func(o): return o[0].distance_to(a) > o[1]):
					var t2: Transform3D = kit.at(a.x, ground.UP, a.y, rng.randf() * 360.0)
					ground.small("canal_lamp", t2, 170.0)
					real_light(t2 * Vector3(0, 3.5, 0), Color(1.0, 0.76, 0.48), 3.6, 13.0)
					break
	# lamps along the canal, so nobody walks into it
	var line: Array = plan["canal"]["line"]
	var next := 0.0
	for i in line.size() - 1:
		if line[i][1] < next - 200 or absf(line[i][1]) > 190:
			continue
		next = line[i][1] + 200 + 27
		var d := Vector2(line[i + 1][0] - line[i][0], line[i + 1][1] - line[i][1]).normalized()
		for s: float in [-1.0, 1.0]:
			var a := Vector2(line[i][0], line[i][1]) + Vector2(-d.y, d.x) * s * 10.9
			if free_at(a, 0.8) and not on_road(a, 2.0):
				var t: Transform3D = kit.at(a.x, ground.UP, a.y, rad_to_deg(atan2(-(-d.y) * s, -d.x * s)))
				ground.small("canal_lamp", t, 170.0)
				real_light(t * Vector3(0, 3.5, 0), Color(1.0, 0.74, 0.45), 3.2, 11.0)


func free_at(p2: Vector2, r: float) -> bool:
	for q: Dictionary in plan["buildings"]:
		var v: Vector3 = facade.frame_of(q).affine_inverse() * Vector3(p2.x, 0, p2.y)
		if absf(v.x) < q["w"] / 2 + r and absf(v.z) < q["d"] / 2 + r:
			return false
	return true


func on_road(p2: Vector2, r: float) -> bool:
	for n in plan["roads"]:
		var li: Array = plan["roads"][n]["line"]
		for i in li.size() - 1:
			if Geometry2D.get_closest_point_to_segment(p2, Vector2(li[i][0], li[i][1]), Vector2(li[i + 1][0], li[i + 1][1])).distance_to(p2) < plan["roads"][n]["width"] / 2.0 + r:
				return true
	return false
