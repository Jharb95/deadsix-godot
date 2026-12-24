extends SceneTree
## Turns what bake_light.py wrote into maps/city/light_*.res.  -- <folder>


func _initialize() -> void:
	var from: String = OS.get_cmdline_user_args()[0]
	for name: String in ["outside", "inside"]:
		var s := FileAccess.get_file_as_string("%s/%s.txt" % [from, name]).split(" ")
		var img := Image.create_from_data(int(s[0]), int(s[1]) * int(s[2]), false, Image.FORMAT_RGB8, FileAccess.get_file_as_bytes("%s/%s.raw" % [from, name]))
		img.set_meta("slices", int(s[2]))
		print(name, " ", error_string(ResourceSaver.save(img, "res://maps/city/light_%s.res" % name, ResourceSaver.FLAG_COMPRESS)))
	quit()
