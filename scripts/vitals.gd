class_name Vitals
extends Control
## Bottom left of the screen: your health bar with its number, and above it one blue
## block for each plate that fits in your body armor (only once you own the vest).

const W := 280.0
const HEALTH_H := 16.0
const ARMOR_H := 9.0
const GAP := 6.0
const BACK := Color(0.03, 0.04, 0.05, 0.62)
const LOW := Color(0.92, 0.16, 0.12)

var player: Player
var font: Font

var _health := 1.0          # what the bar shows (slides to the real value)
var _ghost := 1.0           # the pale strip that trails behind when you're hurt
var _armor := 0.0
var _flash := 0.0           # blue flash when the armor takes a hit
var _broke := 0.0


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE


func on_armor_hit(broke: bool) -> void:
	_flash = 1.0
	if broke:
		_broke = 1.0


func _process(delta: float) -> void:
	if player == null:
		return
	var h := clampf(player.health / player.max_health(), 0.0, 1.0)
	_health = lerpf(_health, h, clampf(delta * 18.0, 0, 1))
	_ghost = maxf(_health, move_toward(_ghost, _health, delta * 0.55))
	_armor = lerpf(_armor, player.armor, clampf(delta * 14.0, 0, 1))
	_flash = maxf(0.0, _flash - delta * 3.0)
	_broke = maxf(0.0, _broke - delta * 1.4)
	queue_redraw()


func _draw() -> void:
	if player == null:
		return
	var y := size.y - HEALTH_H
	# health
	_bar(Rect2(0, y, W, HEALTH_H), _health, _health_color(), _ghost)
	var hp := ceili(clampf(player.health, 0.0, player.max_health()))
	_text(Vector2(W + 12, y + HEALTH_H + 4), str(hp), 25, LOW if hp <= 35 else Color.WHITE)
	# armor: one block per plate
	var ay := y - GAP - ARMOR_H
	if player.has_vest:
		var n := Player.VEST_PLATES
		var w := (W - GAP * (n - 1)) / n
		for i in n:
			var fill := clampf(_armor / Player.PLATE_ARMOR - i, 0.0, 1.0)
			var r := Rect2(i * (w + GAP), ay, w, ARMOR_H)
			_bar(r, fill, HUD.ARMOR.lerp(Color.WHITE, _flash * 0.7), fill)
			if _broke > 0.0:
				draw_rect(r.grow(2.0), Color(LOW, _broke), false, 2.0)
		_text(Vector2(W + 12, ay + ARMOR_H - 3), str(ceili(player.armor)), 17, HUD.ARMOR.lightened(0.25))
	# spare plates in your pocket, and the key that uses them
	if player.plates > 0:
		var py := ay - 8.0 if player.has_vest else y - 9.0
		for i in player.plates:
			_plate_icon(Vector2(i * 17.0, py - 17.0))
		if player.can_use_plate() and player.plate_t < 0.0:
			_text(Vector2(player.plates * 17.0 + 6, py - 1), "[G] ADD PLATE", 16, Color(1, 1, 1, 0.8))


func _health_color() -> Color:
	return LOW.lerp(Color(0.93, 0.94, 0.92), smoothstep(0.25, 0.55, _health))


func _bar(r: Rect2, fill: float, col: Color, ghost: float) -> void:
	draw_rect(r.grow(2.0), BACK)
	if ghost > fill:
		draw_rect(Rect2(r.position, Vector2(r.size.x * ghost, r.size.y)), Color(1.0, 0.45, 0.35, 0.55))
	if fill > 0.002:
		var f := Rect2(r.position, Vector2(r.size.x * fill, r.size.y))
		draw_rect(f, col)
		draw_rect(Rect2(f.position, Vector2(f.size.x, f.size.y * 0.4)), Color(1, 1, 1, 0.16))


func _plate_icon(at: Vector2) -> void:
	var pts := PackedVector2Array([Vector2(3, 0), Vector2(10, 0), Vector2(13, 5), Vector2(13, 16), Vector2(0, 16), Vector2(0, 5)])
	for i in pts.size():
		pts[i] += at
	draw_colored_polygon(pts, HUD.ARMOR)
	pts.append(pts[0])
	draw_polyline(pts, Color(0, 0, 0, 0.7), 1.5)


func _text(at: Vector2, s: String, px: int, col: Color) -> void:
	draw_string_outline(font, at, s, HORIZONTAL_ALIGNMENT_LEFT, -1, px, 6, Color(0, 0, 0, 0.7 * col.a))
	draw_string(font, at, s, HORIZONTAL_ALIGNMENT_LEFT, -1, px, col)
