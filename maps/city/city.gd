extends Node3D
## The loot city. Built by tools/city (see tools/city/README.md); this only hands the light and sky to the materials.

const MATERIALS := "res://maps/city/materials"
const SKY_LIGHT := Vector4(0.16, 0.23, 0.42, 1.35)       # light from the sky, and how strong the lamps indoors are

static var _outside: ImageTexture3D
static var _inside: ImageTexture3D


func _enter_tree() -> void:
	if _outside == null:
		_outside = _volume("res://maps/city/light_outside.res")
		_inside = _volume("res://maps/city/light_inside.res")
	RenderingServer.global_shader_parameter_set("city_sky_light", SKY_LIGHT)
	RenderingServer.global_shader_parameter_set("city_light_outside", _outside)
	RenderingServer.global_shader_parameter_set("city_light_inside", _inside)
	get_viewport().use_occlusion_culling = true
	for mi: GeometryInstance3D in $Look.get_children():
		var light: Dictionary = mi.get_meta("light")
		for k: String in light:
			mi.set_instance_shader_parameter(k, light[k])
		if mi is MultiMeshInstance3D and mi.multimesh == null:
			var m := MultiMesh.new()
			m.transform_format = MultiMesh.TRANSFORM_3D
			m.use_colors = true
			m.mesh = mi.get_meta("mesh")
			var places: PackedFloat32Array = mi.get_meta("places")
			m.instance_count = places.size() / 16
			m.buffer = places
			mi.multimesh = m


func _exit_tree() -> void:
	get_viewport().use_occlusion_culling = false


## The light is kept as one tall picture of slices, because Godot can't save a 3D picture without a screen.
func _volume(path: String) -> ImageTexture3D:
	if not ResourceLoader.exists(path):
		return null
	var strip: Image = load(path)
	var deep: int = strip.get_meta("slices")
	var high := strip.get_height() / deep
	var slices: Array[Image] = []
	for i in deep:
		slices.append(strip.get_region(Rect2i(0, high * i, strip.get_width(), high)))
	var t := ImageTexture3D.new()
	t.create(strip.get_format(), strip.get_width(), high, deep, false, slices)
	return t
