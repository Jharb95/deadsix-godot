extends Node
## Dev tool: body armor, plates and the health bar.
##   godot --headless --fixed-fps 60 --path . res://tools/test_armor.tscn -- check [downtown|lab]
##   (with a screen) res://tools/test_armor.tscn -- shots <out_dir>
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

func act(action: String, down := true) -> void:
	var e := InputEventAction.new()
	e.action = action
	e.pressed = down
	Input.parse_input_event(e)

func stand_at(n: String) -> Node3D:
	var w: Node3D = g.map.get_node("WallBuys/" + n)
	var at := w.global_position + w.global_basis.z * 1.5
	p.global_position = Vector3(at.x, w.global_position.y - 1.4, at.z)
	p.rotation.y = w.global_rotation.y
	p.pitch = deg_to_rad(-3)
	p.velocity = Vector3.ZERO
	await wait(0.6)
	return w

func use(n: String) -> void:
	var w := await stand_at(n)
	check("can reach " + n, p.interact_target == w, g.hud._prompt.text)
	act("interact")
	await wait(0.1)
	act("interact", false)

func _go() -> void:
	var args := OS.get_cmdline_user_args()
	var shots := args[0] == "shots"
	Settings.map_id = args[1] if args.size() > 1 and not shots else "downtown"
	g = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await wait(0.6)
	p = g.player
	g.debug_no_spawns = true
	if g._pause.visible:
		g.set_paused(false)
	if shots:
		await _shots(args[1])
	else:
		await _check()
	print("TEST armor DONE, %d failed" % fails)
	get_tree().quit(1 if fails else 0)

func _check() -> void:
	p.points = 100
	await use("ArmorBuy_vest")
	check("too poor", not p.has_vest and p.points == 100)
	p.points = 3000
	await use("ArmorBuy_plate1")
	check("bought a plate first", p.plates == 1 and p.points == 2750)
	act("plate"); act("plate", false)
	await wait(0.2)
	check("no vest, plate stays in the pocket", p.plate_t < 0.0 and p.plates == 1)
	await use("ArmorBuy_vest")
	check("vest comes empty", p.has_vest and p.armor == 0.0 and p.points == 1750)
	await use("ArmorBuy_vest")
	check("can't buy it twice", p.points == 1750)
	for i in 3:
		await use("ArmorBuy_plate2")
	check("four plates", p.plates == 4 and p.points == 1000, p.plates)
	p.add_points(5000)
	await use("ArmorBuy_plate1")
	await use("ArmorBuy_plate1")
	check("never more than five", p.plates == 5 and p.points == 5750, p.plates)
	# one press = one plate
	act("plate"); act("plate", false)
	await wait(0.3)
	var mag: int = p.current_gun().mag
	act("fire")
	await wait(0.2)
	act("fire", false)
	check("can't shoot while doing it", p.current_gun().mag == mag)
	await wait(2.0)
	check("one plate in", p.armor == 50.0 and p.plates == 4 and p.plate_t < 0.0, p.armor)
	# knifing gives up on it and keeps the plate
	act("plate"); act("plate", false)
	await wait(0.3)
	act("melee"); act("melee", false)
	await wait(1.5)
	check("knife cancels", p.armor == 50.0 and p.plates == 4)
	# held = keeps going until the vest is full
	act("plate")
	await wait(4.5)
	act("plate", false)
	check("holding G fills the vest", p.armor == 150.0 and p.plates == 2, [p.armor, p.plates])
	act("plate"); act("plate", false)
	await wait(1.6)
	check("full vest wastes nothing", p.plates == 2)
	p.take_damage(40, Vector3.ZERO)
	check("armor takes the hit", p.armor == 110.0 and p.health == 100.0)
	p.take_damage(130, Vector3.ZERO)
	check("the rest gets through", p.armor == 0.0 and p.health == 80.0, p.health)
	await wait(4.0)
	check("health grows back, armor doesn't", p.health == 100.0 and p.armor == 0.0)
	act("plate"); act("plate", false)
	await wait(0.3)
	p.take_damage(500, Vector3.ZERO)
	check("still dies", not p.alive and p.plates == 2 and p.plate_t < 0.0)

func _shot(path: String) -> void:
	await get_tree().process_frame
	await get_tree().process_frame
	get_viewport().get_texture().get_image().save_png(path)

func _shots(out: String) -> void:
	p.points = 3500
	p.give_weapon("m4")
	await stand_at("ArmorBuy_vest")
	await _shot(out + "/armor_1_vest.png")
	p.give_vest()
	p.plates = 4
	await stand_at("ArmorBuy_plate1")
	await _shot(out + "/armor_2_plate.png")
	p.global_position = g.map.get_node("PlayerStart").global_position
	p.rotation.y = 0.0
	await wait(0.5)
	p.set_process(false)
	for t in [0.12, 0.25, 0.45, 0.62, 0.74]:
		p.plate_t = t
		for i in 14:
			p._update_viewmodel(0.05)
		await _shot(out + "/armor_3_%02d.png" % int(t * 100))
	p.plate_t = -1.0
	p.set_process(true)
	p.armor = 120.0
	p.plates = 2
	p.health = 65.0
	p.since_hurt = -99.0
	await wait(1.5)
	await _shot(out + "/armor_4_hud.png")
