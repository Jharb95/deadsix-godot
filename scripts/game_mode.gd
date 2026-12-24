class_name GameMode
extends Node3D
## What every way to play has in common: loading the map, putting you in it, the minimap,
## and the pause menu. Zombies is zombies_game.gd, PvP is pvp/pvp_game.gd.

var map: Node3D
var player: Player
var hud: HUD
var online := false
var is_host := true
var game_over := false

# only in Zombies, but the minimap and others ask for them
var box: MysteryBox
var presses: Array[GunPress] = []      # the gun upgrade machines on this map
var power_ups: PowerUps
var debug: DebugMenu

var _pause: Control
var _settings: SettingsPanel
var _ambience: AudioStreamPlayer


# ---------------------------------------------------------------- setting up, in this order
func open_map() -> void:
	FX.reset()
	online = Net.online
	is_host = Net.is_host()
	map = Maps.make(Settings.map_id)
	add_child(map)
	var env := map.get_node_or_null("WorldEnvironment") as WorldEnvironment
	Settings.apply_quality(env.environment if env else null, map.get_node_or_null("Sun"))


func add_player() -> void:
	player = (load("res://scenes/player.tscn") as PackedScene).instantiate()
	player.game = self
	player.net_id = Net.my_id()
	add_child(player)
	player.rotation.y = (map.get_node("PlayerStart") as Marker3D).rotation.y
	if map.has_meta("view"):
		player.camera.far = map.get_meta("view")
	if map is LevelMap:
		player.collision_mask |= LevelMap.BARRIER


func add_menus() -> void:
	_build_pause_menu()
	var listener := PauseListener.new()
	listener.game = self
	listener.process_mode = Node.PROCESS_MODE_ALWAYS
	add_child(listener)
	_ambience = Sfx.play("ambience_wind", -16.0)
	if _ambience:
		(_ambience.stream as AudioStreamWAV).loop_mode = AudioStreamWAV.LOOP_FORWARD
		(_ambience.stream as AudioStreamWAV).loop_end = (_ambience.stream as AudioStreamWAV).data.size() / 2
	get_tree().paused = false


## Call this when the game mode is left.
func _stop() -> void:
	if _ambience:
		_ambience.stop()
	Engine.time_scale = 1.0


func _make_minimap() -> void:
	var center: Vector3 = map.get_meta("minimap_center", Vector3.ZERO)
	var size: float = map.get_meta("minimap_size", 84.0)
	var tex: Texture2D = await Minimap.snapshot(self, center, size, 2048 if size > 100.0 else 1024)
	player.camera.make_current()
	var mm := Minimap.new()
	mm.setup(self, player, tex, center, size)
	hud.add_minimap(mm)


## The nearest spot to `pos` that's on the walkable ground.
func _walkable(pos: Vector3) -> Vector3:
	return NavigationServer3D.map_get_closest_point(get_world_3d().navigation_map, pos)


# ---------------------------------------------------------------- pause menu
## Listens for Esc even while the game is paused (the game itself stops when paused).
class PauseListener extends Node:
	var game: Node
	func _unhandled_input(event: InputEvent) -> void:
		game._pause_input(event)


func _pause_input(event: InputEvent) -> void:
	if event.is_action_pressed("pause") and not game_over:
		if debug and debug.is_open():
			debug.toggle()
		elif _settings:
			_close_settings()
		else:
			set_paused(not _pause.visible)
		get_viewport().set_input_as_handled()
	elif event is InputEventMouseButton and event.pressed and not _pause.visible and not game_over and not (debug and debug.is_open()):
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _notification(what: int) -> void:
	# alt-tab away: pause the game (online the game keeps going, so just show the menu)
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and not game_over and is_inside_tree() and _pause and not _pause.visible:
		set_paused(true)


func set_paused(p: bool) -> void:
	if p and debug and debug.is_open():
		debug.toggle()
	if not online:
		get_tree().paused = p
	_pause.visible = p
	player.input_enabled = not p
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if p else Input.MOUSE_MODE_CAPTURED
	if p:
		if debug:
			(_pause.find_child("Debugmenu(F1)", true, false) as Button).visible = debug.available()
		(_pause.find_child("Resume", true, false) as Button).grab_focus()


## For a game mode to add its own buttons.
func _more_in_pause_menu(_box: VBoxContainer) -> void:
	pass


func _menu_layer() -> CanvasLayer:
	var layer := CanvasLayer.new()
	layer.layer = 10
	layer.process_mode = Node.PROCESS_MODE_ALWAYS
	add_child(layer)
	return layer


func _build_pause_menu() -> void:
	var layer := _menu_layer()
	_pause = Control.new()
	_pause.set_anchors_preset(Control.PRESET_FULL_RECT)
	_pause.visible = false
	layer.add_child(_pause)
	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.6)
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	_pause.add_child(dim)
	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 8)
	_pause.add_child(vbox)
	UI.place(vbox, 0.0, 0.5, 110, -160)
	var t := Label.new()
	t.text = "PAUSED" if not online else "MENU"
	t.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
	t.add_theme_font_size_override("font_size", 64)
	vbox.add_child(t)
	if online:
		var note := Label.new()
		note.text = "The game keeps going while this is open."
		note.add_theme_font_size_override("font_size", 18)
		note.add_theme_color_override("font_color", Color(1, 1, 1, 0.6))
		vbox.add_child(note)
	_button(vbox, "Resume", func(): set_paused(false))
	_button(vbox, "Settings", _open_settings)
	if debug:
		_button(vbox, "Debug menu (F1)", func():
			set_paused(false)
			debug.toggle())
	_more_in_pause_menu(vbox)
	if LevelData.testing != "":
		_button(vbox, "Back to the level builder", _to_builder)
	_button(vbox, "Leave game" if online else "Quit to menu", _to_menu)
	_button(vbox, "Quit game", func():
		Net.leave()
		get_tree().quit())


func _button(parent: Node, text: String, fn: Callable) -> Button:
	var b := Button.new()
	b.name = text.replace(" ", "")
	b.text = text
	b.alignment = HORIZONTAL_ALIGNMENT_LEFT
	b.custom_minimum_size = Vector2(320, 0)
	b.pressed.connect(func():
		Sfx.ui_click()
		fn.call())
	b.mouse_entered.connect(func(): Sfx.play("ui_hover", -10.0))
	parent.add_child(b)
	return b


func _open_settings() -> void:
	_settings = SettingsPanel.new()
	_pause.add_child(_settings)
	UI.place(_settings, 0.5, 0.5, -310, -330)
	_settings.closed.connect(_close_settings)


func _close_settings() -> void:
	if _settings:
		_settings.queue_free()
		_settings = null
	player.camera.fov = Settings.fov


func _to_menu() -> void:
	Net.leave()
	get_tree().paused = false
	Engine.time_scale = 1.0
	get_tree().change_scene_to_file("res://scenes/main_menu.tscn")


## You're trying out a map from the level builder: go back to it.
func _to_builder() -> void:
	get_tree().paused = false
	Engine.time_scale = 1.0
	LevelData.editing = LevelData.testing
	get_tree().change_scene_to_file("res://scenes/level_editor.tscn")
