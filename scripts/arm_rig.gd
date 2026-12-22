class_name ArmRig
extends Node3D
## Your own arms in first person. One pair of arms holds whichever gun is out: the
## shoulders stay with the camera, the hands stay on the gun, and the elbows bend to suit.
## Also moves the gun's magazine, pump and bolt, since the hands work them.

# where the shoulders and elbows are, seen from the camera (x right, y up, -z forward)
const SHOULDER_R := Vector3(0.20, -0.25, 0.10)
const SHOULDER_L := Vector3(-0.17, -0.27, -0.03)
const ELBOW_R := Vector3(0.55, -1.0, 0.15)
const ELBOW_L := Vector3(-0.60, -1.0, 0.10)

# these load through the grip, so the magazine slides out along it
const MAG_IN_GRIP := ["glock", "jericho", "uzi"]

# an armor plate is held by its edge, the same way the M4's magazine is (a bit thinner than
# a plate). This is where the plate sits in that hand.
const PLATE_GRIP := "m4"
const PLATE_IN_HAND := Transform3D(Basis(Vector3(0, 0, 1), Vector3(0, 1, 0), Vector3(-1, 0, 0)), Vector3(0.0125, -0.29, -0.02))

var _skel: Skeleton3D
var _arm_r: Dictionary
var _arm_l: Dictionary


func _ready() -> void:
	var scene: Node3D = (load("res://assets/characters/fp_arms.gltf") as PackedScene).instantiate()
	add_child(scene)
	_skel = scene.find_child("Skeleton3D", true, false) as Skeleton3D
	for m in scene.find_children("*", "MeshInstance3D", true, false):
		var mi := m as MeshInstance3D
		mi.layers = 2
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		mi.extra_cull_margin = 2.0           # the bones move the arms a long way from where the mesh was made
	_arm_r = ArmIK.bind(_skel, "R")
	_arm_l = ArmIK.bind(_skel, "L")


## Remember the moving parts of a gun. Called once, when it's picked up.
static func bind_gun(root: Node3D, model: Node3D) -> void:
	root.set_meta("model", model)
	for part in ["Mag", "Pump", "Bolt"]:
		var n := model.find_child(part, true, false) as Node3D
		if n:
			root.set_meta(part, n)
			root.set_meta(part + "_home", n.position)


## Pose both arms for this frame.
## reload: 0..1 while reloading, otherwise -1.  pump: 0..1 after a shot, 1 = done.
## kick: 1 right after a shot, fading to 0.  knife: the knife node, or null.  knife_in: 0..1 how far the hand has gone to it.
## plate, plate_in: the same for the left hand and an armor plate.
func pose(id: String, root: Node3D, reload: float, pump: float, kick: float, knife: Node3D, knife_in: float,
		plate: Node3D = null, plate_in := 0.0) -> void:
	var model: Node3D = root.get_meta("model", null)
	if model == null or ArmIK.grip(id, "R").is_empty():
		visible = false
		return
	visible = true
	var gun := root.transform * model.transform          # gun space -> camera space
	var right := ArmIK.grip(id, "R")
	var left := ArmIK.grip(id, "L")
	var moved := {"Mag": Vector3.ZERO, "Pump": Vector3.ZERO, "Bolt": Vector3.ZERO}
	if root.has_meta("Pump"):                             # pump-action: the hand racks it
		var k := sin(clampf((pump - 0.12) / 0.62, 0.0, 1.0) * PI)
		var back := Vector3(0, 0, 0.075) * k
		moved["Pump"] = back
		moved["Bolt"] = back * 0.8
		left = _shift(left, back)
	else:
		moved["Bolt"] = Vector3(0, 0, 0.034) * kick
	if reload >= 0.0:
		var mag_grip := ArmIK.grip(id, "L_mag")
		if mag_grip.is_empty():
			left = _load_shells(left, reload)
		else:
			var r := _swap_mag(id, left, mag_grip, model, reload)
			left = r[0]
			moved["Mag"] = r[1]
	for part in moved:
		if root.has_meta(part):
			(root.get_meta(part) as Node3D).position = root.get_meta(part + "_home") + moved[part]
	var to_skel := _skel.global_transform.affine_inverse() * get_parent_node_3d().global_transform
	var wr: Transform3D = gun * (right["wrist"] as Transform3D)
	var fr: Dictionary = right["fingers"]
	if knife and knife_in > 0.0:
		var kg := ArmIK.grip("knife", "R")
		var there := {"wrist": knife.transform * (kg["wrist"] as Transform3D), "fingers": kg["fingers"]}
		var b := ArmIK.blend({"wrist": wr, "fingers": fr}, there, knife_in)
		wr = b["wrist"]
		fr = b["fingers"]
	_place(_arm_r, to_skel, SHOULDER_R, wr, ELBOW_R, fr)
	var wl: Transform3D = gun * (left["wrist"] as Transform3D)
	var fl: Dictionary = left["fingers"]
	if plate and plate_in > 0.0:
		var pg := ArmIK.grip(PLATE_GRIP, "L_mag")
		var held := {"wrist": plate.transform * (pg["wrist"] as Transform3D), "fingers": pg["fingers"]}
		var c := ArmIK.blend({"wrist": wl, "fingers": fl}, held, plate_in)
		wl = c["wrist"]
		fl = c["fingers"]
	_place(_arm_l, to_skel, SHOULDER_L, wl, ELBOW_L, fl)


func _place(arm: Dictionary, to_skel: Transform3D, shoulder: Vector3, wrist: Transform3D, elbow: Vector3, fingers: Dictionary) -> void:
	wrist = wrist.orthonormalized()
	ArmIK.solve(_skel, arm, to_skel * shoulder, to_skel * wrist, to_skel.basis * elbow, true)
	ArmIK.set_fingers(_skel, arm, fingers)


static func _shift(p: Dictionary, by: Vector3) -> Dictionary:
	return {"wrist": Transform3D(Basis.IDENTITY, by) * (p["wrist"] as Transform3D), "fingers": p["fingers"]}


## Hand to the magazine, pull it out, bring a fresh one up, back to the handguard.
## Returns [left hand pose, how far the magazine has moved].
func _swap_mag(id: String, hold: Dictionary, mag: Dictionary, model: Node3D, t: float) -> Array:
	var down := Vector3.DOWN
	var grip_node := model.find_child("Grip_R", true, false) as Node3D
	if grip_node and id in MAG_IN_GRIP:
		down = -grip_node.transform.basis.y.normalized()
	var out := smoothstep(0.20, 0.36, t) * (1.0 - smoothstep(0.46, 0.68, t))
	var off := down * 0.32 * out + Vector3(-0.05, 0.0, 0.09) * out * out
	var held := _shift(mag, off)
	var k := smoothstep(0.03, 0.17, t) * (1.0 - smoothstep(0.76, 0.93, t))
	var arc := sin(k * PI)
	var left := ArmIK.blend(hold, held, k, arc * 0.55)
	return [_shift(left, Vector3(-0.045, -0.035, 0.0) * arc), off]


## Pump shotgun: the hand feeds shells in under the receiver, one after another.
func _load_shells(hold: Dictionary, t: float) -> Dictionary:
	var k := smoothstep(0.03, 0.15, t) * (1.0 - smoothstep(0.86, 0.97, t))
	var n := clampf((t - 0.15) / 0.7, 0.0, 1.0) * 4.0
	var c := n - floorf(n)
	var push := smoothstep(0.35, 0.75, c) * (1.0 - smoothstep(0.85, 1.0, c))
	var at := Vector3(-0.01, -0.035 - 0.10 * (1.0 - smoothstep(0.0, 0.35, c)) * (1.0 - push), 0.20 - 0.05 * push)
	var held := _shift(hold, at)
	return ArmIK.blend(hold, held, k, 0.25 * k)
