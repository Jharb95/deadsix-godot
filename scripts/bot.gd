class_name Bot
extends RemotePlayer
## A computer-controlled teammate (added from the debug menu, single player only).
## Looks like another online player, but this script does the moving and shooting:
##   1. someone's down: run over and revive them
##   2. a zombie in sight: shoot it, and back away if it gets close
##   3. otherwise: stay near you

const NAMES := ["Hudson", "Reyes", "Novak"]
const GUNS := ["m4", "ak47", "mp5"]
const WALK := 4.2
const RUN := 6.6
const SIGHT := 32.0              # how far away it notices zombies
const TOO_CLOSE := 3.2           # backs away from zombies nearer than this
const FOLLOW_START := 7.0        # starts walking when you're this far away...
const FOLLOW_STOP := 2.0         # ...and stops this close to its own spot beside you
const REVIVE_RANGE := 1.8

var god := false
var health := Player.MAX_HEALTH
var mag := 30

var _since_hurt := 99.0
var _bleed := 0.0
var _foe: Zombie = null
var _look_t := 0.0
var _fire_cd := 0.0
var _reload_t := 0.0
var _shell_t := -1.0           # the same for a gun loaded one shell at a time, see ShellReload
var _revive_t := 0.0
var _following := false
var _path := PackedVector3Array()
var _path_i := 0
var _repath := 0.0
var path_every := 0.3          # seconds between looking for the way again


## Puts it somewhere right away (no gliding across the map).
func place(pos: Vector3, yaw: float) -> void:
	global_position = pos
	rotation.y = yaw
	_target_pos = pos
	_target_yaw = yaw
	_path.clear()
	_repath = 0.0


func arm(id: String) -> void:
	_set_gun(id)
	mag = WeaponData.get_stats(id)["mag"]


func _physics_process(delta: float) -> void:
	_speed = 0.0
	if downed:
		_bleed -= delta
		if _bleed <= 0.0:
			downed = false           # out until the next round
		return
	if not alive or game == null or game.game_over:
		return
	_since_hurt += delta
	if _since_hurt > Player.REGEN_DELAY:
		health = minf(Player.MAX_HEALTH, health + Player.REGEN_RATE * delta)
	_repath -= delta
	_look_t -= delta
	if _look_t <= 0.0:
		_look_t = 0.2
		_foe = _find_foe()
	if _foe and (not is_instance_valid(_foe) or not _foe.alive):
		_foe = null

	var hurt_friend := _find_downed()
	if hurt_friend:
		_go_revive(hurt_friend, delta)
	else:
		_revive_t = 0.0
		if _foe and _flat(_foe.global_position - _target_pos).length() < TOO_CLOSE:
			_back_away(delta)
		else:
			_follow(delta)
	_shoot(delta)
	# what the soldier shows
	_doing = 0
	_pitch = 0.0
	_progress = -1.0
	if _shell_t >= 0.0:
		_doing = RELOADING | EMPTY
		_progress = _shell_t
	elif _reload_t > 0.0:
		_doing = RELOADING | EMPTY
		_progress = 1.0 - _reload_t / float(WeaponData.get_stats(gun_id)["reload"])
	elif _speed >= RUN * Tuning.of("player_speed"):
		_doing = SPRINTING
	elif _foe:
		_doing = AIMING
		var to := _foe.global_position + Vector3.UP * 1.2 - _eye()
		_pitch = atan2(to.y, Vector2(to.x, to.z).length())


# ---------------------------------------------------------------- what to do
func _find_foe() -> Zombie:
	var best: Zombie = null
	var best_d := SIGHT
	for z in get_tree().get_nodes_in_group("zombies"):
		if not z.alive or z.rising > 0.0:
			continue
		var d: float = z.global_position.distance_to(_target_pos)
		if d < best_d and _can_see(z):
			best_d = d
			best = z
	return best


func _can_see(z: Zombie) -> bool:
	var q := PhysicsRayQueryParameters3D.create(_eye(), z.global_position + Vector3.UP * 1.2, 1)
	return get_world_3d().direct_space_state.intersect_ray(q).is_empty()


## The closest teammate (you included) who's down and can still be revived.
func _find_downed() -> Node3D:
	var best: Node3D = null
	var best_d := INF
	for p in [game.player] + game.teammates():
		if p == self or not p.downed:
			continue
		var d: float = p.global_position.distance_to(_target_pos)
		if d < best_d:
			best_d = d
			best = p
	return best


func _go_revive(who: Node3D, delta: float) -> void:
	if _flat(who.global_position - _target_pos).length() > REVIVE_RANGE:
		_revive_t = 0.0
		_walk_to(who.global_position, RUN, delta)
		return
	_turn_to(who.global_position)
	_revive_t += delta
	if _revive_t >= game.REVIVE_TIME:
		_revive_t = 0.0
		game.bot_revived(who)


func _back_away(delta: float) -> void:
	var away := _flat(_target_pos - _foe.global_position).normalized()
	_walk_to(_target_pos + away * 3.0, WALK, delta)


func _follow(delta: float) -> void:
	var p: Player = game.player
	var spot: Vector3 = game.bot_spot(self)
	var gap := _flat(p.global_position - _target_pos).length()
	if gap > FOLLOW_START:
		_following = true
	elif _flat(spot - _target_pos).length() < FOLLOW_STOP:
		_following = false
	if _following:
		_walk_to(spot, RUN if gap > 12.0 and _foe == null else WALK, delta)


## Each teammate has its own spot around you, so they don't stand inside each other.
func _side() -> Vector3:
	return [Vector3(2.4, 0, 0.8), Vector3(-2.4, 0, 0.8), Vector3(0, 0, 3.0)][absi(peer_id) % 3]


# ---------------------------------------------------------------- moving
func _walk_to(goal: Vector3, speed: float, delta: float) -> void:
	if _repath <= 0.0:
		_repath = path_every
		var nav := get_world_3d().navigation_map
		_path = NavigationServer3D.map_get_path(nav, _target_pos, NavigationServer3D.map_get_closest_point(nav, goal), true)
		_path_i = 0
	while _path_i < _path.size() and _flat(_path[_path_i] - _target_pos).length() < 0.15:
		_path_i += 1
	if _path_i >= _path.size():
		return
	speed *= Tuning.of("player_speed")
	var step := _flat(_path[_path_i] - _target_pos)
	var move := step.limit_length(speed * delta)
	_target_pos += move
	_target_pos.y = _ground(_path[_path_i].y)
	_speed = speed
	if _foe == null:
		_target_yaw = atan2(-step.x, -step.z)


func _ground(path_y: float) -> float:
	var top := Vector3(_target_pos.x, maxf(_target_pos.y, path_y) + 0.8, _target_pos.z)
	var hit := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(top, top + Vector3.DOWN * 3.0, 1))
	return hit.position.y if not hit.is_empty() else path_y


func _turn_to(at: Vector3) -> void:
	var d := at - _target_pos
	_target_yaw = atan2(-d.x, -d.z)


func _flat(v: Vector3) -> Vector3:
	return Vector3(v.x, 0, v.z)


func _eye() -> Vector3:
	return _target_pos + Vector3.UP * 1.5


# ---------------------------------------------------------------- shooting
func _load_shells(delta: float, full: int) -> void:
	var before := _shell_t
	_shell_t = ShellReload.advance(before, delta, full - mag)
	if ShellReload.went_in(before, _shell_t):
		mag += 1
		Sfx.play_at("%s_shell%d" % [gun_id, mag % 2 + 1], _eye(), -8.0)


## Keeps the gun loaded. True while that keeps its hands busy.
func _load_gun(delta: float, s: Dictionary) -> bool:
	_fire_cd -= delta
	if _shell_t >= 0.0:
		_load_shells(delta, int(s["mag"]))
		return true
	if _reload_t > 0.0:
		_reload_t -= delta
		if _reload_t <= 0.0:
			mag = s["mag"]
			Sfx.play_at(gun_id + "_in", _eye(), -8.0)
		return true
	if mag <= 0 and ShellReload.uses(gun_id):
		if _fire_cd <= 0.0:            # the last shot has been pumped out
			_shell_t = ShellReload.OPEN
		return true
	if mag <= 0:
		_reload_t = s["reload"]
		Sfx.play_at(gun_id + "_out", _eye(), -8.0)
		return true
	return false


func _shoot(delta: float) -> void:
	var s := WeaponData.get_stats(gun_id)
	if _load_gun(delta, s):
		return
	if _foe == null or _revive_t > 0.0 or _speed >= RUN * Tuning.of("player_speed"):
		return
	_turn_to(_foe.global_position)
	if absf(angle_difference(rotation.y, _target_yaw)) > 0.2 or _fire_cd > 0.0 or not _hold.ready_to_shoot() or not _can_see(_foe):
		return
	# a bit slower than you can fire, and less accurate the further away the zombie is
	_fire_cd = 60.0 / float(s["rpm"]) * randf_range(1.4, 2.2)
	mag -= 1
	shot_fx(gun_id)
	var from := muzzle()
	var head := randf() < 0.15
	var at := _foe.global_position + Vector3.UP * (1.6 if head else 1.15)
	var dir := (at - from).normalized()
	if randf() > clampf(1.0 - from.distance_to(at) / 50.0, 0.4, 0.9):
		var off := Vector3(randf_range(-0.6, 0.6), randf_range(-0.2, 0.7), randf_range(-0.6, 0.6))
		FX.tracer(game, from, at + off + dir * 4.0)
		return
	FX.tracer(game, from, at)
	if _foe.take_hit(float(s["dmg"]) * (float(s["head"]) if head else 1.0), head, at, dir, self):
		points += game.power_ups.earned(game.PTS_HEADSHOT if head else game.PTS_KILL)
		_foe = null
	else:
		points += game.power_ups.earned(game.PTS_HIT)


# ---------------------------------------------------------------- health
func take_damage(amount: float, _from_pos: Vector3) -> void:
	if not alive or god:
		return
	health -= amount
	_since_hurt = 0.0
	if health <= 0.0:
		health = 0.0
		alive = false
		downed = true
		_bleed = game.BLEED_OUT
		_reload_t = 0.0
		_shell_t = -1.0
		_revive_t = 0.0


func revive(hp: float) -> void:
	alive = true
	downed = false
	health = hp
	_since_hurt = 0.0
