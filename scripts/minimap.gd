class_name Minimap
extends Control
## Round minimap in the top-right corner. It turns with you (forward is always up).
## Shows: you, teammates, wall-buys (yellow gun), body armor and plates (blue shield), the Temper Press
## (orange arrows) and the Mystery Box (blue "?"). Those last two are pinned to the edge when they're off the map,
## so you always know which way they are.
##
## The map picture is taken once, from straight above, when the game starts.

const SIZE := 230.0
const VIEW_METERS := 46.0      # how much of the world fits across the minimap

var game: Node
var player: Player
var map_tex: Texture2D
var world_center := Vector3.ZERO
var world_size := 84.0

var _rect: TextureRect
var _mat: ShaderMaterial
var _font: Font


static func snapshot(parent: Node, center: Vector3, meters: float, px := 1024) -> Texture2D:
	## Renders the map from above into a picture. Call with `await`.
	var vp := SubViewport.new()
	vp.size = Vector2i(px, px)
	vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	vp.msaa_3d = Viewport.MSAA_2X
	parent.add_child(vp)
	var cam := Camera3D.new()
	cam.projection = Camera3D.PROJECTION_ORTHOGONAL
	cam.size = meters
	cam.near = 0.5
	cam.far = 200.0
	cam.cull_mask = 1 | 1 << 11      # the loot city's ground floors are on layer 12, upstairs on 13
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0.08, 0.08, 0.09)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.85, 0.85, 0.85)
	env.ambient_light_energy = 0.9
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	cam.environment = env
	vp.add_child(cam)
	cam.position = center + Vector3.UP * 80.0
	cam.rotation_degrees = Vector3(-90, 0, 0)     # looking down, north (-Z) at the top
	cam.make_current()
	for i in 4:
		await parent.get_tree().process_frame
	var img := vp.get_texture().get_image()
	vp.queue_free()
	if img == null or img.is_empty():
		img = Image.create(8, 8, false, Image.FORMAT_RGB8)   # no graphics (dedicated / test runs)
	# darken + slightly desaturate so the markers stand out
	var small := img.duplicate() as Image
	small.resize(16, 16, Image.INTERPOLATE_TRILINEAR)
	var light := 0.0
	for i in 256:
		light += small.get_pixel(i % 16, i / 16).get_luminance() / 256.0
	img.adjust_bcs(0.85 * clampf(0.30 / maxf(light, 0.01), 1.0, 3.0), 1.15, 0.6)      # a city at night would be black
	return ImageTexture.create_from_image(img)


func setup(p_game: Node, p_player: Player, tex: Texture2D, center: Vector3, meters: float) -> void:
	game = p_game
	player = p_player
	map_tex = tex
	world_center = center
	world_size = meters
	_font = load("res://assets/fonts/Oswald-Bold.woff2")
	custom_minimum_size = Vector2(SIZE, SIZE)
	size = Vector2(SIZE, SIZE)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_rect = TextureRect.new()
	_rect.texture = tex
	_rect.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_rect.size = Vector2(SIZE, SIZE)
	_rect.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var sh := Shader.new()
	sh.code = """
shader_type canvas_item;
uniform vec2 center_uv = vec2(0.5);
uniform float angle = 0.0;
uniform float zoom = 0.5;
void fragment() {
	vec2 p = UV - 0.5;
	float r = length(p);
	float c = cos(angle), s = sin(angle);
	vec2 q = vec2(p.x * c - p.y * s, p.x * s + p.y * c);
	vec2 uv = center_uv + q * zoom;
	vec4 col = texture(TEXTURE, uv);
	if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) col = vec4(0.06, 0.06, 0.07, 1.0);
	float inside = 1.0 - smoothstep(0.47, 0.475, r);
	float ring = smoothstep(0.455, 0.465, r) * (1.0 - smoothstep(0.49, 0.5, r));
	col.rgb = mix(col.rgb, vec3(0.75, 0.2, 0.15), ring);
	COLOR = vec4(col.rgb, max(inside * 0.92, ring) * (1.0 - smoothstep(0.495, 0.5, r)));
}"""
	_mat = ShaderMaterial.new()
	_mat.shader = sh
	_rect.material = _mat
	add_child(_rect)
	var overlay := Control.new()
	overlay.size = Vector2(SIZE, SIZE)
	overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE
	overlay.draw.connect(_draw_markers.bind(overlay))
	add_child(overlay)
	set_meta("overlay", overlay)


func _process(_d: float) -> void:
	if player == null or _mat == null:
		return
	var p := player.global_position
	var u := (p.x - (world_center.x - world_size / 2.0)) / world_size
	var v := (p.z - (world_center.z - world_size / 2.0)) / world_size
	_mat.set_shader_parameter("center_uv", Vector2(u, v))
	_mat.set_shader_parameter("angle", -player.global_rotation.y)
	_mat.set_shader_parameter("zoom", VIEW_METERS / world_size)
	(get_meta("overlay") as Control).queue_redraw()


## World position -> point on the minimap. `pinned` = true if it had to be pushed to the edge.
func _to_map(world: Vector3) -> Array:
	var d := Vector2(world.x - player.global_position.x, world.z - player.global_position.z)
	var yaw := player.global_rotation.y
	var c := cos(yaw)
	var s := sin(yaw)
	var r := Vector2(d.x * c - d.y * s, d.x * s + d.y * c)    # rotate so forward is up
	var px := r / VIEW_METERS * SIZE
	var lim := SIZE * 0.42
	var pinned := px.length() > lim
	if pinned:
		px = px.normalized() * lim
	return [Vector2(SIZE, SIZE) / 2.0 + px, pinned]


func _draw_markers(o: Control) -> void:
	if player == null:
		return
	var t := Time.get_ticks_msec() / 1000.0
	# wall-buys
	var buys: Node = game.map.get_node_or_null("WallBuys") if game and game.map else null
	if buys:
		for wb in buys.get_children():
			var m: Array = _to_map((wb as Node3D).global_position)
			if m[1]:
				continue
			if wb is ArmorBuy:
				_shield_icon(o, m[0], HUD.ARMOR)
			else:
				_gun_icon(o, m[0], Color(1.0, 0.82, 0.25))
	# Temper Press
	if game:
		for p: GunPress in game.presses:
			_upgrade_icon(o, _to_map(p.global_position)[0], Color(1.0, 0.55, 0.15))
	# perk machines, only when they're near: there are too many to pin them all to the edge
	if game:
		for pm: PerkMachine in game.machines:
			var m: Array = _to_map(pm.global_position)
			if not m[1]:
				o.draw_texture_rect(Perks.icon(pm.perk), Rect2(m[0] - Vector2.ONE * 9.0, Vector2.ONE * 18.0), false)
	# Mystery Box
	if game and game.box and game.box.state != "away":
		var m: Array = _to_map(game.box.map_position())
		var pulse := 0.75 + 0.25 * sin(t * 4.0)
		o.draw_circle(m[0], 10.0, Color(0.1, 0.3, 0.6, 0.9 * pulse))
		o.draw_arc(m[0], 10.0, 0, TAU, 24, Color(0.5, 0.85, 1.0, pulse), 2.0)
		o.draw_string(_font, m[0] + Vector2(-4.5, 6.5), "?", HORIZONTAL_ALIGNMENT_LEFT, -1, 17, Color(0.9, 0.97, 1.0))
	# power-ups waiting to be picked up
	if game and game.power_ups:
		for d in game.power_ups.drops.values():
			var m: Array = _to_map(d.global_position)
			o.draw_circle(m[0], 7.0 + sin(t * 6.0), Color(0.2, 0.9, 0.15, 0.45))
			o.draw_circle(m[0], 4.0, Color(1.0, 0.8, 0.25))
	# the boss: a welding mask in red, pinned to the edge so you know where he's coming from
	for b: Boss in get_tree().get_nodes_in_group("boss"):
		if b.alive:
			var at: Vector2 = _to_map(b.global_position)[0]
			o.draw_circle(at, 10.0 + 2.0 * sin(t * 5.0), Color(0.85, 0.05, 0.03, 0.35))
			o.draw_circle(at, 7.5, Color(0.05, 0.01, 0.01, 0.95))
			o.draw_arc(at, 7.5, 0, TAU, 20, Color(1.0, 0.2, 0.12), 2.0)
			o.draw_rect(Rect2(at - Vector2(4.5, 2.0), Vector2(9.0, 3.4)), Color(1.0, 0.5, 0.15))
	# raids: the way somebody came (their body cam), exits, alarms
	if game and game.has_method("map_marks"):
		var line: PackedVector3Array = game.route_line()
		for i in line.size() - 1:
			var a: Array = _to_map(line[i])
			var b: Array = _to_map(line[i + 1])
			if not (a[1] and b[1]):
				var k := float(i) / line.size()
				o.draw_line(a[0], b[0], Color(1.0, 0.3 + 0.3 * (1.0 - k), 0.2, 0.25 + 0.75 * k), 3.0, true)
		for mark in game.map_marks():
			var m: Array = _to_map(mark["at"])
			o.draw_circle(m[0], 7.5, Color(0, 0, 0, 0.6))
			o.draw_circle(m[0], 5.5, mark["color"])
	# teammates
	if game and game.has_method("teammates"):
		for mate in game.teammates():
			var m: Array = _to_map(mate.global_position)
			var col := Color(0.35, 0.75, 1.0) if mate.get("alive") != false else Color(0.5, 0.5, 0.5)
			_arrow(o, m[0], player.global_rotation.y - mate.global_rotation.y, col, 7.0)
	# PvP: enemies who fired a moment ago
	if game and game.has_method("foes_heard"):
		for at: Vector3 in game.foes_heard():
			var m: Array = _to_map(at)
			o.draw_circle(m[0], 6.5, Color(0, 0, 0, 0.6))
			o.draw_circle(m[0], 5.0, Color(1.0, 0.2, 0.15))
	# you
	_arrow(o, Vector2(SIZE, SIZE) / 2.0, 0.0, Color.WHITE, 9.0)


func _arrow(o: Control, at: Vector2, rot: float, col: Color, s: float) -> void:
	var pts := PackedVector2Array([Vector2(0, -s), Vector2(s * 0.75, s * 0.8), Vector2(0, s * 0.35), Vector2(-s * 0.75, s * 0.8)])
	var c := cos(rot)
	var sn := sin(rot)
	for i in pts.size():
		var v := pts[i]
		pts[i] = at + Vector2(v.x * c - v.y * sn, v.x * sn + v.y * c)
	o.draw_colored_polygon(pts, col)
	pts.append(pts[0])
	o.draw_polyline(pts, Color(0, 0, 0, 0.7), 1.5)


## Double up arrow for the Temper Press.
func _upgrade_icon(o: Control, at: Vector2, col: Color) -> void:
	o.draw_circle(at, 10.0, Color(0.25, 0.10, 0.02, 0.9))
	o.draw_arc(at, 10.0, 0, TAU, 24, col, 2.0)
	for y in [-4.5, 0.5]:
		o.draw_polyline(PackedVector2Array([at + Vector2(-4.5, y + 4.0), at + Vector2(0, y), at + Vector2(4.5, y + 4.0)]), Color(1.0, 0.85, 0.6), 2.2)


## Tiny shield for body armor and plates.
func _shield_icon(o: Control, at: Vector2, col: Color) -> void:
	var pts := PackedVector2Array([Vector2(-6, -7), Vector2(6, -7), Vector2(6, 1), Vector2(0, 8), Vector2(-6, 1)])
	for i in pts.size():
		pts[i] += at
	o.draw_colored_polygon(pts, col)
	pts.append(pts[0])
	o.draw_polyline(pts, Color(0, 0, 0, 0.7), 1.5)


## Tiny gun silhouette for wall-buys.
func _gun_icon(o: Control, at: Vector2, col: Color) -> void:
	var sh := Color(0, 0, 0, 0.7)
	for pass_i in 2:
		var c := sh if pass_i == 0 else col
		var off := Vector2(1, 1) if pass_i == 0 else Vector2.ZERO
		o.draw_rect(Rect2(at + off + Vector2(-8, -3), Vector2(16, 4)), c)       # barrel + body
		o.draw_rect(Rect2(at + off + Vector2(-2, 1), Vector2(3, 5)), c)         # grip
		o.draw_rect(Rect2(at + off + Vector2(3, 1), Vector2(2, 4)), c)          # magazine
