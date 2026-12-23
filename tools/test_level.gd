extends Node
## Dev tool: the level builder. Builds with a pretend mouse and keyboard, checks undo, saving,
## the problem check and prices, then plays the map and sees zombies reach you.
##     godot --headless --fixed-fps 60 --path . res://tools/test_level.tscn
## With a folder as argument (and a screen) it saves pictures there instead of the long checks.

const ID := "my:test_level_builder"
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
	LevelData.save_map(ID, data)
	LevelData.editing = ID
	ed = (load("res://scenes/level_editor.tscn") as PackedScene).instantiate()
	add_child(ed)
	await frames()
	ed.ui.close_windows()


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	if not args.is_empty():
		out = args[0]
		await _pictures()
	else:
		await _build()
		await _pieces()
		await _play()
	if FileAccess.file_exists(LevelData.path_of(ID)):
		DirAccess.remove_absolute(LevelData.path_of(ID))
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
	ok("picking a roof shows the roofs again", ed.roofs_on)
	await click(Vector3(8, 4, -2))
	ok("roof sits at wall height", count("roof") == 1 and ed.items.values()[-1]["y"] == LevelPieces.WALL_H)
	ok("too small a map is refused", ed.set_size(32) != "" and ed.data["size"] == 48)
	ed.set_look("sky", "night")
	# saves by itself
	await get_tree().create_timer(1.5).timeout
	var back := LevelData.load_map(ID)
	ok("saved by itself, reads back the same", back["items"].size() == ed.items.size() and back["sky"] == "night", back["items"].size())
	ok("same after a second trip", LevelData.to_text(LevelData.parse(LevelData.to_text(back))) == LevelData.to_text(back))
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
	LevelData.save_map(ID, LevelData.example())
	Settings.map_id = ID
	LevelData.testing = ID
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
	ed.set_roofs(false)
	ed.select(ed.items.keys().filter(func(n): return ed.items[n]["p"] == "gun_m870"))
	await shot("builder_guns")
	ed.ui._show_cat("Zombies")
	ed.select([])
	await _lab()
	ed.set_roofs(true)
	ed.toggle_top_view()
	await shot("builder_top")
	ed.ui.toggle_help()
	await shot("builder_help")
	ed.ui.close_windows()
	ed.ui.show_problems(["A zombie spawn is stuck or walled in, so nothing will come out of it."] as Array[String])
	await shot("builder_problems")
	ed.queue_free()
	await frames()
	Settings.map_id = ID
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
