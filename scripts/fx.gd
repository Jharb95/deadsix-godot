class_name FX
## Little visual effects: muzzle flash, tracers, sparks, bullet holes, blood, dirt.
## Textures are drawn in code the first time they're needed.

static var _flash_mat: StandardMaterial3D
static var _tracer_mat: StandardMaterial3D
static var _spark_mat: StandardMaterial3D
static var _blood_mat: StandardMaterial3D
static var _dirt_mat: StandardMaterial3D
static var _hole_tex: Texture2D
static var _blood_tex: Array[Texture2D] = []
static var _decals: Array[Node] = []
const MAX_DECALS := 80


# ---------------------------------------------------------------- textures
static func _radial(size: int, f: Callable) -> ImageTexture:
	var img := Image.create(size, size, false, Image.FORMAT_RGBA8)
	for y in size:
		for x in size:
			var u := (x + 0.5) / size * 2.0 - 1.0
			var v := (y + 0.5) / size * 2.0 - 1.0
			img.set_pixel(x, y, f.call(u, v))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)


static func flash_material() -> StandardMaterial3D:
	if _flash_mat:
		return _flash_mat
	var tex := _radial(64, func(u: float, v: float) -> Color:
		var r := sqrt(u * u + v * v)
		var a := atan2(v, u)
		var star := pow(absf(cos(a * 3.0)), 8.0) * (1.0 - r)
		var core := clampf(1.0 - r * 2.2, 0, 1)
		var i := clampf(core + star * 1.5, 0, 1)
		return Color(1.0, 0.85 * i + 0.15, 0.45 * i, i))
	_flash_mat = StandardMaterial3D.new()
	_flash_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_flash_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_flash_mat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	_flash_mat.albedo_texture = tex
	_flash_mat.albedo_color = Color(1, 0.9, 0.7)
	_flash_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	return _flash_mat


static func _simple_mat(color: Color, additive := false) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.albedo_color = color
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	if additive:
		m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	m.vertex_color_use_as_albedo = true
	m.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	m.albedo_texture = _soft_dot()
	return m


static var _dot: Texture2D
static func _soft_dot() -> Texture2D:
	if _dot == null:
		_dot = _radial(32, func(u: float, v: float) -> Color:
			var r := sqrt(u * u + v * v)
			var a := clampf(1.0 - r, 0, 1)
			return Color(1, 1, 1, a * a))
	return _dot


static func _hole() -> Texture2D:
	if _hole_tex:
		return _hole_tex
	_hole_tex = _radial(32, func(u: float, v: float) -> Color:
		var r := sqrt(u * u + v * v)
		if r < 0.35:
			return Color(0.02, 0.02, 0.02, 0.95)
		var a := clampf((1.0 - r) / 0.65, 0, 1) * 0.55
		return Color(0.08, 0.07, 0.06, a * a))
	return _hole_tex


static func _blood_texture() -> Texture2D:
	if _blood_tex.is_empty():
		for k in 3:
			var seed := k * 17.3
			_blood_tex.append(_radial(64, func(u: float, v: float) -> Color:
				var a := atan2(v, u)
				var r := sqrt(u * u + v * v)
				var edge := 0.55 + 0.18 * sin(a * 5.0 + seed) + 0.12 * sin(a * 11.0 + seed * 2.0) + 0.08 * sin(a * 23.0 + seed)
				var blob := clampf((edge - r) * 6.0, 0, 1)
				# little droplets around the edge
				var dx := u - cos(seed + floor(a * 2.0)) * 0.8
				var dy := v - sin(seed + floor(a * 2.0)) * 0.8
				var drop := clampf((0.1 - sqrt(dx * dx + dy * dy)) * 20.0, 0, 1)
				var al := maxf(blob, drop)
				return Color(0.35 - r * 0.1, 0.01, 0.01, al * 0.9)))
	return _blood_tex[randi() % _blood_tex.size()]


# ---------------------------------------------------------------- effects
static func tracer(parent: Node, from: Vector3, to: Vector3) -> void:
	if parent == null or from.distance_to(to) < 1.5:
		return
	if _tracer_mat == null:
		_tracer_mat = StandardMaterial3D.new()
		_tracer_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		_tracer_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_tracer_mat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
		_tracer_mat.albedo_color = Color(1.0, 0.8, 0.45, 0.55)
	var start := from.lerp(to, 0.08)
	var len := start.distance_to(to)
	var m := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(0.012, 0.012, len)
	m.mesh = box
	m.material_override = _tracer_mat
	m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(m)
	m.look_at_from_position(start.lerp(to, 0.5), to, Vector3.UP if absf((to - start).normalized().y) < 0.99 else Vector3.RIGHT)
	var tw := m.create_tween()
	tw.tween_property(m, "scale", Vector3(0.3, 0.3, 1.0), 0.06)
	tw.tween_callback(m.queue_free)


static func _burst(parent: Node, pos: Vector3, normal: Vector3, mat: Material, amount: int, speed: float,
		size: float, colors: Gradient, gravity := 9.8, life := 0.45) -> void:
	var p := CPUParticles3D.new()
	p.one_shot = true
	p.emitting = false
	p.amount = amount
	p.lifetime = life
	p.explosiveness = 1.0
	var q := QuadMesh.new()
	q.size = Vector2(size, size)
	p.mesh = q
	p.material_override = mat
	p.direction = normal
	p.spread = 35.0
	p.initial_velocity_min = speed * 0.4
	p.initial_velocity_max = speed
	p.gravity = Vector3(0, -gravity, 0)
	p.scale_amount_min = 0.4
	p.scale_amount_max = 1.0
	p.color_ramp = colors
	p.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(p)
	p.global_position = pos
	p.emitting = true
	p.get_tree().create_timer(life + 0.3).timeout.connect(p.queue_free)


static func impact(parent: Node, pos: Vector3, normal: Vector3) -> void:
	if parent == null:
		return
	if _spark_mat == null:
		_spark_mat = _simple_mat(Color.WHITE, true)
	var g := Gradient.new()
	g.set_color(0, Color(1, 0.9, 0.6, 1))
	g.set_color(1, Color(1, 0.4, 0.1, 0))
	_burst(parent, pos + normal * 0.02, normal, _spark_mat, 8, 5.0, 0.035, g, 9.8, 0.25)
	var dust := Gradient.new()
	dust.set_color(0, Color(0.55, 0.5, 0.45, 0.5))
	dust.set_color(1, Color(0.55, 0.5, 0.45, 0))
	if _dirt_mat == null:
		_dirt_mat = _simple_mat(Color.WHITE)
	_burst(parent, pos + normal * 0.03, normal, _dirt_mat, 4, 1.2, 0.18, dust, 0.5, 0.6)
	_decal(parent, pos, normal, _hole(), 0.07, 25.0)


## A shower of sparks, for the Temper Press.
static func sparks(parent: Node, pos: Vector3, normal: Vector3) -> void:
	if parent == null:
		return
	if _spark_mat == null:
		_spark_mat = _simple_mat(Color.WHITE, true)
	var g := Gradient.new()
	g.set_color(0, Color(1, 0.85, 0.5, 1))
	g.set_color(1, Color(1, 0.3, 0.05, 0))
	_burst(parent, pos, normal, _spark_mat, 40, 4.5, 0.03, g, 9.8, 0.6)


static func blood(parent: Node, pos: Vector3, dir: Vector3, big := false) -> void:
	if parent == null:
		return
	if _blood_mat == null:
		_blood_mat = _simple_mat(Color.WHITE)
	var g := Gradient.new()
	g.set_color(0, Color(0.55, 0.02, 0.02, 1))
	g.set_color(1, Color(0.3, 0.0, 0.0, 0))
	_burst(parent, pos, (dir + Vector3.UP * 0.3).normalized(), _blood_mat, 22 if big else 12, 3.5 if big else 2.4, 0.06 if big else 0.045, g, 9.8, 0.6)
	# splat on the ground (or the wall behind)
	var space := (parent as Node3D).get_world_3d().direct_space_state if parent is Node3D else null
	if space == null:
		return
	var q := PhysicsRayQueryParameters3D.create(pos, pos + (dir * 1.5 + Vector3.DOWN * 2.5), 1)
	var hit := space.intersect_ray(q)
	if not hit.is_empty():
		_decal(parent, hit.position, hit.normal, _blood_texture(), randf_range(0.5, 0.9) * (1.6 if big else 1.0), 30.0)


static func dirt(parent: Node, pos: Vector3) -> void:
	if parent == null:
		return
	if _dirt_mat == null:
		_dirt_mat = _simple_mat(Color.WHITE)
	var g := Gradient.new()
	g.set_color(0, Color(0.28, 0.22, 0.16, 0.9))
	g.set_color(1, Color(0.28, 0.22, 0.16, 0))
	_burst(parent, pos + Vector3.UP * 0.05, Vector3.UP, _dirt_mat, 26, 3.2, 0.16, g, 7.0, 0.9)


static var _crack_tex: Texture2D


## Broken ground: cracks running out from the middle.
static func _cracks() -> Texture2D:
	if _crack_tex:
		return _crack_tex
	var rays := []
	for i in 13:
		rays.append([i * TAU / 13.0 + sin(i * 5.1) * 0.2, 0.55 + 0.4 * absf(sin(i * 2.7)), i * 1.7])
	_crack_tex = _radial(128, func(u: float, v: float) -> Color:
		var r := sqrt(u * u + v * v)
		var a := 0.0
		for ray in rays:
			var off := absf(wrapf(atan2(v, u) - ray[0] - 0.16 * sin(r * 13.0 + ray[2]) - 0.07 * sin(r * 31.0 + ray[2]), -PI, PI)) * r
			a = maxf(a, (1.0 - smoothstep(0.0, 0.028 * (1.1 - r), off)) * (1.0 - smoothstep(float(ray[1]) - 0.15, ray[1], r)))
		a = maxf(a, (1.0 - smoothstep(0.05, 0.24, r)) * 0.7)
		return Color(0.02, 0.018, 0.016, a * 0.85))
	return _crack_tex


## Something enormous hits the ground: cracks, lumps flying up in a ring and a low cloud of dust.
static func ground_hit(parent: Node, pos: Vector3, reach: float) -> void:
	if parent == null:
		return
	if _dirt_mat == null:
		_dirt_mat = _simple_mat(Color.WHITE)
	var space := (parent as Node3D).get_world_3d().direct_space_state
	var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(pos + Vector3.UP, pos + Vector3.DOWN * 2.0, 1))
	if not hit.is_empty():
		pos = hit.position
		_decal(parent, pos, hit.normal, _cracks(), reach * 0.9, 25.0)
	var lumps := Gradient.new()
	lumps.set_color(0, Color(0.17, 0.15, 0.13, 1))
	lumps.set_color(1, Color(0.17, 0.15, 0.13, 0))
	_burst(parent, pos + Vector3.UP * 0.1, Vector3.UP, _dirt_mat, 40, 6.5, 0.11, lumps, 12.0, 1.1)
	# the dust rolls outwards along the ground
	var p := CPUParticles3D.new()
	p.one_shot = true
	p.emitting = false
	p.amount = 34
	p.lifetime = 1.0
	p.explosiveness = 1.0
	var q := QuadMesh.new()
	q.size = Vector2.ONE * 1.3
	p.mesh = q
	p.material_override = _dust()
	p.direction = Vector3.RIGHT
	p.spread = 180.0
	p.flatness = 0.94
	p.initial_velocity_min = reach * 0.9
	p.initial_velocity_max = reach * 1.7
	p.damping_min = reach * 1.2
	p.damping_max = reach * 1.6
	p.gravity = Vector3(0, 0.5, 0)
	p.scale_amount_min = 0.6
	p.scale_amount_max = 1.5
	var g := Gradient.new()
	g.set_color(0, Color(0.42, 0.38, 0.33, 0.42))
	g.set_color(1, Color(0.42, 0.38, 0.33, 0.0))
	p.color_ramp = g
	p.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(p)
	p.global_position = pos + Vector3.UP * 0.3
	p.emitting = true
	p.get_tree().create_timer(1.4).timeout.connect(p.queue_free)


static func _dust() -> StandardMaterial3D:
	if _dust_mat == null:
		_dust_mat = _simple_mat(Color.WHITE)
		_dust_mat.albedo_texture = _soft_dot()
	return _dust_mat


static var _dust_mat: StandardMaterial3D


static func _decal(parent: Node, pos: Vector3, normal: Vector3, tex: Texture2D, size: float, life: float) -> void:
	var d := Decal.new()
	d.texture_albedo = tex
	d.size = Vector3(size, 0.12, size)
	d.cull_mask = 1 | LevelPieces.ROOF_LAYER
	d.upper_fade = 0.2
	d.lower_fade = 0.2
	parent.add_child(d)
	d.global_position = pos
	# a Decal projects along its -Y axis, so point +Y out of the surface
	var up := normal.normalized()
	var side := up.cross(Vector3.FORWARD if absf(up.dot(Vector3.FORWARD)) < 0.9 else Vector3.RIGHT).normalized()
	d.global_basis = Basis(side, up, side.cross(up)).rotated(up, randf() * TAU)
	# forget splats that are already gone (e.g. the map they were on was unloaded)
	_decals = _decals.filter(func(o): return is_instance_valid(o))
	_decals.append(d)
	while _decals.size() > MAX_DECALS:
		var old: Variant = _decals.pop_front()
		if is_instance_valid(old):
			(old as Node).queue_free()
	var tw := d.create_tween()
	tw.tween_interval(life)
	tw.tween_property(d, "modulate:a", 0.0, 2.0)
	tw.tween_callback(func():
		_decals.erase(d)
		d.queue_free())


## The glowing dots power-ups give off.
static func spark_material() -> StandardMaterial3D:
	if _spark_mat == null:
		_spark_mat = _simple_mat(Color.WHITE, true)
	return _spark_mat


## A power-up being picked up: green light bursting out of it.
static func power_burst(parent: Node, pos: Vector3) -> void:
	var g := Gradient.new()
	g.set_color(0, Color(0.85, 1.0, 0.5, 1))
	g.set_color(1, Color(0.15, 0.9, 0.05, 0))
	_burst(parent, pos, Vector3.UP, spark_material(), 34, 5.0, 0.06, g, 4.0, 0.8)
	_burst(parent, pos, Vector3.UP, spark_material(), 9, 1.0, 1.5, g, 0.0, 0.35)
	_light_pulse(parent, pos, Color(0.5, 1.0, 0.25), 6.0, 9.0, 0.6)


## The nuke: a wave of light rolling over the ground from where it was picked up.
static func blast(parent: Node, pos: Vector3, reach: float, secs: float) -> void:
	var m := MeshInstance3D.new()
	var quad := PlaneMesh.new()
	quad.size = Vector2.ONE * 2.0
	m.mesh = quad
	var mat := ShaderMaterial.new()
	mat.shader = load("res://assets/power_ups/blast.gdshader")
	m.material_override = mat
	m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(m)
	m.global_position = pos + Vector3.UP * 0.25
	var tw := m.create_tween().set_parallel()
	tw.tween_property(m, "scale", Vector3(reach, 1.0, reach), secs).from(Vector3(0.5, 1.0, 0.5))
	tw.tween_method(func(v: float): mat.set_shader_parameter("life", v), 0.0, 1.0, secs)
	tw.chain().tween_callback(m.queue_free)
	_light_pulse(parent, pos + Vector3.UP * 2.0, Color(1.0, 0.75, 0.35), 14.0, 30.0, 1.4)


static func _light_pulse(parent: Node, pos: Vector3, color: Color, energy: float, reach: float, secs: float) -> void:
	var l := OmniLight3D.new()
	l.light_color = color
	l.light_energy = energy
	l.omni_range = reach
	parent.add_child(l)
	l.global_position = pos
	var tw := l.create_tween()
	tw.tween_property(l, "light_energy", 0.0, secs).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUAD)
	tw.tween_callback(l.queue_free)


## Called when a new game starts: the old map's bullet holes and blood are gone.
static func reset() -> void:
	_decals.clear()
