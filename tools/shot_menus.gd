extends Node
## Dev tool: pictures of the menus. Needs a screen.
##   godot --path . --resolution 1600x900 res://tools/shot_menus.tscn -- <out_dir> [menu pvp maps online settings levels pause scores builder]

class Driver extends Node:
	var out := ""
	var which := []

	func shot(n: String) -> void:
		for i in 5:
			await get_tree().process_frame
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_jpg("%s/%s.jpg" % [out, n], 0.93)
		print("SHOT ", n)

	func _ready() -> void:
		process_mode = Node.PROCESS_MODE_ALWAYS
		_go.call_deferred()

	func _go() -> void:
		Settings.quality = 0
		for n in which:
			var scene: String = {"pause": "pvp", "scores": "pvp"}.get(n, "main_menu")
			get_tree().change_scene_to_file("res://scenes/%s.tscn" % scene)
			for i in 4:
				await get_tree().process_frame
			var m := get_tree().current_scene
			match n:
				"pvp": m._open_pvp()
				"maps": m._open_maps()
				"online": m._open_online()
				"settings": m._open_settings()
				"levels": m._open_levels()
				"pause": m.set_paused(true)
				"scores": Input.action_press("scoreboard")
				"builder":
					m._open_levels()
					m._levels._make(LevelData.example())      # makes a map: use another XDG_DATA_HOME
					for i in 6:
						await get_tree().process_frame
			await shot(n)
			Input.action_release("scoreboard")
		get_tree().quit()


func _ready() -> void:
	var args := OS.get_cmdline_user_args()
	var d := Driver.new()
	d.out = args[0]
	d.which = args.slice(1) if args.size() > 1 else ["menu", "pvp", "maps", "online", "settings", "levels", "pause", "scores"]
	get_tree().root.add_child.call_deferred(d)
