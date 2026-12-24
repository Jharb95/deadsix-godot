class_name RaidBot
extends PvpBot
## A computer player in a raid. Fighting comes from PvpBot. What it does the rest of the time:
##   squads  search containers together, then head for an exit. If a person is in the squad, they follow them
##   cops    walk around the city, go where an alarm rings, and only bother wanted people: first "hands up",
##           and shots only for somebody who shoots or won't listen

const ORDER_TIME := 4.5         # seconds you get to put your hands up
const ORDER_RANGE := 22.0
const CUFF_RANGE := 1.6
const CUFF_TIME := 3.0
const GIVES_UP_FOR := 16.0
const LATE := 150.0             # this many seconds before the end they go for an exit
const AVOIDS := 11.0            # metres: other computer players and cops
const HUNTS := 32.0             # and people
const KEEP := 3.5               # metres between squadmates on the move

var giving_up := 0.0            # hands up for this many more seconds
var searched := 0

var _quota := 4
var _box: LootBox
var _search_t := 0.0
var _way_out: ExitZone
var _wait_t := 0.0
var _call := Vector3.INF        # cops: where the alarm rings
var _rest_t := 0.0
var _orders := {}               # cops: who -> seconds they still have. Below 0: may be shot
var _cuff_t := 0.0
var _curious := 0.0
var _flee_t := 0.0


func _ready() -> void:
	super()
	path_every = randf_range(0.8, 1.2)
	_quota = randi_range(6, 12) if game.big else randi_range(3, 7)


func is_cop() -> bool:
	return fighter.team == RaidGame.COPS


func _skill() -> int:
	return game.bot_skill


func _physics_process(delta: float) -> void:
	if not alive or not game.running:
		_speed = 0.0
		return
	_curious -= delta
	_crouch = move_toward(_crouch, 0.0, delta * 4.0)
	if giving_up > 0.0:
		giving_up -= delta
		_speed = 0.0
		_doing = HANDS_UP
		_pitch = 0.0
		_progress = -1.0
		return
	super(delta)


func hurt_by(who: Node3D) -> void:
	giving_up = 0.0                     # shot anyway
	if who and not is_cop():
		game.quarrel(fighter.team, game.who_is(who).team)
	if is_cop() and who:
		_orders[game.who_is(who).id] = -1.0
	super(who)


## Something loud over there.
func hears(at: Vector3) -> void:
	if _sees or _lost < FORGETS or _curious > 0.0 or giving_up > 0.0:
		return
	_curious = randf_range(5.0, 12.0)
	if is_cop():
		_call = at
	elif randf() < 0.3 and not game.leader_of(fighter.team) is Player:
		_last_seen = at
		_lost = 0.0


func called_to(at: Vector3) -> void:
	_call = at + Vector3(randf_range(-4, 4), 0, randf_range(-4, 4))


# ---------------------------------------------------------------- in a fight
## Robbers came for the loot. They leave others alone unless they run into each other or somebody starts it,
## or the whole city would be dead after a minute.
func _picks_fights(e: Node3D) -> float:
	var f: PvpGame.Fighter = game.who_is(e)
	if is_cop() or e == _enemy or f == null or game.quarrels(fighter.team, f.team):
		return SEES
	if f.team == RaidGame.COPS:
		return 0.0                      # nobody starts with the police
	return AVOIDS if f.bot else HUNTS


## A cop told it to stop, and it won't give up: make a run for it, or shoot.
func told_to_stop(by: Node3D) -> void:
	if randf() < 0.75:
		_flee_t = randf_range(6.0, 11.0)
		_goal = game.away_from(by.global_position, _target_pos)
		_repath = 0.0
		_box = null
	else:
		game.quarrel(fighter.team, RaidGame.COPS)


func _try_shot(s: Dictionary) -> void:
	if is_cop() and not _may_shoot():
		return
	super(s)


## Cops: has this one been told to stop, and didn't they?
func _may_shoot() -> bool:
	var f: PvpGame.Fighter = game.who_is(_enemy)
	if f == null or game.gave_up(f):
		return false
	if f.heard > 0.0 or game.quarrels(RaidGame.COPS, f.team):
		_orders[f.id] = -1.0
	var left: float = _orders.get(f.id, ORDER_TIME)
	if left < 0.0:
		return true
	if _target_pos.distance_to(_enemy.global_position) > ORDER_RANGE:
		return false
	if left == ORDER_TIME:
		game.order(fighter, f)
	_orders[f.id] = left - get_physics_process_delta_time()
	return false


func _dodge(delta: float) -> void:
	_box = null
	_search_t = 0.0
	if not is_cop():
		super(delta)
		return
	var f: PvpGame.Fighter = game.who_is(_enemy)
	var far := _flat(_enemy.global_position - _target_pos).length()
	if f and game.gave_up(f):
		if far > CUFF_RANGE:
			_cuff_t = 0.0
			_walk_to(_enemy.global_position, WALK, delta)
			return
		_cuff_t += delta
		if _cuff_t >= CUFF_TIME:
			_cuff_t = 0.0
			game.arrest(fighter, f)
		return
	_cuff_t = 0.0
	if f and float(_orders.get(f.id, ORDER_TIME)) >= 0.0:
		if far > 9.0:
			_walk_to(_enemy.global_position, RUN if far > ORDER_RANGE else WALK, delta)
		return
	super(delta)


# ---------------------------------------------------------------- the rest of the time
func _roam(delta: float) -> void:
	if _lost < FORGETS:
		_box = null
		super(delta)
		return
	if is_cop():
		_patrol(delta)
		return
	if _flee_t > 0.0:
		_flee_t -= delta
		_walk_to(_goal, RUN, delta)
		return
	var lead: Node3D = game.leader_of(fighter.team)
	if lead and lead != self:
		_stay_with(lead, delta)
	else:
		_rob(delta)


## Each squadmate has a place of its own around the leader.
func _stay_with(lead: Node3D, delta: float) -> void:
	var turn := TAU * float(absi(peer_id) % RaidGame.SQUAD) / RaidGame.SQUAD + 0.6
	var spot := lead.global_position + Vector3(sin(turn), 0, cos(turn)) * 2.4
	var gap := _flat(lead.global_position - _target_pos).length()
	if gap > KEEP + 1.0:
		_following = true
	elif gap < KEEP - 0.6 or _flat(spot - _target_pos).length() < 0.7:
		_following = false
	if _following:
		_walk_to(spot, RUN if gap > 7.0 else WALK, delta)
	elif gap < 1.0:
		_walk_to(spot, WALK * 0.6, delta)          # don't stand in each other's way
	else:
		_look_about(delta)


func _look_about(delta: float) -> void:
	_rest_t -= delta
	if _rest_t <= 0.0:
		_rest_t = randf_range(1.5, 4.0)
		_target_yaw += randf_range(-1.4, 1.4)


func _rob(delta: float) -> void:
	if _way_out == null and (searched >= _quota or game.time_left < LATE):
		_way_out = game.nearest_exit(_target_pos)
	if _way_out:
		if _flat(_way_out.global_position - _target_pos).length() > 2.0:
			_walk_to(_way_out.global_position, RUN, delta)
			_wait_t = 0.0
		else:
			_wait_t += delta
			_look_about(delta)
			if _wait_t > ExitZone.HOLD:
				game.squad_leaves(fighter.team, _way_out)
		return
	if _box == null or not is_instance_valid(_box):
		_box = game.next_box(fighter.team, _target_pos)
		_search_t = 0.0
		_repath = 0.0
		if _box == null:
			searched = _quota
			return
	if _flat(_box.front() - _target_pos).length() > 0.9:
		_walk_to(_box.front(), RUN, delta)
		if _speed == 0.0:
			_box = null              # no way to get there; next_box() doesn't give it twice
		return
	_turn_to(_box.global_position)
	_crouch = move_toward(_crouch, 1.0, delta * 8.0)
	_search_t += delta
	if _search_t > 4.0 + _box.slow():
		searched += 1
		game.bot_searched(self, _box)
		_box = null


func _patrol(delta: float) -> void:
	if _call.is_finite():
		if _flat(_call - _target_pos).length() > 3.0:
			_walk_to(_call, RUN, delta)
			if _speed > 0.0:
				return
		_call = Vector3.INF
		_rest_t = 6.0
	if _rest_t > 0.0:
		_rest_t -= delta
		if fmod(_rest_t, 1.7) < delta:
			_target_yaw += randf_range(-1.6, 1.6)
		return
	if _goal == Vector3.INF or _flat(_goal - _target_pos).length() < 1.5:
		_goal = game.beat(_target_pos)
		_rest_t = randf_range(1.0, 4.0)
		_repath = 0.0
		return
	_walk_to(_goal, WALK * 0.6, delta)
	if _speed == 0.0:
		_goal = Vector3.INF
