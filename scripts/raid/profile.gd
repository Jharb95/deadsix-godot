class_name Profile
## What is yours between raids: money, the stash at the home base, and what you're wearing.
## Saved in user://home.json on this computer.
##
## "base" is empty for now. Base building, crafting and hunger get their own keys in there, so
## a save from today keeps working when they come.

const PATH := "user://home.json"
const VERSION := 1
const STASH := 60

static var cash := 2500
static var stash: Array = []
static var kit: Kit = null
static var base := {}
static var stats := {"raids": 0, "escaped": 0, "died": 0, "arrested": 0, "arrests": 0, "best": 0}
static var settings := {"role": "squad", "mates": true, "skill": 1}
static var note := ""               # something to tell you at the home base

static var _loaded := false


static func open() -> void:
	if _loaded:
		return
	_loaded = true
	var raw: Variant = null
	if FileAccess.file_exists(PATH):
		var json := JSON.new()
		if json.parse(FileAccess.get_file_as_string(PATH)) == OK:
			raw = json.data
		else:
			# don't write over a file that might still be saved by hand
			DirAccess.rename_absolute(PATH, PATH + ".broken")
	if not raw is Dictionary:
		_first_time()
		save()
		return
	cash = maxi(int(_num(raw, "cash", 0)), 0)
	stash = Items.check_all(raw.get("stash"), STASH)
	kit = Kit.from_dict(raw.get("kit"))
	if raw.get("base") is Dictionary:
		base = raw["base"]
	for what: Dictionary in [stats, settings]:
		var saved: Variant = raw.get("stats" if what == stats else "settings")
		if saved is Dictionary:
			for k in what:
				if typeof(saved.get(k)) == typeof(what[k]):
					what[k] = saved[k]
				elif saved.get(k) is float and what[k] is int:
					what[k] = int(saved[k])
	if raw.get("in_raid", false):
		note = "The game closed in the middle of a raid. You're back with what you brought in, without the loot."
		save()


static func _num(raw: Dictionary, key: String, other: float) -> float:
	var v: Variant = raw.get(key, other)
	return float(v) if (v is float or v is int) and is_finite(v) else other


static func _first_time() -> void:
	stash.resize(STASH)
	kit = Kit.new()
	kit.worn["primary"] = Items.loaded("mp5")
	kit.worn["sidearm"] = Items.loaded(Kit.FREE_PISTOL)
	kit.worn["vest"] = {"id": "vest", "n": 1, "armor": 50.0}
	kit.worn["bag"] = Items.stack("bag_small")
	kit.pack.resize(kit.pack_size())
	kit.pockets = [Items.stack("ammo_9mm", 120), Items.stack("bandage", 3), Items.stack("plate", 1), null]
	for s in [Items.loaded("m870"), Items.stack("ammo_12g", 40), Items.loaded("ak47"), Items.stack("ammo_762", 90), Items.stack("vest"), Items.stack("bag_small"), Items.stack("bandage", 5), Items.stack("plate", 3)]:
		store(s)


## in_raid: you're in the city right now. If the game is closed there, you get back what you brought.
static func save(in_raid := false) -> void:
	var f := FileAccess.open(PATH + ".tmp", FileAccess.WRITE)
	if f == null:
		push_warning("Couldn't save the home base: %d" % FileAccess.get_open_error())
		return
	f.store_string(JSON.stringify({"version": VERSION, "cash": cash, "stash": stash, "kit": kit.to_dict(), "base": base,
		"stats": stats, "settings": settings, "in_raid": in_raid}, " "))
	f.close()
	if f.get_error() == OK:
		DirAccess.rename_absolute(PATH + ".tmp", PATH)


## Into the stash. Returns how many didn't fit.
static func store(s: Dictionary) -> int:
	var left: int = s["n"]
	var alone: bool = s.has("mag") or s.has("armor")
	for have in stash:
		if not alone and left > 0 and have and have["id"] == s["id"]:
			var by := mini(left, Items.most(s["id"]) - int(have["n"]))
			have["n"] += by
			left -= by
	for i in stash.size():
		if left > 0 and stash[i] == null:
			stash[i] = s.duplicate()
			stash[i]["n"] = mini(left, Items.most(s["id"]))
			left -= stash[i]["n"]
	return left


## You always have something to shoot with.
static func arm() -> void:
	if kit.worn["primary"] == null and kit.worn["sidearm"] == null:
		kit.worn["sidearm"] = Items.loaded(Kit.FREE_PISTOL)
		if kit.count("ammo_9mm") < 36:
			kit.add(Items.stack("ammo_9mm", 36))
