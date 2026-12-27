extends RefCounted
## Streets, sidewalks, yards, the canal with its bridges, and what stands along them. Flat shapes come from ground.py.

const BED := -3.4                  # the canal's floor
const WATER := -3.12
const UP := 0.15                   # sidewalks lie this much above the road

var kit: RefCounted
var facade: RefCounted
var plan: Dictionary
var flat: Dictionary
var rng: RandomNumberGenerator


func setup(k: RefCounted, f: RefCounted, p: Dictionary) -> void:
	kit = k
	facade = f
	plan = p
	rng = kit.rng
	flat = JSON.parse_string(FileAccess.get_file_as_string("res://tools/city/ground.json"))


func build() -> void:
	kit.enter(Transform3D())
	kit.body("Ground")
	_land()
	_curbs()
	_canal()
	_paint()
	_along()
	_edge()


## Triangles seen from above, cut up into squares of 60 m so far away parts needn't be drawn.
func _tiles(m: String, t: Array, y: float, col: Color, name := "ground") -> void:
	for i in range(0, t.size(), 6):
		var a := Vector3(t[i], y, t[i + 1])
		var b := Vector3(t[i + 2], y, t[i + 3])
		var c := Vector3(t[i + 4], y, t[i + 5])
		var mid := (a + b + c) / 3.0
		kit.group("%s_%d_%d" % [name, floori(mid.x / 80.0), floori(mid.z / 80.0)], 0.0, false)
		kit.tri(m, a, b, c, col)


func _trimesh(t: Array, y: float) -> void:
	var f := PackedVector3Array()
	for i in range(0, t.size(), 6):
		f.append_array([Vector3(t[i], y, t[i + 1]), Vector3(t[i + 4], y, t[i + 5]), Vector3(t[i + 2], y, t[i + 3])])
	_faces(f)


func _faces(f: PackedVector3Array) -> void:
	var cs := CollisionShape3D.new()
	var sh := ConcavePolygonShape3D.new()
	sh.set_faces(f)
	cs.shape = sh
	kit._body.add_child(cs)
	cs.owner = kit.root


func _land() -> void:
	# a second ground just below: where many small pieces meet, hairline cracks would show the sky
	_tiles("asphalt", flat["road"], -0.03, Color(0.92, 0.92, 0.95, 0.45), "below")
	_tiles("asphalt", flat["land"], UP - 0.03, Color(0.92, 0.92, 0.95, 0.6), "below")
	_tiles("asphalt", flat["road"], 0.0, Color(0.92, 0.92, 0.95, 0.45))
	_tiles("asphalt", flat["bridge"], 0.0, Color(0.92, 0.92, 0.95, 0.5))
	# not at exactly the same height: their edges overlap by a hair in Unity's simpler copy, and would flicker there
	_tiles("asphalt", flat["flat"]["asphalt"], UP - 0.003, Color(1.05, 1.03, 1.0, 0.6))
	_tiles("paving", flat["flat"]["paving"], UP - 0.0015, Color(1, 1, 1, 0.85))
	_tiles("dirt", flat["flat"]["dirt"], UP - 0.0075, Color(0.9, 0.86, 0.8, 0.7))
	_tiles("sidewalk", flat["flat"]["sidewalk"], UP, Color(0.92, 0.91, 0.90, 0.8))
	_tiles("grass", flat["flat"]["grass"], UP - 0.006, Color(1, 1, 1, 1))
	_tiles("asphalt", flat["flat"]["yard"], UP - 0.0045, Color(1.25, 1.2, 1.12, 0.8))
	_trimesh(flat["land"], UP)
	_trimesh(flat["road"], 0.0)
	_trimesh(flat["bridge"], 0.0)


func _curbs() -> void:
	var f := PackedVector3Array()
	var c := Color(0.86, 0.86, 0.84)
	for line: Array in flat["curbs"]:
		_strip(line, [[0.0, 0.0], [0.02, 0.13], [0.05, UP + 0.002], [0.34, UP + 0.002]], "limestone", c)
		_ramp(line, 0.42, f)
	for line: Array in flat["ramps"]:      # where cars drive on: a slope instead of a curb
		_strip(line, [[-0.55, 0.004], [0.05, UP + 0.002], [0.34, UP + 0.002]], "limestone", c * 0.9)
		_ramp(line, 0.55, f)
	_faces(f)


## A long outline along a line. The road is on the line's left; shape = [[how far to the right, height], ...].
func _strip(line: Array, shape: Array, m: String, col: Color) -> void:
	var n := line.size()
	for i in n - 1:
		var a := Vector3(line[i][0], 0, line[i][1])
		var b := Vector3(line[i + 1][0], 0, line[i + 1][1])
		var na := _side(line, i)
		var nb := _side(line, i + 1)
		var mid := (a + b) / 2.0
		kit.group("ground_%d_%d" % [floori(mid.x / 80.0), floori(mid.z / 80.0)], 0.0, false)
		for k in shape.size() - 1:
			var p: Array = shape[k]
			var q: Array = shape[k + 1]
			kit.quad(m, b + nb * p[0] + Vector3(0, p[1], 0), a + na * p[0] + Vector3(0, p[1], 0), a + na * q[0] + Vector3(0, q[1], 0), b + nb * q[0] + Vector3(0, q[1], 0), col.srgb_to_linear())


func _side(line: Array, i: int) -> Vector3:
	var a: Array = line[maxi(i - 1, 0)]
	var b: Array = line[mini(i + 1, line.size() - 1)]
	var d := Vector3(b[0] - a[0], 0, b[1] - a[1]).normalized()
	return d.cross(Vector3.UP)


func _ramp(line: Array, wide: float, f: PackedVector3Array) -> void:
	for i in line.size() - 1:
		var a := Vector3(line[i][0], 0, line[i][1])
		var b := Vector3(line[i + 1][0], 0, line[i + 1][1])
		var a0 := a - _side(line, i) * wide
		var b0 := b - _side(line, i + 1) * wide
		a.y = UP
		b.y = UP
		f.append_array([a0, a, b, a0, b, b0])


func _canal() -> void:
	_tiles("concrete", flat["canal_bed"], BED, Color(0.62, 0.62, 0.56, 0.3), "canal")
	_trimesh(flat["canal_bed"], BED)
	var f := PackedVector3Array()
	var left: Array = plan["canal"]["line"]
	for t in flat["canal_bed"].size() / 6:
		var i: int = t * 6
		var q: Array = flat["canal_bed"].slice(i, i + 6)
		kit.group("canal_water", 0.0, false)
		kit.tri("water", Vector3(q[0], WATER, q[1]), Vector3(q[2], WATER, q[3]), Vector3(q[4], WATER, q[5]))
	# the walls go on under the bridges
	var stairs := _stairs()
	for s in 2:
		var line := []
		for p: Array in left:
			line.append(p)
		var edge := []
		for i in line.size():
			var n: Vector3 = _side(line, i) * (float(plan["canal"]["width"]) / 2.0) * (-1.0 if s == 0 else 1.0)
			edge.append([line[i][0] + n.x, line[i][1] + n.z])
		if s == 0:
			edge.reverse()
		_strip(edge, [[0.0, BED], [0.0, -0.18], [-0.12, -0.18], [-0.12, UP + 0.06], [0.42, UP + 0.06], [0.42, UP]], "slab", Color(0.85, 0.84, 0.78))
		for i in edge.size() - 1:
			var a := Vector3(edge[i][0], BED, edge[i][1])
			var b := Vector3(edge[i + 1][0], BED, edge[i + 1][1])
			f.append_array([a, a + Vector3(0, -BED + UP, 0), b + Vector3(0, -BED + UP, 0), a, b + Vector3(0, -BED + UP, 0), b])
	_faces(f)
	# railings, except where you go down
	for s: Array in flat["canal_sides"]:
		for line: Array in s:
			_railing(line, stairs)
	# bridges: a deck, and a stone wall on each side
	for line: Array in flat["bridge_edges"]:
		if line.size() < 2:
			continue
		var a := Vector3(line[0][0], 0, line[0][1])
		var b := Vector3(line[-1][0], 0, line[-1][1])
		if a.distance_to(b) < 6:
			continue
		for i in line.size() - 1:
			var p := Vector3(line[i][0], 0, line[i][1])
			var q := Vector3(line[i + 1][0], 0, line[i + 1][1])
			var t := _along_line(p, q)
			var long := p.distance_to(q)
			var bz := 0.0
			kit.group("bridges")
			kit.wall("limestone", t, Vector3(-0.02, -1.0, -0.2), Vector3(long + 0.02, 0.98, 0.2), Color(0.86, 0.84, 0.78))
			kit.box("limestone", t, Vector3(-0.02, 0.98, -0.28), Vector3(long + 0.02, 1.1, 0.28), Color(0.92, 0.9, 0.85))
			kit.box("limestone", t, Vector3(-0.02, -0.25, -0.27), Vector3(long + 0.02, -0.08, 0.27), Color(0.9, 0.88, 0.82))
		for p: Vector3 in [a, b]:
			var t := _along_line(a, b)
			t.origin = p
			kit.wall("limestone", t, Vector3(-0.38, -1.0, -0.38), Vector3(0.38, 1.35, 0.38), Color(0.88, 0.86, 0.80))
			kit.box("limestone", t, Vector3(-0.46, 1.35, -0.46), Vector3(0.46, 1.5, 0.46), Color(0.92, 0.9, 0.85))
	for i in range(0, flat["bridge"].size(), 6):       # the underside
		var q: Array = flat["bridge"]
		kit.group("bridges")
		kit.tri("slab", Vector3(q[i], -0.8, q[i + 1]), Vector3(q[i + 4], -0.8, q[i + 5]), Vector3(q[i + 2], -0.8, q[i + 3]), Color(0.7, 0.7, 0.66))
	var cf := PackedVector3Array()
	for i in range(0, flat["bridge"].size(), 6):
		var q: Array = flat["bridge"]
		cf.append_array([Vector3(q[i], -0.8, q[i + 1]), Vector3(q[i + 2], -0.8, q[i + 3]), Vector3(q[i + 4], -0.8, q[i + 5])])
	_faces(cf)


## x runs from a to b.
func _along_line(a: Vector3, b: Vector3) -> Transform3D:
	var d := (b - a).normalized()
	return Transform3D(Basis(d, Vector3.UP, d.cross(Vector3.UP)), a)


## Ways down to the water: stairs along the wall. Returns where they are.
func _stairs() -> Array:
	var out := []
	var line: Array = plan["canal"]["line"]
	for q in [[-165.0, 1.0], [-128.0, -1.0], [-58.0, 1.0], [-10.0, -1.0], [52.0, 1.0], [88.0, -1.0], [152.0, 1.0], [180.0, -1.0]]:
		for i in line.size() - 1:
			if line[i][1] <= q[0] and line[i + 1][1] > q[0]:
				var k: float = (q[0] - line[i][1]) / (line[i + 1][1] - line[i][1])
				var p := Vector3(lerpf(line[i][0], line[i + 1][0], k), 0, q[0])
				var d := Vector3(line[i + 1][0] - line[i][0], 0, line[i + 1][1] - line[i][1]).normalized()
				var side: Vector3 = d.cross(Vector3.UP) * q[1]            # from the middle toward this wall
				p += side * (plan["canal"]["width"] / 2.0 - 0.95)
				var t := Transform3D(Basis(d, Vector3.UP, d.cross(Vector3.UP)), p)
				var s: float = q[1]
				kit.group("canal_stairs", 160.0)
				var steps := 20
				var run := 6.2
				var drop := UP - BED
				for j in steps:
					var y := UP - drop * j / steps
					kit.box("slab", t, Vector3(run * j / steps, BED, -0.85), Vector3(run * (j + 1) / steps, y, 0.95 if s > 0 else 0.85), Color(0.8, 0.79, 0.74), "db")
				kit.box("slab", t, Vector3(-1.6, BED, -0.85), Vector3(0.0, UP, 0.85), Color(0.8, 0.79, 0.74), "d")
				kit.solid(t, Vector3(-1.6, BED, -0.95), Vector3(0.0, UP, 0.95))
				var pts := PackedVector3Array()
				for z: float in [-0.95, 0.95]:
					for e in [Vector3(0, UP, z), Vector3(run, BED, z), Vector3(0, BED, z)]:
						pts.append(t * e)
				kit.slope(pts)
				var iron := Color(0.07, 0.09, 0.08)
				var inner := -0.9 * s
				kit.rod("steel", t, Vector3(0, UP + 0.95, inner), Vector3(run, BED + 0.95, inner), 0.025, -1, iron, 7)
				for j in 8:
					var y2 := lerpf(UP, BED, j / 7.0)
					kit.rod("steel", t, Vector3(run * j / 7.0, y2, inner), Vector3(run * j / 7.0, y2 + 0.95, inner), 0.018, -1, iron, 6)
				kit.rod("steel", t, Vector3(-1.6, UP + 0.95, inner), Vector3(0, UP + 0.95, inner), 0.025, -1, iron, 7)
				for x: float in [-1.6, -0.8]:
					kit.rod("steel", t, Vector3(x, UP, inner), Vector3(x, UP + 0.95, inner), 0.018, -1, iron, 6)
				out.append(t * Vector3(-0.8, 0, 1.2 * s))
	return out


func _railing(line: Array, gaps: Array) -> void:
	var walked := 1.0
	for i in line.size() - 1:
		var a := Vector3(line[i][0], UP + 0.06, line[i][1])
		var b := Vector3(line[i + 1][0], UP + 0.06, line[i + 1][1])
		var long := a.distance_to(b)
		while walked < long:
			var p := a.lerp(b, walked / long)
			var open := false
			for g: Vector3 in gaps:
				if Vector2(g.x - p.x, g.z - p.z).length() < 1.7:
					open = true
			if not open and absf(p.x) < 262 and absf(p.z) < 222:
				kit.group("canal_rail_%d" % floori(p.z / 60.0), 150.0)
				var t := _along_line(a, b)
				t.origin = p
				kit.put("rail_panel", t)
				kit.solid(t, Vector3(-1, 0, -0.05), Vector3(1, 1.1, 0.05), false)
			walked += 2.0
		walked -= long


func _paint() -> void:
	for q: Array in flat["paint"]:
		var y := 0.005
		var a := Vector3(q[1], y, q[2])
		if absf(a.x) > 262 or absf(a.z) > 222:
			continue
		var c := Color(0.80, 0.80, 0.77) if q[0] == 0 else Color(0.86, 0.62, 0.12)
		var mid := Vector2((q[1] + q[5]) / 2, (q[2] + q[6]) / 2)
		var dry := 0.45                 # as wet as the road below it, see _land
		if _raised(mid):
			y += UP
			dry = 0.6
		elif _on_bridge(mid):
			dry = 0.5
		a.y = y
		kit.group("paint_%d_%d" % [floori(a.x / 80.0), floori(a.z / 80.0)], 170.0, false)
		kit.quad("paint", Vector3(q[7], y, q[8]), Vector3(q[5], y, q[6]), Vector3(q[3], y, q[4]), a, Color(c.srgb_to_linear(), dry))


func _on_bridge(p: Vector2) -> bool:
	var t: Array = flat["bridge"]
	for i in range(0, t.size(), 6):
		if Geometry2D.point_is_inside_triangle(p, Vector2(t[i], t[i + 1]), Vector2(t[i + 2], t[i + 3]), Vector2(t[i + 4], t[i + 5])):
			return true
	return false


func _raised(p: Vector2) -> bool:
	for n in plan["lots"]:
		if plan["lots"][n]["kind"] == "asphalt":
			var poly := PackedVector2Array()
			for v: Array in plan["lots"][n]["shape"]:
				poly.append(Vector2(v[0], v[1]))
			if Geometry2D.is_point_in_polygon(p, poly):
				return true
	return false


# ---------------------------------------------------------------- lamps, trees, cars
func _along() -> void:
	kit.body("Street things")
	for q: Array in flat["spots"]["lamp"]:
		var t: Transform3D = kit.at(q[0], UP, q[1], q[2])
		kit.group("lamps_%d_%d" % [floori(q[0] / 80.0), floori(q[1] / 80.0)], 200.0)
		kit.put("street_lamp", t)
		kit.put("lamp_glow", t)
		kit.solid(t, Vector3(-0.1, 0, -0.1), Vector3(0.1, 5, 0.1), false)
		kit.street_lamp(t * Vector3(0, 6.42, 2.35))
	for q: Array in flat["spots"]["tree"]:
		var turn := rng.randf() * 360
		var s := rng.randf_range(0.85, 1.2)
		var t: Transform3D = kit.at(q[0], UP, q[1], turn) * Transform3D(Basis.from_scale(Vector3(s, s, s)), Vector3.ZERO)
		kit.group("trees_%d_%d" % [floori(q[0] / 80.0), floori(q[1] / 80.0)], 170.0)
		kit.put("tree_%d" % (rng.randi() % 3), t)
		kit.put("tree_grate", kit.at(q[0], UP, q[1], q[2]))
		kit.solid(t, Vector3(-0.15, 0, -0.15), Vector3(0.15, 3, 0.15), false)
	for q: Array in flat["spots"]["hydrant"]:
		small("hydrant", kit.at(q[0], UP, q[1], q[2]))
	for q: Array in flat["spots"]["pole"]:
		small("sign_pole", kit.at(q[0], UP, q[1], q[2]))
	for q: Array in flat["spots"]["bin"]:
		small(["litter_bin", "litter_bin", "mailbox", "trash_a"][rng.randi() % 4], kit.at(q[0], UP, q[1], q[2]))
	for q: Array in flat["spots"]["park_car"]:
		car(kit.at(q[0], 0.0, q[1], q[2] + rng.randf_range(-2, 2)), "", q[3])
	for q: Array in flat["parking"]:
		if rng.randf() < 0.3:
			car(kit.at(q[0], UP, q[1], q[2] + (180.0 if rng.randf() < 0.5 else 0.0) + rng.randf_range(-3, 3)))
	_posters()


## Wanted posters on about every fourth street lamp. With dice of its own, so nothing else in the city changes.
func _posters() -> void:
	var dice := RandomNumberGenerator.new()
	dice.seed = 1881
	var had := true
	for q: Array in flat["spots"]["lamp"]:
		var yes := dice.randf() < 0.32
		var way: float = [0.0, 90.0, -90.0, 180.0][dice.randi() % 4]          # to the road, along the sidewalk, or to the houses
		var which := dice.randi() % 3
		if yes and not had:
			kit.group("things_%d_%d" % [floori(q[0] / 60.0), floori(q[1] / 60.0)], 110.0)
			kit.put("wanted_%d" % which, kit.at(q[0], UP, q[1], q[2] + way))
		had = yes and not had


## Something you can bump into, but which doesn't block light.
var put_down := []                  # [where, how much room it takes] of everything that stands around

func small(name: String, t: Transform3D, far := 110.0, col := Color.WHITE) -> void:
	put_down.append([Vector2(t.origin.x, t.origin.z), 4.2 if name.begins_with("container") else 1.9])
	kit.group("things_%d_%d" % [floori(t.origin.x / 60.0), floori(t.origin.z / 60.0)], far)
	kit.put(name, t, col)
	if kit.sizes.has(name):
		var s: Vector3 = kit.sizes[name]
		kit.solid(t, Vector3(-s.x, 0, -s.z), Vector3(s.x, s.y, s.z), false)


const CAR_COLORS := [Color(0.55, 0.56, 0.57), Color(0.72, 0.72, 0.70), Color(0.06, 0.065, 0.07), Color(0.20, 0.21, 0.23), Color(0.09, 0.14, 0.26), Color(0.32, 0.05, 0.05), Color(0.13, 0.20, 0.15), Color(0.40, 0.36, 0.28)]

## really: false only throws the dice, so everything after it stays where it was.
func car(t: Transform3D, kind := "", really := true) -> void:
	if kind == "":
		kind = ["car_sedan", "car_sedan", "car_hatch", "car_suv", "car_van"][rng.randi() % 5]
	if not kit.models.has(kind):
		return
	if not really:
		rng.randi()
		return
	put_down.append([Vector2(t.origin.x, t.origin.z), 3.2])
	kit.group("cars_%d_%d" % [floori(t.origin.x / 60.0), floori(t.origin.z / 60.0)], 220.0)
	kit.put(kind, t, Color.WHITE if kind == "car_ambulance" else CAR_COLORS[rng.randi() % CAR_COLORS.size()])
	for s: Array in kit.car_shapes[kind]:
		kit.solid(t, s[0], s[1])


# ---------------------------------------------------------------- the edge of the map
func _edge() -> void:
	kit.body("Edge")
	var w: float = plan["half"][0]
	var h: float = plan["half"][1]
	var ends := []
	for n in plan["roads"]:
		var line: Array = plan["roads"][n]["line"]
		for i in line.size() - 1:
			var a := Vector2(line[i][0], line[i][1])
			var b := Vector2(line[i + 1][0], line[i + 1][1])
			for e in [[Vector2(-w, -h), Vector2(w, -h)], [Vector2(-w, h), Vector2(w, h)], [Vector2(-w, -h), Vector2(-w, h)], [Vector2(w, -h), Vector2(w, h)]]:
				var x: Variant = Geometry2D.segment_intersects_segment(a, b, e[0], e[1])
				if x != null:
					ends.append([x, float(plan["roads"][n]["width"]) / 2 + 3.6, (b - a).normalized()])
	var water := []
	for i in plan["canal"]["line"].size() - 1:
		var a := Vector2(plan["canal"]["line"][i][0], plan["canal"]["line"][i][1])
		var b := Vector2(plan["canal"]["line"][i + 1][0], plan["canal"]["line"][i + 1][1])
		for z: float in [-h, h]:
			var x: Variant = Geometry2D.segment_intersects_segment(a, b, Vector2(-w, z), Vector2(w, z))
			if x != null:
				water.append([x, plan["canal"]["width"] / 2.0 + 0.4])
	# a wall of concrete panels all around
	for s in [[Vector3(-w, 0, -h), Vector3(w, 0, -h)], [Vector3(w, 0, -h), Vector3(w, 0, h)], [Vector3(w, 0, h), Vector3(-w, 0, h)], [Vector3(-w, 0, h), Vector3(-w, 0, -h)]]:
		var long: float = s[0].distance_to(s[1])
		var t := _along_line(s[0], s[1])
		var x := 0.0
		while x < long:
			var p: Vector3 = t * Vector3(x + 1.25, 0, 0)
			var gap := false
			for e: Array in ends + water:
				if Vector2(p.x, p.z).distance_to(e[0]) < e[1] + 0.6:
					gap = true
			if not gap:
				kit.group("edge_%d_%d" % [floori(p.x / 100.0), floori(p.z / 100.0)], 0.0)
				var g := rng.randf_range(0.82, 1.0)
				kit.box("concrete", t, Vector3(x + 0.01, 0, -0.12), Vector3(x + 2.49, 3.5, 0.12), Color(g, g, g * 0.97))
				kit.box("concrete", t, Vector3(x - 0.15, 0, -0.18), Vector3(x + 0.15, 3.6, 0.18), Color(0.8, 0.8, 0.78))
				for y: float in [3.72, 3.86, 4.0]:
					kit.rod("steel", t, Vector3(x, y, 0), Vector3(x + 2.5, y, 0), 0.012, -1, Color(0.3, 0.3, 0.3), 4, false)
				kit.box("steel", t, Vector3(x - 0.02, 3.6, -0.02), Vector3(x + 0.02, 4.05, 0.02), Color(0.3, 0.3, 0.3))
			x += 2.5
		kit.solid(t, Vector3(0, BED, -0.2), Vector3(long, 14, 0.2), false)
	# where streets leave: barriers across the road, and the street goes on into the dark behind them
	for e: Array in ends:
		var out := Vector2(signf(e[0].x) if absf(absf(e[0].x) - w) < 0.1 else 0.0, signf(e[0].y) if absf(absf(e[0].y) - h) < 0.1 else 0.0)
		var across := Vector3(-out.y, 0, out.x)
		var mid := Vector3(e[0].x, 0, e[0].y) - Vector3(out.x, 0, out.y) * 0.9
		var n := ceili(e[1] * 2 / 3.05)
		for i in n:
			var p := mid + across * (i - (n - 1) / 2.0) * 3.05
			var t := Transform3D(Basis(across, Vector3.UP, across.cross(Vector3.UP)), p)
			small("jersey", t, 170.0)
			small("fence_panel", Transform3D(t.basis, p + Vector3(out.x, 0, out.y) * 0.55), 170.0)
			if i % 2 == 0:
				small("barrier_a" if rng.randf() < 0.5 else "barrier_b", Transform3D(t.basis, p - Vector3(out.x, 0, out.y) * rng.randf_range(1.6, 2.4)).rotated_local(Vector3.UP, rng.randf_range(-0.3, 0.3)), 120.0)
			if i % 3 == 0:
				kit.put("cone", Transform3D(t.basis, p - Vector3(out.x, 0, out.y) * rng.randf_range(3.0, 4.0) + across * rng.randf_range(-1, 1)))
	# the canal goes into tunnels
	for e: Array in water:
		var z: float = e[0].y
		var t := Transform3D(Basis(), Vector3(e[0].x, 0, z))
		kit.group("tunnels")
		kit.box("slab", t, Vector3(-e[1] - 1, -0.6, -0.5), Vector3(e[1] + 1, 3.6, 0.5), Color(0.8, 0.79, 0.74))
		kit.box("steel", t, Vector3(-e[1], BED, -0.3), Vector3(e[1], -0.6, 0.3), Color(0.012, 0.012, 0.014))
		for i in 40:
			kit.rod("steel", t, Vector3(-e[1] + i * e[1] / 19.5, BED, -signf(z) * 0.42), Vector3(-e[1] + i * e[1] / 19.5, -0.6, -signf(z) * 0.42), 0.02, -1, Color(0.2, 0.13, 0.09), 6)
	# the rest of the city behind it, only shapes and lit windows
	for k in 90:
		var a := TAU * k / 90 + rng.randf_range(-0.02, 0.02)
		var far := rng.randf_range(30, 130)
		var d := Vector2(cos(a), sin(a))
		var r := minf((w + 20) / maxf(absf(d.x), 0.001), (h + 20) / maxf(absf(d.y), 0.001)) + far
		var p := d * r
		var hi := rng.randf_range(14, 30) + (rng.randf_range(10, 45) if rng.randf() < 0.3 else 0.0)
		var wide := rng.randf_range(14, 26)
		var t: Transform3D = kit.at(p.x, 0, p.y, rad_to_deg(atan2(-d.x, -d.y)) + rng.randf_range(-20, 20))
		kit.group("skyline_%d" % (k / 15), 0.0, false)
		kit.box("slab", t, Vector3(-wide / 2, 0, -8), Vector3(wide / 2, hi, 8), Color(0.55, 0.53, 0.5) * rng.randf_range(0.7, 1.1), "db")
		var nx := int(wide / 3.2)
		var y := 5.0
		while y < hi - 2.5:
			for i in nx:
				if rng.randf() < 0.85:
					facade.pane(t * Transform3D(Basis(), Vector3(0, 0, 8.03)), -wide / 2 + wide * (i + 0.5) / nx - 0.7, -wide / 2 + wide * (i + 0.5) / nx + 0.7, y, y + 1.7, 0.35, false, 0.0)
			y += 3.5
