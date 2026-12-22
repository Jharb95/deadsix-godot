class_name SoldierHold
extends SkeletonModifier3D
## Makes another player's soldier really hold their gun. The body animation (idle, jog,
## sprint, crouch) plays first; then this puts the gun at the shoulder and bends both arms
## to it, with the same hand positions you see in first person.

var gun: Node3D                 # moved every frame, in the soldier's space
var gun_id := ""
var low := 0.0                  # 0 = up at the shoulder, 1 = carried low across the body (sprinting)
var body: Node3D                # what `gun` is a child of

var _arm_r: Dictionary
var _arm_l: Dictionary
var _chest := -1
var _chest_rest: Transform3D


func setup(skel: Skeleton3D) -> void:
	_arm_r = ArmIK.bind(skel, "R")
	_arm_l = ArmIK.bind(skel, "L")
	_chest = skel.find_bone("spine01")
	_chest_rest = skel.get_bone_global_rest(_chest)


func _process_modification_with_delta(_delta: float) -> void:
	var skel := get_skeleton()
	if skel == null or gun == null or _chest < 0:
		return
	var right := ArmIK.grip(gun_id, "R")
	var left := ArmIK.grip(gun_id, "L")
	if right.is_empty():
		return
	var pistol := (right["wrist"] as Transform3D).origin.distance_to((left["wrist"] as Transform3D).origin) < 0.16
	var chest := skel.get_bone_global_pose(_chest)
	var turn := (chest.basis * _chest_rest.basis.inverse()).get_rotation_quaternion()
	var sway := Basis(Quaternion.IDENTITY.slerp(turn, lerpf(0.25, 0.8, low)))
	# the soldier's own space: +Z ahead, +X their left, +Y up. Guns point -Z, so turn them round.
	var up_at := Vector3(-0.035, 0.03, 0.40) if pistol else Vector3(-0.115, -0.02, 0.235)
	var low_at := Vector3(-0.10, -0.24, 0.26) if pistol else Vector3(-0.15, -0.20, 0.20)
	var at := chest * (_chest_rest.affine_inverse() * (Vector3(0, 1.40, 0) + up_at.lerp(low_at, low)))
	var tilt := Basis.from_euler(Vector3(lerpf(0.0, -0.45, low), lerpf(0.0, 0.75, low), 0.0))
	var g := Transform3D(sway * Basis(Vector3.UP, PI) * tilt, at)
	# keep both hands within reach: pull the gun in if an arm would have to stretch
	for i in 3:
		for pair in [[_arm_r, right], [_arm_l, left]]:
			var arm: Dictionary = pair[0]
			var s := skel.get_bone_global_pose(arm["ids"][0]).origin
			var w: Vector3 = (g * (pair[1]["wrist"] as Transform3D)).origin
			var over := s.distance_to(w) - ArmIK.reach(arm)
			if over > 0.0:
				g.origin += (s - w).normalized() * over
	for pair in [[_arm_r, right, Vector3(-0.7, -1.0, -0.25)], [_arm_l, left, Vector3(0.45, -1.0, -0.1)]]:
		var arm: Dictionary = pair[0]
		var s := skel.get_bone_global_pose(arm["ids"][0]).origin
		ArmIK.solve(skel, arm, s, g * (pair[1]["wrist"] as Transform3D), pair[2])
		ArmIK.set_fingers(skel, arm, pair[1]["fingers"])
	gun.transform = body.global_transform.affine_inverse() * skel.global_transform * g
