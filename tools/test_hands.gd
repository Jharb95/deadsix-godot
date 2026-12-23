extends Node3D
## Dev tool: photographs the first-person arms on every gun, without loading a map.
## godot --path . res://tools/test_hands.tscn -- <out_dir> [gun ...]
## With "reload" before the guns: nine moments of a reload with an empty gun instead.
## For each gun: hip, aiming, sprinting, four moments of the reload, and the knife.

func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var out := args[0]
	var film := args.size() > 1 and args[1] == "reload"
	if film:
		args.remove_at(1)
	var ids: Array = Array(args.slice(1)) if args.size() > 1 else WeaponData.WEAPONS.keys()
	var world := WorldEnvironment.new()
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0.42, 0.42, 0.44)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.75, 0.8, 0.9)
	env.ambient_light_energy = 0.55
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	world.environment = env
	add_child(world)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-40, 35, 0)
	sun.light_energy = 1.3
	add_child(sun)
	var cam := Camera3D.new()
	cam.fov = Player.VIEW_FOV
	cam.near = 0.01
	add_child(cam)
	var holder := Node3D.new()
	cam.add_child(holder)
	var arms := ArmRig.new()
	holder.add_child(arms)
	var knife := Node3D.new()
	holder.add_child(knife)
	var k: Node3D = load("res://assets/melee/Knife.gltf").instantiate()
	k.scale = Vector3.ONE * 0.38
	k.rotation_degrees = Vector3(0, 180, 0)
	k.position = Vector3(0, 0, 0.04)
	knife.add_child(k)
	knife.visible = false
	for id in ids:
		var root := Node3D.new()
		holder.add_child(root)
		var model: Node3D = (load("res://assets/guns/%s.gltf" % id) as PackedScene).instantiate()
		root.add_child(model)
		model.position = Player.GRIP_POINT - (model.find_child("Grip_R") as Node3D).position
		ArmRig.bind_gun(root, model)
		var pistol: bool = WeaponData.get_stats(id)["cls"] == "Pistol"
		var eye := (model.find_child("Eye") as Node3D).position + model.position
		var shots := {"hip": [-1.0, 1.0], "aim": [-1.0, 1.0], "r1": [0.17, 1.0], "r2": [0.30, 1.0], "r3": [0.55, 1.0], "r4": [0.8, 1.0], "sprint": [-1.0, 1.0],
			"pump": [-1.0, 0.43], "idle2": [0.42, 1.0]}
		if film:
			shots = {}
			for t in [0.17, 0.28, 0.42, 0.52, 0.61, 0.72, 0.795, 0.85, 0.92]:
				shots["t%.2f" % t] = [t, 1.0]
		var sheet := Image.create(1920, 1080, false, Image.FORMAT_RGB8)
		var n := 0
		for tag in shots:
			root.position = Player.hip_position(model, pistol)
			root.rotation = Vector3.ZERO
			if tag == "aim":
				root.position = -eye - Vector3(0, 0, Player.PISTOL_ARMS_OUT if pistol else 0.0)
			if tag == "sprint":
				root.position += Vector3(-0.04, -0.04, 0.02) + (Vector3.ZERO if pistol else Player.LONG_GUN_OUT)
				root.rotation = Vector3(-0.25, 0.55, 0.25)
			var r: float = shots[tag][0]
			if r >= 0.0:
				var s := Player.reload_tilt(r)
				root.position += (Player.RELOAD_POS + (Vector3.ZERO if pistol else Player.LONG_GUN_OUT)) * s
				root.rotation = Player.RELOAD_ROT * s
			var use_knife: bool = tag == "pump" and not root.has_meta("Pump")
			knife.visible = use_knife
			if use_knife:
				knife.position = Vector3(0.17, -0.01, -0.35)
				knife.rotation_degrees = Vector3(17, 37, -27)
				root.position += Vector3(0.06, -0.28, 0.05)
			arms.pose(id, root, r, shots[tag][1], 0.0, knife, 1.0 if use_knife else 0.0, null, 0.0, film)
			await get_tree().process_frame
			await RenderingServer.frame_post_draw
			var img := get_viewport().get_texture().get_image()
			img.convert(Image.FORMAT_RGB8)
			if tag in ["hip", "aim"]:
				img.save_png("%s/%s_%s.png" % [out, tag, id])
			img.resize(640, 360, Image.INTERPOLATE_LANCZOS)
			sheet.blit_rect(img, Rect2i(0, 0, 640, 360), Vector2i((n % 3) * 640, (n / 3) * 360))
			n += 1
		sheet.save_png("%s/hands_%s.png" % [out, id])
		root.queue_free()
	get_tree().quit()
