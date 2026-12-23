class_name LevelMap
extends Node3D
## Turns a map from the level builder into a map the game can play: the same nodes as
## Downtown (Level, ZombieSpawns, BoxSpots, WallBuys, PlayerStart), plus the walkable
## ground the zombies use.

const EDGE_H := 6.0            # the brick wall around every map

## The skies you can pick. Colors: sky above, sky at the horizon, fog, sun.
const SKIES := {
	"sunset": {"name": "Sunset", "top": Color(0.2, 0.25, 0.4), "low": Color(0.95, 0.62, 0.4), "fog": Color(0.78, 0.6, 0.5),
		"sun": Color(1.0, 0.76, 0.54), "power": 1.5, "angle": Vector3(-28, -125, 0), "ambient": 0.7, "thick": 0.006},
	"day": {"name": "Daytime", "top": Color(0.22, 0.42, 0.75), "low": Color(0.72, 0.8, 0.88), "fog": Color(0.7, 0.76, 0.82),
		"sun": Color(1.0, 0.95, 0.86), "power": 1.8, "angle": Vector3(-52, -60, 0), "ambient": 0.8, "thick": 0.003},
	"fog": {"name": "Foggy", "top": Color(0.42, 0.45, 0.48), "low": Color(0.6, 0.62, 0.63), "fog": Color(0.55, 0.58, 0.6),
		"sun": Color(0.9, 0.93, 1.0), "power": 0.5, "angle": Vector3(-50, 40, 0), "ambient": 0.75, "thick": 0.045},
	"night": {"name": "Night", "top": Color(0.03, 0.04, 0.1), "low": Color(0.12, 0.15, 0.27), "fog": Color(0.07, 0.09, 0.16),
		"sun": Color(0.6, 0.7, 1.0), "power": 0.45, "angle": Vector3(-45, 150, 0), "ambient": 0.9, "thick": 0.01},
	"blood": {"name": "Blood red", "top": Color(0.16, 0.02, 0.03), "low": Color(0.75, 0.16, 0.08), "fog": Color(0.42, 0.1, 0.07),
		"sun": Color(1.0, 0.4, 0.25), "power": 1.1, "angle": Vector3(-20, -100, 0), "ambient": 0.8, "thick": 0.014},
}

var data: Dictionary
var check_only := false        # only looking for problems: skip the sky and the lights
var problems: Array[String] = []   # what's wrong, in plain words
var bad_items: Array[int] = []     # and which pieces, as numbers in data["items"]

var geo: NavigationRegion3D


func _init(p_data: Dictionary, p_check_only := false) -> void:
	data = p_data
	check_only = p_check_only
	name = "CustomMap"
	set_meta("minimap_center", Vector3.ZERO)
	set_meta("minimap_size", data["size"] + 4.0)


func _ready() -> void:
	geo = NavigationRegion3D.new()
	geo.name = "Level"
	add_child(geo)
	if not check_only:
		var we := WorldEnvironment.new()
		we.name = "WorldEnvironment"
		we.environment = sky(data["sky"])
		add_child(we)
		add_child(sun(data["sky"]))
	ground(geo, data["size"], data["ground"])
	var start := _holder(Marker3D.new(), "PlayerStart")
	start.position.y = 0.2
	var spawns := _holder(Node3D.new(), "ZombieSpawns")
	var boxes := _holder(Node3D.new(), "BoxSpots")
	var buys := _holder(Node3D.new(), "WallBuys")
	for i in data["items"].size():
		var it: Dictionary = data["items"][i]
		var at := Transform3D(Basis(Vector3.UP, deg_to_rad(it["r"])), Vector3(it["x"], it["y"], it["z"]))
		var n: Node3D
		match it["p"]:
			"start":
				n = start
				at.origin.y += 0.2
			"spawn":
				n = Marker3D.new()
				spawns.add_child(n)
			"box":
				n = Marker3D.new()
				at.origin.y += 0.02
				boxes.add_child(n)
			_:
				n = LevelPieces.make(it["p"], LevelPieces.Mode.GAME, it.get("c", -1))
				(buys if LevelPieces.info(it["p"]).has("cost") else geo).add_child(n)
		n.transform = at
		n.set_meta("item", i)
	geo.navigation_mesh = _bake()
	_check(start, spawns, boxes, buys)


func _holder(n: Node3D, nm: String) -> Node3D:
	n.name = nm
	add_child(n)
	return n


# ---------------------------------------------------------------- sky and ground (the builder uses these too)
static func sky(id: String) -> Environment:
	var s: Dictionary = SKIES[id]
	var env: Environment = load("res://maps/downtown_env.tres").duplicate()
	var sm := ProceduralSkyMaterial.new()
	sm.sky_top_color = s["top"]
	sm.sky_horizon_color = s["low"]
	sm.ground_horizon_color = (s["low"] as Color).darkened(0.4)
	sm.ground_bottom_color = (s["top"] as Color).darkened(0.5)
	sm.sun_angle_max = 20.0
	sm.sun_curve = 0.08
	env.sky = Sky.new()
	env.sky.sky_material = sm
	env.ambient_light_energy = s["ambient"]
	env.fog_light_color = s["fog"]
	env.fog_density = s["thick"]
	env.volumetric_fog_albedo = s["fog"]
	return env


static func sun(id: String) -> DirectionalLight3D:
	var s: Dictionary = SKIES[id]
	var l := DirectionalLight3D.new()
	l.name = "Sun"
	l.light_color = s["sun"]
	l.light_energy = s["power"]
	l.shadow_enabled = true
	l.shadow_bias = 0.04
	l.directional_shadow_max_distance = 110.0
	l.rotation_degrees = s["angle"]
	return l


## The floor and the wall around the map.
static func ground(parent: Node3D, size: float, kind: String) -> void:
	var mi := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2.ONE * (size + 1.2)
	mi.mesh = pm
	mi.material_override = LevelPieces.material(kind)
	parent.add_child(mi)
	var floor_body := LevelPieces._solid(parent, Vector3(0, -0.5, 0), Vector3(size + 4, 1, size + 4), {})
	floor_body.collision_layer |= LevelPieces.STAND
	var off := size / 2.0 + 0.3
	var edge := {"make": "wall", "mat": "brick"}
	for s in [-1.0, 1.0]:
		LevelPieces._box(parent, LevelPieces.Mode.GAME, edge, Vector3(0, EDGE_H / 2, s * off), Vector3(size + 1.2, EDGE_H, 0.6))
		LevelPieces._box(parent, LevelPieces.Mode.GAME, edge, Vector3(s * off, EDGE_H / 2, 0), Vector3(0.6, EDGE_H, size))


# ---------------------------------------------------------------- where zombies can walk
func _bake() -> NavigationMesh:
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
	var half: float = data["size"] / 2.0
	nm.filter_baking_aabb = AABB(Vector3(-half, -1, -half), Vector3(half * 2, 14, half * 2))
	var src := NavigationMeshSourceGeometryData3D.new()
	NavigationServer3D.parse_source_geometry_data(nm, src, geo)
	NavigationServer3D.bake_from_source_geometry_data(nm, src)
	return nm


## A zombie that can't reach you would keep the round from ever ending, so spawns that are
## walled in are left out. With none left, zombies come up around the player start instead.
func _check(start: Node3D, spawns: Node3D, boxes: Node3D, buys: Node3D) -> void:
	# a private copy of the walkable ground, ready to ask right now
	var nav := NavigationServer3D.map_create()
	NavigationServer3D.map_set_use_async_iterations(nav, false)
	NavigationServer3D.map_set_cell_size(nav, 0.25)
	NavigationServer3D.map_set_cell_height(nav, 0.05)
	NavigationServer3D.map_set_active(nav, true)
	var region := NavigationServer3D.region_create()
	NavigationServer3D.region_set_use_async_iterations(region, false)
	NavigationServer3D.region_set_map(region, nav)
	NavigationServer3D.region_set_navigation_mesh(region, geo.navigation_mesh)
	NavigationServer3D.map_force_update(nav)

	var home := start.position
	if not start.has_meta("item"):
		problems.append("There's no player start. You'll start in the middle.")
	if not _stands_free(nav, home):
		_problem(start, "The player start is stuck inside something.")
	var shut := 0
	for s: Node3D in spawns.get_children():
		if _stands_free(nav, s.position) and _reaches(nav, s.position, home, 1.0):
			continue
		shut += 1
		_problem(s, "")
		spawns.remove_child(s)
		s.free()
	if shut > 0:
		problems.append("%s stuck or walled in, so nothing will come out of %s." % ["A zombie spawn is" if shut == 1 else "%d zombie spawns are" % shut, "it" if shut == 1 else "them"])
	if spawns.get_child_count() == 0:
		problems.append("No zombie spawn works yet. Zombies will come up around you instead.")
		for i in 8:
			var want := home + Vector3.FORWARD.rotated(Vector3.UP, i * TAU / 8) * 14.0
			var p := NavigationServer3D.map_get_closest_point(nav, want)
			if _reaches(nav, p, home, 1.0) or i == 7 and spawns.get_child_count() == 0:
				var m := Marker3D.new()
				m.position = p
				spawns.add_child(m)
	for b: Node3D in boxes.get_children():
		if not _reaches(nav, home, b.position + b.basis.z * 1.3, 1.2):
			_problem(b, "You can't get to one of the Mystery Box spots.")
	for w: Node3D in buys.get_children():
		if not _reaches(nav, home, w.position + w.basis.z * 1.0 + Vector3.DOWN * 1.45, 1.2):
			_problem(w, "You can't get to the %s." % LevelPieces.info(data["items"][w.get_meta("item")]["p"])["name"])
	NavigationServer3D.free_rid(region)
	NavigationServer3D.free_rid(nav)


func _problem(n: Node3D, text: String) -> void:
	if n.has_meta("item"):
		bad_items.append(n.get_meta("item"))
	if text != "" and text not in problems:
		problems.append(text)


func _stands_free(nav: RID, p: Vector3) -> bool:
	return NavigationServer3D.map_get_closest_point(nav, p).distance_to(p) < 0.6


func _reaches(nav: RID, from: Vector3, to: Vector3, within: float) -> bool:
	var path := NavigationServer3D.map_get_path(nav, from, to, true)
	return not path.is_empty() and path[-1].distance_to(to) < within
