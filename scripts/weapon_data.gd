class_name WeaponData
## Every gun's stats, in one place, so they're easy to tune.
##
##  dmg      damage per bullet (zombie health starts at 150, see zombie.gd)
##  head     headshot multiplier
##  rpm      rounds per minute
##  auto     hold to fire (false = click per shot)
##  pellets  bullets per shot (shotguns)
##  spread   hip-fire spread in radians, ads_spread while aiming
##  recoil   how far the view kicks up per shot (radians)
##  ads_fov  zoom while aiming; scope = you look through the scope on the gun
##  speed    movement speed multiplier while holding it
##  reload   seconds for a full reload
##  shells   loaded one shell at a time; the timing is in shell_reload.gd ("reload" is then only a note)
##  reticle  red dot style: "dot" (default) or "ring" (holographic ring + dot)
##  model    file in assets/guns (built in Blender by tools/guns)
##  sounds   assets/sounds/guns/<gun>_*.wav (cut from real recordings by tools/make_gun_sounds.py)
##  pierce   how many zombies one bullet can go through

const WEAPONS := {
	"jericho": {"name": "Jericho 941", "cls": "Pistol", "dmg": 32, "head": 2.0, "rpm": 420, "auto": false,
		"mag": 12, "reserve": 72, "reload": 1.8, "spread": 0.03, "ads_spread": 0.006, "recoil": 0.02,
		"ads_fov": 66, "speed": 1.08, "model": "jericho"},
	"glock": {"name": "Glock 18", "cls": "Pistol", "dmg": 19, "head": 1.8, "rpm": 1000, "auto": true,
		"mag": 20, "reserve": 100, "reload": 2.0, "spread": 0.05, "ads_spread": 0.016, "recoil": 0.009,
		"ads_fov": 66, "speed": 1.08, "model": "glock"},
	"mp5": {"name": "MP5", "cls": "SMG", "dmg": 24, "head": 1.8, "rpm": 800, "auto": true,
		"mag": 30, "reserve": 180, "reload": 2.6, "spread": 0.04, "ads_spread": 0.009, "recoil": 0.007,
		"ads_fov": 60, "speed": 1.04, "model": "mp5"},
	"uzi": {"name": "Uzi", "cls": "SMG", "dmg": 21, "head": 1.8, "rpm": 950, "auto": true,
		"mag": 32, "reserve": 192, "reload": 2.2, "spread": 0.045, "ads_spread": 0.012, "recoil": 0.008,
		"ads_fov": 62, "speed": 1.06, "model": "uzi"},
	"m4": {"name": "M4A1", "cls": "AR", "dmg": 28, "head": 2.0, "rpm": 780, "auto": true,
		"mag": 30, "reserve": 150, "reload": 2.7, "spread": 0.035, "ads_spread": 0.005, "recoil": 0.011,
		"ads_fov": 52, "reticle": "ring", "speed": 0.96, "model": "m4"},
	"ak47": {"name": "AK-47", "cls": "AR", "dmg": 34, "head": 2.0, "rpm": 600, "auto": true,
		"mag": 30, "reserve": 150, "reload": 3.0, "spread": 0.038, "ads_spread": 0.007, "recoil": 0.017,
		"ads_fov": 52, "speed": 0.95, "model": "ak47"},
	"scar": {"name": "SCAR-H", "cls": "AR", "dmg": 45, "head": 2.0, "rpm": 520, "auto": true,
		"mag": 20, "reserve": 120, "reload": 3.1, "spread": 0.035, "ads_spread": 0.005, "recoil": 0.021,
		"ads_fov": 50, "speed": 0.93, "model": "scar"},
	"rpk": {"name": "RPK LMG", "cls": "LMG", "dmg": 29, "head": 2.0, "rpm": 720, "auto": true,
		"mag": 75, "reserve": 225, "reload": 4.9, "spread": 0.05, "ads_spread": 0.01, "recoil": 0.011,
		"ads_fov": 54, "speed": 0.87, "model": "rpk"},
	"m870": {"name": "M870", "cls": "Shotgun", "dmg": 20, "pellets": 10, "head": 1.5, "rpm": 75, "auto": false,
		"mag": 6, "reserve": 36, "reload": 5.6, "spread": 0.075, "ads_spread": 0.055, "recoil": 0.045,
		"ads_fov": 66, "speed": 0.98, "model": "m870", "pump": true, "shells": true},
	"saiga": {"name": "Saiga-12", "cls": "Shotgun", "dmg": 17, "pellets": 9, "head": 1.5, "rpm": 200, "auto": false,
		"mag": 8, "reserve": 48, "reload": 3.4, "spread": 0.085, "ads_spread": 0.06, "recoil": 0.04,
		"ads_fov": 66, "speed": 0.96, "model": "saiga"},
	"aa12": {"name": "AA-12", "cls": "Shotgun", "dmg": 13, "pellets": 8, "head": 1.5, "rpm": 300, "auto": true,
		"mag": 20, "reserve": 60, "reload": 4.2, "spread": 0.1, "ads_spread": 0.075, "recoil": 0.035,
		"ads_fov": 66, "speed": 0.92, "model": "aa12"},
	"svd": {"name": "SVD Dragunov", "cls": "Sniper", "dmg": 82, "head": 2.6, "rpm": 220, "auto": false,
		"mag": 10, "reserve": 50, "reload": 3.4, "spread": 0.08, "ads_spread": 0.0015, "recoil": 0.03,
		"ads_fov": 30, "scope": true, "speed": 0.92, "model": "svd", "pierce": 2},
	"barrett": {"name": "Barrett .50", "cls": "Sniper", "dmg": 160, "head": 3.0, "rpm": 60, "auto": false,
		"mag": 5, "reserve": 30, "reload": 4.0, "spread": 0.09, "ads_spread": 0.0, "recoil": 0.06,
		"ads_fov": 20, "scope": true, "speed": 0.86, "model": "barrett", "pierce": 3},
}

## What the Temper Press does to a gun, one line per level (see gun_press.gd). The first is a gun as you buy it.
##   dmg, mag, reserve   times the gun's own numbers
##   cost                what that level costs
##   color               its name on the screen, and the color the steel turns (gun_temper.gd)
const LEVELS := [
	{"mark": "", "dmg": 1.0, "mag": 1.0, "reserve": 1.0, "cost": 0, "color": Color(1, 1, 1)},
	{"mark": " Mk II", "dmg": 2.0, "mag": 1.25, "reserve": 1.5, "cost": 5000, "color": Color(1.0, 0.78, 0.36)},
	{"mark": " Mk III", "dmg": 3.0, "mag": 1.5, "reserve": 1.75, "cost": 10000, "color": Color(0.86, 0.55, 1.0)},
	{"mark": " Mk IV", "dmg": 4.0, "mag": 1.75, "reserve": 2.0, "cost": 20000, "color": Color(0.35, 0.80, 1.0)},
]
const TOP_LEVEL := 3

static var _upgraded := {}

## The knife (V / F): always with you, kills early zombies in one hit.
const KNIFE := {"dmg": 150, "range": 1.9}      # how long it takes: KnifeMoves


static func get_stats(id: String) -> Dictionary:
	return WEAPONS.get(id, WEAPONS["jericho"])


## The same, for a gun that has been through the Temper Press.
static func upgraded(id: String, level: int) -> Dictionary:
	if level <= 0:
		return get_stats(id)
	level = mini(level, TOP_LEVEL)
	var key := tag(id, level)
	if not _upgraded.has(key):
		var up: Dictionary = LEVELS[level]
		var s := get_stats(id).duplicate()
		s["name"] += up["mark"]
		s["dmg"] *= up["dmg"]
		s["mag"] = ceili(s["mag"] * up["mag"])
		s["reserve"] = ceili(s["reserve"] * up["reserve"])
		_upgraded[key] = s
	return _upgraded[key]


## The stats of a gun you're carrying (one of Player.guns).
static func of(gun: Dictionary) -> Dictionary:
	return upgraded(gun.id, gun.get("level", 0))


## Pistols are held in the right hand alone. The left one only comes up to change the magazine.
static func one_handed(id: String) -> bool:
	return get_stats(id)["cls"] == "Pistol"


## A gun and its level in one word, for the network: "m4", or "m4+2".
static func tag(id: String, level: int) -> String:
	return id if level <= 0 else "%s+%d" % [id, level]


static func model_path(id: String) -> String:
	return "res://assets/guns/%s.gltf" % get_stats(id)["model"]
