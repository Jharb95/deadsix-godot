shader_type spatial;
// Windows of rooms you can't go into. One flat pane that shows a room behind it (worked out per pixel, there is no
// real room), blinds or curtains, the frame when you're far away, and the sky and skyline in the glass.
//   UV     where on the pane, in meters from its lower left corner
//   UV2    width and height of the pane
//   COLOR  r = random, g = random, b = how likely the light is on, a = shop (1) or upstairs (0)
#include "res://maps/city/city_light.gdshaderinc"

uniform sampler2D sky_tex : source_color, filter_linear_mipmap, repeat_enable;
global uniform vec4 city_sky_turn;      // x = how far the sky picture is turned

varying vec3 at;
varying vec3 facing;

float hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	vec3 n = normalize(facing);
	vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), n));
	vec3 dir = normalize(at - CAMERA_POSITION_WORLD);
	vec3 d = vec3(dot(dir, right), dir.y, -dot(dir, n));        // z goes into the room
	d.z = max(d.z, 0.02);
	vec2 id = COLOR.rg;
	float shop = step(0.5, COLOR.a);

	// ---- the room behind it
	float side = mix(0.9, 2.5, hash(id + 0.31));
	float deep = mix(mix(2.6, 4.2, id.x), 6.5, shop);
	vec3 lo = vec3(-side, mix(-0.95, -0.55, shop), 0.0);
	vec3 hi = vec3(UV2.x + side, UV2.y + 0.35, deep);
	vec3 p = vec3(UV, 0.0);
	vec3 t = (mix(lo, hi, step(0.0, d)) - p) / (abs(d) + 1e-4) * sign(d + 1e-6);
	float k = min(t.x, min(t.y, t.z));
	vec3 hit = p + d * k;
	bool lit = hash(id + 0.77) < COLOR.b;
	vec3 paint = mix(vec3(0.50, 0.46, 0.38), vec3(0.36, 0.40, 0.42), hash(id + 0.13));
	paint = mix(paint, vec3(0.46, 0.27, 0.20), step(0.86, hash(id + 0.57)));
	vec3 room = paint;
	if (k == t.y) {
		room = d.y > 0.0 ? vec3(0.66) : vec3(0.17, 0.11, 0.07);
	} else if (k == t.z) {
		// something against the back wall: a door, a cabinet, a picture
		vec2 q = hit.xy - vec2(mix(0.0, UV2.x, id.y), lo.y);
		float door = step(abs(q.x), 0.45) * step(q.y, 2.05);
		float shelf = step(abs(q.x + 1.3), 0.55) * step(q.y, 1.7);
		room = mix(room, vec3(0.20, 0.13, 0.08), door);
		room = mix(room, vec3(0.13, 0.10, 0.08) + 0.12 * hash(floor(q * vec2(9.0, 3.2)) + id), shelf);
	}
	vec3 lamp = vec3((lo.x + hi.x) * 0.5, hi.y - 0.15, deep * 0.5);
	float glow = 1.0 / (0.55 + dot(hit - lamp, hit - lamp) * 0.42);
	vec3 warm = mix(vec3(1.0, 0.63, 0.30), vec3(0.85, 0.94, 1.0), step(0.72, hash(id + 0.91)));
	vec3 inside = room * (lit ? warm * (glow * 1.7 + 0.10) : city_sky_light.rgb * 0.16 * exp(-hit.z * 0.7));
	float bulb = lit ? smoothstep(0.20, 0.10, length((hit - lamp) * vec3(1.0, 2.0, 1.0))) : 0.0;
	inside += warm * bulb * 1.5;

	// ---- blinds or curtains just behind the glass
	float kind = hash(id + 0.43);
	float cover = 0.0;
	vec3 cloth = vec3(0.62, 0.58, 0.50);
	if (shop < 0.5) {
		if (kind < 0.42) {
			float down = UV2.y * mix(0.15, 1.0, hash(id + 0.21));
			cover = step(UV2.y - UV.y, down);
			float slat = fract(UV.y / 0.05);
			float fade = clamp(fwidth(UV.y) / 0.03, 0.0, 1.0);
			cloth *= mix(0.55 + 0.6 * slat, 0.82, fade);
		} else if (kind < 0.72) {
			float open = UV2.x * mix(0.12, 0.5, hash(id + 0.66));
			cover = step(min(UV.x, UV2.x - UV.x), open);
			cloth = mix(cloth, vec3(0.35, 0.16, 0.13), step(0.6, hash(id + 0.36)));
			cloth *= 0.75 + 0.25 * sin(UV.x * 52.0 + sin(UV.y * 1.3) * 1.5);
		}
	}
	vec3 cells = cells_at(at, n, CAMERA_POSITION_WORLD);
	vec3 daylight = city_light(cells, n);
	vec3 cloth_lit = cloth * (daylight * 0.55 + (lit ? warm * 0.42 : vec3(0.0)));
	inside = mix(inside, cloth_lit, cover);

	// ---- the frame, painted on once the real one is too far away to be drawn
	float far = smoothstep(52.0, 60.0, length(at - CAMERA_POSITION_WORLD)) * (1.0 - shop);
	vec2 e = min(UV, UV2 - UV);
	float bar = step(min(e.x, e.y), 0.06);
	bar = max(bar, step(abs(UV.y - UV2.y * 0.5), 0.03));
	bar *= far;

	// ---- what the glass reflects: the sky, and a dark skyline under it
	vec3 wob = vec3(hash(id) - 0.5, hash(id + 5.0) - 0.5, hash(id + 9.0) - 0.5) * 0.022;       // no pane hangs quite straight
	wob += sin(UV.yxy * vec3(2.3, 1.7, 3.1) + id.xyx * 40.0) * 0.004;
	vec3 r = reflect(dir, normalize(n + wob));
	float angle = atan(r.x, -r.z);
	vec2 suv = vec2(angle / TAU + 0.5 + city_sky_turn.x, clamp(acos(clamp(r.y, -1.0, 1.0)) / (0.5 * PI), 0.0, 0.99));
	vec3 heaven = textureLod(sky_tex, suv, 2.5).rgb;
	heaven = city_sky_light.rgb * (0.35 + 2.6 * dot(heaven, vec3(0.3, 0.5, 0.2)));
	float skyline = 0.30 + 0.22 * hash(vec2(floor(angle * 9.0), floor(at.x / 40.0) + floor(at.z / 40.0) * 3.0)) - at.y * 0.012;
	vec3 mirror = mix(city_sky_light.rgb * 0.10 + vec3(0.012, 0.008, 0.004), heaven, smoothstep(-0.02, 0.02, r.y - skyline));

	float dusty = 0.05 + 0.10 * smoothstep(0.5, 0.0, min(e.x, e.y) * 5.0);
	ALBEDO = mix(vec3(0.10, 0.098, 0.09) * dusty * 3.0, vec3(0.30, 0.29, 0.27), bar);
	EMISSION = inside * (1.0 - bar) * 0.92;
	IRRADIANCE = vec4(daylight, 1.0);
	RADIANCE = vec4(mirror, 1.0);
	ROUGHNESS = mix(0.07, 0.6, bar);
	METALLIC = 0.0;
	SPECULAR = mix(0.7, 0.3, bar);
}
