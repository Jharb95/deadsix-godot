shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// The green glow around a power-up: always faces you, sits just behind the gold, and licks upwards.
uniform vec3 tint : source_color = vec3(0.28, 1.0, 0.12);
uniform float strength = 1.0;
uniform sampler2D wisps : hint_default_white, repeat_enable;

void vertex() {
	vec4 mid = MODELVIEW_MATRIX * vec4(0.0, 0.0, 0.0, 1.0);
	mid.xyz += normalize(mid.xyz) * 0.3;
	float size = length(MODEL_MATRIX[0].xyz);
	POSITION = PROJECTION_MATRIX * (mid + vec4(VERTEX.xy * size, 0.0, 0.0));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	float a = atan(p.y, p.x) / TAU;
	float n = texture(wisps, vec2(a * 2.0, r * 0.35 - TIME * 0.22)).r;
	float n2 = texture(wisps, p * 0.4 + vec2(0.0, TIME * 0.3)).r;
	float body = smoothstep(1.0, 0.15, r + (n - 0.5) * 0.45 + (n2 - 0.5) * 0.3);
	ALBEDO = mix(tint, vec3(0.85, 1.0, 0.45), body * body * 0.6);
	ALPHA = clamp(body * body * strength * smoothstep(1.0, 0.75, r), 0.0, 1.0);
}
