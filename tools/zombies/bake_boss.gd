extends "res://tools/zombies/bake_swipes.gd"
## Makes the boss's attacks (boss.gd) and saves them as assets/zombies/swipes_boss.res: slower, heavier swings than
## the other zombies', and the moves only he has. His walk and run come from bake_gaits.gd.
##
##   godot --headless --path . -s res://tools/zombies/bake_boss.gd
##
## Studied for the timing: how powerlifters and sledgehammer swings load up. Something this heavy needs about half a
## second to get its arms up, hangs there for a moment (that's your warning), and comes down in a sixth of a second.

# Boss.HIT and Boss.LONG must match `hit` and `end`
const SWING := {"wind": 0.40, "hit": 0.58, "follow": 0.76, "end": 1.25, "lunge": 0.14, "lean": 0.0}

## The moves only he has: a list of poses with the time each is reached.
## L, R: the hands, as in bake_swipes.gd. bend, twist, side: the spine. down, fwd: the hips. face: chin up (+).
const MOVES := {
	"Slam": {"long": 2.0, "keys": [
		{"t": 0.0, "L": Vector3(0.10, -0.62, 0.45), "R": Vector3(0.10, -0.62, 0.45), "bend": 14.0, "jaw": 8.0},
		{"t": 0.22, "L": Vector3(0.22, -0.40, 0.62), "R": Vector3(0.22, -0.40, 0.62), "bend": 22.0, "down": 0.10, "jaw": 12.0, "face": -4.0},
		{"t": 0.62, "L": Vector3(0.10, 0.90, 0.02), "R": Vector3(0.10, 0.92, 0.02), "bend": -14.0, "down": 0.0, "fwd": -0.06, "jaw": 34.0, "face": 10.0, "fist": 60.0},
		{"t": 0.82, "L": Vector3(0.08, 0.95, -0.10), "R": Vector3(0.08, 0.97, -0.10), "bend": -20.0, "down": 0.0, "fwd": -0.09, "jaw": 38.0, "face": 12.0, "fist": 62.0},
		{"t": 1.0, "L": Vector3(-0.06, -0.93, 0.34), "R": Vector3(-0.06, -0.93, 0.34), "bend": 76.0, "down": 0.46, "fwd": 0.10, "jaw": 20.0, "face": -4.0, "fist": 62.0, "snap": true},
		{"t": 1.10, "L": Vector3(-0.05, -0.90, 0.36), "R": Vector3(-0.05, -0.90, 0.36), "bend": 72.0, "down": 0.43, "fwd": 0.10, "jaw": 14.0, "fist": 62.0},
		{"t": 1.42, "L": Vector3(-0.04, -0.92, 0.34), "R": Vector3(-0.04, -0.92, 0.34), "bend": 70.0, "down": 0.42, "fwd": 0.09, "jaw": 12.0, "fist": 50.0},
		{"t": 2.0, "L": Vector3(0.10, -0.62, 0.45), "R": Vector3(0.10, -0.62, 0.45), "bend": 14.0, "jaw": 8.0},
	]},
	"Throw": {"long": 1.9, "keys": [
		{"t": 0.0, "L": Vector3(0.10, -0.62, 0.45), "R": Vector3(0.10, -0.62, 0.45), "bend": 14.0, "jaw": 8.0},
		{"t": 0.45, "L": Vector3(0.24, -0.45, 0.45), "R": Vector3(0.02, -0.96, 0.22), "bend": 74.0, "twist": 26.0, "down": 0.44, "jaw": 14.0, "face": -2.0, "fist": 20.0},
		{"t": 0.62, "L": Vector3(0.24, -0.42, 0.45), "R": Vector3(0.02, -0.94, 0.22), "bend": 73.0, "twist": 27.0, "down": 0.44, "jaw": 18.0, "fist": 50.0},
		{"t": 1.05, "L": Vector3(0.30, 0.10, 0.80), "R": Vector3(0.40, 0.72, -0.35), "bend": -10.0, "twist": -34.0, "side": 8.0, "fwd": -0.10, "jaw": 30.0, "face": 4.0, "fist": 45.0},
		{"t": 1.25, "L": Vector3(0.34, -0.42, 0.20), "R": Vector3(0.02, 0.52, 0.86), "bend": 24.0, "twist": 30.0, "side": -6.0, "down": 0.06, "fwd": 0.14, "jaw": 36.0, "fist": 12.0, "snap": true},
		{"t": 1.45, "L": Vector3(0.36, -0.50, 0.05), "R": Vector3(-0.42, -0.30, 0.72), "bend": 36.0, "twist": 42.0, "down": 0.10, "fwd": 0.16, "jaw": 22.0, "fist": 18.0},
		{"t": 1.9, "L": Vector3(0.10, -0.62, 0.45), "R": Vector3(0.10, -0.62, 0.45), "bend": 14.0, "jaw": 8.0},
	]},
	"Roar": {"long": 2.2, "keys": [
		{"t": 0.0, "L": Vector3(0.10, -0.62, 0.45), "R": Vector3(0.10, -0.62, 0.45), "bend": 14.0, "jaw": 8.0},
		{"t": 0.32, "L": Vector3(0.06, -0.52, 0.62), "R": Vector3(0.06, -0.52, 0.62), "bend": 34.0, "down": 0.12, "jaw": 10.0, "face": -14.0, "fist": 45.0},
		{"t": 0.68, "L": Vector3(0.66, -0.34, 0.10), "R": Vector3(0.66, -0.34, 0.10), "bend": -14.0, "down": 0.05, "fwd": -0.05, "jaw": 46.0, "face": 20.0, "fist": 40.0, "shake": 0.4},
		{"t": 1.15, "L": Vector3(0.72, -0.28, 0.02), "R": Vector3(0.72, -0.28, 0.02), "bend": -19.0, "down": 0.05, "fwd": -0.06, "jaw": 48.0, "face": 24.0, "fist": 46.0, "shake": 1.0},
		{"t": 1.70, "L": Vector3(0.68, -0.32, 0.06), "R": Vector3(0.68, -0.32, 0.06), "bend": -12.0, "down": 0.05, "fwd": -0.04, "jaw": 42.0, "face": 16.0, "fist": 42.0, "shake": 0.7},
		{"t": 2.2, "L": Vector3(0.10, -0.62, 0.45), "R": Vector3(0.10, -0.62, 0.45), "bend": 14.0, "jaw": 8.0},
	]},
	# about to charge: low, one shoulder forward, scraping the ground like a bull
	"Brace": {"long": 1.0, "keys": [
		{"t": 0.0, "L": Vector3(0.10, -0.62, 0.45), "R": Vector3(0.10, -0.62, 0.45), "bend": 14.0, "jaw": 8.0},
		{"t": 0.35, "L": Vector3(0.10, -0.45, 0.60), "R": Vector3(0.36, -0.50, -0.30), "bend": 40.0, "twist": -26.0, "down": 0.20, "fwd": -0.08, "jaw": 30.0, "fist": 60.0},
		{"t": 0.70, "L": Vector3(0.10, -0.42, 0.62), "R": Vector3(0.38, -0.46, -0.36), "bend": 44.0, "twist": -30.0, "down": 0.25, "fwd": -0.14, "jaw": 40.0, "fist": 62.0, "shake": 0.5},
		{"t": 1.0, "L": Vector3(0.16, -0.40, 0.60), "R": Vector3(0.30, -0.40, 0.0), "bend": 38.0, "twist": -10.0, "down": 0.12, "fwd": 0.05, "jaw": 34.0, "fist": 62.0},
	]},
	# ran into a wall: hangs over, sways, holds his head
	"Stun": {"long": 2.4, "loop": true, "keys": [
		{"t": 0.0, "L": Vector3(0.16, -0.80, 0.30), "R": Vector3(-0.18, 0.30, 0.42), "bend": 40.0, "side": 7.0, "down": 0.16, "jaw": 26.0, "face": -22.0, "fist": 26.0},
		{"t": 1.2, "L": Vector3(0.22, -0.78, 0.40), "R": Vector3(-0.20, 0.27, 0.40), "bend": 45.0, "side": -8.0, "down": 0.20, "jaw": 32.0, "face": -28.0, "fist": 26.0},
		{"t": 2.4, "L": Vector3(0.16, -0.80, 0.30), "R": Vector3(-0.18, 0.30, 0.42), "bend": 40.0, "side": 7.0, "down": 0.16, "jaw": 26.0, "face": -22.0, "fist": 26.0},
	]},
}


func _initialize() -> void:
	style = {"lean": 12.0, "heavy": 1.5, "wide": 0.20}
	var model: Node3D = (load("res://assets/zombies/Zombie_boss.glb") as PackedScene).instantiate()
	sk = model.find_child("Skeleton3D", true, false)
	for s in ["L", "R"]:
		arm_len[s] = _dist("upperarm01." + s, "lowerarm01." + s) + _dist("lowerarm01." + s, "wrist." + s)
	var player: AnimationPlayer = model.find_child("AnimationPlayer", true, false)
	var path := String(player.get_node(player.root_node).get_path_to(sk))
	var lib := AnimationLibrary.new()
	for side in ["R", "L", "Both"]:
		lib.add_animation("Swipe_" + side, _bake(path, side, SWING))
	for move in MOVES:
		var a := _bake(path, move, {}, MOVES[move]["long"])
		if MOVES[move].get("loop", false):
			a.loop_mode = Animation.LOOP_LINEAR
		lib.add_animation(move, a)
	print("boss: ", error_string(ResourceSaver.save(lib, "res://assets/zombies/swipes_boss.res", ResourceSaver.FLAG_COMPRESS)))
	model.free()
	quit()


func _pose(t: float, side: String, tm: Dictionary) -> void:
	if not MOVES.has(side):
		super(t, side, tm)
		return
	var p := _between(MOVES[side]["keys"], t)
	var shake: float = p.shake
	_move_root(Vector3(0, -0.06 - p.down, p.fwd), 4.0)
	_bend_spine(p.bend + sin(t * 61.0) * 1.6 * shake, p.twist + sin(t * 47.0) * 2.2 * shake, p.side)
	_leg("L", 0.16 + maxf(p.fwd, 0.0) * 0.8, 0.0, 0.0)
	_leg("R", -0.16, 0.0, 10.0 + p.down * 40.0)
	_look(sin(t * 53.0) * 2.5 * shake, -p.face, sin(t * 39.0) * 3.0 * shake)
	_jaw(p.jaw)
	for s in ["L", "R"]:
		var out := 1.0 if s == "L" else -1.0
		var hand: Vector3 = p[s]
		hand.x = (hand.x + float(style.wide) * (0.35 if side == "Slam" else 0.7)) * out
		_arm(s, _pos("upperarm01." + s) + hand * float(arm_len[s]), Vector3(out, -0.25 + 0.5 * maxf(hand.y, 0.0), -0.55))
		_claw_wrist(s, Vector3(-out * 0.7, -0.5, 0.35), 0.0)
		_fingers(s, p.fist)


## The pose at time t. Keys marked "snap" are reached at full speed instead of easing in: that's the blow.
func _between(keys: Array, t: float) -> Dictionary:
	var i := 0
	while i < keys.size() - 2 and t > keys[i + 1].t:
		i += 1
	var a: Dictionary = keys[i]
	var b: Dictionary = keys[i + 1]
	var k := clampf((t - a.t) / (b.t - a.t), 0.0, 1.0)
	k = k * k if b.get("snap", false) else k * k * (3.0 - 2.0 * k)
	var out := {"L": (a.L as Vector3).lerp(b.L, k), "R": (a.R as Vector3).lerp(b.R, k)}
	for n in {"bend": 0, "twist": 0, "side": 0, "down": 0, "fwd": 0, "jaw": 0, "face": 0, "fist": 0, "shake": 0}:
		out[n] = lerpf(a.get(n, 24.0 if n == "fist" else 0.0), b.get(n, 24.0 if n == "fist" else 0.0), k)
	return out
