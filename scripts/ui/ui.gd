class_name UI
## What all the menus are made of. The colors and rounded corners are in ui/theme.tres.
##
## place() puts a control relative to a point on the screen (0..1 on each axis),
## so it stays put at any window size or in fullscreen.
##   UI.place(label, 0.5, 0.0, -600, 150, 1200, 120)   -> 1200x120 box, centered, 150 px from the top

const GOLD := Color(0.95, 0.64, 0.17)
const DIM := Color(1, 1, 1, 0.6)

# button looks, for button()
const PLAIN := &""
const PLAY := &"GoldButton"
const RED := &"RedButton"
const BLUE := &"BlueButton"


static func place(c: Control, ax: float, ay: float, x: float, y: float, w := 0.0, h := 0.0) -> void:
	c.anchor_left = ax
	c.anchor_right = ax
	c.anchor_top = ay
	c.anchor_bottom = ay
	c.offset_left = x
	c.offset_top = y
	c.offset_right = x + w
	c.offset_bottom = y + h


static func bold() -> Font:
	return load("res://assets/fonts/Oswald-Bold.woff2")


static func label(parent: Node, text: String, size := 22, color := Color(0.93, 0.945, 0.965), font: Font = null) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	if font:
		l.add_theme_font_override("font", font)
	parent.add_child(l)
	return l


## The big name of a menu, with a short gold line under it.
static func title(parent: Node, text: String) -> Label:
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 4)
	parent.add_child(box)
	var l := label(box, text, 42, Color.WHITE, bold())
	var bar := Panel.new()
	var sb := StyleBoxFlat.new()
	sb.bg_color = GOLD
	sb.set_corner_radius_all(3)
	bar.add_theme_stylebox_override("panel", sb)
	bar.custom_minimum_size = Vector2(64, 5)
	bar.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	box.add_child(bar)
	return l


## A small heading above a group of things.
static func heading(parent: Node, text: String) -> Label:
	return label(parent, text.to_upper(), 18, GOLD, bold())


## A line or two of explanation.
static func note(parent: Node, text: String, wide := 560.0) -> Label:
	var l := label(parent, text, 18, DIM)
	l.autowrap_mode = TextServer.AUTOWRAP_WORD
	l.custom_minimum_size.x = wide
	return l


## A button that clicks, and grows a little when you point at it.
static func button(parent: Node, text: String, fn: Callable, look := PLAIN) -> Button:
	var b := Button.new()
	b.text = text
	b.theme_type_variation = look
	if fn.is_valid():
		b.pressed.connect(func():
			Sfx.ui_click()
			fn.call())
	lively(b)
	parent.add_child(b)
	return b


static func lively(b: Control) -> void:
	b.mouse_entered.connect(func():
		Sfx.play("ui_hover", -10.0)
		_grow(b, 1.025))
	b.mouse_exited.connect(func(): _grow(b, 1.0))


static func _grow(b: Control, to: float) -> void:
	if not b.is_inside_tree():
		return
	b.pivot_offset = b.size * 0.5
	b.create_tween().set_pause_mode(Tween.TWEEN_PAUSE_PROCESS).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC) \
		.tween_property(b, "scale", Vector2.ONE * to, 0.12)


static func card(parent: Node) -> VBoxContainer:
	var p := PanelContainer.new()
	p.theme_type_variation = &"Card"
	p.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	parent.add_child(p)
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 10)
	p.add_child(box)
	return box


## A row of choices next to each other, one of them on.
## choices: [[text, color when it's on], ...]
static func choose(parent: Node, choices: Array, now: int, picked: Callable) -> HBoxContainer:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 8)
	parent.add_child(row)
	var group := ButtonGroup.new()
	for i in choices.size():
		var b := button(row, choices[i][0], Callable())
		b.toggle_mode = true
		b.button_group = group
		b.button_pressed = i == now
		b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		b.add_theme_font_size_override("font_size", 22)
		var on := StyleBoxFlat.new()
		on.bg_color = choices[i][1]
		on.set_corner_radius_all(12)
		on.set_content_margin_all(9)
		for st in ["pressed", "hover_pressed"]:
			b.add_theme_stylebox_override(st, on)
		b.pressed.connect(func():
			Sfx.ui_click()
			picked.call(i))
	return row


## Fades and slides a menu in.
static func appear(c: Control) -> void:
	c.modulate.a = 0.0
	var x := c.position.x
	c.position.x = x - 24.0
	var tw := c.create_tween().set_parallel().set_pause_mode(Tween.TWEEN_PAUSE_PROCESS).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	tw.tween_property(c, "modulate:a", 1.0, 0.18)
	tw.tween_property(c, "position:x", x, 0.22)
