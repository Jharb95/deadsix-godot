shader_type spatial;
render_mode depth_draw_opaque;
// Worn paint on the road. COLOR = the paint's color; where the paint has flaked off you see the road.
#include "res://maps/city/city_light.gdshaderinc"

uniform sampler2D patches : filter_linear_mipmap, repeat_enable;
uniform sampler2D road : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D road_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 uv = at.xz / 2.7;
	float bump = dot(texture(road, uv).rgb, vec3(0.33));
	float worn = texture(patches, at.xz / 3.1).r * 0.45 + texture(patches, at.xz / 0.7).g * 0.35 + bump * 0.7;
	if (worn < 0.44) {
		discard;
	}
	ALBEDO = COLOR.rgb * (0.62 + bump * 0.7);
	ROUGHNESS = 0.55;
	SPECULAR = 0.4;
	IRRADIANCE = vec4(city_light(cells_at(at, vec3(0.0, 1.0, 0.0), CAMERA_POSITION_WORLD), vec3(0.0, 1.0, 0.0)), 1.0);
}
