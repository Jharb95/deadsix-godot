shader_type spatial;
// Walls, floors and ground made from scans of real ones (assets/surfaces). The picture is laid over
// the world, not over each piece, so neighbors join up. On top come things a repeating picture
// can't have: big soft light and dark patches, rain streaks down walls and dirt splashed up from the ground.

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D orm_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D patches : filter_linear_mipmap, repeat_enable;     // four kinds of soft noise
uniform float meters = 2.0;           // how wide the picture is in real life
uniform vec3 tint : source_color = vec3(1.0);
uniform float relief = 1.0;
uniform float shine = 1.0;            // multiplies the roughness
uniform float uneven = 0.3;           // how strong the big patches are
uniform float streaks = 0.0;          // rain marks, walls only
uniform float splash = 0.0;           // dirt at the foot of a wall
uniform bool break_up = false;        // hides the repeating: for surfaces without a pattern, like asphalt

varying vec3 at;
varying vec3 facing;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	vec3 n = normalize(facing);
	vec3 a = abs(n);
	vec3 right;
	vec3 up;
	vec2 uv;
	bool wall = a.y < 0.6;
	if (!wall) {
		right = vec3(1.0, 0.0, 0.0);
		up = vec3(0.0, 0.0, -1.0);
	} else {
		up = vec3(0.0, 1.0, 0.0);
		right = a.x > a.z ? vec3(0.0, 0.0, -sign(n.x)) : vec3(sign(n.z), 0.0, 0.0);
	}
	vec2 flat_at = vec2(dot(at, right), -dot(at, up));
	uv = flat_at / meters;
	vec4 soft = texture(patches, flat_at / 9.0);
	vec4 wide = texture(patches, flat_at / 31.0 + 0.37);
	vec3 col = texture(albedo_tex, uv).rgb;
	vec3 nm = texture(normal_tex, uv).rgb;
	vec3 orm = texture(orm_tex, uv).rgb;
	if (break_up) {
		// the same picture again, turned and moved, in patches
		vec2 uv2 = vec2(uv.y, -uv.x) * 0.83 + 0.41;
		float k = smoothstep(0.42, 0.58, soft.g);
		col = mix(col, texture(albedo_tex, uv2).rgb, k);
		orm = mix(orm, texture(orm_tex, uv2).rgb, k);
		vec3 nm2 = texture(normal_tex, uv2).rgb;
		nm = mix(nm, vec3(1.0 - nm2.g, nm2.r, nm2.b), k);
	}
	col *= tint;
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
	ALBEDO = col;
	vec2 b = (nm.rg * 2.0 - 1.0) * relief;
	vec3 bent = normalize(right * b.x + cross(n, right) * b.y + n * sqrt(max(0.05, 1.0 - dot(b, b))));
	NORMAL = normalize((VIEW_MATRIX * vec4(bent, 0.0)).xyz);
	AO = orm.r;
	AO_LIGHT_AFFECT = 0.35;
	ROUGHNESS = clamp(orm.g * shine - big * 0.25 + dirt * 0.1, 0.05, 1.0);
	METALLIC = orm.b;
	SPECULAR = 0.4;
}
