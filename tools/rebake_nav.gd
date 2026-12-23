extends Node
## Works out again where zombies can walk on a finished map, after something solid was added by hand,
## or after build_downtown.gd or build_lab.gd made it anew (those can't see the Temper Press).
##   godot --headless --path . res://tools/rebake_nav.tscn -- downtown lab
func _ready() -> void:
	_go.call_deferred()


func _go() -> void:
	for id in OS.get_cmdline_user_args():
		var map: Node3D = (load(Maps.LIST[id]["scene"]) as PackedScene).instantiate()
		add_child(map)
		var region := map.find_children("*", "NavigationRegion3D", true, false)[0] as NavigationRegion3D
		var nm := region.navigation_mesh
		var before := nm.get_polygon_count()
		var src := NavigationMeshSourceGeometryData3D.new()
		NavigationServer3D.parse_source_geometry_data(nm, src, region)
		NavigationServer3D.bake_from_source_geometry_data(nm, src)
		print("%s: %d walkable pieces, was %d" % [id, nm.get_polygon_count(), before])
		ResourceSaver.save(nm, nm.resource_path)
		map.free()
	get_tree().quit()
