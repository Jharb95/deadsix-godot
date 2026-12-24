extends Node3D
## Takes pictures of the city. Needs a screen.
##   godot --path . --resolution 960x540 res://tools/city/shot.tscn -- <folder> name:x,y,z:tx,ty,tz ...


func _ready() -> void:
	var args := OS.get_cmdline_user_args()
	var map: Node3D = (load("res://maps/city.scn") as PackedScene).instantiate()
	add_child(map)
	var cam := Camera3D.new()
	cam.fov = 75
	cam.far = 420
	add_child(cam)
	cam.make_current()
	for a in args.slice(1):
		var p := a.split(":")
		var f := p[1].split_floats(",")
		var t := p[2].split_floats(",")
		cam.look_at_from_position(Vector3(f[0], f[1], f[2]), Vector3(t[0], t[1], t[2]))
		for i in 5:
			await get_tree().process_frame
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_jpg("%s/%s.jpg" % [args[0], p[0]], 0.92)
		print(p[0], "  draws ", Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME), "  triangles ", Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME))
	get_tree().quit()
