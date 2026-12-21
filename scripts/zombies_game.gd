extends Node3D
## Zombies mode: loads the map, spawns you, runs the rounds, pays out points,
## and handles pause and game over.

const MAP := "res://maps/downtown.tscn"
const MAX_ALIVE := 24
const INTERMISSION := 9.0

## Points (same economy as the browser version)
const PTS_HIT := 10
const PTS_KILL := 60
const PTS_HEADSHOT := 100
const PTS_MELEE := 130

var map: Node3D
var player: Player
var hud: HUD
var round_num := 0
var to_spawn := 0
var alive_count := 0
var spawn_t := 0.0
var between := 3.0          # countdown to the next round
var in_round := false
var game_over := false
var spawns: Array[Marker3D] = []
var time_alive := 0.0

var box: MysteryBox
var debug: DebugMenu
var debug_free_box := false

var _pause: Control
var _settings: SettingsPanel
var _over: Control
var _ambience: AudioStreamPlayer


func _ready() -> void:
	FX.reset()
	map = (load(MAP) as PackedScene).instantiate()
	add_child(map)
	for m in map.get_node("ZombieSpawns").get_children():
		spawns.append(m)
	var env := map.get_node_or_null("WorldEnvironment") as WorldEnvironment
	Settings.apply_quality(env.environment if env else null, map.get_node_or_null("Sun"))

	player = (load("res://scenes/player.tscn") as PackedScene).instantiate()
	player.game = self
	add_child(player)
	var start := map.get_node("PlayerStart") as Marker3D
	player.global_position = start.global_position
	player.rotation.y = start.rotation.y
	player.give_weapon("jericho")
	player.died.connect(_on_player_died)

	hud = HUD.new()
	add_child(hud)
	hud.setup(player, self)

	_setup_box()
	debug = DebugMenu.new()
	debug.game = self
	add_child(debug)
	_make_minimap()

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


func _exit_tree() -> void:
	if _ambience:
		_ambience.stop()
	Engine.time_scale = 1.0


# ---------------------------------------------------------------- rounds
func _process(delta: float) -> void:
	if game_over:
		return
	time_alive += delta
	if not in_round:
		between -= delta
		if between <= 0.0:
			_start_round(round_num + 1)
		return
	spawn_t -= delta
	if to_spawn > 0 and alive_count < MAX_ALIVE and spawn_t <= 0.0:
		spawn_t = maxf(0.35, 2.0 - round_num * 0.12)
		_spawn_zombie()
	if to_spawn <= 0 and alive_count <= 0:
		_end_round()


func _zombie_count(n: int) -> int:
	if n <= 5:
		return [6, 8, 13, 18, 24][n - 1]
	return int(24 + (n - 5) * 3.5)


func _start_round(n: int) -> void:
	round_num = n
	in_round = true
	to_spawn = _zombie_count(n)
	spawn_t = 1.0
	hud.show_round(n, n == 1)
	Sfx.play("round_start", -2.0)


func _end_round() -> void:
	in_round = false
	between = INTERMISSION
	Sfx.play("round_end", -4.0)
	hud.show_message("ROUND %d SURVIVED" % round_num, "Next round in %d seconds" % int(INTERMISSION), 3.0)


func _pick_spawn() -> Marker3D:
	# somewhere 10-40 m from the player, preferring spots out of sight
	var best: Marker3D = null
	var best_score := -INF
	for s in spawns:
		var d := s.global_position.distance_to(player.global_position)
		if d < 10.0:
			continue
		var score := -absf(d - 24.0) + randf() * 14.0
		if _visible_from_player(s.global_position):
			score -= 12.0
		if score > best_score:
			best_score = score
			best = s
	return best if best else spawns[randi() % spawns.size()]


func _visible_from_player(p: Vector3) -> bool:
	var q := PhysicsRayQueryParameters3D.create(player.camera.global_position, p + Vector3.UP * 1.2, 1)
	return get_world_3d().direct_space_state.intersect_ray(q).is_empty()


func _spawn_zombie() -> void:
	var kind := "walker"
	var r := randf()
	if round_num >= 4 and r < 0.15:
		kind = "brute"
	elif round_num >= 3 and r < 0.35:
		kind = "runner"
	var z := Zombie.new()
	z.setup(kind, round_num, player, self)
	var s := _pick_spawn()
	var off := Vector3(randf_range(-1.5, 1.5), 0, randf_range(-1.5, 1.5))
	add_child(z)
	z.global_position = s.global_position + off
	z.rotation.y = randf() * TAU
	to_spawn -= 1
	alive_count += 1


func respawn_zombie(z: Zombie) -> void:
	var s := _pick_spawn()
	z.global_position = s.global_position
	z.velocity = Vector3.ZERO


func _make_minimap() -> void:
	var center: Vector3 = map.get_meta("minimap_center", Vector3.ZERO)
	var size: float = map.get_meta("minimap_size", 84.0)
	var tex: Texture2D = await Minimap.snapshot(self, center, size)
	player.camera.make_current()
	var mm := Minimap.new()
	mm.setup(self, player, tex, center, size)
	hud.add_minimap(mm)


# ---------------------------------------------------------------- mystery box
func _setup_box() -> void:
	var holder := map.get_node_or_null("BoxSpots")
	if holder == null or holder.get_child_count() == 0:
		return
	box = MysteryBox.new()
	box.game = self
	for s in holder.get_children():
		box.spots.append(s)
	add_child(box)
	box.place(0)


func on_box_teddy(by: int, paid: int) -> void:
	if by == player.net_id and paid > 0:
		player.add_points(paid)
	hud.show_message("BYE BYE", "The box is moving somewhere else", 2.5)


# ---------------------------------------------------------------- debug menu
func is_admin() -> bool:
	return true


func debug_set_round(n: int) -> void:
	debug_kill_all()
	to_spawn = 0
	in_round = false
	round_num = maxi(n - 1, 0)
	between = 0.5


func debug_kill_all() -> void:
	for z in get_tree().get_nodes_in_group("zombies"):
		if z.alive:
			z.take_hit(1e9, false, z.global_position + Vector3.UP, Vector3.FORWARD, player)
	to_spawn = 0


func debug_spawn(kind: String) -> void:
	var z := Zombie.new()
	z.setup(kind, maxi(round_num, 1), player, self)
	add_child(z)
	z.global_position = player.global_position - player.global_basis.z * 6.0
	alive_count += 1


func debug_goto_box() -> void:
	if box:
		player.global_position = box.global_position + box.global_basis.z * 1.6 + Vector3.UP * 0.2
		player.rotation.y = box.global_rotation.y


func debug_move_box() -> void:
	if box and box.spots.size() > 1:
		box.place((box.spot + 1) % box.spots.size())


func debug_goto_start() -> void:
	var start := map.get_node("PlayerStart") as Marker3D
	player.global_position = start.global_position


# ---------------------------------------------------------------- points
func on_zombie_hit(p: Player, _z: Node, head: bool, killed: bool, melee: bool, first: bool) -> void:
	if killed:
		p.add_points(PTS_MELEE if melee else (PTS_HEADSHOT if head else PTS_KILL))
	elif first:
		p.add_points(PTS_HIT)


func on_zombie_died(_z: Node) -> void:
	alive_count = maxi(alive_count - 1, 0)


# ---------------------------------------------------------------- pause / game over
## Listens for Esc even while the game is paused (the game itself stops when paused).
class PauseListener extends Node:
	var game: Node
	func _unhandled_input(event: InputEvent) -> void:
		game._pause_input(event)


func _pause_input(event: InputEvent) -> void:
	if event.is_action_pressed("pause") and not game_over:
		if _settings:
			_close_settings()
		else:
			set_paused(not get_tree().paused)
		get_viewport().set_input_as_handled()
	elif event is InputEventMouseButton and event.pressed and not get_tree().paused and not game_over:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _notification(what: int) -> void:
	# alt-tab away: pause the game
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and not game_over and is_inside_tree() and not get_tree().paused:
		set_paused(true)


func set_paused(p: bool) -> void:
	get_tree().paused = p
	_pause.visible = p
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if p else Input.MOUSE_MODE_CAPTURED
	if p:
		(_pause.find_child("Resume", true, false) as Button).grab_focus()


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
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 8)
	_pause.add_child(box)
	UI.place(box, 0.0, 0.5, 110, -160)
	var t := Label.new()
	t.text = "PAUSED"
	t.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
	t.add_theme_font_size_override("font_size", 64)
	box.add_child(t)
	_button(box, "Resume", func(): set_paused(false))
	_button(box, "Settings", _open_settings)
	_button(box, "Quit to menu", _to_menu)
	_button(box, "Quit game", func(): get_tree().quit())


func _button(box: Node, text: String, fn: Callable) -> Button:
	var b := Button.new()
	b.name = text.replace(" ", "")
	b.text = text
	b.alignment = HORIZONTAL_ALIGNMENT_LEFT
	b.custom_minimum_size = Vector2(320, 0)
	b.pressed.connect(func():
		Sfx.ui_click()
		fn.call())
	b.mouse_entered.connect(func(): Sfx.play("ui_hover", -10.0))
	box.add_child(b)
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
	get_tree().paused = false
	Engine.time_scale = 1.0
	get_tree().change_scene_to_file("res://scenes/main_menu.tscn")


func _on_player_died() -> void:
	game_over = true
	Engine.time_scale = 0.35
	Sfx.play("game_over", 0.0)
	await get_tree().create_timer(2.2 * 0.35).timeout
	Engine.time_scale = 1.0
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	var layer := _menu_layer()
	_over = Control.new()
	_over.set_anchors_preset(Control.PRESET_FULL_RECT)
	layer.add_child(_over)
	var dim := ColorRect.new()
	dim.color = Color(0.05, 0, 0, 0.0)
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	_over.add_child(dim)
	dim.create_tween().tween_property(dim, "color:a", 0.75, 1.2)
	var box := VBoxContainer.new()
	box.alignment = BoxContainer.ALIGNMENT_CENTER
	box.add_theme_constant_override("separation", 10)
	_over.add_child(box)
	UI.place(box, 0.5, 0.5, -400, -220, 800, 0)
	var t := Label.new()
	t.text = "GAME OVER"
	t.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	t.add_theme_font_override("font", load("res://assets/fonts/PermanentMarker.woff2"))
	t.add_theme_font_size_override("font_size", 96)
	t.add_theme_color_override("font_color", HUD.RED)
	box.add_child(t)
	var s := Label.new()
	var mins := int(time_alive) / 60
	s.text = "You survived %d round%s\n\nKills  %d      Headshots  %d      Points  %d      Time  %d:%02d" % [
		round_num, "" if round_num == 1 else "s", player.kills, player.headshots, player.points, mins, int(time_alive) % 60]
	s.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	s.add_theme_font_size_override("font_size", 26)
	box.add_child(s)
	var row := HBoxContainer.new()
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_theme_constant_override("separation", 16)
	box.add_child(row)
	var again := _button(row, "Play again", func(): get_tree().reload_current_scene())
	_button(row, "Main menu", _to_menu)
	again.grab_focus()
