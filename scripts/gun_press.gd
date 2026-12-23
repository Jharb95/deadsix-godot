@tool
class_name GunPress
extends Node3D
## The Temper Press: hand over the gun you're holding and points, and it comes back stronger, with a
## bigger magazine and a new look. Three times per gun; prices and strength are LEVELS in weapon_data.gd.
##
##   idle   -> press E (pay)      -> work: your gun lies in the hearth, the ram hits it three times
##   work   -> after WORK         -> ready: it stands there, press E to take it
##   ready  -> nobody takes it    -> after READY_TIME it goes back to its owner by itself, so a gun
##                                   is never lost and the press is never blocked for the others
## Put one anywhere against a wall; the front is +Z. Online the host decides who was first (press_request
## in zombies_game.gd) and everyone sees the same thing. The model comes from tools/press/build.py.

const WORK := 3.6
const READY_TIME := 25.0
const HITS := [0.95, 1.65, 2.35]      # seconds into the work that the ram comes down
const DROP := 0.185                   # how far, in meters
const LONGEST := 1.02                 # longer guns are shown a bit smaller, so they fit between the posts
const BIGGEST := 1.35                 # and pistols a bit bigger

var game: Node
var state := "idle"         # idle, work, ready
var t := 0.0
var owner_id := 0           # network id of whoever's gun it is
var gun := ""
var level := 0

var _model: Node3D
var _home := {}             # moving part -> where it belongs
var _pivot := {}            # marker -> its place
var _show: Node3D           # the gun in the hearth
var _hot: ShaderMaterial
var _light: OmniLight3D
var _glow: StandardMaterial3D
var _was_t := 0.0


func _ready() -> void:
	_model = (load("res://assets/press/press.gltf") as PackedScene).instantiate()
	add_child(_model)
	for part in ["Ram", "Spring", "Needle", "Lever"]:
		_home[part] = _model.find_child(part, true, false)
	for m in ["Hearth", "Gauge", "LeverPivot", "SpringTop"]:
		_pivot[m] = (_model.find_child(m, true, false) as Node3D).position
	_effects()
	if Engine.is_editor_hint():
		return
	# you bump into the posts, the hearth and what hangs above it
	var body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(1.62, 1.9, 0.5)
	cs.shape = bs
	cs.position = Vector3(0.08, 0.95, 0.0)
	body.add_child(cs)
	add_child(body)
	add_to_group("interactable")


func _effects() -> void:
	_light = OmniLight3D.new()
	_light.light_color = Color(1.0, 0.50, 0.18)
	_light.light_energy = 1.1
	_light.omni_range = 4.5
	_light.position = Vector3(0, 1.30, 0.62)
	add_child(_light)
	# the hot coil between the bricks
	var g := MeshInstance3D.new()
	var q := PlaneMesh.new()
	q.size = Vector2(1.10, 0.10)
	g.mesh = q
	_glow = StandardMaterial3D.new()
	_glow.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_glow.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_glow.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	_glow.albedo_color = Color(1.0, 0.30, 0.05, 0.5)
	g.material_override = _glow
	g.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	g.position = (_pivot["Hearth"] as Vector3) + Vector3.DOWN * 0.012
	add_child(g)


# ---------------------------------------------------------------- using it
## The spot you have to be close to and looking at to use it.
func interact_point() -> Vector3:
	return global_transform * Vector3(0, 1.05, 0.25)


func prompt_text(player: Node) -> String:
	match state:
		"idle":
			var g: Dictionary = player.current_gun()
			if g.is_empty():
				return ""
			if g.loan:
				return "You can't upgrade a borrowed gun"
			if g.level >= WeaponData.TOP_LEVEL:
				return "%s can't get any stronger" % WeaponData.of(g)["name"]
			var up: Dictionary = WeaponData.LEVELS[g.level + 1]
			return "Hold [E] to upgrade to %s [%d]   %dx damage, bigger magazine" % [WeaponData.upgraded(g.id, g.level + 1)["name"], up["cost"], int(up["dmg"])]
		"ready":
			if player.net_id == owner_id:
				return "Hold [E] to take your %s" % WeaponData.upgraded(gun, level)["name"]
	return ""


func interact(player: Node) -> void:
	if state == "ready" and player.net_id == owner_id:
		game.press_take(self)
		Sfx.play("buy", -5.0, 0.8)
		return
	var g: Dictionary = player.current_gun()
	if state != "idle" or g.is_empty():
		return
	if g.loan or g.level >= WeaponData.TOP_LEVEL or not player.spend(WeaponData.LEVELS[g.level + 1]["cost"]):
		Sfx.play("deny", -4.0)
		return
	Sfx.play("buy", -3.0)
	game.press_request(self, g.id, g.level + 1)


## Everyone runs this (online it comes from the host).
func start(by: int, id: String, to_level: int) -> void:
	owner_id = by
	gun = id
	level = to_level
	state = "work"
	t = 0.0
	_was_t = 0.0
	Sfx.play_at("press_start", global_position + Vector3.UP, -2.0)
	_lay_down()


## The gun has been taken out.
func empty() -> void:
	state = "idle"
	t = 0.0
	owner_id = 0
	if _show:
		_show.queue_free()
		_show = null
	_hot = null


func owner_left(id: int) -> void:
	if state != "idle" and owner_id == id:
		empty()


## The gun in the hearth, lying on its side with the muzzle to the left.
func _lay_down() -> void:
	if _show:
		_show.queue_free()
	_show = Node3D.new()
	add_child(_show)
	var m: Node3D = (load(WeaponData.model_path(gun)) as PackedScene).instantiate()
	_show.add_child(m)
	_hot = GunTemper.glowing(m, gun, level)
	var box := LevelPieces.bounds_of(m)
	var s := minf(LONGEST / box.size.z, BIGGEST)
	# turned so the barrel runs along X; its middle is at the middle of _show
	m.basis = Basis(Vector3.UP, PI / 2).scaled(Vector3.ONE * s)
	m.position = m.basis * -box.get_center()
	_show.set_meta("thick", box.size.x * s)
	_show.set_meta("tall", box.size.y * s)


# ---------------------------------------------------------------- moving parts
func _process(delta: float) -> void:
	if Engine.is_editor_hint():
		return
	if state == "idle":
		_pose(0.0, 0.0, 0.0)
		return
	t += delta
	if state == "work":
		_work()
		if t >= WORK:
			state = "ready"
			t = 0.0
			Sfx.play_at("press_done", global_position + Vector3.UP, -2.0)
	else:
		_stand(clampf(t / 0.7, 0, 1))
		_pose(0.0, 0.0, 1.0 - clampf(t / 1.5, 0, 1))
		if t >= READY_TIME and game and owner_id == game.player.net_id:
			game.press_take(self)
	_was_t = t


func _work() -> void:
	var down := 0.0
	var pressure := 0.0
	for hit: float in HITS:
		# comes down fast, stops dead on the gun, goes back up on its springs
		down = maxf(down, smoothstep(hit - 0.16, hit, t) if t < hit else 1.0 - smoothstep(hit + 0.10, hit + 0.45, t))
		pressure = maxf(pressure, smoothstep(hit - 0.05, hit + 0.02, t) * (1.0 - smoothstep(hit + 0.08, hit + 0.5, t)))
		if _was_t < hit and t >= hit:
			_hit()
	var warm := smoothstep(0.0, 0.8, t)
	_stand(0.0)
	if _hot:
		_hot.set_shader_parameter("heat", warm * (1.0 - smoothstep(HITS[-1] + 0.2, WORK, t)))
	_pose(down, pressure, warm)


func _hit() -> void:
	var at := global_transform * ((_pivot["Hearth"] as Vector3) + Vector3(0, 0.04, 0.05))
	Sfx.play_at("press_hit", at, 0.0, randf_range(0.95, 1.05))
	FX.sparks(game if game else get_parent(), at, (global_basis.z + Vector3.UP * 0.5).normalized())


## 0 = lying in the hearth, 1 = standing up so you can see it.
func _stand(k: float) -> void:
	if _show == null:
		return
	k = k * k * (3.0 - 2.0 * k)
	var lie: float = _show.get_meta("thick") * 0.5 + 0.012
	var up: float = _show.get_meta("tall") * 0.5 + 0.05 + sin(t * 2.0) * 0.008 * k
	_show.position = (_pivot["Hearth"] as Vector3) + Vector3(0, lerpf(lie, up, k), 0.06 * k)
	_show.rotation.x = -PI / 2 * (1.0 - k)


func _pose(down: float, pressure: float, warm: float) -> void:
	(_home["Ram"] as Node3D).position.y = -DROP * down
	# the springs hang from the top and stretch with the ram
	var top: float = _pivot["SpringTop"].y
	var stretch := 1.0 + DROP * down / (top - 1.24)
	(_home["Spring"] as Node3D).scale.y = stretch
	(_home["Spring"] as Node3D).position.y = top * (1.0 - stretch)
	_turn("Needle", _pivot["Gauge"], Vector3.BACK, deg_to_rad(lerpf(125.0, -95.0, pressure)))
	_turn("Lever", _pivot["LeverPivot"], Vector3.RIGHT, deg_to_rad(-24.0) * sin(clampf(down, 0, 1) * PI * 0.5))
	var flicker := 1.0 + 0.06 * sin(Time.get_ticks_msec() * 0.011) + 0.04 * sin(Time.get_ticks_msec() * 0.029)
	_light.light_energy = lerpf(1.0, 2.4, warm) * flicker
	_glow.albedo_color.a = lerpf(0.45, 1.0, warm) * flicker


func _turn(part: String, about: Vector3, axis: Vector3, angle: float) -> void:
	(_home[part] as Node3D).transform = Transform3D(Basis(), about) * Transform3D(Basis(axis, angle), Vector3.ZERO) * Transform3D(Basis(), -about)
