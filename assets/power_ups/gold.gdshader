shader_type spatial;
// Old gold with a green edge. The vertex colour is how open each spot is (made by tools/power_ups/build.py).
uniform vec3 gold : source_color = vec3(0.95, 0.56, 0.10);
uniform vec3 deep : source_color = vec3(0.30, 0.10, 0.015);
uniform vec3 edge : source_color = vec3(0.35, 1.0, 0.18);
uniform sampler2D scuffs : hint_default_white, repeat_enable;

varying vec3 at;

void vertex() {
	at = VERTEX;
}

void fragment() {
	float open = smoothstep(0.15, 0.95, COLOR.r);
	float wear = texture(scuffs, at.xy * 1.7 + at.z).r;
	ALBEDO = mix(deep, gold, open);
	METALLIC = 0.9;
	ROUGHNESS = mix(0.22, 0.48, wear);
	// a little light of its own, brighter towards the top, so it still reads as gold on the darkest maps
	vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	float sky = pow(dot(NORMAL, up) * 0.5 + 0.5, 2.0);
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	EMISSION = ALBEDO * open * (0.10 + 0.42 * sky) + edge * rim * 0.55;
}
