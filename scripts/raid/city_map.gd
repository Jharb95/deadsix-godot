class_name CityMap
extends PanelContainer
## The whole map (M). North is up. Shows the same things as the minimap.

const SIDE := 860.0

var game: RaidGame
var _paper: Control


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	var v := VBoxContainer.new()
	add_child(v)
	_paper = Control.new()
	_paper.custom_minimum_size = Vector2.ONE * SIDE
	_paper.clip_contents = true
	_paper.draw.connect(_draw_map)
	v.add_child(_paper)
	UI.label(v, "Green: exits open this raid  ·  Blue: your squad  ·  Red: body cam", 18, UI.DIM)


func _process(_d: float) -> void:
	if visible:
		_paper.queue_redraw()


func _at(world: Vector3) -> Vector2:
	var mm := game.minimap
	return Vector2((world.x - mm.world_center.x) / mm.world_size + 0.5, (world.z - mm.world_center.z) / mm.world_size + 0.5) * SIDE


func _draw_map() -> void:
	var mm := game.minimap
	if mm == null:
		return
	_paper.draw_texture_rect(mm.map_tex, Rect2(Vector2.ZERO, Vector2.ONE * SIDE), false)
	var f := UI.bold()
	var line := game.route_line()
	for i in line.size() - 1:
		var k := float(i) / line.size()
		_paper.draw_line(_at(line[i]), _at(line[i + 1]), Color(1.0, 0.3 + 0.3 * (1.0 - k), 0.2, 0.25 + 0.75 * k), 4.0, true)
	for m in game.map_marks():
		var p := _at(m["at"])
		_paper.draw_circle(p, 11.0, Color(0, 0, 0, 0.6), true, -1.0, true)
		_paper.draw_circle(p, 8.0, m["color"], true, -1.0, true)
		_paper.draw_string_outline(f, p + Vector2(-120, -16), m["text"], HORIZONTAL_ALIGNMENT_CENTER, 240, 20, 7, Color(0, 0, 0, 0.8))
		_paper.draw_string(f, p + Vector2(-120, -16), m["text"], HORIZONTAL_ALIGNMENT_CENTER, 240, 20, (m["color"] as Color).lightened(0.4))
	for mate in game.teammates():
		mm._arrow(_paper, _at(mate.global_position), -mate.global_rotation.y, Color(0.45, 0.80, 1.0), 9.0)
	mm._arrow(_paper, _at(game.player.global_position), -game.player.global_rotation.y, Color.WHITE, 12.0)
