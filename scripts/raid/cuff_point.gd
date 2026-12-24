class_name CuffPoint
extends Node3D
## On everybody you can see in a raid, for when you're a cop and they have their hands up.

var who: RemotePlayer


func _init(p_who: RemotePlayer) -> void:
	who = p_who


func _ready() -> void:
	add_to_group("interactable")


func interact_point() -> Vector3:
	return who.global_position + Vector3.UP * 1.2


func prompt_text(_p: Node) -> String:
	return "Press E to arrest %s" % who.player_name if who.alive and who.game.can_cuff(who) else ""


func interact(_p: Node) -> void:
	who.game.start_cuffing(who)
