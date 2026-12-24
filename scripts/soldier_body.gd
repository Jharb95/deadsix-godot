class_name SoldierBody
extends SkeletonModifier3D
## Moves a soldier that you can see: other players, AI teammates, and yourself in third person.
##
## Nothing here is a finished animation that gets played back. Every frame the whole pose is worked
## out from what the player is doing (how fast and in which direction they move, crouching, aiming,
## looking up or down, reloading):
##   legs   follow recordings of a real person walking, jogging and sprinting (moves.json, made by
##          tools/soldier/pick_moves.py). The steps are stretched to fit the speed, so feet don't slide.
##   gun    is carried across the chest, comes up to the shoulder to aim and shoot, and is held close
##          for a sprint. The stock always sits against the front of the shoulder, never inside it.
##   arms   bend to wherever the gun ends up, with the hands exactly as you see them in first person.
##
## Space: the model faces +Z, up is +Y and its left hand is on +X. Guns point along their own -Z.

const MOVES := "res://assets/characters/moves.json"
const GAITS := ["walk", "jog", "sprint"]
const SPINE := ["spine05", "spine04", "spine03", "spine02", "spine01"]
const NECK := ["neck01", "neck02", "neck03", "head"]

## How each gun is stood behind. yaw: how far the body turns side-on while aiming, in degrees.
## butt: middle of the end of the stock, in the gun's space.
## fit: nudges the gun while aiming so the stock touches the shoulder, vest and cheek without going in.
## Found with "tools/test_soldier.tscn -- check".
const STOCKS := {
	"mp5": {"yaw": 24.0, "butt": Vector3(0, -0.035, 0.360), "fit": Vector3(0.022, 0, 0.02)},
	"uzi": {"yaw": 20.0, "butt": Vector3(0, -0.046, 0.406), "fit": Vector3(0.012, 0, 0.02)},
	"m4": {"yaw": 28.0, "butt": Vector3(0, -0.059, 0.290), "fit": Vector3(0.03, 0, 0.02)},
	"ak47": {"yaw": 28.0, "butt": Vector3(0, -0.051, 0.334), "fit": Vector3(0.02, 0, 0.02)},
	"scar": {"yaw": 30.0, "butt": Vector3(0, -0.052, 0.352), "fit": Vector3(0.02, 0, 0.02)},
	"rpk": {"yaw": 30.0, "butt": Vector3(0, -0.056, 0.334), "fit": Vector3(0.02, 0, 0.02)},
	"m870": {"yaw": 34.0, "butt": Vector3(0, -0.056, 0.366), "fit": Vector3(0.03, -0.01, 0.02)},
	"saiga": {"yaw": 30.0, "butt": Vector3(0, -0.049, 0.340), "fit": Vector3(0.02, 0, 0.02)},
	"aa12": {"yaw": 30.0, "butt": Vector3(0, -0.011, 0.374), "fit": Vector3(0.03, 0, 0.02)},
	"svd": {"yaw": 36.0, "butt": Vector3(0, -0.066, 0.363), "fit": Vector3(0.036, 0, 0)},
	"barrett": {"yaw": 38.0, "butt": Vector3(0, -0.023, 0.372), "fit": Vector3(0.03, 0, 0.02)},
}
## Where the stock goes on the body while aiming, measured on the soldier standing straight.
const POCKET := Vector3(-0.150, 1.462, 0.108)
## Carried across the chest: where the stock is, and where the barrel points (degrees to the left, degrees up).
const CARRY_AT := Vector3(-0.17, 1.375, 0.215)
const CARRY_TO := Vector2(48.0, -36.0)
const SPRINT_AT := Vector3(-0.245, 1.17, 0.215)
const SPRINT_TO := Vector2(66.0, 20.0)
const RELOAD_AT := Vector3(-0.150, 1.345, 0.205)
const RELOAD_TO := Vector2(22.0, 14.0)
# shells go in from underneath: the gun comes further across, so the left hand gets under it
const SHELLS_AT := Vector3(-0.120, 1.300, 0.250)
const SHELLS_TO := Vector2(65.0, 12.0)
const SHELLS_ROLL := 30.0
const SHELLS_TURN := -0.35       # how far the chest turns with it (other guns: -0.12)
## Pistols have no stock, so these are where the right palm goes.
const PISTOL_CARRY := Vector3(-0.205, 1.08, 0.27)     # held low in front of the right hip, elbow a little bent
const PISTOL_CARRY_TO := Vector2(10.0, -52.0)
const PISTOL_REACH := 0.95       # aiming: how straight the arm is, 1 = locked
## Aiming a pistol in one hand: the gun side leads. The chest and the feet turn this far (degrees), and the free
## hand is a fist against the chest, clear of the barrel.
const PISTOL_YAW := 38.0
const FIST_AT := Vector3(0.075, 1.335, 0.275)
const FIST_FOREARM := Vector3(-0.72, 0.42, 0.42)      # elbow to hand
const FIST_ROLL := 0.0
const RAISED_ROLL := 0.0
const PISTOL_RELOAD := Vector3(-0.07, 1.36, 0.37)
const EYE := Vector3(-0.032, 1.695, 0.145)            # the right eye
const POUCH := Vector3(0.13, 1.10, 0.235)            # full magazines are on the front of the vest
const SHELL_BELT := Vector3(0.12, 1.02, 0.22)

const SHOULDER_GIVE := 0.055     # how far a shoulder can come forward to reach, in metres
const HAND_SLIDE := 0.13         # how far the left hand may slide back on a long gun
const STEP_TIME := 0.26          # one small step while turning or stopping
const STEP_AT := 0.09            # a foot this far from where it should be takes a step
const STEP_TURN := deg_to_rad(38.0)

# ---- what the soldier is doing. Set these, then call update() once a frame.
var velocity := Vector2.ZERO     # x to its left, y forward, metres a second
var crouch := 0.0
var aiming := false              # sights up, or just shot
var sprinting := false
var airborne := false
var hands_up := false            # giving up: gun gone, both hands in the air
var pitch := 0.0                 # looking up (+) or down (-), radians
var reload := -1.0               # 0..1 while reloading, otherwise -1
var empty := false               # the gun was shot dry
var inject := -1.0               # and while jabbing a combat injector into the leg
var plate := -1.0                # 0..1 while putting in an armor plate
var knife := 1.0                 # 0..1 while using the knife, 1 = done
var stabbing := false            # a stab, not a slash, see KnifeMoves
var gun: Node3D                  # moved every frame
var body: Node3D                 # what `gun` is a child of
var gun_id := "": set = _set_gun_id

static var _moves := {}

var _bones := {}                 # name -> index
var _rest := {}                  # name -> global rest
var _arms := {}
var _leg_len := 0.9
var _phase := 0.0
var _vel := Vector2.ZERO
var _line := 0.0                 # the line the legs move along, see _axis()
var _back := false               # legs run in reverse
var _w := {"aim": 0.0, "sprint": 0.0, "reload": 0.0, "air": 0.0, "move": 0.0, "raise": 1.0, "give_up": 0.0}
var _shown_pitch := 0.0
var _kick := 0.0
var _pump := 1.0
var _time := 0.0
var _feet := {}                  # "L"/"R" -> {pos, yaw: where it's planted in the world, step, from, from_yaw}
var _jump := {"L": Vector3.ZERO, "R": Vector3.ZERO}      # leftover when the legs change direction, fades out
var _last := {}
var _hip_drop := 0.0
var _parts := {}                 # the gun's moving parts and where they belong
var _shell: Node3D
var _lifter: Node3D             # the flap over a shotgun's loading port
var _things := {}                # the knife and the armor plate, once they've been used
var _model: Node3D


func setup(skel: Skeleton3D) -> void:
	if _moves.is_empty():
		_moves = (load(MOVES) as JSON).data
	for i in skel.get_bone_count():
		var n := skel.get_bone_name(i)
		_bones[n] = i
		_rest[n] = skel.get_bone_global_rest(i)
	for s in ["L", "R"]:
		_arms[s] = ArmIK.bind(skel, s)
		_feet[s] = {}
	_leg_len = _span("upperleg01.L", "lowerleg01.L") + _span("lowerleg01.L", "foot.L")
	_time = randf() * 10.0          # so a group doesn't breathe in step


func _span(a: String, b: String) -> float:
	return (_rest[a] as Transform3D).origin.distance_to((_rest[b] as Transform3D).origin)


func _set_gun_id(id: String) -> void:
	if id != gun_id:
		_w["raise"] = 0.0
		_pump = 1.0
	gun_id = id


## The gun's model, so the magazine, bolt and pump can move.
func set_model(model: Node3D) -> void:
	_model = model
	_parts.clear()
	if _shell:
		_shell.queue_free()
		_shell = null
	if model == null:
		return
	_lifter = model.find_child("Lifter", true, false) as Node3D
	for part in ["Mag", "Bolt", "Pump"]:
		var n := model.find_child(part, true, false) as Node3D
		if n:
			_parts[part] = [n, n.position]
	if _parts.has("Pump"):
		_shell = ShellReload.make_shell()
		_shell.visible = false
		model.add_child(_shell)


func shot() -> void:
	_kick = minf(_kick + 0.35 + float(WeaponData.get_stats(gun_id)["recoil"]) * 14.0, 1.3)
	if _parts.has("Pump"):
		_pump = 0.0


## True while the barrel is up and pointing where the soldier looks.
func ready_to_shoot() -> bool:
	return _w["aim"] > 0.8


func update(delta: float) -> void:
	_time += delta
	_vel = _vel.lerp(velocity, 1.0 - exp(-delta * 11.0))
	_shown_pitch = lerpf(_shown_pitch, pitch, 1.0 - exp(-delta * 16.0))
	_kick = lerpf(_kick, 0.0, 1.0 - exp(-delta * 13.0 * Player.KICK_SPEED))
	_pump = minf(1.0, _pump + delta * Player.PUMP_SPEED)
	var busy := reload >= 0.0 or plate >= 0.0 or inject >= 0.0 or knife < 1.0
	_go("aim", aiming and not busy, delta * 6.5)
	_go("sprint", sprinting and not aiming and not busy, delta * 4.5)
	_go("reload", busy, delta * 5.5)
	_go("air", airborne, delta * 6.0)
	_go("move", velocity.length() > 0.5, delta * 6.0)
	_go("raise", true, delta * 3.2)
	_go("give_up", hands_up, delta * 3.0)
	var speed := _vel.length()
	var angle := atan2(_vel.x, _vel.y)
	var back := absf(angle) > deg_to_rad(80.0 if _back else 112.0)
	if back != _back and speed > 0.3:
		_back = back
		for s in ["L", "R"]:
			if _last.has(s):
				_jump[s] += (_last[s] as Vector3) - _foot_now(s)[0]
	for s in ["L", "R"]:
		_jump[s] = (_jump[s] as Vector3) * exp(-delta * 9.0)
	if speed > 0.3:
		var to := wrapf(angle + PI, -PI, PI) if _back else angle
		_line = lerpf(_line, to, 1.0 - exp(-delta * 10.0)) if _w["move"] > 0.2 else to
	_phase = fposmod(_phase + (-1.0 if _back else 1.0) * speed * delta / _stride(speed), 1.0)
	_step_feet(delta)


func _go(what: String, on: bool, by: float) -> void:
	_w[what] = move_toward(_w[what], 1.0 if on else 0.0, by)


func _s(what: String) -> float:
	return smoothstep(0.0, 1.0, _w[what])


# ---------------------------------------------------------------- legs
## Metres covered by one left and one right step at this speed.
func _stride(speed: float) -> float:
	var d := lerpf(0.75, 1.5, clampf((speed - 0.5) / 0.9, 0.0, 1.0))
	d = lerpf(d, 2.15, clampf((speed - 1.4) / 1.4, 0.0, 1.0))
	d = lerpf(d, 2.95, clampf((speed - 2.8) / 1.8, 0.0, 1.0))
	d = lerpf(d, 3.9, clampf((speed - 4.6) / 2.4, 0.0, 1.0))
	d *= 1.0 - 0.28 * absf(sin(_axis()))                       # sideways steps are shorter
	return d * (0.8 if _back else 1.0) * lerpf(1.0, 0.72, crouch)


## The line the legs move along, away from straight ahead (radians, -112..112 degrees).
func _axis() -> float:
	return _line


func _gait_mix() -> Array:
	var v := _vel.length()
	var jog := smoothstep(2.0, 3.6, v) * (1.0 - crouch)
	var run := smoothstep(5.2, 6.8, v) * (1.0 - crouch)
	return [1.0 - jog, jog * (1.0 - run), jog * run]


## One value of the recordings, mixed for this speed. at: 0..1 through the loop.
func _curve(what: String, at: float, mix: Array, scale := Vector3.ONE) -> Vector3:
	var out := Vector3.ZERO
	for i in 3:
		if mix[i] < 0.001:
			continue
		var list: Array = _moves[GAITS[i]][what]
		var x := fposmod(at, 1.0) * list.size()
		var a = list[int(x) % list.size()]
		var b = list[(int(x) + 1) % list.size()]
		var k := x - floorf(x)
		var v := Vector3(a[0], a[1], a[2]).lerp(Vector3(b[0], b[1], b[2]), k) if a is Array else Vector3(lerpf(a, b, k), 0, 0)
		out += v * scale * mix[i]
	return out


func _stance_yaw() -> float:
	var side: float = float((STOCKS.get(gun_id, {}) as Dictionary).get("yaw", 0.0))
	var standing := -deg_to_rad(lerpf(maxf(side * 0.45, 8.0), side * 0.75, _s("aim")))
	if not STOCKS.has(gun_id) and gun_id != "":
		standing = deg_to_rad(lerpf(-6.0, PISTOL_YAW * 0.8, _s("aim")))
	return standing * lerpf(1.0, 0.35, _s("move")) * (1.0 - _s("sprint")) * (1.0 - crouch * 0.4)


func _pelvis_yaw() -> float:
	return _stance_yaw() + _axis() * 0.5 * _s("move")


## A foot in the middle of a stride: [ankle, heel lift in degrees, which way the toes point], in the soldier's space.
func _foot_now(s: String) -> Array:
	var out := 1.0 if s == "L" else -1.0
	var mix := _gait_mix()
	var at := _phase + (0.0 if s == "L" else 0.5)
	var a := _curve("ankle", at, mix)
	var stretch := 0.0
	for i in 3:
		stretch += mix[i] / (float(_moves[GAITS[i]]["stride"]) * _leg_len)
	stretch *= _stride(_vel.length()) * lerpf(1.0, 1.1, mix[0])      # the walk's feet land a touch short
	var yaw := _pelvis_yaw()
	var along := _axis()
	var side := Basis(Vector3.UP, yaw) * Vector3(out * clampf(a.x * _leg_len, 0.035, 0.11) + out * 0.03 * crouch, 0, 0)
	var fwd := Basis(Vector3.UP, along) * Vector3(0, 0, a.z * _leg_len * stretch)
	var lift := a.y * _leg_len * lerpf(1.0, 0.75, absf(sin(along))) * lerpf(1.0, 0.8, crouch) * (0.7 if _back else 1.0)
	var heel := _curve("heel", at, mix).x * lerpf(1.0, 0.45, absf(sin(along))) * (0.6 if _back else 1.0)
	return [Vector3(0, _ankle_height() + maxf(lift, 0.0), 0) + side + fwd, heel, lerpf(yaw, along, 0.35)]


func _ankle_height() -> float:
	return (_rest["foot.L"] as Transform3D).origin.y


## Where a foot belongs while standing still.
func _foot_stance(s: String) -> Array:
	var out := 1.0 if s == "L" else -1.0
	var yaw := _stance_yaw()
	# feet a little wider than the hips, one ahead of the other. Aiming, that becomes a proper step:
	# the left foot leads with a long gun, the right one with a pistol
	var aim := _s("aim")
	var leads := lerpf(1.0, -1.0, aim) if gun_id != "" and not STOCKS.has(gun_id) else 1.0
	var spread := lerpf(0.175, 0.205, aim)
	var ahead := lerpf(0.055, 0.18, aim) * out * leads
	var stand := Vector3(out * spread, 0, ahead)
	var kneel := Vector3(0.13, 0, 0.27) if s == "L" else Vector3(-0.13, 0, -0.36)
	var heel := 0.0 if s == "L" else 62.0
	var p := Basis(Vector3.UP, yaw) * stand.lerp(kneel, crouch)
	return [p, heel * crouch, yaw + out * deg_to_rad((17.0 if (s == "R") == (leads > 0.0) else 10.0))]


## Feet stay planted while standing. When you turn or stop, they catch up one small step at a time.
func _step_feet(delta: float) -> void:
	var skel := get_skeleton()
	if skel == null or not skel.is_inside_tree():
		return
	var world := skel.global_transform.orthonormalized()
	var facing := world.basis.get_euler().y
	for s in ["L", "R"]:
		var f: Dictionary = _feet[s]
		var want := _foot_stance(s)
		var want_pos: Vector3 = world * (want[0] as Vector3)
		var want_yaw: float = facing + want[2]
		if f.is_empty() or (f["pos"] as Vector3).distance_to(world.origin) > 1.5:
			f.merge({"pos": want_pos, "yaw": want_yaw, "step": 1.0, "from": want_pos, "from_yaw": want_yaw}, true)
		if _w["move"] >= 1.0:           # walking: remember where the foot is, for when they stop
			var now := _foot_now(s)
			var p: Vector3 = now[0]
			f["pos"] = world * Vector3(p.x, 0, p.z)
			f["yaw"] = facing + now[2]
			f["step"] = 1.0
			continue
		if f["step"] < 1.0:
			f["step"] = minf(1.0, f["step"] + delta / STEP_TIME)
			var k := smoothstep(0.0, 1.0, f["step"])
			f["pos"] = (f["from"] as Vector3).lerp(want_pos, k)
			f["yaw"] = lerp_angle(f["from_yaw"], want_yaw, k)
			continue
		var other: Dictionary = _feet["R" if s == "L" else "L"]
		var off := (f["pos"] as Vector3) - want_pos
		off.y = 0.0
		var limit := 0.05 if _w["move"] > 0.0 or crouch > 0.05 and crouch < 0.95 else STEP_AT
		if (off.length() > limit or absf(angle_difference(f["yaw"], want_yaw)) > STEP_TURN) and other.get("step", 1.0) >= 0.6:
			f["step"] = 0.0
			f["from"] = f["pos"]
			f["from_yaw"] = f["yaw"]


## Both feet for this frame: {side: [ankle, heel, yaw]}
func _both_feet(world: Transform3D) -> Dictionary:
	var move := _s("move")
	var air := _s("air")
	var out := {}
	var facing := world.basis.get_euler().y
	for s in ["L", "R"]:
		var f: Dictionary = _feet[s]
		var stand := _foot_stance(s)
		var p: Vector3 = world.affine_inverse() * (f.get("pos", world * (stand[0] as Vector3)) as Vector3)
		var lifted := sin(clampf(f.get("step", 1.0), 0.0, 1.0) * PI)
		p.y = _ankle_height() + 0.07 * lifted
		var heel: float = stand[1] + 14.0 * lifted
		var yaw: float = angle_difference(facing, f.get("yaw", facing + stand[2]))
		if move > 0.0:
			var now := _foot_now(s)
			_last[s] = now[0]
			p = p.lerp((now[0] as Vector3) + _jump[s], move)
			heel = lerpf(heel, now[1], move)
			yaw = lerp_angle(yaw, now[2], move)
		if air > 0.0:
			var tuck := Vector3(0.10, 0.34, 0.16) if s == "L" else Vector3(-0.10, 0.22, -0.16)
			p = p.lerp(tuck + Vector3(0, _ankle_height() - 0.08, 0), air)
			heel = lerpf(heel, 24.0 if s == "L" else 44.0, air)
		out[s] = [p, heel, yaw]
	return out


# ---------------------------------------------------------------- the whole pose
func _process_modification_with_delta(_delta: float) -> void:
	var skel := get_skeleton()
	if skel == null or _bones.is_empty():
		return
	var pistol := not STOCKS.has(gun_id)
	var aim := _s("aim")
	var sprint := _s("sprint")
	var loading := _s("reload")
	var move := _s("move")
	var air := _s("air")
	var mix := _gait_mix()
	var breath := sin(_time * 1.7)
	var steady := lerpf(1.0, 0.35, maxf(aim, loading))        # the upper body absorbs the steps while aiming

	# hips
	var feet := _both_feet(skel.global_transform.orthonormalized())
	var pyaw := _pelvis_yaw()
	var turn := _curve("pelvis", _phase, mix) * move * (PI / 180.0)
	var pelvis := Basis(Vector3.UP, pyaw + turn.y * 0.8) * Basis(Vector3.RIGHT, turn.x * 0.6 + crouch * 0.12 + sprint * 0.08) * Basis(Vector3.BACK, turn.z * 0.8)
	var h := _curve("hips", _phase, mix)
	var stand_at := Vector3(0, _leg_len * lerpf(1.0, 0.965, aim) + 0.003 * breath, 0).lerp(Vector3(0, 0.40, -0.05), crouch)
	var move_at := (Vector3(h.x, h.y, 0) * _leg_len - Vector3(0, 0.02, 0)).lerp(Vector3(h.x * 0.7, 0.62 + (h.y - 0.96) * 0.5, 0) * _leg_len, crouch)
	var hip := stand_at.lerp(Basis(Vector3.UP, pyaw) * move_at, move) + Vector3(0, _ankle_height(), 0)
	hip += Vector3(0, 0, -0.012 * _kick)
	# standing: the weight rests on one leg and slowly shifts. Aiming: it goes onto the front foot
	var still := (1.0 - move) * (1.0 - crouch) * (1.0 - air)
	var rest_on := -0.030 + 0.012 * sin(_time * 0.37) + 0.006 * sin(_time * 0.83)
	hip += Vector3(rest_on * (1.0 - aim), 0, 0.045 * aim) * still
	pelvis = pelvis * Basis(Vector3.BACK, rest_on * 1.5 * (1.0 - aim) * still)
	# keep the weight over the feet while they are still catching up
	var middle: Vector3 = ((feet["L"][0] as Vector3) + (feet["R"][0] as Vector3)) * 0.5
	hip += Vector3(clampf(middle.x, -0.1, 0.1), 0, clampf(middle.z, -0.1, 0.1)) * (1.0 - move) * (1.0 - crouch) * 0.6
	var drop := 0.0
	for s in ["L", "R"]:
		drop = maxf(drop, _too_far(s, hip, pelvis, feet[s], lerpf(0.988, 0.997, still * (1.0 - aim))))
	hip.y -= minf(drop, 0.3) * (1.0 - air)
	var mid := ((_rest["upperleg01.L"] as Transform3D).origin + (_rest["upperleg01.R"] as Transform3D).origin) * 0.5
	var at := hip - pelvis * (mid - (_rest["root"] as Transform3D).origin)
	_put(skel, "root", pelvis, at)
	for s in ["L", "R"]:
		_put(skel, "pelvis." + s, pelvis, at + pelvis * _from("root", "pelvis." + s))

	# back: the chest turns towards the aim, leans into the speed, and tips with the view
	var side: float = float((STOCKS.get(gun_id, {}) as Dictionary).get("yaw", -PISTOL_YAW * lerpf(1.0, 0.7, move)))
	var sway := _curve("chest", _phase, mix) * move * steady * (PI / 180.0)
	var cyaw := lerpf(lerpf(-0.16, -0.10, move), -deg_to_rad(side), aim)
	cyaw = lerpf(cyaw, 0.0, sprint)
	cyaw = lerpf(cyaw, SHELLS_TURN if ShellReload.uses(gun_id) else -0.12, loading) + _axis() * 0.12 * move * (1.0 - aim)
	var forward := _vel.y / 7.0
	var lean := 0.05 + 0.10 * aim + 0.16 * forward * move + 0.10 * sprint + crouch * lerpf(0.20, 0.36, move) + 0.05 * loading
	lean -= _shown_pitch * lerpf(0.25, 0.42, aim) - 0.05 * air + 0.05 * _kick
	var tilt := -0.10 * aim * (0.0 if pistol else 1.0) - _axis() * 0.05 * move * (1.0 - aim)
	if pistol:
		tilt -= lean * sin(cyaw) * aim                       # turned side-on, it still leans towards the target
	tilt += rest_on * 0.8 * (1.0 - aim) * still
	var chest := Basis(Vector3.UP, cyaw + sway.y) * Basis(Vector3.RIGHT, lean + (sway.x - 0.12 * move) * 0.4 + 0.010 * breath) * Basis(Vector3.BACK, -tilt + sway.z * 0.5)
	var qp := pelvis.get_rotation_quaternion()
	var qc := chest.get_rotation_quaternion()
	var prev := "root"
	var prev_b := pelvis
	for i in 5:
		at += prev_b * _from(prev, SPINE[i])
		prev = SPINE[i]
		prev_b = Basis(qp.slerp(qc, 0.2 * (i + 1)))
		_put(skel, prev, prev_b, at)
	var chest_at := at

	# where the gun goes, then the head to its sights, then the arms to the gun
	var g := Transform3D.IDENTITY
	var armed := gun != null and not hands_up and not ArmIK.grip(gun_id, "R").is_empty()
	if armed:
		g = _place_gun(chest, chest_at, pistol, aim, sprint, loading)
	g = _pose_head(skel, g, chest, chest_at, aim, loading, armed and not pistol)
	if armed:
		_pose_arms(skel, g, chest, chest_at, pistol, sprint, loading, mix)
	else:
		for s in ["L", "R"]:
			_free_arm(skel, s, chest, chest_at, mix, move)

	for s in ["L", "R"]:
		_leg(skel, s, pelvis, hip, feet[s])


func _from(a: String, b: String) -> Vector3:
	return (_rest[b] as Transform3D).origin - (_rest[a] as Transform3D).origin


## turn: how far a bone is turned from how it was made
func _put(skel: Skeleton3D, bone: String, turn: Basis, at: Vector3) -> void:
	skel.set_bone_global_pose(_bones[bone], Transform3D(turn * (_rest[bone] as Transform3D).basis, at))


## A point on the upper body, given where it is on the soldier standing straight.
func _on_chest(chest: Basis, chest_at: Vector3, p: Vector3) -> Vector3:
	return chest_at + chest * (p - (_rest["spine01"] as Transform3D).origin)


static func _toward(to: Vector2) -> Vector3:
	var yaw := deg_to_rad(to.x)
	var up := deg_to_rad(to.y)
	return Vector3(sin(yaw) * cos(up), sin(up), cos(yaw) * cos(up))


# ---------------------------------------------------------------- the gun
func _place_gun(chest: Basis, chest_at: Vector3, pistol: bool, aim: float, sprint: float, loading: float) -> Transform3D:
	var hold: Vector3 = GunSights.marker(_model, "Grip_R") if pistol else STOCKS[gun_id]["butt"]
	var look := Basis(Vector3.RIGHT, -_shown_pitch)
	# each pose: where the hold point is, and how the gun is turned
	var carry_at := _on_chest(chest, chest_at, PISTOL_CARRY if pistol else CARRY_AT)
	if not pistol:
		# guns with a long reach sit further back, past the shoulder, so the left hand gets there
		var reach := hold.z - (ArmIK.grip(gun_id, "L")["wrist"] as Transform3D).origin.z
		carry_at -= chest * _toward(CARRY_TO) * clampf(reach - 0.52, 0.0, 0.14)
	var carry := chest * _pointing(PISTOL_CARRY_TO if pistol else CARRY_TO, 0.0 if pistol else -12.0)
	if not pistol:
		var run_at := _on_chest(chest, chest_at, SPRINT_AT)
		var run := chest * _pointing(SPRINT_TO, -8.0)
		carry_at = carry_at.lerp(run_at, sprint)
		carry = _mix(carry, run, sprint)
	var aim_at: Vector3
	var aimed := look * _pointing(Vector2.ZERO, 0.0)
	if pistol:
		var eye := _eye_now(chest, chest_at)
		var sight := GunSights.marker(_model, "Eye")
		# the sights are straight in front of the eye, as far away as the arm goes
		aim_at = eye + look * Vector3(0.0, hold.y - sight.y, 0.0)
		var ahead := look * Vector3.BACK
		var wrist := aim_at + aimed * ((ArmIK.grip(gun_id, "R")["wrist"] as Transform3D).origin - hold)
		var from := wrist - _on_chest(chest, chest_at, (_rest["upperarm01.R"] as Transform3D).origin)
		var b := from.dot(ahead)
		var most := ArmIK.reach(_arms["R"]) * PISTOL_REACH
		aim_at += ahead * (sqrt(maxf(b * b - from.length_squared() + most * most, 0.0)) - b)
	else:
		var fit: Vector3 = STOCKS[gun_id].get("fit", Vector3.ZERO)
		# looking up, the chest leans back into the stock, so it moves out a little
		aim_at = _on_chest(chest, chest_at, POCKET) + aimed * (fit + Vector3(0, 0, -0.06 * maxf(_shown_pitch, 0.0)))
	var load_at := _on_chest(chest, chest_at, PISTOL_RELOAD if pistol else RELOAD_AT)
	var loads := chest * _pointing(RELOAD_TO, 14.0)
	if ShellReload.uses(gun_id):
		load_at = _on_chest(chest, chest_at, SHELLS_AT)
		loads = chest * _pointing(SHELLS_TO, SHELLS_ROLL)
	var where := carry_at.lerp(aim_at, aim).lerp(load_at, loading)
	var turned := _mix(_mix(carry, aimed, aim), loads, loading)
	# a new gun comes up from the hip
	var down := 1.0 - _s("raise")
	where += Vector3(0, -0.16, -0.02) * down
	turned = turned * Basis(Vector3.RIGHT, -0.7 * down)
	# recoil
	turned = turned * Basis(Vector3.RIGHT, 0.05 * _kick * (2.2 if pistol else 1.0))
	where -= turned * Vector3(0, 0, -0.014 if not pistol else -0.03) * _kick
	return Transform3D(turned, where - turned * hold)


## Barrel to: degrees left, degrees up. roll: top of the gun tips to the soldier's right.
static func _pointing(to: Vector2, roll: float) -> Basis:
	return Basis.looking_at(_toward(to), Vector3.UP) * Basis(Vector3.BACK, deg_to_rad(roll))


static func _mix(a: Basis, b: Basis, k: float) -> Basis:
	return Basis(a.get_rotation_quaternion().slerp(b.get_rotation_quaternion(), k))


func _eye_now(chest: Basis, chest_at: Vector3) -> Vector3:
	var neck := _on_chest(chest, chest_at, (_rest["neck01"] as Transform3D).origin)
	return neck + Basis(Vector3.RIGHT, -_shown_pitch * 0.6) * (EYE - (_rest["neck01"] as Transform3D).origin)


## Bends the neck until the right eye is behind the sights. If the neck can't get all the way,
## the gun is brought up the last bit. Returns the gun, moved.
func _pose_head(skel: Skeleton3D, g: Transform3D, chest: Basis, chest_at: Vector3, aim: float, loading: float, long_gun: bool) -> Transform3D:
	var neck0 := (_rest["neck01"] as Transform3D).origin
	var head0 := (_rest["head"] as Transform3D).origin
	var neck := _on_chest(chest, chest_at, neck0)
	var weld := aim * (1.0 - loading) * (1.0 if long_gun else 0.0)
	var down := lerpf(0.0, 0.22, loading) + 0.05 * _s("sprint")
	# with nothing to do, the soldier keeps glancing around a little
	var glance := (0.10 * sin(_time * 0.53) + 0.06 * sin(_time * 1.27)) * (1.0 - aim) * (1.0 - loading) * (1.0 - _s("move"))
	var head := Basis(Vector3.UP, 0.10 * loading + glance) * Basis(Vector3.RIGHT, -_shown_pitch * 0.95 + down + 0.20 * weld) * Basis(Vector3.BACK, 0.26 * weld)
	var half := chest.get_rotation_quaternion().slerp(head.get_rotation_quaternion(), 0.5)
	var bend := Basis(half)
	if weld > 0.0:
		# the cheek rests beside the stock, so the eye ends up a touch left of the sights
		var sight := g * (GunSights.marker(_model, "Eye") - Vector3((STOCKS[gun_id].get("fit", Vector3.ZERO) as Vector3).x, 0, 0))
		var ahead := -g.basis.z
		for again in 3:
			var eye := neck + bend * (head0 - neck0) + head * (EYE - head0)
			var miss := sight - eye
			miss -= ahead * miss.dot(ahead)
			var lever := bend * (head0 - neck0)
			var by := lever.cross(miss) / lever.length_squared()
			bend = Basis(Quaternion.IDENTITY if by.length() < 0.0001 else Quaternion(by.normalized(), minf(by.length(), 0.3))) * bend
			var from_chest := chest.get_rotation_quaternion().inverse() * bend.get_rotation_quaternion()
			if from_chest.get_angle() > 0.95:
				bend = Basis(chest.get_rotation_quaternion() * Quaternion.IDENTITY.slerp(from_chest, 0.95 / from_chest.get_angle()))
		bend = _mix(Basis(half), bend, weld)
		var left_over := sight - (neck + bend * (head0 - neck0) + head * (EYE - head0))
		left_over -= ahead * left_over.dot(ahead)
		miss_now = left_over
		g.origin -= left_over.limit_length(0.05) * weld
	var q := bend.get_rotation_quaternion()
	var at := neck
	for i in 3:
		_put(skel, NECK[i], Basis(q), at)
		at += Basis(q) * _from(NECK[i], NECK[i + 1])
	_put(skel, "head", head, at)
	return g


var miss_now := Vector3.ZERO      # how far the eye is from the sight line; tools/test_soldier.gd reads it


# ---------------------------------------------------------------- arms
func _pose_arms(skel: Skeleton3D, g: Transform3D, chest: Basis, chest_at: Vector3, pistol: bool, sprint: float, loading: float, mix: Array) -> void:
	var left := ArmIK.grip(gun_id, "L")
	var right := ArmIK.grip(gun_id, "R")
	var rest := {}
	if pistol:                    # the left arm just hangs, or swings as you walk
		rest = ArmIK.blend(left, left, 0.0, 0.45)
		rest["wrist"] = _swing("L", chest, chest_at, mix, _s("move"))
		var up := _s("aim") * (1.0 - sprint)
		if up > 0.0:
			rest = ArmIK.blend(rest, _fist(chest, chest_at), up)
		rest["wrist"] = g.affine_inverse() * (rest["wrist"] as Transform3D)
		left = rest
	var moved := {"Mag": Vector3.ZERO, "Bolt": Vector3.ZERO, "Pump": Vector3.ZERO}
	var shell = null
	var lifter := 0.0
	var mag_seen := true
	if _parts.has("Pump"):
		var back := Vector3(0, 0, 0.075) * sin(clampf((_pump - 0.12) / 0.62, 0.0, 1.0) * PI)
		moved["Pump"] = back
		left = ReloadMoves.shift(left, back)
	elif reload < 0.0:
		moved["Bolt"] = Vector3(0, 0, 0.034) * clampf(_kick, 0.0, 1.0)
		if empty and gun_id in ReloadMoves.LOCKS_OPEN:
			moved["Bolt"] = Vector3(0, 0, ReloadMoves.BOLTS[gun_id]["back"])
	if reload >= 0.0:
		var pouch := g.affine_inverse() * _on_chest(chest, chest_at, SHELL_BELT if _parts.has("Pump") else POUCH)
		var r := ReloadMoves.at(gun_id, _model, reload, empty, pouch, rest)
		left = r["left"]
		right = r["right"]
		moved["Mag"] = r["mag"]
		mag_seen = r["mag_seen"]
		moved["Bolt"] = Vector3(0, 0, r["bolt"])
		shell = r["shell"]
		lifter = r["lifter"]
		if _parts.has("Pump"):
			moved["Pump"] = Vector3(0, 0, 0.075) * float(r["pump"])
			left = ReloadMoves.shift(left, moved["Pump"])
	if _parts.has("Pump"):
		moved["Bolt"] = (moved["Pump"] as Vector3) * 0.8
	for part in _parts:
		(_parts[part][0] as Node3D).position = (_parts[part][1] as Vector3) + moved[part]
	if _parts.has("Mag"):
		(_parts["Mag"][0] as Node3D).visible = mag_seen
		ReloadMoves.show_rounds(_parts["Mag"][0], empty, reload)
	if _lifter:
		_lifter.transform = ShellReload.lifter(lifter)
	if _shell:
		_shell.visible = shell != null
		if shell != null:
			_shell.transform = shell

	var one_hand := sprint if pistol else 0.0       # pistols: run with the gun arm swinging too
	var wl := g * (left["wrist"] as Transform3D)
	var wr := g * (right["wrist"] as Transform3D)
	if one_hand > 0.0:
		var move := _s("move")
		var swing_r := _swing("R", chest, chest_at, mix, move)
		# the gun hand points the barrel ahead and down
		var held := chest * _pointing(Vector2(8.0, -42.0), 0.0) * (right["wrist"] as Transform3D).basis
		wr = wr.interpolate_with(Transform3D(held, swing_r.origin), one_hand)
		g = wr * (right["wrist"] as Transform3D).affine_inverse()
	# knife or armor plate in the left hand: the same moves as in first person, from the eyes
	var eyes := Transform3D(Basis(Vector3.RIGHT, -_shown_pitch) * Basis(Vector3.UP, PI), _eye_now(chest, chest_at))
	var fr: Dictionary = right["fingers"]
	var fl: Dictionary = left["fingers"]
	if knife < 1.0:
		# your own arms can stretch where nobody sees it, a soldier's can't: bring the knife within reach
		var at := eyes * KnifeMoves.at(knife, stabbing)
		var hand := at * (ArmIK.grip("knife", "L")["wrist"] as Transform3D).origin
		var from := _shoulder(chest, chest_at, "L", hand)
		at.origin -= (hand - from).normalized() * maxf(0.0, hand.distance_to(from) - ArmIK.reach(_arms["L"]) * 0.97)
		var b := _hold_thing("knife", at, wl, left, KnifeMoves.in_hand(knife, stabbing))
		wl = b["wrist"]
		fl = b["fingers"]
	if plate >= 0.0:
		var key := Player.key_pose(Player.PLATE_KEYS, plate)
		var on := clampf(minf(plate / 0.10, (1.0 - plate) / 0.14), 0.0, 1.0)
		var b := _hold_thing("plate", eyes * Transform3D(Basis.from_euler((key[1] as Vector3) * PI / 180.0), key[0]), wl, left, smoothstep(0.0, 1.0, on))
		wl = b["wrist"]
		fl = b["fingers"]
	if inject >= 0.0:
		var key := Player.key_pose(Player.INJECT_KEYS, inject)
		var on := clampf(minf(inject / 0.06, (1.0 - inject) / 0.12), 0.0, 1.0)
		var b := _hold_thing("injector", eyes * Transform3D(Basis.from_euler((key[1] as Vector3) * PI / 180.0), key[0]), wl, left, smoothstep(0.0, 1.0, on))
		wl = b["wrist"]
		fl = b["fingers"]
	if _things.has("injector"):
		Player.dress_injector(_things["injector"], inject)
	_show_thing("knife", knife < 1.0 and KnifeMoves.seen(knife, stabbing))
	_show_thing("plate", plate >= 0.0 and plate < Player.PLATE_LOCKS + 0.06)
	var pole_r := Vector3(-0.62, -1.0, -0.15).lerp(Vector3(-0.75, -0.75, -0.55), sprint if not pistol else 0.0)
	var pole_l := Vector3(0.45, -1.0, -0.05).lerp(Vector3(0.7, -0.9, -0.15), maxf(sprint, loading))
	if pistol:                    # held low, the elbow stays back beside the ribs
		pole_r = pole_r.lerp(Vector3(-0.30, -0.5, -1.0), (1.0 - _s("aim")) * (1.0 - loading))
	if one_hand > 0.0:
		pole_r = pole_r.lerp(Vector3(-0.35, -0.4, -1.0), one_hand)
	_arm(skel, "R", wr, fr, chest * pole_r, chest, chest_at)
	if pistol:
		var busy := sin(clampf(reload, 0.0, 1.0) * PI) if reload >= 0.0 else 0.0
		if knife < 1.0:
			busy = maxf(busy, KnifeMoves.in_hand(knife, stabbing))
		if plate >= 0.0:
			busy = maxf(busy, sin(clampf(plate, 0.0, 1.0) * PI))
		if inject >= 0.0:
			busy = maxf(busy, sin(clampf(inject, 0.0, 1.0) * PI))
		pole_l = pole_l.lerp(Vector3(0.35, -0.4, -1.0).lerp(Vector3(0.8, -0.9, -0.3), _s("aim") * (1.0 - sprint)), 1.0 - busy)
	if reload < 0.0 and not pistol and plate < 0.0 and inject < 0.0 and knife >= 1.0:
		# too far away on a long gun? the hand slides back along the handguard
		var s := _shoulder(chest, chest_at, "L", wl.origin)
		var reach := ArmIK.reach(_arms["L"]) * 0.97
		var toward_me := g.basis.z
		var slid := 0.0
		for again in 4:
			var over := s.distance_to(wl.origin) - reach
			var by := clampf(over * 1.25, 0.0, HAND_SLIDE - slid)
			wl.origin += toward_me * by
			slid += by
	_arm(skel, "L", wl, fl, chest * pole_l, chest, chest_at)
	gun.transform = body.global_transform.affine_inverse() * skel.global_transform * g


## The left hand while a pistol is aimed: a fist resting on the vest.
func _fist(chest: Basis, chest_at: Vector3) -> Dictionary:
	var rests: Array[Transform3D] = _arms["L"]["rests"]
	var line := (rests[4].origin - rests[2].origin).normalized()
	var fore := (chest * FIST_FOREARM).normalized()
	var turn := Basis(fore, deg_to_rad(FIST_ROLL)) * Basis(Quaternion(line, fore))
	return {"wrist": Transform3D(turn * rests[4].basis, _on_chest(chest, chest_at, FIST_AT)), "fingers": ArmIK.grip("knife", "L")["fingers"]}


## A knife or an armor plate in the hand. Returns the hand's pose, `k` of the way there.
func _hold_thing(what: String, at: Transform3D, wrist: Transform3D, now: Dictionary, k: float) -> Dictionary:
	var thing: Node3D = _things.get(what)
	if thing == null:
		thing = {"knife": Player.make_knife, "plate": Player.make_plate, "injector": Player.make_injector}[what].call()
		body.add_child(thing)
		_things[what] = thing
	thing.transform = body.global_transform.affine_inverse() * get_skeleton().global_transform * at
	var grip := ArmIK.grip(ArmRig.PLATE_GRIP, "L_mag") if what == "plate" else ArmIK.grip("knife", "L")
	if what == "injector":
		at = at * ArmRig.INJECTOR_IN_HAND
	return ArmIK.blend({"wrist": wrist, "fingers": now["fingers"]}, {"wrist": at * (grip["wrist"] as Transform3D), "fingers": grip["fingers"]}, k)


func _show_thing(what: String, on: bool) -> void:
	if _things.has(what):
		(_things[what] as Node3D).visible = on


## Where a shoulder joint is. It comes forward a little when the hand is far away.
func _shoulder(chest: Basis, chest_at: Vector3, s: String, hand: Vector3) -> Vector3:
	var at := _on_chest(chest, chest_at, (_rest["upperarm01." + s] as Transform3D).origin)
	var over := at.distance_to(hand) - ArmIK.reach(_arms[s]) * 0.90
	return at + (hand - at).normalized() * clampf(over, 0.0, SHOULDER_GIVE) if over > 0.0 else at


func _arm(skel: Skeleton3D, s: String, wrist: Transform3D, fingers: Dictionary, pole: Vector3, chest: Basis, chest_at: Vector3) -> void:
	var joint := _shoulder(chest, chest_at, s, wrist.origin)
	# the collar bone follows the joint
	var collar := (_rest["clavicle." + s] as Transform3D).origin
	var collar_at := _on_chest(chest, chest_at, collar)
	var was := chest * _from("clavicle." + s, "upperarm01." + s)
	var turn := Basis(Quaternion(was.normalized(), (joint - collar_at).normalized())) * chest
	_put(skel, "clavicle." + s, turn, collar_at)
	_put(skel, "shoulder01." + s, turn, collar_at + turn * _from("clavicle." + s, "shoulder01." + s))
	ArmIK.solve(skel, _arms[s], joint, wrist.orthonormalized(), pole)
	ArmIK.set_fingers(skel, _arms[s], fingers)


## Where the wrist is on an arm that just swings, like the person in the recording.
func _swing(s: String, chest: Basis, chest_at: Vector3, mix: Array, move: float) -> Transform3D:
	var out := Vector3(1 if s == "L" else -1, 1, 1)
	var at := _phase + (0.0 if s == "L" else 0.5)
	var arm: Dictionary = _arms[s]
	var up := (_curve("upper", at, mix) * out).lerp(Vector3(0.22 * out.x, -1, 0.05), 1.0 - move).normalized()
	var fore := (_curve("fore", at, mix) * out).lerp(Vector3(0.10 * out.x, -1, 0.35), 1.0 - move).normalized()
	up.x = out.x * maxf(up.x * out.x, 0.24)                 # clear of the vest
	fore.x = out.x * maxf(fore.x * out.x, -0.10)
	var half := Basis(chest.get_rotation_quaternion().slerp(Quaternion.IDENTITY, 0.5))
	var joint := _on_chest(chest, chest_at, (_rest["upperarm01." + s] as Transform3D).origin)
	var hand := joint + half * (up.normalized() * float(arm["l_up"]) + fore.normalized() * float(arm["l_fore"]))
	# the hand carries on in line with the forearm, thumb up
	var rests: Array[Transform3D] = arm["rests"]
	var line := (rests[4].origin - rests[2].origin).normalized()
	var now := (half * fore).normalized()
	var turn := Basis(Quaternion(line, now))
	return Transform3D(turn * rests[4].basis, hand)


func _free_arm(skel: Skeleton3D, s: String, chest: Basis, chest_at: Vector3, mix: Array, move: float) -> void:
	var out := 1.0 if s == "L" else -1.0
	var hand := _swing(s, chest, chest_at, mix, move)
	var pole := chest * Vector3(0.35 * out, -0.4, -1.0)
	var up := _s("give_up")
	if up > 0.0:
		hand = hand.interpolate_with(_raised(s, chest, chest_at), up)
		pole = pole.lerp(chest * Vector3(out, -0.7, -0.25), up)
	_arm(skel, s, hand, {}, pole, chest, chest_at)


## Hands up: elbows out at shoulder height, open hands beside the head with the palms to the front.
func _raised(s: String, chest: Basis, chest_at: Vector3) -> Transform3D:
	var out := 1.0 if s == "L" else -1.0
	var rests: Array[Transform3D] = _arms[s]["rests"]
	var line := (rests[4].origin - rests[2].origin).normalized()
	var fore := (chest * Vector3(-0.10 * out, 1.0, 0.12)).normalized()
	var turn := Basis(fore, deg_to_rad(RAISED_ROLL * out)) * Basis(Quaternion(line, fore))
	return Transform3D(turn * rests[4].basis, _on_chest(chest, chest_at, Vector3(0.36 * out, 1.70, 0.12)))


# ---------------------------------------------------------------- one leg
func _hip_joint(s: String, hip: Vector3, pelvis: Basis) -> Vector3:
	var mid := ((_rest["upperleg01.L"] as Transform3D).origin + (_rest["upperleg01.R"] as Transform3D).origin) * 0.5
	return hip + pelvis * ((_rest["upperleg01." + s] as Transform3D).origin - mid)


## The ankle, lifted so that neither the toes nor the heel go into the floor.
func _ankle(s: String, foot: Array) -> Array:
	var rest := (_rest["foot." + s] as Transform3D).origin
	var turn := Basis(Vector3.UP, foot[2]) * Basis(Vector3.RIGHT, deg_to_rad(foot[1]))
	var ball := (_rest["toe2-1." + s] as Transform3D).origin - rest
	var heel := Vector3(0, -rest.y, -0.06)
	var p: Vector3 = foot[0]
	p.y = maxf(p.y, maxf(rest.y + ball.y - (turn * ball).y, -(turn * heel).y))
	return [p, turn]


## How far the hips have to come down for this leg to reach the floor.
func _too_far(s: String, hip: Vector3, pelvis: Basis, foot: Array, straight: float) -> float:
	var from := _hip_joint(s, hip, pelvis)
	var ankle: Vector3 = _ankle(s, foot)[0]
	var flat := Vector2(ankle.x - from.x, ankle.z - from.z).length()
	var most := _leg_len * straight
	return maxf(0.0, (from.y - ankle.y) - sqrt(maxf(most * most - flat * flat, 0.01)))


func _leg(skel: Skeleton3D, s: String, pelvis: Basis, hip: Vector3, foot: Array) -> void:
	var from := _hip_joint(s, hip, pelvis)
	var a := _ankle(s, foot)
	var ankle: Vector3 = a[0]
	var turn: Basis = a[1]
	var l1 := _span("upperleg01." + s, "lowerleg01." + s)
	var l2 := _span("lowerleg01." + s, "foot." + s)
	var to := ankle - from
	var d := clampf(to.length(), absf(l1 - l2) + 0.02, (l1 + l2) * 0.998)
	var u := to.normalized()
	ankle = from + u * d
	# knees go forward, between where the hips face and where the toes point
	var out := 1.0 if s == "L" else -1.0
	var pole := pelvis * Vector3(out * 0.10, 0.1, 1.0) + Basis(Vector3.UP, foot[2]) * Vector3(out * 0.05, 0, 1.0)
	if s == "R" and crouch > 0.0:
		pole = pole.lerp(pelvis * Vector3(-0.25, -0.75, 1.0), crouch * (1.0 - _s("move")))
	var side := (pole - u * pole.dot(u)).normalized()
	var ca := clampf((l1 * l1 + d * d - l2 * l2) / (2.0 * l1 * d), -1.0, 1.0)
	var knee := from + (u * ca + side * sqrt(1.0 - ca * ca)) * l1
	var hinge := side.cross(u)
	var up0 := _from("upperleg01." + s, "lowerleg01." + s)
	var low0 := _from("lowerleg01." + s, "foot." + s)
	var r_up := ArmIK._frame(knee - from, hinge) * ArmIK._frame(up0, Vector3.RIGHT).inverse()
	var r_low := ArmIK._frame(ankle - knee, hinge) * ArmIK._frame(low0, Vector3.RIGHT).inverse()
	_put(skel, "upperleg01." + s, r_up, from)
	_put(skel, "upperleg02." + s, r_up, from + r_up * _from("upperleg01." + s, "upperleg02." + s))
	_put(skel, "lowerleg01." + s, r_low, knee)
	_put(skel, "lowerleg02." + s, r_low, knee + r_low * _from("lowerleg01." + s, "lowerleg02." + s))
	_put(skel, "foot." + s, turn, ankle)
	# the toes stay flat when the heel lifts
	var bend := Basis(turn.x, -deg_to_rad(clampf(float(foot[1]), 0.0, 55.0)) * 0.7) * turn
	for toe in range(1, 6):
		var n := "toe%d-1.%s" % [toe, s]
		_put(skel, n, bend, ankle + turn * _from("foot." + s, n))
