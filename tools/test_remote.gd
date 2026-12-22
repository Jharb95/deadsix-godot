extends Node3D
## Renders another player's model (standing, walking, downed) to check the gun.

func _ready() -> void:
	var map: Node3D = load(Maps.scene("downtown")).instantiate()
	add_child(map)
	var cam := Camera3D.new()
	add_child(cam)
	var guns := ["m4", "jericho", "m870", "barrett"]
	var rs: Array = []
	for i in guns.size():
		var r := RemotePlayer.new()
		r.player_name = "P%d" % i
		add_child(r)
		r.global_position = Vector3(-1.5 + i, 0, 0)
		r.apply_state(r.global_position, 0.6, 0.0, 0.0, guns[i], true, false, 500)
		rs.append(r)
	(rs[1] as RemotePlayer).apply_state(Vector3(-0.5, 0, 0), 0.6, 4.0, 0.0, "jericho", true, false, 500)
	cam.global_position = Vector3(-1.2, 1.4, -2.4)
	cam.look_at(Vector3(0, 1.0, 0))
	for i in 40:
		await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("/home/claude/dsgtest/remote_front.png")
	cam.global_position = Vector3(3.0, 1.4, 0.5)
	cam.look_at(Vector3(0, 1.0, 0))
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("/home/claude/dsgtest/remote_side.png")
	(rs[0] as RemotePlayer).apply_state(Vector3(-1.5, 0, 0), 0.6, 0.0, 0.0, "m4", false, true, 500)
	for i in 30:
		await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("/home/claude/dsgtest/remote_down.png")
	get_tree().quit()
