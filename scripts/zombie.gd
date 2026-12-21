class_name Zombie
extends CharacterBody3D
## One zombie. Rises out of the ground, finds a path to the player on the
## navigation mesh, attacks up close. Headshots hit a sphere stuck to the head bone.

const TYPES := {
	"walker": {"model": "res://assets/zombies/Zombie_Basic.gltf", "hp": 1.0, "speed": 1.0, "height": 1.85},
	"brute": {"model": "res://assets/zombies/Zombie_Chubby.gltf", "hp": 1.6, "speed": 0.85, "height": 1.9},
	"runner": {"model": "res://assets/zombies/Zombie_Arm.gltf", "hp": 0.8, "speed": 1.15, "height": 1.8},
}
const ATTACK_RANGE := 1.35
const HIT_RANGE := 1.75
const DAMAGE := 40.0

var kind := "walker"
var max_hp := 150.0
var hp := 150.0
var speed := 1.1
var runs := false
var alive := true
var rising := 0.0              # 1 = still under ground, 0 = up
var target: Node3D = null
var game: Node = null

var _model: Node3D
var _anim: AnimationPlayer
var _agent: NavigationAgent3D
var _hitboxes: Array[Area3D] = []
var _repath := 0.0
var _attack_t := -1.0
var _attack_cd := 0.0
var _stagger := 0.0
var _groan := 0.0
var _progress_t := 0.0
var _progress_pos := Vector3.ZERO
var _anim_now := ""
var _ground_y := 0.0


func setup(p_kind: String, round_num: int, p_target: Node3D, p_game: Node) -> void:
	kind = p_kind
	target = p_target
	game = p_game
	var t: Dictionary = TYPES[kind]
	# Call of Duty style health: +100 a round up to round 9, then +10% a round
	var base := 150.0 + 100.0 * (mini(round_num, 9) - 1)
	if round_num > 9:
		base = 950.0 * pow(1.1, round_num - 9)
	max_hp = base * float(t["hp"])
	hp = max_hp
	# early rounds walk, later rounds sprint
	var run_chance := clampf((round_num - 2) * 0.16, 0.0, 0.85)
	runs = randf() < run_chance or (kind == "runner" and round_num >= 2)
	speed = (randf_range(3.3, 4.2) if runs else randf_range(0.9, 1.35)) * float(t["speed"])


func _ready() -> void:
	add_to_group("zombies")
	collision_layer = 4
	collision_mask = 1 | 2
	floor_snap_length = 0.4
	var shape := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.32
	cap.height = 1.75
	shape.shape = cap
	shape.position.y = 0.875
	add_child(shape)

	var t: Dictionary = TYPES[kind]
	_model = (load(t["model"]) as PackedScene).instantiate()
	add_child(_model)
	_model.rotation.y = PI          # the models face +Z, Godot's "forward" is -Z
	var aabb := _mesh_aabb(_model)
	var s: float = float(t["height"]) / maxf(aabb.size.y, 0.5) * randf_range(0.95, 1.06)
	_model.scale = Vector3.ONE * s
	_anim = _model.find_child("AnimationPlayer", true, false)
	for n in ["Walk", "Run", "Idle", "Crawl", "Run_Arms"]:
		if _anim and _anim.has_animation(n):
			_anim.get_animation(n).loop_mode = Animation.LOOP_LINEAR
	for m in _model.find_children("*", "GeometryInstance3D", true, false):
		(m as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON

	# hitboxes: body capsule + head sphere that follows the head bone
	var body := _make_hitbox("body")
	var bcap := CapsuleShape3D.new()
	bcap.radius = 0.34
	bcap.height = 1.45
	(body.get_child(0) as CollisionShape3D).shape = bcap
	body.position.y = 0.78
	add_child(body)
	var skel := _model.find_child("Skeleton3D", true, false) as Skeleton3D
	var headbox := _make_hitbox("head")
	var sph := SphereShape3D.new()
	(headbox.get_child(0) as CollisionShape3D).shape = sph
	# the head runs from the head bone up to the top of the model
	var top_y := aabb.end.y * s
	var b := skel.find_bone("Head") if skel else -1
	if b >= 0:
		var to_root := global_transform.affine_inverse() * skel.global_transform
		var bone_xf := to_root * skel.get_bone_global_rest(b)
		var bone_y := bone_xf.origin.y
		var r := maxf(0.17, (top_y - bone_y) * 0.55)
		var center := Vector3(bone_xf.origin.x, (bone_y + top_y) * 0.5, bone_xf.origin.z)
		var att := BoneAttachment3D.new()
		att.bone_name = "Head"
		skel.add_child(att)
		att.add_child(headbox)
		headbox.transform = bone_xf.affine_inverse() * Transform3D(Basis(), center)
		sph.radius = r / s
		# body hitbox reaches up to the neck
		bcap.height = maxf(1.0, bone_y + 0.05)
		body.position.y = bcap.height * 0.5
	else:
		sph.radius = 0.25
		headbox.position.y = top_y - 0.25
		add_child(headbox)

	_agent = NavigationAgent3D.new()
	_agent.path_desired_distance = 0.6
	_agent.target_desired_distance = 1.0
	_agent.radius = 0.4
	_agent.height = 1.8
	_agent.avoidance_enabled = true
	_agent.neighbor_distance = 3.0
	_agent.max_neighbors = 6
	_agent.max_speed = 6.0
	_agent.velocity_computed.connect(_on_velocity)
	add_child(_agent)

	_groan = randf_range(1.0, 6.0)
	_ground_y = global_position.y
	rising = 1.0
	collision_layer = 0
	_model.position.y = -1.9
	_play("Idle")
	Sfx.play_at("dirt_rise", global_position, -2.0, randf_range(0.85, 1.1))
	FX.dirt(get_parent(), global_position)


func _make_hitbox(part: String) -> Area3D:
	var a := Area3D.new()
	a.collision_layer = 8
	a.collision_mask = 0
	a.monitoring = false
	a.set_meta("zombie", self)
	a.set_meta("part", part)
	var cs := CollisionShape3D.new()
	a.add_child(cs)
	_hitboxes.append(a)
	return a


func hitbox_rids() -> Array[RID]:
	var out: Array[RID] = []
	for h in _hitboxes:
		out.append(h.get_rid())
	return out


func _mesh_aabb(root: Node3D) -> AABB:
	var box := AABB()
	var first := true
	for m in root.find_children("*", "MeshInstance3D", true, false):
		var b := (m as MeshInstance3D).get_aabb()
		box = b if first else box.merge(b)
		first = false
	return box


func _play(anim_name: String, blend := 0.2, spd := 1.0) -> void:
	if _anim == null or not _anim.has_animation(anim_name):
		return
	_anim.speed_scale = spd
	if _anim_now == anim_name:
		return
	_anim_now = anim_name
	_anim.play(anim_name, blend)


# ---------------------------------------------------------------- update
func _physics_process(delta: float) -> void:
	if not alive:
		velocity.x = 0
		velocity.z = 0
		velocity.y -= 14.0 * delta
		move_and_slide()
		return
	if rising > 0.0:
		rising = maxf(0.0, rising - delta / 1.3)
		_model.position.y = -1.9 * rising * rising
		if rising <= 0.0:
			collision_layer = 4
			_progress_pos = global_position
		return

	_attack_cd -= delta
	_stagger = maxf(0.0, _stagger - delta)
	_groan -= delta
	if _groan <= 0.0:
		_groan = randf_range(3.0, 8.0)
		Sfx.play_at("zombie_groan%d" % randi_range(1, 5), global_position + Vector3.UP * 1.6, -4.0, randf_range(0.85, 1.15))

	var to_target := Vector3.ZERO
	var dist := 999.0
	var target_alive: bool = target != null and is_instance_valid(target) and target.alive
	if target_alive:
		to_target = target.global_position - global_position
		to_target.y = 0
		dist = to_target.length()

	# attacking: stand still, swing, hit if we're still close
	if _attack_t >= 0.0:
		_attack_t += delta
		velocity.x = move_toward(velocity.x, 0, delta * 10)
		velocity.z = move_toward(velocity.z, 0, delta * 10)
		if target_alive:
			_face(to_target, delta * 6.0)
		if _attack_t >= 0.45 and _attack_t - delta < 0.45 and target_alive and dist < HIT_RANGE:
			target.take_damage(DAMAGE, global_position)
		if _attack_t >= 1.0:
			_attack_t = -1.0
			_attack_cd = 0.4
		_apply_gravity_and_move(delta)
		return

	if target_alive and dist < ATTACK_RANGE and _attack_cd <= 0.0:
		_attack_t = 0.0
		_anim_now = ""
		_play("Punch" if not runs else "Run_Attack", 0.12, 1.2)
		Sfx.play_at("zombie_attack", global_position + Vector3.UP * 1.5, -2.0, randf_range(0.9, 1.1))
		return

	# move: follow the nav path, or walk straight at the player when close and nothing's in the way
	var move_dir := Vector3.ZERO
	if target_alive:
		_repath -= delta
		if _repath <= 0.0:
			_repath = 0.25 if dist < 15.0 else 0.7
			_agent.target_position = target.global_position
		if dist < 3.0 and _clear_line():
			move_dir = to_target.normalized()
		elif not _agent.is_navigation_finished():
			var nxt := _agent.get_next_path_position()
			move_dir = nxt - global_position
			move_dir.y = 0
			move_dir = move_dir.normalized()
	var spd := speed * (0.25 if _stagger > 0.0 else 1.0)
	var want := move_dir * spd
	if _agent.avoidance_enabled:
		_agent.velocity = want
	else:
		_on_velocity(want)
	if move_dir.length() > 0.1:
		_face(move_dir, delta * 7.0)
	if _stagger <= 0.0:
		if runs:
			_play("Run", 0.25, spd / 3.4)
		else:
			_play("Walk", 0.25, spd / 1.05)

	# stuck for a long time far from the player? the game moves us to a better spawn
	_progress_t += delta
	if _progress_t > 6.0:
		if global_position.distance_to(_progress_pos) < 1.0 and dist > 6.0 and game:
			game.respawn_zombie(self)
		_progress_t = 0.0
		_progress_pos = global_position


func _on_velocity(v: Vector3) -> void:
	if not alive or rising > 0.0 or _attack_t >= 0.0:
		return
	velocity.x = v.x
	velocity.z = v.z
	_apply_gravity_and_move(get_physics_process_delta_time())


func _apply_gravity_and_move(delta: float) -> void:
	if is_on_floor():
		velocity.y = -0.5
	else:
		velocity.y -= 14.0 * delta
	move_and_slide()


func _face(dir: Vector3, t: float) -> void:
	var want := atan2(-dir.x, -dir.z)
	rotation.y = lerp_angle(rotation.y, want, clampf(t, 0, 1))


func _clear_line() -> bool:
	var from := global_position + Vector3.UP * 0.5
	var to := target.global_position + Vector3.UP * 0.5
	var q := PhysicsRayQueryParameters3D.create(from, to, 1)
	return get_world_3d().direct_space_state.intersect_ray(q).is_empty()


# ---------------------------------------------------------------- damage
## Returns true if this hit killed the zombie.
func take_hit(dmg: float, headshot: bool, pos: Vector3, dir: Vector3, _from: Node, melee := false) -> bool:
	if not alive:
		return false
	hp -= dmg
	FX.blood(get_parent(), pos, dir, headshot or melee)
	if hp <= 0.0:
		_die(dir)
		return true
	Sfx.play_at("zombie_hit", pos, -6.0, randf_range(0.9, 1.15))
	if rising <= 0.0 and _attack_t < 0.0 and randf() < (0.6 if melee else 0.25):
		_stagger = 0.3
		_anim_now = ""
		_play("HitReact", 0.08, 1.4)
	return false


func _die(dir: Vector3) -> void:
	alive = false
	remove_from_group("zombies")
	collision_layer = 0
	collision_mask = 1
	for h in _hitboxes:
		h.collision_layer = 0
	_anim_now = ""
	_play("Death", 0.1, 1.0)
	Sfx.play_at("zombie_death", global_position + Vector3.UP * 1.4, -1.0, randf_range(0.85, 1.1))
	velocity = dir * 1.5
	if game:
		game.on_zombie_died(self)
	var tw := create_tween()
	tw.tween_interval(5.0)
	tw.tween_property(_model, "position:y", -1.4, 1.6)
	tw.tween_callback(queue_free)
