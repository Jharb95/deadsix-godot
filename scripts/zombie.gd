class_name Zombie
extends CharacterBody3D
## One zombie. Rises out of the ground, finds a path to the player on the
## navigation mesh, attacks up close. Headshots hit a sphere stuck to the head bone.

const TYPES := {
	"walker": {"model": "res://assets/zombies/Zombie_walker.glb", "hp": 1.0, "speed": 1.0, "height": 1.78},
	"brute": {"model": "res://assets/zombies/Zombie_brute.glb", "hp": 1.6, "speed": 0.85, "height": 1.95},
	"runner": {"model": "res://assets/zombies/Zombie_runner.glb", "hp": 0.8, "speed": 1.15, "height": 1.7},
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

# online
var zid := 0
var puppet := false            # a copy on a non-host computer: the host moves it
var last_hitter := 1           # who hit it last (gets the kill points)
var last_head := false
var last_melee := false
var _net_pos := Vector3.ZERO
var _net_yaw := 0.0
var _net_anim := 0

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
var _vault := 0.0              # > 0 while climbing through a window
var _vault_from := Vector3.ZERO
var _vault_to := Vector3.ZERO
var _twitch: SkeletonModifier3D      # head twitches while it closes in on you
var _walk := "Walk"                   # each zombie gets one of several walks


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
	for n in ["Walk", "Walk2", "Walk3", "Walk4", "Run", "Idle", "Crawl"]:
		if _anim and _anim.has_animation(n):
			_anim.get_animation(n).loop_mode = Animation.LOOP_LINEAR
	var walks := ["Walk", "Walk2", "Walk3", "Walk4"].filter(func(w): return _anim != null and _anim.has_animation(w))
	if not walks.is_empty():
		_walk = walks.pick_random()
	for m in _model.find_children("*", "GeometryInstance3D", true, false):
		(m as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON

	# hitboxes: one shape per body part, stuck to the bones so they follow every animation
	var skel := _model.find_child("Skeleton3D", true, false) as Skeleton3D
	if skel:
		_build_hitboxes(skel)
		_add_shirt_physics(skel)
		_twitch = SkeletonModifier3D.new()
		_twitch.set_script(load("res://scripts/head_twitch.gd"))
		skel.add_child(_twitch)
	if _hitboxes.is_empty():
		var top := aabb.end.y * s
		_fallback_hitboxes(top if top > 1.0 else float(t["height"]))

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
	_agent.link_reached.connect(_on_link)
	add_child(_agent)

	_groan = randf_range(1.0, 6.0)
	_ground_y = global_position.y
	rising = 1.0
	collision_layer = 0
	_model.position.y = -1.9
	_play("Idle")
	_rise_fx.call_deferred()     # after the game has moved us to the spawn point


func _rise_fx() -> void:
	if not is_inside_tree():
		return
	Sfx.play_at("dirt_rise", global_position, -2.0, randf_range(0.85, 1.1))
	FX.dirt(get_parent(), global_position)


# Which body part (and which bone it hangs on) each bone's vertices count toward.
static func _part_of(b: String) -> String:
	var side := b.substr(b.length() - 2) if b.ends_with(".L") or b.ends_with(".R") else ""
	if b in ["head", "jaw", "neck02", "neck03"]:
		return "head"
	if b in ["neck01", "spine01", "spine02"] or b.begins_with("breast") or b.begins_with("clavicle"):
		return "spine01"
	if b in ["spine03", "spine04"]:
		return "spine04"
	if b in ["spine05", "root"] or b.begins_with("pelvis"):
		return "root"
	if b.begins_with("shoulder01") or b.begins_with("upperarm"):
		return "upperarm02" + side
	if b.begins_with("lowerarm") or b.begins_with("wrist") or b.begins_with("finger") or b.begins_with("metacarpal"):
		return "lowerarm01" + side
	if b.begins_with("upperleg"):
		return "upperleg02" + side
	if b.begins_with("lowerleg") or b.begins_with("foot") or b.begins_with("toe"):
		return "lowerleg01" + side
	return ""     # shirt flaps and anything else: no hitbox


static var _shape_cache := {}   # model path -> [{bone, xform, radius, height, part}]


## Measures the model once (per zombie type) and fits a capsule around each body part.
func _build_hitboxes(skel: Skeleton3D) -> void:
	var path: String = TYPES[kind]["model"]
	if not _shape_cache.has(path):
		_shape_cache[path] = _measure(skel)
	for d in _shape_cache[path]:
		var b := skel.find_bone(d.bone)
		if b < 0:
			continue
		var att := BoneAttachment3D.new()
		att.bone_name = d.bone
		skel.add_child(att)
		var area := _make_hitbox(d.part)
		var cap := CapsuleShape3D.new()
		cap.radius = d.radius
		cap.height = maxf(d.height, d.radius * 2.0 + 0.01)
		(area.get_child(0) as CollisionShape3D).shape = cap
		area.transform = d.xform
		att.add_child(area)


func _measure(skel: Skeleton3D) -> Array:
	var groups := {}   # part bone -> PackedVector3Array (skeleton space, bind pose)
	for m in _model.find_children("*", "MeshInstance3D", true, false):
		var mi := m as MeshInstance3D
		if mi.mesh == null or mi.skin == null:
			continue
		var skin := mi.skin
		for si in mi.mesh.get_surface_count():
			var arr := mi.mesh.surface_get_arrays(si)
			if arr.is_empty():
				continue
			var verts: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
			var bones: PackedInt32Array = arr[Mesh.ARRAY_BONES]
			var weights: PackedFloat32Array = arr[Mesh.ARRAY_WEIGHTS]
			if bones.is_empty():
				continue
			var per := bones.size() / verts.size()
			for vi in verts.size():
				var best := 0
				for k in per:
					if weights[vi * per + k] > weights[vi * per + best]:
						best = k
				var bind := bones[vi * per + best]
				var bname: String = skin.get_bind_name(bind)
				if bname == "":
					bname = skel.get_bone_name(skin.get_bind_bone(bind))
				var part: String = _part_of(bname)
				if part == "":
					continue
				var bi := skel.find_bone(bname)
				var p: Vector3 = skel.get_bone_global_rest(bi) * (skin.get_bind_pose(bind) * verts[vi])
				if not groups.has(part):
					groups[part] = PackedVector3Array()
				groups[part].append(p)
	var out := []
	for part in groups:
		var pts: PackedVector3Array = groups[part]
		if pts.size() < 12:
			continue
		var bi := skel.find_bone(part)
		var rest := skel.get_bone_global_rest(bi)
		# capsule axis: from this bone towards its child (or, for the head, straight up)
		var axis := Vector3.UP                      # head and body: straight up
		if part not in ["head", "spine01", "spine04", "root"]:
			axis = rest.basis.y.normalized()         # limbs: along the bone
		var c := Vector3.ZERO
		for q in pts:
			c += q
		c /= pts.size()
		var ts := PackedFloat32Array()
		var rs := PackedFloat32Array()
		for q in pts:
			var t := (q - c).dot(axis)
			ts.append(t)
			rs.append(((q - c) - axis * t).length())
		ts.sort()
		rs.sort()
		var r: float = rs[int(rs.size() * (0.9 if part == "head" else 0.8))]
		var t0: float = ts[int(ts.size() * 0.03)]
		var t1: float = ts[int(ts.size() * 0.97)]
		var a := c + axis * (t0 + r * 0.6)
		var b := c + axis * (t1 - r * 0.6)
		if (b - a).dot(axis) < 0.0:
			a = c
			b = c
		var mid := (a + b) * 0.5
		var length := (b - a).length() + r * 2.0
		var basis := _basis_with_y(axis)
		var world := Transform3D(basis, mid)                 # skeleton space
		var local := rest.affine_inverse() * world            # in the bone's own space
		var hb_part := "head" if part == "head" else ("body" if part in ["spine01", "spine04", "root"] else "limb")
		out.append({"bone": part, "xform": local, "radius": r * 1.05, "height": length * 1.02, "part": hb_part})
	return out


## The bottom of the shirt hangs on little bone chains ("flaps"); spring physics swings them.
func _add_shirt_physics(skel: Skeleton3D) -> void:
	if skel.find_bone("flap0_1") < 0:
		return
	var sim := SpringBoneSimulator3D.new()
	var chains := []
	for k in 16:
		if skel.find_bone("flap%d_1" % k) >= 0:
			chains.append(k)
	sim.setting_count = chains.size()
	for i in chains.size():
		var k: int = chains[i]
		sim.set_root_bone_name(i, "flap%d_1" % k)
		sim.set_end_bone_name(i, "flap%d_2" % k)
		sim.set_extend_end_bone(i, true)
		sim.set_end_bone_length(i, 0.06)
		sim.set_stiffness(i, 1.2)
		sim.set_drag(i, 0.6)
		sim.set_gravity(i, 0.45)
		sim.set_radius(i, 0.03)
	skel.add_child(sim)


func _first_child(skel: Skeleton3D, bi: int) -> int:
	var kids := skel.get_bone_children(bi)
	for k in kids:
		var n := skel.get_bone_name(k)
		if not n.begins_with("Pinky") and not n.begins_with("Thumb") and not n.begins_with("Index") and not n.begins_with("Pole") and not n.begins_with("Tongue") and not n.begins_with("Eyelid"):
			return k
	return kids[0] if kids.size() > 0 else -1


func _basis_with_y(y: Vector3) -> Basis:
	var x := y.cross(Vector3.FORWARD if absf(y.dot(Vector3.FORWARD)) < 0.95 else Vector3.RIGHT).normalized()
	var z := x.cross(y).normalized()
	return Basis(x, y, z)


## Simple shapes if a model has no skeleton.
func _fallback_hitboxes(top_y: float) -> void:
	var body := _make_hitbox("body")
	var bcap := CapsuleShape3D.new()
	bcap.radius = 0.36
	bcap.height = top_y - 0.35
	(body.get_child(0) as CollisionShape3D).shape = bcap
	body.position.y = bcap.height * 0.5
	add_child(body)
	var head := _make_hitbox("head")
	var sph := SphereShape3D.new()
	sph.radius = 0.25
	(head.get_child(0) as CollisionShape3D).shape = sph
	head.position.y = top_y - 0.25
	add_child(head)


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


## What this zombie says right now: sprinters scream, close ones growl, the rest moan or wheeze.
func _voice() -> void:
	var near := 999.0                 # how close the listener (this computer's camera) is
	var cam := get_viewport().get_camera_3d()
	if cam:
		near = global_position.distance_to(cam.global_position)
	var at := global_position + Vector3.UP * 1.6
	var pitch := randf_range(0.9, 1.1) * (0.9 if kind == "brute" else (1.08 if kind == "runner" else 1.0))
	if runs and randf() < 0.55:
		Sfx.play_at("zombie_scream%d" % randi_range(1, 4), at, -3.0, pitch)
	elif near < 7.0:
		Sfx.play_at("zombie_growl%d" % randi_range(1, 5), at, -3.0, pitch)
	elif _anim_now == "Idle" and randf() < 0.5:
		Sfx.play_at("zombie_breath%d" % randi_range(1, 3), at, -6.0, pitch)
	else:
		Sfx.play_at("zombie_groan%d" % randi_range(1, 8), at, -4.0, pitch)


# ---------------------------------------------------------------- update
func _process(_delta: float) -> void:
	if _twitch:
		_twitch.set("twitching", alive and rising <= 0.0 and _vault <= 0.0 and (_anim_now.begins_with("Walk") or _anim_now == "Run"))


func _physics_process(delta: float) -> void:
	if puppet and alive and rising <= 0.0:
		_puppet_step(delta)
		return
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

	if _vault > 0.0:
		_do_vault(delta)
		return
	_attack_cd -= delta
	_stagger = maxf(0.0, _stagger - delta)
	_groan -= delta
	if _groan <= 0.0:
		_groan = randf_range(3.0, 8.0)
		_voice()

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
		Sfx.play_at("zombie_attack%d" % randi_range(1, 3), global_position + Vector3.UP * 1.5, -2.0, randf_range(0.9, 1.1))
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
			_play(_walk, 0.25, spd / 1.05)

	# stuck for a long time far from the player? the game moves us to a better spawn
	_progress_t += delta
	if _progress_t > 6.0:
		if global_position.distance_to(_progress_pos) < 1.0 and dist > 6.0 and game:
			game.respawn_zombie(self)
		_progress_t = 0.0
		_progress_pos = global_position


## The path goes through a window (a navigation link): climb over the sill.
func _on_link(details: Dictionary) -> void:
	if not alive or _vault > 0.0:
		return
	_vault_from = global_position
	_vault_to = details.get("link_exit_position", global_position)
	_vault_to.y = global_position.y
	_vault = 1.0
	collision_mask = 0
	_anim_now = ""
	_play("Crawl" if _anim and _anim.has_animation("Crawl") else "Walk", 0.15, 1.3)
	Sfx.play_at("zombie_growl%d" % randi_range(1, 5), global_position + Vector3.UP * 1.4, -3.0, randf_range(0.9, 1.1))


func _do_vault(delta: float) -> void:
	_vault = maxf(0.0, _vault - delta / 1.15)
	var k := 1.0 - _vault
	var p := _vault_from.lerp(_vault_to, k)
	p.y += sin(k * PI) * 1.15            # up over the sill and down the other side
	global_position = p
	var dir := _vault_to - _vault_from
	dir.y = 0
	if dir.length() > 0.1:
		_face(dir, 0.3)
	velocity = Vector3.ZERO
	if _vault <= 0.0:
		collision_mask = 1 | 2
		_anim_now = ""
		_repath = 0.0


func _on_velocity(v: Vector3) -> void:
	if not alive or rising > 0.0 or _attack_t >= 0.0 or _vault > 0.0:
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


# ---------------------------------------------------------------- online
const ANIMS := ["Idle", "Walk", "Run", "Punch", "HitReact", "Crawl", "Run_Attack"]


## Host: which animation to show on everyone else's copy.
func net_anim() -> int:
	if _vault > 0.0:
		return 5
	if _attack_t >= 0.0:
		return 6 if runs else 3
	if _stagger > 0.0:
		return 4
	if Vector2(velocity.x, velocity.z).length() < 0.2:
		return 0
	return 2 if runs else 1


## Copy: the latest position the host sent.
func net_target(pos: Vector3, yaw: float, anim: int) -> void:
	_net_pos = pos
	_net_yaw = yaw
	_net_anim = anim


func _puppet_step(delta: float) -> void:
	if _net_pos == Vector3.ZERO:
		return
	global_position = global_position.lerp(_net_pos, clampf(delta * 12.0, 0, 1))
	rotation.y = lerp_angle(rotation.y, _net_yaw, clampf(delta * 12.0, 0, 1))
	var a: String = ANIMS[clampi(_net_anim, 0, ANIMS.size() - 1)]
	var spd := 1.0
	if a == "Walk":
		spd = speed / 1.05
	elif a == "Run":
		spd = speed / 3.4
	elif a == "Punch" or a == "Run_Attack":
		spd = 1.2
	if _anim and not _anim.has_animation(a):
		a = "Walk"
	if a == "Walk":
		a = _walk
	_play(a, 0.2, spd)
	_groan -= delta
	if _groan <= 0.0:
		_groan = randf_range(3.0, 8.0)
		_voice()


## Copy: the host says this zombie died.
func net_die() -> void:
	if alive:
		_die(Vector3.ZERO)


# ---------------------------------------------------------------- damage
## Returns true if this hit killed the zombie.
func take_hit(dmg: float, headshot: bool, pos: Vector3, dir: Vector3, _from: Node, melee := false) -> bool:
	if not alive:
		return false
	if puppet:
		# not ours to kill: show the hit, tell the host
		FX.blood(get_parent(), pos, dir, headshot or melee)
		Sfx.play_at("zombie_hit%d" % randi_range(1, 3), pos, -6.0, randf_range(0.9, 1.15))
		if game:
			game.client_hit(zid, dmg, headshot, melee, pos, dir)
		return false
	if _from is Player:
		last_hitter = (_from as Player).net_id
	last_head = headshot
	last_melee = melee
	hp -= dmg
	FX.blood(get_parent(), pos, dir, headshot or melee)
	if hp <= 0.0:
		_die(dir)
		return true
	Sfx.play_at("zombie_hit%d" % randi_range(1, 3), pos, -6.0, randf_range(0.9, 1.15))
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
	Sfx.play_at("zombie_death%d" % randi_range(1, 3), global_position + Vector3.UP * 1.4, -1.0, randf_range(0.85, 1.1))
	velocity = dir * 1.5
	if game:
		game.on_zombie_died(self)
	var tw := create_tween()
	tw.tween_interval(5.0)
	tw.tween_property(_model, "position:y", -1.4, 1.6)
	tw.tween_callback(queue_free)
