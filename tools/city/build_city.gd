extends SceneTree
## Builds maps/city.scn. See tools/city/README.md.
##     godot --headless --path . -s res://tools/city/build_city.gd [-- outside]     outside: no rooms, for a quick look

const FOLDER := "res://maps/city/meshes"

var city: Node3D
var geo: NavigationRegion3D
var kit: RefCounted = load("res://tools/city/kit.gd").new()
var facade: RefCounted = load("res://tools/city/facade.gd").new()
var ground: RefCounted = load("res://tools/city/ground.gd").new()
var props: RefCounted = load("res://tools/city/props.gd").new()
var rooms: RefCounted
var plan: Dictionary


func _initialize() -> void:
	process_frame.connect(_go, CONNECT_ONE_SHOT)


func _go() -> void:
	var quick := "outside" in OS.get_cmdline_user_args()
	var start := Time.get_ticks_msec()
	plan = JSON.parse_string(FileAccess.get_file_as_string("res://tools/city/layout.json"))
	for b: Dictionary in plan["buildings"]:
		b["enter"] = int(b["enter"])
		b["floors"] = int(b["floors"])
	city = Node3D.new()
	city.name = "City"
	get_root().add_child(city)
	for n in ["Look", "Lamps"]:
		_child(city, Node3D.new(), n)
	geo = _child(city, NavigationRegion3D.new(), "Level") as NavigationRegion3D
	kit.root = city
	kit.geo = geo
	kit.rng.seed = 2026
	DirAccess.make_dir_recursive_absolute(FOLDER)
	for f in DirAccess.get_files_at(FOLDER):
		DirAccess.remove_absolute(FOLDER + "/" + f)
	props.setup(kit)
	kit.sizes = props.SIZE
	facade.setup(kit, plan["buildings"])
	ground.setup(kit, facade, plan)
	_environment()
	ground.build()
	print("ground ", Time.get_ticks_msec() - start)
	if not quick:
		rooms = load("res://tools/city/rooms.gd").new()
		var over: RefCounted = load("res://tools/city/look_over.gd").new()
		over.kit = kit
		rooms.over = over
		facade.over = over
		rooms.setup(kit, facade, props, ground, plan)
	var dice := {}
	for b: Dictionary in plan["buildings"]:
		_dice(b["name"], plan, dice)
		kit.enter(facade.frame_of(b))
		kit.body(b["name"])
		if (b["enter"] > 0 or b["look"] in ["deck", "frame"]) and not quick:
			rooms.over.start(b["name"])
			rooms.build(b)
			rooms.hang_doors()
			rooms.over.finish()
		elif not b["look"] in ["deck", "frame"]:
			b["enter"] = 0
			facade.build(b, facade.plain_front(b) if not b.has("edge") else {})
	print("buildings ", Time.get_ticks_msec() - start)
	kit.enter(Transform3D())
	_dice("outside", plan, dice)
	FileAccess.open("user://city_dice.json", FileAccess.WRITE).store_string(JSON.stringify(dice))
	FileAccess.open("user://city_doors.json", FileAccess.WRITE).store_string(JSON.stringify(kit.doors))
	if not quick:
		rooms.outside()
		props.spares()
	kit.finish(FOLDER)
	print("meshes ", Time.get_ticks_msec() - start, "  triangles drawn once: ", kit.tris)
	if not kit.occluders.is_empty():
		var o := OccluderInstance3D.new()
		var a := ArrayOccluder3D.new()
		var idx := PackedInt32Array()
		for i in kit.occluders.size():
			idx.append(i)
		a.set_arrays(kit.occluders, idx)
		o.occluder = a
		_child(city, o, "Occluder")
	if not quick:
		await physics_frame
		await physics_frame
		var spots: RefCounted = load("res://tools/city/markers.gd").new()
		var police: Dictionary = plan["buildings"].filter(func(q): return q["name"] == "police")[0]
		spots.navigation(city, geo, facade.frame_of(police) * Vector3(0, 0, police["d"] / 2 + 8.0))
		spots.place(plan, rooms.loot, rooms.cops, rooms.places)
		print("navigation ", Time.get_ticks_msec() - start)
	city.set_meta("minimap_center", Vector3.ZERO)
	city.set_meta("minimap_size", 480.0)
	city.set_meta("view", 420.0)
	city.set_script(load("res://maps/city/city.gd"))
	var packed := PackedScene.new()
	var err := packed.pack(city)
	if err == OK:
		err = ResourceSaver.save(packed, "res://maps/city.scn", ResourceSaver.FLAG_COMPRESS)
	print("saved maps/city.scn: ", error_string(err), "  ", Time.get_ticks_msec() - start, " ms")
	quit()


## All buildings share the dice, so taking one out would change everything after it. layout.json can say how they lay (place_dealership.py).
func _dice(at: String, plan: Dictionary, seen: Dictionary) -> void:
	if plan.has("dice") and plan["dice"].has(at):
		kit.rng.state = int(plan["dice"][at][0])
		if rooms:
			rooms._shop = int(plan["dice"][at][1])
	seen[at] = [str(kit.rng.state), rooms._shop if rooms else 0]


func _child(parent: Node, n: Node, name: String) -> Node:
	n.name = name
	parent.add_child(n)
	n.owner = city
	return n


func _environment() -> void:
	var moon := Vector3(0.45, 0.62, 0.64).normalized()      # where the moon stands
	var sky := ShaderMaterial.new()
	sky.shader = load("res://maps/city/city_sky.gdshader")
	sky.set_shader_parameter("sky_tex", load("res://assets/city/surfaces/sky.jpg"))
	sky.set_shader_parameter("moon_dir", moon)
	var s := Sky.new()
	s.sky_material = sky
	s.radiance_size = Sky.RADIANCE_SIZE_256
	var e := Environment.new()
	e.background_mode = Environment.BG_SKY
	e.sky = s
	e.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	e.ambient_light_energy = 1.0
	e.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	e.tonemap_mode = Environment.TONE_MAPPER_AGX
	e.tonemap_exposure = 1.25
	e.ssao_enabled = true
	e.ssao_radius = 1.0
	e.ssao_intensity = 1.6
	e.glow_enabled = true
	e.glow_intensity = 0.5
	e.glow_bloom = 0.03
	e.glow_hdr_threshold = 1.1
	e.fog_enabled = true
	e.fog_light_color = Color(0.13, 0.18, 0.32)
	e.fog_density = 0.0028
	e.fog_sky_affect = 0.0
	e.volumetric_fog_enabled = true
	e.volumetric_fog_density = 0.006
	e.volumetric_fog_albedo = Color(0.8, 0.85, 1.0)
	e.volumetric_fog_ambient_inject = 0.15
	e.volumetric_fog_length = 80.0
	ResourceSaver.save(e, "res://maps/city/city_env.tres")
	var w := WorldEnvironment.new()
	w.environment = load("res://maps/city/city_env.tres")
	_child(city, w, "WorldEnvironment")
	var l := DirectionalLight3D.new()
	l.light_color = Color(0.62, 0.74, 1.0)
	l.light_energy = 0.32
	l.shadow_enabled = true
	l.shadow_bias = 0.04
	l.directional_shadow_max_distance = 130.0
	l.sky_mode = DirectionalLight3D.SKY_MODE_LIGHT_ONLY
	_child(city, l, "Sun")
	l.look_at_from_position(moon, Vector3.ZERO)

