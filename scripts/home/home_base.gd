class_name HomeBase
extends GameMode
## Your hideout between raids: the stash, somebody to trade with, and the door to the city.
## What's yours is in Profile. The room is put together from the level builder's pieces and assets/raid.
## The corner behind the fence is for later: that's where building your own base starts.

const HALF := Vector2(5.2, 4.0)      # half the room, in metres
const TALL := 3.1

var _layer: CanvasLayer
var _root: Control
var _screen: Control
var _cash: Label
var _ready_to_go := false            # friends: you pressed Go, so the host's city may take you


func _ready() -> void:
	FX.reset()
	Profile.open()
	LevelData.testing = ""
	online = Net.online
	is_host = Net.is_host()
	map = Node3D.new()
	map.name = "Hideout"
	add_child(map)
	_build()
	add_player()
	player.regens = true
	player.global_position = Vector3(1.0, 0.05, 2.0)
	player.rotation.y = 0.35
	hud = HUD.new()
	add_child(hud)
	hud.setup(player, self)
	hud.only_words()
	Profile.arm()
	_hold_gun()
	player.stowed = true
	_layer = CanvasLayer.new()
	_layer.layer = 7
	add_child(_layer)
	_root = Control.new()
	_root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.theme = load("res://ui/theme.tres")
	_layer.add_child(_root)
	_cash = UI.label(_root, "", 34, UI.GOLD, UI.bold())
	UI.place(_cash, 0.0, 0.0, 40, 28, 500, 46)
	add_menus()
	Net.waiting.connect(func(): _toast("The host is still at home. You go in together when they do."))
	Net.left.connect(func(m): _toast(m))
	Net.players_changed.connect(_refresh_door)
	if Profile.note != "":
		_toast(Profile.note, 8.0)
		Profile.note = ""
	elif Profile.stats["raids"] == 0:
		_show_help.call_deferred()
	Profile.save()


func _exit_tree() -> void:
	_stop()


func _process(_d: float) -> void:
	_cash.text = "$%s" % BagScreen.commas(Profile.cash)


func _hold_gun() -> void:
	var ids := []
	for w in ["primary", "sidearm"]:
		if Profile.kit.worn[w]:
			ids.append(Profile.kit.worn[w]["id"])
	if not ids.is_empty():
		player.set_loadout(ids)


# ---------------------------------------------------------------- the room
func _wall(center: Vector3, size: Vector3, mat: String) -> void:
	var m := MeshInstance3D.new()
	var b := BoxMesh.new()
	b.size = size
	m.mesh = b
	m.material_override = LevelPieces.material(mat)
	m.position = center
	map.add_child(m)
	var body := StaticBody3D.new()
	var c := CollisionShape3D.new()
	var s := BoxShape3D.new()
	s.size = size
	c.shape = s
	body.add_child(c)
	body.position = center
	map.add_child(body)


func _thing(what: Node3D, at: Vector3, yaw := 0.0, solid := true) -> Node3D:
	map.add_child(what)
	what.position = at
	what.rotation.y = deg_to_rad(yaw)
	if solid:
		var box := LevelPieces.bounds_of(what)
		var body := StaticBody3D.new()
		var c := CollisionShape3D.new()
		var s := BoxShape3D.new()
		s.size = box.size
		c.shape = s
		c.position = box.get_center()
		body.add_child(c)
		what.add_child(body)
	return what


func _prop(id: String, at: Vector3, yaw := 0.0) -> Node3D:
	return _thing(LevelPieces.make(id, LevelPieces.Mode.GAME), at, yaw, false)


func _lamp(at: Vector3, color: Color, energy: float, reach: float, shadows := false) -> void:
	var l := OmniLight3D.new()
	l.light_color = color
	l.light_energy = energy
	l.omni_range = reach
	l.shadow_enabled = shadows
	map.add_child(l)
	l.position = at + Vector3.DOWN * 0.35
	var shade := MeshInstance3D.new()          # an enamelled factory lamp on a cord
	var cone := CylinderMesh.new()
	cone.top_radius = 0.05
	cone.bottom_radius = 0.24
	cone.height = 0.17
	cone.cap_bottom = false
	shade.mesh = cone
	var paint := StandardMaterial3D.new()
	paint.albedo_color = Color(0.06, 0.10, 0.08)
	paint.metallic = 0.3
	paint.roughness = 0.35
	paint.cull_mode = BaseMaterial3D.CULL_DISABLED
	shade.material_override = paint
	shade.position = at
	shade.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	map.add_child(shade)
	var bulb := MeshInstance3D.new()
	var ball := SphereMesh.new()
	ball.radius = 0.045
	ball.height = 0.09
	bulb.mesh = ball
	var hot := StandardMaterial3D.new()
	hot.emission_enabled = true
	hot.emission = color
	hot.emission_energy_multiplier = 5.0
	bulb.material_override = hot
	bulb.position = at + Vector3.DOWN * 0.07
	bulb.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	map.add_child(bulb)
	var cord := MeshInstance3D.new()
	var rope := CylinderMesh.new()
	rope.top_radius = 0.008
	rope.bottom_radius = 0.008
	rope.height = TALL - at.y
	cord.mesh = rope
	cord.material_override = paint
	cord.position = Vector3(at.x, (TALL + at.y) / 2.0, at.z)
	map.add_child(cord)


func _spot(at: Vector3, text: String, use: Callable, tall := 1.0) -> void:
	var s := HomeSpot.new(text, use, tall)
	map.add_child(s)
	s.position = at


func _build() -> void:
	var start := Marker3D.new()
	start.name = "PlayerStart"
	start.position = Vector3(1.0, 0, 2.0)
	map.add_child(start)
	var x := HALF.x
	var z := HALF.y
	_wall(Vector3(0, -0.1, 0), Vector3(x * 2 + 0.6, 0.2, z * 2 + 0.6), "concrete")
	_wall(Vector3(0, TALL + 0.1, 0), Vector3(x * 2 + 0.6, 0.2, z * 2 + 0.6), "concrete")
	for s in [-1.0, 1.0]:
		_wall(Vector3(0, TALL / 2, s * (z + 0.15)), Vector3(x * 2 + 0.6, TALL, 0.3), "brick")
		_wall(Vector3(s * (x + 0.15), TALL / 2, 0), Vector3(0.3, TALL, z * 2), "brick")
	for px in [-2.6, 2.6]:                       # beams across the ceiling
		_wall(Vector3(px, TALL - 0.15, 0), Vector3(0.3, 0.3, z * 2), "concrete")
	# the stash: shelves full of what you've brought home, along the left wall
	for i in 2:
		_thing(LootBox.model("rack"), Vector3(-x + 0.26, 0, -2.4 + i * 1.35), 90)
	for b in [["crate", Vector3(-x + 0.30, 0.17, -2.4), 88.0], ["ammo", Vector3(-x + 0.28, 0.73, -2.55), 94.0], ["toolbox", Vector3(-x + 0.28, 0.73, -1.05), 86.0],
			["duffel", Vector3(-x + 0.28, 1.29, -2.4), 92.0], ["ammo", Vector3(-x + 0.28, 1.29, -1.05), 85.0], ["duffel", Vector3(-x + 0.30, 0.17, -1.05), 84.0]]:
		_thing(LootBox.model(b[0]), b[1], b[2], false)
	_thing(LootBox.model("safe"), Vector3(-x + 0.36, 0, 0.45), 90)
	_spot(Vector3(-x + 0.55, 0, -1.7), "Press E to open your stash", _open_stash, 1.1)
	_spot(Vector3(-x + 0.55, 0, 0.45), "Press E to open your stash", _open_stash, 0.6)
	# the trader: a workbench with a till, against the back wall
	_thing(LootBox.model("bench"), Vector3(-1.6, 0, -z + 0.40))
	_thing(LootBox.model("register"), Vector3(-1.2, 0.86, -z + 0.42), 0, false)
	_thing(LootBox.model("ammo"), Vector3(-2.05, 0.86, -z + 0.36), 12, false)
	_thing(LootBox.model("medical"), Vector3(-0.35, 0, -z + 0.22))
	_thing(LootBox.model("crate"), Vector3(0.75, 0, -z + 0.45), 3)
	_thing(LootBox.model("crate"), Vector3(0.78, 0.46, -z + 0.42), -5, false)
	_spot(Vector3(-1.5, 0, -z + 0.5), "Press E to buy and sell", _open_shop, 1.0)
	# the way out, right wall
	_thing(LootBox.model("door"), Vector3(x - 0.02, 0, -1.6), -90)
	_spot(Vector3(x - 0.2, 0, -1.6), "Press E to go to the city", _open_door, 1.2)
	# for later
	_thing(LootBox.model("bench"), Vector3(3.0, 0, z - 0.42), 180)
	_thing(LootBox.model("toolbox"), Vector3(3.5, 0.86, z - 0.42), 172, false)
	_spot(Vector3(3.0, 0, z - 0.5), "Workbench: crafting and building come later", func(): _toast("Keep your scrap, cloth and electronics. You'll build with them here later."), 0.9)
	# somebody lives here
	_prop("couch", Vector3(-1.9, 0, z - 0.75), 180)
	_prop("pallet", Vector3(-1.9, 0, 1.7), 4)
	_thing(LootBox.model("ammo"), Vector3(-2.2, 0.15, 1.65), 34, false)
	_prop("lab_chest", Vector3(-x + 0.6, 0, z - 0.6), 135)
	_prop("tires", Vector3(x - 0.65, 0, 1.5), 20)
	_prop("barrel", Vector3(x - 0.55, 0, -z + 0.55), 0)
	_prop("barrel", Vector3(x - 1.25, 0, -z + 0.50), 70)
	_prop("trash_2", Vector3(x - 0.7, 0, z - 0.6), 30)
	_prop("cone_1", Vector3(2.4, 0, -z + 0.5), 12)
	_prop("cinder", Vector3(1.9, 0, -z + 0.35), 12)
	_thing(LootBox.model("duffel"), Vector3(0.3, 0, z - 0.5), 200, false)
	if ResourceLoader.exists("res://assets/ui/map_city.jpg"):
		_poster("res://assets/ui/map_city.jpg", Vector3(x - 0.01, 1.65, 0.3), -90)
	_lamp(Vector3(-1.4, 2.25, -2.6), Color(1.0, 0.80, 0.56), 3.0, 8.0, true)
	_lamp(Vector3(-3.6, 2.25, -0.9), Color(1.0, 0.76, 0.50), 2.4, 7.0)
	_lamp(Vector3(2.6, 2.25, 1.0), Color(1.0, 0.82, 0.60), 3.0, 9.0, true)
	var we := WorldEnvironment.new()
	we.name = "WorldEnvironment"
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0.01, 0.012, 0.016)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.55, 0.62, 0.78)
	env.ambient_light_energy = 0.28
	env.tonemap_mode = Environment.TONE_MAPPER_ACES
	env.tonemap_exposure = 1.1
	env.glow_enabled = true
	env.glow_intensity = 0.5
	we.environment = env
	map.add_child(we)
	Settings.apply_quality(env, null)


func _poster(path: String, at: Vector3, yaw: float) -> void:
	var m := MeshInstance3D.new()
	var q := QuadMesh.new()
	q.size = Vector2(1.28, 0.8)
	m.mesh = q
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = load(path)
	mat.roughness = 0.85
	m.material_override = mat
	map.add_child(m)
	m.position = at
	m.rotation.y = deg_to_rad(yaw)


# ---------------------------------------------------------------- screens
func _show(c: Control) -> void:
	_close()
	_screen = c
	_root.add_child(c)
	player.input_enabled = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	UI.appear(c)


func _close() -> void:
	if _screen == null:
		return
	_screen.queue_free()
	_screen = null
	Profile.save()
	Profile.arm()
	_hold_gun()
	player.stowed = true
	player.input_enabled = true
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _pause_input(event: InputEvent) -> void:
	if _screen and event.is_action_pressed("pause"):
		_close()
		get_viewport().set_input_as_handled()
	elif _screen and event is InputEventMouseButton:
		return
	else:
		super(event)


func _unhandled_input(event: InputEvent) -> void:
	if _pause.visible:
		return
	if event.is_action_pressed("scoreboard"):
		if _screen:
			_close()
		else:
			_open_stash()


func set_paused(p: bool) -> void:
	if p and _screen:
		return                    # alt-tab with the stash open
	super(p)


func _open_stash() -> void:
	Sfx.play("rustle", -8.0)
	var s := BagScreen.new(Profile.kit, BagScreen.StashSide.new(Profile.kit))
	s.closed.connect(_close)
	_show(s)


func _open_shop() -> void:
	var s := ShopScreen.new()
	s.closed.connect(_close)
	_show(s)


func _open_door() -> void:
	var d := DoorScreen.new(self)
	d.closed.connect(_close)
	_show(d)


func _show_help() -> void:
	var holder := Control.new()
	holder.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	RaidHud.help_sheet(holder, _close)
	_show(holder)


func _more_in_pause_menu(box: VBoxContainer) -> void:
	_button(box, "How it works", func():
		set_paused(false)
		_show_help())


func _toast(text: String, secs := 5.0) -> void:
	hud.show_message("", text, secs)
	if _screen is DoorScreen:
		(_screen as DoorScreen).say(text)


# ---------------------------------------------------------------- going in
## Net asks this when the host's raid starts.
func raid_opened() -> bool:
	if is_host:
		return true
	if not _ready_to_go:
		_toast("The host went into the city. Press Go in at the door when you're ready.", 8.0)
	return _ready_to_go


func go_in() -> void:
	Profile.arm()
	Profile.save()
	if online and not is_host:
		_ready_to_go = true
		Net.tell_role(Profile.settings["role"])
		Net.ask_in()
		return
	if online:
		Net.start_game(Settings.map_id, "raid")
	else:
		Loading.go("res://scenes/raid.tscn", Settings.map_id)


func host() -> void:
	if Net.host(Net.MAX_RAID) == OK:
		online = true
		is_host = true
		_refresh_door()


func join(code: String) -> void:
	_ready_to_go = false
	if Net.join(code) == OK:
		online = true
		is_host = false
		_toast("Connecting…")


func leave_group() -> void:
	Net.leave()
	online = false
	is_host = true
	_ready_to_go = false
	_refresh_door()


func _refresh_door() -> void:
	if _screen is DoorScreen:
		(_screen as DoorScreen).refresh()


func on_host_lost(message: String) -> void:
	online = false
	is_host = true
	_ready_to_go = false
	_toast(message)
	_refresh_door()
