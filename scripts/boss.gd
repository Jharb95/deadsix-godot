class_name Boss
extends Zombie
## THE WELDER: the giant who comes every fifth round. A zombie like the others for the rest of the game (spawning,
## network copies, points), with a mind of his own:
##   swipe    close by, like any zombie but slower and much harder
##   slam     both fists into the ground: a shockwave that hits everyone near him who isn't in the air
##   charge   braces, then runs in a straight line. Into a wall = he's stunned and takes double damage
##   rock     tears a lump out of the ground and throws it at whoever keeps away, or stands where he can't come
## His steel welding mask stops bullets. Shoot it off (or wound him badly) and he goes berserk: faster and angrier,
## but now a headshot is a headshot.
##
## Online the host decides what he does and tells everyone with boss_act (zombies_game.gd). A fist, shockwave or rock
## that lands somewhere is checked by every player's own computer, so jumping over the shockwave always works.

const EVERY := 5                    # rounds
const NAME := "THE WELDER"
const HEALTH_X := 10.0              # times a normal zombie's health the first time...
const HEALTH_MORE := 3.0            # ...and this much more each time he comes back
const HEALTH_MOST := 25.0
const PER_PLAYER := 0.6             # extra health for every other player
const MASK_SHARE := 0.22            # the mask takes this share of his health, in headshots
const MASK_OFF_AT := 0.45           # or falls off by itself when he's down to this
const THROUGH_MASK := 0.2           # how much of a hit on the mask he feels
const STUN_X := 2.0                 # damage while he's stunned
const SKULL_X := 3.0                # Instant Kill doesn't kill him, it does this
const NUKE_SHARE := 0.25            # and a Nuke takes this much of his health

const WALK := 2.3
const RUN := 4.3                    # berserk. You walk at 4.6 and run at 7.
const CHARGE := 9.0
const REACH := 2.15                 # he starts a swing from here...
const SWIPE_REACH := 2.9            # ...and hits you if you're still this close
const SWIPE_DAMAGE := 55.0
const SWIPE_AT := 0.58              # must match SWING in tools/zombies/bake_boss.gd
const SWIPE_LONG := 1.25
const SLAM_AT := 1.0
const SLAM_REACH := 5.5
const SLAM_DAMAGE := [75.0, 25.0]   # right under his fists, and at the edge
const THROW_GRAB := 0.55
const THROW_AT := 1.25
const ROCK_DAMAGE := [50.0, 20.0]
const ROCK_REACH := 2.2
const CHARGE_DAMAGE := 65.0
const CHARGE_LONG := 2.3
const STUN_LONG := 3.0
const LONG := {"roar": 2.2, "slam": 2.0, "throw": 1.9, "brace": 1.0, "swipe": SWIPE_LONG, "charge": CHARGE_LONG, "stun": STUN_LONG}
const ANIM := {"roar": "swipes/Roar", "slam": "swipes/Slam", "throw": "swipes/Throw", "brace": "swipes/Brace", "stun": "swipes/Stun"}
const RISE := 1.6                   # seconds to climb out of the ground
const DEPTH := 3.1

## Where the mask sits on the head bone, measured on the model.
const MASK_AT := Vector3(0, 0.09, 0.035)
const MASK_SIZE := 1.0

var masked := true
var mask_hp := 1.0
var berserk := false
var act := ""                       # what he's doing, "" = walking around

var _act_t := 0.0
var _aim := Vector3.ZERO            # where the throw or charge is going
var _swings := 0
var _cd := {"slam": 4.0, "charge": 7.0, "throw": 5.0, "swipe": 0.0}
var _rammed := []
var _mask: Node3D
var _mask_box: Area3D
var _hand: Node3D
var _stoop: SkeletonModifier3D
var _roof_t := 0.0
var _players := 1
var _no_way := 0.0                  # how long there hasn't been a way to his target


static func health_for(round_num: int, players: int) -> float:
	var again := maxi(round_num / EVERY, 1) - 1
	var x := minf(HEALTH_X + HEALTH_MORE * again, HEALTH_MOST)
	return base_health(round_num) * x * (1.0 + PER_PLAYER * (players - 1))


func setup(p_kind: String, round_num: int, p_target: Node3D, p_game: Node) -> void:
	super(p_kind, round_num, p_target, p_game)
	_players = 1 + (p_game.teammates().size() if p_game and p_game.has_method("teammates") else 0)
	max_hp = health_for(round_num, _players)
	hp = max_hp
	mask_hp = max_hp * MASK_SHARE
	runs = false
	speed = WALK


func _ready() -> void:
	super()
	add_to_group("boss")
	# a wider body, but not wider than the paths the zombies' map has room for
	for c in get_children():
		if c is CollisionShape3D:
			(c.shape as CapsuleShape3D).radius = 0.45
			(c.shape as CapsuleShape3D).height = 2.1
			c.position.y = 1.05
	_model.position.y = -DEPTH
	var skel := _model.find_child("Skeleton3D", true, false) as Skeleton3D
	if skel == null:
		return
	_put_on_mask(skel)
	_hand = BoneAttachment3D.new()
	_hand.bone_name = "wrist.R"
	skel.add_child(_hand)
	_stoop = SkeletonModifier3D.new()
	_stoop.set_script(load("res://scripts/boss_stoop.gd"))
	skel.add_child(_stoop)


func _put_on_mask(skel: Skeleton3D) -> void:
	var bone := skel.find_bone("head")
	var att := BoneAttachment3D.new()
	att.bone_name = "head"
	skel.add_child(att)
	_mask = make_mask()
	var rest := skel.get_bone_global_rest(bone)
	_mask.transform = rest.affine_inverse() * Transform3D(Basis.from_scale(Vector3.ONE * MASK_SIZE), rest.origin + MASK_AT)
	att.add_child(_mask)
	# bullets that hit the mask count as hits on the head
	_mask_box = _make_hitbox("head")
	var box := BoxShape3D.new()
	box.size = Vector3(0.24, 0.34, 0.24)
	(_mask_box.get_child(0) as CollisionShape3D).shape = box
	_mask_box.position = Vector3(0, -0.005, 0.03)
	_mask.add_child(_mask_box)


## The welding mask. Something is still glowing behind the dark glass.
static func make_mask() -> Node3D:
	var m: Node3D = (load("res://assets/perks/mask.gltf") as PackedScene).instantiate()
	var glass := StandardMaterial3D.new()
	glass.albedo_color = Color(0.012, 0.014, 0.012)
	glass.roughness = 0.12
	glass.emission_enabled = true
	glass.emission = Color(1.0, 0.25, 0.03)
	glass.emission_texture = _embers()
	glass.emission_operator = BaseMaterial3D.EMISSION_OP_MULTIPLY
	glass.emission_energy_multiplier = 5.0
	PerkMachine.pane(m, "Lens_glass", glass)
	# the embers light him up from the front, so you can still make him out in the shade
	var glow := OmniLight3D.new()
	glow.light_color = Color(1.0, 0.66, 0.42)
	glow.light_energy = 0.7
	glow.omni_range = 2.6
	glow.position = Vector3(0, -0.05, 0.55)
	m.add_child(glow)
	return m


static var _ember_tex: Texture2D


## Two smouldering eyes a hand's width behind dark glass.
static func _embers() -> Texture2D:
	if _ember_tex == null:
		_ember_tex = FX._radial(64, func(u: float, v: float) -> Color:
			var l := Vector2(u + 0.46, v * 0.62 - 0.02).length()
			var r := Vector2(u - 0.46, v * 0.62 + 0.03).length()
			var eyes := exp(-l * l * 60.0) + exp(-r * r * 60.0) * 0.85
			var haze := (exp(-l * l * 7.0) + exp(-r * r * 7.0)) * 0.16
			var i := clampf(eyes + haze, 0.0, 1.0)
			return Color(i, i, i, 1.0))
	return _ember_tex


# ---------------------------------------------------------------- every frame
func _process(delta: float) -> void:
	super(delta)
	if not alive:
		return
	_roof_t -= delta
	if _roof_t <= 0.0 and _stoop:
		_roof_t = 0.15
		var from := global_position + Vector3.UP * 0.6
		var q := PhysicsRayQueryParameters3D.create(from, from + Vector3.UP * 3.0, 1)
		var hit := get_world_3d().direct_space_state.intersect_ray(q)
		_stoop.want = 0.0 if hit.is_empty() else clampf((2.95 - (hit.position.y - global_position.y)) / 0.7, 0.0, 1.0)


func _rise_fx() -> void:
	if not is_inside_tree():
		return
	Sfx.play_at("boss_in", global_position, 4.0)
	FX.ground_hit(get_parent(), global_position, 2.2)


func _physics_process(delta: float) -> void:
	if not alive:
		super(delta)
		return
	if rising > 0.0:
		var before := rising
		rising = maxf(0.0, rising - delta / RISE)
		_model.position.y = -DEPTH * rising * rising
		if before > 0.55 and rising <= 0.55:
			FX.ground_hit(get_parent(), global_position, 3.0)
			_shake(1.0, 16.0)
		if rising <= 0.0:
			collision_layer = 4
			_progress_pos = global_position
			if not puppet:
				_start("roar")
		return
	if act != "":
		_run_act(delta)
	if puppet:
		_follow_host(delta)
		return
	if _vault > 0.0:
		_do_vault(delta)
		return
	for k in _cd:
		_cd[k] -= delta * (1.6 if berserk else 1.0)
	if act == "":
		_think(delta)
	elif act == "charge":
		_charge(delta)
	else:
		velocity.x = move_toward(velocity.x, 0, delta * 14.0)
		velocity.z = move_toward(velocity.z, 0, delta * 14.0)
		if _has_target() and (act == "brace" or act == "throw" and _act_t < THROW_AT or act in ["swipe", "slam"] and _act_t < 0.5):
			_face(target.global_position - global_position, delta * (4.0 if act != "brace" else 6.0))
		_apply_gravity_and_move(delta)


func _has_target() -> bool:
	return target != null and is_instance_valid(target) and target.alive


# ---------------------------------------------------------------- deciding (host only)
func _think(delta: float) -> void:
	_groan -= delta
	if _groan <= 0.0:
		_groan = randf_range(3.0, 6.0)
		_voice()
	if not _has_target():
		velocity.x = 0.0
		velocity.z = 0.0
		_play("Idle", 0.3)
		_apply_gravity_and_move(delta)
		return
	var to := target.global_position - global_position
	var up := absf(to.y)
	to.y = 0.0
	var dist := to.length()
	var level := up < 1.8
	var clear := _sees(target)
	if level and dist < REACH and _cd["swipe"] <= 0.0 and clear:
		# every third swing is the big one, and always when he's surrounded
		if _cd["slam"] <= 0.0 and (_swings >= 2 or _close_by(3.5) > 1):
			_start("slam")
		else:
			_start("swipe", Vector3(randi_range(0, 2), 0, 0))
		return
	if level and dist < 4.6 and _cd["slam"] <= 0.0 and clear:
		_start("slam")
		return
	if level and dist > 6.0 and dist < 20.0 and _cd["charge"] <= 0.0 and clear and _open_road(target.global_position):
		_start("brace")
		return
	if dist < 32.0 and dist > 5.0 and _cd["throw"] <= 0.0 and clear and (dist > 9.0 or _no_way > 1.5 or not level):
		_start("throw")
		return
	_chase(delta, to, dist, level)


func _chase(delta: float, to: Vector3, dist: float, level: bool) -> void:
	_repath -= delta
	if _repath <= 0.0:
		_repath = 0.25
		_agent.target_position = target.global_position
	_no_way = _no_way + delta if not _agent.is_target_reachable() else 0.0
	var go := Vector3.ZERO
	if dist < 3.0 and level and _sees(target):
		if dist > REACH * 0.8:
			go = to.normalized()
		else:
			_face(to, delta * 5.0)
	elif not _agent.is_navigation_finished():
		go = _agent.get_next_path_position() - global_position
		go.y = 0.0
		go = go.normalized()
	speed = RUN if berserk else WALK
	runs = berserk
	_agent.velocity = go * speed * Tuning.of("zombie_speed")
	if go.length() > 0.1:
		_face(go, delta * 5.0)
	if go == Vector3.ZERO and Vector2(velocity.x, velocity.z).length() < 0.3:
		_play("Idle", 0.3)
	else:
		_move_anim(runs, Vector2(velocity.x, velocity.z).length(), delta)
	# wedged somewhere for a long time: he digs himself in and comes up closer
	_progress_t += delta
	if _progress_t > 7.0:
		if global_position.distance_to(_progress_pos) < 1.0 and dist > 6.0 and game:
			game.respawn_zombie(self)
		_progress_t = 0.0
		_progress_pos = global_position


func _sees(who: Node3D) -> bool:
	var q := PhysicsRayQueryParameters3D.create(global_position + Vector3.UP * 1.7, who.global_position + Vector3.UP * 1.2, 1)
	return get_world_3d().direct_space_state.intersect_ray(q).is_empty()


func _close_by(within: float) -> int:
	var n := 0
	for p in game._targets():
		if p.global_position.distance_to(global_position) < within:
			n += 1
	return n


## Is there ground he can walk on all the way, with room for his shoulders?
func _open_road(to: Vector3) -> bool:
	var map := get_world_3d().navigation_map
	for i in range(1, 7):
		var p := global_position.lerp(to, i / 6.0)
		if NavigationServer3D.map_get_closest_point(map, p).distance_to(p) > 0.8:
			return false
	return true


# ---------------------------------------------------------------- doing it (on every computer)
## Host: he starts something. Everyone sees it.
func _start(what: String, at := Vector3.ZERO) -> void:
	do_act(what, at)
	if game and game.online:
		game.boss_act.rpc(zid, what, at)


func do_act(what: String, at := Vector3.ZERO) -> void:
	act = what
	_act_t = 0.0
	_agent.velocity = Vector3.ZERO        # or it keeps pushing him the way he was walking
	_aim = at
	_anim_now = ""
	var hurry := 1.12 if berserk and what in ["slam", "throw", "brace"] else 1.0
	match what:
		"swipe":
			_swipe = clampi(int(at.x), 0, 2)
			_play(SWIPES[0][_swipe], 0.12)
			_say_big("boss_throw", 0.0, randf_range(0.95, 1.1))
		"charge":
			_rammed.clear()
			collision_mask = 1            # he runs through people, not around them
			_say_big("boss_roar2", 3.0, 1.0)
		_:
			_play(ANIM.get(what, "Idle"), 0.15, hurry)
			_act_speed = hurry
	match what:
		"roar":
			_say_big("boss_roar1", 6.0, 1.08 if berserk else 0.95)
		"slam", "throw":
			_say_big("boss_throw", 2.0, randf_range(0.85, 0.95))
		"brace":
			_say_big("boss_throw", 3.0, 0.75)
		"stun":
			_say_big("zombie_groan3", 6.0, 0.6)
	if not what in ["roar", "slam", "throw", "brace"]:
		_act_speed = 1.0


var _act_speed := 1.0


func _run_act(delta: float) -> void:
	var before := _act_t
	_act_t += delta * _act_speed
	var now := func(at: float) -> bool: return before < at and _act_t >= at
	match act:
		"roar":
			if now.call(0.65):
				_shake(0.8, 20.0)
		"swipe":
			if now.call(SWIPE_AT) and not puppet and _has_target():
				var to := target.global_position - global_position
				var up := absf(to.y)
				to.y = 0.0
				if to.length() < SWIPE_REACH and up < 2.2 and _sees(target) and (-global_basis.z).dot(to.normalized()) > 0.2:
					target.take_damage(SWIPE_DAMAGE * Tuning.of("zombie_damage"), global_position)
		"slam":
			if now.call(SLAM_AT):
				var at := global_position - global_basis.z * 1.5
				Sfx.play_at("boss_slam", at + Vector3.UP * 0.3, 6.0)
				FX.ground_hit(get_parent(), at, SLAM_REACH)
				_shake(1.6, 18.0)
				_hit_around(at, SLAM_REACH, SLAM_DAMAGE, true)
		"throw":
			if now.call(THROW_GRAB):
				_hold_rock()
			if now.call(THROW_AT):
				_let_go()
	if _act_t >= float(LONG.get(act, 1.0)):
		_done()


func _done() -> void:
	var was := act
	act = ""
	_anim_now = ""
	collision_mask = 1 | 2
	if puppet:
		return
	match was:
		"brace":
			var dir := target.global_position - global_position if _has_target() else -global_basis.z
			dir.y = 0.0
			_start("charge", dir.normalized())
		"swipe":
			_cd["swipe"] = 0.25 if berserk else 0.6
			_swings += 1
		"slam":
			_cd["slam"] = 7.0
			_cd["swipe"] = 0.4
			_swings = 0
		"throw":
			_cd["throw"] = 6.0 if _no_way < 1.5 else 2.5
		"charge":
			_cd["charge"] = 11.0


## Host only: straight ahead until something stops him.
func _charge(delta: float) -> void:
	velocity.x = _aim.x * CHARGE
	velocity.z = _aim.z * CHARGE
	_face(_aim, delta * 10.0)
	_move_anim(true, CHARGE * 0.8, delta)
	_apply_gravity_and_move(delta)
	for p in game._targets():
		var to: Vector3 = p.global_position - global_position
		if p not in _rammed and absf(to.y) < 2.2 and Vector2(to.x, to.z).length() < 1.6:
			_rammed.append(p)
			p.take_damage(CHARGE_DAMAGE * Tuning.of("zombie_damage"), global_position)
	var map := get_world_3d().navigation_map
	var into_wall := is_on_wall() and get_wall_normal().dot(_aim) < -0.45
	if into_wall and _act_t > 0.1:
		_cd["charge"] = 11.0
		collision_mask = 1 | 2
		_start("stun")
		velocity = -_aim * 1.5
		if game.online:
			game.boss_crash.rpc(zid)
		else:
			crash()
	elif NavigationServer3D.map_get_closest_point(map, global_position).distance_to(global_position) > 1.2 or _rammed.size() > 0 and _act_t > 0.9:
		_act_t = CHARGE_LONG           # out of road (or he got somebody): he skids to a halt


## Everyone: he ran into a wall.
func crash() -> void:
	var at := global_position - global_basis.z * 0.8 + Vector3.UP * 1.4
	Sfx.play_at("boss_crash", at, 6.0)
	FX.dirt(get_parent(), global_position - global_basis.z * 0.6)
	FX.sparks(get_parent(), at + Vector3.UP * 0.6, global_basis.z)
	_shake(1.4, 18.0)


## Hurts the player on this computer, and on the host the AI teammates, if they're near enough.
## jump: whoever is in the air when it passes isn't touched.
func _hit_around(at: Vector3, reach: float, damage: Array, jump: bool) -> void:
	hit_around(game, at, reach, damage, jump, global_position)


static func hit_around(g: Node, at: Vector3, reach: float, damage: Array, jump: bool, from: Vector3) -> void:
	if g == null:
		return
	var who: Array = [g.player]
	if g.is_host:
		who += g.teammates().filter(func(r): return r is Bot)
	for p in who:
		if not p.alive:
			continue
		var to: Vector3 = p.global_position - at
		var up := absf(to.y)
		to.y = 0.0
		if to.length() > reach or up > 2.0:
			continue
		if jump and p is Player and not p.is_on_floor():
			continue
		var wall := PhysicsRayQueryParameters3D.create(at + Vector3.UP * 0.9, p.global_position + Vector3.UP * 0.9, 1)
		if not p.get_world_3d().direct_space_state.intersect_ray(wall).is_empty():
			continue
		p.take_damage(lerpf(damage[0], damage[1], to.length() / reach) * Tuning.of("zombie_damage"), from)
		if p is Player and p.alive and not p.noclip:
			p.velocity += to.normalized() * 7.0 + Vector3.UP * 2.5


# ---------------------------------------------------------------- the rock
func _hold_rock() -> void:
	Sfx.play_at("boss_rubble", global_position, 2.0, 1.2)
	FX.dirt(get_parent(), global_position - global_basis.z * 0.9)
	if _hand == null or _hand.has_node("Rock"):
		return
	var r := BossRock.make_rock()
	r.name = "Rock"
	_hand.add_child(r)
	r.scale = Vector3.ONE / _hand.global_basis.get_scale().x      # as big as when it flies
	r.position = Vector3(0, 0.16, 0)


func _let_go() -> void:
	var from := global_position + Vector3.UP * 2.3 - global_basis.z * 0.8
	if _hand and _hand.has_node("Rock"):
		var r := _hand.get_node("Rock") as Node3D
		from = r.global_position
		_hand.remove_child(r)
		r.queue_free()
	if puppet or not _has_target():
		return
	# at where you're going to be, if you keep walking the way you are now. Change direction!
	var to := target.global_position
	var v: Vector3 = target.velocity if target is Player else Vector3.ZERO
	v.y = 0.0
	to += v.limit_length(7.0) * BossRock.flight(from.distance_to(to)) * 0.75
	var down := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(to + Vector3.UP * 1.0, to + Vector3.DOWN * 6.0, 1))
	if not down.is_empty():
		to = down.position
	if game.online:
		game.boss_rock.rpc(from, to)
	else:
		game.boss_rock(from, to)


# ---------------------------------------------------------------- damage
func take_hit(dmg: float, headshot: bool, pos: Vector3, dir: Vector3, from: Node, melee := false) -> bool:
	if not alive:
		return false
	var on_mask := headshot and masked
	if on_mask:
		FX.sparks(get_parent(), pos, -dir)
		Sfx.play_at("boss_clang%d" % randi_range(1, 3), pos, -2.0, randf_range(0.93, 1.07))
	else:
		FX.blood(get_parent(), pos, dir, headshot or melee)
		Sfx.play_at("zombie_hit%d" % randi_range(1, 3), pos, -6.0, randf_range(0.75, 0.9))
	if puppet:
		if game:
			game.client_hit(zid, dmg, headshot, melee, pos, dir)
		return false
	if from is Player:
		last_hitter = (from as Player).net_id
	last_head = headshot
	last_melee = melee
	if dmg >= 1e8:
		if last_hitter == 0:                 # the Nuke. The debug menu's "Kill all" really kills him.
			dmg = max_hp * NUKE_SHARE
	else:
		if game and game.power_ups.on("skull"):
			dmg *= SKULL_X
		if act == "stun":
			dmg *= STUN_X
		if on_mask:
			mask_hp -= dmg
			dmg *= THROUGH_MASK
	hp -= dmg
	if hp <= 0.0:
		_die(dir)
		return true
	if masked and (mask_hp <= 0.0 or hp < max_hp * MASK_OFF_AT):
		if game and game.online:
			game.boss_mask_off.rpc(zid, dir)
		else:
			mask_off(dir)
	return false


## Everyone: the mask flies off and he loses it.
func mask_off(dir := Vector3.ZERO) -> void:
	if not masked:
		return
	masked = false
	if _mask:
		var at := _mask.global_transform
		_hitboxes.erase(_mask_box)
		_mask.queue_free()
		_mask = null
		_drop_mask(at, dir)
	Sfx.play_at("boss_mask", global_position + Vector3.UP * 2.3, 4.0)
	FX.sparks(get_parent(), global_position + Vector3.UP * 2.3, Vector3.UP)
	if not alive or hp <= 0.0:
		return
	berserk = true
	if _hand and _hand.has_node("Rock"):
		_hand.get_node("Rock").queue_free()
	if game:
		game.hud.show_message("THE MASK IS OFF", "Aim for the head", 2.5)
	if not puppet:
		_cd["charge"] = minf(_cd["charge"], 1.0)
		_start("roar")


func _drop_mask(at: Transform3D, dir: Vector3) -> void:
	var body := RigidBody3D.new()
	body.mass = 6.0
	body.collision_layer = 0
	body.collision_mask = 1
	var cs := CollisionShape3D.new()
	var box := BoxShape3D.new()
	var size := at.basis.get_scale().x
	box.size = Vector3(0.24, 0.32, 0.22) * size
	cs.shape = box
	body.add_child(cs)
	var look := make_mask()
	look.scale = Vector3.ONE * size
	body.add_child(look)
	get_parent().add_child(body)
	body.global_transform = at.orthonormalized()
	body.linear_velocity = Vector3(dir.x, 0, dir.z) * 2.0 - global_basis.z * 1.6 + Vector3.UP * 3.2
	body.angular_velocity = Vector3(randf_range(-6, 6), randf_range(-4, 4), randf_range(-6, 6))
	body.get_tree().create_timer(40.0, false).timeout.connect(body.queue_free)


func _die(dir: Vector3) -> void:
	act = ""
	if _hand and _hand.has_node("Rock"):
		_hand.get_node("Rock").queue_free()
	if _stoop:
		_stoop.want = 0.0
	hp = 0.0
	mask_off(dir)
	_say_big("boss_roar2", 6.0, 0.72)
	super(dir)


# ---------------------------------------------------------------- voice, shaking ground
func _voice() -> void:
	_say_big("zombie_growl%d" % randi_range(1, 5), 5.0, randf_range(0.55, 0.65))


func _say_big(sound: String, volume_db: float, pitch: float) -> void:
	Sfx.play_at(sound, global_position + Vector3.UP * 2.3, volume_db, pitch)


## Your view shakes, less the further away he is.
func _shake(power: float, reach: float) -> void:
	if game == null or not game.player.alive:
		return
	var d := global_position.distance_to(game.player.global_position)
	var k := power * clampf(1.0 - d / reach, 0.0, 1.0)
	if k > 0.02:
		game.player.shove_view.hit(k)
		game.player.shove_roll.hit(k * (1.0 if randf() < 0.5 else -1.0))


# ---------------------------------------------------------------- online copies
func net_anim() -> int:
	if _vault > 0.0:
		return 5
	if Vector2(velocity.x, velocity.z).length() < 0.2:
		return 0
	return 2 if runs or act == "charge" else 1


func net_target(pos: Vector3, yaw: float, anim: int) -> void:
	_net_pos = pos
	_net_yaw = yaw
	_net_anim = anim


func _follow_host(delta: float) -> void:
	if _net_pos == Vector3.ZERO:
		return
	global_position = global_position.lerp(_net_pos, clampf(delta * 12.0, 0, 1))
	rotation.y = lerp_angle(rotation.y, _net_yaw, clampf(delta * 12.0, 0, 1))
	if act == "charge":
		_move_anim(true, CHARGE * 0.8, delta)
	elif act == "":
		match _net_anim:
			1, 2:
				speed = RUN if _net_anim == 2 else WALK
				_move_anim(_net_anim == 2, speed * Tuning.of("zombie_speed"), delta)
			5:
				_play("Crawl", 0.15, 1.3)
			_:
				_play("Idle", 0.3)
	_groan -= delta
	if _groan <= 0.0:
		_groan = randf_range(3.0, 6.0)
		if act == "":
			_voice()
