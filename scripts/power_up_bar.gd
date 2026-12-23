class_name PowerUpBar
extends Control
## Bottom middle of the screen: the timed power-ups that are running, each with its picture, a ring
## that empties and the seconds left. Also calls out what was just picked up.

const SIZE := 68.0
const GAP := 26.0
const GREEN := Color(0.5, 1.0, 0.3)
const GOLD := Color(1.0, 0.84, 0.35)
const CALL_TIME := 2.4

var power_ups: PowerUps

var _font: Font = load("res://assets/fonts/Oswald-Bold.woff2")
var _marker: Font = load("res://assets/fonts/PermanentMarker.woff2")
var _icons := {}
var _call := ""
var _call_t := 99.0
var _flash := 0.0


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	for kind in PowerUps.KINDS:
		_icons[kind] = load("res://assets/power_ups/%s_icon.png" % kind)


func announce(text: String) -> void:
	_call = text
	_call_t = 0.0


## The nuke going off.
func flash() -> void:
	_flash = 1.0


func _process(delta: float) -> void:
	_call_t += delta
	_flash = maxf(0.0, _flash - delta * 0.9)
	queue_redraw()


func _draw() -> void:
	if _flash > 0.0:
		draw_rect(Rect2(Vector2.ZERO, size), Color(1.0, 0.97, 0.82, _flash * _flash * 0.75))
	var kinds: Array = power_ups.active.keys()
	var x := size.x * 0.5 - (kinds.size() - 1) * (SIZE + GAP) * 0.5
	for kind in kinds:
		_timer(Vector2(x, size.y - 104.0), kind, power_ups.active[kind])
		x += SIZE + GAP
	if _call_t < CALL_TIME:
		# slams in big and settles, then fades
		var s := 1.0 + 0.6 * exp(-_call_t * 14.0)
		var a := clampf((CALL_TIME - _call_t) / 0.6, 0, 1) * clampf(_call_t / 0.06, 0, 1)
		var w := _marker.get_string_size(_call, HORIZONTAL_ALIGNMENT_LEFT, -1, 64).x
		draw_set_transform(Vector2(size.x * 0.5, size.y * 0.34), 0.0, Vector2.ONE * s)
		var at := Vector2(-w * 0.5, 0)
		draw_string_outline(_marker, at, _call, HORIZONTAL_ALIGNMENT_LEFT, -1, 64, 14, Color(0.02, 0.1, 0.0, 0.75 * a))
		draw_string(_marker, at, _call, HORIZONTAL_ALIGNMENT_LEFT, -1, 64, Color(GOLD, a))
		draw_set_transform(Vector2.ZERO)


func _timer(c: Vector2, kind: String, left: float) -> void:
	var share := left / float(PowerUps.KINDS[kind]["lasts"])
	var ending := left < 5.0
	var beat := absf(sin(left * PI)) if ending else 1.0
	var r := SIZE * 0.5
	var col := Color(1.0, 0.3, 0.2) if ending else GREEN
	draw_circle(c, r, Color(0.02, 0.04, 0.02, 0.6), true, -1.0, true)
	draw_arc(c, r, 0, TAU, 48, Color(0, 0, 0, 0.55), 6.0, true)
	draw_arc(c, r, -PI / 2, -PI / 2 + TAU * share, 48, col, 4.0, true)
	var pic := SIZE * 0.84
	draw_texture_rect(_icons[kind], Rect2(c - Vector2.ONE * pic * 0.5, Vector2.ONE * pic), false, Color(1, 1, 1, 0.45 + 0.55 * beat))
	var text := str(ceili(left))
	var w := _font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, 26).x
	var at := c + Vector2(-w * 0.5, r + 27)
	draw_string_outline(_font, at, text, HORIZONTAL_ALIGNMENT_LEFT, -1, 26, 7, Color(0, 0, 0, 0.75))
	draw_string(_font, at, text, HORIZONTAL_ALIGNMENT_LEFT, -1, 26, col if ending else Color.WHITE)
