extends SkeletonModifier3D
## Raises a soldier model's arms into a "holding a gun" pose on top of whatever
## animation is playing (idle / walk / run), so other players look armed.
## Directions are in the player's own space: -Z forward, +X right, +Y up.

var body: Node3D              # the RemotePlayer (gives "forward")
var pistol := false
var _bones := {}

const RIFLE := {
	"RightArm": Vector3(0.25, -0.8, -0.35), "RightForeArm": Vector3(-0.45, 0.15, -0.88),
	"LeftArm": Vector3(-0.1, -0.6, -0.75), "LeftForeArm": Vector3(0.45, 0.25, -0.86),
}
const PISTOL := {
	"RightArm": Vector3(0.05, -0.3, -0.95), "RightForeArm": Vector3(-0.15, 0.05, -1.0),
	"LeftArm": Vector3(-0.05, -0.3, -0.95), "LeftForeArm": Vector3(0.3, 0.05, -0.95),
}


func _find(sk: Skeleton3D, suffix: String) -> int:
	if not _bones.has(suffix):
		_bones[suffix] = -1
		for i in sk.get_bone_count():
			if sk.get_bone_name(i).ends_with(suffix) and not sk.get_bone_name(i).ends_with("Hand" + suffix):
				_bones[suffix] = i
				break
	return _bones[suffix]


func _process_modification() -> void:
	var sk := get_skeleton()
	if sk == null or body == null:
		return
	var to_sk := sk.global_basis.inverse() * body.global_basis
	var pose: Dictionary = PISTOL if pistol else RIFLE
	for part in ["RightArm", "RightForeArm", "LeftArm", "LeftForeArm"]:
		var b := _find(sk, part)
		if b < 0:
			continue
		var want: Vector3 = (to_sk * (pose[part] as Vector3)).normalized()
		var gp := sk.get_bone_global_pose(b)
		var cur := gp.basis.y.normalized()
		if cur.dot(want) > 0.9999:
			continue
		gp.basis = Basis(Quaternion(cur, want)) * gp.basis
		sk.set_bone_global_pose(b, gp)
