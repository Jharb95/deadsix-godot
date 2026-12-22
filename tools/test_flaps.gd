extends Node3D
func _ready() -> void:
	Engine.max_fps = 60
	var z := Zombie.new()
	z.setup("walker", 1, null, null)
	add_child(z)
	z.rising = 0.0
	z.set_physics_process(false)
	z._model.position.y = 0
	z._play("Run", 0.0, 1.0)
	var sk := z._model.find_child("Skeleton3D", true, false) as Skeleton3D
	var b := sk.find_bone("flap0_1")
	var sp := sk.find_bone("spine05")
	var angs := []
	sk.skeleton_updated.connect(func():
		var rel := sk.get_bone_global_pose(sp).affine_inverse() * sk.get_bone_global_pose(b)
		angs.append(rad_to_deg(rel.basis.get_euler().x)))
	for f in 90:
		await get_tree().process_frame
	print("TEST first ", angs.slice(0, 12).map(func(a): return snappedf(a, 0.1)))
	angs = angs.slice(40)
	print("TEST later ", angs.slice(0, 30).map(func(a): return snappedf(a, 0.1)))
	print("TEST flap angle min %.1f max %.1f (swinging if they differ)" % [angs.min(), angs.max()])
	print("TEST sims: ", sk.find_children("*", "SpringBoneSimulator3D", false, false).size(), " twitch: ", z._twitch != null)
	get_tree().quit()
