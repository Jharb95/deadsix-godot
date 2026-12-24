extends Node
## Dev tool: checks what zombies drop and what each power-up does.
##   godot --headless --fixed-fps 60 --path . res://tools/test_power_ups.tscn -- <part> [map id]
##   parts: use, nuke, drops, timing     (or: shots <out_dir> [map id], needs a screen)
var g: Node
var p: Player
var ups: PowerUps
var fails := 0


func _ready() -> void:
	_go.call_deferred()


func wait(sec: float) -> void:
	await get_tree().create_timer(sec).timeout


func check(what: String, ok: bool, info = "") -> void:
	if not ok:
		fails += 1
	print("TEST %s: %s %s" % ["ok  " if ok else "FAIL", what, info])


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var part: String = args[0] if args.size() > 0 else "use"
	var rest := args.slice(1)
	var out := ""
	if part == "shots":
		out = rest[0]
		rest = rest.slice(1)
	Settings.map_id = rest[0] if rest.size() > 0 else "downtown"
	if Settings.map_id == "custom":
		Settings.map_id = LevelData.add_map(LevelData.example())
	g = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await wait(1.0)
	if LevelData.is_custom(Settings.map_id):
		DirAccess.remove_absolute(LevelData.path_of(Settings.map_id))
	p = g.player
	ups = g.power_ups
	p.god = true
	g.debug_no_spawns = true
	if part == "shots":
		await _shots(out)
	else:
		await call("_" + part)
	print("TEST %s on %s DONE, %d failed" % [part, Settings.map_id, fails])
	get_tree().quit(1 if fails else 0)


func zombie(off := Vector3(0, 0, -5)) -> Zombie:
	return g._make_zombie("walker", g._walkable(p.global_position + p.global_basis * off), 0.0)


func take(kind: String) -> void:
	ups._drop(kind, p.global_position)
	await wait(0.1)


func _use() -> void:
	ups.debug_drop("ammo")
	await wait(0.3)
	check("it waits until you walk over it", ups.drops.size() == 1)
	var gun := p.current_gun()
	var full := [gun.mag, gun.reserve]
	gun.mag = 1
	gun.reserve = 0
	p.global_position = ups.drops.values()[0].global_position
	await wait(0.2)
	check("Max Ammo fills your gun", ups.drops.is_empty() and [gun.mag, gun.reserve] == full, [gun.mag, gun.reserve])
	p.give_weapon("m870")
	gun = p.current_gun()
	gun.mag = 2
	gun.reserve = 1
	await wait(1.0)
	p.start_reload()
	await wait(0.4)
	await take("ammo")
	await wait(6.0)
	check("and in the middle of loading shells", gun.mag == int(WeaponData.get_stats("m870")["mag"]) and not p.reloading, [gun.mag, gun.reserve])

	await take("double")
	var z := zombie()
	var before := p.points
	g.on_zombie_hit(p, z, false, false, false, true)
	check("Double Points doubles a hit", p.points - before == 20)
	before = p.points
	g.on_zombie_hit(p, z, true, true, false, true)
	check("and a headshot", p.points - before == 200)

	await take("skull")
	check("both run at once", ups.on("double") and ups.on("skull"))
	check("Instant Kill: 1 damage kills", z.take_hit(1.0, false, z.global_position, Vector3.FORWARD, p))
	await wait(31.0)
	check("both are over after 30 seconds", ups.active.is_empty())
	z = zombie()
	check("and zombies are tough again", not z.take_hit(1.0, false, z.global_position, Vector3.FORWARD, p))
	before = p.points
	g.on_zombie_hit(p, z, false, false, false, true)
	check("and points are normal", p.points - before == 10)


func _nuke() -> void:
	g.debug_no_spawns = false
	g._begin_round(6)      # not 5: the boss survives a nuke, see test_boss.gd
	await wait(14.0)
	var there: int = g.alive_count
	var coming: int = g.to_spawn
	var before := p.points
	var kills := p.kills
	await take("nuke")
	check("points for the nuke only", p.points - before == PowerUps.NUKE_POINTS and p.kills == kills)
	await wait(2.3)
	check("every zombie is dead", there > 5 and g.alive_count == 0 and g.to_spawn == coming, "%d were there, %d still to come" % [there, g.to_spawn])
	check("a nuke drops nothing", ups.drops.is_empty())
	await wait(5.0)
	check("then the round goes on", g.alive_count > 0)
	g.to_spawn = 0
	await take("nuke")
	await wait(3.0)
	check("the last ones: the round ends", not g.in_round)


func _drops() -> void:
	seed(5)
	var seen := {}
	var kills := 0
	var most := 0
	var where := []
	for round_i in 40:
		ups.new_round()
		var n := 0
		for i in 30:
			var s: Marker3D = g.spawns[randi() % g.spawns.size()]
			var z := Node3D.new()
			g.add_child(z)
			z.global_position = s.global_position.lerp(p.global_position, randf())
			var had := ups.drops.size()
			ups.zombie_died(z)
			z.free()
			kills += 1
			if ups.drops.size() > had:
				n += 1
				var d: PowerUp = ups.drops.values()[-1]
				seen[d.kind] = seen.get(d.kind, 0) + 1
				where.append(d.global_position)
				d.set_process(false)
				d.left = 1e9
		most = maxi(most, n)
		for d in ups.drops.values():
			d.free()
		ups.drops.clear()
	var total := where.size()
	check("about one in 15 to 30 kills", total > kills / 30 and total < kills / 15, "%d drops in %d kills" % [total, kills])
	check("never more than %d a round" % PowerUps.MOST_PER_ROUND, most <= PowerUps.MOST_PER_ROUND, most)
	check("all four, evenly", seen.size() == 4 and seen.values().max() - seen.values().min() <= 1, seen)
	var stuck := 0
	for w in where:
		var top: Vector3 = w + Vector3.UP * 0.3
		var hit: Dictionary = p.get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(top, top + Vector3.DOWN * 0.6, 1))
		if hit.is_empty():
			stuck += 1
	check("all of them on the ground", stuck == 0, stuck)
	var behind := 0
	for s in g.spawns:
		if ups._spot(s.global_position) == Vector3.INF:
			behind += 1
	print("TEST      %d of %d zombie spawns are out of your reach, nothing is dropped there" % [behind, g.spawns.size()])


func _timing() -> void:
	ups.debug_drop("nuke")
	await wait(PowerUps.STAYS - 1.0)
	check("still there after 29 seconds", ups.drops.size() == 1)
	await wait(1.5)
	check("gone after 30", ups.drops.is_empty() and ups.get_child_count() == 0)
	await take("skull")
	await wait(20.0)
	await take("skull")
	check("a second one starts the 30 seconds again", ups.active["skull"] > 29.0)
	g.debug_add_bot()
	var b: Bot = g.remotes.values()[0]
	ups._drop("ammo", b.global_position)
	await wait(0.1)
	var left_alone: bool = ups.drops.size() == 1 or p.global_position.distance_to(b.global_position) < 1.5
	check("AI teammates leave them for you", left_alone)


func _shots(out: String) -> void:
	get_window().size = Vector2i(1280, 720)
	g.hud.show_message("", "", 0.0)
	var i := 0
	for kind in ["ammo", "double", "skull", "nuke"]:
		ups._drop(kind, g._walkable(p.global_position + p.global_basis * Vector3(-1.65 + i * 1.1, 0, -2.9)))
		i += 1
	await wait(0.8)
	for d in ups.drops.values():
		d._turn = 0.35                 # facing you
	await get_tree().process_frame
	await _shot(out + "/drops.png")
	for d in ups.drops.values():
		d.left = 0.0
	await wait(0.3)
	for k in 5:
		zombie(Vector3(-3 + k * 1.5, 0, -7 - k % 2 * 2))
	await wait(3.0)
	await take("double")
	await take("skull")
	ups.active["double"] = 17.0
	await wait(0.4)
	await _shot(out + "/timers.png")
	await take("nuke")
	await wait(0.4)
	await _shot(out + "/nuke.png")


func _shot(path: String) -> void:
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(path)
