class_name Records
## Your best scores: the highest round reached and the most kills in one game, for each map.
## Saved to user://best_scores.json: {"downtown": {"round": 12, "kills": 340}, ...}

const PATH := "user://best_scores.json"


## {"round", "kills"}, both 0 if you haven't played the map yet.
static func best(key: String) -> Dictionary:
	return _clean(_load().get(key))


## Keeps whichever is higher, for the round and the kills separately.
static func submit(key: String, rounds: int, kills: int) -> void:
	var all := _load()
	var old := _clean(all.get(key))
	var top := {"round": maxi(rounds, old["round"]), "kills": maxi(kills, old["kills"])}
	if top != old:
		all[key] = top
		_save(all)


static func forget(key: String) -> void:
	var all := _load()
	if all.erase(key):
		_save(all)


static func text(b: Dictionary) -> String:
	return "round %d  ·  %d kill%s" % [b["round"], b["kills"], "" if b["kills"] == 1 else "s"]


## What a map's scores are saved under. A friend's map from an online game can have the same
## id as one of yours, so it's told apart by what's in it.
static func key_for(map_id: String) -> String:
	if LevelData.received.has(map_id):
		return "friend:" + LevelData.to_text(LevelData.received[map_id]).md5_text()
	return map_id


static func _clean(v: Variant) -> Dictionary:
	var out := {"round": 0, "kills": 0}
	if v is Dictionary:
		for k in out:
			if v.get(k) is float or v.get(k) is int:
				out[k] = maxi(int(v[k]), 0)
	return out


static func _load() -> Dictionary:
	if not FileAccess.file_exists(PATH):
		return {}
	var json := JSON.new()
	if json.parse(FileAccess.get_file_as_string(PATH)) != OK or not json.data is Dictionary:
		return {}
	return json.data


static func _save(all: Dictionary) -> void:
	# write next to it first, so a crash halfway can't lose the scores
	var tmp := PATH + ".tmp"
	var f := FileAccess.open(tmp, FileAccess.WRITE)
	if f == null:
		push_warning("Best scores couldn't be saved: " + error_string(FileAccess.get_open_error()))
		return
	f.store_string(JSON.stringify(all, " "))
	f.close()
	var err := f.get_error()
	if err == OK:
		err = DirAccess.rename_absolute(tmp, PATH)
	if err != OK:
		push_warning("Best scores couldn't be saved: " + error_string(err))


## One game being played, against the best from before it.
class Run extends RefCounted:
	var key: String
	var before: Dictionary       # your best when this game started
	var off := ""                # why this game doesn't count ("" = it counts)

	func _init(map_id: String) -> void:
		key = Records.key_for(map_id)
		before = Records.best(key)
		if LevelData.testing != "":
			off = "Trying out a map from the builder doesn't count for best scores."
		elif not Tuning.changed().is_empty():
			off = "The tuning sliders were changed, so this game doesn't count for best scores."

	func bank(rounds: int, kills: int) -> void:
		if off == "" and (rounds > 1 or kills > 0):
			Records.submit(key, rounds, kills)

	## Under the round number while you play.
	func hud_text(rounds: int) -> String:
		if off != "" or before["round"] == 0:
			return ""
		return "NEW BEST" if rounds > before["round"] else "BEST  %d" % before["round"]

	## This round is the one that beats your old best.
	func just_beaten(rounds: int) -> bool:
		return off == "" and before["round"] > 0 and rounds == before["round"] + 1

	func beaten() -> bool:
		var now := Records.best(key)
		return off == "" and (now["round"] > before["round"] or now["kills"] > before["kills"])

	## For the game over screen.
	func summary() -> String:
		var now := Records.best(key)
		if beaten():
			if before["round"] == 0:
				return "FIRST RECORD ON THIS MAP:  " + Records.text(now)
			var parts := PackedStringArray()
			if now["round"] > before["round"]:
				parts.append("round %d (was %d)" % [now["round"], before["round"]])
			if now["kills"] > before["kills"]:
				parts.append("%d kills (was %d)" % [now["kills"], before["kills"]])
			return "NEW BEST:  " + "  ·  ".join(parts)
		var best_line := "" if now["round"] == 0 else "Your best on this map:  " + Records.text(now)
		return (off + "\n" + best_line).strip_edges()
