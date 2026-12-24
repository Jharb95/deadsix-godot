extends Node
## Dev tool: after a prop's model has changed, makes the invisible solid boxes in Downtown and Lab Zeta fit it again.
##     godot --headless --path . res://tools/fit_solids.tscn
## Only touches the numbers in the map files that need it, nothing else.

const PROPS := ["FireHydrant", "TrafficBarrier", "PlasticBarrier", "Barrel", "Couch", "Container", "Wheels_Stack", "Planter", "Bollard",
	"Prop_Crate", "Prop_Chest", "Prop_Computer"]


func _ready() -> void:
	for map in ["downtown", "lab_zeta"]:
		var path := "res://maps/%s.tscn" % map
		var text := FileAccess.get_file_as_string(path)
		var scene: Node = (load(path) as PackedScene).instantiate()
		var props: Array[Node3D] = []
		for n: Node3D in scene.find_children("*", "Node3D", true, false):
			var f := n.scene_file_path.get_file()
			if f.ends_with(".gltf") and PROPS.any(func(w: String) -> bool: return f.contains(w)):
				props.append(n)
		var done := 0
		for body: StaticBody3D in scene.find_children("*_col", "StaticBody3D", true, false):
			var cs := body.get_child(0) as CollisionShape3D
			if cs == null or not cs.shape is BoxShape3D:
				continue
			for n in props:
				var gap := _at(body, scene).origin - _at(n, scene).origin
				if Vector2(gap.x, gap.z).length() > 0.45 or gap.y > 2.0 or gap.y < -0.2:
					continue
				var box := LevelPieces.bounds_of(n)
				var t := _at(n, scene)
				t.origin = t * box.get_center()
				var size := box.size * t.basis.get_scale()
				if (cs.shape as BoxShape3D).size.distance_to(size) < 0.02 and body.position.distance_to(t.origin) < 0.02:
					break
				t.basis = t.basis.orthonormalized()
				print("%s: %s %.2v -> %.2v" % [map, n.scene_file_path.get_file(), (cs.shape as BoxShape3D).size, size])
				text = _swap(text, body.name, t, cs.shape.resource_path.get_slice("::", 1), size)
				done += 1
				break
		scene.free()
		var f := FileAccess.open(path, FileAccess.WRITE)
		f.store_string(text)
		f.close()
		print("%s: %d boxes changed" % [map, done])
	get_tree().quit()


## Where a node is, counted from the map (which isn't in the game here).
func _at(n: Node3D, top: Node) -> Transform3D:
	var t := n.transform
	var p := n.get_parent()
	while p != null and p != top:
		if p is Node3D:
			t = (p as Node3D).transform * t
		p = p.get_parent()
	return t


func _swap(text: String, body: String, t: Transform3D, shape: String, size: Vector3) -> String:
	var at := text.find('[node name="%s" type="StaticBody3D"' % body)
	at = text.find("transform = ", at)
	text = text.substr(0, at) + "transform = " + var_to_str(t) + text.substr(text.find("\n", at))
	at = text.find('[sub_resource type="BoxShape3D" id="%s"]' % shape)
	at = text.find("size = ", at)
	return text.substr(0, at) + "size = " + var_to_str(size) + text.substr(text.find("\n", at))
