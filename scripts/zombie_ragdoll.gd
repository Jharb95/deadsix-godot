extends SkeletonModifier3D
## Lets a zombie's body (or a soldier's in PvP) drop like a rag doll when it dies: the physics engine moves a handful of
## solid body parts, tied together at the joints, and the skeleton follows them.
## It's knocked over backwards first, so it lands on its back however it was moving.
## After a few seconds the pose is frozen, so the body can sink into the ground.

## Body parts: bone it sits on -> [part it hangs from, bone at the joint, mass in kg].
## The solid shapes are the hitboxes zombie.gd has already measured on the same bones.
const PARTS := {
	"root": ["", "root", 14.0],
	"spine04": ["root", "spine04", 9.0],
	"spine01": ["spine04", "spine02", 17.0],
	"head": ["spine01", "neck02", 5.0],
	"upperarm02.L": ["spine01", "upperarm01.L", 2.6],
	"upperarm02.R": ["spine01", "upperarm01.R", 2.6],
	"lowerarm01.L": ["upperarm02.L", "lowerarm01.L", 2.2],
	"lowerarm01.R": ["upperarm02.R", "lowerarm01.R", 2.2],
	"upperleg02.L": ["root", "upperleg01.L", 8.0],
	"upperleg02.R": ["root", "upperleg01.R", 8.0],
	"lowerleg01.L": ["upperleg02.L", "lowerleg01.L", 4.0],
	"lowerleg01.R": ["upperleg02.R", "lowerleg01.R", 4.0],
	"foot.L": ["lowerleg01.L", "foot.L", 1.4],
	"foot.R": ["lowerleg01.R", "foot.R", 1.4],
}
## Joints that bend every way: how far (degrees) from the middle, how far they twist,
## and where the middle is: degrees forward and outward from the resting pose.
const CONES := {
	"spine04": [16.0, 12.0, 0.0, 0.0],
	"spine01": [20.0, 16.0, 0.0, 0.0],
	"head": [38.0, 35.0, 0.0, 0.0],
	"upperarm02": [75.0, 45.0, 25.0, 10.0],
	"upperleg02": [48.0, 22.0, 32.0, 6.0],
	"foot": [28.0, 12.0, 0.0, 0.0],
}
## Joints that only fold one way: from, to (degrees from the resting pose; + = folding).
const HINGES := {"lowerleg01": [-4.0, 130.0], "lowerarm01": [-38.0, 85.0]}

const TIP := 2.5              # how fast it goes over backwards at first (radians a second)
const PUSH := 9.0             # keeps pushing the chest back, until it is falling by itself
const PUSH_TIME := 0.5
const STIFF := 7.0            # the muscles let go little by little: from this...
const LOOSE := 0.9            # ...to this (how much the joints resist turning)
const LET_GO := 0.6           # seconds
const MAX_TIME := 4.6         # frozen after this, or sooner if it lies still

var _bodies := {}             # bone name -> RigidBody3D
var _joints: Array[RID] = []
var _follow := []             # [bone, body, bone's place on that body], parents first
var _frozen := []             # [bone, pose], once it's over
var _t := 0.0
var _back := Vector3.BACK


## shapes: what Zombie.measure gives. facing: where the zombie looks. moving: its speed.
## sideways: a shove to the side, from the shot. head_shot: the head snaps back first.
func start(shapes: Array, facing: Vector3, moving: Vector3, sideways: Vector3, head_shot: bool) -> void:
	var sk := get_skeleton()
	var place := sk.global_transform
	var size := place.basis.get_scale().x
	_back = -facing
	var feet := place.origin
	var tip := Vector3.UP.cross(_back) * TIP * randf_range(0.9, 1.2) + Vector3.UP * randf_range(-0.7, 0.7)
	for d in shapes:
		if not PARTS.has(d.bone):
			continue
		var b := sk.find_bone(d.bone)
		var body := RigidBody3D.new()
		body.top_level = true
		body.collision_layer = 0          # nothing bumps into it...
		body.collision_mask = 1           # ...and it only bumps into the world
		body.mass = PARTS[d.bone][2]
		body.linear_damp = 0.05
		body.angular_damp = STIFF
		body.physics_material_override = PhysicsMaterial.new()
		body.physics_material_override.friction = 0.9
		body.continuous_cd = true
		var solid := CollisionShape3D.new()
		solid.shape = _solid(d.shape, size)
		body.add_child(solid)
		add_child(body)
		var at := place * sk.get_bone_global_pose(b)
		body.global_transform = Transform3D(at.basis.orthonormalized(), at.origin)
		var arm := at.origin - feet
		# the feet keep running while the chest is stopped short, so they go out from under it
		var low := clampf(1.0 - arm.y / (1.1 * size), 0.0, 1.0)
		body.linear_velocity = tip.cross(arm) + moving * low * 0.7 + sideways * clampf(arm.y, 0.0, 1.5)
		body.angular_velocity = tip
		if head_shot and d.bone == "head":
			body.linear_velocity += _back * 2.5
			body.angular_velocity *= 3.0
		_bodies[d.bone] = body
	for bone in PARTS:
		if _bodies.has(bone) and _bodies.has(PARTS[bone][0]):
			_tie(sk, bone, size)
	for b in sk.get_bone_count():
		var part := _part_for(sk.get_bone_name(b))
		if _bodies.has(part):
			var body: RigidBody3D = _bodies[part]
			_follow.append([b, body, body.global_transform.affine_inverse() * place * sk.get_bone_global_pose(b)])


static var _corners := {}     # hitbox shape -> its few furthest points; worked out once per kind of zombie


## A lighter copy of a hitbox: the furthest points in a few directions, at this zombie's size.
static func _solid(shape: ConvexPolygonShape3D, size: float) -> ConvexPolygonShape3D:
	if not _corners.has(shape):
		var points := shape.points
		var keep := {}
		for x in [-1, 0, 1]:
			for y in [-1, 0, 1]:
				for z in [-1, 0, 1]:
					var dir := Vector3(x, y, z)
					if dir == Vector3.ZERO:
						continue
					var far := points[0]
					for p in points:
						if p.dot(dir) > far.dot(dir):
							far = p
					keep[far] = true
		_corners[shape] = PackedVector3Array(keep.keys())
	var out := ConvexPolygonShape3D.new()
	out.points = Transform3D(Basis.from_scale(Vector3.ONE * size), Vector3.ZERO) * (_corners[shape] as PackedVector3Array)
	return out


## Which body part moves this bone. "" = it just goes along with its parent.
static func _part_for(b: String) -> String:
	var side := b.right(2) if b.ends_with(".L") or b.ends_with(".R") else ""
	match b.trim_suffix(side):
		"root", "spine05", "pelvis":
			return "root"
		"spine04", "spine03":
			return "spine04"
		"spine02", "spine01", "neck01":
			return "spine01"
		"neck02", "neck03", "head":
			return "head"
		"upperarm01", "upperarm02":
			return "upperarm02" + side
		"lowerarm01", "lowerarm02":
			return "lowerarm01" + side
		"upperleg01", "upperleg02":
			return "upperleg02" + side
		"lowerleg01", "lowerleg02":
			return "lowerleg01" + side
		"foot":
			return "foot" + side
	return ""


## Joins a body part to the one it hangs from. How far a joint bends is measured from the
## model's resting pose, so it doesn't matter what the zombie was doing when it died.
func _tie(sk: Skeleton3D, bone: String, size: float) -> void:
	var parent: String = PARTS[bone][0]
	var pivot := sk.get_bone_global_rest(sk.find_bone(PARTS[bone][1])).origin
	var rest_a := sk.get_bone_global_rest(sk.find_bone(parent))
	var rest_b := sk.get_bone_global_rest(sk.find_bone(bone))
	var plain := bone.trim_suffix(".L").trim_suffix(".R")
	var out := 1.0 if bone.ends_with(".L") else (-1.0 if bone.ends_with(".R") else 0.0)
	var along := _along(sk, plain, bone.trim_prefix(plain))
	var joint := PhysicsServer3D.joint_create()
	_joints.append(joint)
	if HINGES.has(plain):
		# folding: the shin swings back, the forearm swings up and in
		var axis := Vector3.RIGHT
		if plain == "lowerarm01":
			axis = _along(sk, "upperarm02", bone.right(2)).cross(along).normalized()
		var side := axis.cross(along).normalized()
		var frame := Basis(side, axis.cross(side), axis).orthonormalized()
		PhysicsServer3D.joint_make_hinge(joint,
			_bodies[parent].get_rid(), _local(rest_a, frame, pivot, size),
			_bodies[bone].get_rid(), _local(rest_b, frame, pivot, size))
		PhysicsServer3D.hinge_joint_set_flag(joint, PhysicsServer3D.HINGE_JOINT_FLAG_USE_LIMIT, true)
		# Godot counts these the other way round
		PhysicsServer3D.hinge_joint_set_param(joint, PhysicsServer3D.HINGE_JOINT_LIMIT_LOWER, deg_to_rad(-HINGES[plain][1]))
		PhysicsServer3D.hinge_joint_set_param(joint, PhysicsServer3D.HINGE_JOINT_LIMIT_UPPER, deg_to_rad(-HINGES[plain][0]))
		return
	var cone: Array = CONES[plain]
	var side := along.cross(Vector3.BACK if absf(along.y) > 0.6 else Vector3.UP).normalized()
	var frame := Basis(along, side, along.cross(side))
	var middle := Basis(Vector3.BACK, deg_to_rad(cone[3]) * out) * Basis(Vector3.RIGHT, -deg_to_rad(cone[2])) * frame
	PhysicsServer3D.joint_make_cone_twist(joint,
		_bodies[parent].get_rid(), _local(rest_a, middle, pivot, size),
		_bodies[bone].get_rid(), _local(rest_b, frame, pivot, size))
	PhysicsServer3D.cone_twist_joint_set_param(joint, PhysicsServer3D.CONE_TWIST_JOINT_SWING_SPAN, deg_to_rad(cone[0]))
	PhysicsServer3D.cone_twist_joint_set_param(joint, PhysicsServer3D.CONE_TWIST_JOINT_TWIST_SPAN, deg_to_rad(cone[1]))


## Which way a body part points at rest, in the model's space.
static func _along(sk: Skeleton3D, plain: String, side: String) -> Vector3:
	var ends: Array = {
		"spine04": ["spine04", "spine02"], "spine01": ["spine02", "neck01"], "head": ["neck02", "head"],
		"upperarm02": ["upperarm01", "lowerarm01"], "lowerarm01": ["lowerarm01", "wrist"],
		"upperleg02": ["upperleg01", "lowerleg01"], "lowerleg01": ["lowerleg01", "foot"], "foot": ["foot", "toe2-1"],
	}[plain]
	return (sk.get_bone_global_rest(sk.find_bone(ends[1] + side)).origin - sk.get_bone_global_rest(sk.find_bone(ends[0] + side)).origin).normalized()


## A joint's place as seen from a body, which sits on its bone but at full size.
static func _local(rest: Transform3D, frame: Basis, pivot: Vector3, size: float) -> Transform3D:
	var turn := rest.basis.orthonormalized().inverse()
	return Transform3D(turn * frame, turn * (pivot - rest.origin) * size)


func _physics_process(delta: float) -> void:
	if _bodies.is_empty():
		return
	_t += delta
	var damp := lerpf(STIFF, LOOSE, clampf(_t / LET_GO, 0.0, 1.0))
	var still := true
	for bone in _bodies:
		var body: RigidBody3D = _bodies[bone]
		body.angular_damp = damp
		still = still and body.sleeping
	if _t < PUSH_TIME and _bodies.has("spine01") and _bodies.has("root"):
		var up: Vector3 = _bodies["spine01"].global_position - _bodies["root"].global_position
		if rad_to_deg(atan2(up.dot(_back), up.y)) < 40.0:
			for part in ["spine01", "head"]:
				if _bodies.has(part):
					_bodies[part].apply_central_force(_back * PUSH * _bodies[part].mass)
	if _t > MAX_TIME or (still and _t > 1.0):
		freeze()


func _process_modification() -> void:
	var sk := get_skeleton()
	if sk == null:
		return
	if not _frozen.is_empty():
		for f in _frozen:
			sk.set_bone_global_pose(f[0], f[1])
		return
	var to_skeleton := sk.global_transform.affine_inverse()
	for f in _follow:
		sk.set_bone_global_pose(f[0], to_skeleton * f[1].global_transform * f[2])


## Stops the physics and keeps the pose; from now on the body moves with the model.
func freeze() -> void:
	if _bodies.is_empty():
		return
	var to_skeleton := get_skeleton().global_transform.affine_inverse()
	for f in _follow:
		_frozen.append([f[0], to_skeleton * f[1].global_transform * f[2]])
	_follow.clear()
	_clear()


func _clear() -> void:
	for j in _joints:
		PhysicsServer3D.free_rid(j)
	_joints.clear()
	for bone in _bodies:
		_bodies[bone].queue_free()
	_bodies.clear()


func _exit_tree() -> void:
	_clear()
