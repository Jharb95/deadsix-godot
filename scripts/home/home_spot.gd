class_name HomeSpot
extends Node3D
## Something you can use at the home base: walk up to it and press E.

var text := ""
var use: Callable
var tall := 1.0


func _init(p_text: String, p_use: Callable, p_tall := 1.0) -> void:
	text = p_text
	use = p_use
	tall = p_tall


func _ready() -> void:
	add_to_group("interactable")


func interact_point() -> Vector3:
	return global_position + Vector3.UP * tall


func prompt_text(_p: Node) -> String:
	return text


func interact(_p: Node) -> void:
	use.call()
