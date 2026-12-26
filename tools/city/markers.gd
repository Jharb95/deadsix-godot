extends RefCounted
## Works out where people can walk, and puts down where they start, get out and find loot (see "Raid" in the README).
## Every spot is tried out first: it has to stand on something, have room around it, and be reachable on foot.

const MOST_LOOT := 180

var city: Node3D
var level: NavigationRegion3D
var map: RID
var space: PhysicsDirectSpaceState3D
var home := Vector3.ZERO            # everything has to be reachable from here


func navigation(p_city: Node3D, p_level: NavigationRegion3D, start: Vector3) -> void:
	city = p_city
	level = p_level
	home = start
	space = city.get_world_3d().direct_space_state
	var nm := NavigationMesh.new()
	nm.geometry_parsed_geometry_type = NavigationMesh.PARSED_GEOMETRY_STATIC_COLLIDERS
	nm.geometry_collision_mask = 1
	nm.agent_radius = 0.5
	nm.agent_height = 1.8
	nm.agent_max_climb = 0.3
	nm.agent_max_slope = 42.0
	nm.cell_size = 0.25
	nm.cell_height = 0.05
	nm.region_min_size = 4.0
	nm.edge_max_length = 24.0
	var from := NavigationMeshSourceGeometryData3D.new()
	NavigationServer3D.parse_source_geometry_data(nm, from, level)
	NavigationServer3D.bake_from_source_geometry_data(nm, from)
	var all := nm.get_polygon_count()
	_only_reachable(nm)
	ResourceSaver.save(nm, "res://maps/city/walkable.res", ResourceSaver.FLAG_COMPRESS)
	level.navigation_mesh = ResourceLoader.load("res://maps/city/walkable.res", "", ResourceLoader.CACHE_MODE_REPLACE)
	print("walkable: %d pieces, %d left out because you can't get there" % [nm.get_polygon_count(), all - nm.get_polygon_count()])
	# a navigation map of our own to ask, ready at once
	map = NavigationServer3D.map_create()
	NavigationServer3D.map_set_use_async_iterations(map, false)
	NavigationServer3D.map_set_cell_size(map, 0.25)
	NavigationServer3D.map_set_cell_height(map, 0.05)
	NavigationServer3D.map_set_active(map, true)
	var region := NavigationServer3D.region_create()
	NavigationServer3D.region_set_use_async_iterations(region, false)
	NavigationServer3D.region_set_map(region, map)
	NavigationServer3D.region_set_navigation_mesh(region, level.navigation_mesh)
	NavigationServer3D.map_force_update(map)


## Roofs and the like are flat enough to walk on, but nobody can get up there: they'd only confuse the bots.
func _only_reachable(nm: NavigationMesh) -> void:
	var v := nm.get_vertices()
	var sides := {}                  # edge -> the pieces that share it
	var best := 0
	var near := INF
	for i in nm.get_polygon_count():
		var p := nm.get_polygon(i)
		var mid := Vector3.ZERO
		for k in p.size():
			var a := p[k]
			var b := p[(k + 1) % p.size()]
			sides.get_or_add(Vector2i(mini(a, b), maxi(a, b)), []).append(i)
			mid += v[a] / p.size()
		if mid.distance_to(home) < near:
			near = mid.distance_to(home)
			best = i
	var seen := {best: true}
	var todo := [best]
	while not todo.is_empty():
		var p := nm.get_polygon(todo.pop_back())
		for k in p.size():
			var a := p[k]
			var b := p[(k + 1) % p.size()]
			for o: int in sides[Vector2i(mini(a, b), maxi(a, b))]:
				if not seen.has(o):
					seen[o] = true
					todo.append(o)
	var keep := []
	for i in nm.get_polygon_count():
		if seen.has(i):
			keep.append(nm.get_polygon(i))
	nm.clear_polygons()
	for p: PackedInt32Array in keep:
		nm.add_polygon(p)


# ---------------------------------------------------------------- trying a spot out
func ground_at(p: Vector3, up := 1.0, down := 1.6) -> Vector3:
	var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(p + Vector3.UP * up, p + Vector3.DOWN * down, 1))
	return hit["position"] if not hit.is_empty() and hit["normal"].y > 0.95 else Vector3.INF


func room_for(at: Transform3D, size: Vector3) -> bool:
	var q := PhysicsShapeQueryParameters3D.new()
	var b := BoxShape3D.new()
	b.size = size
	q.shape = b
	q.collision_mask = 1
	q.transform = at * Transform3D(Basis(), Vector3(0, size.y / 2 + 0.04, 0))
	return space.intersect_shape(q, 1).is_empty()


func walk_to(p: Vector3, sideways: float, high := 0.4) -> bool:
	var n := NavigationServer3D.map_get_closest_point(map, p)
	return Vector2(n.x - p.x, n.z - p.z).length() < sideways and absf(n.y - p.y) < high


func _spot(under: Node, name: String, t: Transform3D) -> Marker3D:
	var m := Marker3D.new()
	m.name = name
	under.add_child(m)
	m.owner = city
	m.transform = t
	return m


func _holder(under: Node, name: String) -> Node3D:
	var n := Node3D.new()
	n.name = name
	under.add_child(n)
	n.owner = city
	return n


func place(plan: Dictionary, loot: Array, cops: Array, places: Array) -> void:
	var raid := _holder(city, "Raid")
	var spawns := _holder(raid, "Spawns")
	for s: Array in plan["spawns"]:
		var p := _open_ground(Vector3(s[0], 0.2, s[1]))
		if p == Vector3.INF:
			print("  no room to start at ", s)
			continue
		_spot(spawns, "Start%d" % spawns.get_child_count(), Transform3D(Basis.looking_at(Vector3(-p.x, 0, -p.z)), p))
	var exits := _holder(raid, "Exits")
	for n: String in plan["exits"]:
		var s: Array = plan["exits"][n]
		var p := _open_ground(Vector3(s[0], 0.2, s[1]), 3.0)
		if p == Vector3.INF:
			print("  no room for the exit ", n)
			continue
		_spot(exits, n.replace(" ", ""), Transform3D(Basis(), p)).set_meta("name", n)
	var box := _holder(raid, "Loot")
	var kinds := {}
	for l: Array in loot:
		var t := _loot_spot(l[0], l[1])
		if t == Transform3D():
			print("  no room for %s at %v" % [l[1], l[0].origin.snappedf(0.1)])
			continue
		var m := _spot(box, "%s%d" % [String(l[1]).capitalize(), box.get_child_count()], t)
		m.set_meta("kind", l[1])
		if l[2]:
			m.set_meta("rich", true)
		kinds[l[1]] = kinds.get(l[1], 0) + 1
	while box.get_child_count() > MOST_LOOT:              # too many: leave out ordinary ones that are close to another
		var one: Node3D = null
		var least := INF
		for a: Node3D in box.get_children():
			if a.has_meta("rich") or a.get_meta("kind") in ["register", "drill", "safe"]:
				continue
			for o: Node3D in box.get_children():
				if o != a and a.position.distance_to(o.position) < least:
					least = a.position.distance_to(o.position)
					one = a
		box.remove_child(one)
		one.free()
	var station := _holder(raid, "Cops")
	for c: Transform3D in cops:
		var p := ground_at(c.origin)
		if p != Vector3.INF and walk_to(p, 0.3):
			_spot(station, "Cop%d" % station.get_child_count(), Transform3D(c.basis, p))
		else:
			print("  no room for a cop at ", c.origin)
	print("starts %d, exits %d, loot %d of %d %s, cops %d" % [spawns.get_child_count(), exits.get_child_count(), box.get_child_count(), loot.size(), kinds, station.get_child_count()])
	var shops := _holder(raid, "Places")
	for q: Array in places:
		var m := _spot(shops, String(q[1]).capitalize() + str(shops.get_child_count()), q[0])
		m.set_meta("kind", q[1])
		m.set_meta("name", q[2])
	# what every map has
	_spot(city, "PlayerStart", Transform3D(Basis(), _open_ground(home)))
	_holder(city, "WallBuys")
	_holder(city, "BoxSpots")
	var z := _holder(city, "ZombieSpawns")
	for m: Marker3D in spawns.get_children():
		_spot(z, "From" + String(m.name), m.transform)


## The nearest walkable place with room for a squad around it.
func _open_ground(p: Vector3, r := 1.5) -> Vector3:
	for ring in 14:
		for k in maxi(1, ring * 6):
			var q := p + Vector3.RIGHT.rotated(Vector3.UP, TAU * k / maxi(1, ring * 6)) * ring * 1.0
			var g := ground_at(q)
			if g == Vector3.INF or not walk_to(g, 0.2):
				continue
			var ok := true
			for i in 8:
				var a := g + Vector3.RIGHT.rotated(Vector3.UP, TAU * i / 8) * r
				ok = ok and walk_to(a, 0.4)
			if ok:
				return g
	return Vector3.INF


func _loot_spot(t: Transform3D, kind: String) -> Transform3D:
	var size := Vector3(0.9, 0.55, 0.46) if kind != "register" else Vector3(0.42, 0.35, 0.42)
	if kind == "safe":
		size = Vector3(0.6, 0.75, 0.55)
	elif kind == "drill":
		size = Vector3(0.14, 0.26, 0.24)
	for out: float in [0.0, 0.1, 0.2, 0.35, 0.5, 0.7]:
		for side: float in [0.0, -0.3, 0.3, -0.7, 0.7, -1.2, 1.2]:
			var at := t.translated_local(Vector3(side, 0, out))
			var g := ground_at(at.origin, 0.35, 0.6)
			if g == Vector3.INF:
				continue
			at.origin = g
			if room_for(at, size) and walk_to(at * Vector3(0, 0, 0.95), 0.45, 1.5):
				return at
	return Transform3D()
