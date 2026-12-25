extends SceneTree
## Writes the zombies' walks, runs and swings (assets/zombies/gaits_*.res and swipes_*.res) as text, so
## pack.py can put them inside the models for Unity.
##   godot --headless --path . -s res://tools/unity/dump_animations.gd -- <folder>

const EVERY := 1.0 / 30.0


func _init() -> void:
	var folder: String = OS.get_cmdline_user_args()[0]
	for kind in ["walker", "runner", "brute", "boss"]:
		var out := []
		for what in ["gaits", "swipes"]:
			var lib := load("res://assets/zombies/%s_%s.res" % [what, kind]) as AnimationLibrary
			for n in lib.get_animation_list():
				out.append(_dump(String(n), lib.get_animation(n)))
		var f := FileAccess.open("%s/%s.json" % [folder, kind], FileAccess.WRITE)
		f.store_string(JSON.stringify(out))
		print(kind, ": ", out.size())
	quit()


func _dump(title: String, a: Animation) -> Dictionary:
	var frames := maxi(1, roundi(a.length / EVERY))
	var tracks := []
	for i in a.get_track_count():
		var kind := a.track_get_type(i)
		var values := []
		for k in frames + 1:
			var t := a.length * k / frames
			match kind:
				Animation.TYPE_ROTATION_3D:
					var q := a.rotation_track_interpolate(i, t)
					values.append([q.x, q.y, q.z, q.w])
				Animation.TYPE_POSITION_3D:
					var p := a.position_track_interpolate(i, t)
					values.append([p.x, p.y, p.z])
		if not values.is_empty():
			var path := a.track_get_path(i)
			tracks.append({"bone": String(path.get_concatenated_subnames()), "rotation": kind == Animation.TYPE_ROTATION_3D, "values": values})
	var meta := {}
	for m in a.get_meta_list():
		meta[m] = a.get_meta(m)
	return {"name": title, "length": a.length, "loop": a.loop_mode != Animation.LOOP_NONE, "frames": frames, "tracks": tracks, "meta": meta}
