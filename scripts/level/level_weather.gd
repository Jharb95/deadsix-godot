class_name LevelWeather
extends Node3D
## What the weather does in a map from the level builder: lightning and thunder, rain, snow,
## or embers. It follows whoever is looking and never changes how the game plays.

const LIST := {"none": "No weather", "lightning": "Distant lightning", "rain": "Rain", "storm": "Rain and lightning",
	"snow": "Snow", "embers": "Embers and ash"}

const EVERY := Vector2(5.0, 13.0)      # seconds between lightning strikes
const CLOUD_SPEED := 0.0016

var kind := "none"
var sun: DirectionalLight3D
var env: Environment
var half := 24.0                       # half the size of the map

var _drift := 0.0
var _next := 3.0
var _flash_t := -1.0                   # seconds since the strike (below 0 = none)
var _flicks: Array[Vector2] = []       # each flicker: when, how bright
var _dir := Vector3.FORWARD
var _bolt: MeshInstance3D
var _thunder_t := -1.0
var _far := 0.5                        # 0 = close, 1 = far away
var _sun_power := 1.0
var _sun_color := Color.WHITE
var _ambient := 1.0
var _drops: GPUParticles3D
var _shelter: GPUParticlesCollisionHeightField3D
var _rain: AudioStreamPlayer
var _roof_t := 0.0

static var _bolt_mat: StandardMaterial3D


func _init(p_kind: String, p_sun: DirectionalLight3D, p_env: Environment, size: float) -> void:
	kind = p_kind
	sun = p_sun
	env = p_env
	half = size / 2.0
	name = "Weather"


func _ready() -> void:
	_sun_power = sun.light_energy
	_sun_color = sun.light_color
	_ambient = env.ambient_light_energy
	if kind in ["rain", "storm", "snow", "embers"]:
		_make_drops()
	if kind in ["rain", "storm"]:
		_rain = AudioStreamPlayer.new()
		var s: AudioStreamWAV = Sfx.streams["ambience_rain"].duplicate()
		s.loop_mode = AudioStreamWAV.LOOP_FORWARD
		s.loop_end = int(s.get_length() * s.mix_rate)
		_rain.stream = s
		_rain.volume_db = -60.0
		add_child(_rain)
		_rain.play()


func _exit_tree() -> void:
	RenderingServer.global_shader_parameter_set("sky_flash", Vector4(0, 1, 0, 0))


func _process(delta: float) -> void:
	_drift = fmod(_drift + delta * CLOUD_SPEED * (2.5 if kind == "storm" else 1.0), 50.0)     # 50: every layer of clouds is back where it began
	RenderingServer.global_shader_parameter_set("sky_drift", _drift)
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return
	if _drops:
		_drops.global_position = cam.global_position + Vector3.UP * (0.0 if kind == "embers" else 9.0)
		# only moved now and then, because it has to look at the roofs again every time
		var at := cam.global_position.snappedf(8.0)
		if _shelter and _shelter.global_position != at:
			_shelter.global_position = at
	if _rain:
		_roof_t -= delta
		if _roof_t <= 0.0:
			_roof_t = 0.25
			var up := PhysicsRayQueryParameters3D.create(cam.global_position, cam.global_position + Vector3.UP * 40.0, 1)
			set_meta("inside", not get_world_3d().direct_space_state.intersect_ray(up).is_empty())
		var quiet: bool = get_meta("inside", false)
		_rain.volume_db = move_toward(maxf(_rain.volume_db, -40.0), (-24.0 if quiet else -13.0) + linear_to_db(maxf(Settings.sfx_volume, 0.001)), delta * 30.0)
	if kind in ["lightning", "storm"]:
		_lightning(delta, cam)


# ---------------------------------------------------------------- lightning
func _lightning(delta: float, cam: Camera3D) -> void:
	_next -= delta
	if _next <= 0.0:
		_next = randf_range(EVERY.x, EVERY.y)
		strike(cam)
	if _flash_t >= 0.0:
		_flash_t += delta
		var b := 0.0
		for f in _flicks:
			if _flash_t >= f.x:
				b = maxf(b, f.y * exp(-(_flash_t - f.x) * 13.0))
		_light(b)
		if _bolt:
			_bolt.visible = b > 0.22
		if _flash_t > 0.9:
			_flash_t = -1.0
			_light(0.0)
			if _bolt:
				_bolt.queue_free()
				_bolt = null
	if _thunder_t >= 0.0:
		_thunder_t -= delta
		if _thunder_t < 0.0:
			Sfx.play("thunder1" if _far < 0.3 else "thunder%d" % randi_range(2, 3), lerpf(-5.0, -15.0, _far), randf_range(0.88, 1.08))


func _light(b: float) -> void:
	RenderingServer.global_shader_parameter_set("sky_flash", Vector4(_dir.x, _dir.y, _dir.z, b))
	var near := 1.0 - _far * 0.6
	sun.light_energy = _sun_power + b * 1.5 * near
	sun.light_color = _sun_color.lerp(Color(0.75, 0.84, 1.0), minf(b, 1.0) * 0.8)
	env.ambient_light_energy = _ambient + b * 0.35 * near


## One strike. Sometimes a bolt, sometimes only a glow inside the clouds.
func strike(cam: Camera3D, bolt := randf() < 0.7, angle := randf() * TAU) -> void:
	_far = randf()
	_dir = Vector3(sin(angle), randf_range(0.25, 0.5), cos(angle)).normalized()
	_flash_t = 0.0
	_flicks = [Vector2(0.0, 1.0)]
	var at := 0.0
	for i in randi_range(1, 3):
		at += randf_range(0.07, 0.17)
		_flicks.append(Vector2(at, randf_range(0.4, 0.95)))
	_thunder_t = 0.3 + _far * 3.0
	if _bolt:
		_bolt.queue_free()
		_bolt = null
	if bolt:
		var away := half + 45.0 + _far * 130.0
		_bolt = MeshInstance3D.new()
		_bolt.mesh = _bolt_mesh(away * 0.95)
		_bolt.material_override = _glow()
		_bolt.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(_bolt)
		var foot := cam.global_position + Vector3(sin(angle), 0, cos(angle)) * away
		_bolt.global_transform = Transform3D(Basis(Vector3.UP, angle + PI), Vector3(foot.x, -2.0, foot.z))


static func _glow() -> StandardMaterial3D:
	if _bolt_mat == null:
		_bolt_mat = StandardMaterial3D.new()
		_bolt_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		_bolt_mat.albedo_color = Color(0.8, 0.88, 1.0)
		_bolt_mat.emission_enabled = true
		_bolt_mat.emission = Color(0.65, 0.78, 1.0)
		_bolt_mat.emission_energy_multiplier = 7.0
		_bolt_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
		_bolt_mat.disable_fog = true
	return _bolt_mat


## A jagged ribbon from the clouds to the ground, with a few forks that don't reach it.
static func _bolt_mesh(height: float) -> ImmediateMesh:
	var im := ImmediateMesh.new()
	im.surface_begin(Mesh.PRIMITIVE_TRIANGLES)
	var main := _jag(Vector2(randf_range(-0.2, 0.2) * height, height), Vector2.ZERO, height * 0.16)
	_ribbon(im, main, height * 0.011, 0.7)
	for i in randi_range(2, 5):
		var k := randi_range(3, main.size() - 6)
		var side := (1.0 if randf() < 0.5 else -1.0) * randf_range(0.12, 0.3) * height
		var fork := _jag(main[k], main[k] + Vector2(side, -randf_range(0.15, 0.4) * main[k].y), height * 0.07)
		_ribbon(im, fork, height * 0.005, 0.1)
	im.surface_end()
	return im


static func _jag(a: Vector2, b: Vector2, wobble: float) -> PackedVector2Array:
	var pts := PackedVector2Array([a, b])
	for level in 5:
		var out := PackedVector2Array()
		for i in pts.size() - 1:
			var mid := (pts[i] + pts[i + 1]) / 2.0 + (pts[i + 1] - pts[i]).orthogonal().normalized() * randf_range(-wobble, wobble)
			out.append(pts[i])
			out.append(mid)
		out.append(pts[-1])
		pts = out
		wobble *= 0.52
	return pts


static func _ribbon(im: ImmediateMesh, pts: PackedVector2Array, wide: float, end: float) -> void:
	for i in pts.size() - 1:
		var w0 := wide * lerpf(1.0, end, float(i) / pts.size()) / 2.0
		var w1 := wide * lerpf(1.0, end, float(i + 1) / pts.size()) / 2.0
		var side := (pts[i + 1] - pts[i]).orthogonal().normalized()
		var q := [pts[i] - side * w0, pts[i] + side * w0, pts[i + 1] + side * w1, pts[i + 1] - side * w1]
		for k in [0, 1, 2, 0, 2, 3]:
			im.surface_add_vertex(Vector3(q[k].x, q[k].y, 0))


# ---------------------------------------------------------------- rain, snow, embers
func _make_drops() -> void:
	_drops = GPUParticles3D.new()
	var pm := ParticleProcessMaterial.new()
	pm.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
	var m := StandardMaterial3D.new()
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	var mesh: PrimitiveMesh
	match kind:
		"snow":
			_drops.amount = 2600
			_drops.lifetime = 7.0
			pm.emission_box_extents = Vector3(18, 2, 18)
			pm.direction = Vector3(0.25, -1, 0.1)
			pm.spread = 14.0
			pm.initial_velocity_min = 1.3
			pm.initial_velocity_max = 2.2
			pm.gravity = Vector3.ZERO
			pm.turbulence_enabled = true
			pm.turbulence_noise_strength = 0.6
			pm.turbulence_influence_min = 0.02
			pm.turbulence_influence_max = 0.06
			mesh = QuadMesh.new()
			mesh.size = Vector2(0.035, 0.035)
			m.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
			m.albedo_color = Color(0.92, 0.95, 1.0, 0.8)
		"embers":
			_drops.amount = 260
			_drops.lifetime = 6.0
			pm.emission_box_extents = Vector3(16, 4, 16)
			pm.direction = Vector3(0.4, 1, 0.2)
			pm.spread = 35.0
			pm.initial_velocity_min = 0.3
			pm.initial_velocity_max = 1.1
			pm.gravity = Vector3(0.12, 0.08, 0)
			pm.scale_min = 0.4
			pm.scale_max = 1.3
			pm.turbulence_enabled = true
			pm.turbulence_noise_strength = 1.2
			pm.turbulence_influence_min = 0.05
			pm.turbulence_influence_max = 0.15
			var fade := Gradient.new()
			fade.offsets = PackedFloat32Array([0.0, 0.15, 0.7, 1.0])
			fade.colors = PackedColorArray([Color(1, 0.5, 0.15, 0), Color(1, 0.5, 0.15, 1), Color(0.9, 0.2, 0.05, 0.9), Color(0.2, 0.2, 0.2, 0)])
			var ramp := GradientTexture1D.new()
			ramp.gradient = fade
			pm.color_ramp = ramp
			mesh = QuadMesh.new()
			mesh.size = Vector2(0.025, 0.025)
			m.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
			m.vertex_color_use_as_albedo = true
			m.albedo_color = Color(3.0, 3.0, 3.0)
		_:
			_drops.amount = 3200
			_drops.lifetime = 1.1
			pm.emission_box_extents = Vector3(15, 2, 15)
			pm.direction = Vector3(0.08, -1, 0.03)
			pm.spread = 1.5
			pm.initial_velocity_min = 15.0
			pm.initial_velocity_max = 19.0
			pm.gravity = Vector3.ZERO
			mesh = BoxMesh.new()
			mesh.size = Vector3(0.007, 0.5, 0.007)
			m.albedo_color = Color(0.72, 0.8, 0.9, 0.22)
			# drops right in front of your eyes would look like poles
			m.distance_fade_mode = BaseMaterial3D.DISTANCE_FADE_PIXEL_ALPHA
			m.distance_fade_min_distance = 0.8
			m.distance_fade_max_distance = 3.5
			_drops.transform_align = GPUParticles3D.TRANSFORM_ALIGN_Y_TO_VELOCITY
	mesh.material = m
	_drops.draw_pass_1 = mesh
	_drops.process_material = pm
	_drops.preprocess = _drops.lifetime
	_drops.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_drops.visibility_aabb = AABB(Vector3(-30, -30, -30), Vector3(60, 60, 60))
	add_child(_drops)
	if kind != "embers":
		# a picture of the map from above, so nothing falls through a roof
		pm.collision_mode = ParticleProcessMaterial.COLLISION_HIDE_ON_CONTACT
		_shelter = GPUParticlesCollisionHeightField3D.new()
		_shelter.size = Vector3(52, 90, 52)
		_shelter.resolution = GPUParticlesCollisionHeightField3D.RESOLUTION_512
		_shelter.update_mode = GPUParticlesCollisionHeightField3D.UPDATE_MODE_WHEN_MOVED
		_shelter.heightfield_mask = 1 | LevelPieces.ROOF_LAYER
		add_child(_shelter)
