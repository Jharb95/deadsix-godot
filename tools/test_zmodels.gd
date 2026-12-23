extends Node3D
## Dev tool: pictures of the three zombies in a real map, whole and close up, mouth shut and open.
##   godot --fixed-fps 10 --resolution 1280x720 --path . res://tools/test_zmodels.tscn -- <out_dir> [map]

const KINDS := ["walker", "runner", "brute"]
const AT := Vector3(-1.4, 0, 8.5)      # a sunny spot on Downtown


func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var out: String = args[0] if args.size() > 0 else "user://zm"
	DirAccess.make_dir_recursive_absolute(out)
	add_child(Maps.make(args[1] if args.size() > 1 else "downtown"))
	var cam := Camera3D.new()
	add_child(cam)
	cam.make_current()
	var zs: Array[Zombie] = []
	for i in 3:
		var z := Zombie.new()
		z.setup(KINDS[i], 1, null, null)
		z.position = Vector3(-1.1 + i * 1.1, 0, 0) + AT
		add_child(z)
		z.rising = 0.0
		z.set_physics_process(false)
		z._agent.avoidance_enabled = false
		z._model.position.y = 0
		z.rotation.y = 0.0
		zs.append(z)
	cam.fov = 42
	for shot in [["Idle", 6], ["gaits/Walk_1", 6], ["gaits/Run_1", 5], ["swipes/Swipe_Both", 3], ["Death", 14]]:
		for z in zs:
			z._anim_now = ""
			z._play(shot[0], 0.0, 1.0)
		cam.look_at_from_position(AT + Vector3(0.7, 1.5, -3.9), AT + Vector3(0, 0.95, 0))
		await _snap(shot[1], "%s/%s.png" % [out, String(shot[0]).get_file()])
	cam.look_at_from_position(AT + Vector3(0.8, 1.5, 3.8), AT + Vector3(0, 0.95, 0))
	for z in zs:
		z._play("gaits/Walk_1", 0.0, 1.0)
	await _snap(6, out + "/back.png")
	cam.fov = 30
	for i in 3:
		var z := zs[i]
		var sk := z._model.find_child("Skeleton3D", true, false) as Skeleton3D
		z._play("Idle", 0.0, 1.0)
		for loud in [false, true]:
			if loud:
				z._jaw.say("zombie_scream1", 1.0)
			for f in 5:
				await get_tree().process_frame
			var head := sk.global_transform * sk.get_bone_global_pose(sk.find_bone("head"))
			var face := (head.basis * sk.get_bone_global_rest(sk.find_bone("head")).basis.inverse() * Vector3.BACK).normalized()
			var at := head.origin + Vector3.UP * 0.03 + face * 0.05
			cam.look_at_from_position(at + face * 0.72 + face.cross(Vector3.UP) * 0.22 + Vector3.UP * 0.03, at)
			await _snap(2, "%s/face_%s_%s.png" % [out, KINDS[i], "open" if loud else "shut"])
	get_tree().quit()


func _snap(frames: int, path: String) -> void:
	for f in frames:
		await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(path)
