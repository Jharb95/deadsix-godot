class_name OnlinePanel
extends PanelContainer
## "Zombies Online" in the main menu: pick a name, then host a game or join one
## with a code. The lobby shows the join code and who's in; the host presses Start.

signal closed

var _box: VBoxContainer
var _status: Label
var _list: VBoxContainer
var _code_label: Label
var _map_pick: OptionButton
var _start: Button


func _ready() -> void:
	custom_minimum_size = Vector2(620, 0)
	_box = VBoxContainer.new()
	_box.add_theme_constant_override("separation", 10)
	add_child(_box)
	Net.players_changed.connect(_refresh_list)
	Net.code_ready.connect(_on_code)
	Net.failed.connect(func(m):
		_show_start()
		_set_status(m, true))
	Net.left.connect(func(m):
		_show_start()
		_set_status(m, true))
	Net.joined.connect(func(): _show_lobby(false))
	_show_start()


func _clear() -> void:
	for c in _box.get_children():
		c.queue_free()
	_status = null


func _title(text: String) -> void:
	var t := Label.new()
	t.text = text
	t.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
	t.add_theme_font_size_override("font_size", 40)
	_box.add_child(t)


func _note(text: String, alpha := 0.6) -> Label:
	var l := Label.new()
	l.text = text
	l.autowrap_mode = TextServer.AUTOWRAP_WORD
	l.custom_minimum_size.x = 560
	l.add_theme_font_size_override("font_size", 18)
	l.add_theme_color_override("font_color", Color(1, 1, 1, alpha))
	_box.add_child(l)
	return l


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


func _set_status(text: String, bad := false) -> void:
	if _status == null:
		_status = _note("")
	_status.text = text
	_status.add_theme_color_override("font_color", Color(1, 0.45, 0.35) if bad else Color(0.6, 0.9, 1.0))


# ---------------------------------------------------------------- start screen
func _show_start() -> void:
	_clear()
	_title("ZOMBIES ONLINE")
	_note("Co-op Zombies with up to 4 players. One of you hosts, the others join with the host's code.")
	var name_row := HBoxContainer.new()
	var nl := Label.new()
	nl.text = "Your name"
	nl.custom_minimum_size.x = 160
	name_row.add_child(nl)
	var name_edit := LineEdit.new()
	name_edit.text = Settings.player_name
	name_edit.placeholder_text = "Player"
	name_edit.max_length = 16
	name_edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	name_edit.text_changed.connect(func(t):
		Settings.player_name = t.strip_edges()
		Settings.save_settings())
	name_row.add_child(name_edit)
	_box.add_child(name_row)

	var map_row := HBoxContainer.new()
	var ml := Label.new()
	ml.text = "Map (host)"
	ml.custom_minimum_size.x = 160
	map_row.add_child(ml)
	_map_pick = OptionButton.new()
	for m in Maps.choices():
		_map_pick.add_item(m["name"])
		_map_pick.set_item_metadata(_map_pick.item_count - 1, m["id"])
		if m["id"] == Settings.map_id:
			_map_pick.selected = _map_pick.item_count - 1
	_map_pick.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	map_row.add_child(_map_pick)
	_box.add_child(map_row)
	_btn("Host a game", func():
		Settings.map_id = _map_pick.get_item_metadata(_map_pick.selected)
		Settings.save_settings()
		if Net.host() == OK:
			_show_lobby(true))

	var join_row := HBoxContainer.new()
	var code := LineEdit.new()
	code.placeholder_text = "Join code, like 4KX9P-2M7QD"
	code.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	join_row.add_child(code)
	var jb := Button.new()
	jb.text = "Join"
	jb.pressed.connect(func():
		Sfx.ui_click()
		if Net.join(code.text) == OK:
			_set_status("Connecting…"))
	join_row.add_child(jb)
	_box.add_child(join_row)
	code.text_submitted.connect(func(_t): jb.pressed.emit())
	_btn("Back", func():
		Net.leave()
		closed.emit())
	_status = null


# ---------------------------------------------------------------- lobby
func _show_lobby(hosting: bool) -> void:
	_clear()
	_title("LOBBY" + ("  ·  " + Maps.display_name(Settings.map_id) if hosting else ""))
	if hosting:
		_note("Give your friends this code:", 0.8)
		_code_label = Label.new()
		_code_label.text = "Getting your code…"
		_code_label.add_theme_font_override("font", load("res://assets/fonts/Oswald-Bold.woff2"))
		_code_label.add_theme_font_size_override("font_size", 52)
		_code_label.add_theme_color_override("font_color", Color(1, 0.85, 0.4))
		_box.add_child(_code_label)
		_btn("Copy code", func():
			DisplayServer.clipboard_set(Net.join_code if Net.join_code != "" else Net.local_code)
			_set_status("Copied."))
		_set_status("Asking your router to let friends in…")
	else:
		_note("Connected. Waiting for the host to start.", 0.8)
	var pl := Label.new()
	pl.text = "PLAYERS"
	pl.add_theme_font_size_override("font_size", 20)
	pl.add_theme_color_override("font_color", Color(0.85, 0.3, 0.25))
	_box.add_child(pl)
	_list = VBoxContainer.new()
	_box.add_child(_list)
	_refresh_list()
	if hosting:
		_start = _btn("Start game", func(): Net.start_game(Settings.map_id))
		if Net.join_code != "":
			_on_code(Net.join_code, Net.local_code, Net.upnp_ok)
	_btn("Leave", func():
		Net.leave()
		_show_start())


func _on_code(code: String, local: String, ok: bool) -> void:
	if _code_label == null or not is_instance_valid(_code_label):
		return
	_code_label.text = code
	if ok:
		_set_status("Your router opened the door: friends anywhere can join with this code. (Same Wi-Fi? %s works too.)" % local)
	else:
		_set_status("Your router didn't open the port automatically. Friends on your Wi-Fi can join with this code. For friends elsewhere, forward UDP port %d to this computer in your router settings." % Net.PORT, true)


func _refresh_list() -> void:
	if _list == null or not is_instance_valid(_list):
		return
	for c in _list.get_children():
		c.queue_free()
	var ids := Net.players.keys()
	ids.sort()
	for id in ids:
		var l := Label.new()
		l.text = ("★ " if id == 1 else "• ") + str(Net.players[id]["name"]) + ("  (host)" if id == 1 else "") + ("  (you)" if id == Net.my_id() else "")
		l.add_theme_font_size_override("font_size", 24)
		_list.add_child(l)
	if _start and is_instance_valid(_start):
		_start.text = "Start game (%d/%d players)" % [ids.size(), Net.MAX_PLAYERS]
