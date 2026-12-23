class_name KnifeMoves
## The two knife attacks, in seconds. Used in first person (player.gd) and by the soldiers other
## players see (soldier_body.gd).
##
## The gun stays in the right hand and drops low. The left hand holds the knife with the blade out
## of the bottom of the fist. Miss, and it's a slash from left to right. Hit, and it's a stab that
## stays in for a moment and is torn out to the right.
##
## Studied frame by frame from Call of Duty zombies footage: the blade crosses the screen in about a
## tenth of a second, then slows down but never stands still until it's off the screen.

const SLASH := 0.60             # how long each one takes, until you can shoot again
const STAB := 0.75
const HIT := 0.13               # when the blade is in: blood, sound, damage
const AGAIN := 0.55             # the next attack can start this long after the last

## Each row: time, where the fist is, which way the blade points, which way the forearm points
## (elbow to hand). Seen from the eyes: x right, y up, -z forward, in metres. A smooth curve runs
## through them, so the hand has no stops or corners.
const SLASH_KEYS := [
	[0.00, Vector3(-0.30, -0.36, -0.30), Vector3(-0.90, 0.10, -0.40), Vector3(0.60, 0.45, -0.65)],
	[0.09, Vector3(-0.42, -0.15, -0.35), Vector3(-0.95, 0.10, -0.25), Vector3(0.65, 0.40, -0.65)],      # wound up, off the left edge
	[0.15, Vector3(-0.19, -0.06, -0.42), Vector3(-0.95, 0.20, -0.30), Vector3(0.75, 0.30, -0.60)],
	[0.19, Vector3(0.01, -0.065, -0.45), Vector3(-0.80, 0.42, -0.42), Vector3(0.88, 0.20, -0.45)],      # fastest here
	[0.24, Vector3(0.18, -0.09, -0.44), Vector3(-0.62, 0.62, -0.48), Vector3(0.94, 0.10, -0.35)],
	[0.32, Vector3(0.32, -0.17, -0.40), Vector3(-0.50, 0.76, -0.42), Vector3(0.95, 0.05, -0.30)],
	[0.43, Vector3(0.38, -0.38, -0.34), Vector3(-0.45, 0.82, -0.35), Vector3(0.95, 0.00, -0.30)],       # sinks off the screen
	[0.60, Vector3(0.20, -0.52, -0.30), Vector3(-0.45, 0.82, -0.35), Vector3(0.90, 0.10, -0.40)],
]
const STAB_KEYS := [
	[0.00, Vector3(-0.02, -0.38, -0.28), Vector3(-0.65, 0.50, -0.60), Vector3(0.85, 0.35, -0.40)],
	[0.07, Vector3(0.20, -0.19, -0.32), Vector3(-0.60, 0.50, -0.62), Vector3(0.94, 0.18, -0.30)],       # drawn back on the right
	[0.13, Vector3(0.07, -0.045, -0.50), Vector3(-0.30, -0.12, -0.94), Vector3(0.90, 0.28, -0.33)],     # in
	[0.19, Vector3(0.035, -0.035, -0.525), Vector3(-0.28, -0.22, -0.93), Vector3(0.88, 0.30, -0.36)],
	[0.36, Vector3(0.075, -0.005, -0.50), Vector3(-0.36, -0.14, -0.92), Vector3(0.90, 0.30, -0.30)],    # held, still drifting
	[0.44, Vector3(0.19, 0.035, -0.44), Vector3(-0.75, 0.10, -0.65), Vector3(0.93, 0.28, -0.20)],       # torn out
	[0.52, Vector3(0.35, 0.00, -0.39), Vector3(-0.90, 0.22, -0.38), Vector3(0.96, 0.20, -0.20)],
	[0.61, Vector3(0.42, -0.20, -0.34), Vector3(-0.80, 0.50, -0.35), Vector3(0.96, 0.08, -0.25)],
	[0.75, Vector3(0.22, -0.50, -0.30), Vector3(-0.60, 0.70, -0.40), Vector3(0.90, 0.10, -0.40)],
]

const HANDLE := 0.051           # the middle of the handle, in the knife's own space (0, 0, HANDLE)
const FOREARM := Vector3(0.0969, -0.799, 0.5935)        # elbow to hand in the knife's space, with a straight wrist


static func length(stab: bool) -> float:
	return STAB if stab else SLASH


## Where the knife is, seen from the eyes. t: 0..1 through the attack.
static func at(t: float, stab: bool) -> Transform3D:
	var keys: Array = STAB_KEYS if stab else SLASH_KEYS
	var sec := clampf(t, 0.0, 1.0) * length(stab)
	var i := 0
	while i < keys.size() - 2 and sec > keys[i + 1][0]:
		i += 1
	var a: Array = keys[i]
	var b: Array = keys[i + 1]
	var before: Array = keys[maxi(i - 1, 0)]
	var after: Array = keys[mini(i + 2, keys.size() - 1)]
	var span: float = b[0] - a[0]
	var k: float = (sec - a[0]) / span
	var fist := _curve(before, a, b, after, 1, k, span)
	var turn := _facing(_curve(before, a, b, after, 2, k, span), _curve(before, a, b, after, 3, k, span))
	return Transform3D(turn, fist - turn * Vector3(0, 0, HANDLE))


## How far the left hand has gone from the gun to the knife, 0..1.
static func in_hand(t: float, stab: bool) -> float:
	var sec := t * length(stab)
	return smoothstep(0.0, _drawn(stab), sec) * (1.0 - smoothstep(_gone(stab), length(stab), sec))


## The knife is only there while the hand is all the way on it. Both ends are off the screen.
static func seen(t: float, stab: bool) -> bool:
	var sec := t * length(stab)
	return sec >= _drawn(stab) * 0.7 and sec <= _gone(stab) + 0.03


## How far the gun is lowered out of the way, 0..1.
static func gun_away(t: float, stab: bool) -> float:
	var sec := t * length(stab)
	return smoothstep(0.0, 0.10, sec) * (1.0 - smoothstep(_gone(stab) - 0.08, length(stab), sec))


static func _drawn(stab: bool) -> float:
	return 0.06 if stab else 0.09


static func _gone(stab: bool) -> float:
	return 0.61 if stab else 0.43


## A cubic through a and b that leaves each at the speed it arrives with.
static func _curve(before: Array, a: Array, b: Array, after: Array, what: int, k: float, span: float) -> Vector3:
	var out: Vector3 = _speed(before, a, b, what) * span
	var into: Vector3 = _speed(a, b, after, what) * span
	var k2 := k * k
	var k3 := k2 * k
	return (a[what] as Vector3) * (2.0 * k3 - 3.0 * k2 + 1.0) + out * (k3 - 2.0 * k2 + k) \
		+ (b[what] as Vector3) * (3.0 * k2 - 2.0 * k3) + into * (k3 - k2)


## The speed at `b`: between the speeds on either side, closer to the one of the shorter step.
static func _speed(a: Array, b: Array, c: Array, what: int) -> Vector3:
	var t0: float = b[0] - a[0]
	var t1: float = c[0] - b[0]
	if t0 <= 0.0:
		return ((c[what] as Vector3) - (b[what] as Vector3)) / t1
	if t1 <= 0.0:
		return ((b[what] as Vector3) - (a[what] as Vector3)) / t0
	var v0 := ((b[what] as Vector3) - (a[what] as Vector3)) / t0
	var v1 := ((c[what] as Vector3) - (b[what] as Vector3)) / t1
	return (v0 * t1 + v1 * t0) / (t0 + t1)


## Turns the knife so the blade points along `blade`, rolled so the wrist comes out as straight as it can.
static func _facing(blade: Vector3, forearm: Vector3) -> Basis:
	return _frame(blade, forearm) * _frame(Vector3.FORWARD, FOREARM).inverse()


static func _frame(blade: Vector3, forearm: Vector3) -> Basis:
	var z := -blade.normalized()
	var y := (forearm - z * forearm.dot(z)).normalized()
	return Basis(y.cross(z), y, z)
