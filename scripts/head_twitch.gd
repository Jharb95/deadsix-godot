extends SkeletonModifier3D
## Sharp little head twitches, left-right-left, in bursts, layered on top of whatever
## animation is playing. The zombie turns it on while it's closing in on someone.

var twitching := false
var _bone := -1
var _wait := 0.0          # until the next burst
var _jerks := 0           # jerks left in this burst
var _jerk_t := 0.0
var _side := 1.0
var _yaw := 0.0
var _yaw_to := 0.0
var _roll := 0.0
var _roll_to := 0.0
var _rng := RandomNumberGenerator.new()


func _ready() -> void:
	_rng.randomize()
	_wait = _rng.randf_range(0.4, 2.5)


func _process_modification() -> void:
	var sk := get_skeleton()
	if sk == null:
		return
	if _bone < 0:
		_bone = sk.find_bone("head")
		if _bone < 0:
			return
	var dt := clampf(get_process_delta_time(), 0.0, 0.05)
	if twitching or _jerks > 0:
		if _jerks > 0:
			_jerk_t -= dt
			if _jerk_t <= 0.0:
				_jerks -= 1
				if _jerks == 0:
					_yaw_to = 0.0
					_roll_to = 0.0
					_wait = _rng.randf_range(1.0, 3.2)
				else:
					_side = -_side
					_yaw_to = deg_to_rad(_side * _rng.randf_range(9.0, 22.0))
					_roll_to = deg_to_rad(_rng.randf_range(-9.0, 9.0))
					_jerk_t = _rng.randf_range(0.05, 0.12)
		elif twitching:
			_wait -= dt
			if _wait <= 0.0:
				_jerks = _rng.randi_range(3, 7)
				_jerk_t = 0.0
	else:
		_yaw_to = 0.0
		_roll_to = 0.0
	# snap toward the target fast (a twitch, not a turn)
	var k := 1.0 - exp(-dt * 38.0)
	_yaw = lerpf(_yaw, _yaw_to, k)
	_roll = lerpf(_roll, _roll_to, k)
	if absf(_yaw) < 0.0005 and absf(_roll) < 0.0005:
		return
	var q := sk.get_bone_pose_rotation(_bone)
	# the head bone points up its own Y axis: twist about Y = turn left/right, Z = tilt
	sk.set_bone_pose_rotation(_bone, q * Quaternion(Vector3.UP, _yaw) * Quaternion(Vector3.BACK, _roll))
