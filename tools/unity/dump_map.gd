extends Node
## Writes where everything on a map is, so the Unity version can build the same place.
##   godot --headless --path . res://tools/unity/dump_map.tscn -- downtown unity/Assets/Downtown/map.json
## Positions and turns are in Godot's directions (x right, y up, -z forward).

var _out := {"models": [], "boxes": [], "solids": [], "lamps": [], "spots": []}


func _ready() -> void:
	var args := OS.get_cmdline_user_args()
	var map: Node = (load(Maps.LIST[args[0]]["scene"]) as PackedScene).instantiate()
	_walk(map, Transform3D())
	FileAccess.open(args[1], FileAccess.WRITE).store_string(JSON.stringify(_out))
	for k in _out:
		print(k, ": ", _out[k].size())
	map.free()
	get_tree().quit()


func _walk(n: Node, at: Transform3D) -> void:
	if n is Node3D:
		at = at * (n as Node3D).transform
	var from := n.scene_file_path
	if from.ends_with(".gltf") or from.ends_with(".glb"):
		_add("models", from.get_file().get_basename(), at)
		return
	if n is WallBuy and not n is ArmorBuy:
		_add("spots", "gun", at, {"what": n.weapon_id, "cost": n.cost})
	elif n is ArmorBuy:
		_add("spots", "armor", at, {"what": n.item, "cost": n.cost})
	elif n is PerkMachine:
		_add("spots", "perk", at, {"what": n.perk})
	elif n is GunPress:
		_add("spots", "press", at)
	elif n is Marker3D:
		var group := n.get_parent().name
		_add("spots", {"ZombieSpawns": "zombie", "BoxSpots": "box"}.get(String(group), String(n.name)), at)
	elif n is OmniLight3D:
		var c: Color = n.light_color
		_add("lamps", n.name, at, {"color": [c.r, c.g, c.b], "power": n.light_energy, "reach": n.omni_range})
	elif n is MeshInstance3D and n.visible:
		var size := Vector3.ZERO
		if n.mesh is BoxMesh:
			size = n.mesh.size
		elif n.mesh is PlaneMesh:
			size = Vector3(n.mesh.size.x, 0.0, n.mesh.size.y)
		else:
			push_warning("not a box: ", n.name)
		var look: Material = n.material_override if n.material_override else n.mesh.surface_get_material(0)
		var about := {"size": [size.x, size.y, size.z], "look": look.resource_path.get_file().get_basename() if look else ""}
		if look is BaseMaterial3D:
			about["color"] = [look.albedo_color.r, look.albedo_color.g, look.albedo_color.b, look.albedo_color.a]
			about["glow"] = [look.emission.r, look.emission.g, look.emission.b] if look.emission_enabled else []
		_add("boxes", n.name, at, about)
	elif n is CollisionShape3D:
		if n.shape is BoxShape3D:
			var s: Vector3 = n.shape.size
			_add("solids", n.get_parent().name, at, {"size": [s.x, s.y, s.z]})
		elif n.shape is ConvexPolygonShape3D:
			var points := []
			for p: Vector3 in n.shape.points:
				points.append_array([p.x, p.y, p.z])
			_add("solids", n.get_parent().name, at, {"points": points})
	for c in n.get_children():
		_walk(c, at)


func _add(list: String, title: String, at: Transform3D, more := {}) -> void:
	var q := at.basis.get_rotation_quaternion()
	var s := at.basis.get_scale()
	var d := {"name": String(title), "at": [at.origin.x, at.origin.y, at.origin.z], "turn": [q.x, q.y, q.z, q.w], "scale": [s.x, s.y, s.z]}
	d.merge(more)
	_out[list].append(d)
