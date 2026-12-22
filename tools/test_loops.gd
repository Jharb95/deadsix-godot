extends Node3D
func _ready() -> void:
	for kind in ["walker", "runner"]:
		var m: Node3D = (load("res://assets/zombies/Zombie_%s.glb" % kind) as PackedScene).instantiate()
		add_child(m)
		var ap := m.find_child("AnimationPlayer", true, false) as AnimationPlayer
		var sk := m.find_child("Skeleton3D", true, false) as Skeleton3D
		for a in ["Walk", "Run", "Idle", "Crawl"]:
			var anim := ap.get_animation(a)
			anim.loop_mode = Animation.LOOP_LINEAR
			ap.play(a)
			var L := anim.length
			var worst := 0.0
			var worst_t := 0.0
			var prev := {}
			var steps := 240
			for i in steps + 1:
				var t := fmod(L * 2.0 * i / steps, L)
				ap.seek(t, true)
				for bn in ["spine05", "head", "foot.L", "lowerarm01.R"]:
					var bi := sk.find_bone(bn)
					var q := sk.get_bone_global_pose(bi).basis.get_rotation_quaternion()
					if prev.has(bn):
						var d := rad_to_deg((prev[bn] as Quaternion).angle_to(q))
						if d > worst:
							worst = d
							worst_t = t
					prev[bn] = q
			print("TEST %s %s length %.3f  biggest step %.1f deg at t=%.3f (normal step ~%.1f)" % [kind, a, L, worst, worst_t, 360.0 / steps * 2])
	get_tree().quit()
