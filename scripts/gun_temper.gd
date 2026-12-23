class_name GunTemper
## The look of a gun that has been through the Temper Press.
##
## Steel changes color when it's heated: straw gold first, then purple, then blue. Mk II is straw,
## Mk III is purple and blue. Mk IV is Damascus: layers of steel folded together, which show up as wavy
## lines like the rings in wood, heat-colored on the metal and blue on black on the grips and plastic.
## Everything is worked out from the shape of the gun, so it fits all of them and needs no pictures.
## Scratches, engravings and dirt stay visible underneath, and sights stay black so they don't distract.

static var _mats := {}
static var _shader: Shader
static var _colors: GradientTexture1D

## A strip of steel heated at one end, measured from a photo (Wikimedia Commons, "tempering colors").
const STRIP := [[0.00, Color8(126, 99, 75)], [0.15, Color8(173, 141, 104)], [0.28, Color8(213, 171, 104)], [0.42, Color8(238, 192, 111)],
	[0.50, Color8(234, 159, 106)], [0.56, Color8(207, 134, 130)], [0.62, Color8(150, 110, 190)], [0.68, Color8(96, 120, 214)],
	[0.76, Color8(62, 160, 226)], [0.88, Color8(90, 191, 216)], [1.00, Color8(105, 139, 143)]]


## Gives every part of the gun its new color. Level 0 leaves it as it is.
static func paint(model: Node3D, id: String, level: int) -> void:
	if level <= 0:
		return
	for m: MeshInstance3D in model.find_children("*", "MeshInstance3D", true, false):
		if m.name.begins_with("Lens") or m.name == "Rounds":
			continue
		var mat := _material(model, m, id, level)
		if mat:
			m.material_override = mat


static func _material(model: Node3D, m: MeshInstance3D, id: String, level: int) -> ShaderMaterial:
	var key := WeaponData.tag(id, level)
	if _mats.has(key):
		return _mats[key]
	var was := m.mesh.surface_get_material(0) as BaseMaterial3D
	if was == null or was.albedo_texture == null:
		return null
	if _shader == null:
		_shader = Shader.new()
		_shader.code = SHADER
		var g := Gradient.new()
		g.offsets = PackedFloat32Array(STRIP.map(func(s): return s[0]))
		g.colors = PackedColorArray(STRIP.map(func(s): return s[1]))
		_colors = GradientTexture1D.new()
		_colors.gradient = g
	var mat := ShaderMaterial.new()
	mat.shader = _shader
	mat.set_shader_parameter("albedo_tex", was.albedo_texture)
	mat.set_shader_parameter("tone", was.albedo_color)
	mat.set_shader_parameter("orm_tex", was.roughness_texture)
	mat.set_shader_parameter("normal_tex", was.normal_texture)
	mat.set_shader_parameter("colors", _colors)
	mat.set_shader_parameter("level", level)
	mat.set_shader_parameter("sight", _sight_from(model))
	_mats[key] = mat
	return mat


## The red dot or scope starts here, in meters above the middle of the gun: just under its glass.
static func _sight_from(model: Node3D) -> float:
	var lens := model.find_child("Lens", true, false) as MeshInstance3D
	if lens == null:
		return 10.0
	return GunSights.marker(model, "Lens").y + lens.get_aabb().position.y - 0.006


## A copy that can glow, for the gun lying in the press: set "heat" from 0 to 1.
static func glowing(model: Node3D, id: String, level: int) -> ShaderMaterial:
	var hot: ShaderMaterial = null
	for m: MeshInstance3D in model.find_children("*", "MeshInstance3D", true, false):
		if m.name.begins_with("Lens") or m.name == "Rounds":
			continue
		if hot == null:
			var mat := _material(model, m, id, level)
			if mat == null:
				return null
			hot = mat.duplicate()
		m.material_override = hot
	return hot


const SHADER := "
shader_type spatial;
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D orm_tex : hint_default_white, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D colors : source_color, repeat_disable;
uniform vec4 tone : source_color = vec4(1.0);
uniform int level = 1;
uniform float heat = 0.0;
uniform float sight = 10.0;      // everything above this height is the sight, which stays black
varying vec3 at;        // where on the gun, in meters

float hash(vec3 p) {
	p = fract(p * 0.3183099 + vec3(0.1, 0.2, 0.3));
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float noise(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
	return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void vertex() {
	at = VERTEX;
}

void fragment() {
	vec3 was = texture(albedo_tex, UV).rgb * tone.rgb;
	vec3 orm = texture(orm_tex, UV).rgb;
	float light = dot(was, vec3(0.3, 0.6, 0.1));
	float metal = smoothstep(0.08, 0.30, orm.b);
	metal *= 1.0 - step(sight, at.y);
	float detail = mix(0.30, 1.0, smoothstep(0.004, 0.034, light));      // engravings and dirt stay dark
	float facing = clamp(dot(normalize(NORMAL), VIEW), 0.0, 1.0);
	float cloud = noise(at * 16.0 + 7.0) * 0.65 + noise(at * 41.0) * 0.35;
	vec3 col = was;
	float rough = orm.g;
	float shiny = orm.b;
	if (level < 3) {
		// how hot this spot got: uneven, and a little more towards the muzzle
		float t = (level == 1 ? 0.33 : 0.60) + (cloud - 0.5) * (level == 1 ? 0.62 : 0.40) - at.z * 0.10 + (1.0 - facing) * 0.07;
		t = level == 1 ? clamp(t, 0.12, 0.57) : clamp(t, 0.48, 0.80);
		vec3 steel = pow(texture(colors, vec2(t, 0.5)).rgb, vec3(1.25)) * detail;
		col = mix(was, steel, metal * 0.92);
		rough = mix(rough, min(rough, 0.30), metal);
		shiny = mix(shiny, 1.0, metal * 0.9);
	} else {
		// folded layers, cut through: lines of equal height in a bumpy landscape
		vec3 p = at + vec3(noise(at * 30.0), noise(at * 30.0 + 31.0), noise(at * 30.0 + 57.0)) * 0.018;
		float h = noise(p * 21.0) * 15.0 + noise(p * 52.0 + 11.0) * 3.6 + p.y * 95.0 + p.z * 34.0;
		float w = fwidth(h);
		float wave = abs(fract(h) - 0.5) * 2.0;
		float line = smoothstep(0.62 - w, 0.62 + w, wave);
		line = mix(line, 0.36, smoothstep(0.45, 1.1, w));                 // too small to see: blend together
		float shift = clamp(cloud * 1.5 - 0.45 + (1.0 - facing) * 0.55, 0.0, 1.0);
		vec3 base = mix(vec3(0.02, 0.30, 0.42), vec3(0.05, 0.10, 0.62), smoothstep(0.0, 0.45, shift));
		base = mix(base, vec3(0.30, 0.07, 0.58), smoothstep(0.42, 0.95, shift));
		vec3 inlay = mix(vec3(0.95, 0.16, 0.03), vec3(0.90, 0.30, 0.10), cloud);
		vec3 steel = mix(base, inlay, line) * detail;
		vec3 soft = mix(vec3(0.007, 0.010, 0.014), mix(vec3(0.02, 0.24, 0.42), vec3(0.03, 0.42, 0.48), cloud), line) * mix(0.55, 1.0, detail);
		float plain = step(sight, at.y);
		col = mix(mix(soft, steel, metal), was, plain);
		rough = mix(mix(clamp(orm.g, 0.35, 0.60), mix(0.24, 0.34, line), metal), orm.g, plain);
		shiny = mix(mix(0.25, 0.85, metal), orm.b, plain);
	}
	// fresh out of the press
	float hot = heat * (0.65 + 0.35 * cloud);
	EMISSION = mix(vec3(1.0, 0.10, 0.01), vec3(1.0, 0.55, 0.16), hot) * hot * hot * 3.2;
	ALBEDO = col;
	AO = orm.r;
	ROUGHNESS = rough;
	METALLIC = shiny;
	NORMAL_MAP = texture(normal_tex, UV).rgb;
}
"
