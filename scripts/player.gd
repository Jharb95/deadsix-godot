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
signal fired(sound: String)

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

# where the gun sits (camera space) at the hip and while aiming
const HIP_POS := Vector3(0.115, -0.125, -0.27)
const HIP_POS_PISTOL := Vector3(0.1, -0.105, -0.3)
const ADS_Z := -0.37
const ADS_Z_PISTOL := -0.4
const VIEW_FOV := 58.0

@onready var collision: CollisionShape3D = $Collision
@onready var head: Node3D = $Head
@onready var camera: Camera3D = $Head/Camera
@onready var view_camera: Camera3D = $ViewModelLayer/Container/Viewport/ViewCamera
@onready var gun_holder: Node3D = $ViewModelLayer/Container/Viewport/ViewCamera/GunHolder
@onready var muzzle_light: OmniLight3D = $ViewModelLayer/Container/Viewport/ViewCamera/MuzzleLight

var game: Node = null          # the game mode (zombies.gd) — handles points, interactables
var net_id := 1                # which player this is online (1 = host / single player)
var alive := true
var downed := false            # online: down but can still be revived
var health := MAX_HEALTH
var since_hurt := 99.0
var points := 500
var kills := 0
var headshots := 0
var input_enabled := true

# debug menu switches
var god := false
var infinite_ammo := false
var noclip := false

var pitch := 0.0
var crouch := 0.0               # 0 standing .. 1 crouched
var sprinting := false
var was_on_floor := true
var air_time := 0.0
var step_dist := 0.0
var bob_time := 0.0
var land_dip := 0.0

# guns: [{id, mag, reserve, node, grip_offset, sight_y, muzzle(Node3D)}]
var guns: Array[Dictionary] = []
var current := 0
var fire_cd := 0.0
var trigger_down := false
var trigger_was_down := false
var reloading := false
var reload_t := 0.0
var reload_sfx := 0
var raise_t := 1.0              # 0..1 gun coming up after a swap
var ads := 0.0
var spread_bloom := 0.0
var recoil_offset := Vector2.ZERO
var gun_kick := 0.0
var gun_roll := 0.0
var sway := Vector2.ZERO
var knife_cd := 0.0
var knife_t := 1.0
var knife_node: Node3D = null
var pump_t := 1.0
var flash_t := 0.0
var interact_target: Node = null


func _ready() -> void:
	camera.fov = Settings.fov
	view_camera.fov = VIEW_FOV
	Settings.changed.connect(func(): camera.fov = lerpf(Settings.fov, _cur_ads_fov(), ads))
	_build_knife()
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


# ================================================================= input
func _unhandled_input(event: InputEvent) -> void:
	if not alive or not input_enabled:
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
	elif event.is_action_pressed("next_weapon"):
		switch_to((current + 1) % maxi(guns.size(), 1))
	elif event.is_action_pressed("prev_weapon"):
		switch_to((current - 1 + guns.size()) % maxi(guns.size(), 1))
	elif event.is_action_pressed("reload"):
		start_reload()
	elif event.is_action_pressed("melee"):
		knife()
	elif event.is_action_pressed("interact"):
		if interact_target and is_instance_valid(interact_target):
			interact_target.interact(self)


# ================================================================= update
func _physics_process(delta: float) -> void:
	_move(delta)


func _process(delta: float) -> void:
	_update_health(delta)
	_update_weapon(delta)
	_update_camera(delta)
	_update_viewmodel(delta)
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
		sprinting = Input.is_action_pressed("sprint") and want.y < -0.3 and crouch < 0.5 and ads < 0.3 and not trigger_down and is_on_floor()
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
	speed *= lerpf(1.0, ADS_SPEED_MUL, ads)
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
			velocity.y = JUMP_VELOCITY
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
	head.rotation.x = pitch + recoil_offset.y
	head.rotation.y = recoil_offset.x
	head.rotation.z = lerpf(head.rotation.z, (0.5 if not alive else 0.0), delta * 3.0)
	camera.fov = lerpf(Settings.fov, _cur_ads_fov(), ads)
	view_camera.fov = VIEW_FOV
	view_camera.global_transform = camera.global_transform


# ================================================================= health
func _update_health(delta: float) -> void:
	since_hurt += delta
	if alive and since_hurt > REGEN_DELAY and health < MAX_HEALTH:
		health = minf(MAX_HEALTH, health + REGEN_RATE * delta)


func take_damage(amount: float, from_pos: Vector3) -> void:
	if not alive or god:
		return
	health -= amount
	since_hurt = 0.0
	damaged.emit(amount, from_pos)
	Sfx.play("player_hurt", -3.0, randf_range(0.9, 1.1))
	recoil_offset += Vector2(randf_range(-0.04, 0.04), 0.05)
	if health <= 0.0:
		health = 0.0
		alive = false
		reloading = false
		died.emit()


## Back on your feet (revived by a teammate, or a new round after bleeding out).
func revive(hp: float) -> void:
	alive = true
	downed = false
	health = hp
	since_hurt = 0.0
	velocity = Vector3.ZERO


# ================================================================= guns
func give_weapon(id: String) -> void:
	for i in guns.size():
		if guns[i].id == id:
			var s := WeaponData.get_stats(id)
			guns[i].mag = s["mag"]
			guns[i].reserve = s["reserve"]
			switch_to(i)
			weapons_changed.emit()
			return
	var g := _make_gun(id)
	if guns.size() < 2:
		guns.append(g)
		_show_gun(guns.size() - 1)
	else:
		guns[current].node.queue_free()
		guns[current] = g
		_show_gun(current)
	weapons_changed.emit()


func has_weapon(id: String) -> bool:
	for g in guns:
		if g.id == id:
			return true
	return false


func refill_ammo(id: String) -> void:
	for g in guns:
		if g.id == id:
			var s := WeaponData.get_stats(id)
			g.mag = s["mag"]
			g.reserve = s["reserve"]
	weapons_changed.emit()


func current_gun() -> Dictionary:
	return guns[current] if not guns.is_empty() else {}


func switch_to(i: int) -> void:
	if i < 0 or i >= guns.size() or i == current or knife_t < 1.0:
		return
	_show_gun(i)


func _show_gun(i: int) -> void:
	current = i
	for j in guns.size():
		guns[j].node.visible = j == i
	reloading = false
	raise_t = 0.0
	fire_cd = maxf(fire_cd, 0.25)
	weapons_changed.emit()


func _make_gun(id: String) -> Dictionary:
	var s := WeaponData.get_stats(id)
	var root := Node3D.new()
	root.name = id
	gun_holder.add_child(root)
	var model: Node3D = load(WeaponData.model_path(id)).instantiate()
	root.add_child(model)
	_set_view_layer(model)
	# find the trigger / muzzle / sight in the model so every gun is held the same way
	var skel := _find_skeleton(model)
	var trigger: Variant = _bone_pos(model, skel, "Trigger")
	var muzzle_p: Variant = _bone_pos(model, skel, "Attach_Muzzle")
	var scope_p: Variant = _bone_pos(model, skel, "Attach_Scope")
	var aabb := _model_aabb(model)
	var grip := Vector3(0, aabb.position.y * 0.4, aabb.end.z * 0.3)
	if trigger != null:
		grip = Vector3(0, trigger.y - 0.035, trigger.z + 0.045)
	var offset := Vector3(0, -0.07, 0.03) - grip
	model.position = offset
	var length := aabb.size.z
	var pistol := length < 0.3
	var top: float = (scope_p.y if scope_p != null else aabb.end.y) + offset.y
	var sight_y := top + (0.012 if pistol else 0.022)
	# red dot on everything except pistols and snipers (they keep irons / the scope)
	if s["cls"] != "Pistol" and s["cls"] != "Sniper":
		var mount_z: float = (scope_p.z if scope_p != null else aabb.get_center().z * 0.5) + offset.z
		var mount_y: float = maxf(top, aabb.end.y + offset.y - 0.01)
		sight_y = _add_red_dot(root, Vector3(0, mount_y, mount_z))
	# hands: right on the grip, left on the front of the gun
	var front: Variant = _bone_pos(model, skel, "Pump")
	if front == null:
		front = _bone_pos(model, skel, "Attach_Rail.Bottom")
	var grip_pt := Vector3(0, -0.07, 0.03)
	var left_pt: Vector3
	if pistol:
		left_pt = grip_pt + Vector3(-0.022, -0.02, 0.012)
	elif front != null:
		left_pt = (front as Vector3) + offset + Vector3(0, -0.02, 0)
	else:
		left_pt = Vector3(0, aabb.position.y + offset.y + 0.01, grip_pt.z - aabb.size.z * 0.45)
	_add_hands(root, grip_pt, left_pt, pistol)
	var muzzle := Node3D.new()
	muzzle.name = "Muzzle"
	muzzle.position = (muzzle_p + offset) if muzzle_p != null else Vector3(0, -0.02, aabb.position.z + offset.z)
	root.add_child(muzzle)
	# muzzle flash sprite (only shown for a frame or two after each shot)
	var flash := MeshInstance3D.new()
	var quad := QuadMesh.new()
	quad.size = Vector2(0.16, 0.16)
	flash.mesh = quad
	flash.material_override = FX.flash_material()
	flash.layers = 2
	flash.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	flash.visible = false
	muzzle.add_child(flash)
	root.visible = false
	return {"id": id, "mag": s["mag"], "reserve": s["reserve"], "node": root, "muzzle": muzzle, "flash": flash,
		"sight_y": sight_y, "pistol": pistol, "length": length}


static var _glove_mat: StandardMaterial3D
static var _sleeve_mat: StandardMaterial3D
static var _cuff_mat: StandardMaterial3D


func _hand_materials() -> void:
	if _glove_mat:
		return
	_glove_mat = StandardMaterial3D.new()
	_glove_mat.albedo_color = Color(0.11, 0.1, 0.09)
	_glove_mat.roughness = 0.85
	_sleeve_mat = StandardMaterial3D.new()
	_sleeve_mat.albedo_color = Color(0.27, 0.29, 0.21)
	_sleeve_mat.roughness = 0.95
	_cuff_mat = StandardMaterial3D.new()
	_cuff_mat.albedo_color = Color(0.2, 0.21, 0.16)
	_cuff_mat.roughness = 0.95


## Gloved hands and sleeves. They're part of the gun, so they follow every
## animation (recoil, reload, sprint) for free.
func _add_hands(root: Node3D, grip: Vector3, left: Vector3, pistol: bool) -> void:
	_hand_materials()
	var hands := Node3D.new()
	hands.name = "Hands"
	root.add_child(hands)
	# right hand wrapped around the pistol grip (tilted back like a real grip)
	var r_fist := _box(hands, grip + Vector3(0.006, 0.0, 0.004), Vector3(0.052, 0.085, 0.07), _glove_mat, Vector3(-16, 0, 0))
	_box(r_fist, Vector3(-0.03, 0.035, -0.022), Vector3(0.022, 0.022, 0.05), _glove_mat, Vector3(0, 0, 0))   # thumb
	var r_wrist := grip + Vector3(0.018, -0.05, 0.045)
	var r_elbow := grip + Vector3(0.16, -0.27, 0.42)
	_limb(hands, r_wrist, r_elbow, 0.036, 0.048, _sleeve_mat)
	_limb(hands, r_wrist, r_wrist.lerp(r_elbow, 0.12), 0.041, 0.041, _cuff_mat)
	# left hand
	if pistol:
		_box(hands, left, Vector3(0.05, 0.075, 0.07), _glove_mat, Vector3(-16, 0, -10))
		var l_wrist := left + Vector3(-0.03, -0.045, 0.04)
		var l_elbow := left + Vector3(-0.2, -0.25, 0.38)
		_limb(hands, l_wrist, l_elbow, 0.036, 0.048, _sleeve_mat)
		_limb(hands, l_wrist, l_wrist.lerp(l_elbow, 0.12), 0.041, 0.041, _cuff_mat)
	else:
		# palm under the handguard, fingers up the far side, thumb along the near side
		_box(hands, left, Vector3(0.06, 0.045, 0.095), _glove_mat, Vector3(0, 0, -12))
		_box(hands, left + Vector3(0.026, 0.028, -0.005), Vector3(0.018, 0.04, 0.085), _glove_mat, Vector3(0, 0, -5))
		_box(hands, left + Vector3(-0.026, 0.022, 0.01), Vector3(0.017, 0.03, 0.06), _glove_mat, Vector3(0, 0, 8))
		var l_wrist := left + Vector3(-0.02, -0.035, 0.05)
		var l_elbow := left + Vector3(-0.24, -0.2, 0.36)
		_limb(hands, l_wrist, l_elbow, 0.036, 0.048, _sleeve_mat)
		_limb(hands, l_wrist, l_wrist.lerp(l_elbow, 0.12), 0.041, 0.041, _cuff_mat)


func _box(parent: Node3D, at: Vector3, size: Vector3, mat: Material, rot_deg: Vector3) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = mat
	mi.position = at
	mi.rotation_degrees = rot_deg
	mi.layers = 2
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi)
	return mi


## A tapered cylinder from a to b (forearms).
func _limb(parent: Node3D, a: Vector3, b: Vector3, r_a: float, r_b: float, mat: Material) -> void:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.height = a.distance_to(b)
	cm.bottom_radius = r_a
	cm.top_radius = r_b
	cm.radial_segments = 10
	cm.rings = 1
	mi.mesh = cm
	mi.material_override = mat
	mi.layers = 2
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var y := (b - a).normalized()
	var x := y.cross(Vector3.FORWARD if absf(y.dot(Vector3.FORWARD)) < 0.95 else Vector3.RIGHT).normalized()
	mi.transform = Transform3D(Basis(x, y, x.cross(y)), (a + b) * 0.5)
	parent.add_child(mi)


## Builds a small red dot sight sitting on the gun at `at` (the top of the rail).
## Returns the height of the dot, which is what lines up with the middle of the screen.
func _add_red_dot(root: Node3D, at: Vector3) -> float:
	var sight := Node3D.new()
	sight.name = "RedDot"
	root.add_child(sight)
	sight.position = at
	var body := StandardMaterial3D.new()
	body.albedo_color = Color(0.09, 0.09, 0.1)
	body.roughness = 0.55
	body.metallic = 0.4
	var w := 0.034       # housing width
	var h := 0.03        # window height
	var t := 0.004       # wall thickness
	var l := 0.042       # housing length
	var base := 0.012    # mount under the housing
	var lens_y := base + t + h * 0.5
	var parts := [
		[Vector3(0, base * 0.5, 0), Vector3(w * 0.7, base, l * 0.9)],                 # mount
		[Vector3(0, base + t * 0.5, 0), Vector3(w, t, l)],                             # bottom
		[Vector3(0, base + t * 1.5 + h, 0), Vector3(w, t, l)],                         # top
		[Vector3(-w * 0.5 + t * 0.5, lens_y, 0), Vector3(t, h + t, l)],               # left
		[Vector3(w * 0.5 - t * 0.5, lens_y, 0), Vector3(t, h + t, l)],                # right
		[Vector3(w * 0.5 + 0.003, lens_y + 0.004, 0.006), Vector3(0.006, 0.01, 0.012)], # brightness knob
	]
	for pt in parts:
		var mi := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = pt[1]
		mi.mesh = bm
		mi.material_override = body
		mi.position = pt[0]
		mi.layers = 2
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		sight.add_child(mi)
	# tinted glass
	var glass := MeshInstance3D.new()
	var q := QuadMesh.new()
	q.size = Vector2(w - t * 2.0, h)
	glass.mesh = q
	var gm := StandardMaterial3D.new()
	gm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	gm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	gm.albedo_color = Color(0.35, 0.75, 0.9, 0.16)
	gm.cull_mode = BaseMaterial3D.CULL_DISABLED
	glass.material_override = gm
	glass.position = Vector3(0, lens_y, -l * 0.3)
	glass.layers = 2
	sight.add_child(glass)
	# the dot: drawn on top of everything so the glass never hides it
	var dot := MeshInstance3D.new()
	var dq := QuadMesh.new()
	dq.size = Vector2(0.0062, 0.0062)
	dot.mesh = dq
	dot.material_override = FX.dot_material()
	dot.position = Vector3(0, lens_y, -l * 0.3 + 0.002)
	dot.layers = 2
	dot.name = "Dot"
	sight.add_child(dot)
	return at.y + lens_y


func _find_skeleton(n: Node) -> Skeleton3D:
	if n is Skeleton3D:
		return n
	for c in n.get_children():
		var s := _find_skeleton(c)
		if s:
			return s
	return null


## Position of a named part of the gun model (a bone or a node), in the model's space.
func _bone_pos(model: Node3D, skel: Skeleton3D, bone_name: String) -> Variant:
	if skel:
		var b := skel.find_bone(bone_name)
		if b >= 0:
			var to_model := model.global_transform.affine_inverse() * skel.global_transform
			return to_model * skel.get_bone_global_rest(b).origin
	var n := model.find_child(bone_name, true, false)
	if n is Node3D:
		return model.global_transform.affine_inverse() * (n as Node3D).global_position
	return null


func _model_aabb(model: Node3D) -> AABB:
	var box := AABB()
	var first := true
	for m in model.find_children("*", "MeshInstance3D", true, false):
		var mi := m as MeshInstance3D
		var t := model.global_transform.affine_inverse() * mi.global_transform
		var b := t * mi.get_aabb()
		if first:
			box = b
			first = false
		else:
			box = box.merge(b)
	return box


func _set_view_layer(n: Node) -> void:
	if n is VisualInstance3D:
		(n as VisualInstance3D).layers = 2
	if n is GeometryInstance3D:
		(n as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	for c in n.get_children():
		_set_view_layer(c)


func _build_knife() -> void:
	knife_node = Node3D.new()
	gun_holder.add_child(knife_node)
	var k: Node3D = load("res://assets/melee/Knife.gltf").instantiate()
	k.scale = Vector3.ONE * 0.38
	k.rotation_degrees = Vector3(0, 180, 0)     # blade points away from the camera
	k.position = Vector3(0, 0, 0.04)
	knife_node.add_child(k)
	_hand_materials()
	var fist := _box(knife_node, Vector3(0, -0.005, 0.07), Vector3(0.05, 0.06, 0.09), _glove_mat, Vector3.ZERO)
	_box(fist, Vector3(-0.026, 0.02, -0.02), Vector3(0.02, 0.02, 0.045), _glove_mat, Vector3.ZERO)
	_limb(knife_node, Vector3(0.01, -0.01, 0.11), Vector3(0.09, -0.1, 0.45), 0.036, 0.048, _sleeve_mat)
	_limb(knife_node, Vector3(0.01, -0.01, 0.11), Vector3(0.02, -0.02, 0.15), 0.041, 0.041, _cuff_mat)
	_set_view_layer(k)
	knife_node.visible = false


func _cur_ads_fov() -> float:
	if guns.is_empty():
		return Settings.fov
	return minf(Settings.fov, WeaponData.get_stats(guns[current].id)["ads_fov"] * Settings.fov / 80.0)


func _update_weapon(delta: float) -> void:
	fire_cd -= delta
	knife_cd -= delta
	flash_t -= delta
	raise_t = minf(1.0, raise_t + delta * 3.2)
	knife_t = minf(1.0, knife_t + delta / WeaponData.KNIFE["cooldown"])
	pump_t = minf(1.0, pump_t + delta * 1.6)
	spread_bloom = move_toward(spread_bloom, 0.0, delta * 0.12)
	muzzle_light.light_energy = 2.5 if flash_t > 0.0 else 0.0
	if guns.is_empty():
		return
	var g := guns[current]
	var s := WeaponData.get_stats(g.id)
	g.flash.visible = flash_t > 0.0
	if flash_t > 0.0:
		g.flash.rotation.z = randf() * TAU

	var aim_held := alive and input_enabled and Input.is_action_pressed("aim") and not sprinting and knife_t >= 1.0
	ads = move_toward(ads, 1.0 if aim_held and not reloading else 0.0, delta * 6.5)
	trigger_was_down = trigger_down
	trigger_down = alive and input_enabled and Input.is_action_pressed("fire")
	if trigger_down and not trigger_was_down:
		sprinting = false

	if reloading:
		reload_t += delta / float(s["reload"])
		if reload_sfx == 0 and reload_t > 0.25:
			reload_sfx = 1
			Sfx.play("reload_out", -4.0)
		if reload_sfx == 1 and reload_t > 0.7:
			reload_sfx = 2
			Sfx.play("reload_in", -4.0)
		if reload_t >= 1.0:
			var need: int = s["mag"] - g.mag
			var take: int = mini(need, g.reserve)
			g.mag += take
			g.reserve -= take
			reloading = false
			weapons_changed.emit()
		return

	var can_shoot := fire_cd <= 0.0 and raise_t > 0.6 and knife_t >= 1.0 and not sprinting
	var wants: bool = trigger_down and (s["auto"] or not trigger_was_down)
	if wants and can_shoot:
		if g.mag <= 0:
			if not trigger_was_down:
				Sfx.play("dry_fire", -6.0)
			if g.reserve > 0:
				start_reload()
			return
		_fire(g, s)


func start_reload() -> void:
	if guns.is_empty() or reloading or knife_t < 1.0:
		return
	var g := guns[current]
	var s := WeaponData.get_stats(g.id)
	if g.mag >= s["mag"] or g.reserve <= 0:
		return
	reloading = true
	reload_t = 0.0
	reload_sfx = 0
	sprinting = false


func _fire(g: Dictionary, s: Dictionary) -> void:
	fire_cd = 60.0 / float(s["rpm"])
	if not infinite_ammo:
		g.mag -= 1
	flash_t = 0.05
	muzzle_light.global_position = g.muzzle.global_position
	Sfx.play("shot_" + s["sound"], -2.0, randf_range(0.94, 1.06))
	fired.emit(s["sound"])
	if s.get("pump", false):
		pump_t = 0.0
		get_tree().create_timer(0.32).timeout.connect(func(): Sfx.play("pump", -5.0))
	elif s["cls"] == "Sniper":
		get_tree().create_timer(0.35).timeout.connect(func(): Sfx.play("reload_bolt", -7.0))

	# spread: wider when moving or jumping, tighter crouched or aiming
	var moving := clampf(Vector2(velocity.x, velocity.z).length() / WALK_SPEED, 0, 1)
	var spread: float = lerpf(float(s["spread"]) * (1.0 + moving * 0.7 + (0.0 if is_on_floor() else 1.2)), float(s["ads_spread"]), ads)
	spread *= lerpf(1.0, 0.8, crouch)
	spread += spread_bloom * (1.0 - ads * 0.7)
	spread_bloom = minf(spread_bloom + float(s["recoil"]) * 0.5, 0.06)

	var origin := camera.global_position
	var forward := -camera.global_basis.z
	var pellets: int = s.get("pellets", 1)
	var hit_any := false
	var head_any := false
	var killed_any := false
	var paid := {}  # one +10 per zombie per shot, even for shotguns
	for p in pellets:
		var dir := _spread_dir(forward, spread)
		var res := _trace(origin, dir, int(s.get("pierce", 1)), float(s["dmg"]), float(s["head"]), paid)
		hit_any = hit_any or res.hit
		head_any = head_any or res.head
		killed_any = killed_any or res.killed
		if p == 0 or pellets <= 4 or p % 3 == 0:
			FX.tracer(_fx_parent(), g.muzzle.global_position, res.end)
	if hit_any:
		hit_confirmed.emit(head_any, killed_any)

	# recoil: most of it recovers, a bit stays (pull down to control it)
	var r: float = float(s["recoil"]) * lerpf(1.0, 0.55, ads) * lerpf(1.0, 0.8, crouch)
	recoil_offset += Vector2(randf_range(-r, r) * 0.35, r * 0.75)
	pitch = clampf(pitch + r * 0.3, deg_to_rad(-88), deg_to_rad(88))
	gun_kick = minf(gun_kick + 0.6 + r * 10.0, 1.6)
	gun_roll = randf_range(-1, 1)
	weapons_changed.emit()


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
	if knife_cd > 0.0 or not alive or not input_enabled:
		return
	knife_cd = WeaponData.KNIFE["cooldown"]
	knife_t = 0.0
	reloading = false
	sprinting = false
	Sfx.play("knife_swing", -4.0, randf_range(0.95, 1.1))
	# hit the closest zombie in front of us
	var best: Node = null
	var best_d := 99.0
	for z in get_tree().get_nodes_in_group("zombies"):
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
	get_tree().create_timer(0.2).timeout.connect(func(): recoil_offset += Vector2(0.025, -0.012))
	if best:
		get_tree().create_timer(0.2).timeout.connect(func():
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
	gun_kick = move_toward(gun_kick, 0.0, delta * 7.0)
	var mouse := Input.get_last_mouse_velocity() * 0.00002 if Input.mouse_mode == Input.MOUSE_MODE_CAPTURED else Vector2.ZERO
	sway = sway.lerp(mouse.limit_length(0.05), clampf(delta * 8.0, 0, 1))

	var flat := Vector2(velocity.x, velocity.z).length()
	var bob := clampf(flat / WALK_SPEED, 0, 1.5) * (1.0 - ads * 0.9) * (1.0 if is_on_floor() else 0.2)
	var hip: Vector3 = HIP_POS_PISTOL if g.pistol else HIP_POS
	var aim := Vector3(0, -g.sight_y, ADS_Z_PISTOL if g.pistol else ADS_Z)
	var pos := hip.lerp(aim, _ease(ads))
	pos += Vector3(sin(bob_time) * 0.012, -absf(cos(bob_time)) * 0.01, 0) * bob
	pos += Vector3(-sway.x, sway.y, 0) * (1.0 - ads * 0.8)
	pos.z += gun_kick * 0.035 * (1.0 - ads * 0.4)
	pos.y -= land_dip * 0.3
	var rot := Vector3(gun_kick * 0.06, sway.x * 2.0, sway.x * 3.0 + gun_roll * gun_kick * 0.02)

	# sprint: gun swings down and across
	var spr := 1.0 if sprinting else 0.0
	g.node.set_meta("spr", lerpf(g.node.get_meta("spr", 0.0), spr, clampf(delta * 9.0, 0, 1)))
	var sp: float = g.node.get_meta("spr")
	pos += Vector3(-0.04, -0.04, 0.02) * sp
	rot += Vector3(-0.25, 0.55, 0.25) * sp

	# reload: dip, tilt, mag out / in
	if reloading:
		var k := sin(clampf(reload_t, 0, 1) * PI)
		pos += Vector3(-0.02, -0.07, 0.03) * k
		rot += Vector3(0.35, 0.15, -0.6) * k
	# raise after a swap
	var up := 1.0 - _ease(raise_t)
	pos.y -= up * 0.25
	rot.x -= up * 0.6
	# pump action
	if pump_t < 1.0:
		pos.z += sin(pump_t * PI) * 0.04
	# dead: gun drops away
	if not alive:
		pos.y -= 0.5
	# knife: gun drops out of the way, knife winds up on the right and slashes down-left
	var kt := knife_t
	knife_node.visible = kt < 1.0
	if kt < 1.0:
		var away := clampf(minf(kt / 0.12, (1.0 - kt) / 0.3), 0, 1)
		pos += Vector3(0.06, -0.28, 0.05) * _ease(away)
		rot += Vector3(-0.5, 0.2, 0.3) * _ease(away)
		var pose := _knife_pose(kt)
		knife_node.position = pose[0]
		knife_node.rotation_degrees = pose[1]

	g.node.position = g.node.position.lerp(pos, clampf(delta * 22.0, 0, 1))
	g.node.rotation = g.node.rotation.lerp(rot, clampf(delta * 18.0, 0, 1))


## Knife swing keyframes: [time, position, rotation in degrees]
const KNIFE_KEYS := [
	[0.0, Vector3(0.28, -0.34, -0.30), Vector3(-25, 30, -10)],
	[0.16, Vector3(0.19, -0.03, -0.34), Vector3(14, 34, -24)],     # wound up on the right, tip forward
	[0.24, Vector3(0.17, -0.01, -0.35), Vector3(17, 37, -27)],     # tiny pause before the slash
	[0.42, Vector3(-0.13, -0.10, -0.40), Vector3(-8, 72, -42)],    # slashed across to the left
	[0.6, Vector3(-0.12, -0.17, -0.38), Vector3(-22, 72, -46)],
	[1.0, Vector3(0.0, -0.45, -0.32), Vector3(-50, 40, -30)],      # dropped away
]


func _knife_pose(t: float) -> Array:
	for i in KNIFE_KEYS.size() - 1:
		var a: Array = KNIFE_KEYS[i]
		var b: Array = KNIFE_KEYS[i + 1]
		if t <= b[0]:
			var k := _ease(clampf((t - a[0]) / (b[0] - a[0]), 0, 1))
			return [(a[1] as Vector3).lerp(b[1], k), (a[2] as Vector3).lerp(b[2], k)]
	var last: Array = KNIFE_KEYS[KNIFE_KEYS.size() - 1]
	return [last[1], last[2]]


func _ease(t: float) -> float:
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
	points += n
	points_changed.emit(points, n)


func spend(n: int) -> bool:
	if points < n:
		return false
	points -= n
	points_changed.emit(points, -n)
	return true


func _fx_parent() -> Node:
	return game if game else get_tree().current_scene
