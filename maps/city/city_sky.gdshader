shader_type sky;
// Around eight in the evening: the clouds and distant town of a real sky (Poly Haven "Winter lake 01", CC0),
// turned midnight blue, with the last light on the horizon, the first stars and the moon.

uniform sampler2D sky_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform float turn = 0.0;
uniform vec3 high : source_color = vec3(0.045, 0.085, 0.235);
uniform vec3 low : source_color = vec3(0.16, 0.24, 0.46);
uniform vec3 last_light : source_color = vec3(0.62, 0.40, 0.36);
uniform vec3 last_dir = vec3(-1.0, 0.0, 0.0);
uniform vec3 moon_dir = vec3(0.4, 0.45, -0.7);
uniform float moon_size = 0.030;
uniform float power = 1.0;

float hash(vec3 p) {
	p = fract(p * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yxz + 33.33);
	return fract((p.x + p.y) * p.z);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(vec3(i, 1.0)), hash(vec3(i + vec2(1, 0), 1.0)), f.x), mix(hash(vec3(i + vec2(0, 1), 1.0)), hash(vec3(i + vec2(1, 1), 1.0)), f.x), f.y);
}

void sky() {
	vec3 v = EYEDIR;
	float y = max(v.y, 0.0);
	vec2 uv = vec2(atan(v.x, -v.z) / TAU + 0.5 + turn, clamp(acos(clamp(y, 0.0, 1.0)) / (0.5 * PI), 0.0, 0.998));
	vec3 pic = textureLod(sky_tex, uv, 0.0).rgb;
	vec3 calm = textureLod(sky_tex, uv, 7.0).rgb;
	float l = dot(pic, vec3(0.3, 0.55, 0.15)), lc = dot(calm, vec3(0.3, 0.55, 0.15));
	float cloud = clamp((pic.r - pic.b * 0.62) * 1.6, 0.0, 1.0);               // clouds are the parts that aren't blue
	vec3 c = mix(low, high, pow(smoothstep(0.0, 0.75, y), 0.6));
	c *= clamp(l / max(lc, 0.02), 0.25, 1.9);
	float west = max(dot(normalize(vec3(v.x, 0.0, v.z) + 1e-5), normalize(last_dir)), 0.0);
	float ember = pow(west, 3.0) * exp(-y * 7.0);
	c += last_light * ember * (0.35 + l * 0.7);
	// moonlight on the clouds
	float mu = max(dot(v, normalize(moon_dir)), 0.0);
	c += vec3(0.10, 0.13, 0.20) * cloud * (0.25 + pow(mu, 8.0) * 1.4);
	c += vec3(0.30, 0.38, 0.55) * (pow(mu, 90.0) * 0.22 + pow(mu, 900.0) * 0.5) * (0.5 + cloud);
	// stars, only where it's dark and clear
	vec3 g = v * 210.0;
	vec3 cell = floor(g);
	float s = hash(cell);
	float star = step(0.9972, s) * smoothstep(0.5, 0.1, length(fract(g) - 0.5));
	c += vec3(0.75, 0.83, 1.0) * star * (0.25 + 0.75 * hash(cell + 7.0)) * smoothstep(0.12, 0.5, y) * (1.0 - cloud) * 0.8;
	// the moon, not quite full, with its seas
	vec3 m = normalize(moon_dir);
	vec3 mx = normalize(cross(vec3(0.0, 1.0, 0.0), m));
	vec3 my = cross(m, mx);
	vec2 q = vec2(dot(v, mx), dot(v, my)) / moon_size;
	float r = length(q);
	if (dot(v, m) > 0.0 && r < 1.05) {
		vec3 mn = vec3(q, sqrt(max(0.0, 1.0 - r * r)));
		float seas = smoothstep(0.42, 0.66, noise(q * 1.9 + 3.7) * 0.6 + noise(q * 4.3 + 1.1) * 0.28 + noise(q * 11.0) * 0.12);
		float ray = noise(q * 24.0) * 0.12;
		float lit = smoothstep(-0.05, 0.28, dot(mn, normalize(vec3(0.45, 0.15, 0.62))));
		vec3 face = mix(vec3(0.98, 0.96, 0.90), vec3(0.55, 0.57, 0.60), seas) + ray;
		float edge = smoothstep(1.02, 0.97, r);
		c = mix(c, face * lit * 1.75 + c * 0.35, edge * (1.0 - cloud * 0.35));
	}
	c = mix(c, low * 0.42, smoothstep(0.0, -0.06, v.y));
	COLOR = c * power;
}
