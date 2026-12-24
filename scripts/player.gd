class_name Player
extends CharacterBody3D
## First-person player: movement, mouse look, guns, knife, health.
##
## The gun you see is drawn by a second camera (ViewCamera) that only sees
## render layer 2. That keeps the gun from poking through walls and lets it use
## its own field of view, the way Call of Duty does it.

signal died
signal damaged(amount: float, from_pos: Vector3)
signal hit_confirmed(headshot: bool, killed: bool)
signal weapons_changed
signal points_changed(total: int, delta: int)
signal fired(gun: String)
signal armor_hit(broke: bool)
signal perks_changed

# ---------------------------------------------------------------- movement
const WALK_SPEED := 4.6
const SPRINT_SPEED := 7.0
const CROUCH_SPEED := 2.5
const ADS_SPEED_MUL := 0.62
const GROUND_ACCEL := 11.0
const AIR_ACCEL := 2.5
const JUMP_VELOCITY := 4.7
const GRAVITY := 14.0
const STAND_HEIGHT := 1.8
const CROUCH_HEIGHT := 1.15
const EYE_STAND := 1.62
const EYE_CROUCH := 1.02

# ---------------------------------------------------------------- health
const MAX_HEALTH := 100.0
const REGEN_DELAY := 2.6
const REGEN_RATE := 45.0

# ---------------------------------------------------------------- body armor
# The vest comes empty. Each plate you put in it soaks up PLATE_ARMOR damage before your
# health is touched. Armor doesn't grow back: you need more plates.
const VEST_PLATES := 3          # how many plates fit in the vest
const PLATE_ARMOR := 50.0
const MAX_ARMOR := VEST_PLATES * PLATE_ARMOR
const MAX_PLATES := 5           # how many spare plates you can carry
const PLATE_TIME := 1.3         # seconds to put one in
const PLATE_LOCKS := 0.8        # how far through that it clicks into place

# ---------------------------------------------------------------- perks (scripts/perks.gd)
const INJECT_TIME := 2.3        # seconds from the hatch of the machine to your hands back on the gun
const INJECT_CAP := 0.36        # how far through that the cap is flicked off...
const INJECT_JAB := 0.58        # ...and the needle is in your leg

# where the gun sits (camera space) at the hip and while aiming
const HIP_POS := Vector3(0.125, -0.13, -0.22)   # long guns: see hip_position()
# pistols: one hand, well out to the right, leaning in a little
const HIP_POS_PISTOL := Vector3(0.17, -0.10, -0.46)
const HIP_ROT_PISTOL := Vector3(0.05, 0.05, 0.10)
# running: long guns swing down and across, a pistol is held up beside you
const SPRINT_POS := Vector3(-0.04, -0.04, 0.02)
const SPRINT_ROT := Vector3(-0.25, 0.55, 0.25)
const SPRINT_POS_PISTOL := Vector3(0.03, -0.03, 0.04)
const SPRINT_ROT_PISTOL := Vector3(0.70, 0.02, 0.08)
const PISTOL_ARMS_OUT := 0.13                 # pistols are aimed with the arms stretched further out
const GRIP_POINT := Vector3(0, -0.07, 0.03)   # where the right palm is, inside the gun's node
const VIEW_FOV := 58.0
# how hard recoil is to control, for every gun (each gun's own strength is in weapon_data.gd).
# These are shares of the gun's recoil, added to your aim with every shot.
const RECOIL_RECOVERS := 0.85   # upward kick that settles back down by itself
const RECOIL_STAYS := 0.6       # upward kick you have to pull back down with the mouse
const RECOIL_DRIFT := 0.3       # most it can wander left or right, which stays too
const FLASH_SIZE := 0.12        # muzzle flash from the hip, in meters
const FLASH_ADS_MOST := 0.45    # and how much of that is left while aiming, at most
# how hard a shot shoves you. These are for a pump shotgun; every other gun gets its share
# by its recoil in weapon_data.gd (an Uzi about a fifth, the Barrett a third more).
const SHOVE_FULL := 0.045       # the "recoil" that counts as one full shove
const SHOVE_GUN := 0.085        # gun slides back into the shoulder, in meters
const SHOVE_GUN_ADS := 0.5      # share of that while aiming, so the sight doesn't hit your eye
const SHOVE_GLASS := 0.25       # most of the way from sight glass to eye that one aimed shot may use up
const SHOVE_GLASS_MOST := 0.4   # and the most that any number of shots together may use up
const SHOVE_TIP := 0.15         # barrel jumps up (from the hip only), in radians
const SHOVE_TIP_PISTOL := 3.0    # and this many times more in one hand
const SHOVE_HEAD := 0.04        # your head is pushed back, in meters
const SHOVE_VIEW := 0.028       # the view snaps up and comes straight back, in radians
const SHOVE_ROLL := 0.022       # and rocks to one side, in radians
const SHOVE_BODY := 0.7         # you're knocked back a step, in meters a second
const KICK_SPEED := 0.7         # how fast the gun, the view and the bolt kick and settle; lower is slower
const PUMP_SPEED := 1.3         # pumping takes 1 / this many seconds; it has to fit between two shots
const PUMPED := 0.8             # pump_t from here on: the pump is home again after a shot
# how the gun dips and tips over halfway through a reload
const RELOAD_POS := Vector3(-0.06, 0.055, -0.06)
const RELOAD_ROT := Vector3(0.38, 0.12, -0.50)
# and for a gun loaded one shell at a time: belly up for the tube, or its open side towards you
const SHELL_POS := Vector3(-0.13, 0.10, -0.20)
const SHELL_ROT := Vector3(0.55, 0.22, -1.05)
const PORT_POS := Vector3(-0.10, 0.03, -0.06)
const PORT_ROT := Vector3(0.20, 0.30, 1.05)
# long guns move away from you while reloading and sprinting, so the hands stay in view
const LONG_GUN_OUT := Vector3(-0.01, 0.015, -0.12)

@onready var collision: CollisionShape3D = $Collision
@onready var head: Node3D = $Head
@onready var camera: Camera3D = $Head/Camera
@onready var view_container: SubViewportContainer = $ViewModelLayer/Container
@onready var view_camera: Camera3D = $ViewModelLayer/Container/Viewport/ViewCamera
@onready var gun_holder: Node3D = $ViewModelLayer/Container/Viewport/ViewCamera/GunHolder
@onready var muzzle_light: OmniLight3D = $ViewModelLayer/Container/Viewport/ViewCamera/MuzzleLight

var game: Node = null          # the game mode (zombies.gd) — handles points, interactables
var net_id := 1                # which player this is online (1 = host / single player)
var alive := true
var downed := false            # online: down but can still be revived
var health := MAX_HEALTH
var since_hurt := 99.0
var has_vest := false
var armor := 0.0
var plates := 0
var plate_t := -1.0             # 0..1 while putting a plate in, otherwise -1
var perks: Array[String] = []   # what you've injected, in that order. Going down loses them all.
var inject_t := -1.0            # 0..1 while jabbing an injector into your leg, otherwise -1
var injecting := ""             # which perk is in it
var winds_bought := 0           # Second Wind can only be bought a few times when you're alone
var safe_t := 0.0               # seconds nothing can hurt you, right after getting yourself up
var points := 500
var kills := 0
var headshots := 0
var input_enabled := true

# debug menu switches
var god := false
var infinite_ammo := false
var noclip := false
var infinite_points := false
var third_person: ThirdPerson = null
# raids (scripts/raid): health doesn't come back by itself, and you can put your hands up
var regens := true
var stowed := false             # the gun is lowered and can't be used
var hands_up := false
var pace := 1.0                 # share of your normal speed
var _stow := 0.0
var _real_points := 0           # what you had before infinite points

var pitch := 0.0
var crouch := 0.0               # 0 standing .. 1 crouched
var sprinting := false
var was_on_floor := true
var air_time := 0.0
var step_dist := 0.0
var bob_time := 0.0
var land_dip := 0.0

# guns: [{id, level, loan, mag, reserve, node, model, sight_y, ads_z, lens, muzzle(Node3D)}]
var guns: Array[Dictionary] = []
var current := 0
var fire_cd := 0.0
var trigger_down := false
var trigger_was_down := false
var reloading := false
var reload_t := 0.0
var reload_empty := false       # this reload started with an empty gun
var reload_stop := false        # fire was pressed: stop loading shells and shoot
var shell_lean := Vector2.ZERO  # how the gun is tipped while loading shells, see ShellReload.lean()
var reload_cues := []          # [when (0..1), sound] still to play in this reload
var raise_t := 1.0              # 0..1 gun coming up after a swap
var ads := 0.0
var spread_bloom := 0.0
var recoil_offset := Vector2.ZERO
var gun_kick := 0.0
var shove_gun := RecoilSpring.new(3.6 * KICK_SPEED, 0.6)
var shove_tip := RecoilSpring.new(3.0 * KICK_SPEED, 0.5)
var shove_view := RecoilSpring.new(4.0 * KICK_SPEED, 0.6)
var shove_roll := RecoilSpring.new(4.0 * KICK_SPEED, 0.4)
var gun_roll := 0.0
var sway := Vector2.ZERO
var knife_cd := 0.0
var knife_t := 1.0              # 0..1 through an attack, 1 = done
var knife_stab := false         # it hit something: a stab instead of a slash
var knife_node: Node3D = null
var plate_node: Node3D = null
var injector_node: Node3D = null
var pump_t := 1.0
var flash_t := 0.0
var interact_target: Node = null
var _step_from := Vector3.ZERO    # where the last two movement steps left you
var _step_to := Vector3.ZERO


func _ready() -> void:
	camera.fov = Settings.fov
	view_camera.fov = VIEW_FOV
	view_container.material = GunSights.scope_view_material()
	GunLighting.setup(view_camera)
	Settings.changed.connect(func(): camera.fov = lerpf(Settings.fov, _cur_ads_fov(), ads))
	_build_knife()
	_build_plate()
	_build_injector()
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


# ================================================================= input
func _unhandled_input(event: InputEvent) -> void:
	if not alive or not input_enabled:
		return
	if stowed and not event is InputEventMouseMotion and not event.is_action("interact"):
		return
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var sens: float = Settings.mouse_sensitivity * lerpf(1.0, Settings.ads_sensitivity * (_cur_ads_fov() / Settings.fov), ads)
		rotate_y(deg_to_rad(-event.relative.x * sens))
		var dy: float = event.relative.y * sens * (-1.0 if Settings.invert_y else 1.0)
		pitch = clampf(pitch - deg_to_rad(dy), deg_to_rad(-88), deg_to_rad(88))
	elif event.is_action_pressed("weapon_1"):
		switch_to(0)
	elif event.is_action_pressed("weapon_2"):
		switch_to(1)
	elif event.is_action_pressed("weapon_3"):
		switch_to(2)
	elif event.is_action_pressed("next_weapon"):
		switch_to((current + 1) % maxi(guns.size(), 1))
	elif event.is_action_pressed("prev_weapon"):
		switch_to((current - 1 + guns.size()) % maxi(guns.size(), 1))
	elif event.is_action_pressed("reload"):
		start_reload()
	elif event.is_action_pressed("plate"):
		start_plate()
	elif event.is_action_pressed("melee"):
		knife()
	elif event.is_action_pressed("interact"):
		if interact_target and is_instance_valid(interact_target):
			interact_target.interact(self)


# ================================================================= update
func _physics_process(delta: float) -> void:
	_step_from = global_position
	_move(delta)
	_step_to = global_position


func _process(delta: float) -> void:
	_update_health(delta)
	_update_plate(delta)
	_update_inject(delta)
	_update_weapon(delta)
	_update_camera(delta)
	_update_viewmodel(delta)
	_update_scope()
	_find_interactable()


func _move(delta: float) -> void:
	if noclip:
		_fly(delta)
		return
	collision.disabled = false
	var want := Vector2.ZERO
	var crouch_held := false
	var jump := false
	if alive and input_enabled:
		want = Input.get_vector("move_left", "move_right", "move_forward", "move_back")
		crouch_held = Input.is_action_pressed("crouch")
		jump = Input.is_action_just_pressed("jump")
		sprinting = Input.is_action_pressed("sprint") and want.y < -0.3 and crouch < 0.5 and ads < 0.3 and not trigger_down and plate_t < 0.0 and inject_t < 0.0 and is_on_floor() and pace >= 1.0
	else:
		sprinting = false

	# crouch: shrink the capsule, but only stand back up if there's room
	var target_crouch := 1.0 if crouch_held else 0.0
	if target_crouch < crouch and _ceiling_blocked():
		target_crouch = crouch
	crouch = move_toward(crouch, target_crouch, delta * 7.0)
	var h := lerpf(STAND_HEIGHT, CROUCH_HEIGHT, crouch)
	(collision.shape as CapsuleShape3D).height = h
	collision.position.y = h * 0.5

	var speed := WALK_SPEED
	if sprinting:
		speed = SPRINT_SPEED
	speed = lerpf(speed, CROUCH_SPEED, crouch)
	speed *= lerpf(1.0, ADS_SPEED_MUL, ads) * Tuning.of("player_speed") * pace * (Perks.SPEED if has_perk("legs") else 1.0)
	if not guns.is_empty():
		speed *= WeaponData.get_stats(guns[current].id)["speed"]
	if not alive:
		speed = 0.0

	var dir := (global_basis * Vector3(want.x, 0, want.y)).normalized()
	var target_vel := dir * speed * want.length()
	var accel := GROUND_ACCEL if is_on_floor() else AIR_ACCEL
	velocity.x = lerpf(velocity.x, target_vel.x, clampf(accel * delta, 0, 1))
	velocity.z = lerpf(velocity.z, target_vel.z, clampf(accel * delta, 0, 1))

	if is_on_floor():
		if air_time > 0.35:
			land_dip = clampf(air_time * 0.12, 0.03, 0.12)
			Sfx.play("land", -6.0)
		air_time = 0.0
		if jump and crouch < 0.5:
			velocity.y = JUMP_VELOCITY * sqrt(Tuning.of("jump"))      # height grows with speed squared
	else:
		air_time += delta
		velocity.y -= GRAVITY * delta
	move_and_slide()

	# footsteps
	var flat := Vector2(velocity.x, velocity.z).length()
	if is_on_floor() and flat > 1.0:
		step_dist += flat * delta
		var stride := 2.6 if sprinting else 2.1
		if step_dist > stride:
			step_dist = 0.0
			Sfx.play("step%d" % randi_range(1, 4), -14.0 + (4.0 if sprinting else 0.0) - crouch * 6.0, randf_range(0.9, 1.1))


## Debug fly mode: go where you look, through walls. Space up, C down, Shift faster.
func _fly(delta: float) -> void:
	collision.disabled = true
	var want := Input.get_vector("move_left", "move_right", "move_forward", "move_back") if input_enabled else Vector2.ZERO
	var dir := camera.global_basis * Vector3(want.x, 0, want.y)
	if input_enabled and Input.is_action_pressed("jump"):
		dir += Vector3.UP
	if input_enabled and Input.is_action_pressed("crouch"):
		dir += Vector3.DOWN
	var spd := 24.0 if Input.is_action_pressed("sprint") else 10.0
	velocity = velocity.lerp(dir.limit_length(1.0) * spd, clampf(delta * 10.0, 0, 1))
	global_position += velocity * delta


func _ceiling_blocked() -> bool:
	var q := PhysicsRayQueryParameters3D.create(global_position + Vector3.UP * 0.5, global_position + Vector3.UP * (STAND_HEIGHT + 0.1), 1)
	return not get_world_3d().direct_space_state.intersect_ray(q).is_empty()


## You move in 60 steps a second. On a faster screen the same step is shown for
## several frames, which looks like a double image while you walk. With motion
## blur off, the camera glides between the steps instead.
func _between_steps() -> Vector3:
	if Settings.motion_blur or not global_position.is_equal_approx(_step_to) or _step_from.distance_to(_step_to) > 1.0:
		return Vector3.ZERO      # blur is on, or you were just moved somewhere else
	return _step_from.lerp(_step_to, Engine.get_physics_interpolation_fraction()) - _step_to


func _update_camera(delta: float) -> void:
	recoil_offset = recoil_offset.lerp(Vector2.ZERO, clampf(delta * (5.0 if fire_cd <= 0.0 else 1.5), 0, 1))
	land_dip = move_toward(land_dip, 0.0, delta * 0.4)
	var flat := Vector2(velocity.x, velocity.z).length()
	if is_on_floor() and flat > 0.5:
		bob_time += delta * flat * (1.45 if sprinting else 1.75)
	var bob_amt := 0.018 * clampf(flat / WALK_SPEED, 0, 1.4) * (1.0 - ads * 0.85)
	var eye := lerpf(EYE_STAND, EYE_CROUCH, crouch) - land_dip + sin(bob_time * 2.0) * bob_amt
	if not alive:
		eye = 0.35
	head.position.y = lerpf(head.position.y, eye, clampf(delta * 14.0, 0, 1))
	for spring: RecoilSpring in [shove_gun, shove_tip, shove_view, shove_roll]:
		spring.update(delta)
	head.rotation.x = pitch + recoil_offset.y + shove_view.value * SHOVE_VIEW
	head.rotation.y = recoil_offset.x
	head.rotation.z = lerpf(head.rotation.z, (0.5 if not alive else 0.0), delta * 3.0)
	camera.position = head.global_basis.inverse() * _between_steps()
	camera.position.z += shove_view.value * SHOVE_HEAD
	camera.rotation.z = shove_roll.value * SHOVE_ROLL
	camera.fov = lerpf(Settings.fov, _cur_ads_fov(), ads)
	view_camera.fov = VIEW_FOV
	view_camera.global_transform = camera.global_transform


# ================================================================= health
func _update_health(delta: float) -> void:
	since_hurt += delta
	safe_t = maxf(0.0, safe_t - delta)
	if regens and alive and since_hurt > REGEN_DELAY and health < max_health():
		health = minf(max_health(), health + REGEN_RATE * (max_health() / MAX_HEALTH) * delta)


func take_damage(amount: float, from_pos: Vector3) -> void:
	if not alive or god or noclip or safe_t > 0.0:
		return
	# armor goes first, health takes whatever gets through
	var soaked := minf(armor, amount)
	if soaked > 0.0:
		armor -= soaked
		amount -= soaked
		armor_hit.emit(armor <= 0.0)
		Sfx.play("armor_break" if armor <= 0.0 else "armor_hit", -4.0, randf_range(0.94, 1.06))
	health -= amount
	since_hurt = 0.0
	damaged.emit(amount, from_pos)
	if amount > 0.0:
		Sfx.play("player_hurt", -3.0, randf_range(0.9, 1.1))
	recoil_offset += Vector2(randf_range(-0.04, 0.04), 0.05)
	if health <= 0.0:
		health = 0.0
		alive = false
		reloading = false
		plate_t = -1.0
		inject_t = -1.0
		died.emit()


## Back on your feet (revived by a teammate, or a new round after bleeding out).
func revive(hp: float) -> void:
	alive = true
	downed = false
	health = hp
	since_hurt = 0.0
	velocity = Vector3.ZERO


# ================================================================= perks
func has_perk(id: String) -> bool:
	return id in perks


func max_health() -> float:
	return Perks.HEALTH if has_perk("skin") else MAX_HEALTH


func gun_slots() -> int:
	return Perks.GUNS if has_perk("pockets") else 2


func give_perk(id: String) -> void:
	if has_perk(id):
		return
	perks.append(id)
	if id == "skin":
		health = max_health()     # all of it, right away
	perks_changed.emit()


## You went down: they're all gone, and so is the third gun.
func lose_perks() -> void:
	if perks.is_empty():
		return
	perks.clear()
	health = minf(health, max_health())
	while guns.size() > gun_slots():
		guns.pop_back().node.queue_free()
		if current >= guns.size():
			_show_gun(guns.size() - 1)
	perks_changed.emit()


func can_inject() -> bool:
	return alive and inject_t < 0.0 and plate_t < 0.0 and knife_t >= 1.0


## Takes the injector out of the hatch and uses it. It can't be stopped halfway, but going down wastes it.
func start_inject(id: String) -> void:
	injecting = id
	inject_t = 0.0
	reloading = false
	sprinting = false
	PerkMachine.tint_cap(injector_node.find_child("Cap", true, false), Perks.LIST[id]["color"])


func _update_inject(delta: float) -> void:
	if inject_t < 0.0:
		return
	var before := inject_t
	inject_t += delta / INJECT_TIME
	if before < INJECT_CAP and inject_t >= INJECT_CAP:
		Sfx.play("perk_cap", -5.0)
	if before < INJECT_JAB and inject_t >= INJECT_JAB:
		Sfx.play("perk_jab", -2.0)
		shove_view.hit(0.7)
		shove_roll.hit(0.5)
		give_perk(injecting)
	if inject_t >= 1.0:
		inject_t = -1.0


# ================================================================= body armor
func give_vest() -> void:
	has_vest = true
	armor = 0.0


func can_use_plate() -> bool:
	return alive and has_vest and plates > 0 and armor < MAX_ARMOR


## Put a plate in the vest (G). Keep holding it to carry on with the next one.
func start_plate() -> void:
	if stowed or plate_t >= 0.0 or inject_t >= 0.0 or knife_t < 1.0 or not alive:
		return
	if not can_use_plate():
		if game and game.hud:
			if plates > 0 and not has_vest:
				game.hud.show_message("", "You need body armor to put plates in", 2.0)
			elif has_vest and armor < MAX_ARMOR:
				game.hud.show_message("", "No armor plates" + ("" if game is PvpGame else ". Buy some off the wall"), 2.0)
		return
	plate_t = 0.0
	reloading = false
	sprinting = false
	Sfx.play("plate_out", -6.0)


func _update_plate(delta: float) -> void:
	if plate_t < 0.0:
		return
	var before := plate_t
	plate_t += delta / PLATE_TIME
	if before < PLATE_LOCKS and plate_t >= PLATE_LOCKS:
		plates -= 1
		armor = minf(MAX_ARMOR, armor + PLATE_ARMOR)
		Sfx.play("plate_in", -2.0)
	if plate_t >= 1.0:
		plate_t = -1.0
		if input_enabled and Input.is_action_pressed("plate") and can_use_plate():
			start_plate()


# ================================================================= guns
func give_weapon(id: String) -> void:
	var i := _find_gun(id)
	if i < 0:
		_take_gun(_make_gun(id))
		return
	refill_ammo(id)
	switch_to(i)


## Swaps everything you carry for these guns, full of ammo. The first one is in your hands.
func set_loadout(ids: Array) -> void:
	for g in guns:
		g.node.queue_free()
	guns.clear()
	for id in ids:
		guns.append(_make_gun(id))
	_show_gun(0)


## Where this gun is in `guns`, or -1. The pistol the Temper Press lends you isn't yours.
func _find_gun(id: String) -> int:
	for i in guns.size():
		if guns[i].id == id and not guns[i].loan:
			return i
	return -1


## Puts a new gun in your hands: in place of number `at`, or of a borrowed pistol, or in a
## free spot, or otherwise in place of the gun you're holding.
func _take_gun(g: Dictionary, at := -1) -> void:
	for i in guns.size():
		if at < 0 and guns[i].loan:
			at = i
	if at < 0 and guns.size() < gun_slots():
		guns.append(g)
		_show_gun(guns.size() - 1)
		return
	if at < 0:
		at = current
	guns[at].node.queue_free()
	guns[at] = g
	_show_gun(at)


## The Temper Press has this gun now. If it was your only one, you get a pistol to hold on to.
func lend_gun(id: String) -> void:
	var i := _find_gun(id)
	if i < 0:
		return
	if guns.size() == 1:
		var pistol := _make_gun("jericho")
		pistol.loan = true
		_take_gun(pistol, i)
		return
	guns[i].node.queue_free()
	guns.remove_at(i)
	_show_gun(0)


## And here it is back, a level higher and full of ammo.
func give_upgraded(id: String, level: int) -> void:
	_take_gun(_make_gun(id, level), _find_gun(id))


func has_weapon(id: String) -> bool:
	return _find_gun(id) >= 0


func refill_ammo(id: String) -> void:
	for g in guns:
		if g.id == id:
			var s := WeaponData.of(g)
			g.mag = s["mag"]
			g.reserve = s["reserve"]
	weapons_changed.emit()


func current_gun() -> Dictionary:
	return guns[current] if not guns.is_empty() else {}


func switch_to(i: int) -> void:
	if i < 0 or i >= guns.size() or i == current or knife_t < 1.0 or plate_t >= 0.0 or inject_t >= 0.0:
		return
	_show_gun(i)


func _show_gun(i: int) -> void:
	current = i
	for j in guns.size():
		guns[j].node.visible = j == i
	reloading = false
	plate_t = -1.0
	raise_t = 0.0
	fire_cd = maxf(fire_cd, 0.25)
	weapons_changed.emit()


## Where a gun sits when you're not aiming. Long guns are held in close, so only a short
## piece of your left arm shows. Guns with a short handguard sit a little further out,
## and guns with a tall scope a little lower, so neither blocks the view.
static func hip_position(model: Node3D, pistol: bool) -> Vector3:
	if pistol:
		return HIP_POS_PISTOL
	var palm := GunSights.marker(model, "Grip_R")
	var reach := palm.z - GunSights.marker(model, "Grip_L").z
	var eye := GunSights.marker(model, "Eye").y - palm.y
	return HIP_POS - Vector3(0, maxf(eye - 0.15, 0.0), maxf(0.33 - reach, 0.0) * 0.45)


func _make_gun(id: String, level := 0) -> Dictionary:
	var s := WeaponData.upgraded(id, level)
	var root := Node3D.new()
	root.name = id
	gun_holder.add_child(root)
	var model: Node3D = load(WeaponData.model_path(id)).instantiate()
	root.add_child(model)
	_set_view_layer(model)
	GunTemper.paint(model, id, level)
	# every gun file carries markers: Grip_R (right palm), Grip_L (support hand),
	# Eye (where your eye goes when aiming), Attach_Muzzle and Trigger
	var offset := GRIP_POINT - GunSights.marker(model, "Grip_R")
	model.position = offset
	var eye := GunSights.marker(model, "Eye") + offset
	var pistol: bool = s["cls"] == "Pistol"
	var lens := GunSights.setup(model, s)
	# a sniper scope sits very close to the eye, so those get less room to slide back while aiming
	var slide_ads := SHOVE_GUN * SHOVE_GUN_ADS
	var slide_most := INF
	if lens:
		var glass := GunSights.marker(model, "Lens") + lens.transform.basis * lens.get_aabb().get_center()
		var room := GunSights.marker(model, "Eye").z - glass.z
		slide_most = room * SHOVE_GLASS_MOST
		slide_ads = minf(slide_ads, room * SHOVE_GLASS * SHOVE_FULL / float(s["recoil"]))
	_add_hands(root, model, pistol)
	var muzzle := Node3D.new()
	muzzle.name = "Muzzle"
	muzzle.position = GunSights.marker(model, "Attach_Muzzle") + offset
	root.add_child(muzzle)
	# muzzle flash sprite (only shown for a frame or two after each shot)
	var flash := MeshInstance3D.new()
	var quad := QuadMesh.new()
	quad.size = Vector2.ONE * FLASH_SIZE
	flash.mesh = quad
	flash.material_override = FX.flash_material()
	flash.layers = 2
	flash.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	flash.visible = false
	flash.position.z = -0.01       # just in front of the barrel, so the gun covers the middle of it
	muzzle.add_child(flash)
	# while aiming, the flash has to fit under the line you look along
	var under_sight := maxf(eye.y - muzzle.position.y, 0.0) * 0.8
	var flash_ads := clampf(under_sight * 2.0 / FLASH_SIZE, 0.05, FLASH_ADS_MOST)
	root.visible = false
	return {"id": id, "level": level, "loan": false, "mag": s["mag"], "reserve": s["reserve"], "node": root, "muzzle": muzzle, "flash": flash, "flash_ads": flash_ads,
		"sight_y": eye.y, "ads_z": -eye.z, "pistol": pistol, "hip": hip_position(model, pistol), "lens": lens, "model": model,
		"held_pos": Vector3.ZERO, "held_rot": Vector3.ZERO, "slide_ads": slide_ads, "slide_most": slide_most}


var arms: ArmRig

## Which clothes you wear, see SoldierLooks.
var look := "":
	set(v):
		look = v
		if arms:
			arms.look = v


## Your arms are one rig that holds whichever gun is out (scripts/arm_rig.gd); each gun only
## has to remember its moving parts.
func _add_hands(root: Node3D, model: Node3D, _pistol: bool) -> void:
	if arms == null:
		arms = ArmRig.new()
		arms.look = look
		arms.name = "Arms"
		gun_holder.add_child(arms)
	ArmRig.bind_gun(root, model)


## Snipers: looking through the scope on the gun. The gun layer gets a round window
## exactly where the scope's eyepiece is on screen, so you see the zoomed world through it.
func _update_scope() -> void:
	var mat := view_container.material as ShaderMaterial
	var amount := 0.0
	if not guns.is_empty() and WeaponData.get_stats(guns[current].id).get("scope", false) and guns[current].lens:
		amount = smoothstep(0.86, 1.0, ads) if knife_t >= 1.0 else 0.0
	mat.set_shader_parameter("amount", amount)
	if amount <= 0.0:
		return
	var lens: MeshInstance3D = guns[current].lens
	var at := lens.global_transform * lens.get_aabb().get_center()
	var radius := lens.get_aabb().size.x * 0.5
	var size := Vector2(view_camera.get_viewport().size)
	var dist := maxf(0.02, -(view_camera.global_transform.affine_inverse() * at).z)
	mat.set_shader_parameter("center", view_camera.unproject_position(at) / size)
	mat.set_shader_parameter("radius", radius / dist / tan(deg_to_rad(view_camera.fov) * 0.5) * 0.5)
	mat.set_shader_parameter("aspect", size.x / size.y)
	mat.set_shader_parameter("pso", guns[current].id == "svd")


func _set_view_layer(n: Node) -> void:
	if n is VisualInstance3D:
		(n as VisualInstance3D).layers = 2
	if n is GeometryInstance3D:
		(n as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON     # only for the gun's own light, see GunLighting
	for c in n.get_children():
		_set_view_layer(c)


func _build_knife() -> void:
	knife_node = make_knife()
	gun_holder.add_child(knife_node)
	_set_view_layer(knife_node)
	knife_node.visible = false


static func make_knife() -> Node3D:
	var root := Node3D.new()
	var k: Node3D = load("res://assets/melee/Knife.gltf").instantiate()
	k.scale = Vector3.ONE * 0.38
	k.rotation_degrees = Vector3(0, 180, 0)     # blade points away from the camera
	k.position = Vector3(0, 0, 0.04)
	root.add_child(k)
	return root


## The armor plate your left hand holds while you put it in the vest.
func _build_plate() -> void:
	plate_node = make_plate()
	gun_holder.add_child(plate_node)
	_set_view_layer(plate_node)
	plate_node.visible = false


func _build_injector() -> void:
	injector_node = make_injector()
	gun_holder.add_child(injector_node)
	_set_view_layer(injector_node)
	injector_node.visible = false


## The combat injector: its middle is where the fist closes, the needle end points down.
static func make_injector() -> Node3D:
	var root := Node3D.new()
	var m: Node3D = load("res://assets/perks/injector.gltf").instantiate()
	m.position = Vector3(0, -0.088, 0)
	root.add_child(m)
	return root


## Shows the injector as it is at that moment: capped, needle out, or gone.
static func dress_injector(n: Node3D, t: float) -> void:
	n.visible = t >= 0.03 and t < 0.86
	(n.find_child("Cap", true, false) as Node3D).visible = t < INJECT_CAP
	(n.find_child("Needle", true, false) as Node3D).visible = t >= INJECT_JAB - 0.05


static func make_plate() -> Node3D:
	var root := Node3D.new()
	var m: Node3D = load("res://assets/armor/plate.gltf").instantiate()
	m.transform = ArmRig.PLATE_IN_HAND
	root.add_child(m)
	return root


func _cur_ads_fov() -> float:
	if guns.is_empty():
		return Settings.fov
	return minf(Settings.fov, WeaponData.get_stats(guns[current].id)["ads_fov"] * Settings.fov / 80.0)


func _update_weapon(delta: float) -> void:
	fire_cd -= delta
	knife_cd -= delta
	flash_t -= delta
	raise_t = minf(1.0, raise_t + delta * 3.2)
	knife_t = minf(1.0, knife_t + delta / KnifeMoves.length(knife_stab))
	pump_t = minf(1.0, pump_t + delta * PUMP_SPEED * (Perks.FIRE if has_perk("trigger") else 1.0))
	spread_bloom = move_toward(spread_bloom, 0.0, delta * 0.12)
	muzzle_light.light_energy = 2.5 if flash_t > 0.0 else 0.0
	if guns.is_empty():
		return
	var g := guns[current]
	var s := WeaponData.of(g)
	g.flash.visible = flash_t > 0.0
	if flash_t > 0.0:
		g.flash.rotation.z = randf() * TAU
		g.flash.scale = Vector3.ONE * lerpf(1.0, g.flash_ads, ads)

	var aim_held := alive and input_enabled and Input.is_action_pressed("aim") and not stowed and not sprinting and knife_t >= 1.0 and plate_t < 0.0 and inject_t < 0.0
	ads = move_toward(ads, 1.0 if aim_held and not reloading else 0.0, delta * 6.5)
	trigger_was_down = trigger_down
	trigger_down = alive and input_enabled and not stowed and Input.is_action_pressed("fire")
	if trigger_down and not trigger_was_down:
		sprinting = false

	var hands := Perks.RELOAD if has_perk("hands") else 1.0
	if reloading and ShellReload.uses(g.id):
		_load_shells(delta * hands, g, s)
		return
	if reloading:
		var before := reload_t
		reload_t += delta * hands / float(s["reload"])
		if before < ReloadMoves.DROP and reload_t >= ReloadMoves.DROP:
			_drop_mag(g)
		while not reload_cues.is_empty() and reload_t > reload_cues[0][0]:
			Sfx.play(reload_cues.pop_front()[1], -5.0, randf_range(0.97, 1.03))
		if reload_t >= 1.0:
			var need: int = s["mag"] - g.mag
			var take: int = mini(need, g.reserve)
			g.mag += take
			g.reserve -= take
			reloading = false
			weapons_changed.emit()
		return

	var can_shoot := fire_cd <= 0.0 and raise_t > 0.6 and knife_t >= 1.0 and not sprinting and plate_t < 0.0 and inject_t < 0.0
	var wants: bool = trigger_down and (s["auto"] or not trigger_was_down)
	if wants and can_shoot:
		if g.mag <= 0:
			if not trigger_was_down:
				Sfx.play(g.id + "_dry", -6.0)
			if g.reserve > 0:
				start_reload()
			return
		_fire(g, s)


func start_reload() -> void:
	if guns.is_empty() or reloading or knife_t < 1.0 or plate_t >= 0.0 or inject_t >= 0.0:
		return
	var g := guns[current]
	var s := WeaponData.of(g)
	if g.mag >= s["mag"] or g.reserve <= 0:
		return
	reloading = true
	reload_t = 0.0
	reload_empty = g.mag <= 0
	reload_stop = false
	if ShellReload.uses(g.id):
		reload_t = ShellReload.OPEN if reload_empty else ShellReload.REACH
		sprinting = false
		return
	reload_cues = _reload_sounds(g.id, s, reload_empty)
	sprinting = false


## The shotgun's reload. Every shell counts as soon as it's in, so nothing is lost if you swap guns or
## use the knife. Fire stops it: the shell in your hand still goes in, then you shoot.
func _load_shells(delta: float, g: Dictionary, s: Dictionary) -> void:
	if pump_t < PUMPED:
		return                      # finish pumping the last shot first
	if trigger_down and not trigger_was_down:
		reload_stop = true
	var before := reload_t
	var now := ShellReload.advance(before, delta, mini(int(s["mag"]) - g.mag, g.reserve), reload_stop)
	var passes := func(at: float) -> bool: return before < at and (now >= at or now < 0.0)
	if passes.call(ShellReload.OPEN + 0.10):
		Sfx.play(g.id + "_open", -5.0)
	if passes.call(ShellReload.CLOSE + 0.55):
		Sfx.play(g.id + "_close", -5.0)
	if ShellReload.went_in(before, now):
		g.mag += 1
		g.reserve -= 1
		Sfx.play("%s_shell%d" % [g.id, g.mag % 2 + 1], -5.0, randf_range(0.96, 1.04))
		weapons_changed.emit()
	if now >= 0.0:
		reload_t = now
		return
	reloading = false
	if reload_stop and not sprinting and g.mag > 0:
		_fire(g, s)


## The old magazine falls to the floor. The gun is drawn by its own camera with a narrower view, so
## the falling copy starts a little closer to your eyes: that makes it the same size and in the same
## place on screen.
func _drop_mag(g: Dictionary) -> void:
	if third_person or not g.node.has_meta("Mag"):
		return                      # in third person your soldier drops it
	var mag := g.node.get_meta("Mag") as MeshInstance3D
	var at := view_camera.global_transform.affine_inverse() * mag.global_transform
	at.origin *= tan(deg_to_rad(view_camera.fov) * 0.5) / tan(deg_to_rad(camera.fov) * 0.5)
	DroppedMag.spawn(_fx_parent(), mag, camera.global_transform * at, velocity * 0.7 + Vector3.DOWN * 0.9)


## What a reload sounds like, in time with the hands (see ArmRig). The bolt or slide only
## has to be worked when the gun was shot empty.
static func _reload_sounds(id: String, s: Dictionary, empty: bool) -> Array:
	var cues := [[0.20, id + "_out"], [0.63, id + "_in"]]
	if empty:
		cues.append([0.84, id + "_bolt"])
	return cues


func _fire(g: Dictionary, s: Dictionary) -> void:
	var haste := Perks.FIRE if has_perk("trigger") else 1.0
	fire_cd = 60.0 / float(s["rpm"]) / haste
	if not infinite_ammo:
		g.mag -= 1
	flash_t = 0.05
	muzzle_light.global_position = g.muzzle.global_position
	Sfx.shot(g.id)
	fired.emit(g.id)
	if s.get("pump", false):
		pump_t = 0.0
		var pump: String = g.id + "_pump"
		get_tree().create_timer(0.30 / PUMP_SPEED / haste).timeout.connect(func(): Sfx.play(pump, -5.0))

	# spread: wider when moving or jumping, tighter crouched or aiming
	var moving := clampf(Vector2(velocity.x, velocity.z).length() / WALK_SPEED, 0, 1)
	var spread: float = lerpf(float(s["spread"]) * (1.0 + moving * 0.7 + (0.0 if is_on_floor() else 1.2)), float(s["ads_spread"]), ads)
	spread *= lerpf(1.0, 0.8, crouch)
	spread += spread_bloom * (1.0 - ads)     # aimed shots stay on the sight, however long you hold the trigger
	spread_bloom = minf(spread_bloom + float(s["recoil"]) * 0.5, 0.06)

	var origin := camera.global_position
	var forward := -camera.global_basis.z
	var pellets: int = s.get("pellets", 1)
	var hit_any := false
	var head_any := false
	var killed_any := false
	var tracer_from: Vector3 = third_person.body.muzzle() if third_person else g.muzzle.global_position
	var paid := {}  # one +10 per zombie per shot, even for shotguns
	for p in pellets:
		var dir := _spread_dir(forward, spread)
		var res := _trace(origin, dir, int(s.get("pierce", 1)), float(s["dmg"]), float(s["head"]), paid)
		hit_any = hit_any or res.hit
		head_any = head_any or res.head
		killed_any = killed_any or res.killed
		if p == 0 or pellets <= 4 or p % 3 == 0:
			FX.tracer(_fx_parent(), tracer_from, res.end)
	if hit_any:
		hit_confirmed.emit(head_any, killed_any)

	# recoil: part of it recovers by itself, the rest stays (pull down to control it)
	var r: float = float(s["recoil"]) * lerpf(1.0, 0.55, ads) * lerpf(1.0, 0.8, crouch)
	var climb := r * Tuning.of("recoil")
	recoil_offset += Vector2(randf_range(-climb, climb) * 0.35, climb * RECOIL_RECOVERS)
	rotate_y(randf_range(-climb, climb) * RECOIL_DRIFT)
	pitch = clampf(pitch + climb * RECOIL_STAYS, deg_to_rad(-88), deg_to_rad(88))
	gun_kick = minf(gun_kick + 0.6 + r * 10.0, 1.6)
	gun_roll = randf_range(-1, 1)
	_shove(float(s["recoil"]) / SHOVE_FULL, fire_cd if s["auto"] else 1.0)
	weapons_changed.emit()


## The push of a shot: gun into the shoulder, head and view knocked back, and for the big
## guns your whole body too. All of it springs back; the climb you control is separate.
## gap: seconds until the next shot. Slow springs pile up under quick shots, so those push less each.
func _shove(power: float, gap: float) -> void:
	var kick := Tuning.of("kick")
	var body := SHOVE_BODY * power * power * kick      # squared: you only notice it on big guns
	power *= lerpf(KICK_SPEED, 1.0, clampf(gap / 0.4, 0.0, 1.0))
	shove_gun.hit(power * kick)
	shove_tip.hit(power * kick)
	shove_view.hit(power * kick)
	shove_roll.hit(power * kick * randf_range(0.5, 1.0) * (1.0 if randf() < 0.5 else -1.0))
	var back := global_basis.z
	velocity += back * body


func _spread_dir(forward: Vector3, spread: float) -> Vector3:
	if spread <= 0.0:
		return forward
	var right := forward.cross(Vector3.UP).normalized()
	if right.length() < 0.1:
		right = Vector3.RIGHT
	var up := right.cross(forward).normalized()
	var a := randf() * TAU
	var m := sqrt(randf()) * spread
	return (forward + right * cos(a) * m + up * sin(a) * m).normalized()


## Fires one bullet. Goes through up to `pierce` zombies. Returns what it hit.
func _trace(origin: Vector3, dir: Vector3, pierce: int, dmg: float, head_mul: float, paid: Dictionary) -> Dictionary:
	var space := get_world_3d().direct_space_state
	var from := origin
	var to := origin + dir * 250.0
	var exclude: Array[RID] = [get_rid()]
	var out := {"hit": false, "head": false, "killed": false, "end": to}
	for i in 8:
		var q := PhysicsRayQueryParameters3D.create(from, to, 1 | 8, exclude)
		q.collide_with_areas = true
		var hit := space.intersect_ray(q)
		if hit.is_empty():
			return out
		out.end = hit.position
		var col: Object = hit.collider
		if col.has_meta("zombie"):
			var z: Node = col.get_meta("zombie")
			if not is_instance_valid(z) or not z.alive:
				exclude.append(hit.rid)
				from = hit.position + dir * 0.02
				continue
			var head: bool = col.get_meta("part", "body") == "head"
			var killed: bool = z.take_hit(dmg * (head_mul if head else 1.0), head, hit.position, dir, self)
			out.hit = true
			out.head = out.head or head
			out.killed = out.killed or killed
			var first := not paid.has(z.get_instance_id())
			paid[z.get_instance_id()] = true
			if game and (first or killed):
				game.on_zombie_hit(self, z, head, killed, false, first)
			if killed:
				kills += 1
				if head:
					headshots += 1
			for rid in z.hitbox_rids():
				exclude.append(rid)
			pierce -= 1
			if pierce <= 0:
				return out
			from = hit.position + dir * 0.02
			continue
		# hit the world: sparks + bullet hole
		FX.impact(_fx_parent(), hit.position, hit.normal)
		return out
	return out


func knife() -> void:
	if knife_cd > 0.0 or not alive or not input_enabled or inject_t >= 0.0:
		return
	knife_cd = KnifeMoves.AGAIN
	knife_t = 0.0
	reloading = false
	plate_t = -1.0            # drops what you were doing; you keep the plate
	sprinting = false
	Sfx.play("knife_swing", -4.0, randf_range(0.95, 1.1))
	# hit the closest zombie in front of us
	var best: Node = null
	var best_d := 99.0
	for z in get_tree().get_nodes_in_group("zombies") + get_tree().get_nodes_in_group("foes"):      # foes: players in PvP
		if not z.alive:
			continue
		var to: Vector3 = z.global_position + Vector3.UP * 1.0 - camera.global_position
		var d := to.length()
		if d > WeaponData.KNIFE["range"] + 0.4:
			continue
		var facing := to.normalized().dot(-camera.global_basis.z)
		if facing < 0.55:
			continue
		if d < best_d:
			best_d = d
			best = z
	knife_stab = best != null
	shove_roll.hit(-0.5 if knife_stab else -0.9)      # your head leans into it
	if best:
		get_tree().create_timer(KnifeMoves.HIT).timeout.connect(func():
			shove_view.hit(0.45)
			if is_instance_valid(best) and best.alive:
				var killed: bool = best.take_hit(WeaponData.KNIFE["dmg"], false, best.global_position + Vector3.UP * 1.2, -camera.global_basis.z, self, true)
				Sfx.play("knife_hit", -2.0)
				if killed:
					kills += 1
				if game:
					game.on_zombie_hit(self, best, false, killed, true, true)
				hit_confirmed.emit(false, killed))


# ================================================================= viewmodel animation
func _update_viewmodel(delta: float) -> void:
	if guns.is_empty():
		return
	var g := guns[current]
	gun_kick = move_toward(gun_kick, 0.0, delta * 7.0 * KICK_SPEED)
	var mouse := Input.get_last_mouse_velocity() * 0.00002 if Input.mouse_mode == Input.MOUSE_MODE_CAPTURED else Vector2.ZERO
	sway = sway.lerp(mouse.limit_length(0.05), clampf(delta * 8.0, 0, 1))

	var flat := Vector2(velocity.x, velocity.z).length()
	var bob := clampf(flat / WALK_SPEED, 0, 1.5) * (1.0 - ads * 0.9) * (1.0 if is_on_floor() else 0.2)
	var hip: Vector3 = g.hip
	var aim := Vector3(0, -g.sight_y, g.ads_z - (PISTOL_ARMS_OUT if g.pistol else 0.0))
	var pos := hip.lerp(aim, _ease(ads))
	pos += Vector3(sin(bob_time) * 0.012, -absf(cos(bob_time)) * 0.01, 0) * bob
	pos += Vector3(-sway.x, sway.y, 0) * (1.0 - ads * 0.8)
	pos.y -= land_dip * 0.3
	# While aiming the gun must not tip up or turn by itself: bullets go to the middle of the
	# view, so the sight has to stay there. The climb you see is the view's own recoil.
	var loose := 1.0 - _ease(ads)
	var rot := Vector3(0, sway.x * 2.0 * loose, sway.x * 3.0 + gun_roll * gun_kick * 0.02)

	# sprint
	var spr := 1.0 if sprinting else 0.0
	g.node.set_meta("spr", lerpf(g.node.get_meta("spr", 0.0), spr, clampf(delta * 9.0, 0, 1)))
	var sp: float = g.node.get_meta("spr")
	pos += (SPRINT_POS_PISTOL if g.pistol else SPRINT_POS) * sp
	var out := sp
	rot += (SPRINT_ROT_PISTOL if g.pistol else SPRINT_ROT) * sp
	if g.pistol:
		rot += HIP_ROT_PISTOL * loose * (1.0 - sp)

	# reload: dip, tilt, mag out / in
	var loading := reload_shown()
	var lean := ShellReload.lean(loading) if loading >= 0.0 and ShellReload.uses(g.id) else Vector2.ZERO
	shell_lean = shell_lean.lerp(lean, clampf(delta * 11.0, 0, 1))
	pos += SHELL_POS * shell_lean.x + PORT_POS * shell_lean.y
	rot += SHELL_ROT * shell_lean.x + PORT_ROT * shell_lean.y
	out = maxf(out, minf(shell_lean.x + shell_lean.y, 1.0))
	if loading >= 0.0 and ShellReload.uses(g.id):
		var bump := ShellReload.bump(loading)
		pos += Vector3(0, bump.x, bump.y)
		rot.x += bump.x * 2.0
	elif reloading and not ShellReload.uses(g.id):
		var k := reload_tilt(reload_t)
		pos += RELOAD_POS * k
		rot += RELOAD_ROT * k
		out = maxf(out, k)
		var bump := reload_bump(reload_t, reload_empty)
		pos += Vector3(0, bump.x, bump.y)
		rot.x += bump.x * 2.0
	if not g.pistol:
		pos += LONG_GUN_OUT * out
	# raise after a swap
	var up := 1.0 - _ease(raise_t)
	pos.y -= up * 0.25
	rot.x -= up * 0.6
	# pump action
	if pump_t < 1.0:
		pos.z += sin(pump_t * PI) * 0.015
	# dead: gun drops away
	if not alive:
		pos.y -= 0.5
	# put away, out of view
	_stow = move_toward(_stow, 1.0 if stowed else 0.0, delta * 4.0)
	pos.y -= _ease(_stow) * 0.42
	rot.x -= _ease(_stow) * 0.7
	# knife: the right hand lowers the gun, the left one does the work
	var kt := knife_t
	knife_node.visible = kt < 1.0 and KnifeMoves.seen(kt, knife_stab)
	if kt < 1.0:
		var away := KnifeMoves.gun_away(kt, knife_stab)
		pos += Vector3(0.06, -0.28, 0.05) * away
		rot += Vector3(-0.5, 0.2, 0.3) * away
		knife_node.transform = KnifeMoves.at(kt, knife_stab)

	# armor plate: gun drops away, the left hand brings a plate up and presses it into the vest
	var pt := plate_t
	var on_plate := 0.0
	plate_node.visible = pt >= 0.0 and pt < PLATE_LOCKS + 0.06
	if pt >= 0.0:
		var away := _ease(clampf(minf(pt / 0.16, (1.0 - pt) / 0.18), 0, 1))
		pos += Vector3(0.05, -0.20, 0.05) * away
		rot += Vector3(-0.45, 0.25, 0.3) * away
		on_plate = _ease(clampf(minf(pt / 0.10, (1.0 - pt) / 0.14), 0, 1))
		var pose := key_pose(PLATE_KEYS, pt)
		plate_node.position = pose[0]
		plate_node.rotation_degrees = pose[1]

	# injector: the gun drops away, the left hand looks at it, flicks the cap off and jabs it into the leg
	var it := inject_t
	var on_injector := 0.0
	if it >= 0.0:
		var away := _ease(clampf(minf(it / 0.10, (1.0 - it) / 0.12), 0, 1))
		pos += Vector3(0.05, -0.20, 0.05) * away
		rot += Vector3(-0.45, 0.25, 0.3) * away
		on_injector = _ease(clampf(minf(it / 0.06, (1.0 - it) / 0.12), 0, 1))
		var pose := key_pose(INJECT_KEYS, it)
		injector_node.position = pose[0]
		injector_node.rotation_degrees = pose[1]
	dress_injector(injector_node, it)

	# where the hands want the gun is smoothed; the shove goes on top, so it keeps its snap
	g.held_pos = (g.held_pos as Vector3).lerp(pos, clampf(delta * 22.0, 0, 1))
	g.held_rot = (g.held_rot as Vector3).lerp(rot, clampf(delta * 18.0, 0, 1))
	var slide := shove_gun.value * lerpf(SHOVE_GUN, g.slide_ads, ads)
	if ads > 0.5:
		slide = minf(slide, g.slide_most)
	g.node.position = g.held_pos + Vector3(0, 0, slide)
	g.node.rotation = g.held_rot + Vector3(shove_tip.value * SHOVE_TIP * (SHOVE_TIP_PISTOL if g.pistol else 1.0) * loose, 0, 0)
	if arms:
		var on_knife := KnifeMoves.in_hand(kt, knife_stab) if kt < 1.0 else 0.0
		arms.pose(g.id, g.node, loading, pump_t, gun_kick, knife_node, on_knife, plate_node, on_plate,
			reload_empty if reloading else g.mag <= 0, injector_node, on_injector)


## Putting a plate in: up from the belt, a look at it, then down into the front of the vest.
const PLATE_KEYS := [
	[0.0, Vector3(-0.10, -0.42, -0.36), Vector3(-30, 40, 20)],
	[0.24, Vector3(-0.02, -0.03, -0.42), Vector3(4, 62, 4)],
	[0.50, Vector3(-0.01, -0.02, -0.41), Vector3(0, 66, 0)],
	[0.62, Vector3(0.0, 0.01, -0.36), Vector3(-8, 72, -3)],       # lifted over the edge of the vest
	[0.80, Vector3(0.0, -0.26, -0.26), Vector3(-14, 80, 0)],      # pushed down into it
	[1.0, Vector3(-0.05, -0.42, -0.30), Vector3(-14, 70, 0)],
]


## The injector: up from the hatch, a look at the label, the thumb flicks the cap off, then up and hard down
## into the outside of the left leg. It's held there for a second while it empties.
const INJECT_KEYS := [
	[0.0, Vector3(-0.12, -0.42, -0.34), Vector3(10, 0, 10)],
	[0.15, Vector3(-0.035, -0.075, -0.36), Vector3(12, -70, -14)],
	[0.32, Vector3(-0.030, -0.070, -0.35), Vector3(14, -58, -10)],
	[0.38, Vector3(-0.030, -0.080, -0.35), Vector3(20, -58, -8)],       # cap off
	[0.50, Vector3(-0.060, -0.010, -0.33), Vector3(6, -40, -4)],        # lifted
	[0.58, Vector3(-0.100, -0.165, -0.32), Vector3(-8, -30, 6)],        # in the leg
	[0.78, Vector3(-0.100, -0.160, -0.32), Vector3(-6, -30, 6)],
	[0.86, Vector3(-0.12, -0.26, -0.30), Vector3(0, -30, 10)],
	[1.0, Vector3(-0.16, -0.46, -0.24), Vector3(0, -30, 10)],
]


static func key_pose(keys: Array, t: float) -> Array:
	for i in keys.size() - 1:
		var a: Array = keys[i]
		var b: Array = keys[i + 1]
		if t <= b[0]:
			var k := _ease(clampf((t - a[0]) / (b[0] - a[0]), 0, 1))
			return [(a[1] as Vector3).lerp(b[1], k), (a[2] as Vector3).lerp(b[2], k)]
	var last: Array = keys[-1]
	return [last[1], last[2]]


## How far the gun is tipped over during a reload: over quickly, held there, and back at the end.
static func reload_tilt(t: float) -> float:
	return smoothstep(0.0, 0.18, t) * (1.0 - smoothstep(0.80, 1.0, t))


## The gun jolts when the magazine is torn out, pushed in, and when the bolt slams home.
## x: up, y: back towards you, in metres.
static func reload_bump(t: float, empty: bool) -> Vector2:
	var hit := func(at: float, long: float) -> float: return sin(clampf((t - at) / long, 0.0, 1.0) * PI)
	var b := Vector2(-0.010 * hit.call(ReloadMoves.OUT, 0.08) + 0.014 * hit.call(ReloadMoves.IN - 0.02, 0.07), 0.0)
	if empty:
		b.y = 0.014 * hit.call(ReloadMoves.RACK, 0.07) - 0.010 * hit.call(ReloadMoves.RACKED, 0.05)
	return b


static func _ease(t: float) -> float:
	return t * t * (3.0 - 2.0 * t)


# ================================================================= interact
func _find_interactable() -> void:
	interact_target = null
	if not alive:
		return
	var best_d := 2.3
	for n in get_tree().get_nodes_in_group("interactable"):
		var at: Vector3 = n.interact_point() if n.has_method("interact_point") else (n as Node3D).global_position
		var to: Vector3 = at - camera.global_position
		var d := to.length()
		if d > best_d:
			continue
		if to.normalized().dot(-camera.global_basis.z) < 0.35:
			continue
		if n.has_method("prompt_text") and n.prompt_text(self) == "":
			continue
		best_d = d
		interact_target = n


func add_points(n: int) -> void:
	if infinite_points:
		_real_points += n
		points_changed.emit(points, n)
		return
	points += n
	points_changed.emit(points, n)


func spend(n: int) -> bool:
	if infinite_points:
		return true
	if points < n:
		return false
	points -= n
	points_changed.emit(points, -n)
	return true


## Debug: everything is free. Turning it off gives you back the points you really earned.
func set_infinite_points(on: bool) -> void:
	if on == infinite_points:
		return
	infinite_points = on
	if on:
		_real_points = points
		points = 999999
	else:
		points = _real_points
	points_changed.emit(points, 0)


## What other players need to know to draw you, see RemotePlayer.
func doing() -> int:
	var d := RemotePlayer.HANDS_UP if hands_up else 0
	if ads > 0.3:
		d |= RemotePlayer.AIMING
	if not is_on_floor() and air_time > 0.12 and not noclip:
		d |= RemotePlayer.IN_AIR
	if sprinting:
		d |= RemotePlayer.SPRINTING
	if knife_t < 1.0:
		d |= RemotePlayer.KNIFING
		if knife_stab:
			d |= RemotePlayer.STABBING
	elif plate_t >= 0.0:
		d |= RemotePlayer.PLATING
	elif inject_t >= 0.0:
		d |= RemotePlayer.INJECTING
	elif reload_shown() >= 0.0:
		d |= RemotePlayer.RELOADING
	if reload_empty if reloading else (not guns.is_empty() and guns[current].mag <= 0):
		d |= RemotePlayer.EMPTY
	if has_perk("hands"):
		d |= RemotePlayer.FAST_HANDS
	return d


## How far along that is, 0..1.
func doing_progress() -> float:
	if knife_t < 1.0:
		return knife_t
	if plate_t >= 0.0:
		return plate_t
	if inject_t >= 0.0:
		return inject_t
	return reload_shown()


## How far the reload is, 0..1, or -1 if there is none. Guns loaded one shell at a time count in
## steps instead, see ShellReload.
func reload_shown() -> float:
	if not reloading:
		return -1.0
	if ShellReload.uses(guns[current].id):
		return reload_t if pump_t >= PUMPED else -1.0
	return clampf(reload_t, 0.0, 1.0)


func _fx_parent() -> Node:
	return game if game else get_tree().current_scene
