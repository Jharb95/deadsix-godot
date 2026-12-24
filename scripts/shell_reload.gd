class_name ShellReload
## The M870's reload: one shell at a time, the way a real Remington 870 is loaded.
##
## Shot empty: the pump comes back, the first shell is dropped in at the side and the pump shuts on it.
## Every other shell goes in underneath: the hand fetches it from the belt, its nose lifts the flap
## (the "lifter") and the thumb pushes it into the tube until it clicks.
##
## How far along it is, is one number: the step (below) plus 0..1 through that step. Player counts it
## up, sends it to teammates, and everyone draws the same picture from it (see ReloadMoves).
## The two TUBE steps are the same; they take turns so you can tell one shell from the next.

enum {OPEN, PORT, CLOSE, REACH, TUBE_A, TUBE_B, FINISH, SETTLE}

## Seconds for each step.
const TIME := [0.31, 1.01, 0.44, 0.21, 0.65, 0.65, 0.39, 0.36]
## When, within a step, the shell is in the gun and counts.
const PORT_IN := 0.76
const TUBE_IN := 0.86
## The pump is racked this far, in metres (the same as after a shot).
const PUMP := 0.075
const HURRY := 1.6                 # the last step is this much faster when you want to shoot

const SHELL := 0.058               # length of a shell, in metres
const LIFTER_AT := Vector3(0, -0.039, -0.021)      # the flap's hinge, in the gun's space
const LIFTER_UP := 0.30            # how far it swings up, in radians

# Where the shell is on its way into the tube, passing in front of the trigger guard: [when, place in the gun's space, nose up in degrees]
const TUBE_PATH := [
	[0.48, Vector3(-0.095, -0.165, -0.085), 24.0],
	[0.59, Vector3(-0.045, -0.108, -0.100), 30.0],
	[0.69, Vector3(-0.012, -0.074, -0.090), 32.0],
	[0.77, Vector3(0.0, -0.050, -0.088), 20.0],
	[TUBE_IN, Vector3(0.0, -0.036, -0.108), 2.0],
]
const TUBE_FETCH := 0.36           # hand is at the belt
const TUBE_DEEP := Vector3(0, -0.027, -0.185)      # out of sight inside the tube
const AWAY := Vector3(-0.045, -0.080, -0.010)       # from its last push, the hand drops down and away this far

# and over the top into the open side
const PORT_FETCH := 0.33
const PORT_PATH := [
	[0.57, Vector3(-0.020, 0.095, -0.062), 0.0],
	[0.68, Vector3(0.034, 0.050, -0.070), 0.0],
	[PORT_IN, Vector3(0.019, 0.006, -0.072), 0.0],
]
const IN_PORT := Vector3(0.008, 0.0, -0.074)
const PORT_AWAY := Vector3(-0.050, 0.085, -0.050)


static func step(t: float) -> int:
	return clampi(int(t), OPEN, SETTLE)


static func uses(gun_id: String) -> bool:
	return WeaponData.get_stats(gun_id).get("shells", false)


## Seconds to load `n` shells.
static func seconds(n: int, empty: bool) -> float:
	if not empty:
		return TIME[REACH] + TIME[TUBE_A] * n + TIME[FINISH]
	var first: float = TIME[OPEN] + TIME[PORT] + TIME[CLOSE]
	return first + (TIME[SETTLE] if n <= 1 else TIME[REACH] + TIME[TUBE_A] * (n - 1) + TIME[FINISH])


## Move along by delta seconds. missing: how many shells are still to go in.
## Returns the new number, or -1 when the reload is over. Never skips a step.
## hurry: load only the shell that's in the hand, if there is one.
static func advance(t: float, delta: float, missing: int, hurry := false) -> float:
	var s := step(t)
	if (s == PORT and t < PORT + PORT_IN) or (s >= TUBE_A and s <= TUBE_B and t < s + TUBE_IN):
		missing -= 1            # the one in the hand will be in by the end of this step
	var more := missing > 0 and not hurry
	var speed := HURRY if hurry and s >= FINISH else 1.0
	var p := t - s + delta * speed / float(TIME[s])
	if p < 1.0:
		return s + p
	match s:
		OPEN: s = PORT
		PORT: s = CLOSE
		CLOSE: s = REACH if more else SETTLE
		REACH: s = TUBE_A if more else FINISH
		TUBE_A: s = TUBE_B if more else FINISH
		TUBE_B: s = TUBE_A if more else FINISH
		_: return -1.0
	return float(s) + minf((p - 1.0) * 0.5, 0.05)


## Has a shell just gone in, between these two moments?
static func went_in(before: float, now: float) -> bool:
	var s := step(before)
	if s != PORT and s != TUBE_A and s != TUBE_B:
		return false
	var at := s + (PORT_IN if s == PORT else TUBE_IN)
	return before < at and (now >= at or now < 0.0 or step(now) != s)


## How the gun is tipped: x = belly towards you (loading the tube), y = its open side towards you.
static func lean(t: float) -> Vector2:
	match step(t):
		OPEN, PORT, CLOSE: return Vector2(0, 1)
		REACH, TUBE_A, TUBE_B: return Vector2(1, 0)
	return Vector2.ZERO


## The gun gives a little each time something is pushed into it. x: up, y: back towards you, in metres.
static func bump(t: float) -> Vector2:
	var p := t - step(t)
	var hit := func(at: float, long: float) -> float: return sin(clampf((p - at) / long, 0.0, 1.0) * PI)
	match step(t):
		OPEN: return Vector2(0, 0.012 * hit.call(0.35, 0.6))
		PORT: return Vector2(-0.005 * hit.call(PORT_IN - 0.03, 0.18), 0)
		CLOSE: return Vector2(0, -0.012 * hit.call(0.62, 0.38))
		TUBE_A: return Vector2(0.006, -0.008) * hit.call(0.68, 0.26)
		TUBE_B: return Vector2(0.005, -0.009) * hit.call(0.67, 0.28)
	return Vector2.ZERO


## Fills in ReloadMoves.at(): the left hand, the shell, the pump and the flap at moment t.
static func pose(out: Dictionary, hold: Dictionary, t: float, pouch: Vector3) -> void:
	var s := step(t)
	var p := clampf(t - s, 0.0, 1.0)
	var tube := ArmIK.grip("shell", "L_tube")
	var push := ArmIK.grip("shell", "L_push")
	var over := ArmIK.grip("shell", "L_port")
	var back := ReloadMoves.shift(hold, Vector3(0, 0, PUMP))
	var last := _held(TUBE_PATH[-1], tube)
	var under := Transform3D(last.basis, last.origin + AWAY)
	var above := _held([0, PORT_AWAY, 0.0], over)
	var pump := 0.0
	var shell = null
	var left := hold
	match s:
		OPEN:
			pump = smoothstep(0.15, 0.85, p)
			left = ReloadMoves.shift(hold, Vector3(0, 0, PUMP * pump))
		PORT:
			pump = 1.0
			var keys := [[-0.2, back["wrist"]], [0.0, back["wrist"]], [PORT_FETCH, _at_pouch(pouch, over, 0.0)]]
			for k in PORT_PATH:
				keys.append([k[0], _held(k, over)])
			keys.append_array([[1.0, above], [1.2, above]])
			var wrist := _along(keys, p)
			left = {"wrist": wrist, "fingers": _fingers(back, over, smoothstep(0.05, PORT_FETCH, p), 0.7)}
			left["fingers"] = _open(left["fingers"], smoothstep(PORT_IN - 0.03, PORT_IN + 0.08, p) * 0.5)
			if p > PORT_FETCH and p < PORT_IN:
				shell = wrist * (over["wrist"] as Transform3D).affine_inverse()
			elif p >= PORT_IN:
				var fall := smoothstep(PORT_IN, PORT_IN + 0.10, p)
				shell = Transform3D(Basis.IDENTITY, (PORT_PATH[-1][1] as Vector3).lerp(IN_PORT, fall))
		CLOSE:
			var shut := smoothstep(0.58, 0.86, p)
			pump = 1.0 - shut
			var get := smoothstep(0.0, 0.52, p)
			left = {"wrist": _along([[-0.3, above], [0.0, above], [0.52, back["wrist"]], [0.8, back["wrist"]]], minf(p, 0.52)),
				"fingers": _open(_fingers(over, back, get, 0.6), 0.5 * (1.0 - get))}
			left = ReloadMoves.shift(left, Vector3(0, 0, -PUMP * shut))
			if shut < 0.95:
				shell = Transform3D(Basis.IDENTITY, IN_PORT + Vector3(-0.008, 0, -0.095) * shut)      # the bolt takes it along
		REACH:
			left = {"wrist": _along([[-0.5, hold["wrist"]], [0.0, hold["wrist"]], [1.0, under], [1.7, _at_pouch(pouch, tube, 20.0)]], p),
				"fingers": _open(_fingers(hold, tube, p, 0.0), 0.5 * smoothstep(0.0, 0.5, p))}
		TUBE_A, TUBE_B:
			var belt := _at_pouch(pouch, tube, 20.0)
			var keys := [[TUBE_IN - 1.0, last], [0.0, under], [TUBE_FETCH, belt]]
			for k in TUBE_PATH:
				keys.append([k[0], _held(k, tube)])
			keys.append_array([[1.0, under], [1.0 + TUBE_FETCH, belt]])
			var wrist := _along(keys, p)
			var thumb := smoothstep(0.70, TUBE_IN, p) * (1.0 - smoothstep(TUBE_IN + 0.03, 1.0, p))
			var closed := smoothstep(TUBE_FETCH - 0.12, TUBE_FETCH, p) * (1.0 - smoothstep(TUBE_IN - 0.02, 1.0, p))
			left = {"wrist": wrist, "fingers": _open(_fingers(tube, push, thumb, 0.0), 0.5 * (1.0 - closed))}
			var gone := smoothstep(0.76, TUBE_IN + 0.02, p)
			if p > TUBE_FETCH and gone < 1.0:
				var held := wrist * (tube["wrist"] as Transform3D).affine_inverse()
				shell = held.interpolate_with(Transform3D(Basis.IDENTITY, TUBE_DEEP), gone)
			out["lifter"] = LIFTER_UP * smoothstep(0.62, 0.72, p) * (1.0 - smoothstep(0.90, 0.98, p))
		FINISH:
			var k := smoothstep(0.0, 0.85, p)
			left = {"wrist": _along([[-0.3, last], [0.0, under], [0.85, hold["wrist"]], [1.1, hold["wrist"]]], minf(p, 0.85)),
				"fingers": _open(_fingers(tube, hold, k, 0.0), 0.5 * (1.0 - k))}
	# whoever draws this moves the hand along with the pump; here it only does that while it holds it
	out["left"] = ReloadMoves.shift(left, Vector3(0, 0, -PUMP * pump))
	out["pump"] = pump
	out["shell"] = shell


## The wrist when the shell in the hand is at this key of a path.
static func _held(key: Array, grip: Dictionary) -> Transform3D:
	return Transform3D(Basis(Vector3.RIGHT, deg_to_rad(key[2])), key[1]) * (grip["wrist"] as Transform3D)


static func _at_pouch(pouch: Vector3, grip: Dictionary, nose_up: float) -> Transform3D:
	return Transform3D(Basis(Vector3.RIGHT, deg_to_rad(nose_up)) * (grip["wrist"] as Transform3D).basis, pouch)


## A smooth way through [[when, wrist], ...] that doesn't stop at each one. The first and last only
## say how fast to come in and go out.
static func _along(keys: Array, t: float) -> Transform3D:
	var i := 1
	while i < keys.size() - 3 and t > keys[i + 1][0]:
		i += 1
	var a: Transform3D = keys[i][1]
	var b: Transform3D = keys[i + 1][1]
	var span: float = keys[i + 1][0] - keys[i][0]
	var k := clampf((t - keys[i][0]) / span, 0.0, 1.0)
	var at := a.origin.cubic_interpolate_in_time(b.origin, (keys[i - 1][1] as Transform3D).origin, (keys[i + 2][1] as Transform3D).origin, k,
		span, keys[i - 1][0] - keys[i][0], keys[i + 2][0] - keys[i][0])
	return Transform3D(Basis(a.basis.get_rotation_quaternion().slerp(b.basis.get_rotation_quaternion(), k)), at)


static func _fingers(a: Dictionary, b: Dictionary, k: float, open: float) -> Dictionary:
	return ArmIK.blend(a, b, k, open * sin(k * PI))["fingers"]


static func _open(fingers: Dictionary, by: float) -> Dictionary:
	var out := {}
	for n in fingers:
		out[n] = (fingers[n] as Quaternion).slerp(Quaternion.IDENTITY, by)
	return out


## Where the flap goes when it's turned up by this much.
static func lifter(turn: float) -> Transform3D:
	return Transform3D(Basis.IDENTITY, LIFTER_AT) * Transform3D(Basis(Vector3.RIGHT, turn), Vector3.ZERO) * Transform3D(Basis.IDENTITY, -LIFTER_AT)


## A 12 gauge shell, nose along -Z, its middle at the origin: ribbed red plastic with a folded
## nose, a brass head with its rim, and the primer.
static func make_shell() -> Node3D:
	var root := Node3D.new()
	var half := SHELL * 0.5
	# [from the nose, to, radius at each end, colour, metal, roughness]
	for part in [[0.0, 0.003, 0.0086, 0.0101, Color(0.42, 0.03, 0.03), 0.0, 0.45],
			[0.003, 0.043, 0.0101, 0.0102, Color(0.50, 0.035, 0.03), 0.0, 0.38],
			[0.043, 0.0568, 0.0104, 0.0104, Color(0.80, 0.60, 0.27), 1.0, 0.30],
			[0.0568, 0.058, 0.0111, 0.0111, Color(0.80, 0.60, 0.27), 1.0, 0.30],
			[0.0579, 0.0582, 0.0029, 0.0029, Color(0.62, 0.55, 0.45), 1.0, 0.35],
			[-0.0002, 0.0001, 0.0030, 0.0030, Color(0.16, 0.01, 0.01), 0.0, 0.7]]:
		var m := CylinderMesh.new()
		m.height = part[1] - part[0]
		m.top_radius = part[2]
		m.bottom_radius = part[3]
		m.radial_segments = 28
		m.rings = 1
		var mat := StandardMaterial3D.new()
		mat.albedo_color = part[4]
		mat.metallic = part[5]
		mat.roughness = part[6]
		var mi := MeshInstance3D.new()
		mi.mesh = m
		mi.material_override = mat
		mi.rotation.x = -PI / 2.0          # the cylinder's top is the nose
		mi.position.z = (part[0] + part[1]) * 0.5 - half
		root.add_child(mi)
	return root
