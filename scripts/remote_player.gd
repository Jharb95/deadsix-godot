class_name RemotePlayer
extends Node3D
## Another player in an online game, as you see them: the soldier model, the gun
## they're holding, their name above their head. Moves smoothly between the
## updates their computer sends (about 20 a second).

var peer_id := 0
var player_name := "Player"
var alive := true            # false = downed (lying on the floor) or dead
var downed := false
var points := 500
var gun_id := ""
var game: Node

var _model: Node3D
var _anim: AnimationPlayer
var _hand: BoneAttachment3D
var _pose: SkeletonModifier3D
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
	_model = (load("res://assets/characters/Soldier.gltf") as PackedScene).instantiate()
	add_child(_model)
	_model.rotation.y = 0.0      # this model already faces -Z (forward)
	_anim = _model.find_child("AnimationPlayer", true, false)
	for n in ["Idle", "Walk", "Run"]:
		if _anim and _anim.has_animation(n):
			_anim.get_animation(n).loop_mode = Animation.LOOP_LINEAR
	var skel := _model.find_child("Skeleton3D", true, false) as Skeleton3D
	if skel:
		_hand = BoneAttachment3D.new()
		for i in skel.get_bone_count():
			if skel.get_bone_name(i).ends_with("RightHand"):    # "mixamorig_RightHand" once imported
				_hand.bone_name = skel.get_bone_name(i)
				break
		_pose = SkeletonModifier3D.new()
		_pose.set_script(load("res://scripts/aim_pose.gd"))
		_pose.set("body", self)
		skel.add_child(_pose)
		skel.add_child(_hand)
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
	if id == "" or _hand == null:
		return
	if _pose:
		_pose.set("pistol", WeaponData.get_stats(id)["cls"] == "Pistol")
	var scene := load(WeaponData.model_path(id)) as PackedScene
	_gun = Node3D.new()
	add_child(_gun)
	var m: Node3D = scene.instantiate()
	_gun.add_child(m)
	# put the gun's grip (trigger bone) at the hand
	var sk := m.find_child("Skeleton3D", true, false) as Skeleton3D
	var grip := Vector3.ZERO
	if sk and sk.find_bone("Trigger") >= 0:
		grip = _rel_xform(m, sk) * sk.get_bone_global_rest(sk.find_bone("Trigger")).origin
	m.position = -grip + Vector3(0, -0.03, 0.02)


## Transform of node n relative to root (works before they're in the scene tree).
static func _rel_xform(root: Node3D, n: Node3D) -> Transform3D:
	var t := Transform3D.IDENTITY
	var cur: Node = n
	while cur and cur != root:
		if cur is Node3D:
			t = (cur as Node3D).transform * t
		cur = cur.get_parent()
	return t


func shot_fx(sound: String) -> void:
	_flash_t = 0.06
	Sfx.play_at("shot_" + sound, global_position + Vector3.UP * 1.4, -4.0, randf_range(0.94, 1.06))


func _process(delta: float) -> void:
	global_position = global_position.lerp(_target_pos, clampf(delta * 14.0, 0, 1))
	rotation.y = lerp_angle(rotation.y, _target_yaw, clampf(delta * 14.0, 0, 1))
	_flash_t -= delta
	_flash.light_energy = 2.0 if _flash_t > 0.0 else 0.0
	_label.text = player_name + ("  (DOWN)" if downed else "")
	# the gun follows the right hand (any animation) but always points where they look
	if _gun and _hand:
		_gun.global_position = _hand.global_position
		_gun.global_basis = global_basis if not downed else _model.global_basis.orthonormalized().rotated(_model.global_basis.y.normalized(), PI)
	_label.modulate = Color(1, 0.4, 0.3) if downed else Color(0.55, 0.85, 1.0)
	# lying down when downed, otherwise idle / walk / run
	var lie := 1.0 if downed else 0.0
	_model.rotation.x = lerpf(_model.rotation.x, -lie * PI / 2.0, clampf(delta * 6.0, 0, 1))
	_model.position.y = lerpf(_model.position.y, lie * 0.25, clampf(delta * 6.0, 0, 1))
	_model.scale.y = lerpf(1.0, 0.8, _crouch) if not downed else 1.0
	var a := "Idle"
	var spd := 1.0
	if not downed:
		if _speed > 5.2:
			a = "Run"
			spd = _speed / 6.0
		elif _speed > 0.6:
			a = "Walk"
			spd = _speed / 1.8
	_play(a, spd)
	visible = alive or downed
	if _pose:
		_pose.active = not downed and _gun != null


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
