shader_type spatial;
// The canal: shallow dark water that hardly moves.
#include "res://maps/city/city_light.gdshaderinc"

uniform sampler2D patches : filter_linear_mipmap, repeat_enable;
uniform sampler2D sky_tex : source_color, filter_linear_mipmap, repeat_enable;

varying vec3 at;

float h(vec2 p) {
	return texture(patches, p * 0.11 + TIME * 0.006).r + texture(patches, p * 0.23 - TIME * 0.009).g * 0.6 + texture(patches, p * 0.61 + vec2(TIME * 0.02, 0.0)).b * 0.25;
}

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 e = vec2(0.12, 0.0);
	float c = h(at.xz);
	vec3 n = normalize(vec3((c - h(at.xz + e)) * 0.55, 1.0, (c - h(at.xz + e.yx)) * 0.55));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	ALBEDO = vec3(0.012, 0.018, 0.016);
	ROUGHNESS = 0.05;
	SPECULAR = 0.6;
	vec3 r = reflect(normalize(at - CAMERA_POSITION_WORLD), n);
	vec2 suv = vec2(atan(r.x, -r.z) / TAU + 0.5, clamp(acos(clamp(r.y, 0.0, 1.0)) / (0.5 * PI), 0.0, 0.99));
	float sky = dot(textureLod(sky_tex, suv, 3.0).rgb, vec3(0.3, 0.5, 0.2));
	vec3 cells = cells_at(at, vec3(0.0, 1.0, 0.0), CAMERA_POSITION_WORLD);
	RADIANCE = vec4(city_sky_light.rgb * (0.3 + 2.0 * sky) * smoothstep(0.15, 0.55, r.y) * cells.r + 0.004, 1.0);
	IRRADIANCE = vec4(city_light(cells, vec3(0.0, 1.0, 0.0)), 1.0);
	ALPHA = mix(0.80, 0.97, pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0));
}
