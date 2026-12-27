extends SceneTree
## Writes the loot city out raw, for tools/unity/pack_city.py, which makes the Unity version's lighter copy:
##   godot --headless --path . -s res://tools/unity/dump_city.gd -- /tmp/city
## Positions are in Godot's directions (x right, y up, -z forward).

var _out: String
var _raw: FileAccess
var _all := {"meshes": [], "items": [], "looks": {}, "lights": [], "lamps": [], "solids": [], "raid": {}, "volumes": {}}
var _mesh_ids := {}
var _light_ids := {}


func _initialize() -> void:
	_out = OS.get_cmdline_user_args()[0]
	DirAccess.make_dir_recursive_absolute(_out)
	_raw = FileAccess.open(_out + "/raw.bin", FileAccess.WRITE)
	var city: Node = (load("res://maps/city.scn") as PackedScene).instantiate()
	for n: GeometryInstance3D in city.get_node("Look").get_children():
		_item(n)
	for l: Light3D in city.get_node("Lamps").get_children():
		var spot := l is SpotLight3D
		_all["lamps"].append({"name": String(l.name), "at": _v(l.position), "to": _v(-l.basis.z), "color": [l.light_color.r, l.light_color.g, l.light_color.b],
			"power": l.light_energy, "reach": l.spot_range if spot else l.omni_range, "angle": l.spot_angle if spot else 0.0, "fade": l.distance_fade_begin,
			"ground_only": l.light_cull_mask == 1})
	_solids(city.get_node("Level"), Transform3D())
	for group: Node in city.get_node("Raid").get_children():
		_all["raid"][String(group.name)] = group.get_children().map(func(m: Node3D) -> Dictionary:
			var d := {"at": _v(m.position), "yaw": m.rotation.y}
			for k in m.get_meta_list():
				d[String(k)] = m.get_meta(k)
			return d)
	var start: Node3D = city.get_node("PlayerStart")
	_all["start"] = {"at": _v(start.position), "yaw": start.rotation.y}
	for k in city.get_meta_list():
		var v: Variant = city.get_meta(k)
		_all[String(k)] = _v(v) if v is Vector3 else [v.x, v.y] if v is Vector2 else v
	for side: String in ["outside", "inside"]:
		var strip: Image = load("res://maps/city/light_%s.res" % side)
		var deep: int = strip.get_meta("slices")
		strip.convert(Image.FORMAT_RGB8)
		_all["volumes"][side] = {"size": [strip.get_width(), strip.get_height() / deep, deep], "at": _keep(strip.get_data())}
	FileAccess.open(_out + "/city.json", FileAccess.WRITE).store_string(JSON.stringify(_all))
	print("meshes %d, items %d, looks %d, lights %d, lamps %d, solids %d, raw %.0f MB" % [_all["meshes"].size(), _all["items"].size(), _all["looks"].size(),
		_all["lights"].size(), _all["lamps"].size(), _all["solids"].size(), _raw.get_position() / 1e6])
	city.free()
	quit()


func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


func _keep(bytes: PackedByteArray) -> int:
	var at := _raw.get_position()
	_raw.store_buffer(bytes)
	return at


## One thing in the city, or the same thing in many places.
func _item(n: GeometryInstance3D) -> void:
	var light: Dictionary = n.get_meta("light")
	var key := str(light)
	if not _light_ids.has(key):
		_light_ids[key] = _all["lights"].size()
		var d := {}
		for k: String in light:
			var v: Variant = light[k]
			d[k] = [v.x, v.y, v.z, v.w] if v is Vector4 else [v.x, v.y, v.z] if v is Vector3 else [v.r, v.g, v.b]
		_all["lights"].append(d)
	var many := n is MultiMeshInstance3D
	var mesh: Mesh = n.get_meta("mesh") if many else (n as MeshInstance3D).mesh
	var places := PackedFloat32Array([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 1, 1, 1, 1])
	if many:
		places = n.get_meta("places")
	_all["items"].append({"name": String(n.name), "mesh": _mesh(mesh), "light": _light_ids[key], "end": n.visibility_range_end, "upstairs": n.layers != 1 << 11,
		"shadow": n.cast_shadow != 0, "many": many, "frame": _v(n.basis.x) + _v(n.basis.y) + _v(n.basis.z) + _v(n.position), "places": _keep(places.to_byte_array()), "count": places.size() / 16})
	if n.has_meta("model"):
		var part: Transform3D = n.get_meta("part")
		_all["items"][-1].merge({"model": n.get_meta("model")[0], "part_number": n.get_meta("model")[1], "part": _v(part.basis.x) + _v(part.basis.y) + _v(part.basis.z) + _v(part.origin)})
		if n.has_meta("size"):
			_all["items"][-1]["size"] = _v(n.get_meta("size"))


func _mesh(mesh: Mesh) -> int:
	var key := mesh.get_instance_id()
	if _mesh_ids.has(key):
		return _mesh_ids[key]
	var id: int = _all["meshes"].size()
	_mesh_ids[key] = id
	var parts := []
	var all: Array[Mesh] = [mesh]
	if mesh.has_meta("open"):
		all.append(mesh.get_meta("open"))
	for from in all:
		for s in from.get_surface_count():
			var a := from.surface_get_arrays(s)
			var p := {"look": _look(from.surface_get_material(s)), "corners": (a[Mesh.ARRAY_VERTEX] as PackedVector3Array).size(), "goods": maxi(0, ["", "goods", "open0", "open1", "open2"].find(from.surface_get_name(s) if from is ArrayMesh else ""))}
			p["at"] = _keep((a[Mesh.ARRAY_VERTEX] as PackedVector3Array).to_byte_array())
			p["normal"] = _keep((a[Mesh.ARRAY_NORMAL] as PackedVector3Array).to_byte_array())
			if a[Mesh.ARRAY_COLOR]:
				p["color"] = _keep((a[Mesh.ARRAY_COLOR] as PackedColorArray).to_byte_array())
			if a[Mesh.ARRAY_TEX_UV]:
				p["uv"] = _keep((a[Mesh.ARRAY_TEX_UV] as PackedVector2Array).to_byte_array())
			if a[Mesh.ARRAY_TEX_UV2]:
				p["uv2"] = _keep((a[Mesh.ARRAY_TEX_UV2] as PackedVector2Array).to_byte_array())
			var index: PackedInt32Array = a[Mesh.ARRAY_INDEX] if a[Mesh.ARRAY_INDEX] else PackedInt32Array(range(p["corners"]))
			p["index"] = _keep(index.to_byte_array())
			p["indices"] = index.size()
			parts.append(p)
	_all["meshes"].append({"name": mesh.resource_path.get_file().get_basename(), "parts": parts})
	return id


func _look(m: Material) -> String:
	var title := m.resource_path.get_file().get_basename() if not "::" in m.resource_path else m.resource_path.get_file().replace(".res::", "_")
	if _all["looks"].has(title):
		return title
	var d := {}
	if m is ShaderMaterial:
		d["shader"] = m.shader.resource_path.get_file().get_basename()
		for u: Dictionary in m.shader.get_shader_uniform_list():
			var v: Variant = m.get_shader_parameter(u["name"])
			if v is Texture2D:
				d[u["name"]] = _picture(v, title + "_" + u["name"])
			elif v is Color:
				d[u["name"]] = [v.r, v.g, v.b, v.a]
			elif v != null:
				d[u["name"]] = v
	else:
		var b: BaseMaterial3D = m
		d = {"shader": "plain", "tint": [b.albedo_color.r, b.albedo_color.g, b.albedo_color.b, b.albedo_color.a], "rough": b.roughness, "metal": b.metallic,
			"see_through": b.transparency, "two_sided": b.cull_mode == BaseMaterial3D.CULL_DISABLED, "scale": b.uv1_scale.x}
		if b.emission_enabled:
			d["glow"] = [b.emission.r * b.emission_energy_multiplier, b.emission.g * b.emission_energy_multiplier, b.emission.b * b.emission_energy_multiplier]
		if b.albedo_texture:
			d["albedo_tex"] = _picture(b.albedo_texture, title + "_albedo")
		if b.normal_texture:
			d["normal_tex"] = _picture(b.normal_texture, title + "_normal")
		if b.roughness_texture:
			d["orm_tex"] = _picture(b.roughness_texture, title + "_orm")
	_all["looks"][title] = d
	return title


## Pictures that are files stay where they are; those inside a model are written next to the rest.
func _picture(t: Texture2D, title: String) -> String:
	if t.resource_path != "" and not "::" in t.resource_path:
		return t.resource_path
	var i := t.get_image()
	if i.is_compressed():
		i.decompress()
	var path := _out + "/" + title + ".png"
	i.save_png(path)
	return path


func _solids(n: Node, at: Transform3D) -> void:
	if n is Node3D:
		at = at * (n as Node3D).transform
	if n is CollisionShape3D and n.shape:
		var d := {"at": _v(at.origin), "basis": _v(at.basis.x) + _v(at.basis.y) + _v(at.basis.z), "of": String(n.get_parent().name), "layer": (n.get_parent() as CollisionObject3D).collision_layer}
		if n.shape is BoxShape3D:
			d["size"] = _v(n.shape.size)
		elif n.shape is ConvexPolygonShape3D:
			d["points"] = Array(n.shape.points).map(_v)
		elif n.shape is ConcavePolygonShape3D:
			d["faces"] = Array(n.shape.get_faces()).map(_v)
		elif n.shape is CylinderShape3D:
			d["round"] = [n.shape.radius, n.shape.height]
		else:
			push_error("what is ", n.shape)
		_all["solids"].append(d)
	for c in n.get_children():
		_solids(c, at)
