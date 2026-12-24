class_name DebugMenu
extends CanvasLayer
## Admin / debug menu.
##   F1, or ` (the key above Tab)   open / close it (it's in the pause menu too)
## Always there when the game is run from Godot. In a finished copy you give to friends
## it's hidden until you press Ctrl + Alt + Shift + D (then it stays unlocked on that computer).
## In online games only the host can use it.

## Everything else here makes the game stop counting for best scores.
const HARMLESS := ["Reset all to 1x", "Copy my numbers", "Third person", "Show FPS", "Normal", "Close"]

var game: Node
var _panel: PanelContainer
var _status: Label
var _round_spin: SpinBox
var _gun_pick: OptionButton
var _count_spin: SpinBox
var _speed: HSlider
var _tuners := {}               # Tuning id -> [slider, value label]
var _hitboxes_on := false
var _freeze := false


func _ready() -> void:
	layer = 20
	process_mode = Node.PROCESS_MODE_ALWAYS
	_build()
	_panel.visible = false


func _unhandled_input(event: InputEvent) -> void:
	if not (event is InputEventKey and event.pressed and not event.echo):
		return
	var k := event as InputEventKey
	if k.physical_keycode == KEY_D and k.ctrl_pressed and k.alt_pressed and k.shift_pressed:
		Settings.dev_unlocked = not Settings.dev_unlocked
		Settings.save_settings()
		if game and game.hud:
			game.hud.show_message("DEBUG MENU " + ("UNLOCKED" if Settings.dev_unlocked else "LOCKED"), "Press F1 to open it" if Settings.dev_unlocked else "", 2.5)
		get_viewport().set_input_as_handled()
	elif k.physical_keycode in [KEY_F1, KEY_QUOTELEFT] and available():
		toggle()
		get_viewport().set_input_as_handled()


func available() -> bool:
	return Settings.dev_unlocked or OS.has_feature("editor")


func is_open() -> bool:
	return _panel.visible


func toggle() -> void:
	if not is_open() and (game.game_over or game._pause.visible):
		return
	_panel.visible = not _panel.visible
	var p: Player = game.player
	p.input_enabled = not _panel.visible
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if _panel.visible else Input.MOUSE_MODE_CAPTURED
	_refresh()


var _machine_pick := 0


func _allowed() -> bool:
	if game.has_method("is_admin") and not game.is_admin():
		_refresh()
		return false
	return true


func _build() -> void:
	_panel = PanelContainer.new()
	add_child(_panel)
	UI.place(_panel, 1.0, 0.0, -470, 20, 450, 0)
	var scroll := ScrollContainer.new()
	scroll.custom_minimum_size = Vector2(420, 760)
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_panel.add_child(scroll)
	var box := VBoxContainer.new()
	box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	box.add_theme_constant_override("separation", 6)
	scroll.add_child(box)
	var title := Label.new()
	title.text = "DEBUG MENU"
	title.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
	title.add_theme_font_size_override("font_size", 32)
	box.add_child(title)
	_status = Label.new()
	_status.add_theme_font_size_override("font_size", 16)
	_status.add_theme_color_override("font_color", Color(1, 0.85, 0.4))
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD
	box.add_child(_status)

	_section(box, "Tuning  (1x = normal)")
	for id in Tuning.SLIDERS:
		_tuner(box, id)
	_row(box, [["Reset all to 1x", func(): game.debug_tune()], ["Copy my numbers", func():
		DisplayServer.clipboard_set(Tuning.as_text())
		game.hud.show_message("", "Copied. Paste it in the chat to keep these numbers.", 2.5)]])

	_section(box, "Player")
	_row(box, [["+5,000 points", func(): game.player.add_points(5000)], ["+50,000", func(): game.player.add_points(50000)]])
	_toggle(box, "Infinite points", func(v): game.player.set_infinite_points(v))
	_gun_pick = OptionButton.new()
	for id in WeaponData.WEAPONS:
		_gun_pick.add_item(WeaponData.WEAPONS[id]["name"])
		_gun_pick.set_item_metadata(_gun_pick.item_count - 1, id)
	_gun_pick.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var gr := HBoxContainer.new()
	gr.add_child(_gun_pick)
	gr.add_child(_btn("Give", func(): game.player.give_weapon(_gun_pick.get_item_metadata(_gun_pick.selected))))
	box.add_child(gr)
	_toggle(box, "God mode", func(v): game.player.god = v)
	_toggle(box, "Infinite ammo", func(v): game.player.infinite_ammo = v)
	_toggle(box, "Fly / noclip  (Space up, C down)", func(v): game.debug_noclip(v))
	_toggle(box, "Third person", func(v): game.debug_third_person(v))
	_row(box, [["Refill ammo", func():
		for g in game.player.guns:
			game.player.refill_ammo(g.id)], ["Full health", func(): game.player.health = game.player.max_health()]])
	_row(box, [["Full armor", func():
		game.player.give_vest()
		game.player.armor = Player.MAX_ARMOR], ["Fill up plates", func(): game.player.plates = Player.MAX_PLATES]])

	_section(box, "Rounds")
	_round_spin = SpinBox.new()
	_round_spin.min_value = 1
	_round_spin.max_value = 100
	_round_spin.value = 5
	var rr := HBoxContainer.new()
	var rl := Label.new()
	rl.text = "Round"
	rr.add_child(rl)
	_round_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	rr.add_child(_round_spin)
	rr.add_child(_btn("Go", func(): game.debug_set_round(int(_round_spin.value))))
	box.add_child(rr)
	_row(box, [["Skip round", func(): game.debug_set_round(game.round_num + 1)], ["Skip 5 rounds", func(): game.debug_set_round(game.round_num + 5)]])
	_speed = HSlider.new()
	_speed.min_value = 0.1
	_speed.max_value = 4.0
	_speed.step = 0.05
	_speed.value = 1.0
	_speed.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_speed.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var tl := Label.new()
	tl.text = "Game speed 1x"
	tl.custom_minimum_size.x = 170
	_speed.value_changed.connect(func(v):
		if _allowed():
			if v != 1.0:
				game.debug_used()
			Engine.time_scale = v
			tl.text = "Game speed %sx" % String.num(v, 2))
	var tr := HBoxContainer.new()
	tr.add_child(tl)
	tr.add_child(_speed)
	box.add_child(tr)
	_row(box, [["Slow", func(): _speed.value = 0.3], ["Normal", func(): _speed.value = 1.0], ["Fast 2x", func(): _speed.value = 2.0], ["Fast 4x", func(): _speed.value = 4.0]])

	_section(box, "Zombies")
	_count_spin = SpinBox.new()
	_count_spin.min_value = 1
	_count_spin.max_value = 24
	_count_spin.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var cr := HBoxContainer.new()
	var cl := Label.new()
	cl.text = "How many to spawn"
	cr.add_child(cl)
	cr.add_child(_count_spin)
	box.add_child(cr)
	_row(box, [["Walker", _spawn.bind("walker")], ["Runner", _spawn.bind("runner")], ["Brute", _spawn.bind("brute")]])
	_row(box, [["The boss (The Welder)", func(): game.debug_spawn("boss", 1)], ["Go to a boss round", func():
		game.debug_set_round((game.round_num / Boss.EVERY + 1) * Boss.EVERY)]])
	_row(box, [["Despawn all", func(): game.debug_despawn_zombies()], ["Kill all", func(): game.debug_kill_all()]])
	_toggle(box, "Stop new zombies coming", func(v): game.debug_no_spawns = v)
	_toggle(box, "Freeze zombies", func(v):
		_freeze = v
		for z in get_tree().get_nodes_in_group("zombies"):
			if not v or z.rising <= 0.0:
				z.set_physics_process(not v))
	_toggle(box, "Show hitboxes", func(v):
		_hitboxes_on = v
		_show_hitboxes(v))

	_section(box, "Power-ups  (dropped in front of you)")
	_row(box, [["Max ammo", _drop.bind("ammo")], ["Double points", _drop.bind("double")]])
	_row(box, [["Instant kill", _drop.bind("skull")], ["Nuke", _drop.bind("nuke")]])

	_section(box, "Perks")
	var ids: Array = Perks.LIST.keys()
	for i in range(0, ids.size(), 2):
		var pair := []
		for id: String in ids.slice(i, i + 2):
			pair.append([String(Perks.LIST[id]["name"]).capitalize(), func(): game.player.give_perk(id)])
		_row(box, pair)
	_row(box, [["All perks", func():
		for id in Perks.LIST:
			game.player.give_perk(id)], ["Lose all perks", func(): game.player.lose_perks()], ["Drop a free one", _drop.bind("perk")]])
	_machine_pick = 0
	_row(box, [["Teleport to the next machine", func():
		if not game.machines.is_empty():
			_machine_pick = (_machine_pick + 1) % game.machines.size()
			game.debug_goto_machine(game.machines[_machine_pick].perk)]])

	_section(box, "AI teammates")
	_row(box, [["Add teammate", _add_bot], ["Remove all", func(): game.debug_remove_bots()]])
	_toggle(box, "Teammates can't be hurt", func(v): game.debug_set_bots_god(v))

	_section(box, "Mystery Box")
	_row(box, [["Teleport to box", func(): game.debug_goto_box()], ["Move box", func(): game.debug_move_box()]])
	_toggle(box, "Box always free", func(v): game.debug_free_box = v)

	_section(box, "Temper Press (gun upgrades)")
	_row(box, [["Teleport to press", func(): game.debug_goto_press()], ["Upgrade my gun", func():
		var g: Dictionary = game.player.current_gun()
		if not g.is_empty() and not g.loan and g.level < WeaponData.TOP_LEVEL:
			game.player.give_upgraded(g.id, g.level + 1)]])

	_section(box, "World")
	_toggle(box, "Show FPS", func(v): Settings.show_fps = v, Settings.show_fps)
	_row(box, [["Teleport to start", func(): game.debug_goto_start()], ["Close", toggle]])


func _spawn(kind: String) -> void:
	game.debug_spawn(kind, int(_count_spin.value))


func _drop(kind: String) -> void:
	game.power_ups.debug_drop(kind)


func _add_bot() -> void:
	var problem: String = game.debug_add_bot()
	if problem != "":
		game.hud.show_message("", problem, 2.5)


func _section(box: Node, text: String) -> void:
	var l := Label.new()
	l.text = text.to_upper()
	l.add_theme_font_size_override("font_size", 18)
	l.add_theme_color_override("font_color", UI.GOLD)
	box.add_child(HSeparator.new())
	box.add_child(l)


func _btn(text: String, fn: Callable) -> Button:
	var b := Button.new()
	b.text = text
	b.add_theme_font_size_override("font_size", 18)
	b.pressed.connect(func():
		if not _allowed():
			return
		Sfx.ui_click()
		if not text in HARMLESS:
			game.debug_used()
		fn.call()
		_refresh())
	return b


func _row(box: Node, items: Array) -> void:
	var r := HBoxContainer.new()
	for it in items:
		var b := _btn(it[0], it[1])
		b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		r.add_child(b)
	box.add_child(r)


func _toggle(box: Node, text: String, fn: Callable, on := false) -> void:
	var c := CheckButton.new()
	c.text = text
	c.button_pressed = on
	c.add_theme_font_size_override("font_size", 18)
	c.toggled.connect(func(v):
		if not _allowed():
			c.set_pressed_no_signal(not v)
			return
		if not text in HARMLESS:
			game.debug_used()
		fn.call(v)
		_refresh())
	box.add_child(c)


## One Tuning slider. _refresh keeps it showing the real value.
func _tuner(box: Node, id: String) -> void:
	var info: Array = Tuning.SLIDERS[id]
	var l := Label.new()
	l.text = info[0]
	l.add_theme_font_size_override("font_size", 18)
	l.custom_minimum_size.x = 175
	var s := HSlider.new()
	s.name = id
	s.min_value = info[1]
	s.max_value = info[2]
	s.step = 0.05
	s.scrollable = false          # the mouse wheel scrolls the menu instead of moving sliders
	s.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	s.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var val := Label.new()
	val.add_theme_font_size_override("font_size", 18)
	val.custom_minimum_size.x = 52
	val.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_tuners[id] = [s, val]
	_show_tuning()
	s.value_changed.connect(func(v):
		if _allowed():
			game.debug_used()
			game.debug_tune(id, v)
		_show_tuning())
	var r := HBoxContainer.new()
	r.add_child(l)
	r.add_child(s)
	r.add_child(val)
	r.add_child(VSeparator.new())     # keeps the numbers off the scroll bar
	r.get_child(-1).modulate.a = 0.0
	box.add_child(r)


func _show_tuning() -> void:
	for id in _tuners:
		var v := Tuning.of(id)
		_tuners[id][0].set_value_no_signal(v)
		var val: Label = _tuners[id][1]
		val.text = Tuning.number(v)
		val.modulate = Color.WHITE if v == 1.0 else Color(1, 0.85, 0.4)


func _refresh() -> void:
	if game == null or game.player == null:
		return
	_show_tuning()
	if not game.is_admin():
		_status.text = "Only the host can use this in an online game."
		return
	_status.text = "Round %d · zombies alive %d · points %d" % [game.round_num, game.alive_count, game.player.points]
	_status.text += "\n" + (game.scores.off if game.scores.off != "" else "Changing things here stops this game counting for best scores.")


func _process(_d: float) -> void:
	if _panel.visible:
		_refresh()
	# keep newly spawned zombies frozen / showing hitboxes
	if _freeze or _hitboxes_on:
		for z in get_tree().get_nodes_in_group("zombies"):
			if _freeze and z.rising <= 0.0:     # let new ones finish climbing out first
				z.set_physics_process(false)
			if _hitboxes_on and not z.has_meta("hb_shown"):
				_mark(z)


func _show_hitboxes(on: bool) -> void:
	for z in get_tree().get_nodes_in_group("zombies"):
		if on:
			_mark(z)
		elif z.has_meta("hb_shown"):
			for m in z.get_meta("hb_shown"):
				if is_instance_valid(m):
					m.queue_free()
			z.remove_meta("hb_shown")


func _mark(z: Node) -> void:
	var made := []
	for h in z._hitboxes:
		var shape: Shape3D = (h.get_child(0) as CollisionShape3D).shape
		var mi := MeshInstance3D.new()
		mi.mesh = Zombie.hitbox_mesh(shape)
		var mat := StandardMaterial3D.new()
		mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mat.albedo_color = Color(1, 0.1, 0.1, 0.35) if h.get_meta("part") == "head" else Color(0.1, 0.6, 1, 0.3)
		mat.no_depth_test = true
		mi.material_override = mat
		h.add_child(mi)
		made.append(mi)
	z.set_meta("hb_shown", made)
