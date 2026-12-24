class_name Loot
## What you find where. Every line: [item, how likely compared to the others, fewest, most].

const TABLES := {
	"crate": {"name": "Supply crate", "rolls": [2, 4], "items": [["scrap", 5, 2, 8], ["cloth", 5, 2, 8], ["electronics", 2, 1, 3], ["food", 3, 1, 3], ["water", 3, 1, 3],
		["ammo_762", 2, 15, 45], ["ammo_12g", 2, 6, 18], ["bag_small", 0.8, 1, 1], ["plate", 1, 1, 1], ["m870", 0.35, 1, 1], ["uzi", 0.35, 1, 1]]},
	"duffel": {"name": "Duffel bag", "rolls": [2, 4], "items": [["cloth", 4, 1, 5], ["cash", 5, 1, 6], ["phone", 2, 1, 1], ["wallet", 3, 1, 2], ["bandage", 3, 1, 2], ["ammo_9mm", 4, 15, 60],
		["glock", 0.6, 1, 1], ["mp5", 0.4, 1, 1], ["laptop", 0.8, 1, 1], ["vest", 0.4, 1, 1], ["bag_large", 0.25, 1, 1]]},
	"toolbox": {"name": "Toolbox", "rolls": [1, 3], "items": [["scrap", 6, 3, 10], ["electronics", 4, 1, 4], ["cloth", 2, 1, 3], ["ammo_12g", 1, 4, 12]]},
	"medical": {"name": "First aid cabinet", "rolls": [2, 3], "items": [["bandage", 6, 1, 4], ["painkillers", 4, 1, 3], ["medkit", 2, 1, 1], ["cloth", 2, 1, 4], ["water", 2, 1, 2]]},
	"ammo": {"name": "Ammo cans", "rolls": [2, 4], "items": [["ammo_9mm", 4, 30, 90], ["ammo_556", 4, 30, 90], ["ammo_762", 4, 30, 90], ["ammo_12g", 3, 10, 30], ["ammo_50", 0.7, 5, 10], ["plate", 2, 1, 2],
		["m4", 0.4, 1, 1], ["ak47", 0.4, 1, 1], ["vest", 0.7, 1, 1]]},
	"register": {"name": "Cash register", "rolls": [1, 2], "items": [["cash", 9, 2, 9], ["wallet", 1, 1, 1], ["phone", 1, 1, 1]]},
	"safe": {"name": "Safe", "rolls": [2, 4], "slow": 5.0, "items": [["cash", 6, 6, 20], ["gold", 1.6, 1, 1], ["jewelry", 4, 1, 2], ["watch", 3, 1, 1], ["laptop", 1, 1, 1], ["electronics", 1, 2, 5]]},
	"body": {"name": "Body", "rolls": [1, 3], "items": [["cash", 5, 1, 6], ["wallet", 4, 1, 1], ["phone", 3, 1, 1], ["bandage", 4, 1, 2], ["scrap", 3, 1, 5], ["electronics", 2, 1, 3],
		["jewelry", 1, 1, 1], ["watch", 0.6, 1, 1], ["painkillers", 2, 1, 1], ["food", 2, 1, 2]]},
	"bag": {"name": "Dropped things", "rolls": [0, 0], "items": []},
}
## In risky places every container holds this much more, and guns turn up more often.
const RICH_ROLLS := 1
const RICH_RARE := 2.5


static func roll(kind: String, rich := false) -> Array:
	var t: Dictionary = TABLES.get(kind, TABLES["crate"])
	var out := []
	for i in randi_range(t["rolls"][0], t["rolls"][1]) + (RICH_ROLLS if rich else 0):
		var sum := 0.0
		for e in t["items"]:
			sum += _odds(e, rich)
		var pick := randf() * sum
		for e in t["items"]:
			pick -= _odds(e, rich)
			if pick <= 0.0:
				_add(out, Items.loaded(e[0]) if Items.is_gun(e[0]) else Items.stack(e[0], randi_range(e[2], e[3])))
				break
	return out


static func _odds(e: Array, rich: bool) -> float:
	return float(e[1]) * (RICH_RARE if rich and e[1] <= 1.0 else 1.0)


static func _add(list: Array, s: Dictionary) -> void:
	for have in list:
		if have["id"] == s["id"] and int(have["n"]) + int(s["n"]) <= Items.most(s["id"]):
			have["n"] += s["n"]
			return
	list.append(s)


## What a bot had on it.
static func of_bot(gun: String, armor: float, searched: int) -> Array:
	var g := Items.loaded(gun)
	g["mag"] = randi_range(0, g["mag"])
	var out := [g, Items.stack(Items.AMMO_OF[gun], randi_range(8, mini(45, Items.most(Items.AMMO_OF[gun]))))]
	if armor > 0.0 or randf() < 0.4:
		out.append({"id": "vest", "n": 1, "armor": clampf(armor, 0.0, Player.MAX_ARMOR)})
	if randf() < 0.45:
		out.append(Items.stack("bag_small"))
	for s in roll("body"):
		_add(out, s)
	for i in mini(searched, 4):
		for s in roll(["duffel", "crate", "register"].pick_random()).slice(0, 1):
			_add(out, s)
	return out


## Containers for a map that has no spots of its own yet.
static func any_kind() -> String:
	return ["crate", "crate", "duffel", "duffel", "toolbox", "medical", "ammo", "register", "safe"].pick_random()
