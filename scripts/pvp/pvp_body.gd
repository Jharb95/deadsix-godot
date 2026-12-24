class_name PvpBody
extends Node3D
## Makes a RemotePlayer (another player, or a bot) part of a PvP match: the team's name color,
## places to hit, footsteps you can hear, and falling over when they die. Goes on as a child.

const STRIDE := 2.3             # metres between footsteps
const CORPSE_LIES := 7.0        # seconds before the body sinks into the ground

static var _measured := []      # the hitboxes, measured once on the normal soldier and the same for every look, to keep it fair

var who: RemotePlayer
var team := 0
var foe := false                # on the other team from you
var lies := CORPSE_LIES
var alive: bool:
	get: return who.alive

var _areas: Array[Area3D] = []
var _walked := 0.0
var _last := Vector3.INF


func _init(p_who: RemotePlayer, p_team: int, p_foe: bool) -> void:
	who = p_who
	team = p_team
	foe = p_foe


func _ready() -> void:
	who.game.dress(who._model, team)
	who.name_color = who.game.team_color(team)
	who._label.visible = not foe         # or you'd see them through walls
	if not foe:
		return                           # bullets pass through your own team
	add_to_group("foes")
	var skel := who._hold.get_skeleton()
	for d in _shapes():
		var at := BoneAttachment3D.new()
		at.bone_name = d.bone
		skel.add_child(at)
		var a := Area3D.new()
		a.collision_layer = 8
		a.collision_mask = 0
		a.monitoring = false
		a.set_meta("zombie", self)       # what the player's guns look for
		a.set_meta("part", d.part)
		var c := CollisionShape3D.new()
		c.shape = d.shape
		a.add_child(c)
		at.add_child(a)
		_areas.append(a)


func _shapes() -> Array:
	if _measured.is_empty():
		var plain := SoldierLooks.body("")
		_measured = Zombie.measure(plain, plain.find_child("Skeleton3D", true, false) as Skeleton3D)
		plain.free()
	return _measured


func hitbox_rids() -> Array[RID]:
	var out: Array[RID] = []
	for a in _areas:
		out.append(a.get_rid())
	return out


## You hit them. The host decides what that does, so this never says "killed" by itself.
func take_hit(dmg: float, head: bool, pos: Vector3, dir: Vector3, _from: Node, melee := false) -> bool:
	FX.blood(who.game, pos, dir, head or melee)
	who.game.i_hit(who.peer_id, dmg, head, melee, dir)
	return false


func _process(_delta: float) -> void:
	var at := who.global_position
	if _last != Vector3.INF and at.distance_to(_last) < 2.0 and who._doing & RemotePlayer.IN_AIR == 0:
		_walked += Vector2(at.x - _last.x, at.z - _last.z).length()
		if _walked > STRIDE:
			_walked = 0.0
			if who._crouch < 0.5:
				Sfx.play_at("step%d" % randi_range(1, 4), at, -9.0, randf_range(0.9, 1.1))
	_last = at


# ---------------------------------------------------------------- dying
## They're dead: the soldier drops where it stands and lets go of the gun. The next life is a new soldier.
func fall(dir: Vector3, head: bool) -> void:
	set_process(false)
	remove_from_group("foes")
	for a in _areas:
		a.collision_layer = 0
	who.alive = false
	who.falling = true
	who.remove_from_group("teammates")
	who._label.visible = false
	_drop_gun()
	# the pose the soldier is really in only exists while its skeleton updates, so it's copied then
	who._hold.get_skeleton().skeleton_updated.connect(_copy_pose.bind(dir, head), CONNECT_ONE_SHOT)
	var tw := who.create_tween()
	tw.tween_interval(lies)
	tw.tween_property(who._model, "position:y", -1.2, 1.6)
	tw.tween_callback(who.queue_free)


func _copy_pose(dir: Vector3, head: bool) -> void:
	var skel := who._hold.get_skeleton()
	var pose: Array[Transform3D] = []
	for b in skel.get_bone_count():
		pose.append(skel.get_bone_pose(b))
	_go_limp.call_deferred(pose, dir, head)


func _go_limp(pose: Array[Transform3D], dir: Vector3, head: bool) -> void:
	if not who.is_inside_tree():
		return                           # the match ended in the same moment
	var skel := who._hold.get_skeleton()
	who.set_process(false)
	who.set_physics_process(false)
	who._flash.visible = false
	who._spark.visible = false
	who._anim.active = false
	who._hold.active = false
	for b in pose.size():
		skel.set_bone_pose(b, pose[b])
	var doll := SkeletonModifier3D.new()
	doll.set_script(load("res://scripts/zombie_ragdoll.gd"))
	skel.add_child(doll)
	var side := who.global_basis.x * dir.dot(who.global_basis.x)
	doll.start(_shapes(), -who.global_basis.z, who._travel(0.016), side * 0.6, head)


func _drop_gun() -> void:
	var gun := who._gun
	if gun == null:
		return
	who._gun = null
	who._hold.gun = null
	who._hold.set_model(null)
	var rb := RigidBody3D.new()
	rb.collision_layer = 0
	rb.collision_mask = 1
	rb.mass = 3.0
	var shape := BoxShape3D.new()
	shape.size = Vector3(0.06, 0.16, 0.6)
	var c := CollisionShape3D.new()
	c.shape = shape
	rb.add_child(c)
	who.game.add_child(rb)
	rb.global_transform = gun.global_transform.orthonormalized()
	gun.reparent(rb)
	rb.linear_velocity = Vector3(randf_range(-0.6, 0.6), 0.8, randf_range(-0.6, 0.6))
	rb.angular_velocity = Vector3(randf_range(-2, 2), randf_range(-2, 2), randf_range(-2, 2))
	var tw := rb.create_tween()
	tw.tween_interval(CORPSE_LIES)
	tw.tween_callback(rb.queue_free)
