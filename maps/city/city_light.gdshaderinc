// The city's light that isn't a lamp you can see: how much sky reaches a spot, and the light of lamps bounced off
// walls and floors. Worked out once by tools/city/bake_light.py, in two blocks of little cells:
//   outside  the whole city, 2 m cells
//   inside   every building you can go into, 0.5 m cells lined up with its walls, side by side in one block
// red = how much sky, green = warm lamps, blue = white lamps (all stored as square roots)

const vec3 OUT_FROM = vec3(-264.0, -4.0, -224.0);
const vec3 OUT_SIZE = vec3(528.0, 48.0, 448.0);

global uniform sampler3D city_light_outside : filter_linear, repeat_disable;
global uniform sampler3D city_light_inside : filter_linear, repeat_disable;
global uniform vec4 city_sky_light;        // color of the light from the sky, and in w how strong lamps are

instance uniform vec4 home = vec4(0.0);          // where the building stands, and how far it's turned
instance uniform vec4 room_from = vec4(0.0);     // corner of its block of light, w = 1 if it has one
instance uniform vec3 room_at = vec3(0.0);       // where that block lies among the others
instance uniform vec3 room_cells = vec3(1.0);
instance uniform vec3 lamp_color = vec3(1.0, 0.66, 0.36);        // of the green channel's lamps
instance uniform vec3 lamp_color_2 = vec3(0.78, 0.92, 1.0);      // of the blue channel's

vec3 cells_at(vec3 at, vec3 n, vec3 eye) {
	vec3 c;
	if (room_from.w > 0.5) {
		vec3 p = at + n * 0.42 + normalize(eye - at) * 0.3 - home.xyz;       // a little toward the eye: corners would show the room next door
		float s = sin(-home.w), k = cos(-home.w);
		p = vec3(p.x * k + p.z * s, p.y, p.z * k - p.x * s);
		p = clamp((p - room_from.xyz) / 0.5, vec3(0.5), room_cells - 0.5) + room_at;
		c = texture(city_light_inside, p / vec3(textureSize(city_light_inside, 0))).rgb;
		c *= c;
		return vec3(max(c.r, 0.14), c.gb);             // never pitch dark
	}
	vec3 p = at + n * 1.2;
	c = texture(city_light_outside, (p - OUT_FROM) / OUT_SIZE).rgb;
	return mix(c * c, vec3(1.0, 0.0, 0.0), smoothstep(40.0, 44.0, p.y));
}

vec3 city_light(vec3 c, vec3 n) {
	vec3 sky = city_sky_light.rgb * c.r * (0.8 + 0.3 * n.y);
	return sky + (lamp_color * c.g + lamp_color_2 * c.b) * city_sky_light.w;
}
