extends Node3D
## Renders the three zombie models playing each animation, in the downtown map.

func _ready() -> void:
	var map: Node3D = load(Maps.scene("downtown")).instantiate()
	add_child(map)
	var cam := Camera3D.new()
	add_child(cam)
	cam.fov = 50
	var zs: Array = []
	var kinds := ["walker", "brute", "runner"]
	for i in 3:
		var z := Zombie.new()
		z.kind = kinds[i]
		z.setup(kinds[i], 1, null, null)
		z.position = Vector3(-1.6 + i * 1.6, 0, 0)
		add_child(z)
		z.rising = 0.0
		z.set_physics_process(false)
		z._model.position.y = 0
		z.rotation.y = 0.0
		zs.append(z)
	cam.global_position = Vector3(1.2, 1.4, -4.6)
	cam.look_at(Vector3(0, 0.95, 0))
	var out := "/home/claude/dsgtest/zm"
	DirAccess.make_dir_recursive_absolute(out)
	for a in ["Idle", "Walk", "Run", "Punch", "Death", "Crawl"]:
		for z in zs:
			z._anim_now = ""
			z._play(a, 0.0, 1.0)
		for f in 25:
			await get_tree().process_frame
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png("%s/%s.png" % [out, a])
		if a == "Death":
			await get_tree().create_timer(1.8).timeout
			await RenderingServer.frame_post_draw
			get_viewport().get_texture().get_image().save_png("%s/Death_end.png" % out)
	# close-up for the head twitch and the shirt
	for z in zs:
		z._anim_now = ""
		z._play("Walk", 0.0, 1.0)
	cam.global_position = Vector3(0.0, 1.6, -1.5)
	cam.look_at(Vector3(0, 1.4, 0))
	for i in 4:
		await get_tree().create_timer(0.35).timeout
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_png("%s/close%d.png" % [out, i])
	get_tree().quit()
