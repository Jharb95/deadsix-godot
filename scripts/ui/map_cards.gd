class_name MapCards
extends ScrollContainer
## Every map as a card with a picture. Click one to pick it.
## The pictures are assets/ui/map_<id>.jpg (made by tools/shot_maps.tscn).

signal picked(id: String)

const CARD := Vector2(284, 180)

var chosen := ""

var _with_scores := false
var _for_raids := false
var _frames := {}       # map id -> the border around its card


func _init(now: String, with_scores := false, for_raids := false) -> void:
	_for_raids = for_raids
	chosen = now
	_with_scores = with_scores


func _ready() -> void:
	vertical_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	follow_focus = true
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	custom_minimum_size.y = CARD.y + 26
	var pad := MarginContainer.new()
	for side in ["left", "right", "top"]:
		pad.add_theme_constant_override("margin_" + side, 7)
	pad.add_theme_constant_override("margin_bottom", 14)
	add_child(pad)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 16)
	pad.add_child(row)
	var all := Maps.choices(_for_raids)
	if not all.any(func(m): return m["id"] == chosen):
		chosen = all[0]["id"]
	for m in all:
		row.add_child(_card(m))
	_mark()


func _card(m: Dictionary) -> Button:
	var b := Button.new()
	b.custom_minimum_size = CARD
	b.tooltip_text = m["desc"]
	b.clip_children = CanvasItem.CLIP_CHILDREN_DISABLED
	var round := StyleBoxFlat.new()
	round.bg_color = Color(0.13, 0.16, 0.21)
	round.set_corner_radius_all(16)
	for st in ["normal", "hover", "pressed"]:
		b.add_theme_stylebox_override(st, round)
	UI.lively(b)
	# the picture, cut to rounded corners
	var mask := Panel.new()
	mask.add_theme_stylebox_override("panel", round)
	mask.clip_children = CanvasItem.CLIP_CHILDREN_AND_DRAW
	_fill(b, mask)
	var path := "res://assets/ui/map_%s.jpg" % m["id"]
	var pic := TextureRect.new()
	pic.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	pic.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
	pic.texture = load(path) if ResourceLoader.exists(path) else _plain()
	_fill(mask, pic)
	var shade := TextureRect.new()
	shade.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	shade.texture = _fade(Color(0.02, 0.025, 0.035, 0.0), Color(0.02, 0.025, 0.035, 0.94), 0.35)
	_fill(mask, shade)
	var words := VBoxContainer.new()
	words.alignment = BoxContainer.ALIGNMENT_END
	words.add_theme_constant_override("separation", 0)
	_fill(b, words)
	words.offset_left = 16
	words.offset_right = -12
	words.offset_bottom = -10
	var n := UI.label(words, m["name"], 26, Color.WHITE, UI.bold())
	n.clip_text = true
	var under := "Your own map" if LevelData.is_custom(m["id"]) else ""
	var color := UI.DIM
	if _with_scores:
		var best := Records.best(m["id"])
		if best["round"] > 0:
			under = "Best: " + Records.text(best)
			color = HUD.GOLD
		else:
			under = "No best score yet"
	if under != "":
		UI.label(words, under, 16, color).clip_text = true
	var frame := Panel.new()
	_fill(b, frame)
	_frames[m["id"]] = frame
	for c in b.find_children("*", "Control", true, false):
		c.mouse_filter = Control.MOUSE_FILTER_IGNORE
	b.pressed.connect(func():
		Sfx.ui_click()
		chosen = m["id"]
		_mark()
		picked.emit(chosen))
	return b


func _fill(parent: Node, c: Control) -> void:
	c.set_anchors_preset(Control.PRESET_FULL_RECT)
	parent.add_child(c)


func _mark() -> void:
	for id in _frames:
		var sb := StyleBoxFlat.new()
		sb.draw_center = false
		sb.set_corner_radius_all(16)
		sb.set_border_width_all(4 if id == chosen else 1)
		sb.border_color = UI.GOLD if id == chosen else Color(1, 1, 1, 0.15)
		_frames[id].add_theme_stylebox_override("panel", sb)


## For maps without a picture: a quiet blue-grey.
func _plain() -> Texture2D:
	return _fade(Color(0.26, 0.36, 0.50), Color(0.12, 0.16, 0.24), 0.0)


func _fade(top: Color, bottom: Color, from: float) -> GradientTexture2D:
	var g := Gradient.new()
	g.set_color(0, top)
	g.set_color(1, bottom)
	g.set_offset(0, from)
	var t := GradientTexture2D.new()
	t.gradient = g
	t.fill_to = Vector2(0, 1)
	return t
