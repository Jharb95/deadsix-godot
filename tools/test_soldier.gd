extends Node3D
## Dev tool: pictures of the soldier other players see, without loading a map.
##   godot --path . --resolution 1500x1000 res://tools/test_soldier.tscn -- <out.png> <views> <who> [who ...]
## views: angles in degrees, one row each, for example 150,90,-90,20 (180 = facing you, 90 = facing left)
## who:   one column each, gun:what:what... for example  ak47:aim  m4:go=0,7:sprint:phase=0.25  barrett:reload=0.4:empty
##        go=<metres a second to the left>,<forward>   pitch=<degrees>   look=plo (or idf)   also crouch, air, plate=, knife=, stab=, kick, down
##
##   godot --headless --path . res://tools/test_soldier.tscn -- check
## (add gun names to check only those) measures every gun in every pose: does the stock go into the body, do both hands reach, is the eye
## behind the sights. With "fit" instead of "check" it also looks for the best "fit" for SoldierBody.STOCKS.

const POSES := ["", "aim", "aim:pitch=35", "aim:pitch=-35", "aim:crouch", "aim:go=0,2.8", "aim:go=-2.8,0", "aim:go=2.8,0",
	"go=0,4.6", "go=0,4.6:phase=0.5", "go=0,7:sprint", "go=0,7:sprint:phase=0.5", "crouch", "crouch:go=0,2.5",
	"reload=0.1", "reload=0.5"]


class Doll extends RemotePlayer:
	var go := Vector2.ZERO
	var phase := -1.0
	var kick := false

	func _travel(_delta: float) -> Vector3:
		return global_basis * Vector3(-go.x, 0, -go.y)

	func pose(what: PackedStringArray) -> void:
		var doing := 0
		var c := 0.0
		var p := 0.0
		var progress := -1.0
		for w in what.slice(1):
			var v := w.get_slice("=", 1)
			match w.get_slice("=", 0):
				"go": go = Vector2(float(v.get_slice(",", 0)), float(v.get_slice(",", 1)))
				"pitch": p = deg_to_rad(float(v))
				"phase": phase = float(v)
				"aim": doing |= AIMING
				"sprint": doing |= SPRINTING
				"air": doing |= IN_AIR
				"empty": doing |= EMPTY
				"crouch": c = 1.0
				"kick": kick = true
				"down": downed = true
				"reload": doing |= RELOADING; progress = float(v)
				"plate": doing |= PLATING; progress = float(v)
				"knife": doing |= KNIFING; progress = float(v)
				"stab": doing |= KNIFING | STABBING; progress = float(v)
		apply_state(global_position, rotation.y, go.length(), c, what[0], not downed, downed, 0, p, doing, progress)
		_label.visible = false
		set_process(false)
		for i in 40:
			_process(0.05)
			if _reload >= 0.0:
				_reload = progress
				_hold.reload = progress
			if doing & KNIFING:
				_knife = progress
				_hold.knife = progress
			if phase >= 0.0:
				_hold._phase = phase
		if kick:
			_hold.shot()


func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	if args[0] == "check" or args[0] == "fit":
		find_fits = args[0] == "fit"
		await _check(Array(args.slice(1)) if args.size() > 1 else WeaponData.WEAPONS.keys())
	else:
		await _pictures(args)
	get_tree().quit()


func _pictures(args: PackedStringArray) -> void:
	var views := args[1].split(",")
	var who := args.slice(2)
	var world := WorldEnvironment.new()
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0.5, 0.53, 0.56)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.9, 0.93, 1.0)
	env.ambient_light_energy = 1.1
	world.environment = env
	add_child(world)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-40, -30, 0)
	sun.light_energy = 2.2
	add_child(sun)
	var size := get_viewport().get_visible_rect().size
	var tall := 2.05
	var wide := tall * (0.5 if views.size() == 1 else 1.0) * views.size() * size.x / size.y / who.size()
	for r in views.size():
		for c in who.size():
			var d := Doll.new()
			for w in who[c].split(":"):
				if w.begins_with("look="):
					d.look = w.get_slice("=", 1)
			add_child(d)
			d.global_position = Vector3((c + 0.5) * wide, -(r + 1) * tall + 0.06, 0)
			d.rotation.y = deg_to_rad(float(views[r]))
			d.pose(who[c].split(":"))
	var cam := Camera3D.new()
	add_child(cam)
	cam.projection = Camera3D.PROJECTION_ORTHOGONAL
	cam.size = tall * views.size()
	cam.position = Vector3(who.size() * wide / 2.0, -tall * views.size() / 2.0, 20)
	if views.size() == 1:         # one row: only the upper body
		cam.size = tall * 0.5
		cam.position.y += tall * 0.27
	for i in 2:
		await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(args[0])


func _check(ids: Array) -> void:
	var bad := 0
	for id in ids:
		for pose in POSES:
			var d := Doll.new()
			add_child(d)
			d.pose((id + ":" + pose).split(":", false))
			# the skeleton goes back to its unposed self after every frame, so measure right when it's posed
			var result := [0]
			var skel := d._hold.get_skeleton()
			skel.skeleton_updated.connect(func(): result[0] = _measure(d, id, pose), CONNECT_ONE_SHOT)
			await get_tree().process_frame
			await get_tree().process_frame
			bad += result[0]
			d.free()
		_print_fit(id)
	print("CHECK %s, %d problems" % ["FAILED" if bad else "OK", bad])


func _measure(d: Doll, id: String, pose: String) -> int:
	var skel: Skeleton3D = d._hold.get_skeleton()
	var tris := _shoulder_skin(d, skel)
	var gun: Transform3D = d.global_transform.affine_inverse() * d._gun.global_transform
	var text := ""
	# the back of the stock: how far is it inside the body?
	if SoldierBody.STOCKS.has(id):
		var butt: Vector3 = SoldierBody.STOCKS[id]["butt"]
		var axis := gun.basis.z
		for part in tris:
			var body := TriangleMesh.new()
			body.create_from_faces(tris[part])
			var deep := 0.0
			for y in [-0.045, 0.0, 0.045]:
				for x in [-0.012, 0.012]:
					var end := gun * (butt + Vector3(x, y, 0))
					# from well in front of the stock's end, back towards it: hitting skin first means it's inside
					var hit := body.intersect_segment(end - axis * 0.16, end)
					if not hit.is_empty():
						deep = maxf(deep, end.distance_to(hit["position"]))
					elif part == "Uniform" and pose.begins_with("aim") and x > 0.0 and y == 0.0:
						var gap := body.intersect_segment(end, end + axis * 0.15)
						text += "  gap %.0f" % (1000.0 * end.distance_to(gap["position"]) if not gap.is_empty() else 999.0)
			if deep > 0.012:
				text += "  STOCK %.0f mm IN %s" % [deep * 1000.0, part.to_upper()]
		if find_fits and pose.begins_with("aim"):
			_try_fits(id, gun, butt, tris)
	for s in ["R"] if WeaponData.one_handed(id) else ["L", "R"]:
		if pose.contains("reload") or (pose.contains("sprint") and not SoldierBody.STOCKS.has(id)):
			break
		var hand := (d.global_transform.affine_inverse() * skel.global_transform * skel.get_bone_global_pose(skel.find_bone("wrist." + s))).origin
		var want := gun * (ArmIK.grip(id, s)["wrist"] as Transform3D).origin
		var off := hand - want
		var along := off.dot(gun.basis.z) if s == "L" else 0.0
		var miss := (off - gun.basis.z * along).length()
		if miss > 0.012 or along > 0.14:
			text += "  %s HAND OFF %.0f mm" % [s, miss * 1000.0]
		elif along > 0.02:
			text += "  slid %.0f" % (along * 1000.0)
	if pose.begins_with("aim") and SoldierBody.STOCKS.has(id):
		text += "  eye %.0f %s" % [d._hold.miss_now.length() * 1000.0, (d._hold.miss_now * 1000.0).round()]
	print("%-8s %-28s%s" % [id, pose, text])
	return 1 if text.contains("STOCK") or text.contains("HAND OFF") else 0


var find_fits := false
var _fits := {}          # gun -> {nudge: how much of the stock is still inside, over all poses}


## Tries small nudges, to find the "fit" for SoldierBody.STOCKS.
func _try_fits(id: String, gun: Transform3D, butt: Vector3, tris: Dictionary) -> void:
	var fits: Dictionary = _fits.get_or_add(id, {})
	var bodies := []
	for part in tris:
		var body := TriangleMesh.new()
		body.create_from_faces(tris[part])
		bodies.append(body)
	for x in [0.0, 0.01, 0.02, 0.03]:
		for y in [-0.01, 0.0]:
			for z in [0.02, 0.0, -0.02, -0.04, -0.06]:
				var n := Vector3(x, y, z)
				var sum := 0.0
				for body in bodies:
					for up in [-0.045, 0.0, 0.045]:
						for side in [-0.012, 0.012]:
							var end := gun * (butt + n + Vector3(side, up, 0))
							var hit: Dictionary = body.intersect_segment(end - gun.basis.z * 0.16, end)
							if not hit.is_empty():
								sum += maxf(0.0, end.distance_to(hit["position"]) - 0.008)
				fits[n] = fits.get(n, 0.0) + sum


func _print_fit(id: String) -> void:
	if not _fits.has(id):
		return
	var best := Vector3.ZERO
	var least := INF
	for n in _fits[id]:
		var cost: float = _fits[id][n] + (absf(n.x) * 1.5 + absf(n.y) + maxf(-n.z, 0.0) * 1.5 - minf(n.z, 0.0) * 0.0 - maxf(n.z, 0.0)) * 1.0
		if cost < least:
			least = cost
			best = n
	print("%-8s best extra nudge %s: %.0f mm left inside, now %.0f" % [id, best, _fits[id][best] * 1000.0, _fits[id][Vector3.ZERO] * 1000.0])


var _near := []          # [mesh, bind, bones, weights, points, triangles] around the right shoulder


## The skin, vest and straps around the right shoulder and chest, bent into the current pose.
## (Worked out by hand, because Godot can't do it without a graphics card.)
func _shoulder_skin(d: Doll, skel: Skeleton3D) -> Dictionary:
	if _near.is_empty():
		for n in ["Uniform", "Head", "Gear"]:
			var mi := d.find_child(n, true, false) as MeshInstance3D
			var arr := mi.mesh.surface_get_arrays(0)
			var pts: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
			var bones: PackedInt32Array = arr[Mesh.ARRAY_BONES]
			var weights: PackedFloat32Array = arr[Mesh.ARRAY_WEIGHTS]
			var per := bones.size() / pts.size()
			var index := {}
			var keep := []
			var tri := PackedInt32Array()
			var all: PackedInt32Array = arr[Mesh.ARRAY_INDEX]
			for t in range(0, all.size(), 3):
				var p := pts[all[t]]
				if p.x > 0.06 or p.x < -0.30 or p.y < 1.05 or p.y > 1.72 or p.z < 0.0:
					continue
				for k in 3:
					var i := all[t + k]
					if not index.has(i):
						index[i] = keep.size()
						keep.append([pts[i], bones.slice(i * per, i * per + per), weights.slice(i * per, i * per + per)])
					tri.append(index[i])
			_near.append([n, keep, tri])
	var out := {}
	var to := d.global_transform.affine_inverse() * skel.global_transform
	for m in _near:
		var skin := (d.find_child(m[0], true, false) as MeshInstance3D).skin
		var pose: Array[Transform3D] = []
		for i in skin.get_bind_count():
			var b := skin.get_bind_bone(i)
			if b < 0:
				b = skel.find_bone(skin.get_bind_name(i))
			pose.append(to * skel.get_bone_global_pose(b) * skin.get_bind_pose(i))
		var pts := PackedVector3Array()
		for v in m[1]:
			var p := Vector3.ZERO
			for k in v[1].size():
				if v[2][k] > 0.0:
					p += pose[v[1][k]] * (v[0] as Vector3) * v[2][k]
			pts.append(p)
		var faces := PackedVector3Array()
		for i in m[2]:
			faces.append(pts[i])
		out[m[0]] = faces
	return out
