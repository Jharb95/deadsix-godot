class_name RemotePlayer
extends Node3D
## Another player in an online game, as you see them: the soldier model, the gun
## they're holding, their name above their head. Moves smoothly between the
## updates their computer sends (about 20 a second).

const SOLE := 0.02          # thickness of the boot soles
const LOWERS_AFTER := 1.1   # seconds after the last shot before the gun goes back across the chest

# what else a player is doing, packed into one number for the network
enum {AIMING = 1, IN_AIR = 2, EMPTY = 4, RELOADING = 8, PLATING = 16, KNIFING = 32, SPRINTING = 64, STABBING = 128,
	HANDS_UP = 256, INJECTING = 512, FAST_HANDS = 1024}

var peer_id := 0
var player_name := "Player"
var look := ""               # which clothes, see SoldierLooks. Set it before adding the soldier
var alive := true            # false = downed (lying on the floor) or dead
var downed := false
var falling := false         # PvP: just died, the body stays (see PvpBody.fall)
var points := 500
var gun_id := ""
var gun_level := 0           # how often it has been through the Temper Press
var game: Node

var _model: Node3D
var _anim: AnimationPlayer
var _hold: SoldierBody
var _gun: Node3D
var _label: Label3D
var _target_pos := Vector3.ZERO
var _target_yaw := 0.0
var _speed := 0.0
var _crouch := 0.0
var _doing := 0              # the numbers above, added up
var _pitch := 0.0
var _progress := -1.0        # 0..1 through a reload, armor plate or knife swing
var _since_shot := 99.0
var _knife := 1.0            # how far the knife attack you see is, 1 = done
var _knife_heard := -1.0     # the last thing their computer said about it
var _reload := -1.0          # how far the reload you see is
var _heard := -1.0           # the last thing their computer said about it
var _moved := Vector3.ZERO   # smoothed direction of travel
var _was_at := Vector3.ZERO
var _spark: MeshInstance3D   # muzzle flash
var _flash: OmniLight3D
var _flash_t := 0.0
var name_color := Color(0.55, 0.85, 1.0)


func _ready() -> void:
	add_to_group("teammates")
	_model = SoldierLooks.body(look)     # built in Blender (tools/soldier)
	add_child(_model)
	_model.rotation.y = PI       # the model faces +Z, forward is -Z
	_model.position.y = SOLE     # stand on the soles, not on the feet inside the boots
	_anim = _model.find_child("AnimationPlayer", true, false)
	_anim.get_animation("Down").loop_mode = Animation.LOOP_LINEAR      # the only pose that is a finished animation
	_anim.play("Down")
	_anim.active = false
	var skel := _model.find_child("Skeleton3D", true, false) as Skeleton3D
	if skel:
		_hold = SoldierBody.new()
		skel.add_child(_hold)
		_hold.setup(skel)
		_hold.body = self
	_label = Label3D.new()
	_label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	_label.no_depth_test = true
	_label.font_size = 48
	_label.pixel_size = 0.004
	_label.outline_size = 10
	_label.modulate = name_color
	_label.position.y = 2.15
	_label.text = player_name
	add_child(_label)
	_flash = OmniLight3D.new()
	_flash.light_color = Color(1, 0.75, 0.4)
	_flash.light_energy = 0.0
	_flash.omni_range = 5.0
	_flash.position = Vector3(0.2, 1.4, -0.6)
	add_child(_flash)
	_spark = MeshInstance3D.new()
	var quad := QuadMesh.new()
	quad.size = Vector2.ONE * 0.20
	_spark.mesh = quad
	_spark.material_override = FX.flash_material()
	_spark.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_spark.visible = false
	add_child(_spark)
	_target_pos = global_position
	_was_at = global_position


## Called with each update from that player's computer.
func apply_state(pos: Vector3, yaw: float, speed: float, crouch: float, gun: String, is_alive: bool, is_downed: bool, pts: int,
		pitch := 0.0, doing := 0, progress := -1.0) -> void:
	_target_pos = pos
	_target_yaw = yaw
	_speed = speed
	_crouch = crouch
	alive = is_alive
	downed = is_downed
	points = pts
	_pitch = pitch
	_doing = doing
	_progress = progress
	if gun != WeaponData.tag(gun_id, gun_level):
		_set_gun(gun.get_slice("+", 0), int(gun.get_slice("+", 1)) if "+" in gun else 0)


func _set_gun(id: String, level := 0) -> void:
	gun_id = id
	gun_level = level
	if _gun:
		_gun.queue_free()
		_gun = null
	if _hold:
		_hold.gun = null
		_hold.set_model(null)
	if id == "" or _hold == null:
		return
	_gun = Node3D.new()
	add_child(_gun)
	var model: Node3D = (load(WeaponData.model_path(id)) as PackedScene).instantiate()
	_gun.add_child(model)
	GunTemper.paint(model, id, level)
	_hold.gun_id = id
	_hold.set_model(model)
	_hold.gun = _gun


## The end of the barrel.
func muzzle() -> Vector3:
	if _gun == null:
		return global_position + Vector3.UP * 1.4
	return _gun.global_transform * GunSights.marker(_gun.get_child(0), "Attach_Muzzle")


func shot_fx(gun: String) -> void:
	_show_shot()
	Sfx.shot_at(gun, global_position + Vector3.UP * 1.4)


func _show_shot() -> void:
	_flash_t = 0.06
	_since_shot = 0.0
	_spark.rotation.z = randf() * TAU
	if _hold:
		_hold.shot()


## Which way they are moving over the ground, in the world, metres a second.
func _travel(delta: float) -> Vector3:
	if _speed < 0.3:
		_was_at = global_position
		return Vector3.ZERO
	# the speed comes from their computer, the direction from where they're going
	_moved = _moved.lerp((global_position - _was_at) / maxf(delta, 0.001), clampf(delta * 12.0, 0, 1))
	_was_at = global_position
	var flat := Vector3(_moved.x, 0, _moved.z)
	return (flat.normalized() if flat.length() > 0.2 else -global_basis.z) * _speed


func _process(delta: float) -> void:
	global_position = global_position.lerp(_target_pos, clampf(delta * 14.0, 0, 1))
	rotation.y = lerp_angle(rotation.y, _target_yaw, clampf(delta * 14.0, 0, 1))
	_flash_t -= delta
	_flash.light_energy = 2.0 if _flash_t > 0.0 else 0.0
	_label.text = player_name + ("  (DOWN)" if downed else "")
	_label.modulate = Color(1, 0.4, 0.3) if downed else name_color
	_label.position.y = lerpf(_label.position.y, 1.35 if downed else lerpf(2.15, 1.75, _crouch), clampf(delta * 6.0, 0, 1))
	_animate(delta)
	visible = alive or downed or falling


func _animate(delta: float) -> void:
	if _hold == null:
		return
	# downed: on their knees with the gun put away
	if _gun:
		_gun.visible = not downed and _doing & HANDS_UP == 0
	_hold.influence = move_toward(_hold.influence, 0.0 if downed else 1.0, delta * 3.5)
	_anim.active = _hold.influence < 1.0
	_since_shot += delta
	var go := _travel(delta)
	_hold.velocity = Vector2(-go.dot(global_basis.x), -go.dot(global_basis.z)) if not downed else Vector2.ZERO
	_hold.crouch = _crouch
	_hold.pitch = _pitch
	_hold.aiming = _doing & AIMING != 0 or _since_shot < LOWERS_AFTER
	_hold.sprinting = _doing & SPRINTING != 0
	_hold.hands_up = _doing & HANDS_UP != 0
	_hold.airborne = _doing & IN_AIR != 0
	_hold.empty = _doing & EMPTY != 0
	_hold.plate = _progress if _doing & PLATING else -1.0
	_hold.inject = _progress if _doing & INJECTING else -1.0
	_update_knife(delta)
	_update_reload(delta)
	_hold.update(delta)
	var end := muzzle()
	_flash.global_position = end
	_spark.global_position = end
	_spark.visible = _flash_t > 0.0 and not downed and _doing & HANDS_UP == 0


## The knife is far too quick for 20 updates a second, so it runs by itself once it starts.
func _update_knife(delta: float) -> void:
	var stab := _doing & STABBING != 0
	if _doing & KNIFING == 0 or downed:
		_knife = 1.0
		_knife_heard = -1.0
	else:
		_knife += delta / KnifeMoves.length(stab)
		if _progress != _knife_heard:
			_knife_heard = _progress
			if (_knife >= 1.0 and _progress < 0.6) or absf(_knife - _progress) > 0.2:
				_knife = _progress
	_hold.knife = clampf(_knife, 0.0, 1.0)
	_hold.stabbing = stab


## The reload runs by itself between updates, and is nudged if it drifts from what they're really doing.
func _update_reload(delta: float) -> void:
	if _doing & FAST_HANDS:
		delta *= Perks.RELOAD
	var before := _reload
	if _doing & RELOADING == 0 or downed:
		_reload = -1.0
	elif ShellReload.uses(gun_id):
		_update_shells(delta)
	else:
		_reload += delta / float(WeaponData.get_stats(gun_id)["reload"])
		if before < 0.0 or absf(_reload - _progress) > 0.08:
			_reload = _progress
		_reload = clampf(_reload, 0.0, 1.0)
	_hold.reload = _reload
	if ShellReload.uses(gun_id):
		return
	if before < ReloadMoves.DROP and _reload >= ReloadMoves.DROP and _reload < ReloadMoves.IN and _gun:
		var mag := _gun.find_child("Mag", true, false) as MeshInstance3D
		if mag:
			DroppedMag.spawn(game if game else get_parent(), mag, mag.global_transform, _travel(0.0) * 0.6 + Vector3.DOWN * 0.6)


## One shell at a time: carry on through the step they're in, and go to the next when they do.
func _update_shells(delta: float) -> void:
	var s := ShellReload.step(_reload)
	if _reload >= 0.0:
		_reload = minf(_reload + delta / float(ShellReload.TIME[s]), s + 0.999)
	if _progress != _heard or _reload < 0.0:
		_heard = _progress
		if _reload < 0.0 or ShellReload.step(_progress) != s or absf(_reload - _progress) > 0.2:
			_reload = maxf(_progress, 0.0)


## Zombies (on the host) hit a remote player: tell that player's computer.
func take_damage(amount: float, from_pos: Vector3) -> void:
	if game:
		game.hurt_remote(peer_id, amount, from_pos)


## Where teammates aim the revive prompt.
func interact_point() -> Vector3:
	return global_position + Vector3.UP * 0.4


func prompt_text(p: Node) -> String:
	if downed and p.alive:
		return "Hold E to revive %s" % player_name
	return ""


func interact(p: Node) -> void:
	if downed and game:
		game.start_revive(peer_id)
