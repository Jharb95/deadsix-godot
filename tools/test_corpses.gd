extends Node
## Dev tool: do living zombies walk over dead ones, and still keep apart from each other?
##   godot --headless --fixed-fps 60 --path . res://tools/test_corpses.tscn
##   godot --fixed-fps 10 --path . res://tools/test_corpses.tscn -- out.png   (saves a picture)

var _g: Node


func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	_g = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(_g)
	await get_tree().create_timer(0.6).timeout
	_g.set_process(false)                 # no rounds: only the zombies made here
	var p: Player = _g.player
	var home := p.global_position
	var fwd := -p.global_transform.basis.z
	var side := p.global_transform.basis.x
	var walkers: Array[Zombie] = []
	for i in 3:
		walkers.append(_spawn(home + fwd * 7.5 + side * (i - 1) * 0.9, p))
	var dead: Array[Zombie] = []
	for i in 7:                           # a row of bodies right across the way
		dead.append(_spawn(home + fwd * 5.0 + side * (i - 3) * 0.7, p))
	await get_tree().create_timer(0.2).timeout
	for z in dead:
		z.take_hit(99999.0, false, z.global_position + Vector3.UP, fwd, p)
	if not args.is_empty():
		var cam := Camera3D.new()
		add_child(cam)
		cam.look_at_from_position(home + fwd * 2.2 + side * 2.6 + Vector3.UP * 2.0, home + fwd * 5.0 + Vector3.UP * 0.6)
		cam.make_current()
	var crossed := {}
	var closest := 99.0
	var t := 0.0
	while t < 5.0:                        # the bodies sink away after 5 s
		await get_tree().physics_frame
		t += get_physics_process_delta_time()
		p.health = 100.0
		p.global_position = home
		p.velocity = Vector3.ZERO
		for i in 3:
			var at := walkers[i].global_position - home
			if at.dot(fwd) < 4.8 and not crossed.has(i):
				crossed[i] = t
				print("TEST zombie %d crossed the bodies after %.1f s, %.1f m to the side" % [i, t, at.dot(side)])
			for j in i:
				closest = minf(closest, walkers[i].global_position.distance_to(walkers[j].global_position))
		if not args.is_empty() and t >= 2.4:
			await RenderingServer.frame_post_draw
			get_viewport().get_texture().get_image().save_png(args[0])
			break
	print("TEST %d of 3 crossed; living zombies never closer than %.2f m" % [crossed.size(), closest])
	get_tree().quit()


func _spawn(pos: Vector3, p: Player) -> Zombie:
	var z: Zombie = _g._make_zombie("walker", pos, p.rotation.y + PI)
	z.runs = false
	z.speed = 1.2
	z.rising = 0.01
	return z
