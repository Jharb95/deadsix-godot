class_name RecoilSpring
extends RefCounted
## A damped spring: hit it and it jumps away, then swings back and settles, like a heavy gun
## against a shoulder. Shots that come before it has settled add up.

const STEP := 1.0 / 240.0       # small fixed steps, so it moves the same at any frame rate

var value := 0.0
var speed := 0.0

var _stiffness: float
var _damping: float
var _per_hit: float
var _left := 0.0


## swings: how fast it is, in swings a second.
## damping: 1 creeps back without overshooting, lower bounces more.
func _init(swings: float, damping: float) -> void:
	var w := TAU * swings
	_stiffness = w * w
	_damping = 2.0 * damping * w
	# the speed that makes one hit peak at exactly the asked amount
	var root := sqrt(1.0 - damping * damping)
	_per_hit = w * exp(damping / root * atan(root / damping))


## Knock it so that a single hit from rest peaks at `amount`.
func hit(amount: float) -> void:
	speed += amount * _per_hit


func update(delta: float) -> void:
	_left = minf(_left + delta, 0.25)
	while _left >= STEP:
		_left -= STEP
		speed -= (value * _stiffness + speed * _damping) * STEP
		value += speed * STEP
