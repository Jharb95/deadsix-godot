extends SceneTree
## Dev tool: how the left hand holds a shotgun shell. Bends the fingers until their tips touch the shell
## where they should, and writes the poses to assets/characters/shell_grips.json (the wrist is in the
## shell's own space: nose along -Z, middle at the origin). shell_reload.gd uses them.
##   godot --headless --path . --script res://tools/soldier/shell_hand.gd
##
## dir: which way the fingers point.  palm: which way the palm faces.
## thumb: where the tip of the thumb goes, in the shell's space.
## tips: how far along the shell the index, middle, ring finger tips touch it (- = towards the nose).
## A finger with no place on the shell stays nearly straight, which keeps it clear of the trigger guard.
const POSES := {
	# under the gun: the shell lies on the fingers with the thumb behind the brass
	"L_tube": {"dir": Vector3(0.62, 0.30, -0.72), "palm": Vector3(-0.62, 0.78, 0.0), "thumb": Vector3(-0.006, 0.004, 0.037), "tips": [-0.012, 0.006]},
	# over the top of the gun: pinched between the thumb and the fingertips, along the barrel
	"L_port": {"dir": Vector3(0.80, -0.55, -0.25), "palm": Vector3(-0.50, -0.86, 0.10), "thumb": Vector3(-0.0175, -0.004, 0.014), "tips": [0.006, -0.012, -0.026]},
}
## The same hand after the thumb has pushed the shell on ahead.
const PUSH_THUMB := Vector3(-0.002, 0.006, -0.012)
const TOUCH := 0.0190              # shell + glove, from the shell's middle line to the finger bone

var _skel: Skeleton3D
var _f: Vector3                    # hand axes at rest: along the fingers, towards the index finger, out of the palm
var _k: Vector3
var _p: Vector3
var _wrist: Transform3D
var _knuckles: Vector3


func _rest(n: String) -> Transform3D:
	return _skel.get_bone_global_rest(_skel.find_bone(n + ".L"))


## Rotations of one finger's three joints. a: [sideways, curl, curl, curl] in degrees.
func _joints(i: int, a: Array) -> Array:
	var out := []
	for j in 3:
		var here := _rest("finger%d-%d" % [i, j + 1])
		var tip := (_rest("finger%d-%d" % [i, j + 2]).origin - here.origin) if j < 2 else (here.origin - _rest("finger%d-2" % i).origin)
		tip = tip.normalized()
		var closes := (_p * 0.75 - _k * 0.65).normalized() if i == 1 else _p
		var inv := here.basis.orthonormalized().inverse()
		var q := Quaternion((inv * tip.cross(closes)).normalized(), deg_to_rad(a[j + 1]))
		if j == 0:
			var side := closes if i > 1 else tip.cross(closes).cross(tip).normalized()
			q = Quaternion((inv * side).normalized(), deg_to_rad(a[0])) * q
		out.append(q)
	return out


## Where the pad of that finger ends up, with the hand at rest.
func _tip(i: int, a: Array) -> Vector3:
	var q := _joints(i, a)
	var g := _rest("finger%d-1" % i)
	var g2 := _rest("finger%d-2" % i)
	var g3 := _rest("finger%d-3" % i)
	var end := g3.origin + (g3.origin - g2.origin) * 0.80
	var m := Transform3D(g.basis * Basis(q[0] as Quaternion), g.origin)
	m = m * (g.affine_inverse() * g2) * Transform3D(Basis(q[1] as Quaternion), Vector3.ZERO)
	m = m * (g2.affine_inverse() * g3) * Transform3D(Basis(q[2] as Quaternion), Vector3.ZERO)
	return m * (g3.affine_inverse() * end)


## Bends one finger so that cost(tip) is smallest. Returns [cost, angles].
func _bend(i: int, cost: Callable) -> Array:
	var most := [45.0, 60.0, 60.0, 50.0] if i == 1 else [14.0, 70.0, 80.0, 50.0]
	var a := [0.0, 25.0, 25.0, 18.0]
	var best: float = cost.call(_tip(i, a), a)
	var by := 16.0
	while by > 0.8:
		var better := false
		for j in 4:
			for s in [-by, by]:
				var b := a.duplicate()
				b[j] = clampf(b[j] + s, -most[0] if j == 0 else (-15.0 if i == 1 else 0.0), most[j])
				var c: float = cost.call(_tip(i, b), b)
				if c < best:
					best = c
					a = b
					better = true
		if not better:
			by *= 0.5
	return [best, a]


func _effort(a: Array) -> float:           # a relaxed hand curls evenly
	return 1e-8 * (absf(a[0]) * 4.0 + absf(a[2] - a[1]) + absf(a[3] - a[2] * 0.7)) * 10.0


func _init() -> void:
	var scene: Node3D = (load("res://assets/characters/fp_arms.gltf") as PackedScene).instantiate()
	_skel = scene.find_child("Skeleton3D", true, false) as Skeleton3D
	_wrist = _rest("wrist")
	_knuckles = (_rest("finger2-1").origin + _rest("finger5-1").origin) * 0.5
	_f = (_knuckles - _wrist.origin).normalized()
	_k = (_rest("finger2-1").origin - _rest("finger5-1").origin).normalized()
	_p = (-_k).cross(_f)
	_p = (_p - _f * _p.dot(_f)).normalized()
	_k = (_k - _f * _k.dot(_f)).normalized()
	var made := {}
	for id in POSES:
		var o: Dictionary = POSES[id]
		var tf := (o["dir"] as Vector3).normalized()
		var tp := o["palm"] as Vector3
		tp = (tp - tf * tp.dot(tf)).normalized()
		var turn := Basis(tf, tf.cross(tp) * signf(_f.cross(_p).dot(_k)), tp) * Basis(_f, _k, _p).inverse()
		# try the shell in different places in the hand, keep the one all the fingers can reach
		var best := INF
		var at := Vector3.ZERO
		var angles := []
		for x in range(20, 85, 8):
			for y in range(-24, 57, 8):
				for z in range(18, 83, 8):
					var middle := _knuckles + _f * x * 0.001 + _k * y * 0.001 + _p * z * 0.001
					var r := _fit(o, turn, middle)
					if r[0] < best:
						best = r[0]
						at = middle
						angles = r[1]
		print("%s: worst total miss %.1f mm, shell at %s, angles %s" % [id, sqrt(best) * 1000.0,
			(Vector3((at - _knuckles).dot(_f), (at - _knuckles).dot(_k), (at - _knuckles).dot(_p)) * 1000.0).round(), angles])
		made[id] = _write(turn, at, angles)
		if id == "L_tube":
			var pushed := angles.duplicate()
			pushed[0] = _thumb(turn, at, PUSH_THUMB)[1]
			made["L_push"] = _write(turn, at, pushed)
	var file := FileAccess.open("res://assets/characters/shell_grips.json", FileAccess.WRITE)
	file.store_string(JSON.stringify({"shell": made}, "\t", true) + "\n")
	file.close()
	print("wrote the shell grips")
	scene.free()
	quit()


func _thumb(turn: Basis, at: Vector3, to: Vector3) -> Array:
	return _bend(1, func(tip: Vector3, a: Array) -> float: return (turn * (tip - at)).distance_squared_to(to) + _effort(a))


func _fit(o: Dictionary, turn: Basis, at: Vector3) -> Array:
	var thumb := _thumb(turn, at, o["thumb"])
	var total: float = thumb[0]
	var angles := [thumb[1]]
	var over := (turn * _f) * Vector3(1, 1, 0)          # the fingertips are on the far side of the shell
	over = over.normalized()
	for i in (o["tips"] as Array).size():
		var along: float = o["tips"][i]
		var r := _bend(i + 2, func(tip: Vector3, a: Array) -> float:
			var q := turn * (tip - at)
			var flat := Vector3(q.x, q.y, 0)
			var wrong := maxf(0.0, 0.6 - flat.normalized().dot(over)) * 0.02
			return pow(flat.length() - TOUCH, 2) + pow(q.z - along, 2) + wrong * wrong + _effort(a))
		total += r[0]
		angles.append(r[1])
	if angles.size() == 3:
		angles.append([0.0, 8.0, 10.0, 8.0])
	angles.append([0.0, minf(angles[3][1] + 8.0, 70.0), angles[3][2], angles[3][3]])
	return [total, angles]


func _write(turn: Basis, at: Vector3, angles: Array) -> Dictionary:
	var w := Transform3D(turn * _wrist.basis, turn * (_wrist.origin - at))
	var fingers := {}
	for i in 5:
		var q := _joints(i + 1, angles[i])
		for j in 3:
			var v: Quaternion = q[j]
			fingers["finger%d-%d.L" % [i + 1, j + 1]] = [snappedf(v.x, 0.0001), snappedf(v.y, 0.0001), snappedf(v.z, 0.0001), snappedf(v.w, 0.0001)]
	var rows := []
	for r in 3:
		rows.append_array([snappedf(w.basis.x[r], 0.00001), snappedf(w.basis.y[r], 0.00001), snappedf(w.basis.z[r], 0.00001), snappedf(w.origin[r], 0.00001)])
	return {"wrist": rows, "fingers": fingers}
