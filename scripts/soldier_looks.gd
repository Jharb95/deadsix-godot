class_name SoldierLooks
## What a soldier wears. Every look has the same skeleton, so poses, grips, reloads and
## the PvP hits work for all of them. A new look only needs a line in LIST.
##   body    the soldier others see
##   extra   something worn on top of it (a file with the same skeleton), or ""
##   arms    your own arms in first person

const LIST := {
	"": {"body": "res://assets/characters/Soldier.gltf", "extra": "", "arms": "res://assets/characters/fp_arms.gltf"},
	"idf": {"body": "res://assets/characters/Soldier.gltf", "extra": "res://assets/characters/armbands_blue.gltf",
			"arms": "res://assets/characters/fp_arms.gltf"},
	"plo": {"body": "res://assets/characters/Plo.gltf", "extra": "", "arms": "res://assets/characters/plo_arms.gltf"},
}


## A new soldier in this look.
static func body(look: String) -> Node3D:
	var it: Dictionary = LIST.get(look, LIST[""])
	var model := (load(it["body"]) as PackedScene).instantiate() as Node3D
	if it["extra"] != "":
		var skel := model.find_child("Skeleton3D", true, false) as Skeleton3D
		var worn := (load(it["extra"]) as PackedScene).instantiate()
		for m: MeshInstance3D in worn.find_children("*", "MeshInstance3D", true, false):
			m.owner = null
			m.get_parent().remove_child(m)
			skel.add_child(m)
			m.skeleton = NodePath("..")
		worn.free()
	return model


## A new pair of first-person arms in this look.
static func arms(look: String) -> Node3D:
	return (load(LIST.get(look, LIST[""])["arms"]) as PackedScene).instantiate() as Node3D
