extends "res://tools/zombies/bake_swipes.gd"
## Makes the zombies' walks and runs and saves them next to the models, as
## assets/zombies/gaits_<kind>.res. The .glb models are only read, never changed.
##
##   godot --headless --path . -s res://tools/zombies/bake_gaits.gd
##
## The legs, hips and back come from recordings of real people (mocap.json, made by
## pick_mocap.py). On top of that each zombie gets a lean, slumped shoulders, a lolling head
## and its own arms. Run it again after changing a number here or moving bones in a model.
##
## Every animation remembers how fast it walks ("speed", metres a second at normal size) so the
## game can play it at the pace where the feet don't slide, and when each foot lands ("steps").

const GAIT_FPS := 30.0

## Arm poses: [upper arm, forearm], each [degrees forward from hanging straight down, degrees out].
## An empty pose = whatever the person in the recording did.
const ARMS := {
	"own": [],
	"hang": [[4.0, 9.0], [20.0, 3.0]],
	"half": [[34.0, 12.0], [72.0, -8.0]],
	"reach": [[47.0, 12.0], [93.0, -10.0]],
	"trail": [[-44.0, 20.0], [-14.0, 10.0]],         # left behind by the running body
}
## clip = the recording, strides = how many (left + right) steps it holds, pace = wanted speed,
## lean = extra hunch, L and R = [arm pose, how much of it (0..1), how much it swings about].
## head = [tilt to its left, chin down], loll = how much the head wobbles
const BODIES := {
	"walker": {
		"wide": 0.02, "open": 0.10, "slump": 9.0,
		"Walk_1": {"clip": "zombie_a", "strides": 2, "pace": 1.0, "lean": 8.0, "L": ["own", 0.0, 4.0], "R": ["half", 0.55, 8.0], "head": [9.0, 4.0], "loll": 6.0},
		"Walk_2": {"clip": "bad_leg", "strides": 1, "pace": 0.85, "lean": 10.0, "L": ["reach", 0.75, 7.0], "R": ["hang", 0.8, 7.0], "head": [-13.0, 2.0], "loll": 5.0},
		"Walk_3": {"clip": "march", "strides": 1, "pace": 1.05, "lean": 14.0, "L": ["half", 0.8, 8.0], "R": ["reach", 0.7, 8.0], "head": [6.0, 0.0], "loll": 6.0},
		"Walk_4": {"clip": "hurt_leg", "strides": 1, "pace": 0.85, "lean": 14.0, "L": ["hang", 0.75, 8.0], "R": ["hang", 0.6, 9.0], "head": [15.0, 8.0], "loll": 7.0},
		"Walk_5": {"clip": "limp", "strides": 1, "pace": 0.95, "lean": 0.0, "L": ["hang", 0.5, 8.0], "R": ["half", 0.7, 9.0], "head": [-8.0, 2.0], "loll": 6.0},
		"Run_1": {"clip": "run_b", "strides": 1, "pace": 3.3, "lean": 20.0, "L": ["reach", 0.9, 13.0], "R": ["reach", 0.8, 15.0], "head": [7.0, 0.0], "loll": 7.0},
		"Run_2": {"clip": "run_a", "strides": 1, "pace": 3.6, "lean": 23.0, "L": ["trail", 0.85, 16.0], "R": ["trail", 0.7, 18.0], "head": [-9.0, 0.0], "loll": 8.0},
		"Run_3": {"clip": "run_d", "strides": 1, "pace": 3.7, "lean": 17.0, "L": ["own", 0.0, 9.0], "R": ["reach", 0.9, 14.0], "head": [10.0, 0.0], "loll": 7.0},
	},
	"brute": {
		"wide": 0.05, "open": 0.34, "slump": 3.0,
		"Walk_1": {"clip": "heavy_a", "strides": 1, "pace": 0.9, "lean": 7.0, "L": ["hang", 0.4, 5.0], "R": ["hang", 0.4, 5.0], "head": [4.0, 3.0], "loll": 3.0},
		"Walk_2": {"clip": "heavy_b", "strides": 2, "pace": 0.95, "lean": 9.0, "L": ["half", 0.45, 5.0], "R": ["hang", 0.4, 5.0], "head": [-6.0, 3.0], "loll": 3.0},
		"Run_1": {"clip": "run_b", "strides": 1, "pace": 3.2, "lean": 15.0, "L": ["half", 0.7, 10.0], "R": ["half", 0.6, 11.0], "head": [4.0, 0.0], "loll": 4.0},
		"Run_2": {"clip": "run_a", "strides": 1, "pace": 3.4, "lean": 17.0, "L": ["hang", 0.5, 11.0], "R": ["reach", 0.7, 10.0], "head": [-5.0, 0.0], "loll": 4.0},
	},
	"boss": {
		"wide": 0.09, "open": 0.36, "slump": 2.0,
		"Walk_1": {"clip": "heavy_a", "strides": 1, "pace": 1.15, "lean": 9.0, "L": ["hang", 0.5, 7.0], "R": ["hang", 0.5, 7.0], "head": [3.0, 0.0], "loll": 2.0},
		"Run_1": {"clip": "run_b", "strides": 1, "pace": 3.4, "lean": 20.0, "L": ["half", 0.7, 13.0], "R": ["half", 0.6, 14.0], "head": [3.0, 0.0], "loll": 3.0},
	},
	"runner": {
		"wide": 0.015, "open": 0.10, "slump": 8.0,
		"Walk_1": {"clip": "zombie_b", "strides": 1, "pace": 1.05, "lean": 14.0, "L": ["own", 0.0, 5.0], "R": ["own", 0.0, 6.0], "head": [-10.0, 0.0], "loll": 7.0},
		"Walk_2": {"clip": "limp", "strides": 1, "pace": 1.0, "lean": 4.0, "L": ["half", 0.8, 9.0], "R": ["hang", 0.5, 9.0], "head": [12.0, 0.0], "loll": 7.0},
		"Walk_3": {"clip": "march", "strides": 1, "pace": 1.1, "lean": 18.0, "L": ["reach", 0.7, 9.0], "R": ["hang", 0.85, 9.0], "head": [-7.0, 0.0], "loll": 7.0},
		"Run_1": {"clip": "run_c", "strides": 1, "pace": 3.8, "lean": 14.0, "L": ["trail", 0.9, 18.0], "R": ["trail", 0.8, 20.0], "head": [8.0, 0.0], "loll": 9.0},
		"Run_2": {"clip": "run_d", "strides": 1, "pace": 4.0, "lean": 22.0, "L": ["reach", 0.9, 16.0], "R": ["reach", 0.85, 18.0], "head": [-8.0, 0.0], "loll": 8.0},
		"Run_3": {"clip": "run_a", "strides": 1, "pace": 3.7, "lean": 24.0, "L": ["reach", 0.9, 15.0], "R": ["trail", 0.85, 18.0], "head": [10.0, 0.0], "loll": 9.0},
	},
}

var clips: Dictionary
var body: Dictionary


func _initialize() -> void:
	clips = JSON.parse_string(FileAccess.get_file_as_string("res://tools/zombies/mocap.json"))
	for kind in BODIES:
		body = BODIES[kind]
		var model: Node3D = (load("res://assets/zombies/Zombie_%s.glb" % kind) as PackedScene).instantiate()
		sk = model.find_child("Skeleton3D", true, false)
		var player: AnimationPlayer = model.find_child("AnimationPlayer", true, false)
		var path := String(player.get_node(player.root_node).get_path_to(sk))
		var lib := AnimationLibrary.new()
		for gait in body:
			if body[gait] is Dictionary:
				lib.add_animation(gait, _bake_gait(path, body[gait]))
		var err := ResourceSaver.save(lib, "res://assets/zombies/gaits_%s.res" % kind, ResourceSaver.FLAG_COMPRESS)
		print("%s: %s" % [kind, error_string(err)])
		for gait in lib.get_animation_list():
			var a := lib.get_animation(gait)
			print("   %s  %.2f s  %.2f m/s  steps at %s" % [gait, a.length, a.get_meta("speed"), a.get_meta("steps")])
		model.free()
	quit()


func _bake_gait(path: String, g: Dictionary) -> Animation:
	var c: Dictionary = clips[g.clip]
	var n := int(c.frames)
	var leg := _dist("upperleg01.L", "lowerleg01.L") + _dist("lowerleg01.L", "foot.L")
	var stride: float = clampf(g.pace / (c.speed * leg), 0.85, 1.35)
	# first see how far the hips must drop so both feet reach the floor, then smooth that out
	var drop: Array[float] = []
	for f in n:
		sk.reset_bone_poses()
		drop.append(_gait_pose(c, g, f, leg, stride, 0.0))
	drop = _smooth(drop)
	var hips := sk.find_bone("root")
	var rot := {}
	var pos: Array[Vector3] = []
	var low := {"L": [], "R": []}
	for f in n + 1:
		sk.reset_bone_poses()
		_gait_pose(c, g, f % n, leg, stride, drop[f % n])
		pos.append(sk.get_bone_pose_position(hips))
		for s in low:
			low[s].append(Vector2(_pos("foot." + s).z, minf(_pos("toe2-1." + s).y - _rest("toe2-1." + s).origin.y, _pos("foot." + s).y - _rest("foot." + s).origin.y)))
		for b in sk.get_bone_count():
			var bone := sk.get_bone_name(b)
			if bone.begins_with("flap") or bone.begins_with("hair"):
				continue                    # shirt flaps and hair belong to the physics
			var q := sk.get_bone_pose_rotation(b)
			if not rot.has(b):
				rot[b] = []
			elif rot[b][-1].dot(q) < 0.0:
				q = -q
			rot[b].append(q)
	var a := Animation.new()
	a.length = n / GAIT_FPS
	a.loop_mode = Animation.LOOP_LINEAR
	var t := a.add_track(Animation.TYPE_POSITION_3D)
	a.track_set_path(t, "%s:root" % path)
	for f in pos.size():
		a.position_track_insert_key(t, f / GAIT_FPS, pos[f])
	for b in rot:
		t = a.add_track(Animation.TYPE_ROTATION_3D)
		a.track_set_path(t, "%s:%s" % [path, sk.get_bone_name(b)])
		var still: bool = rot[b].all(func(q): return q.is_equal_approx(rot[b][0]))
		for f in (1 if still else rot[b].size()):
			a.rotation_track_insert_key(t, f / GAIT_FPS, rot[b][f])
	a.set_meta("speed", c.speed * leg * stride)
	a.set_meta("steps", _landings(low, n, g.strides))
	return a


## The moments a foot comes down, in seconds: right after it has swung furthest forward.
func _landings(low: Dictionary, n: int, strides: int) -> Array:
	var out := []
	var near := int(n / float(strides) * 0.4)
	for s in low:
		for f in n:
			var furthest := true
			for k in range(-near, near + 1):
				var other: float = low[s][(f + k + n) % n].x
				if other > low[s][f].x or (other == low[s][f].x and k < 0):
					furthest = false
			if not furthest:
				continue
			var down: int = f                    # it may still be dropping the last bit
			while down < f + 5 and low[s][(down + 1) % n].y < low[s][down % n].y - 0.004:
				down += 1
			out.append(snappedf((down % n) / GAIT_FPS, 0.001))
	out.sort()
	return out


func _smooth(v: Array[float]) -> Array[float]:
	var n := v.size()
	var out: Array[float] = []
	for f in n:
		var most := 0.0
		for k in range(-2, 3):
			most = maxf(most, v[(f + k + n) % n])
		out.append(most)
	for again in 2:
		var src := out.duplicate()
		for f in n:
			out[f] = (src[(f - 1 + n) % n] + src[f] * 2.0 + src[(f + 1) % n]) / 4.0
	return out


# ---------------------------------------------------------------- one frame
## Returns how much too far the feet are for the legs.
func _gait_pose(c: Dictionary, g: Dictionary, f: int, leg: float, stride: float, drop: float) -> float:
	var ph := TAU * f / float(c.frames)       # once around per loop
	var step_ph: float = ph * g.strides * 2.0      # once around per step

	# hips and back
	var hips := _quat(c["q_Hips"][f])
	var chest := Quaternion(Vector3.RIGHT, deg_to_rad(g.lean)) * _quat(c["q_Spine1"][f])
	_face_bone("root", Quaternion(Vector3.RIGHT, deg_to_rad(g.lean * 0.15)) * hips)
	var bones := ["spine05", "spine04", "spine03", "spine02", "spine01"]
	for i in 5:
		_face_bone(bones[i], hips.slerp(chest, 0.2 * (i + 1)))
	var h := _vec(c.hips[f])
	var want := Vector3(h.x * leg, _rest("foot.L").origin.y + h.y * leg - drop, h.z * leg * stride)
	var b := sk.find_bone("root")
	sk.set_bone_pose_position(b, sk.get_bone_pose_position(b) + want - (_pos("upperleg01.L") + _pos("upperleg01.R")) * 0.5)

	# head: eyes on its prey, but tilted, and wobbling a moment behind the steps
	var loll := deg_to_rad(g.loll)
	var ahead := Quaternion(Vector3.RIGHT, deg_to_rad(g.head[1]) + loll * 0.45 * sin(step_ph - 1.2)) \
		* Quaternion(Vector3.BACK, deg_to_rad(g.head[0]) + loll * sin(ph * g.strides - 0.9)) \
		* Quaternion(Vector3.UP, loll * 0.6 * sin(ph + 0.4))
	var head := (_quat(c["q_Head"][f]).slerp(ahead, 0.65) * _rest("head").basis.get_rotation_quaternion()).normalized()
	var necks := ["neck01", "neck02", "neck03", "head"]
	for i in 4:
		var now := _global(sk.find_bone("head")).basis.get_rotation_quaternion()
		_turn(necks[i], Quaternion.IDENTITY.slerp((head * now.inverse()).normalized(), 1.0 / (4 - i)))
	_jaw(6.0)

	var short_by := 0.0
	for s in ["L", "R"]:
		var out := 1.0 if s == "L" else -1.0
		short_by = maxf(short_by, _gait_leg(c, s, out, f, leg, stride))
		_gait_arm(c, g[s], s, out, f, ph, g.strides)
	return short_by


func _gait_leg(c: Dictionary, s: String, out: float, f: int, leg: float, stride: float) -> float:
	var at := _vec(c["ankle_" + s][f])
	var rest := _rest("foot." + s)
	var ankle := Vector3(at.x * leg + out * body.wide, rest.origin.y + at.y * leg, at.z * leg * stride)
	var toes := _vec(c["Foot_" + s][f])
	var heel := clampf(c["heel_" + s][f], -22.0, 60.0)
	var yaw := clampf(rad_to_deg(atan2(toes.x, toes.z)) * 0.8, -30.0, 30.0) if Vector2(toes.x, toes.z).length() > 0.35 else 0.0
	var turn := Quaternion(Vector3.UP, deg_to_rad(yaw)) * Quaternion(Vector3.RIGHT, deg_to_rad(heel))
	# neither the ball of the foot nor the heel may sink into the floor
	var ball := _rest("toe2-1." + s).origin - rest.origin
	var back := Vector3(0, -rest.origin.y, -0.05)
	ankle.y = maxf(ankle.y, maxf(rest.origin.y + ball.y - (turn * ball).y, -(turn * back).y))
	var hip := _pos("upperleg01." + s)
	var l1 := _dist("upperleg01." + s, "lowerleg01." + s)
	var l2 := _dist("lowerleg01." + s, "foot." + s)
	# the knee goes where the person's knee went
	var thigh := _vec(c["UpLeg_" + s][f])
	var shin := _vec(c["Leg_" + s][f])
	var pole := (thigh - shin) * 2.0 + Vector3(out * 0.12, 0.0, 0.35)
	_solve(["upperleg01." + s, "upperleg02." + s], ["lowerleg01." + s, "lowerleg02." + s], "foot." + s, ankle, pole)
	_face_bone("foot." + s, turn)
	if heel > 0.0:                          # the toes bend and stay on the floor when the heel lifts
		for toe in range(1, 6):
			_rot("toe%d-1.%s" % [toe, s], turn * Vector3.RIGHT, -heel * 0.7)
	# how far down the hip has to come for the leg to reach, with a little bend left in the knee
	var flat := Vector2(ankle.x - hip.x, ankle.z - hip.z).length()
	var most := (l1 + l2) * 0.978
	return maxf(0.0, (hip.y - ankle.y) - sqrt(maxf(most * most - flat * flat, 0.01)))


func _gait_arm(c: Dictionary, arm: Array, s: String, out: float, f: int, ph: float, strides: int) -> void:
	_rot("clavicle." + s, Vector3.BACK, -out * body.slump)            # no strength to hold the shoulders up
	_rot("clavicle." + s, Vector3.UP, -out * body.slump * 0.8)
	var upper := _vec(c["Arm_" + s][f])
	var fore := _vec(c["ForeArm_" + s][f])
	var k: float = arm[1]
	var sway: float = arm[2]
	var beat := ph * strides + (0.0 if s == "L" else PI)             # opposite the same-side leg, more or less
	# loose joints: the forearm follows the upper arm a moment later, and swings further
	var swing_up := sway * (sin(beat) + 0.35 * sin(2.0 * beat + 0.7))
	var swing_fore := sway * 1.5 * (sin(beat - 0.8) + 0.45 * sin(2.0 * beat - 0.4))
	var side := sway * 0.5 * sin(beat + 1.3)
	if not ARMS[arm[0]].is_empty():
		var pose: Array = ARMS[arm[0]]
		upper = upper.slerp(_hang(pose[0][0] + swing_up, pose[0][1] + side, out), k)
		fore = fore.slerp(_hang(pose[1][0] + swing_fore, pose[1][1] + side * 1.6, out), k)
	# keep it out of the ribs
	upper.x = out * maxf(upper.x * out, body.open)
	fore.x = out * maxf(fore.x * out, body.open * 1.6 - 0.26)
	for b in ["upperarm01.", "upperarm02."]:
		_aim(b + s, upper)
	for b in ["lowerarm01.", "lowerarm02."]:
		_aim(b + s, fore)
	var raised := clampf(fore.normalized().y + 0.75, 0.0, 1.0)
	_claw_wrist(s, Vector3(-out * (1.0 - raised * 0.7), -raised, -0.25), lerpf(-14.0, 12.0, raised) + swing_fore * 0.6)
	_fingers(s, lerpf(26.0, 32.0, raised))


## A direction, from degrees forward of hanging straight down and degrees out to the side.
func _hang(forward: float, outward: float, out: float) -> Vector3:
	var a := deg_to_rad(forward)
	var o := deg_to_rad(outward)
	return Vector3(out * sin(o), -cos(a) * cos(o), sin(a) * cos(o))


## Turns a bone to its resting direction, then by q, in the model's space.
func _face_bone(bone: String, q: Quaternion) -> void:
	var now := _global(sk.find_bone(bone)).basis.get_rotation_quaternion()
	_turn(bone, (q * _rest(bone).basis.get_rotation_quaternion() * now.inverse()).normalized())


func _vec(a: Array) -> Vector3:
	return Vector3(a[0], a[1], a[2])


func _quat(a: Array) -> Quaternion:
	return Quaternion(a[0], a[1], a[2], a[3]).normalized()
