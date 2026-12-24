shader_type spatial;
// Furniture, cars and street things: their own pictures, in the city's light.
#include "res://maps/city/city_light.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D orm_tex : filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform vec4 tint : source_color = vec4(1.0);
uniform float rough = 1.0;
uniform float metal = 0.0;
uniform bool has_ao = false;

varying vec3 at;
varying vec3 facing;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	vec4 c = texture(albedo_tex, UV) * tint;
	vec3 orm = texture(orm_tex, UV).rgb;
	vec3 n = normalize(facing);
	vec3 cells = cells_at(at, n, CAMERA_POSITION_WORLD);
	ALBEDO = c.rgb;
	NORMAL_MAP = texture(normal_tex, UV).rgb;
	AO = has_ao ? orm.r : 1.0;
	AO_LIGHT_AFFECT = 0.3;
	ROUGHNESS = orm.g * rough;
	METALLIC = orm.b * metal;
	SPECULAR = 0.5 * mix(0.15, 1.0, cells.r);
	IRRADIANCE = vec4(city_light(cells, n), 1.0);
}
