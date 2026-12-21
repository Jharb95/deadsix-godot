extends Node
## Dev tool: can the player and a zombie walk from the road up onto the sidewalk?
func _ready() -> void:
	_go.call_deferred()

func _go() -> void:
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await get_tree().create_timer(0.5).timeout
	g.set_process(false)
	var p: Player = g.player
	for trial in [[Vector3(2.5, 0.1, 20), "move_right", "east curb"], [Vector3(-24, 0.1, -3.0), "move_forward", "north curb"], [Vector3(-3.0, 0.1, 24), "move_left", "west curb"]]:
		p.global_position = trial[0]
		p.rotation.y = 0
		p.velocity = Vector3.ZERO
		await get_tree().create_timer(0.3).timeout
		Input.action_press(trial[1])
		await get_tree().create_timer(1.6).timeout
		Input.action_release(trial[1])
		print("TEST player %s: from %s -> %s" % [trial[2], trial[0], p.global_position.snapped(Vector3.ONE * 0.01)])
	# zombie on the road, player up on the sidewalk
	p.global_position = Vector3(13, 0.3, 20)
	var z := Zombie.new()
	z.setup("walker", 3, p, g)
	g.add_child(z)
	z.global_position = Vector3(1.0, 0.1, 20)
	z.rising = 0.01
	z.runs = true
	z.speed = 3.6
	await get_tree().create_timer(4.5).timeout
	print("TEST zombie: now at %s, %.2f m from player (started 12 m away)" % [z.global_position.snapped(Vector3.ONE * 0.01), z.global_position.distance_to(p.global_position)])
	get_tree().quit()
