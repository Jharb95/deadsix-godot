class_name Perks
extends RefCounted
## The boosts you buy from the injector machines (perk_machine.gd). They last until you go down.
## The numbers here are what they really do; player.gd asks for them with the functions at the bottom.

const LIST := {
	"skin": {"name": "THICK SKIN", "cost": 2500, "color": Color(0.90, 0.13, 0.10),
		"does": "Twice as much health"},
	"hands": {"name": "QUICK HANDS", "cost": 3000, "color": Color(0.20, 0.80, 0.25),
		"does": "Reload twice as fast"},
	"trigger": {"name": "HAIR TRIGGER", "cost": 2000, "color": Color(1.0, 0.50, 0.08),
		"does": "Every gun shoots a third faster"},
	"wind": {"name": "SECOND WIND", "cost": 1500, "cost_alone": 500, "color": Color(0.20, 0.62, 1.0),
		"does": "Revive teammates twice as fast", "does_alone": "Go down and you get yourself back up"},
	"legs": {"name": "FRESH LEGS", "cost": 2000, "color": Color(1.0, 0.82, 0.12),
		"does": "Walk and run faster"},
	"pockets": {"name": "DEEP POCKETS", "cost": 4000, "color": Color(0.66, 0.30, 0.95),
		"does": "Carry a third gun"},
}

const HEALTH := 200.0
const RELOAD := 2.0            # times as fast
const FIRE := 1.33
const REVIVE := 2.0
const SPEED := 1.14
const GUNS := 3
const ALONE_MOST := 3          # how often Second Wind can be bought in a game on your own
const ALONE_WAIT := 5.0        # seconds on the ground before it gets you up


static func cost(id: String, alone := false) -> int:
	return LIST[id].get("cost_alone" if alone else "cost", LIST[id]["cost"])


static func does(id: String, alone := false) -> String:
	return LIST[id].get("does_alone" if alone else "does", LIST[id]["does"])


static var _icons := {}         # kept, because drawing a picture nobody holds on to gives a white square


static func icon(id: String) -> Texture2D:
	if not _icons.has(id):
		_icons[id] = load("res://assets/perks/icon_%s.png" % id)
	return _icons[id]
