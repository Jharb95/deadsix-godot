class_name GunLighting
## Lights the gun and arms you see in first person.
##
## Metal only looks like metal when it has something to reflect, and only looks solid when its
## parts shade each other. So the gun layer gets its own surroundings to reflect (a soft bright
## strip overhead, a window to one side, the map's own colours around them) and a key light
## that casts real shadows from the sight, the hands and every bolt. The rest of the game is
## not touched.

const GUN_LAYER := 2          # visual layer of the gun and arms


## Call once the player is in the map.
static func setup(camera: Camera3D) -> void:
	var world := camera.get_world_3d()
	if world and world.environment:
		camera.environment = _surroundings(world.environment)
	# key light over your left shoulder, cool light from ahead on the right along the top edges
	var key := camera.get_node("GunLight") as SpotLight3D
	key.look_at_from_position(camera.to_global(Vector3(-0.55, 1.35, 0.75)), camera.to_global(Vector3(0.08, -0.12, -0.45)), camera.global_basis.y)
	var rim := camera.get_node("GunRim") as DirectionalLight3D
	rim.look_at_from_position(camera.to_global(Vector3(0.7, 0.55, -1.0)), camera.global_position, camera.global_basis.y)
	# the gun must shade itself, but never throw its shadow on the street
	for l: Light3D in camera.get_tree().root.find_children("*", "Light3D", true, false):
		if not camera.is_ancestor_of(l):
			l.shadow_caster_mask &= ~GUN_LAYER


static func _surroundings(map: Environment) -> Environment:
	var e: Environment = map.duplicate()
	e.fog_enabled = false
	e.volumetric_fog_enabled = false
	# the map's mood: its sky colours outdoors, its ambient light indoors
	var above := map.ambient_light_color
	var level := map.ambient_light_color
	var below := map.ambient_light_color * 0.25
	var sky := map.sky.sky_material as ProceduralSkyMaterial if map.sky else null
	if sky:
		above = sky.sky_top_color
		level = sky.sky_horizon_color
		below = sky.ground_bottom_color
	elif map.has_meta("sky_colors"):       # a map from the level builder
		above = map.get_meta("sky_colors")[0]
		level = map.get_meta("sky_colors")[1]
		below = map.get_meta("sky_colors")[2]
	var m := ShaderMaterial.new()
	m.shader = Shader.new()
	m.shader.code = SKY
	m.set_shader_parameter("above", above)
	m.set_shader_parameter("level", level)
	m.set_shader_parameter("below", below)
	e.sky = Sky.new()
	e.sky.sky_material = m
	e.sky.radiance_size = Sky.RADIANCE_SIZE_256
	e.sky.process_mode = Sky.PROCESS_MODE_QUALITY
	e.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	e.ambient_light_sky_contribution = 1.0
	e.ambient_light_energy = 1.0
	e.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	return e


const SKY := "
shader_type sky;
uniform vec3 above : source_color;
uniform vec3 level : source_color;
uniform vec3 below : source_color;

// a soft-edged glowing panel facing you from direction d
float panel(vec3 v, vec3 d, vec3 side, vec2 size, float soft) {
	d = normalize(d);
	float f = dot(v, d);
	if (f <= 0.0) {
		return 0.0;
	}
	vec3 s = normalize(side - d * dot(side, d));
	vec2 p = vec2(dot(v, s), dot(v, cross(d, s))) / f;
	vec2 q = smoothstep(size + soft, size - soft, abs(p));
	return q.x * q.y;
}

void sky() {
	vec3 v = EYEDIR;
	vec3 c = mix(level, above, smoothstep(0.0, 0.7, v.y));
	c = mix(c, below, smoothstep(0.02, -0.25, v.y));
	// dark shapes on the horizon, so polished steel has something to pick up
	float a = atan(v.x, v.z);
	float roofs = 0.10 + 0.06 * sin(a * 3.0) + 0.04 * step(0.0, sin(a * 11.0)) + 0.03 * step(0.3, sin(a * 23.0));
	c = mix(c, below * 0.6, smoothstep(roofs + 0.02, roofs - 0.02, v.y) * 0.75);
	vec3 warm = mix(level, vec3(1.0, 0.95, 0.88), 0.65);
	vec3 cool = mix(above, vec3(0.80, 0.90, 1.0), 0.70);
	c += warm * 3.2 * panel(v, vec3(0.25, 1.0, 0.15), vec3(1.0, 0.0, 0.3), vec2(1.1, 0.22), 0.10);
	c += cool * 2.2 * panel(v, vec3(-1.0, 0.45, -0.3), vec3(0.3, 0.0, -1.0), vec2(0.30, 0.45), 0.10);
	c += cool * 1.4 * panel(v, vec3(0.8, 0.35, 0.9), vec3(0.9, 0.0, -0.8), vec2(0.22, 0.5), 0.08);
	COLOR = c;
}
"
