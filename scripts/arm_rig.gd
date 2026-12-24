class_name ArmRig
extends Node3D
## Your own arms in first person. One pair of arms holds whichever gun is out: the
## shoulders stay with the camera, the hands stay on the gun, and the elbows bend to suit.
## Also moves the gun's magazine, pump and bolt, since the hands work them.

# where the shoulders and elbows are, seen from the camera (x right, y up, -z forward)
const SHOULDER_R := Vector3(0.20, -0.25, 0.10)
const SHOULDER_AIM := Vector3(0.07, -0.30, 0.10)      # one-handed aiming: the arm is stretched out right behind the pistol
const SHOULDER_L := Vector3(-0.10, -0.36, -0.06)
const ELBOW_R := Vector3(0.55, -1.0, 0.15)
const ELBOW_L := Vector3(-0.45, -1.0, 0.0)

# where the left hand goes for a full magazine, in the gun's space: down off the screen
const POUCH := Vector3(-0.16, -0.50, 0.10)

# with a pistol the left hand hangs here, off the screen, until it's needed (seen from the camera)
const LEFT_REST := Vector3(-0.24, -0.46, -0.22)

# and for a shell, seen from the camera, because the gun is tipped far over for those
const BELT := Vector3(-0.17, -0.42, -0.30)

# an armor plate is held by its edge, the same way the M4's magazine is (a bit thinner than
# a plate). This is where the plate sits in that hand.
const PLATE_GRIP := "m4"
const PLATE_IN_HAND := Transform3D(Basis(Vector3(0, 0, 1), Vector3(0, 1, 0), Vector3(-1, 0, 0)), Vector3(0.0125, -0.29, -0.02))

# an injector is held in the fist the knife is held in, needle where the blade is. This turns that fist
# from the knife's direction to the injector's.
const INJECTOR_IN_HAND := Transform3D(Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0)), Vector3(0, -0.0510, 0))

## Which sleeves and gloves, see SoldierLooks. Can change at any time.
var look := "":
	set(v):
		if v != look:
			look = v
			if _scene:
				_wear()

var _scene: Node3D
var _skel: Skeleton3D
var _arm_r: Dictionary
var _arm_l: Dictionary
var _left_now := {}              # the left hand as last posed, seen from the camera
var _left_from := {}             # and as it was when it let go to take the knife
var _knife_was := 0.0


func _ready() -> void:
	_wear()


func _wear() -> void:
	if _scene:
		remove_child(_scene)
		_scene.queue_free()
	var scene := SoldierLooks.arms(look)
	_scene = scene
	add_child(scene)
	_skel = scene.find_child("Skeleton3D", true, false) as Skeleton3D
	for m in scene.find_children("*", "MeshInstance3D", true, false):
		var mi := m as MeshInstance3D
		mi.layers = 2
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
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
	if root.has_meta("Pump"):
		var shell := ShellReload.make_shell()
		for m in shell.get_children():
			(m as MeshInstance3D).layers = 2
		shell.visible = false
		model.add_child(shell)
		root.set_meta("shell", shell)
		var lifter := model.find_child("Lifter", true, false) as Node3D
		if lifter:
			root.set_meta("lifter", lifter)


## Pose both arms for this frame.
## reload: 0..1 while reloading, otherwise -1.  pump: 0..1 after a shot, 1 = done.
## kick: 1 right after a shot, fading to 0.  knife: the knife node, or null.  knife_in: 0..1 how far the hand has gone to it.
## plate, plate_in: the same for the left hand and an armor plate.  empty: the gun was shot dry.
## injector, injector_in: and for a combat injector, held in a fist like the knife.
func pose(id: String, root: Node3D, reload: float, pump: float, kick: float, knife: Node3D, knife_in: float,
		plate: Node3D = null, plate_in := 0.0, empty := false,
		injector: Node3D = null, injector_in := 0.0) -> void:
	var model: Node3D = root.get_meta("model", null)
	if model == null or ArmIK.grip(id, "R").is_empty():
		visible = false
		return
	visible = true
	var gun := root.transform * model.transform          # gun space -> camera space
	var right := ArmIK.grip(id, "R")
	var left := ArmIK.grip(id, "L")
	var rest := {}
	if WeaponData.one_handed(id):
		rest = resting(id, gun)
		left = rest
	var moved := {"Mag": Vector3.ZERO, "Pump": Vector3.ZERO, "Bolt": Vector3.ZERO}
	if root.has_meta("Pump"):                             # pump-action: the hand racks it
		var k := sin(clampf((pump - 0.12) / 0.62, 0.0, 1.0) * PI)
		var back := Vector3(0, 0, 0.075) * k
		moved["Pump"] = back
		moved["Bolt"] = back * 0.8
		left = ReloadMoves.shift(left, back)
	else:
		moved["Bolt"] = Vector3(0, 0, 0.034) * kick
		if empty and id in ReloadMoves.LOCKS_OPEN:
			moved["Bolt"] = Vector3(0, 0, ReloadMoves.BOLTS[id]["back"])
	var mag_seen := true
	var shell = null
	var lifter := 0.0
	if reload >= 0.0:
		var r := ReloadMoves.at(id, model, reload, empty, gun.affine_inverse() * BELT if ShellReload.uses(id) else POUCH, rest)
		left = r["left"]
		right = r["right"]
		moved["Mag"] = r["mag"]
		moved["Bolt"] = Vector3(0, 0, r["bolt"])
		mag_seen = r["mag_seen"]
		shell = r["shell"]
		lifter = r["lifter"]
		if root.has_meta("Pump"):
			moved["Pump"] = Vector3(0, 0, 0.075) * float(r["pump"])
			moved["Bolt"] = (moved["Pump"] as Vector3) * 0.8
			left = ReloadMoves.shift(left, moved["Pump"])
	if root.has_meta("Mag"):
		(root.get_meta("Mag") as Node3D).visible = mag_seen
		ReloadMoves.show_rounds(root.get_meta("Mag"), empty, reload)
	if root.has_meta("lifter"):
		(root.get_meta("lifter") as Node3D).transform = ShellReload.lifter(lifter)
	if root.has_meta("shell"):
		var held := root.get_meta("shell") as Node3D
		held.visible = shell != null
		if shell != null:
			held.transform = shell
	for part in moved:
		if root.has_meta(part):
			(root.get_meta(part) as Node3D).position = root.get_meta(part + "_home") + moved[part]
	var to_skel := _skel.global_transform.affine_inverse() * get_parent_node_3d().global_transform
	var wr: Transform3D = gun * (right["wrist"] as Transform3D)
	var fr: Dictionary = right["fingers"]
	var shoulder := SHOULDER_R
	var elbow := ELBOW_R
	if not rest.is_empty():
		var aimed := 1.0 - smoothstep(0.0, Player.HIP_POS_PISTOL.x, absf(root.position.x))
		shoulder = shoulder.lerp(SHOULDER_AIM, aimed)
		elbow = elbow.lerp(Vector3(0.05, -1.0, 0.15), aimed)
	_place(_arm_r, to_skel, shoulder, wr, elbow, fr)
	var wl: Transform3D = gun * (left["wrist"] as Transform3D)
	var fl: Dictionary = left["fingers"]
	if plate and plate_in > 0.0:
		var pg := ArmIK.grip(PLATE_GRIP, "L_mag")
		var held := {"wrist": plate.transform * (pg["wrist"] as Transform3D), "fingers": pg["fingers"]}
		var c := ArmIK.blend({"wrist": wl, "fingers": fl}, held, plate_in)
		wl = c["wrist"]
		fl = c["fingers"]
	if injector and injector_in > 0.0:
		var ig := ArmIK.grip("knife", "L")
		var fist := {"wrist": injector.transform * INJECTOR_IN_HAND * (ig["wrist"] as Transform3D), "fingers": ig["fingers"]}
		var c := ArmIK.blend({"wrist": wl, "fingers": fl}, fist, injector_in)
		wl = c["wrist"]
		fl = c["fingers"]
	if knife and knife_in > 0.0:
		var kg := ArmIK.grip("knife", "L")
		var there := {"wrist": knife.transform * (kg["wrist"] as Transform3D), "fingers": kg["fingers"]}
		if _knife_was <= 0.0 or knife_in < _knife_was - 0.5:      # a new attack: leave from wherever the hand is, even halfway through a reload
			_left_from = _left_now
		elif knife_in < _knife_was:
			_left_from = {}
		var from := _left_from if not _left_from.is_empty() else {"wrist": wl, "fingers": fl}
		var c := ArmIK.blend(from, there, knife_in)
		wl = c["wrist"]
		fl = c["fingers"]
	_knife_was = knife_in if knife else 0.0
	_left_now = {"wrist": wl, "fingers": fl}
	_place(_arm_l, to_skel, SHOULDER_L, wl, ELBOW_L, fl)


## The left hand when it isn't holding anything: loose, and off the screen. In the gun's space.
static func resting(id: String, gun: Transform3D) -> Dictionary:
	var mag := ArmIK.grip(id, "L_mag")
	var loose := ArmIK.blend(mag, mag, 0.0, 0.45)
	loose["wrist"] = gun.affine_inverse() * Transform3D((mag["wrist"] as Transform3D).basis, LEFT_REST)
	return loose


func _place(arm: Dictionary, to_skel: Transform3D, shoulder: Vector3, wrist: Transform3D, elbow: Vector3, fingers: Dictionary) -> void:
	wrist = wrist.orthonormalized()
	ArmIK.solve(_skel, arm, to_skel * shoulder, to_skel * wrist, to_skel.basis * elbow, true)
	ArmIK.set_fingers(_skel, arm, fingers)
