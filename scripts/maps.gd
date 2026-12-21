class_name Maps
## The maps you can pick. To add one: build its scene in maps/ and list it here.

const LIST := {
	"downtown": {"name": "Downtown", "scene": "res://maps/downtown.tscn",
		"desc": "Four-lane crossroads between tall brick buildings. Long sightlines, shops to fight in."},
	"lab": {"name": "Lab Zeta", "scene": "res://maps/lab_zeta.tscn",
		"desc": "Sealed sci-fi research lab. Tight corridors, a central hub, and vents the dead climb out of."},
}


static func scene(id: String) -> String:
	return LIST.get(id, LIST["downtown"])["scene"]


static func display_name(id: String) -> String:
	return LIST.get(id, LIST["downtown"])["name"]
