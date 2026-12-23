class_name Maps
## The maps you can pick. To add one: build its scene in maps/ and list it here.

const LIST := {
	"downtown": {"name": "Downtown", "scene": "res://maps/downtown.tscn",
		"desc": "Four-lane crossroads between tall brick buildings. Long sightlines, shops to fight in."},
	"lab": {"name": "Lab Zeta", "scene": "res://maps/lab_zeta.tscn",
		"desc": "Sealed sci-fi research lab. Tight corridors, a central hub, and vents the dead climb out of."},
}


## The map, ready to add to the game. A map from the level builder is put together from its file.
static func make(id: String) -> Node3D:
	if LevelData.is_custom(id):
		var data := LevelData.load_map(id)
		if not data.is_empty():
			return LevelMap.new(data)
	return (load(LIST.get(id, LIST["downtown"])["scene"]) as PackedScene).instantiate()


static func display_name(id: String) -> String:
	if LevelData.is_custom(id):
		var data := LevelData.load_map(id)
		if not data.is_empty():
			return data["name"]
	return LIST.get(id, LIST["downtown"])["name"]


## Every map you can pick, yours at the end: [{"id", "name", "desc"}, ...]
static func choices() -> Array:
	var out := []
	for id in LIST:
		out.append({"id": id, "name": LIST[id]["name"], "desc": LIST[id]["desc"]})
	for m in LevelData.list():
		out.append({"id": m["id"], "name": m["name"], "desc": "Made by you in the level builder."})
	return out
