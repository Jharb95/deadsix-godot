extends Node
## Dev tool: aims down sights with every gun and saves the middle of the screen.
## godot --path . res://tools/test_ads.tscn -- <out_dir>
func _ready() -> void:
	_go.call_deferred()

func _go() -> void:
	var out := OS.get_cmdline_user_args()[0]
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await get_tree().create_timer(0.5).timeout
	g.set_process(false)   # no rounds
	var p: Player = g.player
	p.pitch = deg_to_rad(4)
	# a dot exactly where bullets go
	var layer := CanvasLayer.new()
	layer.layer = 50
	get_tree().root.add_child(layer)
	var dot := ColorRect.new()
	dot.color = Color(0, 1, 0)
	dot.size = Vector2(2, 2)
	layer.add_child(dot)
	var ids: Array = OS.get_cmdline_user_args().slice(1) if OS.get_cmdline_user_args().size() > 1 else WeaponData.WEAPONS.keys()
	for id in ids:
		p.give_weapon(id)
		await get_tree().create_timer(0.8).timeout
		get_viewport().get_texture().get_image().save_png("%s/hip_%s.png" % [out, id])
		Input.action_press("aim")
		await get_tree().create_timer(0.9).timeout
		var vs := get_viewport().get_visible_rect().size
		dot.position = vs / 2.0 - Vector2(1, 1) + Vector2(0, 14)
		await get_tree().process_frame
		await get_tree().process_frame
		var img := get_viewport().get_texture().get_image()
		var c := img.get_size() / 2
		img.get_region(Rect2i(c.x - 160, c.y - 110, 320, 220)).save_png("%s/ads_%s.png" % [out, id])
		img.save_png("%s/adsfull_%s.png" % [out, id])
		Input.action_release("aim")
		await get_tree().create_timer(0.2).timeout
	get_tree().quit()
