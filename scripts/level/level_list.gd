class_name LevelList
extends PanelContainer
## "Build a map" in the main menu: your maps, and buttons to start a new one.

signal closed

var _box: VBoxContainer
var _note_text := ""


func _ready() -> void:
	custom_minimum_size = Vector2(700, 0)
	_box = VBoxContainer.new()
	_box.add_theme_constant_override("separation", 10)
	add_child(_box)
	_fill()


func _btn(parent: Node, text: String, fn: Callable, wide := false) -> Button:
	var b := Button.new()
	b.text = text
	b.alignment = HORIZONTAL_ALIGNMENT_LEFT
	if wide:
		b.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		b.clip_text = true
	b.pressed.connect(func():
		Sfx.ui_click()
		fn.call())
	b.mouse_entered.connect(func(): Sfx.play("ui_hover", -10.0))
	parent.add_child(b)
	return b


func _note(text: String) -> void:
	var l := Label.new()
	l.text = text
	l.autowrap_mode = TextServer.AUTOWRAP_WORD
	l.custom_minimum_size.x = 640
	l.add_theme_font_size_override("font_size", 18)
	l.add_theme_color_override("font_color", Color(1, 1, 1, 0.6))
	_box.add_child(l)


func _title(text: String) -> void:
	var t := Label.new()
	t.text = text
	t.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
	t.add_theme_font_size_override("font_size", 40)
	_box.add_child(t)


func _clear() -> void:
	for c in _box.get_children():
		_box.remove_child(c)
		c.queue_free()


func _fill() -> void:
	_clear()
	_title("BUILD A MAP")
	if _note_text != "":
		_note(_note_text)
		_note_text = ""
	var first := _btn(_box, "New empty map", func(): _make(LevelData.blank("My map")))
	_btn(_box, "Start from the example map", func(): _make(LevelData.example()))
	var maps := LevelData.list()
	if maps.is_empty():
		_note("Your maps will be listed here, and in the map picker when you play.")
	else:
		_note("YOUR MAPS")
		var scroll := ScrollContainer.new()
		scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
		scroll.custom_minimum_size.y = minf(maps.size() * 62.0, 250.0)
		_box.add_child(scroll)
		var col := VBoxContainer.new()
		col.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		scroll.add_child(col)
		for m in maps:
			var row := HBoxContainer.new()
			col.add_child(row)
			_btn(row, m["name"], _open.bind(m["id"]), true)
			_btn(row, "Delete", _ask_delete.bind(m))
	_btn(_box, "Open maps folder", func():
		DirAccess.make_dir_recursive_absolute(LevelData.DIR)
		OS.shell_open(ProjectSettings.globalize_path(LevelData.DIR)))
	_btn(_box, "Back", func(): closed.emit())
	first.grab_focus()
	reset_size()


func _ask_delete(m: Dictionary) -> void:
	_clear()
	_title("DELETE \"%s\"?" % m["name"])
	_note("The map goes to your computer's recycle bin.")
	_btn(_box, "Delete it", func():
		var err := LevelData.delete_map(m["id"])
		if err != OK:
			_note_text = "Couldn't delete it: %s." % error_string(err)
		_fill())
	_btn(_box, "Keep it", _fill).grab_focus()
	reset_size()


func _make(data: Dictionary) -> void:
	# "My map", "My map 2", "My map 3"...
	var taken := LevelData.list().map(func(m): return m["name"])
	var base: String = data["name"]
	var n := 2
	while data["name"] in taken:
		data["name"] = "%s %d" % [base, n]
		n += 1
	var id := LevelData.add_map(data)
	if id == "":
		_note_text = "The map couldn't be saved on this computer."
		_fill()
		return
	_open(id)


func _open(id: String) -> void:
	LevelData.editing = id
	get_tree().change_scene_to_file("res://scenes/level_editor.tscn")
