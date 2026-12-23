extends Node
## Dev tool: 20 zombies swinging at the player at once. Checks that every swing
## is heard right as it starts, that the other voices still take turns, and that the mouths move.
##   godot --headless --fixed-fps 60 --path . res://tools/test_zombie_voices.tscn

const CROWD := 20
const SECS := 15.0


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
	var loudest := -99.0
	var quietest := 99.0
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
			var s: String = z._jaw._shape
			var snarl: bool = s in [ZombieMouths.OPEN["zombie_attack1"], ZombieMouths.OPEN["zombie_attack2"], ZombieMouths.OPEN["zombie_attack3"]]
			if z._attack_t >= 0.0 and w[0] < 0.0:
				swings += 1
				for q in Sfx._swipes:
					if snarl and q.playing and q.global_position.distance_to(z.global_position + Vector3.UP * 1.6) < 0.2:
						snarls += 1
						loudest = maxf(loudest, q.volume_db)
						quietest = minf(quietest, q.volume_db)
						break
			if s != "" and s != w[1] and not snarl:
				others += 1
			if s != "":
				talking = maxf(talking, z._jaw._open)
			else:
				quiet = maxf(quiet, z._jaw._open)
			was[z] = [z._attack_t, s]
	print("TEST %d zombies, %d s: %d swings, %d attack snarls, %d other voices" % [CROWD, int(SECS), swings, snarls, others])
	print("TEST jaw opens up to %.0f degrees while making noise, %.0f when quiet" % [talking, quiet])
	print("TEST swipes were between %.1f and %.1f dB" % [quietest, loudest])
	# a friend's copy of the game: one snarl for each new swing the host tells it about
	var copy := zs[0]
	copy.set_physics_process(false)
	copy._net_anim = 0
	var before: int = Sfx._next_swipe
	for a in ["Walk", "swipes/Swipe_R", "swipes/Swipe_R", "swipes/Swipe_L", "Walk"]:
		copy.net_target(copy.global_position, 0.0, Zombie.ANIMS.find(a))
	var online := posmod(Sfx._next_swipe - before, Sfx.SWIPES)
	print("TEST online copy: 2 swings, %d snarls" % online)
	print("TEST ", "ok" if swings > 60 and snarls == swings and others <= SECS / 0.9 + 2 and talking > 14.0 and online == 2 else "WRONG")
	get_tree().quit()
