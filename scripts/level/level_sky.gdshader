shader_type sky;
render_mode use_half_res_pass;
// The skies of the level builder: a colored sky with a sun, a moon or an eclipse in it, stars,
// and drifting clouds that light up from inside when lightning strikes.
//
// The two moving things are "global" on purpose. If they were normal uniforms, Godot would
// redo the light the whole map gets from the sky on every frame.

global uniform float sky_drift;      // how far the clouds have moved
global uniform vec4 sky_flash;       // lightning: direction, and how bright right now

uniform vec3 above : source_color;
uniform vec3 level : source_color;   // at the horizon
uniform vec3 below : source_color;
uniform vec3 haze : source_color;    // around the sun or moon
uniform float haze_power = 0.5;

uniform int body = 0;                // 0 sun, 1 moon, 2 eclipse, 3 nothing
uniform vec3 body_dir = vec3(0.0, 0.4, -1.0);
uniform float body_size = 0.05;
uniform vec3 body_color : source_color = vec3(1.0);
uniform float body_power = 1.0;
uniform vec3 moon_light = vec3(0.35, 0.25, 0.9);   // where the moon is lit from: straight on = full moon

uniform float stars = 0.0;
uniform float cover = 0.4;           // 0 = clear sky, 1 = all clouds
uniform vec3 cloud_dark : source_color;
uniform vec3 cloud_lit : source_color;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;

float hash(vec3 p) {
	p = fract(p * 0.3183099 + vec3(0.1, 0.17, 0.13));
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float cloud_noise(vec2 uv) {
	vec2 d = vec2(sky_drift, sky_drift * 0.4);
	float n = textureLod(noise, uv + d, 0.0).r * 0.56;
	n += textureLod(noise, uv * 2.3 - d * 0.6 + 0.37, 0.0).r * 0.27;
	n += textureLod(noise, uv * 5.9 + d * 1.7 + 0.71, 0.0).r * 0.17;
	return n;
}

vec4 clouds(vec3 v) {
	if (v.y < 0.005 || cover <= 0.0) {
		return vec4(0.0);
	}
	vec2 uv = v.xz / (v.y + 0.2) * 0.17;
	float n = cloud_noise(uv);
	float edge = 0.86 - cover * 0.72;
	float d = smoothstep(edge, edge + 0.24, n);
	if (d <= 0.0) {
		return vec4(0.0);
	}
	// thinner toward the light = brighter on that side
	vec2 to_light = normalize(body_dir.xz + 0.001) * 0.022;
	float side = clamp((n - cloud_noise(uv + to_light)) * 4.0 + 0.5, 0.0, 1.0);
	vec3 c = mix(cloud_dark, cloud_lit, side * (1.0 - d * 0.45));
	float mu = max(dot(v, body_dir), 0.0);
	c += body_color * (pow(mu, 24.0) * 0.55 + pow(mu, 5.0) * 0.1) * (1.0 - d * 0.75) * haze_power * 2.0;
	// lightning glows through the clouds around it
	float near = max(dot(v, normalize(sky_flash.xyz)), 0.0);
	c += vec3(0.62, 0.74, 1.0) * sky_flash.w * (pow(near, 10.0) * 1.0 + 0.1) * (0.35 + side);
	return vec4(c, d * smoothstep(0.005, 0.13, v.y));
}

void sky() {
	vec3 v = EYEDIR;
	if (AT_HALF_RES_PASS) {
		vec4 k = clouds(v);
		COLOR = k.rgb;
		ALPHA = k.a;
	} else {
		vec3 c = mix(level, above, pow(smoothstep(0.0, 0.7, max(v.y, 0.0)), 0.62));
		c = mix(c, below, smoothstep(0.0, -0.3, v.y));
		float mu = max(dot(v, body_dir), 0.0);
		if (body != 3) {
			c += haze * haze_power * (pow(mu, 5.0) * 0.28 + pow(mu, 40.0) * 0.5 + pow(mu, 300.0) * 0.6);
		}
		if (!AT_CUBEMAP_PASS) {
			if (stars > 0.0 && v.y > 0.0) {
				vec3 p = v * 210.0;
				vec3 cell = floor(p);
				float h = hash(cell);
				if (h > 0.986) {
					vec3 off = vec3(hash(cell + 3.1), hash(cell + 7.7), hash(cell + 12.9)) - 0.5;
					float s = smoothstep(0.42, 0.0, length(fract(p) - 0.5 - off * 0.35));
					vec3 tint = mix(vec3(1.0, 0.86, 0.7), vec3(0.72, 0.84, 1.0), hash(cell + 21.0));
					c += tint * s * stars * pow((h - 0.986) / 0.014, 3.0) * 2.4 * smoothstep(0.02, 0.3, v.y);
				}
				// the milky way: a soft, blotchy band
				float band = exp(-pow(dot(v, normalize(vec3(0.6, 0.35, 0.5))) * 4.5, 2.0));
				float blot = textureLod(noise, v.xz * 0.7 + v.y * 0.4, 0.0).r;
				c += vec3(0.32, 0.36, 0.5) * band * smoothstep(0.35, 0.85, blot) * stars * 0.1 * smoothstep(0.0, 0.35, v.y);
			}
			if (body != 3 && mu > 0.5) {
				vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), body_dir));
				vec3 up = cross(body_dir, right);
				vec2 q = vec2(dot(v, right), dot(v, up)) / body_size;
				float r = length(q);
				float disc = smoothstep(1.015, 0.985, r);
				if (body == 0) {
					c = mix(c, body_color * body_power * 5.0, smoothstep(1.1, 0.8, r));
				} else if (body == 1) {
					vec3 n = vec3(q, sqrt(max(1.0 - r * r, 0.0)));
					// seas, then smaller blotches and craters. Stretched toward the rim, like on a ball
					vec2 m = q * (1.0 + 0.35 * r * r);
					float seas = smoothstep(0.38, 0.7, textureLod(noise, m * 0.1 + vec2(0.31, 0.62), 2.0).r);
					float rough = textureLod(noise, m * 0.32 + 0.2, 1.0).r;
					float alb = mix(1.0, 0.52, seas) * (0.82 + rough * 0.3) * (1.0 - 0.22 * r * r);
					float lit = smoothstep(-0.05, 0.35, dot(n, normalize(moon_light)));
					c = mix(c, body_color * body_power * alb * (lit + 0.015), disc);
				} else {
					// total eclipse: a black disc, a thin burning ring and long uneven streaks
					float a = atan(q.y, q.x) / TAU;
					float ray = textureLod(noise, vec2(a * 2.0, 0.13), 0.0).r * 0.6 + textureLod(noise, vec2(a * 7.0, 0.57), 0.0).r * 0.4;
					float out_r = max(r - 1.0, 0.0);
					float corona = exp(-out_r * mix(4.5, 1.1, smoothstep(0.3, 0.75, ray))) * 0.75 + exp(-out_r * 16.0) * 2.4;
					float bead = exp(-length(q - vec2(0.72, 0.7)) * 8.0) * 9.0;
					c = c * (1.0 - disc) + body_color * body_power * (corona * (1.0 - disc) + bead);
				}
			}
		}
		vec4 k = AT_CUBEMAP_PASS ? clouds(v) : HALF_RES_COLOR;
		c = mix(c, k.rgb, k.a);
		c += vec3(0.6, 0.72, 1.0) * sky_flash.w * 0.05;
		COLOR = c;
	}
}
