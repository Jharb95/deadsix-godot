extends Node
## Dev tool: checks PvP.
##   godot --headless --fixed-fps 60 --path . res://tools/test_pvp.tscn -- solo [map]
##       bots fight each other for two minutes, then you shoot one, die, come back and win
##   godot --headless --path . res://tools/test_pvp.tscn -- host     and, at the same time, twice:
##   godot --headless --path . res://tools/test_pvp.tscn -- join <name>
##       two people take over bots in the middle of a match, shoot, switch teams, and leave
##   godot --headless --path . res://tools/test_pvp.tscn -- menu      clicks through the PvP menu
##   godot --path . res://tools/test_pvp.tscn -- look <out_dir> [map]      pictures

class Driver extends Node:
	var args: PackedStringArray
	var fails := 0
	var g: PvpGame

	func note(s: String) -> void:
		print("TEST[%s] %s" % [" ".join(args), s])

	func check(what: String, ok: bool, info = "") -> void:
		if not ok:
			fails += 1
		note("%s %s  %s" % ["ok  " if ok else "FAIL", what, info])

	func wait(sec: float) -> void:
		await get_tree().create_timer(sec).timeout

	func until(what: String, f: Callable, sec := 20.0) -> void:
		var t := 0.0
		while not f.call() and t < sec:
			await wait(0.05)
			t += 0.05
		check(what, f.call())

	func click(from: Node, text: String) -> void:
		for b: Button in from.find_children("*", "Button", true, false):
			if b.text == text:
				b.button_pressed = b.toggle_mode
				b.pressed.emit()
				return
		check("there is a button " + text, false)

	func _menu() -> void:
		get_tree().change_scene_to_file("res://scenes/main_menu.tscn")
		await wait(0.5)
		var m := get_tree().current_scene
		click(m, "Play PvP")
		await wait(0.5)
		var pvp: PvpPanel = m._pvp
		var guns := {}
		var card: GunCard = pvp.find_children("*", "GunCard", true, false)[0]
		for i in card._ids.size():
			click(card, "›")
			await wait(0.05)
			guns[Settings.pvp_gun] = card._turn.find_children("*", "MeshInstance3D", true, false).size()
		check("every gun shows up in the menu", guns.size() == card._ids.size() and not guns.values().has(0), guns.size())
		click(card, "‹")
		click(card, "›")
		click(pvp, "Hard")
		check("bots set to hard", Settings.pvp_skill == 2)
		var maps := pvp._maps.find_children("*", "Button", true, false)
		check("a card for every map", maps.size() == Maps.choices().size())
		maps[1].pressed.emit()
		check("picked the second map", pvp._maps.chosen == Maps.choices()[1]["id"])
		check("the menu fits on the screen", pvp.get_global_rect().size.y < pvp.get_viewport_rect().size.y, pvp.size)
		click(pvp, "Join")
		check("an empty code says what's wrong", pvp._status.text != "", pvp._status.text)
		click(pvp, "PLAY AGAINST BOTS")
		await wait(1.5)
		g = get_tree().current_scene as PvpGame
		check("the match started on that map", g != null and Settings.map_id == Maps.choices()[1]["id"])
		done()

	func done() -> void:
		note("DONE, %d failed" % fails)
		get_tree().quit(1 if fails else 0)

	func _ready() -> void:
		process_mode = Node.PROCESS_MODE_ALWAYS
		Settings.quality = 0
		Settings.pvp_skill = 1
		Net.left.connect(func(m): note("left: " + m))
		Net.failed.connect(func(m): note("failed: " + m))
		match args[0]:
			"solo": _solo.call_deferred()
			"menu": _menu.call_deferred()
			"host": _host.call_deferred()
			"join": _join.call_deferred()
			"look": _look.call_deferred()

	func start(map_id: String) -> void:
		Settings.map_id = map_id
		get_tree().change_scene_to_file("res://scenes/pvp.tscn")
		await in_match()

	func in_match() -> void:
		await until("the match starts", func():
			g = get_tree().current_scene as PvpGame
			return g != null and g.running and g.me != null and g.me.alive, 60.0)
		g.set_paused(false)

	func aim(at: Vector3) -> void:
		var p := g.player
		var d := at - p.camera.global_position
		p.rotation.y = atan2(-d.x, -d.z)
		p.pitch = atan2(d.y, Vector2(d.x, d.z).length())
		p.recoil_offset = Vector2.ZERO

	## Puts you 6 m in front of an enemy with nothing in between.
	func face(f: PvpGame.Fighter) -> bool:
		var at := f.body.global_position
		for i in 16:
			var p := g._walkable(at + Vector3.FORWARD.rotated(Vector3.UP, i * TAU / 16) * 6.0)
			if p.distance_to(at) > 3.0 and g._clear(p + Vector3.UP * 1.6, at + Vector3.UP * 1.2):
				g.player.global_position = p + Vector3.UP * 0.05
				g.player.velocity = Vector3.ZERO
				return true
		return false

	func foes() -> Array:
		return g.slots.filter(func(f): return f.team != g.me.team and f.alive and f.body and f.body.global_position.y > -20.0)

	func rival() -> PvpGame.Fighter:
		return g.slots.filter(func(f): return f.team != g.me.team)[0]

	## Hunts enemies until you have `n` more kills.
	func hunt(n: int, sec: float) -> void:
		var want := g.player.kills + n
		var t := 0.0
		while g.player.kills < want and t < sec:
			var f = foes()
			if g.player.alive and not f.is_empty() and face(f[0]):
				await wait(0.1)
				for i in 25:
					if not f[0].alive or f[0].body == null or not g.player.alive:
						break
					aim(f[0].body.global_position + Vector3.UP * 1.15)
					Input.action_press("fire")
					await wait(0.05)
					t += 0.05
				Input.action_release("fire")
				if g.player.current_gun().mag < 5:
					g.player.refill_ammo(g.player.current_gun().id)
			await wait(0.1)
			t += 0.1
		check("you can kill enemies", g.player.kills >= want, "kills %d" % g.player.kills)

	func _solo() -> void:
		await start(args[1] if args.size() > 1 else "downtown")
		check("8 spots, 7 bots, 4 a side", g.slots.size() == 8 and g.slots.filter(func(f): return f.bot).size() == 7 and g.slots.filter(func(f): return f.team == 0).size() == 4)
		note("places to come back: %d, teams start %.0f m apart" % [g._places.size(), g._sides[0].distance_to(g._sides[1])])
		# how the fight goes with nobody touching anything
		var still := {}
		var stuck := []
		var was := {}
		var low := 0
		for i in 120:
			await wait(1.0)
			for f in g.slots:
				if f.bot and f.alive and f.body:
					var key := [f.id, f.life]
					if was.has(key) and was[key].distance_to(f.body.global_position) < 0.3:
						var why := "fighting" if f.body._sees else ("searching" if f.body._lost < PvpBot.FORGETS else "wandering")
						still[why] = still.get(why, 0) + 1
						if why != "fighting":
							stuck.append([f.body.global_position.snapped(Vector3.ONE * 0.1), f.body._goal.snapped(Vector3.ONE * 0.1), f.body._last_seen.snapped(Vector3.ONE * 0.1)])
					was[key] = f.body.global_position
					if f.body.global_position.y < -1.0:
						low += 1
		note("after 2 minutes: score %s, time left %.0f, seconds standing still, all bots together: %s" % [g.score, g.time_left, still])
		note("stood still at, going to, last saw someone: %s" % [stuck.slice(0, 12)])
		for f in g.slots:
			note("   %s %s  %d kills %d deaths (%s)" % [Teams.title(f.team), f.name, f.kills, f.deaths, f.gun])
		check("bots of both teams get kills", g.score[0] > 0 and g.score[1] > 0)
		check("nobody fell through the floor", low == 0, low)
		check("kills and deaths add up", g.slots.reduce(func(a, f): return a + f.kills - f.deaths, 0) == 0)
		await until("you're alive", func(): return g.me.alive)
		# hitboxes sit where the soldier is
		await until("an enemy is alive", func(): return not foes().is_empty())
		var e: PvpGame.Fighter = foes()[0]
		var heights := []
		for a: Area3D in (e.body.find_children("*", "PvpBody", false, false)[0] as PvpBody)._areas:
			heights.append("%s %.2f" % [a.get_meta("part"), a.global_position.y - e.body.global_position.y])
		note("hitboxes: " + ", ".join(heights))
		g.me.shield = 1e9
		await hunt(3, 60.0)
		g.me.shield = 0.0
		var deaths := g.me.deaths
		g._deal(rival(), g.me, 60.0, false, false, Vector3.FORWARD)
		check("you're hurt", is_equal_approx(g.player.health, 40.0) or g.player.health < 40.0, g.player.health)
		g._deal(rival(), g.me, 60.0, false, false, Vector3.FORWARD)
		check("you die", not g.player.alive and g.me.deaths == deaths + 1)
		await until("you come back", func(): return g.player.alive and g.player.health > 0.0, 6.0)
		check("with two full guns", g.player.guns.size() == 2 and g.player.current_gun().id == g.my_gun())
		g.switch_team()
		check("you switched", g.me.team == 1 and g.slots.filter(func(f): return f.team == 0).size() == 4 and not g.player.alive)
		await until("you come back on the other team", func(): return g.player.alive, 6.0)
		g.score[1] = g.KILLS_TO_WIN
		await until("the match ends", func(): return not g.running, 2.0)
		check("the scoreboard is up and you can't move", g.board._table.visible and not g.player.input_enabled)
		await until("the next match starts", func(): return g.running and g.me.alive, 15.0)
		check("from zero", g.score[0] + g.score[1] < 3 and g.player.input_enabled, g.score)
		g.time_left = 0.1
		await until("time runs out", func(): return not g.running, 2.0)
		done()

	func _host() -> void:
		Net.host(Net.MAX_PVP)
		Net.start_game("downtown", "pvp")
		await in_match()
		var people := func(): return g.slots.filter(func(f): return not f.bot).size()
		await until("two people joined a running match", func(): return people.call() == 3, 90.0)
		check("still 8, 4 a side", g.slots.size() == 8 and g.slots.filter(func(f): return f.team == 0).size() == 4, g.slots.map(func(f): return [f.name, f.team]))
		for f in g.slots:
			if not f.bot and f != g.me:
				await until("%s is in the match" % f.name, func(): return f.alive and f.body and f.body.global_position.y > -20.0)
				check("and isn't run by a bot", not f.body is PvpBot)
		await until("somebody online got a kill", func(): return g.slots.any(func(f): return not f.bot and f != g.me and f.kills > 0), 60.0)
		await until("one left and a bot has the spot", func(): return people.call() == 2 and g.slots.size() == 8, 90.0)
		await until("the other left too", func(): return people.call() == 1, 90.0)
		await wait(2.0)
		check("7 bots again", g.slots.filter(func(f): return f.bot).size() == 7)
		await until("they all come back to life", func(): return g.slots.filter(func(f): return f.alive).size() >= 5, 10.0)
		done()

	func _join() -> void:
		var second: bool = args[1] != "Ann"
		Settings.player_name = args[1]
		await wait(12.0 if second else 6.0)
		Net.join("127.0.0.1")
		await in_match()
		check("the bodies here match who's alive", true, g.slots.map(func(f): return "%s %s" % [f.name, "up" if f.body else "-"]))
		check("team %s" % Teams.title(g.me.team), g.slots.size() == 8)
		await wait(2.0)
		check("nobody is stuck out of sight", g.slots.filter(func(f): return f.body and f.body.global_position.y < -20.0).is_empty())
		await hunt(2, 60.0)
		check("the host counted them", g.me.kills == g.player.kills, "%d here, %d there" % [g.player.kills, g.me.kills])
		for i in 20:                               # stand in front of enemies until one does it
			var f = foes()
			if not g.player.alive:
				break
			if not f.is_empty():
				face(f.pick_random())
			await wait(2.5)
		check("I got killed by someone", not g.player.alive or g.me.deaths > 0, "%d deaths" % g.me.deaths)
		await until("and came back", func(): return g.player.alive and g.player.health > 0.0, 8.0)
		if second:
			var t := g.me.team
			g.switch_team()
			await until("switched team", func(): return g.me.team != t, 5.0)
			await until("and came back there", func(): return g.player.alive, 8.0)
			await wait(3.0)
		else:
			await wait(8.0)
		Net.leave()
		done()

	func shot(n: String) -> void:
		await get_tree().process_frame
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_jpg("%s/%s.jpg" % [args[1], n], 0.92)

	func _look() -> void:
		await get_tree().process_frame
		var menu := get_tree().current_scene
		get_tree().change_scene_to_file("res://scenes/main_menu.tscn")
		await wait(1.0)
		menu = get_tree().current_scene
		menu._open_pvp()
		await wait(0.5)
		await shot("menu")
		await start(args[2] if args.size() > 2 else "downtown")
		g.me.shield = 1e9
		await wait(1.0)
		await shot("start")
		for f in g.slots:                          # everyone stands still for the pictures
			if f.body:
				f.body.set_physics_process(false)
				f.body._speed = 0.0
		# the two teams side by side in front of you
		var at := g.player.global_position
		var pos := g.player.global_basis
		var i := 0
		for f in g.slots:
			if f.body:
				var p := at - pos.z * 4.5 + pos.x * (i - 3) * 0.95
				f.body._target_pos = p
				f.body.global_position = p
				f.body._doing = RemotePlayer.AIMING if i % 2 else 0
				f.body._target_yaw = g.player.rotation.y + PI
				i += 1
		await wait(1.5)
		await shot("teams")
		var victim: PvpGame.Fighter = foes()[0]
		g._deal(g.me, victim, 500.0, true, false, -pos.z)
		g._deal(g.me, foes()[0], 500.0, false, false, -pos.z)
		await wait(0.7)
		await shot("falling")
		await wait(1.6)
		await shot("killed")
		Input.action_press("scoreboard")
		await wait(0.5)
		await shot("scoreboard")
		Input.action_release("scoreboard")
		done()


func _ready() -> void:
	var d := Driver.new()
	d.args = OS.get_cmdline_user_args()
	get_tree().root.add_child.call_deferred(d)
