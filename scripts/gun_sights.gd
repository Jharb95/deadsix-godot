class_name GunSights
## Reads the markers inside a gun file, and makes its sight work: the glowing dot in a
## red dot sight, and the view through a sniper scope.


## Position of a named marker in the gun file, in the model's space.
static func marker(model: Node3D, marker_name: String) -> Vector3:
	var n := model.find_child(marker_name, true, false) as Node3D
	var t := Transform3D.IDENTITY
	while n and n != model:
		t = n.transform * t
		n = n.get_parent() as Node3D
	return t.origin


## Gives the sight glass its material. Returns the glass (null for guns with iron sights).
static func setup(model: Node3D, stats: Dictionary) -> MeshInstance3D:
	var lens := model.find_child("Lens", true, false) as MeshInstance3D
	if lens == null:
		return null
	if not stats.get("scope", false):
		var m := ShaderMaterial.new()
		m.shader = _shader("dot", DOT_SHADER)
		m.set_shader_parameter("ring", stats.get("reticle", "dot") == "ring")
		lens.material_override = m
	return lens


static func scope_view_material() -> ShaderMaterial:
	var m := ShaderMaterial.new()
	m.shader = _shader("scope", SCOPE_SHADER)
	return m


static var _shaders := {}
static func _shader(key: String, code: String) -> Shader:
	if not _shaders.has(key):
		var sh := Shader.new()
		sh.code = code
		_shaders[key] = sh
	return _shaders[key]


## A real red dot is focused far away: it stays on the target even if your eye moves,
## and slides out of the glass when you look from the side. So the dot is drawn by
## direction (where you look compared to where the gun points), not at a spot on the glass.
const DOT_SHADER := "
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
uniform bool ring = false;
void fragment() {
	vec3 look = normalize(VERTEX);
	vec3 axis = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(0.0, 0.0, -1.0, 0.0)).xyz);
	float f = max(dot(look, axis), 0.001);
	float d = length(look / f - axis);
	float px = max(fwidth(d), 0.00001);
	float core = ring ? 0.0034 : 0.0050;
	float dot_a = 1.0 - smoothstep(core - px, core + px, d);
	float glow = exp(-d * d / (core * core * 5.0)) * 0.55;
	if (ring) {
		float w = 0.0019;
		float r = abs(d - 0.030);
		dot_a = max(dot_a, 1.0 - smoothstep(w - px, w + px, r));
		glow = max(glow, exp(-r * r / 0.00002) * 0.25);
	}
	float a = clamp(dot_a + glow, 0.0, 1.0);
	// faint coated-glass tint, stronger when seen from the side
	float side = pow(1.0 - abs(dot(look, normalize(NORMAL))), 3.0);
	float glass = 0.05 + 0.4 * side;
	ALBEDO = mix(vec3(0.030, 0.055, 0.070), vec3(1.0, 0.0, 0.0) * 1.3, smoothstep(0.0, 0.25, a));
	ALPHA = max(a, glass);
}
"

## Drawn over the whole gun layer. Inside the eyepiece: clear glass, reticle and the soft
## black edge of a scope. Outside it: the gun and hands stay, the world behind goes dark.
const SCOPE_SHADER := "
shader_type canvas_item;
uniform float amount = 0.0;
uniform vec2 center = vec2(0.5);
uniform float radius = 0.4;
uniform float aspect = 1.777;
uniform bool pso = false;

float line(vec2 p, vec2 a, vec2 b, float w, float px) {
	vec2 ab = b - a;
	float t = clamp(dot(p - a, ab) / dot(ab, ab), 0.0, 1.0);
	return 1.0 - smoothstep(w - px, w + px, length(p - a - ab * t));
}

float chevron(vec2 p, vec2 at, float s, float w, float px) {
	return max(line(p, at, at + vec2(-s, s * 1.25), w, px), line(p, at, at + vec2(s, s * 1.25), w, px));
}

void fragment() {
	vec4 gun = texture(TEXTURE, UV);
	COLOR = gun;
	if (amount > 0.001) {
		vec2 asp = vec2(aspect, 1.0);
		float r = length((UV - center) * asp) / radius;
		vec2 q = (UV - 0.5) * asp / radius;      // aim point is always the middle of the screen
		float px = fwidth(q.y);
		float ink = 0.0;
		float lit = 0.0;
		if (pso) {
			// SVD: chevrons with a side scale and a range finder
			ink = chevron(q, vec2(0.0), 0.030, 0.0022, px);
			lit = ink;
			for (int i = 1; i < 4; i++) {
				ink = max(ink, chevron(q, vec2(0.0, 0.10 * float(i) + 0.02 * float(i * i)), 0.022, 0.0020, px));
			}
			for (int i = 1; i <= 10; i++) {
				float x = 0.05 + 0.028 * float(i);
				float h = (i == 5 || i == 10) ? 0.030 : 0.016;
				ink = max(ink, line(vec2(abs(q.x), q.y), vec2(x, 0.018), vec2(x, 0.018 + h), 0.0016, px));
			}
			ink = max(ink, line(vec2(abs(q.x), q.y), vec2(0.078, 0.018), vec2(0.33, 0.018), 0.0016, px));
			ink = max(ink, line(q, vec2(-0.46, 0.44), vec2(-0.14, 0.44), 0.0018, px));
			float t = clamp((q.x + 0.46) / 0.32, 0.0, 1.0);
			float curve = 0.44 - 0.030 - 0.12 * t * t;
			if (q.x > -0.46 && q.x < -0.14) {
				ink = max(ink, 1.0 - smoothstep(0.0022 - px, 0.0022 + px, abs(q.y - curve)));
				float cell = fract(t * 5.0);
				float dash = step(abs(cell - 0.5), 0.05) * step(curve - 0.03, q.y) * step(q.y, curve);
				ink = max(ink, dash);
			}
		} else {
			// Barrett: mil-dot cross with heavy outer posts
			vec2 a = abs(q);
			float thin = 0.0014;
			ink = max(1.0 - smoothstep(thin - px, thin + px, a.x), 1.0 - smoothstep(thin - px, thin + px, a.y));
			ink *= smoothstep(0.012, 0.016, length(q));
			float post = 0.0075;
			ink = max(ink, step(0.52, a.y) * (1.0 - smoothstep(post - px, post + px, a.x)));
			ink = max(ink, step(0.52, a.x) * (1.0 - smoothstep(post - px, post + px, a.y)));
			for (int i = 1; i < 5; i++) {
				float m = 0.1 * float(i);
				float d = min(length(vec2(a.x - m, a.y)), length(vec2(a.x, a.y - m)));
				ink = max(ink, 1.0 - smoothstep(0.0062 - px, 0.0062 + px, d));
			}
			lit = 1.0 - smoothstep(0.0032 - px, 0.0032 + px, length(q));
			ink = max(ink, lit);
		}
		// soft black ring; it slides a little when the gun kicks, like a real scope
		float edge = max(smoothstep(0.86, 0.99, r), smoothstep(0.90, 1.08, length(q)));
		vec3 col = mix(vec3(0.0), vec3(0.85, 0.06, 0.03), lit * (1.0 - edge));
		vec4 inside = vec4(col, max(max(ink, edge), 0.03));
		vec4 outside = vec4(gun.rgb * gun.a, 1.0 - (1.0 - gun.a) * 0.10);
		float hole = 1.0 - smoothstep(1.0 - px * 1.5, 1.0 + px * 1.5, r);
		COLOR = mix(gun, mix(outside, inside, hole), amount);
	}
}
"
