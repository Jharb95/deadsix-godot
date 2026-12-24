class_name PvpGame
extends GameMode
## PvP: two teams of four (see teams.gd), first to KILLS_TO_WIN. Bots fill every spot nobody has
## taken. People can join and leave whenever they like: they take over a bot's spot, and a bot
## takes over again when they go.
##
## Online: everybody moves, aims and decides what they hit on their own computer, and sends that
## around. The host keeps the health, the kills and the clock, picks where people come back, and
## runs the bots. Everything the host decides goes out with _tell(); _roster is the full list of
## who is playing, sent whenever it changes, so a new arrival needs nothing else to catch up.

const SLOTS := 8                  # even ones play for team 0, odd ones for team 1
const KILLS_TO_WIN := 40
const MATCH_TIME := 600.0
const RESPAWN := 4.0
const SHIELD := 1.5               # seconds you can't be hurt after coming back, or until you shoot
const NEXT_MATCH := 12.0
const HEARD_FOR := 1.6            # how long someone who fired shows on the enemy's minimap
const RANDOM_SPAWNS := 40
const SIDEARM := "jericho"
const BOT_NAMES := ["Hudson", "Reyes", "Novak", "Mercer", "Okafor", "Lindqvist", "Tanaka", "Doyle"]


## One of the eight spots, and how whoever is in it is doing.
class Fighter extends RefCounted:
	var id := 0                   # the player's network id; bots have negative ones
	var name := ""
	var team := 0
	var bot := false
	var kills := 0
	var deaths := 0
	var alive := false
	var flags := 0                # extra things another mode wants everybody to know, see RaidGame
	var life := 0                 # goes up every time anyone comes back, so late news about an old life is ignored
	var gun := "m4"
	var body: RemotePlayer = null # what you see of them; null for yourself and the dead
	# only the host keeps these
	var hp := 0.0
	var since_hurt := 99.0
	var back_in := 1.0
	var shield := 0.0
	var extra := {}               # whatever else another mode has to remember about them
	# this computer only
	var heard := 0.0

	func pack() -> Array:
		return [id, name, team, bot, kills, deaths, alive, life, gun, flags]

	static func unpack(a: Array) -> Fighter:
		var f := Fighter.new()
		f.id = a[0]
		f.name = a[1]
		f.team = a[2]
		f.bot = a[3]
		f.kills = a[4]
		f.deaths = a[5]
		f.alive = a[6]
		f.life = a[7]
		f.gun = a[8]
		f.flags = a[9]
		return f


var slots: Array[Fighter] = []
var score := [0, 0]
var time_left := MATCH_TIME
var running := false              # false before the first match and while the final score is up
var skill := 1
var me: Fighter = null
var board: PvpHud

var _places: Array[Vector3] = []  # where people can come back (host)
var _sides := [Vector3.ZERO, Vector3.ZERO]      # where each team starts the match
var _first_wave := false
var _next_life := 1
var _next_t := 0.0
var _send_t := 0.0
var _hits := {}                   # what you hit this frame, so a shotgun sends one message and not ten


func _ready() -> void:
	Tuning.replace_all({})
	open_map()
	_close_shop()
	add_player()
	player.alive = false
	player.set_loadout([my_gun(), SIDEARM])
	player.fired.connect(_on_fired)
	hud = HUD.new()
	add_child(hud)
	hud.setup(player, self)
	hud.only_fighting()
	board = PvpHud.new()
	board.game = self
	add_child(board)
	add_menus()
	_make_minimap()
	hud.show_message("GET READY", "", 30.0)
	player.global_position = (map.get_node("PlayerStart") as Marker3D).global_position
	if not is_host:
		Net.report_loaded()
		return
	skill = Settings.pvp_skill
	for i in SLOTS:
		slots.append(null)
		_put_bot(i)
	_put(0, Net.my_id(), Net.my_name(), false)
	Net.peer_loaded.connect(_person_arrived)
	Net.code_ready.connect(func(_c, _l, _ok): board.show_code())
	await _find_places()
	for id in Net.loaded:
		_person_arrived(id)
	_new_match()


func _exit_tree() -> void:
	_stop()


## PvP has no points to spend, so nothing is for sale.
func _close_shop() -> void:
	if map.has_node("WallBuys"):
		for n in map.get_node("WallBuys").get_children():
			n.queue_free()
	for p in map.find_children("*", "GunPress", true, false):
		p.remove_from_group("interactable")
	for p in map.find_children("*", "PerkMachine", true, false):
		p.remove_from_group("interactable")


static func my_gun() -> String:
	return Settings.pvp_gun if WeaponData.WEAPONS.has(Settings.pvp_gun) else "m4"


# ---------------------------------------------------------------- who's playing
func find(id: int) -> Fighter:
	for f in slots:
		if f and f.id == id:
			return f
	return null


## The other people (no bots): everyone who has to be told things.
func _people() -> Array[int]:
	var out: Array[int] = []
	if online:
		for f in slots:
			if f and not f.bot and f.id != Net.my_id():
				out.append(f.id)
	return out


## Calls one of the functions below on everybody else's computer.
func _tell(what: StringName, args: Array) -> void:
	for id in _people():
		callv("rpc_id", [id, what] + args)


func _put(slot: int, id: int, player_name: String, bot: bool) -> void:
	var old := slots[slot]
	if old and old.body:
		old.body.queue_free()
	var f := Fighter.new()
	f.id = id
	f.name = player_name
	f.bot = bot
	f.team = team_of(slot)
	f.gun = PvpBot.GUNS_USED.pick_random() if bot else my_gun()
	slots[slot] = f
	if id == Net.my_id():
		me = f


func _put_bot(slot: int) -> void:
	_put(slot, -1 - slot, bot_name(slot), true)


# these change when another mode is built on this one (raid/raid_game.gd)
func team_of(slot: int) -> int:
	return slot % 2


func bot_name(slot: int) -> String:
	return BOT_NAMES[slot]


func team_color(team: int) -> Color:
	return Teams.color(team)


func dress(_model: Node3D, _team: int) -> void:
	pass


func _new_bot() -> PvpBot:
	return PvpBot.new()


## What this soldier looks like. "" is the normal one.
func look_of(team: int) -> String:
	return Teams.LIST[team]["look"]


## A bot's spot on this team, or -1 if it's all people. The bot with the fewest kills makes room.
func _bot_slot(team: int) -> int:
	var best := -1
	for i in slots.size():
		if slots[i].bot and slots[i].team == team and (best < 0 or slots[i].kills < slots[best].kills):
			best = i
	return best


func _count_people(team: int) -> int:
	return slots.filter(func(f: Fighter): return not f.bot and f.team == team).size()


## Host: somebody's map has loaded, so they can come in.
func _person_arrived(id: int) -> void:
	if find(id) or not Net.players.has(id):
		return
	var team := 0 if _count_people(0) < _count_people(1) else 1
	var slot := _bot_slot(team)
	if slot < 0:
		slot = _bot_slot(Teams.other(team))
	if slot < 0:
		return
	var who: String = Net.players[id]["name"]
	_put(slot, id, who if who != "" else "Player", false)
	_send_roster()
	_note("%s joined %s" % [slots[slot].name, Teams.title(slots[slot].team)])


## Called by Net, on every computer. Only the host does something about it.
func on_peer_left(id: int) -> void:
	if not is_host:
		return
	for i in slots.size():
		if slots[i] and slots[i].id == id:
			var who := slots[i].name
			_put_bot(i)
			_send_roster()
			_note("%s left. %s takes over." % [who, slots[i].name])


func switch_team() -> void:
	if is_host:
		_wants_switch(Net.my_id())
	else:
		_switch.rpc_id(1)


@rpc("any_peer", "reliable")
func _switch() -> void:
	if is_host:
		_wants_switch(multiplayer.get_remote_sender_id())


## You trade places with a bot from the other team, and keep your own kills and deaths.
func _wants_switch(id: int) -> void:
	var f := find(id)
	if f == null or f.bot or not running:
		return
	var from := slots.find(f)
	var to := _bot_slot(Teams.other(f.team))
	if to < 0:
		return
	_put(to, id, f.name, false)
	slots[to].kills = f.kills
	slots[to].deaths = f.deaths
	if f.body:
		f.body.queue_free()
		f.body = null
	_put_bot(from)
	_send_roster()
	_note("%s switched to %s" % [f.name, Teams.title(slots[to].team)])


func _send_roster() -> void:
	var list := slots.map(func(f: Fighter): return f.pack())
	_tell(&"_roster", [list, score, time_left, running])
	_after_roster()


@rpc("authority", "reliable")
func _roster(list: Array, p_score: Array, left: float, p_running: bool) -> void:
	var before := {}
	for f in slots:
		before[f.id] = f
	slots.clear()
	for a in list:
		var f := Fighter.unpack(a)
		var old: Fighter = before.get(f.id)
		if old and f.alive and old.team == f.team and old.life == f.life:
			f.body = old.body
			f.heard = old.heard
			old.body = null
		slots.append(f)
		if f.id == Net.my_id():
			me = f
	for f: Fighter in before.values():
		if f.body:
			f.body.queue_free()
	score = p_score
	time_left = left
	running = p_running
	_after_roster()


func _after_roster() -> void:
	# if you were taken out of your body (switched teams), you wait to come back
	if me and not me.alive and player.alive:
		player.health = 0.0
		player.alive = false
	for f in slots:
		if f.alive and f != me and f.body == null:
			_make_body(f)
	board.refresh()


func _make_body(f: Fighter) -> void:
	var r: RemotePlayer = _new_bot() if f.bot and is_host else RemotePlayer.new()
	r.peer_id = f.id
	r.player_name = f.name
	r.game = self
	if r is PvpBot:
		r.fighter = f
	r.look = look_of(f.team)
	add_child(r)
	r._set_gun(f.gun)
	r.add_child(PvpBody.new(r, f.team, me == null or f.team != me.team))
	r.global_position = Vector3.DOWN * 50.0      # out of sight until we hear where they are
	r._target_pos = r.global_position
	f.body = r


# ---------------------------------------------------------------- what bots and the minimap ask
## Everyone this team can shoot right now.
func enemies_of(team: int) -> Array:
	var out := []
	for f in slots:
		if f.team == team or not f.alive or f.shield > 0.0:
			continue
		if f == me:
			out.append(player)
		elif f.body:
			out.append(f.body)
	return out


func chest_of(who: Node3D) -> Vector3:
	var down: float = who.crouch if who is Player else who._crouch
	return who.global_position + Vector3.UP * lerpf(1.25, 0.8, down)


func speed_of(who: Node3D) -> float:
	return Vector2(who.velocity.x, who.velocity.z).length() if who is Player else who._speed


## Where a bot with nothing to do goes: mostly near an enemy, sometimes anywhere.
func somewhere_to_go(team: int) -> Vector3:
	var foes := enemies_of(team)
	if not foes.is_empty() and randf() < 0.65:
		var near: Vector3 = (foes.pick_random() as Node3D).global_position
		return _walkable(near + Vector3(randf_range(-9, 9), 0, randf_range(-9, 9)))
	return _places.pick_random() if not _places.is_empty() else player.global_position


## Your own team, for the minimap.
func teammates() -> Array:
	var out := []
	for f in slots:
		if me and f != me and f.team == me.team and f.body:
			out.append(f.body)
	return out


func foes_heard() -> Array:
	var out := []
	for f in slots:
		if me and f.team != me.team and f.body and f.heard > 0.0:
			out.append(f.body.global_position)
	return out


# ---------------------------------------------------------------- update
func _process(delta: float) -> void:
	for f in slots:
		f.heard -= delta
	if running:
		time_left = maxf(0.0, time_left - delta)
	if is_host:
		_referee(delta)
	_flush_hits()
	_send_t -= delta
	if _send_t <= 0.0:
		_send_t = 0.05
		_send_states()


func _referee(delta: float) -> void:
	if not running:
		if _next_t > 0.0:
			_next_t -= delta
			if _next_t <= 0.0:
				_new_match()
		return
	for f in slots:
		if f.alive:
			f.shield -= delta
			f.since_hurt += delta
			if f.since_hurt > Player.REGEN_DELAY:
				f.hp = minf(Player.MAX_HEALTH, f.hp + Player.REGEN_RATE * delta)
			continue
		f.back_in -= delta
		if f.back_in <= 0.0:
			_bring_back(f)
	_first_wave = false
	if time_left <= 0.0 or score[0] >= KILLS_TO_WIN or score[1] >= KILLS_TO_WIN:
		running = false
		_next_t = NEXT_MATCH
		_send_roster()
		_tell(&"_match_over", [])
		_match_over()


func _new_match() -> void:
	score = [0, 0]
	time_left = MATCH_TIME
	running = true
	_first_wave = true
	for f in slots:
		if f.body:
			f.body.queue_free()
			f.body = null
		f.kills = 0
		f.deaths = 0
		f.alive = false
		f.back_in = 0.0
	_send_roster()
	_tell(&"_match_on", [])
	_match_on()


@rpc("authority", "reliable")
func _match_on() -> void:
	player.input_enabled = not _pause.visible
	board.close_final()
	Sfx.play("round_start", -6.0)


@rpc("authority", "reliable")
func _match_over() -> void:
	player.input_enabled = false
	hud.show_message("", "", 0.0)
	board.show_final(NEXT_MATCH)
	Sfx.play("round_end", -4.0)


func set_paused(p: bool) -> void:
	super(p)
	if not running:
		player.input_enabled = false


# ---------------------------------------------------------------- coming back
## Every place somebody can walk to from the player start: some of the map's own spots, and some picked at random.
func _find_places() -> void:
	var nav := get_world_3d().navigation_map
	var home := (map.get_node("PlayerStart") as Marker3D).global_position
	var grounds := map.find_children("*", "NavigationRegion3D", true, false).map(func(r): return r.get_rid())
	if map is NavigationRegion3D:
		grounds.append(map.get_rid())
	var since := Time.get_ticks_msec()
	var ticks := 0
	# The walkable ground needs a moment to load, a big map's longer. It's worked out between frames, so a slow
	# computer that's still busy with the first picture needs more time: only give up after enough of both.
	while ticks < 600 or Time.get_ticks_msec() - since < 15000:
		await get_tree().physics_frame
		ticks += 1
		# its own ground, that is: the place you came from can still be there for a moment
		if NavigationServer3D.map_get_iteration_id(nav) > 0 and NavigationServer3D.map_get_closest_point_owner(nav, home) in grounds:
			break
	var maybe: Array[Vector3] = [home]
	for m: Node3D in map.get_node("ZombieSpawns").get_children():
		maybe.append(m.global_position)
	for i in RANDOM_SPAWNS:
		maybe.append(NavigationServer3D.map_get_random_point(nav, 1, true))
	for p in maybe:
		var path := NavigationServer3D.map_get_path(nav, home, p, true)
		if not path.is_empty() and path[-1].distance_to(p) < 1.0:
			_places.append(path[-1])
	if _places.is_empty():
		_places.append(home)
	# the teams start as far from each other as the map allows
	var most := -1.0
	for a in _places:
		for b in _places:
			if a.distance_to(b) > most:
				most = a.distance_to(b)
				_sides = [a, b]


func _pick_place(f: Fighter) -> Vector3:
	var foes := enemies_of(f.team)
	var friends := []
	for o in slots:
		if o != f and o.alive and o.team == f.team:
			friends.append(player if o == me else o.body)
	var best := _places[0]
	var best_score := -INF
	for p in _places:
		var s := randf() * 6.0
		for m: Node3D in friends:
			if m and m.global_position.distance_to(p) < 1.6:
				s -= 60.0                       # not inside each other
		if _first_wave:
			s -= p.distance_to(_sides[f.team]) * 1.5
		else:
			var near := 40.0
			for e: Node3D in foes:
				var d := e.global_position.distance_to(p)
				near = minf(near, d)
				if d < 45.0 and _clear(chest_of(e), p + Vector3.UP * 1.3):
					s -= 25.0
			s += near - (30.0 if near < 12.0 else 0.0)
		if s > best_score:
			best_score = s
			best = p
	return best


func _clear(a: Vector3, b: Vector3) -> bool:
	return get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(a, b, 1)).is_empty()


func _bring_back(f: Fighter) -> void:
	var at := _pick_place(f)
	var look := _sides[Teams.other(f.team)] as Vector3 if _first_wave else (map.get_node("PlayerStart") as Node3D).global_position
	var d := look - at
	var yaw := atan2(-d.x, -d.z) if Vector2(d.x, d.z).length() > 1.0 else randf() * TAU
	f.hp = Player.MAX_HEALTH
	f.since_hurt = 99.0
	f.shield = SHIELD
	if f.bot:
		f.gun = PvpBot.GUNS_USED.pick_random()
	var life := _next_life
	_next_life += 1
	_tell(&"_back", [f.id, life, at, yaw, f.gun])
	_back(f.id, life, at, yaw, f.gun)


@rpc("authority", "reliable")
func _back(id: int, life: int, at: Vector3, yaw: float, gun: String) -> void:
	var f := find(id)
	if f == null:
		return
	f.life = life
	f.alive = true
	f.gun = gun
	if f == me:
		f.gun = my_gun()
		player.look = look_of(f.team)
		player.set_loadout([f.gun, SIDEARM])
		player.global_position = at + Vector3.UP * 0.1
		player.rotation.y = yaw
		player.pitch = 0.0
		player.revive(Player.MAX_HEALTH)
		hud.show_message(Teams.title(f.team) if f.deaths == 0 else "", "You're on the %s team" % ("blue" if Teams.color(f.team).b > Teams.color(f.team).r else "red") if f.deaths == 0 else "", 2.5, Teams.color(f.team))
		return
	if f.body:
		f.body.queue_free()
	_make_body(f)
	f.body.global_position = at
	f.body.rotation.y = yaw
	f.body._target_pos = at
	f.body._target_yaw = yaw
	f.body._was_at = at
	if f.body is PvpBot:
		f.body.arm(gun)


# ---------------------------------------------------------------- where everyone is
func _send_states() -> void:
	if not online or me == null:
		return
	if me.alive and player.alive:
		var g := player.current_gun()
		_tell(&"_state", [me.id, me.life, player.global_position, player.global_rotation.y,
			Vector2(player.velocity.x, player.velocity.z).length(), player.crouch, g.id, player.pitch, player.doing(), player.doing_progress()])
	if is_host:
		for f in slots:
			if f.bot and f.alive and f.body:
				var b := f.body
				_tell(&"_state", [f.id, f.life, b._target_pos, b._target_yaw, b._speed, b._crouch, b.gun_id, b._pitch, b._doing, b._progress])


## People speak for themselves, the host speaks for the bots.
func _may_speak_for(id: int) -> bool:
	var from := multiplayer.get_remote_sender_id()
	return from == id or (from == 1 and id < 0)


@rpc("any_peer", "unreliable_ordered")
func _state(id: int, life: int, pos: Vector3, yaw: float, speed: float, crouch: float, gun: String, pitch: float, doing: int, progress: float) -> void:
	var f := find(id)
	if f == null or f.life != life or not f.alive or f.body == null or not _may_speak_for(id):
		return
	if f.body.global_position.distance_to(pos) > 8.0:      # just heard of them: put them there, don't slide them across the map
		f.body.global_position = pos
		f.body._was_at = pos
	f.body.apply_state(pos, yaw, speed, crouch, gun if WeaponData.WEAPONS.has(gun) else "m4", true, false, 0, pitch, doing, progress)


# ---------------------------------------------------------------- shooting
func _on_fired(gun: String) -> void:
	if me:
		me.shield = 0.0
		_tell(&"_shot", [me.id, gun, Vector3.INF])


## end: where the bullet went, or INF to work it out from where they're looking.
@rpc("any_peer", "unreliable")
func _shot(id: int, gun: String, end: Vector3) -> void:
	var f := find(id)
	if f and _may_speak_for(id) and WeaponData.WEAPONS.has(gun):
		f.shield = 0.0
		_show_shot(f, gun, end)


func _show_shot(f: Fighter, gun: String, end: Vector3) -> void:
	f.heard = HEARD_FOR
	if f.body == null:
		return
	f.body.shot_fx(gun)
	if not end.is_finite():
		var from := f.body.global_position + Vector3.UP * lerpf(1.6, 1.05, f.body._crouch)
		var dir := Vector3.FORWARD.rotated(Vector3.RIGHT, f.body._pitch).rotated(Vector3.UP, f.body._target_yaw)
		var hit := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(from, from + dir * 120.0, 1))
		end = from + dir * 120.0 if hit.is_empty() else hit.position
	FX.tracer(self, f.body.muzzle(), end)


## Host only, called by the bots.
func bot_shot(b: PvpBot, end: Vector3) -> void:
	_show_shot(b.fighter, b.gun_id, end)
	_tell(&"_shot", [b.peer_id, b.gun_id, end])


func bot_hit(b: PvpBot, who: Node3D, dmg: float, head: bool, at: Vector3, dir: Vector3) -> void:
	if who != player:
		FX.blood(self, at, dir, head)
	_deal(b.fighter, me if who == player else find(who.peer_id), dmg, head, false, dir)


## One of your bullets hit someone (see PvpBody.take_hit).
func i_hit(id: int, dmg: float, head: bool, melee: bool, dir: Vector3) -> void:
	var f := find(id)
	if f == null or me == null:
		return
	var h: Dictionary = _hits.get_or_add(id, {"life": f.life, "dmg": 0.0, "head": false, "melee": melee, "dir": dir})
	h.dmg += dmg
	h.head = h.head or head


func _flush_hits() -> void:
	for id in _hits:
		var h: Dictionary = _hits[id]
		if is_host:
			var f := find(id)
			if f and f.life == h.life:
				_deal(me, f, h.dmg, h.head, h.melee, h.dir)
		else:
			_hit.rpc_id(1, id, h.life, h.dmg, h.head, h.melee, h.dir)
	_hits.clear()


@rpc("any_peer", "reliable")
func _hit(id: int, life: int, dmg: float, head: bool, melee: bool, dir: Vector3) -> void:
	var by := find(multiplayer.get_remote_sender_id())
	var f := find(id)
	if is_host and by and f and f.life == life and is_finite(dmg) and dir.is_finite():
		_deal(by, f, dmg, head, melee, dir)


## The player script reports every hit here. There are no points in PvP.
func on_zombie_hit(_p: Player, _z: Node, _head: bool, _killed: bool, _melee: bool, _first: bool) -> void:
	pass


# ---------------------------------------------------------------- health and dying (host)
func _deal(by: Fighter, to: Fighter, dmg: float, head: bool, melee: bool, dir: Vector3) -> void:
	if not running or by == null or to == null or not to.alive or by.team == to.team or to.shield > 0.0 or dmg <= 0.0:
		return
	to.hp = maxf(0.0, to.hp - dmg)
	to.since_hurt = 0.0
	var from: Vector3 = player.global_position if by == me else (by.body.global_position if by.body else Vector3.ZERO)
	if to == me:
		_hurt(dmg, to.hp, from)
	elif not to.bot:
		_hurt.rpc_id(to.id, dmg, to.hp, from)
	elif to.body is PvpBot:
		(to.body as PvpBot).hurt_by(player if by == me else by.body)
	if to.hp > 0.0:
		return
	to.back_in = RESPAWN
	by.kills += 1
	to.deaths += 1
	score[by.team] += 1
	var gun := "knife" if melee else (player.current_gun().id as String if by == me else (by.body.gun_id if by.body else by.gun))
	_tell(&"_killed", [by.id, to.id, gun, head, dir])
	_killed(by.id, to.id, gun, head, dir)
	_send_roster()


## left: the health the host says you have now.
@rpc("authority", "reliable")
func _hurt(dmg: float, left: float, from: Vector3) -> void:
	if not player.alive:
		return
	player.health = left + dmg
	player.take_damage(dmg, from)


@rpc("authority", "reliable")
func _killed(by_id: int, id: int, gun: String, head: bool, dir: Vector3) -> void:
	var by := find(by_id)
	var f := find(id)
	if by == null or f == null:
		return
	f.alive = false
	board.add_kill(by, f, gun, head)
	if f == me:
		player.health = 0.0
		player.alive = false
		player.reloading = false
		board.wait_to_return(by.name, by.team, RESPAWN)
	elif f.body:
		(f.body.find_children("*", "PvpBody", false, false)[0] as PvpBody).fall(dir, head)
		f.body = null
	if by == me:
		player.kills += 1
		if head:
			player.headshots += 1
		player.hit_confirmed.emit(head, true)


# ---------------------------------------------------------------- messages, and the pause menu
func _note(text: String) -> void:
	_tell(&"_say", [text])
	_say(text)


@rpc("authority", "reliable")
func _say(text: String) -> void:
	board.add_line(text)


func _more_in_pause_menu(box: VBoxContainer) -> void:
	var row := HBoxContainer.new()
	var l := Label.new()
	l.text = "Your gun"
	l.custom_minimum_size.x = 120
	row.add_child(l)
	row.add_child(gun_picker())
	box.add_child(row)
	_button(box, "Switch team", func():
		set_paused(false)
		switch_team())
	if online and is_host:
		_button(box, "Copy join code", func(): DisplayServer.clipboard_set(Net.join_code if Net.join_code != "" else Net.local_code))


## A list of every gun. What you pick is in your hands the next time you come back.
static func gun_picker() -> OptionButton:
	var pick := OptionButton.new()
	for id in WeaponData.WEAPONS:
		if id == SIDEARM:
			continue
		pick.add_item(WeaponData.get_stats(id)["name"])
		pick.set_item_metadata(pick.item_count - 1, id)
		if id == my_gun():
			pick.selected = pick.item_count - 1
	pick.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	pick.item_selected.connect(func(i: int):
		Settings.pvp_gun = pick.get_item_metadata(i)
		Settings.save_settings())
	return pick
