class_name Kit
extends RefCounted
## What you carry: worn things (one slot each), four pockets, and a backpack.
## The same class is what you pack at home and what you walk around with in the city.

signal changed

const WORN := ["primary", "sidearm", "vest", "bag"]
const POCKETS := 4
const FREE_PISTOL := "jericho"      # you never leave home without at least this

var worn := {"primary": null, "sidearm": null, "vest": null, "bag": null}
var pockets: Array = []
var pack: Array = []


func _init() -> void:
	pockets.resize(POCKETS)


func pack_size() -> int:
	return int(Items.LIST[worn["bag"]["id"]]["slots"]) if worn["bag"] else 0


## Which worn slot this belongs in, or "".
static func place_for(id: String) -> String:
	match Items.kind(id):
		"gun": return "sidearm" if WeaponData.one_handed(id) else "primary"
		"vest": return "vest"
		"bag": return "bag"
	return ""


## Puts a stack away: on top of the same things first, then in free slots. Returns how many didn't fit.
func add(s: Dictionary) -> int:
	var id: String = s["id"]
	var left: int = s["n"]
	for list: Array in [pockets, pack]:
		for have in list:
			if left > 0 and have and have["id"] == id and not have.has("mag") and not have.has("armor"):
				var by := mini(left, Items.most(id) - int(have["n"]))
				have["n"] += by
				left -= by
	# small things you need quickly go in the pockets, the rest in the bag
	var quick := Items.kind(id) in ["ammo", "heal", "plate"]
	for list: Array in ([pockets, pack] if quick else [pack, pockets]):
		for i in list.size():
			if left > 0 and list[i] == null:
				var part := s.duplicate()
				part["n"] = mini(left, Items.most(id))
				list[i] = part
				left -= part["n"]
	changed.emit()
	return left


func count(id: String) -> int:
	var n := 0
	for s in pockets + pack:
		if s and s["id"] == id:
			n += s["n"]
	return n


## Uses up n of something. Returns how many there really were.
func take(id: String, n: int) -> int:
	var left := n
	for list: Array in [pockets, pack]:
		for i in range(list.size() - 1, -1, -1):
			if left > 0 and list[i] and list[i]["id"] == id:
				var by := mini(left, list[i]["n"])
				list[i]["n"] -= by
				left -= by
				if list[i]["n"] <= 0:
					list[i] = null
	if left < n:
		changed.emit()
	return n - left


## The slots by name: a worn one, "pockets" or "pack" with a number.
func at(where: String, i := 0) -> Variant:
	if worn.has(where):
		return worn[where]
	var list: Array = pockets if where == "pockets" else pack
	return list[i] if i < list.size() else null


func put(where: String, i: int, s: Variant) -> void:
	if worn.has(where):
		worn[where] = s
		if where == "bag":
			_fit_pack()
	else:
		(pockets if where == "pockets" else pack)[i] = s
	changed.emit()


## May this go in that slot?
func fits(where: String, s: Variant) -> bool:
	if s == null:
		return where != "bag" or pack.all(func(p): return p == null)
	if worn.has(where):
		if place_for(s["id"]) != where:
			return false
		return where != "bag" or pack.filter(func(p): return p != null).size() <= int(Items.LIST[s["id"]]["slots"])
	return true


## The backpack changed size: move what's in it together. fits() made sure there's room.
func _fit_pack() -> void:
	var size := pack_size()
	if pack.size() > size:
		pack = pack.filter(func(p): return p != null)
	pack.resize(size)


func everything() -> Array:
	var out := []
	for w in WORN:
		if worn[w]:
			out.append(worn[w])
	for s in pockets + pack:
		if s:
			out.append(s)
	return out


func loot() -> Array:
	return (pockets + pack).filter(func(s): return s != null)


func clear() -> void:
	for w in WORN:
		worn[w] = null
	pockets.fill(null)
	pack.clear()
	changed.emit()


## An arrest: the bag is emptied, and anything stolen comes out of your pockets.
## You keep what you wear, and the ammo, plates and bandages in your pockets.
func confiscate() -> Array:
	var gone := pack.filter(func(s): return s != null)
	pack.fill(null)
	for i in pockets.size():
		if pockets[i] and not Items.kind(pockets[i]["id"]) in ["ammo", "heal", "plate"]:
			gone.append(pockets[i])
			pockets[i] = null
	changed.emit()
	return gone


# ---------------------------------------------------------------- saving
func to_dict() -> Dictionary:
	return {"worn": worn.duplicate(true), "pockets": pockets.duplicate(true), "pack": pack.duplicate(true)}


static func from_dict(raw: Variant) -> Kit:
	var k := Kit.new()
	if not raw is Dictionary:
		return k
	var w: Variant = raw.get("worn")
	if w is Dictionary:
		for slot in WORN:
			var s: Variant = Items.check(w.get(slot))
			if s and place_for(s["id"]) == slot:
				k.worn[slot] = s
	k.pockets = Items.check_all(raw.get("pockets"), POCKETS)
	k.pack = Items.check_all(raw.get("pack"), k.pack_size())
	return k


## The gear the police hand out. It isn't yours.
static func police() -> Kit:
	var k := Kit.new()
	k.worn["primary"] = Items.loaded("m4")
	k.worn["sidearm"] = Items.loaded("glock")
	k.worn["vest"] = {"id": "vest", "n": 1, "armor": 100.0}
	k.pockets = [Items.stack("ammo_556", 90), Items.stack("ammo_9mm", 60), Items.stack("bandage", 3), Items.stack("plate", 2)]
	return k
