extends Node3D
## Dev tool: renders other players' soldiers in the map: standing, jogging, sprinting,
## crouching and downed, each with a different gun.
## godot --path . res://tools/test_remote.tscn -- <out_dir>

func _ready() -> void:
	var out: String = OS.get_cmdline_user_args()[0]
	var map: Node3D = load(Maps.scene("downtown")).instantiate()
	add_child(map)
	var cam := Camera3D.new()
	cam.fov = 45
	add_child(cam)
	# gun, speed, crouch, downed
	var who := [["ak47", 0.0, 0.0, false], ["m4", 4.6, 0.0, false], ["barrett", 7.0, 0.0, false], ["mp5", 0.0, 1.0, false], ["glock", 0.0, 0.0, false], ["m870", 0.0, 0.0, true]]
	for i in who.size():
		var r := RemotePlayer.new()
		r.player_name = "P%d" % (i + 1)
		add_child(r)
		r.global_position = Vector3(-3.0 + i * 1.2, 0, 0)
		r.apply_state(r.global_position, 0.5, who[i][1], who[i][2], who[i][0], not who[i][3], who[i][3], 500)
	for i in 30:
		await get_tree().process_frame
	var views := {"front": [Vector3(-0.8, 1.5, -6.5), Vector3(0, 1.0, 0)], "back": [Vector3(2.5, 1.7, 6.0), Vector3(0, 1.0, 0)],
		"close": [Vector3(-3.9, 1.6, -1.9), Vector3(-2.9, 1.25, 0)], "pistol": [Vector3(0.9, 1.5, -2.2), Vector3(1.75, 1.15, 0)]}
	for v in views:
		cam.global_position = views[v][0]
		cam.look_at(views[v][1])
		for i in 3:
			await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png("%s/remote_%s.png" % [out, v])
	get_tree().quit()
