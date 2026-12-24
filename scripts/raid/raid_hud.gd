class_name RaidHud
extends PvpHud
## The screen in a raid: the clock, the ways out, what you're busy with, your bag (Tab), the map (M),
## body cam footage (B), a cop telling you to stop, and how it all ended.

const POLICE := Color(0.45, 0.65, 1.0)

var bag: BagScreen
var cam: BodyCam

var raid: RaidGame:
	get: return game as RaidGame

var _root: Control
var _wanted: Label
var _ways: VBoxContainer
var _job: PanelContainer
var _job_text: Label
var _job_bar: ProgressBar
var _loot: Label
var _heal: Label
var _order: PanelContainer
var _order_t := 0.0
var _order_bar: ProgressBar
var _tip: Label
var _map: CityMap
var _result: Control
var _help: Control
var _ask: Control


func _ready() -> void:
	layer = 6
	process_mode = Node.PROCESS_MODE_ALWAYS
	_bold = UI.bold()
	_root = Control.new()
	_root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.theme = load("res://ui/theme.tres")
	add_child(_root)
	_clock = _text("", 34, Color.WHITE)
	_clock.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_root.add_child(_clock)
	UI.place(_clock, 0.5, 0.0, -100, 14, 200, 46)
	_wanted = _text("", 22, Color(1, 0.4, 0.3))
	_wanted.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_root.add_child(_wanted)
	UI.place(_wanted, 0.5, 0.0, -200, 58, 400, 30)
	_ways = VBoxContainer.new()
	_ways.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ways.add_theme_constant_override("separation", 0)
	_root.add_child(_ways)
	UI.place(_ways, 0.0, 0.0, 40, 64, 500, 160)
	_feed = VBoxContainer.new()
	_feed.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.add_child(_feed)
	UI.place(_feed, 1.0, 0.0, -540, 290, 516, 200)
	_code = _text("", 22, HUD.GOLD)
	_root.add_child(_code)
	UI.place(_code, 0.0, 0.0, 40, 24, 700, 34)
	_loot = _text("", 24, HUD.GOLD)
	_root.add_child(_loot)
	UI.place(_loot, 0.0, 1.0, 40, -130, 400, 34)
	_heal = _text("", 18, Color(0.6, 0.95, 0.68))
	_root.add_child(_heal)
	UI.place(_heal, 0.0, 1.0, 40, -96, 500, 28)
	_tip = _text("", 18, Color(1, 1, 1, 0.75))
	_tip.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	_root.add_child(_tip)
	UI.place(_tip, 1.0, 1.0, -760, -50, 700, 28)
	# what you're busy with
	_job = _panel(_root, Color(0.04, 0.05, 0.07, 0.8))
	UI.place(_job, 0.5, 0.5, -170, 110, 340, 64)
	var jv := VBoxContainer.new()
	_job.add_child(jv)
	_job_text = _text("", 22, Color.WHITE)
	_job_text.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	jv.add_child(_job_text)
	_job_bar = _bar(jv, UI.GOLD)
	_job.visible = false
	# a cop wants you to stop
	_order = _panel(_root, Color(0.06, 0.12, 0.30, 0.92))
	UI.place(_order, 0.5, 0.0, -330, 230, 660, 150)
	(_order.get_theme_stylebox("panel") as StyleBoxFlat).set_content_margin_all(16)
	var ov := VBoxContainer.new()
	_order.add_child(ov)
	for l in [["POLICE! HANDS UP!", 44, Color.WHITE], ["Press X to surrender. You lose the loot, but keep your guns and armor.", 20, Color(0.8, 0.88, 1.0)]]:
		var o := _text(l[0], l[1], l[2])
		o.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		ov.add_child(o)
	_order_bar = _bar(ov, Color(1, 0.35, 0.25))
	_order.visible = false
	cam = BodyCam.new()
	cam.game = game
	_root.add_child(cam)
	UI.place(cam, 1.0, 1.0, -BodyCam.SIZE.x - 40, -BodyCam.SIZE.y - 210, BodyCam.SIZE.x + 12, BodyCam.SIZE.y + 12)
	if game.online and game.is_host:
		show_code()


func _bar(parent: Node, color: Color) -> ProgressBar:
	var b := ProgressBar.new()
	b.show_percentage = false
	b.max_value = 1.0
	b.step = 0.001
	b.custom_minimum_size.y = 8
	for part in [["background", Color(1, 1, 1, 0.15)], ["fill", color]]:
		var sb := StyleBoxFlat.new()
		sb.bg_color = part[1]
		sb.set_corner_radius_all(4)
		b.add_theme_stylebox_override(part[0], sb)
	parent.add_child(b)
	return b


func refresh() -> void:
	pass                                # no scoreboard in a raid


func add_kill(by: PvpGame.Fighter, who: PvpGame.Fighter, gun: String, head: bool) -> void:
	var row := _feed_row()
	row.add_child(_text(by.name, 20, game.team_color(by.team).lightened(0.15)))
	var with: String = "Knife" if gun == "knife" else WeaponData.get_stats(gun)["name"]
	row.add_child(_text(with + (" · headshot" if head else ""), 17, Color(1, 1, 1, 0.7)))
	row.add_child(_text(who.name, 20, game.team_color(who.team).lightened(0.15)))


# ---------------------------------------------------------------- the bag and the map
func bag_open() -> bool:
	return bag != null or _map != null or _help != null or _ask != null


## Closes whatever is on top. False if there was nothing.
func close_top() -> bool:
	if _ask:
		_ask.queue_free()
		_ask = null
	elif _help:
		_help.queue_free()
		_help = null
	elif bag:
		close_bag()
	elif _map:
		toggle_map()
	else:
		return false
	layer = 6
	return true


func _hands(free: bool) -> void:
	if raid._pause.visible:
		return
	raid.player.input_enabled = free and raid.how == ""
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED if free and raid.how == "" else Input.MOUSE_MODE_VISIBLE


func toggle_bag() -> void:
	if bag:
		close_bag()
	else:
		open_bag(null)


func open_bag(b: LootBox) -> void:
	close_bag()
	if _map:
		toggle_map()
	bag = BagScreen.new(raid.kit, BagScreen.BoxSide.new(raid, b) if b else BagScreen.NoSide.new(raid))
	bag.keep_a_gun = true
	bag.search_first = b != null and not b.has_meta("searched")
	bag.use = raid.heal
	bag.closed.connect(close_bag)
	_root.add_child(bag)
	if b:
		b.set_meta("searched", true)
	_hands(false)


func close_bag() -> void:
	if bag == null:
		return
	bag.queue_free()
	bag = null
	raid.looking_in = null
	_hands(true)


func kit_changed() -> void:
	pass                                # an open bag listens to the kit by itself


func box_changed(b: LootBox) -> void:
	if bag and raid.looking_in == b:
		bag.refresh()


func toggle_map() -> void:
	if _map:
		_map.queue_free()
		_map = null
		_hands(true)
		return
	if raid.minimap == null:
		return
	close_bag()
	_map = CityMap.new()
	_map.game = raid
	_root.add_child(_map)
	UI.place(_map, 0.5, 0.5, -CityMap.SIDE / 2 - 20, -CityMap.SIDE / 2 - 40)
	raid.player.input_enabled = false


# ---------------------------------------------------------------- body cam, orders
func new_footage() -> void:
	cam.stop()
	if raid.route.is_empty():
		return
	Sfx.play("power_drop", -12.0, 1.4)
	var mates: int = raid.route["list"].size() - 1
	add_line("Body cam: %s came this way.%s" % [raid.route["list"][0][0], "" if mates == 0 else " %d more in the squad" % mates])


func toggle_footage() -> void:
	if cam.playing():
		cam.stop()
	elif not raid.route.is_empty():
		cam.play(raid.route["list"])


func show_order(secs: float) -> void:
	_order_t = secs


# ---------------------------------------------------------------- per frame
func _process(delta: float) -> void:
	var secs := ceili(raid.time_left)
	_clock.text = "%d:%02d" % [secs / 60, secs % 60] if raid.running else ""
	_clock.add_theme_color_override("font_color", Color(1, 0.4, 0.3) if secs <= 60 else Color.WHITE)
	_code_t -= delta
	var inside: bool = raid.me != null and raid.me.alive and raid.how == ""
	_code.text = _code_text() if _code_t > 0.0 or raid._pause.visible else ""
	for c: Control in [_wanted, _ways, _loot, _heal, _tip]:
		c.visible = inside
	_job.visible = false
	_order_t -= delta
	_order.visible = inside and _order_t > 0.0 and not raid.player.hands_up
	_order_bar.value = _order_t / RaidBot.ORDER_TIME
	if not inside:
		return
	if raid.cop:
		_wanted.text = "ON DUTY"
		_wanted.add_theme_color_override("font_color", POLICE)
	else:
		var on := raid.me.flags & RaidGame.WANTED != 0
		_wanted.text = "WANTED" if on else "Not wanted"
		_wanted.add_theme_color_override("font_color", Color(1, 0.4, 0.3) if on else Color(1, 1, 1, 0.5))
	_show_ways()
	_loot.text = "Pay  $%s" % BagScreen.commas(raid.pay) if raid.cop else "Carrying  $%s" % BagScreen.commas(Items.total(raid.kit.everything()))
	var h := raid.best_heal()
	_heal.text = "[H] %s  ×%d" % [Items.title(h), raid.kit.count(h)] if h != "" and raid.player.health < Player.MAX_HEALTH - 1.0 else ""
	var tips := ["[Tab] Bag", "[M] Map"]
	if raid.cop:
		tips.append("[X] Order to stop")
	elif raid.me.flags & RaidGame.WANTED:
		tips.append("[X] Hands up")
	if not raid.route.is_empty():
		tips.append("[B] Body cam  %d" % ceili(raid.route["left"]))
	_tip.text = "     ".join(tips)
	if raid.leaving > 0.0:
		_busy("Leaving the city   %d" % ceili(ExitZone.HOLD - raid.leaving), raid.leaving / ExitZone.HOLD)
	elif not raid.action.is_empty():
		_busy(raid.action["text"], raid.action["t"] / raid.action["time"])


func _busy(text: String, k: float) -> void:
	_job.visible = true
	_job_text.text = text
	_job_bar.value = k


func _show_ways() -> void:
	while _ways.get_child_count() < raid.exits.size():
		_ways.add_child(_text("", 20, ExitZone.GREEN.lightened(0.25)))
	var here := raid.player.global_position
	var yaw := raid.player.global_rotation.y
	for i in raid.exits.size():
		var e := raid.exits[i]
		var d := e.global_position - here
		# which way to turn: straight ahead, left, right or behind
		var a := wrapf(atan2(d.x, -d.z) + yaw, -PI, PI)
		var way: String = ["↑", "↗", "→", "↘", "↓", "↙", "←", "↖"][posmod(int(round(a / (PI / 4))), 8)]
		(_ways.get_child(i) as Label).text = "%s  %s  %d m" % [way, e.title, int(Vector2(d.x, d.z).length())]


# ---------------------------------------------------------------- the end, help and questions
func _sheet(wide: float, dark := 0.72) -> Array:
	var all := Control.new()
	all.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_root.add_child(all)
	var dim := ColorRect.new()
	dim.color = Color(0.01, 0.015, 0.02, dark)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	all.add_child(dim)
	var c := CenterContainer.new()
	c.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	all.add_child(c)
	var p := PanelContainer.new()
	p.custom_minimum_size.x = wide
	c.add_child(p)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	p.add_child(v)
	return [all, v]


func ask(title: String, text: String, yes: String, then: Callable) -> void:
	if _ask:
		_ask.queue_free()
	layer = 12                          # above the pause menu
	var s := _sheet(620)
	_ask = s[0]
	UI.title(s[1], title)
	UI.note(s[1], text)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	s[1].add_child(row)
	UI.button(row, yes, func():
		_close_ask()
		then.call(), UI.RED)
	UI.button(row, "Stay", _close_ask, UI.PLAY).grab_focus()


func _close_ask() -> void:
	if _ask:
		_ask.queue_free()
	_ask = null
	layer = 6


func show_help() -> void:
	if _help:
		return
	layer = 12
	_help = help_sheet(_root, func():
		_help.queue_free()
		_help = null
		layer = 6)


static func help_sheet(parent: Control, done: Callable) -> Control:
	var all := Control.new()
	all.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	parent.add_child(all)
	var dim := ColorRect.new()
	dim.color = Color(0.01, 0.015, 0.02, 0.72)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	all.add_child(dim)
	var c := CenterContainer.new()
	c.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	all.add_child(c)
	var p := PanelContainer.new()
	c.add_child(p)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 10)
	p.add_child(v)
	UI.title(v, "HOW IT WORKS")
	for line in [["Go in", "Pack at home, then go into the city with your squad of three. Everybody else in there is after the same loot."],
			["Loot", "Search containers and bodies with E. Tab opens your bag, and M the map."],
			["Get out", "Stand in the ring at a green smoke exit for %d seconds. Then everything you carry is yours: use it, or sell it." % int(ExitZone.HOLD)],
			["Die", "Everything you're carrying is gone, and somebody else can take it from your body."],
			["The police", "Rob something or shoot somebody and you're wanted. When a cop tells you to stop, press X for hands up. You lose the loot, but keep your guns, armor, backpack and pocket ammo."],
			["Body cam", "Kill somebody and the map shows the way they came and where their squad was. Press B to see it through their camera."],
			["Be a cop", "Choose it at the door. Press X to order wanted people to stop, then hold them up and arrest them with E. Arrests pay best."]]:
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 16)
		v.add_child(row)
		var h := UI.label(row, line[0], 22, UI.GOLD, UI.bold())
		h.custom_minimum_size.x = 130
		h.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
		UI.note(row, line[1], 700)
	UI.button(v, "Got it", done, UI.PLAY).grab_focus.call_deferred()
	return all


func show_result(found: int) -> void:
	cam.stop()
	raid._pause.visible = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	raid.hud.show_message("", "", 0.0)
	var words: Array = {
		"left": ["YOU GOT OUT", Color(0.45, 0.95, 0.55), "Through: %s. Everything you carried is yours." % raid.by_whom],
		"lost": ["RAID OVER", Color(0.45, 0.95, 0.55), "%s. You keep everything you carried." % raid.by_whom.trim_suffix(".")],
		"shift": ["SHIFT OVER", POLICE, "Good work, officer."],
		"arrested": ["ARRESTED", POLICE, "By %s. The loot is gone, but your guns, armor, backpack and pocket ammo are still yours." % raid.by_whom],
		"lockdown": ["LOCKED DOWN", POLICE, "Time ran out and the police arrested everybody. The loot is gone, but you keep your gear."],
		"died": ["KILLED" + (" BY " + raid.by_whom.to_upper() if raid.by_whom != "" else ""), HUD.RED.lightened(0.25), "Half of your shift's pay goes home." if raid.cop else "Everything you carried stays in the city."],
		"quit": ["YOU GAVE UP", HUD.RED.lightened(0.25), "Everything you carried stays in the city."],
	}[raid.how]
	var s := _sheet(760, 0.80)
	_result = s[0]
	var v: VBoxContainer = s[1]
	UI.title(v, words[0]).add_theme_color_override("font_color", words[1])
	UI.note(v, words[2], 700)
	if raid.cop:
		UI.label(v, "Pay   $%s" % BagScreen.commas(raid.pay), 30, UI.GOLD, UI.bold())
	elif raid.how in ["left", "lost"]:
		UI.label(v, "You came out $%s %s than you went in" % [BagScreen.commas(absi(found)), "richer" if found >= 0 else "poorer"], 26, UI.GOLD, UI.bold())
		_show_things(v, "What you carried out", raid.kit.loot())
	elif not raid.seized.is_empty():
		_show_things(v, "The police took $%s" % BagScreen.commas(Items.total(raid.seized)), raid.seized)
	UI.label(v, "Kills %d   ·   Time in the city %d min" % [raid.player.kills, int((raid.raid_time - raid.time_left) / 60.0)], 18, UI.DIM)
	if raid.others_inside():
		UI.note(v, "Your friends are still in the city. If you go home now the raid ends for them too, and they keep what they're carrying. You can wait here and watch.", 700)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 12)
	v.add_child(row)
	var b := UI.button(row, "Go home", raid.go_home, UI.PLAY)
	b.custom_minimum_size.x = 260
	b.grab_focus()
	if raid.online:
		UI.button(row, "Watch", func(): _result.modulate.a = 0.0 if _result.modulate.a > 0.5 else 1.0).tooltip_text = "Hides this. Click in the same place to bring it back"
	UI.appear(_result)


func _show_things(v: Node, title: String, list: Array) -> void:
	if list.is_empty():
		return
	UI.heading(v, title)
	var g := GridContainer.new()
	g.columns = 9
	g.add_theme_constant_override("h_separation", 6)
	g.add_theme_constant_override("v_separation", 6)
	v.add_child(g)
	for s in list.slice(0, 27):
		var slot := ItemSlot.new("show")
		slot.mouse_filter = Control.MOUSE_FILTER_IGNORE
		slot.show_stack(s)
		g.add_child(slot)
