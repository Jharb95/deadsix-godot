class_name PvpPanel
extends PanelContainer
## "Play PvP" in the main menu: pick a map, a gun and how good the bots are, then play
## against bots, open the match to friends, or join a friend's match with a code.

signal closed

const WIDE := 1240.0

var _status: Label
var _maps: MapCards


func _ready() -> void:
	custom_minimum_size = Vector2(WIDE, 0)
	Net.failed.connect(func(m): _say(m, true))
	Net.left.connect(func(m): _say(m, true))
	Net.joined.connect(func(): _say("Connected. Waiting for the host's match…"))
	var all := VBoxContainer.new()
	all.add_theme_constant_override("separation", 16)
	add_child(all)
	_header(all)
	var cols := HBoxContainer.new()
	cols.add_theme_constant_override("separation", 20)
	all.add_child(cols)
	var left := VBoxContainer.new()
	left.custom_minimum_size.x = 640
	left.add_theme_constant_override("separation", 16)
	cols.add_child(left)

	var where := UI.card(left)
	UI.heading(where, "Map")
	_maps = MapCards.new(Settings.map_id)
	where.add_child(_maps)
	var bots := UI.card(left)
	UI.heading(bots, "Bots")
	UI.choose(bots, [["Easy", Color(0.18, 0.55, 0.30)], ["Normal", Color(0.72, 0.46, 0.08)], ["Hard", Color(0.72, 0.18, 0.14)]], Settings.pvp_skill, func(i):
		Settings.pvp_skill = i
		Settings.save_settings())
	var gun := UI.card(cols)
	UI.heading(gun, "Your gun")
	var g := GunCard.new()
	g.size_flags_vertical = Control.SIZE_EXPAND_FILL
	gun.add_child(g)

	var bottom := HBoxContainer.new()
	bottom.add_theme_constant_override("separation", 20)
	all.add_child(bottom)
	_online(bottom)
	var play := UI.button(bottom, "PLAY AGAINST BOTS", _play, UI.PLAY)
	play.custom_minimum_size = Vector2(340, 0)
	play.add_theme_font_override("font", UI.bold())
	play.add_theme_font_size_override("font_size", 32)
	play.grab_focus.call_deferred()


func _header(all: Node) -> void:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 16)
	all.add_child(row)
	_team(row, 0)
	UI.label(row, "VS", 28, UI.DIM, UI.bold())
	_team(row, 1)
	var about := UI.note(row, "4 against 4, first to %d kills. Bots fill every empty spot, and friends who join take over a bot, even mid-match." % PvpGame.KILLS_TO_WIN, 400)
	about.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	about.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	UI.button(row, "Back", _back).size_flags_vertical = Control.SIZE_SHRINK_CENTER


func _team(row: Node, t: int) -> void:
	var p := PanelContainer.new()
	var sb := StyleBoxFlat.new()
	sb.bg_color = Teams.color(t).darkened(0.42)
	sb.border_color = Teams.color(t)
	sb.set_border_width_all(2)
	sb.set_corner_radius_all(14)
	sb.set_content_margin_all(6)
	sb.content_margin_left = 24
	sb.content_margin_right = 24
	p.add_theme_stylebox_override("panel", sb)
	row.add_child(p)
	UI.label(p, Teams.title(t), 36, Color.WHITE, UI.bold())


func _online(bottom: Node) -> void:
	var box := UI.card(bottom)
	UI.heading(box, "Play with friends")
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	box.add_child(row)
	var who := LineEdit.new()
	who.text = Settings.player_name
	who.placeholder_text = "Your name"
	who.max_length = 16
	who.custom_minimum_size.x = 170
	who.text_changed.connect(func(s):
		Settings.player_name = s.strip_edges()
		Settings.save_settings())
	row.add_child(who)
	UI.button(row, "Host a match", _host, UI.BLUE)
	var line := VSeparator.new()
	row.add_child(line)
	var code := LineEdit.new()
	code.placeholder_text = "Code: 4KX9P-2M7QD"
	code.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(code)
	var join := func():
		if Net.join(code.text) == OK:
			_say("Connecting…")
	UI.button(row, "Join", join, UI.BLUE)
	code.text_submitted.connect(func(_t): join.call())
	_status = UI.note(box, "Hosting starts the match right away and shows a code for your friends.", 200)


func _play() -> void:
	_keep_map()
	Net.leave()
	get_tree().change_scene_to_file("res://scenes/pvp.tscn")


func _host() -> void:
	_keep_map()
	if Net.host(Net.MAX_PVP) == OK:
		Net.start_game(Settings.map_id, "pvp")


func _back() -> void:
	Net.leave()
	closed.emit()


func _keep_map() -> void:
	Settings.map_id = _maps.chosen
	Settings.save_settings()


func _say(text: String, bad := false) -> void:
	_status.text = text
	_status.add_theme_color_override("font_color", Color(1, 0.45, 0.35) if bad else Color(0.6, 0.9, 1.0))
