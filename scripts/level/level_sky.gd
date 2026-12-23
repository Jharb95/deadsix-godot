class_name LevelSky
## The skies you can pick in the level builder, and the light that goes with each.
##
##   top, low   color straight up and at the horizon
##   fog, thick color and thickness of the fog
##   sun, power color and strength of the light that casts shadows; angle = where it comes from.
##              The sun or moon you see is always in that same direction
##   fill, ambient  color and strength of the light in the shadows
##   body       "sun", "moon", "eclipse" or "none"; size = how big it looks
##   clouds     [how much of the sky, dark side, light side]
##   stars      how bright
##   weather    turned on with this sky (you can change it after)

const LIST := {
	"sunset": {"name": "Sunset", "top": Color(0.17, 0.24, 0.42), "low": Color(0.98, 0.56, 0.3), "fog": Color(0.8, 0.52, 0.38),
		"sun": Color(1.0, 0.68, 0.42), "power": 1.7, "angle": Vector3(-17, -140, 0), "fill": Color(0.62, 0.58, 0.68), "ambient": 0.75, "thick": 0.0016,
		"body": "sun", "size": 0.04, "glow": Color(1.0, 0.5, 0.2), "haze": 0.8, "clouds": [0.62, Color(0.3, 0.2, 0.27), Color(1.0, 0.55, 0.35)]},
	"day": {"name": "Daytime", "top": Color(0.13, 0.32, 0.68), "low": Color(0.66, 0.78, 0.9), "fog": Color(0.66, 0.76, 0.86),
		"sun": Color(1.0, 0.95, 0.86), "power": 1.8, "angle": Vector3(-48, -150, 0), "fill": Color(0.65, 0.75, 0.9), "ambient": 0.8, "thick": 0.0007,
		"body": "sun", "size": 0.03, "glow": Color(1.0, 0.95, 0.85), "haze": 0.35, "clouds": [0.55, Color(0.55, 0.6, 0.68), Color(1.0, 1.0, 1.0)]},
	"fog": {"name": "Foggy morning", "top": Color(0.45, 0.49, 0.53), "low": Color(0.62, 0.64, 0.65), "fog": Color(0.56, 0.59, 0.61),
		"sun": Color(0.95, 0.95, 0.95), "power": 0.6, "angle": Vector3(-30, -160, 0), "fill": Color(0.7, 0.75, 0.8), "ambient": 0.8, "thick": 0.02,
		"body": "sun", "size": 0.035, "glow": Color(0.9, 0.9, 0.88), "haze": 0.3, "clouds": [0.9, Color(0.42, 0.45, 0.49), Color(0.62, 0.64, 0.66)]},
	"storm": {"name": "Thunderstorm", "top": Color(0.05, 0.06, 0.08), "low": Color(0.2, 0.23, 0.27), "fog": Color(0.15, 0.18, 0.21),
		"sun": Color(0.65, 0.75, 0.9), "power": 0.45, "angle": Vector3(-55, 160, 0), "fill": Color(0.45, 0.53, 0.65), "ambient": 0.6, "thick": 0.009,
		"body": "none", "clouds": [1.0, Color(0.035, 0.042, 0.055), Color(0.25, 0.28, 0.33)], "weather": "storm"},
	"night": {"name": "Full moon", "top": Color(0.012, 0.02, 0.055), "low": Color(0.07, 0.1, 0.19), "fog": Color(0.05, 0.07, 0.13),
		"sun": Color(0.6, 0.72, 1.0), "power": 0.65, "angle": Vector3(-27, 162, 0), "fill": Color(0.35, 0.45, 0.75), "ambient": 0.5, "thick": 0.006,
		"body": "moon", "size": 0.062, "color": Color(0.93, 0.94, 1.0), "glow": Color(0.4, 0.5, 0.8), "haze": 0.35, "stars": 1.0,
		"clouds": [0.42, Color(0.02, 0.028, 0.055), Color(0.16, 0.2, 0.32)]},
	"dark": {"name": "Dark moon", "top": Color(0.004, 0.006, 0.016), "low": Color(0.022, 0.03, 0.06), "fog": Color(0.016, 0.022, 0.042),
		"sun": Color(0.5, 0.62, 1.0), "power": 0.2, "angle": Vector3(-30, 165, 0), "fill": Color(0.3, 0.4, 0.7), "ambient": 0.36, "thick": 0.012,
		"body": "moon", "size": 0.055, "color": Color(0.8, 0.86, 1.0), "glow": Color(0.2, 0.27, 0.5), "haze": 0.22, "phase": Vector3(0.95, 0.35, -0.38),
		"stars": 0.7, "clouds": [0.6, Color(0.006, 0.008, 0.016), Color(0.045, 0.055, 0.1)]},
	"starry": {"name": "Starry night", "top": Color(0.008, 0.014, 0.045), "low": Color(0.06, 0.1, 0.17), "fog": Color(0.04, 0.065, 0.11),
		"sun": Color(0.55, 0.68, 1.0), "power": 0.4, "angle": Vector3(-60, 140, 0), "fill": Color(0.32, 0.45, 0.72), "ambient": 0.45, "thick": 0.004,
		"body": "none", "stars": 2.0, "clouds": [0.18, Color(0.015, 0.02, 0.04), Color(0.06, 0.08, 0.14)]},
	"blood": {"name": "Blood moon", "top": Color(0.022, 0.008, 0.016), "low": Color(0.2, 0.045, 0.035), "fog": Color(0.2, 0.035, 0.03),
		"sun": Color(1.0, 0.42, 0.3), "power": 0.8, "angle": Vector3(-25, 165, 0), "fill": Color(0.62, 0.36, 0.38), "ambient": 0.85, "thick": 0.009,
		"body": "moon", "size": 0.1, "color": Color(1.0, 0.2, 0.09), "glow": Color(0.7, 0.12, 0.05), "haze": 0.3, "stars": 0.5,
		"clouds": [0.5, Color(0.05, 0.008, 0.012), Color(0.34, 0.06, 0.045)]},
	"eclipse": {"name": "Eclipse", "top": Color(0.02, 0.03, 0.07), "low": Color(0.55, 0.27, 0.13), "fog": Color(0.24, 0.14, 0.1),
		"sun": Color(0.85, 0.85, 1.0), "power": 0.55, "angle": Vector3(-29, 168, 0), "fill": Color(0.45, 0.45, 0.62), "ambient": 0.5, "thick": 0.006,
		"body": "eclipse", "size": 0.07, "color": Color(1.0, 0.93, 0.85), "glow": Color(0.5, 0.45, 0.5), "haze": 0.3, "stars": 0.6,
		"clouds": [0.36, Color(0.05, 0.04, 0.06), Color(0.3, 0.2, 0.17)]},
}

static var _noise: ImageTexture


static func environment(id: String) -> Environment:
	var s: Dictionary = LIST[id]
	var env: Environment = load("res://maps/downtown_env.tres").duplicate()
	var m := ShaderMaterial.new()
	m.shader = load("res://scripts/level/level_sky.gdshader")
	var body: String = s["body"]
	var set_all := {
		"above": s["top"], "level": s["low"], "below": (s["fog"] as Color).darkened(0.35),
		"haze": s.get("glow", Color.BLACK), "haze_power": s.get("haze", 0.0),
		"body": ["sun", "moon", "eclipse", "none"].find(body), "body_dir": Basis.from_euler(_radians(s["angle"])).z,
		"body_size": s.get("size", 0.05), "body_color": s.get("color", s["sun"]), "body_power": 1.0 if body != "moon" else 0.95,
		"moon_light": s.get("phase", Vector3(0.3, 0.2, 0.9)), "stars": s.get("stars", 0.0),
		"cover": s["clouds"][0], "cloud_dark": s["clouds"][1], "cloud_lit": s["clouds"][2], "noise": _cloud_noise(),
	}
	for k in set_all:
		m.set_shader_parameter(k, set_all[k])
	env.sky = Sky.new()
	env.sky.sky_material = m
	env.sky.process_mode = Sky.PROCESS_MODE_QUALITY      # the light from the sky is worked out once
	env.sky.radiance_size = Sky.RADIANCE_SIZE_128
	env.background_mode = Environment.BG_SKY
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = s["fill"]
	env.ambient_light_energy = s["ambient"]
	env.fog_light_color = s["fog"]
	env.fog_density = s["thick"]
	env.fog_sky_affect = 0.85 if id == "fog" else 0.0
	env.volumetric_fog_sky_affect = 0.0
	env.volumetric_fog_density = minf(s["thick"], 0.008)
	env.volumetric_fog_albedo = s["fog"]
	# the gun in your hands reflects these (gun_lighting.gd)
	env.set_meta("sky_colors", [s["top"], s["low"], (s["fog"] as Color).darkened(0.6)])
	return env


static func sun(id: String) -> DirectionalLight3D:
	var s: Dictionary = LIST[id]
	var l := DirectionalLight3D.new()
	l.name = "Sun"
	l.light_color = s["sun"]
	l.light_energy = s["power"]
	l.shadow_enabled = true
	l.shadow_bias = 0.04
	l.directional_shadow_max_distance = 110.0
	l.rotation_degrees = s["angle"]
	return l


## Dark enough that windows have their lights on.
static func is_dark(id: String) -> bool:
	return LIST[id]["power"] < 1.0 and id != "fog"


static func _radians(deg: Vector3) -> Vector3:
	return Vector3(deg_to_rad(deg.x), deg_to_rad(deg.y), deg_to_rad(deg.z))


## Soft cloudy noise that repeats without a seam. Made once.
static func _cloud_noise() -> ImageTexture:
	if _noise == null:
		var n := FastNoiseLite.new()
		n.seed = 11
		n.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
		n.frequency = 0.012
		n.fractal_octaves = 5
		n.fractal_gain = 0.52
		var img := n.get_seamless_image(512, 512)
		img.generate_mipmaps()
		_noise = ImageTexture.create_from_image(img)
	return _noise
