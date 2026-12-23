class_name ReloadMoves
## What the hands, the magazine and the bolt do during a reload. Your own arms (arm_rig.gd) and
## every soldier you can see (soldier_body.gd) both use this, so they always match.
##
## The old magazine is pulled out and let go: it falls and is gone (dropped_mag.gd). The hand then
## goes to a pouch and comes back with a full one. If the gun was shot empty, the bolt or slide is
## worked at the end. Times are shares of the whole reload; the sounds in player.gd use the same.

const REACH := 0.17             # hand is on the magazine
const OUT := 0.20               # it unclips (sound: _out)
const DROP := 0.31              # let go of the old one
const FRESH := 0.45             # a full one is in the hand
const AT_GUN := 0.585           # its top is at the gun
const IN := 0.635               # it clicks in (sound: _in)
const RACK := 0.80              # the bolt starts back (sound at 0.84: _bolt)
const RACKED := 0.86            # and is let go

# these load through the grip, so the magazine slides out along it
const MAG_IN_GRIP := ["glock", "jericho", "uzi"]
# the bolt stays back after the last shot
const LOCKS_OPEN := ["glock", "jericho", "m4", "scar", "svd", "barrett"]
## Working the bolt. hand: which one does it. at: where the wrist is, in the gun's space.
## turn: how the hand is turned from the way it holds the grip (R) or the magazine (L), in degrees.
## back: how far the bolt goes, in metres. "slap": the hand only hits the release button.
## "thumb": the slide is let go with a thumb once both hands are back on the pistol.
const BOLTS := {
	"ak47": {"hand": "R", "at": Vector3(0.105, -0.035, 0.03), "turn": Vector3(0, 0, -25), "back": 0.075},
	"rpk": {"hand": "R", "at": Vector3(0.105, -0.035, 0.03), "turn": Vector3(0, 0, -25), "back": 0.075},
	"saiga": {"hand": "R", "at": Vector3(0.105, -0.035, 0.03), "turn": Vector3(0, 0, -25), "back": 0.075},
	"svd": {"hand": "R", "at": Vector3(0.105, -0.035, -0.01), "turn": Vector3(0, 0, -25), "back": 0.075},
	"barrett": {"hand": "R", "at": Vector3(0.125, -0.035, -0.05), "turn": Vector3(0, 0, -25), "back": 0.09},
	"mp5": {"hand": "L", "at": Vector3(-0.085, -0.03, -0.17), "turn": Vector3(0, 0, -20), "back": 0.07},
	"scar": {"hand": "L", "at": Vector3(-0.095, -0.05, -0.06), "turn": Vector3(0, 0, -20), "back": 0.07},
	"uzi": {"hand": "L", "at": Vector3(-0.08, 0.03, 0.09), "turn": Vector3(0, 0, -60), "back": 0.05},
	"aa12": {"hand": "L", "at": Vector3(-0.08, 0.05, -0.03), "turn": Vector3(0, 0, -60), "back": 0.07},
	"m4": {"hand": "L", "at": Vector3(-0.095, -0.05, 0.03), "turn": Vector3(0, 0, -10), "back": 0.034, "slap": true},
	"glock": {"hand": "thumb", "back": 0.034},
	"jericho": {"hand": "thumb", "back": 0.034},
}


## Which way a gun's magazine comes out.
static func way_out(id: String, model: Node3D) -> Vector3:
	var grip := model.find_child("Grip_R", true, false) as Node3D
	return -grip.transform.basis.y.normalized() if grip and id in MAG_IN_GRIP else Vector3.DOWN


## Everything at moment t (0..1) of a reload. Hand poses are in the gun's space, see ArmIK.grip().
## pouch: where the left wrist goes for a full magazine. empty: the gun was shot dry.
## Returns left, right: hand poses. mag: how far the magazine has moved. mag_seen: is there one to
## show. bolt: how far the bolt is back, in metres. shell: where the shell in the hand is, or null.
static func at(id: String, model: Node3D, t: float, empty: bool, pouch: Vector3) -> Dictionary:
	var left := ArmIK.grip(id, "L")
	var right := ArmIK.grip(id, "R")
	var mag := ArmIK.grip(id, "L_mag")
	var out := {"left": left, "right": right, "mag": Vector3.ZERO, "mag_seen": true, "bolt": 0.0, "pump": 0.0, "shell": null}
	if mag.is_empty():
		_shells(out, left, t, empty, pouch)
		return out
	var way := way_out(id, model)
	var to_pouch := pouch - (mag["wrist"] as Transform3D).origin
	var clear: float = ArmIK.mag_length(id) * 0.55 + 0.02
	var off := way * clear * _go(OUT, DROP, t)
	off = off.lerp(to_pouch, _go(DROP, FRESH - 0.02, t))
	off = off.lerp(way * clear, _go(FRESH, AT_GUN, t))
	off = off.lerp(Vector3.ZERO, smoothstep(AT_GUN, IN, t))
	# a last push, to be sure it's in
	off -= way * 0.006 * sin(clampf((t - IN) / 0.05, 0.0, 1.0) * PI)
	out["mag"] = off if t < DROP or t >= FRESH else Vector3.ZERO
	out["mag_seen"] = t < DROP or t >= FRESH
	var open := smoothstep(DROP - 0.015, DROP + 0.03, t) * (1.0 - smoothstep(FRESH - 0.04, FRESH, t))
	var held := shift(ArmIK.blend(mag, mag, 0.0, open * 0.7), off)

	var b: Dictionary = BOLTS.get(id, {})
	var racks: bool = empty and not b.is_empty() and b["hand"] != "thumb"
	var with_left: bool = racks and b["hand"] == "L"
	var k := smoothstep(0.03, REACH, t) * (1.0 - smoothstep(0.68, 0.83 if id in ["glock", "jericho"] else 0.88, t))
	if not with_left:
		var arc := sin(k * PI)
		out["left"] = shift(ArmIK.blend(left, held, k, arc * 0.5), Vector3(-0.045, -0.035, 0.0) * arc)
	else:
		out["left"] = shift(ArmIK.blend(left, held, smoothstep(0.03, REACH, t), 0.5 * sin(smoothstep(0.03, REACH, t) * PI)),
			Vector3(-0.045, -0.035, 0.0) * sin(smoothstep(0.03, REACH, t) * PI))
	if empty and id in LOCKS_OPEN:
		out["bolt"] = float(b["back"]) * (1.0 - smoothstep(0.84, 0.855, t) if not racks else 1.0)
	if not racks:
		return out
	# working the bolt
	var pull := smoothstep(RACK, RACK + 0.045, t)
	var let_go := smoothstep(RACKED, RACKED + 0.015, t)
	var slap: bool = b.get("slap", false)
	if slap:
		out["bolt"] = float(b["back"]) * (1.0 - smoothstep(0.835, 0.85, t))
	else:
		out["bolt"] = maxf(out["bolt"], b["back"] * pull) * (1.0 - let_go)
	var rest: Dictionary = mag if with_left else right
	var turn := Basis.from_euler((b["turn"] as Vector3) * PI / 180.0 * (1.0 if with_left else -1.0))
	var spot: Vector3 = b["at"]
	if slap:
		spot += Vector3(-0.05, 0, 0) * (1.0 - smoothstep(0.80, 0.838, t)) + Vector3(-0.04, 0, 0) * smoothstep(0.85, 0.88, t)
	else:
		spot += Vector3(0, 0, b["back"]) * pull * (1.0 - let_go * 0.25)
	var on_bolt := {"wrist": Transform3D(turn * (rest["wrist"] as Transform3D).basis, spot), "fingers": rest["fingers"]}
	var there := smoothstep(0.66, RACK - 0.015, t)
	var home := smoothstep(RACKED + 0.015, 0.985, t)
	if with_left:
		var arc := sin(there * PI)
		var reaching := shift(ArmIK.blend(held, on_bolt, there, arc * 0.6), Vector3(-0.05, -0.02, 0.0) * arc)
		arc = sin(home * PI)
		out["left"] = out["left"] if there <= 0.0 else shift(ArmIK.blend(reaching, left, home, arc * 0.5), Vector3(-0.05, -0.03, 0.0) * arc)
	else:
		var on := there * (1.0 - home)
		var arc := sin(on * PI)
		out["right"] = shift(ArmIK.blend(right, on_bolt, on, arc * 0.5), Vector3(0.045, 0.0, 0.0) * arc)
	return out


## Pump shotgun: shells go in under the receiver one after another, then the pump if it was empty.
static func _shells(out: Dictionary, hold: Dictionary, t: float, empty: bool, pouch: Vector3) -> void:
	var k := smoothstep(0.03, 0.15, t) * (1.0 - smoothstep(0.82, 0.90, t))
	var n := clampf((t - 0.15) / 0.7, 0.0, 0.9999) * 4.0
	var c := n - floorf(n)
	var push := smoothstep(0.30, 0.55, c) * (1.0 - smoothstep(0.75, 1.0, c))
	var port := Vector3(-0.012, -0.045, 0.20 - 0.055 * smoothstep(0.35, 0.6, c))
	var away := (pouch - (hold["wrist"] as Transform3D).origin - port) * 0.55
	var off := port + away * (1.0 - push)
	out["left"] = ArmIK.blend(hold, shift(hold, off), k, 0.25 * k)
	if t > 0.15 and t < 0.85 and c > 0.12 and c < 0.62:
		out["shell"] = off + Vector3(0.0, 0.0, -0.05)
	if empty:
		out["pump"] = sin(clampf((t - 0.89) / 0.10, 0.0, 1.0) * PI)


## A magazine that was shot empty has no bullets in it; the new one does. t: -1 when not reloading.
static func show_rounds(mag: Node3D, empty: bool, t: float) -> void:
	var rounds := mag.get_node_or_null("Rounds") as Node3D
	if rounds:
		rounds.visible = not empty or t >= DROP


static func shift(p: Dictionary, by: Vector3) -> Dictionary:
	return {"wrist": Transform3D(Basis.IDENTITY, by) * (p["wrist"] as Transform3D), "fingers": p["fingers"]}


static func _go(from: float, to: float, t: float) -> float:
	return smoothstep(from, to, t)


## A shotgun shell to hold between the fingers.
static func make_shell() -> Node3D:
	var root := Node3D.new()
	for part in [[0.0100, 0.052, Color(0.55, 0.05, 0.04), 0.0, 0.0], [0.0104, 0.014, Color(0.75, 0.58, 0.25), 1.0, 0.031]]:
		var m := CylinderMesh.new()
		m.top_radius = part[0]
		m.bottom_radius = part[0]
		m.height = part[1]
		m.radial_segments = 12
		var mat := StandardMaterial3D.new()
		mat.albedo_color = part[2]
		mat.metallic = part[3]
		mat.roughness = 0.4
		var mi := MeshInstance3D.new()
		mi.mesh = m
		mi.material_override = mat
		mi.rotation.x = PI / 2.0
		mi.position.z = part[4]
		root.add_child(mi)
	return root
