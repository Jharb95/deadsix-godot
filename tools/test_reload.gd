extends Node
## Dev tool: reloads every gun that has a magazine, in the real game, and checks that the old
## magazine falls to the floor and disappears, and that the gun ends up whole and loaded.
##   godot --headless --fixed-fps 60 --path . res://tools/test_reload.tscn
var g: Node
var p: Player
var fails := 0

func _ready() -> void:
	_go.call_deferred()

func wait(sec: float) -> void:
	await get_tree().create_timer(sec).timeout

func check(what: String, ok: bool, info = "") -> void:
	if not ok:
		fails += 1
	print("TEST %s: %s %s" % ["ok  " if ok else "FAIL", what, info])

func mags() -> Array:
	return get_tree().get_nodes_in_group("dropped_mags").filter(func(m): return not m.is_queued_for_deletion())

func whole(root: Node3D) -> bool:
	for part in ["Mag", "Bolt"]:
		var n := root.get_meta(part) as Node3D
		if not n.visible or n.position.distance_to(root.get_meta(part + "_home")) > 0.001:
			return false
	return true

func _go() -> void:
	Settings.map_id = "downtown"
	g = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await wait(0.6)
	p = g.player
	g.debug_no_spawns = true
	if g._pause.visible:
		g.set_paused(false)
	for third in [false, true]:
		g.debug_third_person(third)
		for id in WeaponData.WEAPONS:
			if ArmIK.grip(id, "L_mag").is_empty():
				continue
			if third and not id in ["barrett", "glock", "rpk"]:
				continue
			for m in mags():
				m.free()
			p.give_weapon(id)
			await wait(0.4)
			var gun := p.current_gun()
			gun.mag = 0
			p.start_reload()
			var long: float = WeaponData.get_stats(id)["reload"]
			await wait(long * 0.38)
			var who: String = id + (" in third person" if third else "")
			var there := mags()
			check(who + " dropped its magazine", there.size() == 1, there.size())
			var bullets: bool = gun.model.find_child("Rounds", true, false) != null
			check(who + "'s dropped magazine is empty", there.size() == 1 and there[0].find_child("Rounds", true, false) == null)
			check(who + (" has bullets to show" if bullets else " never shows bullets"), bullets or gun.node.has_meta("Mag") and id in ["glock", "jericho"])
			await wait(long * 0.62 + 0.3)
			check(who + " is loaded and whole", gun.mag == WeaponData.get_stats(id)["mag"] and not p.reloading and whole(gun.node))
			if there.size() == 1 and is_instance_valid(there[0]):
				var up: float = there[0].global_position.y - p.global_position.y
				check(who + "'s magazine is on the floor", up > -0.15 and up < 0.35, snappedf(up, 0.01))
	g.debug_third_person(false)
	await wait(DroppedMag.LIES + DroppedMag.SINKS + 0.5)
	check("they all disappear", mags().is_empty(), mags().size())
	# stopping halfway
	p.give_weapon("m4")
	await wait(0.4)
	var gun := p.current_gun()
	gun.mag = 3
	p.start_reload()
	await wait(0.9)
	check("a magazine with bullets left still shows them", mags().size() == 1 and mags()[0].find_child("Rounds", true, false) != null)
	p.knife()
	await wait(0.8)
	check("a reload cut short leaves the gun whole", whole(gun.node) and gun.mag == 3)
	# an AI teammate
	g.debug_add_bot()
	await wait(0.5)
	var bot: Bot = get_tree().get_nodes_in_group("teammates")[0]
	bot.mag = 0
	await wait(WeaponData.get_stats(bot.gun_id)["reload"] * 0.5)
	check("a teammate drops one too", mags().size() >= 1, mags().size())
	await wait(3.0)
	var t := Time.get_ticks_usec()
	for i in 200:
		bot._hold.update(0.0)
		bot._hold._process_modification_with_delta(0.0)
	print("TEST one soldier takes %.2f ms a frame" % ((Time.get_ticks_usec() - t) / 200000.0))
	print("TEST reload DONE, %d failed" % fails)
	get_tree().quit(1 if fails else 0)
