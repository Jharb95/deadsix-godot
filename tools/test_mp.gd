extends Node
## Dev tool: two copies of the game playing together on one computer.
##   godot --path . res://tools/test_mp.tscn -- host <out_dir>
##   godot --path . res://tools/test_mp.tscn -- join <out_dir>
## Add "custom" at the end of the host's line to play a map from the level builder. Give the joiner
## another save folder (XDG_DATA_HOME on Linux) to be sure the map really comes from the host.
## Add "press" at the end of both lines to only check the gun upgrade machine with two players, or "boss" to only
## check the perks and the boss.

class Driver extends Node:
	var role := "host"
	var out := "/tmp"
	var custom := false
	var press := false
	var boss := false
	var fails := 0
	func note(s: String) -> void:
		print("TEST[%s] %s" % [role, s])
	func wait(sec: float) -> void:
		await get_tree().create_timer(sec).timeout
	func game() -> Node:
		var g := get_tree().current_scene
		return g if g and g.has_method("teammates") else null
	func shot(n: String) -> void:
		await get_tree().process_frame
		var img := get_viewport().get_texture().get_image()
		if img and not img.is_empty():
			img.save_png("%s/%s_%s.png" % [out, role, n])
	func aim(p: Player, target: Vector3) -> void:
		var d := target - p.camera.global_position
		p.rotation.y = atan2(-d.x, -d.z)
		p.pitch = atan2(d.y, Vector2(d.x, d.z).length())
		p.recoil_offset = Vector2.ZERO

	func _ready() -> void:
		process_mode = Node.PROCESS_MODE_ALWAYS
		Settings.player_name = "Host" if role == "host" else "Joiner"
		Settings.quality = 0
		Net.left.connect(func(m): note("left: " + m))
		Net.failed.connect(func(m): note("failed: " + m))
		if role == "host":
			_host.call_deferred()
		else:
			_join.call_deferred()

	func _host() -> void:
		Net.host()
		note("hosting, local code " + Net.local_code + " -> decodes to " + str(Net.decode(Net.local_code)))
		for i in 120:
			if Net.players.size() >= 2:
				break
			await wait(0.5)
		note("players in lobby: " + str(Net.players.values().map(func(x): return x.name)))
		Tuning.put("swipe_gap", 2.0)       # set before the game: the joiner should get it at the start
		var map_id := LevelData.add_map(LevelData.example()) if custom else "downtown"
		Net.start_game(map_id)
		for i in 160:
			if game() and game().started:
				break
			await wait(0.5)
		var g := game()
		note("game started=%s, remotes=%d, map %s with %d wall-buys" % [g.started, g.remotes.size(), g.map.name, g.map.get_node("WallBuys").get_child_count()])
		if press:
			await _host_press(g)
			return
		if boss:
			await _host_boss(g)
			return
		if custom:
			DirAccess.remove_absolute(LevelData.path_of(Settings.map_id))
		g.player.god = true
		g.debug_tune("jump", 1.5)
		g.set_paused(false)
		var r: RemotePlayer = g.remotes.values()[0]
		r.tree_exiting.connect(func(): note("REMOTE PLAYER REMOVED, peers=%s online=%s scene=%s" % [str(Net.players.keys()), Net.online, get_tree().current_scene.name]))
		for k in 5:
			await wait(2.0)
			note("fps " + str(Engine.get_frames_per_second()) + " t=%d host zombies dict %d, group %d, alive_count %d, joiner at %s" % [k, g.zombies.size(), get_tree().get_nodes_in_group("zombies").size(), g.alive_count, r.global_position.snapped(Vector3.ONE * 0.1)])
		note("joiner seen at %s, gun %s, points %d" % [r.global_position.snapped(Vector3.ONE * 0.1), r.gun_id, r.points])
		note("round %d, zombies alive %d" % [g.round_num, g.alive_count])
		aim(g.player, r.global_position + Vector3.UP * 1.2)
		await wait(0.3)
		await shot("sees_joiner")
		await wait(14.0)
		note("joiner points now %d (shooting zombies), round %d, zombies alive %d" % [r.points, g.round_num, g.alive_count])
		# power-ups the joiner walks over: both get them
		g.power_ups._drop("double", r.global_position)
		g.power_ups._drop("nuke", r.global_position)
		var pts: int = g.player.points
		await wait(2.6)
		note("joiner picked up double points: running here %s, zombies left after the nuke %d, my points +%d" % [g.power_ups.active, g.alive_count, g.player.points - pts])
		# knock the joiner down, then revive them
		g.hurt_remote(r.peer_id, 500.0, r.global_position)
		await wait(1.5)
		note("joiner downed=%s alive=%s" % [r.downed, r.alive])
		g.player.global_position = r.global_position + Vector3(1.2, 0.1, 0)
		aim(g.player, r.global_position + Vector3.UP * 0.4)
		await wait(0.4)
		await shot("revive_prompt")
		g.start_revive(r.peer_id)
		Input.action_press("interact")
		await wait(3.2)
		Input.action_release("interact")
		await wait(1.0)
		note("after revive: joiner downed=%s alive=%s" % [r.downed, r.alive])
		g.debug_no_spawns = true
		g.debug_despawn_zombies()
		note("despawned: zombies %d, alive_count %d" % [g.zombies.size(), g.alive_count])
		note("AI teammates online: " + g.debug_add_bot())
		await wait(3.0)
		Net.leave()
		await wait(4.0)
		get_tree().quit()

	func _join() -> void:
		await wait(3.0)
		Net.join("127.0.0.1")
		for i in 60:
			if Net.players.size() >= 2:
				break
			await wait(0.5)
		note("in lobby with: " + str(Net.players.values().map(func(x): return x.name)))
		for i in 160:
			if game() and game().started:
				break
			await wait(0.5)
		var g := game()
		note("game started=%s, remotes=%d, map %s with %d wall-buys" % [g.started, g.remotes.size(), g.map.name, g.map.get_node("WallBuys").get_child_count()])
		if press:
			await _join_press(g)
			return
		if boss:
			await _join_boss(g)
			return
		g.player.god = false
		var fired := [0]
		var hits := [0]
		g.player.fired.connect(func(_s): fired[0] += 1)
		g.player.hit_confirmed.connect(func(_a = null, _b = null): hits[0] += 1)
		var shots := 0
		var t0 := Time.get_ticks_msec()
		var lastlog := 0
		while Time.get_ticks_msec() - t0 < 24000:
			var best: Zombie = null
			var bd := 1e9
			for z in get_tree().get_nodes_in_group("zombies"):
				if z.alive and z.rising <= 0.0:
					var d: float = z.global_position.distance_to(g.player.global_position)
					if d < bd:
						bd = d
						best = z
			if g._pause.visible:
				g.set_paused(false)      # headless runs count as "window lost focus"
			if best and g.player.alive:
				aim(g.player, best.global_position + Vector3.UP * 1.0)
				if shots % 20 == 0:
					var cam: Camera3D = g.player.camera
					var q := PhysicsRayQueryParameters3D.create(cam.global_position, cam.global_position - cam.global_basis.z * 60.0, 1 | 8)
					q.collide_with_areas = true
					q.exclude = [g.player.get_rid()]
					var hit: Dictionary = g.player.get_world_3d().direct_space_state.intersect_ray(q)
					note("ray -> %s (zombie at %s d=%.1f, hitboxes %d, input %s)" % [str(hit.get("collider")), best.global_position.snapped(Vector3.ONE*0.1), bd, best._hitboxes.size(), g.player.input_enabled])
				Input.action_press("fire")
				shots += 1
			await wait(0.15)
			Input.action_release("fire")
			await wait(0.05)
			if g.player.current_gun().mag == 0:
				g.player.refill_ammo(g.player.current_gun().id)
			if Time.get_ticks_msec() - lastlog > 2500:
				lastlog = Time.get_ticks_msec()
				var rising := 0
				for z in get_tree().get_nodes_in_group("zombies"):
					if z.rising > 0.0:
						rising += 1
				note("fps %d, copies %d, group %d (rising %d), my pos %s alive %s" % [Engine.get_frames_per_second(), g.zombies.size(), get_tree().get_nodes_in_group("zombies").size(), rising, g.player.global_position.snapped(Vector3.ONE * 0.1), g.player.alive])
		note("player fired signal %d, hit_confirmed %d" % [fired[0], hits[0]])
		note("fired %d times, mag now %d, points %d, kills %d, zombie copies seen %d" % [shots, g.player.current_gun().mag, g.player.points, g.player.kills, g.zombies.size()])
		g.power_ups.child_entered_tree.connect(func(n): note("power-up here: " + (n as PowerUp).kind if n is PowerUp else "blast"))
		await shot("view")
		for i in 40:
			if g.power_ups.on("double"):
				break
			await wait(0.1)
		note("power-ups running here: %s, waiting: %d, points %d" % [g.power_ups.active, g.power_ups.drops.size(), g.player.points])
		var was_down := false
		for i in 60:
			if g.player.downed:
				was_down = true
				break
			await wait(0.25)
		note("tuning from the host: " + str(Tuning.changed()))
		note("downed=%s health=%.0f" % [was_down, g.player.health])
		for i in 40:
			if not g.player.downed:
				break
			await wait(0.25)
		note("revived=%s health=%.0f" % [g.player.alive, g.player.health])
		await wait(2.0)
		note("after the host despawned them: zombie copies %d, in the world %d" % [g.zombies.size(), get_tree().get_nodes_in_group("zombies").size()])
		for i in 40:
			if not Net.online:
				break
			await wait(0.25)
		await wait(1.0)
		note("tuning after leaving: " + str(Tuning.changed()))
		note("online=%s, scene now %s" % [Net.online, get_tree().current_scene.name if get_tree().current_scene else "?"])
		get_tree().quit()

	func check(what: String, ok: bool, info = "") -> void:
		if not ok:
			fails += 1
		note("%s: %s %s" % ["ok  " if ok else "FAIL", what, info])

	func until(what: String, f: Callable, sec := 12.0) -> void:
		var end := Time.get_ticks_msec() + int(sec * 1000)
		while not f.call() and Time.get_ticks_msec() < end:
			await wait(0.05)
		check(what, f.call())

	func ready_player(g: Node) -> void:
		g.set_paused(false)
		g.debug_no_spawns = true
		g.player.god = true
		g.player.add_points(40000 - g.player.points)

	## The host uses the machine first; the joiner has to wait, then has a turn.
	func _host_press(g: Node) -> void:
		ready_player(g)
		var p: GunPress = g.presses[0]
		var r: RemotePlayer = g.remotes.values()[0]
		await wait(2.0)
		p.interact(g.player)
		check("the host's gun is in the machine", p.state == "work" and p.gun == "jericho" and g.player.points == 35000, g.player.points)
		await until("it's finished", func(): return p.state == "ready")
		await wait(1.5)
		check("the joiner couldn't take the host's gun", p.state == "ready")
		p.interact(g.player)
		check("the host has a Mk II", g.player.current_gun().level == 1 and p.state == "idle")
		await until("the host sees the joiner's gun go in", func(): return p.state != "idle" and p.owner_id == r.peer_id)
		check("the host can't take it", p.prompt_text(g.player) == "", p.prompt_text(g.player))
		await until("the host sees it taken out", func(): return p.state == "idle")
		await until("the host sees the joiner's Mk II", func(): return r.gun_level == 1)
		await until("the machine is freed when the joiner leaves with a gun inside", func(): return p.state != "idle")
		await until("it's free again", func(): return p.state == "idle", 20.0)
		check("the joiner is gone", g.remotes.is_empty())
		p.interact(g.player)
		check("the host can use it again", p.state == "work")
		note("DONE, %d failed" % fails)
		get_tree().quit(1 if fails else 0)

	func _join_press(g: Node) -> void:
		ready_player(g)
		var p: GunPress = g.presses[0]
		var r: RemotePlayer = g.remotes.values()[0]
		await until("the joiner sees the host's gun go in", func(): return p.state == "work" and p.owner_id == r.peer_id)
		# as if both pressed E at the same moment: the joiner has paid, but the host was first
		g.player.spend(5000)
		g.press_request(p, "jericho", 1)
		check("the joiner paid", g.player.points == 35000, g.player.points)
		await until("and gets the points back", func(): return g.player.points == 40000)
		check("and keeps the gun", g.player.guns.size() == 1 and not g.player.current_gun().loan)
		await until("the joiner sees it finished", func(): return p.state == "ready")
		p.interact(g.player)
		check("the joiner can't take it or pay", p.state == "ready" and g.player.points == 40000 and g.player.current_gun().level == 0)
		await until("the joiner sees it taken out", func(): return p.state == "idle")
		await until("the joiner sees the host's Mk II", func(): return r.gun_level == 1)
		p.interact(g.player)
		await until("the joiner's gun goes in", func(): return p.state == "work" and p.owner_id == g.player.net_id)
		check("the joiner has a borrowed gun", g.player.current_gun().loan and g.player.points == 35000)
		await until("it's ready", func(): return p.state == "ready")
		p.interact(g.player)
		await until("the joiner has a Mk II", func(): return g.player.current_gun().level == 1 and p.state == "idle")
		check("and only that one", g.player.guns.size() == 1, g.player.guns.size())
		await wait(2.0)
		p.interact(g.player)
		await until("the next upgrade starts", func(): return p.state == "work" and p.level == 2)
		await wait(0.5)
		note("DONE, %d failed; leaving with a gun in the machine" % fails)
		Net.leave()
		await wait(1.0)
		get_tree().quit(1 if fails else 0)

	# ------------------------------------------------ perks and the boss
	func the_boss() -> Boss:
		for b: Boss in get_tree().get_nodes_in_group("boss"):
			if b.alive:
				return b
		return null

	func kinds(g: Node) -> Array:
		return g.power_ups.drops.values().map(func(x): return x.kind)

	func _host_boss(g: Node) -> void:
		ready_player(g)
		g.player.god = true
		g.debug_no_spawns = true
		g.debug_despawn_zombies()
		var r: RemotePlayer = g.remotes.values()[0]
		await until("the host sees the joiner jab an injector", func(): return r._doing & RemotePlayer.INJECTING)
		await until("the host sees it done", func(): return not (r._doing & RemotePlayer.INJECTING))
		await wait(2.0)
		g._make_zombie("boss", g._walkable(r.global_position + Vector3(0, 0, 9)), 0.0)
		var b := the_boss()
		check("he has more health for two players", b.max_hp == Boss.health_for(1, 2), b.max_hp)
		await until("he stands", func(): return b.rising <= 0.0)
		await until("he's done roaring", func(): return b.act == "")
		b.target = r
		for what in ["slam", "throw"]:
			b._cd = {"slam": 99.0, "charge": 99.0, "throw": 99.0, "swipe": 99.0}
			b.global_position = g._walkable(r.global_position + Vector3(0, 0, 3.6 if what == "slam" else 10.0))
			await wait(0.4)
			b._start(what)
			await until("he finishes his " + what, func(): return b.act == "")
			await wait(0.6)
		b._cd = {"slam": 99.0, "charge": 99.0, "throw": 99.0, "swipe": 99.0}
		await until("the joiner's shots reach his mask", func(): return b.mask_hp < b.max_hp * Boss.MASK_SHARE - 1.0)
		b.take_hit(b.mask_hp + 1.0, true, b.global_position, Vector3.FORWARD, g.player)
		check("the mask is off", not b.masked)
		await wait(2.5)
		var pts: int = g.player.points
		b.take_hit(9e7, true, b.global_position, Vector3.FORWARD, g.player)
		await wait(0.3)
		check("dead, points and two drops for the host", not b.alive and g.player.points >= pts + g.BOSS_POINTS and kinds(g).size() == 2, kinds(g))
		await until("the joiner's free perk reaches the host too", func(): return g.player.perks.size() == 1, 20.0)
		await wait(1.0)              # the joiner has to count its perks first
		g.hurt_remote(r.peer_id, 1e9, r.global_position)
		await until("the joiner is down", func(): return r.downed)
		g.player.give_perk("wind")
		g.player.global_position = r.global_position + Vector3(1.2, 0.1, 0)
		await wait(0.4)
		g.start_revive(r.peer_id)
		Input.action_press("interact")
		var t0 := Time.get_ticks_msec()
		await until("Second Wind picks them up", func(): return not r.downed, 6.0)
		Input.action_release("interact")
		note("it took %.1f s" % ((Time.get_ticks_msec() - t0) / 1000.0))
		await wait(2.0)
		note("DONE, %d failed" % fails)
		get_tree().quit(1 if fails else 0)

	func _join_boss(g: Node) -> void:
		ready_player(g)
		var p: Player = g.player
		check("six machines", g.machines.size() == 6)
		g.debug_goto_machine("skin")
		p.points = 5000
		await wait(1.5)
		g.machines.filter(func(m): return m.perk == "skin")[0].interact(p)
		await until("the joiner has Thick Skin", func(): return p.has_perk("skin"))
		p.health = 1e6
		p.god = false
		await until("the joiner sees the boss", func(): return the_boss() != null)
		var b := the_boss()
		check("with the same health", b.max_hp == Boss.health_for(1, 2), b.max_hp)
		for what in ["slam", "throw"]:
			await until("sees him " + what, func(): return b.act == what, 20.0)
			var had := p.health
			await until("and it hurts", func(): return p.health < had, 5.0)
		await wait(1.5)
		for i in 6:
			b.take_hit(40.0, true, b.global_position + Vector3.UP * 2.4, Vector3.FORWARD, p)
			await wait(0.1)
		await until("sees the mask come off", func(): return not b.masked)
		await until("his health bar follows", func(): return b.hp < b.max_hp - 50.0)
		var pts := p.points
		await until("sees him die", func(): return not b.alive)
		await wait(0.5)
		check("the joiner gets the points and sees two drops", p.points >= pts + g.BOSS_POINTS and kinds(g).size() == 2, kinds(g))
		for d in g.power_ups.drops.values():
			if d.kind == "perk":
				p.global_position = d.global_position
		await until("walks over the free perk", func(): return p.perks.size() == 2, 20.0)
		p.health = 100.0
		await until("the joiner goes down", func(): return not p.alive, 20.0)
		check("and loses the perks", p.perks.is_empty())
		await until("and is picked up", func(): return p.alive, 12.0)
		await wait(4.0)              # the host has to see it too
		note("DONE, %d failed" % fails)
		get_tree().quit(1 if fails else 0)


func _ready() -> void:
	var args := OS.get_cmdline_user_args()
	var d := Driver.new()
	d.role = args[0]
	d.out = args[1] if args.size() > 1 else "/tmp"
	d.custom = args.size() > 2 and args[2] == "custom"
	d.press = args.size() > 2 and args[2] == "press"
	d.boss = args.size() > 2 and args[2] == "boss"
	get_tree().root.add_child.call_deferred(d)
