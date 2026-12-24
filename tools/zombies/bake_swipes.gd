extends SceneTree
## Makes the zombies' attack animations and saves them next to the models, as
## assets/zombies/swipes_<kind>.res. The .glb models are only read, never changed.
##
##   godot --headless --path . -s res://tools/zombies/bake_swipes.gd
##
## Run it again after changing a number here, or after moving bones in a model
## (reshaping the mesh alone doesn't need it).
##
## Space: the models face +Z, up is +Y and their left hand is on +X.
## Each swing is a list of hand positions measured from the shoulder. The hand glides
## through them, the elbow is solved, and the chest twists to throw the arm forward.

const FPS := 60.0
const KINDS := {
	# lean: how hunched it is, heavy: how much the body dips into the swing,
	# wide: how much further out the hands stay, to clear a big chest
	"walker": {"lean": 23.0, "heavy": 1.0},
	"brute": {"lean": 12.0, "heavy": 1.3, "wide": 0.16},
	"runner": {"lean": 25.0, "heavy": 0.8},
}

# When things happen, in seconds. Zombie.SWIPE_HIT and SWIPE_LEN must match `hit` and `end`.
const WALK := {"wind": 0.19, "hit": 0.32, "follow": 0.45, "end": 0.80, "lunge": 0.10, "lean": 0.0}
const RUN := {"wind": 0.15, "hit": 0.26, "follow": 0.38, "end": 0.70, "lunge": 0.20, "lean": 9.0}
const LENGTH := 1.4         # after `end` it sways, arms out, until the next swing (Zombie.ATTACK_EVERY)

# Hand positions from the shoulder: x = away from the body's middle, y = up, z = forward,
# in arm lengths (shoulder to wrist).
const REST := Vector3(0.06, -0.60, 0.60)
const SIDE_SWING := {       # one hand: from beside the head, through the player's face, across the body
	"wind": Vector3(0.50, 0.50, -0.08),
	"hit": Vector3(0.02, 0.44, 0.88),
	"follow": Vector3(-0.74, 0.26, 0.66),
	"end": Vector3(-0.22, -0.56, 0.58),
}
const OVERHEAD := {         # both hands: up by the ears, then raked down the player's face
	"wind": Vector3(0.34, 0.68, 0.04),
	"hit": Vector3(-0.08, 0.48, 0.86),
	"follow": Vector3(-0.20, 0.06, 0.92),
	"end": Vector3(0.0, -0.62, 0.55),
}

var sk: Skeleton3D
var style: Dictionary
var arm_len := {}


func _initialize() -> void:
	for kind in KINDS:
		style = KINDS[kind]
		var model: Node3D = (load("res://assets/zombies/Zombie_%s.glb" % kind) as PackedScene).instantiate()
		sk = model.find_child("Skeleton3D", true, false)
		for s in ["L", "R"]:
			arm_len[s] = _dist("upperarm01." + s, "lowerarm01." + s) + _dist("lowerarm01." + s, "wrist." + s)
		var player: AnimationPlayer = model.find_child("AnimationPlayer", true, false)
		var path := String(player.get_node(player.root_node).get_path_to(sk))
		var lib := AnimationLibrary.new()
		for side in ["R", "L", "Both"]:
			lib.add_animation("Swipe_" + side, _bake(path, side, WALK))
			lib.add_animation("Run_Swipe_" + side, _bake(path, side, RUN))
		var err := ResourceSaver.save(lib, "res://assets/zombies/swipes_%s.res" % kind, ResourceSaver.FLAG_COMPRESS)
		print("%s: %s" % [kind, error_string(err)])
		model.free()
	quit()


func _dist(a: String, b: String) -> float:
	return _rest(a).origin.distance_to(_rest(b).origin)


func _rest(bone: String) -> Transform3D:
	return sk.get_bone_global_rest(sk.find_bone(bone))


func _bake(path: String, side: String, tm: Dictionary, long := LENGTH) -> Animation:
	var a := Animation.new()
	a.length = long
	var frames := roundi(long * FPS)
	var rot := {}
	var pos: Array[Vector3] = []
	var hips := sk.find_bone("root")
	for f in frames + 1:
		sk.reset_bone_poses()
		_pose(f / FPS, side, tm)
		pos.append(sk.get_bone_pose_position(hips))
		for b in sk.get_bone_count():
			if sk.get_bone_name(b).begins_with("flap"):
				continue                    # shirt flaps belong to the physics
			var q := sk.get_bone_pose_rotation(b)
			if not rot.has(b):
				rot[b] = []
			elif rot[b][-1].dot(q) < 0.0:
				q = -q
			rot[b].append(q)
	var t := a.add_track(Animation.TYPE_POSITION_3D)
	a.track_set_path(t, "%s:root" % path)
	for f in pos.size():
		a.position_track_insert_key(t, f / FPS, pos[f])
	for b in rot:
		t = a.add_track(Animation.TYPE_ROTATION_3D)
		a.track_set_path(t, "%s:%s" % [path, sk.get_bone_name(b)])
		var still: bool = rot[b].all(func(q): return q.is_equal_approx(rot[b][0]))
		for f in (1 if still else rot[b].size()):
			a.rotation_track_insert_key(t, f / FPS, rot[b][f])
	return a


# ---------------------------------------------------------------- the swing
func _pose(t: float, side: String, tm: Dictionary) -> void:
	var both := side == "Both"
	var main := "R" if both else side
	var other := "L" if main == "R" else "R"
	var sx := 1.0 if main == "L" else -1.0
	var wind: float = smoothstep(0.0, tm.wind, t)
	var hit: float = smoothstep(tm.wind, tm.follow, t)
	var ease_off: float = smoothstep(tm.follow, tm.end, t)
	var strike: float = hit * (1.0 - ease_off * 0.7)

	var sway := sin(clampf((t - tm.end) / (LENGTH - tm.end), 0.0, 1.0) * PI)

	# weight goes back a touch, then drops forward onto the front foot
	var dip: float = 0.045 * style.heavy * strike
	_move_root(Vector3(0, -0.06 - dip, -0.05 * wind * (1.0 - hit) + tm.lunge * strike), 4.0)
	var twist := 0.0 if both else sx * (26.0 * wind - 58.0 * hit + 20.0 * ease_off)
	var back := (13.0 if both else 5.0) * wind * (1.0 - hit)
	var fold: float = (19.0 if both else 14.0) * style.heavy * strike
	_bend_spine(style.lean + tm.lean - back + fold - 5.0 * sway, twist, 0.0 if both else sx * 6.0 * (wind - 2.0 * strike) + 3.0 * sway)

	# the front foot (opposite the swinging hand) steps in; both stay on the floor
	var step: float = smoothstep(tm.wind * 0.5, tm.hit, t)
	_leg(other, 0.10 + (0.12 + tm.lunge) * step, 0.07 * sin(step * PI), 0.0)
	_leg(main, -0.12, 0.0, 14.0 + 16.0 * strike)

	# the face stays on the player, chin out, mouth opening into the swing
	_look(7.0 * sx * (wind - 1.6 * strike), -6.0 * strike, 0.0 if both else twist * 0.12)
	_jaw(10.0 + 16.0 * wind * (1.0 - ease_off * 0.7))

	for s in ["L", "R"]:
		var swings: bool = both or s == main
		var out := 1.0 if s == "L" else -1.0
		var hand: Vector3
		if swings:
			# in the two-handed one the left hand lands a moment later, so it isn't a mirror image
			hand = _path(t - (0.03 if both and s == "L" else 0.0), OVERHEAD if both else SIDE_SWING, tm)
		else:
			# the other arm gropes forward, then drops back as the swing comes through
			var grope: float = wind * (1.0 - hit)
			hand = REST + Vector3(0.12, 0.26 * grope - 0.05, 0.12 * grope - 0.22 * strike)
		hand += Vector3(0.05, 0.14 if s == main else 0.07, 0.03) * sway
		hand.x = (hand.x + float(style.get("wide", 0.0))) * out
		var sh := _pos("upperarm01." + s)
		var up := wind * (1.0 - hit) if swings else 0.0
		_arm(s, sh + hand * float(arm_len[s]), Vector3(out, -0.25 + 0.35 * up, -0.55))
		# palm leads the way: forward when raised, turning in and down through the swing
		var palm := Vector3(-out * 0.35, -0.5, 0.8)
		if swings:
			palm = palm.lerp(Vector3(-out * (0.2 if both else 1.0), -1.0 if both else -0.35, 0.1), hit)
			_claw_wrist(s, palm, 22.0 * wind * (1.0 - hit) - 24.0 * strike)
			_fingers(s, 16.0 + 14.0 * strike)
		else:
			_claw_wrist(s, Vector3(-out * 0.5, -1.0, 0.0), -15.0)
			_fingers(s, 24.0)


## Where the hand is at time t: a smooth curve through rest, wind, hit, follow, end.
func _path(t: float, keys: Dictionary, tm: Dictionary) -> Vector3:
	var times := [0.0, tm.wind, tm.hit, tm.follow, tm.end]
	var pts := [REST, keys.wind, keys.hit, keys.follow, keys.end]
	t = clampf(t, 0.0, tm.end)
	var i := 0
	while i < 3 and t > times[i + 1]:
		i += 1
	var span: float = times[i + 1] - times[i]
	var k: float = (t - times[i]) / span
	# speed at each key: it hangs for an instant at the top, and is fastest at the hit
	var v0 := _speed(i, times, pts) * span
	var v1 := _speed(i + 1, times, pts) * span
	var k2 := k * k
	var k3 := k2 * k
	return pts[i] * (2 * k3 - 3 * k2 + 1) + v0 * (k3 - 2 * k2 + k) + pts[i + 1] * (3 * k2 - 2 * k3) + v1 * (k3 - k2)


func _speed(i: int, times: Array, pts: Array) -> Vector3:
	if i != 2 and i != 3:
		return Vector3.ZERO
	var v: Vector3 = (pts[i + 1] - pts[i - 1]) / (times[i + 1] - times[i - 1])
	return v * (1.0 if i == 2 else 0.5)


# ---------------------------------------------------------------- posing helpers
## Where a bone is right now. Worked out here because the skeleton only refreshes its own
## answer once a frame, and one pose takes hundreds of small turns.
func _global(b: int) -> Transform3D:
	var t := sk.get_bone_pose(b)
	b = sk.get_bone_parent(b)
	while b >= 0:
		t = sk.get_bone_pose(b) * t
		b = sk.get_bone_parent(b)
	return t


func _pos(bone: String) -> Vector3:
	return _global(sk.find_bone(bone)).origin


## Turns a bone, and everything hanging on it, in the model's space.
func _turn(bone: String, q: Quaternion) -> void:
	var b := sk.find_bone(bone)
	if b < 0:
		return
	var p := sk.get_bone_parent(b)
	var parent := _global(p).basis.get_rotation_quaternion() if p >= 0 else Quaternion.IDENTITY
	sk.set_bone_pose_rotation(b, (parent.inverse() * q * parent * sk.get_bone_pose_rotation(b)).normalized())


func _rot(bone: String, axis: Vector3, deg: float) -> void:
	_turn(bone, Quaternion(axis.normalized(), deg_to_rad(deg)))


func _dir(bone: String) -> Vector3:
	return _global(sk.find_bone(bone)).basis.y.normalized()


func _aim(bone: String, want: Vector3) -> void:
	_turn(bone, Quaternion(_dir(bone), want.normalized()))


func _move_root(off: Vector3, pitch: float) -> void:
	var b := sk.find_bone("root")
	sk.set_bone_pose_position(b, sk.get_bone_pose_position(b) + off)
	_rot("root", Vector3.RIGHT, pitch)


## pitch + = hunch forward, yaw + = turn to its left, roll + = lean to its right
func _bend_spine(pitch: float, yaw: float, roll: float) -> void:
	for part in [["spine05", 0.15], ["spine04", 0.2], ["spine03", 0.2], ["spine02", 0.25], ["spine01", 0.2]]:
		_rot(part[0], Vector3.UP, yaw * part[1])
		_rot(part[0], Vector3.RIGHT, pitch * part[1])
		_rot(part[0], Vector3.BACK, roll * part[1])


## Points the face straight ahead whatever the spine is doing, plus these offsets.
func _look(roll: float, pitch: float, yaw: float) -> void:
	var want := Quaternion(Vector3.UP, deg_to_rad(yaw)) * Quaternion(Vector3.RIGHT, deg_to_rad(pitch)) \
		* Quaternion(Vector3.BACK, deg_to_rad(roll)) * _rest("head").basis.get_rotation_quaternion()
	var bones := ["neck01", "neck02", "neck03", "head"]
	for i in 4:
		var now := _global(sk.find_bone("head")).basis.get_rotation_quaternion()
		var q := (want * now.inverse()).normalized()
		_turn(bones[i], Quaternion.IDENTITY.slerp(q, 1.0 / (4 - i)))


func _jaw(deg: float) -> void:
	var b := sk.find_bone("jaw")
	if b < 0:
		return
	var side := _global(sk.find_bone("head")).basis.get_rotation_quaternion() \
		* _rest("head").basis.get_rotation_quaternion().inverse() * Vector3.RIGHT
	_rot("jaw", side, deg)


func _solve(uppers: Array, lowers: Array, end: String, target: Vector3, pole: Vector3) -> void:
	var from := _pos(uppers[0])
	var l1 := _dist(uppers[0], lowers[0])
	var l2 := _dist(lowers[0], end)
	var to := target - from
	var d := clampf(to.length(), absf(l1 - l2) + 0.001, (l1 + l2) * 0.985)
	var u := to.normalized()
	var ang := acos(clampf((l1 * l1 + d * d - l2 * l2) / (2.0 * l1 * d), -1.0, 1.0))
	var side := (pole - u * pole.dot(u)).normalized()
	var joint := from + (u * cos(ang) + side * sin(ang)) * l1
	for b in uppers:
		_aim(b, joint - from)
	for b in lowers:
		_aim(b, from + u * d - joint)


func _arm(s: String, target: Vector3, pole: Vector3) -> void:
	_solve(["upperarm01." + s, "upperarm02." + s], ["lowerarm01." + s, "lowerarm02." + s], "wrist." + s, target, pole)


## Ankle z metres in front of where it stands at rest. heel = how far the heel is lifted, in degrees.
func _leg(s: String, z: float, lift: float, heel: float) -> void:
	var ankle := _rest("foot." + s).origin + Vector3(0.02 if s == "L" else -0.02, lift + heel * 0.0018, z)
	_solve(["upperleg01." + s, "upperleg02." + s], ["lowerleg01." + s, "lowerleg02." + s], "foot." + s, ankle, Vector3(0, 0.15, 1))
	var foot := "foot." + s
	var flat := Quaternion(Vector3.RIGHT, deg_to_rad(heel)) * _rest(foot).basis.get_rotation_quaternion()
	var now := _global(sk.find_bone(foot)).basis.get_rotation_quaternion()
	_turn(foot, (flat * now.inverse()).normalized())


func _palm(s: String) -> Vector3:
	var across := _pos("finger5-1." + s) - _pos("finger2-1." + s)
	var n := across.cross(_dir("wrist." + s)).normalized()
	return n if s == "L" else -n


## Rolls the forearm so the palm faces `want`, then bends the wrist (+ = cocked back).
func _claw_wrist(s: String, want: Vector3, bend: float) -> void:
	var ax := _dir("lowerarm02." + s)
	var a := _palm(s)
	a = (a - ax * a.dot(ax)).normalized()
	var b := (want - ax * want.dot(ax)).normalized()
	var ang := clampf(a.signed_angle_to(b, ax), deg_to_rad(-100), deg_to_rad(100))
	_turn("lowerarm01." + s, Quaternion(ax, ang * 0.25))      # shared out, so the skin doesn't wring
	_turn("lowerarm02." + s, Quaternion(ax, ang * 0.4))
	_turn("wrist." + s, Quaternion(ax, ang * 0.35))
	_rot("wrist." + s, _dir("wrist." + s).cross(_palm(s)), -bend)


## Curls the fingers into a claw (degrees per joint), fingertips toward the palm.
func _fingers(s: String, curl: float) -> void:
	var n := _palm(s)
	var across := (_pos("finger5-1." + s) - _pos("finger2-1." + s)).normalized()
	var ax := across if across.cross(_dir("wrist." + s)).dot(n) > 0.0 else -across
	for f in range(2, 6):
		_rot("finger%d-1.%s" % [f, s], n, (f - 3.5) * (-5.0 if s == "L" else 5.0))    # spread
		for j in range(1, 4):
			_rot("finger%d-%d.%s" % [f, j, s], ax, curl * (0.5 if j == 1 else 1.15))
	_rot("finger1-2." + s, ax, curl * 0.5)
