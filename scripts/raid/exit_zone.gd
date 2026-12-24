class_name ExitZone
extends Node3D
## A way out of the city that's open this raid: green smoke you can see from far away.
## Stand in the ring until the countdown is over (RaidGame._watch_exits).

const RADIUS := 4.0
const HOLD := 8.0
const GREEN := Color(0.25, 0.95, 0.40)

var title := "Exit"


func _init(p_title: String) -> void:
	title = p_title


func _ready() -> void:
	var ring := MeshInstance3D.new()
	var t := TorusMesh.new()
	t.inner_radius = RADIUS - 0.07
	t.outer_radius = RADIUS
	t.rings = 48
	t.ring_segments = 6
	ring.mesh = t
	ring.position.y = 0.03
	ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var glow := StandardMaterial3D.new()
	glow.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	glow.albedo_color = GREEN
	ring.material_override = glow
	add_child(ring)
	var can := MeshInstance3D.new()          # the smoke grenade it comes out of
	var cm := CylinderMesh.new()
	cm.top_radius = 0.032
	cm.bottom_radius = 0.032
	cm.height = 0.14
	can.mesh = cm
	can.position.y = 0.033
	can.rotation = Vector3(PI / 2, 0.6, 0)
	var paint := StandardMaterial3D.new()
	paint.albedo_color = Color(0.16, 0.2, 0.17)
	paint.metallic = 0.6
	paint.roughness = 0.5
	can.material_override = paint
	add_child(can)
	var light := OmniLight3D.new()
	light.light_color = GREEN
	light.light_energy = 1.6
	light.omni_range = 9.0
	light.position.y = 1.2
	light.distance_fade_enabled = true
	light.distance_fade_begin = 70.0
	add_child(light)
	add_child(_smoke())


func _smoke() -> CPUParticles3D:
	var s := CPUParticles3D.new()
	s.amount = 42
	s.lifetime = 7.0
	s.preprocess = 7.0
	s.direction = Vector3(0.25, 1, 0.1)
	s.spread = 9.0
	s.initial_velocity_min = 1.3
	s.initial_velocity_max = 2.0
	s.gravity = Vector3(0.10, 0.02, 0.04)
	s.damping_min = 0.08
	s.damping_max = 0.16
	s.angle_max = 360.0
	s.angular_velocity_min = -14.0
	s.angular_velocity_max = 14.0
	s.scale_amount_min = 1.0
	s.scale_amount_max = 1.5
	var grow := Curve.new()
	grow.max_value = 4.0
	grow.add_point(Vector2(0, 0.25))
	grow.add_point(Vector2(0.4, 1.7))
	grow.add_point(Vector2(1, 3.4))
	s.scale_amount_curve = grow
	var fade := Gradient.new()
	fade.set_color(0, Color(0.30, 0.95, 0.42, 0.55))
	fade.set_color(1, Color(0.45, 0.80, 0.52, 0.0))
	fade.add_point(0.35, Color(0.34, 0.85, 0.45, 0.34))
	s.color_ramp = fade
	var quad := QuadMesh.new()
	quad.size = Vector2.ONE
	var m := StandardMaterial3D.new()
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	m.vertex_color_use_as_albedo = true
	m.albedo_texture = _puff()
	m.roughness = 1.0
	m.emission_enabled = true               # so it can be seen at night
	m.emission = Color(0.05, 0.22, 0.08)
	m.proximity_fade_enabled = true
	m.proximity_fade_distance = 0.6
	quad.material = m
	s.mesh = quad
	s.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	s.visibility_aabb = AABB(Vector3(-6, 0, -6), Vector3(16, 16, 14))
	return s


static var _puff_tex: Texture2D

## A soft lump of smoke: round, with cloudy edges.
static func _puff() -> Texture2D:
	if _puff_tex:
		return _puff_tex
	var n := FastNoiseLite.new()
	n.seed = 7
	n.frequency = 0.028
	n.fractal_octaves = 4
	var img := Image.create(96, 96, true, Image.FORMAT_RGBA8)
	for y in 96:
		for x in 96:
			var r := Vector2(x - 47.5, y - 47.5).length() / 47.5
			var v := n.get_noise_2d(x, y)
			var a := clampf((1.0 - r) * 1.7 + v * 0.9 - 0.12, 0.0, 1.0) * smoothstep(1.0, 0.72, r)
			var c := clampf(0.78 + v * 0.45, 0.0, 1.0)
			img.set_pixel(x, y, Color(c, c, c, a))
	img.generate_mipmaps()
	_puff_tex = ImageTexture.create_from_image(img)
	return _puff_tex
