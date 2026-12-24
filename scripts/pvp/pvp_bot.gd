class_name PvpBot
extends Bot
## A computer player in PvP, run by the host. It keeps a spot warm until a person takes it.
##   1. an enemy in sight: turn, take a moment to react, then shoot in bursts while stepping side to side
##   2. lost sight of them: go and look where they were last
##   3. otherwise: run around the map, usually toward where the fighting is

const GUNS_USED := ["m4", "ak47", "mp5", "uzi", "scar", "rpk", "saiga"]

## react   seconds before the first shot
## miss    how far off the first shots are (radians)
## steady  how much of that is left once they've been aiming at you for SETTLE seconds
## rest    seconds between bursts
const SKILLS := [
	{"react": 0.95, "miss": 0.075, "steady": 0.55, "rest": 1.0},
	{"react": 0.60, "miss": 0.048, "steady": 0.45, "rest": 0.65},
	{"react": 0.32, "miss": 0.030, "steady": 0.35, "rest": 0.35},
]
const SETTLE := 1.6
const SEES := 60.0              # metres
const SEES_SIDE := 0.25         # how far to the side: 1 = only straight ahead, 0 = half of everything
const FEELS := 5.0              # notices anyone this close, whichever way it looks
const FORGETS := 5.0            # seconds it keeps looking for someone it lost
const HALF_WIDE := 0.24         # how wide a body is to a bullet, from the middle

var fighter: PvpGame.Fighter

var _enemy: Node3D = null       # a Player or a RemotePlayer
var _sees := false
var _watched := 0.0             # how long it has had this enemy in sight
var _lost := 99.0               # since it last saw them
var _last_seen := Vector3.ZERO
var _burst := 0
var _side_way := 1.0
var _side_t := 0.0
var _goal := Vector3.INF
var _goal_t := 0.0


func _physics_process(delta: float) -> void:
	_speed = 0.0
	if not alive or not game.running:
		return
	_repath -= delta
	_look_t -= delta
	_lost += delta
	if not is_instance_valid(_enemy) or not _enemy.alive:
		if _sees:
			_lost = 99.0
		_enemy = null
		_sees = false
	if _look_t <= 0.0:
		_look_t = randf_range(0.12, 0.2)
		_look_around()
	var s := WeaponData.get_stats(gun_id)
	var loading := _load_gun(delta, s)
	if _sees:
		_watched += delta
		_lost = 0.0
		_last_seen = _enemy.global_position
		_dodge(delta)
		_turn_to(_enemy.global_position)
		if not loading:
			_try_shot(s)
	else:
		_watched = 0.0
		_roam(delta)
		if not loading and _lost > 2.0 and mag < int(s["mag"]) / 2:
			_top_up(s)
	_show(s)


# ---------------------------------------------------------------- looking
func _look_around() -> void:
	var best: Node3D = null
	var best_d := SEES
	for e: Node3D in game.enemies_of(fighter.team):
		var d := e.global_position.distance_to(_target_pos)
		if e == _enemy:
			d *= 0.6                      # finish what you started
		if d < best_d and d <= _picks_fights(e) and _notices(e, d) and _in_sight(e):
			best_d = d
			best = e
	if best and best != _enemy:
		_watched = 0.0
	_sees = best != null
	if best:
		_enemy = best


## How close somebody has to be before it wants to fight them.
func _picks_fights(_e: Node3D) -> float:
	return SEES


func _notices(e: Node3D, d: float) -> bool:
	if d < FEELS or e == _enemy:
		return true
	var to := _flat(e.global_position - _target_pos).normalized()
	return to.dot(-global_basis.z) > SEES_SIDE


func _in_sight(e: Node3D) -> bool:
	var q := PhysicsRayQueryParameters3D.create(_eye(), game.chest_of(e), 1)
	return get_world_3d().direct_space_state.intersect_ray(q).is_empty()


## Somebody shot it: turn around and look for them.
func hurt_by(who: Node3D) -> void:
	if who == null or _sees:
		return
	_enemy = who
	_last_seen = who.global_position
	_lost = 0.0
	_look_t = minf(_look_t, 0.1)


# ---------------------------------------------------------------- moving
## Side to side while shooting, closer if they're far away, back if they're in your face.
func _dodge(delta: float) -> void:
	_side_t -= delta
	if _side_t <= 0.0:
		_side_t = randf_range(0.5, 1.5)
		_side_way = [-1.0, 1.0, 0.0].pick_random()
	var to := _flat(_enemy.global_position - _target_pos)
	var far := to.length()
	var ahead := to.normalized()
	var go := ahead.cross(Vector3.UP) * _side_way * 2.0
	var likes := 7.0 if WeaponData.get_stats(gun_id)["cls"] in ["Shotgun", "SMG"] else 16.0
	if far > likes * 1.4:
		go += ahead * 2.0
	elif far < likes * 0.35:
		go -= ahead * 2.0
	if go.length() > 0.5:
		_walk_to(_target_pos + go, WALK * 0.8, delta)


func _roam(delta: float) -> void:
	if _lost < FORGETS:
		if _flat(_last_seen - _target_pos).length() > 1.5:
			_walk_to(_last_seen, RUN, delta)
			if _speed == 0.0:
				_lost = FORGETS          # no way to get there
		else:
			_lost = FORGETS              # not here any more
			_target_yaw += randf_range(-2.0, 2.0)
		return
	_goal_t -= delta
	if _goal_t <= 0.0 or _goal == Vector3.INF or _flat(_goal - _target_pos).length() < 2.0:
		_goal_t = randf_range(8.0, 15.0)
		_goal = game.somewhere_to_go(fighter.team)
		_repath = 0.0
	_walk_to(_goal, RUN, delta)
	if _speed == 0.0:
		_goal_t = 0.0                    # as close as it gets: somewhere else then


# ---------------------------------------------------------------- shooting
func _top_up(s: Dictionary) -> void:
	if ShellReload.uses(gun_id):
		_shell_t = ShellReload.REACH
	else:
		_reload_t = s["reload"]
		Sfx.play_at(gun_id + "_out", _eye(), -8.0)


func _skill() -> int:
	return game.skill


func _try_shot(s: Dictionary) -> void:
	var skill: Dictionary = SKILLS[clampi(_skill(), 0, 2)]
	if _watched < skill["react"] or _fire_cd > 0.0 or not _hold.ready_to_shoot():
		return
	if absf(angle_difference(rotation.y, _target_yaw)) > 0.25 or not _in_sight(_enemy):
		return
	if _burst <= 0:
		_burst = randi_range(4, 8) if s["auto"] else randi_range(1, 3)
	_burst -= 1
	_fire_cd = 60.0 / float(s["rpm"]) * randf_range(1.0, 1.15)
	if not s["auto"]:
		_fire_cd += 0.12
	if _burst <= 0:
		_fire_cd += skill["rest"] * randf_range(0.6, 1.4)
	mag -= 1
	fighter.shield = 0.0

	var chest: Vector3 = game.chest_of(_enemy)
	var from := _eye()
	var dist := from.distance_to(chest)
	var aim := (chest - from).normalized()
	var miss: float = skill["miss"] * lerpf(1.0, skill["steady"], clampf((_watched - skill["react"]) / SETTLE, 0.0, 1.0))
	miss *= 1.0 + 0.6 * clampf(game.speed_of(_enemy) / 7.0, 0.0, 1.0)        # running targets are harder to hit
	var off := Vector2(randfn(0.0, miss), randfn(0.0, miss))
	var dmg := 0.0
	var head_any := false
	var end := from + aim * dist
	for p in int(s.get("pellets", 1)):
		var o := (off + Vector2.from_angle(randf() * TAU) * sqrt(randf()) * float(s["ads_spread"])) * dist      # metres off at their distance
		var at := chest + aim.cross(Vector3.UP).normalized() * o.x + Vector3.UP * o.y
		if p == 0:
			end = at
		var tall: float = chest.y - _enemy.global_position.y      # crouched people are smaller targets
		var head := absf(o.x) < 0.11 and o.y > tall * 0.26 and o.y < tall * 0.45
		if head or (absf(o.x) < HALF_WIDE and o.y > -tall * 0.9 and o.y <= tall * 0.26):
			dmg += float(s["dmg"]) * (float(s["head"]) if head else 1.0)
			head_any = head_any or head
	if dmg <= 0.0:
		end = _wall_behind(from, (end - from).normalized())
	game.bot_shot(self, end)
	if dmg > 0.0:
		game.bot_hit(self, _enemy, dmg, head_any, end, aim)


## Where a bullet that missed ends up.
func _wall_behind(from: Vector3, dir: Vector3) -> Vector3:
	var to := from + dir * 120.0
	var hit := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(from, to, 1))
	if hit.is_empty():
		return to
	FX.impact(game, hit.position, hit.normal)
	return hit.position


# ---------------------------------------------------------------- what the soldier shows
func _show(s: Dictionary) -> void:
	_doing = 0
	_pitch = 0.0
	_progress = -1.0
	if _shell_t >= 0.0:
		_doing = RELOADING | (EMPTY if mag <= 0 else 0)
		_progress = _shell_t
	elif _reload_t > 0.0:
		_doing = RELOADING | (EMPTY if mag <= 0 else 0)
		_progress = 1.0 - _reload_t / float(s["reload"])
	elif _sees:
		_doing = AIMING
		var to: Vector3 = game.chest_of(_enemy) - _eye()
		_pitch = atan2(to.y, Vector2(to.x, to.z).length())
	elif _speed >= RUN * Tuning.of("player_speed"):
		_doing = SPRINTING
