class_name LootBox
extends Node3D
## Something you can search: a container in the city, a body, or a bag somebody dropped.
## The host knows what's inside. Everybody else hears it when they look (see RaidGame._inside).

const ROOM := 30                # stacks that fit
const BLOCKS_PEOPLE := 4        # solid for players, but bullets and computer players pass
const REVEAL := 0.28            # seconds per thing you find

var id := 0
var kind := "crate"
var title := ""
var rich := false
var game: Node
var stacks: Array = []
var rolled := false             # host: it has been decided what's in here
var cracked := false            # this computer: the lock is open
var empty := false

var _tall := 0.5
var _model: Node3D


func _init(p_id: int, p_kind: String, p_title := "", p_rich := false) -> void:
	id = p_id
	kind = p_kind if Loot.TABLES.has(p_kind) else "crate"
	title = p_title if p_title != "" else Loot.TABLES[kind]["name"]
	rich = p_rich


func _ready() -> void:
	add_to_group("interactable")
	if kind == "body":
		_tall = 0.35            # the body itself is on the floor already
	else:
		show_model("duffel" if kind == "bag" else kind)


func show_model(what: String) -> void:
	if _model:
		return
	_model = model(what)
	add_child(_model)
	var box := LevelPieces.bounds_of(_model)
	_tall = box.size.y
	if kind in ["bag", "body", "duffel"]:
		return                  # you step over those
	var body := StaticBody3D.new()
	body.collision_layer = BLOCKS_PEOPLE
	body.collision_mask = 0
	var c := CollisionShape3D.new()
	var b := BoxShape3D.new()
	b.size = box.size
	c.shape = b
	c.position = box.get_center()
	body.add_child(c)
	add_child(body)


static func model(what: String) -> Node3D:
	var path := "res://assets/raid/%s.gltf" % what
	if ResourceLoader.exists(path):
		return (load(path) as PackedScene).instantiate()
	var m := MeshInstance3D.new()       # no model yet
	var b := BoxMesh.new()
	b.size = Vector3(0.7, 0.5, 0.4)
	m.mesh = b
	m.position.y = 0.25
	var root := Node3D.new()
	root.add_child(m)
	return root


## Seconds it takes to get it open.
func slow() -> float:
	return 0.0 if cracked else float(Loot.TABLES[kind].get("slow", 0.0))


func is_city() -> bool:
	return not kind in ["body", "bag"]


## Where you stand to search it.
func front() -> Vector3:
	return global_position + global_basis.z * (0.95 if is_city() else 0.6)


func interact_point() -> Vector3:
	return global_position + Vector3.UP * clampf(_tall * 0.7, 0.3, 0.9)


func prompt_text(_p: Node) -> String:
	return game.box_prompt(self) if game else ""


func interact(_p: Node) -> void:
	game.search(self)
