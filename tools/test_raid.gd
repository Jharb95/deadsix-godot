extends Node
## Dev tool: checks raids and the home base. Give every copy its own XDG_DATA_HOME, or it uses your real save.
##   godot --headless --fixed-fps 60 --path . res://tools/test_raid.tscn -- solo [map]
##       home, shop, pack, go in, loot, get wanted, kill, body cam, get arrested, die, get out
##   godot --headless --path . res://tools/test_raid.tscn -- host [map]     and, at the same time, twice:
##   godot --headless --path . res://tools/test_raid.tscn -- join <Ann or Cop>
##   godot --headless --fixed-fps 60 --path . res://tools/test_raid.tscn -- watch [map]     only bots, a whole raid
##   godot --path . res://tools/test_raid.tscn -- look <out_dir> [map]      pictures

class Driver extends Node:
	var args: PackedStringArray
	var fails := 0
	var g: RaidGame
	var h: HomeBase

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
			if b.text.begins_with(text):
				b.button_pressed = b.toggle_mode
				b.pressed.emit()
				return
		check("there is a button " + text, false)

	func done() -> void:
		note("DONE, %d failed" % fails)
		get_tree().quit(1 if fails else 0)

	func _ready() -> void:
		process_mode = Node.PROCESS_MODE_ALWAYS
		Settings.quality = 0
		Net.left.connect(func(m): note("left: " + m))
		Net.failed.connect(func(m): note("failed: " + m))
		call_deferred("_" + args[0])

	func home() -> void:
		Loading.go("res://scenes/home.tscn")
		await at_home()

	func at_home() -> void:
		await until("home", func():
			h = get_tree().current_scene as HomeBase
			return h != null and h._cash != null and not Loading.busy(), 60.0)
		h._close()

	func in_city() -> void:
		await until("in the city", func():
			g = get_tree().current_scene as RaidGame
			return g != null and g.me != null and g.me.alive and g.how == "" and not Loading.busy(), 90.0)
		if g == null:
			done()
			await wait(5.0)
			return
		g.set_paused(false)

	func go(map_id: String) -> void:
		h._open_door()
		h._screen._maps.chosen = map_id
		click(h._screen, "GO IN")
		await in_city()

	func box_with(kind := "") -> LootBox:
		for b: LootBox in g.boxes.values():
			if b.is_city() and not b.empty and not b.rolled and (kind == "" or b.kind == kind):
				return b
		return null

	func stand(at: Vector3, look: Vector3) -> void:
		g.player.global_position = at + Vector3.UP * 0.05
		g.player.velocity = Vector3.ZERO
		aim(look)

	func aim(at: Vector3) -> void:
		var p := g.player
		var d := at - p.camera.global_position
		p.rotation.y = atan2(-d.x, -d.z)
		p.pitch = atan2(d.y, Vector2(d.x, d.z).length())
		p.recoil_offset = Vector2.ZERO

	func foe() -> PvpGame.Fighter:
		for f in g.slots:
			if f.alive and f.body and f.team != g.me.team and f.team != RaidGame.COPS:
				return f
		return null

	var _safe := false
	var _keep: PvpGame.Fighter = null           # and nobody can hurt them either

	func safe(on: bool) -> void:               # nobody can hurt you, also after you shoot
		_safe = on
		g.me.shield = 1e9 if on else 0.0

	func _process(_d: float) -> void:
		if _safe and is_instance_valid(g) and g.me:
			g.me.shield = 1e9
			if _keep:
				_keep.shield = 1e9

	func go_home() -> void:
		await wait(0.5)
		check("the end is on the screen", g.board._result != null)
		click(g.board._result, "Go home")
		await at_home()

	func _solo() -> void:
		var map: String = args[1] if args.size() > 1 else "downtown"
		get_tree().change_scene_to_file("res://scenes/main_menu.tscn")
		await wait(0.5)
		click(get_tree().current_scene, "Extraction")
		await at_home()
		check("you start with a gun, a pistol and things in the stash", Profile.kit.worn["primary"] != null and Profile.kit.worn["sidearm"] != null and Profile.stash.any(func(s): return s != null))
		# ---- shop
		h._open_shop()
		var cash := Profile.cash
		(h._screen as ShopScreen).buy("bandage", 1)
		check("bought a bandage", Profile.cash == cash - Items.price("bandage"), Profile.cash)
		(h._screen as ShopScreen).buy("barrett", 1)
		check("can't afford a Barrett", Profile.cash == cash - Items.price("bandage"))
		cash = Profile.cash
		(h._screen as ShopScreen)._sell(0)
		check("sold something", Profile.cash > cash and Profile.stash[0] == null, Profile.cash)
		for i in 3:
			(h._screen as ShopScreen)._tab = i
			(h._screen as ShopScreen).refresh()
		h._close()
		# ---- stash
		h._open_stash()
		var bag: BagScreen = h._screen
		await wait(0.1)
		var worth := Items.total(Profile.stash) + Items.total(Profile.kit.everything())
		var at := func(w: String, i := 0) -> ItemSlot:
			for s in bag._slots + bag._others:
				if s.where == w and s.index == i:
					return s
			return null
		for i in 300:                                  # throw things around at random
			var all := bag._slots + bag._others
			var a: ItemSlot = all.pick_random()
			if randf() < 0.3:
				bag.quick(a)
			elif a.stack:
				bag.move(a, all.pick_random(), randi_range(1, a.stack["n"]))
		var after := Items.total(Profile.stash) + Items.total(Profile.kit.everything())
		check("300 random moves lose nothing and make nothing", after == worth, "%d, %d" % [worth, after])
		h._close()
		Profile.stash.fill(null)
		Profile.kit.clear()
		Profile._first_time()
		h._hold_gun()
		check("saved and read back the same", JSON.stringify(Kit.from_dict(JSON.parse_string(JSON.stringify(Profile.kit.to_dict()))).to_dict()) == JSON.stringify(Kit.from_dict(Profile.kit.to_dict()).to_dict()))
		# ---- into the city
		await go(map)
		note("%d fighters, %d containers, exits: %s" % [g.slots.size(), g.boxes.size(), g.exits.map(func(e): return e.title)])
		check("four cops, squads of three", g.slots.filter(func(f): return f.team == RaidGame.COPS).size() == 4 and g.slots.size() == g._squads * 3 + 4)
		check("everybody is in", g.slots.all(func(f): return f.alive or f.extra.has("spare")))
		check("enough to loot, and exits", g.boxes.size() >= 15 and g.exits.size() >= 3)
		for e in g.exits:
			check("exit can be reached: " + e.title, NavigationServer3D.map_get_closest_point(g.get_world_3d().navigation_map, e.global_position).distance_to(e.global_position) < 1.0)
		var close := 0
		for a in g._squads:
			for b in a:
				if g._starts[a][0].distance_to(g._starts[b][0]) < 12.0:
					close += 1
		check("squads start apart", close == 0, close)
		safe(true)
		check("your guns are the ones you packed", g.player.guns.size() == 2 and g.player.guns[0].id == "mp5" and g.player.guns[0].reserve == 120, g.player.guns.map(func(x): return [x.id, x.mag, x.reserve]))
		# shooting uses up what you carry
		g.player.input_enabled = true
		Input.action_press("fire")
		await wait(0.8)
		Input.action_release("fire")
		var shot: int = 30 - int(g.kit.worn["primary"]["mag"])
		check("shots come off the magazine you carry", shot > 3, shot)
		g.player.start_reload()
		await wait(4.0)
		check("a reload comes out of your pocket", g.kit.count("ammo_9mm") == 120 - shot, g.kit.count("ammo_9mm"))
		# plates and healing
		g.player.start_plate()
		await wait(1.6)
		check("a plate from your pocket", g.kit.count("plate") == 0 and g.player.armor == 100.0 and g.kit.worn["vest"]["armor"] == 100.0, g.player.armor)
		g.player.health = 40.0
		await wait(4.0)
		check("health doesn't come back by itself", g.player.health == 40.0)
		g.heal()
		await wait(3.0)
		check("a bandage helps", g.player.health == 75.0 and g.kit.count("bandage") == 2, g.player.health)
		# ---- loot
		var b := box_with()
		stand(b.front(), b.interact_point())
		await wait(0.2)
		check("the prompt shows", g.player.interact_target is LootBox, g.hud._prompt.text)
		check("not wanted yet", g.me.flags & RaidGame.WANTED == 0)
		b.interact(g.player)
		await wait(6.5 if b.kind == "safe" else 1.2)
		check("the bag is open next to the container", g.board.bag != null and g.looking_in == b and b.stacks.size() > 0, b.stacks)
		check("and you're wanted", g.me.flags & RaidGame.WANTED != 0)
		var loot := Items.total(b.stacks)
		var had := Items.total(g.kit.everything())
		g.board.bag.take_all()
		await wait(0.2)
		check("took it all", Items.total(g.kit.everything()) == had + loot and b.empty, "%d + %d" % [had, loot])
		await wait(0.1)
		var some: ItemSlot = null
		for s in g.board.bag._slots:
			if s.where in ["pack", "pockets"] and s.stack:
				some = s
		var value := Items.total(g.kit.everything())
		var thrown := Items.worth(some.stack)
		g.board.bag._throw(some, some.stack["n"])
		check("threw something on the ground", g.boxes.values().any(func(x): return x.kind == "bag") and Items.total(g.kit.everything()) == value - thrown)
		g.board.close_top()
		check("closed", g.board.bag == null and g.player.input_enabled)
		g.board.toggle_map()
		await wait(0.2)
		g.board.toggle_map()
		# ---- kill somebody
		await wait(3.0)
		var f := foe()
		var trail: int = g._trails[f.id].size()
		g._deal(g.me, f, 40.0, false, false, Vector3.FORWARD)
		check("they're hurt", f.hp < 100.0 or f.extra["armor"] < 100.0)
		g._deal(g.me, f, 500.0, true, false, Vector3.FORWARD)
		await wait(0.2)
		check("they're dead, with a body to search", not f.alive and g.boxes.values().any(func(x): return x.kind == "body" and x.title == f.name and x.stacks.size() > 1))
		check("you got their body cam", not g.route.is_empty() and g.route["list"][0][0] == f.name and g.route_line().size() >= trail - 1, [trail, g.route_line().size(), g.route.get("list", []).size()])
		g.board.toggle_footage()
		await wait(2.0)
		check("the footage plays", g.board.cam.playing() and g.board.cam._ghosts.size() == g.route["list"].size() - 1, [g.board.cam.playing(), g.board.cam._ghosts.size(), g.route])
		g.board.toggle_footage()
		await wait(0.1)
		# ---- arrested
		for e in g.slots:
			if e.team == RaidGame.COPS and e.body:
				e.body._target_pos = g._walkable(g.player.global_position + Vector3(1.5, 0, 0))
				e.body.global_position = e.body._target_pos
				break
		var cops := func(): return g.slots.filter(func(x): return x.team == RaidGame.COPS and x.alive and x.body)
		await until("a cop is around", func(): return not cops.call().is_empty(), 90.0)
		var cop: PvpGame.Fighter = cops.call()[0]
		safe(false)
		g.player.health = 100.0
		g.me.flags |= RaidGame.WANTED
		g.put_hands_up(true)
		check("hands up", g.player.hands_up and g.gave_up(g.me))
		cop.body._target_pos = g.player.global_position + Vector3(1.0, 0, 0)
		cop.body.global_position = cop.body._target_pos
		g.arrest(cop, g.me)
		check("arrested: the loot is gone, the guns aren't", g.how == "arrested" and Profile.kit.worn["primary"] != null and Profile.kit.pack.all(func(s): return s == null) and Profile.kit.worn["bag"] != null, g.seized.size())
		await go_home()
		# ---- die
		await go(map)
		var guns := g.kit.everything().size()
		safe(false)
		g._deal(foe(), g.me, 500.0, false, false, Vector3.FORWARD)
		check("dead, and everything's gone", g.how == "died" and Profile.kit.everything().is_empty())
		check("it's in your body", g.boxes.values().any(func(x): return x.kind == "body" and x.stacks.size() == guns), guns)
		await go_home()
		check("a free pistol at home", Profile.kit.worn["sidearm"] != null)
		# ---- get out
		await go(map)
		safe(true)
		g.kit.add(Items.stack("gold", 1))
		await wait(0.2)
		stand(g.exits[0].global_position, g.exits[0].global_position + Vector3.FORWARD * 5)
		await wait(ExitZone.HOLD + 0.6)
		check("got out with the gold", g.how == "left" and Profile.kit.count("gold") == 1, g.how)
		await go_home()
		# ---- a shift as a cop
		Profile.settings["role"] = "cop"
		cash = Profile.cash
		await go(map)
		safe(true)
		check("police gear", g.cop and g.kit != Profile.kit and g.player.guns[0].id == "m4")
		f = foe()
		_keep = f
		g._make_wanted(f, "")
		(f.body as RaidBot).giving_up = 30.0
		stand(f.body.global_position + Vector3(1.3, 0, 0), f.body.global_position + Vector3.UP * 1.2)
		await wait(0.3)
		check("the prompt to arrest", g.player.interact_target is CuffPoint, g.hud._prompt.text)
		if g.player.interact_target:
			g.player.interact_target.interact(g.player)
		await wait(3.4)
		check("arrested them and got paid", not f.alive and g.pay >= RaidGame.PAY_ARREST, g.pay)
		g.time_left = 0.05
		await until("the shift ends with the clock", func(): return g.how == "shift", 3.0)
		check("paid out, your own things untouched", Profile.cash == cash + g.pay and Profile.kit.count("gold") == 1, Profile.cash)
		await go_home()
		Profile.settings["role"] = "squad"
		# ---- time runs out
		await go(map)
		g.time_left = 0.05
		await until("locked down", func(): return g.how == "lockdown", 3.0)
		await go_home()
		# ---- giving up
		await go(map)
		g._to_menu()
		await wait(0.2)
		check("asks first", g.board._ask != null and g.how == "")
		click(g.board._ask, "Give up")
		await wait(1.0)
		check("back in the menu with nothing", Profile.kit.everything().is_empty() and get_tree().current_scene.name != "Raid")
		done()

	## A whole raid with only bots, to see how it goes.
	func _watch() -> void:
		Profile.open()
		Profile.settings["mates"] = false
		Settings.map_id = args[1] if args.size() > 1 else "downtown"
		get_tree().change_scene_to_file("res://scenes/raid.tscn")
		await in_city()
		g.me.alive = false                          # out of the way
		g.player.global_position = Vector3(0, -500, 0)
		g.player.noclip = true
		var still := {}
		var was := {}
		var low := 0
		var t0 := Time.get_ticks_msec()
		var game0 := g._clock
		var t := 0
		while g.running and t < 1500:
			await wait(1.0)
			t += 1
			for f in g.slots:
				if f.bot and f.alive and f.body:
					var b := f.body as RaidBot
					if b.global_position.y < -6.0:            # the canal is 3.4 deep
						low += 1
					if was.has([f.id, f.life]) and was[[f.id, f.life]].distance_to(b.global_position) < 0.2:
						var k := ("cop " if f.team == RaidGame.COPS else "") + ("fighting" if b._sees else "searching" if b._crouch > 0.5 else "leaving" if b._way_out else "waiting")
						still[k] = still.get(k, 0) + 1
					was[[f.id, f.life]] = b.global_position
			if t % 60 == 0:
				note("%4d s: %d alive, %d wanted, %d cops, emptied %d of %d, bodies %d" % [t, g.slots.filter(func(f): return f.alive).size(),
					g.slots.filter(func(f): return f.alive and f.flags & RaidGame.WANTED).size(), g.slots.filter(func(f): return f.alive and f.team == RaidGame.COPS).size(),
					g.boxes.values().filter(func(b): return b.empty).size(), g.boxes.size(), g.boxes.values().filter(func(b): return b.kind == "body").size()])
		note("stood still, seconds of all together: %s" % still)
		note("%s" % [g.slots.map(func(f): return "%s k%d %s" % [f.name, f.kills, f.extra.get("arrests", "")])])
		note("%.0f game seconds took %.0f real ones" % [g._clock - game0, (Time.get_ticks_msec() - t0) / 1000.0])
		check("nobody fell out of the world", low == 0, low)
		done()

	func _host() -> void:
		await home()
		h.host()
		Settings.map_id = args[1] if args.size() > 1 else "downtown"
		Settings.player_name = "Hal"
		await until("two friends in the group", func(): return Net.players.size() == 3, 60.0)
		h.go_in()
		await in_city()
		safe(true)
		var person := func(n: String): 
			for f in g.slots:
				if f.name == n and not f.bot:
					return f
			return null
		await until("Ann came in", func(): return person.call("Ann") != null and person.call("Ann").alive, 60.0)
		await until("Cop came in", func(): return person.call("Cop") != null and person.call("Cop").alive, 60.0)
		check("Ann is in the squad, Cop is a cop", person.call("Ann").team == g.me.team and person.call("Cop").team == RaidGame.COPS)
		await until("Ann looted something and is wanted", func(): return person.call("Ann").flags & RaidGame.WANTED != 0, 60.0)
		await until("Ann got arrested by Cop", func(): return person.call("Ann") == null or not person.call("Ann").alive, 90.0)
		await until("Ann came back", func(): return person.call("Ann") != null and person.call("Ann").alive, 90.0)
		await wait(4.0)
		note("the host goes home")
		g.player.global_position = g.exits[0].global_position + Vector3.UP * 0.1
		await until("out", func(): return g.how == "left", 15.0)
		await wait(1.0)
		check("told that friends are still in there", g.others_inside())
		await go_home()
		await wait(6.0)
		done()

	func _join() -> void:
		Settings.player_name = args[1]
		await home()
		Profile.settings["role"] = "cop" if args[1] == "Cop" else "squad"
		h.join("127.0.0.1")
		await until("connected", func(): return Net.players.size() >= 2, 30.0)
		await wait(8.0)
		h._ready_to_go = false
		h.go_in()
		await in_city()
		check("everybody has a body here", g.slots.filter(func(f): return f.alive and f != g.me and f.body == null).is_empty())
		check("the same containers and exits", g.boxes.size() >= 15 and g.exits.size() >= 3, g.boxes.size())
		var other := func(n: String) -> PvpGame.Fighter:
			for f in g.slots:
				if f.name == n and not f.bot:
					return f
			return null
		if args[1] == "Ann":
			var b := box_with()
			while b.kind == "safe":
				b = g.boxes.values().filter(func(x): return x.is_city() and x.kind != "safe" and not x.empty).pick_random()
			stand(b.front(), b.interact_point())
			await wait(0.3)
			g.search(b)
			await until("the host says what's inside", func(): return g.board.bag != null and b.stacks.size() > 0, 5.0)
			var had := Items.total(g.kit.everything())
			var loot := Items.total(b.stacks)
			g.board.bag.take_all()
			await wait(1.0)
			check("took it", Items.total(g.kit.everything()) == had + loot and b.empty, [had, loot, Items.total(g.kit.everything())])
			g.board.close_top()
			check("wanted", g.me.flags & RaidGame.WANTED != 0)
			g.player.health = 100.0
			g.put_hands_up(true)
			await until("arrested", func(): return g.how != "", 80.0)
			check("by a cop", g.how == "arrested", g.how + " " + g.by_whom)
			await go_home()
			check("still connected, gear kept", Net.online and Profile.kit.worn["primary"] != null)
			h.go_in()
			await in_city()
		else:
			check("a cop", g.cop)
			await until("Ann has her hands up", func():
				var a = other.call("Ann")
				return a != null and a.alive and a.body and a.body._doing & RemotePlayer.HANDS_UP != 0, 60.0)
			var a: PvpGame.Fighter = other.call("Ann")
			g._shout()
			stand(a.body.global_position + Vector3(1.0, 0, 0), a.body.global_position + Vector3.UP)
			await wait(0.4)
			g.start_cuffing(a.body)
			await until("paid for the arrest", func(): return g.pay >= RaidGame.PAY_ARREST, 8.0)
			await wait(1.0)
			note("pay %d" % g.pay)
		await until("the host went home and my raid ended well", func(): return g.how != "", 90.0)
		check("nothing lost", g.how in ["lost", "shift"] or not g.player.alive, g.how)
		await go_home()
		done()

	func shot(n: String) -> void:
		await get_tree().process_frame
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_jpg("%s/%s.jpg" % [args[1], n], 0.92)
		note("picture " + n)

	func _look() -> void:
		var only: String = args[3] if args.size() > 3 else ""
		Profile.open()
		Profile.stats["raids"] = 1
		await home()
		await wait(0.6)
		if only in ["", "home"]:
			await shot("home")
			h.player.global_position = Vector3(2.6, 0.05, 1.2)
			h.player.rotation.y = 1.25
			await wait(0.4)
			await shot("home_stash")
			h.player.global_position = Vector3(0.2, 0.05, -0.6)
			h.player.rotation.y = -PI / 2
			await wait(0.4)
			await shot("home_door")
			for s in [Items.stack("cash", 14), Items.stack("gold", 2), Items.stack("watch"), Items.stack("jewelry", 2), Items.loaded("scar"), Items.loaded("svd"), Items.stack("electronics", 6),
					Items.stack("laptop"), Items.stack("scrap", 12), Items.stack("cloth", 9), Items.stack("medkit"), Items.stack("bag_large"), Items.stack("food", 3), Items.stack("water", 2)]:
				Profile.store(s)
			h._open_stash()
			await wait(0.5)
			await shot("stash")
			h._open_shop()
			await wait(0.5)
			await shot("shop")
			h._open_door()
			await wait(0.5)
			await shot("door")
			h._show_help()
			await wait(0.5)
			await shot("help")
			h._close()
		if only == "home":
			done()
			return
		Settings.map_id = args[2] if args.size() > 2 else "downtown"
		Loading.go("res://scenes/raid.tscn", Settings.map_id)
		await wait(0.6)
		await shot("loading")
		await in_city()
		safe(true)
		await wait(1.0)
		await shot("start")
		var b := box_with("safe")
		if b == null:
			b = box_with()
		stand(b.front() + b.global_basis.z * 0.5, b.interact_point())
		await wait(0.5)
		await shot("container")
		g.search(b)
		await wait(8.5)
		await shot("search")
		g.board.close_top()
		var e := g.exits[0]
		var from := g._walkable(e.global_position + (g._places.pick_random() - e.global_position).normalized() * 11.0)
		stand(from, e.global_position + Vector3.UP * 2.0)
		await wait(1.5)
		await shot("exit")
		# somebody gives up in front of you
		for f in g.slots:
			if f.body:
				f.body.set_physics_process(false)
				f.body._speed = 0.0
		var f := foe()
		var p := g.player.global_position - g.player.global_basis.z * 2.6
		f.body._target_pos = p
		f.body.global_position = p
		f.body._target_yaw = g.player.rotation.y + PI
		f.body._doing = RemotePlayer.HANDS_UP
		g.player.pitch = 0.0
		await wait(1.2)
		await shot("hands_up")
		f.body._doing = 0
		await wait(0.6)
		g._deal(g.me, f, 500.0, false, false, -g.player.global_basis.z)
		await wait(1.2)
		g.board.toggle_footage()
		await wait(1.6)
		await shot("body_cam")
		g.board.toggle_footage()
		g._deal(g.me, foe(), 500.0, false, false, Vector3.FORWARD)          # one who walked here by themselves
		g.board.toggle_footage()
		await wait(2.5)
		await shot("body_cam_2")
		g.board.toggle_footage()
		g.board.toggle_map()
		await wait(0.4)
		await shot("map")
		g.board.toggle_map()
		g._stop_police("Officer Bell")
		await wait(0.3)
		await shot("order")
		g.kit.add(Items.stack("gold", 1))
		g.kit.add(Items.stack("jewelry", 2))
		g.by_whom = e.title
		g._finish("left")
		await wait(0.8)
		await shot("result")
		done()


func _ready() -> void:
	var d := Driver.new()
	d.args = OS.get_cmdline_user_args()
	get_tree().root.add_child.call_deferred(d)
