extends Node3D
## Dev tool for the M870's shell-by-shell reload, without loading a map.
##   godot --path . --resolution 960x540 res://tools/test_shells.tscn -- <out.png> <view> <t> [t ...]
## pictures of the first-person hands. view: eye, or side / under / port to look at the gun from close by.
## t: the reload's number, see ShellReload (4.7 = 70% through loading a shell into the tube).
##   godot --headless --path . --fixed-fps 60 res://tools/test_shells.tscn -- check
## plays reloads and checks what gets loaded, when, and that no hand jumps.

const POUCH := ArmRig.POUCH
var _bad := 0
var _apart := {}          # how far the hand is from where it should hold the shell


func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	if args[0] == "check":
		await _check()
	else:
		await _pictures(args)
	get_tree().quit(1 if _bad else 0)


func _pictures(args: PackedStringArray) -> void:
	var world := WorldEnvironment.new()
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0.42, 0.42, 0.44)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.75, 0.8, 0.9)
	env.ambient_light_energy = 0.7
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	world.environment = env
	add_child(world)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-40, 35, 0)
	sun.light_energy = 1.4
	add_child(sun)
	var fill := DirectionalLight3D.new()
	fill.rotation_degrees = Vector3(50, -40, 0)
	fill.light_energy = 0.6
	add_child(fill)
	var holder := Node3D.new()
	add_child(holder)
	var arms := ArmRig.new()
	holder.add_child(arms)
	var root := Node3D.new()
	holder.add_child(root)
	var model: Node3D = (load("res://assets/guns/m870.gltf") as PackedScene).instantiate()
	root.add_child(model)
	model.position = Player.GRIP_POINT - (model.find_child("Grip_R") as Node3D).position
	ArmRig.bind_gun(root, model)
	var cam := Camera3D.new()
	cam.near = 0.01
	cam.fov = Player.VIEW_FOV
	if args[1] == "eye":
		add_child(cam)
	else:
		cam.fov = 40
		model.add_child(cam)
		var from: Vector3 = {"side": Vector3(-0.62, 0.02, 0.0), "under": Vector3(-0.25, -0.38, -0.40), "port": Vector3(0.42, 0.30, 0.12)}[args[1]]
		cam.look_at_from_position.call_deferred(model.to_global(from), model.to_global(Vector3(0, -0.03, -0.07)), Vector3.UP)
	cam.make_current()
	var size := get_window().size
	var ts := args.slice(2)
	var cols := mini(4, ts.size())
	var sheet := Image.create(size.x * cols, size.y * ceili(ts.size() / float(cols)), false, Image.FORMAT_RGB8)
	for i in ts.size():
		var t := float(ts[i])
		var lean := ShellReload.lean(t) if t >= 0.0 else Vector2.ZERO
		root.position = Player.hip_position(model, false) + Player.SHELL_POS * lean.x + Player.PORT_POS * lean.y
		root.position += Player.LONG_GUN_OUT * minf(lean.x + lean.y, 1.0)
		root.rotation = Player.SHELL_ROT * lean.x + Player.PORT_ROT * lean.y
		arms.pose("m870", root, t, 1.0, 0.0, null, 0.0)
		for again in 2:
			await get_tree().process_frame
		await RenderingServer.frame_post_draw
		var img := get_viewport().get_texture().get_image()
		img.convert(Image.FORMAT_RGB8)
		sheet.blit_rect(img, Rect2i(Vector2i.ZERO, size), Vector2i((i % cols) * size.x, (i / cols) * size.y))
	sheet.save_png(args[0])


func _say(ok: bool, what: String) -> void:
	print("ok    " if ok else "FAIL  ", what)
	if not ok:
		_bad += 1


func _check() -> void:
	var p: Player = (load("res://scenes/player.tscn") as PackedScene).instantiate()
	add_child(p)
	p.set_physics_process(false)
	p.give_weapon("m870")
	var g := p.current_gun()
	for i in 40:
		p._update_weapon(1.0 / 60)
	# from 0..5 left: loads only what is missing, one at a time, in the time it should take
	for left in 6:
		g.mag = left
		g.reserve = 36
		p.start_reload()
		var log := _play(p)
		_say(g.mag == 6 and g.reserve == 30 + left and log.steps_of_one, "%d in the gun: loads %d, one by one, in %.2f s" % [left, 6 - left, log.time])
		_say(absf(log.time - ShellReload.seconds(6 - left, left == 0)) < 0.25, "   takes as long as it should")
		_say(log.jump < 0.09, "   the hand never jumps (most in one frame: %.1f cm)" % (log.jump * 100.0))
	# two spare shells
	g.mag = 0
	g.reserve = 2
	p.start_reload()
	_play(p)
	_say(g.mag == 2 and g.reserve == 0, "2 spare shells: loads just those")
	# shoot in the middle of it
	g.mag = 2
	g.reserve = 30
	p.start_reload()
	for i in 40:
		p._update_weapon(1.0 / 60)
	var had: int = g.mag
	Input.action_press("fire")
	var wait := 0
	while p.reloading and wait < 200:
		p._update_weapon(1.0 / 60)
		wait += 1
	Input.action_release("fire")
	_say(p.flash_t > 0.0 and g.mag <= had + 1 and g.mag < 6, "fire stops it and shoots %.2f s later with %d left" % [wait / 60.0, g.mag])
	# swap to another gun half way
	for i in 60:
		p._update_weapon(1.0 / 60)
	g.mag = 1
	p.start_reload()
	for i in 98:
		p._update_weapon(1.0 / 60)
	p.give_weapon("mp5")
	_say(not p.reloading and g.mag == 3, "swapping guns keeps the %d shells already in" % (g.mag - 1))
	await _check_touching()
	print("ALL GOOD" if _bad == 0 else "%d PROBLEMS" % _bad)


func _play(p: Player) -> Dictionary:
	var g := p.current_gun()
	var out := {"time": 0.0, "steps_of_one": true, "jump": 0.0}
	var was := Vector3.INF
	while p.reloading and out.time < 20.0:
		var had: int = g.mag
		p._update_weapon(1.0 / 60)
		out.time += 1.0 / 60
		if g.mag - had > 1:
			out.steps_of_one = false
		if p.reload_shown() >= 0.0:
			var r := ReloadMoves.at("m870", g.node.get_meta("model"), p.reload_shown(), p.reload_empty, POUCH)
			var hand: Vector3 = (r["left"]["wrist"] as Transform3D).origin + Vector3(0, 0, ShellReload.PUMP) * float(r["pump"])
			if was != Vector3.INF:
				out.jump = maxf(out.jump, was.distance_to(hand))
			was = hand
	return out


## Does the shell or the left hand go through the trigger, its guard, the grip or the right hand?
## Looks at every moment of the reload, in your own view and on the soldier others see.
func _check_touching() -> void:
	var model: Node3D = (load("res://assets/guns/m870.gltf") as PackedScene).instantiate()
	var cells := {}                            # points, 4 mm apart, all over the guard, the trigger and the grip
	var faces: PackedVector3Array = (model.find_child("Body") as MeshInstance3D).mesh.get_faces()
	for i in range(0, faces.size(), 3):
		var a := faces[i]
		var b := faces[i + 1]
		var c := faces[i + 2]
		if minf(a.y, minf(b.y, c.y)) > -0.043 or minf(a.z, minf(b.z, c.z)) < -0.060:
			continue
		var n := ceili(maxf(a.distance_to(b), maxf(b.distance_to(c), c.distance_to(a))) / 0.004)
		for u in n + 1:
			for v in n + 1 - u:
				var q := a + (b - a) * (float(u) / n) + (c - a) * (float(v) / n)
				if q.y < -0.043 and q.y > -0.15 and q.z < 0.09:
					cells[Vector3i((q / 0.004).round())] = q
	model.free()
	var near := PackedVector3Array(cells.values())
	var holder := Node3D.new()
	add_child(holder)
	var arms := ArmRig.new()
	holder.add_child(arms)
	var root := Node3D.new()
	holder.add_child(root)
	var gun: Node3D = (load("res://assets/guns/m870.gltf") as PackedScene).instantiate()
	root.add_child(gun)
	gun.position = Player.GRIP_POINT - (gun.find_child("Grip_R") as Node3D).position
	ArmRig.bind_gun(root, gun)
	var mate := RemotePlayer.new()
	add_child(mate)
	mate.set_process(false)
	mate.apply_state(Vector3.ZERO, 0, 0, 0, "m870", true, false, 0, 0, RemotePlayer.RELOADING | RemotePlayer.EMPTY, 4.0)
	for i in 60:
		mate._process(0.05)
		await get_tree().process_frame
	var worst := {}
	var skel := mate._model.find_child("Skeleton3D", true, false) as Skeleton3D
	mate._hold.modification_processed.connect(func() -> void:
		_measure(worst, "teammate", mate._reload, near, mate._gun.get_child(0), mate._hold._shell, skel, mate._hold._arms["L"]["fingers"], mate._hold._arms["R"]["fingers"]))
	for i in range(100, 500, 3):
		var t := i * 0.01
		if ShellReload.step(t) in [ShellReload.CLOSE, ShellReload.REACH]:
			continue
		var lean := ShellReload.lean(t)
		root.position = Player.hip_position(gun, false) + Player.SHELL_POS * lean.x + Player.PORT_POS * lean.y + Player.LONG_GUN_OUT
		root.rotation = Player.SHELL_ROT * lean.x + Player.PORT_ROT * lean.y
		arms.pose("m870", root, t, 1.0, 0.0, null, 0.0, null, 0.0, true)
		_measure(worst, "your view", t, near, gun, root.get_meta("shell"), arms._skel, arms._arm_l["fingers"], arms._arm_r["fingers"])
		mate._progress = t
		mate._reload = t
		mate._process(0.0001)
		await get_tree().process_frame             # its skeleton is posed at the end of a frame
		await get_tree().process_frame
	for k in worst:
		_say(worst[k][0] > -0.001, "%s: closest %.1f mm, at %.2f" % [k, worst[k][0] * 1000.0, worst[k][1]])
	for k in _apart:
		_say(_apart[k][0] < 0.006, "%s: hand and shell at most %.1f mm out of place, at %.2f" % [k, _apart[k][0] * 1000.0, _apart[k][1]])


func _measure(worst: Dictionary, who: String, t: float, near: PackedVector3Array, gun: Node3D, shell: Node3D, skel: Skeleton3D, left: Dictionary, right: Dictionary) -> void:
	var note := func(what: String, d: float) -> void:
		var k := "%s, %s, %s" % [who, "side" if t < 3.0 else "tube", what]
		if not worst.has(k) or d < worst[k][0]:
			worst[k] = [d, t]
	var to_gun := gun.global_transform.affine_inverse()
	if shell.visible and fposmod(t, 1.0) < 0.76:
		var held := to_gun * shell.global_transform * (ArmIK.grip("shell", "L_port" if t < 3.0 else "L_tube")["wrist"] as Transform3D)
		var is_at := to_gun * skel.global_transform * skel.get_bone_global_pose(skel.find_bone("wrist.L"))
		var off := held.origin.distance_to(is_at.origin)
		var name_it := "%s, %s" % [who, "side" if t < 3.0 else "tube"]
		if not _apart.has(name_it) or off > _apart[name_it][0]:
			_apart[name_it] = [off, t]
	if shell.visible:
		var into := (to_gun * shell.global_transform).affine_inverse()
		var d := 1.0
		for q in near:
			var l := into * q
			var side := Vector2(l.x, l.y).length() - 0.0105
			var end := absf(l.z) - ShellReload.SHELL * 0.5
			d = minf(d, maxf(side, end))
		note.call("shell to trigger and grip", d)
	var hand := func(ids: Dictionary) -> Array:
		var out := []
		for n in ids:
			out.append(to_gun * skel.global_transform * skel.get_bone_global_pose(ids[n]).origin)
		return out
	var l_at: Array = hand.call(left)
	for p in l_at:
		var d := 1.0
		for q in near:
			d = minf(d, (p as Vector3).distance_squared_to(q))
		note.call("hand to trigger and grip", sqrt(d) - 0.008)
		for r in hand.call(right):
			note.call("hand to right hand", (p as Vector3).distance_to(r) - 0.016)
