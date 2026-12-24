class_name PvpHud
extends CanvasLayer
## PvP on the screen: the score and the clock at the top, who killed who on the right,
## and the scoreboard (hold Tab, or when the match is over).

const FEED_LINES := 5
const FEED_TIME := 6.0

var game: PvpGame

var _bold: Font
var _scores: Array[Label] = []
var _clock: Label
var _feed: VBoxContainer
var _code: Label
var _code_t := 0.0
var _table: PanelContainer
var _head: Label
var _under: Label
var _columns: Array[VBoxContainer] = []
var _final := 0.0           # seconds until the next match, while the final score is up
var _back_t := 0.0
var _killer := ""


func _ready() -> void:
	layer = 6
	_bold = load("res://assets/fonts/Oswald-Bold.woff2")
	var root := Control.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(root)
	for t in 2:
		var p := _panel(root, Color(Teams.color(t).darkened(0.55), 0.8))
		UI.place(p, 0.5, 0.0, -230 if t == 0 else 60, 18, 170, 54)
		var row := HBoxContainer.new()
		row.alignment = BoxContainer.ALIGNMENT_CENTER
		row.add_theme_constant_override("separation", 14)
		p.add_child(row)
		var n := _text(Teams.title(t), 26, Teams.color(t).lightened(0.35))
		var s := _text("0", 34, Color.WHITE)
		for l in ([n, s] if t == 0 else [s, n]):
			row.add_child(l)
		_scores.append(s)
	_clock = _text("", 30, Color.WHITE)
	_clock.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	root.add_child(_clock)
	UI.place(_clock, 0.5, 0.0, -60, 22, 120, 44)
	_feed = VBoxContainer.new()
	_feed.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(_feed)
	UI.place(_feed, 1.0, 0.0, -540, 290, 516, 200)
	_code = _text("", 22, HUD.GOLD)
	root.add_child(_code)
	UI.place(_code, 0.0, 0.0, 40, 24, 700, 34)
	_build_table(root)
	if game.online and game.is_host:
		show_code()


func _panel(parent: Node, color: Color) -> PanelContainer:
	var p := PanelContainer.new()
	var box := StyleBoxFlat.new()
	box.bg_color = color
	box.set_corner_radius_all(14)
	box.set_content_margin_all(6)
	p.add_theme_stylebox_override("panel", box)
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(p)
	return p


func _text(text: String, size: int, color: Color) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_override("font", _bold)
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	l.add_theme_constant_override("outline_size", 6)
	l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.7))
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return l


# ---------------------------------------------------------------- scoreboard
func _build_table(root: Control) -> void:
	_table = _panel(root, Color(0.055, 0.068, 0.092, 0.96))
	(_table.get_theme_stylebox("panel") as StyleBoxFlat).set_content_margin_all(24)
	UI.place(_table, 0.5, 0.5, -480, -230, 960, 380)
	_table.visible = false
	var all := VBoxContainer.new()
	all.add_theme_constant_override("separation", 6)
	_table.add_child(all)
	_head = _text("", 54, Color.WHITE)
	_head.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	all.add_child(_head)
	_under = _text("", 22, Color(1, 1, 1, 0.7))
	_under.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	all.add_child(_under)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 56)
	all.add_child(row)
	for t in 2:
		var c := VBoxContainer.new()
		c.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row.add_child(c)
		_columns.append(c)


func refresh() -> void:
	for t in 2:
		_scores[t].text = str(game.score[t])
	if not _table.visible:
		return
	for t in 2:
		var c := _columns[t]
		for old in c.get_children():
			old.free()
		_line(c, "%s   %d" % [Teams.title(t), game.score[t]], "KILLS", "DEATHS", 26, Teams.color(t))
		var team := game.slots.filter(func(f: PvpGame.Fighter): return f.team == t)
		team.sort_custom(func(a, b): return a.kills > b.kills or (a.kills == b.kills and a.deaths < b.deaths))
		for f: PvpGame.Fighter in team:
			var col := HUD.GOLD if f == game.me else Color(1, 1, 1, 0.5 if f.bot else 1.0)
			_line(c, f.name + ("  (bot)" if f.bot else ""), str(f.kills), str(f.deaths), 24, col)


func _line(c: Node, who: String, kills: String, deaths: String, size: int, col: Color) -> void:
	var row := HBoxContainer.new()
	var n := _text(who, size, col)
	n.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	n.clip_text = true
	row.add_child(n)
	for v in [kills, deaths]:
		var l := _text(v, mini(size, 24) if v.is_valid_int() else 18, col)
		l.custom_minimum_size.x = 80
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		row.add_child(l)
	c.add_child(row)


func show_final(next_in: float) -> void:
	_final = next_in
	_back_t = 0.0
	var a: int = game.score[0]
	var b: int = game.score[1]
	_head.text = "DRAW" if a == b else "%s WINS" % Teams.title(0 if a > b else 1)
	_head.add_theme_color_override("font_color", Color.WHITE if a == b else Teams.color(0 if a > b else 1))
	_table.visible = true
	refresh()


func close_final() -> void:
	_final = 0.0
	_table.visible = false


# ---------------------------------------------------------------- news
func add_kill(by: PvpGame.Fighter, who: PvpGame.Fighter, gun: String, head: bool) -> void:
	var row := _feed_row()
	row.add_child(_text(by.name, 20, Teams.color(by.team).lightened(0.15)))
	var with: String = "Knife" if gun == "knife" else WeaponData.get_stats(gun)["name"]
	row.add_child(_text(with + (" · headshot" if head else ""), 17, Color(1, 1, 1, 0.7)))
	row.add_child(_text(who.name, 20, Teams.color(who.team).lightened(0.15)))


func add_line(text: String) -> void:
	_feed_row().add_child(_text(text, 20, HUD.CHALK))


func _feed_row() -> HBoxContainer:
	while _feed.get_child_count() >= FEED_LINES:
		_feed.get_child(0).free()
	var row := HBoxContainer.new()
	row.alignment = BoxContainer.ALIGNMENT_END
	row.add_theme_constant_override("separation", 12)
	_feed.add_child(row)
	var tw := row.create_tween()
	tw.tween_interval(FEED_TIME)
	tw.tween_property(row, "modulate:a", 0.0, 0.5)
	tw.tween_callback(row.queue_free)
	return row


func wait_to_return(killer: String, _team: int, secs: float) -> void:
	_killer = killer
	_back_t = secs


## The host's join code, in the corner for the first half minute. After that it's with the scoreboard.
func show_code() -> void:
	_code_t = 30.0


func _code_text() -> String:
	if not game.online or not game.is_host:
		return ""
	var code := Net.join_code if Net.join_code != "" else ""
	if code == "":
		return "Getting your join code…"
	return "Friends can join with  %s%s" % [code, "" if Net.upnp_ok else "  (same Wi-Fi only)"]


# ---------------------------------------------------------------- per frame
func _process(delta: float) -> void:
	var secs := ceili(game.time_left)
	_clock.text = "%d:%02d" % [secs / 60, secs % 60]
	_clock.add_theme_color_override("font_color", Color(1, 0.4, 0.3) if secs <= 30 else Color.WHITE)
	_code_t -= delta
	_code.text = _code_text() if _code_t > 0.0 or _table.visible else ""
	if _final > 0.0:
		_final = maxf(0.0, _final - delta)
		_under.text = "Next match in %d" % ceili(_final)
		return
	if _back_t > 0.0 and not game.player.alive:
		_back_t = maxf(0.0, _back_t - delta)
		game.hud.show_message("KILLED BY " + _killer.to_upper(), "Back in %d" % maxi(ceili(_back_t), 1), 0.4)
	var held := Input.is_action_pressed("scoreboard")
	if held:
		game.hud.show_message("", "", 0.0)      # the big words in the middle would show behind it
	if held != _table.visible:
		_table.visible = held
		_head.text = "%s  %d  :  %d  %s" % [Teams.title(0), game.score[0], game.score[1], Teams.title(1)]
		_head.add_theme_color_override("font_color", Color.WHITE)
		_under.text = "First to %d kills" % PvpGame.KILLS_TO_WIN
		refresh()
