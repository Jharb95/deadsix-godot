shader_type spatial;
// Cars: paint in each car's own color (COLOR), rubber, glass and lamps, with road dirt along the bottom.
// COLOR.a below 0.5 = burnt out.
#include "res://maps/city/city_light.gdshaderinc"

uniform vec3 color : source_color = vec3(1.0);
uniform bool painted = false;
uniform float rough = 0.3;
uniform float metal = 0.0;
uniform float coat = 0.0;
uniform sampler2D patches : filter_linear_mipmap, repeat_enable;

varying vec3 at;
varying vec3 facing;
varying vec3 own;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize(MODEL_NORMAL_MATRIX * NORMAL);
	own = VERTEX;
}

void fragment() {
	vec3 n = normalize(facing);
	bool burnt = COLOR.a < 0.5;
	vec3 c = painted ? COLOR.rgb : color;
	vec2 q = abs(NORMAL.y) > 2.0 ? own.xz : own.zy + own.xx * 0.7;
	vec4 a = texture(patches, q * 0.9);
	vec4 b = texture(patches, q * 0.23 + 0.4);
	float dirt = smoothstep(0.75, 0.1, own.y + (a.r - 0.5) * 0.5) * (0.35 + 0.5 * b.g) + smoothstep(0.55, 0.8, b.r) * 0.12;
	float r = rough;
	float m = metal;
	float k = coat;
	if (burnt) {
		float rust = smoothstep(0.42, 0.62, a.g * 0.6 + b.b * 0.4);
		c = mix(vec3(0.030, 0.027, 0.025), vec3(0.20, 0.085, 0.040), rust);
		c = mix(c, vec3(0.26, 0.25, 0.23), smoothstep(0.62, 0.72, b.r) * 0.6);
		r = 0.9;
		m = 0.0;
		k = 0.0;
	} else {
		c = mix(c, vec3(0.085, 0.075, 0.062), clamp(dirt, 0.0, 0.8));
		r = mix(r, 0.85, clamp(dirt, 0.0, 1.0));
		k *= 1.0 - clamp(dirt, 0.0, 1.0);
	}
	ALBEDO = c;
	ROUGHNESS = r;
	METALLIC = m;
	CLEARCOAT = k;
	CLEARCOAT_ROUGHNESS = 0.06;
	vec3 cells = cells_at(at, n, CAMERA_POSITION_WORLD);
	SPECULAR = 0.5 * mix(0.12, 1.0, cells.r);
	IRRADIANCE = vec4(city_light(cells, n), 1.0);
}
