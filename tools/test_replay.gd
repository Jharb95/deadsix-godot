extends Node
## Dev tool: play, leave the match, play again and keep making bullet holes / blood.
func _ready() -> void:
	_go.call_deferred()

func _round(n: int) -> void:
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await get_tree().create_timer(0.4).timeout
	for i in 60:
		FX.impact(g, Vector3(randf_range(-5, 5), 0.0, randf_range(-5, 5)), Vector3.UP)
		FX.blood(g, Vector3(randf_range(-5, 5), 1.0, randf_range(-5, 5)), Vector3.FORWARD, true)
	await get_tree().create_timer(0.3).timeout
	print("TEST match %d ok, decals tracked: %d" % [n, FX._decals.size()])
	g.queue_free()
	await get_tree().process_frame

func _go() -> void:
	for n in 3:
		await _round(n + 1)
	print("TEST done")
	get_tree().quit()
