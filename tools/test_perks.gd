extends Node
## Dev tool: the perks and the machines that sell them.
##   godot --headless --fixed-fps 60 --path . res://tools/test_perks.tscn -- check    the rules, on both maps
##   godot --fixed-fps 10 --path . res://tools/test_perks.tscn -- pics <folder>       every machine (needs graphics)
##   ... -- jab <folder>      the injection, step by step

var g: Node
var bad := 0


func _ready() -> void:
	_go.call_deferred()


func ok(what: String, good: bool, more: Variant = "") -> void:
	bad += 0 if good else 1
	print("%s  %s %s" % ["ok  " if good else "FAIL", what, more])


func wait(sec: float) -> void:
	await get_tree().create_timer(sec).timeout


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
		"pics": await _pics(a[1], a[2] if a.size() > 2 else "")
		"jab": await _jab(a[1])
	print("%d problems" % bad)
	get_tree().quit(1 if bad else 0)


func _check() -> void:
	for map in ["downtown", "lab"]:
		await open(map)
		var p: Player = g.player
		var nav := p.get_world_3d().navigation_map
		var home: Vector3 = (g.map.get_node("PlayerStart") as Node3D).global_position
		ok(map + ": six machines, all different", g.machines.size() == 6 and Perks.LIST.keys().all(func(id): return g.machines.any(func(m): return m.perk == id)))
		for m: PerkMachine in g.machines:
			g.debug_goto_machine(m.perk)
			p.pitch = deg_to_rad(-8)
			await wait(0.35)
			var front := m.global_position + m.global_basis.z * 1.5
			var path := NavigationServer3D.map_get_path(nav, home, front, true)
			var under := NavigationServer3D.map_get_closest_point(nav, m.global_position)
			ok("%s: %s" % [map, m.perk], p.interact_target == m and not path.is_empty() and path[-1].distance_to(front) < 0.6
				and Vector2(under.x - m.global_position.x, under.z - m.global_position.z).length() > 0.5, m.prompt_text(p))
		if map == "downtown":
			await _rules(p)
		g.queue_free()
		await wait(0.2)


func machine(id: String) -> PerkMachine:
	return g.machines.filter(func(m): return m.perk == id)[0]


func _rules(p: Player) -> void:
	var skin := machine("skin")
	p.points = 2499
	skin.interact(p)
	ok("too poor: nothing happens", p.points == 2499 and p.inject_t < 0.0)
	p.points = 2500
	skin.interact(p)
	ok("paid, and the needle comes out", p.points == 0 and p.inject_t >= 0.0 and not p.has_perk("skin"))
	p.points = 9000
	machine("hands").interact(p)
	ok("one at a time", p.points == 9000)
	await wait(3.2)
	ok("in: 200 health", p.has_perk("skin") and p.max_health() == 200.0 and p.inject_t < 0.0, p.health)
	skin.interact(p)
	ok("not twice", p.points == 9000)
	await wait(5.0)
	ok("health fills up to 200", p.health > 190.0, p.health)
	p.take_damage(120.0, p.global_position + Vector3.FORWARD)
	ok("survives what used to kill", p.alive)
	# going down in the middle of a jab must not leave you with a needle in your hand for ever
	machine("trigger").interact(p)
	await wait(0.4)
	p.give_perk("wind")
	p.winds_bought = 1
	p.take_damage(9999.0, p.global_position + Vector3.FORWARD)
	ok("down, perks gone", not p.alive and not p.has_perk("skin") and p.max_health() == 100.0)
	await wait(1.0)
	ok("Second Wind: the game isn't over", not g.game_over and p.downed)
	await wait(4.6)
	ok("back up", p.alive and not p.downed and not g.game_over and p.inject_t < 0.0, p.health)
	p.points = 50000
	for id in Perks.LIST:
		if not p.has_perk(id):
			machine(id).interact(p)
			await wait(3.2)
	ok("all six", p.perks.size() == 6, p.perks)
	for w in ["m4", "ak47", "mp5"]:
		p.give_weapon(w)
	ok("three guns", p.guns.size() == 3, p.guns.map(func(x): return x.id))
	p.switch_to(2)
	await wait(1.0)
	ok("holding the third", p.current == 2 if "current" in p else true)
	p.lose_perks()
	ok("third gun gone with the perk", p.guns.size() == 2 and p.current_gun() != null)
	await wait(0.5)
	g.power_ups._drop("perk", p.global_position)
	await wait(1.0)
	ok("free perk drop", p.perks.size() == 1, p.perks)
	p.lose_perks()
	p.take_damage(9999.0, p.global_position + Vector3.FORWARD)
	await wait(1.0)
	ok("without it, down is over", g.game_over)


func _pics(out: String, only: String) -> void:
	for map in ["downtown", "lab"]:
		if only != "" and only != map:
			continue
		await open(map)
		var p: Player = g.player
		p.give_weapon("m4")
		for m: PerkMachine in g.machines:
			g.debug_goto_machine(m.perk)
			p.global_position += m.global_basis.z * 1.0
			p.pitch = deg_to_rad(-3)
			await wait(0.5)
			await shot(out, "%s_%s" % [map, m.perk])
		g.queue_free()
		await wait(0.2)


func _jab(out: String) -> void:
	await open("downtown")
	var p: Player = g.player
	p.give_weapon("m4")
	p.points = 9000
	g.debug_goto_machine("skin")
	p.pitch = deg_to_rad(-6)
	await wait(0.8)
	machine("skin").interact(p)
	for i in 16:
		await shot(out, "jab_%02d_%.1f" % [i, p.inject_t])
		await get_tree().process_frame
