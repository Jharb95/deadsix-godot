extends Node
## Dev tool: checks the motion blur setting.
## godot --headless --fixed-fps 240 --path . res://tools/test_blur.tscn
signal frame_ready      # after the player has updated its camera, which is what gets drawn


func _process(_delta: float) -> void:
	frame_ready.emit()


func _ready() -> void:
	process_priority = 1000
	_go.call_deferred()


func _go() -> void:
	var saved: bool = Settings.motion_blur
	var ok := true
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await get_tree().create_timer(0.5).timeout
	g.set_process(false)   # no rounds
	var p: Player = g.player
	var env: Environment = p.get_world_3d().environment
	for blur in [true, false]:
		# flip the real switch on the settings screen
		var panel := SettingsPanel.new()
		add_child(panel)
		for row in panel.find_children("*", "HBoxContainer", true, false):
			if (row.get_child(0) as Label).text == "Motion blur":
				(row.get_child(1) as CheckButton).button_pressed = blur
		panel.queue_free()
		ok = ok and Settings.motion_blur == blur and env.volumetric_fog_temporal_reprojection_enabled == blur
		Input.action_press("move_right")
		await get_tree().create_timer(0.4).timeout
		await frame_ready
		var still := 0
		var most := 0.0
		var last := p.camera.global_position
		for i in 40:
			await frame_ready
			var d := Vector2(p.camera.global_position.x - last.x, p.camera.global_position.z - last.z).length()
			last = p.camera.global_position
			still += int(d < 0.0005)
			most = maxf(most, d)
		Input.action_release("move_right")
		await get_tree().create_timer(0.5).timeout
		print("motion blur %s: camera stood still on %d of 40 frames, biggest step %.1f cm" % ["on" if blur else "off", still, most * 100.0])
		ok = ok and ((still > 20) if blur else (still == 0 and most < 0.03))
	# being moved somewhere else must not drag the camera behind
	p.global_position += Vector3(0, 5, 0)
	p._update_camera(0.0)
	ok = ok and absf(p.camera.global_position.x - p.global_position.x) < 0.05
	# it is remembered (then put back)
	Settings.motion_blur = false
	Settings.save_settings()
	Settings.motion_blur = true
	Settings.load_settings()
	ok = ok and not Settings.motion_blur
	Settings.motion_blur = saved
	Settings.save_settings()
	print("PASS" if ok else "FAIL")
	get_tree().quit(0 if ok else 1)
