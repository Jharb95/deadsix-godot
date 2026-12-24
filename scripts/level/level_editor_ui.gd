class_name LevelEditorUI
extends CanvasLayer
## The buttons and panels around the level builder's 3D view.

const LEFT_W := 372.0
const TOP_H := 64.0

const HELP := [
	["Put something down", "Pick it on the left, then click in the world. Hold and drag to pull out a row of walls or fill in a floor."],
	["Turn it", "R  (Shift + R the other way)"],
	["Stop placing", "Quick right click, or Esc"],
	["Move something", "Click it and drag. Shift + click adds more. Drag a box over empty ground to grab a whole group."],
	["Delete", "Delete or X"],
	["Copy", "Ctrl + D copies what's selected. Middle click a piece to place more of the same."],
	["Undo / redo", "Ctrl + Z / Ctrl + Y"],
	["Look around", "Hold the right mouse button and move the mouse"],
	["Move the camera", "W A S D, Q and E for down and up, scroll wheel to zoom, Shift to go faster"],
	["See it from above", "T"],
	["Build higher", "Page Up and Page Down go to the next floor. Put down an upstairs floor first; stairs open it by themselves."],
	["See inside buildings", "H hides everything above the floor you're on"],
	["Sky, weather, size", "The Surroundings button at the top"],
	["Fine placement", "G turns the grid off and on"],
	["Play your map", "F5. Pause in the game to come back here."],
]

var ed: LevelEditor

var _root: Control
var _list: ItemList
var _cats := {}                # tab name -> Button
var _cat := ""
var _name: LineEdit
var _size: OptionButton
var _undo: Button
var _redo: Button
var _above: Button
var _floor: Label
var _around: PanelContainer     # sky, weather and so on
var _around_btn: Button
var _looks := {}                # what -> its OptionButton
var _skies: ItemList
var _grid: Button
var _saved: Label
var _hint: Label
var _say: Label
var _say_t := 0.0
var _why := ""
var _side: PanelContainer
var _side_title: Label
var _side_note: Label
var _price_row: HBoxContainer
var _price: SpinBox
var _band: Panel
var _window: Control            # help or the list of problems
var _panels: Array[Control] = []

static var _icons := {}         # piece -> its little picture
static var _help_shown := false


func _ready() -> void:
	layer = 5
	_root = Control.new()
	_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_root)
	_build_top()
	_build_left()
	_build_side()
	_build_around()
	_build_bottom()
	_band = Panel.new()
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(1, 0.8, 0.2, 0.12)
	sb.border_color = Color(1, 0.8, 0.2, 0.9)
	sb.set_border_width_all(2)
	_band.add_theme_stylebox_override("panel", sb)
	_band.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_band.visible = false
	_root.add_child(_band)
	_show_cat(LevelPieces.CATS[0])
	refresh()
	if not _help_shown:
		_help_shown = true
		toggle_help()
	_make_icons()


# ---------------------------------------------------------------- building it
func _panel(pad := 12) -> PanelContainer:
	var p := PanelContainer.new()
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.04, 0.05, 0.07, 0.94)
	sb.set_content_margin_all(pad)
	sb.set_corner_radius_all(14)
	p.add_theme_stylebox_override("panel", sb)
	_root.add_child(p)
	_panels.append(p)
	return p


## A small button that never takes the keyboard, so W A S D keep moving the camera.
func _btn(parent: Node, text: String, tip: String, fn: Callable, size := 18) -> Button:
	var b := Button.new()
	b.text = text
	b.tooltip_text = tip
	b.focus_mode = Control.FOCUS_NONE
	b.add_theme_font_size_override("font_size", size)
	for st in ["normal", "hover", "pressed", "disabled", "hover_pressed"]:
		var sb := StyleBoxFlat.new()
		sb.set_content_margin_all(6)
		sb.content_margin_left = 12
		sb.content_margin_right = 12
		sb.set_corner_radius_all(9)
		sb.bg_color = {"normal": Color(1, 1, 1, 0.08), "hover": Color(1, 1, 1, 0.2), "disabled": Color(1, 1, 1, 0.03)}.get(st, Color(0.78, 0.50, 0.10, 0.95))
		b.add_theme_stylebox_override(st, sb)
	b.pressed.connect(func():
		Sfx.ui_click()
		fn.call())
	parent.add_child(b)
	return b


func _pick(parent: Node, tip: String, names: Array, now: int, fn: Callable) -> OptionButton:
	var o := OptionButton.new()
	o.tooltip_text = tip
	o.focus_mode = Control.FOCUS_NONE
	o.add_theme_font_size_override("font_size", 18)
	for n in names:
		o.add_item(n)
	o.selected = now
	o.item_selected.connect(fn)
	parent.add_child(o)
	return o


func _label(parent: Node, text: String, size := 18, alpha := 1.0) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", Color(1, 1, 1, alpha))
	parent.add_child(l)
	return l


func _build_top() -> void:
	var p := _panel(10)
	p.set_anchors_and_offsets_preset(Control.PRESET_TOP_WIDE)
	p.custom_minimum_size.y = TOP_H
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 8)
	p.add_child(row)
	_btn(row, "Menu", "Save and go back to the main menu", ed.leave)
	_name = LineEdit.new()
	_name.text = ed.data["name"]
	_name.max_length = 28
	_name.custom_minimum_size.x = 210
	_name.tooltip_text = "The name of your map"
	_name.add_theme_font_size_override("font_size", 20)
	_name.text_changed.connect(ed.set_map_name)
	_name.text_submitted.connect(func(_t): _name.release_focus())
	row.add_child(_name)
	_around_btn = _btn(row, "Surroundings", "Sky, weather, scenery and the size of the map", func(): show_around(not _around.visible))
	_around_btn.toggle_mode = true
	_undo = _btn(row, "Undo", "Ctrl + Z", ed.undo)
	_redo = _btn(row, "Redo", "Ctrl + Y", ed.redo)
	_btn(row, "From above", "T", ed.toggle_top_view)
	_btn(row, "▼", "Page Down: down a floor", func(): ed.set_floor(ed.floor_now - 1))
	_floor = _label(row, "", 20)
	_floor.custom_minimum_size.x = 74
	_floor.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_btn(row, "▲", "Page Up: up a floor", func(): ed.set_floor(ed.floor_now + 1))
	_above = _btn(row, "Show above", "H: show or hide everything above this floor", func(): ed.set_above(not ed.above_on))
	_above.toggle_mode = true
	_grid = _btn(row, "Grid", "G: line pieces up with the grid", func(): ed.set_snap(not ed.snap_on))
	_grid.toggle_mode = true
	var gap := Control.new()
	gap.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	gap.mouse_filter = Control.MOUSE_FILTER_IGNORE
	row.add_child(gap)
	_saved = _label(row, "Saved", 16, 0.55)
	_btn(row, "Help", "F1: how everything works", toggle_help)
	var go := _btn(row, "▶  Play", "F5: try your map", ed.play, 20)
	(go.get_theme_stylebox("normal") as StyleBoxFlat).bg_color = Color(0.16, 0.5, 0.25)
	(go.get_theme_stylebox("hover") as StyleBoxFlat).bg_color = Color(0.2, 0.65, 0.32)


func _build_left() -> void:
	var p := _panel()
	p.anchor_bottom = 1.0
	p.offset_top = TOP_H + 4
	p.offset_right = LEFT_W
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 10)
	p.add_child(box)
	var tabs := HFlowContainer.new()
	tabs.add_theme_constant_override("h_separation", 6)
	tabs.add_theme_constant_override("v_separation", 6)
	box.add_child(tabs)
	for c in LevelPieces.CATS:
		var b := _btn(tabs, c, "", _show_cat.bind(c), 17)
		b.toggle_mode = true
		_cats[c] = b
	_list = ItemList.new()
	_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_list.focus_mode = Control.FOCUS_NONE
	_list.icon_mode = ItemList.ICON_MODE_TOP
	_list.max_columns = 3
	_list.same_column_width = true
	_list.fixed_column_width = 102
	_list.fixed_icon_size = Vector2i(84, 84)
	_list.max_text_lines = 2
	_list.add_theme_font_size_override("font_size", 15)
	var clear := StyleBoxEmpty.new()
	_list.add_theme_stylebox_override("panel", clear)
	_list.add_theme_stylebox_override("focus", clear)
	var on := StyleBoxFlat.new()
	on.bg_color = Color(0.78, 0.50, 0.10, 0.9)
	on.set_corner_radius_all(4)
	_list.add_theme_stylebox_override("selected", on)
	_list.add_theme_stylebox_override("selected_focus", on)
	_list.item_clicked.connect(func(i: int, _at: Vector2, button: int):
		if button != MOUSE_BUTTON_LEFT:
			return
		Sfx.ui_click()
		var piece: String = _list.get_item_metadata(i)
		ed.set_tool("" if ed.tool_id == piece else piece))
	box.add_child(_list)


func _build_side() -> void:
	_side = _panel()
	_side.anchor_left = 1.0
	_side.anchor_right = 1.0
	_side.offset_left = -290
	_side.offset_top = TOP_H + 16
	_side.offset_right = -12
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 10)
	_side.add_child(box)
	_side_title = _label(box, "", 24)
	_side_title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_side_title.custom_minimum_size.x = 254
	_side_note = _label(box, "", 16, 0.65)
	_side_note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_side_note.custom_minimum_size.x = 254
	_price_row = HBoxContainer.new()
	box.add_child(_price_row)
	_label(_price_row, "Price")
	_price = SpinBox.new()
	_price.min_value = 0
	_price.max_value = 100000
	_price.step = 50
	_price.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_price.value_changed.connect(func(v):
		if ed.selected.size() == 1:
			ed.set_price(ed.selected[0], int(v)))
	_price_row.add_child(_price)
	var row := HBoxContainer.new()
	box.add_child(row)
	_btn(row, "Turn", "R", func(): ed.turn())
	_btn(row, "Copy", "Ctrl + D", ed.duplicate_selected)
	_btn(row, "Delete", "Delete or X", ed.delete_selected)
	var up := HBoxContainer.new()
	box.add_child(up)
	_btn(up, "Up a floor", "Move it one floor up", ed.shift_floor.bind(1))
	_btn(up, "Down a floor", "Move it one floor down", ed.shift_floor.bind(-1))
	_btn(box, "Copy to the floor above", "Handy for making the next floor of a building", ed.shift_floor.bind(1, true))


func _build_around() -> void:
	_around = _panel(16)
	_around.anchor_left = 1.0
	_around.anchor_right = 1.0
	_around.offset_left = -452
	_around.offset_top = TOP_H + 16
	_around.offset_right = -12
	_around.visible = false
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 8)
	_around.add_child(box)
	_label(box, "Sky", 20)
	_skies = ItemList.new()
	_skies.focus_mode = Control.FOCUS_NONE
	_skies.icon_mode = ItemList.ICON_MODE_TOP
	_skies.max_columns = 3
	_skies.same_column_width = true
	_skies.fixed_column_width = 126
	_skies.fixed_icon_size = Vector2i(122, 69)
	_skies.auto_height = true
	_skies.add_theme_font_size_override("font_size", 15)
	_skies.add_theme_stylebox_override("panel", StyleBoxEmpty.new())
	_skies.add_theme_stylebox_override("focus", StyleBoxEmpty.new())
	var on := StyleBoxFlat.new()
	on.bg_color = Color(0.78, 0.50, 0.10, 0.95)
	on.set_corner_radius_all(4)
	_skies.add_theme_stylebox_override("selected", on)
	_skies.add_theme_stylebox_override("selected_focus", on)
	for s in LevelSky.LIST:
		var pic := "res://assets/skies/%s.jpg" % s
		var i := _skies.add_item(LevelSky.LIST[s]["name"], load(pic) if ResourceLoader.exists(pic) else null)
		_skies.set_item_metadata(i, s)
	_skies.item_selected.connect(func(i: int):
		Sfx.ui_click()
		ed.set_look("sky", _skies.get_item_metadata(i)))
	box.add_child(_skies)
	var all_looks := LevelData.looks()
	for l in [["weather", "Weather"], ["scenery", "In the distance"], ["edge", "Edge of the map"], ["ground", "Ground"]]:
		var row := HBoxContainer.new()
		box.add_child(row)
		_label(row, l[1]).custom_minimum_size.x = 160
		var ids: Array = all_looks[l[0]].keys()
		var o := _pick(row, "", all_looks[l[0]].values(), 0, func(i): ed.set_look(l[0], ids[i]))
		o.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		_looks[l[0]] = o
	var sizes := LevelData.SIZES.keys()
	var last := HBoxContainer.new()
	box.add_child(last)
	_label(last, "Map size").custom_minimum_size.x = 160
	_size = _pick(last, "How big the map is", sizes.map(func(s): return "%s  (%d x %d m)" % [LevelData.SIZES[s], s, s]), 0, func(i):
		var why := ed.set_size(sizes[i])
		if why != "":
			say(why)
			refresh())
	_size.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var note := _label(box, "While this is open you see the light and weather the way they are in the game.", 15, 0.6)
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	note.custom_minimum_size.x = 400


func show_around(on: bool) -> void:
	_around.visible = on
	if on:
		ed.set_tool("")
		ed.select([])
	ed.set_true_light(on)
	refresh()


func _build_bottom() -> void:
	_say = _label(_root, "", 24)
	_say.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_say.add_theme_color_override("font_color", Color(1, 0.85, 0.4))
	_say.add_theme_constant_override("outline_size", 8)
	_say.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	_say.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_hint = _label(_root, "", 18, 0.9)
	_hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_hint.add_theme_constant_override("outline_size", 8)
	_hint.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.9))
	_hint.mouse_filter = Control.MOUSE_FILTER_IGNORE
	for l: Label in [_say, _hint]:
		l.set_anchors_preset(Control.PRESET_BOTTOM_WIDE)
		l.offset_left = LEFT_W
		l.offset_right = 0
		l.offset_top = -84 if l == _say else -42
		l.offset_bottom = -48 if l == _say else -12


# ---------------------------------------------------------------- keeping it up to date
func _show_cat(c: String) -> void:
	_cat = c
	_list.clear()
	for piece in LevelPieces.all():
		var p := LevelPieces.info(piece)
		if p["cat"] == c:
			var i := _list.add_item(p["name"], _icons.get(piece))
			_list.set_item_metadata(i, piece)
			_list.set_item_tooltip(i, p["name"])
	for k in _cats:
		(_cats[k] as Button).set_pressed_no_signal(k == c)
	refresh()


## Opens the tab a piece is in.
func show_piece(piece: String) -> void:
	_show_cat(LevelPieces.info(piece)["cat"])


func refresh() -> void:
	if _hint == null:
		return
	for i in _list.item_count:
		if _list.get_item_metadata(i) == ed.tool_id:
			_list.select(i)
		else:
			_list.deselect(i)
	_undo.disabled = ed._undo.is_empty()
	_redo.disabled = ed._redo.is_empty()
	_above.set_pressed_no_signal(ed.above_on)
	_floor.text = "Floor %d" % (ed.floor_now + 1)
	_around_btn.set_pressed_no_signal(_around.visible)
	for l in _looks:
		(_looks[l] as OptionButton).selected = LevelData.looks()[l].keys().find(ed.data[l])
	_size.selected = LevelData.SIZES.keys().find(ed.data["size"])
	for i in _skies.item_count:
		if _skies.get_item_metadata(i) == ed.data["sky"]:
			_skies.select(i)
	_grid.set_pressed_no_signal(ed.snap_on)
	if ed._save_t >= 0.0:
		_saved.text = "Saving…"
	_side.visible = not ed.selected.is_empty() and not _around.visible
	if ed.selected.size() == 1:
		var it: Dictionary = ed.items[ed.selected[0]]
		var p := LevelPieces.info(it["p"])
		_side_title.text = p["name"]
		_side_note.text = {"start": "Where you begin. The blue circles are where friends stand online, so keep all four clear.",
			"spawn": "Zombies climb out of the ground here. They use the spots about 10 to 40 meters from you.",
			"stairs": "Goes up one floor. The floor above opens around it by itself, also if you put that down later.",
			"box": "The Mystery Box starts at one of these and moves to another after the teddy bear. Put down two or more.",
			"press": "Makes a gun stronger for points. It needs a free spot in front, on the side the arrow points to."}.get(it["p"], "Drag it to move it.")
		if p.has("perk"):
			_side_note.text = Perks.does(p["perk"], false) + ". It needs a free spot in front, on the side the arrow points to."
		_price_row.visible = p.has("cost")
		if p.has("cost"):
			_price.set_value_no_signal(it.get("c", p["cost"]))
	else:
		_side_title.text = "%d pieces" % ed.selected.size()
		_side_note.text = "Drag one of them to move them all."
		_price_row.visible = false
	_side.reset_size.call_deferred()
	_update_hint()


func _update_hint() -> void:
	if _why != "":
		_hint.text = _why
	elif ed.tool_id != "":
		var p := LevelPieces.info(ed.tool_id)
		_hint.text = "Click to place" + (", drag for a row" if p.has("line") else (", drag to fill an area" if p.has("area") else "")) \
			+ ("" if p.has("on_wall") else "   ·   R to turn") + "   ·   Right click when you're done"
	elif not ed.selected.is_empty():
		_hint.text = "Drag to move   ·   R to turn   ·   Delete to remove   ·   Ctrl + D to copy"
	else:
		_hint.text = "Pick a piece on the left, or click something in the map to change it"


## Why the preview is red ("" = it isn't).
func hint(why: String) -> void:
	if why != _why:
		_why = why
		_hint.add_theme_color_override("font_color", Color(1, 0.5, 0.4) if why != "" else Color(1, 1, 1, 0.9))
		_update_hint()


func say(text: String) -> void:
	if text != "":
		_say.text = text
		_say_t = 4.0


func saved(err: Error) -> void:
	_saved.text = "Saved" if err == OK else "NOT SAVED"
	if err != OK:
		say("Your map couldn't be saved: %s." % error_string(err))


func show_band(r: Rect2) -> void:
	_band.visible = r.size.length() > 8.0
	_band.position = r.position
	_band.size = r.size


func mouse_over() -> bool:
	if window_open():
		return true
	var m := _root.get_global_mouse_position()
	return _panels.any(func(p): return p.visible and p.get_global_rect().has_point(m))


func _process(delta: float) -> void:
	if _say_t > 0.0:
		_say_t -= delta
		if _say_t <= 0.0:
			_say.text = ""
	if ed.tool_id == "":
		hint("")


# ---------------------------------------------------------------- windows
func window_open() -> bool:
	return _window != null


func close_windows() -> bool:
	if _window == null:
		return false
	_window.queue_free()
	_window = null
	return true


## A box in the middle of the screen with everything behind it dimmed.
func _open_window(title: String, width: float) -> VBoxContainer:
	close_windows()
	_window = ColorRect.new()
	(_window as ColorRect).color = Color(0, 0, 0, 0.6)
	_window.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.add_child(_window)
	var mid := CenterContainer.new()
	mid.set_anchors_preset(Control.PRESET_FULL_RECT)
	_window.add_child(mid)
	var p := PanelContainer.new()
	p.custom_minimum_size.x = width
	mid.add_child(p)
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 10)
	p.add_child(box)
	var t := _label(box, title, 36)
	t.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
	return box


func toggle_help() -> void:
	if close_windows():
		return
	var box := _open_window("HOW TO BUILD A MAP", 980)
	var grid := GridContainer.new()
	grid.columns = 2
	grid.add_theme_constant_override("h_separation", 24)
	grid.add_theme_constant_override("v_separation", 8)
	box.add_child(grid)
	for h in HELP:
		var l := _label(grid, h[0], 19)
		l.add_theme_color_override("font_color", Color(1, 0.85, 0.4))
		var d := _label(grid, h[1], 19, 0.85)
		d.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		d.custom_minimum_size.x = 680
	_label(box, "Your map saves by itself.", 19, 0.6)
	_btn(box, "Start building", "", close_windows, 24)


func show_problems(list: Array[String]) -> void:
	var box := _open_window("BEFORE YOU PLAY", 720)
	for s in list:
		var l := _label(box, "•  " + s, 21)
		l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		l.custom_minimum_size.x = 660
	if not ed.selected.is_empty():
		_label(box, "The pieces with a problem are yellow now.", 18, 0.6)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	box.add_child(row)
	_btn(row, "Go back and fix it", "", close_windows, 22)
	_btn(row, "Play anyway", "", ed.play.bind(true), 22)


# ---------------------------------------------------------------- the little pictures
## Takes a photo of every piece, a couple of frames each, while you can already build.
func _make_icons() -> void:
	if DisplayServer.get_name() == "headless":
		return
	var vp := SubViewport.new()
	vp.size = Vector2i(168, 168)
	vp.own_world_3d = true
	vp.transparent_bg = true
	vp.msaa_3d = Viewport.MSAA_4X
	vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	add_child(vp)
	var c := Camera3D.new()
	c.projection = Camera3D.PROJECTION_ORTHOGONAL
	c.far = 300
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0, 0, 0, 0)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.8, 0.85, 1.0)
	env.ambient_light_energy = 0.9
	c.environment = env
	vp.add_child(c)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-40, 25, 0)
	sun.light_energy = 1.6
	vp.add_child(sun)
	# the tab you're looking at first
	var order := LevelPieces.all().keys()
	order.sort_custom(func(a, b): return int(LevelPieces.info(a)["cat"] == _cat) > int(LevelPieces.info(b)["cat"] == _cat))
	for piece: String in order:
		if _icons.has(piece):
			continue
		var p := LevelPieces.info(piece)
		var n := LevelPieces.make(piece, LevelPieces.Mode.GHOST)
		vp.add_child(n)
		for l: Light3D in n.find_children("*", "OmniLight3D", true, false):
			l.visible = false
		var box := LevelPieces.bounds_of(n)
		var front := Vector3(0, 0, 1) if p.has("on_wall") else Vector3(0.65, 0.6, 1.0).normalized()
		c.size = maxf(box.size.length() * (0.62 if p.has("on_wall") else 0.85), 0.5)
		c.look_at_from_position(box.get_center() + front * 100.0, box.get_center())
		for i in 2:
			await RenderingServer.frame_post_draw
		_icons[piece] = ImageTexture.create_from_image(vp.get_texture().get_image())
		n.queue_free()
		await get_tree().process_frame
		for i in _list.item_count:
			if _list.get_item_metadata(i) == piece:
				_list.set_item_icon(i, _icons[piece])
	vp.queue_free()
