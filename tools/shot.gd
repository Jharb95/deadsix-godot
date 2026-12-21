extends SceneTree
## Test helper: loads a scene, renders it from a few camera spots, saves PNGs.
## godot --path . -s res://tools/shot.gd -- <scene> <out_prefix> x,y,z,yaw,pitch ...
func _initialize() -> void:
	process_frame.connect(_go, CONNECT_ONE_SHOT)

func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var scene: Node = load(args[0]).instantiate()
	get_root().add_child(scene)
	var cam := Camera3D.new()
	cam.fov = 75
	get_root().add_child(cam)
	cam.make_current()
	for i in range(2, args.size()):
		var v := args[i].split(",")
		cam.position = Vector3(float(v[0]), float(v[1]), float(v[2]))
		cam.rotation_degrees = Vector3(float(v[4]), float(v[3]), 0)
		for f in 6:
			await process_frame
		get_root().get_texture().get_image().save_png("%s_%d.png" % [args[1], i - 1])
	quit()
