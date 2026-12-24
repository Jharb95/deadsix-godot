class_name BodyCam
extends PanelContainer
## The body cam of somebody your squad killed: their last half minute played back from their chest, with their
## squad walking around them. It isn't a recording. The host remembers everybody's route (RaidGame._remember_routes),
## and a small camera walks it again through the city.

const LIVE := 1 << 5            # visual layer of everybody who's really there
const GHOSTS := 1 << 15         # and of the soldiers in the footage
const SIZE := Vector2i(512, 288)
const SECONDS := 30.0           # of footage
const SPEED := 2.0              # played this much faster
const EYE := 1.42

var game: Node

var _list: Array = []
var _cam: Camera3D
var _view: SubViewport
var _ghosts: Array[RemotePlayer] = []
var _stamp: Label
var _who: Label
var _dot: ColorRect
var _t := 0.0
var _from := 0.0
var _until := 0.0


func _ready() -> void:
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.02, 0.025, 0.03, 0.95)
	sb.set_corner_radius_all(12)
	sb.set_content_margin_all(6)
	add_theme_stylebox_override("panel", sb)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	var box := SubViewportContainer.new()
	box.custom_minimum_size = SIZE
	box.stretch = true
	box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var sh := Shader.new()
	sh.code = """
shader_type canvas_item;
// a cheap wide lens: the picture bulges, the corners go dark, and there's noise in it
float rnd(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
void fragment() {
	vec2 p = UV - 0.5;
	float r2 = dot(p, p);
	vec2 uv = 0.5 + p * (0.80 + 0.42 * r2);
	vec3 c;
	c.r = texture(TEXTURE, uv + p * 0.004).r;
	c.g = texture(TEXTURE, uv).g;
	c.b = texture(TEXTURE, uv - p * 0.004).b;
	float grey = dot(c, vec3(0.3, 0.59, 0.11));
	c = mix(vec3(grey), c, 0.72) * vec3(0.94, 1.03, 1.0);
	c = c * 1.25 + 0.015;
	c += (rnd(floor(UV * vec2(512.0, 288.0)) + fract(TIME) * 91.0) - 0.5) * 0.07;
	c *= 0.96 + 0.04 * sin(UV.y * 900.0);
	c *= 1.0 - smoothstep(0.18, 0.52, r2);
	COLOR = vec4(c, 1.0);
}"""
	var m := ShaderMaterial.new()
	m.shader = sh
	box.material = m
	add_child(box)
	_view = SubViewport.new()
	_view.size = SIZE
	_view.handle_input_locally = false
	_view.render_target_update_mode = SubViewport.UPDATE_DISABLED
	box.add_child(_view)
	_cam = Camera3D.new()
	_cam.fov = 92.0
	_cam.near = 0.08
	_cam.far = 160.0
	_cam.cull_mask = 1 | LevelPieces.ROOF_LAYER | 1 << 11 | 1 << 12 | GHOSTS      # the loot city has its ground floors and upstairs on layers of their own
	_view.add_child(_cam)
	var over := Control.new()
	over.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(over)
	_stamp = _words(over, 0.0, 0.0, 14, 8)
	_who = _words(over, 0.0, 1.0, 14, -34)
	_dot = ColorRect.new()
	_dot.color = Color(1, 0.15, 0.1)
	over.add_child(_dot)
	UI.place(_dot, 1.0, 0.0, -30, 14, 12, 12)
	visible = false


func _words(over: Control, ax: float, ay: float, x: float, y: float) -> Label:
	var l := UI.label(over, "", 17, Color(0.95, 0.97, 0.95), UI.bold())
	l.add_theme_constant_override("outline_size", 4)
	l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))
	UI.place(l, ax, ay, x, y, 460, 24)
	return l


func playing() -> bool:
	return visible


func play(list: Array) -> void:
	stop()
	_list = list
	_until = (list[0][1].size() - 1) * RaidGame.STEP
	_from = maxf(0.0, _until - SECONDS)
	_t = _from
	for i in range(1, list.size()):
		var r := RemotePlayer.new()
		r.player_name = list[i][0]
		r.game = game
		game.add_child(r)
		r.remove_from_group("teammates")
		r._label.visible = false
		r._set_gun(list[i][3])
		game.dress(r._model, game.route.get("team", 0))
		for v: VisualInstance3D in r.find_children("*", "VisualInstance3D", true, false):
			if not v is Light3D:
				v.layers = GHOSTS
		var at: Array = _where(list[i], _t)
		r.global_position = at[0]
		r._target_pos = at[0]
		_ghosts.append(r)
	visible = true
	_view.render_target_update_mode = SubViewport.UPDATE_ALWAYS


func stop() -> void:
	visible = false
	if _view:
		_view.render_target_update_mode = SubViewport.UPDATE_DISABLED
	for g in _ghosts:
		if is_instance_valid(g):
			g.queue_free()
	_ghosts.clear()


## One person's [place, yaw, speed] at a moment. Everybody's route ends at the kill, but not all start together.
func _where(who: Array, t: float) -> Array:
	var at: PackedVector3Array = who[1]
	var yaw: PackedFloat32Array = who[2]
	var x := at.size() - 1 - (_until - t) / RaidGame.STEP
	x = clampf(x, 0.0, at.size() - 1.001)
	var i := int(x)
	var k := x - i
	var a := at[maxi(i - 1, 0)]
	var d := at[mini(i + 2, at.size() - 1)]
	var speed := at[i].distance_to(at[i + 1]) / RaidGame.STEP
	return [at[i].cubic_interpolate(at[i + 1], a, d, k), lerp_angle(yaw[i], yaw[i + 1], smoothstep(0.0, 1.0, k)), minf(speed, 7.0)]


func _process(delta: float) -> void:
	if not visible:
		return
	_t += delta * SPEED
	if _t >= _until + 1.2:                  # hold the last picture for a moment, then again
		_t = _from
	var now: Array = _where(_list[0], minf(_t, _until))
	var walk: float = now[2]
	var bob := sin(_t * 9.0) * 0.012 * walk / 4.0
	var turn: float = lerp_angle(_cam.rotation.y, now[1], clampf(delta * 14.0, 0, 1))
	_cam.global_position = (now[0] as Vector3) + Vector3(0, EYE + bob, 0) + Vector3.FORWARD.rotated(Vector3.UP, turn) * 0.16
	_cam.rotation = Vector3(-0.05 + bob, turn, sin(_t * 4.5) * 0.008 * walk)
	for i in _ghosts.size():
		var g: Array = _where(_list[i + 1], minf(_t, _until))
		_ghosts[i].apply_state(g[0], g[1], g[2], 0.0, _list[i + 1][3], true, false, 0, 0.0, RemotePlayer.SPRINTING if g[2] > 6.0 else 0)
	var clock := Time.get_time_dict_from_unix_time(int(70500.0 + game.raid_time - game.time_left - (_until - _t)))
	_stamp.text = "BODY CAM   %02d:%02d:%02d" % [clock["hour"], clock["minute"], clock["second"]]
	_who.text = "%s   ·   %d s before" % [str(_list[0][0]).to_upper(), maxi(ceili(_until - _t), 0)]
	_dot.visible = fmod(Time.get_ticks_msec() / 1000.0, 1.0) < 0.6
