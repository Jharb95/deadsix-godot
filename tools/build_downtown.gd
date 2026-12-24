extends SceneTree
## Builds maps/downtown.tscn from the Downtown City MegaKit pieces.
## Run it from a terminal in the project folder:
##     godot --path . -s res://tools/build_downtown.gd
## (You can also just open maps/downtown.tscn in the editor and move things by hand.)

const D := "res://assets/downtown/"
const PR := "res://assets/props/"
const SY := 0.15        # sidewalks / blocks sit 15 cm above the road
const P := 35.0         # inside face of the ring of tall buildings
const WALL := 0.3

var level_root: Node3D
var geo: NavigationRegion3D
var _scenes := {}
var _mats := {}


func _initialize() -> void:
	process_frame.connect(_go, CONNECT_ONE_SHOT)


func _go() -> void:
	level_root = Node3D.new()
	level_root.name = "Downtown"
	get_root().add_child(level_root)
	geo = NavigationRegion3D.new()
	geo.name = "Level"
	_add(level_root, geo)
	# what the minimap photographs: the middle of the map and how wide (meters)
	level_root.set_meta("minimap_center", Vector3.ZERO)
	level_root.set_meta("minimap_size", 84.0)
	_environment()
	_build()
	_markers()
	_bake_nav()
	var packed := PackedScene.new()
	var err := packed.pack(level_root)
	if err == OK:
		err = ResourceSaver.save(packed, "res://maps/downtown.tscn")
	print("saved maps/downtown.tscn: ", error_string(err))
	quit()


# ---------------------------------------------------------------- helpers
func _add(parent: Node, n: Node, owned := true) -> Node:
	parent.add_child(n)
	if owned:
		n.owner = level_root
	return n


func _scene(path: String) -> PackedScene:
	if not _scenes.has(path):
		_scenes[path] = load(path)
	return _scenes[path]


func _local_aabb(n: Node3D) -> AABB:
	var box := AABB()
	var first := true
	for m in n.find_children("*", "MeshInstance3D", true, false):
		var mi := m as MeshInstance3D
		var t := n.global_transform.affine_inverse() * mi.global_transform
		var b := t * mi.get_aabb()
		box = b if first else box.merge(b)
		first = false
	return box


## Place a model. solid: "box" = collision box around it, "pole" = thin post only, "" = walk-through
func prop(path: String, x: float, z: float, rot := 0.0, y := 0.0, solid := "", parent: Node = null) -> Node3D:
	var inst: Node3D = _scene(path).instantiate()
	inst.name = path.get_file().get_basename()
	_add(parent if parent else geo, inst)
	inst.position = Vector3(x, y, z)
	inst.rotation.y = rot
	if solid == "box":
		var b := _local_aabb(inst)
		_collider(inst.global_transform * Transform3D(Basis(), b.get_center()), b.size, inst.name + "_col")
	elif solid == "pole":
		_collider(Transform3D(Basis(), Vector3(x, y + 2.0, z)), Vector3(0.3, 4.0, 0.3), inst.name + "_col")
	return inst


func _collider(xf: Transform3D, size: Vector3, nm := "Wall") -> void:
	var body := StaticBody3D.new()
	body.name = nm
	_add(geo, body)
	body.global_transform = xf
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = size
	cs.shape = bs
	_add(body, cs)


func _mat(kind: String) -> Material:
	if _mats.has(kind):
		return _mats[kind]
	var m := ORMMaterial3D.new()
	var tex: String = {"brick": "T_RedBrick", "concrete": "T_Concrete", "asphalt": "T_Concrete", "marble": "T_MarbleFloor", "trim": "T_Trim"}[kind]
	var base: String = "_Asphalt_BaseColor" if kind == "asphalt" else "_BaseColor"
	m.albedo_texture = load(D + tex + base + ".png")
	m.normal_enabled = true
	m.normal_texture = load(D + tex + "_Normal.png")
	m.orm_texture = load(D + tex + "_ORM.png")
	m.uv1_triplanar = true
	m.uv1_world_triplanar = true
	m.uv1_scale = Vector3.ONE * (0.25 if kind != "asphalt" else 0.1)
	if kind == "asphalt":
		m.albedo_color = Color(0.75, 0.75, 0.75)
	ResourceSaver.save(m, "res://maps/materials/%s.tres" % kind)
	m = load("res://maps/materials/%s.tres" % kind)
	_mats[kind] = m
	return m


## A raised block (sidewalk) whose edges are a gentle ramp, so people and zombies
## walk up the curb instead of getting stuck on it. The ramp is invisible; the curb
## still looks like a normal curb.
func _curb_block(center: Vector3, size: float) -> void:
	var body := StaticBody3D.new()
	body.name = "Block_col"
	_add(geo, body)
	body.position = center
	var h := size / 2.0
	var r := h + 0.45          # how far out the ramp starts
	var pts := PackedVector3Array()
	for c in [Vector2(-1, -1), Vector2(1, -1), Vector2(1, 1), Vector2(-1, 1)]:
		pts.append(Vector3(c.x * r, 0.0, c.y * r))
		pts.append(Vector3(c.x * h, SY, c.y * h))
	var shape := ConvexPolygonShape3D.new()
	shape.points = pts
	var cs := CollisionShape3D.new()
	cs.shape = shape
	_add(body, cs)


## A solid box you can see and bump into.
func box(cx: float, cy: float, cz: float, sx: float, sy: float, sz: float, kind: String, nm := "Box", solid := true) -> void:
	var mi := MeshInstance3D.new()
	mi.name = nm
	var bm := BoxMesh.new()
	bm.size = Vector3(sx, sy, sz)
	mi.mesh = bm
	mi.material_override = _mat(kind)
	_add(geo, mi)
	mi.position = Vector3(cx, cy, cz)
	if solid:
		_collider(Transform3D(Basis(), Vector3(cx, cy, cz)), Vector3(sx, sy, sz), nm + "_col")


## A one-room shop with doorways on the sides listed in `doors` ("n","s","e","w")
## and windows on the other sides.
func shop(cx: float, cz: float, w: float, d: float, h: float, doors: Array) -> void:
	var y0 := SY
	var x0 := cx - w / 2.0
	var x1 := cx + w / 2.0
	var z0 := cz - d / 2.0
	var z1 := cz + d / 2.0
	# floor + roof
	box(cx, y0 + 0.008, cz, w - 0.1, 0.02, d - 0.1, "marble", "ShopFloor", false)   # flush, nothing to trip on
	box(cx, y0 + h + 0.15, cz, w + 0.2, 0.3, d + 0.2, "concrete", "ShopRoof")
	# sides: [name, fixed coord, from, to, along x?]
	var sides := [["n", z0 + WALL / 2.0, x0, x1, true], ["s", z1 - WALL / 2.0, x0, x1, true],
		["w", x0 + WALL / 2.0, z0, z1, false], ["e", x1 - WALL / 2.0, z0, z1, false]]
	for s in sides:
		var nm: String = s[0]
		var fixed: float = s[1]
		var a: float = s[2]
		var b: float = s[3]
		var along_x: bool = s[4]
		var mid := (a + b) / 2.0
		var gaps := []
		if nm in doors:
			gaps.append([mid - 0.95, mid + 0.95, 0.0, 2.5])               # doorway
		else:
			gaps.append([mid - 2.6, mid - 1.2, 1.0, 2.3])                 # two windows
			gaps.append([mid + 1.2, mid + 2.6, 1.0, 2.3])
		_wall_with_gaps(fixed, a, b, y0, h, along_x, gaps)
	# warm light inside
	var lamp := OmniLight3D.new()
	lamp.name = "ShopLight"
	lamp.light_color = Color(1.0, 0.78, 0.5)
	lamp.light_energy = 1.6
	lamp.omni_range = 8.0
	lamp.shadow_enabled = true
	_add(level_root, lamp)
	lamp.position = Vector3(cx, y0 + h - 0.6, cz)


func _wall_with_gaps(fixed: float, a: float, b: float, y0: float, h: float, along_x: bool, gaps: Array) -> void:
	# split the wall into pieces around each gap (gap = [from, to, bottom, top])
	gaps.sort_custom(func(p, q): return p[0] < q[0])
	var cur := a
	for g in gaps:
		if g[0] > cur:
			_wall_piece(fixed, cur, g[0], y0, y0 + h, along_x)
		if g[2] > 0.0:
			_wall_piece(fixed, g[0], g[1], y0, y0 + g[2], along_x)       # under a window
		_wall_piece(fixed, g[0], g[1], y0 + g[3], y0 + h, along_x)       # above the gap
		cur = g[1]
	if cur < b:
		_wall_piece(fixed, cur, b, y0, y0 + h, along_x)


func _wall_piece(fixed: float, a: float, b: float, ylo: float, yhi: float, along_x: bool) -> void:
	var len := b - a
	var hh := yhi - ylo
	if len <= 0.01 or hh <= 0.01:
		return
	if along_x:
		box((a + b) / 2.0, (ylo + yhi) / 2.0, fixed, len, hh, WALL, "brick", "ShopWall")
	else:
		box(fixed, (ylo + yhi) / 2.0, (a + b) / 2.0, WALL, hh, len, "brick", "ShopWall")


## Put one of the tall buildings against an edge of the map, front facing in.
func facade(piece: String, side: String, a0: float) -> float:
	var probe: Node3D = _scene(D + piece + ".gltf").instantiate()
	level_root.add_child(probe)
	var bx := _local_aabb(probe)
	probe.free()
	var min_x := bx.position.x
	var max_x := bx.end.x
	match side:
		"n": prop(D + piece + ".gltf", a0 - min_x, -P, 0.0, SY, "box")
		"s": prop(D + piece + ".gltf", a0 + max_x, P, PI, SY, "box")
		"e": prop(D + piece + ".gltf", P, a0 - min_x, -PI / 2.0, SY, "box")
		"w": prop(D + piece + ".gltf", -P, a0 + max_x, PI / 2.0, SY, "box")
	return max_x - min_x


# ---------------------------------------------------------------- the map
func _environment() -> void:
	var we := WorldEnvironment.new()
	we.name = "WorldEnvironment"
	var env := Environment.new()
	var sky := Sky.new()
	var sm := ProceduralSkyMaterial.new()
	sm.sky_top_color = Color(0.2, 0.25, 0.4)
	sm.sky_horizon_color = Color(0.95, 0.62, 0.4)
	sm.ground_horizon_color = Color(0.55, 0.42, 0.35)
	sm.ground_bottom_color = Color(0.15, 0.12, 0.1)
	sm.sun_angle_max = 20.0
	sm.sun_curve = 0.08
	sky.sky_material = sm
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.7
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.05
	env.ssao_enabled = true
	env.ssao_radius = 1.2
	env.ssao_intensity = 1.6
	env.glow_enabled = true
	env.glow_intensity = 0.6
	env.glow_bloom = 0.05
	env.fog_enabled = true
	env.fog_light_color = Color(0.78, 0.6, 0.5)
	env.fog_density = 0.006
	env.fog_sky_affect = 0.35
	env.volumetric_fog_enabled = true
	env.volumetric_fog_density = 0.008
	env.volumetric_fog_albedo = Color(0.85, 0.7, 0.6)
	env.adjustment_enabled = true
	env.adjustment_contrast = 1.06
	env.adjustment_saturation = 1.08
	ResourceSaver.save(env, "res://maps/downtown_env.tres")
	we.environment = load("res://maps/downtown_env.tres")
	_add(level_root, we)

	var sun := DirectionalLight3D.new()
	sun.name = "Sun"
	sun.light_color = Color(1.0, 0.76, 0.54)
	sun.light_energy = 1.5
	sun.shadow_enabled = true
	sun.shadow_bias = 0.04
	sun.directional_shadow_max_distance = 110.0
	_add(level_root, sun)
	sun.rotation_degrees = Vector3(-28, -125, 0)


func _build() -> void:
	# ground under everything + a solid floor to stand on
	var ground := MeshInstance3D.new()
	ground.name = "Ground"
	var pm := PlaneMesh.new()
	pm.size = Vector2(110, 110)
	ground.mesh = pm
	ground.material_override = _mat("asphalt")
	_add(geo, ground)
	ground.position.y = -0.02
	_collider(Transform3D(Basis(), Vector3(0, -0.5, 0)), Vector3(110, 1.0, 110), "Ground_col")

	# streets: a 4-lane crossroads, roads run out to the edges
	prop(D + "Street_4WayIntersection.gltf", 0, 0, 0, SY)
	for k in 5:
		var c := 12.33 + 3.0 + 6.0 * k
		for sg in [-1.0, 1.0]:
			prop(D + "Street_4Lane.gltf", sg * c, 0, 0, SY)
			prop(D + "Street_4Lane.gltf", 0, sg * c, PI / 2.0, SY)

	# raised blocks: sidewalk tiles you can stand on
	var tiles := Node3D.new()
	tiles.name = "Sidewalks"
	_add(geo, tiles)
	for sx in [-1.0, 1.0]:
		for sz in [-1.0, 1.0]:
			_curb_block(Vector3(sx * 25.5, 0, sz * 25.5), 39.0)
			for i in 9:
				for j in 9:
					var x := 10.5 + i * 3.0
					var z := 10.5 + j * 3.0
					if x < 12.33 + 1.5 and z < 12.33 + 1.5:
						continue
					prop(D + "Sidewalk_NoCurb_3m.gltf", sx * x, sz * z, 0, SY - 0.01, "", tiles)

	# the ring of tall buildings (they are also the map's walls)
	var a := -36.5
	a += facade("Building_Medium_2_001", "n", a)
	facade("Building_Small_1", "n", a)
	facade("Building_Large_2", "n", 14.36)
	a = 36.5
	facade("Building_Small_1", "s", a - 12.46)
	facade("Building_Medium_2_001", "s", a - 12.46 - 15.06)
	facade("Building_Large_2", "s", -35.0)
	facade("Building_Large_2", "e", -35.0)
	a = 9.2
	a += facade("Building_Small_1", "e", a)
	facade("Building_Medium_2_001", "e", a)
	a = -36.5
	a += facade("Building_Medium_2_001", "w", a)
	facade("Building_Small_1", "w", a)
	facade("Building_Large_2", "w", 14.36)
	# dead-end alleys behind the gaps, closed off with a brick wall
	box(11.7, 3.0, -P - 2.5, 5.4, 6.0, 0.6, "brick", "AlleyWall")
	box(-11.7, 3.0, P + 2.5, 5.4, 6.0, 0.6, "brick", "AlleyWall")
	box(P + 2.5, 3.0, -11.7, 0.6, 6.0, 5.4, "brick", "AlleyWall")
	box(-P - 2.5, 3.0, 11.7, 0.6, 6.0, 5.4, "brick", "AlleyWall")
	# invisible walls where the roads leave the map
	for s in [-1.0, 1.0]:
		_collider(Transform3D(Basis(), Vector3(0, 3, s * 41.5)), Vector3(16, 6, 1), "MapEdge")
		_collider(Transform3D(Basis(), Vector3(s * 41.5, 3, 0)), Vector3(1, 6, 16), "MapEdge")

	# shops you can go into
	shop(21, -21.5, 12, 10, 4.2, ["s", "w"])
	shop(-21.5, -21, 10, 12, 4.2, ["e", "s"])
	shop(-21, 21.5, 12, 10, 4.2, ["n", "e"])
	shop(21.5, 21, 10, 12, 4.2, ["n", "w"])

	var props := Node3D.new()
	props.name = "Props"
	_add(geo, props)
	var put := func(list: Array) -> void:
		for e in list:
			var nm: String = e[0]
			var path: String = (D + nm.substr(2) + ".gltf") if nm.begins_with("D:") else (PR + nm + ".gltf")
			var x: float = e[1]
			var z: float = e[2]
			var r: float = e[3] if e.size() > 3 else 0.0
			var solid: String = e[4] if e.size() > 4 else ""
			var yy := SY if (absf(x) > 6.0 and absf(z) > 6.0) else 0.0
			prop(path, x, z, r, yy, solid, props)
	# intersection
	put.call([["TrafficLight_2", 7.6, 7.6, 0.0, "pole"], ["TrafficLight_2", 7.6, -7.6, PI / 2, "pole"],
		["TrafficLight_2", -7.6, -7.6, PI, "pole"], ["TrafficLight_2", -7.6, 7.6, -PI / 2, "pole"]])
	for sxz in [[1, 1], [1, -1], [-1, 1], [-1, -1]]:
		var sx: float = sxz[0]
		var sz: float = sxz[1]
		put.call([["D:Prop_Bollard", sx * 10.6, sz * 7.2], ["D:Prop_Bollard", sx * 12, sz * 7.2],
			["D:Prop_Bollard", sx * 7.2, sz * 10.6], ["D:Prop_Bollard", sx * 7.2, sz * 12],
			["D:Prop_Planter_Single", sx * 16, sz * 11, 0.0, "box"], ["D:Prop_Planter_Single", sx * 11, sz * 16, 0.0, "box"]])
	# street lights along the sidewalks
	put.call([["StreetLights", -18, -7.6, 0.0, "pole"], ["StreetLights", 30, -7.6, 0.0, "pole"], ["StreetLights", 18, 7.6, PI, "pole"],
		["StreetLights", -30, 7.6, PI, "pole"], ["StreetLights", 7.6, -18, -PI / 2, "pole"], ["StreetLights", 7.6, 30, -PI / 2, "pole"],
		["StreetLights", -7.6, 18, PI / 2, "pole"], ["StreetLights", -7.6, -30, PI / 2, "pole"]])
	# wrecks and cover in the roads
	put.call([["Container_Red", -20, 2.4, 0.22, "box"], ["Container_Green", 2.2, 21, PI / 2 - 0.16, "box"],
		["Container_Green", 21, -2.6, -0.12, "box"], ["Container_Red", -2.4, -20.5, PI / 2 + 0.2, "box"],
		["TrafficBarrier_1", 4, 3.6, 0.5, "box"], ["TrafficBarrier_2", -3.8, -3.4, 0.4, "box"],
		["PlasticBarrier", 10.5, 3.2, PI / 2, "box"], ["PlasticBarrier", -10.5, -3.2, PI / 2, "box"],
		["PlasticBarrier", 3, -10.5, 0.0, "box"], ["PlasticBarrier", -3, 10.5, 0.0, "box"],
		["TrafficCone_1", 6.5, -1.5], ["TrafficCone_2", 7, 0.6], ["TrafficCone_1", -6.6, 1.4], ["TrafficCone_2", 1, 6.8], ["TrafficCone_1", -1.2, -6.7],
		["D:Prop_ManholeCover", 16, 2.5], ["D:Prop_ManholeCover", -2.5, 26], ["D:Prop_ManholeCover", -27, -2], ["D:Prop_ManholeCover", 3, -29],
		["D:Prop_Drain", 20, 5.6], ["D:Prop_Drain", -24, -5.6], ["D:Prop_Drain", 5.6, -24], ["D:Prop_Drain", -5.6, 24]])
	# barricades where the roads leave the map (gaps let the dead through)
	put.call([["Container_Green", -33.5, -3.2, PI / 2, "box"], ["TrafficBarrier_1", -33, 4.6, PI / 2, "box"],
		["Container_Red", 33.5, 3.2, PI / 2, "box"], ["TrafficBarrier_2", 33, -4.6, -PI / 2, "box"],
		["Container_Red", 3.2, -33.5, 0.0, "box"], ["TrafficBarrier_1", -4.6, -33, 0.0, "box"],
		["Container_Green", -3.2, 33.5, 0.0, "box"], ["TrafficBarrier_2", 4.6, 33, PI, "box"]])
	# sidewalk clutter
	put.call([["FireHydrant", -14, -7.4, PI, "box"], ["FireHydrant", 14, 7.4, 0.0, "box"], ["FireHydrant", 7.4, -14, -PI / 2, "box"], ["FireHydrant", -7.4, 14, PI / 2, "box"],
		["Couch", 12.8, -14.6, 0.4, "box"], ["Couch", -13.5, 13.4, -2.6, "box"],
		["D:Sidewalk_Planter", -27, -10.2, 0.0, "box"], ["D:Sidewalk_Planter", 27, 10.2, 0.0, "box"], ["D:Sidewalk_Planter", 10.2, 27, PI / 2, "box"], ["D:Sidewalk_Planter", -10.2, -27, PI / 2, "box"],
		["TrashBag_1", 12.6, -32.5], ["TrashBag_2", 11, -33.4, 1.0], ["TrashBag_1", -12.3, 32.6], ["TrashBag_2", 32.6, 12.2, 2.0], ["TrashBag_1", -32.5, -11.4],
		["Barrel", 10.4, -31.6, 0.0, "box"], ["Barrel", -10.6, 31.5, 0.0, "box"], ["Barrel", 31.4, 10.5, 0.0, "box"], ["Barrel", -31.5, -10.4, 0.0, "box"],
		["Barrel", 27.4, -14.6, 0.0, "box"], ["Barrel", 28.1, -14, 1.0, "box"], ["Wheels_Stack", -27.6, 14.8, 0.0, "box"], ["Pallet", 14.4, 28, 0.3], ["Pallet_Broken", -14.6, -28.2, 1.4],
		["CinderBlock", 15.2, -16.1], ["CinderBlock", -15.8, 16.3, 1.0]])

	# street lamps that really light up
	for l in [[-18, -5.1], [18, 5.1], [5.1, -18], [-5.1, 18]]:
		var o := OmniLight3D.new()
		o.name = "StreetLamp"
		o.light_color = Color(1.0, 0.8, 0.54)
		o.light_energy = 2.2
		o.omni_range = 9.0
		_add(level_root, o)
		o.position = Vector3(l[0], 6.0, l[1])


func _markers() -> void:
	var start := Marker3D.new()
	start.name = "PlayerStart"
	_add(level_root, start)
	start.position = Vector3(0, 0.2, 2.0)

	var spawns := Node3D.new()
	spawns.name = "ZombieSpawns"
	_add(level_root, spawns)
	var pts := [[0, -38.5], [0, 38.5], [-38.5, 0], [38.5, 0], [11.7, -36], [-11.7, 36], [36, -11.7], [-36, 11.7],
		[30, -30], [-30, -30], [30, 30], [-30, 30], [14, -26], [-26, -13], [-14, 26], [26, 14]]
	for i in pts.size():
		var m := Marker3D.new()
		m.name = "Spawn%d" % (i + 1)
		_add(spawns, m)
		var x: float = pts[i][0]
		var z: float = pts[i][1]
		m.position = Vector3(x, SY if (absf(x) > 6.0 and absf(z) > 6.0) else 0.0, z)

	# the gun upgrade machine, part of the solid level so zombies walk around it
	var press: Node3D = (load("res://scenes/gun_press.tscn") as PackedScene).instantiate()
	_add(geo, press)
	press.position = Vector3(18.5, SY, -16.2)
	press.rotation.y = 0.0

	# the machines that sell perks (places found with tools/place_perks.tscn)
	for e in [["skin", 16.15, 15.5, 270], ["trigger", -25.85, -17.5, 90], ["hands", 15.65, -24, 90],
			["wind", -17.5, 26.85, 0], ["legs", 8.63, 35, 270], ["pockets", 32.34, 11.5, 270]]:
		var m: PerkMachine = (load("res://scenes/perk_machine.tscn") as PackedScene).instantiate()
		m.name = "Perk_" + e[0]
		m.perk = e[0]
		_add(geo, m)
		m.position = Vector3(e[1], SY, e[2])
		m.rotation.y = deg_to_rad(e[3])

	# where the Mystery Box can be: one in each shop, against a side wall
	var boxes := Node3D.new()
	boxes.name = "BoxSpots"
	_add(level_root, boxes)
	var bl := [[26.25, -21.5, -PI / 2], [-25.75, -21.0, PI / 2], [-26.25, 21.5, PI / 2], [25.75, 21.0, -PI / 2]]
	for i in bl.size():
		var m := Marker3D.new()
		m.name = "Box%d" % (i + 1)
		_add(boxes, m)
		m.position = Vector3(bl[i][0], SY + 0.02, bl[i][1])
		m.rotation.y = bl[i][2]

	# wall-buys: [gun, price, x, z, facing angle]
	var buys := Node3D.new()
	buys.name = "WallBuys"
	_add(level_root, buys)
	var wb := load("res://scenes/wall_buy.tscn") as PackedScene
	var list := [["m870", 500, 24.5, -16.47, 0.0], ["mp5", 1000, -16.47, -25.0, PI / 2], ["ak47", 1200, -24.5, 16.47, PI],
		["m4", 1200, 16.47, 25.0, -PI / 2], ["svd", 1500, 21.0, -26.17 + 0.02, 0.0], ["aa12", 1750, -21.0, 26.17 - 0.02, PI]]
	# the interior ones sit on the inside face of the back wall
	list[4][3] = -21.5 - 5.0 + WALL + 0.03
	list[5][3] = 21.5 + 5.0 - WALL - 0.03
	for e in list:
		var w: Node3D = wb.instantiate()
		w.name = "WallBuy_" + e[0]
		w.set("weapon_id", e[0])
		w.set("cost", e[1])
		_add(buys, w)
		w.position = Vector3(e[2], SY + 1.45, e[3])
		w.rotation.y = e[4]
	# body armor and the plates that go in it
	var ab := load("res://scenes/armor_buy.tscn") as PackedScene
	for e in [["vest", "", 1000, -25.25, -14.97, 0.0], ["plate", "1", 250, -23.35, -14.97, 0.0], ["plate", "2", 250, 24.2, 14.97, PI]]:
		var w: Node3D = ab.instantiate()
		w.name = "ArmorBuy_" + e[0] + e[1]
		w.set("item", e[0])
		w.set("cost", e[2])
		_add(buys, w)
		w.position = Vector3(e[3], SY + 1.45, e[4])
		w.rotation.y = e[5]


func _bake_nav() -> void:
	var nm := NavigationMesh.new()
	nm.geometry_parsed_geometry_type = NavigationMesh.PARSED_GEOMETRY_STATIC_COLLIDERS
	nm.geometry_collision_mask = 1
	nm.geometry_source_geometry_mode = NavigationMesh.SOURCE_GEOMETRY_ROOT_NODE_CHILDREN
	nm.agent_radius = 0.5
	nm.agent_height = 1.8
	nm.agent_max_climb = 0.3
	nm.agent_max_slope = 40.0
	nm.cell_size = 0.25
	nm.cell_height = 0.05
	nm.filter_baking_aabb = AABB(Vector3(-42, -1, -42), Vector3(84, 8, 84))
	var src := NavigationMeshSourceGeometryData3D.new()
	NavigationServer3D.parse_source_geometry_data(nm, src, geo)
	NavigationServer3D.bake_from_source_geometry_data(nm, src)
	print("navmesh polygons: ", nm.get_polygon_count())
	ResourceSaver.save(nm, "res://maps/downtown_nav.res")
	geo.navigation_mesh = load("res://maps/downtown_nav.res")
