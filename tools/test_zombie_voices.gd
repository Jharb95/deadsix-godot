extends Node
## Dev tool: 20 zombies swinging at the player at once. Counts how many voices play,
## and checks that the mouths move with them.
##   godot --headless --fixed-fps 60 --path . res://tools/test_zombie_voices.tscn

const CROWD := 20
const SECS := 30.0


func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await get_tree().create_timer(0.6).timeout
	g.set_process(false)
	var p: Player = g.player
	var home := p.global_position
	var zs: Array[Zombie] = []
	for i in CROWD:
		var a := TAU * i / CROWD
		var z: Zombie = g._make_zombie(["walker", "brute", "runner"][i % 3], home + Vector3(sin(a), 0, cos(a)) * (1.2 + (i % 3) * 0.4), a)
		z.rising = 0.01
		zs.append(z)
	var swings := 0
	var snarls := 0
	var others := 0
	var talking := 0.0
	var quiet := 0.0
	var was := {}
	var t := 0.0
	while t < SECS:
		await get_tree().physics_frame
		t += get_physics_process_delta_time()
		p.health = 100000.0
		p.global_position = home
		p.velocity = Vector3.ZERO
		for z in zs:
			var w: Array = was.get(z, [-1.0, ""])
			if z._attack_t >= 0.0 and w[0] < 0.0:
				swings += 1
			var s: String = z._jaw._shape
			if s != "" and w[1] == "":
				if s in [ZombieMouths.OPEN["zombie_attack1"], ZombieMouths.OPEN["zombie_attack2"], ZombieMouths.OPEN["zombie_attack3"]]:
					snarls += 1
				else:
					others += 1
			if s != "":
				talking = maxf(talking, z._jaw._open)
			else:
				quiet = maxf(quiet, z._jaw._open)
			was[z] = [z._attack_t, s]
	print("TEST %d zombies, %d s: %d swings, %d attack snarls, %d other voices" % [CROWD, int(SECS), swings, snarls, others])
	print("TEST jaw opens up to %.0f degrees while making noise, %.0f when quiet" % [talking, quiet])
	print("TEST ", "ok" if swings > 60 and snarls <= SECS / 2.5 + 1 and snarls + others <= SECS / 0.9 + 2 and talking > 14.0 else "WRONG")
	get_tree().quit()
