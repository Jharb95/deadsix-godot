class_name GunCard
extends VBoxContainer
## Your PvP gun, turning slowly, with arrows to pick another one and what it's good at.

const BARS := ["Damage", "Fire rate", "Magazine", "Control"]

var _ids: Array = []
var _at := 0
var _name: Label
var _kind: Label
var _turn: Node3D
var _cam: Camera3D
var _fills := {}


func _ready() -> void:
	add_theme_constant_override("separation", 8)
	_ids = WeaponData.WEAPONS.keys().filter(func(id): return id != PvpGame.SIDEARM)
	_at = maxi(_ids.find(PvpGame.my_gun()), 0)
	var view := SubViewportContainer.new()
	view.stretch = true
	view.custom_minimum_size = Vector2(420, 170)
	view.size_flags_vertical = Control.SIZE_EXPAND_FILL
	view.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(view)
	var vp := SubViewport.new()
	vp.own_world_3d = true
	vp.transparent_bg = true
	vp.msaa_3d = Viewport.MSAA_4X
	view.add_child(vp)
	_cam = Camera3D.new()
	_cam.fov = 24
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0, 0, 0, 0)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.62, 0.72, 0.9)
	env.ambient_light_energy = 0.9
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	_cam.environment = env
	vp.add_child(_cam)
	for l in [[Vector3(-40, 35, 0), Color(1, 0.94, 0.85), 2.6], [Vector3(-15, -130, 0), Color(0.45, 0.65, 1.0), 2.0]]:
		var sun := DirectionalLight3D.new()
		sun.rotation_degrees = l[0]
		sun.light_color = l[1]
		sun.light_energy = l[2]
		vp.add_child(sun)
	_turn = Node3D.new()
	vp.add_child(_turn)

	var row := HBoxContainer.new()
	add_child(row)
	UI.button(row, "‹", _step.bind(-1)).custom_minimum_size.x = 56
	var mid := VBoxContainer.new()
	mid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	mid.add_theme_constant_override("separation", -4)
	row.add_child(mid)
	_name = UI.label(mid, "", 30, Color.WHITE, UI.bold())
	_kind = UI.label(mid, "", 17, UI.DIM)
	for l in [_name, _kind]:
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	UI.button(row, "›", _step.bind(1)).custom_minimum_size.x = 56

	var grid := GridContainer.new()
	grid.columns = 4
	grid.add_theme_constant_override("h_separation", 12)
	grid.add_theme_constant_override("v_separation", 4)
	add_child(grid)
	for b in BARS:
		UI.label(grid, b, 17, UI.DIM)
		var bar := ProgressBar.new()
		bar.show_percentage = false
		bar.max_value = 1.0
		bar.step = 0.001
		bar.custom_minimum_size.y = 10
		bar.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		bar.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		for part in [["background", Color(1, 1, 1, 0.12)], ["fill", UI.GOLD]]:
			var sb := StyleBoxFlat.new()
			sb.bg_color = part[1]
			sb.set_corner_radius_all(5)
			bar.add_theme_stylebox_override(part[0], sb)
		grid.add_child(bar)
		_fills[b] = bar
	_show()


func _step(by: int) -> void:
	_at = posmod(_at + by, _ids.size())
	Settings.pvp_gun = _ids[_at]
	Settings.save_settings()
	_show()


func _show() -> void:
	var id: String = _ids[_at]
	var s := WeaponData.get_stats(id)
	_name.text = s["name"]
	_kind.text = {"AR": "Assault rifle", "SMG": "Submachine gun", "LMG": "Machine gun"}.get(s["cls"], s["cls"])
	var shot: float = float(s["dmg"]) * float(s.get("pellets", 1))
	_bar("Damage", sqrt(shot / 200.0))
	_bar("Fire rate", float(s["rpm"]) / 1000.0)
	_bar("Magazine", sqrt(float(s["mag"]) / 75.0))
	_bar("Control", 1.0 - float(s["recoil"]) / 0.066)
	for old in _turn.get_children():
		old.queue_free()
	var model: Node3D = (load(WeaponData.model_path(id)) as PackedScene).instantiate()
	_turn.add_child(model)
	var box := AABB()
	for m: MeshInstance3D in model.find_children("*", "MeshInstance3D", true, false):
		var b := m.global_transform * m.get_aabb()
		box = b if box.size == Vector3.ZERO else box.merge(b)
	model.position -= box.get_center()
	# far enough back for its whole length, or height
	var tall := maxf(box.size.y, box.size.z / 2.7)
	_cam.position = Vector3(0, tall * 0.35, tall * 0.60 / tan(deg_to_rad(_cam.fov * 0.5)) + box.size.x)
	_cam.look_at(Vector3.ZERO)
	_turn.rotation.y = PI / 2 + 0.35


func _bar(what: String, v: float) -> void:
	_fills[what].create_tween().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC).tween_property(_fills[what], "value", clampf(v, 0.04, 1.0), 0.25)


func _process(_delta: float) -> void:
	_turn.rotation.y = PI / 2 + sin(Time.get_ticks_msec() / 1600.0) * 0.45      # never end-on, so you can always tell what it is
