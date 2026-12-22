extends Node3D
## Dev tool: a quick picture of every gun at the hip and aiming, without loading a map.
## godot --path . res://tools/test_guns.tscn -- <out_dir> [gun ids...]
func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var out := args[0]
	var ids: Array = args.slice(1) if args.size() > 1 else WeaponData.WEAPONS.keys()
	var env: Environment = null
	var map: Node = (load("res://maps/downtown.tscn") as PackedScene).instantiate()
	env = (map.get_node("WorldEnvironment") as WorldEnvironment).environment
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)
	var sun := map.get_node_or_null("Sun")
	if sun:
		map.remove_child(sun)
		sun.owner = null
		add_child(sun)
	map.free()
	# something to look at: a floor and a few crates at known distances
	for i in 9:
		var mi := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(60, 0.2, 60) if i == 0 else Vector3(1, 1.8, 1)
		mi.mesh = bm
		mi.position = Vector3(0, -0.1, 0) if i == 0 else Vector3((i - 4.5) * 3.0, 0.9, -14.0 - i % 3 * 5)
		var m := StandardMaterial3D.new()
		m.albedo_color = Color(0.35, 0.33, 0.3) if i == 0 else Color.from_hsv(i * 0.12, 0.4, 0.5)
		mi.material_override = m
		add_child(mi)
	var p: Player = (load("res://scenes/player.tscn") as PackedScene).instantiate()
	add_child(p)
	p.set_process(false)
	p.set_physics_process(false)
	p.set_process_unhandled_input(false)
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	for id in ids:
		p.give_weapon(id)
		for aim in [false, true]:
			if aim:
				Input.action_press("aim")
			else:
				Input.action_release("aim")
			for k in 8:
				p._process(0.2)
			for k in 3:
				await get_tree().process_frame
			get_viewport().get_texture().get_image().save_png("%s/%s_%s.png" % [out, id, "ads" if aim else "hip"])
	Input.action_release("aim")
	get_tree().quit()
