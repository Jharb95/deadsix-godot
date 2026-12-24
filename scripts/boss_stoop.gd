extends SkeletonModifier3D
## The boss is taller than a doorway. Under a low ceiling he hunches over, on top of whatever animation is playing.

const BEND := {"spine04": 14.0, "spine03": 16.0, "spine02": 14.0, "neck01": -16.0, "neck02": -14.0}

var want := 0.0               # 0 = upright, 1 = as low as he goes

var _now := 0.0
var _bones := {}


func _process_modification() -> void:
	var sk := get_skeleton()
	if sk == null:
		return
	_now = lerpf(_now, want, 1.0 - exp(-clampf(get_process_delta_time(), 0.0, 0.1) * 6.0))
	if _now < 0.01:
		return
	if _bones.is_empty():
		for b in BEND:
			var i := sk.find_bone(b)
			if i >= 0:
				_bones[i] = [(sk.get_bone_global_rest(i).basis.inverse() * Vector3.RIGHT).normalized(), deg_to_rad(BEND[b])]
	for i in _bones:
		sk.set_bone_pose_rotation(i, sk.get_bone_pose_rotation(i) * Quaternion(_bones[i][0], _bones[i][1] * _now))
