class_name DebugMenu
extends CanvasLayer
## Admin / debug menu.
##   Ctrl + Alt + Shift + D   unlock it (stays unlocked on this computer)
##   `  (the key above Tab)   open / close it
## In online games only the host can use it.

var game: Node
var _panel: PanelContainer
var _status: Label
var _round_spin: SpinBox
var _gun_pick: OptionButton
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
			game.hud.show_message("DEBUG MENU " + ("UNLOCKED" if Settings.dev_unlocked else "LOCKED"), "Press ` to open it" if Settings.dev_unlocked else "", 2.5)
		get_viewport().set_input_as_handled()
	elif k.physical_keycode == KEY_QUOTELEFT and Settings.dev_unlocked:
		toggle()
		get_viewport().set_input_as_handled()


func toggle() -> void:
	_panel.visible = not _panel.visible
	var p: Player = game.player
	p.input_enabled = not _panel.visible
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if _panel.visible else Input.MOUSE_MODE_CAPTURED
	_refresh()


func _allowed() -> bool:
	if game.has_method("is_admin") and not game.is_admin():
		_status.text = "Only the host can use this in an online game."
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

	_section(box, "Player")
	_row(box, [["+5,000 points", func(): game.player.add_points(5000)], ["+50,000", func(): game.player.add_points(50000)]])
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
	_toggle(box, "Fly / noclip  (Space up, C down)", func(v): game.player.noclip = v)
	_row(box, [["Refill ammo", func():
		for g in game.player.guns:
			game.player.refill_ammo(g.id)], ["Full health", func(): game.player.health = Player.MAX_HEALTH]])

	_section(box, "Rounds & zombies")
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
	_row(box, [["Next round", func(): game.debug_set_round(game.round_num + 1)], ["Kill all", func(): game.debug_kill_all()]])
	_row(box, [["Spawn walker", func(): game.debug_spawn("walker")], ["Spawn brute", func(): game.debug_spawn("brute")], ["Spawn runner", func(): game.debug_spawn("runner")]])
	_toggle(box, "Freeze zombies", func(v):
		_freeze = v
		for z in get_tree().get_nodes_in_group("zombies"):
			z.set_physics_process(not v))
	_toggle(box, "Show hitboxes", func(v):
		_hitboxes_on = v
		_show_hitboxes(v))

	_section(box, "Mystery Box")
	_row(box, [["Teleport to box", func(): game.debug_goto_box()], ["Move box", func(): game.debug_move_box()]])
	_toggle(box, "Box always free", func(v): game.debug_free_box = v)

	_section(box, "World")
	var ts := HSlider.new()
	ts.min_value = 0.1
	ts.max_value = 2.0
	ts.step = 0.05
	ts.value = 1.0
	ts.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	ts.value_changed.connect(func(v):
		if _allowed():
			Engine.time_scale = v)
	var tr := HBoxContainer.new()
	var tl := Label.new()
	tl.text = "Game speed"
	tr.add_child(tl)
	tr.add_child(ts)
	box.add_child(tr)
	_toggle(box, "Show FPS", func(v): Settings.show_fps = v)
	_row(box, [["Teleport to start", func(): game.debug_goto_start()], ["Close", toggle]])


func _section(box: Node, text: String) -> void:
	var l := Label.new()
	l.text = text.to_upper()
	l.add_theme_font_size_override("font_size", 18)
	l.add_theme_color_override("font_color", Color(0.85, 0.3, 0.25))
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


func _toggle(box: Node, text: String, fn: Callable) -> void:
	var c := CheckButton.new()
	c.text = text
	c.add_theme_font_size_override("font_size", 18)
	c.toggled.connect(func(v):
		if not _allowed():
			c.set_pressed_no_signal(not v)
			return
		fn.call(v)
		_refresh())
	box.add_child(c)


func _refresh() -> void:
	if game == null or game.player == null:
		return
	if _status.text.begins_with("Only the host"):
		return
	_status.text = "Round %d · zombies alive %d · points %d" % [game.round_num, game.alive_count, game.player.points]


func _process(_d: float) -> void:
	if _panel.visible:
		_refresh()
	# keep newly spawned zombies frozen / showing hitboxes
	if _freeze or _hitboxes_on:
		for z in get_tree().get_nodes_in_group("zombies"):
			if _freeze:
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
		if shape is CapsuleShape3D:
			var cm := CapsuleMesh.new()
			cm.radius = shape.radius
			cm.height = shape.height
			mi.mesh = cm
		elif shape is SphereShape3D:
			var sm := SphereMesh.new()
			sm.radius = shape.radius
			sm.height = shape.radius * 2.0
			mi.mesh = sm
		var mat := StandardMaterial3D.new()
		mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mat.albedo_color = Color(1, 0.1, 0.1, 0.35) if h.get_meta("part") == "head" else Color(0.1, 0.6, 1, 0.3)
		mat.no_depth_test = true
		mi.material_override = mat
		h.add_child(mi)
		made.append(mi)
	z.set_meta("hb_shown", made)
