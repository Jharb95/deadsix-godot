extends Node
## Dev tool: the knife attacks, see scripts/knife_moves.gd.
##   godot --headless --fixed-fps 60 --path . res://tools/test_knife.tscn -- check
##       is every part of the motion smooth, and does the knife do its job in the real game?
##   godot --path . --resolution 640x360 res://tools/test_knife.tscn -- sheet <out_dir> [gun]
##       both attacks as contact sheets, 30 pictures a second, without loading a map
##   godot --path . --fixed-fps 30 --resolution 960x540 res://tools/test_knife.tscn -- film <out_dir> [gun] [miss]
##       every frame of an attack on a zombie (or on nothing) in the real game
const FILM_FPS := 30.0

var g: Node
var p: Player
var fails := 0


func _ready() -> void:
	_go.call_deferred()


func wait(sec: float) -> void:
	await get_tree().create_timer(sec).timeout


func check(what: String, ok: bool, info = "") -> void:
	if not ok:
		fails += 1
	print("TEST %s: %s %s" % ["ok  " if ok else "FAIL", what, info])


func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var gun := args[2] if args.size() > 2 else "m4"
	match args[0]:
		"sheet": await _sheets(args[1], gun)
		"film": await _film(args[1], gun, args.size() > 3 and args[3] == "miss")
		_: await _check()
	print("TEST knife DONE, %d failed" % fails)
	get_tree().quit(1 if fails else 0)


func _start_game() -> void:
	g = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await wait(0.5)
	p = g.player
	g.debug_no_spawns = true
	p.input_enabled = true
	if g._pause.visible:
		g.set_paused(false)


## A zombie within reach, right in front of you.
func _zombie() -> Node3D:
	p.god = true
	g.debug_spawn("walker")
	await wait(0.1)
	var z: Node3D = get_tree().get_nodes_in_group("zombies")[-1]
	Engine.time_scale = 8.0         # it climbs out of the ground first
	while z.rising > 0.0:
		await get_tree().process_frame
	Engine.time_scale = 1.0
	await get_tree().process_frame
	await get_tree().process_frame
	z.global_position = p.global_position - p.global_basis.z * 1.4
	return z


func _smooth(stab: bool) -> void:
	var who := "stab" if stab else "slash"
	var long := KnifeMoves.length(stab)
	var step := 1.0 / 240.0
	var slowest := 99.0
	var jolt := 0.0
	var turn := 0.0
	var was: Transform3D
	var v_was := Vector3.INF
	for i in int(long / step):
		var now := KnifeMoves.at(i * step / long, stab)
		if i > 0:
			var tip := (now * Vector3(0, 0, -0.2) - was * Vector3(0, 0, -0.2)) / step
			if KnifeMoves.seen(i * step / long, stab):
				slowest = minf(slowest, tip.length())
				if v_was != Vector3.INF:
					jolt = maxf(jolt, (tip - v_was).length())
			turn = maxf(turn, rad_to_deg(was.basis.get_rotation_quaternion().angle_to(now.basis.get_rotation_quaternion())))
			v_was = tip
		was = now
	check(who + " never stands still", slowest > 0.05, "slowest %.2f m/s" % slowest)
	check(who + " has no jolts", jolt < 2.5, "biggest change of speed in 1/240 s: %.2f m/s" % jolt)
	check(who + " never flips over", turn < 12.0, "most turn in 1/240 s: %.1f degrees" % turn)


func _check() -> void:
	_smooth(false)
	_smooth(true)
	await _start_game()
	for id in ["m4", "glock", "m870"]:
		p.give_weapon(id)
		await wait(0.8)
		p.knife()
		check(id + ": nothing in reach is a slash", p.knife_t < 1.0 and not p.knife_stab)
		await wait(KnifeMoves.SLASH + 0.1)
		check(id + ": the slash ends", p.knife_t >= 1.0 and not p.knife_node.visible)
		var z := await _zombie()
		z.hp = 1000.0
		p.knife()
		check(id + ": a zombie in reach is a stab", p.knife_stab and z.hp == 1000.0)
		await wait(KnifeMoves.HIT + 0.05)
		check(id + ": it lands", z.hp == 1000.0 - WeaponData.KNIFE["dmg"], z.hp)
		await wait(KnifeMoves.AGAIN - KnifeMoves.HIT - 0.02)
		p.knife()
		check(id + ": and again right after", p.knife_t == 0.0)
		await wait(KnifeMoves.STAB + 0.1)
		check(id + ": twice", z.hp == 1000.0 - 2 * WeaponData.KNIFE["dmg"], z.hp)
		g.debug_despawn_zombies()
		await wait(0.1)
	# halfway through a reload, and a teammate's view of it
	p.give_weapon("m4")
	await wait(0.8)
	p.current_gun().mag = 3
	p.start_reload()
	await wait(0.7)
	g.debug_third_person(true)
	await wait(0.1)
	p.knife()
	await wait(0.2)
	var body: RemotePlayer = p.find_children("*", "", true, false).filter(func(n: Node) -> bool: return n is ThirdPerson.Body)[0]
	check("cuts a reload short", not p.reloading and p.current_gun().mag == 3)
	check("your soldier does it too", absf(body._hold.knife - p.knife_t) < 0.1, [body._hold.knife, p.knife_t])
	await wait(0.6)
	check("and stops", body._hold.knife >= 1.0)


func _sheets(out: String, gun: String) -> void:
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
	add_child(sun)
	var cam := Camera3D.new()
	cam.fov = Player.VIEW_FOV
	cam.near = 0.01
	add_child(cam)
	var arms := ArmRig.new()
	cam.add_child(arms)
	var knife := Player.make_knife()
	cam.add_child(knife)
	var root := Node3D.new()
	cam.add_child(root)
	var model: Node3D = (load(WeaponData.model_path(gun)) as PackedScene).instantiate()
	root.add_child(model)
	model.position = Player.GRIP_POINT - (model.find_child("Grip_R") as Node3D).position
	ArmRig.bind_gun(root, model)
	var hip := Player.hip_position(model, WeaponData.get_stats(gun)["cls"] == "Pistol")
	for stab in [false, true]:
		var long := KnifeMoves.length(stab)
		var count := int(long * 30.0) + 1
		var size := Vector2i(480, 270)
		var sheet := Image.create(size.x * 5, size.y * ceili(count / 5.0), false, Image.FORMAT_RGB8)
		for i in count:
			var t := minf(i / 30.0 / long, 1.0)
			var away := KnifeMoves.gun_away(t, stab)
			root.position = hip + Vector3(0.06, -0.28, 0.05) * away
			root.rotation = Vector3(-0.5, 0.2, 0.3) * away
			knife.transform = KnifeMoves.at(t, stab)
			knife.visible = KnifeMoves.seen(t, stab)
			arms.pose(gun, root, -1.0, 1.0, 0.0, knife, KnifeMoves.in_hand(t, stab))
			await get_tree().process_frame
			await RenderingServer.frame_post_draw
			var img := get_viewport().get_texture().get_image()
			img.convert(Image.FORMAT_RGB8)
			img.resize(size.x, size.y, Image.INTERPOLATE_LANCZOS)
			sheet.blit_rect(img, Rect2i(Vector2i.ZERO, size), Vector2i(i % 5, i / 5) * size)
		sheet.save_jpg("%s/%s_%s.jpg" % [out, "stab" if stab else "slash", gun])


func _film(out: String, gun: String, miss: bool) -> void:
	await _start_game()
	p.give_weapon(gun)
	await wait(1.0)
	if not miss:
		await _zombie()
		p.pitch = deg_to_rad(-6)
	p.knife()
	for f in int((KnifeMoves.length(p.knife_stab) + 0.1) * FILM_FPS):
		await RenderingServer.frame_post_draw
		get_viewport().get_texture().get_image().save_jpg("%s/f%02d.jpg" % [out, f])
