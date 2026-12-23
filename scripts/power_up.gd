class_name PowerUp
extends Node3D
## One power-up waiting to be picked up: a gold model floating and turning in a green glow.
## It only looks and sounds like one. PowerUps decides who gets it and when it's gone.

const HEIGHT := 0.95           # metres above the ground, about waist high
const BLINK := 8.0             # it blinks for its last seconds, faster and faster
const HALO_SIZE := 0.62

static var _gold: ShaderMaterial
static var _halo: ShaderMaterial

var kind := "ammo"
var left := 30.0               # seconds until it's gone

var _model: MeshInstance3D
var _glow: MeshInstance3D
var _light: OmniLight3D
var _hum: AudioStreamPlayer3D
var _age := 0.0
var _turn := randf() * TAU


static func gold() -> ShaderMaterial:
	if _gold == null:
		_gold = ShaderMaterial.new()
		_gold.shader = load("res://assets/power_ups/gold.gdshader")
		_gold.set_shader_parameter("scuffs", _noise(0.02))
		_halo = ShaderMaterial.new()
		_halo.shader = load("res://assets/power_ups/halo.gdshader")
		_halo.set_shader_parameter("wisps", _noise(0.012))
	return _gold


static func _noise(freq: float) -> NoiseTexture2D:
	var n := FastNoiseLite.new()
	n.frequency = freq
	var t := NoiseTexture2D.new()
	t.width = 256
	t.height = 256
	t.seamless = true
	t.noise = n
	return t


static func mesh_of(p_kind: String) -> Mesh:
	var scene: Node = (load("res://assets/power_ups/%s.glb" % p_kind) as PackedScene).instantiate()
	var found := scene.find_children("*", "MeshInstance3D", true, false)
	var m: Mesh = (found[0] as MeshInstance3D).mesh
	scene.free()
	return m


func _ready() -> void:
	_model = MeshInstance3D.new()
	_model.mesh = mesh_of(kind)
	_model.material_override = gold()
	_model.position.y = HEIGHT
	add_child(_model)
	_glow = MeshInstance3D.new()
	var quad := QuadMesh.new()
	quad.size = Vector2(2, 2)
	_glow.mesh = quad
	_glow.material_override = _halo
	_glow.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_glow.position.y = HEIGHT
	add_child(_glow)
	_light = OmniLight3D.new()
	_light.light_color = Color(0.4, 1.0, 0.2)
	_light.omni_range = 4.5
	_light.position.y = HEIGHT
	add_child(_light)
	_sparks()
	_hum = AudioStreamPlayer3D.new()
	_hum.stream = Sfx.streams["power_hum"].duplicate()
	_hum.stream.loop_mode = AudioStreamWAV.LOOP_FORWARD
	_hum.stream.loop_end = _hum.stream.data.size() / 2
	_hum.unit_size = 3.0
	_hum.max_distance = 22.0
	_hum.position.y = HEIGHT
	add_child(_hum)
	_hum.play()
	Sfx.play_at("power_drop", global_position + Vector3.UP * HEIGHT, 0.0)
	_process(0.0)


func _sparks() -> void:
	var p := CPUParticles3D.new()
	p.amount = 14
	p.lifetime = 1.3
	p.mesh = QuadMesh.new()
	(p.mesh as QuadMesh).size = Vector2(0.035, 0.035)
	p.material_override = FX.spark_material()
	p.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
	p.emission_sphere_radius = 0.34
	p.direction = Vector3.UP
	p.spread = 20.0
	p.gravity = Vector3(0, 0.5, 0)
	p.initial_velocity_min = 0.1
	p.initial_velocity_max = 0.45
	var g := Gradient.new()
	g.set_color(0, Color(0.7, 1.0, 0.3, 1))
	g.set_color(1, Color(0.2, 1.0, 0.1, 0))
	p.color_ramp = g
	p.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	p.position.y = HEIGHT
	add_child(p)


func _process(delta: float) -> void:
	_age += delta
	left -= delta
	# it doesn't turn evenly: it drifts, hangs for a moment and swings on, tipping as it goes
	_turn += delta * (1.7 + 1.5 * sin(_age * 1.9))
	var pop := 1.0 - pow(1.0 - clampf(_age / 0.35, 0, 1), 3.0)
	var b := Basis.from_euler(Vector3(sin(_age * 1.3) * 0.24, _turn, sin(_age * 0.9 + 1.0) * 0.16))
	_model.transform = Transform3D(b.scaled(Vector3.ONE * maxf(pop, 0.01)), Vector3(0, HEIGHT + sin(_age * 1.6) * 0.05, 0))
	var burst := 1.0 + 1.2 * exp(-_age * 5.0)       # bright as it appears
	_glow.scale = Vector3.ONE * HALO_SIZE * maxf(pop, 0.01) * burst
	var show_it := true
	if left < BLINK:
		var rate := lerpf(5.5, 1.6, clampf(left / BLINK, 0, 1))
		show_it = fmod(left * rate, 1.0) > 0.4
	_model.visible = show_it
	_glow.visible = show_it
	_light.light_energy = (1.5 + 0.25 * sin(_age * 7.0)) * burst * (1.0 if show_it else 0.15)
	_hum.volume_db = Sfx._vol(-8.0)
	if left <= 0.0:
		visible = false             # the host says when it's really gone


## Picked up: a burst of green light where it was.
func taken() -> void:
	var at := global_position + Vector3.UP * HEIGHT
	FX.power_burst(get_parent(), at)
	queue_free()
