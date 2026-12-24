class_name RaidGame
extends PvpGame
## Extraction: go into the city with your own gear, take what you can find, and leave at a green smoke exit.
##   die            everything you carry is gone. Whoever finds your body can take it
##   get arrested   the loot is gone, but you keep your guns, armor, backpack and pocket ammo
##   get out        all of it is yours (Profile)
## Squads of three and up to four cops share the city. Bots fill the spots nobody has taken.
##
## Who decides what online:
##   your own computer  your health, what you carry, and whether you made it out
##   the host           the bots, what's in every container, who is wanted, arrests and the clock

const COPS := 7                   # the police team's number; squads are 0, 1, 2...
const SQUAD := 3
const MOST_COPS := 4
const COPS_SMALL := 2             # computer cops on a small map
const BIG := 150.0                # metres: a map this wide gets everybody (25), a smaller one fewer
const WANTED := 1                 # Fighter.flags
const AWAY := 2                   # not in the city: got out, was arrested, or never came
const BODY_LIES := 45.0           # then only their bag is left
const OPEN_EXITS := 3
const LOOT_SPOTS := 28            # on maps without their own
const HEALS_AFTER := 14.0         # bots patch themselves up
const FRESH_SQUAD := 30.0         # seconds until a new squad takes the place of one that's gone
const QUARREL := 25.0             # seconds
const TOO_LATE := 120.0           # nobody new comes in this close to the end

# body cam
const STEP := 0.5                 # seconds between two points of somebody's route
const REMEMBERS := 80.0           # seconds of route
const SHOWN_FOR := 60.0           # how long you can see it

# what a cop earns
const PAY_ARREST := 2500
const PAY_KILL := 600
const PAY_INNOCENT := -1000
const PAY_SHARE := 0.25           # of the loot they were carrying
const PAY_DEAD := 0.5             # share of the shift's pay your family gets

const SQUAD_CLOTH := [Color(0.62, 0.64, 0.66), Color(0.95, 0.72, 0.50), Color(0.55, 0.72, 0.52), Color(1.0, 0.95, 0.82),
	Color(0.80, 0.52, 0.50), Color(0.50, 0.55, 0.75), Color(0.42, 0.42, 0.44)]
const COP_CLOTH := Color(0.24, 0.32, 0.62)
const NAMES := ["Hudson", "Reyes", "Novak", "Mercer", "Okafor", "Lindqvist", "Tanaka", "Doyle", "Vargas", "Petrov", "Kowalski", "Silva", "Haddad", "Bauer",
	"Moreau", "Rossi", "Nguyen", "Farah", "Jensen", "Castillo", "Weiss", "Kaya", "Dubois", "Marsh", "Quinn", "Sato", "Ibarra", "Holt", "Brandt", "Costa", "Ives", "Larsen"]
const BADGES := ["Officer Grant", "Officer Bell", "Officer Tran", "Officer Shaw"]
const COP_GUNS := ["m4", "mp5", "m4", "m870"]
const CHASED := 3.0               # metres you can move before what you're doing stops

var bot_skill := 1
var boxes := {}                   # id -> LootBox
var exits: Array[ExitZone] = []
var kit := Kit.new()              # what you carry
var cop := false
var how := ""                     # how your raid ended: left, died, arrested, lockdown, shift, lost, quit. "" while you're in it
var by_whom := ""
var pay := 0
var raid_time := 720.0
var _quarrels := {}               # two teams -> until when
var big := false                  # a map for everybody, see BIG
var _been_away := false           # from the exits, since you came in
var route := {}                   # the body cam you got last, see _footage
var call_at := Vector3.INF        # for cops: where the alarm rings
var looking_in: LootBox = null    # the container that's open on your screen
var action := {}                  # what you're busy with: text, time, t, done, at, walk
var leaving := 0.0                # seconds you've been standing in an exit
var seized: Array = []            # what the police took

var _squads := 3
var _next_box := 1
var _starts := {}                 # team -> places to begin
var _beats: Array[Vector3] = []   # where cops walk to
var _trails := {}                 # fighter id -> [[time, place, yaw], ...] (host)
var _clock := 0.0
var _step_t := 0.0
var _tidy_t := 0.0
var _far_t := 0
var _seen_boxes := {}             # team -> {box id: true}
var _names := []
var _call_cd := 0.0
var _wants := []                  # where the things you asked for should go
var _guns_held := []              # the kit's stacks behind player.guns
var _plates_seen := 0
var _last_hit := {}
var _brought := 0
var _ready_to_show := false
var _told := {}                   # clock warnings already given
var _watcher: Camera3D
var _leaving_scene := false


func _ready() -> void:
	Profile.open()
	Tuning.replace_all({})
	open_map()
	_close_shop()
	add_player()
	player.alive = false
	player.regens = false
	player.set_loadout([Kit.FREE_PISTOL])
	player.fired.connect(_on_fired)
	player.died.connect(_on_died)
	kit.changed.connect(_kit_changed)
	hud = HUD.new()
	add_child(hud)
	hud.setup(player, self)
	hud.only_fighting()
	board = RaidHud.new()
	board.game = self
	add_child(board)
	add_menus()
	_make_minimap()
	player.global_position = (map.get_node("PlayerStart") as Marker3D).global_position
	if not is_host:
		Net.report_loaded()
		return
	bot_skill = Profile.settings["skill"]
	big = float(map.get_meta("minimap_size", 84.0)) >= BIG
	_squads = COPS if big else 3
	raid_time = 1200.0 if big else 720.0
	for i in _squads * SQUAD + MOST_COPS:
		slots.append(null)
		_put_bot(i)
	_put(_squads * SQUAD if Profile.settings["role"] == "cop" else 0, Net.my_id(), Net.my_name(), false)
	Net.peer_loaded.connect(_person_arrived)
	Net.code_ready.connect(func(_c, _l, _ok): board.show_code())
	await _find_places()
	_make_world()
	time_left = raid_time
	running = true
	_send_roster()
	var i_cop := 0
	for f in slots:
		if f.team == 0 and f.bot and not Profile.settings["mates"] and me.team == 0:
			f.flags = AWAY
			f.back_in = INF
		elif f.team == COPS and f.bot and not big and i_cop >= COPS_SMALL:
			f.flags = AWAY                     # four would be a lot for a small map; people can still take the spot
			f.back_in = INF
			f.extra["spare"] = true
		else:
			_bring_back(f)
		if f.team == COPS and f.bot:
			i_cop += 1
	for id in Net.loaded:
		_person_arrived(id)


## Loading waits for this before it shows the city.
func ready_to_show() -> bool:
	return _ready_to_show


# ---------------------------------------------------------------- squads, cops and what they look like
func team_of(slot: int) -> int:
	return slot / SQUAD if slot < _squads * SQUAD else COPS


func bot_name(slot: int) -> String:
	if _names.is_empty():
		_names = NAMES.duplicate()
		_names.shuffle()
	return BADGES[slot - _squads * SQUAD] if team_of(slot) == COPS else _names.pop_back()


func team_color(team: int) -> Color:
	if me and team == me.team:
		return Color(0.45, 0.80, 1.0)
	return Color(0.40, 0.55, 1.0) if team == COPS else Color(1.0, 0.55, 0.35)


func dress(model: Node3D, team: int) -> void:
	_tint(model, COP_CLOTH if team == COPS else SQUAD_CLOTH[team % SQUAD_CLOTH.size()])


static var _cloth := {}           # [material, color] -> the tinted copy, shared by everyone who wears it


## The soldier in cloth of another color. A stand-in until robbers and cops have soldiers of their own.
static func _tint(model: Node3D, cloth: Color) -> void:
	for m: MeshInstance3D in model.find_children("*", "MeshInstance3D", true, false):
		if String(m.name).begins_with("Head"):
			continue
		for i in m.mesh.get_surface_count():
			var mat := m.mesh.surface_get_material(i) as BaseMaterial3D
			if mat == null:
				continue
			var key := [mat, cloth]
			if not _cloth.has(key):
				var tinted := mat.duplicate() as BaseMaterial3D
				tinted.albedo_color = cloth
				_cloth[key] = tinted
			m.set_surface_override_material(i, _cloth[key])


func look_of(_team: int) -> String:
	return ""


func _new_bot() -> PvpBot:
	return RaidBot.new()


func _put(slot: int, id: int, player_name: String, bot: bool) -> void:
	super(slot, id, player_name, bot)
	var f := slots[slot]
	f.back_in = INF
	_trails.erase(id)
	if bot:
		if f.team == COPS:
			f.gun = COP_GUNS[slot % COP_GUNS.size()]
		f.extra = {"armor": 100.0 if f.team == COPS else [0.0, 0.0, 50.0, 100.0].pick_random()}


func _make_body(f: Fighter) -> void:
	super(f)
	for b: PvpBody in f.body.find_children("*", "PvpBody", false, false):
		b.lies = BODY_LIES
	f.body.add_child(CuffPoint.new(f.body))
	# frozen while nobody looks at them: posing 24 soldiers every frame is a lot of work
	var eye := VisibleOnScreenNotifier3D.new()
	eye.aabb = AABB(Vector3(-1.5, -0.5, -1.5), Vector3(3, 3, 3))
	eye.name = "Seen"
	f.body.add_child(eye)


## The Player or RemotePlayer of this fighter, or null.
func node_of(f: Fighter) -> Node3D:
	return null if f == null else (player as Node3D if f == me else f.body)


func who_is(n: Node3D) -> Fighter:
	if n == player:
		return me
	return find((n as RemotePlayer).peer_id) if n is RemotePlayer else null


func gave_up(f: Fighter) -> bool:
	if f == me:
		return player.hands_up
	return f.body != null and f.body._doing & RemotePlayer.HANDS_UP != 0


func _team_flag(team: int, flag: int) -> bool:
	return slots.any(func(f: Fighter): return f.team == team and f.flags & flag)


## Everybody this team would shoot at. Cops only care about wanted people, and squads leave cops alone
## until one of them is wanted.
func enemies_of(team: int) -> Array:
	var out := []
	var hot := team != COPS and _team_flag(team, WANTED)
	for f in slots:
		if f.team == team or not f.alive or f.shield > 0.0:
			continue
		if team == COPS and f.flags & WANTED == 0:
			continue
		if f.team == COPS and not hot:
			continue
		var n := node_of(f)
		if n:
			out.append(n)
	return out


## Two squads are shooting at each other. It's forgotten after a while.
func quarrel(a: int, b: int) -> void:
	_quarrels[Vector2i(mini(a, b), maxi(a, b))] = _clock + QUARREL


func quarrels(a: int, b: int) -> bool:
	return _quarrels.get(Vector2i(mini(a, b), maxi(a, b)), -1.0) > _clock


## In a raid you have to use your eyes, or a body cam.
func foes_heard() -> Array:
	return []


## Who the rest of a bot squad follows: a person if there is one.
func leader_of(team: int) -> Node3D:
	var first: Node3D = null
	for f in slots:
		if f.team != team or not f.alive:
			continue
		if not f.bot:
			return node_of(f)
		if first == null:
			first = f.body
	return first


# ---------------------------------------------------------------- the city: containers and exits (host)
func _make_world() -> void:
	var nav := get_world_3d().navigation_map
	var raid := map.get_node_or_null("Raid")
	var spots := func(what: String) -> Array:
		var n := raid.get_node_or_null(what) if raid else null
		return n.get_children().filter(func(c): return c is Node3D) if n else []
	for m: Node3D in spots.call("Loot"):
		_place_box(m.get_meta("kind", Loot.any_kind()), m.global_position, m.global_rotation.y, m.get_meta("rich", false))
	if boxes.is_empty():
		_scatter_boxes(nav)
	# exits
	var ways := []
	for m: Node3D in spots.call("Exits"):
		ways.append([str(m.get_meta("name", "Exit")), _on_ground(m.global_position)])
	ways.shuffle()
	if ways.is_empty():
		for p in _spread(OPEN_EXITS + 1):
			ways.append([_compass(p) + " exit", p])
	for w in ways.slice(0, OPEN_EXITS):
		_add_exit(w[0], w[1])
	# where everyone begins
	var begins: Array = spots.call("Spawns").map(func(m): return _on_ground(m.global_position))
	begins.shuffle()
	var way_out := exits.map(func(e: ExitZone): return e.global_position)
	var far := func(p: Vector3) -> bool: return way_out.all(func(o): return p.distance_to(o) > 20.0)
	begins = _apart(begins.filter(far)) + begins.filter(func(p): return not far.call(p))      # an exit next to you is too easy
	if begins.size() < _squads:
		begins.append_array(_spread(_squads - begins.size(), way_out + begins))
	for t in _squads:
		_starts[t] = [begins[t % begins.size()]]
	var station: Array = spots.call("Cops").map(func(m): return _on_ground(m.global_position))
	if station.is_empty():
		var middle: Vector3 = map.get_meta("minimap_center", (map.get_node("PlayerStart") as Node3D).global_position)
		var near := _places.duplicate()
		near.sort_custom(func(a, b): return a.distance_squared_to(middle) < b.distance_squared_to(middle))
		station = near.slice(0, MOST_COPS)
	_starts[COPS] = station
	for b: LootBox in boxes.values():
		_beats.append(b.front())


## The nearest place somebody can stand. If the walkable ground isn't there, the place itself, so that nobody
## ends up in the middle of the map.
func _on_ground(p: Vector3) -> Vector3:
	var q := NavigationServer3D.map_get_closest_point(get_world_3d().navigation_map, p)
	return q if q.distance_to(p) < 8.0 else p


## The same places in another order: each next one is as far as it gets from those before it.
func _apart(places: Array) -> Array:
	var left := places.duplicate()
	var out := []
	while not left.is_empty():
		var best: Vector3 = left[0]
		var most := -1.0
		if not out.is_empty():
			for p: Vector3 in left:
				var near := INF
				for o: Vector3 in out:
					near = minf(near, o.distance_to(p))
				if near > most:
					most = near
					best = p
		left.erase(best)
		out.append(best)
	return out


## Places far away from each other, and from the ones in away.
func _spread(n: int, away := []) -> Array:
	var out := away.duplicate()
	if out.is_empty():
		out.append(_places.pick_random())
	while out.size() < away.size() + n:
		var best := _places[0]
		var most := -1.0
		for p in _places:
			var near := INF
			for o: Vector3 in out:
				near = minf(near, o.distance_to(p))
			if near > most:
				most = near
				best = p
		out.append(best)
	out = out.slice(away.size())
	out.shuffle()
	return out


func _compass(p: Vector3) -> String:
	var c: Vector3 = map.get_meta("minimap_center", Vector3.ZERO)
	var a := wrapf(rad_to_deg(atan2(p.x - c.x, c.z - p.z)), 0.0, 360.0)
	return ["North", "Northeast", "East", "Southeast", "South", "Southwest", "West", "Northwest"][int(round(a / 45.0)) % 8]


## For maps that don't say where the loot is: against walls, all over the place.
func _scatter_boxes(nav: RID) -> void:
	var space := get_world_3d().direct_space_state
	var home := (map.get_node("PlayerStart") as Node3D).global_position
	for i in 500:
		if boxes.size() >= LOOT_SPOTS:
			break
		var p := NavigationServer3D.map_get_random_point(nav, 1, true)
		if boxes.values().any(func(b): return b.global_position.distance_to(p) < 5.0):
			continue
		var turn := randf() * TAU
		for k in 8:
			var dir := Vector3.FORWARD.rotated(Vector3.UP, turn + k * TAU / 8)
			var from := p + Vector3.UP * 0.7
			var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(from, from + dir * 2.5, 1))
			if hit.is_empty() or absf(hit.normal.y) > 0.1:
				continue
			var out: Vector3 = hit.normal
			var at: Vector3 = hit.position + out * 0.36
			var floor_hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(at, at + Vector3.DOWN * 1.6, 1))
			if floor_hit.is_empty() or floor_hit.normal.y < 0.95 or absf(floor_hit.position.y - p.y) > 0.3:
				continue
			at = floor_hit.position
			var stand := NavigationServer3D.map_get_closest_point(nav, at + out)
			var way := NavigationServer3D.map_get_path(nav, home, stand, true)
			if stand.distance_to(at + out) < 0.5 and not way.is_empty() and way[-1].distance_to(stand) < 1.0:
				_place_box(Loot.any_kind(), at, atan2(out.x, out.z), randf() < 0.12)
			break


func _place_box(kind: String, at: Vector3, yaw: float, rich := false, title := "", stacks := []) -> LootBox:
	var b := _add_box(_next_box, kind, at, yaw, rich, title)
	_next_box += 1
	if not stacks.is_empty() or not b.is_city():
		b.stacks = stacks
		b.rolled = true
	return b


@rpc("authority", "reliable")
func _new_box(id: int, kind: String, at: Vector3, yaw: float, rich: bool, title: String) -> void:
	if not boxes.has(id):
		_add_box(id, kind, at, yaw, rich, title)


func _add_box(id: int, kind: String, at: Vector3, yaw: float, rich: bool, title: String) -> LootBox:
	var b := LootBox.new(id, kind, title, rich)
	b.game = self
	add_child(b)
	b.global_position = at
	b.rotation.y = yaw
	boxes[id] = b
	if kind == "body":
		var tw := b.create_tween()
		tw.tween_interval(BODY_LIES)
		tw.tween_callback(b.show_model.bind("duffel"))
	return b


func _add_exit(title: String, at: Vector3) -> void:
	var e := ExitZone.new(title)
	add_child(e)
	e.global_position = at
	exits.append(e)


## Everything somebody who comes in later has to know.
@rpc("authority", "reliable")
func _world(p_boxes: Array, p_exits: Array, p_time: float) -> void:
	raid_time = p_time
	for b in p_boxes:
		callv("_new_box", b.slice(0, 6))
		(boxes[b[0]] as LootBox).empty = b[6]
	if exits.is_empty():
		for e in p_exits:
			_add_exit(e[0], e[1])


func nearest_exit(from: Vector3) -> ExitZone:
	var best: ExitZone = null
	for e in exits:
		if best == null or from.distance_to(e.global_position) < from.distance_to(best.global_position):
			best = e
	return best


## Where a bot squad looks next: something close they haven't been to.
func next_box(team: int, from: Vector3) -> LootBox:
	var been: Dictionary = _seen_boxes.get_or_add(team, {})
	var near := boxes.values().filter(func(b: LootBox): return b.is_city() and not b.empty and not been.has(b.id))
	if near.is_empty():
		return null
	near.sort_custom(func(a, b): return a.global_position.distance_squared_to(from) < b.global_position.distance_squared_to(from))
	var pick: LootBox = near.slice(0, 4).pick_random()
	been[pick.id] = true
	return pick


## Where a cop on patrol walks to.
func beat(from: Vector3) -> Vector3:
	var some := []
	for i in 6:
		some.append(_beats.pick_random() if not _beats.is_empty() else _places.pick_random())
	some.sort_custom(func(a, b): return a.distance_squared_to(from) < b.distance_squared_to(from))
	return some[randi() % 3]


# ---------------------------------------------------------------- coming in
## Host: somebody's city has loaded.
func _person_arrived(id: int) -> void:
	if not Net.players.has(id) or exits.is_empty():
		return
	if find(id):
		if find(id).alive:
			return
		_free_slot(id)                  # back for another go
	if not running or time_left < TOO_LATE:
		_no_room.rpc_id(id, "That raid is almost over. Go in with the next one.")
		return
	var slot := _slot_for(Net.players[id].get("role", "squad"))
	if slot < 0:
		_no_room.rpc_id(id, "The city is full.")
		return
	var who: String = Net.players[id]["name"]
	var team := team_of(slot)
	var had_people := _count_people(team) > 0
	_put(slot, id, who if who != "" else "Player", false)
	if not had_people and team != COPS:               # a squad of your own: the bots in it make room
		for f in slots:
			if f.team == team and f.bot:
				_take_out(f)
	_send_roster()
	_world.rpc_id(id, boxes.values().map(func(b: LootBox): return [b.id, b.kind, b.global_position, b.rotation.y, b.rich, b.title, b.empty]),
		exits.map(func(e: ExitZone): return [e.title, e.global_position]), raid_time)
	_bring_back(slots[slot])
	_note("%s came into the city" % slots[slot].name)


## A spot for a new person, or -1. role: "squad" (with the host), "rival" or "cop".
func _slot_for(role: String) -> int:
	var with := me.team
	if role == "cop" or (role == "squad" and with == COPS):
		var s := _bot_slot(COPS)
		if s >= 0:
			return s
	elif role == "squad":
		var s := _bot_slot(with)
		if s >= 0:
			return s
	# a squad without people, best of all one that's gone already
	var best := -1
	var fewest := INF
	for t in _squads:
		if _count_people(t) > 0 or t == with:
			continue
		var up := slots.filter(func(f: Fighter): return f.team == t and f.alive).size()
		if up < fewest:
			fewest = up
			best = t
	if best >= 0:
		return _bot_slot(best)
	for t in _squads:
		if _bot_slot(t) >= 0:
			return _bot_slot(t)
	return -1


## Gone without a trace, for bots whose spot is needed.
func _take_out(f: Fighter) -> void:
	f.alive = false
	f.flags = AWAY
	f.back_in = INF
	if f.body:
		f.body.queue_free()
		f.body = null


@rpc("authority", "reliable")
func _no_room(why: String) -> void:
	Profile.note = why
	go_home()


func on_peer_left(id: int) -> void:
	if not is_host:
		return
	var f := find(id)
	if f == null:
		return
	var who := f.name
	_free_slot(id)
	_note("%s is gone" % who)


## Host: a person doesn't need their spot any more.
func _free_slot(id: int) -> void:
	var f := find(id)
	if f == null:
		return
	var i := slots.find(f)
	_put_bot(i)
	slots[i].flags = AWAY
	_squad_check(slots[i].team)
	_send_roster()


## Somebody whose raid is over goes to their home base. They stay connected.
@rpc("any_peer", "reliable")
func _bye() -> void:
	if is_host:
		Net.loaded.erase(multiplayer.get_remote_sender_id())
		_free_slot(multiplayer.get_remote_sender_id())


func _pick_place(f: Fighter) -> Vector3:
	var at: Vector3
	if f.team == COPS:
		var list: Array = _starts[COPS]
		at = list[(slots.find(f) - _squads * SQUAD) % list.size()]
	elif f.life == 0 and time_left > raid_time - 5.0:
		at = _starts[f.team][0]
	else:
		# later on: with your squad if they've just arrived, otherwise as far from everybody as it gets
		var lead := leader_of(f.team)
		if lead and (not f.bot or f.extra.get("with", false)):
			at = lead.global_position
		else:
			var most := -1.0
			for t in _starts:
				if t == COPS:
					continue
				var p: Vector3 = _starts[t][0]
				var near := 999.0
				for o in slots:
					var n := node_of(o)
					if o.alive and n:
						near = minf(near, n.global_position.distance_to(p))
				if near > most:
					most = near
					at = p
	var turn := slots.find(f) % SQUAD * TAU / SQUAD
	return _on_ground(at + Vector3(sin(turn), 0, cos(turn)) * 1.4)


func _bring_back(f: Fighter) -> void:
	var at := _pick_place(f)
	var middle: Vector3 = map.get_meta("minimap_center", (map.get_node("PlayerStart") as Node3D).global_position)
	var d := middle - at
	var yaw := atan2(-d.x, -d.z) if Vector2(d.x, d.z).length() > 1.0 else randf() * TAU
	f.hp = Player.MAX_HEALTH
	f.shield = 3.0
	f.since_hurt = 99.0
	f.flags = 0
	var life := _next_life
	_next_life += 1
	_tell(&"_back", [f.id, life, at, yaw, f.gun])
	_back(f.id, life, at, yaw, f.gun)


@rpc("authority", "reliable")
func _back(id: int, life: int, at: Vector3, yaw: float, gun: String) -> void:
	var f := find(id)
	if f == null:
		return
	f.flags = 0
	if f != me:
		super(id, life, at, yaw, gun)
		return
	f.life = life
	f.alive = true
	_go_in(at, yaw)


## You step into the city with what you packed at home.
func _go_in(at: Vector3, yaw: float) -> void:
	_been_away = false
	cop = me.team == COPS
	kit.changed.disconnect(_kit_changed)
	if cop:
		kit = Kit.police()
	else:
		Profile.arm()
		kit = Profile.kit
		Profile.stats["raids"] += 1
	kit.changed.connect(_kit_changed)
	Profile.save(true)
	_brought = Items.total(kit.everything())
	player.global_position = at + Vector3.UP * 0.1
	player.rotation.y = yaw
	player.pitch = 0.0
	player.velocity = Vector3.ZERO
	player.revive(Player.MAX_HEALTH)
	player.input_enabled = not _pause.visible
	_guns_held = [null]
	_kit_changed()
	if cop:
		hud.show_message("YOU'RE ON DUTY", "Find wanted people. Press X to order them to stop, then arrest them", 6.0, Color(0.55, 0.75, 1.0))
	else:
		hud.show_message("LOOT THE CITY", "Leave at a green smoke exit before the time runs out", 6.0, UI.GOLD)
	board.refresh()
	_ready_to_show = true


# ---------------------------------------------------------------- your kit and your hands
## Something moved in the bag: take it over into the guns, the vest and the ammo you can use.
func _kit_changed() -> void:
	if how != "":
		return
	var now := []
	for w in ["primary", "sidearm"]:
		if kit.worn[w]:
			now.append(kit.worn[w])
	var ids := func(l): return l.map(func(s): return s["id"] if s else "")
	if ids.call(now) != ids.call(_guns_held) and not now.is_empty():
		player.set_loadout(ids.call(now))
	_guns_held = now
	for i in mini(now.size(), player.guns.size()):
		player.guns[i].mag = int(now[i]["mag"])
		player.guns[i].reserve = kit.count(Items.AMMO_OF[now[i]["id"]])
		player.guns[i]["seen"] = player.guns[i].reserve
	var vest: Variant = kit.worn["vest"]
	player.has_vest = vest != null
	player.armor = float(vest["armor"]) if vest else 0.0
	_plates_seen = mini(kit.count("plate"), Player.MAX_PLATES)
	player.plates = _plates_seen
	board.kit_changed()


## And the other way: what you shot, loaded and broke comes off the kit.
func _use_up() -> void:
	if how != "" or not me or not me.alive:
		return
	for i in mini(_guns_held.size(), player.guns.size()):
		if _guns_held[i]:
			_guns_held[i]["mag"] = player.guns[i].mag
	if kit.worn["vest"]:
		kit.worn["vest"]["armor"] = player.armor
	var used := {}
	for i in mini(_guns_held.size(), player.guns.size()):
		var g := player.guns[i]
		var n: int = int(g.get("seen", g.reserve)) - g.reserve
		if n > 0:
			used[Items.AMMO_OF[g.id]] = n
	if player.plates < _plates_seen:
		used["plate"] = _plates_seen - player.plates
	for id in used:
		kit.take(id, used[id])


## Something that takes a moment. walk: you can move while you do it.
func start_action(text: String, secs: float, done: Callable, walk := false) -> void:
	action = {"text": text, "time": secs, "t": 0.0, "done": done, "at": player.global_position, "walk": walk}


func stop_action() -> void:
	action = {}


func _act(delta: float) -> void:
	var busy := not action.is_empty()
	if busy:
		if not player.alive or player.hands_up or (not action["walk"] and player.global_position.distance_to(action["at"]) > CHASED * 0.3) \
				or (Input.is_action_just_pressed("fire") and player.input_enabled):
			action = {}
		else:
			action["t"] += delta
			if action["t"] >= action["time"]:
				var done: Callable = action["done"]
				action = {}
				done.call()
	player.stowed = player.hands_up or not action.is_empty()
	player.pace = 0.35 if player.hands_up else (0.6 if not action.is_empty() else 1.0)


## The best thing for how badly you're hurt, or "".
func best_heal() -> String:
	var miss := Player.MAX_HEALTH - player.health
	var have := func(id): return kit.count(id) > 0
	if miss > 60.0 and have.call("medkit"):
		return "medkit"
	for id in ["bandage", "painkillers", "medkit"]:
		if have.call(id):
			return id
	return ""


func heal(id := "") -> void:
	if not _free():
		return
	if player.health >= Player.MAX_HEALTH - 0.5:
		hud.show_message("", "You're not hurt", 1.5)
		return
	if id == "":
		id = best_heal()
	if id == "":
		hud.show_message("", "You have nothing to heal with", 2.0)
		return
	var item: Dictionary = Items.LIST[id]
	Sfx.play("rustle", -6.0)
	start_action("Using " + str(item["name"]).to_lower(), item["time"], func():
		if kit.take(id, 1) > 0:
			player.health = minf(Player.MAX_HEALTH, player.health + float(item["heal"]))
			Sfx.play("plate_in", -10.0, 1.3), true)


## In the city, on your feet and not busy.
func _free() -> bool:
	return how == "" and player.alive and action.is_empty() and not player.hands_up and running


func _unhandled_input(event: InputEvent) -> void:
	if how != "" or not player.alive or _pause.visible:
		return
	if event.is_action_pressed("scoreboard"):
		board.toggle_bag()
	elif event.is_action_pressed("map"):
		board.toggle_map()
	elif event.is_action_pressed("body_cam"):
		board.toggle_footage()
	elif board.bag_open():
		return
	elif event.is_action_pressed("heal"):
		heal()
	elif event.is_action_pressed("surrender"):
		if cop:
			_shout()
		else:
			put_hands_up(not player.hands_up)


func put_hands_up(on: bool) -> void:
	if on and (me.flags & WANTED) == 0:
		hud.show_message("", "The police aren't after you", 2.0)
		return
	action = {}
	player.hands_up = on
	player.stowed = on
	if on:
		hud.show_message("HANDS UP", "Wait for a cop to arrest you, or press X to change your mind", 4.0, Color(0.55, 0.75, 1.0))


func _pause_input(event: InputEvent) -> void:
	if event.is_action_pressed("pause") and board and board.close_top():
		get_viewport().set_input_as_handled()
		return
	if board and (board.bag_open() or how != "") and event is InputEventMouseButton:
		return
	super(event)


func set_paused(p: bool) -> void:
	if how != "":
		return
	if p and board:
		while board.close_top():
			pass
	super(p)


# ---------------------------------------------------------------- searching
func box_prompt(b: LootBox) -> String:
	if how != "" or player.hands_up or board.bag_open() or not action.is_empty():
		return ""
	if cop:
		return ""                       # police don't loot
	if b.empty:
		return b.title + "  (empty)"
	return ("Press E to crack the %s" if b.slow() > 0.0 else "Press E to search the %s") % b.title.to_lower() if b.kind != "body" else "Press E to search %s" % b.title


func search(b: LootBox) -> void:
	if not _free() or cop:
		return
	if b.empty:
		_open_box(b)
		return
	Sfx.play("dial" if b.slow() > 0.0 else "rustle", -6.0)
	start_action("Cracking the safe" if b.slow() > 0.0 else "Searching", b.slow() if b.slow() > 0.0 else 0.8, _open_box.bind(b))


func _open_box(b: LootBox) -> void:
	b.cracked = true
	looking_in = b
	board.open_bag(b)
	if is_host:
		_look_in(me, b.id)
	else:
		_look.rpc_id(1, b.id)


@rpc("any_peer", "reliable")
func _look(id: int) -> void:
	if is_host:
		_look_in(find(multiplayer.get_remote_sender_id()), id)


func _look_in(f: Fighter, id: int) -> void:
	var b: LootBox = boxes.get(id)
	if f == null or b == null or not f.alive:
		return
	if not b.rolled:
		b.rolled = true
		b.stacks = Loot.roll(b.kind, b.rich)
		if b.kind == "safe" or b.rich:
			_ring_alarm(b.global_position)
	if b.is_city():
		_make_wanted(f, "You're wanted for robbery")
	b.set_meta("lookers", (b.get_meta("lookers", []) as Array).filter(func(i): return i != f.id) + [f.id])
	_show_inside(b)


## Tells everyone who has it open what's in there now.
func _show_inside(b: LootBox) -> void:
	for id in b.get_meta("lookers", []):
		if id == me.id:
			_inside(b.id, b.stacks)
		elif find(id):
			_inside.rpc_id(id, b.id, b.stacks)
	var none := b.stacks.is_empty()
	if none != b.empty:
		b.empty = none
		_tell(&"_is_empty", [b.id, none])


@rpc("authority", "reliable")
func _inside(id: int, stacks: Array) -> void:
	var b: LootBox = boxes.get(id)
	if b:
		if not is_host:
			b.stacks = Items.check_all(stacks).filter(func(s): return s != null)
		board.box_changed(b)


@rpc("authority", "reliable")
func _is_empty(id: int, none: bool) -> void:
	if boxes.has(id):
		boxes[id].empty = none


## You want n of the stack at `i`. It goes to that slot of the kit, or wherever there's room ("").
func take(b: LootBox, i: int, n: int, where := "", slot := 0) -> void:
	if i >= b.stacks.size() or how != "":
		return
	_wants.append([b, where, slot])
	var id: String = b.stacks[i]["id"]
	if is_host:
		_got(_hand_over(b.id, i, id, n))
	else:
		_ask.rpc_id(1, b.id, i, id, n)


@rpc("any_peer", "reliable")
func _ask(box: int, i: int, id: String, n: int) -> void:
	if is_host:
		_got.rpc_id(multiplayer.get_remote_sender_id(), _hand_over(box, i, id, n))


## Host: {} if somebody else was quicker.
func _hand_over(box: int, i: int, id: String, n: int) -> Dictionary:
	var b: LootBox = boxes.get(box)
	if b == null or i < 0 or i >= b.stacks.size() or b.stacks[i]["id"] != id or n < 1:
		return {}
	var have: Dictionary = b.stacks[i]
	var out := have.duplicate()
	out["n"] = mini(n, have["n"])
	have["n"] -= out["n"]
	if have["n"] <= 0:
		b.stacks.remove_at(i)
	_show_inside(b)
	return out


@rpc("authority", "reliable")
func _got(raw: Dictionary) -> void:
	var want: Array = _wants.pop_front() if not _wants.is_empty() else [null, "", 0]
	var s: Variant = Items.check(raw)
	if s == null:
		return
	if how == "":
		if want[1] != "" and kit.at(want[1], want[2]) == null and kit.fits(want[1], s):
			kit.put(want[1], want[2], s)
			return
		if want[1] == "":
			var worn := Kit.place_for(s["id"])
			if worn != "" and kit.worn[worn] == null:
				kit.put(worn, 0, s)
				return
		var left := kit.add(s)
		if left == 0:
			return
		s["n"] = left
		hud.show_message("", "No room for more", 1.5)
	if want[0] is LootBox and is_instance_valid(want[0]):
		give(want[0], s)
	else:
		drop(s)


func give(b: LootBox, s: Dictionary) -> void:
	if is_host:
		_put_in(b.id, s)
	else:
		_put_in.rpc_id(1, b.id, s)


@rpc("any_peer", "reliable")
func _put_in(box: int, raw: Dictionary) -> void:
	var b: LootBox = boxes.get(box)
	var s: Variant = Items.check(raw)
	if not is_host or b == null or s == null:
		return
	if b.stacks.size() >= LootBox.ROOM:
		var from := multiplayer.get_remote_sender_id() if online else 0
		var f := me if from == 0 or from == me.id else find(from)
		if f and node_of(f):
			_drop_at(node_of(f).global_position, s)
		return
	b.stacks.append(s)
	_show_inside(b)


## On the ground in front of you, in a bag somebody else can find.
func drop(s: Dictionary) -> void:
	var at := player.global_position - player.global_basis.z * 0.7
	if is_host:
		_drop_at(at, s)
	else:
		_dropped.rpc_id(1, at, s)


@rpc("any_peer", "reliable")
func _dropped(at: Vector3, raw: Dictionary) -> void:
	var s: Variant = Items.check(raw)
	if is_host and s and at.is_finite():
		_drop_at(at, s)


func _drop_at(at: Vector3, s: Dictionary) -> void:
	for b: LootBox in boxes.values():
		if b.kind == "bag" and b.global_position.distance_to(at) < 2.5 and b.stacks.size() < LootBox.ROOM:
			b.stacks.append(s)
			_show_inside(b)
			return
	_leave_box("bag", at, "", [s])


## Host: a body or a bag, on the floor under `at`.
func _leave_box(kind: String, at: Vector3, title: String, stacks: Array) -> void:
	var hit := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(at + Vector3.UP, at + Vector3.DOWN * 6.0, 1))
	if not hit.is_empty():
		at = hit.position
	var b := _place_box(kind, at, randf() * TAU, false, title, stacks)
	b.empty = stacks.is_empty()
	_tell(&"_new_box", [b.id, kind, at, b.rotation.y, false, title])


## A bot went through this one.
func bot_searched(b: RaidBot, box: LootBox) -> void:
	_make_wanted(b.fighter, "")
	if not box.rolled:
		box.rolled = true
		box.stacks = Loot.roll(box.kind, box.rich)
		if box.kind == "safe" or box.rich:
			_ring_alarm(box.global_position)
	for i in randi_range(1, box.stacks.size()) if not box.stacks.is_empty() else 0:
		box.stacks.pop_back()
	_show_inside(box)


# ---------------------------------------------------------------- the law (host)
func _make_wanted(f: Fighter, why: String) -> void:
	if f == null or f.team == COPS or f.flags & WANTED:
		return
	f.flags |= WANTED
	_tell(&"_flags", [f.id, f.flags, why])
	_flags(f.id, f.flags, why)


@rpc("authority", "reliable")
func _flags(id: int, flags: int, why: String) -> void:
	var f := find(id)
	if f == null:
		return
	f.flags = flags
	if f == me and why != "":
		hud.show_message("WANTED", why + ". The police will come after you", 4.0, Color(1.0, 0.4, 0.3))
		Sfx.play("deny", -6.0)


func _ring_alarm(at: Vector3) -> void:
	_tell(&"_alarm", [at])
	_alarm(at)
	for f in slots:
		if f.team == COPS and f.body is RaidBot:
			(f.body as RaidBot).called_to(at)


@rpc("authority", "reliable")
func _alarm(at: Vector3) -> void:
	for i in 6:
		get_tree().create_timer(i * 1.95, false).timeout.connect(func(): Sfx.play_at("alarm", at + Vector3.UP * 2.0, 6.0))
	if cop and how == "":
		call_at = at
		board.add_line("Alarm! It's on your map")
		get_tree().create_timer(60.0, false).timeout.connect(func():
			if call_at == at:
				call_at = Vector3.INF)


## Shots carry. Bots nearby may come and look.
func _heard_shot(f: Fighter) -> void:
	var n := node_of(f)
	if not is_host or n == null:
		return
	for o in slots:
		if o.alive and o.team != f.team and o.body is RaidBot and o.body.global_position.distance_to(n.global_position) < (90.0 if o.team == COPS else 50.0):
			(o.body as RaidBot).hears(n.global_position)


func _on_fired(gun: String) -> void:
	super(gun)
	if me:
		me.heard = HEARD_FOR
		_heard_shot(me)


func _show_shot(f: Fighter, gun: String, end: Vector3) -> void:
	super(f, gun, end)
	_heard_shot(f)


## You, as a cop: the wanted person in front of you has to stop.
func _shout() -> void:
	var best: Fighter = null
	var most := 0.86
	for f in slots:
		if f.team == COPS or not f.alive or f.body == null or f.flags & WANTED == 0:
			continue
		var to := chest_of(f.body) - player.camera.global_position
		var facing := to.normalized().dot(-player.camera.global_basis.z)
		if to.length() < 30.0 and facing > most and _clear(player.camera.global_position, chest_of(f.body)):
			most = facing
			best = f
	if best == null:
		hud.show_message("", "Nobody wanted in front of you", 1.5)
		return
	hud.show_message("", "You told %s to stop" % best.name, 2.0)
	if is_host:
		order(me, best)
	else:
		_order.rpc_id(1, best.id)


@rpc("any_peer", "reliable")
func _order(id: int) -> void:
	var by := find(multiplayer.get_remote_sender_id())
	if is_host and by and by.team == COPS:
		order(by, find(id))


## Host: a cop tells somebody to put their hands up.
func order(by: Fighter, f: Fighter) -> void:
	if f == null or not f.alive or _clock - float(f.extra.get("told", -99.0)) < 4.0:
		return
	f.extra["told"] = _clock
	if not f.bot:
		if f == me:
			_stop_police(by.name)
		else:
			_stop_police.rpc_id(f.id, by.name)
		return
	var b := f.body as RaidBot
	if b == null:
		return
	var will := 0.5 + (0.3 if f.hp < 50.0 else 0.0) - (0.2 if f.heard > 0.0 else 0.0) - 0.08 * bot_skill
	if by.bot:
		will *= 0.7
	if randf() < will:
		get_tree().create_timer(randf_range(0.6, 1.4), false).timeout.connect(func():
			if is_instance_valid(b) and b.alive:
				b.giving_up = RaidBot.GIVES_UP_FOR)
	elif node_of(by) and _count_people(f.team) == 0:        # a person's squad waits for what they do
		b.told_to_stop(node_of(by))


## Somewhere to run to when there's somebody at from.
func away_from(from: Vector3, me_at: Vector3) -> Vector3:
	var best := me_at
	var most := -INF
	for i in 12:
		var p: Vector3 = _places.pick_random()
		var good := p.distance_to(from) - absf(p.distance_to(me_at) - 30.0)
		if good > most:
			most = good
			best = p
	return best


@rpc("authority", "reliable")
func _stop_police(_by: String) -> void:
	if how == "" and not player.hands_up:
		board.show_order(RaidBot.ORDER_TIME)
		Sfx.play("whistle", -4.0)


func can_cuff(who: RemotePlayer) -> bool:
	return cop and how == "" and action.is_empty() and who._doing & RemotePlayer.HANDS_UP != 0


func start_cuffing(who: RemotePlayer) -> void:
	if not _free() or not can_cuff(who):
		return
	Sfx.play("cuffs", -4.0)
	start_action("Arresting " + who.player_name, RaidBot.CUFF_TIME, func():
		if is_instance_valid(who) and who.alive:
			if is_host:
				arrest(me, find(who.peer_id))
			else:
				_cuff.rpc_id(1, who.peer_id))


@rpc("any_peer", "reliable")
func _cuff(id: int) -> void:
	var by := find(multiplayer.get_remote_sender_id())
	if is_host and by and by.team == COPS and by.alive:
		arrest(by, find(id))


func arrest(by: Fighter, f: Fighter) -> void:
	if f == null or not f.alive or not running or not gave_up(f):
		return
	var a := node_of(by)
	var b := node_of(f)
	if a == null or b == null or a.global_position.distance_to(b.global_position) > 4.5:
		return
	f.alive = false
	f.flags = AWAY
	f.back_in = FRESH_SQUAD
	f.extra["jailed_by"] = by.id
	by.extra["arrests"] = int(by.extra.get("arrests", 0)) + 1
	_pay(by, PAY_ARREST, "Arrested " + f.name)
	if f.bot:
		var had := 0
		for i in (f.body as RaidBot).searched:
			had += Items.total(Loot.roll("body")) / 2
		_pay(by, int(had * PAY_SHARE), "Share of the loot")
	_tell(&"_jailed", [f.id, by.id])
	_jailed(f.id, by.id)
	_squad_check(f.team)


@rpc("authority", "reliable")
func _jailed(id: int, by_id: int) -> void:
	var f := find(id)
	var by := find(by_id)
	if f == null:
		return
	f.alive = false
	f.flags = AWAY
	if f == me:
		seized = kit.confiscate()
		by_whom = by.name if by else "the police"
		if is_host:
			_took(f, Items.total(seized))
		else:
			_seized.rpc_id(1, Items.total(seized))
		_finish("arrested")
		return
	if _matters(f) or (by and _matters(by)):
		board.add_line("%s was arrested" % f.name)
	if f.body:                       # on their knees until they're taken away
		var r := f.body
		f.body = null
		r.alive = true
		r.set_physics_process(false)
		r._doing = RemotePlayer.HANDS_UP
		r._speed = 0.0
		r._crouch = 1.0
		r.remove_from_group("teammates")
		for b: PvpBody in r.find_children("*", "PvpBody", false, false):
			b.queue_free()
		for c in r.find_children("*", "CuffPoint", false, false):
			c.queue_free()
		var tw := r.create_tween()
		tw.tween_interval(6.0)
		tw.tween_callback(r.queue_free)


@rpc("any_peer", "reliable")
func _seized(value: int) -> void:
	if is_host:
		_took(find(multiplayer.get_remote_sender_id()), value)


func _took(f: Fighter, value: int) -> void:
	if f and f.extra.has("jailed_by"):
		_pay(find(f.extra["jailed_by"]), int(clampi(value, 0, 200000) * PAY_SHARE), "Share of the loot")
		f.extra.erase("jailed_by")


func _pay(f: Fighter, amount: int, text: String) -> void:
	if f == null or f.bot or amount == 0:
		return
	if f == me:
		_paid(amount, text)
	else:
		_paid.rpc_id(f.id, amount, text)


@rpc("authority", "reliable")
func _paid(amount: int, text: String) -> void:
	if how != "" and how != "shift":
		return
	pay = maxi(pay + amount, 0)
	board.add_line("%s   %s$%d" % [text, "+" if amount > 0 else "-", absi(amount)])
	Sfx.play("buy" if amount > 0 else "deny", -8.0)


# ---------------------------------------------------------------- getting hurt and dying
func _deal(by: Fighter, to: Fighter, dmg: float, head: bool, melee: bool, dir: Vector3) -> void:
	if not running or by == null or to == null or not to.alive or by.team == to.team or to.shield > 0.0 or dmg <= 0.0:
		return
	var a := node_of(by)
	var from := a.global_position if a else Vector3.ZERO
	var gun: String = "knife" if melee else (str(player.current_gun().get("id", by.gun)) if by == me else (by.body.gun_id if by.body else by.gun))
	if by.team != COPS:
		_make_wanted(by, "You're wanted for shooting somebody")
		quarrel(by.team, to.team)
	elif to.flags & WANTED == 0 and not to.extra.get("wronged", false):
		to.extra["wronged"] = true
		_pay(by, PAY_INNOCENT, "You shot somebody who isn't wanted")
	to.since_hurt = 0.0
	if not to.bot:
		if to == me:
			_struck(dmg, from, by.id, gun, head, dir)
		else:
			_struck.rpc_id(to.id, dmg, from, by.id, gun, head, dir)
		return
	var soaked := minf(float(to.extra.get("armor", 0.0)), dmg)
	to.extra["armor"] = float(to.extra.get("armor", 0.0)) - soaked
	to.hp = maxf(0.0, to.hp - (dmg - soaked))
	if to.body is PvpBot:
		(to.body as PvpBot).hurt_by(a)
	if to.hp <= 0.0:
		var searched := (to.body as RaidBot).searched if to.body is RaidBot else 0
		_kill(by, to, gun, head, dir, Loot.of_bot(to.gun, to.extra["armor"], searched))


## Your computer keeps your health, because it knows your armor.
@rpc("authority", "reliable")
func _struck(dmg: float, from: Vector3, by_id: int, gun: String, head: bool, dir: Vector3) -> void:
	if not player.alive or how != "":
		return
	_last_hit = {"by": by_id, "gun": gun, "head": head, "dir": dir}
	player.take_damage(dmg, from)


func _on_died() -> void:
	if how != "":
		return
	var by := find(_last_hit.get("by", 0))
	by_whom = by.name if by else ""
	var left := kit.everything().duplicate(true)
	var args := [_last_hit.get("by", 0), _last_hit.get("gun", "knife"), _last_hit.get("head", false), _last_hit.get("dir", Vector3.FORWARD), left]
	if is_host:
		_fell(me, args)
	else:
		_i_fell.rpc_id(1, args)
	_finish("died")


@rpc("any_peer", "reliable")
func _i_fell(args: Array) -> void:
	if is_host and args.size() == 5:
		_fell(find(multiplayer.get_remote_sender_id()), args)


func _fell(f: Fighter, a: Array) -> void:
	if f == null or not f.alive or not (a[1] is String and a[3] is Vector3 and a[4] is Array):
		return
	_kill(find(int(a[0])), f, a[1], bool(a[2]), a[3], Items.check_all(a[4]).filter(func(s): return s != null))


## Host: `by` can be null.
func _kill(by: Fighter, to: Fighter, gun: String, head: bool, dir: Vector3, loot: Array) -> void:
	var n := node_of(to)
	var at := n.global_position if n else Vector3.ZERO
	to.alive = false
	to.back_in = FRESH_SQUAD
	to.deaths += 1
	if by:
		by.kills += 1
		if by.team == COPS and to.flags & WANTED:
			_pay(by, PAY_KILL, "Stopped " + to.name)
	_tell(&"_killed", [by.id if by else 0, to.id, gun, head, dir])
	_killed(by.id if by else 0, to.id, gun, head, dir)
	_leave_box("body", at, to.name, loot)
	if by:
		_send_footage(by, to)
	_squad_check(to.team)


@rpc("authority", "reliable")
func _killed(by_id: int, id: int, gun: String, head: bool, dir: Vector3) -> void:
	var by := find(by_id)
	var f := find(id)
	if f == null:
		return
	f.alive = false
	if by and (_matters(f) or _matters(by)):
		board.add_kill(by, f, gun, head)
	if f != me and f.body:
		(f.body.find_children("*", "PvpBody", false, false)[0] as PvpBody).fall(dir, head)
		f.body = null
	if by and by == me:
		player.kills += 1
		if head:
			player.headshots += 1
		player.hit_confirmed.emit(head, true)


## News is only shown when it's about your own squad: a list of every kill in the city would give too much away.
func _matters(f: Fighter) -> bool:
	return me != null and f.team == me.team


# ---------------------------------------------------------------- body cam
func _remember_routes(delta: float) -> void:
	_step_t -= delta
	if _step_t > 0.0:
		return
	_step_t = STEP
	for f in slots:
		var n := node_of(f)
		if not f.alive or n == null:
			continue
		var t: Array = _trails.get_or_add(f.id, [])
		t.append([_clock, n.global_position, n.rotation.y])
		if t.size() > REMEMBERS / STEP:
			t.pop_front()


## The squad that killed somebody gets their body cam: their route, and where their squad was.
func _send_footage(by: Fighter, to: Fighter) -> void:
	var people := slots.filter(func(f: Fighter): return f.team == by.team and not f.bot and f.alive)
	if people.is_empty() or not _trails.has(to.id):
		return
	var who := [to] + slots.filter(func(f: Fighter): return f.team == to.team and f != to and f.alive and _trails.has(f.id))
	var list := []
	for f: Fighter in who:
		var at := PackedVector3Array()
		var yaw := PackedFloat32Array()
		var t: Array = _trails[f.id]
		var first: float = _trails[to.id][0][0]
		for p in t:
			if p[0] >= first - 0.01:
				at.append(p[1])
				yaw.append(p[2])
		if at.size() > 1:
			list.append([f.name, at, yaw, f.gun])
	if list.is_empty() or list[0][0] != to.name:
		return
	for f: Fighter in people:
		if f == me:
			_footage(to.team, list)
		else:
			_footage.rpc_id(f.id, to.team, list)


## list: [name, places, which way they looked, gun] for the one who died, then the rest of their squad.
## All of them end at the moment of the kill, one point every STEP seconds.
@rpc("authority", "reliable")
func _footage(team: int, list: Array) -> void:
	if how != "" or list.is_empty():
		return
	route = {"team": team, "list": list, "left": SHOWN_FOR}
	board.new_footage()


# ---------------------------------------------------------------- the clock, exits and the end
func _process(delta: float) -> void:
	_clock += delta
	if not route.is_empty():
		route["left"] -= delta
		if route["left"] <= 0.0:
			route = {}
			board.new_footage()
	if me and how == "" and me.alive:
		_use_up()
		_act(delta)
		_watch_exits(delta)
		_warn()
	if is_host and running:
		_remember_routes(delta)
	_tidy(delta)
	_watch()
	super(delta)


func _warn() -> void:
	for s in [300, 60]:
		if time_left < s and time_left > s - 5 and not _told.has(s):
			_told[s] = true
			hud.show_message("%d MINUTE%s LEFT" % [s / 60, "S" if s > 60 else ""], "Then the police lock the city down and arrest everybody" if not cop else "Then your shift is over", 5.0, UI.GOLD)


func _watch_exits(delta: float) -> void:
	var here: ExitZone = null
	for e in exits:
		var d := player.global_position - e.global_position
		if Vector2(d.x, d.z).length() < ExitZone.RADIUS and absf(d.y) < 2.5:
			here = e
	if here == null:
		_been_away = true
	if here == null or player.hands_up or not _been_away:
		leaving = 0.0
		return
	leaving += delta
	if leaving >= ExitZone.HOLD:
		if is_host:
			_someone_left(me, here.global_position)
		else:
			_im_out.rpc_id(1, here.global_position)
		by_whom = here.title
		_finish("shift" if cop else "left")


@rpc("any_peer", "reliable")
func _im_out(at: Vector3) -> void:
	if is_host:
		_someone_left(find(multiplayer.get_remote_sender_id()), at)


## A person got out. Bots of the squad who are close by come along.
func _someone_left(f: Fighter, at: Vector3) -> void:
	if f == null:
		return
	_gone(f)
	if f.team == COPS:
		return
	for o in slots:
		if o.team == f.team and o.bot and o.alive and o.body and o.body.global_position.distance_to(at) < 15.0:
			_gone(o)


func squad_leaves(team: int, e: ExitZone) -> void:
	for f in slots:
		if f.team == team and f.bot and f.alive and f.body and f.body.global_position.distance_to(e.global_position) < 9.0:
			_gone(f)


func _gone(f: Fighter) -> void:
	f.alive = false
	f.flags = AWAY
	f.back_in = FRESH_SQUAD
	_tell(&"_got_out", [f.id])
	_got_out(f.id)
	_squad_check(f.team)


@rpc("authority", "reliable")
func _got_out(id: int) -> void:
	var f := find(id)
	if f == null:
		return
	f.alive = false
	f.flags = AWAY
	if f != me and _matters(f):
		board.add_line("%s got out" % f.name)
	if f.body:
		f.body.queue_free()
		f.body = null


## Host: when a whole bot squad is gone, another one comes into the city later.
func _squad_check(team: int) -> void:
	var gone := slots.all(func(f: Fighter): return f.team != team or (f.bot and not f.alive))
	for f in slots:
		if f.team == team and f.bot and not f.alive and not f.extra.has("spare"):
			f.back_in = FRESH_SQUAD + randf_range(0.0, 40.0) if gone else INF
	if gone:                              # all of them at the same time
		var first := INF
		for f in slots:
			if f.team == team and not f.extra.has("spare"):
				first = minf(first, f.back_in)
		for f in slots:
			if f.team == team and not f.extra.has("spare"):
				f.back_in = first
				f.extra["again"] = true


func _referee(delta: float) -> void:
	if not running:
		return
	_call_cd -= delta
	var fresh := false
	for i in slots.size():
		var f := slots[i]
		if f.alive:
			f.shield -= delta
			f.since_hurt += delta
			if f.bot and f.since_hurt > HEALS_AFTER:
				f.hp = minf(Player.MAX_HEALTH, f.hp + 12.0 * delta)
			continue
		if not f.bot or f.back_in == INF:
			continue
		f.back_in -= delta
		if f.back_in <= 0.0 and time_left > TOO_LATE:
			var first := leader_of(f.team) == null
			_put_bot(i)
			slots[i].extra["with"] = not first
			fresh = true
			_quarrels.erase(Vector2i(f.team, COPS))
			_seen_boxes.erase(f.team)
			slots[i].back_in = -1.0
	if fresh:
		_send_roster()
		for f in slots:
			if f.bot and not f.alive and f.back_in == -1.0:
				f.back_in = INF
				_bring_back(f)
	if time_left <= 0.0:
		running = false
		_tell(&"_time_up", [])
		_time_up()


@rpc("authority", "reliable")
func _time_up() -> void:
	running = false
	if how != "":
		return
	if cop:
		_finish("shift")
	else:
		seized = kit.confiscate()
		_finish("lockdown")


## Your raid is over. What you keep is saved right away, before anything can go wrong.
func _finish(p_how: String) -> void:
	if how != "":
		return
	how = p_how
	action = {}
	looking_in = null
	route = {}
	leaving = 0.0
	player.hands_up = false
	player.stowed = false
	var found := Items.total(kit.everything()) - _brought
	if me:
		me.alive = false
	if cop:
		if how == "died":
			pay = int(pay * PAY_DEAD)
		elif how == "quit":
			pay = 0
		Profile.cash += pay
	else:
		match how:
			"left", "lost":
				Profile.stats["escaped"] += 1
				Profile.stats["best"] = maxi(Profile.stats["best"], found)
			"arrested", "lockdown":
				Profile.stats["arrested"] += 1
			_:
				Profile.stats["died"] += 1
				kit = Kit.new()
				Profile.kit = kit
	Profile.save(false)
	player.alive = false
	player.input_enabled = false
	while board.close_top():
		pass
	board.show_result(found)
	Sfx.play("round_end" if how in ["left", "shift", "lost"] else "game_over", -6.0)


## Anybody of flesh and blood still in the city, besides you?
func others_inside() -> bool:
	return is_host and online and slots.any(func(f: Fighter): return not f.bot and f != me and f.alive)


func go_home() -> void:
	if _leaving_scene:
		return
	_leaving_scene = true
	if is_host and online:
		Net.in_game = false
		_tell(&"_city_closed", [])
		Net.loaded.clear()
	elif online:
		_bye.rpc_id(1)
		Net.in_game = false
	Loading.go("res://scenes/home.tscn")


## The host went home, so there's no city any more. Nobody should lose their things because of that.
@rpc("authority", "reliable")
func _city_closed() -> void:
	if how == "":
		by_whom = "The host went home, so the raid is over"
		_finish("shift" if cop else "lost")


func on_host_lost(message: String) -> void:
	online = false
	if how == "":
		by_whom = message
		_finish("shift" if cop else "lost")
	else:
		Profile.note = message


# ---------------------------------------------------------------- leaving by the pause menu
func _more_in_pause_menu(box: VBoxContainer) -> void:
	_button(box, "How it works", func(): board.show_help())
	_button(box, "Give up and go home", _ask_quit.bind(go_home))
	if online and is_host:
		_button(box, "Copy join code", func(): DisplayServer.clipboard_set(Net.join_code if Net.join_code != "" else Net.local_code))


func _to_menu() -> void:
	_ask_quit(_really_menu)


func _really_menu() -> void:
	super._to_menu()


func _quit_game() -> void:
	_ask_quit(_really_quit)


func _really_quit() -> void:
	super._quit_game()


## Walking out in the middle of a raid is the same as dying there.
func _ask_quit(then: Callable) -> void:
	if how != "" or me == null or not me.alive:
		then.call()
		return
	board.ask("GIVE UP?", "You lose %s." % ("this shift's pay" if cop else "everything you're carrying, guns and armor too"), "Give up", func():
		var left := kit.everything().duplicate(true)
		if is_host:
			_fell(me, [0, "knife", false, Vector3.FORWARD, left])
		else:
			_i_fell.rpc_id(1, [0, "knife", false, Vector3.FORWARD, left])
		_finish("quit")
		then.call())


# ---------------------------------------------------------------- after your own raid: watch the others
func _watch() -> void:
	var who: RemotePlayer = null
	if how != "" and online:
		for f in slots:
			if f.alive and f.body and (who == null or (me and f.team == me.team)) and not f.bot:
				who = f.body
	if who == null:
		if _watcher:
			_watcher.queue_free()
			_watcher = null
			player.camera.make_current()
		return
	if _watcher == null:
		_watcher = Camera3D.new()
		_watcher.far = player.camera.far
		add_child(_watcher)
		_watcher.make_current()
	var head := who.global_position + Vector3.UP * 1.7
	var back := head + who.global_basis.z * 2.6 + Vector3.UP * 0.4
	var hit := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(head, back, 1))
	_watcher.global_position = back if hit.is_empty() else hit.position.lerp(head, 0.1)
	_watcher.look_at(head - who.global_basis.z * 4.0)


# ---------------------------------------------------------------- the network, and saving work
func _send_states() -> void:
	if not online or me == null:
		return
	if me.alive and player.alive and not player.guns.is_empty():
		_tell(&"_state", [me.id, me.life, player.global_position, player.global_rotation.y, Vector2(player.velocity.x, player.velocity.z).length(),
			player.crouch, player.current_gun().id, player.pitch, player.doing(), player.doing_progress()])
	if not is_host:
		return
	# bots go out together, the ones far away from you less often
	_far_t = (_far_t + 1) % 5
	for id in _people():
		var n := node_of(find(id))
		var pack := []
		for f in slots:
			if not f.bot or not f.alive or f.body == null:
				continue
			if n and _far_t != absi(f.id) % 5 and n.global_position.distance_to(f.body.global_position) > 70.0:
				continue
			var b := f.body
			pack.append([f.id, f.life, b._target_pos, b._target_yaw, b._speed, b._crouch, b.gun_id, b._pitch, b._doing, b._progress])
			if pack.size() == 8:
				_bots.rpc_id(id, pack)
				pack = []
		if not pack.is_empty():
			_bots.rpc_id(id, pack)


@rpc("authority", "unreliable_ordered")
func _bots(pack: Array) -> void:
	for a: Array in pack:
		callv("_state", a)


## Soldiers nobody looks at keep their last pose. Everybody you see is on a layer of their own,
## so body cam footage can leave them out (BodyCam).
func _tidy(delta: float) -> void:
	_tidy_t -= delta
	if _tidy_t > 0.0:
		return
	_tidy_t = 0.25
	var eye := get_viewport().get_camera_3d()
	for f in slots:
		if f.body == null:
			continue
		var seen := f.body.get_node_or_null("Seen") as VisibleOnScreenNotifier3D
		var near := eye != null and eye.global_position.distance_to(f.body.global_position) < 12.0
		if f.body._hold:
			f.body._hold.active = near or seen == null or seen.is_on_screen()
		if f.body.get_meta("gun_seen", "?") != f.body.gun_id:
			f.body.set_meta("gun_seen", f.body.gun_id)
			for v: VisualInstance3D in f.body.find_children("*", "VisualInstance3D", true, false):
				if not v is Light3D:
					v.layers = BodyCam.LIVE


## Net asks this when the host starts another raid: you're still in the last one.
func raid_opened() -> bool:
	return false


# ---------------------------------------------------------------- what the maps show (Minimap and CityMap)
## [{"at": place, "kind": "exit"/"last"/"alarm"/"mark", "text", "color"}]
func map_marks() -> Array:
	var out := []
	for e in exits:
		out.append({"at": e.global_position, "kind": "exit", "text": e.title, "color": ExitZone.GREEN})
	if call_at.is_finite():
		out.append({"at": call_at, "kind": "alarm", "text": "Alarm", "color": Color(1.0, 0.75, 0.2)})
	if not route.is_empty():
		var list: Array = route["list"]
		for i in range(1, list.size()):
			out.append({"at": list[i][1][-1], "kind": "last", "text": list[i][0], "color": Color(1.0, 0.35, 0.25)})
	return out


## The way they came, oldest point first.
func route_line() -> PackedVector3Array:
	return route["list"][0][1] if not route.is_empty() else PackedVector3Array()
