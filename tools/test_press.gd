extends Node
## Dev tool: the Temper Press (gun upgrades).
##   godot --headless --fixed-fps 60 --path . res://tools/test_press.tscn -- check     the rules, on both maps
##   godot --fixed-fps 10 --path . res://tools/test_press.tscn -- pics <folder>        pictures (needs graphics)
##   ... -- guns <folder>      every gun at every level, side by side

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
		"pics": await _pics(a[1])
		"guns": await _guns(a[1])
	print("%d problems" % bad)
	get_tree().quit(1 if bad else 0)


func _check() -> void:
	for map in ["downtown", "lab"]:
		await open(map)
		var p: Player = g.player
		var press: GunPress = g.presses[0]
		g.debug_goto_press()
		p.pitch = deg_to_rad(-10)
		await wait(0.4)
		ok(map + ": in reach", p.interact_target == press, press.prompt_text(p))
		var path := NavigationServer3D.map_get_path(p.get_world_3d().navigation_map, (g.map.get_node("PlayerStart") as Node3D).global_position, press.global_position + press.global_basis.z * 1.5, true)
		ok(map + ": zombies can get to you there", not path.is_empty() and path[-1].distance_to(press.global_position + press.global_basis.z * 1.5) < 0.6)
		var under := NavigationServer3D.map_get_closest_point(p.get_world_3d().navigation_map, press.global_position)
		ok(map + ": and walk around the machine", Vector2(under.x - press.global_position.x, under.z - press.global_position.z).length() > 0.5)
		if map == "downtown":
			await _rules(p, press)
		g.queue_free()
		await wait(0.2)


func _rules(p: Player, press: GunPress) -> void:
	p.points = 4999
	press.interact(p)
	ok("too poor: nothing happens", press.state == "idle" and p.points == 4999)
	# your only gun: you get a pistol to hold on to
	p.points = 35000
	press.interact(p)
	ok("paid 5000", p.points == 30000, p.points)
	ok("borrowed pistol", p.guns.size() == 1 and p.current_gun().loan and not p.has_weapon("jericho"))
	ok("busy: no prompt", press.prompt_text(p) == "")
	await wait(GunPress.WORK + 0.3)
	ok("ready", press.state == "ready", press.prompt_text(p))
	press.interact(p)
	ok("got it back", p.guns.size() == 1 and p.has_weapon("jericho") and p.current_gun().level == 1 and press.state == "idle")
	# all the way up, with a second gun in the other hand
	p.give_weapon("m4")
	p.switch_to(0)
	for want in [10000, 20000]:
		var had := p.points
		press.interact(p)
		ok("paid %d" % want, had - p.points == want)
		ok("holding the other gun", p.guns.size() == 1 and p.current_gun().id == "m4")
		await wait(GunPress.WORK + 0.3)
		press.interact(p)
	ok("level 3, both guns", p.guns.size() == 2 and p.current_gun().id == "jericho" and p.current_gun().level == 3)
	p.points = 99999
	press.interact(p)
	ok("no fourth time", p.points == 99999 and press.state == "idle", press.prompt_text(p))
	# buying ammo keeps the level; the same gun off the wall while yours is in the press doesn't double up
	p.guns[p.current].mag = 1
	p.give_weapon("jericho")
	ok("ammo keeps the level", p.current_gun().level == 3 and p.current_gun().mag == WeaponData.of(p.current_gun())["mag"])
	p.switch_to(0)
	press.interact(p)
	p.give_weapon("m4")
	await wait(GunPress.WORK + GunPress.READY_TIME + 0.5)
	ok("left behind: comes back by itself, once", press.state == "idle" and p.guns.size() == 2 and p.guns.filter(func(x): return x.id == "m4" and x.level == 1).size() == 1)
	# every gun at every level: stats, and it can fire and reload
	for id in WeaponData.WEAPONS:
		var last := 0.0
		for level in 4:
			var s := WeaponData.upgraded(id, level)
			if s["dmg"] <= last or s["mag"] < WeaponData.get_stats(id)["mag"]:
				ok("%s level %d" % [id, level], false, s)
			last = s["dmg"]
		p.give_upgraded(id, 3)
		var painted := 0
		for m: MeshInstance3D in p.current_gun().model.find_children("*", "MeshInstance3D", true, false):
			painted += 1 if m.material_override is ShaderMaterial and not m.name.begins_with("Lens") else 0
		ok(id + " Mk IV", painted > 0 and p.current_gun().mag == WeaponData.of(p.current_gun())["mag"], "mag %d, %d parts" % [p.current_gun().mag, painted])
		p._fire(p.current_gun(), WeaponData.of(p.current_gun()))
		p.start_reload()
		await wait(0.1)
	# damage really goes up
	p.give_upgraded("m4", 3)
	g.debug_spawn("walker")
	await wait(3.0)
	var z: Zombie = get_tree().get_nodes_in_group("zombies")[0]
	z.set_physics_process(false)
	z.max_hp = 1000.0
	z.hp = 1000.0
	p._trace(z.global_position + Vector3(0, 1.1, 0) + z.global_basis.z * 2.0, -z.global_basis.z, 1, float(WeaponData.of(p.current_gun())["dmg"]), 1.0, {})
	ok("M4 Mk IV does 4 x 28", is_equal_approx(1000.0 - z.hp, 112.0), 1000.0 - z.hp)
	# teammates see it
	var r := RemotePlayer.new()
	g.add_child(r)
	r.apply_state(Vector3.ZERO, 0, 0, 0, "ak47+2", true, false, 0)
	ok("teammates see the level", r.gun_id == "ak47" and r.gun_level == 2)
	r.apply_state(Vector3.ZERO, 0, 0, 0, "ak47", true, false, 0)
	ok("and the plain gun", r.gun_id == "ak47" and r.gun_level == 0)
	r.queue_free()


func _pics(out: String) -> void:
	for map in ["downtown", "lab"]:
		await open(map)
		var p: Player = g.player
		var press: GunPress = g.presses[0]
		p.points = 40000
		p.give_weapon("m4")
		g.debug_goto_press()
		p.global_position += press.global_basis.z * 0.9
		p.pitch = deg_to_rad(-8)
		await wait(1.0)
		await shot(out, map + "_1_idle")
		press.interact(p)
		await wait(2.4)
		await shot(out, map + "_2_work")
		await wait(2.6)
		await shot(out, map + "_3_ready")
		g.queue_free()
		await wait(0.2)


func _guns(out: String) -> void:
	await open("lab")
	g.set_process(false)
	var p: Player = g.player
	g.debug_goto_press()
	p.rotation.y += PI / 2
	var only: Array = OS.get_cmdline_user_args().slice(2)
	for id in (only if not only.is_empty() else WeaponData.WEAPONS.keys()):
		for level in [1, 2, 3]:
			p.guns.map(func(x): x.node.queue_free())
			p.guns.clear()
			p.current = 0
			p.give_upgraded(id, level)
			await wait(0.6)
			await shot(out, "%s_%d" % [id, level])
