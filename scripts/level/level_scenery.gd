class_name LevelScenery
extends Node3D
## What you see beyond the edge of a map from the level builder: a city, a dead forest or
## mountains. Only for looking at: nothing here can be reached or bumped into.

const LIST := {"city": "City", "forest": "Dead forest", "mountains": "Mountains", "none": "Nothing"}
## The wall around the map. All of them keep players in.
const EDGES := {"brick": "High brick wall", "low": "Low concrete wall", "fence": "Chain-link fence"}

const TREES := 4               # different trees

var kind := "city"
var half := 24.0
var dark := false

static var _tree_meshes: Array[ArrayMesh] = []
static var _fence_mat: StandardMaterial3D


func _init(p_kind: String, size: float, sky: String) -> void:
	kind = p_kind
	half = size / 2.0
	dark = LevelSky.is_dark(sky)
	name = "Scenery"


func _ready() -> void:
	if kind == "none":
		_land("asphalt")
		return
	var rng := RandomNumberGenerator.new()
	rng.seed = 66                  # the same for everyone in an online game
	match kind:
		"city":
			_land("asphalt")
			_buildings(rng)
			_towers(rng)
		"forest":
			_land("dirt")
			_hills(rng, half * 1.5 + 70.0, 260.0, 34.0, Color(0.13, 0.12, 0.1), Color(0.17, 0.16, 0.13))
			_trees(rng, 620, 5.0, 95.0)
		"mountains":
			_land("dirt")
			_hills(rng, half * 1.5 + 90.0, 420.0, 170.0, Color(0.2, 0.18, 0.16), Color(0.75, 0.78, 0.84))
			_trees(rng, 160, 6.0, 80.0)


## A spot outside the map: how far along the edge (0..1) and how far out.
func _outside(along: float, out: float) -> Vector3:
	var r := half + out
	var side := int(along * 4.0) % 4
	var p := Vector3(lerpf(-r, r, fmod(along * 4.0, 1.0)), 0, -r)
	return p.rotated(Vector3.UP, -side * PI / 2.0)


## The ground that goes on beyond the edge.
func _land(what: String) -> void:
	var mi := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2.ONE * 2600.0
	mi.mesh = pm
	mi.position.y = -0.06
	mi.material_override = LevelPieces.material(what)
	_plain(mi)


func _plain(g: GeometryInstance3D) -> void:
	g.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(g)


# ---------------------------------------------------------------- city
## Real buildings close by, facing the map.
func _buildings(rng: RandomNumberGenerator) -> void:
	var models: Array[PackedScene] = []
	for f in ["Building_Large_2", "Building_Medium_2_001", "Building_Small_1"]:
		models.append(load("res://assets/downtown/%s.gltf" % f))
	var per_side := clampi(int((half * 2.0 + 24.0) / 21.0), 3, 9)
	for side in 4:
		for i in per_side:
			var along := (i + 0.5 + rng.randf_range(-0.12, 0.12)) / per_side
			var p := _outside((side + along) / 4.0, 11.0 + rng.randf_range(0.0, 7.0))
			var b: Node3D = models[rng.randi() % 3].instantiate()
			b.position = p
			b.rotation.y = -side * PI / 2.0          # their fronts look at the map
			b.scale = Vector3.ONE * rng.randf_range(0.95, 1.25)
			add_child(b)
			for g: GeometryInstance3D in b.find_children("*", "GeometryInstance3D", true, false):
				g.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				g.lod_bias = 0.35


## Plain towers further out, with lights in some of the windows when it's dark.
func _towers(rng: RandomNumberGenerator) -> void:
	var box := BoxMesh.new()
	var m := ShaderMaterial.new()
	m.shader = Shader.new()
	m.shader.code = TOWER
	m.set_shader_parameter("lit", 0.16 if dark else 0.0)
	box.material = m
	var spots: Array[Transform3D] = []
	for i in 170:
		var p := _outside(rng.randf(), rng.randf_range(48.0, 230.0))
		var size := Vector3(rng.randf_range(14, 30), rng.randf_range(24, 62) + (45.0 if rng.randf() < 0.16 else 0.0), rng.randf_range(14, 30))
		spots.append(Transform3D(Basis(Vector3.UP, rng.randi_range(0, 3) * PI / 2.0 + rng.randf_range(-0.1, 0.1)).scaled_local(size), p + Vector3.UP * size.y / 2.0))
	_many(box, spots)


func _many(mesh: Mesh, spots: Array[Transform3D]) -> void:
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = mesh
	mm.instance_count = spots.size()
	for i in spots.size():
		mm.set_instance_transform(i, spots[i])
	var mi := MultiMeshInstance3D.new()
	mi.multimesh = mm
	_plain(mi)


const TOWER := "
shader_type spatial;
uniform float lit = 0.0;
varying vec3 pos;
varying vec3 side;
varying float number;
float hash(vec3 p) {
	p = fract(p * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yxz + 33.33);
	return fract((p.x + p.y) * p.z);
}
void vertex() {
	vec3 size = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz));
	pos = (VERTEX + 0.5) * size;
	side = NORMAL;
	number = float(INSTANCE_ID);
}
void fragment() {
	float across = abs(side.x) > 0.5 ? pos.z : pos.x;
	vec2 g = vec2(across / 2.6, pos.y / 3.4);
	vec2 f = fract(g);
	vec2 px = fwidth(g);
	vec2 w = smoothstep(vec2(0.2) - px, vec2(0.2) + px, f) * smoothstep(vec2(0.8) + px, vec2(0.8) - px, f);
	float window = w.x * w.y * step(abs(side.y), 0.5) * step(1.0, g.y);
	window *= 1.0 - smoothstep(0.4, 1.2, max(px.x, px.y)) * 0.7;
	float h = hash(vec3(floor(g), number * 7.0 + side.x * 3.0 + side.z));
	vec3 wall = mix(vec3(0.17, 0.12, 0.1), vec3(0.24, 0.23, 0.22), hash(vec3(number, 4.0, 9.0)));
	ALBEDO = mix(wall, vec3(0.03, 0.035, 0.045), window);
	ROUGHNESS = mix(0.95, 0.35, window);
	EMISSION = mix(vec3(1.0, 0.62, 0.28), vec3(0.7, 0.85, 1.0), step(0.8, hash(vec3(h, number, 1.0)))) * window * step(1.0 - lit, h) * 0.9;
}
"


# ---------------------------------------------------------------- hills and trees
## A ring of land that rises away from the map. `low` and `high` are its colors.
func _hills(rng: RandomNumberGenerator, from: float, deep: float, tall: float, low: Color, high: Color) -> void:
	var n := FastNoiseLite.new()
	n.seed = rng.randi() % 1000
	n.frequency = 0.0055 if tall > 100.0 else 0.009
	n.fractal_type = FastNoiseLite.FRACTAL_RIDGED if tall > 100.0 else FastNoiseLite.FRACTAL_FBM
	n.fractal_octaves = 5
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var around := 220
	var rows := 34
	for j in rows + 1:
		for i in around + 1:
			var a := TAU * i / around
			var k := float(j) / rows
			var p := Vector3(sin(a), 0, cos(a)) * (from + deep * k)
			var h := (n.get_noise_2d(p.x, p.z) * 0.5 + 0.5)
			p.y = -1.0 + tall * smoothstep(0.0, 0.75, k) * (0.25 + h * 0.85)
			st.set_color(low.lerp(high, smoothstep(0.5, 0.78, p.y / tall + n.get_noise_2d(p.x * 6.0, p.z * 6.0) * 0.12)))
			st.set_uv(Vector2(p.x, p.z) * 0.02)
			st.add_vertex(p)
	for j in rows:
		for i in around:
			var q := j * (around + 1) + i
			for v in [q, q + 1, q + around + 1, q + 1, q + around + 2, q + around + 1]:
				st.add_index(v)
	st.generate_normals()
	var m := StandardMaterial3D.new()
	m.vertex_color_use_as_albedo = true
	m.vertex_color_is_srgb = true
	m.roughness = 1.0
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	st.set_material(m)
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	_plain(mi)


func _trees(rng: RandomNumberGenerator, count: int, near: float, far: float) -> void:
	if _tree_meshes.is_empty():
		for i in TREES:
			_tree_meshes.append(_tree(i + 3))
	for mesh in _tree_meshes:
		var spots: Array[Transform3D] = []
		for i in count / TREES:
			var p := _outside(rng.randf(), lerpf(near, far, rng.randf() ** 1.3))
			var lean := Basis(Vector3.RIGHT, rng.randf_range(-0.07, 0.07)) * Basis(Vector3.UP, rng.randf() * TAU)
			spots.append(Transform3D(lean.scaled(Vector3.ONE * rng.randf_range(0.75, 1.5)), p - Vector3.UP * 0.2))
		_many(mesh, spots)


## A bare tree: a trunk that keeps splitting into thinner branches.
static func _tree(number: int) -> ArrayMesh:
	var rng := RandomNumberGenerator.new()
	rng.seed = number * 101
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	_branch(st, rng, Vector3.ZERO, Vector3(rng.randf_range(-0.08, 0.08), 1, rng.randf_range(-0.08, 0.08)).normalized(), 3.4, 0.24, 0)
	st.generate_normals()
	var m := StandardMaterial3D.new()
	m.albedo_color = Color(0.13, 0.11, 0.095)
	m.roughness = 1.0
	st.set_material(m)
	return st.commit()


static func _branch(st: SurfaceTool, rng: RandomNumberGenerator, from: Vector3, dir: Vector3, length: float, wide: float, depth: int) -> void:
	var sides := 6 if depth < 2 else 3
	var p := from
	var steps := 2
	for s in steps:
		var bent := (dir + Vector3(rng.randf_range(-1, 1), rng.randf_range(-0.3, 0.6), rng.randf_range(-1, 1)) * 0.16).normalized()
		var q := p + bent * length / steps
		var w0 := wide * (1.0 - 0.2 * s)
		var w1 := wide * (1.0 - 0.2 * (s + 1))
		var x := bent.cross(Vector3.FORWARD if absf(bent.z) < 0.9 else Vector3.RIGHT).normalized()
		var y := bent.cross(x)
		for i in sides:
			var a := TAU * i / sides
			var b := TAU * (i + 1) / sides
			var r0 := x * cos(a) + y * sin(a)
			var r1 := x * cos(b) + y * sin(b)
			for v in [p + r0 * w0, p + r1 * w0, q + r1 * w1, p + r0 * w0, q + r1 * w1, q + r0 * w1]:
				st.add_vertex(v)
		p = q
		dir = bent
	if depth >= 4:
		return
	for i in rng.randi_range(2, 3):
		var out := Vector3(rng.randf_range(-1, 1), rng.randf_range(-0.1, 0.7), rng.randf_range(-1, 1)).normalized()
		_branch(st, rng, p, (dir * 0.75 + out * 0.85).normalized(), length * rng.randf_range(0.58, 0.8), wide * 0.56, depth + 1)


# ---------------------------------------------------------------- the edge of the map
static func edge(parent: Node3D, size: float, what: String) -> void:
	var off := size / 2.0 + 0.3
	for i in 4:
		var turn := Basis(Vector3.UP, i * PI / 2.0)
		var at := turn * Vector3(0, 0, -off)
		match what:
			"fence":
				_fence(parent, turn, at, size)
			_:
				var h := LevelMap.EDGE_H if what == "brick" else 1.3
				var holder := Node3D.new()
				holder.transform = Transform3D(turn, at)
				parent.add_child(holder)
				LevelPieces._box(holder, LevelPieces.Mode.GAME, {"make": "wall" if what == "brick" else "low", "mat": "brick" if what == "brick" else "concrete"},
					Vector3(0, h / 2, 0), Vector3(size + (1.2 if i % 2 == 0 else 0.0), h, 0.6))
		# nobody gets over it, but bullets fly on
		var stop := LevelPieces._solid(parent, at + Vector3.UP * 60.0, Vector3(size + 2.0, 130.0, 0.4), {})
		stop.basis = turn
		stop.collision_layer = LevelMap.BARRIER


static func _fence(parent: Node3D, turn: Basis, at: Vector3, size: float) -> void:
	var holder := Node3D.new()
	holder.transform = Transform3D(turn, at)
	parent.add_child(holder)
	var net := MeshInstance3D.new()
	var quad := QuadMesh.new()
	quad.size = Vector2(size + 0.6, 2.8)
	net.mesh = quad
	var m: StandardMaterial3D = _chain_link().duplicate()
	m.uv1_scale = Vector3(quad.size.x / 0.8, quad.size.y / 0.8, 1)
	net.material_override = m
	net.position.y = 1.4
	holder.add_child(net)
	var post := CylinderMesh.new()
	post.top_radius = 0.045
	post.bottom_radius = 0.045
	post.height = 3.0
	post.radial_segments = 8
	post.material = LevelPieces.material("dark")
	var n := int(size / 4.0)
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = post
	mm.instance_count = n + 2
	for i in n + 1:
		mm.set_instance_transform(i, Transform3D(Basis(), Vector3(lerpf(-size / 2.0, size / 2.0, float(i) / n), 1.5, 0)))
	# the rail along the top
	mm.set_instance_transform(n + 1, Transform3D(Basis(Vector3.BACK, PI / 2.0) * Basis.from_scale(Vector3(0.8, size / 3.0, 0.8)), Vector3(0, 2.82, 0)))
	var posts := MultiMeshInstance3D.new()
	posts.multimesh = mm
	holder.add_child(posts)


static func _chain_link() -> StandardMaterial3D:
	if _fence_mat == null:
		var n := 128
		var img := Image.create(n, n, false, Image.FORMAT_RGBA8)
		for y in n:
			for x in n:
				var a := absf(fposmod((x + y) / 16.0, 2.0) - 1.0) * 16.0
				var b := absf(fposmod((x - y) / 16.0, 2.0) - 1.0) * 16.0
				var d := minf(a, b)
				img.set_pixel(x, y, Color(0.5, 0.52, 0.54, clampf(2.3 - d, 0.0, 1.0)))
		img.generate_mipmaps()
		_fence_mat = StandardMaterial3D.new()
		_fence_mat.albedo_texture = ImageTexture.create_from_image(img)
		_fence_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_fence_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
		_fence_mat.metallic = 0.4
		_fence_mat.roughness = 0.5
		_fence_mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	return _fence_mat
