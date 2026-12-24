extends Node3D
## Main menu. The Downtown map sits behind it with a slow camera drift.

var _cam: Camera3D
var _t := 0.0
var _ui: Control
var _menu: VBoxContainer
var _settings: SettingsPanel


func _ready() -> void:
	get_tree().paused = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	LevelData.testing = ""
	LevelData.received.clear()
	var map: Node3D = (load("res://maps/downtown.tscn") as PackedScene).instantiate()
	add_child(map)
	var env := map.get_node_or_null("WorldEnvironment") as WorldEnvironment
	Settings.apply_quality(env.environment if env else null, map.get_node_or_null("Sun"))
	_cam = Camera3D.new()
	_cam.fov = 62
	add_child(_cam)
	_cam.make_current()
	# a few of the dead standing around in the street
	var spots := [[3.5, -9.0, 0.4, "Zombie_walker", "Idle"], [-2.0, -12.0, -0.3, "Zombie_brute", "Idle"],
		[6.0, -14.5, 0.9, "Zombie_runner", "Idle"], [-5.5, -7.5, -0.9, "Zombie_walker", "Walk"]]
	for s in spots:
		var z: Node3D = (load("res://assets/zombies/%s.glb" % s[3]) as PackedScene).instantiate()
		add_child(z)
		z.position = Vector3(s[0], 0, s[1])
		z.rotation.y = s[2] + PI          # the models face +Z
		var sk := z.find_child("Skeleton3D", true, false) as Skeleton3D
		if sk:
			var tw := SkeletonModifier3D.new()
			tw.set_script(load("res://scripts/head_twitch.gd"))
			tw.set("twitching", true)
			sk.add_child(tw)
		var ap := z.find_child("AnimationPlayer", true, false) as AnimationPlayer
		if ap and ap.has_animation(s[4]):
			ap.get_animation(s[4]).loop_mode = Animation.LOOP_LINEAR
			ap.play(s[4])
			ap.seek(randf() * 2.0)
	_build_ui()
	# came back here because the host left, etc.
	if Settings.has_meta("menu_message"):
		var msg: String = Settings.get_meta("menu_message")
		Settings.remove_meta("menu_message")
		var l := Label.new()
		l.text = msg
		l.add_theme_font_size_override("font_size", 22)
		l.add_theme_color_override("font_color", Color(1, 0.5, 0.4))
		_ui.add_child(l)
		UI.place(l, 0.0, 0.0, 110, 60, 900, 40)
	var amb := Sfx.play("ambience_wind", -18.0)
	if amb:
		(amb.stream as AudioStreamWAV).loop_mode = AudioStreamWAV.LOOP_FORWARD
		(amb.stream as AudioStreamWAV).loop_end = (amb.stream as AudioStreamWAV).data.size() / 2
		tree_exiting.connect(amb.stop)


func _process(delta: float) -> void:
	_t += delta * 0.05
	_cam.position = Vector3(sin(_t) * 2.5 + 1.0, 1.75 + sin(_t * 1.7) * 0.15, 4.0 + cos(_t) * 1.2)
	_cam.look_at(Vector3(1.0, 1.5, -12.0))


func _build_ui() -> void:
	var layer := CanvasLayer.new()
	add_child(layer)
	_ui = Control.new()
	_ui.set_anchors_preset(Control.PRESET_FULL_RECT)
	layer.add_child(_ui)
	# darken the left side so the text reads
	var shade := ColorRect.new()
	shade.set_anchors_preset(Control.PRESET_FULL_RECT)
	shade.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var sh := Shader.new()
	sh.code = "shader_type canvas_item;\nvoid fragment(){ COLOR = vec4(0.0,0.0,0.0, mix(0.82, 0.0, smoothstep(0.0, 0.65, UV.x)) + 0.15*smoothstep(0.6,1.0,UV.y)); }"
	var m := ShaderMaterial.new()
	m.shader = sh
	shade.material = m
	_ui.add_child(shade)

	_menu = VBoxContainer.new()
	_menu.add_theme_constant_override("separation", 10)
	_ui.add_child(_menu)
	UI.place(_menu, 0.0, 0.5, 110, -250)
	var title := HBoxContainer.new()
	title.add_theme_constant_override("separation", 18)
	_menu.add_child(title)
	for part in [["DEAD", Color(0.92, 0.93, 0.95)], ["SIX", Color(0.78, 0.16, 0.12)]]:
		var l := Label.new()
		l.text = part[0]
		l.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
		l.add_theme_font_size_override("font_size", 120)
		l.add_theme_color_override("font_color", part[1])
		title.add_child(l)
	var sub := Label.new()
	sub.text = "ZOMBIES  ·  PVP"
	sub.add_theme_font_size_override("font_size", 24)
	sub.add_theme_color_override("font_color", Color(1, 1, 1, 0.6))
	_menu.add_child(sub)
	var gap := Control.new()
	gap.custom_minimum_size.y = 30
	_menu.add_child(gap)
	var play := _button("Play Zombies", _open_maps)
	_button("Zombies Online", _open_online)
	_button("Play PvP", _open_pvp)
	_button("Build a map", _open_levels)
	_button("Settings", _open_settings)
	_button("Quit", func(): get_tree().quit())
	play.grab_focus()

	var help := Label.new()
	help.text = "WASD move  ·  Mouse aim  ·  Left click shoot  ·  Right click aim  ·  R reload  ·  V knife  ·  E buy  ·  Shift sprint  ·  C crouch  ·  Esc pause"
	help.add_theme_font_size_override("font_size", 18)
	help.add_theme_color_override("font_color", Color(1, 1, 1, 0.55))
	_ui.add_child(help)
	UI.place(help, 0.0, 1.0, 110, -50, 1400, 30)
	var ver := Label.new()
	ver.text = "early build"
	ver.add_theme_font_size_override("font_size", 16)
	ver.add_theme_color_override("font_color", Color(1, 1, 1, 0.35))
	_ui.add_child(ver)
	UI.place(ver, 1.0, 1.0, -160, -40, 140, 24)


func _button(text: String, fn: Callable) -> Button:
	var b := Button.new()
	b.text = text
	b.alignment = HORIZONTAL_ALIGNMENT_LEFT
	b.custom_minimum_size = Vector2(360, 0)
	b.pressed.connect(func():
		Sfx.ui_click()
		fn.call())
	b.mouse_entered.connect(func(): Sfx.play("ui_hover", -10.0))
	_menu.add_child(b)
	return b


var _maps: PanelContainer
var _online: OnlinePanel
var _levels: LevelList
var _pvp: PvpPanel


func _open_pvp() -> void:
	_menu.visible = false
	_pvp = PvpPanel.new()
	_ui.add_child(_pvp)
	UI.place(_pvp, 0.0, 0.5, 110, -330)
	_pvp.closed.connect(func():
		_pvp.queue_free()
		_pvp = null
		_menu.visible = true)


func _open_levels() -> void:
	_menu.visible = false
	_levels = LevelList.new()
	_ui.add_child(_levels)
	UI.place(_levels, 0.0, 0.5, 110, -330)
	_levels.closed.connect(_close_levels)


func _close_levels() -> void:
	_levels.queue_free()
	_levels = null
	_menu.visible = true


func _open_online() -> void:
	_menu.visible = false
	_online = OnlinePanel.new()
	_ui.add_child(_online)
	UI.place(_online, 0.0, 0.5, 110, -300)
	_online.closed.connect(func():
		_online.queue_free()
		_online = null
		_menu.visible = true)


## Map picker: one card per map. Click one to start.
func _open_maps() -> void:
	_menu.visible = false
	_maps = PanelContainer.new()
	_ui.add_child(_maps)
	UI.place(_maps, 0.0, 0.5, 110, -260)
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 12)
	_maps.add_child(box)
	var t := Label.new()
	t.text = "PICK A MAP"
	t.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
	t.add_theme_font_size_override("font_size", 40)
	box.add_child(t)
	var first: Button = null
	var maps := Maps.choices()
	var scroll := ScrollContainer.new()
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus = true
	scroll.custom_minimum_size = Vector2(580, minf(maps.size() * 220.0, 440.0))
	box.add_child(scroll)
	var list := VBoxContainer.new()
	list.add_theme_constant_override("separation", 12)
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(list)
	for m in maps:
		var id: String = m["id"]
		var b := Button.new()
		b.text = m["name"] + ("   ✓ last played" if id == Settings.map_id else "")
		b.alignment = HORIZONTAL_ALIGNMENT_LEFT
		b.custom_minimum_size = Vector2(560, 0)
		b.pressed.connect(func():
			Sfx.ui_click()
			Settings.map_id = id
			Settings.save_settings()
			get_tree().change_scene_to_file("res://scenes/zombies.tscn"))
		b.mouse_entered.connect(func(): Sfx.play("ui_hover", -10.0))
		list.add_child(b)
		var d := Label.new()
		d.text = m["desc"]
		d.autowrap_mode = TextServer.AUTOWRAP_WORD
		d.custom_minimum_size = Vector2(560, 0)
		d.add_theme_font_size_override("font_size", 18)
		d.add_theme_color_override("font_color", Color(1, 1, 1, 0.6))
		list.add_child(d)
		var best := Records.best(id)
		var r := Label.new()
		r.text = "Your best:  " + Records.text(best) if best["round"] > 0 else "No best score yet"
		r.add_theme_font_size_override("font_size", 18)
		r.add_theme_color_override("font_color", HUD.GOLD if best["round"] > 0 else Color(1, 1, 1, 0.4))
		list.add_child(r)
		if id == Settings.map_id or first == null:
			first = b
	var back := Button.new()
	back.text = "Back"
	back.pressed.connect(_close_maps)
	box.add_child(back)
	first.grab_focus()


func _close_maps() -> void:
	if _maps:
		_maps.queue_free()
		_maps = null
	_menu.visible = true


func _open_settings() -> void:
	_menu.visible = false
	_settings = SettingsPanel.new()
	_ui.add_child(_settings)
	UI.place(_settings, 0.0, 0.5, 110, -330)
	_settings.closed.connect(func():
		_settings.queue_free()
		_menu.visible = true)


func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed("pause") and _settings and is_instance_valid(_settings):
		_settings.closed.emit()
	elif event.is_action_pressed("pause") and _maps:
		_close_maps()
	elif event.is_action_pressed("pause") and _levels:
		_close_levels()
