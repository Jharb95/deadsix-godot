class_name Items
## Everything you can carry in a raid. To add an item: a line in LIST, a picture in assets/raid/icons
## (tools/raid/props.py icons), and a place to find it in Loot.
##   kind    what it's for:
##             valuable   only worth money
##             material   only worth money for now; building and crafting will use these
##             food       only worth money for now; hunger and thirst will use these
##             ammo       for every gun with this "ammo" in AMMO_OF
##             heal       H, or right click: gives back `heal` health in `time` seconds
##             plate, vest, bag, gun
##   value   what it sells for. Buying costs MARKUP times that
##   stack   how many fit in one slot
##
## A stack is a Dictionary: {"id": "cash", "n": 3}. A gun also has "mag" (rounds in it), a vest "armor".

const MARKUP := 1.6

const LIST := {
	"cash": {"name": "Cash", "kind": "valuable", "value": 100, "stack": 20},
	"gold": {"name": "Gold bar", "kind": "valuable", "value": 2400, "stack": 2},
	"watch": {"name": "Watch", "kind": "valuable", "value": 1100, "stack": 1},
	"jewelry": {"name": "Jewelry", "kind": "valuable", "value": 850, "stack": 2},
	"laptop": {"name": "Laptop", "kind": "valuable", "value": 700, "stack": 1},
	"phone": {"name": "Phone", "kind": "valuable", "value": 320, "stack": 2},
	"wallet": {"name": "Wallet", "kind": "valuable", "value": 180, "stack": 3},
	"scrap": {"name": "Scrap metal", "kind": "material", "value": 40, "stack": 20},
	"electronics": {"name": "Electronics", "kind": "material", "value": 120, "stack": 10},
	"cloth": {"name": "Cloth", "kind": "material", "value": 30, "stack": 20},
	"water": {"name": "Water", "kind": "food", "value": 25, "stack": 5},
	"food": {"name": "Canned stew", "kind": "food", "value": 35, "stack": 5},
	"bandage": {"name": "Bandage", "kind": "heal", "value": 60, "stack": 5, "heal": 35.0, "time": 2.2},
	"painkillers": {"name": "Painkillers", "kind": "heal", "value": 90, "stack": 3, "heal": 20.0, "time": 1.0},
	"medkit": {"name": "Medkit", "kind": "heal", "value": 260, "stack": 1, "heal": 100.0, "time": 4.2},
	"ammo_9mm": {"name": "9 mm", "kind": "ammo", "value": 2, "stack": 120},
	"ammo_556": {"name": "5.56", "kind": "ammo", "value": 4, "stack": 90},
	"ammo_762": {"name": "7.62", "kind": "ammo", "value": 5, "stack": 90},
	"ammo_12g": {"name": "12 gauge", "kind": "ammo", "value": 6, "stack": 40},
	"ammo_50": {"name": ".50", "kind": "ammo", "value": 25, "stack": 20},
	"plate": {"name": "Armor plate", "kind": "plate", "value": 200, "stack": 3},
	"vest": {"name": "Body armor", "kind": "vest", "value": 600, "stack": 1},
	"bag_small": {"name": "Backpack", "kind": "bag", "value": 250, "stack": 1, "slots": 12},
	"bag_large": {"name": "Large backpack", "kind": "bag", "value": 900, "stack": 1, "slots": 24},
}

const AMMO_OF := {"jericho": "ammo_9mm", "glock": "ammo_9mm", "mp5": "ammo_9mm", "uzi": "ammo_9mm", "m4": "ammo_556",
	"ak47": "ammo_762", "scar": "ammo_762", "rpk": "ammo_762", "svd": "ammo_762",
	"m870": "ammo_12g", "saiga": "ammo_12g", "aa12": "ammo_12g", "barrett": "ammo_50"}

const GUN_VALUE := {"jericho": 150, "glock": 500, "m870": 700, "uzi": 900, "mp5": 1000, "m4": 1700, "ak47": 1600,
	"saiga": 1900, "scar": 2400, "aa12": 2600, "rpk": 2600, "svd": 3000, "barrett": 5200}


static func has(id: String) -> bool:
	return LIST.has(id) or WeaponData.WEAPONS.has(id)


static func is_gun(id: String) -> bool:
	return WeaponData.WEAPONS.has(id)


static func kind(id: String) -> String:
	return "gun" if is_gun(id) else str(LIST.get(id, {}).get("kind", ""))


static func title(id: String) -> String:
	return WeaponData.get_stats(id)["name"] if is_gun(id) else str(LIST.get(id, {}).get("name", id))


static func most(id: String) -> int:
	return 1 if is_gun(id) else int(LIST.get(id, {}).get("stack", 1))


static func value(id: String) -> int:
	return int(GUN_VALUE.get(id, 800)) if is_gun(id) else int(LIST.get(id, {}).get("value", 0))


static func price(id: String) -> int:
	return ceili(value(id) * MARKUP)


## What a whole stack sells for.
static func worth(stack: Variant) -> int:
	return 0 if stack == null else value(stack["id"]) * int(stack["n"])


static func total(stacks: Array) -> int:
	var sum := 0
	for s in stacks:
		sum += worth(s)
	return sum


static var _pictures := {}      # kept, because a picture nobody holds on to is gone before it's drawn


static func picture(id: String) -> Texture2D:
	if not _pictures.has(id):
		var path := "res://assets/raid/icons/%s.png" % id
		_pictures[id] = load(path) if ResourceLoader.exists(path) else null
	return _pictures[id]


static func stack(id: String, n := 1) -> Dictionary:
	var s := {"id": id, "n": n}
	if is_gun(id):
		s["mag"] = 0
	elif kind(id) == "vest":
		s["armor"] = 0.0
	return s


## A gun with a full magazine.
static func loaded(id: String) -> Dictionary:
	return {"id": id, "n": 1, "mag": int(WeaponData.get_stats(id)["mag"])}


## Something read from a file or sent by another computer: null if it isn't a real stack.
static func check(raw: Variant) -> Variant:
	if not raw is Dictionary or not raw.get("id") is String or not has(raw["id"]):
		return null
	var id: String = raw["id"]
	var n: Variant = raw.get("n", 1)
	if not (n is int or n is float) or n < 1:
		return null
	var out := stack(id, mini(int(n), most(id)))
	if out.has("mag"):
		var m: Variant = raw.get("mag", 0)
		out["mag"] = clampi(int(m), 0, int(WeaponData.get_stats(id)["mag"])) if m is int or m is float else 0
	if out.has("armor"):
		var a: Variant = raw.get("armor", 0.0)
		out["armor"] = clampf(float(a), 0.0, Player.MAX_ARMOR) if a is int or a is float else 0.0
	return out


static func check_all(raw: Variant, size := -1) -> Array:
	var out := []
	if raw is Array:
		for r in raw:
			out.append(check(r))
	if size >= 0:
		out.resize(size)
	return out
