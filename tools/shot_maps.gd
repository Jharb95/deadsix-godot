extends Node3D
## Dev tool: takes the map pictures for the menus. Needs a screen. Run it again when a map changes.
##   godot --path . --resolution 1280x864 res://tools/shot_maps.tscn
## Then open the project once, so Godot imports the pictures.

const VIEWS := {      # map id -> where the camera is, and what it looks at
	"downtown": [Vector3(3.0, 2.4, 16.0), Vector3(-1.5, 3.4, -14.0)],
	"lab": [Vector3(0.0, 1.9, 9.0), Vector3(0.0, 1.4, -8.0)],
	"city": [Vector3(-14.0, 2.6, 38.0), Vector3(12.0, 5.5, -10.0)],
}


func _ready() -> void:
	Settings.quality = 2
	for id in VIEWS:
		var map := Maps.make(id)
		add_child(map)
		var env := map.get_node_or_null("WorldEnvironment") as WorldEnvironment
		Settings.apply_quality(env.environment if env else null, map.get_node_or_null("Sun"))
		var cam := Camera3D.new()
		cam.fov = 62
		add_child(cam)
		cam.look_at_from_position(VIEWS[id][0], VIEWS[id][1])
		cam.make_current()
		for i in 12:
			await get_tree().process_frame
		await RenderingServer.frame_post_draw
		var img := get_viewport().get_texture().get_image()
		img.resize(640, 432, Image.INTERPOLATE_LANCZOS)
		img.save_jpg("res://assets/ui/map_%s.jpg" % id, 0.9)
		map.free()
		cam.free()
	get_tree().quit()
