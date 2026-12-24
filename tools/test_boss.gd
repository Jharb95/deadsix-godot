extends Node
## Dev tool: the boss, his rounds, his attacks and what he leaves behind.
##   godot --headless --fixed-fps 60 --path . res://tools/test_boss.tscn -- check    everything he does, on both maps
##   godot --fixed-fps 10 --path . res://tools/test_boss.tscn -- pics <folder>       him doing it (needs graphics)
##   ... -- look <folder>      him close by on Downtown and in Lab Zeta

var g: Node
var bad := 0


func _ready() -> void:
	_go.call_deferred()


func ok(what: String, good: bool, more: Variant = "") -> void:
	bad += 0 if good else 1
	print("%s  %s %s" % ["ok  " if good else "FAIL", what, more])


func wait(sec: float) -> void:
	await get_tree().create_timer(sec).timeout


## Waits until something is true, at most this many seconds.
func until(what: Callable, sec: float) -> bool:
	var t := 0.0
	while not what.call() and t < sec:
		await get_tree().physics_frame
		t += get_physics_process_delta_time()
	return what.call()


func open(map: String) -> void:
	Settings.map_id = map
	g = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await wait(0.6)
	g.debug_no_spawns = true
	if g._pause.visible:
		g.set_paused(false)


func shot(out: String, n: String) -> void:
	for i in 2:
		await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("%s/%s.png" % [out, n])


func _go() -> void:
	var a := OS.get_cmdline_user_args()
	match a[0]:
		"check": await _check()
		"pics": await _pics(a[1])
		"look": await _look(a[1])
	print("%d problems" % bad)
	get_tree().quit(1 if bad else 0)


func boss() -> Boss:
	for b: Boss in get_tree().get_nodes_in_group("boss"):
		if b.alive and not b.is_queued_for_deletion():
			return b
	return null


## Somewhere open in front of the player, looking at them.
func bring(b: Boss, away: float) -> void:
	b.act = ""
	var p: Player = g.player
	b.global_position = g._walkable(p.global_position - p.global_basis.z * away)
	b.velocity = Vector3.ZERO
	var to := p.global_position - b.global_position
	b.rotation.y = atan2(-to.x, -to.z)


func _check() -> void:
	ok("rounds", g_static())
	for map in ["downtown", "lab"]:
		await open(map)
		var p: Player = g.player
		for i in 12:
			var at: Vector3 = g._boss_spot()
			var path := NavigationServer3D.map_get_path(p.get_world_3d().navigation_map, at, p.global_position, true)
			var d := at.distance_to(p.global_position)
			if path.is_empty() or path[-1].distance_to(p.global_position) > 1.0 or d < 7.0 or d > 40.0:
				ok(map + ": a place to come up", false, "%s %.1f" % [at, d])
		g.debug_no_spawns = false
		g.debug_set_round(5)
		p.max_health()
		p.health = 1e6
		ok(map + ": he comes in round 5", await until(func(): return boss() != null, 14.0))
		var b := boss()
		if b == null:
			continue
		g.debug_no_spawns = true
		g.to_spawn = 0
		ok(map + ": health", b.max_hp == Boss.health_for(5, 1), b.max_hp)
		ok(map + ": out of the ground", await until(func(): return b.rising <= 0.0, 5.0))
		ok(map + ": roars", b.act == "roar")
		if map == "downtown":
			await _fight(p, b)
		else:
			# through doorways and corridors to the player
			var from: float = b.global_position.distance_to(p.global_position)
			b._cd = {"slam": 99.0, "charge": 99.0, "throw": 99.0, "swipe": 99.0}
			ok("walks to you through the lab", await until(func(): return b.global_position.distance_to(p.global_position) < 3.5, 45.0), "%.1f m, was %.1f" % [b.global_position.distance_to(p.global_position), from])
			b.take_hit(1e9, false, b.global_position, Vector3.FORWARD, p)
			await wait(1.0)
		g.queue_free()
		await wait(0.3)


func g_static() -> bool:
	var s := (load("res://scripts/zombies_game.gd") as GDScript)
	return range(1, 21).filter(func(n): return s.is_boss_round(n)) == [5, 10, 15, 20]


func _fight(p: Player, b: Boss) -> void:
	for z in get_tree().get_nodes_in_group("zombies"):
		if z != b:
			z.take_hit(1e9, false, z.global_position, Vector3.FORWARD, null)
	p.damaged.connect(func(much, _from): print("      -%.0f  %s %.2f" % [much, b.act, b._act_t]))
	await until(func(): return b.act == "", 4.0)
	for what in ["swipe", "slam", "throw", "charge"]:
		b._cd = {"slam": 99.0, "charge": 99.0, "throw": 99.0, "swipe": 99.0}
		p.global_position = g._walkable(Vector3(0, 0, 4))
		p.velocity = Vector3.ZERO
		p.rotation.y = 0.0
		bring(b, {"swipe": 1.8, "slam": 3.4, "throw": 14.0, "charge": 12.0}[what])
		await wait(0.1)
		var before := p.health
		b._cd[what] = 0.0
		b._swings = 0
		await until(func(): return b.act != "", 3.0)
		ok("he does a " + what, b.act == ("brace" if what == "charge" else what), b.act)
		await until(func(): return p.health < before, 5.0)
		ok("   and it hurts", p.health < before, "%.0f" % (before - p.health))
		await until(func(): return b.act == "", 6.0)
	# jump over the shockwave
	b._cd = {"slam": 99.0, "charge": 99.0, "throw": 99.0, "swipe": 99.0}
	p.velocity = Vector3.ZERO
	bring(b, 4.0)
	await wait(0.5)
	b._start("slam")
	var had := p.health
	await until(func(): return b._act_t > Boss.SLAM_AT - 0.2, 2.0)
	p.velocity.y = 4.5
	await until(func(): return b._act_t > Boss.SLAM_AT + 0.1, 3.0)
	ok("jumping over the slam works", p.health >= had, had - p.health)
	# into a wall
	p.global_position = g._walkable(Vector3(0, 0, 0))
	b.global_position = g._walkable(Vector3(12, 0, 3))
	b._start("charge", Vector3(0, 0, 1))
	ok("runs into a wall and is stunned", await until(func(): return b.act == "stun", 3.0), b.global_position)
	var hp := b.hp
	b.take_hit(100.0, false, b.global_position + Vector3.UP, Vector3.FORWARD, p)
	ok("stunned = double damage", is_equal_approx(hp - b.hp, 200.0), hp - b.hp)
	await until(func(): return b.act == "", 4.0)
	hp = b.hp
	b.take_hit(100.0, true, b.global_position + Vector3.UP * 2.4, Vector3.FORWARD, p)
	ok("the mask stops bullets", is_equal_approx(hp - b.hp, 20.0) and b.masked, hp - b.hp)
	b.take_hit(b.mask_hp + 1.0, true, b.global_position + Vector3.UP * 2.4, Vector3.FORWARD, p)
	ok("shot off: berserk", not b.masked and b.berserk and b.act == "roar", b.hp / b.max_hp)
	await wait(0.5)
	hp = b.hp
	g.power_ups._nuke(b.global_position)
	await wait(3.5)
	ok("survives a Nuke", b.alive and is_equal_approx(hp - b.hp, b.max_hp * Boss.NUKE_SHARE) or hp <= b.max_hp * Boss.NUKE_SHARE, hp - b.hp)
	ok("the round waits for him", g.round_num == 5)
	var points := p.points
	b.take_hit(1e8 - 1.0, true, b.global_position + Vector3.UP * 2.4, Vector3.FORWARD, p)
	ok("dead", not b.alive)
	await wait(0.2)
	ok("points", p.points >= points + g.BOSS_POINTS, p.points - points)
	var kinds: Array = g.power_ups.drops.values().map(func(x): return x.kind)
	ok("leaves a Max Ammo and a free perk", "ammo" in kinds and "perk" in kinds, kinds)
	ok("and the round goes on", await until(func(): return g.round_num == 6 or g.state != "playing", 20.0) if "state" in g else true)
	ok("no boss in round 6", g._boss_due <= 0.0)


func _pics(out: String) -> void:
	await open("downtown")
	var p: Player = g.player
	p.give_weapon("m4")
	p.global_position = g._walkable(Vector3(0, 0, -4))
	p.rotation.y = PI
	p.pitch = deg_to_rad(4)
	g._make_zombie("boss", g._walkable(Vector3(0, 0, 2.5)), 0.0)
	var b := boss()
	p.health = 1e6
	await wait(0.9)
	await shot(out, "0_rise")
	await until(func(): return b.rising <= 0.0, 4.0)
	await wait(0.9)
	await shot(out, "1_roar")
	await until(func(): return b.act == "", 4.0)
	b._cd = {"slam": 99.0, "charge": 99.0, "throw": 99.0, "swipe": 99.0}
	await wait(0.6)
	await shot(out, "2_walk")
	for m in [["swipe", 0.4], ["slam", 0.55], ["slam", 1.1], ["throw", 0.7], ["throw", 1.1], ["brace", 0.6], ["stun", 1.0]]:
		p.global_position = g._walkable(Vector3(0, 0, -4))
		p.velocity = Vector3.ZERO
		bring(b, 4.5)
		b._start(m[0])
		await until(func(): return b._act_t >= m[1], 4.0)
		await shot(out, "3_%s_%.2f" % m)
		b._cd = {"slam": 99.0, "charge": 99.0, "throw": 99.0, "swipe": 99.0}
	p.global_position = g._walkable(Vector3(0, 0, -4))
	bring(b, 3.5)
	b.mask_off(Vector3.FORWARD)
	await wait(0.3)
	await shot(out, "4_mask_off")
	await wait(0.6)
	await shot(out, "5_angry")
	b.take_hit(1e9, true, b.global_position + Vector3.UP * 2.4, Vector3.FORWARD, p)
	await wait(1.6)
	await shot(out, "6_dead")


func _look(out: String) -> void:
	for map in ["downtown", "lab"]:
		await open(map)
		var p: Player = g.player
		p.god = true
		p.give_weapon("m4")
		for turn in ([0.0, 90.0, 180.0] if map == "downtown" else [0.0]):
			p.rotation.y = deg_to_rad(turn)
			p.pitch = deg_to_rad(6)
			g._make_zombie("boss", g._walkable(p.global_position - p.global_basis.z * 3.4), 0.0)
			var b := boss()
			await until(func(): return b.rising <= 0.0, 4.0)
			bring(b, 3.4)
			b._start("roar")
			await until(func(): return b._act_t > 1.0, 3.0)
			await shot(out, "%s_%d" % [map, turn])
			b.free()
			g.zombies.clear()
		g.queue_free()
		await wait(0.2)
