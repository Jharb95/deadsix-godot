class_name MysteryBox
extends Node3D
## The Mystery Box. 950 points for a random gun.
##
##   idle   -> press E (pay)        -> spin: the lid opens, guns flicker past
##   spin   -> after ~4 s           -> ready: one gun floats there, press E to take it
##   ready  -> 9 s with no taker    -> it sinks back in and closes
## After 4 uses there's a chance of the teddy bear instead: you get your points
## back, and the box flies away and turns up somewhere else on the map.
##
## In online games the host decides what comes out; everyone sees the same thing.

signal moved(spot: int)

const COST := 950
const SPIN_TIME := 4.2
const READY_TIME := 9.0
const SCALE := 1.5
const SEAM := 0.272        # where the chest model is cut into body + lid
const HINGE_Z := -0.235
const TEDDY_AFTER := 4
const TEDDY_CHANCE := 0.17
## Guns the box can give. Pistols aren't in it, like the old games.
const POOL := ["mp5", "uzi", "m4", "ak47", "scar", "rpk", "m870", "saiga", "aa12", "svd", "barrett", "glock"]

var game: Node
var spots: Array[Node3D] = []
var spot := 0
var state := "idle"         # idle, spin, ready, closing, teddy, away
var t := 0.0
var uses := 0
var result := ""            # the gun that will come out
var buyer_id := 1           # network id of whoever paid
var open := 0.0

var _root: Node3D
var _lid: Node3D
var _show: Node3D           # the floating gun
var _shown_id := ""
var _swap_t := 0.0
var _light: OmniLight3D
var _beam: MeshInstance3D
var _glow: MeshInstance3D
var _teddy: Node3D
var _collider: StaticBody3D
var _rng := RandomNumberGenerator.new()


func _ready() -> void:
	add_to_group("interactable")
	_root = Node3D.new()
	add_child(_root)
	_build_chest()
	_build_effects()
	_collider = StaticBody3D.new()
	_collider.collision_layer = 1
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(0.88 * SCALE, 0.62 * SCALE, 0.5 * SCALE)
	cs.shape = bs
	cs.position.y = 0.31 * SCALE
	_collider.add_child(cs)
	_root.add_child(_collider)


# ---------------------------------------------------------------- building it
func _build_chest() -> void:
	var src: Node3D = (load("res://assets/props/Chest_Special.gltf") as PackedScene).instantiate()
	_lid = Node3D.new()
	_lid.position = Vector3(0, SEAM * SCALE, HINGE_Z * SCALE)
	_root.add_child(_lid)
	for m in src.find_children("*", "MeshInstance3D", true, false):
		var mi := m as MeshInstance3D
		var parts := _split_at_y(mi.mesh, SEAM)
		var body := MeshInstance3D.new()
		body.mesh = parts[0]
		body.scale = Vector3.ONE * SCALE
		_root.add_child(body)
		var top := MeshInstance3D.new()
		top.mesh = parts[1]
		top.scale = Vector3.ONE * SCALE
		top.position = Vector3(0, -SEAM * SCALE, -HINGE_Z * SCALE)
		_lid.add_child(top)
	src.free()


## Cuts a mesh into everything below `y` and everything above it (by triangle).
static var _split_cache := {}
static func _split_at_y(mesh: Mesh, y: float) -> Array:
	if _split_cache.has(mesh):
		return _split_cache[mesh]
	var below := ArrayMesh.new()
	var above := ArrayMesh.new()
	for si in mesh.get_surface_count():
		var arr := mesh.surface_get_arrays(si)
		if arr.is_empty():
			continue
		var verts: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
		var idx: PackedInt32Array = arr[Mesh.ARRAY_INDEX]
		if idx.is_empty():
			idx = PackedInt32Array(range(verts.size()))
		var lo := PackedInt32Array()
		var hi := PackedInt32Array()
		for i in range(0, idx.size(), 3):
			var cy := (verts[idx[i]].y + verts[idx[i + 1]].y + verts[idx[i + 2]].y) / 3.0
			var dst := hi if cy > y else lo
			dst.append(idx[i])
			dst.append(idx[i + 1])
			dst.append(idx[i + 2])
		for pair in [[below, lo], [above, hi]]:
			if (pair[1] as PackedInt32Array).is_empty():
				continue
			var a2 := arr.duplicate()
			a2[Mesh.ARRAY_INDEX] = pair[1]
			(pair[0] as ArrayMesh).add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a2)
			(pair[0] as ArrayMesh).surface_set_material((pair[0] as ArrayMesh).get_surface_count() - 1, mesh.surface_get_material(si))
	_split_cache[mesh] = [below, above]
	return _split_cache[mesh]


func _build_effects() -> void:
	_light = OmniLight3D.new()
	_light.light_color = Color(0.45, 0.75, 1.0)
	_light.light_energy = 1.2
	_light.omni_range = 5.0
	_light.position = Vector3(0, 1.0, 0.3)
	_root.add_child(_light)
	# tall light beam you can spot across the map
	_beam = MeshInstance3D.new()
	var cyl := CylinderMesh.new()
	cyl.top_radius = 0.25
	cyl.bottom_radius = 0.4
	cyl.height = 30.0
	cyl.cap_top = false
	cyl.cap_bottom = false
	_beam.mesh = cyl
	var bm := StandardMaterial3D.new()
	bm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	bm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	bm.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	bm.albedo_color = Color(0.3, 0.6, 1.0, 0.12)
	bm.cull_mode = BaseMaterial3D.CULL_DISABLED
	_beam.material_override = bm
	_beam.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_beam.position.y = 15.0
	_beam.layers = 4      # not in the minimap photo
	_root.add_child(_beam)
	# glow that pours out when the lid opens
	_glow = MeshInstance3D.new()
	var q := QuadMesh.new()
	q.size = Vector2(1.1, 0.55)
	_glow.mesh = q
	var gm := StandardMaterial3D.new()
	gm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	gm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	gm.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	gm.albedo_color = Color(0.5, 0.8, 1.0, 0.0)
	gm.cull_mode = BaseMaterial3D.CULL_DISABLED
	_glow.material_override = gm
	_glow.rotation_degrees.x = -90
	_glow.position.y = SEAM * SCALE + 0.01
	_glow.layers = 4
	_root.add_child(_glow)
	_show = Node3D.new()
	_show.position = Vector3(0, SEAM * SCALE, 0)
	_root.add_child(_show)
	_teddy = _make_teddy()
	_teddy.visible = false
	_show.add_child(_teddy)


## A little teddy bear made of spheres.
func _make_teddy() -> Node3D:
	var bear := Node3D.new()
	var fur := StandardMaterial3D.new()
	fur.albedo_color = Color(0.55, 0.36, 0.2)
	fur.roughness = 0.95
	var muzzle_mat := StandardMaterial3D.new()
	muzzle_mat.albedo_color = Color(0.85, 0.7, 0.5)
	var eye := StandardMaterial3D.new()
	eye.albedo_color = Color(0.02, 0.02, 0.02)
	var parts := [[Vector3(0, 0.18, 0), 0.16, fur], [Vector3(0, 0.42, 0), 0.12, fur],
		[Vector3(-0.1, 0.52, 0), 0.045, fur], [Vector3(0.1, 0.52, 0), 0.045, fur],
		[Vector3(0, 0.4, 0.1), 0.05, muzzle_mat], [Vector3(-0.045, 0.46, 0.1), 0.017, eye], [Vector3(0.045, 0.46, 0.1), 0.017, eye],
		[Vector3(-0.17, 0.23, 0.02), 0.06, fur], [Vector3(0.17, 0.23, 0.02), 0.06, fur],
		[Vector3(-0.09, 0.04, 0.05), 0.065, fur], [Vector3(0.09, 0.04, 0.05), 0.065, fur]]
	for pt in parts:
		var mi := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = pt[1]
		sm.height = pt[1] * 2.0
		mi.mesh = sm
		mi.material_override = pt[2]
		mi.position = pt[0]
		bear.add_child(mi)
	return bear


# ---------------------------------------------------------------- placing it
func place(i: int) -> void:
	spot = clampi(i, 0, spots.size() - 1)
	var s := spots[spot]
	global_transform = s.global_transform
	_root.visible = true
	_root.position.y = 0
	_root.rotation.y = 0
	state = "idle"
	open = 0.0
	moved.emit(spot)


## The spot you have to be close to and looking at to use it.
func interact_point() -> Vector3:
	return global_position + Vector3.UP * 0.8


## Where the minimap draws it.
func map_position() -> Vector3:
	return global_position


# ---------------------------------------------------------------- using it
func prompt_text(player: Node) -> String:
	match state:
		"idle":
			return "Hold [E] for the Mystery Box [%d]" % (0 if _free() else COST)
		"ready":
			if player.net_id == buyer_id:
				return "Hold [E] to take %s" % WeaponData.get_stats(result)["name"]
	return ""


func _free() -> bool:
	return game != null and game.get("debug_free_box") == true


func interact(player: Node) -> void:
	if state == "idle":
		var price := 0 if _free() else COST
		if not player.spend(price):
			Sfx.play("deny", -4.0)
			return
		Sfx.play("buy", -3.0)
		if game and game.has_method("box_request"):
			game.box_request(player.net_id, price)   # host decides the gun (online)
		else:
			start_spin(player.net_id, _roll(player), price)
	elif state == "ready" and player.net_id == buyer_id:
		if game and game.has_method("box_take"):
			game.box_take(player.net_id)
		else:
			take(player)


## Picks what comes out: a gun you don't already have, or the teddy.
func _roll(player: Node) -> String:
	if uses >= TEDDY_AFTER and spots.size() > 1 and _rng.randf() < TEDDY_CHANCE:
		return "teddy"
	var pool := POOL.filter(func(id): return player == null or not player.has_weapon(id))
	if pool.is_empty():
		pool = POOL
	return pool[_rng.randi() % pool.size()]


func roll_for(player: Node) -> String:
	return _roll(player)


## Same, given the list of guns the buyer already has (used online by the host).
func roll_owned(owned: Array) -> String:
	if uses >= TEDDY_AFTER and spots.size() > 1 and _rng.randf() < TEDDY_CHANCE:
		return "teddy"
	var pool := POOL.filter(func(id): return not owned.has(id))
	if pool.is_empty():
		pool = POOL
	return pool[_rng.randi() % pool.size()]


## Everyone runs this (online it comes from the host).
func start_spin(by: int, what: String, paid: int) -> void:
	buyer_id = by
	result = what
	state = "spin"
	t = 0.0
	uses += 1
	_swap_t = 0.0
	set_meta("paid", paid)
	Sfx.play_at("round_end", global_position + Vector3.UP, -6.0, 1.6)


func take(player: Node) -> void:
	if state != "ready":
		return
	player.give_weapon(result)
	Sfx.play("buy", -6.0, 1.3)
	_close()


func taken_by_other() -> void:
	if state == "ready":
		_close()


func _close() -> void:
	state = "closing"
	t = 0.0
	_set_shown("")


func _set_shown(id: String) -> void:
	if _shown_id == id:
		return
	for c in _show.get_children():
		if c != _teddy:
			c.queue_free()
	_teddy.visible = id == "teddy"
	_shown_id = id
	if id == "" or id == "teddy":
		return
	var gun: Node3D = (load(WeaponData.model_path(id)) as PackedScene).instantiate()
	_show.add_child(gun)
	gun.rotation_degrees.y = 90
	var aabb := _aabb(gun)
	var s := 0.95 / maxf(aabb.size.z, 0.2)
	gun.scale = Vector3.ONE * minf(s, 2.5)
	gun.position = -aabb.get_center() * gun.scale.x


func _aabb(n: Node3D) -> AABB:
	var box := AABB()
	var first := true
	for m in n.find_children("*", "MeshInstance3D", true, false):
		var b := (m as MeshInstance3D).get_aabb()
		box = b if first else box.merge(b)
		first = false
	return box


func _process(delta: float) -> void:
	t += delta
	var want_open := 0.0
	match state:
		"idle":
			_show.position.y = SEAM * SCALE
			_set_shown("")
		"spin":
			want_open = 1.0
			var k := clampf(t / SPIN_TIME, 0, 1)
			_show.position.y = SEAM * SCALE + 0.15 + k * 0.55
			_swap_t -= delta
			if _swap_t <= 0.0 and t < SPIN_TIME - 0.3:
				_swap_t = lerpf(0.07, 0.32, k * k)
				var pick: String = POOL[_rng.randi() % POOL.size()]
				_set_shown(pick)
				Sfx.play_at("points", global_position + Vector3.UP, -10.0, 1.4 + _rng.randf() * 0.4)
			if t >= SPIN_TIME - 0.3:
				_set_shown(result)
			if t >= SPIN_TIME:
				if result == "teddy":
					state = "teddy"
					t = 0.0
					Sfx.play_at("zombie_groan3", global_position + Vector3.UP, -2.0, 1.8)   # the box laughs at you
					if game and game.has_method("on_box_teddy"):
						game.on_box_teddy(buyer_id, int(get_meta("paid", COST)))
				else:
					state = "ready"
					t = 0.0
		"ready":
			want_open = 1.0
			_show.position.y = SEAM * SCALE + 0.7 - clampf(t / READY_TIME, 0, 1) * 0.6
			if t >= READY_TIME:
				_close()
		"closing":
			if t > 0.8:
				state = "idle"
		"teddy":
			want_open = 1.0
			# the box shakes, lifts off and spins away
			if t > 1.5:
				_root.position.y += delta * (2.0 + (t - 1.5) * 6.0)
				_root.rotation.y += delta * (t - 1.5) * 8.0
			else:
				_root.position.x = sin(t * 40.0) * 0.03
			if t > 3.2:
				state = "away"
				t = 0.0
				_root.visible = false
				_collider.process_mode = Node.PROCESS_MODE_DISABLED
				_set_shown("")
		"away":
			if t > 6.0 and (game == null or not game.has_method("box_relocate")):
				var nxt := (spot + 1 + _rng.randi() % maxi(spots.size() - 1, 1)) % spots.size()
				place(nxt)
				_collider.process_mode = Node.PROCESS_MODE_INHERIT
			elif t > 6.0 and game.has_method("box_relocate") and not has_meta("relocating"):
				set_meta("relocating", true)
				game.box_relocate()
	open = move_toward(open, want_open, delta * (2.5 if want_open > open else 3.5))
	var wob := sin(Time.get_ticks_msec() * 0.03) * 0.03 * (1.0 if state == "spin" else 0.0)
	_lid.rotation.x = -open * 1.95 + wob
	(_glow.material_override as StandardMaterial3D).albedo_color.a = open * 0.85
	_light.light_energy = 1.2 + open * 2.5
	_show.rotation.y = sin(Time.get_ticks_msec() * 0.002) * 0.25 if state == "ready" else 0.0
	_beam.visible = state != "away"


func relocated(i: int) -> void:
	remove_meta("relocating")
	place(i)
	_collider.process_mode = Node.PROCESS_MODE_INHERIT
