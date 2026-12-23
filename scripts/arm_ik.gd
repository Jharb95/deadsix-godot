class_name ArmIK
## Bends a soldier's arm so the hand lands exactly where a gun wants it.
##
## The hand positions come from assets/characters/grips.json, which is made in Blender by
## tools/soldier/solve_grips.py: for every gun, where each wrist goes and how far each
## finger closes until the glove touches the metal. Used by the first-person arms
## (arm_rig.gd) and by other players' soldiers (soldier_body.gd).

const GRIPS := "res://assets/characters/grips.json"
const SHELL_GRIPS := "res://assets/characters/shell_grips.json"      # made by tools/soldier/shell_hand.gd
## How far the first-person hand may bend away from its forearm (radians). A real wrist looks broken past about 40 degrees.
const WRIST_MOST := deg_to_rad(38.0)
const ARM := ["upperarm01", "upperarm02", "lowerarm01", "lowerarm02", "wrist"]

const THUMB_CLOSES := {"1": Vector3(0, 0, -0.25), "2": Vector3(0, 0, -0.75), "3": Vector3(0, 0, -0.7)}       # radians

static var _grips := {}
static var _mag_length := {}


## A pose is {"wrist": Transform3D (in the gun's space), "fingers": {bone name: Quaternion}}
static func grip(gun_id: String, which: String) -> Dictionary:
	if _grips.is_empty():
		_load()
	return (_grips.get(gun_id, {}) as Dictionary).get(which, {})


## How far down a gun's magazine reaches from its top, in metres.
static func mag_length(gun_id: String) -> float:
	if _grips.is_empty():
		_load()
	return _mag_length.get(gun_id, 0.15)


static func _load() -> void:
	var data: Dictionary = (load(GRIPS) as JSON).data.duplicate()
	data.merge((load(SHELL_GRIPS) as JSON).data)
	for id in data:
		var out := {}
		for which in data[id]:
			if not data[id][which] is Dictionary:
				continue
			var w: Array = data[id][which]["wrist"]          # 3 rows of 4
			var t := Transform3D(Basis(Vector3(w[0], w[4], w[8]), Vector3(w[1], w[5], w[9]), Vector3(w[2], w[6], w[10])).orthonormalized(),
				Vector3(w[3], w[7], w[11]))
			var fingers := {}
			for b in data[id][which]["fingers"]:
				var q: Array = data[id][which]["fingers"][b]
				fingers[b] = Quaternion(q[0], q[1], q[2], q[3]).normalized()
			out[which] = {"wrist": t, "fingers": fingers}
		_grips[id] = out
		if id == "knife":
			out["L"] = _other_hand(out["R"])
		if data[id].has("mag_len"):
			_mag_length[id] = float(data[id]["mag_len"])


## The knife in the left hand, blade out of the bottom of the fist: exactly the right hand's grip,
## mirrored end for end along the handle. Left bones are mirrored too, except that their z runs the other way.
static func _other_hand(right: Dictionary) -> Dictionary:
	var w: Transform3D = right["wrist"]
	var flip := Basis.from_scale(Vector3(1, 1, -1))
	var fingers := {}
	for b: String in right["fingers"]:
		var q: Quaternion = right["fingers"][b]
		fingers[b.trim_suffix(".R") + ".L"] = Quaternion(-q.x, -q.y, q.z, q.w)
	# the forefinger and thumb rested on the guard; at this end they close round the handle
	for joint in ["1", "2", "3"]:
		fingers["finger2-%s.L" % joint] = fingers["finger3-%s.L" % joint]
		fingers["finger1-%s.L" % joint] = (fingers["finger1-%s.L" % joint] as Quaternion) * Quaternion.from_euler(THUMB_CLOSES[joint])
	return {"wrist": Transform3D(flip * w.basis * flip, Vector3(w.origin.x, w.origin.y, 2.0 * KnifeMoves.HANDLE - w.origin.z)), "fingers": fingers}


## Halfway between two poses. `open` relaxes the fingers on the way (0..1).
static func blend(a: Dictionary, b: Dictionary, k: float, open := 0.0) -> Dictionary:
	var ta: Transform3D = a["wrist"]
	var tb: Transform3D = b["wrist"]
	var fingers := {}
	for n in a["fingers"]:
		var q: Quaternion = (a["fingers"][n] as Quaternion).slerp(b["fingers"].get(n, a["fingers"][n]), k)
		fingers[n] = q.slerp(Quaternion.IDENTITY, open)
	return {"wrist": ta.interpolate_with(tb, k), "fingers": fingers}


## Everything about one arm that never changes, looked up once.
static func bind(skel: Skeleton3D, side: String) -> Dictionary:
	var ids: Array[int] = []
	var rests: Array[Transform3D] = []
	for n in ARM:
		var i := skel.find_bone("%s.%s" % [n, side])
		ids.append(i)
		rests.append(skel.get_bone_global_rest(i))
	var up := (rests[2].origin - rests[0].origin)
	var fore := (rests[4].origin - rests[2].origin)
	var fingers := {}
	for i in skel.get_bone_count():
		var n := skel.get_bone_name(i)
		if n.begins_with("finger") and n.ends_with("." + side):
			fingers[n] = i
	return {"ids": ids, "rests": rests, "fingers": fingers, "l_up": up.length(), "l_fore": fore.length(),
		"up_frame": _frame(up, up.cross(fore)), "fore_frame": _frame(fore, up.cross(fore))}


static func _frame(along: Vector3, hinge: Vector3) -> Basis:
	var y := along.normalized()
	var x := (hinge - y * hinge.dot(y)).normalized()
	return Basis(x, y, x.cross(y))


## Longest reach of an arm, a little short of dead straight.
static func reach(arm: Dictionary) -> float:
	return (arm["l_up"] + arm["l_fore"]) * 0.985


## Put the wrist at `wrist` (skeleton space). The elbow points towards `pole`.
## With `slide_shoulder` (your own arms, whose shoulders are never seen) the shoulder comes along when the
## target is out of reach, and the elbow swings in behind the hand so the wrist never bends too sharply.
static func solve(skel: Skeleton3D, arm: Dictionary, shoulder: Vector3, wrist: Transform3D, pole: Vector3, slide_shoulder := false) -> void:
	var ids: Array[int] = arm["ids"]
	var rests: Array[Transform3D] = arm["rests"]
	var a: float = arm["l_up"]
	var b: float = arm["l_fore"]
	var to := wrist.origin - shoulder
	var most := reach(arm)
	if slide_shoulder and to.length() > most:
		shoulder = wrist.origin - to.normalized() * most
		to = wrist.origin - shoulder
	var d := clampf(to.length(), absf(a - b) + 0.01, most)
	var u := to.normalized()
	var side := (pole - u * pole.dot(u)).normalized()
	var ca := clampf((a * a + d * d - b * b) / (2.0 * a * d), -1.0, 1.0)
	var elbow := shoulder + (u * ca + side * sqrt(1.0 - ca * ca)) * a
	var end := shoulder + u * d
	var up := elbow - shoulder
	var fore := end - elbow
	var hand_turn := wrist.basis * rests[4].basis.inverse()
	var bent := hand_turn * (rests[4].origin - rests[2].origin)
	if slide_shoulder:
		var hand := bent.normalized()
		var angle := hand.angle_to(fore)
		if angle > WRIST_MOST:
			fore = hand.slerp(fore.normalized(), WRIST_MOST / angle) * fore.length()
			elbow = end - fore
			shoulder = elbow - up
	var hinge := up.cross(fore)
	var r_up: Basis = _frame(up, hinge) * (arm["up_frame"] as Basis).inverse()
	var r_fore: Basis = _frame(fore, hinge) * (arm["fore_frame"] as Basis).inverse()
	# the forearm twists gradually towards the hand, like a real one, instead of all at the wrist
	var twisted := Basis(Quaternion(bent.normalized(), fore.normalized())) * hand_turn
	var q0 := r_fore.get_rotation_quaternion()
	var q1 := twisted.get_rotation_quaternion()
	var r0 := Basis(q0.slerp(q1, 0.2))
	var r1 := Basis(q0.slerp(q1, 0.65))
	var mid_up := (rests[1].origin - rests[0].origin).length() / a
	var mid_fore := (rests[3].origin - rests[2].origin).length() / b
	skel.set_bone_global_pose(ids[0], Transform3D(r_up * rests[0].basis, shoulder))
	skel.set_bone_global_pose(ids[1], Transform3D(r_up * rests[1].basis, shoulder + up * mid_up))
	skel.set_bone_global_pose(ids[2], Transform3D(r0 * rests[2].basis, elbow))
	skel.set_bone_global_pose(ids[3], Transform3D(r1 * rests[3].basis, elbow + fore * mid_fore))
	skel.set_bone_global_pose(ids[4], Transform3D(wrist.basis, end))


static func set_fingers(skel: Skeleton3D, arm: Dictionary, fingers: Dictionary) -> void:
	for n in fingers:
		var i: int = arm["fingers"].get(n, -1)
		if i >= 0:
			skel.set_bone_pose_rotation(i, skel.get_bone_rest(i).basis.get_rotation_quaternion() * (fingers[n] as Quaternion))
