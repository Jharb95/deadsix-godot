class_name BagScreen
extends Control
## What you're carrying, and next to it what you're looking into: a container in the city, a body, or your
## stash at home. The other side is a BagScreen.OtherSide; this screen only moves things.

signal closed

## The other half of the screen. A container in a raid answers a moment later, because the host decides.
class OtherSide extends RefCounted:
	func title() -> String: return ""
	func size() -> int: return 0
	func list() -> Array: return []
	## n of stack i, to that place in the kit ("" = wherever there's room)
	func take(_i: int, _n: int, _where: String, _slot: int) -> void: pass
	func give(_s: Dictionary, _at: int) -> void: pass
	func shift(_from: int, _to: int, _n: int) -> void: pass
	func drop(_s: Dictionary) -> void: pass


class NoSide extends OtherSide:
	var game: Node
	func _init(g: Node) -> void: game = g
	func drop(s: Dictionary) -> void: game.drop(s)


class BoxSide extends OtherSide:
	var game: Node
	var box: LootBox
	func _init(g: Node, b: LootBox) -> void:
		game = g
		box = b
	func title() -> String: return box.title
	func size() -> int: return maxi(12, ceili(box.stacks.size() / 6.0) * 6)
	func list() -> Array: return box.stacks
	func take(i: int, n: int, where: String, slot: int) -> void: game.take(box, i, n, where, slot)
	func give(s: Dictionary, _at: int) -> void: game.give(box, s)
	func drop(s: Dictionary) -> void: game.drop(s)


class StashSide extends OtherSide:
	var kit: Kit
	func _init(k: Kit) -> void: kit = k
	func title() -> String: return "Your stash"
	func size() -> int: return Profile.STASH
	func list() -> Array: return Profile.stash
	func take(i: int, n: int, where: String, slot: int) -> void:
		var s: Dictionary = Profile.stash[i].duplicate()
		s["n"] = mini(n, s["n"])
		Profile.stash[i]["n"] -= s["n"]
		if Profile.stash[i]["n"] <= 0:
			Profile.stash[i] = null
		if where == "" and Kit.place_for(s["id"]) != "" and kit.worn[Kit.place_for(s["id"])] == null:
			where = Kit.place_for(s["id"])
		if where != "" and kit.at(where, slot) == null and kit.fits(where, s):
			kit.put(where, slot, s)
			return
		s["n"] = kit.add(s)
		if s["n"] > 0:
			Profile.store(s)
	func give(s: Dictionary, at: int) -> void:
		if at >= 0 and Profile.stash[at] == null:
			Profile.stash[at] = s
			return
		var left := Profile.store(s)
		if left > 0:                        # the stash is full: keep it
			s["n"] = left
			kit.add(s)
	func shift(from: int, to: int, n: int) -> void:
		var a: Dictionary = Profile.stash[from]
		var b: Variant = Profile.stash[to]
		if b and b["id"] == a["id"] and Items.most(a["id"]) > 1:
			var by := mini(mini(n, a["n"]), Items.most(a["id"]) - int(b["n"]))
			b["n"] += by
			a["n"] -= by
			if a["n"] <= 0:
				Profile.stash[from] = null
		elif b == null and n < int(a["n"]):
			Profile.stash[to] = a.duplicate()
			Profile.stash[to]["n"] = n
			a["n"] -= n
		else:
			Profile.stash[to] = a
			Profile.stash[from] = b


var kit: Kit
var side: OtherSide
var keep_a_gun := false          # in the city you can't put your last gun away
var use: Callable                # right click on something to heal with, when nothing is open next to it
var search_first := false        # things on the other side turn up one after the other

var _slots: Array[ItemSlot] = []
var _others: Array[ItemSlot] = []
var _pack_box: GridContainer
var _other_box: GridContainer
var _pack_title: Label
var _other_title: Label
var _about: Label
var _name: Label
var _worth: Label
var _shown := 0.0
var _made_for := -1


func _init(p_kit: Kit, p_side: OtherSide) -> void:
	kit = p_kit
	side = p_side


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_STOP
	var dim := ColorRect.new()
	dim.color = Color(0, 0, 0, 0.45)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	dim.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(dim)
	var middle := CenterContainer.new()
	middle.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	middle.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(middle)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 18)
	row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	middle.add_child(row)
	# ---- you
	var mine := _panel(row)
	var top := HBoxContainer.new()
	mine.add_child(top)
	var t := UI.label(top, "YOU", 28, Color.WHITE, UI.bold())
	t.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_worth = UI.label(top, "", 20, UI.GOLD, UI.bold())
	var guns := HBoxContainer.new()
	guns.add_theme_constant_override("separation", 6)
	mine.add_child(guns)
	_slot(guns, "primary", 0, 3.0, "GUN")
	_slot(guns, "sidearm", 0, 1.0, "PISTOL")
	_slot(guns, "vest", 0, 1.0, "ARMOR")
	_slot(guns, "bag", 0, 1.0, "BACKPACK")
	UI.heading(mine, "Pockets")
	var pockets := _grid(mine)
	for i in Kit.POCKETS:
		_slot(pockets, "pockets", i)
	_pack_title = UI.heading(mine, "Backpack")
	_pack_box = _grid(mine)
	_name = UI.label(mine, " ", 20, Color.WHITE, UI.bold())
	_about = UI.label(mine, " ", 16, UI.DIM)
	_about.custom_minimum_size.y = 24
	# ---- the other side
	if side.size() > 0:
		var theirs := _panel(row)
		_other_title = UI.label(theirs, "", 28, Color.WHITE, UI.bold())
		var hold: Node = theirs
		if side.size() > 36:
			var scroll := ScrollContainer.new()
			scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
			scroll.custom_minimum_size = Vector2(6 * 80 + 12, 520)
			theirs.add_child(scroll)
			hold = scroll
		_other_box = _grid(hold)
		if side is BoxSide:
			var all := UI.button(theirs, "Take all  [F]", take_all, UI.PLAY)
			all.focus_mode = Control.FOCUS_NONE
	kit.changed.connect(refresh)
	refresh()


func _panel(row: Node) -> VBoxContainer:
	var p := PanelContainer.new()
	p.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(p)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 8)
	p.add_child(v)
	return v


func _grid(parent: Node) -> GridContainer:
	var g := GridContainer.new()
	g.columns = 6
	g.add_theme_constant_override("h_separation", 6)
	g.add_theme_constant_override("v_separation", 6)
	parent.add_child(g)
	return g


func _slot(parent: Node, where: String, i := 0, wide := 1.0, hint := "") -> ItemSlot:
	var s := ItemSlot.new(where, i, wide, hint)
	parent.add_child(s)
	s.moved.connect(move)
	s.quick.connect(quick)
	s.pointed.connect(_tell_about)
	s.thrown.connect(_throw)
	(_others if where == "other" else _slots).append(s)
	return s


func refresh() -> void:
	if not is_inside_tree():
		return
	if _made_for != kit.pack.size():
		_made_for = kit.pack.size()
		for old in _pack_box.get_children():
			_slots.erase(old)
			_pack_box.remove_child(old)
			old.queue_free()
		for i in kit.pack.size():
			_slot(_pack_box, "pack", i)
		_pack_title.text = "BACKPACK" if _made_for > 0 else "NO BACKPACK: ONLY YOUR POCKETS"
	for s in _slots:
		s.show_stack(kit.at(s.where, s.index))
	_worth.text = "$%s" % commas(Items.total(kit.everything()))
	if _other_box == null:
		return
	_other_title.text = side.title().to_upper()
	while _others.size() < side.size():
		_slot(_other_box, "other", _others.size())
	var list := side.list()
	for i in _others.size():
		_others[i].unseen = search_first and i < list.size() and _shown < (i + 1) * LootBox.REVEAL
		_others[i].show_stack(list[i] if i < list.size() else null)


func _process(delta: float) -> void:
	if search_first and side.list().size() > 0:
		var before := int(_shown / LootBox.REVEAL)
		_shown += delta
		var now := int(_shown / LootBox.REVEAL)
		if now != before and before < side.list().size():
			Sfx.play("ui_hover", -8.0)
			refresh()


static func commas(n: int) -> String:
	var s := str(absi(n))
	var out := ""
	while s.length() > 3:
		out = "," + s.right(3) + out
		s = s.left(-3)
	return ("-" if n < 0 else "") + s + out


func _tell_about(s: ItemSlot) -> void:
	if s == null or s.stack == null or s.unseen:
		_name.text = " "
		_about.text = "Drag to move  ·  Right click: other side  ·  Shift: half"
		return
	var id: String = s.stack["id"]
	_name.text = "%s   $%s" % [Items.title(id), commas(Items.worth(s.stack))]
	_about.text = about(s.stack)


static func about(s: Dictionary) -> String:
	var id: String = s["id"]
	match Items.kind(id):
		"gun": return "Uses %s ammo. %d in the magazine" % [Items.title(Items.AMMO_OF[id]), int(s.get("mag", 0))]
		"ammo":
			var fits := Items.AMMO_OF.keys().filter(func(g): return Items.AMMO_OF[g] == id).map(func(g): return Items.title(g))
			return "For " + ", ".join(fits)
		"heal": return "Gives back %d health. Press H to use it" % int(Items.LIST[id]["heal"])
		"plate": return "Press G to put it in your armor"
		"vest": return "%d of %d armor left. Holds %d plates" % [int(s.get("armor", 0)), int(Player.MAX_ARMOR), Player.VEST_PLATES]
		"bag": return "%d more places to put things" % int(Items.LIST[id]["slots"])
		"valuable": return "Get it out of the city and sell it"
		"food": return "Sell it for now"
	return "Sell it, or keep it for building later"


# ---------------------------------------------------------------- moving things
func _no(why: String) -> void:
	Sfx.play("deny", -10.0)
	_name.text = why


func _last_gun(a: ItemSlot) -> bool:
	return keep_a_gun and ((a.where == "primary" and kit.worn["sidearm"] == null) or (a.where == "sidearm" and kit.worn["primary"] == null))


func move(a: ItemSlot, b: ItemSlot, n: int) -> void:
	if a.stack == null or a.unseen or b.unseen:
		return
	Sfx.play("rustle", -14.0, randf_range(0.95, 1.1))
	if a.where == "other":
		if b.where == "other":
			if side is StashSide:
				side.shift(a.index, b.index, n)
				refresh()
			return
		if not Kit.WORN.has(b.where) or kit.fits(b.where, a.stack):
			side.take(a.index, n, b.where, b.index)
			refresh()
		else:
			_no("That doesn't go there")
		return
	var s: Dictionary = a.stack
	n = clampi(n, 1, s["n"])
	if b.where == "other":
		_give_away(a, n, b.index)
		return
	var t: Variant = kit.at(b.where, b.index)
	if t and t["id"] == s["id"] and Items.most(s["id"]) > 1:       # on top of the same thing
		var by := mini(n, Items.most(s["id"]) - int(t["n"]))
		t["n"] += by
		s["n"] -= by
		kit.put(a.where, a.index, s if s["n"] > 0 else null)
		return
	if t == null and n < int(s["n"]):                              # part of a stack
		var part := s.duplicate()
		part["n"] = n
		s["n"] -= n
		kit.put(b.where, b.index, part)
		return
	if not kit.fits(b.where, s) or (t and not kit.fits(a.where, t)):
		_no("That doesn't go there" if a.where != "bag" else "Empty your backpack first")
		return
	if t == null and (a.where == "bag" and b.where == "pack" or not kit.fits(a.where, null)):
		_no("Empty your backpack first")
		return
	if t == null and _last_gun(a):
		_no("You need one gun in your hands")
		return
	# both slots change, but whoever listens should only see the end of it
	kit.set_block_signals(true)
	if b.where == "bag":
		kit.put(a.where, a.index, t)
		kit.put(b.where, b.index, s)
	else:
		kit.put(b.where, b.index, s)
		kit.put(a.where, a.index, t)
	kit.set_block_signals(false)
	kit.changed.emit()


func _give_away(a: ItemSlot, n: int, at: int) -> void:
	if a.where == "bag" and not kit.fits("bag", null):
		_no("Empty your backpack first")
		return
	if _last_gun(a):
		_no("You need one gun in your hands")
		return
	var s: Dictionary = a.stack
	var part := s.duplicate()
	part["n"] = clampi(n, 1, s["n"])
	s["n"] -= part["n"]
	kit.put(a.where, a.index, s if s["n"] > 0 else null)
	side.give(part, at)
	refresh()


## Right click: across to the other side. With nothing open: use it, or wear it.
func quick(a: ItemSlot) -> void:
	if a.stack == null or a.unseen:
		return
	Sfx.play("rustle", -14.0, randf_range(0.95, 1.1))
	if a.where == "other":
		side.take(a.index, a.stack["n"], "", 0)
		refresh()
		return
	if side.size() > 0:
		_give_away(a, a.stack["n"], -1)
		return
	var id: String = a.stack["id"]
	if Items.kind(id) == "heal" and use.is_valid():
		closed.emit()
		use.call(id)
		return
	var worn := Kit.place_for(id)
	if worn != "" and a.where != worn:
		for s in _slots:
			if s.where == worn:
				move(a, s, 1)


func _throw(a: ItemSlot, n: int) -> void:
	if side is StashSide or a.where == "other" or a.stack == null:
		return
	if (a.where == "bag" and not kit.fits("bag", null)) or _last_gun(a):
		_no("You need one gun in your hands" if a.where != "bag" else "Empty your backpack first")
		return
	var part: Dictionary = a.stack.duplicate()
	part["n"] = clampi(n, 1, a.stack["n"])
	a.stack["n"] -= part["n"]
	kit.put(a.where, a.index, a.stack if a.stack["n"] > 0 else null)
	side.drop(part)


func take_all() -> void:
	var list := side.list()
	# the most valuable first, in case it doesn't all fit. Indexes shift as things leave, so by id
	var order := list.filter(func(s): return s != null)
	order.sort_custom(func(a, b): return Items.worth(a) > Items.worth(b))
	if side is BoxSide and not (side as BoxSide).game.is_host:
		# asking the host: last ones first, so that the numbers stay right
		for i in range(list.size() - 1, -1, -1):
			side.take(i, list[i]["n"], "", 0)
		return
	for s in order:
		var i := list.find(s)
		if i >= 0:
			side.take(i, s["n"], "", 0)
	refresh()


func _unhandled_key_input(event: InputEvent) -> void:
	if side is BoxSide and event is InputEventKey and event.pressed and event.physical_keycode == KEY_F:
		_shown = 999.0
		take_all()
		get_viewport().set_input_as_handled()
