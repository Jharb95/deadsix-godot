extends Node
## Dev tool: presses the debug menu's buttons and checks what they do.
##   godot --headless --fixed-fps 60 --path . res://tools/test_debug.tscn -- <part>
##   parts: tuning, player, third, rounds, bots, revive, menu     (or: shots / shots3 <out_dir>, needs a screen)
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

func press(text: String) -> void:
	for b in g.debug._panel.find_children("*", "Button", true, false):
		if b.text.begins_with(text) and not b is CheckButton and not b is OptionButton:
			b.pressed.emit()
			return
	check("button exists: " + text, false)

func flip(text: String, on: bool) -> void:
	for b in g.debug._panel.find_children("*", "CheckButton", true, false):
		if b.text.begins_with(text):
			b.button_pressed = on
			return
	check("switch exists: " + text, false)

func key(code: Key) -> void:
	for down in [true, false]:
		var e := InputEventKey.new()
		e.physical_keycode = code
		e.keycode = code
		e.pressed = down
		Input.parse_input_event(e)

func zeds() -> Array:
	return get_tree().get_nodes_in_group("zombies")

func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var part: String = args[0] if args.size() > 0 else "player"
	if args.size() > 2:
		Settings.map_id = args[2]
	g = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await wait(0.6)
	p = g.player
	await call("_" + part)
	print("TEST %s DONE, %d failed" % [part, fails])
	get_tree().quit(1 if fails else 0)

func tune(id: String, v: float) -> void:
	(g.debug._panel.find_child(id, true, false) as HSlider).value = v

## How far you walk in a second.
func _walked() -> float:
	p.velocity = Vector3.ZERO
	var from := p.global_position
	Input.action_press("move_forward")
	await wait(1.0)
	Input.action_release("move_forward")
	var d := p.global_position.distance_to(from)
	p.global_position = from
	return d

func _jumped() -> float:
	await wait(0.6)
	var from := p.global_position.y
	var top := 0.0
	Input.action_press("jump")
	for i in 90:
		await get_tree().physics_frame
		top = maxf(top, p.global_position.y - from)
	Input.action_release("jump")
	return top

## One shot with the shotgun, from the hip: [view climb, how far the gun is pushed back].
func _shot_felt() -> Array:
	p.pitch = 0.0
	p.recoil_offset = Vector2.ZERO
	p._fire(p.current_gun(), WeaponData.get_stats("m870"))
	var climb := p.pitch + p.recoil_offset.y
	var push := 0.0
	for i in 60:
		await get_tree().process_frame
		push = maxf(push, p.shove_gun.value)
	await wait(1.5)
	return [climb, push]

## One walking zombie right in front: [first hit after, time between swings, damage].
func _swung() -> Array:
	var z: Zombie = g._make_zombie("walker", p.global_position - p.global_basis.z * 1.2, p.rotation.y + PI)
	z.runs = false
	z.rising = 0.01
	var starts := []
	var hit := [-1.0, 0.0]
	var t := [0.0]
	var on_hit := func(amount: float, _from: Vector3):
		if hit[0] < 0.0:
			hit[0] = t[0] - starts[0]
			hit[1] = amount
	p.damaged.connect(on_hit)
	var before := -1.0
	while starts.size() < 2 and t[0] < 9.0:
		await get_tree().physics_frame
		t[0] += get_physics_process_delta_time()
		p.health = 100.0
		if z._attack_t >= 0.0 and (before < 0.0 or z._attack_t < before):
			starts.append(t[0])
		before = z._attack_t
	p.damaged.disconnect(on_hit)
	g.debug_despawn_zombies()
	return [hit[0], (starts[1] - starts[0]) if starts.size() > 1 else -1.0, hit[1]]

func _came() -> float:
	var z: Zombie = g._make_zombie("walker", g._walkable(p.global_position - p.global_basis.z * 9.0), p.rotation.y + PI)
	z.runs = true
	z.speed = 3.0
	z.rising = 0.01
	await wait(0.3)
	var from := z.global_position
	await wait(0.8)
	var d := z.global_position.distance_to(from)
	g.debug_despawn_zombies()
	return d

func near(a: float, b: float, slack := 0.1) -> bool:
	return absf(a - b) <= absf(b) * slack

func _tuning() -> void:
	g.set_process(false)       # no rounds
	p.infinite_ammo = true
	p.give_weapon("m870")
	await wait(1.0)
	var walk := await _walked()
	var jump := await _jumped()
	var shot := await _shot_felt()
	var swing := await _swung()
	var came := await _came()
	print("TEST at 1x: walk %.2f m, jump %.2f m, shot %s, swing %s, zombie %.2f m" % [walk, jump, shot, swing, came])
	check("1x swing is as before", near(swing[0], 0.32, 0.15) and near(swing[1], 1.4) and swing[2] == 40.0)
	tune("player_speed", 1.5)
	var v := await _walked()
	check("player speed 1.5x", near(v, walk * 1.5), v)
	tune("jump", 2.0)
	v = await _jumped()
	check("jump 2x as high", near(v, jump * 2.0), v)
	tune("recoil", 2.0)
	var s := await _shot_felt()
	check("recoil 2x, kick unchanged", near(s[0], shot[0] * 2.0) and near(s[1], shot[1]), s)
	tune("recoil", 0.0)
	tune("kick", 3.0)
	s = await _shot_felt()
	check("no recoil, kick 3x", absf(s[0]) < 0.001 and near(s[1], shot[1] * 3.0), s)
	tune("swipe_speed", 2.0)
	tune("zombie_damage", 0.5)
	s = await _swung()
	check("swipe 2x: hits in half the time, same gap, half damage", near(s[0], 0.16, 0.2) and near(s[1], 1.4) and s[2] == 20.0, s)
	tune("swipe_speed", 0.4)
	tune("swipe_gap", 0.5)
	s = await _swung()
	check("swipe 0.4x: hits late, next one right after", near(s[0], 0.8, 0.1) and near(s[1], 2.0), s)
	tune("zombie_speed", 2.0)
	v = await _came()
	check("zombie speed 2x", near(v, came * 2.0, 0.15), v)
	check("numbers as text", Tuning.as_text().contains("Weapon kick 3x"), Tuning.as_text())
	press("Reset all")
	check("reset", Tuning.changed().is_empty() and (g.debug._panel.find_child("kick", true, false) as HSlider).value == 1.0)

func _player() -> void:
	p.points = 700
	flip("Infinite points", true)
	check("spending is free", p.spend(5000) and p.points == 999999, p.points)
	p.add_points(60)
	flip("Infinite points", false)
	check("real points come back", p.points == 760, p.points)
	p.take_damage(30, Vector3.ZERO)
	check("hurt without god mode", p.health < 100.0, p.health)
	p.health = 100.0
	flip("God mode", true)
	p.take_damage(500, Vector3.ZERO)
	check("god mode", p.alive and p.health == 100.0)
	flip("God mode", false)
	# noclip: straight through the map for 3 seconds, then off while under the ground
	var start := p.global_position
	flip("Fly / noclip", true)
	Input.action_press("move_forward")
	await wait(3.0)
	Input.action_release("move_forward")
	check("noclip moves", p.global_position.distance_to(start) > 20.0, p.global_position)
	p.global_position = Vector3(3, -6, 3)
	await wait(0.1)
	flip("Fly / noclip", false)
	await wait(1.0)
	check("noclip off under the map puts you on the ground", p.global_position.y > -0.5 and p.is_on_floor(), p.global_position)
	flip("Fly / noclip", true)
	p.global_position = start + Vector3.UP * 5.0
	await wait(0.1)
	flip("Fly / noclip", false)
	await wait(2.0)
	check("noclip off in the air drops you", p.is_on_floor() and Vector2(p.global_position.x - start.x, p.global_position.z - start.z).length() < 1.0, p.global_position)

## Does the middle of the screen point at the same spot your bullets go to?
func _crosshair_error() -> float:
	var eye := p.camera.global_transform
	var cam := get_viewport().get_camera_3d()
	var q := PhysicsRayQueryParameters3D.create(eye.origin, eye.origin - eye.basis.z.normalized() * 250.0, 1 | 8)
	q.collide_with_areas = true
	var hit := p.get_world_3d().direct_space_state.intersect_ray(q)
	var at: Vector3 = hit.position if not hit.is_empty() else q.to
	return rad_to_deg((-cam.global_basis.z).angle_to(at - cam.global_position))

func _in_wall(cam: Camera3D) -> bool:
	var q := PhysicsShapeQueryParameters3D.new()
	var ball := SphereShape3D.new()
	ball.radius = 0.1
	q.shape = ball
	q.transform.origin = cam.global_position
	q.collision_mask = 1
	return not p.get_world_3d().direct_space_state.intersect_shape(q, 1).is_empty()

func _third() -> void:
	flip("Stop new zombies", true)
	await wait(0.5)
	flip("Third person", true)
	await wait(0.3)
	var cam := get_viewport().get_camera_3d()
	check("camera is behind you", cam != p.camera and cam.global_position.distance_to(p.camera.global_position) > 2.0)
	check("your body shows, first-person arms don't", p.third_person.body.visible and not p.view_container.visible)
	check("your body isn't a teammate", g.teammates().is_empty() and get_tree().get_nodes_in_group("teammates").is_empty())
	var ok := true
	for id in WeaponData.WEAPONS:
		p.give_weapon(id)
		await wait(0.1)
		ok = ok and p.third_person.body.gun_id == id and p.third_person.body.muzzle().distance_to(p.global_position + Vector3.UP * 1.4) < 1.6
	check("holds all the guns", ok)
	# all round the map, in every direction
	var worst := 0.0
	var walls := 0
	var spots: Array = [g._start_spot(1)] + g.spawns.map(func(s): return s.global_position)
	for s in spots:
		p.global_position = g._walkable(s) + Vector3.UP * 0.1
		for k in 8:
			p.rotation.y = k * TAU / 8.0
			await wait(0.05)
			worst = maxf(worst, _crosshair_error())
			walls += int(_in_wall(cam))
	check("crosshair is true", worst < 1.0, worst)
	check("camera stays out of walls", walls == 0, walls)
	# shoot a zombie through the third-person crosshair
	p.global_position = g._start_spot(1)
	p.rotation.y = 0.0
	p.give_weapon("m4")
	g.debug_spawn("walker")
	await wait(2.0)
	var z: Zombie = zeds()[0]
	Input.action_press("fire")
	for i in 40:
		var d := z.global_position + Vector3.UP * 1.1 - p.camera.global_position
		p.rotation.y = atan2(-d.x, -d.z)
		p.pitch = atan2(d.y, Vector2(d.x, d.z).length())
		await wait(0.05)
	Input.action_release("fire")
	check("you can shoot zombies", p.kills == 1, p.kills)
	Input.action_press("crouch")
	await wait(0.5)
	check("crouches", p.third_person.body._hold.crouch > 0.9, p.third_person.body._hold.crouch)
	Input.action_release("crouch")
	flip("Fly / noclip", true)
	Input.action_press("move_forward")
	await wait(1.5)
	Input.action_release("move_forward")
	check("works with noclip", p.third_person.body.global_position.distance_to(p.global_position) < 0.1 and _crosshair_error() < 1.0)
	flip("Fly / noclip", false)
	flip("Third person", false)
	await wait(0.2)
	check("back to first person", get_viewport().get_camera_3d() == p.camera and p.view_container.visible and p.third_person == null)
	flip("Third person", true)
	press("Add teammate")
	await wait(0.3)
	p.take_damage(500, Vector3.ZERO)
	await wait(0.5)
	check("shows you down", p.third_person.body.downed and p.third_person.body._hold.influence < 0.1)
	await wait(7.0)
	check("and back up", p.alive and p.third_person.body._hold.influence > 0.9)

func _shots3() -> void:
	var out: String = OS.get_cmdline_user_args()[1]
	flip("God mode", true)
	flip("Stop new zombies", true)
	flip("Third person", true)
	p.give_weapon("m4")
	g.debug_spawn("walker", 3)
	await wait(2.0)
	await _shot(out + "/third_1_idle.png")
	Input.action_press("aim")
	await wait(0.5)
	await _shot(out + "/third_2_aim.png")
	Input.action_release("aim")
	Input.action_press("move_forward")
	Input.action_press("sprint")
	await wait(0.7)
	await _shot(out + "/third_3_sprint.png")

func _rounds() -> void:
	flip("God mode", true)
	press("Skip round")
	await wait(1.0)
	check("skip to round 1", g.round_num == 1 and g.in_round, g.round_num)
	press("Skip round")
	await wait(1.0)
	check("skip to round 2", g.round_num == 2 and g.in_round, g.round_num)
	press("Skip 5 rounds")
	await wait(1.0)
	check("skip five", g.round_num == 7 and g.in_round, g.round_num)
	await wait(6.0)
	check("round spawns zombies", zeds().size() > 0, zeds().size())
	var left: int = g.to_spawn
	flip("Stop new zombies", true)
	press("Despawn all")
	await wait(1.0)
	check("despawn removes them, round goes on", zeds().is_empty() and g.alive_count == 0 and g.to_spawn == left and g.in_round, [zeds().size(), g.alive_count, g.to_spawn, left])
	await wait(4.0)
	check("none come while stopped", zeds().is_empty() and g.in_round)
	g.debug._count_spin.value = 12
	for k in ["Walker", "Runner", "Brute"]:
		press(k)
	check("spawn 12 of each", zeds().size() == 36 and g.alive_count == 36, zeds().size())
	var nav: RID = p.get_world_3d().navigation_map
	check("all on walkable ground", zeds().all(func(z): return z.position.distance_to(NavigationServer3D.map_get_closest_point(nav, z.position)) < 0.3))
	g.debug._count_spin.value = 24
	press("Walker")
	press("Walker")
	check("never more than 60", zeds().size() == 60, zeds().size())
	flip("Freeze zombies", true)
	await wait(2.0)
	var was := zeds().map(func(z): return z.global_position)
	await wait(1.0)
	var moved := 0
	for i in zeds().size():
		moved += int(zeds()[i].global_position.distance_to(was[i]) > 0.05 or zeds()[i].rising > 0.0)
	check("freeze: all up and still", moved == 0, moved)
	flip("Freeze zombies", false)
	press("Kill all")
	flip("Stop new zombies", false)
	await wait(1.0)
	check("kill all ends the round", not g.in_round and g.round_num == 7)
	press("Fast 4x")
	check("fast forward", Engine.time_scale == 4.0)
	await wait(10.0)
	check("next round starts", g.round_num == 8 and g.in_round, g.round_num)
	press("Normal")
	check("normal speed", Engine.time_scale == 1.0)
	# health grows fast, rests, climbs slowly after round 10 and stops; the crowd keeps growing
	var hps := [1, 5, 10, 11, 20, 30, 43, 60].map(Zombie.base_health)
	check("health grows, rests, climbs slowly, then stops", hps == [150.0, 550.0, 550.0, 600.0, 1050.0, 1550.0, 2200.0, 2200.0], hps)
	var counts := range(1, 41).map(g._zombie_count)
	check("every round has more zombies", range(1, 40).all(func(i): return counts[i] > counts[i - 1]), counts)
	g.debug_set_round(31)          # 30 is a boss round
	await wait(6.0)
	check("round 31 zombies have the health for that round", not zeds().is_empty() and zeds().all(func(z): return is_equal_approx(z.max_hp, Zombie.base_health(31) * Zombie.TYPES[z.kind]["hp"])), zeds().size())

func _bots() -> void:
	flip("God mode", true)
	flip("Stop new zombies", true)
	for i in 4:
		press("Add teammate")
	check("3 teammates at most", g.remotes.size() == 3, g.remotes.values().map(func(b): return b.player_name))
	await wait(1.0)
	# walk to the far side of the map: do they come along?
	for goal in [g.box.global_position + g.box.global_basis.z * 2.0, g._start_spot(1)]:
		p.global_position = g._walkable(goal) + Vector3.UP * 0.1
		await wait(20.0)
		var far: Array = g.remotes.values().map(func(b): return snappedf(b.global_position.distance_to(p.global_position), 0.1))
		check("they follow", far.max() < 9.0, far)
		var off: Array = g.remotes.values().map(func(b): return snappedf(b.global_position.distance_to(g._walkable(b.global_position)), 0.01))
		check("on the ground", off.max() < 0.5, off)
	g.debug._count_spin.value = 8
	press("Walker")
	var kills0 := p.kills
	await wait(25.0)
	check("they shoot the zombies", zeds().size() <= 2, zeds().size())
	check("their kills aren't yours", p.kills == kills0 and p.points == 500, p.points)
	check("they earn points", g.remotes.values().any(func(b): return b.points > 500), g.remotes.values().map(func(b): return b.points))
	flip("Teammates can't be hurt", true)
	var b: Bot = g.remotes[-1]
	b.take_damage(500, Vector3.ZERO)
	check("teammate god mode", b.alive)
	press("Walker")
	await wait(3.0)
	press("Remove all")
	await wait(2.0)
	check("removed", g.remotes.is_empty() and get_tree().get_nodes_in_group("teammates").is_empty() and zeds().size() > 0)
	check("zombies go for you again", zeds().all(func(z): return z.target == p))
	press("Add teammate")
	check("can add again", g.remotes.size() == 1)

func _revive() -> void:
	flip("Stop new zombies", true)
	press("Add teammate")
	press("Add teammate")
	await wait(3.5)
	var a: Bot = g.remotes[-1]
	var b: Bot = g.remotes[-2]
	a.take_damage(500, Vector3.ZERO)
	check("teammate goes down", a.downed and not a.alive)
	await wait(6.0)
	check("other teammate revives them", a.alive and not a.downed)
	p.take_damage(500, Vector3.ZERO)
	check("you go down, game goes on", p.downed and not g.game_over)
	await wait(7.0)
	check("they revive you", p.alive and not p.downed and not g.game_over)
	# you revive them (hold E)
	press("Remove all")
	press("Add teammate")
	await wait(0.5)
	a = g.remotes[-1]
	a.take_damage(500, Vector3.ZERO)
	p.global_position = a.global_position + Vector3(0, 0, 1.5)
	Input.action_press("interact")
	a.interact(p)
	await wait(3.0)
	Input.action_release("interact")
	check("you revive them", a.alive)
	# bleeding out: back next round
	p.global_position = g._start_spot(1)
	a.take_damage(500, Vector3.ZERO)
	await wait(31.0)
	check("bled out", not a.alive and not a.downed)
	press("Skip round")
	await wait(1.5)
	check("back next round", a.alive)
	# everyone down = game over
	a.take_damage(500, Vector3.ZERO)
	p.take_damage(500, Vector3.ZERO)
	await wait(1.0)
	check("everyone down is game over", g.game_over)

func _menu() -> void:
	Settings.dev_unlocked = true
	key(KEY_F1)
	await wait(0.2)
	check("F1 opens it", g.debug.is_open() and not p.input_enabled)
	key(KEY_ESCAPE)
	await wait(0.2)
	check("Esc closes it", not g.debug.is_open() and p.input_enabled and not g._pause.visible)
	key(KEY_ESCAPE)
	await wait(0.2)
	var b: Button = g._pause.find_child("Debugmenu(F1)", true, false)
	check("pause menu has it", g._pause.visible and b.visible)
	key(KEY_F1)
	await get_tree().create_timer(0.2, true).timeout
	check("F1 does nothing while paused", not g.debug.is_open())
	b.pressed.emit()
	await wait(0.2)
	check("pause menu button opens it", g.debug.is_open() and not g._pause.visible and not get_tree().paused)
	g.set_paused(true)
	check("pausing closes it", not g.debug.is_open())
	g.set_paused(false)
	p.take_damage(500, Vector3.ZERO)
	await wait(0.2)
	check("no teammates: dying is game over, as before", g.game_over)

func _shots() -> void:
	var out: String = OS.get_cmdline_user_args()[1]
	flip("God mode", true)
	flip("Stop new zombies", true)
	for i in 3:
		press("Add teammate")
	g.debug_spawn("walker", 5)
	p.rotation.y += 0.15
	await wait(3.0)
	await _shot(out + "/debug_1_teammates.png")
	# step back and look at the teammates while they fight
	p.set_physics_process(false)
	p.global_position += p.global_basis * Vector3(1.5, 0, 5.5)
	g.debug_spawn("runner", 5)
	for z in zeds():
		z.global_position -= p.global_basis.z * 10.0
	await wait(1.9)
	await _shot(out + "/debug_1b_teammates.png")
	p.set_physics_process(true)
	key(KEY_F1)
	await wait(0.5)
	await _shot(out + "/debug_2_menu.png")
	(g.debug._panel.get_child(0) as ScrollContainer).scroll_vertical = 2000
	await _shot(out + "/debug_3_menu_bottom.png")

func _shot(path: String) -> void:
	for i in 3:
		await get_tree().process_frame
	get_viewport().get_texture().get_image().save_png(path)
