extends Node
## Dev tool: Lab Zeta: looks, and zombies climbing out of the sealed rooms.
func _ready() -> void:
	_go.call_deferred()
func _shot(out: String, n: String) -> void:
	await get_tree().process_frame
	await get_tree().process_frame
	get_viewport().get_texture().get_image().save_png("%s/%s.png" % [out, n])
func _go() -> void:
	var out := OS.get_cmdline_user_args()[0]
	Settings.map_id = "lab"
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await get_tree().create_timer(1.5).timeout
	g.set_process(false)
	var p: Player = g.player
	p.god = true
	await _shot(out, "lab_1_start")
	p.rotation.y = PI
	await _shot(out, "lab_2_back")
	print("TEST spawns %d, box spots %d, wall-buys %d" % [g.spawns.size(), g.box.spots.size() if g.box else 0, g.map.get_node("WallBuys").get_child_count()])
	# a zombie in the north-west sealed room, the player out in the lab
	p.global_position = Vector3(-24, 0.1, -16)
	var z := Zombie.new()
	z.setup("walker", 5, p, g)
	g.add_child(z)
	z.global_position = Vector3(-26, 0.05, -26)
	z.rising = 0.01
	z.runs = true
	z.speed = 3.5
	var vaulted := false
	for i in 40:
		await get_tree().create_timer(0.25).timeout
		if z._vault > 0.0 and not vaulted:
			vaulted = true
			print("TEST zombie climbing through the vent at ", z.global_position.snapped(Vector3.ONE * 0.1))
			p.look_at(z.global_position + Vector3.UP * 1.2, Vector3.UP)
			p.rotation.x = 0
			await _shot(out, "lab_3_vault")
	print("TEST zombie now %s, %.1f m from player, climbed=%s" % [z.global_position.snapped(Vector3.ONE * 0.1), z.global_position.distance_to(p.global_position), vaulted])
	g.debug_goto_box()
	await get_tree().create_timer(0.3).timeout
	await _shot(out, "lab_4_box")
	Settings.map_id = "downtown"
	Settings.save_settings()
	get_tree().quit()
