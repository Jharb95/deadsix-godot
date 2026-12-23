extends SkeletonModifier3D
## Moves the zombie's lower jaw along with its voice, on top of whatever animation is playing.
## The mouth is a real one: lower lip, teeth and tongue hang on the "jaw" bone.

const WIDE := 24.0            # degrees the loudest part of a scream adds

var most := 38.0              # the jaw never opens further than this, animation included
var slack := 2.0              # how far it hangs open when quiet

var _bone := -1
var _axis := Vector3.RIGHT    # the hinge, in the jaw bone's own space
var _shape := ""              # the voice playing now: one digit per 1/20 s
var _t := 0.0
var _speed := 1.0
var _open := 0.0
var _clock := randf() * 10.0
var _pace := randf_range(0.8, 1.3)


## The zombie just made this sound: open the mouth with it.
func say(sound: String, pitch: float) -> void:
	_shape = ZombieMouths.OPEN.get(sound, "")
	_t = 0.0
	_speed = pitch


func _process_modification() -> void:
	var sk := get_skeleton()
	if sk == null:
		return
	if _bone < 0:
		_bone = sk.find_bone("jaw")
		if _bone < 0:
			return
		_axis = (sk.get_bone_global_rest(_bone).basis.inverse() * Vector3.RIGHT).normalized()
	var dt := clampf(get_process_delta_time(), 0.0, 0.1)
	_clock += dt * _pace
	var want := 0.0
	if _shape != "":
		_t += dt * _speed
		var i := int(_t * ZombieMouths.RATE)
		if i < _shape.length():
			want = _shape.unicode_at(i) - 48
			want = maxf(want / 9.0 * WIDE, 0.0) + maxf(slack - 2.0, 0.0)
		else:
			_shape = ""
	if _shape == "":
		# in between: slack, with a slow chewing twitch now and then
		want = slack + 2.0 * sin(_clock * 1.7) + 6.0 * maxf(0.0, sin(_clock * 0.9)) * maxf(0.0, sin(_clock * 9.0))
	_open = lerpf(_open, want, 1.0 - exp(-dt * 22.0))
	var now := sk.get_bone_pose_rotation(_bone)
	var already := rad_to_deg(sk.get_bone_rest(_bone).basis.get_rotation_quaternion().angle_to(now))
	var add := clampf(_open, 0.0, maxf(0.0, most - already))
	sk.set_bone_pose_rotation(_bone, now * Quaternion(_axis, deg_to_rad(add)))
