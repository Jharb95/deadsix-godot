class_name ShopScreen
extends Control
## The trader: buy on the left, sell what's in your stash on the right.

signal closed

const KINDS := [["Guns", ["gun"]], ["Ammo", ["ammo"]], ["Armor and medicine", ["vest", "plate", "heal", "bag"]]]
const PACKS := {"ammo_9mm": 60, "ammo_556": 30, "ammo_762": 30, "ammo_12g": 20, "ammo_50": 10}      # how many you buy at once

var _tab := 0
var _shelf: GridContainer
var _mine: GridContainer
var _cash: Label
var _about: Label
var _all: Button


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
	c.add_child(p)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	p.add_child(v)
	var top := HBoxContainer.new()
	v.add_child(top)
	UI.title(top, "TRADER").get_parent().size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_cash = UI.label(top, "", 34, UI.GOLD, UI.bold())
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 20)
	v.add_child(row)
	var buy := UI.card(row)
	UI.heading(buy, "Buy")
	UI.choose(buy, KINDS.map(func(k): return [k[0], Color(0.72, 0.46, 0.08)]), 0, func(i):
		_tab = i
		refresh())
	_shelf = _list(buy, 3, 560)
	var sell := UI.card(row)
	UI.heading(sell, "Sell: click what you want to get rid of")
	_mine = _list(sell, 6, 500)
	var under := HBoxContainer.new()
	under.add_theme_constant_override("separation", 12)
	v.add_child(under)
	_about = UI.label(under, " ", 18, UI.DIM)
	_about.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_all = UI.button(under, "", _sell_valuables, UI.PLAY)
	UI.button(under, "Close", func(): closed.emit())
	refresh()


func _list(parent: Node, columns: int, wide: float) -> GridContainer:
	var s := ScrollContainer.new()
	s.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	s.custom_minimum_size = Vector2(wide, 470)
	parent.add_child(s)
	var g := GridContainer.new()
	g.columns = columns
	g.add_theme_constant_override("h_separation", 6)
	g.add_theme_constant_override("v_separation", 6)
	s.add_child(g)
	return g


## [item, how many at once] on the shelf now.
func _for_sale() -> Array:
	var ids: Array = WeaponData.WEAPONS.keys() + Items.LIST.keys()
	ids = ids.filter(func(id): return Items.kind(id) in KINDS[_tab][1])
	ids.sort_custom(func(a, b): return Items.value(a) < Items.value(b))
	return ids.map(func(id): return [id, PACKS.get(id, 1)])


func refresh() -> void:
	_cash.text = "$%s" % BagScreen.commas(Profile.cash)
	for g in [_shelf, _mine]:
		for old in g.get_children():
			g.remove_child(old)
			old.queue_free()
	for e in _for_sale():
		_shelf.add_child(_offer(e[0], e[1]))
	for i in Profile.stash.size():
		var s: Variant = Profile.stash[i]
		if s == null:
			continue
		var b := _tile(s, Vector2(ItemSlot.SIZE, ItemSlot.SIZE + 20), "$%s" % BagScreen.commas(Items.worth(s)))
		b.pressed.connect(_sell.bind(i))
		b.mouse_entered.connect(func(): _about.text = "%s: %s" % [Items.title(s["id"]), BagScreen.about(s)])
		_mine.add_child(b)
	var total := 0
	for s in Profile.stash:
		if s and Items.kind(s["id"]) == "valuable":
			total += Items.worth(s)
	_all.text = "Sell all valuables  $%s" % BagScreen.commas(total)
	_all.disabled = total == 0


func _offer(id: String, n: int) -> Button:
	var cost := Items.price(id) * n
	var s := Items.loaded(id) if Items.is_gun(id) else Items.stack(id, n)
	if Items.kind(id) == "vest":
		s["armor"] = 0.0
	var b := _tile(s, Vector2(180, 116), "%s   $%s" % [Items.title(id), BagScreen.commas(cost)], cost <= Profile.cash)
	b.pressed.connect(buy.bind(id, n))
	b.mouse_entered.connect(func(): _about.text = "%s: %s" % [Items.title(id), BagScreen.about(s) if Items.kind(id) != "vest" else "comes empty and holds %d plates" % Player.VEST_PLATES])
	return b


func _tile(s: Dictionary, size: Vector2, text: String, can := true) -> Button:
	var b := Button.new()
	b.custom_minimum_size = size
	b.focus_mode = Control.FOCUS_NONE
	var pic := Control.new()
	pic.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pic.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	var show := s.duplicate()
	if Items.is_gun(s["id"]):
		show.erase("mag")
	pic.draw.connect(func():
		ItemSlot.draw_stack(pic, show, Rect2(0, 0, size.x, size.y - 22), 1.0 if can else 0.35)
		pic.draw_string(UI.bold(), Vector2(2, size.y - 8), text, HORIZONTAL_ALIGNMENT_CENTER, size.x - 4, 15, UI.GOLD if can else Color(1, 0.45, 0.4, 0.8)))
	b.add_child(pic)
	return b


func buy(id: String, n: int) -> void:
	var cost := Items.price(id) * n
	if Profile.cash < cost:
		_say("You can't afford that")
		return
	var s := Items.loaded(id) if Items.is_gun(id) else Items.stack(id, n)
	var left := Profile.store(s)
	if left > 0:
		if left < n:                    # part of it fit: take it back out, all or nothing
			_take_back(id, n - left)
		_say("Your stash is full. Sell something first")
		return
	Profile.cash -= cost
	Profile.save()
	Sfx.play("buy", -6.0)
	refresh()
	_about.text = "%s is in your stash" % Items.title(id)


func _take_back(id: String, n: int) -> void:
	for i in range(Profile.stash.size() - 1, -1, -1):
		var s: Variant = Profile.stash[i]
		if n > 0 and s and s["id"] == id:
			var by := mini(n, s["n"])
			s["n"] -= by
			n -= by
			if s["n"] <= 0:
				Profile.stash[i] = null


func _sell(i: int) -> void:
	var s: Variant = Profile.stash[i]
	if s == null:
		return
	Profile.cash += Items.worth(s)
	Profile.stash[i] = null
	Profile.save()
	Sfx.play("buy", -8.0, 1.15)
	refresh()


func _sell_valuables() -> void:
	for i in Profile.stash.size():
		var s: Variant = Profile.stash[i]
		if s and Items.kind(s["id"]) == "valuable":
			Profile.cash += Items.worth(s)
			Profile.stash[i] = null
	Profile.save()
	Sfx.play("buy", -6.0)
	refresh()


func _say(text: String) -> void:
	_about.text = text
	Sfx.play("deny", -8.0)
