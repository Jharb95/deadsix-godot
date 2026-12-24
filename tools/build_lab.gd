extends SceneTree
## Builds maps/lab_zeta.tscn from the Modular Sci-Fi MegaKit, on a grid of 4 m cells.
##     godot --path . -s res://tools/build_lab.gd
##
##   #  solid rock (walls)
##   .  lab floor
##   c  sealed side room: zombies rise in here and climb out through vent windows

const K := "res://assets/lab/"
const CELL := 4.0
const WH := 5.0                # wall height (ceiling)
const LAB := [
	"#################",
	"#cc#.........#cc#",
	"#cc#.##.#.##.#cc#",
	"##.#.##...##.#.##",
	"#......#.#......#",
	"#.###..#.#..###.#",
	"#.#c#.......#c#.#",
	"#.....##.##.....#",
	"##.##.#...#.##.##",
	"#.....##.##.....#",
	"#.#c#.......#c#.#",
	"#.###..#.#..###.#",
	"#......#.#......#",
	"##.#.##...##.#.##",
	"#cc#.##.#.##.#cc#",
	"#cc#.........#cc#",
	"#################",
]
const LN := 17
const HALF := LN * CELL / 2.0
## [dr, dc, rotation that turns the kit's -X wall to face that side]
const SIDES := [[0, -1, 0.0], [0, 1, PI], [-1, 0, -PI / 2.0], [1, 0, PI / 2.0]]

var level_root: Node3D
var geo: NavigationRegion3D
var _scenes := {}
var _flat_edges := []          # walls with a flat face (for wall-buys / the box)


func _initialize() -> void:
	process_frame.connect(_go, CONNECT_ONE_SHOT)


func _go() -> void:
	level_root = Node3D.new()
	level_root.name = "LabZeta"
	get_root().add_child(level_root)
	level_root.set_meta("minimap_center", Vector3.ZERO)
	level_root.set_meta("minimap_size", LN * CELL + 2.0)
	geo = NavigationRegion3D.new()
	geo.name = "Level"
	_add(level_root, geo)
	_environment()
	_build()
	_markers()
	_bake_nav()
	var packed := PackedScene.new()
	var err := packed.pack(level_root)
	if err == OK:
		err = ResourceSaver.save(packed, "res://maps/lab_zeta.tscn")
	print("saved maps/lab_zeta.tscn: ", error_string(err))
	quit()


# ---------------------------------------------------------------- helpers
func cx(c: int) -> float:
	return c * CELL - HALF + CELL / 2.0


func at(r: int, c: int) -> String:
	if r < 0 or c < 0 or r >= LN or c >= LN:
		return "#"
	return LAB[r][c]


func hsh(r: int, c: int) -> int:
	return absi((r * 73856093) ^ (c * 19349663))


func _add(parent: Node, n: Node) -> Node:
	parent.add_child(n)
	n.owner = level_root
	return n


func prop(name: String, x: float, z: float, rot := 0.0, y := 0.0, parent: Node = null, ceiling := false) -> Node3D:
	if not _scenes.has(name):
		_scenes[name] = load(K + name + ".gltf")
	var inst: Node3D = _scenes[name].instantiate()
	inst.name = name
	_add(parent if parent else geo, inst)
	inst.position = Vector3(x, y, z)
	inst.rotation.y = rot
	if ceiling:
		inst.rotation.x = PI           # upside down
		_set_layers(inst, 8)            # hidden from the minimap photo
	return inst


func _set_layers(n: Node, layers: int) -> void:
	if n is VisualInstance3D:
		(n as VisualInstance3D).layers = layers
	if n is GeometryInstance3D:
		(n as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	for c in n.get_children():
		_set_layers(c, layers)


## Invisible solid box from y0 up to y0 + h.
func solid(x: float, z: float, sx: float, sz: float, h: float, y0 := 0.0, nm := "Wall") -> void:
	var body := StaticBody3D.new()
	body.name = nm
	_add(geo, body)
	body.position = Vector3(x, y0 + h / 2.0, z)
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(sx, h, sz)
	cs.shape = bs
	_add(body, cs)


func _box_collider_for(inst: Node3D) -> void:
	var box := AABB()
	var first := true
	for m in inst.find_children("*", "MeshInstance3D", true, false):
		var mi := m as MeshInstance3D
		var b := (inst.global_transform.affine_inverse() * mi.global_transform) * mi.get_aabb()
		box = b if first else box.merge(b)
		first = false
	var body := StaticBody3D.new()
	body.name = inst.name + "_col"
	_add(geo, body)
	body.global_transform = inst.global_transform * Transform3D(Basis(), box.get_center())
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = box.size
	cs.shape = bs
	_add(body, cs)


# ---------------------------------------------------------------- environment
func _environment() -> void:
	var we := WorldEnvironment.new()
	we.name = "WorldEnvironment"
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0.02, 0.03, 0.05)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.55, 0.65, 0.85)
	env.ambient_light_energy = 0.85
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.1
	env.ssao_enabled = true
	env.ssao_radius = 1.0
	env.ssao_intensity = 1.8
	env.glow_enabled = true
	env.glow_intensity = 0.9
	env.glow_bloom = 0.08
	env.fog_enabled = true
	env.fog_light_color = Color(0.05, 0.08, 0.12)
	env.fog_density = 0.015
	env.volumetric_fog_enabled = true
	env.volumetric_fog_density = 0.01
	env.volumetric_fog_albedo = Color(0.6, 0.75, 1.0)
	env.adjustment_enabled = true
	env.adjustment_contrast = 1.08
	env.adjustment_saturation = 1.05
	ResourceSaver.save(env, "res://maps/lab_zeta_env.tres")
	we.environment = load("res://maps/lab_zeta_env.tres")
	_add(level_root, we)
	# a weak, shadowless "sun" so the lab isn't pitch black between lamps
	var sun := DirectionalLight3D.new()
	sun.name = "Sun"
	sun.light_color = Color(0.8, 0.88, 1.0)
	sun.light_energy = 0.4
	sun.shadow_enabled = false
	_add(level_root, sun)
	sun.rotation_degrees = Vector3(-60, 30, 0)
	var lamps := [[0, 0, Color(0.56, 0.85, 1.0)], [-22, -18, Color(0.5, 0.69, 1.0)], [18, 18, Color(0.5, 0.69, 1.0)],
		[18, -18, Color(1.0, 0.54, 0.42)], [-22, 18, Color(1.0, 0.54, 0.42)], [0, -30, Color(0.56, 0.85, 1.0)], [0, 30, Color(0.56, 0.85, 1.0)],
		[-26, 0, Color(0.56, 0.85, 1.0)], [26, 0, Color(0.56, 0.85, 1.0)]]
	for l in lamps:
		var o := OmniLight3D.new()
		o.name = "Lamp"
		o.light_color = l[2]
		o.light_energy = 2.4
		o.omni_range = 13.0
		o.shadow_enabled = true
		_add(level_root, o)
		o.position = Vector3(l[0], 4.3, l[1])


# ---------------------------------------------------------------- the lab
func _build() -> void:
	# one flat floor to stand on (the pieces are just looks)
	solid(0, 0, LN * CELL + 4, LN * CELL + 4, 1.0, -1.0, "Floor_col")
	var vents := Node3D.new()
	vents.name = "VentLinks"
	_add(level_root, vents)
	for r in LN:
		for c in LN:
			var t := at(r, c)
			if t == "#":
				continue
			var x := cx(c)
			var z := cx(r)
			var h := hsh(r, c)
			var closet := t == "c"
			var open_sides := 0
			for s in SIDES:
				if at(r + s[0], c + s[1]) != "#":
					open_sides += 1
			var floors: Array = ["Platform_Simple"] if closet else (["Platform_Squares", "Platform_DarkPlates", "Platform_Squares"] if open_sides >= 3 else ["Platform_Metal2", "Platform_CenterPlate"])
			prop(floors[h % floors.size()], x, z, (h % 4) * PI / 2.0)
			prop("Platform_Simple", x, z, 0, WH, null, true)
			for s in SIDES:
				var dr: int = s[0]
				var dc: int = s[1]
				var rot: float = s[2]
				var n := at(r + dr, c + dc)
				var ex := x + dc * CELL / 2.0
				var ez := z + dr * CELL / 2.0
				var nx := -dc
				var nz := -dr
				var along_x := dr != 0
				if n == "#":
					var k := (h >> (dr + 2 * dc + 3)) % 6
					var look := "WallBand_Straight" if k < 2 else ("WallAstra_Straight" if k < 4 else ("WallWindow_Straight" if k < 5 else "WallAstra_Straight_Window"))
					if not closet and _wants_flat(r, c, dr, dc):
						look = "WallBand_Straight"
					prop(look, x, z, rot)
					prop(["TopCables_Straight", "TopPlastic_Straight", "TopSimple_Straight"][k % 3], x, z, rot)
					var inset := 0.5 if look.begins_with("WallAstra") else 0.25
					var t0 := 0.3
					var th := t0 + inset
					var mid := -t0 / 2.0 + inset / 2.0
					solid(ex + nx * mid, ez + nz * mid, (CELL + 0.6) if along_x else th, th if along_x else (CELL + 0.6), WH)
					if look == "WallBand_Straight" and not closet:
						_flat_edges.append({"r": r, "c": c, "x": ex + nx * 0.22, "z": ez + nz * 0.22, "nx": nx, "nz": nz})
				elif (n == "c") != closet and not closet:
					# vent window between a sealed room and the lab: a 1 m sill the dead climb over
					prop("ShortWall_MetalPlates_Straight", x, z, rot)
					prop("ShortWall_MetalPlates_Straight", x + dc * CELL, z + dr * CELL, rot + PI)
					prop("TopSimple_Straight", x, z, rot)
					prop("TopSimple_Straight", x + dc * CELL, z + dr * CELL, rot + PI)
					solid(ex, ez, (CELL + 0.6) if along_x else 0.4, 0.4 if along_x else (CELL + 0.6), 1.0, 0.0, "VentSill")
					solid(ex, ez, (CELL + 0.6) if along_x else 0.4, 0.4 if along_x else (CELL + 0.6), WH - 3.0, 3.0, "VentTop")
					# the climb: from inside the sealed room, over the sill, into the lab
					var link := NavigationLink3D.new()
					link.name = "Vent"
					link.bidirectional = false
					_add(vents, link)
					link.global_position = Vector3(ex, 0, ez)
					link.start_position = Vector3(-nx * 1.1, 0, -nz * 1.1)   # closet side
					link.end_position = Vector3(nx * 1.1, 0, nz * 1.1)       # lab side
			if closet:
				prop("Prop_Vent_Big", x, z, (h % 2) * PI / 2.0, 0.01)
	# columns hide the seams where walls meet
	for r in LN + 1:
		for c in LN + 1:
			var q := [at(r - 1, c - 1) == "#", at(r - 1, c) == "#", at(r, c - 1) == "#", at(r, c) == "#"]
			var n := q.count(true)
			if n == 0 or n == 4:
				continue
			if n == 2 and ((q[0] and q[1]) or (q[2] and q[3]) or (q[0] and q[2]) or (q[1] and q[3])):
				continue
			var x := c * CELL - HALF
			var z := r * CELL - HALF
			prop("Column_Simple", x, z)
			solid(x, z, 0.6, 0.6, WH, 0.0, "Column")
	# the hub (sunk a little so its top is level with the floor: nothing to trip on)
	prop("Platform_Round1", 0, 0, 0, -0.12)
	prop("Decal_Logo", 0, 0, 0, 0.03)
	# clutter
	var put := func(n: String, r: int, c: int, ox: float, oz: float, rot := 0.0, solid_box := true) -> void:
		if at(r, c) == "#":
			return
		var inst := prop(n, cx(c) + ox, cx(r) + oz, rot)
		if solid_box:
			_box_collider_for(inst)
	put.call("Prop_Crate4", 4, 1, -1.1, -1.1, 0.3); put.call("Prop_Crate3", 4, 1, 0.2, -1.3, 0.8)
	put.call("Prop_Crate4", 12, 15, 1.1, 1.1, -0.3); put.call("Prop_Crate3", 12, 15, -0.2, 1.3, 0.4)
	put.call("Prop_Crate4", 4, 15, 1.1, -1.1, 1.1); put.call("Prop_Crate4", 12, 1, -1.1, 1.1, 0.6)
	put.call("Prop_Barrel_Large", 1, 4, -1.3, -1.3); put.call("Prop_Barrel_Large", 1, 4, -0.6, -1.4)
	put.call("Prop_Barrel_Large", 15, 12, 1.3, 1.3); put.call("Prop_Barrel_Large", 15, 12, 0.6, 1.4)
	put.call("Prop_Chest", 7, 1, -1.2, 0, PI / 2.0); put.call("Prop_Chest", 9, 15, 1.2, 0, -PI / 2.0)
	put.call("Prop_Computer", 1, 8, 0, -1.4, 0); put.call("Prop_Computer", 15, 8, 0, 1.4, PI)
	put.call("Prop_Computer", 4, 8, 0, -1.4, 0); put.call("Prop_Computer", 12, 8, 0, 1.4, PI)
	put.call("Prop_Fan_Small", 5, 5, 0.6, 0.6, 0, false); put.call("Prop_Fan_Small", 11, 11, -0.6, -0.6, 0, false)
	put.call("Prop_Crate4", 6, 6, 1.2, -1.2, 0.2); put.call("Prop_Crate4", 10, 10, -1.2, 1.2, 0.9)
	for rc in [[4, 4], [4, 12], [12, 4], [12, 12], [1, 6], [1, 10], [15, 6], [15, 10], [7, 3], [9, 13]]:
		put.call("Prop_Light_Floor", rc[0], rc[1], 0, 0, 0.0 if (rc[0] + rc[1]) % 2 else PI / 2.0, false)


## Edges kept flat on purpose so a wall-buy or the box can go there.
const FLAT := [[7, 2, -1, 0], [9, 14, 1, 0], [3, 9, 0, 1], [13, 7, 0, -1],
	[1, 4, -1, 0], [4, 15, 0, 1], [12, 1, 0, -1], [15, 12, 1, 0], [1, 12, 0, 1], [6, 11, 0, 1],
	[9, 4, -1, 0], [9, 4, 1, 0], [4, 12, 1, 0]]


func _wants_flat(r: int, c: int, dr: int, dc: int) -> bool:
	for f in FLAT:
		if f[0] == r and f[1] == c and f[2] == dr and f[3] == dc:
			return true
	return false


func _edge(r: int, c: int, dr: int, dc: int) -> Dictionary:
	for e in _flat_edges:
		if e.r == r and e.c == c and e.nx == -dc and e.nz == -dr:
			return e
	return {}


func _markers() -> void:
	var start := Marker3D.new()
	start.name = "PlayerStart"
	_add(level_root, start)
	start.position = Vector3(0, 0.1, 2.0)

	# zombies rise inside the sealed rooms
	var spawns := Node3D.new()
	spawns.name = "ZombieSpawns"
	_add(level_root, spawns)
	var i := 0
	for r in LN:
		for c in LN:
			if at(r, c) == "c":
				i += 1
				var m := Marker3D.new()
				m.name = "Spawn%d" % i
				_add(spawns, m)
				m.position = Vector3(cx(c), 0.05, cx(r))

	# the gun upgrade machine, part of the solid level so zombies walk around it
	var press: Node3D = (load("res://scenes/gun_press.tscn") as PackedScene).instantiate()
	_add(geo, press)
	press.position = Vector3(5.2, 0, 0)
	press.rotation.y = -PI / 2

	# the machines that sell perks (places found with tools/place_perks.tscn)
	for e in [["skin", 2.5, -6.85, 180],
			["wind", -1.4, 16, 90], ["hands", 17.4, -24, 270], ["trigger", -21.5, -17.15, 0], ["legs", 28, 2.85, 0], ["pockets", -27, 17.4, 180]]:
		var m: PerkMachine = (load("res://scenes/perk_machine.tscn") as PackedScene).instantiate()
		m.name = "Perk_" + e[0]
		m.perk = e[0]
		_add(geo, m)
		m.position = Vector3(e[1], 0, e[2])
		m.rotation.y = deg_to_rad(e[3])

	# Mystery Box spots: [row, col, side row, side col]
	var boxes := Node3D.new()
	boxes.name = "BoxSpots"
	_add(level_root, boxes)
	var bi := 0
	for f in [[7, 2, -1, 0], [9, 14, 1, 0], [3, 9, 0, 1], [13, 7, 0, -1]]:
		var e := _edge(f[0], f[1], f[2], f[3])
		if e.is_empty():
			print("no flat wall for box at ", f)
			continue
		bi += 1
		var m := Marker3D.new()
		m.name = "Box%d" % bi
		_add(boxes, m)
		m.position = Vector3(e.x + e.nx * 0.42, 0.02, e.z + e.nz * 0.42)
		m.rotation.y = atan2(e.nx, e.nz)

	# wall-buys
	var buys := Node3D.new()
	buys.name = "WallBuys"
	_add(level_root, buys)
	var wb := load("res://scenes/wall_buy.tscn") as PackedScene
	var list := [["m870", 500, [1, 4, -1, 0]], ["mp5", 1000, [4, 15, 0, 1]], ["ak47", 1200, [12, 1, 0, -1]],
		["m4", 1200, [15, 12, 1, 0]], ["svd", 1500, [1, 12, 0, 1]], ["aa12", 1750, [6, 11, 0, 1]]]
	for it in list:
		var f: Array = it[2]
		var e := _edge(f[0], f[1], f[2], f[3])
		if e.is_empty():
			print("no flat wall for ", it[0])
			continue
		var w: Node3D = wb.instantiate()
		w.name = "WallBuy_" + it[0]
		w.set("weapon_id", it[0])
		w.set("cost", it[1])
		_add(buys, w)
		w.position = Vector3(e.x + e.nx * 0.03, 1.45, e.z + e.nz * 0.03)
		w.rotation.y = atan2(e.nx, e.nz)
	# body armor and the plates that go in it
	var ab := load("res://scenes/armor_buy.tscn") as PackedScene
	for it in [["vest", "", 1000, [9, 4, -1, 0]], ["plate", "1", 250, [9, 4, 1, 0]], ["plate", "2", 250, [4, 12, 1, 0]]]:
		var f: Array = it[3]
		var e := _edge(f[0], f[1], f[2], f[3])
		if e.is_empty():
			print("no flat wall for ", it[0])
			continue
		var w: Node3D = ab.instantiate()
		w.name = "ArmorBuy_" + it[0] + it[1]
		w.set("item", it[0])
		w.set("cost", it[2])
		_add(buys, w)
		w.position = Vector3(e.x + e.nx * 0.03, 1.45, e.z + e.nz * 0.03)
		w.rotation.y = atan2(e.nx, e.nz)


func _bake_nav() -> void:
	var nm := NavigationMesh.new()
	nm.geometry_parsed_geometry_type = NavigationMesh.PARSED_GEOMETRY_STATIC_COLLIDERS
	nm.geometry_collision_mask = 1
	nm.geometry_source_geometry_mode = NavigationMesh.SOURCE_GEOMETRY_ROOT_NODE_CHILDREN
	nm.agent_radius = 0.5
	nm.agent_height = 1.8
	nm.agent_max_climb = 0.3
	nm.cell_size = 0.25
	nm.cell_height = 0.05
	nm.filter_baking_aabb = AABB(Vector3(-HALF, -0.5, -HALF), Vector3(HALF * 2, 4, HALF * 2))
	var src := NavigationMeshSourceGeometryData3D.new()
	NavigationServer3D.parse_source_geometry_data(nm, src, geo)
	NavigationServer3D.bake_from_source_geometry_data(nm, src)
	print("navmesh polygons: ", nm.get_polygon_count())
	ResourceSaver.save(nm, "res://maps/lab_zeta_nav.res")
	geo.navigation_mesh = load("res://maps/lab_zeta_nav.res")
