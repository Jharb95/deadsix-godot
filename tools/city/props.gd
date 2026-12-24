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
	_club()
	_work()


func _b(m: String, a: Vector3, b: Vector3, c := Color.WHITE, skip := "") -> void:
	kit.box(m, T, a, b, c, skip)


func _s(m: String, a: Vector3, b: Vector3, c := Color.WHITE, r := 0.012) -> void:
	kit.soft(m, T, a, b, c, r)


func _r(m: String, a: Vector3, b: Vector3, r0: float, r1 := -1.0, c := Color.WHITE, n := 10) -> void:
	kit.rod(m, T, a, b, r0, r1, c, n)


func _make(name: String, size: Array, how: Callable) -> void:
	kit.model(name, how)
	if not size.is_empty():
		SIZE[name] = Vector3(size[0], size[1], size[2])


func _files() -> void:
	for q in [["street_lamp", P + "StreetLights.gltf", false], ["traffic_light", P + "TrafficLight_2.gltf", false], ["hydrant", P + "FireHydrant.gltf", false],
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
	for n in ["car_sedan", "car_hatch", "car_suv", "car_van"]:
		kit.file_model(n, "res://assets/city/props/%s.gltf" % n)
		var b: AABB = kit.bounds(n)
		var w := b.size.x / 2 - 0.12
		var l := b.size.z / 2
		var belt: float = {"car_sedan": 1.0, "car_hatch": 1.03, "car_suv": 1.18, "car_van": 1.2}[n]
		var cab: Vector2 = {"car_sedan": Vector2(-1.45, 0.75), "car_hatch": Vector2(-1.9, 0.75), "car_suv": Vector2(-2.2, 0.8), "car_van": Vector2(-2.55, 1.45)}[n]
		kit.car_shapes[n] = [[Vector3(-w, 0.1, -l), Vector3(w, belt - 0.12, l)], [Vector3(-w + 0.18, belt - 0.12, cab.x), Vector3(w - 0.18, b.size.y - 0.03, cab.y)]]
	for n in ["chair_arm_modern", "chair_lounge_midcentury", "sofa_two_seat", "sofa_three_seat", "table_cafe_round", "table_coffee_rect", "cabinet_wood_modern", "shelf_display_oak",
			"shelf_steel_frame", "outdoor_table_set", "couch", "tires", "hydrant", "barrier_a", "barrier_b", "barrier_plastic", "container_red", "container_green", "barrel", "planter", "planter_box_long"]:
		var b: AABB = kit.bounds(n)
		SIZE[n] = Vector3(b.size.x / 2, b.size.y * (0.75 if n.begins_with("chair") or n.begins_with("sofa") else 1.0), b.size.z / 2)


# ---------------------------------------------------------------- roofs
func _roofs() -> void:
	_make("ac_small", [], func():
		_s("steel", Vector3(-0.55, 0.15, -0.4), Vector3(0.55, 1.05, 0.4), CREAM)
		for i in 9:
			_b("steel", Vector3(-0.5, 0.25 + i * 0.08, 0.4), Vector3(0.5, 0.28 + i * 0.08, 0.415), DARK, "b")
		_r("steel", Vector3(0, 1.05, 0), Vector3(0, 1.12, 0), 0.34, -1, DARK, 16)
		_b("concrete", Vector3(-0.6, 0, -0.45), Vector3(0.6, 0.15, 0.45)))
	_make("ac_big", [], func():
		_s("steel", Vector3(-1.5, 0.25, -0.95), Vector3(1.5, 1.7, 0.95), Color(0.66, 0.67, 0.66))
		for x: float in [-0.75, 0.75]:
			_r("steel", Vector3(x, 1.7, 0), Vector3(x, 1.92, 0), 0.55, -1, GREY, 18)
			_r("steel", Vector3(x, 1.921, 0), Vector3(x, 1.925, 0), 0.47, -1, BLACK, 18)
		for i in 14:
			_b("steel", Vector3(-1.4, 0.4 + i * 0.09, 0.95), Vector3(1.4, 0.43 + i * 0.09, 0.97), DARK, "b")
		for x: float in [-1.3, 1.15]:
			_b("steel", Vector3(x, 0, -0.9), Vector3(x + 0.15, 0.25, 0.9), DARK)
		_b("steel", Vector3(1.5, 0.6, -0.35), Vector3(3.2, 1.2, 0.35), GREY)
		_b("steel", Vector3(2.6, 0.0, -0.35), Vector3(3.2, 0.6, 0.35), GREY))
	_make("roof_vent", [], func():
		_r("steel", Vector3.ZERO, Vector3(0, 0.75, 0), 0.13, -1, GREY, 10)
		_r("steel", Vector3(0, 0.72, 0), Vector3(0, 0.95, 0), 0.24, 0.06, GREY, 12))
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


# ---------------------------------------------------------------- streets
func _street() -> void:
	for k in 3:
		_make("tree_%d" % k, [], func(): _tree(k))
		SIZE["tree_%d" % k] = Vector3(0.17, 3.0, 0.17)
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
		_b("steel", Vector3(-0.21, 2.12, 0.035), Vector3(0.21, 2.2, 0.0355), Color(0.6, 0.07, 0.06), "b")
		kit.words("steel", Transform3D(Basis(), Vector3(0, 2.52, 0.036)), "NO", 0.13, 0.002, Color(0.6, 0.07, 0.06))
		kit.words("steel", Transform3D(Basis(), Vector3(0, 2.36, 0.036)), "PARKING", 0.09, 0.002, Color(0.6, 0.07, 0.06), "Oswald-Bold", 0.38))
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
		for x: float in [-0.62, -0.2, 0.2, 0.62]:
			_b("steel", Vector3(x - 0.04, 0.2, 0.6), Vector3(x + 0.04, 1.2, 0.64), c, "b")
		_s("steel", Vector3(-0.98, 1.16, -0.6), Vector3(0.98, 1.23, 0.65), c * 0.8, 0.01)
		for s: float in [-1.0, 1.0]:
			kit.soft("steel", Transform3D(Basis(Vector3.RIGHT, 0.09 + (0.10 if s > 0 else 0.0)), Vector3(s * 0.48, 1.24, -0.56)), Vector3(-0.46, 0, 0), Vector3(0.46, 0.05, 1.2), Color(0.07, 0.07, 0.07), 0.02)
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
		_b("steel", Vector3(-0.2, 1.02, 0.24), Vector3(0.2, 1.14, 0.255), c * 0.6))
	_make("bus_shelter", [], func():
		for x: float in [-1.9, 1.9]:
			_b("steel", Vector3(x - 0.04, 0, -0.7), Vector3(x + 0.04, 2.4, -0.62), DARK)
			_b("steel", Vector3(x - 0.04, 0, 0.55), Vector3(x + 0.04, 2.4, 0.63), DARK)
			_b("glass", Vector3(x - 0.006, 0.25, -0.6), Vector3(x + 0.006, 2.2, 0.55))
		_b("glass", Vector3(-1.86, 0.25, -0.665), Vector3(1.86, 2.2, -0.655))
		_s("steel", Vector3(-2.1, 2.4, -0.85), Vector3(2.1, 2.52, 0.85), DARK, 0.03)
		_b("glow_white", Vector3(-1.5, 2.385, -0.06), Vector3(1.5, 2.4, 0.0))
		_s("oldwood", Vector3(-1.5, 0.45, -0.58), Vector3(0.9, 0.5, -0.2), Color(0.7, 0.6, 0.5))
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
			kit.box("steel", t, Vector3(-0.44, 0.1, 0.28), Vector3(0.44, 0.75, 0.29), Color(0.42, 0.07, 0.06), "b")
			kit.box("steel", t, Vector3(-0.36, 1.1, 0.28), Vector3(0.36, 1.5, 0.29), BLACK, "b")
			kit.box("neon_green", t, Vector3(-0.3, 1.34, 0.29), Vector3(0.02, 1.44, 0.293), Color.WHITE, "b")
			for i in 3:
				kit.box("steel", t, Vector3(-0.3 + i * 0.22, 0.82, 0.28), Vector3(-0.18 + i * 0.22, 1.0, 0.33), [Color(0.08, 0.3, 0.12), DARK, Color(0.45, 0.1, 0.08)][i], "b")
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
func _goods(x0: float, x1: float, y: float, z0: float, z1: float, high: float, r: RandomNumberGenerator, full := 0.75) -> void:
	var x := x0
	while x < x1 - 0.06:
		var w := r.randf_range(0.07, 0.24)
		var h := r.randf_range(0.10, high)
		var c := Color.from_hsv([0.0, 0.03, 0.08, 0.13, 0.33, 0.58, 0.6, 0.95][r.randi() % 8], r.randf_range(0.1, 0.75), r.randf_range(0.25, 0.75))
		var n := r.randi_range(1, 4)
		for i in n:
			if x + w > x1:
				break
			if r.randf() < full:
				if h > w * 1.5 and r.randf() < 0.5:
					_r("steel", Vector3(x + w / 2, y, (z0 + z1) / 2 + 0.03), Vector3(x + w / 2, y + h, (z0 + z1) / 2 + 0.03), minf(w, 0.12) * 0.46, -1, c, 8)
				else:
					var back := r.randf_range(0, 0.06)
					_b("steel", Vector3(x + 0.004, y, z0 + 0.02), Vector3(x + w - 0.004, y + h, z1 - 0.02 - back), c, "bd")
					if w > 0.09 and h > 0.12:
						_b("steel", Vector3(x + w * 0.18, y + h * 0.45, z1 - 0.02 - back), Vector3(x + w * 0.82, y + h * 0.8, z1 - 0.018 - back), Color(0.8, 0.78, 0.7), "b")
			x += w + 0.004
		x += r.randf_range(0.0, 0.12)


func _shops() -> void:
	for k in 3:
		_make("gondola_%d" % k, [1.0, 1.65, 0.45], func():       # supermarket shelf, 2 m, goods on both sides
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
						_b("steel", Vector3(-1, y - 0.015, z - 0.004), Vector3(1, y + 0.03, z + 0.004), Color(0.75, 0.68, 0.3) if k == 1 else Color(0.55, 0.1, 0.08))
				_goods(-0.96, 0.96, y + 0.025, 0.04, d - 0.02, 0.30, r, [0.8, 0.45, 0.2][k])
				var keep := T
				T = Transform3D(Basis(Vector3.UP, PI), Vector3.ZERO)
				_goods(-0.96, 0.96, y + 0.025, 0.04, d - 0.02, 0.30, r, [0.7, 0.5, 0.25][k])
				T = keep)
		_make("wall_shelf_%d" % k, [0.75, 2.0, 0.2], func():      # against a wall, 1.5 m
			var r := RandomNumberGenerator.new()
			r.seed = 90 + k
			_b("oak", Vector3(-0.75, 0, -0.2), Vector3(-0.72, 2.0, 0.2), Color(0.7, 0.6, 0.5))
			_b("oak", Vector3(0.72, 0, -0.2), Vector3(0.75, 2.0, 0.2), Color(0.7, 0.6, 0.5))
			_b("oak", Vector3(-0.72, 0, -0.2), Vector3(0.72, 2.0, -0.18), Color(0.55, 0.47, 0.4))
			for i in 6:
				var y := 0.06 + i * 0.385
				_b("oak", Vector3(-0.72, y, -0.18), Vector3(0.72, y + 0.025, 0.2), Color(0.7, 0.6, 0.5))
				if i < 5:
					_goods(-0.7, 0.7, y + 0.025, -0.16, 0.18, 0.30, r, [0.85, 0.5, 0.25][k]))
	_make("fridge", [0.62, 2.05, 0.38], func():                   # drinks fridge with a glass door, still on
		_b("steel", Vector3(-0.62, 0, -0.38), Vector3(0.62, 2.05, -0.3), LIGHT)
		for x: float in [-0.62, 0.56]:
			_b("steel", Vector3(x, 0, -0.3), Vector3(x + 0.06, 2.05, 0.36), LIGHT)
		_b("steel", Vector3(-0.56, 0, -0.3), Vector3(0.56, 0.2, 0.36), DARK)
		_b("steel", Vector3(-0.56, 1.75, -0.3), Vector3(0.56, 2.05, 0.36), Color(0.10, 0.22, 0.42))
		_b("glow_white", Vector3(-0.5, 1.72, 0.2), Vector3(0.5, 1.75, 0.26))
		var r := RandomNumberGenerator.new()
		r.seed = 4
		for i in 4:
			_b("steel", Vector3(-0.56, 0.2 + i * 0.38, -0.3), Vector3(0.56, 0.215 + i * 0.38, 0.28), GREY)
			for j in 11:
				if r.randf() < 0.7:
					var c := Color.from_hsv(r.randf(), 0.6, 0.6)
					_r("steel", Vector3(-0.5 + j * 0.1, 0.215 + i * 0.38, 0.2), Vector3(-0.5 + j * 0.1, 0.43 + i * 0.38, 0.2), 0.035, 0.03, c, 8)
		_b("glass", Vector3(-0.54, 0.2, 0.36), Vector3(0.54, 1.75, 0.365))
		for x: float in [-0.56, -0.02, 0.52]:
			_b("steel", Vector3(x, 0.2, 0.36), Vector3(x + 0.04, 1.75, 0.385), DARK))
	_make("checkout", [0.55, 0.95, 1.2], func():
		_s("steel", Vector3(-0.35, 0, -1.2), Vector3(0.3, 0.82, 1.2), Color(0.5, 0.5, 0.48), 0.02)
		_b("carpet", Vector3(-0.28, 0.82, -1.1), Vector3(0.22, 0.835, 0.3), Color(0.06, 0.06, 0.06))
		_s("steel", Vector3(-0.35, 0.82, 0.35), Vector3(0.3, 0.88, 1.2), Color(0.62, 0.62, 0.6))
		_s("steel", Vector3(-0.55, 0.82, 0.45), Vector3(-0.25, 1.15, 0.8), DARK)
		_r("steel", Vector3(0.24, 0.8, -1.1), Vector3(0.24, 2.3, -1.1), 0.025, -1, GREY)
		_b("steel", Vector3(0.10, 2.05, -1.12), Vector3(0.38, 2.35, -1.08), LIGHT))
	_make("counter", [0.5, 1.05, 0.33], func():                   # 1 m of shop counter
		_b("veneer", Vector3(-0.5, 0.08, -0.28), Vector3(0.5, 1.0, 0.28), Color(0.75, 0.7, 0.65))
		_b("steel", Vector3(-0.5, 0, -0.24), Vector3(0.5, 0.08, 0.22), BLACK)
		_s("slab", Vector3(-0.5, 1.0, -0.33), Vector3(0.5, 1.045, 0.34), Color(0.35, 0.35, 0.36), 0.008))
	_make("till", [], func():
		_s("steel", Vector3(-0.2, 0, -0.2), Vector3(0.2, 0.11, 0.2), DARK)
		kit.soft("steel", Transform3D(Basis(Vector3.RIGHT, 0.35), Vector3(0, 0.11, 0.02)), Vector3(-0.17, 0, -0.03), Vector3(0.17, 0.25, 0.0), BLACK, 0.006)
		_b("steel", Vector3(-0.18, 0.115, 0.04), Vector3(0.18, 0.13, 0.18), GREY))
	_make("washer", [0.34, 0.95, 0.36], func():
		_s("steel", Vector3(-0.34, 0, -0.36), Vector3(0.34, 0.95, 0.33), Color(0.78, 0.79, 0.78), 0.015)
		_r("steel", Vector3(0, 0.45, 0.33), Vector3(0, 0.45, 0.37), 0.23, 0.21, GREY, 22)
		_r("glass", Vector3(0, 0.45, 0.37), Vector3(0, 0.45, 0.385), 0.16, 0.12, Color.WHITE, 18)
		_r("steel", Vector3(0, 0.45, 0.371), Vector3(0, 0.45, 0.372), 0.17, -1, BLACK, 18)
		_b("steel", Vector3(-0.3, 0.8, 0.33), Vector3(0.3, 0.91, 0.336), DARK, "b")
		_r("steel", Vector3(0.2, 0.855, 0.336), Vector3(0.2, 0.855, 0.36), 0.03, -1, LIGHT, 10))
	_make("vending", [0.48, 1.85, 0.42], func():
		_s("steel", Vector3(-0.48, 0.05, -0.42), Vector3(0.48, 1.85, 0.38), Color(0.32, 0.05, 0.05), 0.02)
		_b("glow_white", Vector3(-0.42, 0.55, 0.38), Vector3(0.2, 1.75, 0.383), Color(0.6, 0.6, 0.6), "b")
		var r := RandomNumberGenerator.new()
		r.seed = 5
		for i in 5:
			_b("steel", Vector3(-0.42, 0.62 + i * 0.22, 0.383), Vector3(0.2, 0.635 + i * 0.22, 0.40), DARK)
			for j in 6:
				_b("steel", Vector3(-0.40 + j * 0.1, 0.635 + i * 0.22, 0.384), Vector3(-0.32 + j * 0.1, 0.78 + i * 0.22, 0.40), Color.from_hsv(r.randf(), 0.7, 0.55))
		_b("steel", Vector3(0.25, 0.9, 0.38), Vector3(0.43, 1.4, 0.392), DARK, "b")
		_b("steel", Vector3(-0.35, 0.2, 0.38), Vector3(0.15, 0.4, 0.39), BLACK, "b"))
	for k in 3:
		_make("boxes_%d" % k, [0.5, [0.75, 1.1, 0.5][k], 0.38], func():
			var r := RandomNumberGenerator.new()
			r.seed = 20 + k
			var c := Color(0.52, 0.38, 0.24)
			for q in [[Vector3(-0.25, 0, 0), Vector3(0.5, 0.42, 0.55), 0.08], [Vector3(0.27, 0, 0.02), Vector3(0.42, 0.36, 0.5), -0.1], [Vector3(-0.2, 0.42, 0), Vector3(0.44, 0.33, 0.42), -0.15], [Vector3(-0.15, 0.75, 0), Vector3(0.36, 0.3, 0.36), 0.3]].slice(0, [3, 4, 2][k]):
				var keep := T
				T = Transform3D(Basis(Vector3.UP, q[2]), q[0])
				var e: Vector3 = q[1]
				_b("card", Vector3(-e.x / 2, 0, -e.z / 2), Vector3(e.x / 2, e.y, e.z / 2), c * r.randf_range(0.85, 1.1))
				_b("steel", Vector3(-0.03, e.y, -e.z / 2), Vector3(0.03, e.y + 0.002, e.z / 2), Color(0.62, 0.5, 0.34), "d")
				_b("steel", Vector3(-0.03, e.y - 0.08, e.z / 2), Vector3(0.03, e.y, e.z / 2 + 0.002), Color(0.62, 0.5, 0.34), "b")
				T = keep)
	_make("clothes_rack", [0.75, 1.4, 0.3], func():
		_r("steel", Vector3(-0.72, 1.4, 0), Vector3(0.72, 1.4, 0), 0.016, -1, GREY, 8)
		for x: float in [-0.72, 0.72]:
			_r("steel", Vector3(x, 0, 0), Vector3(x, 1.4, 0), 0.016, -1, GREY, 8)
			_b("steel", Vector3(x - 0.02, 0, -0.28), Vector3(x + 0.02, 0.03, 0.28), GREY)
		var r := RandomNumberGenerator.new()
		r.seed = 31
		var x := -0.62
		while x < 0.62:
			var c := Color.from_hsv(r.randf(), r.randf_range(0.0, 0.5), r.randf_range(0.08, 0.5))
			var keep := T
			T = Transform3D(Basis(Vector3.UP, r.randf_range(-0.15, 0.15)), Vector3(x, 0, 0))
			_s("carpet", Vector3(-0.022, r.randf_range(0.5, 0.75), -0.21), Vector3(0.022, 1.34, 0.21), c, 0.02)
			T = keep
			x += r.randf_range(0.05, 0.14))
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
			_b("steel", Vector3(-0.58, 0.17 + i * 0.22, 0.342), Vector3(-0.48, 0.185 + i * 0.22, 0.36), DARK, "b")
		_b("steel", Vector3(0.69, 0, -0.34), Vector3(0.73, 0.71, 0.34), DARK)
		_b("steel", Vector3(-0.33, 0.3, -0.34), Vector3(0.69, 0.7, -0.32), GREY))
	_make("computer", [], func():
		_s("steel", Vector3(-0.27, 0.12, -0.05), Vector3(0.27, 0.46, -0.02), BLACK)
		_b("screen", Vector3(-0.25, 0.14, -0.02), Vector3(0.25, 0.44, -0.018), Color.WHITE, "b")
		_b("steel", Vector3(-0.02, 0, -0.08), Vector3(0.02, 0.2, -0.05), BLACK)
		_s("steel", Vector3(-0.12, 0, -0.14), Vector3(0.12, 0.012, 0.02), BLACK)
		_s("steel", Vector3(-0.21, 0, 0.1), Vector3(0.21, 0.02, 0.24), DARK)
		_s("steel", Vector3(0.27, 0, 0.13), Vector3(0.33, 0.025, 0.22), DARK))
	_make("papers", [], func():
		var r := RandomNumberGenerator.new()
		r.seed = 3
		for i in 7:
			kit.box("steel", Transform3D(Basis(Vector3.UP, r.randf() * 3), Vector3(r.randf_range(-0.2, 0.2), 0.001 + i * 0.0015, r.randf_range(-0.15, 0.15))), Vector3(-0.105, 0, -0.148), Vector3(0.105, 0.001, 0.148), Color(0.82, 0.8, 0.75), "d"))
	_make("litter", [], func():
		var r := RandomNumberGenerator.new()
		r.seed = 8
		for i in 14:
			var g := r.randf_range(0.45, 0.8)
			kit.box("steel", Transform3D(Basis(Vector3.UP, r.randf() * 3) * Basis(Vector3.RIGHT, r.randf_range(-0.05, 0.05)), Vector3(r.randf_range(-1.1, 1.1), 0.006 + i * 0.001, r.randf_range(-1.1, 1.1))), Vector3(-0.105, 0, -0.148) * r.randf_range(0.4, 1.0), Vector3(0.105, 0.001, 0.148) * r.randf_range(0.4, 1.0), Color(g, g * 0.97, g * 0.9), "d"))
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
	_make("cabinet", [0.24, 1.32, 0.31], func():
		_s("steel", Vector3(-0.235, 0, -0.31), Vector3(0.235, 1.32, 0.29), Color(0.42, 0.42, 0.38))
		for i in 4:
			_s("steel", Vector3(-0.215, 0.03 + i * 0.32, 0.28), Vector3(0.215, 0.335 + i * 0.32, 0.305), Color(0.46, 0.46, 0.42), 0.006)
			_b("steel", Vector3(-0.06, 0.22 + i * 0.32, 0.305), Vector3(0.06, 0.24 + i * 0.32, 0.33), LIGHT)
			_b("steel", Vector3(-0.05, 0.265 + i * 0.32, 0.305), Vector3(0.05, 0.305 + i * 0.32, 0.31), Color(0.8, 0.78, 0.7), "b"))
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
			var x := -0.46
			while x < 0.42:
				var w := r.randf_range(0.018, 0.05)
				if r.randf() < 0.8:
					_b("steel", Vector3(x, y + 0.025, -0.13), Vector3(x + w, y + r.randf_range(0.21, 0.31), r.randf_range(0.05, 0.11)), Color.from_hsv(r.randf(), r.randf_range(0.1, 0.6), r.randf_range(0.12, 0.5)), "bd")
				x += w + 0.002)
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
			_s("steel", Vector3(-1.19 + i * 0.6, 1.46, 0.02), Vector3(-0.61 + i * 0.6, 2.09, 0.04), Color(0.7, 0.7, 0.65), 0.005))
	_make("home_fridge", [0.33, 1.8, 0.33], func():
		_s("steel", Vector3(-0.33, 0.02, -0.33), Vector3(0.33, 1.8, 0.28), LIGHT, 0.02)
		_s("steel", Vector3(-0.33, 0.62, 0.28), Vector3(0.33, 1.79, 0.33), LIGHT, 0.02)
		_s("steel", Vector3(-0.33, 0.04, 0.28), Vector3(0.33, 0.6, 0.33), LIGHT, 0.02)
		_r("steel", Vector3(-0.27, 0.8, 0.36), Vector3(-0.27, 1.2, 0.36), 0.012, -1, GREY, 6))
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
				_r("steel", Vector3(x, y, -0.6), Vector3(x, y, 0.3), 0.012, -1, LIGHT, 6))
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
			_goods(-0.4, 0.4, 0.75 + i * 0.36, -0.15, 0.12, 0.2, r, 0.5)
		for x: float in [-0.44, 0.01]:
			_s("steel", Vector3(x, 0.02, 0.2), Vector3(x + 0.43, 0.73, 0.215), Color(0.86, 0.87, 0.86), 0.005)
			_b("glass", Vector3(x, 0.76, 0.2), Vector3(x + 0.43, 1.88, 0.206)))
	_make("monitor_stand", [], func():
		_r("steel", Vector3(0, 0.05, 0), Vector3(0, 1.2, 0), 0.02, -1, LIGHT, 8)
		_r("steel", Vector3(0, 0.03, 0), Vector3(0, 0.07, 0), 0.24, 0.05, LIGHT, 12)
		_s("steel", Vector3(-0.18, 1.2, -0.08), Vector3(0.18, 1.48, 0.06), Color(0.7, 0.72, 0.72), 0.02)
		_b("screen", Vector3(-0.15, 1.24, 0.06), Vector3(0.15, 1.45, 0.062), Color.WHITE, "b"))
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
			for j in 5:
				_b("steel", Vector3(x + 0.07, 1.5 + j * 0.04, 0.247), Vector3(x + 0.22, 1.512 + j * 0.04, 0.249), BLACK, "b")
			_b("steel", Vector3(x + 0.24, 0.95, 0.247), Vector3(x + 0.265, 1.1, 0.265), LIGHT, "b"))
	_make("bars", [], func():                                      # 1 m of jail bars, 2.6 m high
		for i in 8:
			_r("steel", Vector3(-0.4375 + i * 0.125, 0, 0), Vector3(-0.4375 + i * 0.125, 2.6, 0), 0.014, -1, Color(0.3, 0.31, 0.3), 7)
		for y: float in [0.05, 1.2, 2.5]:
			_b("steel", Vector3(-0.5, y, -0.022), Vector3(0.5, y + 0.05, 0.022), Color(0.3, 0.31, 0.3)))
	_make("bunk", [0.95, 0.5, 0.38], func():
		_b("concrete", Vector3(-0.95, 0, -0.38), Vector3(0.95, 0.4, 0.38), Color(0.9, 0.9, 0.88))
		_s("carpet", Vector3(-0.93, 0.4, -0.36), Vector3(0.93, 0.5, 0.36), Color(0.14, 0.20, 0.30), 0.03))
	_make("gun_rack", [0.9, 2.0, 0.22], func():                    # armory rack, mostly empty
		_b("steel", Vector3(-0.9, 0, -0.22), Vector3(0.9, 2.0, -0.19), DARK)
		for x: float in [-0.9, 0.87]:
			_b("steel", Vector3(x, 0, -0.19), Vector3(x + 0.03, 2.0, 0.2), DARK)
		_b("steel", Vector3(-0.87, 0.3, -0.19), Vector3(0.87, 0.34, 0.2), DARK)
		_b("steel", Vector3(-0.87, 1.05, -0.19), Vector3(0.87, 1.1, -0.02), DARK)
		_b("steel", Vector3(-0.87, 1.6, -0.19), Vector3(0.87, 1.63, 0.2), DARK)
		for i in 10:
			_b("steel", Vector3(-0.8 + i * 0.175, 1.05, -0.02), Vector3(-0.77 + i * 0.175, 1.1, 0.04), GREY)
		for i: int in [1, 6]:
			var x := -0.7 + i * 0.175
			_s("steel", Vector3(x - 0.02, 0.34, -0.05), Vector3(x + 0.02, 0.62, 0.09), BLACK)
			_s("steel", Vector3(x - 0.022, 0.6, -0.04), Vector3(x + 0.022, 0.9, 0.04), DARK)
			_r("steel", Vector3(x, 0.9, 0), Vector3(x, 1.35, 0), 0.012, -1, BLACK, 7)
		for i in 5:
			_s("steel", Vector3(-0.8 + i * 0.33, 1.63, -0.12), Vector3(-0.55 + i * 0.33, 1.78, 0.12), Color(0.18, 0.2, 0.12)))
	_make("board", [], func():                                     # notice board
		_b("oak", Vector3(-0.9, 0, 0), Vector3(0.9, 1.1, 0.03), Color(0.4, 0.33, 0.27))
		_b("card", Vector3(-0.86, 0.04, 0.03), Vector3(0.86, 1.06, 0.032), Color(0.5, 0.36, 0.24), "b")
		var r := RandomNumberGenerator.new()
		r.seed = 77
		for i in 16:
			var t := Transform3D(Basis(Vector3.BACK, r.randf_range(-0.08, 0.08)), Vector3(r.randf_range(-0.7, 0.7), r.randf_range(0.2, 0.9), 0.033 + i * 0.0004))
			kit.box("steel", t, Vector3(-0.1, -0.14, 0), Vector3(0.1, 0.14, 0.0004), [Color(0.8, 0.78, 0.7), Color(0.75, 0.7, 0.45), Color(0.6, 0.66, 0.7)][r.randi() % 3], "b")
			kit.box("steel", t, Vector3(-0.06, -0.02, 0.0004), Vector3(0.06, 0.1, 0.0008), Color(0.3, 0.28, 0.26), "b"))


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
	_make("deposit_boxes", [0.75, 2.1, 0.3], func():
		_b("steel", Vector3(-0.75, 0, -0.3), Vector3(0.75, 2.1, 0.28), Color(0.4, 0.38, 0.33))
		var r := RandomNumberGenerator.new()
		r.seed = 55
		for i in 8:
			for j in 14:
				var x := -0.73 + i * 0.1825
				var y := 0.07 + j * 0.145
				if r.randf() < 0.10:
					_b("steel", Vector3(x + 0.004, y + 0.004, 0.28), Vector3(x + 0.178, y + 0.138, 0.281), BLACK, "b")
					if r.randf() < 0.6:
						_b("steel", Vector3(x + 0.01, y + 0.01, 0.281), Vector3(x + 0.17, y + 0.09, 0.28 + r.randf_range(0.1, 0.3)), GREY)
				else:
					_b("steel", Vector3(x + 0.004, y + 0.004, 0.28), Vector3(x + 0.178, y + 0.138, 0.29), Color(0.62, 0.55, 0.40) * r.randf_range(0.9, 1.08), "b")
					_r("steel", Vector3(x + 0.05, y + 0.07, 0.29), Vector3(x + 0.05, y + 0.07, 0.296), 0.013, -1, DARK, 6)
					_r("steel", Vector3(x + 0.12, y + 0.07, 0.29), Vector3(x + 0.12, y + 0.07, 0.296), 0.013, -1, DARK, 6))
	_make("vault_door", [], func():                                # stands open; 0,0,0 is its hinge side
		var c := Color(0.62, 0.63, 0.63)
		_r("steel", Vector3(1.15, 1.2, -0.2), Vector3(1.15, 1.2, 0.16), 1.13, 1.13, c, 40)
		_r("steel", Vector3(1.15, 1.2, 0.16), Vector3(1.15, 1.2, 0.28), 1.22, -1, Color(0.7, 0.71, 0.7), 40)
		_r("steel", Vector3(1.15, 1.2, 0.28), Vector3(1.15, 1.2, 0.33), 0.75, -1, Color(0.55, 0.45, 0.25), 30)
		_r("steel", Vector3(1.15, 1.2, 0.33), Vector3(1.15, 1.2, 0.5), 0.05, -1, LIGHT, 12)
		for i in 5:
			var a := TAU * i / 5
			_r("steel", Vector3(1.15, 1.2, 0.48), Vector3(1.15 + cos(a) * 0.4, 1.2 + sin(a) * 0.4, 0.48), 0.02, -1, LIGHT, 8)
			_r("steel", Vector3(1.15 + cos(a) * 0.38, 1.2 + sin(a) * 0.38, 0.48), Vector3(1.15 + cos(a) * 0.46, 1.2 + sin(a) * 0.46, 0.48), 0.035, -1, DARK, 8)
		for i in 16:
			var a := TAU * i / 16
			var d := Vector3(cos(a), sin(a), 0)
			_r("steel", Vector3(1.15, 1.2, 0) + d * 1.1, Vector3(1.15, 1.2, 0) + d * 1.24, 0.05, -1, LIGHT, 10))
	_make("cash_pallet", [0.45, 0.8, 0.35], func():
		_b("oldwood", Vector3(-0.5, 0, -0.4), Vector3(0.5, 0.12, 0.4), Color(0.7, 0.6, 0.5))
		var r := RandomNumberGenerator.new()
		r.seed = 6
		for y in 6:
			for x in 5:
				for z in 5:
					if y < 4 or r.randf() < 0.5:
						_b("steel", Vector3(-0.42 + x * 0.17, 0.12 + y * 0.11, -0.36 + z * 0.145), Vector3(-0.262 + x * 0.17, 0.225 + y * 0.11, -0.222 + z * 0.145), Color(0.32, 0.38, 0.28) * r.randf_range(0.85, 1.1), "d")
						_b("steel", Vector3(-0.36 + x * 0.17, 0.1255 + y * 0.11, -0.361 + z * 0.145), Vector3(-0.32 + x * 0.17, 0.2255 + y * 0.11, -0.2215 + z * 0.145), Color(0.75, 0.7, 0.55), "d"))
	_make("atm", [0.35, 1.6, 0.35], func():
		_s("steel", Vector3(-0.35, 0, -0.35), Vector3(0.35, 1.6, 0.25), Color(0.13, 0.2, 0.32), 0.03)
		_b("screen", Vector3(-0.18, 1.12, 0.25), Vector3(0.18, 1.38, 0.255), Color.WHITE, "b")
		_s("steel", Vector3(-0.3, 0.85, 0.2), Vector3(0.3, 0.92, 0.38), GREY)
		for i in 12:
			_b("steel", Vector3(-0.08 + (i % 3) * 0.055, 0.92, 0.23 + (i / 3) * 0.035), Vector3(-0.04 + (i % 3) * 0.055, 0.93, 0.255 + (i / 3) * 0.035), LIGHT)
		_b("steel", Vector3(-0.15, 0.98, 0.25), Vector3(0.15, 1.02, 0.262), BLACK, "b"))
	_make("rope_post", [], func():
		_r("steel", Vector3.ZERO, Vector3(0, 0.04, 0), 0.16, 0.12, Color(0.6, 0.5, 0.28), 16)
		_r("steel", Vector3(0, 0.04, 0), Vector3(0, 0.95, 0), 0.025, -1, Color(0.6, 0.5, 0.28), 10)
		_r("steel", Vector3(0, 0.95, 0), Vector3(0, 1.02, 0), 0.045, 0.02, Color(0.6, 0.5, 0.28), 10)
		for i in 10:
			var f := func(k: float) -> Vector3: return Vector3(k * 0.16, 0.9 - 0.24 * (1.0 - pow(k / 5.0 - 1.0, 2.0)), 0)
			_r("carpet", f.call(float(i)), f.call(float(i + 1)), 0.022, -1, Color(0.28, 0.04, 0.05), 7))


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
			for j in 15:
				if r.randf() < 0.62:
					var x := -0.66 + j * 0.095
					var c: Color = [Color(0.25, 0.12, 0.03), Color(0.05, 0.14, 0.06), Color(0.5, 0.52, 0.5), Color(0.08, 0.05, 0.03), Color(0.3, 0.05, 0.04)][r.randi() % 5]
					var h := r.randf_range(0.17, 0.22)
					_r("steel", Vector3(x, y + 0.012, -0.05), Vector3(x, y + h, -0.05), 0.036, -1, c, 9)
					_r("steel", Vector3(x, y + h, -0.05), Vector3(x, y + h + 0.05, -0.05), 0.036, 0.013, c, 9)
					_r("steel", Vector3(x, y + h + 0.05, -0.05), Vector3(x, y + h + 0.11, -0.05), 0.013, -1, c, 7))
	_make("booth", [1.0, 0.95, 0.4], func():                       # 2 m of padded bench
		var c := Color(0.26, 0.04, 0.07)
		_b("steel", Vector3(-1, 0, -0.4), Vector3(1, 0.28, 0.32), BLACK)
		_s("carpet", Vector3(-1, 0.28, -0.4), Vector3(1, 0.47, 0.38), c, 0.05)
		for i in 8:
			_s("carpet", Vector3(-1 + i * 0.25, 0.46, -0.4), Vector3(-0.75 + i * 0.25, 1.05, -0.24), c, 0.06))
	_make("speaker", [0.38, 1.5, 0.35], func():
		_s("steel", Vector3(-0.38, 0, -0.35), Vector3(0.38, 1.5, 0.33), BLACK, 0.02)
		for y: float in [0.42, 1.08]:
			_r("steel", Vector3(0, y, 0.33), Vector3(0, y, 0.345), 0.29, 0.27, DARK, 22)
			_r("steel", Vector3(0, y, 0.346), Vector3(0, y, 0.30), 0.23, 0.08, Color(0.08, 0.08, 0.08), 22)
			_r("steel", Vector3(0, y, 0.33), Vector3(0, y, 0.352), 0.08, 0.05, DARK, 14))
	_make("dj_desk", [1.0, 1.05, 0.4], func():
		_s("steel", Vector3(-1, 0, -0.4), Vector3(1, 1.0, 0.36), BLACK, 0.02)
		_b("neon_blue", Vector3(-0.95, 0.94, 0.36), Vector3(0.95, 0.96, 0.375))
		_b("neon_blue", Vector3(-0.95, 0.06, 0.36), Vector3(0.95, 0.08, 0.375))
		for x: float in [-0.62, 0.62]:
			_s("steel", Vector3(x - 0.24, 1.0, -0.2), Vector3(x + 0.24, 1.06, 0.2), DARK)
			_r("steel", Vector3(x, 1.06, 0), Vector3(x, 1.075, 0), 0.16, -1, BLACK, 24)
		_s("steel", Vector3(-0.28, 1.0, -0.2), Vector3(0.28, 1.05, 0.2), DARK)
		for i in 12:
			_b("neon_green" if i % 3 else "neon_red", Vector3(-0.22 + i * 0.038, 1.05, -0.1), Vector3(-0.2 + i * 0.038, 1.056, -0.08))
			_r("steel", Vector3(-0.22 + (i % 6) * 0.085, 1.05, 0.02 + (i / 6) * 0.08), Vector3(-0.22 + (i % 6) * 0.085, 1.075, 0.02 + (i / 6) * 0.08), 0.014, -1, LIGHT, 8))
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
								_b("card", Vector3(x - 0.54 + a * 0.36, y + 0.12, -0.42 + b * 0.42), Vector3(x - 0.19 + a * 0.36, y + 0.12 + hh, -0.01 + b * 0.42), Color(0.52, 0.38, 0.24) * r.randf_range(0.8, 1.1), "d")
					else:
						_s("steel", Vector3(x - 0.52, y + 0.12, -0.42), Vector3(x + 0.52, y + 0.12 + h, 0.42), [Color(0.55, 0.55, 0.5), Color(0.14, 0.2, 0.24)][r.randi() % 2], 0.03))
	_make("crate_wood", [0.55, 0.9, 0.45], func():
		_b("planks", Vector3(-0.52, 0.08, -0.42), Vector3(0.52, 0.88, 0.42), Color(0.95, 0.85, 0.7))
		for x: float in [-0.55, 0.45]:
			for z: float in [-0.45, 0.42]:
				_b("planks", Vector3(x, 0.05, z), Vector3(x + 0.1, 0.9, z + 0.03), Color(1.1, 1.0, 0.85))
		for z: float in [-0.45, 0.42]:
			for y: float in [0.05, 0.8]:
				_b("planks", Vector3(-0.45, y, z), Vector3(0.45, y + 0.1, z + 0.03), Color(1.1, 1.0, 0.85))
		for x: float in [-0.5, -0.05, 0.4]:
			_b("planks", Vector3(x, 0, -0.42), Vector3(x + 0.1, 0.08, 0.42), Color(0.8, 0.7, 0.6)))
	_make("tool_chest", [0.38, 1.0, 0.25], func():
		var c := Color(0.42, 0.04, 0.03)
		_s("steel", Vector3(-0.38, 0.12, -0.25), Vector3(0.38, 0.96, 0.24), c, 0.012)
		for i in 6:
			_s("steel", Vector3(-0.36, 0.15 + i * 0.132, 0.23), Vector3(0.36, 0.27 + i * 0.132, 0.25), c * 1.15, 0.004)
			_b("steel", Vector3(-0.34, 0.25 + i * 0.132, 0.25), Vector3(0.34, 0.262 + i * 0.132, 0.262), LIGHT, "b")
		_b("carpet", Vector3(-0.38, 0.96, -0.25), Vector3(0.38, 0.975, 0.24), BLACK)
		for x: float in [-0.3, 0.3]:
			for z: float in [-0.18, 0.18]:
				_r("steel", Vector3(x - 0.02, 0.06, z), Vector3(x + 0.02, 0.06, z), 0.06, -1, BLACK, 10))
	_make("car_lift", [], func():
		for x: float in [-1.55, 1.55]:
			_s("steel", Vector3(x - 0.15, 0, -0.18), Vector3(x + 0.15, 3.0, 0.18), Color(0.08, 0.18, 0.4), 0.01)
			_b("steel", Vector3(x - 0.3, 0, -0.35), Vector3(x + 0.3, 0.03, 0.35), DARK)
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
		_s("steel", Vector3(0.55, 0.9, -0.05), Vector3(0.75, 1.08, 0.25), Color(0.12, 0.2, 0.32), 0.02))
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
