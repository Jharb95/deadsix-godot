extends Node
## Automated play-test used while developing. Not part of the game.
## godot --path . -s res://tools/test_play.gd -- <out_dir>
var out := "/tmp"
# run: godot --path . res://tools/test_play.tscn -- <out_dir>
var game: Node
var log_lines := []

func _ready() -> void:
	_go.call_deferred()

func shot(name: String) -> void:
	await get_tree().process_frame
	await get_tree().process_frame
	get_tree().root.get_texture().get_image().save_png(out + "/" + name + ".png")

func wait(sec: float) -> void:
	await get_tree().create_timer(sec).timeout

var _current: Node
func _switch(path: String) -> void:
	if _current:
		_current.queue_free()
	_current = (load(path) as PackedScene).instantiate()
	get_tree().root.add_child.call_deferred(_current)

func note(s: String) -> void:
	print("TEST: ", s)

func _go() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() > 0:
		out = args[0]
	# 1. main menu
	_switch("res://scenes/main_menu.tscn")
	await wait(2.5)
	await shot("01_menu")
	# 2. zombies
	_switch("res://scenes/zombies.tscn")
	await wait(1.0)
	game = _current
	var p: Player = game.player
	note("player at %s, gun %s, points %d" % [p.global_position, p.current_gun().id, p.points])
	await wait(0.5)
	await shot("02_spawn")
	# wait for round 1
	await wait(3.0)
	note("round %d, to_spawn %d, alive %d" % [game.round_num, game.to_spawn, game.alive_count])
	# put a zombie in front of the player, up and walking
	var z := Zombie.new()
	z.setup("walker", 1, p, game)
	game.add_child(z)
	game.alive_count += 1
	var fwd := -p.global_basis.z
	z.global_position = p.global_position + fwd * 7.0
	z.rising = 0.01
	await wait(0.6)
	await shot("03_zombie")
	# aim at its head and fire
	note("hitboxes: %d (%s)" % [z._hitboxes.size(), ", ".join(z._hitboxes.map(func(h): return str(h.get_meta("part")) + "@" + str(snappedf(h.global_position.y - z.global_position.y, 0.01))))])
	_aim(p, _head(z))
	Input.action_press("aim")
	await wait(0.5)
	await shot("04_ads")
	var pts0 := p.points
	for i in 6:
		_aim(p, _head(z))
		Input.action_press("fire")
		await wait(0.06)
		Input.action_release("fire")
		await wait(0.18)
		if not z.alive:
			break
	Input.action_release("aim")
	note("zombie alive=%s hp=%.0f points %d -> %d, kills %d headshots %d, mag %d" % [z.alive, z.hp, pts0, p.points, p.kills, p.headshots, p.current_gun().mag])
	await wait(0.3)
	await shot("05_kill")
	# reload
	var ev := InputEventAction.new()
	ev.action = "reload"
	ev.pressed = true
	Input.parse_input_event(ev)
	await wait(0.6)
	await shot("06_reload")
	await wait(1.2)
	note("after reload mag %d reserve %d" % [p.current_gun().mag, p.current_gun().reserve])
	# 3. wall-buy: teleport in front of the M870 and buy it
	var wb: Node3D = game.map.get_node("WallBuys/WallBuy_m870")
	p.points = 2000
	var front: Vector3 = wb.global_position + wb.global_basis.z * 1.3
	p.global_position = Vector3(front.x, 0.2, front.z)
	p.rotation.y = wb.rotation.y
	p.pitch = deg_to_rad(-8)
	await wait(0.4)
	note("interact target: %s" % (p.interact_target.name if p.interact_target else "none"))
	await shot("07_wallbuy")
	if p.interact_target:
		p.interact_target.interact(p)
	await wait(0.8)
	note("guns now: %s, points %d" % [p.guns.map(func(g): return g.id), p.points])
	await shot("08_shotgun")
	# 4. let the round play: are zombies coming at us?
	p.global_position = Vector3(0, 0.2, 2)
	p.health = 100000.0
	await wait(1.0)
	var zs := get_tree().get_nodes_in_group("zombies")
	var d0 := []
	for zz in zs:
		d0.append(zz.global_position.distance_to(p.global_position))
	await wait(8.0)
	var d1 := []
	for zz in zs:
		if is_instance_valid(zz):
			d1.append(zz.global_position.distance_to(p.global_position))
	note("zombies %d, dist before %s after %s" % [zs.size(), d0.map(func(x): return snappedf(x, 0.1)), d1.map(func(x): return snappedf(x, 0.1))])
	# look at the nearest one
	var near: Node3D = null
	var nd := 999.0
	for zz in get_tree().get_nodes_in_group("zombies"):
		var dd: float = zz.global_position.distance_to(p.global_position)
		if dd < nd:
			nd = dd
			near = zz
	if near:
		_aim(p, near.global_position + Vector3.UP * 1.2)
	await wait(0.3)
	await shot("09_horde")
	# 5. die -> game over
	p.health = 10.0
	p.take_damage(50.0, p.global_position + Vector3(3, 0, 0))
	await wait(3.5)
	await shot("10_gameover")
	note("game_over=%s" % game.game_over)
	get_tree().quit()

func _head(z: Zombie) -> Vector3:
	for h in z._hitboxes:
		if h.get_meta("part") == "head":
			return h.global_position
	return z.global_position + Vector3.UP * 1.6


func _aim(p: Player, target: Vector3) -> void:
	var from := p.camera.global_position
	var d := target - from
	p.rotation.y = atan2(-d.x, -d.z)
	p.pitch = atan2(d.y, Vector2(d.x, d.z).length())
	p.recoil_offset = Vector2.ZERO
