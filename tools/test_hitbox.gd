extends Node3D
## Dev tool: shows zombie hitboxes over their animations.
## godot --path . res://tools/test_hitbox.tscn -- <out_dir>
func _ready() -> void:
	get_tree().debug_collisions_hint = true
	_go.call_deferred()

func _go() -> void:
	var out := OS.get_cmdline_user_args()[0] if OS.get_cmdline_user_args().size() > 0 else "/tmp"
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, 30, 0)
	add_child(sun)
	var env := WorldEnvironment.new()
	env.environment = Environment.new()
	env.environment.background_mode = Environment.BG_COLOR
	env.environment.background_color = Color(0.35, 0.4, 0.45)
	env.environment.ambient_light_color = Color(0.7, 0.7, 0.7)
	env.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	add_child(env)
	var floor_body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = Vector3(20, 1, 20)
	cs.shape = bs
	floor_body.add_child(cs)
	floor_body.position.y = -0.5
	add_child(floor_body)
	var kinds := ["walker", "brute", "runner"]
	var zs := []
	for i in 3:
		var z := Zombie.new()
		z.setup(kinds[i], 1, null, null)
		add_child(z)
		z.position = Vector3(i * 1.6 - 1.6, 0, 0)
		zs.append(z)
	await get_tree().create_timer(1.6).timeout   # finish rising
	for z in zs:
		for h in z._hitboxes:
			var shape: Shape3D = (h.get_child(0) as CollisionShape3D).shape
			var mi := MeshInstance3D.new()
			if shape is SphereShape3D:
				var sm := SphereMesh.new()
				sm.radius = shape.radius
				sm.height = shape.radius * 2.0
				mi.mesh = sm
			elif shape is CapsuleShape3D:
				var cm := CapsuleMesh.new()
				cm.radius = shape.radius
				cm.height = shape.height
				mi.mesh = cm
			var mat := StandardMaterial3D.new()
			mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
			mat.albedo_color = Color(1, 0, 0, 0.35) if h.get_meta("part") == "head" else Color(0, 0.6, 1, 0.35)
			mat.no_depth_test = true
			mi.material_override = mat
			h.add_child(mi)
	var cam := Camera3D.new()
	add_child(cam)
	cam.fov = 30
	for anim in ["Walk", "Run", "Punch", "Run_Attack"]:
		for z in zs:
			z.set_physics_process(false)
			var ap: AnimationPlayer = z._anim
			if ap.has_animation(anim):
				ap.play(anim, 0.0)
				ap.seek(ap.current_animation_length * 0.35, true)
				ap.pause()
		for view in [["front", Vector3(0, 1.1, -6.0), Vector3(0, 1.0, 0)], ["side", Vector3(7.0, 1.1, 0.01), Vector3(0, 1.0, 0)]]:
			cam.position = view[1]
			cam.look_at(view[2])
			for f in 4:
				await get_tree().process_frame
			get_viewport().get_texture().get_image().save_png("%s/hb_%s_%s.png" % [out, anim, view[0]])
	get_tree().quit()
