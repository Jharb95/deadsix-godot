shader_type spatial;
// maps/materials/surface.gdshader for the city: scans laid over the world in real meters, plus
//   COLOR.rgb  tints every wall by itself, so 40 buildings share a few materials
//   COLOR.a    below 1 = damp: darker and shinier (roads after rain, basements)
//   the light worked out ahead of time, see city_light.gdshaderinc
#include "res://maps/city/city_light.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D orm_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D patches : filter_linear_mipmap, repeat_enable;
uniform float meters = 2.0;
uniform vec3 tint : source_color = vec3(1.0);
uniform float relief = 1.0;
uniform float shine = 1.0;
uniform float uneven = 0.3;
uniform float streaks = 0.0;
uniform float splash = 0.0;
uniform bool break_up = false;
uniform bool upright = false;          // grain runs up instead of across

varying vec3 at;            // in the city
varying vec3 facing;
varying vec3 own;           // in the building's own space, so brick lines up with walls that stand at an angle
varying flat vec3 shift;    // things that are drawn many times don't all show the same bit of the picture

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize(MODEL_NORMAL_MATRIX * NORMAL);
	own = VERTEX;
	vec3 away = MODEL_MATRIX[3].xyz - home.xyz;
	shift = dot(away, away) > 0.01 ? fract(away * vec3(0.731, 0.417, 0.593)) * 7.0 : vec3(0.0);
}

void fragment() {
	vec3 n = normalize(facing);
	mat3 turn = mat3(normalize(MODEL_MATRIX[0].xyz), normalize(MODEL_MATRIX[1].xyz), normalize(MODEL_MATRIX[2].xyz));
	vec3 m = normalize(transpose(turn) * n);
	vec3 here = own + shift;
	vec3 a = abs(m);
	vec3 right;
	vec3 up;
	bool wall = a.y < 0.6;
	if (!wall) {
		right = vec3(1.0, 0.0, 0.0);
		up = vec3(0.0, 0.0, -1.0);
	} else {
		up = vec3(0.0, 1.0, 0.0);
		right = a.x > a.z ? vec3(0.0, 0.0, -sign(m.x)) : vec3(sign(m.z), 0.0, 0.0);
	}
	if (upright) {
		vec3 k = right;
		right = up;
		up = -k;
	}
	vec2 flat_at = vec2(dot(here, right), -dot(here, up));
	vec2 uv = flat_at / meters;
	vec4 soft = texture(patches, flat_at / 9.0);
	vec4 wide = texture(patches, flat_at / 31.0 + 0.37);
	vec3 col = texture(albedo_tex, uv).rgb;
	vec3 nm = texture(normal_tex, uv).rgb;
	vec3 orm = texture(orm_tex, uv).rgb;
	if (break_up) {
		vec2 uv2 = vec2(uv.y, -uv.x) * 0.83 + 0.41;
		float k = smoothstep(0.42, 0.58, soft.g);
		col = mix(col, texture(albedo_tex, uv2).rgb, k);
		orm = mix(orm, texture(orm_tex, uv2).rgb, k);
		vec3 nm2 = texture(normal_tex, uv2).rgb;
		nm = mix(nm, vec3(1.0 - nm2.g, nm2.r, nm2.b), k);
	}
	col *= tint * COLOR.rgb;
	float big = (soft.r + wide.r - 1.0) * uneven;
	col *= 1.0 + big * 1.6;
	float dirt = 0.0;
	if (wall) {
		float run = texture(patches, vec2(flat_at.x / 2.3, flat_at.y / 26.0)).b;
		dirt += streaks * smoothstep(0.52, 0.80, run) * (0.4 + wide.g);
		dirt += splash * smoothstep(0.85, -0.05, at.y + (soft.b - 0.5) * 1.1);
	}
	dirt = clamp(dirt, 0.0, 0.85);
	col = mix(col, col * vec3(0.36, 0.33, 0.29), dirt);
	float rough = clamp(orm.g * shine - big * 0.25 + dirt * 0.1, 0.05, 1.0);
	// damp ground: water stands in the low spots, the rest is just darker
	float wet = 1.0 - COLOR.a;
	float pool = wet * smoothstep(0.50, 0.66, soft.r * 0.6 + wide.b * 0.4 + (0.5 - orm.r) * 0.1);
	col *= 1.0 - 0.42 * wet - 0.2 * pool;
	rough = mix(mix(rough, rough * 0.62, wet), 0.06, pool);
	ALBEDO = col;
	vec2 b = (nm.rg * 2.0 - 1.0) * relief * (1.0 - pool * 0.96);
	vec3 bent = normalize(turn * (right * b.x + cross(m, right) * b.y + m * sqrt(max(0.05, 1.0 - dot(b, b)))));
	NORMAL = normalize((VIEW_MATRIX * vec4(bent, 0.0)).xyz);
	vec3 cells = cells_at(at, n, CAMERA_POSITION_WORLD);
	AO = orm.r;
	AO_LIGHT_AFFECT = 0.35;
	IRRADIANCE = vec4(city_light(cells, bent), 1.0);
	ROUGHNESS = rough;
	METALLIC = orm.b;
	SPECULAR = 0.4 * mix(0.12, 1.0, cells.r);
}
