extends Node
## Dev tool: the level builder. Builds with a pretend mouse and keyboard, checks undo, saving,
## the problem check and prices, then plays the map and sees zombies reach you.
##     godot --headless --fixed-fps 60 --path . res://tools/test_level.tscn
## Add  -- build  (or pieces, play, tall, big) for only that part.
## -- floors <folder>  and  -- floors_played <folder>  take pictures of a tall building.
## With a folder as argument (and a screen) it saves pictures there instead.
## -- skies  makes the little sky pictures in assets/skies again.

var id := "my:test_level_builder"
var _bad := 0
var ed: LevelEditor
var out := ""


func _ready() -> void:
	_go.call_deferred()


func ok(what: String, good: bool, more: Variant = "") -> void:
	print("TEST %s: %s %s" % ["ok  " if good else "FAIL", what, more])
	if not good:
		_bad += 1


func frames(n := 3) -> void:
	for i in n:
		await get_tree().physics_frame
		await get_tree().process_frame


func mouse(button: int, down: bool, at: Vector2, shift := false) -> void:
	var e := InputEventMouseButton.new()
	e.button_index = button
	e.pressed = down
	e.position = at
	e.shift_pressed = shift
	get_viewport().push_input(e, true)


func move(at: Vector2) -> void:
	var e := InputEventMouseMotion.new()
	e.position = at
	get_viewport().push_input(e, true)


func key(code: Key, ctrl := false) -> void:
	var e := InputEventKey.new()
	e.keycode = code
	e.physical_keycode = code
	e.ctrl_pressed = ctrl
	e.pressed = true
	get_viewport().push_input(e, true)


func screen(p: Vector3) -> Vector2:
	return ed.cam.unproject_position(p)


func click(p: Vector3) -> void:
	mouse(MOUSE_BUTTON_LEFT, true, screen(p))
	mouse(MOUSE_BUTTON_LEFT, false, screen(p))
	await frames()


func drag(a: Vector3, b: Vector3) -> void:
	mouse(MOUSE_BUTTON_LEFT, true, screen(a))
	await frames(2)
	for i in 8:
		move(screen(a.lerp(b, (i + 1) / 8.0)))
		await frames(1)
	mouse(MOUSE_BUTTON_LEFT, false, screen(b))
	await frames()


func count(piece: String) -> int:
	return ed.items.values().filter(func(i): return i["p"] == piece).size()


func shot(n: String) -> void:
	await frames(4)
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("%s/%s.png" % [out, n])


func open(data: Dictionary) -> void:
	LevelData.save_map(id, data)
	LevelData.editing = id
	ed = (load("res://scenes/level_editor.tscn") as PackedScene).instantiate()
	add_child(ed)
	await frames()
	ed.ui.close_windows()


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var parts := {"build": _build, "pieces": _pieces, "play": _play, "tall": _tall, "big": _big, "skies": _sky_pictures,
		"floors": _floor_pictures, "floors_played": _floors_played}
	if args.is_empty():
		for part in ["build", "pieces", "play", "tall", "big"]:
			await parts[part].call()
	elif parts.has(args[0]):
		out = args[1] if args.size() > 1 else ""
		id += "_" + args[0]            # so several can run at the same time
		await parts[args[0]].call()
	else:
		out = args[0]
		await _pictures()
	if FileAccess.file_exists(LevelData.path_of(id)):
		DirAccess.remove_absolute(LevelData.path_of(id))
	print("TEST done, %d failed" % _bad)
	get_tree().quit(1 if _bad else 0)


func _build() -> void:
	await open(LevelData.blank("Test"))
	ed.cam.position = Vector3(0, 26, 22)
	await frames()
	var before := ed.items.size()
	# a row of walls, pulled out with the mouse
	ed.set_tool("wall_brick")
	await drag(Vector3(-8, 0, -6), Vector3(4, 0, -6))
	ok("dragging makes a row of 4 walls", count("wall_brick") == 4, count("wall_brick"))
	key(KEY_Z, true)
	await frames()
	ok("undo takes the whole row away", ed.items.size() == before, ed.items.size())
	key(KEY_Y, true)
	await frames()
	ok("redo brings it back", count("wall_brick") == 4)
	# floors fill an area
	ed.set_tool("floor_marble")
	await drag(Vector3(-8, 0, 2), Vector3(0, 0, 6))
	ok("dragging fills 3 x 2 floors", count("floor_marble") == 6, count("floor_marble"))
	# turn, then place
	ed.set_tool("wall_brick")
	key(KEY_R)
	await click(Vector3(12, 0, 2))
	var last: Dictionary = ed.items.values()[-1]
	ok("R turns the piece", last["r"] == 90.0 and count("wall_brick") == 5, last)
	# a gun needs a wall
	ed.set_tool("gun_ak47")
	await click(Vector3(6, 0, 10))
	ok("no gun on the ground", count("gun_ak47") == 0)
	await click(Vector3(0, 1.6, -5.85))
	ok("gun on the wall", count("gun_ak47") == 1)
	if count("gun_ak47"):
		last = ed.items.values()[-1]
		ok("it hangs in front of the wall, facing out", absf(last["z"] + 5.82) < 0.02 and last["r"] == 0.0 and absf(last["y"] - 1.45) < 0.02, last)
		ed.set_price(ed.items.keys()[-1], 777)
		ok("price", ed.items.values()[-1].get("c") == 777)
	# put things on top of a container
	ed.set_tool("container_red")
	await click(Vector3(10, 0, 10))
	ed.set_tool("crate")
	await click(Vector3(10, 2.6, 10))
	last = ed.items.values()[-1]
	ok("crate stands on the container", last["p"] == "crate" and last["y"] > 2.4, last)
	# only one start
	ed.set_tool("start")
	await click(Vector3(4, 0, 14))
	ok("one player start", count("start") == 1)
	# select, move, copy, delete
	key(KEY_ESCAPE)
	var crate: int = ed.items.keys().filter(func(n): return ed.items[n]["p"] == "crate")[0]
	await drag(Vector3(10, 3.1, 10), Vector3(16, 3.1, 4))
	var c: Dictionary = ed.items[crate]
	ok("dragging moves it off, down to the ground", ed.selected == [crate] and c["y"] < 0.1 and c["x"] > 12, c)
	key(KEY_D, true)
	await frames()
	ok("copy", count("crate") == 2 and ed.selected.size() == 1)
	key(KEY_DELETE)
	await frames()
	ok("delete", count("crate") == 1)
	key(KEY_A, true)
	key(KEY_DELETE)
	await frames()
	ok("delete everything keeps the start", ed.items.size() == 1 and count("start") == 1)
	key(KEY_Z, true)
	await frames()
	ok("undo brings everything back", ed.items.size() > 15, ed.items.size())
	key(KEY_ESCAPE)
	# select with a box from above
	key(KEY_T)
	await frames()
	await drag(Vector3(23, 0, -23), Vector3(17, 0, -17))
	ok("a box selects what's in it", ed.selected.size() == 1, ed.selected.size())
	key(KEY_T)
	ed.set_tool("floor_marble")
	key(KEY_H)
	ed.set_tool("roof")
	ok("picking a roof shows the roofs again", ed.above_on)
	await click(Vector3(8, 4, -2))
	ok("roof sits at wall height", count("roof") == 1 and ed.items.values()[-1]["y"] == LevelPieces.WALL_H)
	ok("too small a map is refused", ed.set_size(32) != "" and ed.data["size"] == 48)
	ed.set_look("sky", "night")
	# saves by itself
	await get_tree().create_timer(1.5).timeout
	var back := LevelData.load_map(id)
	ok("saved by itself, reads back the same", back["items"].size() == ed.items.size() and back["sky"] == "night", back["items"].size())
	ok("same after a second trip", LevelData.to_text(LevelData.parse(LevelData.to_text(back))) == LevelData.to_text(back))
	# a building with three floors, then a floor on top of it
	ed.set_tool("set_tall")
	before = ed.items.size()
	await click(Vector3(8, 0, 8))
	ok("three floors in one click", ed.items.size() - before == LevelPieces.ready_made(3).size() and count("stairs") == 3, ed.items.size() - before)
	var open_floors := ed.nodes.values().filter(func(n): return not n.get_meta("holes", []).is_empty())
	ok("stairs open the floors above them", open_floors.size() >= 6, open_floors.size())
	key(KEY_PAGEUP)
	await frames()
	ok("on floor 2 the third floor is hidden", ed.floor_now == 1 and ed.nodes.values().any(func(n): return not n.visible))
	ed.set_tool("pillar")
	await click(Vector3(8, LevelPieces.STOREY, 8))
	last = ed.items.values()[-1]
	ok("a piece lands on floor 2", last["p"] == "pillar" and absf(last["y"] - LevelPieces.STOREY) < 0.02, last)
	key(KEY_ESCAPE)
	ed.select([ed.items.keys()[-1]])
	ed.shift_floor(1, true)
	await frames()
	ok("copy to the floor above", count("pillar") == 2 and ed.floor_now == 2 and absf(ed.items.values()[-1]["y"] - 2 * LevelPieces.STOREY) < 0.02)
	ed.set_floor(0)
	ed.set_above(true)
	for w in [["scenery", "forest"], ["scenery", "mountains"], ["scenery", "none"], ["edge", "low"], ["edge", "fence"], ["ground", "dirt"]]:
		ed.set_look(w[0], w[1])
	ed.ui.show_around(true)
	for s in LevelSky.LIST:
		ed.set_look("sky", s)
		await frames(1)
	ed.set_look("sky", "storm")
	ok("a thunderstorm brings rain and lightning", ed.data["weather"] == "storm")
	ed._weather.strike(ed.cam, true)
	await frames(10)
	for w in LevelWeather.LIST:
		ed.set_look("weather", w)
		await frames(2)
	ed.ui.show_around(false)
	# a spawn in a sealed room is noticed
	ed.queue_free()
	await frames()
	var shut := LevelData.blank("Shut")
	for w in [[-20, -18, 0], [-20, -22, 0], [-18, -20, 90], [-22, -20, 90]]:
		shut["items"].append(LevelData.piece("wall_brick", w[0], w[1], w[2]))
	await open(shut)
	var found := ed.find_problems()
	ok("walled-in spawn is noticed", found.size() == 1 and ed.selected.size() == 1, found)
	ed.queue_free()
	await frames()
	await open(LevelData.example())
	found = ed.find_problems()
	ok("example map has no problems", found.is_empty(), found)
	ed.queue_free()
	await frames()
	# junk in a map file
	ok("broken file", LevelData.parse("{nope").is_empty())
	var junk := LevelData.parse('{"name": 5, "size": 9999, "sky": "x", "items": [3, {"p": "nope"}, {"p": "barrel", "x": 1e9, "z": "a", "r": -90}, {"p": "start"}, {"p": "start"}]}')
	ok("junk is left out", junk["items"].size() == 2 and junk["size"] == 48 and junk["items"][0]["x"] == 24.0, junk)


## Every piece can be made in all three ways.
func _pieces() -> void:
	var n := 0
	for id in LevelPieces.all():
		for m in [LevelPieces.Mode.GAME, LevelPieces.Mode.EDIT, LevelPieces.Mode.GHOST]:
			var p := LevelPieces.make(id, m)
			add_child(p)
			if LevelPieces.bounds_of(p).size.length() < 0.1:
				ok("piece " + id, false, "nothing to see")
			p.queue_free()
			n += 1
	await frames()
	ok("made every piece", n == LevelPieces.all().size() * 3, LevelPieces.all().size())


func _play() -> void:
	LevelData.save_map(id, LevelData.example())
	Settings.map_id = id
	LevelData.testing = id
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	add_child(g)
	await frames(30)
	ok("game has the map", g.map is LevelMap and g.spawns.size() == 6 and g.box != null and g.box.spots.size() == 2, g.spawns.size())
	ok("way back to the builder in the pause menu", g._pause.find_child("Backtothelevelbuilder", true, false) != null)
	ok("start is on the ground", absf(g.player.global_position.y) < 0.2, g.player.global_position)
	g.player.god = true
	g.debug_set_round(3)
	await get_tree().create_timer(40.0).timeout
	var near := 0
	var stuck := []
	for z in get_tree().get_nodes_in_group("zombies"):
		if z.global_position.distance_to(g.player.global_position) < 3.5:
			near += 1
		else:
			stuck.append(z.global_position.snappedf(0.1))
	ok("zombies walk up to you", near >= 5, "%d near, others at %s" % [near, stuck])
	# up on the deck: they have to use the ramp
	g.player.global_position = Vector3(16, 2.2, 4)
	await get_tree().create_timer(18.0).timeout
	var up := 0
	for z in get_tree().get_nodes_in_group("zombies"):
		if z.global_position.y > 1.5:
			up += 1
	ok("zombies come up the ramp", up >= 3, up)
	g.queue_free()
	await frames()


## Zombies have to come up two flights of stairs to get you.
func _tall() -> void:
	var d := LevelData.blank("Tall")
	d["items"][0]["z"] = 16.0
	d["items"].append_array(LevelPieces.ready_made(3))
	LevelData.save_map(id, d)
	Settings.map_id = id
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	add_child(g)
	await frames(30)
	ok("nothing wrong with the tall building", g.map.problems.is_empty(), g.map.problems)
	g.player.god = true
	g.player.global_position = Vector3(0, 2 * LevelPieces.STOREY + 0.1, 3)
	g.debug_set_round(2)
	var highest := 0.0
	for i in 90:
		await get_tree().create_timer(1.0).timeout
		for z in get_tree().get_nodes_in_group("zombies"):
			highest = maxf(highest, z.global_position.y)
	var third := get_tree().get_nodes_in_group("zombies").filter(func(z): return z.global_position.y > 2 * LevelPieces.STOREY - 0.3).size()
	ok("zombies reach the third floor", third >= 3, "%d there, highest %.1f, at %s" % [third, highest, get_tree().get_nodes_in_group("zombies").map(func(z): return z.global_position.snappedf(0.1))])
	# one right under you must not hit you through the floor
	ok("you're still up there", g.player.global_position.y > 8.0, g.player.global_position)
	g.player.global_position = Vector3(30, 40, 0)
	g.player.velocity = Vector3.ZERO
	g.queue_free()
	await frames()


## The biggest map with the most pieces: how long things take.
func _big() -> void:
	var d := LevelData.blank("Big")
	d["size"] = 256
	for i in 40:
		for part in LevelPieces.ready_made(3):
			var it: Dictionary = part.duplicate()
			it["x"] += (i % 8) * 28 - 98
			it["z"] += (i / 8) * 40 - 80
			d["items"].append(it)
	d["items"] = d["items"].slice(0, LevelData.MAX_ITEMS)
	var t := Time.get_ticks_msec()
	d = LevelData.parse(LevelData.to_text(d))
	var parsed := Time.get_ticks_msec() - t
	t = Time.get_ticks_msec()
	var m := LevelMap.new(d)
	add_child(m)
	print("TEST big map: %d pieces, reading %d ms, building %d ms, problems %s" % [d["items"].size(), parsed, Time.get_ticks_msec() - t, m.problems])
	m.queue_free()
	await frames()
	t = Time.get_ticks_msec()
	await open(d)
	print("TEST opening it in the builder: %d ms" % (Time.get_ticks_msec() - t))
	t = Time.get_ticks_msec()
	ed.save()
	ed.checkpoint()
	print("TEST saving it: %d ms" % (Time.get_ticks_msec() - t))
	ed.queue_free()
	await frames()


func _tall_map(sky: String, scenery: String) -> Dictionary:
	var d := LevelData.blank("Tall")
	d["sky"] = sky
	d["weather"] = LevelSky.LIST[sky].get("weather", "none")
	d["scenery"] = scenery
	d["items"][0]["z"] = 16.0
	d["items"].append_array(LevelPieces.ready_made(3))
	return d


func _floor_pictures() -> void:
	await open(_tall_map("sunset", "city"))
	ed.cam.position = Vector3(-15, 19, 22)
	ed._yaw = -0.6
	ed._pitch = -0.5
	for i in 500:
		if LevelEditorUI._icons.size() >= LevelPieces.all().size():
			break
		await get_tree().process_frame
	ed.ui._show_cat("Ready-made")
	await shot("floors_all")
	ed.set_floor(1)
	await shot("floors_second")
	ed.set_above(true)
	ed.set_look("sky", "blood")
	ed.ui.show_around(true)
	await shot("surroundings")


func _floors_played() -> void:
	for sky in ["blood", "storm"]:
		LevelData.save_map(id, _tall_map(sky, "forest" if sky == "blood" else "city"))
		Settings.map_id = id
		var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
		add_child(g)
		await frames(6)
		if sky == "storm":
			g.player.global_position = Vector3(2, 3 * LevelPieces.STOREY + 0.1, 3)
		await frames(6)
		if sky == "storm":
			var c := get_viewport().get_camera_3d()
			var w: LevelWeather = g.map.find_child("Weather", true, false)
			w.strike(c, true, PI + c.global_rotation.y + 0.1)
			w.set_process(false)
			w._process(0.005)
			await RenderingServer.frame_post_draw
			get_viewport().get_texture().get_image().save_png(out + "/floors_storm.png")
		else:
			await shot("floors_blood")
			g.player.global_position = Vector3(0, LevelPieces.STOREY + 0.1, 4)
			await shot("floors_inside")
		g.queue_free()
		await frames()


## The pictures of the skies in the builder: each one from the ground of an empty map.
func _sky_pictures() -> void:
	DirAccess.make_dir_recursive_absolute("res://assets/skies")
	get_window().size = Vector2i(640, 360)
	for s in LevelSky.LIST:
		var d := LevelData.blank("Sky")
		d["sky"] = s
		d["edge"] = "low"
		d["weather"] = LevelSky.LIST[s].get("weather", "none")
		d["scenery"] = {"night": "forest", "blood": "forest", "starry": "mountains", "day": "mountains", "dark": "forest", "eclipse": "mountains"}.get(s, "city")
		d["items"] = []
		var m := LevelMap.new(d)
		add_child(m)
		var c := Camera3D.new()
		c.fov = 62
		c.far = 1200
		add_child(c)
		var a: Vector3 = LevelSky.LIST[s]["angle"]
		c.position = Vector3(0, 1.7, 10)
		c.rotation_degrees = Vector3(14, a.y - 180.0 + 9.0 if a.y > 0 else a.y + 180.0 - 9.0, 0)
		c.make_current()
		var w: LevelWeather = m.get_node("Weather")
		await frames(4)
		if s == "storm":
			w.strike(c, true, PI + deg_to_rad(c.rotation_degrees.y + 4.0))
			w.set_process(false)
			w._process(0.005)
		await RenderingServer.frame_post_draw
		var img := get_viewport().get_texture().get_image()
		if out != "":
			img.save_png("%s/sky_%s.png" % [out, s])
		img.resize(244, 138, Image.INTERPOLATE_LANCZOS)
		img.save_jpg("res://assets/skies/%s.jpg" % s, 0.88)
		m.queue_free()
		c.queue_free()
		await frames(1)


## Lab walls, both ramps, upstairs and night light.
func _lab() -> void:
	var d := LevelData.blank("Lab")
	d["sky"] = "night"
	for x in [-4, 0, 4]:
		d["items"].append(LevelData.piece("wall_lab", x, -10))
		d["items"].append(LevelData.piece("floor_lab", x, -8))
		d["items"].append(LevelData.piece("roof", x, -8, 0, 4))
		d["items"].append(LevelData.piece("lamp_cool", x, -8, 0, 4))
	d["items"].append(LevelData.piece("wall_lab", -6, -8, 90))
	d["items"].append(LevelData.piece("ramp_tall", 8, -8, 90))
	d["items"].append(LevelData.piece("building_small", -16, -20))
	d["items"].append(LevelData.piece("barrier_2", -4, -8, 0, 4.2))
	var m := LevelMap.new(d)
	m.position.y = 100
	ed.visible = false
	add_child(m)
	print("TEST lab problems ", m.problems)
	var c := Camera3D.new()
	add_child(c)
	c.look_at_from_position(Vector3(5, 105.5, 8), Vector3(-1, 101.5, -8))
	c.make_current()
	ed.ui.visible = false
	await shot("lab")
	c.queue_free()
	m.queue_free()
	ed.ui.visible = true
	ed.cam.make_current()


func _pictures() -> void:
	await open(LevelData.example())
	ed.cam.position = Vector3(-6, 19, 25)
	ed._yaw = -0.2
	ed._pitch = -0.72
	for i in 400:
		if LevelEditorUI._icons.size() >= LevelPieces.all().size():
			break
		await get_tree().process_frame
	ed.set_tool("wall_brick")
	move(screen(Vector3(6, 0, 10)))
	Input.warp_mouse(screen(Vector3(6, 0, 10)))
	await shot("builder_place")
	ed.set_tool("")
	ed.ui._show_cat("Guns")
	ed.set_above(false)
	ed.select(ed.items.keys().filter(func(n): return ed.items[n]["p"] == "gun_m870"))
	await shot("builder_guns")
	ed.ui._show_cat("Zombies")
	ed.select([])
	await _lab()
	ed.set_above(true)
	ed.toggle_top_view()
	await shot("builder_top")
	ed.ui.toggle_help()
	await shot("builder_help")
	ed.ui.close_windows()
	ed.ui.show_problems(["A zombie spawn is stuck or walled in, so nothing will come out of it."] as Array[String])
	await shot("builder_problems")
	ed.queue_free()
	await frames()
	Settings.map_id = id
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	add_child(g)
	await frames(12)
	g.debug_spawn("walker", 3)
	await frames(12)
	await shot("map_played")
	g.queue_free()
	var m: Node = (load("res://scenes/main_menu.tscn") as PackedScene).instantiate()
	add_child(m)
	await frames(3)
	await shot("menu")
	m._open_levels()
	await shot("menu_levels")
	m._close_levels()
	m._open_maps()
	await shot("menu_maps")
