extends Node
## Dev tool: a brute walks, then runs, at the player in the real game. Counts its thuds and checks
## that the feet don't slide.
##   godot --headless --fixed-fps 60 --path . res://tools/test_brute_steps.tscn


func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await get_tree().create_timer(0.6).timeout
	g.set_process(false)                  # no rounds: only the zombies made here
	var p: Player = g.player
	var home := p.global_position
	for kind in Zombie.TYPES:
		for runs in [false, true]:
			var z: Zombie = g._make_zombie(kind, home - p.global_basis.z * 8.0, p.rotation.y + PI)
			z.runs = runs
			z.speed = 3.4 if runs else 1.0
			z.rising = 0.01
			var sk: Skeleton3D = z._model.find_child("Skeleton3D", true, false)
			var thuds := 0
			var foot := z._foot
			var t := 0.0
			var last := {}
			var slid: Array[float] = []
			while t < (2.0 if runs else 5.0):
				await get_tree().process_frame
				t += get_process_delta_time()
				p.health = 100.0
				p.global_position = home
				if z._foot != foot:
					foot = z._foot
					thuds += 1
				# the lower foot should stay where it is while it carries the weight
				var l := (sk.global_transform * sk.get_bone_global_pose(sk.find_bone("toe2-1.L"))).origin
				var r := (sk.global_transform * sk.get_bone_global_pose(sk.find_bone("toe2-1.R"))).origin
				var side := "L" if l.y < r.y else "R"
				var at := l if side == "L" else r
				if t > 0.8 and last.get("side") == side and at.y < z.global_position.y + 0.06 * z._model.scale.x:
					slid.append(Vector2(at.x - last.at.x, at.z - last.at.z).length() / get_process_delta_time())
				last = {"side": side, "at": at}
			slid.sort()
			print("TEST %s %s: %s at %.2fx, %d thuds in %.0f s, standing foot slides %.2f m/s" % [kind, "running" if runs else "walking",
				z._anim_now, z._anim.speed_scale, thuds, t, slid[slid.size() / 2] if not slid.is_empty() else -1.0])
			z.queue_free()
			await get_tree().process_frame
	get_tree().quit()
