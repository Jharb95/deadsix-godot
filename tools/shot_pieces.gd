extends Node
## Dev tool: a close picture of every piece in the level builder, one file each, and its size in meters.
##     godot --path . --resolution 640x480 res://tools/shot_pieces.tscn -- <folder> [piece piece ...]
## Without piece names it does them all (guns and markers left out).

func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var ids := args.slice(1)
	if ids.is_empty():
		for id: String in LevelPieces.LIST:
			if not LevelPieces.info(id)["cat"] in ["Ready-made", "Zombies", "Guns"]:
				ids.append(id)
	var we := WorldEnvironment.new()
	we.environment = LevelSky.environment("day")
	get_tree().root.add_child(we)
	var sun := LevelSky.sun("day")
	sun.rotation_degrees = Vector3(-38, 58, 0)          # over your left shoulder
	get_tree().root.add_child(sun)
	var ground := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2.ONE * 60.0
	ground.mesh = pm
	ground.position.y = -0.012
	ground.material_override = LevelPieces.material("asphalt")
	get_tree().root.add_child(ground)
	var cam := Camera3D.new()
	cam.fov = 40
	get_tree().root.add_child(cam)
	cam.make_current()
	for id in ids:
		var n := LevelPieces.make(id, LevelPieces.Mode.GAME)
		get_tree().root.add_child(n)
		var b := LevelPieces.bounds_of(n)
		print("PIECE %s size %.2v from %.2v" % [id, b.size, b.position])
		var flat := b.size.y < 0.1
		var dir := Vector3(0.62, 1.1 if flat else 0.42, 0.95).normalized()
		cam.position = b.get_center() + dir * (b.size.length() * (1.25 if not flat else 1.1) + 0.15)
		cam.look_at(b.get_center())
		for f in 4:
			await get_tree().process_frame
		get_tree().root.get_texture().get_image().save_jpg("%s/%s.jpg" % [args[0], id], 0.92)
		n.free()
	get_tree().quit()
