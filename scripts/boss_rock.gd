class_name BossRock
extends Node3D
## A lump of ground the boss threw. It flies in an arc to one spot; whoever stands near it when it lands gets hurt.
## Every computer flies its own and only checks its own player (see Boss.hit_around).

const SPEED := 17.0

var game: Node
var from := Vector3.ZERO
var to := Vector3.ZERO

var _t := 0.0
var _long := 1.0
var _spin := Vector3(randf_range(3, 7), randf_range(-3, 3), randf_range(-4, 4))
var _rock: Node3D
var _shadow: Decal

static var _mesh: ArrayMesh
static var _mat: StandardMaterial3D


## Seconds in the air for a throw this far.
static func flight(dist: float) -> float:
	return clampf(dist / SPEED, 0.45, 1.6)


static func make_rock() -> Node3D:
	if _mesh == null:
		_mesh = _lump()
		_mat = StandardMaterial3D.new()
		_mat.albedo_color = Color(0.23, 0.21, 0.19)
		_mat.roughness = 0.95
		var n := NoiseTexture2D.new()
		n.width = 256
		n.height = 256
		n.seamless = true
		n.as_normal_map = true
		n.bump_strength = 14.0
		n.noise = FastNoiseLite.new()
		(n.noise as FastNoiseLite).frequency = 0.03
		_mat.normal_enabled = true
		_mat.normal_texture = n
		_mat.uv1_triplanar = true
		_mat.uv1_scale = Vector3.ONE * 2.0
	var root := Node3D.new()
	var mi := MeshInstance3D.new()
	mi.mesh = _mesh
	mi.material_override = _mat
	mi.scale = Vector3.ONE * 1.35
	root.add_child(mi)
	return root


## A broken lump of concrete: a ball with flat faces cut off it in random directions.
static func _lump() -> ArrayMesh:
	var rng := RandomNumberGenerator.new()
	rng.seed = 5
	var cuts := []
	for i in 15:
		cuts.append([Vector3(rng.randfn(), rng.randfn(), rng.randfn()).normalized(), rng.randf_range(0.17, 0.27)])
	var ball := SphereMesh.new()
	ball.radius = 0.32
	ball.height = 0.64
	ball.radial_segments = 28
	ball.rings = 16
	var arr := ball.get_mesh_arrays()
	var v: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
	for i in v.size():
		for c in cuts:
			var over: float = v[i].dot(c[0]) - float(c[1])
			if over > 0.0:
				v[i] -= (c[0] as Vector3) * over
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	st.set_smooth_group(-1)
	for i: int in arr[Mesh.ARRAY_INDEX]:
		st.add_vertex(v[i])
	st.generate_normals()
	return st.commit()


func _ready() -> void:
	_long = flight(from.distance_to(to))
	_rock = make_rock()
	add_child(_rock)
	_rock.global_position = from
	# a dark spot where it's going to land, so you can get out from under it
	_shadow = Decal.new()
	_shadow.texture_albedo = FX._soft_dot()
	_shadow.modulate = Color(0.0, 0.0, 0.0, 0.8)
	_shadow.size = Vector3(1, 1.0, 1) * Vector3(Boss.ROCK_REACH * 1.5, 1.0, Boss.ROCK_REACH * 1.5)
	add_child(_shadow)
	_shadow.global_position = to


func _process(delta: float) -> void:
	_t += delta / _long
	var k := minf(_t, 1.0)
	var p := from.lerp(to, k)
	p.y += sin(k * PI) * (0.6 + from.distance_to(to) * 0.10)
	_rock.global_position = p
	_rock.rotation += _spin * delta
	_shadow.modulate.a = 0.25 + 0.6 * k
	if _t < 1.0:
		return
	Sfx.play_at("boss_rubble", to + Vector3.UP * 0.3, 4.0, randf_range(0.9, 1.05))
	FX.ground_hit(get_parent(), to, Boss.ROCK_REACH)
	Boss.hit_around(game, to, Boss.ROCK_REACH, Boss.ROCK_DAMAGE, false, from)
	queue_free()
