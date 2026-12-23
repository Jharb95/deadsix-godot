extends Node
## Dev tool: holds the trigger while aiming with every gun, and checks that the sight keeps
## pointing where the bullets go and that the muzzle flash stays below it.
## godot --headless --fixed-fps 60 --path . res://tools/test_recoil.tscn [-- <weapon kick, 1 = normal>]
const MOST_OFF := 0.1      # degrees between the sight and the bullets


func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	var g: Node = (load("res://scenes/zombies.tscn") as PackedScene).instantiate()
	get_tree().root.add_child(g)
	await get_tree().create_timer(0.5).timeout
	g.set_process(false)   # no rounds
	var p: Player = g.player
	p.infinite_ammo = true
	if OS.get_cmdline_user_args():
		Tuning.put("kick", float(OS.get_cmdline_user_args()[0]))
	var bad := 0
	for id in WeaponData.WEAPONS:
		p.give_weapon(id)
		p.pitch = 0.0
		await get_tree().create_timer(0.6).timeout
		Input.action_press("aim")
		await get_tree().create_timer(1.2).timeout
		var gun := p.current_gun()
		var shots := [0]
		var count := func(_id): shots[0] += 1
		p.fired.connect(count)
		var off := 0.0
		var flash_top := -INF
		var push := 0.0            # how far the gun is shoved back
		var gap := INF             # closest the sight glass comes to your eye
		var rest: float = gun.node.position.z
		Input.action_press("fire")
		for i in 90:
			await get_tree().process_frame
			var view: Basis = p.camera.global_basis.orthonormalized()
			var barrel: Vector3 = -gun.node.global_basis.orthonormalized().z
			off = maxf(off, rad_to_deg(barrel.angle_to(-view.z)))
			push = maxf(push, gun.node.position.z - rest)
			if gun.lens:
				var glass: Vector3 = gun.lens.global_transform * gun.lens.get_aabb().get_center()
				gap = minf(gap, -(p.view_camera.global_transform.affine_inverse() * glass).z)
			if gun.flash.visible:
				var at: Vector3 = p.view_camera.global_transform.affine_inverse() * gun.flash.global_position
				flash_top = maxf(flash_top, at.y + Player.FLASH_SIZE * 0.5 * gun.flash.scale.y)
		var climb := rad_to_deg(p.pitch + p.recoil_offset.y)
		Input.action_release("fire")
		Input.action_release("aim")
		p.fired.disconnect(count)
		await get_tree().create_timer(1.5).timeout
		var settled := absf(p.shove_gun.value) + absf(p.shove_view.value) + absf(p.camera.position.z)
		var ok: bool = shots[0] > 0 and off < MOST_OFF and flash_top < 0.0 and climb > 0.0 \
			and push > 0.002 and gap > 0.025 and settled < 0.01
		if not ok:
			bad += 1
		print("%s %-8s shots %2d  sight off by %.2f deg  view climbed %.1f deg  flash top %.1f mm from the sight line  pushed back %.0f mm  glass %.0f mm from the eye" % [
			"ok  " if ok else "FAIL", id, shots[0], off, climb, flash_top * 1000.0, push * 1000.0, gap * 1000.0])
	print("RECOIL TEST ", "PASSED" if bad == 0 else "FAILED (%d guns)" % bad)
	get_tree().quit(bad)
