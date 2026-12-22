class_name RemotePlayer
extends Node3D
## Another player in an online game, as you see them: the soldier model, the gun
## they're holding, their name above their head. Moves smoothly between the
## updates their computer sends (about 20 a second).

const SOLE := 0.02          # thickness of the boot soles

var peer_id := 0
var player_name := "Player"
var alive := true            # false = downed (lying on the floor) or dead
var downed := false
var points := 500
var gun_id := ""
var game: Node

var _model: Node3D
var _anim: AnimationPlayer
var _hold: SoldierHold
var _gun: Node3D
var _label: Label3D
var _target_pos := Vector3.ZERO
var _target_yaw := 0.0
var _speed := 0.0
var _crouch := 0.0
var _anim_now := ""
var _flash: OmniLight3D
var _flash_t := 0.0


func _ready() -> void:
	add_to_group("teammates")
	_model = (load("res://assets/characters/Soldier.gltf") as PackedScene).instantiate()   # built in Blender (tools/soldier)
	add_child(_model)
	_model.rotation.y = PI       # the model faces +Z, forward is -Z
	_model.position.y = SOLE     # stand on the soles, not on the feet inside the boots
	_anim = _model.find_child("AnimationPlayer", true, false)
	for n in ["Idle", "Walk", "Run", "Crouch", "CrouchWalk", "Down"]:
		if _anim and _anim.has_animation(n):
			_anim.get_animation(n).loop_mode = Animation.LOOP_LINEAR
	var skel := _model.find_child("Skeleton3D", true, false) as Skeleton3D
	if skel:
		_hold = SoldierHold.new()
		skel.add_child(_hold)
		_hold.setup(skel)
		_hold.body = self
	_label = Label3D.new()
	_label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	_label.no_depth_test = true
	_label.font_size = 48
	_label.pixel_size = 0.004
	_label.outline_size = 10
	_label.modulate = Color(0.55, 0.85, 1.0)
	_label.position.y = 2.15
	_label.text = player_name
	add_child(_label)
	_flash = OmniLight3D.new()
	_flash.light_color = Color(1, 0.75, 0.4)
	_flash.light_energy = 0.0
	_flash.omni_range = 5.0
	_flash.position = Vector3(0.2, 1.4, -0.6)
	add_child(_flash)
	_target_pos = global_position


## Called with each update from that player's computer.
func apply_state(pos: Vector3, yaw: float, speed: float, crouch: float, gun: String, is_alive: bool, is_downed: bool, pts: int) -> void:
	_target_pos = pos
	_target_yaw = yaw
	_speed = speed
	_crouch = crouch
	alive = is_alive
	downed = is_downed
	points = pts
	if gun != gun_id:
		_set_gun(gun)


func _set_gun(id: String) -> void:
	gun_id = id
	if _gun:
		_gun.queue_free()
		_gun = null
	if _hold:
		_hold.gun = null
	if id == "" or _hold == null:
		return
	_gun = Node3D.new()
	add_child(_gun)
	_gun.add_child((load(WeaponData.model_path(id)) as PackedScene).instantiate())
	_hold.gun_id = id
	_hold.gun = _gun


func shot_fx(sound: String) -> void:
	_flash_t = 0.06
	Sfx.play_at("shot_" + sound, global_position + Vector3.UP * 1.4, -4.0, randf_range(0.94, 1.06))


func _process(delta: float) -> void:
	global_position = global_position.lerp(_target_pos, clampf(delta * 14.0, 0, 1))
	rotation.y = lerp_angle(rotation.y, _target_yaw, clampf(delta * 14.0, 0, 1))
	_flash_t -= delta
	_flash.light_energy = 2.0 if _flash_t > 0.0 else 0.0
	_label.text = player_name + ("  (DOWN)" if downed else "")
	_label.modulate = Color(1, 0.4, 0.3) if downed else Color(0.55, 0.85, 1.0)
	_label.position.y = lerpf(_label.position.y, 1.35 if downed else lerpf(2.15, 1.75, _crouch), clampf(delta * 6.0, 0, 1))
	# downed: on their knees with the gun put away, otherwise idle / walk / run / crouch
	var a := "Idle"
	var spd := 1.0
	var sprint := false
	if downed:
		a = "Down"
	elif _crouch > 0.5:
		a = "Crouch"
		if _speed > 0.5:
			a = "CrouchWalk"
			spd = _speed / 2.5
	elif _speed > 5.8:
		a = "Run"
		spd = _speed / 7.0
		sprint = true
	elif _speed > 0.6:
		a = "Walk"
		spd = _speed / 4.6
	if _gun:
		_gun.visible = not downed
	if _hold:
		_hold.active = not downed
		_hold.low = move_toward(_hold.low, 1.0 if sprint else 0.0, delta * 4.0)
	_play(a, spd)
	visible = alive or downed


func _play(n: String, spd: float) -> void:
	if _anim == null or not _anim.has_animation(n):
		return
	_anim.speed_scale = clampf(spd, 0.3, 2.5)
	if _anim_now != n:
		_anim_now = n
		_anim.play(n, 0.2)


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
