extends Node
## Dev tool: Mystery Box + debug menu.
func _ready() -> void:
	_go.call_deferred()

func _shot(out: String, name: String) -> void:
	await get_tree().process_frame
	await get_tree().process_frame
	get_viewport().get_texture().get_image().save_png("%s/%s.png" % [out, name])

func _key(code: Key, ctrl := false, alt := false, shift := false) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = code
	e.keycode = code
	e.ctrl_pressed = ctrl
	e.alt_pressed = alt
	e.shift_pressed = shift
	e.pressed = true
	Input.parse_input_event(e)

func _go() -> void:
	var out := OS.get_cmdline_user_args()[0]
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await get_tree().create_timer(0.6).timeout
	g.set_process(false)   # no zombies for this test
	var p: Player = g.player
	var box: MysteryBox = g.box
	print("TEST box at spot %d %s, spots %d" % [box.spot, box.global_position.snapped(Vector3.ONE * 0.1), box.spots.size()])
	g.debug_goto_box()
	p.pitch = deg_to_rad(-14)
	p.points = 2000
	await get_tree().create_timer(0.4).timeout
	print("TEST prompt: ", p.interact_target.prompt_text(p) if p.interact_target else "none")
	await _shot(out, "box_1_idle")
	p.interact_target.interact(p)
	print("TEST paid -> points %d, state %s, result %s" % [p.points, box.state, box.result])
	await get_tree().create_timer(1.8).timeout
	await _shot(out, "box_2_spin")
	await get_tree().create_timer(2.8).timeout
	print("TEST state %s, prompt: %s" % [box.state, box.prompt_text(p)])
	await _shot(out, "box_3_ready")
	box.interact(p)
	await get_tree().create_timer(0.3).timeout
	print("TEST guns: %s, box %s" % [p.guns.map(func(x): return x.id), box.state])
	await get_tree().create_timer(1.0).timeout
	# teddy
	var pts := p.points
	box.start_spin(p.net_id, "teddy", 950)
	await get_tree().create_timer(4.6).timeout
	await _shot(out, "box_4_teddy")
	print("TEST teddy: state %s, refund %d" % [box.state, p.points - pts])
	await get_tree().create_timer(9.0).timeout
	print("TEST after teddy: state %s, now at spot %d" % [box.state, box.spot])
	# debug menu
	_key(KEY_D, true, true, true)
	await get_tree().create_timer(0.3).timeout
	_key(KEY_QUOTELEFT)
	await get_tree().create_timer(0.5).timeout
	print("TEST debug unlocked=%s open=%s" % [Settings.dev_unlocked, g.debug._panel.visible])
	await _shot(out, "debug_menu")
	g.debug_set_round(7)
	g.set_process(true)
	await get_tree().create_timer(1.5).timeout
	print("TEST set round -> round %d, to_spawn %d" % [g.round_num, g.to_spawn])
	g.debug_spawn("brute")
	await get_tree().create_timer(0.5).timeout
	g.debug_kill_all()
	await get_tree().create_timer(0.3).timeout
	print("TEST kill all -> alive zombies %d" % get_tree().get_nodes_in_group("zombies").size())
	Settings.dev_unlocked = false
	Settings.save_settings()
	get_tree().quit()
