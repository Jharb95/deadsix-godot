@tool
class_name ArmorBuy
extends WallBuy
## Body armor, or an armor plate to put in it, for sale on a wall.
## The body armor comes empty: buy plates and press G to put them in.

@export_enum("vest", "plate") var item := "vest":
	set(v):
		item = v
		if is_inside_tree():
			_build()


func _validate_property(property: Dictionary) -> void:
	if property.name == "weapon_id":
		property.usage = PROPERTY_USAGE_NONE


func _title() -> String:
	return "Body Armor" if item == "vest" else "Armor Plate"


# taller than a gun's frame, so the vest and the price both fit inside
func _frame_size() -> Vector2:
	return Vector2(1.3, 1.2)


func _label_scale() -> float:
	return 0.0023


func _label_y() -> float:
	return -0.345


func _hang_model() -> void:
	var scene := load("res://assets/armor/%s.gltf" % item) as PackedScene
	if scene == null:
		return
	if item == "vest":
		_hang(scene, 1.45, Vector3(0, 0.2, 0), 0.0)
	else:
		_hang(scene, 1.6, Vector3(0.13, 0.2, 0), -9.0)
		_hang(scene, 1.6, Vector3(-0.1, 0.18, 0.045), 5.0)


## Its back touches the wall and its middle is at `at`.
func _hang(scene: PackedScene, s: float, at: Vector3, tilt: float) -> void:
	var m: Node3D = scene.instantiate()
	_visual.add_child(m)
	var box := _aabb(m)
	var c := box.get_center()
	var turn := Basis(Vector3.BACK, deg_to_rad(tilt)).scaled(Vector3.ONE * s)
	m.transform = Transform3D(turn, at - turn * Vector3(c.x, c.y, box.position.z))


# ---------------------------------------------------------------- buying
func prompt_text(player: Node) -> String:
	if item == "vest":
		if player.has_vest:
			return "You're already wearing body armor"
		return "Hold [E] to buy Body Armor [%d]" % cost
	if player.plates >= Player.MAX_PLATES:
		return "You can't carry any more plates (%d)" % Player.MAX_PLATES
	return "Hold [E] to buy Armor Plate [%d]" % cost + ("" if player.has_vest else "   (goes in Body Armor)")


func interact(player: Node) -> void:
	var full: bool = player.has_vest if item == "vest" else player.plates >= Player.MAX_PLATES
	if full or not player.spend(cost):
		Sfx.play("deny", -4.0)
		return
	Sfx.play("buy", -3.0)
	if item == "plate":
		player.plates += 1
		return
	player.give_vest()
	if player.game and player.game.hud:
		player.game.hud.show_message("", "Press G to put your plates in" if player.plates > 0 else "It's empty. Buy armor plates, then press G to put them in", 4.0)
