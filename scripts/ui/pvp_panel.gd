class_name PvpPanel
extends PanelContainer
## "Play PvP" in the main menu: pick a map, a gun and how good the bots are, then play
## against bots, open the match to friends, or join a friend's match with a code.

signal closed

var _box: VBoxContainer
var _status: Label
var _map_pick: OptionButton


func _ready() -> void:
	custom_minimum_size = Vector2(620, 0)
	_box = VBoxContainer.new()
	_box.add_theme_constant_override("separation", 10)
	add_child(_box)
	Net.failed.connect(func(m): _say(m, true))
	Net.left.connect(func(m): _say(m, true))
	Net.joined.connect(func(): _say("Connected. Waiting for the host's match…"))
	_build()


func _build() -> void:
	var t := Label.new()
	t.text = "%s  VS  %s" % [Teams.title(0), Teams.title(1)]
	t.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
	t.add_theme_font_size_override("font_size", 40)
	_box.add_child(t)
	_note("4 against 4, first team to %d kills. Bots fill every empty spot. When a friend joins, they take over a bot, even in the middle of a match." % PvpGame.KILLS_TO_WIN)

	_map_pick = OptionButton.new()
	for m in Maps.choices():
		_map_pick.add_item(m["name"])
		_map_pick.set_item_metadata(_map_pick.item_count - 1, m["id"])
		if m["id"] == Settings.map_id:
			_map_pick.selected = _map_pick.item_count - 1
	_row("Map", _map_pick)
	_row("Your gun", PvpGame.gun_picker())
	var bots := OptionButton.new()
	for n in ["Easy", "Normal", "Hard"]:
		bots.add_item(n)
	bots.selected = Settings.pvp_skill
	bots.item_selected.connect(func(i):
		Settings.pvp_skill = i
		Settings.save_settings())
	_row("Bots", bots)
	var play := _btn("Play against bots", func():
		_keep_map()
		Net.leave()
		get_tree().change_scene_to_file("res://scenes/pvp.tscn"))
	play.grab_focus.call_deferred()

	_box.add_child(HSeparator.new())
	var name_edit := LineEdit.new()
	name_edit.text = Settings.player_name
	name_edit.placeholder_text = "Player"
	name_edit.max_length = 16
	name_edit.text_changed.connect(func(s):
		Settings.player_name = s.strip_edges()
		Settings.save_settings())
	_row("Your name", name_edit)
	_btn("Host for friends (starts right away)", func():
		_keep_map()
		if Net.host(Net.MAX_PVP) == OK:
			Net.start_game(Settings.map_id, "pvp"))
	var join := HBoxContainer.new()
	var code := LineEdit.new()
	code.placeholder_text = "Join code, like 4KX9P-2M7QD"
	code.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	join.add_child(code)
	var jb := Button.new()
	jb.text = "Join"
	jb.pressed.connect(func():
		Sfx.ui_click()
		if Net.join(code.text) == OK:
			_say("Connecting…"))
	join.add_child(jb)
	_box.add_child(join)
	code.text_submitted.connect(func(_t): jb.pressed.emit())
	_btn("Back", func():
		Net.leave()
		closed.emit())


func _keep_map() -> void:
	Settings.map_id = _map_pick.get_item_metadata(_map_pick.selected)
	Settings.save_settings()


func _note(text: String) -> Label:
	var l := Label.new()
	l.text = text
	l.autowrap_mode = TextServer.AUTOWRAP_WORD
	l.custom_minimum_size.x = 560
	l.add_theme_font_size_override("font_size", 18)
	l.add_theme_color_override("font_color", Color(1, 1, 1, 0.6))
	_box.add_child(l)
	return l


func _say(text: String, bad := false) -> void:
	if _status == null:
		_status = _note("")
	_status.text = text
	_status.add_theme_color_override("font_color", Color(1, 0.45, 0.35) if bad else Color(0.6, 0.9, 1.0))


func _row(text: String, c: Control) -> void:
	var row := HBoxContainer.new()
	var l := Label.new()
	l.text = text
	l.custom_minimum_size.x = 160
	row.add_child(l)
	c.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(c)
	_box.add_child(row)


func _btn(text: String, fn: Callable) -> Button:
	var b := Button.new()
	b.text = text
	b.alignment = HORIZONTAL_ALIGNMENT_LEFT
	b.pressed.connect(func():
		Sfx.ui_click()
		fn.call())
	b.mouse_entered.connect(func(): Sfx.play("ui_hover", -10.0))
	_box.add_child(b)
	return b
