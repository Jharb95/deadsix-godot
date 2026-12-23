extends Node3D
## Dev tool: fires and reloads every gun and checks that the right sounds play. Also records what
## you would hear to a .wav file. Takes about a minute, because sound runs in real time.
## godot --headless --path . res://tools/test_sounds.tscn -- [out.wav] [gun ids...]

var _bad := 0
var _heard := {}


func _ready() -> void:
	_go.call_deferred()


func _process(_delta: float) -> void:
	for p in Sfx._guns2d + Sfx._guns3d + Sfx._pool2d:
		if p.playing:
			_heard[(p.stream as AudioStream).resource_path.get_file().get_basename()] = true


func _wait(sec: float) -> void:
	await get_tree().create_timer(sec).timeout


func _expect(gun: String, sounds: Array) -> void:
	for s in sounds:
		if not _heard.has("%s_%s" % [gun, s]):
			_bad += 1
			print("FAIL  %s: never heard %s (heard %s)" % [gun, s, _heard.keys()])


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var ids: Array = args.slice(1) if args.size() > 1 else WeaponData.WEAPONS.keys()
	for n in Sfx.streams:
		if Sfx.streams[n] == null:
			_bad += 1
			print("FAIL  missing sound ", n)
	var rec := AudioEffectRecord.new()
	AudioServer.add_bus_effect(0, rec)
	var p: Player = (load("res://scenes/player.tscn") as PackedScene).instantiate()
	add_child(p)
	p.set_physics_process(false)
	p.input_enabled = true
	rec.set_recording_active(true)
	for id in ids:
		var s := WeaponData.get_stats(id)
		p.give_weapon(id)
		await _wait(0.5)
		# a burst, or a few single shots
		_heard.clear()
		var left := {"n": int(p.current_gun().mag)}
		var until := Time.get_ticks_msec() + 900
		while Time.get_ticks_msec() < until:
			Input.action_press("fire")
			await _wait(0.04)
			if not s["auto"]:
				Input.action_release("fire")
				await _wait(maxf(0.25, 60.0 / float(s["rpm"])))
		Input.action_release("fire")
		await _wait(0.6)
		if int(p.current_gun().mag) >= left["n"]:
			_bad += 1
			print("FAIL  %s didn't fire" % id)
		if not _heard.keys().any(func(n): return n.begins_with(id + "_shot")):
			_bad += 1
			print("FAIL  %s: no shot heard" % id)
		if s.get("pump", false):
			_expect(id, ["pump"])
		# shot empty: click, then a full reload with the bolt
		_heard.clear()
		await _wait(0.1)
		p.current_gun().mag = 0
		Input.action_press("fire")
		await _wait(0.1)
		Input.action_release("fire")
		await _wait(float(s["reload"]) + 0.3)
		_expect(id, ["dry"] + (["shell1", "shell2", "open", "close"] if s.get("pump", false) else ["out", "in", "bolt"]))
		if p.reloading or p.current_gun().mag != s["mag"]:
			_bad += 1
			print("FAIL  %s didn't reload" % id)
		# the same gun in a teammate's hands
		_heard.clear()
		Sfx.shot_at(id, p.global_position + Vector3(6, 0, -8))
		await _wait(0.5)
		if not _heard.keys().any(func(n): return n.begins_with(id + "_far")):
			_bad += 1
			print("FAIL  %s: teammate's shot not heard" % id)
		print("ok    " if _bad == 0 else "      ", id)
	rec.set_recording_active(false)
	if args.size() > 0:
		rec.get_recording().save_to_wav(args[0])
	print("ALL GOOD" if _bad == 0 else "%d PROBLEMS" % _bad)
	get_tree().quit(0 if _bad == 0 else 1)
