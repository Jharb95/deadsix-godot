class_name WeaponData
## Every gun's stats, in one place, so they're easy to tune.
##
##  dmg      damage per bullet (zombie health starts at 150)
##  head     headshot multiplier
##  rpm      rounds per minute
##  auto     hold to fire (false = click per shot)
##  pellets  bullets per shot (shotguns)
##  spread   hip-fire spread in radians, ads_spread while aiming
##  recoil   how far the view kicks up per shot (radians)
##  ads_fov  zoom while aiming; scope = sniper scope overlay
##  speed    movement speed multiplier while holding it
##  model    file in assets/guns
##  sound    shot sound (assets/sounds/shot_*.wav)
##  pierce   how many zombies one bullet can go through

const WEAPONS := {
	"jericho": {"name": "Jericho 941", "cls": "Pistol", "dmg": 32, "head": 2.0, "rpm": 420, "auto": false,
		"mag": 12, "reserve": 72, "reload": 1.4, "spread": 0.03, "ads_spread": 0.006, "recoil": 0.02,
		"ads_fov": 66, "speed": 1.08, "model": "Pistol_Full_West", "sound": "pistol"},
	"glock": {"name": "Glock 18", "cls": "Pistol", "dmg": 19, "head": 1.8, "rpm": 1000, "auto": true,
		"mag": 20, "reserve": 100, "reload": 1.5, "spread": 0.05, "ads_spread": 0.016, "recoil": 0.009,
		"ads_fov": 66, "speed": 1.08, "model": "Pistol_Compact_West", "sound": "pistol"},
	"mp5": {"name": "MP5", "cls": "SMG", "dmg": 24, "head": 1.8, "rpm": 800, "auto": true,
		"mag": 30, "reserve": 180, "reload": 2.0, "spread": 0.04, "ads_spread": 0.009, "recoil": 0.007,
		"ads_fov": 60, "speed": 1.04, "model": "SMG_Full_West", "sound": "smg"},
	"uzi": {"name": "Uzi", "cls": "SMG", "dmg": 21, "head": 1.8, "rpm": 950, "auto": true,
		"mag": 32, "reserve": 192, "reload": 1.7, "spread": 0.045, "ads_spread": 0.012, "recoil": 0.008,
		"ads_fov": 62, "speed": 1.06, "model": "SMG_Compact_East", "sound": "smg"},
	"m4": {"name": "M4A1", "cls": "AR", "dmg": 28, "head": 2.0, "rpm": 780, "auto": true,
		"mag": 30, "reserve": 150, "reload": 2.1, "spread": 0.035, "ads_spread": 0.005, "recoil": 0.011,
		"ads_fov": 52, "speed": 0.96, "model": "Rifle_Assault_West", "sound": "rifle"},
	"ak47": {"name": "AK-47", "cls": "AR", "dmg": 34, "head": 2.0, "rpm": 600, "auto": true,
		"mag": 30, "reserve": 150, "reload": 2.3, "spread": 0.038, "ads_spread": 0.007, "recoil": 0.017,
		"ads_fov": 52, "speed": 0.95, "model": "Rifle_Assault_East", "sound": "rifle"},
	"scar": {"name": "SCAR-H", "cls": "AR", "dmg": 45, "head": 2.0, "rpm": 520, "auto": true,
		"mag": 20, "reserve": 120, "reload": 2.4, "spread": 0.035, "ads_spread": 0.005, "recoil": 0.021,
		"ads_fov": 50, "speed": 0.93, "model": "Rifle_Battle_West", "sound": "rifle"},
	"rpk": {"name": "RPK LMG", "cls": "LMG", "dmg": 29, "head": 2.0, "rpm": 720, "auto": true,
		"mag": 75, "reserve": 225, "reload": 3.8, "spread": 0.05, "ads_spread": 0.01, "recoil": 0.011,
		"ads_fov": 54, "speed": 0.87, "model": "Rifle_Battle_East", "sound": "rifle"},
	"m870": {"name": "M870", "cls": "Shotgun", "dmg": 20, "pellets": 10, "head": 1.5, "rpm": 75, "auto": false,
		"mag": 6, "reserve": 36, "reload": 3.0, "spread": 0.075, "ads_spread": 0.055, "recoil": 0.045,
		"ads_fov": 66, "speed": 0.98, "model": "Shotgun_Pump_East", "sound": "shotgun", "pump": true},
	"saiga": {"name": "Saiga-12", "cls": "Shotgun", "dmg": 17, "pellets": 9, "head": 1.5, "rpm": 200, "auto": false,
		"mag": 8, "reserve": 48, "reload": 2.6, "spread": 0.085, "ads_spread": 0.06, "recoil": 0.04,
		"ads_fov": 66, "speed": 0.96, "model": "Shotgun_Auto_East", "sound": "shotgun"},
	"aa12": {"name": "AA-12", "cls": "Shotgun", "dmg": 13, "pellets": 8, "head": 1.5, "rpm": 300, "auto": true,
		"mag": 20, "reserve": 60, "reload": 3.2, "spread": 0.1, "ads_spread": 0.075, "recoil": 0.035,
		"ads_fov": 66, "speed": 0.92, "model": "Shotgun_Auto_West", "sound": "shotgun"},
	"svd": {"name": "SVD Dragunov", "cls": "Sniper", "dmg": 82, "head": 2.6, "rpm": 220, "auto": false,
		"mag": 10, "reserve": 50, "reload": 2.6, "spread": 0.08, "ads_spread": 0.0015, "recoil": 0.03,
		"ads_fov": 30, "scope": true, "speed": 0.92, "model": "Sniper_Rifle_East", "sound": "sniper", "pierce": 2},
	"barrett": {"name": "Barrett .50", "cls": "Sniper", "dmg": 160, "head": 3.0, "rpm": 60, "auto": false,
		"mag": 5, "reserve": 30, "reload": 3.1, "spread": 0.09, "ads_spread": 0.0, "recoil": 0.06,
		"ads_fov": 20, "scope": true, "speed": 0.86, "model": "Sniper_Material_West", "sound": "sniper", "pierce": 3},
}

## The knife (V / F): always with you, kills early zombies in one hit.
const KNIFE := {"dmg": 150, "range": 1.9, "cooldown": 0.55}


static func get_stats(id: String) -> Dictionary:
	return WEAPONS.get(id, WEAPONS["jericho"])


static func model_path(id: String) -> String:
	return "res://assets/guns/%s.gltf" % get_stats(id)["model"]
