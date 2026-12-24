class_name HUD
extends CanvasLayer
## Everything drawn on top of the game: crosshair, hitmarkers, ammo, points,
## the round counter, damage flash, the "press E" prompt.

const RED := Color(0.72, 0.08, 0.06)
const ARMOR := Color(0.22, 0.55, 1.0)
const GOLD := Color(1.0, 0.86, 0.35)
const CHALK := Color(0.93, 0.92, 0.88)

var player: Player
var game: Node

var _cross: Control
var _vignette: ColorRect
var _round_label: Label
var _round_shadow: Label
var _best: Label
var _points_label: Label
var _points_box: Control
var _ammo_mag: Label
var _ammo_res: Label
var _gun_name: Label
var _prompt: Label
var _center: Label
var _sub: Label
var _hint: Label
var _fps: Label
var _team: VBoxContainer
var _vitals: Vitals

var _hit_t := 0.0
var _hit_head := false
var _hit_kill := false
var _dmg_flash := 0.0
var _dmg_dirs: Array = []     # [{angle, t}]
var _round_t := 9.0
var _center_t := 0.0
var _oswald_bold: Font
var _marker: Font


func _ready() -> void:
	layer = 5
	_oswald_bold = load("res://assets/fonts/Oswald-Bold.woff2")
	_marker = load("res://assets/fonts/PermanentMarker.woff2")
	var root := Control.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(root)

	_vignette = _shader_rect(root, """
shader_type canvas_item;
uniform float hurt = 0.0;
uniform float flash = 0.0;
void fragment() {
	vec2 p = UV - 0.5;
	float r = length(p * vec2(1.6, 1.0));
	float edge = smoothstep(0.35, 0.95, r);
	float a = edge * (hurt * 0.85 + flash * 0.5) + flash * 0.06;
	COLOR = vec4(0.45, 0.0, 0.0, clamp(a, 0.0, 0.9));
}""")

	_cross = Control.new()
	_cross.set_anchors_preset(Control.PRESET_FULL_RECT)
	_cross.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_cross.draw.connect(_draw_cross)
	root.add_child(_cross)

	# round counter (top left, red chalk like the old zombies games)
	_round_shadow = _label(root, "", _marker, 110, Color(0, 0, 0, 0.5))
	_round_shadow.position = Vector2(40, 18)
	_round_label = _label(root, "", _marker, 110, RED)
	_round_label.position = Vector2(36, 12)
	_best = _label(root, "", _oswald_bold, 24, GOLD)
	_best.position = Vector2(42, 158)
	_best.add_theme_constant_override("outline_size", 6)
	_best.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.7))

	# points (bottom left)
	_points_box = Control.new()
	root.add_child(_points_box)
	UI.place(_points_box, 0.0, 1.0, 40, -150, 300, 60)
	_team = VBoxContainer.new()
	root.add_child(_team)
	UI.place(_team, 0.0, 1.0, 40, -390, 360, 170)
	_vitals = Vitals.new()
	_vitals.font = _oswald_bold
	root.add_child(_vitals)
	UI.place(_vitals, 0.0, 1.0, 40, -204, 420, 56)
	_team.alignment = BoxContainer.ALIGNMENT_END
	_points_label = _label(_points_box, "500", _oswald_bold, 46, Color(1.0, 0.86, 0.35))
	_points_label.add_theme_constant_override("outline_size", 8)
	_points_label.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.7))

	# ammo (bottom right)
	var ammo := VBoxContainer.new()
	ammo.alignment = BoxContainer.ALIGNMENT_END
	root.add_child(ammo)
	UI.place(ammo, 1.0, 1.0, -460, -180, 400, 120)
	var row := HBoxContainer.new()
	row.alignment = BoxContainer.ALIGNMENT_END
	ammo.add_child(row)
	_ammo_mag = _label(row, "12", _oswald_bold, 64, Color.WHITE)
	_ammo_res = _label(row, "/ 72", _oswald_bold, 30, Color(1, 1, 1, 0.6))
	_ammo_res.size_flags_vertical = Control.SIZE_SHRINK_END
	_gun_name = _label(ammo, "", null, 22, Color(1, 1, 1, 0.75))
	_gun_name.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_gun_name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	for l in [_ammo_mag, _ammo_res, _gun_name]:
		l.add_theme_constant_override("outline_size", 6)
		l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.6))

	_prompt = _label(root, "", null, 26, Color.WHITE)
	_prompt.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	UI.place(_prompt, 0.5, 1.0, -400, -230, 800, 40)
	_prompt.add_theme_constant_override("outline_size", 7)
	_prompt.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))

	_hint = _label(root, "RELOAD", _oswald_bold, 26, Color(1, 0.85, 0.4))
	_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	UI.place(_hint, 0.5, 0.5, -150, 50, 300, 40)
	_hint.add_theme_constant_override("outline_size", 6)
	_hint.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))

	_center = _label(root, "", _marker, 84, RED)
	_center.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	UI.place(_center, 0.5, 0.0, -600, 150, 1200, 120)
	_center.add_theme_constant_override("outline_size", 10)
	_center.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.6))
	_sub = _label(root, "", null, 26, CHALK)
	_sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	UI.place(_sub, 0.5, 0.0, -600, 270, 1200, 40)
	_sub.add_theme_constant_override("outline_size", 6)
	_sub.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.7))

	_fps = _label(root, "", null, 18, Color(1, 1, 1, 0.6))
	UI.place(_fps, 1.0, 0.0, -140, 262, 120, 30)


func setup(p: Player, g: Node) -> void:
	player = p
	game = g
	player.hit_confirmed.connect(_on_hit)
	player.damaged.connect(_on_damaged)
	player.points_changed.connect(_on_points)
	player.armor_hit.connect(_vitals.on_armor_hit)
	_vitals.player = player
	_points_label.text = str(player.points)


func add_minimap(m: Minimap) -> void:
	get_child(0).add_child(m)
	UI.place(m, 1.0, 0.0, -Minimap.SIZE - 24, 20, Minimap.SIZE, Minimap.SIZE)


## PvP has no rounds, points or best scores. It draws its own scoreboard (pvp/pvp_hud.gd).
func only_fighting() -> void:
	for c: Control in [_round_label, _round_shadow, _best, _points_box, _team]:
		c.visible = false


## The home base: nobody to fight, only messages and what E does.
func only_words() -> void:
	only_fighting()
	for c: Control in [_vitals, _ammo_mag.get_parent().get_parent(), _cross, _hint]:
		c.modulate.a = 0.0


func _label(parent: Node, text: String, font: Font, size: int, color: Color) -> Label:
	var l := Label.new()
	l.text = text
	if font:
		l.add_theme_font_override("font", font)
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	return l


func _shader_rect(parent: Node, code: String) -> ColorRect:
	var r := ColorRect.new()
	r.set_anchors_preset(Control.PRESET_FULL_RECT)
	r.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var sh := Shader.new()
	sh.code = code
	var m := ShaderMaterial.new()
	m.shader = sh
	r.material = m
	parent.add_child(r)
	return r


# ---------------------------------------------------------------- events
func _on_hit(head: bool, killed: bool) -> void:
	_hit_t = 0.22 if killed else 0.14
	_hit_head = head
	_hit_kill = killed
	if killed:
		Sfx.play("headshot" if head else "kill", -6.0)
	else:
		Sfx.play("hitmarker", -10.0, randf_range(0.95, 1.05))


func _on_damaged(amount: float, from_pos: Vector3) -> void:
	if amount > 0.0:                # no red flash when the armor took all of it
		_dmg_flash = clampf(amount / 40.0, 0.4, 1.0)
	var cam := player.camera
	var to := from_pos - cam.global_position
	var fwd := -cam.global_basis.z
	var right := cam.global_basis.x
	var ang := atan2(to.dot(right), to.dot(Vector3(fwd.x, 0, fwd.z).normalized()))
	_dmg_dirs.append({"angle": ang, "t": 1.2})


func _on_points(total: int, delta: int) -> void:
	_points_label.text = str(total)
	if delta == 0:
		return
	var pop := _label(_points_box, ("+%d" if delta > 0 else "%d") % delta, _oswald_bold, 30,
		Color(1.0, 0.86, 0.35) if delta > 0 else Color(1, 0.35, 0.3))
	pop.add_theme_constant_override("outline_size", 6)
	pop.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.6))
	pop.position = Vector2(140 + randf_range(-10, 30), randf_range(-6, 10))
	var tw := pop.create_tween().set_parallel()
	tw.tween_property(pop, "position", pop.position + Vector2(randf_range(40, 90), randf_range(-14, 10)), 0.9)
	tw.tween_property(pop, "modulate:a", 0.0, 0.9).set_delay(0.2)
	tw.chain().tween_callback(pop.queue_free)
	if delta > 0 and delta < 50:
		Sfx.play("points", -18.0, randf_range(1.0, 1.15))


func show_round(n: int, first := false) -> void:
	_round_t = 0.0
	_round_label.text = _tally(n)
	_round_shadow.text = _round_label.text
	if first:
		show_message("ROUND %d" % n, "Survive.", 3.0)


## Your best round on this map, under the round number.
func show_best(text: String) -> void:
	_best.text = text


## Old-school tally marks for rounds 1-4, then numbers.
func _tally(n: int) -> String:
	return "I".repeat(n) if n < 5 else str(n)


func show_message(text: String, sub := "", secs := 3.0, color := RED) -> void:
	_center.text = text
	_center.add_theme_color_override("font_color", color)
	_center.add_theme_font_size_override("font_size", 84 if text.length() <= 16 else 56)
	_sub.text = sub
	_center_t = secs


# ---------------------------------------------------------------- per frame
func _process(delta: float) -> void:
	if player == null:
		return
	_hit_t -= delta
	_dmg_flash = maxf(0.0, _dmg_flash - delta * 1.6)
	for d in _dmg_dirs:
		d.t -= delta
	_dmg_dirs = _dmg_dirs.filter(func(d): return d.t > 0.0)

	var hurt := clampf(1.0 - player.health / player.max_health(), 0.0, 1.0)
	(_vignette.material as ShaderMaterial).set_shader_parameter("hurt", hurt * hurt * 1.4)
	(_vignette.material as ShaderMaterial).set_shader_parameter("flash", _dmg_flash)

	var g := player.current_gun()
	if not g.is_empty():
		var s := WeaponData.of(g)
		_ammo_mag.text = str(g.mag)
		_ammo_res.text = " / %d" % g.reserve
		_ammo_mag.add_theme_color_override("font_color", Color(1, 0.3, 0.25) if g.mag <= int(s["mag"]) / 4 else Color.WHITE)
		_gun_name.text = s["name"] + (" (borrowed)" if g.loan else "")
		_gun_name.add_theme_color_override("font_color", Color(WeaponData.LEVELS[g.level]["color"], 0.75 if g.level == 0 else 1.0))
		_hint.visible = player.alive and not player.reloading and g.mag <= int(s["mag"]) / 4
		_hint.text = "NO AMMO" if g.mag == 0 and g.reserve == 0 else ("RELOAD" if g.reserve > 0 else "LOW AMMO")

	# interact prompt
	var t: Node = player.interact_target
	_prompt.text = t.prompt_text(player) if t and is_instance_valid(t) and t.has_method("prompt_text") else ""
	_prompt.text = _prompt.text.replace("Hold [E]", "Press E")

	# round counter flashes white then settles into red
	_round_t += delta
	var k := clampf(_round_t / 2.5, 0, 1)
	var col := Color.WHITE.lerp(RED, k) if _round_t < 2.5 else RED
	if _round_t < 2.5:
		col.a = 0.5 + 0.5 * absf(sin(_round_t * 6.0))
	_round_label.add_theme_color_override("font_color", col)

	_center_t -= delta
	var ca := clampf(_center_t, 0, 1)
	_center.modulate.a = ca
	_sub.modulate.a = ca

	# teammates (online): name and points, like the old games
	if game and game.has_method("teammates"):
		var mates: Array = game.teammates()
		while _team.get_child_count() < mates.size():
			var l := _label(_team, "", _oswald_bold, 26, Color(0.55, 0.85, 1.0))
			l.add_theme_constant_override("outline_size", 6)
			l.add_theme_color_override("font_color", Color(0.55, 0.85, 1.0))
			l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.7))
		while _team.get_child_count() > mates.size():
			_team.get_child(_team.get_child_count() - 1).free()
		for i in mates.size():
			var m: RemotePlayer = mates[i]
			var l: Label = _team.get_child(i)
			l.text = "%s   %d%s" % [m.player_name, m.points, "   DOWN" if m.downed else ""]
	_fps.visible = Settings.show_fps
	if _fps.visible:
		_fps.text = "%d FPS" % Engine.get_frames_per_second()
	_cross.queue_redraw()


func _draw_cross() -> void:
	if player == null:
		return
	var c := _cross.size / 2.0
	var alpha := (1.0 if player.third_person else 1.0 - player.ads) * (1.0 if player.alive else 0.0)
	if player.sprinting:
		alpha *= 0.2
	var g := player.current_gun()
	if alpha > 0.02 and not g.is_empty():
		var s := WeaponData.get_stats(g.id)
		var moving := clampf(Vector2(player.velocity.x, player.velocity.z).length() / Player.WALK_SPEED, 0, 1)
		var spread: float = float(s["spread"]) * (1.0 + moving * 0.7 + (0.0 if player.is_on_floor() else 1.2)) + player.spread_bloom
		var gap := 6.0 + spread * 420.0
		var len := 10.0
		var col := Color(1, 1, 1, 0.9 * alpha)
		var sh := Color(0, 0, 0, 0.5 * alpha)
		for d in [Vector2.RIGHT, Vector2.LEFT, Vector2.UP, Vector2.DOWN]:
			_cross.draw_line(c + d * gap + Vector2(1, 1), c + d * (gap + len) + Vector2(1, 1), sh, 3.0)
			_cross.draw_line(c + d * gap, c + d * (gap + len), col, 2.0)
		_cross.draw_circle(c, 1.5, col)
	# hitmarker
	if _hit_t > 0.0:
		var a := clampf(_hit_t / 0.14, 0, 1)
		var col2 := Color(1, 0.2, 0.15, a) if _hit_kill else Color(1, 1, 1, a)
		var r1 := 7.0
		var r2 := 15.0 if not _hit_kill else 19.0
		for d in [Vector2(1, 1), Vector2(-1, 1), Vector2(1, -1), Vector2(-1, -1)]:
			var n: Vector2 = (d as Vector2).normalized()
			_cross.draw_line(c + n * r1, c + n * r2, col2, 2.5 if _hit_head else 2.0)
	# where damage came from
	for dd in _dmg_dirs:
		var a2: float = dd.angle
		var al := clampf(dd.t, 0, 1) * 0.8
		var dir := Vector2(sin(a2), -cos(a2))
		var p := c + dir * 140.0
		var side := Vector2(-dir.y, dir.x)
		_cross.draw_colored_polygon(PackedVector2Array([p + dir * 22, p + side * 26, p - side * 26]), Color(0.8, 0.05, 0.05, al))
