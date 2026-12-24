class_name BossBar
extends Control
## Top of the screen while the boss is alive: his name, his health, and a mark where the mask still is.

const W := 620.0
const H := 14.0

var game: Node

var _font: Font = load("res://assets/fonts/Oswald-Bold.woff2")
var _marker: Font = load("res://assets/fonts/PermanentMarker.woff2")
var _shown := 0.0             # fades in and out
var _hp := 1.0
var _ghost := 1.0             # the health he just lost
var _masked := true


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE


func _boss() -> Boss:
	for b in get_tree().get_nodes_in_group("boss"):
		if b.alive and b.rising < 0.5:
			return b
	return null


func _process(delta: float) -> void:
	var b := _boss()
	if b:
		if _shown <= 0.0:
			_ghost = 1.0
			_hp = 1.0
		_hp = lerpf(_hp, clampf(b.hp / b.max_hp, 0.0, 1.0), clampf(delta * 14.0, 0, 1))
		_masked = b.masked
	else:
		_hp = lerpf(_hp, 0.0, clampf(delta * 14.0, 0, 1))
	_ghost = maxf(_hp, move_toward(_ghost, _hp, delta * 0.22))
	_shown = move_toward(_shown, 1.0 if b else 0.0, delta * (2.0 if b else 0.7))
	queue_redraw()


func _draw() -> void:
	if _shown <= 0.0:
		return
	var a := smoothstep(0.0, 1.0, _shown)
	var x := (size.x - W) * 0.5
	var y := 74.0
	var w := _marker.get_string_size(Boss.NAME, HORIZONTAL_ALIGNMENT_LEFT, -1, 38).x
	var at := Vector2((size.x - w) * 0.5, y - 14.0)
	draw_string_outline(_marker, at, Boss.NAME, HORIZONTAL_ALIGNMENT_LEFT, -1, 38, 10, Color(0, 0, 0, 0.7 * a))
	draw_string(_marker, at, Boss.NAME, HORIZONTAL_ALIGNMENT_LEFT, -1, 38, Color(0.85, 0.10, 0.07, a))
	var r := Rect2(x, y, W, H)
	draw_rect(r.grow(3.0), Color(0.03, 0.03, 0.03, 0.75 * a))
	draw_rect(Rect2(x, y, W * _ghost, H), Color(1.0, 0.62, 0.35, 0.6 * a))
	draw_rect(Rect2(x, y, W * _hp, H), Color(0.70, 0.07, 0.05, a))
	draw_rect(Rect2(x, y, W * _hp, H * 0.4), Color(1, 1, 1, 0.14 * a))
	if _masked:
		# he can't lose more than this before the mask comes off
		var m := x + W * Boss.MASK_OFF_AT
		draw_line(Vector2(m, y - 3), Vector2(m, y + H + 3), Color(1, 1, 1, 0.75 * a), 2.0)
	var tip := "Shoot the mask off, then aim for the head" if _masked else "His head is exposed"
	var tw := _font.get_string_size(tip, HORIZONTAL_ALIGNMENT_LEFT, -1, 17).x
	var below := Vector2((size.x - tw) * 0.5, y + H + 24.0)
	draw_string_outline(_font, below, tip, HORIZONTAL_ALIGNMENT_LEFT, -1, 17, 6, Color(0, 0, 0, 0.6 * a))
	draw_string(_font, below, tip, HORIZONTAL_ALIGNMENT_LEFT, -1, 17, Color(1, 0.93, 0.82, 0.9 * a))
