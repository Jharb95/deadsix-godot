extends Node
## Dev tool: finds places against a wall on a finished map where a perk machine fits, spreads six of them out and
## prints where. Put the result in tools/build_<map>.gd and the map itself, then run tools/rebake_nav.tscn.
##   godot --headless --fixed-fps 60 --path . res://tools/place_perks.tscn -- downtown lab

const HALF := Vector3(0.44, 0.9, 0.34)
const BACK := 0.33                  # from the wall to the middle of the machine


func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	for id in OS.get_cmdline_user_args():
		var map := Maps.make(id)
		add_child(map)
		var nav := map.get_world_3d().navigation_map
		for i in 30:
			await get_tree().physics_frame
		# the walkable ground is worked out in the background
		while NavigationServer3D.map_get_closest_point(nav, Vector3(9, 0, 9)).distance_to(Vector3(9, 0, 9)) > 4.0:
			await get_tree().create_timer(0.1, true, false, true).timeout
		_find(id, map)
		map.queue_free()
		await get_tree().process_frame
	get_tree().quit()


func _find(id: String, map: Node3D) -> void:
	var world := map.get_world_3d()
	var space := world.direct_space_state
	var nav := world.navigation_map
	var home: Vector3 = (map.get_node("PlayerStart") as Node3D).global_position
	var keep_off := []
	for holder in ["ZombieSpawns", "BoxSpots", "WallBuys"]:
		for n: Node3D in map.get_node(holder).get_children():
			keep_off.append(n.global_position)
	keep_off.append((map.get_node("Level/GunPress") as Node3D).global_position)
	for l in map.find_children("*", "NavigationLink3D", true, false):
		keep_off.append(l.global_position + l.global_basis * l.start_position)
		keep_off.append(l.global_position + l.global_basis * l.end_position)
	var found := []                 # [place, yaw, walking distance from the start]
	var x := -44.0
	while x <= 44.0:
		var z := -44.0
		while z <= 44.0:
			var on := NavigationServer3D.map_get_closest_point(nav, Vector3(x, 0.2, z))
			if Vector2(on.x - x, on.z - z).length() < 0.05 and on.y < 1.0:
				for turn in 4:
					var spot := _fits(space, on, turn * PI / 2)
					if spot != Vector3.INF and not keep_off.any(func(k): return Vector2(k.x - spot.x, k.z - spot.z).length() < 2.4):
						var front := spot + Vector3.BACK.rotated(Vector3.UP, turn * PI / 2) * 1.3
						var path := NavigationServer3D.map_get_path(nav, home, front, true)
						if not path.is_empty() and path[-1].distance_to(front) < 0.6:
							var long := 0.0
							for i in path.size() - 1:
								long += path[i].distance_to(path[i + 1])
							if long < 34.0:
								found.append([spot, turn * 90, long])
			z += 0.5
		x += 0.5
	print("%s: %d places" % [id, found.size()])
	# start near the middle, then always the place that's furthest from the ones already picked
	var picked := []
	for i in 6:
		var best: Array = []
		var most := -INF
		for f in found:
			var d: float = -absf(f[2] - 14.0) if picked.is_empty() else INF
			for p in picked:
				d = minf(d, p[0].distance_to(f[0]))
			if d > most:
				most = d
				best = f
		picked.append(best)
		print("  %s  %d degrees  %.0f m from the start, %.0f m from the next" % [best[0].snapped(Vector3.ONE * 0.01), best[1], best[2], most])


func _fits(space: PhysicsDirectSpaceState3D, on: Vector3, yaw: float) -> Vector3:
	var out := Vector3.BACK.rotated(Vector3.UP, yaw)
	var side := Vector3.RIGHT.rotated(Vector3.UP, yaw)
	# one flat wall behind all of it
	var near := INF
	var far := 0.0
	for s in [-0.42, 0.0, 0.42]:
		for h in [0.25, 1.0, 1.95, 3.0]:
			var from: Vector3 = on + side * s + Vector3.UP * h
			var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(from, from - out * 1.1, 1))
			if hit.is_empty() or hit.normal.dot(out) < 0.98 or not hit.collider is StaticBody3D and not hit.collider is CSGShape3D:
				return Vector3.INF
			var d: float = (from - hit.position).dot(out)
			near = minf(near, d)
			far = maxf(far, d)
	if far - near > 0.06:
		return Vector3.INF
	var at := on - out * (near - BACK - 0.02)
	# level ground under it
	var low := INF
	var high := -INF
	for c in [Vector2(-1, -1), Vector2(1, -1), Vector2(-1, 1), Vector2(1, 1), Vector2(0, 3)]:
		var from: Vector3 = at + side * c.x * 0.36 + out * c.y * 0.27 + Vector3.UP * 0.8
		var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(from, from + Vector3.DOWN * 2.0, 1))
		if hit.is_empty():
			return Vector3.INF
		low = minf(low, hit.position.y)
		high = maxf(high, hit.position.y)
	if high - low > 0.02:
		return Vector3.INF
	at.y = high
	# room for the machine, and to stand and walk past in front of it
	for b in [[HALF * 2.0, at + Vector3.UP * 1.0], [Vector3(1.2, 1.7, 2.3), at + out * 1.55 + Vector3.UP * 1.0]]:
		var shape := BoxShape3D.new()
		shape.size = b[0]
		var q := PhysicsShapeQueryParameters3D.new()
		q.shape = shape
		q.collision_mask = 1
		q.transform = Transform3D(Basis(Vector3.UP, yaw), b[1])
		if not space.intersect_shape(q, 1).is_empty():
			return Vector3.INF
	return at
