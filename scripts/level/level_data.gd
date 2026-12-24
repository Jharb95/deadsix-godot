class_name LevelData
## Maps made in the level builder: loading, saving and checking the files.
##
## Each map is a small text file in the "maps" folder of the game's save folder
## (the "Open maps folder" button shows it). It lists every piece and where it stands:
##   {"name": "Back Lot", "size": 48, "sky": "sunset", "weather": "none", "scenery": "city", "edge": "brick", "ground": "asphalt",
##    "items": [{"p": "wall_brick", "x": 4, "y": 0, "z": -2, "r": 90}, ...]}
## r is the turn in degrees; "c" is the price, for things that are sold.

const DIR := "user://maps"
const PREFIX := "my:"          # a map id that starts with this is one of these
const MAX_ITEMS := 6000
const SIZES := {32: "Tiny", 48: "Small", 64: "Medium", 84: "Large", 128: "Huge", 192: "Massive", 256: "Gigantic"}
const GROUNDS := {"asphalt": "Asphalt", "concrete": "Concrete", "sidewalk": "Sidewalk", "dirt": "Dirt", "marble": "Tiles"}
const DEFAULTS := {"sky": "sunset", "ground": "asphalt", "weather": "none", "scenery": "city", "edge": "brick"}

static var editing := ""       # the map the builder should open
static var testing := ""       # the map being tried out from the builder ("" = a normal game)
static var received := {}      # maps the host of an online game sent us: id -> data


static func is_custom(id: String) -> bool:
	return id.begins_with(PREFIX)


static func path_of(id: String) -> String:
	return "%s/%s.json" % [DIR, id.trim_prefix(PREFIX).validate_filename()]


## Your maps, by name: [{"id": ..., "name": ...}, ...]
static func list() -> Array:
	var out := []
	if DirAccess.dir_exists_absolute(DIR):
		for f in DirAccess.get_files_at(DIR):
			if f.ends_with(".json"):
				var id := PREFIX + f.get_basename()
				var d := load_map(id)
				if not d.is_empty():
					out.append({"id": id, "name": d["name"]})
	out.sort_custom(func(a, b): return a["name"].naturalnocasecmp_to(b["name"]) < 0)
	return out


## Empty if there's no such map or the file is broken.
static func load_map(id: String) -> Dictionary:
	if received.has(id):
		return received[id]
	if not FileAccess.file_exists(path_of(id)):
		return {}
	return parse(FileAccess.get_file_as_string(path_of(id)))


static func save_map(id: String, data: Dictionary) -> Error:
	DirAccess.make_dir_recursive_absolute(DIR)
	# write next to it first, so a crash halfway can't ruin the map
	var tmp := path_of(id) + ".tmp"
	var f := FileAccess.open(tmp, FileAccess.WRITE)
	if f == null:
		return FileAccess.get_open_error()
	f.store_string(to_text(data))
	f.close()
	if f.get_error() != OK:
		return f.get_error()
	return DirAccess.rename_absolute(tmp, path_of(id))


## Puts the file in the recycle bin.
static func delete_map(id: String) -> Error:
	return OS.move_to_trash(ProjectSettings.globalize_path(path_of(id)))


## Saves `data` as a new map and returns its id ("" if it couldn't be saved).
static func add_map(data: Dictionary) -> String:
	var base := ""
	for ch in str(data["name"]).to_lower():
		base += ch if (ch >= "a" and ch <= "z") or (ch >= "0" and ch <= "9") else "_"
	var id := PREFIX + base
	var n := 2
	while FileAccess.file_exists(path_of(id)):
		id = "%s%s_%d" % [PREFIX, base, n]
		n += 1
	Records.forget(id)     # left over from a deleted map with the same name
	return id if save_map(id, data) == OK else ""


static func to_text(data: Dictionary) -> String:
	return JSON.stringify(data, " ")


## Reads a map file. Anything that doesn't belong is left out, because a map can come
## from another player.
static func parse(text: String) -> Dictionary:
	var json := JSON.new()
	if json.parse(text) != OK or not json.data is Dictionary:
		return {}
	var raw: Dictionary = json.data
	var out := {"name": str(raw.get("name", "My map")).strip_edges().left(28), "size": 48, "items": []}
	out.merge(DEFAULTS)
	if out["name"] == "":
		out["name"] = "My map"
	if raw.get("size") is float and SIZES.has(int(raw["size"])):
		out["size"] = int(raw["size"])
	var allowed := looks()
	for what in allowed:
		if raw.get(what) is String and allowed[what].has(raw[what]):
			out[what] = raw[what]
	if raw.get("items") is Array:
		var has_start := false
		for e in raw["items"]:
			if out["items"].size() >= MAX_ITEMS:
				break
			if not e is Dictionary or not e.get("p") is String or not LevelPieces.has(e["p"]) or LevelPieces.info(e["p"]).has("set"):
				continue
			if e["p"] == "start":
				if has_start:
					continue
				has_start = true
			var half: float = out["size"] / 2.0
			var it := {"p": e["p"], "x": clampf(_num(e, "x"), -half, half), "y": clampf(_num(e, "y"), 0.0, LevelPieces.MAX_FLOORS * LevelPieces.STOREY + 4.0),
				"z": clampf(_num(e, "z"), -half, half), "r": fposmod(_num(e, "r"), 360.0)}
			if e.has("c") and LevelPieces.info(e["p"]).has("cost"):
				it["c"] = clampi(int(_num(e, "c")), 0, 100000)
			out["items"].append(it)
	return out


## Everything you can choose about the surroundings: {what: {id: name}}.
static func looks() -> Dictionary:
	var skies := {}
	for s in LevelSky.LIST:
		skies[s] = LevelSky.LIST[s]["name"]
	return {"sky": skies, "weather": LevelWeather.LIST, "scenery": LevelScenery.LIST, "edge": LevelScenery.EDGES, "ground": GROUNDS}


static func _num(e: Dictionary, key: String) -> float:
	var v: Variant = e.get(key, 0.0)
	return float(v) if (v is float or v is int) and is_finite(v) else 0.0


static func piece(id: String, x: float, z: float, r := 0.0, y := 0.0) -> Dictionary:
	return {"p": id, "x": x, "y": y, "z": z, "r": r}


# ---------------------------------------------------------------- maps to start from
## Empty ground with just enough on it to play right away.
static func blank(map_name: String) -> Dictionary:
	var items := [piece("start", 0, 0)]
	for c in [[-20, -20], [20, -20], [20, 20], [-20, 20]]:
		items.append(piece("spawn", c[0], c[1]))
	return _with_defaults({"name": map_name, "size": 48, "items": items})


## A small finished map, to play and to take apart.
static func example() -> Dictionary:
	var it := [piece("start", 0, 12)]
	for c in [[-21, -21], [21, -21], [21, 21], [-21, 21], [0, -22], [-21, 2]]:
		it.append(piece("spawn", c[0], c[1]))
	# a brick shop: 12 x 8 m, two doors, two windows
	for x in [-4, 0, 4]:
		it.append(piece("wall_brick" if x == 4 else ("window_brick" if x == -4 else "door_brick"), x, -4))
		it.append(piece("door_brick" if x == 4 else ("window_brick" if x == -4 else "wall_brick"), x, -12))
		for z in [-6, -10]:
			it.append(piece("floor_marble", x, z))
			it.append(piece("roof", x, z, 0, LevelPieces.WALL_H))
	for z in [-6, -10]:
		it.append(piece("wall_brick", -6, z, 90))
		it.append(piece("wall_brick", 6, z, 90))
	it.append(piece("lamp_warm", -2, -8, 0, LevelPieces.WALL_H))
	it.append(piece("lamp_warm", 3, -8, 0, LevelPieces.WALL_H))
	it.append(piece("box", -5.4, -8, 90))
	it.append(piece("couch", 4.5, -9.5, 270))
	# a raised deck with ramps on two sides
	for x in [14, 18]:
		it.append(piece("block", x, 4))
	it.append(piece("ramp", 14, 8, 0))
	it.append(piece("ramp", 18, 0, 180))
	it.append(piece("barrier_1", 18, 5, 0, 2))
	it.append(piece("crate", 13, 3, 20, 2))
	# a concrete wall across the west side, open in the middle
	for z in [-12, -4, 8]:
		it.append(piece("wall_concrete", -14, z, 90))
	it.append(piece("gate_concrete", -14, 0, 90))
	it.append(piece("door_concrete", -14, -8, 90))
	it.append(piece("window_concrete", -14, 4, 90))
	it.append(piece("box", 23.5, -14, 270))
	it.append(piece("press", 6, 23.6, 180))
	it.append(piece("perk_skin", 2, 23.6, 180))
	it.append(piece("perk_hands", -2, 23.6, 180))
	# cover and lights
	for e in [["container_red", 10, -17, 20], ["container_green", -8, 16, 80], ["barrier_2", 4, 4, 30], ["barrier_plastic", -4, 5, 0],
			["barrel", 8, 12, 0], ["barrel", 8.8, 12.6, 45], ["tires", -18, -8, 0], ["planter", 7.5, -2.5, 0], ["trash_1", -7, -13, 0],
			["trash_2", -7.8, -12.6, 40], ["cone_1", 2, 6, 0], ["cone_1", 5, 7, 0], ["pallet", 11, 14, 20], ["hydrant", -8, -3, 180],
			["street_light", 10, -3, 0], ["street_light", -12.5, 12, 90], ["street_light", 0, 20, 180], ["street_light", -19, -15, 0]]:
		it.append(piece(e[0], e[1], e[2], e[3]))
	for x in [-10, -6, -2, 2, 6, 10]:
		it.append(piece("road_line", x, 1))
	# guns and armor hang 1.45 m up on a wall, 3 cm in front of it
	it.append(piece("gun_m870", 4, -3.82, 0, 1.45))
	it.append(piece("gun_mp5", 0, -11.82, 0, 1.45))
	it.append(piece("gun_ak47", -13.81, -12, 90, 1.45))
	it.append(piece("gun_m4", -14.19, 8, 270, 1.45))
	it.append(piece("buy_vest", 6.18, -10, 90, 1.45))
	it.append(piece("buy_plate", 6.18, -6, 90, 1.45))
	return _with_defaults({"name": "Back Lot", "size": 48, "items": it})


static func _with_defaults(d: Dictionary) -> Dictionary:
	d.merge(DEFAULTS)
	return d
