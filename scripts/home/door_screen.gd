class_name DoorScreen
extends Control
## The door to the city: which map, who you want to be, and friends.

signal closed

const ROLES := ["squad", "rival", "cop"]

var home: HomeBase

var _maps: MapCards
var _status: Label
var _go: Button
var _pack: Label
var _friends: VBoxContainer
var _about: Label
var _who: HBoxContainer


func _init(p_home: HomeBase) -> void:
	home = p_home


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.45)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(dim)
	var c := CenterContainer.new()
	c.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(c)
	var p := PanelContainer.new()
	p.custom_minimum_size.x = 1180
	c.add_child(p)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 14)
	p.add_child(v)
	UI.title(v, "GO TO THE CITY")
	var cols := HBoxContainer.new()
	cols.add_theme_constant_override("separation", 20)
	v.add_child(cols)
	var left := VBoxContainer.new()
	left.custom_minimum_size.x = 640
	left.add_theme_constant_override("separation", 14)
	cols.add_child(left)
	var where := UI.card(left)
	UI.heading(where, "Where")
	_maps = MapCards.new("city" if Maps.LIST.has("city") and Profile.stats["raids"] == 0 else Settings.map_id, false, true)
	where.add_child(_maps)
	var how := UI.card(left)
	UI.heading(how, "Computer players")
	UI.choose(how, [["Easy", Color(0.18, 0.55, 0.30)], ["Normal", Color(0.72, 0.46, 0.08)], ["Hard", Color(0.72, 0.18, 0.14)]], Profile.settings["skill"], func(i): _keep("skill", i))
	UI.choose(how, [["Bring two squadmates", Color(0.16, 0.42, 0.72)], ["Go alone", Color(0.35, 0.37, 0.42)]], 0 if Profile.settings["mates"] else 1, func(i): _keep("mates", i == 0))
	var right := VBoxContainer.new()
	right.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	right.add_theme_constant_override("separation", 14)
	cols.add_child(right)
	var who := UI.card(right)
	UI.heading(who, "You are")
	_who = UI.choose(who, [["Robber", Color(0.72, 0.46, 0.08)], ["Rival squad", Color(0.60, 0.26, 0.16)], ["Cop", Color(0.16, 0.34, 0.72)]], ROLES.find(Profile.settings["role"]), func(i):
		_keep("role", ROLES[i])
		_describe())
	_about = UI.note(who, "", 440)
	_about.custom_minimum_size.y = 74
	_friends = UI.card(right)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	v.add_child(row)
	_pack = UI.note(row, "", 560)
	_pack.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_pack.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	UI.button(row, "Back", func(): closed.emit())
	_go = UI.button(row, "GO IN", _leave, UI.PLAY)
	_go.custom_minimum_size.x = 260
	_go.add_theme_font_override("font", UI.bold())
	_go.add_theme_font_size_override("font_size", 32)
	Net.code_ready.connect(func(_c, _l, _ok): refresh())
	Net.failed.connect(func(m): say(m))
	Net.joined.connect(func():
		refresh()
		say("You're in. Go in whenever you like, or wait for the host."))
	_describe()
	refresh()


func _keep(what: String, v: Variant) -> void:
	Profile.settings[what] = v
	Profile.save()


func _describe() -> void:
	var role: String = Profile.settings["role"]
	_about.text = {
		"squad": "Go in, rob what you can and get out. Friends who pick this are in your squad of three.",
		"rival": "The same, but in a squad of your own: against your friends, not with them.",
		"cop": "Up to %d players can be cops. You get police gear and earn money for arrests. Your own things stay safe at home." % RaidGame.MOST_COPS,
	}[role]
	var k := Profile.kit
	if role == "cop":
		_pack.text = "You're issued a rifle, a pistol, armor and bandages."
	else:
		var guns := []
		for w in ["primary", "sidearm"]:
			if k.worn[w]:
				var ammo: String = Items.AMMO_OF[k.worn[w]["id"]]
				guns.append("%s with %d rounds" % [Items.title(k.worn[w]["id"]), k.count(ammo) + int(k.worn[w]["mag"])])
		_pack.text = "You're taking: %s, worth $%s in all. You lose it if you die." % [", ".join(guns) if not guns.is_empty() else "a free pistol", BagScreen.commas(Items.total(k.everything()))]


func refresh() -> void:
	for old in _friends.get_children():
		_friends.remove_child(old)
		old.queue_free()
	UI.heading(_friends, "Friends")
	_status = null
	var in_group := Net.online
	if not in_group:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 10)
		_friends.add_child(row)
		var n := LineEdit.new()
		n.text = Settings.player_name
		n.placeholder_text = "Your name"
		n.max_length = 16
		n.custom_minimum_size.x = 180
		n.text_changed.connect(func(s):
			Settings.player_name = s.strip_edges()
			Settings.save_settings())
		row.add_child(n)
		UI.button(row, "Open to friends", home.host, UI.BLUE)
		var row2 := HBoxContainer.new()
		row2.add_theme_constant_override("separation", 10)
		_friends.add_child(row2)
		var code := LineEdit.new()
		code.placeholder_text = "Code: 4KX9P-2M7QD"
		code.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		row2.add_child(code)
		UI.button(row2, "Join", func(): home.join(code.text), UI.BLUE)
		code.text_submitted.connect(func(t): home.join(t))
		_status = UI.note(_friends, "Bots take every spot nobody plays, so you can go in by yourself too.", 440)
	else:
		if Net.is_host():
			var row := HBoxContainer.new()
			row.add_theme_constant_override("separation", 12)
			_friends.add_child(row)
			UI.label(row, Net.join_code if Net.join_code != "" else "Getting your code…", 32, UI.GOLD, UI.bold())
			if Net.join_code != "":
				UI.button(row, "Copy", func(): DisplayServer.clipboard_set(Net.join_code))
		var names := Net.players.values().map(func(p): return p["name"] if p["name"] != "" else "Player")
		UI.label(_friends, "In your group: " + (", ".join(names) if not names.is_empty() else "connecting…"), 18)
		_status = UI.note(_friends, "" if not Net.is_host() else ("Friends anywhere can join with this code." if Net.upnp_ok else "This code works on your Wi-Fi. For friends elsewhere, forward UDP port %d on your router." % Net.PORT), 440)
		UI.button(_friends, "Leave the group", home.leave_group)
	for b in _maps.find_children("*", "Button", true, false):
		(b as Button).disabled = in_group and not Net.is_host()
	_describe()


func say(text: String) -> void:
	if _status:
		_status.text = text
		_status.add_theme_color_override("font_color", Color(0.6, 0.9, 1.0))


func _leave() -> void:
	if not (Net.online and not Net.is_host()):
		Settings.map_id = _maps.chosen
		Settings.save_settings()
	home.go_in()
