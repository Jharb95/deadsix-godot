extends Node
func _ready() -> void:
	_go.call_deferred()
func _go() -> void:
	var out := OS.get_cmdline_user_args()[0]
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await get_tree().create_timer(1.5).timeout
	g.set_process(false)
	var p: Player = g.player
	var spots := [[Vector3(0, 0.2, 2), 0.0], [Vector3(18, 0.2, -12), -0.8], [Vector3(-20, 0.2, 14), 2.3]]
	for i in spots.size():
		p.global_position = spots[i][0]
		p.rotation.y = spots[i][1]
		await get_tree().create_timer(0.4).timeout
		var im := get_viewport().get_texture().get_image()
		im.get_region(Rect2i(im.get_width() - 240, 0, 240, 230)).save_png("%s/mm_%d.png" % [out, i])
	get_viewport().get_texture().get_image().save_png("%s/mm_full.png" % out)
	get_tree().quit()
