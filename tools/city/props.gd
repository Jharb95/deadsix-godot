extends RefCounted
## Things that stand around in the city, drawn once each and put down many times. Meters; 0,0,0 is on the floor in
## the middle, the front looks along +z. SIZE says how much room the solid part takes, so nothing overlaps.

const F := "res://assets/city/furniture/"
const P := "res://assets/props/"
const BLACK := Color(0.05, 0.05, 0.055)
const DARK := Color(0.16, 0.165, 0.17)
const GREY := Color(0.45, 0.46, 0.46)
const LIGHT := Color(0.80, 0.81, 0.80)
const CREAM := Color(0.74, 0.70, 0.60)

# name -> [half width, height, half depth] of the solid box (left out = you can walk through it)
var SIZE := {}
var kit: RefCounted
var T := Transform3D()


func setup(k: RefCounted) -> void:
	kit = k
	_files()
	_roofs()
	_street()
	_shops()
	_offices()
	_medical()
	_police()
	_bank()
	_jewelry()
	_club()
	_door_line()
	_work()
	_lived_in()
	_ramps()


func _b(m: String, a: Vector3, b: Vector3, c := Color.WHITE, skip := "") -> void:
	kit.box(m, T, a, b, c, skip)


func _s(m: String, a: Vector3, b: Vector3, c := Color.WHITE, r := 0.012, closed := false) -> void:
	kit.soft(m, T, a, b, c, r, closed)


func _r(m: String, a: Vector3, b: Vector3, r0: float, r1 := -1.0, c := Color.WHITE, n := 10) -> void:
	kit.rod(m, T, a, b, r0, r1, c, n)


## A flat print that faces the front, between two corners. c = its tint; the grey metal ones take the color of what they're on.
func _on(name: String, x0: float, y0: float, x1: float, y1: float, z: float, c := Color.WHITE, part := Rect2(0, 0, 1, 1), t := Transform3D()) -> void:
	var q := T * t
	kit.printed(name, q * Vector3(x0, y0, z), q * Vector3(x1, y0, z), q * Vector3(x1, y1, z), q * Vector3(x0, y1, z), c, part)


## The same lying down: its lower edge is toward the front.
func _flat(name: String, x0: float, z0: float, x1: float, z1: float, y: float, c := Color.WHITE, part := Rect2(0, 0, 1, 1), t := Transform3D()) -> void:
	var q := T * t
	kit.printed(name, q * Vector3(x0, y, z1), q * Vector3(x1, y, z1), q * Vector3(x1, y, z0), q * Vector3(x0, y, z0), c, part)


## A printed box, standing: the picture holds its front and, after `cut`, its side.
func _pack(name: String, a: Vector3, b: Vector3, c := Color.WHITE, cut := 1.0, turn := 0.0) -> void:
	var m := (a + b) / 2.0
	var t := T * Transform3D(Basis(Vector3.UP, turn), Vector3(m.x, 0, m.z))
	a -= Vector3(m.x, 0, m.z)
	b -= Vector3(m.x, 0, m.z)
	var side := Rect2(cut, 0, 1.0 - cut, 1) if cut < 1.0 else Rect2(0.02, 0, 0.12, 1)
	kit.printed(name, t * Vector3(a.x, a.y, b.z), t * Vector3(b.x, a.y, b.z), t * Vector3(b.x, b.y, b.z), t * Vector3(a.x, b.y, b.z), c, Rect2(0, 0, cut, 1))
	kit.printed(name, t * Vector3(b.x, a.y, b.z), t * Vector3(b.x, a.y, a.z), t * b, t * Vector3(b.x, b.y, b.z), c, side)
	kit.printed(name, t * a, t * Vector3(a.x, a.y, b.z), t * Vector3(a.x, b.y, b.z), t * Vector3(a.x, b.y, a.z), c, side)
	kit.printed(name, t * Vector3(a.x, b.y, b.z), t * b, t * Vector3(b.x, b.y, a.z), t * Vector3(a.x, b.y, a.z), c, Rect2(side.position.x + side.size.x * 0.1, 0.008, side.size.x * 0.8, 0.03))


## A label all the way around something round that stands at `at`. turn = where its front looks.
func _wrap(name: String, at: Vector3, high: float, r0: float, r1 := -1.0, turn := 0.0, c := Color.WHITE, n := 10) -> void:
	if r1 < 0.0:
		r1 = r0
	for k in n:
		var u := float(k) / n
		var v := float(k + 1) / n
		var p := Vector3(sin((u - 0.5) * TAU + turn), 0, cos((u - 0.5) * TAU + turn))
		var q := Vector3(sin((v - 0.5) * TAU + turn), 0, cos((v - 0.5) * TAU + turn))
		var up := Vector3(0, high, 0)
		var np := (T.basis * p).normalized()
		var nq := (T.basis * q).normalized()
		kit.printed(name, T * (at + p * r0), T * (at + q * r0), T * (at + q * r1 + up), T * (at + p * r1 + up), c, Rect2(u, 0, v - u, 1), [np, nq, nq, np])


## A bag of crisps: fat in the middle, flat where it's sealed.
func _bag(name: String, at: Vector3, w: float, h: float, turn: float, c: Color) -> void:
	var t := T * Transform3D(Basis(Vector3.UP, turn) * Basis(Vector3.RIGHT, -0.08), at)
	var f := func(i: int, j: int) -> Vector3: return Vector3((i / 4.0 - 0.5) * w * (1.0 - 0.07 * sin(PI * j / 4.0)), h * j / 4.0, 0.004 + 0.042 * pow(sin(PI * i / 4.0) * sin(PI * j / 4.0), 0.6))
	var n := func(i: int, j: int) -> Vector3: return (t.basis * Vector3((i / 4.0 - 0.5) * 1.5, (j / 4.0 - 0.5) * 1.1, 1.0)).normalized()
	for i in 4:
		for j in 4:
			kit.printed(name, t * f.call(i, j), t * f.call(i + 1, j), t * f.call(i + 1, j + 1), t * f.call(i, j + 1), c, Rect2(i / 4.0, 1.0 - (j + 1) / 4.0, 0.25, 0.25), [n.call(i, j), n.call(i + 1, j), n.call(i + 1, j + 1), n.call(i, j + 1)])


func _make(name: String, size: Array, how: Callable) -> void:
	kit.model(name, how)
	if not size.is_empty():
		SIZE[name] = Vector3(size[0], size[1], size[2])


func _files() -> void:
	for q in [["traffic_light", P + "TrafficLight_2.gltf", false], ["hydrant", P + "FireHydrant.gltf", false],
			["cone", P + "TrafficCone_1.gltf", false], ["barrier_a", P + "TrafficBarrier_1.gltf", false], ["barrier_b", P + "TrafficBarrier_2.gltf", false],
			["barrier_plastic", P + "PlasticBarrier.gltf", false], ["container_red", P + "Container_Red.gltf", true], ["container_green", P + "Container_Green.gltf", true],
			["couch", P + "Couch.gltf", true], ["tires", P + "Wheels_Stack.gltf", false], ["trash_a", P + "TrashBag_1.gltf", false], ["trash_b", P + "TrashBag_2.gltf", false],
			["pallet", P + "Pallet.gltf", false], ["pallet_broken", P + "Pallet_Broken.gltf", false], ["cinder", P + "CinderBlock.gltf", false], ["barrel", P + "Barrel.gltf", false],
			["manhole", "res://assets/downtown/Prop_ManholeCover.gltf", false], ["drain", "res://assets/downtown/Prop_Drain.gltf", false], ["bollard", "res://assets/downtown/Prop_Bollard.gltf", false],
			["planter", "res://assets/downtown/Prop_Planter_Single.gltf", false]]:
		kit.file_model(q[0], q[1], 1.0, q[2])
	for q in [["chair_dining", 1.0], ["chair_shell_stacking", 0.9], ["chair_arm_modern", 0.95], ["chair_lounge_midcentury", 0.9], ["sofa_two_seat", 1.0], ["sofa_three_seat", 0.85],
			["stool_bar_metal", 0.8], ["table_cafe_round", 1.0], ["table_coffee_rect", 1.0], ["table_side_tall", 1.0], ["cabinet_wood_modern", 1.4], ["shelf_display_oak", 1.0],
			["shelf_steel_frame", 0.95], ["decor_books", 1.0], ["plant_floor_tall", 1.1], ["plant_floor_02", 1.1], ["planter_box_long", 1.2], ["art_frame_landscape", 1.2],
			["art_frame_portrait", 1.0], ["light_pendant_industrial", 0.7], ["outdoor_table_set", 1.0], ["ottoman_round", 0.9]]:
		var folder: String = q[0]
		var file := ""
		for f in DirAccess.get_files_at(F + folder):
			if f.ends_with(".gltf"):
				file = f
		kit.file_model(folder, F + folder + "/" + file, q[1], true)
	for n in ["car_sedan", "car_hatch", "car_suv", "car_van", "car_ambulance"]:          # an ambulance is a van here; Unity has a model of its own for it
		kit.file_model(n, "res://assets/city/props/%s.gltf" % n.replace("ambulance", "van"))
		var b: AABB = kit.bounds(n)
		var w := b.size.x / 2 - 0.12
		var l := b.size.z / 2
		var belt: float = {"car_sedan": 1.0, "car_hatch": 1.03, "car_suv": 1.18, "car_van": 1.2, "car_ambulance": 1.2}[n]
		var cab: Vector2 = {"car_sedan": Vector2(-1.45, 0.75), "car_hatch": Vector2(-1.9, 0.75), "car_suv": Vector2(-2.2, 0.8), "car_van": Vector2(-2.55, 1.45), "car_ambulance": Vector2(-2.55, 1.45)}[n]
		kit.car_shapes[n] = [[Vector3(-w, 0.1, -l), Vector3(w, belt - 0.12, l)], [Vector3(-w + 0.18, belt - 0.12, cab.x), Vector3(w - 0.18, b.size.y - 0.03, cab.y)]]
	for n in ["chair_arm_modern", "chair_lounge_midcentury", "sofa_two_seat", "sofa_three_seat", "table_cafe_round", "table_coffee_rect", "cabinet_wood_modern", "shelf_display_oak",
			"shelf_steel_frame", "outdoor_table_set", "couch", "tires", "hydrant", "barrier_a", "barrier_b", "barrier_plastic", "container_red", "container_green", "barrel", "planter", "planter_box_long"]:
		var b: AABB = kit.bounds(n)
		SIZE[n] = Vector3(b.size.x / 2, b.size.y * (0.75 if n.begins_with("chair") or n.begins_with("sofa") else 1.0), b.size.z / 2)


# ---------------------------------------------------------------- file cabinet
const FILE_PAINT := Color(0.84, 0.84, 0.77)      # on every side the same as on the fronts
const MANILA := Color(0.80, 0.66, 0.43)
const HANGING := Color(0.20, 0.27, 0.18)


## Four drawers for legal size: 18 1/4 inch wide, 52 high. Closed until it's looted; then somebody went through it in one of three ways.
## How far the drawers are out leaves room to walk past, because you don't bump into them.
func _cabinet() -> void:
	var c := FILE_PAINT
	for x: float in [-0.235, 0.217]:
		_s("lacquer", Vector3(x, 0, -0.31), Vector3(x + 0.018, 1.303, 0.29), c, 0.004, true)
	_s("lacquer", Vector3(-0.235, 1.302, -0.31), Vector3(0.235, 1.32, 0.29), c, 0.004, true)
	_b("lacquer", Vector3(-0.217, 0, -0.31), Vector3(0.217, 1.302, -0.30), c * 0.7)
	for i in 5:                                               # the rails between the drawers
		_b("lacquer", Vector3(-0.217, i * 0.32, -0.30), Vector3(0.217, i * 0.32 + (0.03 if i == 0 else 0.022), 0.286), c * 0.85)
	kit.goods = true
	for i in 4:
		_file_front(i)
	kit.goods = false
	var ways := [[0.33, 0.0, 0.29, 0.15], [0.07, 0.24, 0.0, 0.33], [0.0, 0.33, 0.12, 0.25]]        # from the lowest drawer up
	for k in 3:
		kit.opened = k
		var r := RandomNumberGenerator.new()
		r.seed = 40 + k
		for i in 4:
			var keep := T
			var d: float = ways[k][i]
			if d > 0.0:                                       # pulled out it sags a little on its runners, and is never quite straight
				T = T * Transform3D(Basis(Vector3.UP, r.randf_range(-0.012, 0.012)) * Basis(Vector3.RIGHT, d * 0.035), Vector3(0, 0, d))
				_file_drawer(i, d, r)
			_file_front(i)
			T = keep
	kit.opened = -1


func _file_front(i: int) -> void:
	var y := 0.03 + i * 0.32
	_s("lacquer", Vector3(-0.215, y, 0.28), Vector3(0.215, y + 0.305, 0.305), FILE_PAINT, 0.003, true)
	_on("m_drawer", -0.213, y + 0.002, 0.213, y + 0.303, 0.3062, Color(0.68, 0.68, 0.62))
	for x: float in [-0.056, 0.056]:
		_b("steel", Vector3(x - 0.004, y + 0.19, 0.305), Vector3(x + 0.004, y + 0.21, 0.328), LIGHT)
	_s("steel", Vector3(-0.06, y + 0.188, 0.325), Vector3(0.06, y + 0.212, 0.333), LIGHT, 0.003, true)


## What's behind the front of a drawer that's `out` this far: low sides, rails for hanging folders, and what was left in it.
func _file_drawer(i: int, out: float, r: RandomNumberGenerator) -> void:
	var y := 0.034 + i * 0.32
	var c := FILE_PAINT * 0.94
	var back := -0.27
	_b("lacquer", Vector3(-0.195, y + 0.001, back + 0.006), Vector3(0.195, y + 0.006, 0.274), c * 0.8)        # between the sides: no two faces in one place, or they flicker
	_b("lacquer", Vector3(-0.195, y, back), Vector3(0.195, y + 0.2, back + 0.006), c)
	_b("lacquer", Vector3(-0.195, y + 0.006, 0.274), Vector3(0.195, y + 0.29, 0.2805), c * 0.75)        # the inner skin of the front
	for s: float in [-1.0, 1.0]:
		var wall := s * 0.2
		_b("lacquer", Vector3(minf(wall, wall - s * 0.005), y, back), Vector3(maxf(wall, wall - s * 0.005), y + 0.17, 0.281), c)
		_b("lacquer", Vector3(minf(wall, wall - s * 0.012), y + 0.17, back), Vector3(maxf(wall, wall - s * 0.012), y + 0.175, 0.281), c * 1.1)      # its folded edge
		_b("steel", Vector3(minf(wall, wall + s * 0.010), y + 0.06, back), Vector3(maxf(wall, wall + s * 0.010), y + 0.095, 0.279), ZINC, "lfb" if s > 0 else "rfb")      # the runner, in two parts
		_b("steel", Vector3(minf(wall, wall + s * 0.014), y + 0.071, back), Vector3(maxf(wall, wall + s * 0.014), y + 0.084, 0.279), DARK, "lfb" if s > 0 else "rfb")
		_r("steel", Vector3(wall - s * 0.009, y + 0.236, back), Vector3(wall - s * 0.009, y + 0.236, 0.275), 0.003, -1, ZINC, 5)      # the rail the hanging folders are on
		_b("steel", Vector3(wall - s * 0.009 - 0.004, y + 0.17, 0.262), Vector3(wall - s * 0.009 + 0.004, y + 0.236, 0.27), ZINC)
	# folders, from the front back, as far as you can see in. Somebody took what was good, so they lean and gape
	var z := 0.262
	var near := 0.305 - out                                   # where the cabinet itself begins
	var n := 0
	while z > near - 0.05:
		var hung := n % 3 == 1
		var lean := r.randf_range(-0.05, 0.10) if hung else r.randf_range(0.06, 0.3)
		var low := y + (0.012 if hung else 0.007)
		var t := Transform3D(Basis(Vector3.UP, r.randf_range(-0.05, 0.05)) * Basis(Vector3.RIGHT, -lean), Vector3(r.randf_range(-0.008, 0.008), low, z - 0.02))
		var tint := (HANGING if hung else MANILA) * r.randf_range(0.86, 1.06)
		var x0 := -0.185 if hung else -0.178
		var tall := 0.222 if hung else r.randf_range(0.205, 0.222)
		var tab := (n * 2 % 5) * 0.066
		for leaf in 2:                                         # its back, then its front, which is lower and hangs open
			var q := t if leaf == 0 else t * Transform3D(Basis(Vector3.RIGHT, r.randf_range(0.03, 0.09)), Vector3(0, 0, 0.003))
			_leaf(q, x0, -x0, tall - leaf * 0.012, tint * (1.0 - leaf * 0.06))
			if leaf == 0:
				if hung:                                       # a clear tab with a paper label
					_label(q, x0 + tab + 0.01, tall - 0.004, 0.05, 0.02, Color(0.86, 0.88, 0.80))
					for s: float in [-1.0, 1.0]:
						kit.box("steel", T * q, Vector3(s * 0.19 - 0.006, tall - 0.012, -0.002), Vector3(s * 0.19 + 0.006, tall + 0.002, 0.002), ZINC)
				else:
					_leaf(q * Transform3D(Basis(), Vector3(0, tall - 0.001, 0)), x0 + tab, x0 + tab + 0.082, 0.014, tint)
					_label(q, x0 + tab + 0.01, tall + 0.001, 0.06, 0.010, Color(0.93, 0.92, 0.88))
				if r.randf() < 0.75:                           # a few sheets still in it, not all the way down
					var paper := t * Transform3D(Basis(Vector3.BACK, r.randf_range(-0.16, 0.16)) * Basis(Vector3.RIGHT, 0.03), Vector3(r.randf_range(-0.06, 0.06), r.randf_range(0.0, 0.03), 0.002))
					_sheet(r.randi() % 3, paper, [Vector2(0, 0.0), Vector2(-0.002, 0.12), Vector2(-0.001, 0.2), Vector2(r.randf_range(0.004, 0.03), 0.252)], r)
		z -= r.randf_range(0.032, 0.062)
		n += 1
	# paper hanging out: over the front, and out of the sides
	if out > 0.1:
		var top := y + 0.306
		for j in (2 if out > 0.28 else 1):
			var x := r.randf_range(-0.09, -0.04) if j == 0 else r.randf_range(0.05, 0.095)
			var down := r.randf_range(0.10, 0.19)
			var askew := r.randf_range(-0.13, 0.13)
			var at := Transform3D(Basis(Vector3.BACK, askew), Vector3(x, top + absf(askew) * 0.11 + j * 0.006, 0.293 + j * 0.007))
			_sheet([1, 2, 0, 5][(i + kit.opened * 2) % 4] if j == 0 else 4, at, [Vector2(0.052, -down), Vector2(0.050, -down * 0.72), Vector2(0.047, -down * 0.42), Vector2(0.036, -0.022), Vector2(0.022, -0.001), Vector2(0.004, 0.007), Vector2(-0.016, 0.001),
					Vector2(-0.034, -0.022), Vector2(-0.046, -0.022 - (0.297 - down - 0.075))], r)
	if out > 0.2:
		var s := -1.0 if r.randf() < 0.5 else 1.0
		var down := r.randf_range(0.07, 0.12)
		var at := Transform3D(Basis(Vector3.UP, s * PI / 2) * Basis(Vector3.BACK, r.randf_range(-0.1, 0.1)), Vector3(s * 0.2, y + 0.262, 0.305 - minf(out * 0.45, 0.15)))
		_sheet(r.randi() % 3, at, [Vector2(0.034, -down - 0.02), Vector2(0.031, -down * 0.6), Vector2(0.024, -0.02), Vector2(0.012, 0.0), Vector2(-0.006, 0.006), Vector2(-0.03, 0.004), Vector2(-0.08, -0.004), Vector2(-0.14, -0.003)], r)      # it lies on the folders


## Thin card, seen from both sides, standing on 0.
func _leaf(t: Transform3D, x0: float, x1: float, high: float, c: Color) -> void:
	kit.box("card", T * t, Vector3(x0, 0, -0.0005), Vector3(x1, high, 0.0005), c, "d")


func _label(t: Transform3D, x: float, y: float, w: float, h: float, c: Color) -> void:
	kit.box("card", T * t, Vector3(x, y, -0.0012), Vector3(x + w, y + h, 0.0012), c, "d")


## A sheet of paper that bends: along = where it runs, as (toward you, up), from its lower edge to its upper one.
func _sheet(print_: int, t: Transform3D, along: Array, r: RandomNumberGenerator) -> void:
	var name := "paper_%d" % print_
	var q := T * t
	var long := 0.0
	for i in along.size() - 1:
		long += along[i].distance_to(along[i + 1])
	var facing := func(i: int) -> Vector3:                    # smooth, so the bend doesn't look folded
		var d: Vector2 = (along[mini(i + 1, along.size() - 1)] - along[maxi(i - 1, 0)]).normalized()
		return (q.basis * Vector3(0, -d.x, d.y)).normalized()
	var c := Color.WHITE * r.randf_range(0.9, 1.0)
	c.a = 1.0
	const W := 0.105
	var so_far := 0.0
	for i in along.size() - 1:
		var a: Vector2 = along[i]
		var b: Vector2 = along[i + 1]
		var next := so_far + a.distance_to(b)
		var p := [q * Vector3(-W, a.y, a.x), q * Vector3(W, a.y, a.x), q * Vector3(W, b.y, b.x), q * Vector3(-W, b.y, b.x)]
		var n0: Vector3 = facing.call(i)
		var n1: Vector3 = facing.call(i + 1)
		kit.printed(name, p[0], p[1], p[2], p[3], c, Rect2(0, 1.0 - next / long, 1, (next - so_far) / long), [n0, n0, n1, n1])
		kit.printed(name, p[1], p[0], p[3], p[2], c * 0.94, Rect2(0.012, 0.4, 0.03, 0.1), [-n0, -n0, -n1, -n1])      # the back: a blank bit of its margin
		so_far = next


# ---------------------------------------------------------------- roofs
const BEIGE := Color(0.66, 0.62, 0.52)


## What stands on flat roofs, after photos of real ones: packaged units on curbs with the roof's skin pulled up around them.
func _roofs() -> void:
	_make("rtu_big", [1.6, 1.75, 1.05], func(): _packaged(3.0, 1.9, 1.3, BEIGE, true))
	_make("rtu_small", [1.1, 1.45, 0.75], func(): _packaged(2.0, 1.3, 1.02, Color(0.62, 0.63, 0.61), false))
	_make("condenser", [0.42, 1.0, 0.42], func():                 # one per apartment, in a row
		for x: float in [-0.3, 0.3]:
			_b("oldwood", Vector3(x - 0.05, 0, -0.45), Vector3(x + 0.05, 0.1, 0.45), Color(0.5, 0.44, 0.38))
		_s("steel", Vector3(-0.4, 0.1, -0.4), Vector3(0.4, 0.2, 0.4), BEIGE * 0.9)
		_s("steel", Vector3(-0.4, 0.9, -0.4), Vector3(0.4, 0.99, 0.4), BEIGE)
		for k in 4:
			var t := Transform3D(Basis(Vector3.UP, k * PI / 2), Vector3.ZERO)
			if k == 0:
				_b("steel", Vector3(-0.39, 0.2, 0.0), Vector3(0.39, 0.9, 0.385), BEIGE)
				_on("tag", 0.1, 0.62, 0.3, 0.72, 0.386)
				_s("steel", Vector3(-0.33, 0.3, 0.38), Vector3(-0.02, 0.8, 0.395), BEIGE * 0.96)
			else:
				_on("coil", -0.37, 0.2, 0.37, 0.9, 0.38, Color.WHITE, Rect2(0, 0, 0.74, 0.7), t)
			kit.box("steel", T * t, Vector3(0.36, 0.2, 0.36), Vector3(0.4, 0.9, 0.4), BEIGE)
		_fan(0, 0.9915, 0.37)
		_r("steel", Vector3(0.3, 0.28, 0.4), Vector3(0.3, 0.05, 0.56), 0.02, -1, DARK, 6)
		_r("steel", Vector3(0.3, 0.05, 0.56), Vector3(0.3, 0.05, 0.95), 0.02, -1, DARK, 6)
		_r("steel", Vector3(0.3, 0.05, 0.93), Vector3(0.3, -0.02, 0.95), 0.05, -1, GREY, 8))
	_make("exhaust_fan", [0.42, 0.85, 0.42], func():              # the mushrooms over kitchens and bathrooms
		_curb(0.36, 0.36, 0.3)
		_b("steel", Vector3(-0.4, 0.3, -0.4), Vector3(0.4, 0.34, 0.4), ZINC)
		_r("steel", Vector3(0, 0.34, 0), Vector3(0, 0.48, 0), 0.24, 0.27, ZINC * 0.7, 16)
		_r("steel", Vector3(0, 0.46, 0), Vector3(0, 0.56, 0), 0.47, 0.45, ZINC, 20)
		_r("steel", Vector3(0, 0.56, 0), Vector3(0, 0.66, 0), 0.45, 0.27, ZINC * 1.08, 20)
		_r("steel", Vector3(0, 0.66, 0), Vector3(0, 0.84, 0), 0.25, 0.23, ZINC, 16)
		_r("steel", Vector3(0, 0.84, 0), Vector3(0, 0.88, 0), 0.23, 0.08, ZINC * 1.08, 16))
	_make("vent_pipe", [], func():
		_r("asphalt", Vector3(0, -0.01, 0), Vector3(0, 0.14, 0), 0.17, 0.075, Color(0.6, 0.6, 0.58), 12)
		_r("steel", Vector3(0, 0.1, 0), Vector3(0, 0.62, 0), 0.055, -1, Color(0.62, 0.62, 0.60), 10)
		_r("steel", Vector3(0, 0.621, 0), Vector3(0, 0.624, 0), 0.042, -1, BLACK, 10))
	_make("roof_hatch", [0.52, 0.42, 0.6], func():
		_curb(0.44, 0.52, 0.3)
		_s("steel", Vector3(-0.5, 0.3, -0.58), Vector3(0.5, 0.41, 0.58), Color(0.50, 0.51, 0.50), 0.02)
		_b("steel", Vector3(-0.08, 0.33, 0.58), Vector3(0.08, 0.37, 0.61), DARK)
		for x: float in [-0.35, 0.35]:
			_r("steel", Vector3(x - 0.07, 0.4, -0.59), Vector3(x + 0.07, 0.4, -0.59), 0.02, -1, DARK, 6))
	_make("skylight", [0.85, 0.75, 1.45], func():                 # wired glass over a workshop
		_curb(0.8, 1.4, 0.32)
		for s: float in [-1.0, 1.0]:
			for i in 4:
				var z := -1.4 + i * 0.7
				var a := Vector3(s * 0.8, 0.34, z + 0.7 if s > 0 else z)
				var b := Vector3(s * 0.8, 0.34, z if s > 0 else z + 0.7)
				kit.quad("mirror", a, b, Vector3(0, 0.74, b.z), Vector3(0, 0.74, a.z), Color(0.16, 0.20, 0.22))
			for i in 5:
				var z := -1.4 + i * 0.7
				_r("steel", Vector3(s * 0.81, 0.345, z), Vector3(0, 0.75, z), 0.022, -1, DARK, 5)
			_b("steel", Vector3(minf(s * 0.78, s * 0.84), 0.30, -1.43), Vector3(maxf(s * 0.78, s * 0.84), 0.36, 1.43), DARK)
		kit.tri("steel", Vector3(-0.8, 0.34, 1.4), Vector3(0.8, 0.34, 1.4), Vector3(0, 0.74, 1.4), GREY)
		kit.tri("steel", Vector3(0.8, 0.34, -1.4), Vector3(-0.8, 0.34, -1.4), Vector3(0, 0.74, -1.4), GREY)
		_r("steel", Vector3(0, 0.755, -1.42), Vector3(0, 0.755, 1.42), 0.035, -1, DARK, 6))
	_make("cooling_tower", [1.7, 3.7, 1.7], func():               # on the tall ones
		for x: float in [-1.35, 1.35]:
			_b("steel", Vector3(x - 0.09, 0.0, -1.7), Vector3(x + 0.09, 0.45, 1.7), DARK)
		_s("steel", Vector3(-1.6, 0.45, -1.6), Vector3(1.6, 0.95, 1.6), ZINC, 0.02)
		_s("steel", Vector3(-1.6, 2.35, -1.6), Vector3(1.6, 3.0, 1.6), ZINC, 0.02)
		_b("steel", Vector3(-1.45, 0.95, -1.45), Vector3(1.45, 2.35, 1.45), BLACK, "ud")
		for k in 4:
			var t := T * Transform3D(Basis(Vector3.UP, k * PI / 2), Vector3.ZERO)
			for x: float in [-1.6, -0.03, 1.52]:
				kit.box("steel", t, Vector3(x, 0.95, 1.5), Vector3(x + 0.08, 2.35, 1.58), ZINC)
			for i in 9:                                           # slats that throw the water back in
				var y := 1.0 + i * 0.155
				kit.quad("steel", t * Vector3(-1.52, y, 1.57), t * Vector3(1.52, y, 1.57), t * Vector3(1.52, y + 0.13, 1.47), t * Vector3(-1.52, y + 0.13, 1.47), (ZINC * 0.92).srgb_to_linear())
		for k in 20:                                              # the fan's collar
			var p := Vector3(sin(TAU * k / 20), 0, cos(TAU * k / 20))
			var q := Vector3(sin(TAU * (k + 1) / 20), 0, cos(TAU * (k + 1) / 20))
			var up := Vector3(0, 3.65, 0)
			var lo := Vector3(0, 3.0, 0)
			kit.quad("steel", lo + p * 1.3, lo + q * 1.3, up + q * 1.18, up + p * 1.18, ZINC.srgb_to_linear(), Vector2.ONE, Vector2.ZERO, [p, q, q, p])
			kit.quad("steel", lo + q * 1.25, lo + p * 1.25, up + p * 1.14, up + q * 1.14, (ZINC * 0.5).srgb_to_linear(), Vector2.ONE, Vector2.ZERO, [-q, -p, -p, -q])
			kit.quad("steel", up + p * 1.18, up + q * 1.18, up + q * 1.14, up + p * 1.14, ZINC.srgb_to_linear())
		_fan(0, 3.42, 1.22)
		for z: float in [-0.35, 0.35]:                            # the ladder
			_r("steel", Vector3(1.72, 0.1, z), Vector3(1.72, 3.9, z), 0.022, -1, YELLOW, 6)
		for i in 11:
			_r("steel", Vector3(1.72, 0.35 + i * 0.3, -0.35), Vector3(1.72, 0.35 + i * 0.3, 0.35), 0.014, -1, YELLOW, 5)
		_r("steel", Vector3(-1.6, 0.7, 0.5), Vector3(-2.1, 0.7, 0.5), 0.11, -1, Color(0.16, 0.30, 0.20), 12)
		_r("steel", Vector3(-2.1, 0.8, 0.5), Vector3(-2.1, -0.02, 0.5), 0.11, -1, Color(0.16, 0.30, 0.20), 12))
	_make("water_tank", [], func():
		for a in 4:
			var d := Vector3(cos(PI / 4 + a * PI / 2), 0, sin(PI / 4 + a * PI / 2)) * 1.35
			var e := Vector3(cos(PI / 4 + (a + 1) * PI / 2), 0, sin(PI / 4 + (a + 1) * PI / 2)) * 1.35
			_r("steel", d, d + Vector3(0, 2.6, 0), 0.07, -1, DARK, 6)
			_r("steel", d, e + Vector3(0, 2.6, 0), 0.03, -1, DARK, 5)
			_r("steel", d + Vector3(0, 2.6, 0), e, 0.03, -1, DARK, 5)
		_r("oldwood", Vector3(0, 2.6, 0), Vector3(0, 2.72, 0), 1.75, -1, Color(0.6, 0.55, 0.5), 20)
		_r("oldwood", Vector3(0, 2.72, 0), Vector3(0, 5.6, 0), 1.6, 1.55, Color(0.62, 0.55, 0.48), 24)
		for y: float in [3.0, 3.6, 4.3, 5.1]:
			_r("steel", Vector3(0, y, 0), Vector3(0, y + 0.05, 0), 1.625, -1, DARK, 24)
		_r("steel", Vector3(0, 5.6, 0), Vector3(0, 6.7, 0), 1.75, 0.05, Color(0.28, 0.26, 0.24), 24))


# ---------------------------------------------------------------- ramps
## Not one of these stands in the city: they're for Unity, where somebody builds ways up with them (menu Dead Six, Furniture, Add).
## All of them rise away from you, toward -z. A ramp is 12 m long and climbs 3 m, and a deck is 4 m square, so they fit together.
## After steel yard ramps: checker plate between two beams that stand up as curbs, tube rails, legs with crosses between them.
const SPARE := ["ramp_steel_0_to_3m", "ramp_steel_3_to_6m", "ramp_steel_6_to_9m", "ramp_deck_3m", "ramp_deck_6m", "ramp_deck_9m", "ramp_concrete_3m", "ramp_wood_small"]
const YELLOW := Color(0.80, 0.56, 0.06)
const ZINC := Color(0.52, 0.54, 0.55)
var HULLS := {}                                  # model -> what's solid, each as eight corners


func _ramps() -> void:
	for k in 3:
		_steel_ramp("ramp_steel_%d_to_%dm" % [k * 3, k * 3 + 3], k * 3.0)
		_steel_deck("ramp_deck_%dm" % (k * 3 + 3), k * 3.0 + 3.0)
	_concrete_ramp()
	_wood_ramp()


## Solid from a to b, but its ends are low and high: `up` higher at -z than at +z.
func _hull(name: String, a: Vector3, b: Vector3, up := 0.0) -> void:
	var pts := PackedVector3Array()
	for x: float in [a.x, b.x]:
		for y: float in [a.y, b.y]:
			pts.append(Vector3(x, y, b.z))
			pts.append(Vector3(x, y + up, a.z))
	if not HULLS.has(name):
		HULLS[name] = []
	HULLS[name].append(pts)


func _slanted(length: float, high: float, base: float) -> Transform3D:
	return Transform3D(Basis(Vector3.RIGHT, atan2(high, length)), Vector3(0, base + high / 2.0, 0))


## Two legs side by side with a cross between them, from the ground up.
func _legs(name: String, z: float, high: float, w := 1.9) -> void:
	if high < 0.35:
		return
	for x: float in [-w, w]:
		_b("steel", Vector3(x - 0.07, 0.02, z - 0.07), Vector3(x + 0.07, high, z - 0.055), ZINC)      # an H beam
		_b("steel", Vector3(x - 0.07, 0.02, z + 0.055), Vector3(x + 0.07, high, z + 0.07), ZINC)
		_b("steel", Vector3(x - 0.008, 0.02, z - 0.055), Vector3(x + 0.008, high, z + 0.055), ZINC * 0.85)
		_b("steel", Vector3(x - 0.17, 0, z - 0.17), Vector3(x + 0.17, 0.02, z + 0.17), DARK)
		for q in 4:
			_r("steel", Vector3(x + (0.12 if q & 1 else -0.12), 0.02, z + (0.12 if q & 2 else -0.12)), Vector3(x + (0.12 if q & 1 else -0.12), 0.05, z + (0.12 if q & 2 else -0.12)), 0.018, -1, GREY, 6)
		_hull(name, Vector3(x - 0.07, 0, z - 0.07), Vector3(x + 0.07, high, z + 0.07))
	var rows := maxi(1, roundi(high / 3.0))
	var step := (high - 0.25) / rows
	for i in rows:
		var y := 0.15 + i * step
		if i > 0:
			_b("steel", Vector3(-w, y - 0.05, z - 0.04), Vector3(w, y + 0.05, z + 0.04), ZINC)
		if step > 1.0:
			_r("steel", Vector3(-w, y, z + 0.03), Vector3(w, y + step, z + 0.03), 0.022, -1, ZINC, 6)
			_r("steel", Vector3(w, y, z - 0.03), Vector3(-w, y + step, z - 0.03), 0.022, -1, ZINC, 6)


func _treads(x0: float, x1: float, z0: float, z1: float) -> void:
	var nx := roundi(x1 - x0)
	var nz := roundi(z1 - z0)
	for i in nx:
		for j in nz:
			var c := Color.WHITE * (0.86 + 0.14 * fmod((i / 2) * 0.37 + (j / 2) * 0.61, 1.0))      # sheets of 2 by 2 m
			c.a = 1.0
			_flat("tread", lerpf(x0, x1, float(i) / nx), lerpf(z0, z1, float(j) / nz), lerpf(x0, x1, (i + 1.0) / nx), lerpf(z0, z1, (j + 1.0) / nz), 0.0, c)
	for j in range(2, nz, 2):
		var z := lerpf(z0, z1, float(j) / nz)
		_b("steel", Vector3(x0, 0, z - 0.006), Vector3(x1, 0.003, z + 0.006), DARK, "d")


func _steel_ramp(name: String, base: float) -> void:
	_make(name, [], func():
		var long := Vector2(12, 3).length() / 2.0
		T = _slanted(12.0, 3.0, base)
		_treads(-1.94, 1.94, -long, long)
		_b("steel", Vector3(-1.94, -0.02, -long), Vector3(1.94, -0.001, long), GREY, "u")
		for s: float in [-1.0, 1.0]:
			var x := func(a: float, b: float) -> Vector2: return Vector2(minf(a * s, b * s), maxf(a * s, b * s))
			var web: Vector2 = x.call(1.94, 1.96)
			var flange: Vector2 = x.call(1.94, 2.05)
			_b("steel", Vector3(web.x, -0.30, -long), Vector3(web.y, 0.0, long - 1.35), ZINC)             # the beam gets lower where it meets the ground
			_b("steel", Vector3(web.x, -0.09, long - 1.35), Vector3(web.y, 0.0, long - 0.45), ZINC)
			_b("steel", Vector3(flange.x, -0.315, -long), Vector3(flange.y, -0.30, long - 1.35), ZINC)
			_b("steel", Vector3(web.x, 0.0, -long), Vector3(web.y, 0.20, long), YELLOW)
			_b("steel", Vector3(flange.x, 0.185, -long), Vector3(flange.y, 0.20, long), YELLOW)
			for i in 11:                                      # stiffeners
				var z := -long + 0.15 + i * (long * 2 - 1.7) / 10.0
				_b("steel", Vector3(flange.x, -0.30, z - 0.006), Vector3(flange.y, 0.185, z + 0.006), ZINC)
			for i in 7:                                       # the rail stands upright, not square to the deck
				var z := -long + 0.12 + i * (long * 2 - 0.5) / 6.0
				var foot := Vector3(s * 2.0, 0.2, z)
				_r("steel", foot, foot + T.basis.inverse() * Vector3(0, 0.86, 0), 0.024, -1, YELLOW, 8)
			for y: float in [0.62, 1.03]:
				_r("steel", Vector3(s * 2.0, y, -long + 0.12 - y * 0.24), Vector3(s * 2.0, y, long - 0.38 - y * 0.24), 0.024, -1, YELLOW, 8)
		for i in 8:
			var z := -long + 0.1 + i * 1.5
			_b("steel", Vector3(-1.94, -0.2, z - 0.04), Vector3(1.94, -0.02, z + 0.04), ZINC * 0.9, "u")
		for x: float in [-0.65, 0.65]:
			_b("steel", Vector3(x - 0.05, -0.16, -long), Vector3(x + 0.05, -0.02, long - 0.8), ZINC * 0.9, "u")
		for i in 10:                                          # black and yellow where you drive on
			_flat("tread", -1.94 + i * 0.388, long - 0.22, -1.94 + (i + 1) * 0.388, long, 0.004, YELLOW if i % 2 else BLACK)
		_on("tag", -1.9, 0.03, -1.72, 0.1, long + 0.001)
		T = Transform3D()
		for z: float in ([-5.8, -1.9] if base == 0.0 else [-5.8, -1.95, 1.95, 5.8]):
			_legs(name, z, base + 1.5 - z * 0.25 - 0.32))
	_hull(name, Vector3(-2, base - 0.2, -6), Vector3(2, base, 6), 3.0)
	for s: float in [-1.0, 1.0]:
		_hull(name, Vector3(s * 2.0 - 0.06, base - 0.2, -6), Vector3(s * 2.0 + 0.06, base + 0.21, 6), 3.0)
		for y: float in [0.64, 1.06]:
			_hull(name, Vector3(s * 2.0 - 0.03, base + y - 0.03, -6), Vector3(s * 2.0 + 0.03, base + y + 0.03, 5.6), 2.9)


func _steel_deck(name: String, high: float) -> void:
	_make(name, [], func():
		T = Transform3D(Basis(), Vector3(0, high, 0))
		_treads(-2, 2, -2, 2)
		_b("steel", Vector3(-2, -0.02, -2), Vector3(2, -0.001, 2), GREY, "u")
		for s: float in [-1.0, 1.0]:
			_b("steel", Vector3(minf(s * 2, s * 1.98), -0.30, -2), Vector3(maxf(s * 2, s * 1.98), -0.001, 2), YELLOW)
			_b("steel", Vector3(-1.98, -0.30, minf(s * 2, s * 1.98)), Vector3(1.98, -0.001, maxf(s * 2, s * 1.98)), YELLOW)
			for i in 9:
				_r("steel", Vector3(s * 2.0, -0.16, -1.8 + i * 0.45), Vector3(s * 2.012, -0.16, -1.8 + i * 0.45), 0.018, -1, GREY, 6)
				_r("steel", Vector3(-1.8 + i * 0.45, -0.16, s * 2.0), Vector3(-1.8 + i * 0.45, -0.16, s * 2.012), 0.018, -1, GREY, 6)
		for i in 4:
			_b("steel", Vector3(-1.98, -0.2, -1.2 + i * 0.8 - 0.04), Vector3(1.98, -0.02, -1.2 + i * 0.8 + 0.04), ZINC * 0.9, "u")
		T = Transform3D()
		for z: float in [-1.85, 1.85]:
			_legs(name, z, high - 0.3, 1.85)
		var rows := maxi(1, roundi(high / 3.0))                # crosses on the other two sides
		var step := (high - 0.55) / rows
		for i in rows:
			for x: float in [-1.85, 1.85]:
				_r("steel", Vector3(x + 0.03, 0.15 + i * step, -1.85), Vector3(x + 0.03, 0.15 + (i + 1) * step, 1.85), 0.022, -1, ZINC, 6)
				_r("steel", Vector3(x - 0.03, 0.15 + i * step, 1.85), Vector3(x - 0.03, 0.15 + (i + 1) * step, -1.85), 0.022, -1, ZINC, 6))
	_hull(name, Vector3(-2, high - 0.3, -2), Vector3(2, high, 2))


## Like the way up in a parking garage: poured concrete with a curb on both sides, rubbed yellow.
func _concrete_ramp() -> void:
	var name := "ramp_concrete_3m"
	_make(name, [], func():
		var p := func(x: float, y: float, z: float) -> Vector3: return Vector3(x, y, z)
		var grey := Color(0.86, 0.85, 0.82)
		var side := func(x: float, face: float, up: float) -> void:                  # a wall that follows the slope
			var pts := [p.call(x, 0, 6), p.call(x, 0, -6), p.call(x, 3 + up, -6), p.call(x, up, 6)]
			if face < 0:
				pts = [pts[1], pts[0], pts[3], pts[2]]
			kit.quad("concrete", pts[0], pts[1], pts[2], pts[3], grey.srgb_to_linear())
		kit.quad("garagefloor", Vector3(-2, 0.001, 6), Vector3(2, 0.001, 6), Vector3(2, 3, -6), Vector3(-2, 3, -6), Color(0.80, 0.79, 0.77).srgb_to_linear())
		for s: float in [-1.0, 1.0]:
			side.call(s * 2.3, s, 0.25)
			var a := minf(s * 2.0, s * 2.3)
			var b := maxf(s * 2.0, s * 2.3)
			kit.quad("concrete", Vector3(a, 0.25, 6), Vector3(b, 0.25, 6), Vector3(b, 3.25, -6), Vector3(a, 3.25, -6), grey.srgb_to_linear())
			kit.quad("concrete", Vector3(a, 0, 6), Vector3(b, 0, 6), Vector3(b, 0.25, 6), Vector3(a, 0.25, 6), grey.srgb_to_linear())
			var i := s * 2.0                                      # the inside of the curb, painted
			var lo := [Vector3(i, 0, 6), Vector3(i, 3, -6), Vector3(i, 3.25, -6), Vector3(i, 0.25, 6)]
			if s < 0:
				lo = [lo[1], lo[0], lo[3], lo[2]]
			kit.quad("paint", lo[0], lo[1], lo[2], lo[3], Color(0.75, 0.55, 0.10).srgb_to_linear())
		kit.quad("concrete", Vector3(2.3, 0, -6), Vector3(-2.3, 0, -6), Vector3(-2.3, 3, -6), Vector3(2.3, 3, -6), grey.srgb_to_linear())
		for s: float in [-1.0, 1.0]:
			_b("concrete", Vector3(minf(s * 2.0, s * 2.3), 3.0, -6), Vector3(maxf(s * 2.0, s * 2.3), 3.25, -5.99), grey, "f")
		T = _slanted(12.0, 3.0, 0.0)
		for i in 30:                                          # grooves, so tires don't slip
			_b("asphalt", Vector3(-1.9, 0.001, 5.7 - i * 0.39), Vector3(1.9, 0.008, 5.715 - i * 0.39), Color(0.70, 0.69, 0.66), "d")
		for z: float in [3.4, -2.2]:                          # arrows up
			_b("paint", Vector3(-0.09, 0.004, z - 0.4), Vector3(0.09, 0.012, z + 1.1), Color(0.78, 0.77, 0.72), "d")
			kit.tri("paint", T * Vector3(-0.38, 0.012, z - 0.4), T * Vector3(0.38, 0.012, z - 0.4), T * Vector3(0, 0.012, z - 1.3), Color(0.78, 0.77, 0.72).srgb_to_linear())
		T = Transform3D()
		for s: float in [-1.0, 1.0]:                          # where the planks of the mold met
			for i in 3:
				var z := -3.0 + i * 3.0
				_b("concrete", Vector3(minf(s * 2.3, s * 2.306), 0, z - 0.02), Vector3(maxf(s * 2.3, s * 2.306), 1.7 - z * 0.25, z + 0.02), Color(0.5, 0.49, 0.47)))
	HULLS[name] = [PackedVector3Array([Vector3(-2, 0, 6), Vector3(2, 0, 6), Vector3(-2, 0, -6), Vector3(2, 0, -6), Vector3(-2, 3, -6), Vector3(2, 3, -6)])]
	for s: float in [-1.0, 1.0]:
		var a := minf(s * 2.0, s * 2.3)
		var b := maxf(s * 2.0, s * 2.3)
		HULLS[name].append(PackedVector3Array([Vector3(a, 0, 6), Vector3(b, 0, 6), Vector3(a, 0.25, 6), Vector3(b, 0.25, 6), Vector3(a, 0, -6), Vector3(b, 0, -6), Vector3(a, 3.25, -6), Vector3(b, 3.25, -6)]))


## Knocked together from plywood and two-by-fours, for jumping.
func _wood_ramp() -> void:
	var name := "ramp_wood_small"
	_make(name, [], func():
		var pine := Color(0.80, 0.66, 0.47)
		var long := Vector2(3.6, 1.1).length() / 2.0
		T = _slanted(3.6, 1.1, 0.0)
		for i in 3:
			_b("planks", Vector3(-1.5 + i * 1.0 + 0.004, -0.02, -long), Vector3(-0.5 + i * 1.0 - 0.004, 0.0, long), Color(0.92, 0.80, 0.62) * [1.0, 0.93, 0.97][i])
			for z in 6:
				for x: float in [0.06, 0.94]:
					_r("steel", Vector3(-1.5 + i + x, 0.0, -long + 0.1 + z * 0.72), Vector3(-1.5 + i + x, 0.002, -long + 0.1 + z * 0.72), 0.008, -1, DARK, 5)
		_b("steel", Vector3(-1.5, 0.0, long - 0.22), Vector3(1.5, 0.004, long + 0.05), GREY)         # a steel plate at the bottom
		for i in 8:
			_b("paint", Vector3(-1.5 + i * 0.375, 0.0, -long), Vector3(-1.5 + (i + 1) * 0.375, 0.003, -long + 0.14), Color(0.70, 0.12, 0.07) if i % 2 else Color(0.80, 0.79, 0.74), "d")
		for x: float in [-1.46, -0.5, 0.5, 1.42]:
			_b("oldwood", Vector3(x, -0.12, -long), Vector3(x + 0.04, -0.02, long - 0.42), pine)
		T = Transform3D()
		for z: float in [-1.76, -0.85, 0.1, 0.9]:
			var high := 0.55 - z * 1.1 / 3.6 - 0.13
			for x: float in [-1.42, -0.46, 0.46, 1.38]:
				_b("oldwood", Vector3(x, 0, z), Vector3(x + 0.04, high, z + 0.09), pine * 0.94)
			_b("oldwood", Vector3(-1.5, 0.02, z + 0.09), Vector3(1.5, 0.11, z + 0.13), pine * 0.97)
		for x: float in [-1.47, 1.43]:
			_b("oldwood", Vector3(x, 0.0, -1.76), Vector3(x + 0.04, 0.09, 1.5), pine)
			_r("oldwood", Vector3(x + 0.02, 0.05, 0.1), Vector3(x + 0.02, 0.92, -1.7), 0.03, -1, pine, 4)
		_b("oldwood", Vector3(-1.5, 0.75, -1.80), Vector3(1.5, 0.93, -1.76), pine))
	HULLS[name] = [PackedVector3Array([Vector3(-1.5, 0, 1.8), Vector3(1.5, 0, 1.8), Vector3(-1.5, 0, -1.8), Vector3(1.5, 0, -1.8), Vector3(-1.5, 1.1, -1.8), Vector3(1.5, 1.1, -1.8)])]


## Puts one of each far below the streets, where dump_city.gd finds them and nobody else does.
func spares() -> void:
	kit.body("Spare")
	kit._body.collision_layer = 1 << 20
	kit.group("spare", 0.0)
	for i in SPARE.size():
		var t: Transform3D = kit.at(i * 40.0 - 160.0, -200, 0)
		kit.put(SPARE[i], t)
		for h: PackedVector3Array in HULLS[SPARE[i]]:
			kit.slope(t * h)


## The raised frame everything on a roof stands on, with the roof's skin pulled up around it and patched where it meets the roof.
func _curb(x: float, z: float, high: float) -> void:
	var skin := Color(0.66, 0.66, 0.64)
	_b("slab", Vector3(-x, 0, -z), Vector3(x, high, z), skin, "d")
	for k in 4:
		var t := T * Transform3D(Basis(Vector3.UP, k * PI / 2), Vector3.ZERO)
		var w := x if k % 2 == 0 else z
		var d := z if k % 2 == 0 else x
		kit.quad("slab", t * Vector3(-w - 0.22, 0.004, d + 0.22), t * Vector3(w + 0.22, 0.004, d + 0.22), t * Vector3(w, high * 0.45, d + 0.002), t * Vector3(-w, high * 0.45, d + 0.002), (skin * 0.95).srgb_to_linear())


## The fan under its round guard, seen from above, with a rim around it.
func _fan(x: float, y: float, r: float) -> void:
	var edge := func(k: int) -> Vector2: return Vector2(sin(TAU * k / 20.0), cos(TAU * k / 20.0))
	for k in range(0, 20, 2):
		var pts := [Vector2.ZERO, edge.call(k), edge.call(k + 1), edge.call(k + 2)]
		var at := pts.map(func(q: Vector2) -> Vector3: return T * Vector3(x + q.x * r, y, q.y * r))
		kit.printed("fan_top", at[0], at[1], at[2], at[3], Color(0.85, 0.85, 0.85))
		kit.pin(pts.map(func(q: Vector2) -> Vector2: return Vector2(0.5, 0.5) + q * 0.447), "fan_top")
	for k in 20:
		var a: Vector2 = edge.call(k) * r
		var b: Vector2 = edge.call(k + 1) * r
		_r("steel", Vector3(x + a.x, y, a.y), Vector3(x + b.x, y, b.y), 0.014, -1, DARK, 4)


## A packaged unit: the coils and their fan at one end, the hood that takes in fresh air at the other, panels between.
func _packaged(long: float, deep: float, high: float, c: Color, big: bool) -> void:
	var x := long / 2.0
	var z := deep / 2.0
	var y0 := 0.42
	var y1 := y0 + high
	var cut := -x + long * 0.44
	_curb(x - 0.12, z - 0.12, 0.3)
	_b("steel", Vector3(-x, 0.3, -z), Vector3(x, y0, z), ZINC)                       # the base rail, with holes to lift it by
	for s: float in [-1.0, 1.0]:
		for q: float in [-0.18, 0.12]:
			_b("steel", Vector3(q * long, 0.33, minf(s * z, s * (z + 0.002))), Vector3(q * long + 0.24, 0.39, maxf(s * z, s * (z + 0.002))), Color(0.16, 0.08, 0.04))
	_b("steel", Vector3(-x + 0.03, y0, -z + 0.03), Vector3(cut, y1 - 0.05, z - 0.03), BLACK, "ud")
	_s("steel", Vector3(cut, y0, -z + 0.02), Vector3(x - 0.01, y1 - 0.05, z - 0.02), c, 0.01)
	_s("steel", Vector3(-x - 0.03, y1 - 0.05, -z - 0.03), Vector3(x + 0.03, y1 + 0.02, z + 0.03), c * 1.05, 0.015)
	var back := Transform3D(Basis(Vector3.UP, PI), Vector3.ZERO)
	var left := Transform3D(Basis(Vector3.UP, -PI / 2), Vector3.ZERO)
	var part := Rect2(0, 0, minf(1.0, cut + x), minf(1.0, high))
	_on("coil", -x + 0.05, y0 + 0.02, cut, y1 - 0.06, z - 0.028, Color.WHITE, part)
	_on("coil", -cut, y0 + 0.02, x - 0.05, y1 - 0.06, z - 0.028, Color.WHITE, part, back)
	for k in 2:
		_on("coil", -z + 0.05 + k * (z - 0.05), y0 + 0.02, k * (z - 0.05), y1 - 0.06, x - 0.028, Color.WHITE, Rect2(0, 0, minf(1.0, z), part.size.y), left)
	for q: Array in [[-x, -z], [-x, z - 0.07], [cut - 0.04, -z], [cut - 0.04, z - 0.07]]:         # corner posts
		_b("steel", Vector3(q[0], y0, q[1]), Vector3(q[0] + 0.07, y1 - 0.05, q[1] + 0.07), c)
	var r := minf(z - 0.06, (cut + x) / 2.0 - 0.04)
	var fx := (-x + cut) / 2.0
	_fan(fx, y1 + 0.022, r)
	# panels, a sticker, the disconnect switch
	var wide := x - cut
	for s: float in [1.0, -1.0]:
		var t := Transform3D() if s > 0 else back
		var a := cut + 0.08 if s > 0 else -x + 0.08
		kit.soft("steel", T * t, Vector3(a, y0 + 0.08, z - 0.02), Vector3(a + wide * 0.42, y1 - 0.13, z + 0.002), c * 0.97, 0.008)
		kit.soft("steel", T * t, Vector3(a + wide * 0.47, y0 + 0.08, z - 0.02), Vector3(a + wide * 0.94 - 0.03, y1 - 0.13, z + 0.002), c * 0.97, 0.008)
		for i in 4:
			kit.box("steel", T * t, Vector3(a + 0.03 + (i % 2) * (wide * 0.42 - 0.09), y0 + 0.13 + (i / 2) * (high - 0.36), z + 0.002), Vector3(a + 0.06 + (i % 2) * (wide * 0.42 - 0.09), y0 + 0.16 + (i / 2) * (high - 0.36), z + 0.008), DARK)
	_on("hazard", cut + 0.16, y0 + high * 0.52, cut + 0.36, y0 + high * 0.52 + 0.133, z + 0.004)
	_on("tag", cut + 0.16, y0 + 0.16, cut + 0.36, y0 + 0.245, z + 0.004)
	_s("steel", Vector3(cut + wide * 0.36, y0 + 0.3, -z - 0.09), Vector3(cut + wide * 0.36 + 0.2, y0 + 0.62, -z + 0.01), GREY)
	_r("steel", Vector3(cut + wide * 0.36 + 0.1, y0 + 0.32, -z - 0.05), Vector3(cut + wide * 0.36 + 0.1, 0, -z - 0.05), 0.018, -1, GREY, 6)
	# the hood
	var hx0 := cut + wide * 0.5
	var hy := y0 + high * 0.56
	var out := 0.62 if big else 0.42
	var top := y1 - 0.12
	var p := [Vector3(hx0, top, z), Vector3(x - 0.05, top, z), Vector3(x - 0.05, hy + 0.13, z + out), Vector3(hx0, hy + 0.13, z + out)]
	kit.quad("steel", p[3], p[2], p[1], p[0], (c * 1.03).srgb_to_linear())
	kit.quad("steel", Vector3(hx0, hy + 0.05, z + out), Vector3(x - 0.05, hy + 0.05, z + out), p[2], p[3], c.srgb_to_linear())
	for e: float in [hx0, x - 0.05]:
		var q := [Vector3(e, hy, z), Vector3(e, hy + 0.05, z + out), Vector3(e, hy + 0.13, z + out), Vector3(e, top, z)]
		kit.quad("steel", q[0], q[1], q[2], q[3], (c * 0.95).srgb_to_linear())
		kit.quad("steel", q[3], q[2], q[1], q[0], (c * 0.95).srgb_to_linear())
	kit.quad("steel", Vector3(hx0, hy + 0.02, z + 0.02), Vector3(x - 0.05, hy + 0.02, z + 0.02), Vector3(x - 0.05, hy + 0.06, z + out - 0.01), Vector3(hx0, hy + 0.06, z + out - 0.01), Color(0.02, 0.02, 0.02))
	kit.quad("steel", Vector3(hx0, hy + 0.06, z + out - 0.01), Vector3(x - 0.05, hy + 0.06, z + out - 0.01), Vector3(x - 0.05, hy + 0.02, z + 0.02), Vector3(hx0, hy + 0.02, z + 0.02), Color(0.02, 0.02, 0.02))
	if big:                                                   # and the slats under it that let old air out
		for i in 5:
			var y := y0 + 0.1 + i * 0.12
			kit.quad("steel", Vector3(hx0 + 0.03, y, z + 0.035), Vector3(x - 0.09, y, z + 0.035), Vector3(x - 0.09, y + 0.115, z + 0.006), Vector3(hx0 + 0.03, y + 0.115, z + 0.006), (ZINC * 1.05).srgb_to_linear())


# ---------------------------------------------------------------- streets
## A galvanized steel pole like along American streets: a tapered pole bolted to the ground, a curved arm, and a flat
## "cobra head" lamp. All in one surface laid in meters, so thinning it out can't tear a picture apart.
func _street_lamp() -> void:
	var zinc := Color(0.66, 0.68, 0.69)
	var worn := Color(0.50, 0.51, 0.52)
	_s("concrete", Vector3(-0.24, -0.02, -0.24), Vector3(0.24, 0.04, 0.24), Color(0.75, 0.74, 0.72), 0.02)
	_s("steel", Vector3(-0.17, 0.04, -0.17), Vector3(0.17, 0.065, 0.17), worn, 0.006)
	for x: float in [-0.125, 0.125]:                 # the four bolts it stands on
		for z: float in [-0.125, 0.125]:
			_r("steel", Vector3(x, 0.065, z), Vector3(x, 0.10, z), 0.024, -1, worn, 6)
			_r("steel", Vector3(x, 0.10, z), Vector3(x, 0.135, z), 0.012, -1, worn, 6)
	_r("steel", Vector3(0, 0.065, 0), Vector3(0, 0.10, 0), 0.115, 0.095, worn, 18)       # the weld
	_r("steel", Vector3(0, 0.10, 0), Vector3(0, 6.05, 0), 0.090, 0.056, zinc, 18)
	_r("steel", Vector3(0, 6.05, 0), Vector3(0, 6.09, 0), 0.066, 0.060, worn, 14)
	_r("steel", Vector3(0, 6.09, 0), Vector3(0, 6.13, 0), 0.060, 0.015, worn, 14)
	# the little door to its wires, with two screws, and the number plate
	_s("steel", Vector3(-0.045, 0.46, 0.070), Vector3(0.045, 0.66, 0.094), worn, 0.008)
	for h: float in [0.485, 0.635]:
		_r("steel", Vector3(0, h, 0.094), Vector3(0, h, 0.099), 0.009, -1, DARK, 6)
	_s("steel", Vector3(-0.03, 1.92, 0.068), Vector3(0.03, 2.06, 0.084), LIGHT, 0.004)
	_on("tag", -0.025, 1.925, 0.025, 2.055, 0.0845)
	for h: float in [1.86, 2.12]:                    # steel bands around it
		_r("steel", Vector3(0, h, 0), Vector3(0, h + 0.018, 0), 0.0825, -1, worn, 18)
	# the arm: a clamp on the pole, then a curve that flattens out
	_r("steel", Vector3(0, 5.70, 0), Vector3(0, 5.98, 0), 0.072, -1, worn, 14)
	var arm := [Vector3(0, 5.84, 0.05)]
	for i in 9:
		var k := (i + 1) / 9.0
		arm.append(Vector3(0, 5.84 + 0.68 * sin(k * PI / 2), 0.05 + 1.95 * k))
	for i in 9:
		_r("steel", arm[i], arm[i + 1], lerpf(0.036, 0.028, i / 9.0), lerpf(0.036, 0.028, (i + 1) / 9.0), zinc, 10)
	# the head: a round-backed shell, open below where the glass is (lamp_glow)
	_r("steel", Vector3(0, 6.52, 1.94), Vector3(0, 6.52, 2.12), 0.040, 0.052, worn, 12)
	var outline := [[2.06, 0.055, 0.050], [2.16, 0.105, 0.075], [2.32, 0.140, 0.092], [2.50, 0.142, 0.088], [2.64, 0.115, 0.066], [2.72, 0.060, 0.034]]     # z, half width, height
	var ring := func(o: Array, j: int) -> Vector3:
		var a := PI * j / 8.0
		return Vector3(cos(a) * o[1], 6.475 + sin(a) * o[2], o[0])
	var out := func(j: int) -> Vector3: return Vector3(cos(PI * j / 8.0), sin(PI * j / 8.0), 0).normalized()
	var paint: Color = Color(0.58, 0.60, 0.61).srgb_to_linear()
	for i in outline.size() - 1:
		for j in 8:
			kit.quad("steel", ring.call(outline[i + 1], j), ring.call(outline[i], j), ring.call(outline[i], j + 1), ring.call(outline[i + 1], j + 1), paint, Vector2.ONE, Vector2.ZERO,
				[out.call(j), out.call(j), out.call(j + 1), out.call(j + 1)])
		kit.quad("steel", ring.call(outline[i], 0), ring.call(outline[i + 1], 0), ring.call(outline[i + 1], 8), ring.call(outline[i], 8), paint)
	for k: Array in [[0, -1.0], [outline.size() - 1, 1.0]]:
		for j in range(1, 8):
			var p := [ring.call(outline[k[0]], 0), ring.call(outline[k[0]], j), ring.call(outline[k[0]], j + 1)]
			if k[1] > 0:
				kit.tri("steel", p[0], p[1], p[2], paint)
			else:
				kit.tri("steel", p[0], p[2], p[1], paint)
	_r("steel", Vector3(0, 6.56, 2.36), Vector3(0, 6.60, 2.36), 0.030, -1, DARK, 10)     # the eye that switches it on at dusk
	_r("steel", Vector3(0, 6.60, 2.36), Vector3(0, 6.62, 2.36), 0.030, 0.012, DARK, 10)


## A wanted poster, wrapped a little around a street lamp and held by two strips of silver tape. The pole stands at 0,0, and
## the poster looks along +z. Its paper is cut where the torn edge is drawn (prints/wanted.json).
func _wanted(k: int) -> void:
	var e: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://tools/city/prints/wanted.json"))
	var rows: int = e["left"].size() - 1
	var cols: int = e["top"].size() - 1
	const W := 0.30
	const H := 0.40
	var tilt: float = deg_to_rad([2.2, -3.0, 0.8][k])
	var curl: float = [1.0, 0.6, 1.4][k]
	var mid: float = [1.60, 1.56, 1.63][k]
	# from a place on the flat paper (from its middle) to the world: tight around the front of the pole, then away from it
	var on := func(x: float, y: float, up: float) -> Vector3:
		var a := x * cos(tilt) - y * sin(tilt)
		var h := mid + x * sin(tilt) + y * cos(tilt)
		var r := lerpf(0.090, 0.056, (h - 0.1) / 5.95) + 0.0015
		var tight := 0.042
		var b := maxf(absf(a) - tight, 0.0)
		var turn := minf(absf(a), tight) / r
		var far := 0.24
		var p := Vector2(sin(turn), cos(turn)) * r + Vector2(cos(turn + b / far / 2.0), -sin(turn + b / far / 2.0)) * b
		var out := Vector2(sin(turn + b / far), cos(turn + b / far))
		var loose := pow(clampf(b / 0.1, 0.0, 1.0), 2.0) * maxf(1.0 - pow(y / 0.16, 2.0), 0.0) * 0.012      # the sides stand off between the tapes
		loose += pow(clampf((absf(y) - 0.178) / 0.022, 0.0, 1.0), 2.0) * clampf(absf(x) / 0.15, 0.1, 1.0) * 0.014      # and the corners curl
		p += out * (up + loose * curl)
		return Vector3(p.x * signf(a), h, p.y)
	var facing := func(x: float, y: float) -> Vector3:
		var d := 0.004
		return (on.call(x + d, y, 0.0) - on.call(x - d, y, 0.0)).cross(on.call(x, y + d, 0.0) - on.call(x, y - d, 0.0)).normalized()
	var spot := func(i: int, j: int) -> Vector2:                    # millimetres on the picture, from its upper left
		var s := float(i) / cols
		var t := float(j) / rows
		return Vector2(lerpf(e["left"][j], 300.0 - e["right"][j], s), lerpf(e["top"][i], 400.0 - e["bottom"][i], t))
	for j in rows:
		for i in cols:
			var q := [spot.call(i, j + 1), spot.call(i + 1, j + 1), spot.call(i + 1, j), spot.call(i, j)]
			var at := q.map(func(v: Vector2) -> Vector3: return on.call(v.x / 1000.0 - W / 2, H / 2 - v.y / 1000.0, 0.0))
			var n := q.map(func(v: Vector2) -> Vector3: return facing.call(v.x / 1000.0 - W / 2, H / 2 - v.y / 1000.0))
			var uv := q.map(func(v: Vector2) -> Vector2: return Vector2(v.x / 300.0, v.y / 400.0))
			kit.printed("wanted", at[0], at[1], at[2], at[3], Color.WHITE, Rect2(0, 0, 1, 1), n)
			kit.pin(uv, "wanted")
			if i < 5 or i >= cols - 5 or j >= rows - 2 or j < 2:            # its blank back, where it stands off
				kit.printed("wanted", at[1], at[0], at[3], at[2], Color(0.80, 0.76, 0.68), Rect2(0, 0, 1, 1), [-n[1], -n[0], -n[3], -n[2]])
				kit.pin([Vector2(0.1, 0.5), Vector2(0.12, 0.5), Vector2(0.12, 0.45), Vector2(0.1, 0.45)], "wanted")
	# the tape: over the paper, then straight to the pole and around its back
	for y: float in [H / 2 - 0.019, -H / 2 + 0.020]:
		var path := []
		for i in 15:
			path.append(-0.140 + 0.020 * i)
		var strip := func(h: float) -> Array:
			var all := path.map(func(x: float) -> Vector3: return on.call(x, h, 0.0012))
			var last: Vector3 = all[-1]
			var first: Vector3 = all[0]
			var r := lerpf(0.090, 0.056, (last.y - 0.1) / 5.95) + 0.002
			var a0 := atan2(last.x, last.z) + acos(clampf(r / Vector2(last.x, last.z).length(), 0.0, 1.0))
			var a1 := TAU + atan2(first.x, first.z) - acos(clampf(r / Vector2(first.x, first.z).length(), 0.0, 1.0))
			for i in 9:
				var a := lerpf(a0, a1, i / 8.0)
				all.append(Vector3(sin(a) * r, lerpf(last.y, first.y, (i + 1) / 10.0), cos(a) * r))
			all.append(first)
			return all
		var low: Array = strip.call(y - 0.0125)
		var high: Array = strip.call(y + 0.0125)
		var c := Color(0.86, 0.87, 0.88).srgb_to_linear()
		for i in low.size() - 1:
			kit.quad("steel", low[i], low[i + 1], high[i + 1], high[i], c)


func _street() -> void:
	for k in 3:
		_make("wanted_%d" % k, [], func(): _wanted(k))
	for k in 3:
		_make("tree_%d" % k, [], func(): _tree(k))
		SIZE["tree_%d" % k] = Vector3(0.17, 3.0, 0.17)
	_make("street_lamp", [], _street_lamp)
	_make("lamp_glow", [], func():                                 # the lit glass under a street lamp's head
		_s("glow_warm", Vector3(-0.09, 6.43, 2.2), Vector3(0.09, 6.47, 2.6), Color.WHITE, 0.015))
	_make("canal_lamp", [0.09, 3.4, 0.09], func():
		var c := Color(0.05, 0.07, 0.06)
		_r("steel", Vector3.ZERO, Vector3(0, 0.5, 0), 0.10, 0.07, c, 12)
		_r("steel", Vector3(0, 0.5, 0), Vector3(0, 3.2, 0), 0.045, 0.035, c, 10)
		_r("steel", Vector3(0, 3.2, 0), Vector3(0, 3.28, 0), 0.14, 0.17, c, 12)
		_r("glow_warm", Vector3(0, 3.28, 0), Vector3(0, 3.62, 0), 0.13, 0.16, Color.WHITE, 12)
		_r("steel", Vector3(0, 3.62, 0), Vector3(0, 3.85, 0), 0.22, 0.02, c, 12))
	_make("window_ac", [], func():
		_s("steel", Vector3(-0.3, 0.02, -0.1), Vector3(0.3, 0.4, 0.38), CREAM, 0.012)
		for i in 9:
			_b("steel", Vector3(-0.26, 0.06 + i * 0.035, 0.38), Vector3(0.26, 0.075 + i * 0.035, 0.388), DARK, "b")
		for x: float in [-0.25, 0.25]:
			_r("steel", Vector3(x, 0.02, 0.35), Vector3(x, -0.35, 0.0), 0.012, -1, DARK, 5))
	_make("tree_grate", [], func():
		for i in 10:
			_b("steel", Vector3(-0.7, 0, -0.7 + i * 0.145), Vector3(0.7, 0.012, -0.61 + i * 0.145), Color(0.13, 0.11, 0.10), "d")
		_b("dirt", Vector3(-0.7, -0.01, -0.7), Vector3(0.7, 0.003, 0.7), Color(0.6, 0.6, 0.6), "d"))
	_make("litter_bin", [0.27, 1.0, 0.27], func():
		for i in 20:
			var a := TAU * i / 20
			kit.box("steel", Transform3D(Basis(Vector3.UP, a), Vector3(sin(a), 0, cos(a)) * 0.27), Vector3(-0.025, 0.08, -0.006), Vector3(0.025, 0.92, 0.006), Color(0.06, 0.09, 0.07))
		_r("steel", Vector3(0, 0.06, 0), Vector3(0, 0.86, 0), 0.24, -1, BLACK, 16)
		_r("steel", Vector3(0, 0.90, 0), Vector3(0, 0.96, 0), 0.31, 0.24, Color(0.06, 0.09, 0.07), 20)
		_r("steel", Vector3(0, 0.961, 0), Vector3(0, 0.962, 0), 0.17, -1, BLACK, 16))
	_make("sign_pole", [], func():
		_r("steel", Vector3.ZERO, Vector3(0, 2.75, 0), 0.03, -1, GREY, 8)
		_b("steel", Vector3(-0.23, 2.1, 0.03), Vector3(0.23, 2.7, 0.034), Color(0.85, 0.85, 0.83))
		_on("noparking", -0.23, 2.1, 0.23, 2.7, 0.0355))
	_make("street_bench", [0.9, 0.45, 0.28], func():
		for x: float in [-0.78, 0.0, 0.78]:
			_s("steel", Vector3(x - 0.03, 0, -0.25), Vector3(x + 0.03, 0.42, 0.25), BLACK)
			kit.soft("steel", Transform3D(Basis(Vector3.RIGHT, -0.2), Vector3(x, 0.4, -0.23)), Vector3(-0.03, 0, -0.03), Vector3(0.03, 0.5, 0.03), BLACK, 0.01)
		for i in 5:
			_s("oldwood", Vector3(-0.9, 0.42, -0.23 + i * 0.1), Vector3(0.9, 0.455, -0.15 + i * 0.1), Color(0.75, 0.6, 0.5))
		for i in 4:
			kit.soft("oldwood", Transform3D(Basis(Vector3.RIGHT, -0.2), Vector3(0, 0.5 + i * 0.105, -0.22 - i * 0.021)), Vector3(-0.9, 0, -0.01), Vector3(0.9, 0.085, 0.025), Color(0.75, 0.6, 0.5), 0.008))
	_make("dumpster", [0.95, 1.35, 0.62], func():
		var c := Color(0.09, 0.20, 0.15)
		_s("steel", Vector3(-0.93, 0.16, -0.55), Vector3(0.93, 1.22, 0.6), c, 0.03)
		for x: float in [-0.75, -0.42, 0.42, 0.75]:
			_b("steel", Vector3(x - 0.04, 0.2, 0.6), Vector3(x + 0.04, 1.2, 0.64), c, "b")
		_s("steel", Vector3(-0.98, 1.16, -0.6), Vector3(0.98, 1.23, 0.65), c * 0.8, 0.01)
		for s: float in [-1.0, 1.0]:
			kit.soft("steel", Transform3D(Basis(Vector3.RIGHT, 0.09 + (0.10 if s > 0 else 0.0)), Vector3(s * 0.48, 1.24, -0.56)), Vector3(-0.46, 0, 0), Vector3(0.46, 0.05, 1.2), Color(0.07, 0.07, 0.07), 0.02)
			_on("dumpster", -0.36, 0.42, 0.36, 0.94, 0.6015 if s > 0 else 0.5515, c * 2.2, Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.UP, 0.0 if s > 0 else PI), Vector3.ZERO))
			for z: float in [-0.42, 0.45]:
				_r("steel", Vector3(s * 0.8 - 0.03, 0.08, z), Vector3(s * 0.8 + 0.03, 0.08, z), 0.08, -1, BLACK, 10))
	_make("mailbox", [0.28, 1.2, 0.26], func():
		var c := Color(0.06, 0.13, 0.32)
		for x: float in [-0.2, 0.2]:
			for z: float in [-0.18, 0.18]:
				_b("steel", Vector3(x - 0.02, 0, z - 0.02), Vector3(x + 0.02, 0.2, z + 0.02), DARK)
		_s("steel", Vector3(-0.27, 0.18, -0.25), Vector3(0.27, 1.0, 0.25), c, 0.02)
		for i in 10:
			var a := PI * i / 10
			var e := PI * (i + 1) / 10
			var p := [Vector3(-0.27, 1.0 + sin(a) * 0.25, cos(a) * 0.25), Vector3(0.27, 1.0 + sin(a) * 0.25, cos(a) * 0.25), Vector3(0.27, 1.0 + sin(e) * 0.25, cos(e) * 0.25), Vector3(-0.27, 1.0 + sin(e) * 0.25, cos(e) * 0.25)]
			kit.quad("steel", p[0], p[1], p[2], p[3], c.srgb_to_linear())
			kit.tri("steel", Vector3(0.27, 1.0, 0), p[2], p[1], c.srgb_to_linear())
			kit.tri("steel", Vector3(-0.27, 1.0, 0), p[0], p[3], c.srgb_to_linear())
		_b("steel", Vector3(-0.2, 1.02, 0.24), Vector3(0.2, 1.14, 0.255), c * 0.6)
		for k in 4:
			_on("post", -0.2, 0.5, 0.2, 0.86, 0.2715 if k % 2 else 0.2515, Color.WHITE * 0.8, Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.UP, PI / 2 * k), Vector3.ZERO)))
	_make("bus_shelter", [], func():
		for x: float in [-1.9, 1.9]:
			_b("steel", Vector3(x - 0.04, 0, -0.7), Vector3(x + 0.04, 2.4, -0.62), DARK)
			_b("steel", Vector3(x - 0.04, 0, 0.55), Vector3(x + 0.04, 2.4, 0.63), DARK)
			_b("glass", Vector3(x - 0.006, 0.25, -0.6), Vector3(x + 0.006, 2.2, 0.55))
		_b("glass", Vector3(-1.86, 0.25, -0.665), Vector3(1.86, 2.2, -0.655))
		_s("steel", Vector3(-2.1, 2.4, -0.85), Vector3(2.1, 2.52, 0.85), DARK, 0.03)
		_b("glow_white", Vector3(-1.5, 2.385, -0.06), Vector3(1.5, 2.4, 0.0))
		_s("oldwood", Vector3(-1.5, 0.45, -0.58), Vector3(0.9, 0.5, -0.2), Color(0.7, 0.6, 0.5))
		_b("steel", Vector3(1.84, 0.4, -0.52), Vector3(1.94, 2.15, 0.5), DARK)                        # the ad at its end, on both sides
		for k: float in [-1.0, 1.0]:
			var x := 1.89 + k * 0.0515
			kit.printed("timetable", Vector3(x, 0.45, -0.01 + 0.47 * k), Vector3(x, 0.45, -0.01 - 0.47 * k), Vector3(x, 2.1, -0.01 - 0.47 * k), Vector3(x, 2.1, -0.01 + 0.47 * k))
		_on("paper_4", 1.0, 1.1, 1.42, 1.7, -0.654)
		for x: float in [-1.3, 0.7]:
			_b("steel", Vector3(x - 0.03, 0, -0.5), Vector3(x + 0.03, 0.45, -0.3), DARK))
	_make("jersey", [1.5, 0.82, 0.3], func():
		var c := Color(0.95, 0.94, 0.9)
		var o := [Vector2(0.30, 0), Vector2(0.30, 0.08), Vector2(0.17, 0.33), Vector2(0.09, 0.81), Vector2(-0.09, 0.81), Vector2(-0.17, 0.33), Vector2(-0.30, 0.08), Vector2(-0.30, 0)]
		for i in 7:
			kit.quad("concrete", Vector3(-1.5, o[i].y, o[i].x), Vector3(1.5, o[i].y, o[i].x), Vector3(1.5, o[i + 1].y, o[i + 1].x), Vector3(-1.5, o[i + 1].y, o[i + 1].x), c)
		for s: float in [-1.5, 1.5]:
			for i in range(1, 7):
				if s > 0: kit.tri("concrete", Vector3(s, 0, 0.3), Vector3(s, o[i + 1].y, o[i + 1].x), Vector3(s, o[i].y, o[i].x), c)
				else: kit.tri("concrete", Vector3(s, 0, 0.3), Vector3(s, o[i].y, o[i].x), Vector3(s, o[i + 1].y, o[i + 1].x), c))
	_make("rail_panel", [], func():          # 2 m of iron railing along the canal
		var c := Color(0.07, 0.09, 0.08)
		for y: float in [0.12, 1.02]:
			_b("steel", Vector3(-1, y, -0.02), Vector3(1, y + 0.045, 0.02), c)
		_s("steel", Vector3(-0.035, 0, -0.035), Vector3(0.035, 1.12, 0.035), c)
		for i in 16:
			_r("steel", Vector3(-0.94 + i * 0.125, 0.14, 0), Vector3(-0.94 + i * 0.125, 1.03, 0), 0.009, -1, c, 5))
	_make("fence_panel", [], func():         # 3 m of chain link
		for y: float in [0.05, 1.98]:
			_r("steel", Vector3(-1.5, y, 0), Vector3(1.5, y, 0), 0.02, -1, GREY, 6)
		_r("steel", Vector3(-1.5, 0, 0), Vector3(-1.5, 2.1, 0), 0.03, -1, GREY, 8)
		kit.quad("uv_chain", Vector3(-1.5, 0.05, 0), Vector3(1.5, 0.05, 0), Vector3(1.5, 1.98, 0), Vector3(-1.5, 1.98, 0), Color.WHITE, Vector2(3.0, 1.93)))
	_make("gas_pump", [0.5, 1.75, 0.3], func():
		_s("steel", Vector3(-0.48, 0.0, -0.28), Vector3(0.48, 1.72, 0.28), Color(0.72, 0.73, 0.72), 0.03)
		for s: float in [-1.0, 1.0]:
			var t := Transform3D(Basis(Vector3.UP, 0.0 if s > 0 else PI), Vector3.ZERO)
			_on("pump", -0.45, 0.06, 0.45, 1.68, 0.2815, Color.WHITE, Rect2(0, 0, 1, 1), t)
		for x: float in [-0.5, 0.5]:
			for i in 7:
				var a := Vector3(x + signf(x) * (0.02 + 0.13 * sin(PI * i / 7.0)), 1.45 - 1.1 * sin(PI * 0.5 * i / 7.0), 0.05)
				var b := Vector3(x + signf(x) * (0.02 + 0.13 * sin(PI * (i + 1) / 7.0)), 1.45 - 1.1 * sin(PI * 0.5 * (i + 1) / 7.0), 0.05)
				_r("steel", a, b, 0.016, -1, BLACK, 6))


func _tree(k: int) -> void:
	var r := RandomNumberGenerator.new()
	r.seed = 40 + k * 7
	var todo := [[Vector3.ZERO, Vector3(r.randf_range(-0.06, 0.06), 1, r.randf_range(-0.06, 0.06)).normalized(), r.randf_range(0.10, 0.14), 2.3, 0]]
	while not todo.is_empty():
		var q: Array = todo.pop_back()
		var p: Vector3 = q[0]
		var d: Vector3 = q[1]
		var w: float = q[2]
		var level: int = q[4]
		var parts := 3 if level < 2 else 2
		for i in parts:
			var e: Vector3 = p + d * (q[3] / parts)
			var w2: float = w * (0.90 if level < 4 else 0.7)
			_r("bark", p, e, w * (1.35 if level == 0 and i == 0 else 1.0), w2, Color(0.9, 0.88, 0.85), 8 if level == 0 else 5 if level < 3 else 3)
			p = e
			w = w2
			d = (d + Vector3(r.randf_range(-0.16, 0.16), r.randf_range(-0.02, 0.10), r.randf_range(-0.16, 0.16))).normalized()
			if level > 0 and level < 4 and r.randf() < 0.5:
				var s := d.cross(Vector3(r.randf_range(-1, 1), r.randf_range(-1, 1), r.randf_range(-1, 1))).normalized()
				todo.append([p, (d * 0.6 + s * 0.7 + Vector3(0, 0.15, 0)).normalized(), w * 0.45, q[3] * 0.55, level + 1])
		if level < 5:
			var n := 4 if level == 0 else 2 if level < 4 else r.randi_range(1, 2)
			var turn := r.randf() * TAU
			for i in n:
				var a := turn + TAU * i / n + r.randf_range(-0.4, 0.4)
				var s := d.cross(Vector3(cos(a), 0.1, sin(a))).normalized()
				var open := r.randf_range(0.35, 0.75)
				todo.append([p, (d * cos(open) + s * sin(open) + Vector3(0, 0.12, 0)).normalized(), w * (0.62 if level == 0 else 0.70), q[3] * r.randf_range(0.66, 0.84), level + 1])


# ---------------------------------------------------------------- shops
# what stands on shelves: print, how, width, height, depth (all in meters), and how much of the picture is the front
const CEREAL := [["cereal_0", "box", 0.19, 0.28, 0.06, 0.754], ["cereal_1", "box", 0.19, 0.28, 0.06, 0.754], ["cereal_2", "box", 0.19, 0.28, 0.06, 0.754], ["cereal_3", "box", 0.19, 0.28, 0.06, 0.754],
	["cereal_4", "box", 0.19, 0.28, 0.06, 0.754], ["cereal_5", "box", 0.19, 0.28, 0.06, 0.754], ["cereal_6", "box", 0.19, 0.28, 0.06, 0.754]]
const CANS := [["can_0", "can", 0.074, 0.1], ["can_1", "can", 0.074, 0.1], ["can_2", "can", 0.074, 0.1], ["can_3", "can", 0.086, 0.115], ["can_4", "can", 0.074, 0.1], ["can_5", "can", 0.074, 0.1], ["can_6", "can", 0.086, 0.06], ["can_7", "can", 0.086, 0.115]]
const BAGS := [["bag_0", "bag", 0.17, 0.235], ["bag_1", "bag", 0.17, 0.235], ["bag_2", "bag", 0.17, 0.235], ["bag_3", "bag", 0.17, 0.235], ["bag_4", "bag", 0.17, 0.235], ["bag_5", "bag", 0.17, 0.235]]
const DRY := [["box_pasta", "box", 0.09, 0.19, 0.05, 0.643], ["box_crackers", "box", 0.13, 0.19, 0.06, 0.684], ["box_tea", "box", 0.14, 0.09, 0.075, 0.651], ["box_cookies", "box", 0.16, 0.12, 0.06, 0.727], ["box_rice", "box", 0.12, 0.18, 0.055, 0.686]]
const CLEAN := [["box_soap", "box", 0.17, 0.24, 0.08, 0.68], ["box_tissues", "box", 0.22, 0.10, 0.11, 0.667], ["box_trash", "box", 0.15, 0.11, 0.07, 0.682], ["wash_0", "bottle", 0.06, 0.13], ["wash_1", "bottle", 0.06, 0.13], ["wash_4", "bottle", 0.07, 0.15]]
const DRINKS := [["drink_0", "bottle", 0.068, 0.15], ["drink_1", "bottle", 0.068, 0.15], ["drink_3", "bottle", 0.068, 0.15], ["drink_4", "bottle", 0.068, 0.15], ["drink_8", "bottle", 0.068, 0.15]]
const MEDS := [["pill_0", "box", 0.11, 0.07, 0.032, 0.775], ["pill_1", "box", 0.11, 0.07, 0.032, 0.775], ["pill_2", "box", 0.11, 0.07, 0.032, 0.775], ["pill_3", "box", 0.11, 0.07, 0.032, 0.775], ["pill_4", "box", 0.11, 0.07, 0.032, 0.775], ["pill_5", "box", 0.11, 0.07, 0.032, 0.775],
	["pill_6", "box", 0.11, 0.07, 0.032, 0.775], ["pill_7", "box", 0.11, 0.07, 0.032, 0.775], ["rx_0", "jar", 0.042, 0.06], ["rx_1", "jar", 0.042, 0.06], ["rx_2", "jar", 0.042, 0.06], ["wash_2", "bottle", 0.055, 0.1], ["wash_3", "bottle", 0.055, 0.1]]
const TOOLS := [["tool_0", "box", 0.30, 0.23, 0.10, 0.75], ["tool_1", "box", 0.14, 0.09, 0.09, 0.609], ["tool_2", "box", 0.16, 0.11, 0.06, 0.727], ["tool_3", "box", 0.28, 0.15, 0.09, 0.757], ["spray_0", "bottle", 0.1, 0.19], ["spray_1", "bottle", 0.066, 0.18], ["spray_2", "bottle", 0.066, 0.18], ["paint_0", "can", 0.17, 0.18], ["paint_1", "can", 0.17, 0.18]]
const TECH := [["tech_0", "box", 0.19, 0.22, 0.08, 0.704], ["tech_1", "box", 0.10, 0.17, 0.05, 0.667], ["tech_2", "box", 0.26, 0.17, 0.09, 0.743], ["tech_3", "box", 0.38, 0.26, 0.12, 0.76], ["tech_4", "box", 0.20, 0.14, 0.10, 0.667]]


## A cardboard box with its labels, tape and stamps.
func _carton(a: Vector3, b: Vector3, r: RandomNumberGenerator) -> void:
	var c := Color.WHITE * r.randf_range(0.78, 1.0)
	var n := r.randi() % 3
	for i in 4:
		var u: Vector3 = [Vector3(a.x, a.y, b.z), Vector3(b.x, a.y, b.z), Vector3(b.x, a.y, a.z), a][i]
		var v: Vector3 = [Vector3(b.x, a.y, b.z), Vector3(b.x, a.y, a.z), a, Vector3(a.x, a.y, b.z)][i]
		var up := Vector3(0, b.y - a.y, 0)
		kit.printed("carton_%d" % ((n + (i % 2)) % 3), T * u, T * v, T * (v + up), T * (u + up), c)
	kit.printed("carton_top", T * Vector3(a.x, b.y, b.z), T * b, T * Vector3(b.x, b.y, a.z), T * Vector3(a.x, b.y, a.z), c)


## One product. x = its left side, z = where its front is.
func _good(g: Array, x: float, y: float, z: float, r: RandomNumberGenerator) -> void:
	var c := Color.WHITE * r.randf_range(0.82, 1.0)
	var w: float = g[2]
	var h: float = g[3]
	var m := Vector3(x + w / 2, y, z - w / 2)
	match g[1]:
		"box":
			_pack(g[0], Vector3(x, y, z - g[4]), Vector3(x + w, y + h, z), c, g[5], r.randf_range(-0.05, 0.05))
		"bag":
			_bag(g[0], Vector3(x + w / 2, y, z - 0.05), w, h, r.randf_range(-0.12, 0.12), c)
		"can":
			_wrap(g[0], m, h, w / 2, -1, r.randf_range(-0.5, 0.5), c, 11)
			for i in 10:                                            # the lid
				kit.tri("steel", T * (m + Vector3(0, h - 0.002, 0)), T * (m + Vector3(sin(TAU * i / 10), 0, cos(TAU * i / 10)) * w * 0.5 + Vector3(0, h, 0)), T * (m + Vector3(sin(TAU * (i + 1) / 10), 0, cos(TAU * (i + 1) / 10)) * w * 0.5 + Vector3(0, h, 0)), Color(0.4, 0.4, 0.38))
		"jar":
			_wrap(g[0], m, h, w / 2, -1, r.randf_range(-0.6, 0.6), c, 9)
			kit.rod("steel", T, m + Vector3(0, h, 0), m + Vector3(0, h + 0.018, 0), w * 0.54, -1, Color(0.86, 0.86, 0.84), 9)
		"bottle":
			_wrap(g[0], m, h, w / 2, -1, r.randf_range(-0.4, 0.4), c, 10)
			var cap: Color = [Color(0.75, 0.08, 0.06), Color(0.85, 0.85, 0.83), Color(0.08, 0.08, 0.09)][r.randi() % 3]
			kit.rod("steel", T, m + Vector3(0, h, 0), m + Vector3(0, h + w * 0.42, 0), w * 0.5, w * 0.2, cap * 0.8 + Color(0.1, 0.1, 0.1), 10, false)
			kit.rod("steel", T, m + Vector3(0, h + w * 0.42, 0), m + Vector3(0, h + w * 0.75, 0), w * 0.21, -1, cap, 8)


## Fills one shelf the way shops do: the same thing two to four times side by side, then the next. full = how much is left.
func _goods(x0: float, x1: float, y: float, z1: float, high: float, r: RandomNumberGenerator, full: float, kinds: Array) -> void:
	kit.goods = true
	var x := x0
	while x < x1 - 0.08:
		var g: Array = kinds[r.randi() % kinds.size()]
		if g[3] + (g[2] * 0.75 if g[1] == "bottle" else 0.0) > high or x + g[2] > x1:
			g = kinds[r.randi() % kinds.size()]
			if g[3] + (g[2] * 0.75 if g[1] == "bottle" else 0.0) > high or x + g[2] > x1:
				x += 0.04
				continue
		for i in r.randi_range(1 if g[2] > 0.2 else 2, 2 if g[2] > 0.2 else 4):
			if x + g[2] > x1:
				break
			if r.randf() < full:
				var z := z1 - 0.012 - r.randf_range(0.0, 0.03)
				_good(g, x, y, z, r)
				if g[3] * 2.0 + 0.01 < high and g[1] in ["can", "box"] and r.randf() < 0.45 * full:
					_good(g, x + r.randf_range(-0.004, 0.004), y + g[3] + (0.002 if g[1] == "can" else 0.0), z, r)
			x += g[2] + 0.006
		x += r.randf_range(0.004, 0.05)
	kit.goods = false


## Stacks of folded shirts, sweaters and jeans.
func _folded(x0: float, x1: float, y: float, r: RandomNumberGenerator) -> void:
	kit.goods = true
	const DYES := [Color(0.12, 0.16, 0.28), Color(0.62, 0.60, 0.55), Color(0.08, 0.08, 0.09), Color(0.42, 0.10, 0.09), Color(0.20, 0.28, 0.20), Color(0.55, 0.42, 0.26), Color(0.30, 0.36, 0.46), Color(0.75, 0.73, 0.68)]
	var x := x0
	while x + 0.26 < x1:
		var h := y
		var thick := r.randf_range(0.024, 0.042)
		var c: Color = DYES[r.randi() % DYES.size()]
		for i in r.randi_range(2, 6):
			if r.randf() < 0.3:
				c = DYES[r.randi() % DYES.size()]
			var t := T * Transform3D(Basis(Vector3.UP, r.randf_range(-0.05, 0.05)), Vector3(x + 0.13, h, 0.01 + r.randf_range(-0.01, 0.01)))
			for k in 2:                                              # folded once: two layers with a round edge at the front
				kit.soft("carpet", t, Vector3(-0.125, thick * k * 0.5, -0.15), Vector3(0.125, thick * (k + 1) * 0.5 - 0.001, 0.155 - k * 0.006), c * r.randf_range(0.92, 1.05), thick * 0.24)
			h += thick
		x += 0.26 + r.randf_range(0.01, 0.06)
	kit.goods = false


func _shops() -> void:
	for q: Array in [[0, "", CEREAL + BAGS + DRY], [1, "", CANS + DRY + CANS + DRINKS], [2, "", CLEAN + BAGS], [0, "_med", MEDS], [1, "_med", MEDS + CLEAN], [2, "_med", CLEAN + MEDS], [0, "_tools", TOOLS], [1, "_tools", TOOLS], [2, "_tools", TOOLS]]:
		var k: int = q[0]
		_make("gondola_%d%s" % [k, q[1]], [1.0, 1.65, 0.45], func():       # supermarket shelf, 2 m, goods on both sides
			var r := RandomNumberGenerator.new()
			r.seed = 9 + k
			_b("steel", Vector3(-1, 0, -0.45), Vector3(1, 0.13, 0.45), Color(0.35, 0.35, 0.34), "d")
			_b("steel", Vector3(-1, 0.13, -0.02), Vector3(1, 1.65, 0.02), LIGHT, "d")
			for x: float in [-1.0, 0.96]:
				_b("steel", Vector3(x, 0.13, -0.05), Vector3(x + 0.04, 1.65, 0.05), LIGHT, "d")
			for i in 4:
				var y: float = 0.13 + i * 0.38
				var d := 0.44 if i == 0 else 0.36
				if i > 0:
					_b("steel", Vector3(-1, y, -d), Vector3(1, y + 0.025, d), LIGHT)
					for z: float in [-d, d]:
						_b("steel", Vector3(-1, y - 0.015, z - 0.004), Vector3(1, y + 0.03, z + 0.004), Color(0.6, 0.52, 0.1) if k == 1 else Color(0.5, 0.08, 0.07))
				_goods(-0.96, 0.96, y + 0.025, d - 0.02, 0.33, r, [0.92, 0.6, 0.35][k], q[2])
				var keep := T
				T = Transform3D(Basis(Vector3.UP, PI), Vector3.ZERO)
				_goods(-0.96, 0.96, y + 0.025, d - 0.02, 0.33, r, [0.85, 0.65, 0.4][k], q[2])
				T = keep
				if i > 0:                                         # the strip with the prices
					for side in 2:
						T = Transform3D(Basis(Vector3.UP, PI * side), Vector3.ZERO)
						for h in 2:
							_on("prices_%d" % int(k == 1), h - 1.0, y - 0.015, h, y + 0.03, d + 0.0055)
				T = keep)
	for q: Array in [[0, "", CEREAL + CANS + DRY + BAGS], [1, "", CANS + DRY + CLEAN + DRINKS], [2, "", CANS + CLEAN + DRY], [1, "_med", MEDS], [1, "_tools", TOOLS], [2, "_tech", TECH], [1, "_cafe", [DRY[2], DRY[3], CANS[3]] + DRINKS], [2, "_wear", []]]:
		var k: int = q[0]
		_make("wall_shelf_%d%s" % [k, q[1]], [0.75, 2.0, 0.2], func():      # against a wall, 1.5 m
			var r := RandomNumberGenerator.new()
			r.seed = 90 + k
			_b("oak", Vector3(-0.75, 0, -0.2), Vector3(-0.72, 2.0, 0.2), Color(0.7, 0.6, 0.5))
			_b("oak", Vector3(0.72, 0, -0.2), Vector3(0.75, 2.0, 0.2), Color(0.7, 0.6, 0.5))
			_b("oak", Vector3(-0.72, 0, -0.2), Vector3(0.72, 2.0, -0.18), Color(0.55, 0.47, 0.4))
			for i in 6:
				var y := 0.06 + i * 0.385
				_b("oak", Vector3(-0.72, y, -0.18), Vector3(0.72, y + 0.025, 0.2), Color(0.7, 0.6, 0.5))
				if i < 5 and q[1] == "_wear":
					_folded(-0.68, 0.7, y + 0.025, r)
				elif i < 5:
					_goods(-0.7, 0.7, y + 0.025, 0.18, 0.345, r, [0.95, 0.7, 0.45][k], q[2])
					if q[1] in ["", "_tech", "_med"]:
						_on("prices_%d" % (k % 2), -0.72, y - 0.008, 0.72, y + 0.03, 0.2015))
	_make("fridge", [0.62, 2.05, 0.38], func():                   # drinks fridge with a glass door, still on
		_b("steel", Vector3(-0.62, 0, -0.38), Vector3(0.62, 2.05, -0.3), LIGHT)
		for x: float in [-0.62, 0.56]:
			_b("steel", Vector3(x, 0, -0.3), Vector3(x + 0.06, 2.05, 0.36), LIGHT)
		_b("steel", Vector3(-0.56, 0, -0.3), Vector3(0.56, 0.2, 0.36), DARK)
		_b("steel", Vector3(-0.56, 1.75, -0.3), Vector3(0.56, 2.05, 0.36), Color(0.10, 0.22, 0.42))
		_on("fridge_top", -0.56, 1.75, 0.56, 2.05, 0.362)
		_on("m_grille", -0.5, 0.03, 0.5, 0.17, 0.362, Color(0.4, 0.4, 0.42))
		_b("glow_white", Vector3(-0.5, 1.72, 0.2), Vector3(0.5, 1.75, 0.26))
		var r := RandomNumberGenerator.new()
		r.seed = 4
		var kind := 0
		for i in 4:
			_b("steel", Vector3(-0.56, 0.2 + i * 0.38, -0.3), Vector3(0.56, 0.215 + i * 0.38, 0.28), GREY)
			for j in 11:
				kit.goods = true
				if j % 4 == 0:
					kind = r.randi() % 10
				if r.randf() < 0.8:
					if i % 2:                                     # cans, two high
						for up in 2:
							_good(["drink_%d" % kind, "can", 0.066, 0.12], -0.533 + j * 0.1, 0.215 + i * 0.38 + up * 0.122, 0.24, r)
					else:
						_good(["drink_%d" % kind, "bottle", 0.07, 0.19], -0.535 + j * 0.1, 0.215 + i * 0.38, 0.24, r)
			kit.goods = false
		_b("glass", Vector3(-0.54, 0.2, 0.36), Vector3(0.54, 1.75, 0.365))
		for x: float in [-0.56, -0.02, 0.52]:
			_b("steel", Vector3(x, 0.2, 0.36), Vector3(x + 0.04, 1.75, 0.385), DARK, "b"))
	_make("checkout", [0.55, 0.88, 1.2], func():
		_s("steel", Vector3(-0.35, 0, -1.2), Vector3(0.3, 0.82, 1.2), Color(0.5, 0.5, 0.48), 0.02)
		_b("carpet", Vector3(-0.28, 0.82, -1.1), Vector3(0.22, 0.835, 0.3), Color(0.06, 0.06, 0.06))
		_s("steel", Vector3(-0.35, 0.82, 0.35), Vector3(0.3, 0.88, 1.2), Color(0.62, 0.62, 0.6))
		_s("steel", Vector3(-0.55, 0.82, 0.45), Vector3(-0.25, 1.15, 0.8), DARK)
		_r("steel", Vector3(0.24, 0.8, -1.1), Vector3(0.24, 2.3, -1.1), 0.025, -1, GREY)
		_b("steel", Vector3(0.10, 2.05, -1.12), Vector3(0.38, 2.35, -1.08), LIGHT)
		_on("aisle", 0.12, 2.07, 0.36, 2.33, -1.0785, Color.WHITE, Rect2(0.045, 0.2, 0.2, 0.6))
		for i in 3:                                                 # the side the customers walk along
			kit.printed("m_panel", Vector3(0.3015, 0.03, -0.42 + i * 0.8), Vector3(0.3015, 0.03, -1.18 + i * 0.8), Vector3(0.3015, 0.8, -1.18 + i * 0.8), Vector3(0.3015, 0.8, -0.42 + i * 0.8), Color(0.62, 0.62, 0.6)))
	_make("counter", [0.5, 1.05, 0.33], func():                   # 1 m of shop counter
		_b("veneer", Vector3(-0.5, 0.08, -0.28), Vector3(0.5, 1.0, 0.28), Color(0.75, 0.7, 0.65))
		_b("steel", Vector3(-0.5, 0, -0.24), Vector3(0.5, 0.08, 0.22), BLACK)
		_s("slab", Vector3(-0.5, 1.0, -0.33), Vector3(0.5, 1.045, 0.34), Color(0.35, 0.35, 0.36), 0.008))
	_make("till", [], func():
		_s("steel", Vector3(-0.2, 0, -0.2), Vector3(0.2, 0.11, 0.2), DARK)
		kit.soft("steel", Transform3D(Basis(Vector3.RIGHT, 0.35), Vector3(0, 0.11, 0.02)), Vector3(-0.17, 0, -0.03), Vector3(0.17, 0.25, 0.0), BLACK, 0.006)
		_on("sell", -0.155, 0.02, 0.155, 0.235, 0.0015, Color.WHITE, Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.RIGHT, 0.35), Vector3(0, 0.11, 0.02)))
		_b("steel", Vector3(-0.185, 0.115, 0.03), Vector3(0.185, 0.13, 0.19), DARK)
		_flat("till", -0.183, 0.032, 0.183, 0.188, 0.1315)
		_on("m_drawer", -0.185, 0.01, 0.185, 0.1, 0.2015, Color(0.3, 0.3, 0.32)))
	_make("washer", [0.34, 0.95, 0.36], func():
		_s("steel", Vector3(-0.34, 0, -0.36), Vector3(0.34, 0.95, 0.33), Color(0.78, 0.79, 0.78), 0.015)
		_r("steel", Vector3(0, 0.45, 0.33), Vector3(0, 0.45, 0.37), 0.23, 0.21, GREY, 22)
		_r("glass", Vector3(0, 0.45, 0.37), Vector3(0, 0.45, 0.385), 0.16, 0.12, Color.WHITE, 18)
		_r("steel", Vector3(0, 0.45, 0.371), Vector3(0, 0.45, 0.372), 0.17, -1, BLACK, 18)
		_on("washer", -0.31, 0.8, 0.31, 0.915, 0.3315)
		_r("steel", Vector3(0.255, 0.858, 0.3315), Vector3(0.255, 0.858, 0.36), 0.026, 0.022, LIGHT, 14)
		_on("m_panel", -0.32, 0.03, 0.32, 0.78, 0.3312, Color(0.9, 0.91, 0.9)))
	_make("vending", [0.48, 1.85, 0.42], func():
		_s("steel", Vector3(-0.48, 0.05, -0.42), Vector3(0.48, 1.85, 0.38), Color(0.32, 0.05, 0.05), 0.02)
		_b("glow_white", Vector3(-0.42, 0.55, 0.38), Vector3(0.2, 1.75, 0.383), Color(0.6, 0.6, 0.6), "b")
		var r := RandomNumberGenerator.new()
		r.seed = 5
		for i in 5:
			_b("steel", Vector3(-0.42, 0.62 + i * 0.22, 0.383), Vector3(0.2, 0.635 + i * 0.22, 0.40), DARK)
			for j in 6:
				if i < 3:
					_pack("sweet_%d" % (r.randi() % 12), Vector3(-0.398 + j * 0.1, 0.635 + i * 0.22, 0.384), Vector3(-0.325 + j * 0.1, 0.75 + i * 0.22, 0.40))
				elif j % 2 == 0:
					_pack("bag_%d" % (r.randi() % 6), Vector3(-0.40 + j * 0.1, 0.635 + i * 0.22, 0.384), Vector3(-0.27 + j * 0.1, 0.815 + i * 0.22, 0.40))
		_on("coins", 0.25, 0.9, 0.43, 1.4, 0.3815)
		_on("mascot", 0.22, 1.48, 0.46, 1.72, 0.3815)
		for side: float in [-1.0, 1.0]:                             # the big picture on its sides
			var x := side * 0.4815
			kit.printed("fridge_top", Vector3(x, 0.55, 0.3 * side), Vector3(x, 0.55, -0.34 * side), Vector3(x, 1.4, -0.34 * side), Vector3(x, 1.4, 0.3 * side), Color(0.5, 0.5, 0.5), Rect2(0.05, 0, 0.55, 1))
		_b("steel", Vector3(-0.35, 0.2, 0.38), Vector3(0.15, 0.4, 0.39), BLACK, "b"))
	for k in 3:
		_make("boxes_%d" % k, [0.5, [0.75, 1.1, 0.5][k], 0.38], func():
			var r := RandomNumberGenerator.new()
			r.seed = 20 + k
			for q in [[Vector3(-0.25, 0, 0), Vector3(0.5, 0.42, 0.55), 0.08], [Vector3(0.27, 0, 0.02), Vector3(0.42, 0.36, 0.5), -0.1], [Vector3(-0.2, 0.42, 0), Vector3(0.44, 0.33, 0.42), -0.15], [Vector3(-0.15, 0.75, 0), Vector3(0.36, 0.3, 0.36), 0.3]].slice(0, [3, 4, 2][k]):
				var keep := T
				T = Transform3D(Basis(Vector3.UP, q[2]), q[0])
				var e: Vector3 = q[1]
				_carton(Vector3(-e.x / 2, 0, -e.z / 2), Vector3(e.x / 2, e.y, e.z / 2), r)
				T = keep)
	_make("clothes_rack", [0.75, 1.4, 0.3], func():
		_r("steel", Vector3(-0.72, 1.4, 0), Vector3(0.72, 1.4, 0), 0.016, -1, GREY, 8)
		for x: float in [-0.72, 0.72]:
			_r("steel", Vector3(x, 0, 0), Vector3(x, 1.4, 0), 0.016, -1, GREY, 8)
			_b("steel", Vector3(x - 0.02, 0, -0.28), Vector3(x + 0.02, 0.03, 0.28), GREY)
		var r := RandomNumberGenerator.new()
		r.seed = 31
		var x := -0.62
		kit.goods = true
		while x < 0.62:
			var c := r.randi() % 6
			var keep := T
			T = Transform3D(Basis(Vector3.UP, r.randf_range(-0.15, 0.15)), Vector3(x, 0, 0))
			var low := r.randf_range(0.5, 0.75)
			var tint := Color.WHITE * r.randf_range(0.8, 1.1)
			for side: float in [-1.0, 1.0]:                         # front and back of the shirt, slanted shoulders, the open edges
				var o := func(z: float, y: float, out: float) -> Vector3: return T * Vector3(side * out, y, z * side)
				kit.printed("cloth_%d" % c, o.call(0.22, low, 0.026), o.call(-0.22, low, 0.026), o.call(-0.2, 1.27, 0.02), o.call(0.2, 1.27, 0.02), tint)
				kit.printed("cloth_%d" % c, o.call(0.2, 1.27, 0.02), o.call(-0.2, 1.27, 0.02), o.call(-0.05, 1.35, 0.006), o.call(0.05, 1.35, 0.006), tint, Rect2(0.1, 0.02, 0.5, 0.1))
				kit.printed("cloth_%d" % c, T * Vector3(-0.026 * side, low, 0.22 * side), T * Vector3(0.026 * side, low, 0.22 * side), T * Vector3(0.02 * side, 1.27, 0.2 * side), T * Vector3(-0.02 * side, 1.27, 0.2 * side), tint * 0.75, Rect2(0.3, 0, 0.12, 1))
			_r("steel", Vector3(0, 1.345, 0), Vector3(0, 1.41, 0), 0.003, -1, LIGHT, 4)
			T = keep
			x += r.randf_range(0.05, 0.14)
		kit.goods = false)
	_make("barber_chair", [0.35, 0.6, 0.4], func():
		_r("steel", Vector3.ZERO, Vector3(0, 0.05, 0), 0.3, -1, LIGHT, 18)
		_r("steel", Vector3(0, 0.05, 0), Vector3(0, 0.42, 0), 0.06, -1, LIGHT, 10)
		_s("carpet", Vector3(-0.28, 0.42, -0.26), Vector3(0.28, 0.56, 0.28), Color(0.22, 0.05, 0.05), 0.04)
		kit.soft("carpet", Transform3D(Basis(Vector3.RIGHT, -0.2), Vector3(0, 0.55, -0.24)), Vector3(-0.26, 0, -0.06), Vector3(0.26, 0.62, 0.06), Color(0.22, 0.05, 0.05), 0.04)
		for x: float in [-0.32, 0.32]:
			_s("steel", Vector3(x - 0.035, 0.7, -0.22), Vector3(x + 0.035, 0.75, 0.2), DARK))


# ---------------------------------------------------------------- offices, homes
func _offices() -> void:
	_make("desk", [0.75, 0.75, 0.38], func():
		_s("oak", Vector3(-0.75, 0.71, -0.38), Vector3(0.75, 0.745, 0.38), Color(0.72, 0.62, 0.5), 0.006)
		_s("steel", Vector3(-0.73, 0.0, -0.34), Vector3(-0.33, 0.70, 0.33), GREY)
		for i in 3:
			_b("steel", Vector3(-0.71, 0.05 + i * 0.22, 0.33), Vector3(-0.35, 0.25 + i * 0.22, 0.342), GREY * 1.15, "b")
			_on("m_drawer", -0.71, 0.05 + i * 0.22, -0.35, 0.25 + i * 0.22, 0.343, Color(0.62, 0.63, 0.63))
			_b("steel", Vector3(-0.58, 0.17 + i * 0.22, 0.342), Vector3(-0.48, 0.185 + i * 0.22, 0.36), DARK, "b")
		_b("steel", Vector3(0.69, 0, -0.34), Vector3(0.73, 0.71, 0.34), DARK)
		_b("steel", Vector3(-0.33, 0.3, -0.34), Vector3(0.69, 0.7, -0.32), GREY))
	for k in 3:
		_make(["computer", "computer_1", "computer_2"][k], [], func():
			_s("steel", Vector3(-0.27, 0.12, -0.05), Vector3(0.27, 0.46, -0.02), BLACK)
			_on("screen_%d" % k, -0.255, 0.145, 0.255, 0.45, -0.0185)
			_on("tag", -0.03, 0.123, 0.03, 0.142, -0.0185, Color(0.5, 0.5, 0.5), Rect2(0.15, 0.1, 0.7, 0.25))
			_b("steel", Vector3(-0.02, 0, -0.08), Vector3(0.02, 0.2, -0.05), BLACK)
			_s("steel", Vector3(-0.12, 0, -0.14), Vector3(0.12, 0.012, 0.02), BLACK)
			_s("steel", Vector3(-0.21, 0, 0.1), Vector3(0.21, 0.018, 0.24), DARK)
			_flat("keys", -0.208, 0.102, 0.208, 0.238, 0.0192)
			_s("steel", Vector3(0.285, 0.003, 0.12), Vector3(0.345, 0.032, 0.22), DARK, 0.012)
			_b("steel", Vector3(0.314, 0.03, 0.125), Vector3(0.316, 0.0335, 0.16), BLACK)
			_b("steel", Vector3(0.309, 0.03, 0.135), Vector3(0.321, 0.036, 0.15), LIGHT))
	_make("papers", [], func():
		var r := RandomNumberGenerator.new()
		r.seed = 3
		for i in 7:
			_flat("paper_%d" % [1, 0, 2, 4, 1, 0, 2][i], -0.105, -0.148, 0.105, 0.148, 0, Color.WHITE * r.randf_range(0.85, 1.0), Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.UP, r.randf_range(-0.7, 0.7)), Vector3(r.randf_range(-0.2, 0.2), 0.002 + i * 0.0015, r.randf_range(-0.12, 0.12)))))
	_make("litter", [], func():
		var r := RandomNumberGenerator.new()
		r.seed = 8
		for i in 14:
			var g := r.randf_range(0.45, 0.8)
			_flat("paper_%d" % (i % 5), -0.105, -0.148, 0.105, 0.148, 0, Color(g, g * 0.97, g * 0.9), Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.UP, r.randf() * 3), Vector3(r.randf_range(-1.1, 1.1), 0.006 + i * 0.001, r.randf_range(-1.1, 1.1)))))
	_make("rubble", [], func():
		var r := RandomNumberGenerator.new()
		r.seed = 18
		for i in 26:
			var s := r.randf_range(0.03, 0.16)
			var d := pow(r.randf(), 0.7) * 1.1
			var a := r.randf() * TAU
			kit.box("slab" if i % 3 else "brick", Transform3D(Basis(Vector3(r.randf_range(-1, 1), 1, r.randf_range(-1, 1)).normalized(), r.randf() * 3), Vector3(cos(a) * d, s * 0.25, sin(a) * d)), Vector3(-s, -s * 0.5, -s * 0.7), Vector3(s, s * 0.5, s * 0.7), Color(0.8, 0.78, 0.75)))
	_make("office_chair", [], func():
		for i in 5:
			var a := TAU * i / 5
			_r("steel", Vector3(0, 0.09, 0), Vector3(cos(a) * 0.29, 0.06, sin(a) * 0.29), 0.022, 0.016, BLACK, 6)
			_r("steel", Vector3(cos(a) * 0.29 - 0.02, 0.03, sin(a) * 0.29), Vector3(cos(a) * 0.29 + 0.02, 0.03, sin(a) * 0.29), 0.03, -1, BLACK, 8)
		_r("steel", Vector3(0, 0.08, 0), Vector3(0, 0.42, 0), 0.03, -1, DARK, 8)
		_s("carpet", Vector3(-0.24, 0.42, -0.23), Vector3(0.24, 0.5, 0.25), Color(0.07, 0.08, 0.10), 0.035)
		kit.soft("carpet", Transform3D(Basis(Vector3.RIGHT, -0.12), Vector3(0, 0.6, -0.24)), Vector3(-0.22, 0, -0.035), Vector3(0.22, 0.5, 0.035), Color(0.07, 0.08, 0.10), 0.03)
		_b("steel", Vector3(-0.03, 0.44, -0.27), Vector3(0.03, 0.72, -0.24), BLACK))
	_make("cabinet", [0.24, 1.32, 0.31], _cabinet)
	_make("bookcase", [0.5, 2.0, 0.17], func():
		var r := RandomNumberGenerator.new()
		r.seed = 12
		var c := Color(0.6, 0.5, 0.42)
		for x: float in [-0.5, 0.475]:
			_b("veneer", Vector3(x, 0, -0.17), Vector3(x + 0.025, 2.0, 0.15), c)
		_b("veneer", Vector3(-0.475, 0, -0.17), Vector3(0.475, 2.0, -0.155), c * 0.8)
		for i in 6:
			var y := 0.06 + i * 0.383
			_b("veneer", Vector3(-0.475, y, -0.155), Vector3(0.475, y + 0.025, 0.15), c)
			if i == 5: break
			var x := -0.465
			var files := i in [0, 3]                                # two shelves of files, the rest books
			while x < 0.44:
				var name := "file_%d" % (r.randi() % 8) if files else "book_%d" % (r.randi() % 26)
				var w: float = 0.072 if files else kit.print_size(name).x * 0.92
				var h := 0.318 if files else r.randf_range(0.2, 0.29)
				if x + w > 0.468:
					break
				if r.randf() < (0.85 if files else 0.9):
					var keep := T
					if not files and r.randf() < 0.06 and x + w + 0.05 < 0.468:     # one that leans on its neighbor
						T = Transform3D(Basis(Vector3.BACK, 0.13), Vector3(x + 0.035, y + 0.025, 0)) * Transform3D(Basis(), Vector3(-x, -y - 0.025, 0))
						x += 0.04
					var z := 0.11 if files else r.randf_range(0.03, 0.09)
					var a := Vector3(x if T == keep else x - 0.04, y + 0.025, -0.13)
					var b := Vector3(a.x + w, a.y + h, z)
					var tint := Color.WHITE * r.randf_range(0.85, 1.05)
					_on(name, a.x, a.y, b.x, b.y, z, tint)
					var cloth := Rect2(0.2, 0.0, 0.1, 0.12) if not files else Rect2(0.02, 0.0, 0.08, 0.1)
					kit.printed(name, T * Vector3(b.x, a.y, z), T * Vector3(b.x, a.y, -0.13), T * Vector3(b.x, b.y, -0.13), T * Vector3(b.x, b.y, z), tint, cloth)
					kit.printed(name, T * a, T * Vector3(a.x, a.y, z), T * Vector3(a.x, b.y, z), T * Vector3(a.x, b.y, -0.13), tint, cloth)
					_flat("books_top", a.x + 0.002, -0.13, b.x - 0.002, z - 0.004, b.y - 0.004, tint)
					T = keep
				x += w + 0.0015)
	_make("reception", [1.4, 1.1, 0.4], func():
		_b("veneer", Vector3(-1.4, 0.06, -0.3), Vector3(1.4, 1.05, 0.34), Color(0.8, 0.75, 0.7))
		_b("steel", Vector3(-1.36, 0, -0.26), Vector3(1.36, 0.06, 0.3), BLACK)
		_s("slab", Vector3(-1.46, 1.05, -0.1), Vector3(1.46, 1.1, 0.42), Color(0.5, 0.5, 0.5))
		_s("oak", Vector3(-1.4, 0.74, -0.6), Vector3(1.4, 0.77, -0.28), Color(0.7, 0.6, 0.5)))
	_make("bed_home", [0.72, 0.6, 1.02], func():
		_s("oak", Vector3(-0.72, 0.08, -1.02), Vector3(0.72, 0.3, 1.0), Color(0.5, 0.42, 0.35))
		_s("oak", Vector3(-0.74, 0, -1.06), Vector3(0.74, 1.0, -1.0), Color(0.5, 0.42, 0.35), 0.02)
		_s("plaster", Vector3(-0.69, 0.3, -0.98), Vector3(0.69, 0.52, 0.97), Color(0.75, 0.73, 0.68), 0.06)
		_s("carpet", Vector3(-0.73, 0.40, -0.38), Vector3(0.73, 0.58, 1.0), Color(0.20, 0.25, 0.33), 0.05)
		for x: float in [-0.35, 0.35]:
			_s("plaster", Vector3(x - 0.29, 0.5, -0.94), Vector3(x + 0.29, 0.64, -0.55), Color(0.82, 0.8, 0.75), 0.06))
	_make("kitchen", [1.2, 0.92, 0.31], func():                    # 2.4 m of kitchen
		_b("steel", Vector3(-1.2, 0, -0.25), Vector3(1.2, 0.1, 0.24), BLACK)
		_b("steel", Vector3(-1.2, 0.1, -0.31), Vector3(1.2, 0.88, 0.28), Color(0.62, 0.62, 0.58))
		for i in 4:
			if i == 2:
				_s("steel", Vector3(0.02, 0.12, 0.28), Vector3(0.58, 0.86, 0.31), DARK, 0.005)
				_b("steel", Vector3(0.08, 0.25, 0.31), Vector3(0.52, 0.6, 0.315), BLACK, "b")
				_r("steel", Vector3(0.08, 0.7, 0.34), Vector3(0.52, 0.7, 0.34), 0.012, -1, LIGHT, 6)
				continue
			_s("steel", Vector3(-1.19 + i * 0.6, 0.12, 0.28), Vector3(-0.61 + i * 0.6, 0.86, 0.30), Color(0.68, 0.68, 0.63), 0.005)
			_on("m_door", -1.186 + i * 0.6, 0.124, -0.614 + i * 0.6, 0.856, 0.3012, Color(0.86, 0.86, 0.8))
			_r("steel", Vector3(-0.68 + i * 0.6, 0.6, 0.32), Vector3(-0.68 + i * 0.6, 0.76, 0.32), 0.008, -1, GREY, 6)
		_s("slab", Vector3(-1.21, 0.88, -0.31), Vector3(1.21, 0.92, 0.33), Color(0.4, 0.4, 0.4), 0.006)
		_b("steel", Vector3(-0.85, 0.921, -0.18), Vector3(-0.35, 0.923, 0.2), GREY)
		_r("steel", Vector3(-0.6, 0.92, -0.22), Vector3(-0.6, 1.2, -0.22), 0.015, -1, LIGHT, 8)
		_r("steel", Vector3(-0.6, 1.2, -0.22), Vector3(-0.6, 1.17, -0.02), 0.012, -1, LIGHT, 8)
		for x: float in [0.16, 0.44]:
			for z: float in [-0.14, 0.14]:
				_r("steel", Vector3(x, 0.92, z), Vector3(x, 0.932, z), 0.085, -1, BLACK, 14)
		_b("steel", Vector3(-1.2, 1.45, -0.31), Vector3(1.2, 2.1, 0.02), Color(0.66, 0.66, 0.61))
		for i in 4:
			_s("steel", Vector3(-1.19 + i * 0.6, 1.46, 0.02), Vector3(-0.61 + i * 0.6, 2.09, 0.04), Color(0.7, 0.7, 0.65), 0.005)
			_on("m_door", -1.186 + i * 0.6, 1.464, -0.614 + i * 0.6, 2.086, 0.0412, Color(0.88, 0.88, 0.82))
			_r("steel", Vector3(-0.68 + i * 0.6, 1.5, 0.06), Vector3(-0.68 + i * 0.6, 1.62, 0.06), 0.008, -1, GREY, 6)
			_r("steel", Vector3(0.12 + i * 0.12, 0.8, 0.31), Vector3(0.12 + i * 0.12, 0.8, 0.335), 0.02, 0.017, LIGHT, 10))      # the cooker's knobs
	_make("home_fridge", [0.33, 1.8, 0.33], func():
		_s("steel", Vector3(-0.33, 0.02, -0.33), Vector3(0.33, 1.8, 0.28), LIGHT, 0.02)
		_s("steel", Vector3(-0.33, 0.62, 0.28), Vector3(0.33, 1.79, 0.33), LIGHT, 0.02)
		_s("steel", Vector3(-0.33, 0.04, 0.28), Vector3(0.33, 0.6, 0.33), LIGHT, 0.02)
		_r("steel", Vector3(-0.27, 0.8, 0.36), Vector3(-0.27, 1.2, 0.36), 0.012, -1, GREY, 6)
		_on("paper_4", 0.02, 1.2, 0.2, 1.46, 0.3315, Color.WHITE, Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.BACK, 0.04), Vector3.ZERO))      # held by magnets
		_on("poster_0", -0.17, 1.33, -0.03, 1.52, 0.3315, Color.WHITE, Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.BACK, -0.05), Vector3.ZERO))
		for q in [[0.1, 1.45, 0.7, 0.1], [-0.06, 1.5, 0.1, 0.5], [0.23, 1.08, 0.8, 0.6]]:
			_r("steel", Vector3(q[0], q[1], 0.33), Vector3(q[0], q[1], 0.337), 0.013, -1, Color(q[2], q[3], 0.1), 10)
		_on("tag", -0.04, 1.66, 0.04, 1.7, 0.3315, Color.WHITE, Rect2(0.1, 0.05, 0.8, 0.3)))
	_make("toilet", [0.2, 0.42, 0.33], func():
		_s("steel", Vector3(-0.2, 0.4, -0.33), Vector3(0.2, 0.78, -0.16), Color(0.86, 0.86, 0.84), 0.03)
		_r("steel", Vector3(0, 0, 0.02), Vector3(0, 0.3, 0.05), 0.12, 0.17, Color(0.86, 0.86, 0.84), 16)
		_r("steel", Vector3(0, 0.3, 0.05), Vector3(0, 0.4, 0.05), 0.17, 0.21, Color(0.86, 0.86, 0.84), 16)
		_r("steel", Vector3(0, 0.4, 0.05), Vector3(0, 0.425, 0.05), 0.215, -1, Color(0.8, 0.8, 0.78), 16))
	_make("basin", [0.28, 0.85, 0.22], func():
		_s("steel", Vector3(-0.28, 0.68, -0.22), Vector3(0.28, 0.85, 0.22), Color(0.86, 0.86, 0.84), 0.04)
		_r("steel", Vector3(0, 0.851, 0.02), Vector3(0, 0.853, 0.02), 0.16, -1, Color(0.6, 0.6, 0.6), 16)
		_r("steel", Vector3(0, 0.85, -0.16), Vector3(0, 0.98, -0.12), 0.014, -1, LIGHT, 8)
		_r("steel", Vector3(0, 0.1, -0.15), Vector3(0, 0.7, -0.05), 0.03, -1, LIGHT, 8)
		_b("steel", Vector3(-0.28, 1.15, -0.22), Vector3(0.28, 1.85, -0.205), GREY)
		_b("mirror", Vector3(-0.26, 1.17, -0.205), Vector3(0.26, 1.83, -0.203), Color.WHITE, "b"))
	_make("table_work", [0.9, 0.75, 0.4], func():
		_s("oak", Vector3(-0.9, 0.71, -0.4), Vector3(0.9, 0.75, 0.4), Color(0.7, 0.62, 0.52))
		for x: float in [-0.84, 0.84]:
			for z: float in [-0.34, 0.34]:
				_b("steel", Vector3(x - 0.02, 0, z - 0.02), Vector3(x + 0.02, 0.71, z + 0.02), BLACK))
	_make("lamp_panel", [], func():                                # 60 x 60 cm office light, hangs at 0
		_b("steel", Vector3(-0.3, -0.03, -0.3), Vector3(0.3, 0.0, 0.3), LIGHT)
		_b("glow_white", Vector3(-0.27, -0.032, -0.27), Vector3(0.27, -0.03, 0.27)))
	_make("lamp_off", [], func():
		_b("steel", Vector3(-0.3, -0.03, -0.3), Vector3(0.3, 0.0, 0.3), LIGHT)
		_b("steel", Vector3(-0.27, -0.032, -0.27), Vector3(0.27, -0.03, 0.27), Color(0.5, 0.5, 0.48)))
	_make("lamp_tube", [], func():
		_b("steel", Vector3(-0.62, -0.05, -0.07), Vector3(0.62, 0.0, 0.07), LIGHT)
		for z: float in [-0.035, 0.035]:
			_r("glow_white", Vector3(-0.6, -0.07, z), Vector3(0.6, -0.07, z), 0.013, -1, Color.WHITE, 8))
	_make("lamp_bulb", [], func():
		_r("steel", Vector3(0, 0, 0), Vector3(0, -0.5, 0), 0.006, -1, BLACK, 5)
		_r("steel", Vector3(0, -0.5, 0), Vector3(0, -0.68, 0), 0.05, 0.19, Color(0.12, 0.13, 0.12), 16)
		_r("glow_warm", Vector3(0, -0.62, 0), Vector3(0, -0.70, 0), 0.05, 0.03, Color.WHITE, 12))
	_make("lamp_bay", [], func():                                  # warehouse light
		_r("steel", Vector3(0, 0, 0), Vector3(0, -0.6, 0), 0.01, -1, BLACK, 5)
		_r("steel", Vector3(0, -0.6, 0), Vector3(0, -0.78, 0), 0.08, 0.08, GREY, 12)
		_r("steel", Vector3(0, -0.78, 0), Vector3(0, -1.0, 0), 0.09, 0.27, GREY, 18)
		_r("glow_white", Vector3(0, -0.97, 0), Vector3(0, -1.0, 0), 0.22, -1, Color.WHITE, 16))
	_make("glow_bulb", [], func():
		_s("glow_warm", Vector3(-0.03, -0.03, -0.03), Vector3(0.03, 0.03, 0.03), Color.WHITE, 0.025))
	_make("wardrobe", [0.55, 2.0, 0.3], func():
		_b("oak", Vector3(-0.55, 0, -0.3), Vector3(0.55, 2.0, 0.27), Color(0.5, 0.4, 0.33))
		for x: float in [-0.54, 0.01]:
			_s("oak", Vector3(x, 0.08, 0.27), Vector3(x + 0.53, 1.96, 0.295), Color(0.56, 0.46, 0.38), 0.005)
		for x: float in [-0.05, 0.05]:
			_r("steel", Vector3(x, 0.95, 0.32), Vector3(x, 1.15, 0.32), 0.008, -1, GREY, 6))
	_make("lamp_wall", [], func():
		_s("steel", Vector3(-0.12, -0.1, 0), Vector3(0.12, 0.1, 0.1), DARK, 0.02)
		_b("glow_warm", Vector3(-0.1, -0.105, 0.02), Vector3(0.1, -0.1, 0.09)))
	_make("radiator", [], func():
		for i in 12:
			_s("steel", Vector3(-0.6 + i * 0.1, 0.12, 0.03), Vector3(-0.53 + i * 0.1, 0.72, 0.12), LIGHT, 0.02))


# ---------------------------------------------------------------- hospital
func _medical() -> void:
	_make("hospital_bed", [0.5, 0.7, 1.05], func():
		for x: float in [-0.4, 0.4]:
			for z: float in [-0.85, 0.85]:
				_r("steel", Vector3(x, 0.06, z), Vector3(x, 0.45, z), 0.018, -1, LIGHT, 6)
				_r("steel", Vector3(x - 0.015, 0.06, z), Vector3(x + 0.015, 0.06, z), 0.06, -1, BLACK, 10)
		_s("steel", Vector3(-0.46, 0.42, -1.0), Vector3(0.46, 0.5, 1.0), Color(0.6, 0.63, 0.66))
		_s("plaster", Vector3(-0.43, 0.5, -0.3), Vector3(0.43, 0.63, 0.98), Color(0.68, 0.76, 0.8), 0.04)
		kit.soft("plaster", Transform3D(Basis(Vector3.RIGHT, 0.5), Vector3(0, 0.52, -0.28)), Vector3(-0.43, 0, -0.75), Vector3(0.43, 0.13, 0), Color(0.68, 0.76, 0.8), 0.04)
		kit.soft("plaster", Transform3D(Basis(Vector3.RIGHT, 0.5), Vector3(0, 0.65, -0.32)), Vector3(-0.27, 0, -0.65), Vector3(0.27, 0.1, -0.3), Color(0.85, 0.86, 0.86), 0.045)
		_s("steel", Vector3(-0.46, 0.35, -1.06), Vector3(0.46, 1.0, -1.02), Color(0.7, 0.72, 0.74), 0.02)
		_s("steel", Vector3(-0.46, 0.35, 1.0), Vector3(0.46, 0.85, 1.04), Color(0.7, 0.72, 0.74), 0.02)
		for x: float in [-0.48, 0.48]:
			for y: float in [0.68, 0.84]:
				_r("steel", Vector3(x, y, -0.6), Vector3(x, y, 0.3), 0.012, -1, LIGHT, 6)
		_b("steel", Vector3(-0.13, 0.46, 1.04), Vector3(0.13, 0.8, 1.05), DARK)                  # the clipboard at the foot of the bed
		_on("paper_2", -0.11, 0.47, 0.11, 0.775, 1.0515))
	_make("drip_stand", [], func():
		for i in 4:
			var a := TAU * i / 4
			_r("steel", Vector3(0, 0.08, 0), Vector3(cos(a) * 0.25, 0.04, sin(a) * 0.25), 0.012, -1, LIGHT, 5)
		_r("steel", Vector3(0, 0.05, 0), Vector3(0, 1.95, 0), 0.012, -1, LIGHT, 6)
		_r("steel", Vector3(-0.12, 1.95, 0), Vector3(0.12, 1.95, 0), 0.008, -1, LIGHT, 5)
		_s("glass", Vector3(0.06, 1.62, -0.03), Vector3(0.18, 1.9, 0.03), Color.WHITE, 0.02))
	_make("curtain", [], func():                                   # 2 m of hospital curtain on a rail
		_r("steel", Vector3(-1, 2.3, 0), Vector3(1, 2.3, 0), 0.015, -1, LIGHT, 6)
		var last := Vector3(-1, 0, 0)
		for i in range(1, 41):
			var p := Vector3(-1 + i * 0.05, 0, sin(i * 1.35) * 0.05)
			var c := Color(0.36, 0.52, 0.50) * (0.8 + 0.2 * sin(i * 1.35))
			for back in 2:
				var a := last if back == 0 else p
				var b := p if back == 0 else last
				kit.quad("carpet", a + Vector3(0, 0.35, 0), b + Vector3(0, 0.35, 0), b + Vector3(0, 2.28, 0), a + Vector3(0, 2.28, 0), c)
			last = p)
	_make("med_cabinet", [0.45, 1.9, 0.22], func():
		var r := RandomNumberGenerator.new()
		r.seed = 14
		_b("steel", Vector3(-0.45, 0, -0.22), Vector3(0.45, 0.75, 0.2), LIGHT)
		_b("steel", Vector3(-0.45, 0.75, -0.22), Vector3(0.45, 1.9, -0.2), LIGHT)
		for x: float in [-0.45, 0.42]:
			_b("steel", Vector3(x, 0.75, -0.2), Vector3(x + 0.03, 1.9, 0.2), LIGHT)
		_b("steel", Vector3(-0.42, 1.87, -0.2), Vector3(0.42, 1.9, 0.2), LIGHT)
		for i in 3:
			_b("glass", Vector3(-0.42, 1.1 + i * 0.35 - 0.02, -0.2), Vector3(0.42, 1.1 + i * 0.35 - 0.01, 0.15))
			_goods(-0.4, 0.4, 0.75 + i * 0.36 if i == 0 else 1.09 + (i - 1) * 0.35, 0.12, 0.3, r, 0.8, MEDS)
		for x: float in [-0.44, 0.01]:
			_s("steel", Vector3(x, 0.02, 0.2), Vector3(x + 0.43, 0.73, 0.215), Color(0.86, 0.87, 0.86), 0.005)
			_on("m_door", x + 0.004, 0.024, x + 0.426, 0.726, 0.2165, Color(0.95, 0.96, 0.95))
			_b("glass", Vector3(x, 0.76, 0.2), Vector3(x + 0.43, 1.88, 0.206)))
	_make("monitor_stand", [], func():
		_r("steel", Vector3(0, 0.05, 0), Vector3(0, 1.2, 0), 0.02, -1, LIGHT, 8)
		_r("steel", Vector3(0, 0.03, 0), Vector3(0, 0.07, 0), 0.24, 0.05, LIGHT, 12)
		_s("steel", Vector3(-0.18, 1.2, -0.08), Vector3(0.18, 1.48, 0.06), Color(0.7, 0.72, 0.72), 0.02)
		_on("vitals", -0.15, 1.25, 0.15, 1.46, 0.0615)
		for i in 5:
			_r("steel", Vector3(-0.12 + i * 0.05, 1.225, 0.06), Vector3(-0.12 + i * 0.05, 1.225, 0.066), 0.011, -1, [GREY, GREY, GREY, Color(0.6, 0.1, 0.08), Color(0.1, 0.45, 0.2)][i], 8))
	_make("waiting_seats", [1.15, 0.45, 0.3], func():
		_b("steel", Vector3(-1.1, 0.32, -0.05), Vector3(1.1, 0.38, 0.02), DARK)
		for x: float in [-0.8, 0.8]:
			_b("steel", Vector3(x - 0.025, 0, -0.03), Vector3(x + 0.025, 0.32, 0.0), DARK)
			_s("steel", Vector3(x - 0.03, 0, -0.28), Vector3(x + 0.03, 0.03, 0.26), DARK)
		for i in 4:
			var x := -0.84 + i * 0.56
			_s("steel", Vector3(x - 0.25, 0.4, -0.22), Vector3(x + 0.25, 0.435, 0.24), Color(0.10, 0.20, 0.30), 0.015)
			kit.soft("steel", Transform3D(Basis(Vector3.RIGHT, -0.22), Vector3(x, 0.44, -0.22)), Vector3(-0.25, 0, -0.03), Vector3(0.25, 0.42, 0.0), Color(0.10, 0.20, 0.30), 0.015))
	_make("scanner", [1.1, 2.0, 1.5], func():                       # the big ring of a CT scanner with its table
		for i in 28:
			var a := TAU * i / 28
			var b := TAU * (i + 1) / 28
			var o := func(q: float, r: float, z: float) -> Vector3: return Vector3(cos(q) * r, 1.05 + sin(q) * r, z)
			var c := Color(0.8, 0.81, 0.8).srgb_to_linear()
			kit.quad("steel", o.call(a, 1.0, 0.45), o.call(b, 1.0, 0.45), o.call(b, 1.0, -0.45), o.call(a, 1.0, -0.45), c)
			kit.quad("steel", o.call(b, 0.38, 0.45), o.call(a, 0.38, 0.45), o.call(a, 0.38, -0.45), o.call(b, 0.38, -0.45), c * 0.6)
			kit.quad("steel", o.call(b, 0.38, 0.45), o.call(b, 1.0, 0.45), o.call(a, 1.0, 0.45), o.call(a, 0.38, 0.45), c)
			kit.quad("steel", o.call(a, 0.38, -0.45), o.call(a, 1.0, -0.45), o.call(b, 1.0, -0.45), o.call(b, 0.38, -0.45), c)
		_s("steel", Vector3(-1.05, 0, -0.42), Vector3(1.05, 0.5, 0.42), Color(0.75, 0.76, 0.76), 0.03)
		_s("steel", Vector3(-0.25, 0, 0.6), Vector3(0.25, 0.75, 2.2), Color(0.7, 0.71, 0.72), 0.04)
		_s("plaster", Vector3(-0.24, 0.78, -0.4), Vector3(0.24, 0.86, 2.3), Color(0.35, 0.40, 0.45), 0.03))


# ---------------------------------------------------------------- police
func _police() -> void:
	_make("locker", [0.45, 1.85, 0.25], func():                    # three narrow ones
		_b("steel", Vector3(-0.45, 0, -0.25), Vector3(0.45, 1.85, 0.23), Color(0.27, 0.35, 0.43))
		for i in 3:
			var x := -0.445 + i * 0.3
			_s("steel", Vector3(x, 0.08, 0.23), Vector3(x + 0.29, 1.83, 0.247), Color(0.33, 0.43, 0.52), 0.004)
			_on("m_locker", x + 0.003, 0.083, x + 0.287, 1.827, 0.2482, Color(0.50, 0.63, 0.75))
			if i == 1:
				_on("sticker", x + 0.08, 1.32, x + 0.19, 1.43, 0.2492, Color.WHITE, Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.BACK, 0.03), Vector3.ZERO))
			_b("steel", Vector3(x + 0.22, 0.95, 0.248), Vector3(x + 0.245, 1.06, 0.262), LIGHT, "b"))
	_make("bars", [], func():                                      # 1 m of jail bars, 2.6 m high
		for i in 8:
			_r("steel", Vector3(-0.4375 + i * 0.125, 0, 0), Vector3(-0.4375 + i * 0.125, 2.6, 0), 0.014, -1, Color(0.3, 0.31, 0.3), 7)
		for y: float in [0.05, 1.2, 2.5]:
			_b("steel", Vector3(-0.5, y, -0.022), Vector3(0.5, y + 0.05, 0.022), Color(0.3, 0.31, 0.3)))
	_make("bunk", [0.95, 0.5, 0.38], func():
		_b("concrete", Vector3(-0.95, 0, -0.38), Vector3(0.95, 0.4, 0.38), Color(0.9, 0.9, 0.88))
		_s("carpet", Vector3(-0.93, 0.4, -0.36), Vector3(0.93, 0.5, 0.36), Color(0.14, 0.20, 0.30), 0.03))
	_make("gun_rack", [0.9, 2.0, 0.22], func():                    # armory rack
		_b("steel", Vector3(-0.9, 0, -0.22), Vector3(0.9, 2.0, -0.19), DARK)
		for x: float in [-0.9, 0.87]:
			_b("steel", Vector3(x, 0, -0.19), Vector3(x + 0.03, 2.0, 0.2), DARK)
		_b("steel", Vector3(-0.87, 0.3, -0.19), Vector3(0.87, 0.34, 0.2), DARK)
		_b("steel", Vector3(-0.87, 1.05, -0.19), Vector3(0.87, 1.1, -0.02), DARK)
		_b("steel", Vector3(-0.87, 1.6, -0.19), Vector3(0.87, 1.63, 0.2), DARK)
		for i in 10:
			_b("steel", Vector3(-0.8 + i * 0.175, 1.05, -0.02), Vector3(-0.77 + i * 0.175, 1.1, 0.04), GREY)
		kit.goods = true
		for i in 10:                                                 # rifles, muzzle up; two are gone already
			if i in [3, 8]:
				continue
			var x := -0.7 + i * 0.175 - 0.0875
			var black := i % 3 != 1                                   # the others have wooden stocks
			var stock := BLACK if black else Color(0.42, 0.24, 0.12)
			var m := "steel" if black else "oak"
			_s(m, Vector3(x - 0.018, 0.34, -0.09), Vector3(x + 0.018, 0.47, 0.05), stock, 0.008)          # butt
			_s(m, Vector3(x - 0.014, 0.46, -0.055), Vector3(x + 0.014, 0.6, 0.015), stock, 0.008)
			_s("steel", Vector3(x - 0.02, 0.58, -0.06), Vector3(x + 0.02, 0.82, 0.02), DARK, 0.005)          # receiver
			kit.soft(m, T * Transform3D(Basis(Vector3.RIGHT, 0.35), Vector3(x, 0.6, 0.01)), Vector3(-0.014, 0, 0), Vector3(0.014, 0.035, 0.1), stock, 0.006)      # grip
			for k in 3:                                               # a bent magazine
				kit.soft("steel", T * Transform3D(Basis(Vector3.RIGHT, -0.12 - k * 0.14), Vector3(x, 0.745 + k * k * 0.007, 0.015 + k * 0.05)), Vector3(-0.011, 0, 0), Vector3(0.011, 0.052, 0.056), GREY * 0.6, 0.004)
			_s(m, Vector3(x - 0.019, 0.82, -0.05), Vector3(x + 0.019, 1.04, 0.01), stock, 0.008)          # handguard
			_r("steel", Vector3(x, 1.04, -0.025), Vector3(x, 1.27, -0.025), 0.009, -1, BLACK, 8)
			_r("steel", Vector3(x, 1.27, -0.025), Vector3(x, 1.32, -0.025), 0.013, -1, BLACK, 8)
			_b("steel", Vector3(x - 0.003, 1.2, -0.07), Vector3(x + 0.003, 1.222, -0.025), BLACK)          # sights
			_b("steel", Vector3(x - 0.012, 0.78, -0.075), Vector3(x + 0.012, 0.8, -0.058), BLACK)
		for i in 5:
			_s("steel", Vector3(-0.8 + i * 0.33, 1.63, -0.12), Vector3(-0.55 + i * 0.33, 1.78, 0.12), Color(0.18, 0.2, 0.12))
			_on("ammo", -0.798 + i * 0.33, 1.632, -0.552 + i * 0.33, 1.778, 0.1212, Color(0.26, 0.29, 0.18))
		kit.goods = false)
	_make("board", [], func():                                     # notice board
		_b("oak", Vector3(-0.9, 0, 0), Vector3(0.9, 1.1, 0.03), Color(0.4, 0.33, 0.27))
		_b("card", Vector3(-0.86, 0.04, 0.03), Vector3(0.86, 1.06, 0.032), Color(0.5, 0.36, 0.24), "b")
		var r := RandomNumberGenerator.new()
		r.seed = 77
		for i in 16:
			var t := Transform3D(Basis(Vector3.BACK, r.randf_range(-0.08, 0.08)), Vector3(r.randf_range(-0.7, 0.7), r.randf_range(0.2, 0.9), 0.033 + i * 0.0004))
			_on("paper_%d" % [3, 4, 1, 5, 0, 2, 4, 0][i % 8], -0.1, -0.14, 0.1, 0.14, 0, Color.WHITE * r.randf_range(0.85, 1.0), Rect2(0, 0, 1, 1), t)
			kit.rod("steel", t, Vector3(0, 0.125, 0), Vector3(0, 0.125, 0.008), 0.006, 0.004, [Color(0.6, 0.06, 0.05), Color(0.06, 0.2, 0.5), Color(0.7, 0.6, 0.05)][i % 3], 7))


# ---------------------------------------------------------------- jewelry store
# after real store fixtures: a glass counter with a wooden foot, a light strip under the front edge, rings in rolls of
# velvet, necklaces on busts, watches on pillows
const GOLD := Color(1.0, 0.74, 0.30)
const SILVER := Color(0.93, 0.94, 0.95)
const VELVET := [Color(0.05, 0.06, 0.12), Color(0.82, 0.78, 0.70), Color(0.05, 0.05, 0.055)]
const GEMS := [Color(0.92, 0.97, 1.0), Color(0.75, 0.02, 0.05), Color(0.02, 0.12, 0.62), Color(0.01, 0.42, 0.16), Color(0.92, 0.97, 1.0)]


## A cut stone: a flat top, a wide middle, a point below. at = its middle.
func _gem(t: Transform3D, at: Vector3, r: float, c: Color) -> void:
	kit.rod("mirror", t, at, at + Vector3(0, r * 0.45, 0), r, r * 0.6, c, 6)
	kit.rod("mirror", t, at - Vector3(0, r * 0.8, 0), at, 0.0, r, c, 6, false)


## A band standing up, in a slot of the velvet, with a stone on top or not.
func _ring(t: Transform3D, c: Color, gem := -1) -> void:
	var r := 0.0095
	for i in 9:
		var a := deg_to_rad(-45.0 + i * 30.0)
		var b := deg_to_rad(-45.0 + (i + 1) * 30.0)
		kit.rod("steel", t, Vector3(cos(a) * r, sin(a) * r, 0), Vector3(cos(b) * r, sin(b) * r, 0), 0.0015, -1, c, 4, false)
	if gem >= 0:
		_gem(t, Vector3(0, r + 0.003, 0), 0.0042, GEMS[gem])


## Rolls of velvet with rings between them.
func _ring_tray(t: Transform3D, r: RandomNumberGenerator, cloth: Color) -> void:
	kit.box("oak", t, Vector3(-0.115, 0, -0.085), Vector3(0.115, 0.012, 0.085), Color(0.35, 0.28, 0.22), "d")
	for i in 5:
		kit.rod("velvet", t, Vector3(-0.108, 0.016, -0.066 + i * 0.033), Vector3(0.108, 0.016, -0.066 + i * 0.033), 0.0165, -1, cloth, 8)
	for i in 4:
		var c: Color = GOLD if i % 2 == 0 else SILVER
		var gem := r.randi() % 5
		for j in 7:
			if r.randf() < 0.85:
				_ring(t * Transform3D(Basis(Vector3.RIGHT, -0.25), Vector3(-0.09 + j * 0.03, 0.031, -0.049 + i * 0.033)), c, gem if i < 3 else -1)


## A chain along points, as beads of metal.
func _chain(t: Transform3D, pts: Array, w: float, c: Color) -> void:
	for i in pts.size() - 1:
		kit.rod("steel", t, pts[i], pts[i + 1], w, w * 0.7, c, 4, false)


## A bust with a necklace. kind 0: a pendant, 1: stones all along, 2: two chains.
func _bust(t: Transform3D, cloth: Color, metal: Color, kind: int, gem: int) -> void:
	# chest, shoulders, neck: how high, half as wide, half as deep, how far forward
	var knots := [[0.0, 0.094, 0.046, 0.0], [0.045, 0.101, 0.055, 0.003], [0.10, 0.108, 0.053, 0.0], [0.138, 0.093, 0.043, -0.005], [0.163, 0.056, 0.036, -0.008], [0.19, 0.036, 0.032, -0.006], [0.225, 0.032, 0.031, 0.0], [0.262, 0.034, 0.034, 0.006]]
	var rows := []
	for i in knots.size() - 1:                                       # smooth in between
		for k in 3:
			var row := []
			for v in 4:
				row.append(cubic_interpolate(knots[i][v], knots[i + 1][v], knots[maxi(i - 1, 0)][v], knots[mini(i + 2, knots.size() - 1)][v], k / 3.0))
			rows.append(row)
	rows.append(knots[-1])
	var n := 20
	var on := func(y: float, a: float, out: float) -> Vector3:
		for i in rows.size() - 1:
			if y <= rows[i + 1][0] or i == rows.size() - 2:
				var k := clampf((y - rows[i][0]) / (rows[i + 1][0] - rows[i][0]), 0.0, 1.0)
				return Vector3(sin(a) * (lerpf(rows[i][1], rows[i + 1][1], k) + out), y, cos(a) * (lerpf(rows[i][2], rows[i + 1][2], k) + out) + lerpf(rows[i][3], rows[i + 1][3], k))
		return Vector3.ZERO
	var c := cloth.srgb_to_linear()
	t = t * Transform3D(Basis(), Vector3(0, 0.012, 0))
	kit.soft("veneer", t, Vector3(-0.1, -0.012, -0.054), Vector3(0.1, 0.0, 0.056), Color(0.34, 0.26, 0.22), 0.004)
	for i in rows.size() - 1:
		for j in n:
			var a := TAU * j / n
			var e := TAU * (j + 1) / n
			var p := [on.call(rows[i][0], a, 0.0), on.call(rows[i][0], e, 0.0), on.call(rows[i + 1][0], e, 0.0), on.call(rows[i + 1][0], a, 0.0)]
			var normals := []
			for q in 4:
				var h: float = a if q in [0, 3] else e
				var k: int = i if q < 2 else i + 1
				var up: int = mini(k + 1, rows.size() - 1)
				var lo: int = maxi(k - 1, 0)
				var lean: float = (rows[up][1] - rows[lo][1]) / (rows[up][0] - rows[lo][0])
				normals.append((t.basis * Vector3(sin(h) / rows[k][1], -lean / rows[k][1], cos(h) / rows[k][2])).normalized())
			kit.quad("velvet", t * p[0], t * p[1], t * p[2], t * p[3], c, Vector2.ONE, Vector2.ZERO, normals)
	kit.rod("velvet", t, Vector3(0, 0.261, 0.006), Vector3(0, 0.266, 0.006), 0.034, 0.026, cloth, n)
	var all: bool = kit.goods
	kit.goods = true                                                 # the necklace; the bust itself stays, unless it's in a case
	for q: Array in [[0.075, 0.0016], [0.115, 0.0014]] if kind == 2 else [[0.075 if kind == 0 else 0.10, 0.0014 if kind == 0 else 0.0022]]:
		var pts := []
		for i in 19:
			var k := absf(i - 9) / 9.0
			pts.append(on.call(lerpf(q[0], 0.186, pow(k, 1.3)), deg_to_rad((i - 9) * 10.0), 0.0022))
		_chain(t, pts, q[1], metal)
		if kind == 1:
			for i in range(3, 16):
				_gem(t * Transform3D(Basis(Vector3.RIGHT, PI / 2), pts[i] + Vector3(0, 0, 0.002)), Vector3.ZERO, 0.0062 - absf(i - 9) * 0.0005, GEMS[gem])
		elif kind == 0:
			var low: Vector3 = pts[9] + Vector3(0, -0.013, 0.003)
			kit.rod("steel", t, pts[9], low + Vector3(0, 0.006, 0), 0.0016, -1, metal, 4, false)
			kit.rod("steel", t, low + Vector3(0, 0, -0.002), low + Vector3(0, 0, 0.001), 0.011, -1, metal, 12)
			_gem(t * Transform3D(Basis(Vector3.RIGHT, PI / 2), low + Vector3(0, 0, 0.001)), Vector3.ZERO, 0.008, GEMS[gem])
	kit.goods = all


## A watch around its pillow, lying at a slant.
func _watch(t: Transform3D, cloth: Color, metal: Color, face: Color) -> void:
	kit.soft("velvet", t, Vector3(-0.034, 0.004, -0.03), Vector3(0.034, 0.044, 0.03), cloth, 0.014)
	for q in [[-0.032, -0.018], [0.018, 0.032]]:                    # the band over the pillow, before and behind the case
		kit.box("steel", t, Vector3(-0.0095, 0.043, q[0]), Vector3(0.0095, 0.0465, q[1]), metal * 0.85, "d")
	for z: float in [-0.0325, 0.0315]:
		kit.box("steel", t, Vector3(-0.009, 0.008, z - 0.001), Vector3(0.009, 0.045, z + 0.002), metal * 0.8, "d")
	kit.rod("steel", t, Vector3(0, 0.043, 0), Vector3(0, 0.051, 0), 0.0205, 0.019, metal, 18)
	kit.rod("steel", t, Vector3(0, 0.0505, 0), Vector3(0, 0.0514, 0), 0.0165, -1, face, 18)
	kit.rod("steel", t, Vector3(0.019, 0.047, 0), Vector3(0.0235, 0.047, 0), 0.0025, -1, metal, 6)
	for i in 12:
		var a := TAU * i / 12
		kit.box("steel", t * Transform3D(Basis(Vector3.UP, a), Vector3(0, 0.0515, 0)), Vector3(-0.0005, 0, -0.0150), Vector3(0.0005, 0.0003, -0.0122), Color.WHITE, "d")
	for q in [[0.9, 0.0085, 0.0009], [-0.95, 0.0125, 0.0007]]:
		kit.box("steel", t * Transform3D(Basis(Vector3.UP, q[0]), Vector3(0, 0.0519, 0)), Vector3(-q[2], 0, -q[1]), Vector3(q[2], 0.0003, 0.002), Color.WHITE, "d")


## Bracelets on a bar on a foot.
func _bracelets(t: Transform3D, r: RandomNumberGenerator, cloth: Color) -> void:
	kit.rod("oak", t, Vector3.ZERO, Vector3(0, 0.01, 0), 0.04, 0.036, Color(0.3, 0.24, 0.2), 14)
	kit.rod("steel", t, Vector3(0, 0.01, 0), Vector3(0, 0.09, 0), 0.006, -1, GOLD * 0.8, 8)
	kit.rod("velvet", t, Vector3(-0.09, 0.11, 0), Vector3(0.09, 0.11, 0), 0.024, -1, cloth, 12)
	for i in 6:
		var x := -0.07 + i * 0.028
		var c: Color = GOLD if r.randf() < 0.6 else SILVER
		var w := r.randf_range(0.0015, 0.0035)
		for j in 12:
			var a := TAU * j / 12
			var b := TAU * (j + 1) / 12
			var o := 0.0275
			kit.rod("steel", t, Vector3(x, 0.107 + cos(a) * o, sin(a) * o), Vector3(x, 0.107 + cos(b) * o, sin(b) * o), w, -1, c, 4, false)
			if i % 3 == 1 and j in [0, 1, 2, 3, 11, 10]:
				_gem(t * Transform3D(Basis(Vector3.RIGHT, a), Vector3(x, 0.107 + cos(a) * (o + 0.002), sin(a) * (o + 0.002))), Vector3.ZERO, 0.0032, GEMS[0])


## Pairs of earrings on a small slanted card stand.
func _earrings(t: Transform3D, r: RandomNumberGenerator, cloth: Color) -> void:
	var s := t * Transform3D(Basis(Vector3.RIGHT, -0.35), Vector3(0, 0.006, 0))
	kit.box("velvet", s, Vector3(-0.07, 0, -0.012), Vector3(0.07, 0.15, 0), cloth)
	kit.box("velvet", t, Vector3(-0.07, 0, -0.07), Vector3(0.07, 0.008, 0.02), cloth, "d")
	for i in 3:
		for j in 3:
			var c: Color = GOLD if (i + j) % 2 else SILVER
			var g := r.randi() % 5
			for k: float in [-0.007, 0.007]:
				var at := Vector3(-0.043 + i * 0.043 + k, 0.127 - j * 0.045, 0.001)
				kit.rod("steel", s, at, at + Vector3(0, -0.014 - 0.004 * j, 0.001), 0.0012, -1, c, 4)
				_gem(s * Transform3D(Basis(Vector3.RIGHT, PI / 2), at + Vector3(0, -0.017 - 0.004 * j, 0.002)), Vector3.ZERO, 0.0045, GEMS[g])


## Fills a shelf of a case. mix = what stands on it, in turn.
func _jewels(x0: float, x1: float, y: float, z: float, r: RandomNumberGenerator, cloth: Color, mix: Array) -> void:
	kit.goods = true
	var wide := {"rings": 0.27, "bust": 0.24, "watch": 0.095, "bracelets": 0.23, "earrings": 0.18}
	var x := x0
	var i := 0
	while x + wide[mix[i % mix.size()]] <= x1:
		var kind: String = mix[i % mix.size()]
		var t := T * Transform3D(Basis(Vector3.UP, r.randf_range(-0.06, 0.06)), Vector3(x + wide[kind] / 2, y, z))
		var metal: Color = GOLD if r.randf() < 0.6 else SILVER
		match kind:
			"rings": _ring_tray(t, r, cloth)
			"bust": _bust(t, cloth, metal, r.randi() % 3, r.randi() % 5)
			"watch": _watch(t * Transform3D(Basis(Vector3.RIGHT, 0.3), Vector3(0, 0.008, 0)), cloth, metal, [Color(0.02, 0.03, 0.08), Color(0.9, 0.9, 0.88), Color(0.02, 0.02, 0.02), Color(0.02, 0.10, 0.06)][r.randi() % 4])
			"bracelets": _bracelets(t, r, cloth)
			"earrings": _earrings(t, r, cloth)
		x += wide[kind] + 0.012
		i += 1
	kit.goods = false


func _jewelry() -> void:
	const WOOD := Color(0.42, 0.33, 0.28)
	for k in 3:
		_make("jewelry_counter_%d" % k, [0.5, 1.045, 0.3], func():       # 1 m of glass counter. The front is where the customers stand
			var r := RandomNumberGenerator.new()
			r.seed = 300 + k
			var cloth: Color = VELVET[k % 2]
			_b("steel", Vector3(-0.5, 0, -0.26), Vector3(0.5, 0.08, 0.24), BLACK, "d")
			_b("veneer", Vector3(-0.5, 0.08, -0.29), Vector3(0.5, 0.58, 0.29), WOOD, "d")
			for x: float in [-0.46, 0.02]:                               # raised panels, and a lock on the back
				_s("veneer", Vector3(x, 0.14, 0.285), Vector3(x + 0.44, 0.52, 0.302), WOOD * 1.15, 0.008)
				_b("veneer", Vector3(x, 0.12, -0.3), Vector3(x + 0.44, 0.55, -0.285), WOOD * 1.1, "f")
				_r("steel", Vector3(x + 0.22, 0.48, -0.3), Vector3(x + 0.22, 0.48, -0.306), 0.011, -1, GOLD * 0.8, 10)
			_b("velvet", Vector3(-0.49, 0.58, -0.28), Vector3(0.49, 0.6, 0.28), cloth, "d")
			_b("veneer", Vector3(-0.49, 0.6, -0.285), Vector3(0.49, 1.03, -0.28), WOOD * 1.2)
			_b("glass", Vector3(-0.49, 0.6, 0.283), Vector3(0.49, 1.03, 0.287), Color.WHITE, "lrudb")
			_b("glass", Vector3(-0.5, 1.035, -0.3), Vector3(0.5, 1.045, 0.3), Color.WHITE, "lrd")
			_b("glass", Vector3(-0.47, 0.81, -0.27), Vector3(0.47, 0.818, 0.02))
			for z: float in [-0.29, 0.28]:                               # the frame
				_b("steel", Vector3(-0.5, 1.02, z), Vector3(0.5, 1.04, z + 0.012), GOLD * 0.75)
				_b("steel", Vector3(-0.5, 0.58, z), Vector3(0.5, 0.595, z + 0.012), GOLD * 0.75)
				for x: float in [-0.5, 0.494]:
					_b("steel", Vector3(x, 0.58, z), Vector3(x + 0.006, 1.04, z + 0.012), GOLD * 0.75)
			_b("glow_warm", Vector3(-0.48, 1.008, 0.262), Vector3(0.48, 1.02, 0.278))
			_jewels(-0.45, 0.46, 0.6, 0.14, r, VELVET[(k + 1) % 2], [["rings", "watch", "watch"], ["watch", "rings", "earrings"], ["earrings", "bracelets", "rings"]][k])
			_jewels(-0.45, 0.46, 0.6, -0.12, r, VELVET[(k + 1) % 2], [["bracelets", "earrings"], ["rings", "bracelets"], ["watch", "watch", "watch", "rings"]][k])
			_jewels(-0.45, 0.46, 0.818, -0.12, r, VELVET[(k + 1) % 2], [["earrings", "watch", "watch"], ["bracelets", "earrings"], ["rings", "earrings"]][k]))
	for k in 2:
		_make("jewelry_wall_%d" % k, [0.75, 2.0, 0.2], func():           # a lit case against the wall, 1.5 m
			var r := RandomNumberGenerator.new()
			r.seed = 320 + k
			_b("steel", Vector3(-0.72, 0, -0.19), Vector3(0.72, 0.08, 0.16), BLACK, "d")
			_b("veneer", Vector3(-0.75, 0.08, -0.2), Vector3(0.75, 0.7, 0.2), WOOD, "d")
			for i in 3:
				_s("veneer", Vector3(-0.72 + i * 0.485, 0.13, 0.195), Vector3(-0.25 + i * 0.485, 0.65, 0.212), WOOD * 1.15, 0.008)
				_r("steel", Vector3(-0.29 + i * 0.485, 0.4, 0.21), Vector3(-0.29 + i * 0.485, 0.4, 0.235), 0.009, 0.013, GOLD * 0.85, 10)
			_b("velvet", Vector3(-0.73, 0.7, -0.2), Vector3(0.73, 1.93, -0.185), VELVET[k], "b")
			_b("veneer", Vector3(-0.75, 1.93, -0.2), Vector3(0.75, 2.0, 0.2), WOOD)
			for x: float in [-0.75, 0.735]:
				_b("veneer", Vector3(x, 0.7, -0.2), Vector3(x + 0.015, 1.93, 0.2), WOOD)
			_b("glow_warm", Vector3(-0.7, 1.918, 0.12), Vector3(0.7, 1.93, 0.15))
			for i in 4:
				var y := 0.7 + i * 0.307
				if i > 0:
					_b("glass", Vector3(-0.73, y - 0.008, -0.18), Vector3(0.73, y, 0.15))
					_b("steel", Vector3(-0.73, y - 0.009, 0.15), Vector3(0.73, y + 0.001, 0.153), GOLD * 0.8)
				_jewels(-0.7, 0.71, y, -0.03, r, VELVET[1 - k], [["bust"], ["bust", "bracelets"], ["watch", "watch", "earrings", "watch"], ["bracelets", "rings", "earrings"]][(i + k) % 4])
			for x: float in [-0.735, 0.002]:                             # two glass doors
				_b("glass", Vector3(x, 0.71, 0.19), Vector3(x + 0.733, 1.92, 0.195), Color.WHITE, "lrudb")
				_b("steel", Vector3(x, 0.7, 0.188), Vector3(x + 0.733, 0.715, 0.2), GOLD * 0.75)
				_b("steel", Vector3(x, 1.915, 0.188), Vector3(x + 0.733, 1.93, 0.2), GOLD * 0.75)
				for q: float in [x, x + 0.725]:
					_b("steel", Vector3(q, 0.7, 0.188), Vector3(q + 0.008, 1.93, 0.2), GOLD * 0.75)
			_r("steel", Vector3(-0.03, 1.28, 0.2), Vector3(-0.03, 1.28, 0.206), 0.009, -1, SILVER, 10))
	for k in 2:
		_make("jewelry_bust_%d" % k, [], func():                         # stands on a counter, half as big again
			_bust(T * Transform3D(Basis.from_scale(Vector3.ONE * 1.5), Vector3.ZERO), VELVET[k], [SILVER, GOLD][k], [1, 2][k], [3, 0][k]))
	_make("jewelry_pedestal", [0.27, 1.45, 0.27], func():                # one good piece under glass
		_b("steel", Vector3(-0.22, 0, -0.22), Vector3(0.22, 0.06, 0.22), BLACK, "d")
		_s("veneer", Vector3(-0.25, 0.06, -0.25), Vector3(0.25, 1.0, 0.25), WOOD, 0.01)
		_b("steel", Vector3(-0.265, 1.0, -0.265), Vector3(0.265, 1.025, 0.265), GOLD * 0.75)
		_b("velvet", Vector3(-0.24, 1.025, -0.24), Vector3(0.24, 1.03, 0.24), VELVET[0], "d")
		_r("velvet", Vector3(0, 1.03, 0), Vector3(0, 1.09, 0), 0.12, 0.11, VELVET[0], 18)
		_bust(T * Transform3D(Basis(), Vector3(0, 1.09, 0)), VELVET[1], SILVER, 1, 2)
		for s in 4:
			var t := T * Transform3D(Basis(Vector3.UP, s * PI / 2), Vector3.ZERO)
			kit.box("glass", t, Vector3(-0.25, 1.025, 0.246), Vector3(0.25, 1.44, 0.25), Color.WHITE, "lrudb")
			kit.box("steel", t, Vector3(-0.252, 1.43, 0.24), Vector3(0.252, 1.445, 0.252), GOLD * 0.75)
			kit.box("steel", t, Vector3(0.242, 1.025, 0.242), Vector3(0.252, 1.44, 0.252), GOLD * 0.75)
		_b("glass", Vector3(-0.25, 1.438, -0.25), Vector3(0.25, 1.442, 0.25), Color.WHITE, "lrfbd"))


# ---------------------------------------------------------------- bank
func _bank() -> void:
	_make("teller", [0.75, 1.1, 0.35], func():                     # 1.5 m of bank counter with glass
		_b("veneer", Vector3(-0.75, 0.1, -0.3), Vector3(0.75, 1.05, 0.28), Color(0.6, 0.5, 0.45))
		_b("terrazzo", Vector3(-0.75, 0, -0.3), Vector3(0.75, 0.1, 0.31), Color(0.3, 0.3, 0.3))
		for x: float in [-0.55, 0.0, 0.55]:
			_b("veneer", Vector3(x - 0.17, 0.2, 0.28), Vector3(x + 0.17, 0.95, 0.30), Color(0.68, 0.58, 0.5), "b")
		_s("terrazzo", Vector3(-0.75, 1.05, -0.36), Vector3(0.75, 1.1, 0.36), Color(0.55, 0.53, 0.5), 0.01)
		_b("glass", Vector3(-0.72, 1.28, -0.01), Vector3(0.72, 2.0, 0.0))
		for x: float in [-0.75, 0.72]:
			_s("steel", Vector3(x, 1.1, -0.03), Vector3(x + 0.03, 2.05, 0.02), Color(0.55, 0.45, 0.25))
		_b("steel", Vector3(-0.75, 2.0, -0.03), Vector3(0.75, 2.05, 0.02), Color(0.55, 0.45, 0.25)))
	_make("deposit_boxes", [0.75, 2.1, 0.3], func():               # small doors on top, big ones below, like in a real vault
		_b("steel", Vector3(-0.75, 0, -0.3), Vector3(0.75, 2.1, 0.278), Color(0.17, 0.165, 0.15))
		_b("steel", Vector3(-0.75, 2.055, 0.278), Vector3(0.75, 2.1, 0.297), Color(0.62, 0.6, 0.55), "b")
		_b("steel", Vector3(-0.75, 0, 0.278), Vector3(0.75, 0.05, 0.297), Color(0.4, 0.39, 0.36), "b")
		var r := RandomNumberGenerator.new()
		r.seed = 55
		var y := 0.053
		var n := 0
		for q in [["deposit_x", 4, 1, 1, 0.284], ["deposit_l", 8, 2, 2, 0.213], ["deposit_m", 8, 3, 3, 0.142], ["deposit_s", 8, 12, 6, 0.0711]]:
			var across := {"deposit_x": 2, "deposit_l": 2}.get(q[0], 4) as int      # doors next to each other on the printed sheet
			for j: int in q[2]:
				for i: int in q[1]:
					var u: float = 1.456 / q[1]
					var x: float = -0.728 + i * u
					n += 1
					var sheet := Rect2(float(i % across) / across, float(j % q[3]) / q[3], 1.0 / across, 1.0 / q[3])
					var taken := n % 11 == 4 or n % 23 == 7               # broken open once somebody has been here
					if taken:
						_b("steel", Vector3(x + 0.004, y + 0.004, 0.278), Vector3(x + u - 0.004, y + q[4] - 0.004, 0.2785), Color(0.012, 0.012, 0.012), "bdulr")
						if n % 3:                                         # the tin inside, with its lid's edge and handle
							_b("steel", Vector3(x + 0.014, y + 0.008, 0.2785), Vector3(x + u - 0.014, y + q[4] * 0.8, 0.281), Color(0.42, 0.43, 0.42), "b")
							_b("steel", Vector3(x + u * 0.38, y + q[4] * 0.36, 0.281), Vector3(x + u * 0.62, y + q[4] * 0.48, 0.286), Color(0.2, 0.2, 0.2), "b")
					kit.goods = taken
					var c := Color(0.70, 0.68, 0.62) * r.randf_range(0.86, 1.06)
					_b("steel", Vector3(x + 0.0015, y + 0.0015, 0.278), Vector3(x + u - 0.0015, y + q[4] - 0.0015, 0.29), Color(0.5, 0.49, 0.45), "bf")
					_on(q[0], x + 0.0005, y + 0.0005, x + u - 0.0005, y + q[4] - 0.0005, 0.29, c, sheet)
					kit.goods = false
				y += q[4])
	_vault_door()
	_bank_doors()
	_make("cash_pallet", [0.48, 0.72, 0.4], func():
		var wood := Color(0.72, 0.62, 0.5)
		for i in 7:
			_b("oldwood", Vector3(-0.5 + i * 0.146, 0.1, -0.41), Vector3(-0.5 + i * 0.146 + 0.122, 0.12, 0.41), wood * (0.85 + 0.05 * (i * 5 % 4)))
		for z: float in [-0.41, -0.022, 0.366]:
			_b("oldwood", Vector3(-0.5, 0.018, z), Vector3(0.498, 0.1, z + 0.044), wood * 0.8)
		for i in 3:
			_b("oldwood", Vector3(-0.5 + i * 0.438, 0, -0.41), Vector3(-0.5 + i * 0.438 + 0.122, 0.018, 0.41), wood * 0.75)
		# bundles of ten straps, a hundred notes each: 156 by 66 by 110 mm, stacked like at a cash center and picked at from one corner
		var r := RandomNumberGenerator.new()
		r.seed = 6
		var high := func(x: int, z: int) -> int:
			if x < 0 or x > 5 or z < 0 or z > 10: return 0
			return 5 - int(x + (10 - z) * 0.5 < 2.6) - int(x + (10 - z) * 0.5 < 1.4) - int((x * 7 + z * 3) % 11 == 0) + int((x * 5 + z * 7) % 13 < 3 and x > 1)
		kit.goods = true
		for x in 6:
			for z in 11:
				var n: int = high.call(x, z)
				for y in n:
					var last := y == n - 1
					var at := Vector3(-0.395 + x * 0.158 + r.randf_range(-0.001, 0.001), 0.12 + y * 0.11, -0.34 + z * 0.068)
					var c := Color(0.80, 0.80, 0.71) * r.randf_range(0.82, 1.0)
					var open := [high.call(x, z + 1) <= y, high.call(x, z - 1) <= y, high.call(x + 1, z) <= y, high.call(x - 1, z) <= y]
					_cash(Transform3D(Basis(Vector3.UP, r.randf_range(-0.03, 0.03) if last else 0.0), at), 10, 0, Color(c, 1.0), open if not last else [true, true, true, true], last)
		for q in [[1.0, 6.0, 0.5], [2.1, 3.2, -0.35], [4.0, 7.4, 1.2], [3.2, 1.0, 0.15], [0.7, 9.0, -0.7], [4.6, 4.4, 0.9]]:      # loose straps thrown on top
			var n: int = maxi(high.call(roundi(q[0]), roundi(q[1])), maxi(high.call(floori(q[0]), floori(q[1])), high.call(ceili(q[0]), ceili(q[1]))))
			_cash(Transform3D(Basis(Vector3.UP, q[2]), Vector3(-0.395 + q[0] * 0.158, 0.12 + n * 0.11, -0.34 + q[1] * 0.068)), 1, n + int(q[1]), Color(0.80, 0.80, 0.71), [true, true, true, true], true)
		kit.goods = false)
	_make("atm", [0.3, 1.66, 0.36], _atm)
	_make("rope_post", [], func():
		_r("steel", Vector3.ZERO, Vector3(0, 0.04, 0), 0.16, 0.12, Color(0.6, 0.5, 0.28), 16)
		_r("steel", Vector3(0, 0.04, 0), Vector3(0, 0.95, 0), 0.025, -1, Color(0.6, 0.5, 0.28), 10)
		_r("steel", Vector3(0, 0.95, 0), Vector3(0, 1.02, 0), 0.045, 0.02, Color(0.6, 0.5, 0.28), 10)
		for i in 10:
			var f := func(k: float) -> Vector3: return Vector3(k * 0.16, 0.9 - 0.24 * (1.0 - pow(k / 5.0 - 1.0, 2.0)), 0)
			_r("carpet", f.call(float(i)), f.call(float(i + 1)), 0.022, -1, Color(0.28, 0.04, 0.05), 7))


## The cash machine, after a free-standing lobby ATM (an NCR SelfServ 22 is 0.49 m wide and 1.54 high) and the one in the reference
## picture Muzz gave: lit sign on top, a hood around a dark face with the screen leaning back, four keys on each side of it, card
## reader and receipt slot on the right, the PIN pad on a sloping deck, the cash slot in the lip under it, a locked door below.
## Every part somebody will use later is a shape of its own. Nothing here shares a plane with anything else.
func _atm() -> void:
	var body := Color(0.84, 0.84, 0.81)
	var face := Color(0.10, 0.17, 0.37)
	var old := T
	_s("steel", Vector3(-0.275, 0, -0.34), Vector3(0.275, 0.157, 0.195), Color(0.19, 0.24, 0.33), 0.008)       # the plinth, set back for your toes
	_s("steel", Vector3(-0.29, 0.16, -0.35), Vector3(0.29, 0.78, 0.22), body, 0.018)                           # the safe
	_on("m_door", -0.255, 0.19, 0.255, 0.75, 0.2235, body)
	_r("steel", Vector3(0.2, 0.47, 0.222), Vector3(0.2, 0.47, 0.236), 0.016, -1, LIGHT, 14)                    # its lock
	_b("steel", Vector3(0.1985, 0.462, 0.236), Vector3(0.2015, 0.478, 0.2368), BLACK, "b")
	_s("steel", Vector3(-0.2, 0.44, 0.222), Vector3(-0.17, 0.5, 0.24), DARK, 0.006)                            # and handle
	_on("atm_stickers", -0.245, 0.672, -0.095, 0.737, 0.2265, Color.WHITE, Rect2(0, 0.5, 0.5, 0.5))            # camera notice
	_on("atm_stickers", 0.095, 0.672, 0.245, 0.737, 0.2265, Color.WHITE, Rect2(0.5, 0.5, 0.5, 0.5))            # who to call
	_s("steel", Vector3(-0.29, 0.783, -0.35), Vector3(0.29, 0.88, 0.36), body, 0.014)                          # the lip that sticks out
	_s("steel", Vector3(-0.17, 0.797, 0.358), Vector3(0.17, 0.866, 0.372), LIGHT, 0.006)                       # where the money comes out
	_b("steel", Vector3(-0.15, 0.812, 0.372), Vector3(0.15, 0.84, 0.3735), BLACK, "b")
	_b("steel", Vector3(-0.148, 0.822, 0.3735), Vector3(0.148, 0.829, 0.376), DARK, "b")                       # its shutter
	_b("neon_green", Vector3(-0.15, 0.849, 0.372), Vector3(0.15, 0.855, 0.3738), Color.WHITE, "b")
	_on("atm_stickers", -0.278, 0.818, -0.188, 0.845, 0.3632, Color.WHITE, Rect2(0.3, 0, 0.3333, 0.2308))      # CASH
	T = old * Transform3D(Basis(Vector3.RIGHT, 0.44), Vector3(0, 0.88, 0.36))                                # the deck: y = out of it, -z = up its slope
	_b("steel", Vector3(-0.2645, -0.09, -0.2155), Vector3(0.2645, 0, 0), body, "d")
	_s("steel", Vector3(-0.078, -0.004, -0.168), Vector3(0.078, 0.006, -0.036), LIGHT, 0.004)                 # PIN pad
	_flat("atm_keys", -0.066, -0.156, 0.066, -0.048, 0.0092)
	for x: float in [-1.0, 1.0]:                                                                               # the shield against looks
		_b("steel", Vector3(x * 0.089 - 0.004, 0.0005, -0.176), Vector3(x * 0.089 + 0.004, 0.034, -0.05), BLACK)
	_b("steel", Vector3(-0.085, 0.0005, -0.18), Vector3(0.085, 0.034, -0.172), BLACK)
	_r("steel", Vector3(-0.2, 0, -0.1), Vector3(-0.2, 0.004, -0.1), 0.011, -1, LIGHT, 12)                      # headphones
	_r("steel", Vector3(-0.2, 0.004, -0.1), Vector3(-0.2, 0.0046, -0.1), 0.004, -1, BLACK, 8)
	for i in 3:                                                                                                # speaker
		_b("steel", Vector3(0.15, 0.0005, -0.13 + i * 0.022), Vector3(0.235, 0.0012, -0.12 + i * 0.022), BLACK, "d")
	T = old
	_s("steel", Vector3(-0.29, 0.883, -0.35), Vector3(0.29, 1.42, 0.16), body, 0.018)                          # the hood: back, cheeks, brow
	for x: float in [-1.0, 1.0]:
		_b("steel", Vector3(minf(x * 0.2885, x * 0.265), 0.883, 0.158), Vector3(maxf(x * 0.2885, x * 0.265), 1.418, 0.25), body, "b")
	_b("steel", Vector3(-0.265, 1.357, 0.158), Vector3(0.265, 1.418, 0.25), body, "bu")
	_b("steel", Vector3(-0.265, 0.9, 0.16), Vector3(0.265, 1.357, 0.1635), face, "b")                          # the dark face inside it
	_b("glow_white", Vector3(-0.2, 1.352, 0.17), Vector3(0.2, 1.3565, 0.24), Color(0.8, 0.85, 1.0), "bu")      # light under the brow
	_r("steel", Vector3(-0.232, 1.318, 0.1635), Vector3(-0.232, 1.318, 0.172), 0.014, 0.011, BLACK, 12)        # camera
	_r("steel", Vector3(-0.232, 1.318, 0.172), Vector3(-0.232, 1.318, 0.1735), 0.007, -1, Color(0.1, 0.1, 0.22), 8)
	T = old * Transform3D(Basis(Vector3.RIGHT, -0.2), Vector3(-0.047, 1.165, 0.168))                         # the screen leans back
	_s("steel", Vector3(-0.185, -0.125, -0.02), Vector3(0.185, 0.125, 0.03), BLACK, 0.008)
	_on("atm", -0.14, -0.101, 0.14, 0.101, 0.0335)
	for x: float in [-1.0, 1.0]:                                                                               # a key beside each choice
		for y: float in [0.0155, -0.014, -0.0435, -0.073]:
			_s("steel", Vector3(x * 0.163 - 0.012, y - 0.008, 0.028), Vector3(x * 0.163 + 0.012, y + 0.008, 0.0345), GREY, 0.003)
	T = old
	_s("steel", Vector3(0.162, 1.2, 0.161), Vector3(0.254, 1.262, 0.186), LIGHT, 0.006)                        # card reader
	_b("neon_green", Vector3(0.168, 1.222, 0.186), Vector3(0.248, 1.242, 0.1868), Color.WHITE, "b")
	_b("steel", Vector3(0.172, 1.2275, 0.1868), Vector3(0.244, 1.2365, 0.1876), BLACK, "b")
	_on("atm_stickers", 0.163, 1.272, 0.253, 1.337, 0.1668, Color.WHITE, Rect2(0, 0, 0.3, 0.5))
	_s("steel", Vector3(0.162, 1.075, 0.161), Vector3(0.254, 1.112, 0.18), DARK, 0.005)                        # receipt
	_b("steel", Vector3(0.172, 1.09, 0.18), Vector3(0.244, 1.097, 0.1808), BLACK, "b")
	_b("steel", Vector3(0.18, 1.083, 0.1808), Vector3(0.236, 1.0935, 0.1812), Color(0.92, 0.92, 0.88), "b")    # one left hanging out
	_on("atm_stickers", 0.163, 1.12, 0.253, 1.1445, 0.1668, Color.WHITE, Rect2(0.6333, 0, 0.3667, 0.2308))
	_on("atm_stickers", -0.15, 0.985, 0.06, 1.02, 0.1668, Color.WHITE, Rect2(0.3, 0.2308, 0.7, 0.2692))        # cards it takes
	_b("steel", Vector3(-0.2, 1.42, -0.22), Vector3(0.2, 1.443, 0.08), DARK, "d")                              # the sign on top
	_s("steel", Vector3(-0.275, 1.443, -0.06), Vector3(0.275, 1.66, 0.12), LIGHT, 0.01)
	_on("atm_sign", -0.257, 1.459, 0.257, 1.644, 0.1232)


## Strapped notes on top of each other, standing on t. straps: how many; from: which ones of the printed ten. open: which sides you can
## see (front, back, right, left).
func _cash(t: Transform3D, straps: int, from: int, c: Color, open: Array, top: bool) -> void:
	var h := straps * 0.011
	var part := Rect2(0, float(from % 10) / 10.0 if straps < 10 else 0.0, 1, straps / 10.0)
	for i in 4:
		if open[i]:
			var long := i < 2
			var w := 0.078 if long else 0.033
			_on("cash_side" if long else "cash_end", -w, 0, w, h, 0.033 if long else 0.078, c, part, t * Transform3D(Basis(Vector3.UP, [0.0, PI, PI / 2, -PI / 2][i]), Vector3.ZERO))
	if top:
		_flat("cash", -0.078, -0.033, 0.078, 0.033, h, c, Rect2(0, 0, 1, 1), t)


## The bank's round door, after the one in GTA 5's Pacific Standard heist and photos of Mosler and Diebold vaults: a stepped steel plug
## that fills the hole in the wall. Three parts, because it moves (City/VaultDoor.cs): the door, with 0, 0, 0 on the floor below its
## hinge and the door toward -x, the wheel, and the ring of bolts, both around the middle of the door. The wall is VAULT_WALL behind 0.
const VAULT_R := 1.42                    # of the hole
const VAULT_AT := Vector3(-1.62, 1.47, 0)
const VAULT_WALL := 0.17

func _vault_door() -> void:
	var steel := Color(0.60, 0.61, 0.62)
	var bright := Color(0.86, 0.87, 0.88)
	var dark := Color(0.27, 0.28, 0.29)
	var disc := func(z0: float, z1: float, r0: float, r1: float, c: Color) -> void:
		_r("steel", VAULT_AT + Vector3(0, 0, z0), VAULT_AT + Vector3(0, 0, z1), r0, r1, c, 64)
	var around := func(i: float, n: int) -> Vector3: return Vector3(cos(TAU * i / n), sin(TAU * i / n), 0)
	_make("vault_door", [], func():
		# the plug: two steps, polished where they meet the frame
		disc.call(-0.17, -0.01, 1.46, 1.46, steel)
		disc.call(-0.01, 0.012, 1.46, 1.435, bright)
		disc.call(-0.35, -0.17, 1.39, 1.405, bright)
		disc.call(-0.55, -0.35, 1.31, 1.33, bright)
		disc.call(-0.575, -0.55, 1.28, 1.31, steel)
		# the outside: a raised ring, a sunk one, and the plate with the wheel
		for q in [[0.012, 0.045, 1.24, 1.21, steel], [0.045, 0.05, 1.12, 1.12, dark], [0.045, 0.075, 0.86, 0.83, bright], [0.075, 0.08, 0.76, 0.76, dark], [0.075, 0.115, 0.42, 0.38, bright], [0.115, 0.15, 0.2, 0.17, steel]]:
			disc.call(q[0], q[1], q[2], q[3], q[4])
		for i in 32:
			var d: Vector3 = around.call(i + 0.5, 32)
			_r("steel", VAULT_AT + d * 1.35 + Vector3(0, 0, 0.012), VAULT_AT + d * 1.35 + Vector3(0, 0, 0.03), 0.026, 0.018, bright, 10)
		for i in 24:
			var d: Vector3 = around.call(i, 24)
			_r("steel", VAULT_AT + d * 0.98 + Vector3(0, 0, 0.05), VAULT_AT + d * 0.98 + Vector3(0, 0, 0.072), 0.032, 0.026, steel, 6)
		for s: float in [-1.0, 1.0]:                              # two dials
			var o := VAULT_AT + Vector3(s * 0.58, 0, 0.08)
			_r("steel", o, o + Vector3(0, 0, 0.03), 0.095, 0.09, bright, 28)
			_r("steel", o + Vector3(0, 0, 0.03), o + Vector3(0, 0, 0.05), 0.075, 0.068, BLACK, 28)
			_r("steel", o + Vector3(0, 0, 0.05), o + Vector3(0, 0, 0.085), 0.03, 0.024, bright, 16)
			for i in 20:
				var d: Vector3 = around.call(i, 20)
				_r("steel", o + d * 0.052 + Vector3(0, 0, 0.0505), o + d * (0.066 if i % 5 else 0.062) + Vector3(0, 0, 0.0505), 0.0016, -1, Color(0.95, 0.95, 0.92), 4)
		# the inside: a glass-hard ring with the housings of the bolts, and the maker's plate
		disc.call(-0.6, -0.575, 1.24, 1.26, dark)
		disc.call(-0.64, -0.575, 0.74, 0.78, steel)
		disc.call(-0.665, -0.64, 0.5, 0.53, bright)
		disc.call(-0.685, -0.665, 0.4, 0.42, Color(0.72, 0.56, 0.27))
		for i in 24:
			var d: Vector3 = around.call(i, 24)
			var side := Vector3(-d.y, d.x, 0) * 0.055
			for q in [[0.86, 1.2, 0.055], [0.96, 1.04, 0.072]]:
				_r("steel", VAULT_AT + d * q[0] + Vector3(0, 0, -0.605), VAULT_AT + d * q[1] + Vector3(0, 0, -0.605), q[2], -1, steel if q[2] < 0.06 else dark, 10)
			_r("steel", VAULT_AT + d * 0.72 + Vector3(0, 0, -0.625), VAULT_AT + d * 0.88 + Vector3(0, 0, -0.625), 0.022, -1, bright, 8)
			_r("steel", VAULT_AT + d * 0.62 + side + Vector3(0, 0, -0.64), VAULT_AT + d * 0.62 + side + Vector3(0, 0, -0.655), 0.018, 0.014, bright, 8)
		# the hinge: a crane arm on two knuckles
		_r("steel", Vector3(0, 0.12, 0), Vector3(0, 2.82, 0), 0.055, -1, bright, 16)
		for y: float in [0.62, 2.32]:
			_r("steel", Vector3(0, y - 0.2, 0), Vector3(0, y + 0.2, 0), 0.1, -1, steel, 20)
			for k: float in [-0.215, 0.2]:
				_r("steel", Vector3(0, y + k, 0), Vector3(0, y + k + 0.015, 0), 0.108, -1, dark, 20)
			_s("steel", Vector3(-0.62, y - 0.14, -0.02), Vector3(0, y + 0.14, 0.085), steel, 0.02)
			for x: float in [-0.52, -0.38, -0.24]:
				for k: float in [-0.08, 0.08]:
					_r("steel", Vector3(x, y + k, 0.085), Vector3(x, y + k, 0.105), 0.022, 0.016, bright, 6))
	_make("vault_wheel", [], func():
		_r("steel", Vector3(0, 0, 0.1), Vector3(0, 0, 0.36), 0.045, -1, bright, 20)
		_r("steel", Vector3(0, 0, 0.3), Vector3(0, 0, 0.4), 0.1, 0.085, bright, 24)
		_r("steel", Vector3(0, 0, 0.4), Vector3(0, 0, 0.415), 0.06, 0.045, Color(0.72, 0.56, 0.27), 20)
		for i in 5:
			var d: Vector3 = around.call(i + 0.25, 5)
			_r("steel", d * 0.07 + Vector3(0, 0, 0.35), d * 0.44 + Vector3(0, 0, 0.35), 0.024, 0.019, bright, 12)
			_r("steel", d * 0.44 + Vector3(0, 0, 0.35), d * 0.56 + Vector3(0, 0, 0.35), 0.03, 0.036, dark, 14)
			_r("steel", d * 0.56 + Vector3(0, 0, 0.35), d * 0.572 + Vector3(0, 0, 0.35), 0.036, 0.024, bright, 14)
		for i in 40:
			var a: Vector3 = around.call(i, 40)
			var e: Vector3 = around.call(i + 1, 40)
			_r("steel", a * 0.4 + Vector3(0, 0, 0.35), e * 0.4 + Vector3(0, 0, 0.35), 0.017, -1, bright, 10))
	_make("vault_bolts", [], func():
		for i in 24:
			var d: Vector3 = around.call(i, 24)
			_r("steel", d * 1.25 + Vector3(0, 0, -0.45), d * 1.47 + Vector3(0, 0, -0.45), 0.047, -1, bright, 14)
			_r("steel", d * 1.47 + Vector3(0, 0, -0.45), d * 1.485 + Vector3(0, 0, -0.45), 0.047, 0.036, bright, 14))


## One of the two leaves of the bank's front door: 1.28 m of plate steel with raised panels, a kick plate, a tall pull and three
## hinges, after the doors that are blown up in the prologue of GTA 5 and photos of bank doors. 0, 0, 0 is on the ground at its hinge;
## way is where the other leaf is. City/BankDoor.cs moves them. bent: after the C4 went off between the two, with a hole where it was.
const DOOR_WIDE := 1.281
const DOOR_HIGH := 2.98
const C4_AT := Vector2(1.3, 1.30)        # from the hinge

func _bank_doors() -> void:
	for way: float in [1.0, -1.0]:
		for bent: bool in [false, true]:
			_make("bank_door_%s%s" % ["l" if way > 0 else "r", "_bent" if bent else ""], [], _bank_door.bind(way, bent))


func _bank_door(way: float, bent: bool) -> void:
	var steel := Color(0.40, 0.41, 0.425)
	var plate := Color(0.46, 0.47, 0.485)
	var bright := Color(0.80, 0.81, 0.82)
	var off := func(x: float, y: float) -> float: return Vector2(x, y).distance_to(C4_AT)
	# ragged, and the same for both faces
	var gone := func(x: float, y: float) -> bool: return bent and off.call(x, y) < 0.27 + 0.06 * sin(atan2(y - C4_AT.y, x - C4_AT.x) * 7.0 + way) + 0.03 * sin(y * 41.0)
	var warp := func(p: Vector3) -> Vector3:
		if not bent:
			return Vector3(p.x * way, p.y, p.z)
		var d: float = off.call(p.x, p.y)
		var free := clampf(p.x / DOOR_WIDE, 0.0, 1.0)
		var z := -0.17 * exp(-pow(d / 0.55, 2.0)) - 0.10 * pow(free, 2.2) * exp(-pow((p.y - C4_AT.y) / 1.1, 2.0))
		z -= 0.05 * pow(free, 3.0) * smoothstep(2.0, 2.98, p.y)
		z += 0.012 * sin(p.x * 6.1 + p.y * 3.7 + way) * sin(p.y * 4.3 - p.x * 2.0) * smoothstep(0.0, 0.3, p.x)
		return Vector3((p.x - 0.05 * exp(-pow(d / 0.5, 2.0))) * way, p.y, p.z + z)
	var burnt := func(p: Vector3, c: Color) -> Color:
		if not bent:
			return c
		var k: float = clampf(1.0 - 0.95 * exp(-pow(off.call(p.x, p.y) / 0.62, 2.0)) - 0.12 * sin(p.x * 9.0) * sin(p.y * 7.0), 0.04, 1.0)
		return Color(c.r * k, c.g * k, c.b * k)
	# a flat piece of steel, in small squares when it has to bend and tear. It looks to along x up
	var face := func(o: Vector3, along: Vector3, up: Vector3, c: Color) -> void:
		var step := 0.07 if bent else 9.0
		var nx := maxi(1, ceili(along.length() / step))
		var ny := maxi(1, ceili(up.length() / step))
		var u := along.normalized() * 0.004
		var w := up.normalized() * 0.004
		for i in nx:
			for j in ny:
				var q := []
				for k: Vector2 in [Vector2(i, j), Vector2(i + 1, j), Vector2(i + 1, j + 1), Vector2(i, j + 1)]:
					q.append(o + along * (k.x / nx) + up * (k.y / ny))
				var mid: Vector3 = (q[0] + q[2]) / 2.0
				if gone.call(mid.x, mid.y):
					continue
				if way < 0:                                 # the other leaf is a mirror image: turn it around, or it's inside out
					q = [q[1], q[0], q[3], q[2]]
				var at := []
				var ns := []
				for p: Vector3 in q:
					at.append(warp.call(p))
					var du: Vector3 = warp.call(p + u) - warp.call(p - u)
					var dw: Vector3 = warp.call(p + w) - warp.call(p - w)
					ns.append(du.cross(dw).normalized() * way)
				kit.quad("steel", at[0], at[1], at[2], at[3], (burnt.call(mid, c) as Color).srgb_to_linear(), Vector2.ONE, Vector2.ZERO, ns)
	var box := func(a: Vector3, e: Vector3, c: Color, skip := "") -> void:
		var x := Vector3(e.x - a.x, 0, 0)
		var y := Vector3(0, e.y - a.y, 0)
		var z := Vector3(0, 0, e.z - a.z)
		if not "f" in skip: face.call(a + z, x, y, c)
		if not "b" in skip: face.call(a + x, -x, y, c)
		face.call(a + x + z, -z, y, c)
		face.call(a, z, y, c)
		face.call(a + y + z, x, -z, c)
		face.call(a, x, z, c)
	var rod := func(a: Vector3, e: Vector3, r: float, c: Color, n := 14, parts := 1) -> void:
		var many := parts if bent else 1
		for i in many:
			var p := a.lerp(e, float(i) / many)
			var q := a.lerp(e, float(i + 1) / many)
			var m := (p + q) / 2.0
			if not gone.call(m.x, m.y):
				_r("steel", warp.call(p), warp.call(q), r, -1, burnt.call(m, c), n)
	var x0 := 0.016
	var x1 := 0.016 + DOOR_WIDE
	box.call(Vector3(x0, 0.018, -0.05), Vector3(x1, DOOR_HIGH, 0.0), steel)
	for s: float in [1.0, -1.0]:                                # the same outside and inside
		var f := 0.0 if s > 0 else -0.05
		var on := func(ax: float, ay: float, ex: float, ey: float, from: float, to: float, c: Color) -> void:
			box.call(Vector3(ax, ay, minf(f + s * from, f + s * to)), Vector3(ex, ey, maxf(f + s * from, f + s * to)), c, "b" if s > 0 else "f")
		on.call(x0 + 0.05, 0.06, x1 - 0.13, 0.36, 0.0, 0.004, bright * 0.8)             # kick plate
		for q: Array in [[0.46, 1.00], [1.10, 1.54], [1.64, 2.86]]:
			on.call(x0 + 0.13, q[0], x1 - 0.24, q[1], 0.0, 0.014, plate)
			on.call(x0 + 0.18, q[0] + 0.05, x1 - 0.29, q[1] - 0.05, 0.014, 0.026, plate * 1.08)
		on.call(x1 - 0.115, 0.05, x1 - 0.012, 2.93, 0.0, 0.006, plate * 1.1)            # the edge where the two meet
		for i in 13:                                            # round heads all the way up
			var y := 0.18 + i * 0.215
			rod.call(Vector3(x1 - 0.09, y, f + s * 0.006), Vector3(x1 - 0.09, y, f + s * 0.013), 0.011, bright * 0.8, 8)
		rod.call(Vector3(x1 - 0.175, 0.86, f + s * 0.075), Vector3(x1 - 0.175, 1.78, f + s * 0.075), 0.017, bright, 14, 9)          # the pull
		for y: float in [0.93, 1.71]:
			rod.call(Vector3(x1 - 0.175, y, f), Vector3(x1 - 0.175, y, f + s * 0.075), 0.012, bright, 10)
			rod.call(Vector3(x1 - 0.175, y, f + s * 0.0005), Vector3(x1 - 0.175, y, f + s * 0.008), 0.028, bright, 16)
	if way > 0:                                                 # a strip over the gap between the two, or the light inside shines through
		box.call(Vector3(x1 - 0.022, 0.018, 0.010), Vector3(x1 + 0.030, DOOR_HIGH, 0.016), plate * 1.05)
	else:                                                       # the lock is in the right one
		rod.call(Vector3(x1 - 0.175, 0.70, 0.0), Vector3(x1 - 0.175, 0.70, 0.016), 0.040, bright, 24)
		rod.call(Vector3(x1 - 0.175, 0.70, 0.016), Vector3(x1 - 0.175, 0.70, 0.021), 0.020, Color(0.72, 0.56, 0.27), 20)
		box.call(Vector3(x1 - 0.177, 0.688, 0.021), Vector3(x1 - 0.173, 0.712, 0.0215), BLACK)
	for y: float in [0.38, 1.5, 2.62]:                          # hinges
		rod.call(Vector3(x0 + 0.004, y - 0.09, 0.010), Vector3(x0 + 0.004, y + 0.09, 0.010), 0.014, bright * 0.8, 12)


## In front of the club, after a photo of a Las Vegas nightclub's door: brass posts with thick wine red ropes. One velvet_rope is a post
## with the rope to the next post, 1.7 m along +x (67 inches, what goes with a 6 foot rope); velvet_post ends the line.
## Only the post is solid: a box around the rope would stop bullets in thin air.
const BRASS := Color(0.95, 0.80, 0.47)

func _rope_post() -> void:
	_r("steel", Vector3.ZERO, Vector3(0, 0.018, 0), 0.165, -1, BRASS * 0.8, 24)
	_r("steel", Vector3(0, 0.018, 0), Vector3(0, 0.045, 0), 0.158, 0.075, BRASS, 24)
	_r("steel", Vector3(0, 0.045, 0), Vector3(0, 0.075, 0), 0.045, 0.03, BRASS, 16)
	_r("steel", Vector3(0, 0.075, 0), Vector3(0, 0.9, 0), 0.0255, -1, BRASS, 16)
	_r("steel", Vector3(0, 0.885, 0), Vector3(0, 0.945, 0), 0.036, -1, BRASS, 16)
	_r("steel", Vector3(0, 0.945, 0), Vector3(0, 0.965, 0), 0.036, 0.022, BRASS, 16)
	_r("steel", Vector3(0, 0.965, 0), Vector3(0, 0.985, 0), 0.022, 0.034, BRASS, 16)
	_r("steel", Vector3(0, 0.985, 0), Vector3(0, 1.0, 0), 0.034, 0.018, BRASS, 16)


func _door_line() -> void:
	_make("velvet_post", [0.16, 1.0, 0.16], _rope_post)
	_make("velvet_rope", [0.16, 1.0, 0.16], func():
		_rope_post()
		var hang := func(k: float) -> Vector3:                    # 25 inches off the floor in the middle
			return Vector3(lerpf(0.1, 1.6, k), 0.895 - 0.255 * (1.0 - pow(2.0 * k - 1.0, 2.0)), 0)
		for i in 16:
			var red := Color(0.86, 0.09, 0.14) * (1.0 if i % 2 else 0.94)
			_r("velvet", hang.call(i / 16.0), hang.call((i + 1) / 16.0), 0.021, -1, Color(red, 1.0), 12)
		for e in [[0.0, 0.05, 1.0], [1.0, 0.95, -1.0]]:           # brass end caps, and the hooks that hang in the post's ring
			var a: Vector3 = hang.call(e[0])
			var c: Vector3 = hang.call(e[1])
			_r("steel", a - (c - a) * 0.15, c, 0.026, -1, BRASS, 14)
			var post := Vector3(a.x - e[2] * 0.064, 0.925, 0)
			_r("steel", a, Vector3(a.x - e[2] * 0.035, 0.89, 0), 0.007, -1, BRASS, 8)
			_r("steel", Vector3(a.x - e[2] * 0.035, 0.89, 0), post, 0.007, -1, BRASS, 8)
			_r("steel", post, post + Vector3(-e[2] * 0.012, -0.03, 0), 0.007, -1, BRASS, 8))
	# a steel pipe filled with concrete, 6 5/8 inches thick and 40 inches high
	_make("bollard_steel", [0.1, 1.02, 0.1], func():
		_r("concrete", Vector3.ZERO, Vector3(0, 0.012, 0), 0.19, 0.185, Color(0.7, 0.7, 0.68), 20)
		_r("steel", Vector3(0, 0.012, 0), Vector3(0, 0.05, 0), 0.115, 0.1, Color(0.5, 0.5, 0.5), 20)
		_r("steel", Vector3(0, 0.05, 0), Vector3(0, 0.95, 0), 0.084, -1, Color(0.74, 0.75, 0.76), 20)
		for q in [[0.95, 0.984, 0.084, 0.07], [0.984, 1.006, 0.07, 0.042], [1.006, 1.014, 0.042, 0.012]]:
			_r("steel", Vector3(0, q[0], 0), Vector3(0, q[1], 0), q[2], q[3], Color(0.74, 0.75, 0.76), 20)
		for y: float in [0.70, 0.80]:                             # reflecting tape, so drivers see it at night
			_r("card", Vector3(0, y, 0), Vector3(0, y + 0.05, 0), 0.0855, -1, Color(0.95, 0.72, 0.12), 20)
		_r("steel", Vector3(0, 0.88, 0), Vector3(0, 0.885, 0), 0.0855, -1, Color(0.2, 0.2, 0.2), 20))


# ---------------------------------------------------------------- club
func _club() -> void:
	_make("bar_front", [0.5, 1.1, 0.35], func():                   # 1 m of bar
		_b("veneer", Vector3(-0.5, 0.1, -0.25), Vector3(0.5, 1.04, 0.22), Color(0.28, 0.22, 0.2))
		_b("steel", Vector3(-0.5, 0, -0.2), Vector3(0.5, 0.1, 0.18), BLACK)
		_s("veneer", Vector3(-0.5, 1.04, -0.33), Vector3(0.5, 1.1, 0.38), Color(0.35, 0.25, 0.2), 0.012)
		_b("neon_pink", Vector3(-0.5, 1.015, 0.24), Vector3(0.5, 1.03, 0.26))
		_r("steel", Vector3(-0.5, 0.2, 0.36), Vector3(0.5, 0.2, 0.36), 0.022, -1, Color(0.6, 0.48, 0.25), 8))
	_make("bottles", [0.75, 2.2, 0.2], func():
		_b("veneer", Vector3(-0.75, 0, -0.2), Vector3(0.75, 0.9, 0.2), Color(0.25, 0.2, 0.18))
		_b("mirror", Vector3(-0.72, 0.95, -0.19), Vector3(0.72, 2.2, -0.18), Color.WHITE, "b")
		_b("veneer", Vector3(-0.75, 0.9, -0.2), Vector3(0.75, 2.25, -0.19), Color(0.25, 0.2, 0.18))
		var r := RandomNumberGenerator.new()
		r.seed = 65
		for i in 3:
			var y := 0.95 + i * 0.42
			_b("glass", Vector3(-0.72, y, -0.17), Vector3(0.72, y + 0.012, 0.1))
			_b("neon_blue" if i % 2 else "neon_pink", Vector3(-0.72, y - 0.012, -0.175), Vector3(0.72, y, -0.165))
			kit.goods = true
			for j in 15:
				if r.randf() < 0.75:
					var x := -0.66 + j * 0.095
					var kind := r.randi() % 8
					var c: Color = [Color("5a2608"), Color("6a3408"), Color("a8742c"), Color("8fa4a8"), Color("3c1408"), Color("6f9c8c"), Color("16210f"), Color("4a1c08")][kind]
					var h := r.randf_range(0.17, 0.22)
					_wrap("dram_%d" % kind, Vector3(x, y + 0.012, -0.05), h - 0.012, 0.037, -1, r.randf_range(-0.3, 0.3), Color.WHITE, 12)
					kit.rod("steel", T, Vector3(x, y + h, -0.05), Vector3(x, y + h + 0.045, -0.05), 0.037, 0.014, c, 12, false)
					kit.rod("steel", T, Vector3(x, y + h + 0.045, -0.05), Vector3(x, y + h + 0.08, -0.05), 0.014, -1, c, 8, false)
					_r("steel", Vector3(x, y + h + 0.08, -0.05), Vector3(x, y + h + 0.11, -0.05), 0.016, -1, [BLACK, Color(0.55, 0.42, 0.15), Color(0.4, 0.05, 0.04)][kind % 3], 8)
			kit.goods = false)
	_make("booth", [1.0, 0.95, 0.4], func():                       # 2 m of padded bench
		var c := Color(0.26, 0.04, 0.07)
		_b("steel", Vector3(-1, 0, -0.4), Vector3(1, 0.28, 0.32), BLACK)
		_s("carpet", Vector3(-1, 0.28, -0.4), Vector3(1, 0.47, 0.38), c, 0.05)
		for i in 8:
			_s("carpet", Vector3(-1 + i * 0.25, 0.46, -0.4), Vector3(-0.75 + i * 0.25, 1.05, -0.24), c, 0.06))
	_make("speaker", [0.38, 1.5, 0.35], func():
		_s("steel", Vector3(-0.38, 0, -0.35), Vector3(0.38, 1.5, 0.33), BLACK, 0.02)
		for y: float in [0.42, 1.08]:
			_on("speaker", -0.3, y - 0.3, 0.3, y + 0.3, 0.3315)
			_r("steel", Vector3(0, y, 0.332), Vector3(0, y, 0.35), 0.085, 0.05, DARK, 14))
	_make("dj_desk", [1.0, 1.05, 0.4], func():
		_s("steel", Vector3(-1, 0, -0.4), Vector3(1, 1.0, 0.36), BLACK, 0.02)
		_b("neon_blue", Vector3(-0.95, 0.94, 0.36), Vector3(0.95, 0.96, 0.375))
		_b("neon_blue", Vector3(-0.95, 0.06, 0.36), Vector3(0.95, 0.08, 0.375))
		for x: float in [-0.62, 0.62]:
			_s("steel", Vector3(x - 0.24, 1.0, -0.2), Vector3(x + 0.24, 1.06, 0.2), DARK)
			_flat("deck", x - 0.238, -0.198, x + 0.238, 0.198, 1.0615)
		_s("steel", Vector3(-0.28, 1.0, -0.2), Vector3(0.28, 1.05, 0.2), DARK)
		_flat("mixer", -0.278, -0.198, 0.278, 0.198, 1.0515)
		_on("poster_4", -0.42, 0.16, 0.42, 0.86, 0.3615, Color.WHITE, Rect2(0, 0.03, 1, 0.62)))
	_make("mirror_ball", [], func():
		_r("steel", Vector3(0, 0.3, 0), Vector3(0, 1.2, 0), 0.008, -1, BLACK, 5)
		for i in 10:
			for j in 20:
				var f := func(a: int, b: int, k: float) -> Vector3:
					var u := PI * a / 10
					var v := TAU * b / 20
					return Vector3(sin(u) * cos(v), cos(u), sin(u) * sin(v)) * k
				var n: Vector3 = (f.call(i, j, 1.0) + f.call(i + 1, j + 1, 1.0)).normalized()
				kit.quad("mirror", f.call(i + 1, j + 1, 0.3), f.call(i + 1, j, 0.3), f.call(i, j, 0.3), f.call(i, j + 1, 0.3), Color.WHITE, Vector2.ONE, Vector2.ZERO, [n, n, n, n]))
	_make("stage_light", [], func():
		_r("steel", Vector3(0, 0, 0), Vector3(0, -0.25, 0), 0.015, -1, BLACK, 6)
		kit.rod("steel", Transform3D(Basis(Vector3.RIGHT, 0.7), Vector3(0, -0.3, 0)), Vector3(0, 0.12, 0), Vector3(0, -0.2, 0), 0.09, 0.12, BLACK, 14)
		kit.rod("neon_pink", Transform3D(Basis(Vector3.RIGHT, 0.7), Vector3(0, -0.3, 0)), Vector3(0, -0.2, 0), Vector3(0, -0.203, 0), 0.10, -1, Color.WHITE, 14))


# ---------------------------------------------------------------- warehouse, workshop, building site
func _work() -> void:
	_make("pallet_rack", [1.4, 4.2, 0.55], func():                 # 2.8 m of warehouse racking
		var r := RandomNumberGenerator.new()
		r.seed = 71
		for x: float in [-1.4, 1.32]:
			for z: float in [-0.5, 0.42]:
				_b("steel", Vector3(x, 0, z), Vector3(x + 0.08, 4.2, z + 0.08), Color(0.10, 0.17, 0.32))
			for i in 7:
				_r("steel", Vector3(x + 0.04, 0.2 + i * 0.55, -0.46), Vector3(x + 0.04, 0.75 + i * 0.55, 0.46) if i % 2 == 0 else Vector3(x + 0.04, 0.2 + i * 0.55 + 0.55, -0.46), 0.014, -1, Color(0.10, 0.17, 0.32), 5)
		for y: float in [1.35, 2.75, 4.05]:
			for z: float in [-0.5, 0.44]:
				_b("steel", Vector3(-1.32, y, z), Vector3(1.32, y + 0.11, z + 0.05), Color(0.6, 0.24, 0.05))
			_b("oldwood", Vector3(-1.32, y + 0.11, -0.48), Vector3(1.32, y + 0.13, 0.48), Color(0.7, 0.62, 0.55))
		for y: float in [0.0, 1.48, 2.88]:
			for x: float in [-0.68, 0.68]:
				if r.randf() < 0.82:
					_b("oldwood", Vector3(x - 0.58, y, -0.46), Vector3(x + 0.58, y + 0.12, 0.46), Color(0.7, 0.58, 0.45))
					var h := r.randf_range(0.4, 1.0)
					if r.randf() < 0.65:
						for a in 3:
							for b in 2:
								var hh := h * r.randf_range(0.75, 1.0)
								_carton(Vector3(x - 0.54 + a * 0.36, y + 0.12, -0.42 + b * 0.42), Vector3(x - 0.19 + a * 0.36, y + 0.12 + hh, -0.01 + b * 0.42), r)
					else:
						_pack("wrap", Vector3(x - 0.52, y + 0.12, -0.42), Vector3(x + 0.52, y + 0.12 + h, 0.42), Color.WHITE * r.randf_range(0.8, 1.0), 0.66)
						_on("wrap", -x - 0.52, y + 0.12, -x + 0.52, y + 0.12 + h, 0.42, Color.WHITE, Rect2(0, 0, 0.66, 1), Transform3D(Basis(Vector3.UP, PI), Vector3.ZERO)))
	_make("crate_wood", [0.55, 0.9, 0.45], func():
		_b("planks", Vector3(-0.52, 0.08, -0.42), Vector3(0.52, 0.88, 0.42), Color(0.95, 0.85, 0.7))
		for x: float in [-0.55, 0.45]:
			for z: float in [-0.45, 0.42]:
				_b("planks", Vector3(x, 0.05, z), Vector3(x + 0.1, 0.9, z + 0.03), Color(1.1, 1.0, 0.85))
		for z: float in [-0.45, 0.42]:
			for y: float in [0.05, 0.8]:
				_b("planks", Vector3(-0.45, y, z), Vector3(0.45, y + 0.1, z + 0.03), Color(1.1, 1.0, 0.85))
		for x: float in [-0.5, -0.05, 0.4]:
			_b("planks", Vector3(x, 0, -0.42), Vector3(x + 0.1, 0.08, 0.42), Color(0.8, 0.7, 0.6))
		for side in 2:
			_on("stencil", -0.45, 0.15, 0.45, 0.8, 0.4215, Color.WHITE, Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.UP, PI * side), Vector3.ZERO)))
	_make("tool_chest", [0.38, 1.0, 0.25], func():
		var c := Color(0.42, 0.04, 0.03)
		_s("steel", Vector3(-0.38, 0.12, -0.25), Vector3(0.38, 0.96, 0.24), c, 0.012)
		for i in 6:
			_s("steel", Vector3(-0.36, 0.15 + i * 0.132, 0.23), Vector3(0.36, 0.27 + i * 0.132, 0.25), c * 1.15, 0.004)
			_on("m_panel", -0.358, 0.152 + i * 0.132, 0.358, 0.268 + i * 0.132, 0.2512, Color(0.62, 0.06, 0.045), Rect2(0, 0, 1, 0.45))
			_b("steel", Vector3(-0.34, 0.25 + i * 0.132, 0.25), Vector3(0.34, 0.262 + i * 0.132, 0.262), LIGHT, "b")
		_on("tool_3", -0.34, 0.83, -0.12, 0.9, 0.2522, Color.WHITE, Rect2(0.02, 0.05, 0.62, 0.2))
		_b("carpet", Vector3(-0.38, 0.96, -0.25), Vector3(0.38, 0.975, 0.24), BLACK)
		for x: float in [-0.3, 0.3]:
			for z: float in [-0.18, 0.18]:
				_r("steel", Vector3(x - 0.02, 0.06, z), Vector3(x + 0.02, 0.06, z), 0.06, -1, BLACK, 10))
	_make("car_lift", [], func():
		for x: float in [-1.55, 1.55]:
			_s("steel", Vector3(x - 0.15, 0, -0.18), Vector3(x + 0.15, 3.0, 0.18), Color(0.08, 0.18, 0.4), 0.01)
			_b("steel", Vector3(x - 0.3, 0, -0.35), Vector3(x + 0.3, 0.03, 0.35), DARK)
			_on("hazard", x - 0.13, 1.45, x + 0.13, 1.63, 0.1815)
			_on("tag", x - 0.09, 1.25, x + 0.09, 1.35, 0.1815)
			for z: float in [-0.9, 0.9]:
				_r("steel", Vector3(x, 0.25, 0), Vector3(x * 0.45, 0.25, z), 0.05, -1, Color(0.08, 0.18, 0.4), 6)
		_b("steel", Vector3(-1.55, 3.0, -0.08), Vector3(1.55, 3.12, 0.08), Color(0.08, 0.18, 0.4)))
	_make("workbench", [1.0, 0.9, 0.35], func():
		_s("oldwood", Vector3(-1.0, 0.84, -0.35), Vector3(1.0, 0.9, 0.35), Color(0.6, 0.5, 0.42))
		for x: float in [-0.92, 0.84]:
			for z: float in [-0.3, 0.22]:
				_b("steel", Vector3(x, 0, z), Vector3(x + 0.08, 0.84, z + 0.08), DARK)
		_b("oldwood", Vector3(-0.9, 0.2, -0.3), Vector3(0.9, 0.23, 0.28), Color(0.5, 0.42, 0.36))
		_b("oldwood", Vector3(-1.0, 1.15, -0.35), Vector3(1.0, 2.0, -0.32), Color(0.62, 0.52, 0.42))
		var r := RandomNumberGenerator.new()
		r.seed = 44
		for i in 11:
			var x := -0.88 + i * 0.17
			var h := r.randf_range(0.18, 0.38)
			var c: Color = [Color(0.4, 0.05, 0.04), DARK, GREY, Color(0.5, 0.35, 0.05)][r.randi() % 4]
			_s("steel", Vector3(x - 0.014, 1.88 - h, -0.32), Vector3(x + 0.014, 1.88, -0.295), GREY, 0.005)
			_s("steel", Vector3(x - 0.02, 1.88 - h, -0.322), Vector3(x + 0.02, 1.88 - h * 0.5, -0.29), c, 0.008)
		_s("steel", Vector3(0.55, 0.9, -0.05), Vector3(0.75, 1.08, 0.25), Color(0.12, 0.2, 0.32), 0.02)
		_on("tag", 0.58, 0.95, 0.72, 1.03, 0.2515)
		_good(TOOLS[0], -0.8, 0.9, 0.05, r)
		_good(TOOLS[5], -0.42, 0.9, 0.12, r)
		_good(TOOLS[6], -0.33, 0.9, 0.06, r)
		_good(TOOLS[1], 0.1, 0.9, 0.2, r)
		_good(TOOLS[2], 0.27, 0.9, 0.1, r))
	_make("scaffold", [], func():                                  # 2.4 m wide, 2 m high piece
		for x: float in [-1.2, 1.2]:
			for z: float in [-0.45, 0.45]:
				_r("steel", Vector3(x, 0, z), Vector3(x, 2.0, z), 0.025, -1, GREY, 7)
			for y: float in [0.5, 1.0, 1.95]:
				_r("steel", Vector3(x, y, -0.45), Vector3(x, y, 0.45), 0.02, -1, GREY, 6)
		_r("steel", Vector3(-1.2, 0.1, 0.45), Vector3(1.2, 1.9, 0.45), 0.018, -1, GREY, 6)
		for y: float in [1.0, 1.5]:
			_r("steel", Vector3(-1.2, y, 0.45), Vector3(1.2, y, 0.45), 0.02, -1, GREY, 6)
		for i in 4:
			_b("oldwood", Vector3(-1.25, 1.97, -0.44 + i * 0.22), Vector3(1.25, 2.01, -0.23 + i * 0.22), Color(0.75, 0.66, 0.55)))
	_make("cement_mixer", [0.4, 1.3, 0.6], func():
		_r("steel", Vector3(0, 0.75, -0.1), Vector3(0, 1.05, 0.2), 0.36, 0.38, Color(0.6, 0.28, 0.05), 18)
		_r("steel", Vector3(0, 1.05, 0.2), Vector3(0, 1.4, 0.5), 0.38, 0.2, Color(0.6, 0.28, 0.05), 18)
		for x: float in [-0.35, 0.35]:
			_r("steel", Vector3(x, 0, -0.5), Vector3(x * 0.9, 0.9, 0), 0.025, -1, DARK, 6)
			_r("steel", Vector3(x, 0, 0.4), Vector3(x * 0.9, 0.9, 0), 0.025, -1, DARK, 6)
			_r("steel", Vector3(x - 0.04, 0.18, -0.45), Vector3(x + 0.04, 0.18, -0.45), 0.18, -1, BLACK, 14))
	_make("rebar", [], func():
		var r := RandomNumberGenerator.new()
		r.seed = 2
		for i in 24:
			_r("steel", Vector3(r.randf_range(-0.3, 0.3), 0.02 + (i / 10) * 0.025, -2.8), Vector3(r.randf_range(-0.3, 0.3), 0.02 + (i / 10) * 0.025, 2.8), 0.01, -1, Color(0.3, 0.14, 0.07), 5))
	_make("brick_stack", [0.55, 0.85, 0.5], func():
		_b("oldwood", Vector3(-0.6, 0, -0.55), Vector3(0.6, 0.12, 0.55), Color(0.7, 0.6, 0.5))
		_b("brick", Vector3(-0.55, 0.12, -0.5), Vector3(0.55, 0.85, 0.5)))
	_make("sandpile", [], func():
		var last := []
		for i in 4:
			var ring := []
			for j in 16:
				var a := TAU * j / 16
				var k := 1.0 - i / 4.0
				ring.append(Vector3(cos(a) * 1.9 * k * (1.0 + 0.1 * sin(a * 3 + i)), [0.0, 0.4, 0.8, 1.05][i], sin(a) * 1.6 * k))
			if i > 0:
				for j in 16:
					var q := (j + 1) % 16
					var u := Vector3.UP
					var n0: Vector3 = (Vector3(ring[j].x, 1.4, ring[j].z)).normalized()
					var n1: Vector3 = (Vector3(ring[q].x, 1.4, ring[q].z)).normalized()
					kit.quad("dirt", last[q], last[j], ring[j], ring[q], Color(1.3, 1.15, 0.85), Vector2.ONE, Vector2.ZERO, [n1, n0, n0, n1])
			last = ring
		for j in 16:
			kit.tri("dirt", Vector3(0, 1.12, 0), last[(j + 1) % 16], last[j], Color(1.3, 1.15, 0.85)))


# ---------------------------------------------------------------- what makes a room look used
func _lived_in() -> void:
	var gold := Color(0.6, 0.48, 0.25)
	var wood := Color(0.6, 0.5, 0.42)
	for k in 3:                                                    # 2.4 x 1.6 m
		_make("rug_%d" % k, [], func():
			_b("carpet", Vector3(-1.2, 0.013, -0.8), Vector3(1.2, 0.022, 0.8), Color(0.3, 0.25, 0.2), "du")
			_flat("rug_%d" % k, -1.2, -0.8, 1.2, 0.8, 0.022)
			for x: float in [-1.2, 1.2]:
				for i in 27:
					_b("carpet", Vector3(x - 0.035, 0.013, -0.79 + i * 0.06), Vector3(x + 0.035, 0.017, -0.765 + i * 0.06), Color(0.6, 0.56, 0.46), "d"))
	_make("doormat", [], func():
		_b("carpet", Vector3(-0.6, 0.013, -0.4), Vector3(0.6, 0.025, 0.4), Color(0.05, 0.05, 0.05), "d")
		for i in 14:
			_b("carpet", Vector3(-0.55, 0.025, -0.36 + i * 0.053), Vector3(0.55, 0.029, -0.335 + i * 0.053), Color(0.10, 0.10, 0.095), "d"))
	_make("wall_clock", [], func():                                 # 0,0,0 on the wall, at its middle
		_r("steel", Vector3(0, 0, 0), Vector3(0, 0, 0.035), 0.165, 0.16, BLACK, 28)
		for i in 28:                                                # a round piece of the square picture
			var p := Vector2(cos(TAU * i / 28), sin(TAU * i / 28)) * 0.15
			var q := Vector2(cos(TAU * (i + 1) / 28), sin(TAU * (i + 1) / 28)) * 0.15
			kit.printed("clock", Vector3(0, 0, 0.0355), Vector3(p.x, p.y, 0.0355), Vector3(q.x, q.y, 0.0355), Vector3(0, 0, 0.0355))
			kit.pin([Vector2(0.5, 0.5), Vector2(0.5 + p.x / 0.3, 0.5 - p.y / 0.3), Vector2(0.5 + q.x / 0.3, 0.5 - q.y / 0.3), Vector2(0.5, 0.5)], "clock")
		for q in [[-1.05, 0.085, 0.006], [-4.2, 0.12, 0.004]]:       # twenty to eight, the time of day here
			kit.box("steel", Transform3D(Basis(Vector3.BACK, q[0]), Vector3(0, 0, 0.0375)), Vector3(-q[2], -0.02, 0), Vector3(q[2], q[1], 0.001), BLACK, "b"))
	for k in 5:                                                    # framed prints, 50 x 70 cm, 0,0,0 in the middle at the back
		_make("poster_%d" % k, [], func():
			_b("steel", Vector3(-0.27, -0.37, 0), Vector3(0.27, 0.37, 0.018), BLACK, "b")
			_on("poster_%d" % k, -0.25, -0.35, 0.25, 0.35, 0.019)
			_b("glass", Vector3(-0.25, -0.35, 0.022), Vector3(0.25, 0.35, 0.0225), Color.WHITE, "lrudb"))
	_make("menu_board", [], func():                                 # 1.8 m of chalkboard menu, 0,0,0 bottom middle on the wall
		_b("oak", Vector3(-0.9, 0, 0), Vector3(0.9, 0.62, 0.035), wood)
		_on("menu", -0.86, 0.04, 0.86, 0.58, 0.0362))
	_make("tv", [], func():                                         # on the wall, 0,0,0 in the middle at the back
		_s("steel", Vector3(-0.56, -0.33, 0.03), Vector3(0.56, 0.33, 0.07), BLACK, 0.008)
		_on("news", -0.54, -0.3, 0.54, 0.31, 0.0712)
		_b("steel", Vector3(-0.15, -0.12, 0), Vector3(0.15, 0.12, 0.03), DARK))
	_make("tv_table", [0.7, 0.45, 0.2], func():                      # the same on a low board
		_s("oak", Vector3(-0.7, 0.08, -0.2), Vector3(0.7, 0.45, 0.2), Color(0.45, 0.36, 0.3), 0.008)
		for x: float in [-0.68, 0.01]:
			_s("oak", Vector3(x, 0.11, 0.2), Vector3(x + 0.67, 0.42, 0.212), Color(0.52, 0.42, 0.35), 0.004)
		for x: float in [-0.62, 0.58]:
			_b("steel", Vector3(x, 0, -0.16), Vector3(x + 0.04, 0.08, 0.16), BLACK)
		_s("steel", Vector3(-0.5, 0.5, -0.04), Vector3(0.5, 1.07, -0.005), BLACK, 0.008)
		_on("news", -0.48, 0.52, 0.48, 1.05, -0.0038, Color(0.75, 0.75, 0.8))
		_s("steel", Vector3(0.1, 0.45, 0.02), Vector3(0.4, 0.5, 0.17), BLACK, 0.006)                  # a game console
		for x: float in [-0.32, 0.32]:
			_b("steel", Vector3(x - 0.02, 0.45, -0.12), Vector3(x + 0.02, 0.51, 0.09), BLACK))
	_make("trash_bin", [0.17, 0.55, 0.17], func():
		_r("steel", Vector3.ZERO, Vector3(0, 0.55, 0), 0.13, 0.17, DARK, 18)
		_r("steel", Vector3(0, 0.55, 0), Vector3(0, 0.555, 0), 0.155, -1, BLACK, 18)
		_r("steel", Vector3(0, 0.52, 0), Vector3(0, 0.56, 0), 0.178, 0.176, GREY, 18))
	_make("phone", [], func():
		_s("steel", Vector3(-0.1, 0, -0.09), Vector3(0.1, 0.05, 0.1), BLACK, 0.012)
		_s("steel", Vector3(-0.095, 0.05, -0.085), Vector3(-0.045, 0.085, 0.095), DARK, 0.014)
		_flat("pad", -0.022, -0.03, 0.082, 0.088, 0.0512)
		_b("screen", Vector3(-0.015, 0.05, -0.075), Vector3(0.075, 0.052, -0.035), Color(0.4, 0.5, 0.45)))
	_make("desk_lamp", [], func():
		_r("steel", Vector3.ZERO, Vector3(0, 0.02, 0), 0.08, 0.075, BLACK, 18)
		_r("steel", Vector3(0, 0.02, 0), Vector3(-0.06, 0.24, -0.04), 0.008, -1, DARK, 6)
		_r("steel", Vector3(-0.06, 0.24, -0.04), Vector3(0.04, 0.42, 0.02), 0.008, -1, DARK, 6)
		_r("steel", Vector3(0.03, 0.44, 0.01), Vector3(0.07, 0.36, 0.05), 0.035, 0.075, BLACK, 16)
		_r("glow_warm", Vector3(0.067, 0.366, 0.047), Vector3(0.07, 0.359, 0.05), 0.062, -1, Color.WHITE, 14))
	_make("table_lamp", [], func():
		_r("steel", Vector3.ZERO, Vector3(0, 0.03, 0), 0.075, 0.06, gold, 18)
		_r("steel", Vector3(0, 0.03, 0), Vector3(0, 0.13, 0), 0.055, 0.075, Color(0.35, 0.45, 0.45), 18)
		_r("steel", Vector3(0, 0.13, 0), Vector3(0, 0.24, 0), 0.075, 0.02, Color(0.35, 0.45, 0.45), 18)
		_r("glow_warm", Vector3(0, 0.26, 0), Vector3(0, 0.45, 0), 0.15, 0.1, Color(0.35, 0.33, 0.3), 20))
	_make("floor_lamp", [0.14, 1.5, 0.14], func():
		_r("steel", Vector3.ZERO, Vector3(0, 0.025, 0), 0.15, 0.14, BLACK, 20)
		_r("steel", Vector3(0, 0.025, 0), Vector3(0, 1.45, 0), 0.011, -1, gold, 8)
		_r("glow_warm", Vector3(0, 1.42, 0), Vector3(0, 1.68, 0), 0.21, 0.14, Color(0.35, 0.33, 0.3), 22))
	# --- on and around shop counters
	_make("card_reader", [], func():
		_s("steel", Vector3(-0.045, 0, -0.06), Vector3(0.045, 0.03, 0.06), BLACK, 0.008)
		var t := Transform3D(Basis(Vector3.RIGHT, 0.45), Vector3(0, 0.03, -0.01))
		kit.soft("steel", t, Vector3(-0.04, 0, -0.085), Vector3(0.04, 0.025, 0.085), DARK, 0.008)
		kit.box("screen", t, Vector3(-0.03, 0.025, -0.07), Vector3(0.03, 0.026, -0.025), Color(0.6, 0.7, 0.65))
		_flat("pad", -0.032, -0.016, 0.032, 0.078, 0.0262, Color.WHITE, Rect2(0, 0, 1, 1), t))
	_make("gum_rack", [], func():                                   # sweets by the till
		var r := RandomNumberGenerator.new()
		r.seed = 15
		_b("steel", Vector3(-0.16, 0, -0.12), Vector3(0.16, 0.34, -0.11), LIGHT)
		for i in 3:
			var z := 0.1 - i * 0.055                                  # the top row still fits in front of the back
			_b("steel", Vector3(-0.16, i * 0.09, -0.11), Vector3(0.16, i * 0.09 + 0.008, z), LIGHT)
			_b("steel", Vector3(-0.16, i * 0.09, z), Vector3(0.16, i * 0.09 + 0.022, z + 0.004), Color(0.6, 0.1, 0.08))
			_on("prices_0", -0.16, i * 0.09, 0.16, i * 0.09 + 0.022, z + 0.0052, Color.WHITE, Rect2(0.03, 0, 0.6, 1))
			for j in 6:
				_pack("sweet_%d" % ((j + i * 5) % 12), Vector3(-0.152 + j * 0.052, i * 0.09 + 0.008, z - 0.05), Vector3(-0.106 + j * 0.052, i * 0.09 + r.randf_range(0.078, 0.086), z - 0.006), Color.WHITE * r.randf_range(0.85, 1.0))
		_on("mascot", -0.16, 0.27, 0.16, 0.37, -0.1085, Color.WHITE, Rect2(0.03, 0.22, 0.94, 0.55)))
	_make("coffee_machine", [], func():
		_s("steel", Vector3(-0.3, 0.03, -0.22), Vector3(0.3, 0.42, 0.06), Color(0.62, 0.62, 0.6), 0.02)
		_s("steel", Vector3(-0.3, 0, -0.22), Vector3(0.3, 0.07, 0.22), DARK, 0.01)
		_s("steel", Vector3(-0.3, 0.3, 0.04), Vector3(0.3, 0.42, 0.16), Color(0.55, 0.06, 0.05), 0.015)
		for x: float in [-0.14, 0.14]:
			_r("steel", Vector3(x, 0.3, 0.1), Vector3(x, 0.24, 0.1), 0.035, -1, LIGHT, 14)
			_r("steel", Vector3(x, 0.255, 0.12), Vector3(x, 0.245, 0.26), 0.013, -1, BLACK, 8)
			_r("steel", Vector3(x, 0.07, 0.1), Vector3(x, 0.14, 0.1), 0.03, 0.04, Color(0.8, 0.78, 0.72), 14)
		for i in 5:
			_r("steel", Vector3(-0.22 + i * 0.1, 0.42, -0.08), Vector3(-0.22 + i * 0.1, 0.49, -0.08), 0.03, 0.04, Color(0.8, 0.78, 0.72), 12)
		_r("steel", Vector3(0.27, 0.32, 0.14), Vector3(0.27, 0.12, 0.18), 0.006, -1, LIGHT, 6)
		_on("tag", -0.06, 0.33, 0.06, 0.395, 0.1615)
		for x: float in [-0.24, 0.19]:
			_on("pad", x - 0.03, 0.325, x + 0.03, 0.4, 0.1615))
	_make("pastry_case", [], func():                                # 90 cm, stands on a counter
		_s("steel", Vector3(-0.45, 0, -0.2), Vector3(0.45, 0.03, 0.2), DARK)
		for x: float in [-0.45, 0.44]:
			_b("steel", Vector3(x, 0.03, -0.2), Vector3(x + 0.01, 0.4, -0.19), LIGHT)
		_b("glass", Vector3(-0.45, 0.03, 0.195), Vector3(0.45, 0.4, 0.2))
		_b("glass", Vector3(-0.44, 0.2, -0.19), Vector3(0.44, 0.206, 0.17))
		_b("steel", Vector3(-0.45, 0.4, -0.2), Vector3(0.45, 0.415, 0.2), LIGHT)
		_b("glow_warm", Vector3(-0.4, 0.39, 0.12), Vector3(0.4, 0.399, 0.15), Color(0.5, 0.5, 0.5))
		var r := RandomNumberGenerator.new()
		r.seed = 19
		for row in 2:
			for i in 14:
				if r.randf() < 0.8:
					var x := -0.39 + (i % 7) * 0.13
					var z := -0.09 + (i / 7) * 0.15
					var y := 0.03 + row * 0.176
					_r("carpet", Vector3(x, y, z), Vector3(x, y + r.randf_range(0.03, 0.055), z), 0.045, 0.032, [Color(0.55, 0.33, 0.13), Color(0.65, 0.45, 0.22), Color(0.25, 0.12, 0.06), Color(0.75, 0.5, 0.45)][r.randi() % 4], 10))
	_make("table_set", [], func():                                  # menu, salt and pepper, napkins, a cup
		_s("steel", Vector3(-0.06, 0, -0.045), Vector3(0.06, 0.09, 0.045), LIGHT, 0.01)
		_b("steel", Vector3(-0.045, 0.09, -0.03), Vector3(0.045, 0.1, 0.03), Color(0.85, 0.84, 0.8))
		for q in [[0.1, Color(0.8, 0.8, 0.78)], [0.145, Color(0.12, 0.11, 0.1)]]:
			_r("glass", Vector3(q[0], 0, 0), Vector3(q[0], 0.065, 0), 0.018, 0.015, Color.WHITE, 10)
			_r("steel", Vector3(q[0], 0.002, 0), Vector3(q[0], 0.045, 0), 0.015, 0.013, q[1], 10)
			_r("steel", Vector3(q[0], 0.065, 0), Vector3(q[0], 0.085, 0), 0.017, 0.012, LIGHT, 10)
		kit.box("card", Transform3D(Basis(Vector3.RIGHT, -0.2), Vector3(0, 0, 0.07)), Vector3(-0.07, 0, 0), Vector3(0.07, 0.2, 0.003), Color(0.42, 0.08, 0.06))
		_on("menu", -0.065, 0.006, 0.065, 0.194, 0.0042, Color.WHITE, Rect2(0.01, 0, 0.32, 1), Transform3D(Basis(Vector3.RIGHT, -0.2), Vector3(0, 0, 0.07)))
		_r("steel", Vector3(-0.2, 0, 0.12), Vector3(-0.2, 0.008, 0.12), 0.06, 0.07, Color(0.82, 0.8, 0.75), 16)
		_r("steel", Vector3(-0.2, 0.008, 0.12), Vector3(-0.2, 0.065, 0.12), 0.028, 0.038, Color(0.82, 0.8, 0.75), 14))
	_make("glasses", [], func():                                    # a tray of clean highball glasses: 7.5 cm wide, 12 high, with a thick bottom
		_s("steel", Vector3(-0.2, 0, -0.15), Vector3(0.2, 0.012, 0.15), DARK, 0.005)
		for i in 12:
			var x := -0.147 + (i % 4) * 0.098
			var z := -0.096 + (i / 4) * 0.096
			_tumbler(x, 0.012, z))
	_make("basket_stack", [0.24, 0.6, 0.17], func():
		for i in 7:
			_s("steel", Vector3(-0.22, 0.02 + i * 0.06, -0.15), Vector3(0.22, 0.06 + i * 0.06, 0.15), Color(0.5, 0.05, 0.04), 0.012)
		for x: float in [-0.205, 0.205]:                            # the top one is open, with its handles down
			_b("steel", Vector3(x - 0.008, 0.44, -0.14), Vector3(x + 0.008, 0.62, 0.14), Color(0.5, 0.05, 0.04))
		for z: float in [-0.14, 0.14]:
			_b("steel", Vector3(-0.2, 0.44, z - 0.008), Vector3(0.2, 0.62, z + 0.008), Color(0.5, 0.05, 0.04)))
	_make("cart", [0.28, 1.0, 0.48], func():                        # a shopping cart, front to +z
		for x: float in [-0.24, 0.24]:
			_r("steel", Vector3(x, 0.14, -0.4), Vector3(x, 0.98, -0.46), 0.012, -1, LIGHT, 7)
			_r("steel", Vector3(x, 0.16, -0.4), Vector3(x * 0.8, 0.16, 0.44), 0.012, -1, LIGHT, 7)
			for z: float in [-0.38, 0.4]:
				_r("steel", Vector3(x * 0.92 - 0.014, 0.065, z), Vector3(x * 0.92 + 0.014, 0.065, z), 0.062, -1, BLACK, 12)
				_r("steel", Vector3(x * 0.92, 0.07, z), Vector3(x * 0.92, 0.16, z), 0.012, -1, GREY, 6)
			for i in 7:                                             # the sides of the basket
				var y := 0.45 + i * 0.075
				_r("steel", Vector3(x, y, -0.42), Vector3(x * 0.86, y + 0.02, 0.47), 0.0035 if i < 6 else 0.007, -1, LIGHT, 5)
			for i in 13:
				var k := i / 12.0
				_r("steel", Vector3(x * (1.0 - 0.14 * k), 0.45, lerpf(-0.42, 0.42, k)), Vector3(x * (1.0 - 0.14 * k), 0.9, lerpf(-0.42, 0.47, k)), 0.0028, -1, LIGHT, 4)
		for i in 9:
			var x := lerpf(-0.21, 0.21, i / 8.0)
			_r("steel", Vector3(x * 1.1, 0.45, -0.42), Vector3(x, 0.45, 0.43), 0.003, -1, LIGHT, 4)
			_r("steel", Vector3(x, 0.45, 0.43), Vector3(x, 0.92, 0.47), 0.003, -1, LIGHT, 4)
		_r("steel", Vector3(-0.25, 0.98, -0.46), Vector3(0.25, 0.98, -0.46), 0.017, -1, Color(0.5, 0.05, 0.04), 10))
	_make("produce_stand", [0.75, 0.95, 0.5], func():               # crates of fruit, tilted to the front
		_b("planks", Vector3(-0.72, 0, -0.45), Vector3(0.72, 0.5, 0.35), Color(0.8, 0.68, 0.52))
		var r := RandomNumberGenerator.new()
		r.seed = 87
		var t := Transform3D(Basis(Vector3.RIGHT, 0.34), Vector3(0, 0.72, 0))
		var n := 0
		for x: float in [-0.48, 0.0, 0.48]:
			for z: float in [-0.25, 0.25]:
				var c: Color = [Color(0.55, 0.06, 0.04), Color(0.75, 0.32, 0.04), Color(0.28, 0.42, 0.08), Color(0.72, 0.58, 0.08), Color(0.42, 0.10, 0.08), Color(0.62, 0.52, 0.30)][n]
				if z > 0:
					_on("fruit_%d" % n, x - 0.065, 0.02, x + 0.065, 0.1, 0.4915, Color.WHITE, Rect2(0, 0, 1, 1), t)
				else:                                               # a card on a stick between the fruit
					_on("fruit_%d" % n, x - 0.065, 0.17, x + 0.065, 0.25, z + 0.2, Color.WHITE, Rect2(0, 0, 1, 1), t)
					kit.box("steel", t, Vector3(x - 0.004, 0.02, z + 0.195), Vector3(x + 0.004, 0.18, z + 0.199), DARK)
				n += 1
				for e in [[Vector3(-0.23, 0, -0.24), Vector3(0.23, 0.02, 0.24)], [Vector3(-0.23, 0, -0.24), Vector3(-0.215, 0.13, 0.24)], [Vector3(0.215, 0, -0.24), Vector3(0.23, 0.13, 0.24)],
						[Vector3(-0.23, 0, -0.24), Vector3(0.23, 0.13, -0.225)], [Vector3(-0.23, 0, 0.225), Vector3(0.23, 0.13, 0.24)]]:
					kit.box("planks", t, Vector3(x, 0, z) + e[0], Vector3(x, 0, z) + e[1], Color(1.0, 0.86, 0.66))
				for i in 20:
					if r.randf() < 0.92:
						var q := Vector3(x - 0.16 + (i % 5) * 0.08, 0.08 + r.randf() * 0.02, z - 0.16 + (i / 5) * 0.105)
						var d := c * r.randf_range(0.8, 1.15)
						T = t
						_wrap("skin", q + Vector3(0, 0.008, 0), 0.028, 0.032, 0.042, 0, d * 1.2, 7)
						_wrap("skin", q + Vector3(0, 0.036, 0), 0.026, 0.042, 0.03, 0, d * 1.35, 7)
						_wrap("skin", q + Vector3(0, 0.062, 0), 0.011, 0.03, 0.004, 0, d * 1.45, 7)
						T = Transform3D())
	_make("aisle_sign", [], func():                                 # hangs from 0
		for x: float in [-0.5, 0.5]:
			_r("steel", Vector3(x, 0, 0), Vector3(x, -0.75, 0), 0.004, -1, GREY, 4)
		_b("steel", Vector3(-0.65, -1.2, -0.015), Vector3(0.65, -0.75, 0.015), Color(0.10, 0.28, 0.18))
		for side in 2:
			_on("aisle", -0.65, -1.2, 0.65, -0.75, 0.0165, Color.WHITE, Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.UP, PI * side), Vector3.ZERO)))
	# --- offices, kitchens, back rooms
	_make("teller_desk", [0.75, 0.75, 0.3], func():                  # 1.5 m of desk behind a bank counter
		_s("oak", Vector3(-0.75, 0.71, -0.32), Vector3(0.75, 0.745, 0.34), Color(0.6, 0.5, 0.44), 0.006)
		_s("steel", Vector3(-0.72, 0.03, -0.24), Vector3(-0.3, 0.7, 0.32), GREY)
		for i in 3:
			_b("steel", Vector3(-0.70, 0.06 + i * 0.215, -0.252), Vector3(-0.32, 0.25 + i * 0.215, -0.24), GREY * 1.15, "f")
			_on("m_drawer", 0.32, 0.06 + i * 0.215, 0.70, 0.25 + i * 0.215, 0.2532, Color(0.62, 0.63, 0.63), Rect2(0, 0, 1, 1), Transform3D(Basis(Vector3.UP, PI), Vector3.ZERO))
			_b("steel", Vector3(-0.57, 0.18 + i * 0.215, -0.268), Vector3(-0.45, 0.195 + i * 0.215, -0.252), DARK, "f")
		_b("steel", Vector3(0.7, 0, -0.28), Vector3(0.74, 0.71, 0.3), DARK))
	_make("microwave", [], func():
		_s("steel", Vector3(-0.24, 0.01, -0.18), Vector3(0.24, 0.28, 0.17), DARK, 0.012)
		_b("steel", Vector3(-0.22, 0.035, 0.17), Vector3(0.11, 0.255, 0.176), BLACK, "b")
		_on("microwave", 0.13, 0.03, 0.225, 0.26, 0.1715)
		_r("steel", Vector3(0.105, 0.05, 0.2), Vector3(0.105, 0.24, 0.2), 0.008, -1, LIGHT, 6))
	_make("coffee_pot", [], func():
		_s("steel", Vector3(-0.1, 0, -0.13), Vector3(0.1, 0.035, 0.12), BLACK, 0.01)
		_s("steel", Vector3(-0.1, 0.03, -0.13), Vector3(0.1, 0.34, -0.03), BLACK, 0.012)
		_s("steel", Vector3(-0.1, 0.24, -0.05), Vector3(0.1, 0.34, 0.11), BLACK, 0.012)
		_on("tag", -0.045, 0.27, 0.045, 0.32, 0.1115)
		_r("glass", Vector3(0, 0.036, 0.04), Vector3(0, 0.19, 0.04), 0.07, 0.05, Color.WHITE, 16)
		_r("steel", Vector3(0, 0.038, 0.04), Vector3(0, 0.11, 0.04), 0.066, 0.06, Color(0.06, 0.03, 0.02), 16)
		for i in 3:
			_r("steel", Vector3(0.17 + (i % 2) * 0.09, 0, -0.05 + i * 0.06), Vector3(0.17 + (i % 2) * 0.09, 0.09, -0.05 + i * 0.06), 0.034, 0.038, [Color(0.75, 0.72, 0.65), Color(0.15, 0.25, 0.35), Color(0.5, 0.12, 0.08)][i], 14))
	_make("water_cooler", [0.17, 1.35, 0.17], func():
		_s("steel", Vector3(-0.16, 0, -0.16), Vector3(0.16, 0.98, 0.15), LIGHT, 0.02)
		_b("steel", Vector3(-0.11, 0.62, 0.15), Vector3(0.11, 0.86, 0.155), DARK, "b")
		for q in [[-0.05, Color(0.1, 0.2, 0.55)], [0.05, Color(0.55, 0.08, 0.06)]]:
			_s("steel", Vector3(q[0] - 0.02, 0.8, 0.15), Vector3(q[0] + 0.02, 0.83, 0.2), q[1], 0.005)
		_r("glass", Vector3(0, 0.98, 0), Vector3(0, 1.06, 0), 0.06, 0.13, Color.WHITE, 18)
		_r("glass", Vector3(0, 1.06, 0), Vector3(0, 1.36, 0), 0.135, 0.13, Color.WHITE, 18)
		_r("steel", Vector3(0, 1.0, 0), Vector3(0, 1.22, 0), 0.115, -1, Color(0.35, 0.5, 0.6), 18)
		_wrap("drink_4", Vector3(0, 1.12, 0), 0.13, 0.137, -1, 0, Color.WHITE, 18)
		_on("hazard", 0.03, 0.3, 0.12, 0.36, 0.1515))
	_make("copier", [0.32, 1.05, 0.32], func():
		var shell := Color(0.66, 0.66, 0.63)
		_s("steel", Vector3(-0.31, 0.04, -0.31), Vector3(0.31, 0.64, 0.29), shell, 0.015, true)
		# the slot the copies come out in, open to the front and the left. No two parts may lie in the same plane: that flickers
		_s("steel", Vector3(-0.31, 0.64, -0.31), Vector3(0.31, 0.843, -0.12), shell, 0.005, true)
		_s("steel", Vector3(0.2, 0.64, -0.12), Vector3(0.31, 0.843, 0.29), shell, 0.005, true)
		_b("steel", Vector3(-0.3, 0.63, -0.13), Vector3(0.21, 0.835, -0.112), BLACK, "b")
		_b("steel", Vector3(0.192, 0.63, -0.12), Vector3(0.21, 0.835, 0.275), BLACK, "r")
		_s("steel", Vector3(-0.295, 0.63, -0.12), Vector3(0.2, 0.652, 0.27), DARK, 0.006, true)
		_r("steel", Vector3(0.188, 0.79, -0.05), Vector3(0.188, 0.79, 0.2), 0.009, -1, GREY, 8)     # the roller that pushes them out
		_b("steel", Vector3(-0.145, 0.645, -0.09), Vector3(0.065, 0.66, 0.207), Color(0.82, 0.82, 0.79), "d")
		var copy := Transform3D(Basis(Vector3.UP, 0.06), Vector3(-0.045, 0, 0.065))
		kit.box("steel", copy, Vector3(-0.105, 0.655, -0.1485), Vector3(0.105, 0.664, 0.1485), Color(0.88, 0.88, 0.86), "d")
		_flat("paper_4", -0.105, -0.1485, 0.105, 0.1485, 0.6655, Color.WHITE, Rect2(0, 0, 1, 1), copy)
		for i in 3:
			_s("steel", Vector3(-0.29, 0.07 + i * 0.16, 0.285), Vector3(0.29, 0.22 + i * 0.16, 0.302), Color(0.58, 0.58, 0.56), 0.005)
			_on("m_drawer", -0.286, 0.074 + i * 0.16, 0.286, 0.216 + i * 0.16, 0.3032, Color(0.8, 0.8, 0.77))
			_b("steel", Vector3(-0.09, 0.09 + i * 0.16, 0.302), Vector3(0.09, 0.11 + i * 0.16, 0.306), BLACK, "b")
		_s("steel", Vector3(-0.31, 0.84, -0.31), Vector3(0.31, 0.98, 0.24), Color(0.3, 0.31, 0.32), 0.015, true)
		kit.soft("steel", Transform3D(Basis(Vector3.RIGHT, 0.5), Vector3(0, 0.86, 0.27)), Vector3(-0.15, 0, -0.06), Vector3(0.28, 0.02, 0.1), DARK, 0.006, true)
		var top := Transform3D(Basis(Vector3.RIGHT, 0.5), Vector3(0, 0.86, 0.27))
		_flat("copy", -0.13, -0.045, 0.06, 0.085, 0.0212, Color.WHITE, Rect2(0, 0, 1, 1), top)
		_flat("pad", 0.08, -0.045, 0.18, 0.085, 0.0212, Color.WHITE, Rect2(0, 0, 1, 1), top))
	_make("extinguisher", [], func():                               # 0,0,0 on the wall
		_b("steel", Vector3(-0.04, 0.2, 0), Vector3(0.04, 0.26, 0.04), DARK)
		_r("steel", Vector3(0, -0.12, 0.095), Vector3(0, 0.3, 0.095), 0.075, -1, Color(0.55, 0.03, 0.02), 18)
		_r("steel", Vector3(0, 0.3, 0.095), Vector3(0, 0.37, 0.095), 0.075, 0.025, Color(0.55, 0.03, 0.02), 18)
		_s("steel", Vector3(-0.02, 0.37, 0.05), Vector3(0.02, 0.41, 0.17), BLACK, 0.006)
		_r("steel", Vector3(0.02, 0.37, 0.1), Vector3(0.09, 0.05, 0.12), 0.011, -1, BLACK, 7)
		for k in 6:                                                 # the label bends around it
			var u := func(i: int) -> Vector3: return Vector3(sin((i / 6.0 - 0.5) * 2.0) * 0.0765, 0, 0.095 + cos((i / 6.0 - 0.5) * 2.0) * 0.0765)
			kit.printed("extinguisher", u.call(k), u.call(k + 1), u.call(k + 1) + Vector3(0, 0.17, 0), u.call(k) + Vector3(0, 0.17, 0), Color.WHITE, Rect2(k / 6.0, 0, 1 / 6.0, 1)))
	_make("ladder", [], func():                                     # leans back against the wall behind it
		var t := Transform3D(Basis(Vector3.RIGHT, -0.24), Vector3(0, 0, 0.55))
		for x: float in [-0.21, 0.21]:
			kit.box("steel", t, Vector3(x - 0.013, 0, -0.03), Vector3(x + 0.013, 2.3, 0.03), Color(0.66, 0.66, 0.62))
		for i in 8:
			kit.box("steel", t, Vector3(-0.2, 0.25 + i * 0.27, -0.03), Vector3(0.2, 0.275 + i * 0.27, 0.03), Color(0.6, 0.6, 0.57)))
	_make("mop_bucket", [0.2, 0.4, 0.17], func():
		_s("steel", Vector3(-0.2, 0.06, -0.15), Vector3(0.2, 0.38, 0.15), Color(0.62, 0.48, 0.04), 0.03)
		_b("steel", Vector3(-0.17, 0.37, -0.12), Vector3(0.17, 0.385, 0.12), Color(0.10, 0.10, 0.09))
		for x: float in [-0.15, 0.15]:
			for z: float in [-0.11, 0.11]:
				_r("steel", Vector3(x - 0.01, 0.03, z), Vector3(x + 0.01, 0.03, z), 0.03, -1, BLACK, 8)
		_r("oldwood", Vector3(0.05, 0.3, 0), Vector3(-0.12, 1.45, -0.1), 0.012, -1, Color(0.8, 0.66, 0.45), 7)
		_r("carpet", Vector3(0.06, 0.24, 0), Vector3(0.04, 0.42, 0), 0.08, 0.03, Color(0.6, 0.58, 0.52), 12))
	_make("paint_cans", [0.4, 0.55, 0.22], func():
		var r := RandomNumberGenerator.new()
		r.seed = 23
		for q in [[-0.26, 0, -0.08], [0, 0, -0.08], [0.26, 0, -0.08], [-0.13, 0, 0.12], [0.13, 0, 0.12], [-0.13, 0.2, -0.05], [0.13, 0.2, -0.05], [0, 0.4, -0.05]]:
			var a := Vector3(q[0], q[1], q[2])
			_r("steel", a, a + Vector3(0, 0.19, 0), 0.09, -1, Color(0.72, 0.72, 0.7), 18)
			_wrap("paint_%d" % (r.randi() % 4), a + Vector3(0, 0.022, 0), 0.145, 0.0912, -1, PI / 2 + r.randf_range(-0.4, 0.4), Color.WHITE, 18)
			_r("steel", a + Vector3(0, 0.19, 0), a + Vector3(0, 0.197, 0), 0.082, -1, GREY, 18))
	_make("hand_truck", [], func():
		var c := Color(0.5, 0.06, 0.04)
		_b("steel", Vector3(-0.22, 0.01, 0), Vector3(0.22, 0.02, 0.3), GREY)
		for x: float in [-0.16, 0.16]:
			_r("steel", Vector3(x, 0.02, 0), Vector3(x, 1.2, -0.12), 0.015, -1, c, 8)
			_r("steel", Vector3(x * 1.35 - 0.03, 0.12, -0.1), Vector3(x * 1.35 + 0.03, 0.12, -0.1), 0.12, -1, BLACK, 16)
		for i in 5:
			_r("steel", Vector3(-0.16, 0.15 + i * 0.26, -0.013 - i * 0.026), Vector3(0.16, 0.15 + i * 0.26, -0.013 - i * 0.026), 0.011, -1, c, 7))
	# --- one for each kind of place
	_make("key_board", [], func():                                  # room keys behind a hotel desk
		_b("oak", Vector3(-0.6, -0.4, 0), Vector3(0.6, 0.4, 0.03), Color(0.5, 0.36, 0.28))
		for i in 40:
			var x := -0.52 + (i % 8) * 0.148
			var y := 0.3 - (i / 8) * 0.155
			_r("steel", Vector3(x, y, 0.03), Vector3(x, y, 0.05), 0.005, -1, gold, 6)
			if i * 7 % 5 != 0:
				_b("steel", Vector3(x - 0.013, y - 0.085, 0.034), Vector3(x + 0.013, y - 0.035, 0.042), Color(0.42, 0.06, 0.05), "bf")
				_on("keytag_%d" % (i % 4), x - 0.013, y - 0.085, x + 0.013, y - 0.035, 0.042)
				_b("steel", Vector3(x - 0.004, y - 0.035, 0.036), Vector3(x + 0.004, y, 0.04), gold))
	_make("luggage_cart", [0.5, 1.75, 0.32], func():
		_s("carpet", Vector3(-0.5, 0.2, -0.31), Vector3(0.5, 0.25, 0.31), Color(0.35, 0.05, 0.05), 0.012)
		_b("steel", Vector3(-0.51, 0.185, -0.32), Vector3(0.51, 0.215, 0.32), gold)
		for x: float in [-0.46, 0.46]:
			for z: float in [-0.27, 0.27]:
				_r("steel", Vector3(x, 0.22, z), Vector3(x, 1.45, z), 0.016, -1, gold, 10)
				_r("steel", Vector3(x, 1.45, z), Vector3(x * 0.7, 1.72, z * 0.6), 0.016, -1, gold, 10)
				_r("steel", Vector3(x - 0.015, 0.09, z), Vector3(x + 0.015, 0.09, z), 0.09, -1, BLACK, 14)
		for z: float in [-0.162, 0.162]:
			_r("steel", Vector3(-0.322, 1.72, z), Vector3(0.322, 1.72, z), 0.016, -1, gold, 10)
		for q in [[Vector3(-0.4, 0.25, -0.2), Vector3(0.02, 0.8, 0.05), Color(0.10, 0.13, 0.2)], [Vector3(0.05, 0.25, -0.18), Vector3(0.4, 0.62, 0.12), Color(0.28, 0.15, 0.08)], [Vector3(0.07, 0.62, -0.15), Vector3(0.36, 0.84, 0.1), Color(0.10, 0.10, 0.10)]]:
			_s("carpet", q[0], q[1], q[2], 0.035)
			var m: Vector3 = (q[0] + q[1]) / 2
			_s("steel", Vector3(m.x - 0.07, q[1].y, m.z - 0.012), Vector3(m.x + 0.07, q[1].y + 0.03, m.z + 0.012), BLACK, 0.008))
	_make("dartboard", [], func():
		_r("carpet", Vector3.ZERO, Vector3(0, 0, 0.03), 0.34, -1, BLACK, 30)
		_r("carpet", Vector3(0, 0, 0.03), Vector3(0, 0, 0.05), 0.226, -1, Color(0.04, 0.04, 0.04), 40)
		for i in 20:
			var a0 := TAU * (i - 0.5) / 20
			var a1 := TAU * (i + 0.5) / 20
			for q in [[0.015, 0.17, 0], [0.095, 0.105, 1], [0.16, 0.17, 1]]:
				var c: Color = [[Color(0.72, 0.64, 0.46), Color(0.05, 0.05, 0.05)], [Color(0.08, 0.30, 0.12), Color(0.5, 0.05, 0.04)]][q[2]][i % 2]
				var z: float = 0.0505 + q[2] * 0.0005
				kit.quad("carpet", Vector3(cos(a0) * q[0], sin(a0) * q[0], z), Vector3(cos(a0) * q[1], sin(a0) * q[1], z), Vector3(cos(a1) * q[1], sin(a1) * q[1], z), Vector3(cos(a1) * q[0], sin(a1) * q[0], z), c.srgb_to_linear())
		_r("carpet", Vector3(0, 0, 0.05), Vector3(0, 0, 0.052), 0.015, -1, Color(0.5, 0.05, 0.04), 12)
		for q in [Vector3(0.04, 0.09, 0.05), Vector3(-0.05, 0.05, 0.05), Vector3(0.02, -0.1, 0.05)]:
			_r("steel", q, q + Vector3(0, 0.01, 0.07), 0.004, -1, gold, 6)
			_b("steel", q + Vector3(-0.012, 0.0, 0.07), q + Vector3(0.012, 0.025, 0.1), Color(0.5, 0.06, 0.05)))
	_make("guitar", [], func():                                     # hangs on the wall, 0,0,0 at its head
		var c := Color(0.55, 0.28, 0.09)
		_s("oak", Vector3(-0.035, -0.16, 0.03), Vector3(0.035, 0, 0.05), Color(0.2, 0.13, 0.09), 0.006)
		_b("oak", Vector3(-0.024, -0.5, 0.045), Vector3(0.024, -0.16, 0.065), Color(0.2, 0.13, 0.09))
		_r("oak", Vector3(0, -0.62, 0.02), Vector3(0, -0.62, 0.11), 0.145, -1, c, 26)
		_r("oak", Vector3(0, -0.72, 0.02), Vector3(0, -0.72, 0.11), 0.125, -1, c, 26)
		_r("oak", Vector3(0, -0.86, 0.02), Vector3(0, -0.86, 0.11), 0.195, -1, c, 30)
		_r("steel", Vector3(0, -0.7, 0.11), Vector3(0, -0.7, 0.111), 0.05, -1, BLACK, 20)
		_b("oak", Vector3(-0.075, -0.92, 0.11), Vector3(0.075, -0.895, 0.12), Color(0.15, 0.09, 0.06))
		for i in 6:
			_r("steel", Vector3(-0.015 + i * 0.006, -0.05, 0.068), Vector3(-0.025 + i * 0.01, -0.9, 0.121), 0.0008, -1, LIGHT, 3)
			_r("steel", Vector3(-0.05 if i < 3 else 0.05, -0.04 - (i % 3) * 0.04, 0.04), Vector3(-0.03 if i < 3 else 0.03, -0.04 - (i % 3) * 0.04, 0.04), 0.007, -1, LIGHT, 6))
	_make("barber_pole", [], func():                                # 0,0,0 on the wall
		_r("steel", Vector3(0, -0.3, 0.1), Vector3(0, 0.3, 0.1), 0.055, -1, Color(0.82, 0.82, 0.8), 18)
		for k in 3:                                                 # the stripes wind around it
			for i in 24:
				var f := func(j: float, up: float) -> Vector3:
					var a := j * 0.36 + k * TAU / 3
					return Vector3(cos(a) * 0.0565, -0.3 + (j + up) * 0.0235, 0.1 + sin(a) * 0.0565)
				var a: Vector3 = f.call(float(i), 0.0)
				var e: Vector3 = f.call(float(i + 1), 0.0)
				var h := Vector3(0, 0.05 if k else 0.08, 0)
				if e.y + h.y > 0.3:
					break
				kit.quad("steel", e, a, a + h, e + h, [Color(0.5, 0.03, 0.03), Color(0.05, 0.10, 0.35), Color(0.5, 0.03, 0.03)][k].srgb_to_linear())
		for y: float in [-0.3, 0.3]:
			_r("steel", Vector3(0, y - 0.02, 0.1), Vector3(0, y + 0.02, 0.1), 0.07, -1, LIGHT, 18)
			_r("steel", Vector3(0, y * 1.067, 0.1), Vector3(0, y * 1.35, 0.1), 0.06, 0.015, LIGHT, 16)
			_b("steel", Vector3(-0.02, y - 0.015, 0), Vector3(0.02, y + 0.015, 0.06), LIGHT))
	_make("laundry_basket", [0.28, 0.4, 0.2], func():
		_b("steel", Vector3(-0.26, 0, -0.18), Vector3(0.26, 0.03, 0.18), Color(0.7, 0.72, 0.74))
		for i in 13:
			for z: float in [-0.19, 0.19]:
				_b("steel", Vector3(-0.27 + i * 0.0435, 0.02, z - 0.006), Vector3(-0.25 + i * 0.0435, 0.36, z + 0.006), Color(0.7, 0.72, 0.74))
		for x: float in [-0.275, 0.275]:
			_b("steel", Vector3(x - 0.006, 0.02, -0.19), Vector3(x + 0.006, 0.36, 0.19), Color(0.7, 0.72, 0.74))
		for z: float in [-0.19, 0.19]:
			_s("steel", Vector3(-0.29, 0.35, z - 0.014), Vector3(0.29, 0.38, z + 0.014), Color(0.74, 0.76, 0.78), 0.008)
		var r := RandomNumberGenerator.new()
		r.seed = 61
		for i in 9:
			var q := Vector3(r.randf_range(-0.14, 0.14), 0.2 + i * 0.022, r.randf_range(-0.07, 0.07))
			kit.soft("carpet", Transform3D(Basis(Vector3.UP, r.randf() * 3) * Basis(Vector3.RIGHT, r.randf_range(-0.3, 0.3)), q), Vector3(-0.13, 0, -0.09), Vector3(0.13, 0.07, 0.09), Color.from_hsv(r.randf(), r.randf_range(0.0, 0.5), r.randf_range(0.25, 0.75)), 0.03))
	_make("low_bench", [0.42, 0.45, 0.22], func():                   # under bags and boxes, so they don't lie on the floor
		_s("oak", Vector3(-0.42, 0.41, -0.22), Vector3(0.42, 0.45, 0.22), Color(0.55, 0.45, 0.36), 0.008)
		_b("steel", Vector3(-0.36, 0.14, -0.17), Vector3(0.36, 0.155, 0.17), DARK)
		for x: float in [-0.39, 0.36]:
			for z: float in [-0.2, 0.17]:
				_b("steel", Vector3(x, 0, z), Vector3(x + 0.03, 0.41, z + 0.03), BLACK))
	_make("safe_table", [0.39, 0.5, 0.31], func():                   # welded steel, because a safe weighs as much as two people
		_s("steel", Vector3(-0.39, 0.455, -0.31), Vector3(0.39, 0.5, 0.31), Color(0.36, 0.37, 0.38), 0.008)
		for x: float in [-0.37, 0.31]:
			for z: float in [-0.29, 0.23]:
				_b("steel", Vector3(x, 0.012, z), Vector3(x + 0.06, 0.455, z + 0.06), Color(0.13, 0.135, 0.14))
				_b("steel", Vector3(x - 0.012, 0, z - 0.012), Vector3(x + 0.072, 0.012, z + 0.072), Color(0.2, 0.2, 0.2))
		for z: float in [-0.28, 0.25]:
			_b("steel", Vector3(-0.31, 0.39, z), Vector3(0.31, 0.455, z + 0.03), Color(0.13, 0.135, 0.14))
		_b("steel", Vector3(-0.35, 0.12, -0.27), Vector3(0.35, 0.14, 0.27), Color(0.3, 0.31, 0.32)))
	_make("plant_stand", [0.2, 0.42, 0.2], func():
		_r("oak", Vector3(0, 0.39, 0), Vector3(0, 0.42, 0), 0.21, -1, Color(0.5, 0.4, 0.32), 24)
		for i in 4:
			var a := TAU * (i + 0.5) / 4
			_r("oak", Vector3(cos(a) * 0.19, 0, sin(a) * 0.19), Vector3(cos(a) * 0.15, 0.39, sin(a) * 0.15), 0.014, 0.018, Color(0.5, 0.4, 0.32), 8))
	_make("bedside", [0.22, 0.8, 0.2], func():                       # next to a hospital bed
		_s("steel", Vector3(-0.22, 0.08, -0.2), Vector3(0.22, 0.78, 0.18), Color(0.74, 0.76, 0.76), 0.012)
		_s("veneer", Vector3(-0.23, 0.78, -0.21), Vector3(0.23, 0.8, 0.21), Color(0.8, 0.72, 0.6), 0.006)
		for q in [[0.55, 0.75], [0.1, 0.53]]:
			_s("steel", Vector3(-0.21, q[0], 0.18), Vector3(0.21, q[1], 0.192), Color(0.55, 0.66, 0.68), 0.004)
			_on("m_panel", -0.207, q[0] + 0.003, 0.207, q[1] - 0.003, 0.1932, Color(0.7, 0.82, 0.84), Rect2(0, 0, 1, 1) if q[0] < 0.3 else Rect2(0, 0, 1, 0.45))
			_b("steel", Vector3(-0.06, q[1] - 0.05, 0.192), Vector3(0.06, q[1] - 0.035, 0.21), LIGHT)
		for x: float in [-0.17, 0.17]:
			for z: float in [-0.15, 0.13]:
				_r("steel", Vector3(x, 0.035, z), Vector3(x, 0.08, z), 0.03, -1, BLACK, 8)
		_r("glass", Vector3(0.1, 0.8, -0.05), Vector3(0.1, 0.9, -0.05), 0.03, 0.035, Color.WHITE, 12)
		_wrap("rx_0", Vector3(-0.1, 0.8, 0.0), 0.07, 0.022, -1, 0.3, Color.WHITE, 12)
		_r("steel", Vector3(-0.1, 0.87, 0.0), Vector3(-0.1, 0.89, 0.0), 0.024, -1, Color(0.85, 0.85, 0.83), 12))
	_make("tall_mirror", [], func():                                # leans against the wall
		var t := Transform3D(Basis(Vector3.RIGHT, -0.1), Vector3(0, 0.01, 0.2))
		kit.soft("oak", t, Vector3(-0.32, 0, -0.02), Vector3(0.32, 1.75, 0.02), Color(0.5, 0.38, 0.28), 0.008)
		kit.box("mirror", t, Vector3(-0.27, 0.05, 0.02), Vector3(0.27, 1.7, 0.021), Color.WHITE, "b"))
	_make("toiletries", [], func():                                 # bottles, brushes and a towel
		var r := RandomNumberGenerator.new()
		r.seed = 35
		for i in 9:
			var a := Vector3(-0.24 + i * 0.045, 0, r.randf_range(-0.05, 0.05))
			var h := r.randf_range(0.06, 0.19)
			_wrap("wash_%d" % (i % 5), a, h, 0.02, -1, r.randf_range(-0.5, 0.5), Color.WHITE, 12)
			kit.rod("steel", T, a + Vector3(0, h, 0), a + Vector3(0, h + 0.008, 0), 0.02, 0.009, LIGHT, 10, false)
			_r("steel", a + Vector3(0, h, 0), a + Vector3(0, h + 0.03, 0), 0.009, -1, [BLACK, LIGHT][i % 2], 8)
		_s("carpet", Vector3(0.2, 0, -0.09), Vector3(0.36, 0.07, 0.09), Color(0.7, 0.68, 0.62), 0.025))


## A drinking glass: the outside, the inside, and the thick bottom between them.
func _tumbler(x: float, y: float, z: float) -> void:
	var a := Vector3(x, y, z)
	kit.rod("glass", T, a, a + Vector3(0, 0.12, 0), 0.030, 0.0375, Color.WHITE, 14, false)
	kit.rod("glass", T, a + Vector3(0, 0.014, 0), a + Vector3(0, 0.12, 0), 0.0275, 0.0355, Color.WHITE, 14, false)
	kit.rod("glass", T, a + Vector3(0, 0.12, 0), a + Vector3(0, 0.1208, 0), 0.0375, 0.0355, Color.WHITE, 14, false)
	kit.rod("glass", T, a, a + Vector3(0, 0.014, 0), 0.029, 0.0275, Color.WHITE, 14)
