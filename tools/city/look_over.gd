extends RefCounted
## Looks over the furnished rooms for things nobody would do: a picture hung across a doorway or window, a chair with its
## back to its desk, small things lying on the floor. build_city.gd prints what it finds.

const HUNG := ["poster_0", "poster_1", "poster_2", "poster_3", "poster_4", "art_frame_landscape", "art_frame_portrait", "wall_clock", "board", "tv", "menu_board",
	"dartboard", "guitar", "key_board", "extinguisher"]
const SEATS := ["chair_dining", "chair_shell_stacking", "chair_arm_modern", "office_chair", "stool_bar_metal"]
const TABLES := ["desk", "table_work", "table_cafe_round", "reception", "teller_desk", "table_coffee_rect", "counter"]

const STANDS := ["low_bench", "plant_stand"]

var kit: RefCounted
var building := ""
var walls: Array = []              # [Transform3D, from, to, bottom, top] of every solid piece of wall, in the building's own space
var leaves: Array = []             # [hinge, end] of the doors that stand open, on the floor
var things: Array = []             # [name, Transform3D, how high its floor is]
var found := 0


func start(name: String) -> void:
	building = name
	walls.clear()
	leaves.clear()
	things.clear()


func finish() -> void:
	for q: Array in things:
		if q[0] in HUNG:
			_picture(q[0], q[1])
		elif q[0] in SEATS:
			_seat(q[0], q[1], q[2])
		elif q[0] in STANDS:
			_stand(q[0], q[1], q[2])


func _say(what: String, t: Transform3D) -> void:
	found += 1
	print("WRONG in %s: %s at %.2f %.2f, %.1f up" % [building, what, t.origin.x, t.origin.z, t.origin.y])


func _picture(name: String, t: Transform3D) -> void:
	var b: AABB = kit.bounds(name)
	var out := t.basis.z.normalized()
	for x: float in [b.position.x + 0.03, b.get_center().x, b.end.x - 0.03]:
		for h: float in [b.position.y + 0.03, b.get_center().y, b.end.y - 0.03]:
			if not _wall_at(t * Vector3(x, h, 0), out):
				_say(name + " without a wall behind all of it", t)
				return
	var a := t * Vector3(b.position.x, 0, 0.02)
	var e := t * Vector3(b.end.x, 0, 0.02)
	for q: Array in leaves:
		if absf(q[2] - t.origin.y) < 2.2 and t.origin.y > q[2] and Geometry2D.segment_intersects_segment(Vector2(a.x, a.z), Vector2(e.x, e.z), q[0], q[1]) != null:
			_say(name + " behind an open door", t)


func _wall_at(p: Vector3, out: Vector3) -> bool:
	for q: Array in walls:
		var t: Transform3D = q[0]
		if absf(t.basis.z.normalized().dot(out)) < 0.95:
			continue
		var i := t.affine_inverse() * p
		if absf(i.z - q[5]) < 0.12 and i.x > q[1] - 0.01 and i.x < q[2] + 0.01 and i.y > q[3] - 0.01 and i.y < q[4] + 0.01:
			return true
	return false


func _seat(name: String, t: Transform3D, ground: float) -> void:
	var near := Vector3.INF
	for q: Array in things:
		if not q[0] in TABLES or absf(q[2] - ground) > 0.5:
			continue
		var b: AABB = kit.bounds(q[0])                  # the nearest bit of the table
		var l: Vector3 = q[1].affine_inverse() * t.origin
		var p: Vector3 = q[1] * Vector3(clampf(l.x, b.position.x, b.end.x), l.y, clampf(l.z, b.position.z, b.end.z))
		if p.distance_to(t.origin) < near.distance_to(t.origin):
			near = p
	var way := near - t.origin
	way.y = 0
	if near == Vector3.INF or way.length() > 1.3 or way.length() < 0.05:
		return
	if name != "stool_bar_metal" and t.basis.z.angle_to(way) > deg_to_rad(40):
		_say("%s turned %d degrees away from its table" % [name, rad_to_deg(t.basis.z.angle_to(way))], t)


func _stand(name: String, t: Transform3D, ground: float) -> void:
	var a: Vector3 = kit.sizes[name]
	for q: Array in things:
		if q[0] == name and q[1] == t or not kit.sizes.has(q[0]) or absf(q[2] - ground) > 0.5 or q[0].begins_with("rug") or q[1].origin.y - ground > 0.4:
			continue
		var b: Vector3 = kit.sizes[q[0]]
		var apart := false
		for axis: Vector3 in [t.basis.x, t.basis.z, q[1].basis.x.normalized(), q[1].basis.z.normalized()]:
			var room := absf(axis.dot(t.basis.x)) * a.x + absf(axis.dot(t.basis.z)) * a.z + absf(axis.dot(q[1].basis.x)) * b.x + absf(axis.dot(q[1].basis.z)) * b.z
			if absf(axis.dot(q[1].origin - t.origin)) > room - 0.03:
				apart = true
		if not apart:
			_say("%s stands in a %s" % [name, q[0]], t)
