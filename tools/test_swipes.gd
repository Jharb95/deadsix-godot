extends Node
## Dev tool: zombies attacking the player in the real game.
##   godot --headless --fixed-fps 60 --path . res://tools/test_swipes.tscn -- timing
##   godot --fixed-fps 30 --write-movie out.avi --path . res://tools/test_swipes.tscn -- eyes   (or: side)
## Prints how long after each swing starts the damage lands, how far apart the swings
## are, and whether another player's copy of a zombie shows the same swing.

var _g: Node
var _swing_at := -1.0
var _now := 0.0


func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var mode := OS.get_cmdline_user_args()[0]
	_g = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(_g)
	await get_tree().create_timer(0.6).timeout
	_g.set_process(false)                 # no rounds: only the zombies made here
	var p: Player = _g.player
	p.damaged.connect(func(amount: float, _from: Vector3) -> void:
		print("TEST   hit for %d, %.2f s into the swing" % [amount, _now - _swing_at]))
	var home := p.global_position
	var fwd := -p.global_transform.basis.z
	if mode == "side":
		var cam := Camera3D.new()
		add_child(cam)
		cam.fov = 45
		var mid := home + fwd * 0.6 + Vector3.UP * 1.0
		cam.look_at_from_position(mid + p.global_transform.basis.x * 3.4 + Vector3.UP * 0.2, mid)
		cam.make_current()
	for kind in ["walker", "brute", "runner"]:
		for runs in ([false, true] if mode == "timing" else [kind == "runner"]):
			var z: Zombie = _g._make_zombie(kind, home + fwd * (3.4 if runs else 1.7), p.rotation.y + PI)
			z.runs = runs
			z.speed = 3.6 if runs else 1.1
			z.rising = 0.01
			print("TEST %s, %s" % [kind, "running" if runs else "walking"])
			await _watch(z, p, home, 9.0 if mode == "timing" else 3.4)
			z.queue_free()
			await get_tree().process_frame
	if mode == "timing":
		await _copies(p, home + fwd * 1.7)
	get_tree().quit()


func _watch(z: Zombie, p: Player, home: Vector3, secs: float) -> void:
	var last := -1.0
	var before := -1.0
	var t := 0.0
	while t < secs:
		await get_tree().physics_frame
		var d := get_physics_process_delta_time()
		t += d
		_now += d
		p.health = 100.0
		p.global_position = home
		p.velocity = Vector3.ZERO
		if z._attack_t >= 0.0 and before < 0.0:
			_swing_at = _now
			print("TEST %s%s" % [z._anim_now, "" if last < 0.0 else ", %.2f s after the last one" % (_now - last)])
			last = _now
		before = z._attack_t


func _copies(p: Player, pos: Vector3) -> void:
	for runs in [false, true]:
		for i in 3:
			var host := Zombie.new()
			host.setup("walker", 1, p, _g)
			host.runs = runs
			add_child(host)
			host.rising = 0.0
			host.set_physics_process(false)
			host._swipe = i
			host._attack_t = 0.1
			var copy := Zombie.new()
			copy.setup("walker", 1, null, _g)
			copy.puppet = true
			add_child(copy)
			copy.rising = 0.0
			copy.net_target(pos, 0.0, host.net_anim())
			await get_tree().physics_frame
			await get_tree().physics_frame
			var want := host._swipe_anim()
			print("TEST copy of %s shows %s: %s" % [want, copy._anim_now, "ok" if copy._anim_now == want else "WRONG"])
			host.queue_free()
			copy.queue_free()
