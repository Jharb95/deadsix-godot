class_name SettingsPanel
extends PanelContainer
## The settings screen. Used by the main menu and the pause menu.

signal closed


func _ready() -> void:
	custom_minimum_size = Vector2(620, 0)
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 10)
	add_child(box)
	var title := Label.new()
	title.text = "SETTINGS"
	title.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
	title.add_theme_font_size_override("font_size", 40)
	box.add_child(title)

	_slider(box, "Mouse sensitivity", 0.05, 1.0, 0.01, Settings.mouse_sensitivity, func(v): Settings.mouse_sensitivity = v)
	_slider(box, "Aim sensitivity", 0.3, 1.5, 0.05, Settings.ads_sensitivity, func(v): Settings.ads_sensitivity = v)
	_check(box, "Invert mouse", Settings.invert_y, func(v): Settings.invert_y = v)
	_slider(box, "Field of view", 65, 110, 1, Settings.fov, func(v): Settings.fov = v)
	_slider(box, "Master volume", 0, 1, 0.05, Settings.master_volume, func(v): Settings.master_volume = v)
	_slider(box, "Effects volume", 0, 1, 0.05, Settings.sfx_volume, func(v): Settings.sfx_volume = v)
	var q := OptionButton.new()
	for n in ["Low", "Medium", "High"]:
		q.add_item(n)
	q.selected = Settings.quality
	q.item_selected.connect(func(i):
		Settings.quality = i
		Settings.apply())
	_row(box, "Graphics quality", q)
	_check(box, "Motion blur", Settings.motion_blur, func(v): Settings.motion_blur = v)
	_check(box, "Fullscreen", Settings.fullscreen, func(v): Settings.fullscreen = v)
	_check(box, "V-Sync", Settings.vsync, func(v): Settings.vsync = v)
	_check(box, "Show FPS", Settings.show_fps, func(v): Settings.show_fps = v)

	var back := Button.new()
	back.text = "Back"
	back.pressed.connect(func():
		Sfx.ui_click()
		Settings.save_settings()
		closed.emit())
	box.add_child(back)
	back.call_deferred("grab_focus")


func _row(box: Node, text: String, ctl: Control) -> void:
	var row := HBoxContainer.new()
	var l := Label.new()
	l.text = text
	l.custom_minimum_size.x = 260
	row.add_child(l)
	ctl.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(ctl)
	box.add_child(row)


func _slider(box: Node, text: String, lo: float, hi: float, step: float, value: float, set_fn: Callable) -> void:
	var s := HSlider.new()
	s.min_value = lo
	s.max_value = hi
	s.step = step
	s.value = value
	s.custom_minimum_size.y = 28
	var val := Label.new()
	val.custom_minimum_size.x = 60
	val.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	val.text = _fmt(value, step)
	s.value_changed.connect(func(v):
		set_fn.call(v)
		val.text = _fmt(v, step)
		Settings.apply())
	var row := HBoxContainer.new()
	var l := Label.new()
	l.text = text
	l.custom_minimum_size.x = 260
	row.add_child(l)
	s.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(s)
	row.add_child(val)
	box.add_child(row)


func _check(box: Node, text: String, value: bool, set_fn: Callable) -> void:
	var c := CheckButton.new()
	c.button_pressed = value
	c.toggled.connect(func(v):
		set_fn.call(v)
		Settings.apply())
	_row(box, text, c)


func _fmt(v: float, step: float) -> String:
	return str(int(v)) if step >= 1.0 else ("%d%%" % roundi(v * 100) if step >= 0.05 else "%.2f" % v)
