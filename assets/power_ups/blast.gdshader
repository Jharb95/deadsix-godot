shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
// The nuke's wave rolling over the ground. `life` goes from 0 to 1.
uniform float life = 0.0;

void fragment() {
	float r = length(UV * 2.0 - 1.0);
	float ring = smoothstep(0.62, 0.97, r) * smoothstep(1.0, 0.97, r);
	ALBEDO = mix(vec3(1.0, 0.45, 0.1), vec3(0.8, 1.0, 0.5), ring);
	ALPHA = ring * (1.0 - life) * 0.9;
}
