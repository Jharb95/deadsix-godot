class_name LevelMap
extends Node3D
## Turns a map from the level builder into a map the game can play: the same nodes as
## Downtown (Level, ZombieSpawns, BoxSpots, WallBuys, PlayerStart), plus the walkable
## ground the zombies use.

const EDGE_H := 6.0            # the brick wall around every map

const BARRIER := 1 << 12       # collision layer of the invisible wall above the edge: stops players, not bullets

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
	set_meta("view", data["size"] * 1.5 + 700.0)      # how far you have to be able to see


func _ready() -> void:
	geo = NavigationRegion3D.new()
	geo.name = "Level"
	add_child(geo)
	if not check_only:
		var we := WorldEnvironment.new()
		we.name = "WorldEnvironment"
		we.environment = LevelSky.environment(data["sky"])
		add_child(we)
		var sun := LevelSky.sun(data["sky"])
		add_child(sun)
		add_child(LevelWeather.new(data["weather"], sun, we.environment, data["size"]))
		add_child(LevelScenery.new(data["scenery"], data["size"], data["sky"]))
	ground(geo, data)
	var start := _holder(Marker3D.new(), "PlayerStart")
	start.position.y = 0.2
	var spawns := _holder(Node3D.new(), "ZombieSpawns")
	var boxes := _holder(Node3D.new(), "BoxSpots")
	var buys := _holder(Node3D.new(), "WallBuys")
	var holes := LevelPieces.holes_in(data["items"])
	for i in data["items"].size():
		var it: Dictionary = data["items"][i]
		var at := LevelPieces.where(it)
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
				n = LevelPieces.make(it["p"], LevelPieces.Mode.GAME, it.get("c", -1), holes.get(i, []))
				if it["y"] > 3.9:          # upstairs and roofs stay out of the minimap, so it shows the ground floor
					for g: MeshInstance3D in n.find_children("*", "MeshInstance3D", true, false):
						g.layers = LevelPieces.ROOF_LAYER
				(buys if LevelPieces.info(it["p"]).has("cost") else geo).add_child(n)
		n.transform = at
		n.set_meta("item", i)
	geo.navigation_mesh = _bake()
	_check(start, spawns, boxes, buys)


func _holder(n: Node3D, nm: String) -> Node3D:
	n.name = nm
	add_child(n)
	return n


# ---------------------------------------------------------------- the ground (the builder uses this too)
## The floor and whatever stands around the edge.
static func ground(parent: Node3D, look: Dictionary) -> void:
	var size: float = look["size"]
	var mi := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2.ONE * (size + 1.2)
	mi.mesh = pm
	mi.material_override = LevelPieces.material(look["ground"])
	parent.add_child(mi)
	var floor_body := LevelPieces._solid(parent, Vector3(0, -0.5, 0), Vector3(size + 4, 1, size + 4), {})
	floor_body.collision_layer |= LevelPieces.STAND
	LevelScenery.edge(parent, size, look["edge"])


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
	nm.filter_baking_aabb = AABB(Vector3(-half, -1, -half), Vector3(half * 2, LevelPieces.MAX_FLOORS * LevelPieces.STOREY + 6.0, half * 2))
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
	for p: GunPress in geo.find_children("*", "GunPress", true, false):
		var piece := p.get_parent() as Node3D
		if not _reaches(nav, home, piece.position + piece.basis.z * 1.3, 1.2):
			_problem(piece, "You can't get to the Temper Press.")
	for p: PerkMachine in geo.find_children("*", "PerkMachine", true, false):
		var piece := p.get_parent() as Node3D
		if not _reaches(nav, home, piece.position + piece.basis.z * 1.3, 1.2):
			_problem(piece, "You can't get to the %s machine." % String(Perks.LIST[p.perk]["name"]).capitalize())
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
