extends Node
## Dev tool: checks that best scores are saved, shown and not counted when they shouldn't be.
##   godot --headless --fixed-fps 60 --path . res://tools/test_records.tscn
##   (or: -- shots <out_dir>, needs a screen)
## Your real best scores are put back at the end.
var fails := 0
var g: Node


func _ready() -> void:
	_go.call_deferred()


func check(what: String, ok: bool, info = "") -> void:
	if not ok:
		fails += 1
	print("TEST %s: %s %s" % ["ok  " if ok else "FAIL", what, info])


func wait(sec: float) -> void:
	await get_tree().create_timer(sec, true, false, true).timeout


func start() -> void:
	g = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await wait(0.5)


func stop() -> void:
	g.queue_free()
	await wait(0.2)


func press(text: String) -> void:
	for b in g.debug._panel.find_children("*", "Button", true, false):
		if b.text == text:
			if b is CheckButton:
				b.button_pressed = not b.button_pressed
			else:
				b.pressed.emit()
			return
	check("button exists: " + text, false)


func shot(dir: String, file: String) -> void:
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(dir.path_join(file))


func _go() -> void:
	var real := FileAccess.get_file_as_string(Records.PATH) if FileAccess.file_exists(Records.PATH) else ""
	var real_map: String = Settings.map_id
	var args := OS.get_cmdline_user_args()
	Records._save({})
	Settings.map_id = "downtown"
	if args.size() > 1 and args[0] == "shots":
		await _shots(args[1])
	else:
		await _checks()
	Settings.map_id = real_map
	if real == "":
		DirAccess.remove_absolute(Records.PATH)
	else:
		FileAccess.open(Records.PATH, FileAccess.WRITE).store_string(real)
	print("TEST records DONE, %d failed" % fails)
	get_tree().quit(1 if fails else 0)


func _checks() -> void:
	# first game, left halfway
	await start()
	check("no best shown at first", g.hud._best.text == "")
	g._begin_round(3)
	g.player.kills = 20
	await stop()
	check("leaving halfway saves", Records.best("downtown") == {"round": 3, "kills": 20}, Records.best("downtown"))
	check("other maps untouched", Records.best("lab")["round"] == 0)
	# beating it, to game over
	await start()
	check("best shown", g.hud._best.text == "BEST  3", g.hud._best.text)
	g._begin_round(4)
	check("new best shown", g.hud._best.text == "NEW BEST" and g.hud._center.text == "NEW BEST ROUND")
	g.player.kills = 12
	g._show_game_over(4)
	await wait(1.5)
	check("game over text", g.scores.summary() == "NEW BEST:  round 4 (was 3)", g.scores.summary())
	await stop()
	check("round and kills kept apart", Records.best("downtown") == {"round": 4, "kills": 20}, Records.best("downtown"))
	# harmless debug buttons, then a real one
	await start()
	g._begin_round(1)
	for b in ["Third person", "Close", "Reset all to 1x", "Normal"]:
		press(b)
	check("harmless buttons still count", g.scores.off == "")
	g.player.kills = 25
	press("God mode")
	check("god mode stops it counting", g.scores.off != "")
	g._begin_round(9)
	g.player.kills = 99
	await stop()
	check("kept what came before the debug menu", Records.best("downtown") == {"round": 4, "kills": 25}, Records.best("downtown"))
	await start()
	press("Skip 5 rounds")
	await wait(1.0)
	await stop()
	check("skipped rounds don't count", Records.best("downtown")["round"] == 4)
	Tuning.put("recoil", 0.0)
	await start()
	check("sliders left from another game stop it", g.scores.off != "")
	await stop()
	Tuning.replace_all({})
	# custom maps
	var id := LevelData.add_map(LevelData.example())
	Settings.map_id = id
	LevelData.testing = id
	await start()
	g._begin_round(5)
	await stop()
	check("trying out from the builder doesn't count", Records.best(id)["round"] == 0)
	LevelData.testing = ""
	await start()
	g._begin_round(5)
	await stop()
	check("custom map counts", Records.best(id)["round"] == 5)
	LevelData.received[id] = LevelData.blank("Other")
	check("a friend's map with the same id is separate", Records.best(Records.key_for(id))["round"] == 0)
	LevelData.received.clear()
	DirAccess.remove_absolute(LevelData.path_of(id))
	check("a new map with an old name starts fresh", LevelData.add_map(LevelData.example()) == id and Records.best(id)["round"] == 0)
	DirAccess.remove_absolute(LevelData.path_of(id))
	# broken file
	FileAccess.open(Records.PATH, FileAccess.WRITE).store_string("{\"downtown\": [1], ")
	check("broken file reads as empty", Records.best("downtown")["round"] == 0)


func _shots(dir: String) -> void:
	Records._save({"downtown": {"round": 12, "kills": 340}})
	var menu: Node = (load("res://scenes/main_menu.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(menu)
	menu._open_maps()
	await wait(1.0)
	await shot(dir, "menu.png")
	menu.queue_free()
	await start()
	g._begin_round(11)
	await wait(1.0)
	await shot(dir, "playing.png")
	g.player.kills = 361
	g.player.headshots = 120
	g._begin_round(13)
	g._show_game_over(13)
	await wait(5.0)
	await shot(dir, "game_over.png")
	await stop()
