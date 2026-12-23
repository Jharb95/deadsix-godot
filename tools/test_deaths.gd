extends Node3D
## Dev tool: kills zombies in the middle of walking and running, and checks that they fall
## over backwards, don't come apart or sink through the floor, and disappear afterwards.
##   godot --headless --fixed-fps 60 --path . res://tools/test_deaths.tscn
##   godot --fixed-fps 30 --resolution 1280x420 --path . res://tools/test_deaths.tscn -- out.png [walk|run] [front|side]
## The second one saves a strip of pictures of one fall per kind of zombie.

const KINDS := ["walker", "brute", "runner"]


func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	seed(6)
	var floor_body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	cs.shape = BoxShape3D.new()
	cs.shape.size = Vector3(400, 1, 400)
	floor_body.add_child(cs)
	floor_body.position.y = -0.5
	add_child(floor_body)
	var args := OS.get_cmdline_user_args()
	if args.is_empty():
		await _check()
	else:
		await _strip(args)
	get_tree().quit()


func _make(kind: String, runs: bool, at: Vector3) -> Zombie:
	var z := Zombie.new()
	z.setup(kind, 1, null, null)
	z.runs = runs
	z.speed = (3.7 if runs else 1.1) * float(Zombie.TYPES[kind]["speed"])
	z.position = at
	add_child(z)
	z.rising = 0.0
	z._model.position.y = 0.0
	z._agent.avoidance_enabled = false
	z.set_physics_process(false)
	z._pace = z.speed
	z._move_anim(runs, z.speed, 0.1)
	z.velocity = -z.global_basis.z * z.speed
	return z


func _check() -> void:
	var bad := 0
	for kind in KINDS:
		for runs in [false, true]:
			var zs: Array[Zombie] = []
			for i in 16:
				zs.append(_make(kind, runs, Vector3(i * 5.0, 0, 0)))
			await get_tree().create_timer(0.4).timeout
			for z in zs:
				z.take_hit(99999.0, randf() < 0.5, z.global_position + Vector3.UP, Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized(), null)
			var fastest := 0.0
			var gap := 0.0
			var lowest := 9.0
			var knee := Vector2(999, -999)
			for f in 150:
				await get_tree().physics_frame
				for z in zs:
					var r = z._ragdoll
					for n in r._bodies:
						fastest = maxf(fastest, r._bodies[n].linear_velocity.length())
						lowest = minf(lowest, r._bodies[n].global_position.y)
					if r._bodies.is_empty():
						continue
					var sk: Skeleton3D = r.get_skeleton()
					for s in [".L", ".R"]:
						gap = maxf(gap, _apart(r, sk, z, "upperleg02" + s, "lowerleg01" + s, "lowerleg01" + s))
						gap = maxf(gap, _apart(r, sk, z, "root", "upperleg02" + s, "upperleg01" + s))
						gap = maxf(gap, _apart(r, sk, z, "spine01", "upperarm02" + s, "upperarm01" + s))
						if f > 5:
							var k := _bend(r, sk, "upperleg02" + s, "lowerleg01" + s, Vector3.RIGHT)
							knee = Vector2(minf(knee.x, k), maxf(knee.y, k))
			var on_back := 0
			var flat := 0
			var fell := 0.0
			for z in zs:
				var r = z._ragdoll
				var chest := _spot(r, "spine01")
				var hips := _spot(r, "root")
				fell += (chest - z.global_position).dot(z.global_basis.z) / zs.size()
				if (chest - hips).dot(z.global_basis.z) > 0.0:
					on_back += 1
				if chest.y < 0.45 and hips.y < 0.45:
					flat += 1
			print("TEST %s %s: %d/16 fell backwards, %d/16 lying flat, chest %.2f m behind; joints apart %.3f m, lowest %.2f m, fastest %.1f m/s, knees %.0f to %.0f" % [kind, "running" if runs else "walking", on_back, flat, fell, gap, lowest, fastest, knee.x, knee.y])
			bad += (16 - on_back) + (16 - flat) + int(gap > 0.05) + int(lowest < -0.05)
			await get_tree().create_timer(4.5).timeout
			var left := zs.filter(func(z): return is_instance_valid(z)).size()
			bad += left
			if left:
				print("TEST   %d bodies did not disappear" % left)
	print("TEST %s" % ("all good" if bad == 0 else "%d PROBLEMS" % bad))


func _spot(r, part: String) -> Vector3:
	if not r._bodies.is_empty():
		return r._bodies[part].global_position
	var sk: Skeleton3D = r.get_skeleton()
	for f in r._frozen:
		if f[0] == sk.find_bone(part):
			return sk.global_transform * f[1].origin
	return Vector3.ZERO


## How far apart the two sides of a joint are.
func _apart(r, sk: Skeleton3D, z: Zombie, a: String, b: String, joint: String) -> float:
	var at := sk.get_bone_global_rest(sk.find_bone(joint)).origin
	var size: float = z._model.scale.x
	var pa: Vector3 = r._bodies[a].global_transform * r._local(sk.get_bone_global_rest(sk.find_bone(a)), Basis.IDENTITY, at, size).origin
	var pb: Vector3 = r._bodies[b].global_transform * r._local(sk.get_bone_global_rest(sk.find_bone(b)), Basis.IDENTITY, at, size).origin
	return pa.distance_to(pb)


## Degrees a hinge is folded from rest.
func _bend(r, sk: Skeleton3D, a: String, b: String, axis: Vector3) -> float:
	var ra := sk.get_bone_global_rest(sk.find_bone(a)).basis.orthonormalized()
	var rb := sk.get_bone_global_rest(sk.find_bone(b)).basis.orthonormalized()
	var qa: Basis = r._bodies[a].global_basis * ra.inverse()
	var qb: Basis = r._bodies[b].global_basis * rb.inverse()
	var d := (qa.inverse() * qb).get_rotation_quaternion()
	if d.w < 0.0:
		d = -d
	return rad_to_deg(2.0 * atan2(Vector3(d.x, d.y, d.z).dot(axis), d.w))


func _strip(args: PackedStringArray) -> void:
	var env := WorldEnvironment.new()
	env.environment = Environment.new()
	env.environment.background_mode = Environment.BG_COLOR
	env.environment.background_color = Color(0.5, 0.53, 0.57)
	env.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.environment.ambient_light_color = Color.WHITE
	env.environment.ambient_light_energy = 0.6
	add_child(env)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, 60, 0)
	add_child(sun)
	var ground := MeshInstance3D.new()
	ground.mesh = PlaneMesh.new()
	ground.mesh.size = Vector2(60, 60)
	ground.material_override = StandardMaterial3D.new()
	ground.material_override.albedo_color = Color(0.3, 0.31, 0.33)
	add_child(ground)
	var cam := Camera3D.new()
	add_child(cam)
	cam.projection = Camera3D.PROJECTION_ORTHOGONAL
	cam.size = 2.7
	cam.make_current()
	var runs := args.size() > 1 and args[1] == "run"
	var rows: Array[Image] = []
	for kind in KINDS:
		var z := _make(kind, runs, Vector3.ZERO)
		if args.size() > 2 and args[2] == "front":
			cam.look_at_from_position(Vector3(1.5, 3.0, -6), Vector3(0, 0.8, 0.5))
		else:
			cam.look_at_from_position(Vector3(6, 1.6, 0.75), Vector3(0, 1.0, 0.75))
		await get_tree().create_timer(0.3).timeout
		z.take_hit(99999.0, false, Vector3.UP, Vector3.BACK, null)
		var row: Image
		for shot in 7:
			await RenderingServer.frame_post_draw
			var img := get_viewport().get_texture().get_image()
			var w := int(img.get_height() * 1.3)
			if row == null:
				row = Image.create(w * 7, img.get_height(), false, img.get_format())
			row.blit_rect(img, Rect2i((img.get_width() - w) / 2, 0, w, img.get_height()), Vector2i(w * shot, 0))
			await get_tree().create_timer([0.13, 0.13, 0.17, 0.2, 0.3, 0.8, 0.0][shot]).timeout
		rows.append(row)
		z.free()
	var all := Image.create(rows[0].get_width(), rows[0].get_height() * rows.size(), false, rows[0].get_format())
	for i in rows.size():
		all.blit_rect(rows[i], Rect2i(Vector2i.ZERO, rows[i].get_size()), Vector2i(0, i * rows[i].get_height()))
	all.save_png(args[0])
