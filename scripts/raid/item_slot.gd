class_name ItemSlot
extends Panel
## One square of a bag. Drag things between squares, right click to send something across.

signal moved(from: ItemSlot, to: ItemSlot, n: int)
signal quick(slot: ItemSlot)
signal pointed(slot: ItemSlot)
signal thrown(slot: ItemSlot, n: int)

const SIZE := 74.0
const COLORS := {"valuable": Color(0.95, 0.72, 0.25), "gun": Color(0.55, 0.65, 0.8), "ammo": Color(0.72, 0.62, 0.42), "heal": Color(0.4, 0.85, 0.5),
	"plate": Color(0.35, 0.62, 1.0), "vest": Color(0.35, 0.62, 1.0), "bag": Color(0.6, 0.7, 0.5), "material": Color(0.6, 0.6, 0.62), "food": Color(0.75, 0.6, 0.5)}

var where := ""                 # "primary", "pockets", "pack", "other"...
var index := 0
var stack: Variant = null
var unseen := false             # not found yet while searching
var hint := ""                  # what goes in here, while it's empty

var _dragged := 0
var _over := false


func _init(p_where: String, p_index := 0, wide := 1.0, p_hint := "") -> void:
	where = p_where
	index = p_index
	hint = p_hint
	custom_minimum_size = Vector2(SIZE * wide + 6.0 * (wide - 1.0), SIZE)
	focus_mode = Control.FOCUS_NONE
	mouse_entered.connect(func():
		_over = true
		pointed.emit(self)
		queue_redraw())
	mouse_exited.connect(func():
		_over = false
		pointed.emit(null)
		queue_redraw())
	add_theme_stylebox_override("panel", StyleBoxEmpty.new())


func show_stack(s: Variant) -> void:
	stack = s
	queue_redraw()


func _draw() -> void:
	var r := Rect2(Vector2.ZERO, size)
	var box := StyleBoxFlat.new()
	box.set_corner_radius_all(9)
	box.bg_color = Color(1, 1, 1, 0.055 if stack == null else 0.10)
	box.border_color = Color(1, 1, 1, 0.10)
	box.set_border_width_all(1)
	if stack and not unseen:
		var c: Color = COLORS.get(Items.kind(stack["id"]), Color.WHITE)
		box.bg_color = Color(c.r * 0.30, c.g * 0.30, c.b * 0.30, 0.75)
		box.border_color = Color(c, 0.55)
	if _over:
		box.bg_color = box.bg_color.lightened(0.12)
		box.border_color = Color(1, 1, 1, 0.7)
	draw_style_box(box, r)
	var f := UI.bold()
	if stack == null:
		if hint != "":
			draw_string(f, Vector2(0, size.y / 2 + 6), hint, HORIZONTAL_ALIGNMENT_CENTER, size.x, 15, Color(1, 1, 1, 0.28))
		return
	if unseen:
		draw_string(f, Vector2(0, size.y / 2 + 9), "?", HORIZONTAL_ALIGNMENT_CENTER, size.x, 26, Color(1, 1, 1, 0.35))
		return
	draw_stack(self, stack, r)


static func draw_stack(c: Control, s: Dictionary, r: Rect2, alpha := 1.0) -> void:
	var f := UI.bold()
	var pic := Items.picture(s["id"])
	if pic:
		var room := r.grow(-5.0)
		var k := minf(room.size.x / pic.get_width(), room.size.y / pic.get_height())
		if Items.is_gun(s["id"]):          # guns are drawn wide with room around them
			k = minf(room.size.x / pic.get_width() * 1.04, room.size.y / pic.get_height() * 1.5)
		var at := pic.get_size() * k
		c.draw_texture_rect(pic, Rect2(r.get_center() - at / 2.0, at), false, Color(1, 1, 1, alpha))
	else:
		c.draw_string(f, r.position + Vector2(4, r.size.y / 2 + 5), Items.title(s["id"]), HORIZONTAL_ALIGNMENT_CENTER, r.size.x - 8, 14, Color(1, 1, 1, alpha))
	var text := ""
	if s.has("mag"):
		text = str(int(s["mag"]))
	elif int(s["n"]) > 1:
		text = "×%d" % int(s["n"])
	if text != "":
		var at2 := r.position + Vector2(4, r.size.y - 7)
		c.draw_string_outline(f, at2, text, HORIZONTAL_ALIGNMENT_RIGHT, r.size.x - 10, 17, 5, Color(0, 0, 0, 0.8 * alpha))
		c.draw_string(f, at2, text, HORIZONTAL_ALIGNMENT_RIGHT, r.size.x - 10, 17, Color(1, 1, 1, alpha))
	if s.has("armor"):
		var n := Player.VEST_PLATES
		var w := (r.size.x - 16.0) / n
		for i in n:
			var fill := clampf(float(s["armor"]) / Player.PLATE_ARMOR - i, 0.0, 1.0)
			var bar := Rect2(r.position + Vector2(8 + i * w, r.size.y - 9), Vector2(w - 3, 4))
			c.draw_rect(bar, Color(0, 0, 0, 0.6 * alpha))
			c.draw_rect(Rect2(bar.position, Vector2(bar.size.x * fill, bar.size.y)), Color(HUD.ARMOR, alpha))


func _gui_input(event: InputEvent) -> void:
	if stack == null or unseen:
		return
	if event is InputEventMouseButton and event.pressed and (event.button_index == MOUSE_BUTTON_RIGHT or (event.button_index == MOUSE_BUTTON_LEFT and event.double_click)):
		quick.emit(self)
		accept_event()


func _get_drag_data(_at: Vector2) -> Variant:
	if stack == null or unseen:
		return null
	_dragged = ceili(int(stack["n"]) / 2.0) if Input.is_key_pressed(KEY_SHIFT) else int(stack["n"])
	var ghost := Control.new()
	var part: Dictionary = stack.duplicate()
	part["n"] = _dragged
	var r := Rect2(-size / 2.0, size)
	ghost.draw.connect(func(): draw_stack(ghost, part, r, 0.9))
	ghost.z_index = 50
	set_drag_preview(ghost)
	return self


func _can_drop_data(_at: Vector2, data: Variant) -> bool:
	return data is ItemSlot and data != self and not unseen


func _drop_data(_at: Vector2, data: Variant) -> void:
	moved.emit(data, self, (data as ItemSlot)._dragged)


## Let go of it outside of every square: that throws it on the ground.
func _notification(what: int) -> void:
	if what == NOTIFICATION_DRAG_END and _dragged > 0:
		var n := _dragged
		_dragged = 0
		if not is_drag_successful() and stack != null:
			thrown.emit(self, n)
