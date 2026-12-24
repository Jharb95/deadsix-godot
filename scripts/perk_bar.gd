class_name PerkBar
extends Control
## Bottom left of the screen, under your points: the perks you have. A new one pops in; the edge of the screen
## lights up in its colour while the injector does its work.

const SIZE := 50.0
const GAP := 8.0

var player: Player

var _font: Font = load("res://assets/fonts/Oswald-Bold.woff2")
var _have: Array[String] = []
var _age := {}                # perk -> seconds you've had it
var _rush := 0.0
var _color := Color.WHITE
var _lost := []               # perks fading away: [id, x, seconds]


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	player.perks_changed.connect(_changed)
	for id in Perks.LIST:         # loaded now, not in the middle of a fight
		Perks.icon(id)


func _x(i: int) -> float:
	return 40.0 + i * (SIZE + GAP)


func _changed() -> void:
	for i in _have.size():
		if not player.has_perk(_have[i]):
			_lost.append([_have[i], _x(i), 0.0])
			_age.erase(_have[i])
	if not _lost.is_empty() and player.perks.is_empty():
		Sfx.play("perk_lost", -6.0)
	for id in player.perks:
		if id not in _have:
			_age[id] = 0.0
			_rush = 1.0
			_color = Perks.LIST[id]["color"]
	_have = player.perks.duplicate()


func _process(delta: float) -> void:
	for id in _age:
		_age[id] += delta
	for l in _lost:
		l[2] += delta
	_lost = _lost.filter(func(l): return l[2] < 0.9)
	_rush = maxf(0.0, _rush - delta * 0.55)
	queue_redraw()


func _draw() -> void:
	if _rush > 0.0:
		# a coloured glow creeping in from the sides
		var a := _rush * _rush * 0.42
		var w := size.x * 0.16
		for side in 2:
			var x0 := 0.0 if side == 0 else size.x
			var x1 := w if side == 0 else size.x - w
			draw_polygon(PackedVector2Array([Vector2(x0, 0), Vector2(x1, 0), Vector2(x1, size.y), Vector2(x0, size.y)]),
				PackedColorArray([Color(_color, a), Color(_color, 0), Color(_color, 0), Color(_color, a)]))
	var y := size.y - 84.0
	for i in _have.size():
		var t: float = _age.get(_have[i], 9.0)
		var s := SIZE * (1.0 + 0.9 * exp(-t * 7.0))
		var mid := Vector2(_x(i) + SIZE * 0.5, y + SIZE * 0.5)
		draw_texture_rect(Perks.icon(_have[i]), Rect2(mid - Vector2.ONE * s * 0.5, Vector2.ONE * s), false)
	for l in _lost:
		var k: float = l[2] / 0.9
		draw_texture_rect(Perks.icon(l[0]), Rect2(l[1], y + 30.0 * k * k, SIZE, SIZE), false, Color(0.4, 0.4, 0.4, 1.0 - k))
