@tool
class_name PerkMachine
extends Node3D
## A dented vending machine full of combat injectors. Pay, one drops into the hatch, and you jab it into
## your leg (player.gd). Which boost it sells is `perk`; the list is in perks.gd.
## Put one anywhere against a wall; the front is +Z. Everyone can use one at the same time, so online
## there is nothing to settle: the others only hear and see it happen (zombies_game.gd).
## The model comes from tools/perks/build.py, the sign pictures from tools/perks/signs.py.

const SOLID := Vector3(0.78, 1.84, 0.62)
const FLAP_TIME := 0.9

@export_enum("skin", "hands", "trigger", "wind", "legs", "pockets") var perk := "skin":
	set(v):
		perk = v
		if _model:
			_dress()

var game: Node

var _model: Node3D
var _flap: Node3D
var _hinge := Vector3.ZERO
var _light: OmniLight3D
var _inside: OmniLight3D
var _sign: StandardMaterial3D
var _hum: AudioStreamPlayer3D
var _flap_t := 9.0
var _flicker := 1.0
var _flicker_t := randf_range(2.0, 9.0)

static var _glass: StandardMaterial3D


func _ready() -> void:
	_model = make_model(perk)
	add_child(_model)
	_flap = _model.find_child("Flap", true, false)
	_hinge = (_model.find_child("FlapHinge", true, false) as Node3D).position
	_lights()
	_dress()
	if Engine.is_editor_hint():
		return
	var body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = SOLID
	cs.shape = bs
	cs.position.y = SOLID.y * 0.5
	body.add_child(cs)
	add_child(body)
	add_to_group("interactable")
	# an old fridge humming away: you hear a machine before you see it
	_hum = AudioStreamPlayer3D.new()
	_hum.stream = Sfx.streams["perk_hum"].duplicate()
	_hum.stream.loop_mode = AudioStreamWAV.LOOP_FORWARD
	_hum.stream.loop_end = _hum.stream.data.size() / 2
	_hum.unit_size = 1.6
	_hum.max_distance = 12.0
	_hum.position.y = 1.0
	add_child(_hum)
	_hum.play(randf() * 1.5)


## The machine as it looks for one perk: its sign, the colour of the caps behind the glass.
static func make_model(id: String) -> Node3D:
	var m: Node3D = (load("res://assets/perks/machine.gltf") as PackedScene).instantiate()
	paint(m, id)
	return m


static func paint(m: Node3D, id: String) -> StandardMaterial3D:
	var col: Color = Perks.LIST[id]["color"]
	if _glass == null:
		_glass = StandardMaterial3D.new()
		_glass.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_glass.albedo_color = Color(0.55, 0.62, 0.62, 0.10)
		_glass.roughness = 0.08
		_glass.metallic_specular = 0.7
	pane(m, "Lens_glass", _glass)
	var lit := StandardMaterial3D.new()
	lit.albedo_texture = load("res://assets/perks/sign_%s.png" % id)
	lit.albedo_color = Color(0.5, 0.5, 0.5)
	lit.roughness = 0.35
	lit.emission_enabled = true
	lit.emission_texture = lit.albedo_texture
	lit.emission_energy_multiplier = 1.5
	pane(m, "Lens_sign", lit)
	tint_cap(m.find_child("Caps", true, false), col)
	return lit


## The glass and the sign are flat: a plain rectangle where the model has them, so a whole picture fits on it.
static func pane(m: Node3D, part: String, mat: Material) -> void:
	var mi := m.find_child(part, true, false) as MeshInstance3D
	if not mi.mesh is QuadMesh:
		var box := mi.mesh.get_aabb()
		var q := QuadMesh.new()
		q.size = Vector2(box.size.x, box.size.y)
		q.center_offset = box.get_center() + Vector3(0, 0, 0.001)
		mi.mesh = q
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.material_override = mat


## The caps are modelled in light grey, so the perk's colour goes over them like paint.
static func tint_cap(n: Node, col: Color) -> void:
	var mi := n as MeshInstance3D
	for i in mi.mesh.get_surface_count():
		var mat := (mi.mesh.surface_get_material(i) as BaseMaterial3D).duplicate() as BaseMaterial3D
		mat.albedo_color = col.lerp(Color.WHITE, 0.08)
		mi.set_surface_override_material(i, mat)


func _lights() -> void:
	_light = OmniLight3D.new()
	_light.omni_range = 3.6
	_light.position = Vector3(0, 1.45, 0.75)
	add_child(_light)
	# the strip light behind the glass
	_inside = OmniLight3D.new()
	_inside.light_color = Color(0.92, 0.97, 1.0)
	_inside.omni_range = 0.95
	_inside.position = Vector3(-0.08, 1.36, 0.17)
	add_child(_inside)


func _dress() -> void:
	_sign = paint(_model, perk)
	_light.light_color = (Perks.LIST[perk]["color"] as Color).lerp(Color.WHITE, 0.25)


func _process(delta: float) -> void:
	# tired electronics: now and then the light stutters
	_flicker_t -= delta
	if _flicker_t < 0.0:
		_flicker = 0.35 if fmod(_flicker_t * -23.0, 2.0) < 1.0 else 1.0
		if _flicker_t < -0.35:
			_flicker_t = randf_range(4.0, 15.0)
			_flicker = 1.0
	_light.light_energy = 0.9 * _flicker
	_inside.light_energy = 0.8 * _flicker
	if _sign:
		_sign.emission_energy_multiplier = 1.5 * _flicker
	if _flap_t < FLAP_TIME:
		_flap_t += delta
		# knocked open by the injector and your hand, then it slaps back and forth
		var k := clampf(_flap_t / FLAP_TIME, 0, 1)
		var open := sin(k * PI * 3.0) * exp(-k * 3.2) * 62.0
		var turn := Basis(Vector3.RIGHT, deg_to_rad(absf(open) if k < 0.34 else open * 0.6))
		_flap.transform = Transform3D(turn, _hinge - turn * _hinge)


# ---------------------------------------------------------------- using it
func interact_point() -> Vector3:
	return global_transform * Vector3(0, 1.1, 0.30)


func _alone() -> bool:
	return game != null and not game.online


func prompt_text(player: Node) -> String:
	if game == null or player.inject_t >= 0.0:        # nothing for sale outside zombies
		return ""
	var n: String = Perks.LIST[perk]["name"]
	if player.has_perk(perk):
		return "You already have %s" % n.capitalize()
	if _sold_out(player):
		return "Sold out"
	return "Hold [E] for %s [%d]   %s" % [n.capitalize(), Perks.cost(perk, _alone()), Perks.does(perk, _alone())]


func _sold_out(player: Node) -> bool:
	return perk == "wind" and _alone() and player.winds_bought >= Perks.ALONE_MOST


func interact(player: Node) -> void:
	if player.has_perk(perk) or _sold_out(player) or not player.can_inject() or not player.spend(Perks.cost(perk, _alone())):
		Sfx.play("deny", -4.0)
		return
	if perk == "wind" and _alone():
		player.winds_bought += 1
	Sfx.play("buy", -5.0)
	player.start_inject(perk)
	if game:
		game.machine_used(self)


## Everyone runs this: an injector drops into the hatch.
func vend() -> void:
	_flap_t = -0.28               # it first has to fall
	Sfx.play_at("perk_vend", global_position + Vector3.UP * 0.6, 1.0, randf_range(0.97, 1.03))
