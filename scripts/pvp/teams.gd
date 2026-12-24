class_name Teams
## The two PvP teams. Change names and colors here; everything else reads them from this list.
##   color   names, scores and the minimap
##   look    the soldier's model and the arms you see ("" = the normal soldier)
##   cloth   what the uniform is tinted with

const LIST := [
	{"name": "IDF", "color": Color(0.36, 0.66, 1.0), "look": "", "cloth": Color(0.50, 0.76, 1.70)},
	{"name": "PLO", "color": Color(1.0, 0.36, 0.30), "look": "", "cloth": Color(1.25, 0.60, 0.52)},
]


static func title(team: int) -> String:
	return LIST[team]["name"]


static func color(team: int) -> Color:
	return LIST[team]["color"]


static func other(team: int) -> int:
	return 1 - team


static var _cloth := {}      # [material, color] -> the tinted copy, shared by everyone who wears it


## Puts a soldier in the team's colors.
static func dress(model: Node3D, team: int) -> void:
	tint(model, LIST[team]["cloth"])


static func tint(model: Node3D, cloth: Color) -> void:
	for m: MeshInstance3D in model.find_children("*", "MeshInstance3D", true, false):
		if String(m.name).begins_with("Head"):
			continue
		for i in m.mesh.get_surface_count():
			var mat := m.mesh.surface_get_material(i) as BaseMaterial3D
			if mat == null:
				continue
			var key := [mat, cloth]
			if not _cloth.has(key):
				var tinted := mat.duplicate() as BaseMaterial3D
				tinted.albedo_color = cloth
				_cloth[key] = tinted
			m.set_surface_override_material(i, _cloth[key])
