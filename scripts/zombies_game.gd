extends GameMode
## Zombies mode: loads the map, spawns you, runs the rounds, pays out points,
## and handles pause and game over.
##
## Online (up to 4 players): the host's computer runs the zombies, the rounds and
## the Mystery Box and sends them to everyone. Each player moves and aims on their
## own computer and sends where they are ~20 times a second. Points and guns are
## your own. When you go down a teammate can revive you (hold E); if nobody does
## in 30 seconds you're out until the next round. Everyone down = game over.

const MAX_ALIVE := 24
## Zombies per round (one player). After the list, each round adds MORE_PER_ROUND.
const ROUND_ZOMBIES := [6, 8, 13, 18, 24]
const MORE_PER_ROUND := 6
const INTERMISSION := 9.0
const BLEED_OUT := 30.0
const REVIVE_TIME := 2.5
const DEBUG_MAX_ZOMBIES := 60
const BOSS_WAIT := 5.0         # seconds into a boss round before he comes
const BOSS_CROWD := 0.5        # share of the normal zombies that come along with him
const BOSS_POINTS := 1000      # for everyone, when he's dead

## Points (same economy as the browser version)
const PTS_HIT := 10
const PTS_KILL := 60
const PTS_HEADSHOT := 100
const PTS_MELEE := 130

var round_num := 0
var to_spawn := 0
var alive_count := 0
var spawn_t := 0.0
var between := 3.0          # countdown to the next round
var in_round := false
var spawns: Array[Marker3D] = []
var time_alive := 0.0

var debug_free_box := false
var debug_no_spawns := false
var debug_bots_god := false
var scores: Records.Run         # this game against your best on this map

# online
var started := false        # online: everyone has loaded and the host said go
var remotes := {}           # peer id -> RemotePlayer
var zombies := {}           # zombie id -> Zombie
var _next_zid := 1
var _send_t := 0.0
var _snap_t := 0.0
var _target_t := 0.0
var _wait_t := 0.0
var _bleed := 0.0           # seconds left before a downed player is out for the round
var _out := false           # bled out: watching until the next round
var _revive_target := 0
var _revive_t := 0.0
var _boss_due := 0.0        # > 0: the boss is on his way
var _get_up := 0.0          # Second Wind on your own: seconds until you're back up

var _over: Control


func _ready() -> void:
	scores = Records.Run.new(Settings.map_id)
	open_map()
	for m in map.get_node("ZombieSpawns").get_children():
		spawns.append(m)
	add_player()
	player.global_position = _start_spot(player.net_id)
	player.give_weapon("jericho")
	player.died.connect(_on_player_died)
	player.fired.connect(_on_player_fired)

	hud = HUD.new()
	add_child(hud)
	hud.setup(player, self)
	hud.show_best(scores.hud_text(0))

	_setup_box()
	for p: GunPress in map.find_children("*", "GunPress", true, false):
		p.game = self
		presses.append(p)
	for m: PerkMachine in map.find_children("*", "PerkMachine", true, false):
		m.game = self
		machines.append(m)
	player.perks_changed.connect(_on_perks_changed)
	var perk_bar := PerkBar.new()
	perk_bar.player = player
	hud.add_child(perk_bar)
	var boss_bar := BossBar.new()
	boss_bar.game = self
	hud.add_child(boss_bar)
	power_ups = PowerUps.new()
	power_ups.game = self
	add_child(power_ups)
	debug = DebugMenu.new()
	debug.game = self
	add_child(debug)
	_make_minimap()

	add_menus()
	if online:
		hud.show_message("WAITING FOR PLAYERS", "", 30.0)
		Net.report_loaded()
	else:
		started = true


func _exit_tree() -> void:
	scores.bank(round_num, player.kills)     # leaving halfway still counts
	_stop()
	if not is_host:
		Tuning.replace_all({})     # those were the host's


## Where each player starts: side by side at the map's start marker.
func _start_spot(id: int) -> Vector3:
	var start := map.get_node("PlayerStart") as Marker3D
	var ids := Net.players.keys() if online else [1]
	ids.sort()
	var i := maxi(ids.find(id), 0)
	var side := start.global_basis.x
	return start.global_position + side * (float(i) - (ids.size() - 1) * 0.5) * 1.6


# ---------------------------------------------------------------- update
func _process(delta: float) -> void:
	if online:
		_net_process(delta)
	if not started or game_over:
		return
	time_alive += delta
	_update_down(delta)
	_update_revive(delta)
	if not is_host:
		return
	_target_t -= delta
	if _target_t <= 0.0:
		_target_t = 0.5
		_retarget()
	if _everyone_down():
		if online:
			_game_over.rpc(round_num)
		else:
			_show_game_over(round_num)
		return
	if not in_round:
		between -= delta
		if between <= 0.0:
			_begin_round(round_num + 1)
		return
	spawn_t -= delta
	if to_spawn > 0 and alive_count < MAX_ALIVE and spawn_t <= 0.0 and not debug_no_spawns:
		spawn_t = maxf(0.35, 2.0 - round_num * 0.12)
		_spawn_zombie()
	if _boss_due > 0.0 and not debug_no_spawns:
		_boss_due -= delta
		if _boss_due <= 0.0:
			_spawn_boss()
	if to_spawn <= 0 and alive_count <= 0 and _boss_due <= 0.0:
		_finish_round()


func teammates() -> Array:
	return remotes.values()


## Everyone who can be chased: you (if up) and the other players who are up.
func _targets() -> Array:
	var t := []
	if player.alive:
		t.append(player)
	for r in remotes.values():
		if r.alive:
			t.append(r)
	return t


func _retarget() -> void:
	var t := _targets()
	if t.is_empty():
		return
	for z in get_tree().get_nodes_in_group("zombies"):
		if z.puppet:
			continue
		var best: Node3D = null
		var bd := INF
		for p in t:
			var d: float = (p as Node3D).global_position.distance_squared_to(z.global_position)
			if d < bd:
				bd = d
				best = p
		z.target = best


func _everyone_down() -> bool:
	if player.alive or _get_up > 0.0:
		return false
	for r in remotes.values():
		if r.alive:
			return false
	return true


# ---------------------------------------------------------------- rounds
func _zombie_count(n: int) -> int:
	var listed := ROUND_ZOMBIES.size()
	var base: int = ROUND_ZOMBIES[n - 1] if n <= listed else ROUND_ZOMBIES[-1] + (n - listed) * MORE_PER_ROUND
	# more players, more zombies (like the old games)
	var players := 1 + remotes.size()
	return int(base * (1.0 + 0.5 * (players - 1)))


func _begin_round(n: int) -> void:
	if online:
		_round_started.rpc(n)
	else:
		_round_started(n)
	to_spawn = _zombie_count(n)
	_boss_due = 0.0
	if is_boss_round(n):
		to_spawn = int(to_spawn * BOSS_CROWD)
		_boss_due = BOSS_WAIT
	spawn_t = 1.0


@rpc("authority", "call_local", "reliable")
func _round_started(n: int) -> void:
	round_num = n
	in_round = true
	power_ups.new_round()
	hud.show_round(n, n == 1)
	scores.bank(n, player.kills)
	hud.show_best(scores.hud_text(n))
	if scores.just_beaten(n):
		hud.show_message("NEW BEST ROUND", "Your old best was round %d" % scores.before["round"], 3.0)
	if is_boss_round(n):
		hud.show_message("SOMETHING BIG IS COMING", "You can feel it in the ground", 4.0)
	Sfx.play("round_start", -2.0)
	# out of the last round? back in
	if _out:
		_out = false
		player.global_position = _start_spot(player.net_id)
		player.revive(Player.MAX_HEALTH)
		hud.show_message("YOU'RE BACK", "", 2.0)
	for r in remotes.values():
		if r is Bot and not r.alive and not r.downed:
			r.place(bot_spot(r), player.rotation.y)
			r.revive(Player.MAX_HEALTH)


func _finish_round() -> void:
	if online:
		_round_finished.rpc(round_num)
	else:
		_round_finished(round_num)
	between = INTERMISSION


@rpc("authority", "call_local", "reliable")
func _round_finished(n: int) -> void:
	in_round = false
	Sfx.play("round_end", -4.0)
	hud.show_message("ROUND %d SURVIVED" % n, "Next round in %d seconds" % int(INTERMISSION), 3.0)


static func is_boss_round(n: int) -> bool:
	return n > 0 and n % Boss.EVERY == 0


func _spawn_boss() -> void:
	var at := _boss_spot()
	var to := player.global_position - at
	_make_zombie("boss", at, atan2(-to.x, -to.z))


## Where the boss breaks out of the ground: in sight if possible, never on top of you, never in a room he can't
## walk out of (some zombies come through windows and vents) or can't stand up in.
func _boss_spot() -> Vector3:
	var t := _targets()
	var near: Vector3 = t.pick_random().global_position if not t.is_empty() else player.global_position
	var best := Vector3.INF
	var best_score := -INF
	var tries: Array = spawns.map(func(s): return s.global_position)
	for i in 16:
		tries.append(near + Vector3.FORWARD.rotated(Vector3.UP, i * TAU / 16.0) * (12.0 + 8.0 * (i % 2)))
	var space := get_world_3d().direct_space_state
	for p: Vector3 in tries:
		var spot := power_ups._spot(p)
		if spot == Vector3.INF:
			continue
		var d := spot.distance_to(near)
		if d < 8.0:
			continue
		var up := space.intersect_ray(PhysicsRayQueryParameters3D.create(spot + Vector3.UP * 0.5, spot + Vector3.UP * 3.4, 1))
		var score := -absf(d - 17.0) + randf() * 5.0 - (0.0 if up.is_empty() else 40.0)
		if score > best_score:
			best_score = score
			best = spot
	return best if best != Vector3.INF else _walkable(near + Vector3.FORWARD * 9.0)


# what the boss does, for everyone (boss.gd). The host sends these.
@rpc("authority", "reliable")
func boss_act(zid: int, what: String, at: Vector3) -> void:
	var b := zombies.get(zid) as Boss
	if b and is_instance_valid(b) and b.alive:
		b.rising = 0.0
		b.do_act(what, at)


@rpc("authority", "call_local", "reliable")
func boss_crash(zid: int) -> void:
	var b := zombies.get(zid) as Boss
	if b and is_instance_valid(b):
		b.crash()


@rpc("authority", "call_local", "reliable")
func boss_mask_off(zid: int, dir: Vector3) -> void:
	var b := zombies.get(zid) as Boss
	if b and is_instance_valid(b):
		b.mask_off(dir)


@rpc("authority", "call_local", "reliable")
func boss_rock(from: Vector3, to: Vector3) -> void:
	var r := BossRock.new()
	r.game = self
	r.from = from
	r.to = to
	add_child(r)


@rpc("authority", "unreliable_ordered")
func _boss_hp(zid: int, hp: float) -> void:
	var b := zombies.get(zid) as Boss
	if b and is_instance_valid(b) and b.alive:
		b.hp = hp


## He's dead, on every computer.
@rpc("authority", "call_local", "reliable")
func _boss_down() -> void:
	player.add_points(power_ups.earned(BOSS_POINTS))
	for r in teammates():
		if r is Bot:
			r.points += power_ups.earned(BOSS_POINTS)
	hud.show_message("%s IS DOWN" % Boss.NAME, "He dropped something", 4.0, HUD.GOLD)


func _pick_spawn() -> Marker3D:
	# somewhere 10-40 m from a player, preferring spots out of sight
	var t := _targets()
	var near: Node3D = t[randi() % t.size()] if not t.is_empty() else player
	var best: Marker3D = null
	var best_score := -INF
	for s in spawns:
		var d := s.global_position.distance_to(near.global_position)
		if d < 10.0:
			continue
		var score := -absf(d - 24.0) + randf() * 14.0
		if _visible_from_player(s.global_position):
			score -= 12.0
		if score > best_score:
			best_score = score
			best = s
	return best if best else spawns[randi() % spawns.size()]


func _visible_from_player(p: Vector3) -> bool:
	var q := PhysicsRayQueryParameters3D.create(player.camera.global_position, p + Vector3.UP * 1.2, 1)
	return get_world_3d().direct_space_state.intersect_ray(q).is_empty()


func _spawn_zombie() -> void:
	var kind := "walker"
	var r := randf()
	if round_num >= 4 and r < 0.15:
		kind = "brute"
	elif round_num >= 3 and r < 0.35:
		kind = "runner"
	var s := _pick_spawn()
	_make_zombie(kind, s.global_position + _spawn_offset(s.global_position), randf() * TAU)
	to_spawn -= 1


## A little to the side of a spawn, so they don't all come out of one spot, but never through a wall.
func _spawn_offset(p: Vector3) -> Vector3:
	var up := Vector3.UP * 0.9
	for i in 4:
		var off := Vector3(randf_range(-1.5, 1.5), 0, randf_range(-1.5, 1.5))
		var q := PhysicsRayQueryParameters3D.create(p + up, p + up + off + off.normalized() * 0.5, 1)
		if get_world_3d().direct_space_state.intersect_ray(q).is_empty():
			return off
	return Vector3.ZERO


func _new_zombie(kind: String) -> Zombie:
	return Boss.new() if kind == "boss" else Zombie.new()


## Host only: creates a zombie and tells everyone else to create its copy.
func _make_zombie(kind: String, pos: Vector3, yaw: float) -> Zombie:
	var z := _new_zombie(kind)
	z.setup(kind, maxi(round_num, 1), player, self)
	z.zid = _next_zid
	_next_zid += 1
	zombies[z.zid] = z
	z.position = pos             # set before add_child so nothing happens at the map's centre
	z.rotation.y = yaw
	add_child(z)
	alive_count += 1
	if online:
		_zombie_spawned.rpc(z.zid, kind, pos, yaw, z.max_hp, z.speed, z.runs)
	return z


@rpc("authority", "reliable")
func _zombie_spawned(zid: int, kind: String, pos: Vector3, yaw: float, hp: float, spd: float, runs: bool) -> void:
	var z := _new_zombie(kind)
	z.setup(kind, maxi(round_num, 1), null, self)
	z.puppet = true
	z.zid = zid
	z.max_hp = hp
	z.hp = hp
	z.speed = spd
	z.runs = runs
	zombies[zid] = z
	z.position = pos
	z.rotation.y = yaw
	add_child(z)
	z.net_target(pos, yaw, 0)


func respawn_zombie(z: Zombie) -> void:
	if z is Boss:
		z.global_position = _boss_spot()
		z.velocity = Vector3.ZERO
		FX.ground_hit(self, z.global_position, 2.5)
		return
	var s := _pick_spawn()
	z.global_position = s.global_position
	z.velocity = Vector3.ZERO


# ---------------------------------------------------------------- online plumbing
func _net_process(delta: float) -> void:
	if not started:
		_wait_t += delta
		if is_host and (Net.all_loaded() or _wait_t > 25.0):
			_begin.rpc(Net.players)
			_tuned.rpc(Tuning.changed())
			if scores.off != "":
				_scores_off.rpc(scores.off)
		return
	# send where I am ~20x a second
	_send_t -= delta
	if _send_t <= 0.0:
		_send_t = 0.05
		var g := player.current_gun()
		_pstate.rpc(player.global_position, player.global_rotation.y, Vector2(player.velocity.x, player.velocity.z).length(),
			player.crouch, WeaponData.tag(g.id, g.level) if not g.is_empty() else "", player.alive, player.downed, player.points,
			player.pitch, player.doing(), player.doing_progress())
	# host: send where every zombie is ~15x a second
	if is_host:
		_snap_t -= delta
		if _snap_t <= 0.0 and not zombies.is_empty():
			_snap_t = 0.066
			for b: Boss in get_tree().get_nodes_in_group("boss"):
				if b.alive:
					_boss_hp.rpc(b.zid, b.hp)
			var data := PackedFloat32Array()
			for zid in zombies:
				var z: Zombie = zombies[zid]
				if not is_instance_valid(z) or not z.alive:
					continue
				data.append_array([zid, z.global_position.x, z.global_position.y, z.global_position.z, z.rotation.y, z.net_anim()])
			if not data.is_empty():
				_zsnap.rpc(data)


@rpc("authority", "call_local", "reliable")
func _begin(list: Dictionary) -> void:
	if started:
		return
	started = true
	Net.players = list
	hud.show_message("", "", 0.0)
	for id in list:
		if id == player.net_id:
			continue
		var r := RemotePlayer.new()
		r.peer_id = id
		r.player_name = list[id]["name"]
		r.game = self
		r.add_to_group("interactable")
		add_child(r)
		r.global_position = _start_spot(id)
		remotes[id] = r
	player.global_position = _start_spot(player.net_id)


@rpc("any_peer", "unreliable_ordered")
func _pstate(pos: Vector3, yaw: float, speed: float, crouch: float, gun: String, is_alive: bool, is_downed: bool, pts: int,
		pitch: float, doing: int, progress: float) -> void:
	var r: RemotePlayer = remotes.get(multiplayer.get_remote_sender_id())
	if r:
		r.apply_state(pos, yaw, speed, crouch, gun, is_alive, is_downed, pts, pitch, doing, progress)


func _on_player_fired(gun: String) -> void:
	if online and started:
		_pshot.rpc(gun)


@rpc("any_peer", "unreliable")
func _pshot(gun: String) -> void:
	var r: RemotePlayer = remotes.get(multiplayer.get_remote_sender_id())
	if r:
		r.shot_fx(gun)


@rpc("authority", "unreliable_ordered")
func _zsnap(data: PackedFloat32Array) -> void:
	for i in range(0, data.size(), 6):
		var z: Zombie = zombies.get(int(data[i]))
		if z and is_instance_valid(z):
			z.net_target(Vector3(data[i + 1], data[i + 2], data[i + 3]), data[i + 4], int(data[i + 5]))


## A player who isn't the host shot a zombie: the host applies it.
func client_hit(zid: int, dmg: float, head: bool, melee: bool, pos: Vector3, dir: Vector3) -> void:
	_c_hit.rpc_id(1, zid, dmg, head, melee, pos, dir)


@rpc("any_peer", "reliable")
func _c_hit(zid: int, dmg: float, head: bool, melee: bool, pos: Vector3, dir: Vector3) -> void:
	if not is_host:
		return
	var z: Zombie = zombies.get(zid)
	if z and is_instance_valid(z) and z.alive:
		z.last_hitter = multiplayer.get_remote_sender_id()
		z.take_hit(dmg, head, pos, dir, null, melee)


func hurt_remote(peer: int, amount: float, from_pos: Vector3) -> void:
	_hurt.rpc_id(peer, amount, from_pos)


@rpc("authority", "reliable")
func _hurt(amount: float, from_pos: Vector3) -> void:
	player.take_damage(amount, from_pos)


func on_peer_left(id: int) -> void:
	for p in presses:
		p.owner_left(id)
	var r: RemotePlayer = remotes.get(id)
	if r:
		hud.show_message(r.player_name.to_upper() + " LEFT", "", 2.5)
		r.queue_free()
		remotes.erase(id)


# ---------------------------------------------------------------- going down & reviving
func _on_player_died() -> void:
	var second_wind := player.has_perk("wind")
	player.lose_perks()
	if not online and second_wind:
		_get_up = Perks.ALONE_WAIT
		player.downed = true
		_bleed = BLEED_OUT
		Sfx.play("game_over", -6.0, 1.4)
		return
	if not online and _everyone_down():
		_show_game_over(round_num)
		return
	player.downed = true
	_bleed = BLEED_OUT
	Sfx.play("game_over", -6.0, 1.4)


func _update_down(delta: float) -> void:
	if not player.downed:
		_get_up = 0.0             # a teammate was quicker
		return
	if _get_up > 0.0:
		_get_up -= delta
		hud.show_message("SECOND WIND", "Getting up in %d" % ceili(_get_up), 0.3, Perks.LIST["wind"]["color"])
		if _get_up <= 0.0:
			player.revive(50.0)
			player.safe_t = 2.0        # the zombies are still standing around you
			hud.show_message("BACK ON YOUR FEET", "", 1.5, Perks.LIST["wind"]["color"])
		return
	_bleed -= delta
	if _bleed <= 0.0:
		player.downed = false
		_out = true
		hud.show_message("YOU BLED OUT", "You'll be back next round", 3.0)
	else:
		hud.show_message("YOU'RE DOWN", "A teammate can revive you · %d" % ceili(_bleed), 0.3)


func start_revive(peer: int) -> void:
	_revive_target = peer
	_revive_t = 0.0


func _update_revive(delta: float) -> void:
	if _revive_target == 0:
		return
	var r: RemotePlayer = remotes.get(_revive_target)
	var holding := Input.is_action_pressed("interact") and player.alive
	if r == null or not r.downed or not holding or r.global_position.distance_to(player.global_position) > 2.8:
		_revive_target = 0
		return
	_revive_t += delta * (Perks.REVIVE if player.has_perk("wind") else 1.0)
	hud.show_message("REVIVING", "%s  %d%%" % [r.player_name, int(_revive_t / REVIVE_TIME * 100.0)], 0.2)
	if _revive_t >= REVIVE_TIME:
		if r is Bot:
			r.revive(50.0)
		else:
			_revived.rpc_id(_revive_target)
		hud.show_message("REVIVED " + r.player_name.to_upper(), "", 1.5)
		_revive_target = 0


@rpc("any_peer", "reliable")
func _revived() -> void:
	if player.downed:
		player.downed = false
		player.revive(50.0)
		hud.show_message("REVIVED", "", 1.5)


# ---------------------------------------------------------------- perks
## You bought something from a machine: everybody hears it drop into the hatch.
func machine_used(m: PerkMachine) -> void:
	if online:
		_vend.rpc(machines.find(m))
	else:
		m.vend()


@rpc("any_peer", "call_local", "reliable")
func _vend(i: int) -> void:
	if i >= 0 and i < machines.size():
		machines[i].vend()


func _on_perks_changed() -> void:
	if player.inject_t >= 0.0 and player.has_perk(player.injecting):
		var info: Dictionary = Perks.LIST[player.injecting]
		hud.show_message(info["name"], Perks.does(player.injecting, not online), 2.5, info["color"])


func debug_goto_machine(id: String) -> void:
	for m in machines:
		if m.perk == id:
			player.global_position = m.global_position + m.global_basis.z * 1.5 + Vector3.UP * 0.2
			player.rotation.y = m.global_rotation.y


# ---------------------------------------------------------------- mystery box
func _setup_box() -> void:
	var holder := map.get_node_or_null("BoxSpots")
	if holder == null or holder.get_child_count() == 0:
		return
	box = MysteryBox.new()
	box.game = self
	for s in holder.get_children():
		box.spots.append(s)
	add_child(box)
	box.place(0)


func _owned_ids() -> Array:
	return player.guns.map(func(g): return g.id)


## Someone paid for the box. The host decides what comes out.
func box_request(by: int, paid: int) -> void:
	if not online:
		box.start_spin(by, box.roll_owned(_owned_ids()), paid)
	elif is_host:
		_box_spin.rpc(by, box.roll_owned(_owned_ids()), paid)
	else:
		_box_req.rpc_id(1, paid, _owned_ids())


@rpc("any_peer", "reliable")
func _box_req(paid: int, owned: Array) -> void:
	if is_host and box.state == "idle":
		_box_spin.rpc(multiplayer.get_remote_sender_id(), box.roll_owned(owned), paid)


@rpc("authority", "call_local", "reliable")
func _box_spin(by: int, result: String, paid: int) -> void:
	box.start_spin(by, result, paid)


func box_take(by: int) -> void:
	if online:
		_box_take.rpc_id(1, by)
	else:
		box.take(player)


@rpc("any_peer", "call_local", "reliable")
func _box_take(by: int) -> void:
	if is_host:
		_box_taken.rpc(by)


@rpc("authority", "call_local", "reliable")
func _box_taken(by: int) -> void:
	if by == player.net_id:
		box.take(player)
	else:
		box.taken_by_other()


func box_relocate() -> void:
	if not is_host:
		return
	var nxt := (box.spot + 1 + randi() % maxi(box.spots.size() - 1, 1)) % box.spots.size()
	if online:
		_box_moved.rpc(nxt)
	else:
		_box_moved(nxt)


@rpc("authority", "call_local", "reliable")
func _box_moved(i: int) -> void:
	box.relocated(i)


func on_box_teddy(by: int, paid: int) -> void:
	if by == player.net_id and paid > 0:
		player.add_points(paid)
	hud.show_message("BYE BYE", "The box is moving somewhere else", 2.5)


# ---------------------------------------------------------------- Temper Press (gun upgrades)
## You paid to have a gun upgraded. The host decides who was first; if it wasn't you, you get your points back.
func press_request(p: GunPress, gun: String, level: int) -> void:
	var i := presses.find(p)
	if not online:
		_press_started(i, player.net_id, gun, level)
	elif is_host:
		_press_started.rpc(i, player.net_id, gun, level)
	else:
		_press_req.rpc_id(1, i, gun, level)


@rpc("any_peer", "reliable")
func _press_req(i: int, gun: String, level: int) -> void:
	if not is_host or i < 0 or i >= presses.size() or not WeaponData.WEAPONS.has(gun) or level < 1 or level > WeaponData.TOP_LEVEL:
		return
	var by := multiplayer.get_remote_sender_id()
	if presses[i].state == "idle":
		_press_started.rpc(i, by, gun, level)
	else:
		_press_refused.rpc_id(by, level)


@rpc("authority", "reliable")
func _press_refused(level: int) -> void:
	player.add_points(WeaponData.LEVELS[level]["cost"])
	Sfx.play("deny", -4.0)


@rpc("authority", "call_local", "reliable")
func _press_started(i: int, by: int, gun: String, level: int) -> void:
	if by == player.net_id:
		player.lend_gun(gun)
	presses[i].start(by, gun, level)


## You take your gun out of the press.
func press_take(p: GunPress) -> void:
	player.give_upgraded(p.gun, p.level)
	if online:
		_press_emptied.rpc(presses.find(p))
	else:
		p.empty()


@rpc("any_peer", "call_local", "reliable")
func _press_emptied(i: int) -> void:
	if i >= 0 and i < presses.size() and presses[i].owner_id == multiplayer.get_remote_sender_id():
		presses[i].empty()


func debug_goto_press() -> void:
	if not presses.is_empty():
		var p := presses[0]
		player.global_position = p.global_position + p.global_basis.z * 1.7 + Vector3.UP * 0.2
		player.rotation.y = p.global_rotation.y


# ---------------------------------------------------------------- debug menu (host only online)
func is_admin() -> bool:
	return is_host


## The debug menu changed something. What you did up to now still counts, the rest of this game doesn't.
func debug_used() -> void:
	if scores.off != "" or game_over:
		return
	var why := "The debug menu was used, so this game stopped counting for best scores."
	_scores_off(why)
	if online:
		_scores_off.rpc(why)


@rpc("authority", "reliable")
func _scores_off(why: String) -> void:
	if scores.off != "":
		return
	scores.bank(round_num, player.kills)
	scores.off = why
	hud.show_best("")


func debug_set_round(n: int) -> void:
	debug_kill_all()
	to_spawn = 0
	in_round = false
	round_num = maxi(n - 1, 0)
	between = 0.5


## A slider in the Tuning part moved, or all of them were put back (no id).
func debug_tune(id := "", v := 1.0) -> void:
	if id == "":
		Tuning.replace_all({})
	else:
		Tuning.put(id, v)
	if online:
		_tuned.rpc(Tuning.changed())


@rpc("authority", "reliable")
func _tuned(values: Dictionary) -> void:
	Tuning.replace_all(values)


func debug_kill_all() -> void:
	power_ups.dropping = false
	for z in get_tree().get_nodes_in_group("zombies"):
		if z.alive and not z.puppet:
			z.take_hit(1e9, false, z.global_position + Vector3.UP, Vector3.FORWARD, player)
	power_ups.dropping = true
	to_spawn = 0
	_boss_due = 0.0


## Takes away every zombie on the map without killing it. The rest of the round still comes.
func debug_despawn_zombies() -> void:
	var gone := PackedInt32Array()
	for z in get_tree().get_nodes_in_group("zombies"):
		if not z.puppet:
			gone.append(z.zid)
	_remove_zombies(gone)
	if online:
		_remove_zombies.rpc(gone)
	alive_count = 0


@rpc("authority", "reliable")
func _remove_zombies(ids: PackedInt32Array) -> void:
	for zid in ids:
		var z: Zombie = zombies.get(zid)
		zombies.erase(zid)
		if z and is_instance_valid(z):
			z.alive = false
			z.remove_from_group("zombies")
			z.queue_free()


## Zombies come up in rows in front of you, always on ground they can walk on.
func debug_spawn(kind: String, count := 1) -> void:
	for i in mini(count, DEBUG_MAX_ZOMBIES - alive_count):
		var in_row := mini(count - i / 5 * 5, 5)
		var off := Vector3((i % 5 - (in_row - 1) * 0.5) * 1.4, 0, -6.0 - i / 5 * 1.5)
		_make_zombie(kind, _walkable(player.global_position + player.global_basis * off), player.rotation.y + PI)


## Turning it off inside a wall or under the map puts you back on the ground nearby.
func debug_noclip(on: bool) -> void:
	player.noclip = on
	if on:
		return
	player.velocity = Vector3.ZERO
	var space := get_world_3d().direct_space_state
	var body := PhysicsShapeQueryParameters3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.3
	cap.height = 1.7
	body.shape = cap
	body.transform.origin = player.global_position + Vector3.UP * 0.95
	body.collision_mask = 1
	var top := player.global_position + Vector3.UP * 0.5
	var floor_below := space.intersect_ray(PhysicsRayQueryParameters3D.create(top, top + Vector3.DOWN * 200.0, 1))
	if floor_below.is_empty() or not space.intersect_shape(body, 1).is_empty():
		player.global_position = _walkable(player.global_position) + Vector3.UP * 0.1


func debug_third_person(on: bool) -> void:
	if on == (player.third_person != null):
		return
	if on:
		player.third_person = ThirdPerson.new(player)
		player.add_child(player.third_person)
	else:
		player.third_person.queue_free()
		player.third_person = null


## AI teammates: single player only, up to 3 (the same 4-player limit as online).
func debug_add_bot() -> String:
	if online:
		return "AI teammates only work in single player."
	if remotes.size() >= Bot.NAMES.size():
		return "That's the most teammates you can have (3)."
	var slot := 0
	while remotes.has(-1 - slot):
		slot += 1
	var b := Bot.new()
	b.peer_id = -1 - slot
	b.player_name = Bot.NAMES[slot]
	b.game = self
	b.god = debug_bots_god
	b.add_to_group("interactable")
	add_child(b)
	b.place(bot_spot(b), player.rotation.y)
	b.arm(Bot.GUNS[slot])
	remotes[b.peer_id] = b
	return ""


func debug_remove_bots() -> void:
	for id in remotes.keys():
		if remotes[id] is Bot:
			remotes[id].queue_free()
			remotes.erase(id)
	_retarget()


func debug_set_bots_god(on: bool) -> void:
	debug_bots_god = on
	for r in remotes.values():
		if r is Bot:
			r.god = on


## A teammate's place beside you. If there's a wall in between (tight corridors), right where you are.
func bot_spot(b: Bot) -> Vector3:
	var spot := _walkable(player.global_position + player.global_basis * b._side())
	var up := Vector3.UP * 0.9
	var wall := PhysicsRayQueryParameters3D.create(player.global_position + up, spot + up, 1)
	if get_world_3d().direct_space_state.intersect_ray(wall).is_empty():
		return spot
	return _walkable(player.global_position)


## An AI teammate finished reviving someone: you, or another AI teammate.
func bot_revived(who: Node3D) -> void:
	if who == player:
		_revived()
	elif who is Bot:
		who.revive(50.0)


func debug_goto_box() -> void:
	if box:
		player.global_position = box.global_position + box.global_basis.z * 1.6 + Vector3.UP * 0.2
		player.rotation.y = box.global_rotation.y


func debug_move_box() -> void:
	if box and box.spots.size() > 1:
		var nxt := (box.spot + 1) % box.spots.size()
		if online:
			_box_moved.rpc(nxt)
		else:
			box.place(nxt)


func debug_goto_start() -> void:
	player.global_position = _start_spot(player.net_id)


# ---------------------------------------------------------------- points
func on_zombie_hit(p: Player, z: Node, head: bool, killed: bool, melee: bool, first: bool) -> void:
	if killed:
		p.add_points(power_ups.earned(PTS_MELEE if melee else (PTS_HEADSHOT if head else PTS_KILL)))
	elif first:
		p.add_points(power_ups.earned(PTS_HIT))


## Runs on the host when one of its zombies dies; tells everyone.
func on_zombie_died(z: Node) -> void:
	if z.puppet:
		return
	alive_count = maxi(alive_count - 1, 0)
	zombies.erase(z.zid)
	if online:
		_zombie_died.rpc(z.zid, z.last_hitter, z.last_head, z.last_melee)
	if z is Boss:
		if online:
			_boss_down.rpc()
		else:
			_boss_down()
		if power_ups.dropping:
			power_ups.boss_died(z.global_position)
		return
	power_ups.zombie_died(z)


@rpc("authority", "reliable")
func _zombie_died(zid: int, killer: int, head: bool, melee: bool) -> void:
	var z: Zombie = zombies.get(zid)
	zombies.erase(zid)
	if z and is_instance_valid(z):
		z.net_die()
	# my kill: I get the kill points
	if killer == player.net_id:
		player.add_points(power_ups.earned(PTS_MELEE if melee else (PTS_HEADSHOT if head else PTS_KILL)))
		player.kills += 1
		if head:
			player.headshots += 1
		player.hit_confirmed.emit(head, true)


# ---------------------------------------------------------------- pause / game over
@rpc("authority", "call_local", "reliable")
func _game_over(rounds: int) -> void:
	_show_game_over(rounds)


func _show_game_over(rounds: int) -> void:
	if game_over:
		return
	game_over = true
	scores.bank(rounds, player.kills)
	Engine.time_scale = 0.35
	Sfx.play("game_over", 0.0)
	await get_tree().create_timer(2.2 * 0.35).timeout
	Engine.time_scale = 1.0
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	player.input_enabled = false
	var layer := _menu_layer()
	_over = Control.new()
	_over.set_anchors_preset(Control.PRESET_FULL_RECT)
	layer.add_child(_over)
	var dim := ColorRect.new()
	dim.color = Color(0.05, 0, 0, 0.0)
	dim.set_anchors_preset(Control.PRESET_FULL_RECT)
	_over.add_child(dim)
	dim.create_tween().tween_property(dim, "color:a", 0.75, 1.2)
	var vbox := VBoxContainer.new()
	vbox.alignment = BoxContainer.ALIGNMENT_CENTER
	vbox.add_theme_constant_override("separation", 10)
	_over.add_child(vbox)
	UI.place(vbox, 0.5, 0.5, -400, -220, 800, 0)
	var t := Label.new()
	t.text = "GAME OVER"
	t.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	t.add_theme_font_override("font", load("res://assets/fonts/PermanentMarker.woff2"))
	t.add_theme_font_size_override("font_size", 96)
	t.add_theme_color_override("font_color", HUD.RED)
	vbox.add_child(t)
	var s := Label.new()
	var mins := int(time_alive) / 60
	s.text = "%s survived %d round%s\n\nKills  %d      Headshots  %d      Points  %d      Time  %d:%02d" % [
		"You" if not online else "Your squad", rounds, "" if rounds == 1 else "s", player.kills, player.headshots, player.points, mins, int(time_alive) % 60]
	s.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	s.add_theme_font_size_override("font_size", 26)
	vbox.add_child(s)
	var best := Label.new()
	best.text = scores.summary()
	best.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	best.add_theme_font_size_override("font_size", 26)
	best.add_theme_color_override("font_color", HUD.GOLD if scores.beaten() else Color(1, 1, 1, 0.6))
	vbox.add_child(best)
	var row := HBoxContainer.new()
	row.alignment = BoxContainer.ALIGNMENT_CENTER
	row.add_theme_constant_override("separation", 16)
	vbox.add_child(row)
	var again: Button
	if not online:
		again = _button(row, "Play again", func(): get_tree().reload_current_scene(), UI.PLAY)
	elif is_host:
		again = _button(row, "Play again (everyone)", func(): Net.start_game(Settings.map_id), UI.PLAY)
	else:
		var w := Label.new()
		w.text = "Waiting for the host…"
		row.add_child(w)
	if LevelData.testing != "":
		_button(row, "Back to the level builder", _to_builder)
	var menu_btn := _button(row, "Main menu", _to_menu)
	(again if again else menu_btn).grab_focus()
