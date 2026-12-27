extends RefCounted
## The toolbox build_city.gd draws the city with. Everything is in real meters.
##
## Shapes go into the current group (group()), and each group becomes one mesh, so a whole building is a handful of
## things to draw. Shapes that come back often (window frames, chairs) are made once with model() and put down with put().
## What you can bump into is separate: solid() and slope().

const Mats := "res://maps/city/materials/%s.tres"
const CELL := 0.5                 # size of a cell of indoor light
const LAYER := 1 << 11             # visual layer of the city; lamps indoors leave it out, their light is baked
const X := Vector3.RIGHT
const Y := Vector3.UP
const Z := Vector3.BACK

class Surf:
	var v := PackedVector3Array()
	var n := PackedVector3Array()
	var c := PackedColorArray()
	var uv := PackedVector2Array()
	var uv2 := PackedVector2Array()
	var i := PackedInt32Array()

class Group:
	var name := ""
	var far := 0.0                 # not drawn beyond this distance (0 = always drawn)
	var shadow := true
	var high := false              # upstairs: left out of the minimap
	var surfs := {}                # material name -> Surf
	var puts := {}                 # model name -> [[Transform3D, Color], ...]
	var frame := Transform3D()     # where this group's own space is in the city
	var room := -1                 # lit by this block of indoor light (see indoors()), -1 = the light outside

var root: Node3D                   # the map
var geo: Node3D                    # what the walkable ground is worked out from
var groups := {}
var now: Group
var models := {}                   # name -> [[Mesh, Transform3D], ...]
var frame := Transform3D()         # the space things are drawn in right now: a building's own, or the city's
var room := -1
var doors: Array = []              # every doorway of the city, see door()
var rooms: Array = []              # blocks of indoor light: {"frame", "from", "cells"}
var solids: Array = []             # for the light: everything that blocks it, as [transform of the middle, size]
var lamps: Array = []              # for the light: [position, strength, is it white, reach, room]
var glass: Array = []              # lit windows, which glow a little into the street: [position, strength, white]
var occluders := PackedVector3Array()
var sizes := {}                    # model name -> half width, height, half depth of its solid part
var car_shapes := {}               # car name -> [[corner, corner], ...]
var street_lamps: Array = []       # where the street lamps' light comes from
var rng := RandomNumberGenerator.new()
var tris := 0
var goods := false                 # what's drawn now can be taken: the Unity version hides it once a shelf is looted
var opened := -1                   # 0, 1 or 2: what's drawn now is only there once it's looted, in the Unity version. A thing gets one of the three

var prints := {}                    # name -> [sheet, left, top, width, height, how wide and high it really is]
var _mats := {}
var _body: StaticBody3D
var _shapes := {}
var _drawing: Group = null


# ---------------------------------------------------------------- where things go
func group(name: String, far := 0.0, shadow := true, high := false) -> void:
	if not groups.has(name):
		var g := Group.new()
		g.name = name
		g.far = far
		g.shadow = shadow
		g.high = high
		g.frame = frame
		g.room = room if room >= 0 else -1
		groups[name] = g
	now = groups[name]


## New things to bump into belong to this body from now on.
func body(name: String) -> void:
	_body = StaticBody3D.new()
	_body.name = name
	geo.add_child(_body)
	_body.owner = root
	_body.transform = frame


## Moves into a building's own space. Call it before group() and body().
func enter(f: Transform3D) -> void:
	frame = f
	room = -1


## Everything put in groups from now on is lit by a block of light of its own, from corner to corner.
func indoors(from: Vector3, to: Vector3) -> void:
	room = rooms.size()
	var cells := ((to - from) / CELL).ceil()
	rooms.append({"frame": frame, "from": from, "cells": Vector3i(cells)})


func mat(name: String) -> Material:
	if not _mats.has(name):
		_mats[name] = load(Mats % name) if not name.begins_with("res://") else load(name)
	return _mats[name]


func surf(m: String) -> Surf:
	if goods:
		m += "#goods"
	elif opened >= 0:
		m += "#open%d" % opened
	if not now.surfs.has(m):
		now.surfs[m] = Surf.new()
	return now.surfs[m]


# ---------------------------------------------------------------- shapes
## Four corners, counterclockwise as you look at it: lower left, lower right, upper right, upper left.
func quad(m: String, a: Vector3, b: Vector3, c: Vector3, d: Vector3, col := Color.WHITE, uv := Vector2.ONE, uv2 := Vector2.ZERO, normals: Array = []) -> void:
	var s := surf(m)
	var k := s.v.size()
	s.v.append_array([a, b, c, d])
	if normals.is_empty():
		var n := (c - a).cross(d - b).normalized()
		s.n.append_array([n, n, n, n])
	else:
		s.n.append_array(normals)
	s.c.append_array([col, col, col, col])
	s.uv.append_array([Vector2.ZERO, Vector2(uv.x, 0), uv, Vector2(0, uv.y)])
	s.uv2.append_array([uv2, uv2, uv2, uv2])
	s.i.append_array([k, k + 3, k + 2, k, k + 2, k + 1])


## A printed picture from the shared sheets (tools/city/prints), corners as in quad. part = which piece of the picture.
func printed(name: String, a: Vector3, b: Vector3, c: Vector3, d: Vector3, col := Color.WHITE, part := Rect2(0, 0, 1, 1), normals: Array = []) -> void:
	if prints.is_empty():
		prints = JSON.parse_string(FileAccess.get_file_as_string("res://tools/city/prints/prints.json"))
	if not prints.has(name):
		push_error("WRONG: no print called " + name)
		return
	var q: Array = prints[name]
	quad("uv_" + q[0], a, b, c, d, col.srgb_to_linear(), Vector2.ONE, Vector2.ZERO, normals)
	var lo := Vector2(q[1] + part.position.x * q[3], q[2] + part.position.y * q[4])
	var hi := Vector2(q[1] + part.end.x * q[3], q[2] + part.end.y * q[4])
	var s := surf("uv_" + q[0])
	var k := s.uv.size() - 4
	s.uv[k] = Vector2(lo.x, hi.y)
	s.uv[k + 1] = hi
	s.uv[k + 2] = Vector2(hi.x, lo.y)
	s.uv[k + 3] = lo


## How wide and high a print really is.
func print_size(name: String) -> Vector2:
	if prints.is_empty():
		prints = JSON.parse_string(FileAccess.get_file_as_string("res://tools/city/prints/prints.json"))
	return Vector2(prints[name][5], prints[name][6])


## Moves the corners of the last print: spots on its picture, from 0,0 upper left to 1,1 lower right.
func pin(spots: Array, name: String) -> void:
	var q: Array = prints[name]
	var s := surf("uv_" + q[0])
	for i in 4:
		s.uv[s.uv.size() - 4 + i] = Vector2(q[1] + spots[i].x * q[3], q[2] + spots[i].y * q[4])


func tri(m: String, a: Vector3, b: Vector3, c: Vector3, col := Color.WHITE) -> void:
	var s := surf(m)
	var k := s.v.size()
	var n := (b - a).cross(c - a).normalized()
	s.v.append_array([a, b, c])
	s.n.append_array([n, n, n])
	s.c.append_array([col, col, col])
	s.uv.append_array([Vector2.ZERO, Vector2.RIGHT, Vector2.ONE])
	s.uv2.append_array([Vector2.ZERO, Vector2.ZERO, Vector2.ZERO])
	s.i.append_array([k, k + 2, k + 1])


## A plain box from corner to corner, in the space of `t`. skip = faces to leave out, letters from "lrdubf"
## (left, right, down, up, back = -Z, front = +Z).
func box(m: String, t: Transform3D, a: Vector3, b: Vector3, col := Color.WHITE, skip := "") -> void:
	var p := func(x: float, y: float, z: float) -> Vector3: return t * Vector3(x, y, z)
	var c := col.srgb_to_linear()
	if not "f" in skip: quad(m, p.call(a.x, a.y, b.z), p.call(b.x, a.y, b.z), p.call(b.x, b.y, b.z), p.call(a.x, b.y, b.z), c)
	if not "b" in skip: quad(m, p.call(b.x, a.y, a.z), p.call(a.x, a.y, a.z), p.call(a.x, b.y, a.z), p.call(b.x, b.y, a.z), c)
	if not "r" in skip: quad(m, p.call(b.x, a.y, b.z), p.call(b.x, a.y, a.z), p.call(b.x, b.y, a.z), p.call(b.x, b.y, b.z), c)
	if not "l" in skip: quad(m, p.call(a.x, a.y, a.z), p.call(a.x, a.y, b.z), p.call(a.x, b.y, b.z), p.call(a.x, b.y, a.z), c)
	if not "u" in skip: quad(m, p.call(a.x, b.y, b.z), p.call(b.x, b.y, b.z), p.call(b.x, b.y, a.z), p.call(a.x, b.y, a.z), c)
	if not "d" in skip: quad(m, p.call(a.x, a.y, a.z), p.call(b.x, a.y, a.z), p.call(b.x, a.y, b.z), p.call(a.x, a.y, b.z), c)


## A box with rounded-off edges, which catch the light like real ones do. r = how much is taken off.
## closed: also fills the tiny corners of the smaller ones, for things you stand right in front of.
func soft(m: String, t: Transform3D, a: Vector3, b: Vector3, col := Color.WHITE, r := 0.01, closed := false) -> void:
	r = minf(r, minf(b.x - a.x, minf(b.y - a.y, b.z - a.z)) * 0.45)
	var c := col.srgb_to_linear()
	var mid := (a + b) / 2.0
	var h := (b - a) / 2.0
	var at := func(sx: float, sy: float, sz: float, face: int) -> Vector3:
		var q := Vector3(sx, sy, sz) * (h - Vector3.ONE * r)
		q[face] = signf([sx, sy, sz][face]) * h[face]
		return t * (mid + q)
	if r >= 0.02 or closed:                        # the corners: too small to see on the rest, holes on these
		for k in 8:
			var s := Vector3(1 if k & 1 else -1, 1 if k & 2 else -1, 1 if k & 4 else -1)
			var p := [at.call(s.x, s.y, s.z, 0), at.call(s.x, s.y, s.z, 1), at.call(s.x, s.y, s.z, 2)]
			if s.x * s.y * s.z > 0:
				tri(m, p[0], p[1], p[2], c)
			else:
				tri(m, p[0], p[2], p[1], c)
	var axes := [Vector3.RIGHT, Vector3.UP, Vector3.BACK]
	var dir := func(face: int, s: float) -> Vector3: return (t.basis * (axes[face] * s)).normalized()
	for f in 3:
		var u := (f + 1) % 3
		var w := (f + 2) % 3
		for s: float in [-1.0, 1.0]:
			# the flat face
			var pts := []
			for k: Vector2 in ([Vector2(-1, -1), Vector2(1, -1), Vector2(1, 1), Vector2(-1, 1)] if s > 0 else [Vector2(-1, 1), Vector2(1, 1), Vector2(1, -1), Vector2(-1, -1)]):
				var g := [0.0, 0.0, 0.0]
				g[f] = s
				g[u] = k.x
				g[w] = k.y
				pts.append(at.call(g[0], g[1], g[2], f))
			var n: Vector3 = dir.call(f, s)
			quad(m, pts[0], pts[1], pts[2], pts[3], c, Vector2.ONE, Vector2.ZERO, [n, n, n, n])
			# the edge to the next face around
			for s2: float in [-1.0, 1.0]:
				var g0 := [0.0, 0.0, 0.0]
				g0[f] = s
				g0[u] = s2
				var e := []
				for k: float in [-1.0, 1.0]:
					g0[w] = k
					e.append([at.call(g0[0], g0[1], g0[2], f), at.call(g0[0], g0[1], g0[2], u)])
				var n2: Vector3 = dir.call(u, s2)
				if s * s2 > 0:
					quad(m, e[0][0], e[0][1], e[1][1], e[1][0], c, Vector2.ONE, Vector2.ZERO, [n, n2, n2, n])
				else:
					quad(m, e[1][0], e[1][1], e[0][1], e[0][0], c, Vector2.ONE, Vector2.ZERO, [n, n2, n2, n])


## A round bar or cone from `a` to `b`.
func rod(m: String, t: Transform3D, a: Vector3, b: Vector3, r0: float, r1 := -1.0, col := Color.WHITE, sides := 10, caps := true) -> void:
	if r1 < 0.0:
		r1 = r0
	var c := col.srgb_to_linear()
	var up := (b - a).normalized()
	var x := up.cross(Vector3.FORWARD if absf(up.z) < 0.9 else Vector3.RIGHT).normalized()
	var y := x.cross(up)
	var ring := func(k: int) -> Vector3: return x * cos(TAU * k / sides) + y * sin(TAU * k / sides)
	for k in sides:
		var p: Vector3 = ring.call(k)
		var q: Vector3 = ring.call(k + 1)
		var np := (t.basis * p).normalized()
		var nq := (t.basis * q).normalized()
		quad(m, t * (a + q * r0), t * (a + p * r0), t * (b + p * r1), t * (b + q * r1), c, Vector2.ONE, Vector2.ZERO, [nq, np, np, nq])
		if caps:
			if r1 > 0.001:
				tri(m, t * b, t * (b + q * r1), t * (b + p * r1), c)
			if r0 > 0.001:
				tri(m, t * a, t * (a + p * r0), t * (a + q * r0), c)


## Sweeps an outline around a rectangle, with neat corners: cornices, curbs, coping, skirting boards.
## outline = [Vector2(how far out, how high), ...] from bottom to top. inward: for the inside of a room.
func molding(m: String, r: Rect2, y: float, outline: Array, col := Color.WHITE, inward := false) -> void:
	var c := col.srgb_to_linear()
	var corner := [Vector2(r.position.x, r.end.y), r.end, Vector2(r.end.x, r.position.y), r.position]
	var away := [Vector2(-1, 1), Vector2(1, 1), Vector2(1, -1), Vector2(-1, -1)]
	var s := -1.0 if inward else 1.0
	for i in 4:
		var j := (i + 1) % 4
		for k in outline.size() - 1:
			var a: Vector2 = outline[k]
			var b: Vector2 = outline[k + 1]
			var pts := []
			for q in [[i, a], [j, a], [j, b], [i, b]]:
				var p: Vector2 = corner[q[0]] + away[q[0]] * q[1].x * s
				pts.append(Vector3(p.x, y + q[1].y, p.y))
			if inward:
				quad(m, pts[1], pts[0], pts[3], pts[2], c)
			else:
				quad(m, pts[0], pts[1], pts[2], pts[3], c)


## How wide words() makes them.
func words_wide(text: String, high: float, font := "Oswald-Bold") -> float:
	var tm := TextMesh.new()
	tm.text = text
	tm.font = load("res://assets/fonts/%s.woff2" % font)
	tm.font_size = 64
	tm.pixel_size = high / 52.0
	return tm.get_aabb().size.x


## Letters standing out from a wall. `at` = middle of the word, facing +Z of t.
func words(m: String, t: Transform3D, text: String, high: float, deep := 0.03, col := Color.WHITE, font := "Oswald-Bold", widest := 99.0) -> void:
	var tm := TextMesh.new()
	tm.text = text
	tm.font = load("res://assets/fonts/%s.woff2" % font)
	tm.font_size = 64
	tm.pixel_size = high / 52.0
	tm.depth = deep
	tm.curve_step = 3.0
	var wide := tm.get_aabb().size.x
	if wide > widest:
		t = t * Transform3D(Basis.from_scale(Vector3(widest / wide, widest / wide, 1)), Vector3.ZERO)
	var a := tm.get_mesh_arrays()
	var s := surf(m)
	var k := s.v.size()
	var c := col.srgb_to_linear()
	for i in a[Mesh.ARRAY_VERTEX].size():
		s.v.append(t * a[Mesh.ARRAY_VERTEX][i])
		s.n.append((t.basis * a[Mesh.ARRAY_NORMAL][i]).normalized())
		s.c.append(c)
		s.uv.append(Vector2.ZERO)
		s.uv2.append(Vector2.ZERO)
	for i in a[Mesh.ARRAY_INDEX]:
		s.i.append(k + i)


# ---------------------------------------------------------------- models used many times
## Makes a model once: draw it around 0,0,0 inside `how`.
func model(name: String, how: Callable) -> void:
	if models.has(name):
		return
	var before := now
	now = Group.new()
	how.call()
	var mesh := _mesh(now)
	mesh.resource_name = name
	models[name] = [[mesh, Transform3D()]]
	now = before


## Remembers an opening from `a` to `e` along x of `t`, `high` metres high, for flicker.py. thick = how deep the wall is behind it, 0 = shut.
func door(t: Transform3D, a: float, e: float, high: float, thick: float) -> void:
	var q := frame * t
	doors.append([q.origin.x, q.origin.y, q.origin.z, q.basis.x.x, q.basis.x.z, a, e, high, thick])


## A model from a file, with its materials changed to the city's kind.
func file_model(name: String, path: String, bigger := 1.0, floored := false) -> void:
	if models.has(name):
		return
	var parts := []
	var n: Node3D = (load(path) as PackedScene).instantiate()
	for mi: MeshInstance3D in n.find_children("*", "MeshInstance3D", true, false):
		var t := Transform3D()
		var up: Node = mi
		while up != n:
			t = (up as Node3D).transform * t
			up = up.get_parent()
		var mesh := ArrayMesh.new()
		for s in mi.mesh.get_surface_count():
			var arrays := mi.mesh.surface_get_arrays(s)
			arrays[Mesh.ARRAY_COLOR] = null
			mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays, [], {}, Mesh.ARRAY_FLAG_COMPRESS_ATTRIBUTES)
			mesh.surface_set_material(s, prop_mat(name, s, mi.get_active_material(s)))
		mesh.resource_name = name
		parts.append([_with_lods(mesh), Transform3D(Basis.from_scale(Vector3.ONE * bigger)) * t])
	n.free()
	models[name] = parts
	if floored:                      # stand it on the floor, in the middle of its spot
		var b := bounds(name)
		var c := b.get_center()
		for q in parts:
			q[1] = Transform3D(Basis(), Vector3(-c.x, -b.position.y, -c.z)) * q[1]


func prop_mat(name: String, s: int, from: Material) -> Material:
	if from and from.resource_name.begins_with("car_"):
		return mat(from.resource_name)
	var b := from as BaseMaterial3D
	if b == null or b.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED or b.emission_enabled:
		return from
	var m := ShaderMaterial.new()
	m.shader = load("res://maps/city/city_prop.gdshader")
	m.set_shader_parameter("tint", b.albedo_color)
	if b.albedo_texture:
		m.set_shader_parameter("albedo_tex", b.albedo_texture)
	if b.normal_enabled and b.normal_texture:
		m.set_shader_parameter("normal_tex", b.normal_texture)
	var orm: Texture2D = b.orm_texture if b is ORMMaterial3D else b.roughness_texture
	if orm:
		m.set_shader_parameter("orm_tex", orm)
		m.set_shader_parameter("metal", 1.0 if b is ORMMaterial3D or b.metallic_texture else b.metallic)
		m.set_shader_parameter("has_ao", b.ao_enabled)
	else:
		m.set_shader_parameter("rough", b.roughness)
		m.set_shader_parameter("metal", b.metallic)
	var path := "res://maps/city/materials/props/%s_%d.res" % [name, s]
	DirAccess.make_dir_recursive_absolute("res://maps/city/materials/props")
	ResourceSaver.save(m, path)
	return load(path)


func put(name: String, t: Transform3D, col := Color.WHITE) -> void:
	if name == "computer":                 # not the same thing on every screen
		name = ["computer", "computer_1", "computer_2"][int(absf(t.origin.x * 7.0 + t.origin.z * 13.0)) % 3]
	if not models.has(name):
		push_error("no model " + name)
		return
	if not now.puts.has(name):
		now.puts[name] = []
	now.puts[name].append([t, col.srgb_to_linear()])


func at(x: float, y: float, z: float, turn := 0.0) -> Transform3D:
	return Transform3D(Basis(Vector3.UP, deg_to_rad(turn)), Vector3(x, y, z))


func bounds(name: String) -> AABB:
	var out := AABB()
	for i in models[name].size():
		var b: AABB = models[name][i][1] * models[name][i][0].get_aabb()
		out = b if i == 0 else out.merge(b)
	return out


# ---------------------------------------------------------------- what you bump into
## light: does it block light too (walls do, chairs don't)
func solid(t: Transform3D, a: Vector3, b: Vector3, light := true) -> void:
	var size := (b - a).abs()
	if size.x < 0.005 or size.y < 0.005 or size.z < 0.005:
		return
	var cs := CollisionShape3D.new()
	var key := size.snappedf(0.001)
	if not _shapes.has(key):
		var bs := BoxShape3D.new()
		bs.size = size
		_shapes[key] = bs
	cs.shape = _shapes[key]
	_body.add_child(cs)
	cs.owner = root
	cs.transform = Transform3D(t.basis.orthonormalized(), t * ((a + b) / 2.0))
	if light:
		solids.append([frame * t.orthonormalized() * Transform3D(Basis(), t.basis.get_scale() * ((a + b) / 2.0)), size])


## Something solid with a slanted top.
func slope(pts: PackedVector3Array) -> void:
	var cs := CollisionShape3D.new()
	var sh := ConvexPolygonShape3D.new()
	sh.points = pts
	cs.shape = sh
	_body.add_child(cs)
	cs.owner = root


## A shape you can both see and bump into.
func wall(m: String, t: Transform3D, a: Vector3, b: Vector3, col := Color.WHITE, skip := "") -> void:
	box(m, t, a, b, col, skip)
	solid(t, a, b)


## Hides whatever is behind it from the graphics card. Only for big things without holes.
func hides(box_: AABB) -> void:
	_hides(box_)


func _hides(box_: AABB) -> void:
	var p := box_.position
	var e := box_.end
	var c := [Vector3(p.x, p.y, p.z), Vector3(e.x, p.y, p.z), Vector3(e.x, p.y, e.z), Vector3(p.x, p.y, e.z),
		Vector3(p.x, e.y, p.z), Vector3(e.x, e.y, p.z), Vector3(e.x, e.y, e.z), Vector3(p.x, e.y, e.z)]
	for f in [[0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7], [4, 5, 6, 7]]:
		for k in [0, 1, 2, 0, 2, 3]:
			occluders.append(frame * c[f[k]])


# ---------------------------------------------------------------- lamps
## A lamp whose light on the city is baked. A small real light goes with it for people and guns.
func lamp(p: Vector3, strength: float, white := false, reach := 9.0) -> void:
	lamps.append([frame * p, strength, white, reach, room])
	var o := OmniLight3D.new()
	o.name = "Lamp"
	o.light_color = Color(0.80, 0.92, 1.0) if white else Color(1.0, 0.72, 0.42)
	o.light_energy = strength * 0.8
	o.omni_range = reach
	o.light_cull_mask = 1
	o.shadow_enabled = false
	o.distance_fade_enabled = true
	o.distance_fade_begin = 30.0
	o.distance_fade_length = 10.0
	root.get_node("Lamps").add_child(o)
	o.owner = root
	o.position = frame * p


## A street lamp: a real light with a shadow, for everything.
func street_lamp(p: Vector3) -> void:
	street_lamps.append(p)
	var s := SpotLight3D.new()
	s.name = "Street"
	s.light_color = Color(1.0, 0.70, 0.40)
	s.light_energy = 24.0
	s.light_specular = 0.7
	s.spot_range = 17.0
	s.spot_angle = 68.0
	s.spot_angle_attenuation = 0.7
	s.spot_attenuation = 1.1
	s.shadow_enabled = true
	s.shadow_bias = 0.05
	s.distance_fade_enabled = true
	s.distance_fade_begin = 55.0
	s.distance_fade_length = 20.0
	s.distance_fade_shadow = 28.0
	root.get_node("Lamps").add_child(s)
	s.owner = root
	s.transform = Transform3D(Basis(Vector3.RIGHT, -PI / 2), p)


# ---------------------------------------------------------------- putting it all in the map
func _mesh(g: Group, open := false) -> ArrayMesh:
	var mesh := ArrayMesh.new()
	if not open and g.surfs.keys().any(func(k: String) -> bool: return "#open" in k):
		mesh.set_meta("open", _mesh(g, true))      # kept apart: here in Godot nothing changes when you loot it
	for key: String in g.surfs:
		var s: Surf = g.surfs[key]
		var m := key.get_slice("#", 0)
		if s.v.is_empty() or ("#open" in key) != open:
			continue
		var a := []
		a.resize(Mesh.ARRAY_MAX)
		a[Mesh.ARRAY_VERTEX] = s.v
		a[Mesh.ARRAY_NORMAL] = s.n
		a[Mesh.ARRAY_COLOR] = s.c
		if m.ends_with("window"):
			a[Mesh.ARRAY_TEX_UV] = s.uv
			a[Mesh.ARRAY_TEX_UV2] = s.uv2
		elif m.begins_with("uv_"):
			a[Mesh.ARRAY_TEX_UV] = s.uv
		a[Mesh.ARRAY_INDEX] = s.i
		mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a)
		mesh.surface_set_material(mesh.get_surface_count() - 1, mat(m))
		if m != key:
			mesh.surface_set_name(mesh.get_surface_count() - 1, key.get_slice("#", 1))
		tris += s.i.size() / 3
	return mesh


## Simpler versions for far away.
func _with_lods(mesh: ArrayMesh) -> ArrayMesh:
	var im := ImporterMesh.from_mesh(mesh)
	im.generate_lods(25.0, 60.0, [])
	return im.get_mesh()


## Finds every block of indoor light a place in one big block (they lie side by side on its floor).
func _pack_rooms() -> Vector3i:
	var order := range(rooms.size())
	order.sort_custom(func(a, b): return rooms[a]["cells"].z > rooms[b]["cells"].z)
	const WIDE := 256
	var x := 0
	var z := 0
	var row := 0
	var high := 1
	for i in order:
		var c: Vector3i = rooms[i]["cells"]
		if x + c.x > WIDE:
			x = 0
			z += row
			row = 0
		rooms[i]["at"] = Vector3(x, 0, z)
		x += c.x
		row = maxi(row, c.z)
		high = maxi(high, c.y)
	return Vector3i(WIDE, high, z + row)


## What bake_light.py needs to know.
func save_for_light(path: String, size: Vector3i) -> void:
	var tf := func(t: Transform3D) -> Array: return [t.basis.x.x, t.basis.x.y, t.basis.x.z, t.basis.y.x, t.basis.y.y, t.basis.y.z, t.basis.z.x, t.basis.z.y, t.basis.z.z, t.origin.x, t.origin.y, t.origin.z]
	var v := func(p: Vector3) -> Array: return [p.x, p.y, p.z]
	var out := {"size": [size.x, size.y, size.z],
		"solids": solids.map(func(s): return tf.call(s[0]) + v.call(s[1])),
		"lamps": lamps.map(func(l): return v.call(l[0]) + [l[1], 1 if l[2] else 0, l[3], l[4]]),
		"street": street_lamps.map(func(p): return v.call(p) + [1.0]),
		"glass": glass.map(func(l): return v.call(l[0]) + [l[1], 1 if l[2] else 0]),
		"rooms": rooms.map(func(r): return {"frame": tf.call(r["frame"]), "from": v.call(r["from"]), "cells": [r["cells"].x, r["cells"].y, r["cells"].z], "at": v.call(r["at"])})}
	FileAccess.open(path, FileAccess.WRITE).store_string(JSON.stringify(out))


func finish(folder: String) -> void:
	var size := _pack_rooms()
	save_for_light("user://city_for_light.json", size)
	for key: String in groups:
		var g: Group = groups[key]
		var layers := (LAYER << 1) if g.high else LAYER
		if not g.surfs.is_empty():
			var mesh := _mesh(g)
			var path := "%s/%s.res" % [folder, key]
			ResourceSaver.save(mesh, path, ResourceSaver.FLAG_COMPRESS)
			var mi := MeshInstance3D.new()
			mi.mesh = load(path)
			_place(mi, g, key, layers, mi.mesh.get_aabb())
		var number := 0
		for name in g.puts:
			for part in models[name]:
				var mesh := _saved_model(folder, name, part[0], models[name].find(part))
				# Godot can't keep a MultiMesh without a screen, so the places go along as plain numbers (see city.gd)
				var data := PackedFloat32Array()
				var box_ := AABB()
				for i in g.puts[name].size():
					var t: Transform3D = g.puts[name][i][0] * part[1]
					var c: Color = g.puts[name][i][1]
					var b := t.basis
					data.append_array([b.x.x, b.y.x, b.z.x, t.origin.x, b.x.y, b.y.y, b.z.y, t.origin.y, b.x.z, b.y.z, b.z.z, t.origin.z, c.r, c.g, c.b, c.a])
					box_ = t * mesh.get_aabb() if i == 0 else box_.merge(t * mesh.get_aabb())
				var mi := MultiMeshInstance3D.new()
				mi.set_meta("mesh", mesh)
				mi.set_meta("places", data)
				# so that Unity can hand out every piece of furniture on its own (pack_city.py)
				mi.set_meta("model", [name, models[name].find(part)])
				mi.set_meta("part", part[1])
				if sizes.has(name):
					mi.set_meta("size", sizes[name])
				mi.custom_aabb = box_
				number += 1
				_place(mi, g, "%s_%s_%d" % [key, name, number], layers, box_)


func _place(mi: GeometryInstance3D, g: Group, name: String, layers: int, box_: AABB) -> void:
	mi.name = name.validate_node_name()
	mi.layers = layers
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if g.shadow else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	if g.far > 0.0:
		mi.visibility_range_end = g.far + Vector2(box_.size.x, box_.size.z).length() / 2.0
	root.get_node("Look").add_child(mi)
	mi.owner = root
	mi.transform = g.frame
	# where the shaders look up the light (city.gd passes it on; Godot only saves such numbers when there's a screen)
	var o := g.frame.origin
	var light := {"home": Vector4(o.x, o.y, o.z, g.frame.basis.get_euler().y)}
	if g.room >= 0:
		var r: Dictionary = rooms[g.room]
		light["room_from"] = Vector4(r["from"].x, r["from"].y, r["from"].z, 1.0)
		light["room_at"] = r["at"]
		light["room_cells"] = Vector3(r["cells"])
		if r.has("warm"):
			light["lamp_color"] = r["warm"]
			light["lamp_color_2"] = r["white"]
	mi.set_meta("light", light)


func _saved_model(folder: String, name: String, mesh: Mesh, part: int) -> Mesh:
	var path := "%s/models/%s_%d.res" % [folder, name, part]
	if mesh.resource_path != path:
		DirAccess.make_dir_recursive_absolute(folder + "/models")
		ResourceSaver.save(mesh, path, ResourceSaver.FLAG_COMPRESS)
		mesh.take_over_path(path)
	return mesh
