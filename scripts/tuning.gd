class_name Tuning
## The "Tuning" sliders in the debug menu. Every value multiplies what the game normally does,
## so 1 = unchanged. They stay as you set them until you close the game. Online, the host's
## values are sent to everyone (see debug_tune in zombies_game.gd).
##
## To add one: add a line here, then multiply by Tuning.of("its_id") where the game uses it.

## id: [name in the menu, lowest, highest]
const SLIDERS := {
	"recoil": ["Recoil (aim climb)", 0.0, 3.0],
	"kick": ["Weapon kick", 0.0, 3.0],
	"player_speed": ["Player speed", 0.5, 3.0],
	"jump": ["Jump height", 0.5, 4.0],
	"zombie_speed": ["Zombie speed", 0.25, 2.0],
	"swipe_speed": ["Zombie swipe speed", 0.4, 2.5],
	"swipe_gap": ["Time between swipes", 0.5, 3.0],
	"zombie_damage": ["Zombie damage", 0.0, 3.0],
}

static var _values := {}         # only the ones that were changed


static func of(id: String) -> float:
	return _values.get(id, 1.0)


static func put(id: String, v: float) -> void:
	if is_equal_approx(v, 1.0):
		_values.erase(id)
	else:
		_values[id] = clampf(v, SLIDERS[id][1], SLIDERS[id][2])


static func changed() -> Dictionary:
	return _values.duplicate()


static func replace_all(values: Dictionary) -> void:
	_values.clear()
	for id in values:
		if SLIDERS.has(id):
			put(id, values[id])


## "1x", "0.25x"
static func number(v: float) -> String:
	return String.num(v, 2).trim_suffix(".0") + "x"


## The changed values as text, to paste to whoever is going to make them permanent.
static func as_text() -> String:
	var parts := PackedStringArray()
	for id in SLIDERS:
		if _values.has(id):
			parts.append("%s %s" % [SLIDERS[id][0], number(_values[id])])
	return "Dead Six tuning: " + (", ".join(parts) if not parts.is_empty() else "everything at 1x")
