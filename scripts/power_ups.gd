class_name PowerUps
extends Node3D
## Zombies sometimes drop a power-up. Walk over it and everyone gets it:
##   ammo    Max Ammo: every gun filled up
##   double  Double Points: 30 seconds of double points
##   skull   Instant Kill: 30 seconds where any hit kills
##   nuke    Nuke: kills every zombie on the map, 400 points for everyone
## The boss (boss.gd) always leaves a Max Ammo and one more, that nobody else drops:
##   perk    a random perk you don't have yet, for everyone
##
## Online the host decides what drops and who picked it up, and tells the others. How long each
## one has left is counted on every computer.

const KINDS := {
	"ammo": {"name": "MAX AMMO"},
	"double": {"name": "DOUBLE POINTS", "lasts": 30.0},
	"skull": {"name": "INSTANT KILL", "lasts": 30.0},
	"nuke": {"name": "NUKE"},
	"perk": {"name": "FREE PERK", "boss_only": true},
}
const MOST_PER_ROUND := 4
## Every kill that drops nothing makes the next one likelier: about 1 drop every 20 kills,
## without long dry spells.
const CHANCE := 0.01
const CHANCE_GROWS := 0.0025
const STAYS := 30.0            # seconds before it disappears
const REACH := 1.3             # how close you have to walk, in metres
const NUKE_POINTS := 400
const BOSS_STAYS := 60.0       # what the boss leaves behind stays longer
const ALL_PERKS_POINTS := 2500 # a free perk for somebody who has them all
const NUKE_SPEED := 16.0       # the blast rolls outwards this fast, in metres a second...
const NUKE_LONGEST := 2.0      # ...but has reached everything after this many seconds
const NUKE_BREAK := 4.0        # and no new zombies come for this long

var game: Node
var drops := {}                # id -> PowerUp
var active := {}               # kind -> seconds left
var dropping := true

var _bar: PowerUpBar
var _next_id := 1
var _this_round := 0
var _dry := 0                  # kills since the last drop
var _bag: Array = []           # what's still to come before anything comes twice
var _doomed := []              # [Zombie, seconds until the blast gets there]


func _ready() -> void:
	name = "PowerUps"            # the same on every computer, so online messages find it
	_bar = PowerUpBar.new()
	_bar.power_ups = self
	game.hud.add_child(_bar)
	for kind in KINDS:           # loaded now, not in the middle of a fight
		PowerUp.mesh_of(kind)
	PowerUp.gold()


func on(kind: String) -> bool:
	return active.has(kind)


## What `n` points from a zombie are worth right now.
func earned(n: int) -> int:
	return n * 2 if on("double") else n


func new_round() -> void:
	_this_round = 0


func _process(delta: float) -> void:
	for kind in active.keys():
		var before := ceili(active[kind])
		active[kind] -= delta
		if active[kind] <= 0.0:
			active.erase(kind)
			Sfx.play("power_end", -8.0)
		elif ceili(active[kind]) < before and before <= 6:
			Sfx.play("power_tick", -10.0)
			get_tree().create_timer(0.35, false).timeout.connect(func(): Sfx.play("power_tock", -12.0))
	if not game.is_host or game.game_over:
		return
	for id in drops.keys():
		_check(id)
	_roll_blast(delta)


# ---------------------------------------------------------------- dropping (host only)
## A zombie died. Maybe it leaves something behind.
func zombie_died(z: Node3D) -> void:
	if not dropping or _this_round >= MOST_PER_ROUND:
		return
	_dry += 1
	if randf() > CHANCE + CHANCE_GROWS * _dry:
		return
	var spot := _spot(z.global_position)
	if spot == Vector3.INF:
		return                      # nobody could get to it there: the next one gets the chance
	if _bag.is_empty():
		_bag = KINDS.keys().filter(func(k): return not KINDS[k].has("boss_only"))
		_bag.shuffle()
	_dry = 0
	_this_round += 1
	_drop(_bag.pop_back(), spot)


## The ground nearest to `at`, or INF if players can't walk there (behind a vent, up on a wall).
func _spot(at: Vector3) -> Vector3:
	var who: Array = game._targets()
	if who.is_empty():
		return Vector3.INF
	var map := get_world_3d().navigation_map
	var q := NavigationPathQueryParameters3D.new()
	q.map = map
	q.start_position = NavigationServer3D.map_get_closest_point(map, who[0].global_position)
	q.target_position = NavigationServer3D.map_get_closest_point(map, at)
	var res := NavigationPathQueryResult3D.new()
	NavigationServer3D.query_path(q, res)
	if res.path.is_empty() or res.path[-1].distance_to(q.target_position) > 0.6 or at.distance_to(q.target_position) > 2.0:
		return Vector3.INF
	if NavigationPathQueryResult3D.PATH_SEGMENT_TYPE_LINK in res.path_types:
		return Vector3.INF          # only zombies climb through vents
	var top := q.target_position + Vector3.UP * 0.8
	var ground := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(top, top + Vector3.DOWN * 2.0, 1))
	return ground.position if not ground.is_empty() else q.target_position


func _drop(kind: String, at: Vector3, stays := STAYS) -> void:
	var id := _next_id
	_next_id += 1
	if game.online:
		_dropped.rpc(id, kind, at, stays)
	else:
		_dropped(id, kind, at, stays)


## The boss is dead: his two rewards, next to each other, always somewhere you can get to.
func boss_died(at: Vector3) -> void:
	var spot := _spot(at)
	if spot == Vector3.INF:
		var who: Array = game._targets()
		spot = game._walkable(who[0].global_position if not who.is_empty() else at)
	var side := Vector3.RIGHT.rotated(Vector3.UP, randf() * TAU) * 0.8
	for d in [["ammo", side], ["perk", -side]]:
		var beside := _spot(spot + d[1])
		_drop(d[0], beside if beside != Vector3.INF else spot, BOSS_STAYS)


@rpc("authority", "call_local", "reliable")
func _dropped(id: int, kind: String, at: Vector3, stays: float) -> void:
	var p := PowerUp.new()
	p.kind = kind
	p.left = stays
	p.position = at
	add_child(p)
	drops[id] = p


## Has somebody walked over it, or has it been there too long?
func _check(id: int) -> void:
	var p: PowerUp = drops[id]
	for who in game._targets():
		if who is Bot:
			continue                    # AI teammates leave them for you
		var d: Vector3 = who.global_position - p.global_position
		if absf(d.y) < 1.8 and Vector2(d.x, d.z).length() < REACH:
			_gone_for_all(id, true)
			return
	if p.left <= 0.0:
		_gone_for_all(id, false)


func _gone_for_all(id: int, picked_up: bool) -> void:
	if game.online:
		_gone.rpc(id, picked_up)
	else:
		_gone(id, picked_up)


@rpc("authority", "call_local", "reliable")
func _gone(id: int, picked_up: bool) -> void:
	var p: PowerUp = drops.get(id)
	drops.erase(id)
	if p == null:
		return
	if picked_up:
		_use(p.kind, p.global_position)
		p.taken()
	else:
		p.queue_free()


# ---------------------------------------------------------------- what they do (on every computer)
func _use(kind: String, at: Vector3) -> void:
	Sfx.play("power_" + kind, -3.0)
	_bar.announce(KINDS[kind]["name"])
	if KINDS[kind].has("lasts"):
		active[kind] = KINDS[kind]["lasts"]
	elif kind == "ammo":
		_fill_guns()
	elif kind == "nuke":
		_nuke(at)
	elif kind == "perk":
		_free_perk()


func _fill_guns() -> void:
	var p: Player = game.player
	for i in p.guns.size():
		var g := p.guns[i]
		var in_mag: int = g.mag
		p.refill_ammo(g.id)
		if p.reloading and i == p.current:
			g.mag = in_mag              # the reload you're doing fills the magazine
	if p.reloading or p.guns.is_empty():
		return
	Sfx.play(p.current_gun().id + ("_pump" if ShellReload.uses(p.current_gun().id) else "_bolt"), -5.0)


func _free_perk() -> void:
	var p: Player = game.player
	if not p.alive:
		return
	var lacks: Array = Perks.LIST.keys().filter(func(id): return not p.has_perk(id) and not (p.inject_t >= 0.0 and id == p.injecting))
	if lacks.is_empty():
		p.add_points(ALL_PERKS_POINTS)
		return
	var id: String = lacks.pick_random()
	p.give_perk(id)
	game.hud.show_message(Perks.LIST[id]["name"], Perks.does(id, not game.online), 3.0, Perks.LIST[id]["color"])


func _nuke(at: Vector3) -> void:
	_bar.flash()
	FX.blast(self, at, NUKE_SPEED * NUKE_LONGEST, NUKE_LONGEST)
	game.player.shove_view.hit(1.5)
	game.player.add_points(earned(NUKE_POINTS))
	for r in game.teammates():
		if r is Bot:
			r.points += earned(NUKE_POINTS)
	if not game.is_host:
		return
	game.spawn_t = maxf(game.spawn_t, NUKE_BREAK)
	for z in get_tree().get_nodes_in_group("zombies"):
		if z.alive:
			_doomed.append([z, minf(z.global_position.distance_to(at) / NUKE_SPEED, NUKE_LONGEST), at])


func _roll_blast(delta: float) -> void:
	for d in _doomed:
		d[1] -= delta
		if d[1] > 0.0 or not is_instance_valid(d[0]) or not d[0].alive:
			continue
		var z: Zombie = d[0]
		var away: Vector3 = z.global_position - d[2]
		away = Vector3(away.x, 0.0, away.z).normalized() if away.length() > 0.1 else Vector3.FORWARD
		z.last_hitter = 0               # nobody's kill: everyone already got the points
		dropping = false
		z.take_hit(1e9, false, z.global_position + Vector3.UP * 1.1, away, null)
		dropping = true
	_doomed = _doomed.filter(func(d): return d[1] > 0.0 and is_instance_valid(d[0]))


## Debug menu: puts one on the ground in front of you.
func debug_drop(kind: String) -> void:
	var p: Player = game.player
	_drop(kind, game._walkable(p.global_position - p.global_basis.z * 4.0))
