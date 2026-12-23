class_name LevelEditor
extends Node3D
## The in-game level builder. Pick a piece on the left, click in the world to put it down.
## Everything is saved by itself a moment after you change it.
##
## This file is what happens in the 3D view; the buttons are in level_editor_ui.gd and the
## pieces in level_pieces.gd.

const UNDO_STEPS := 100
const MAX_STROKE := 1024       # most pieces one drag can put down

var id := ""
var data := {}                 # name, size, sky, weather, scenery, edge, ground (the pieces are in `items`)
var items := {}                # number -> piece, like {"p", "x", "y", "z", "r"}. Never changed in place, only replaced
var nodes := {}                # number -> its Node3D
var selected: Array[int] = []
var tool_id := ""              # the piece you're putting down ("" = select and move)
var snap_on := true
var floor_now := 0             # the floor you're building on (0 = ground)
var above_on := true           # show the floors above that one

var ui: LevelEditorUI
var cam: Camera3D
var _yaw := 0.0
var _pitch := deg_to_rad(-50)
var _before_top := []          # where the camera was before the top view

var _next := 1
var _undo: Array[Dictionary] = []
var _redo: Array[Dictionary] = []
var _save_t := -1.0            # seconds until it saves (below 0 = nothing to save)

var _world: Node3D             # ground, edge, sky, what's beyond
var _weather: LevelWeather
var _lines: MeshInstance3D
var _spots := {}               # which piece is exactly where, see _spot()
var _holes_old := false        # stairs or floors changed: work out the openings again
var _ghost: Node3D
var _ghost_rot := 0.0
var _aimed := {}               # where the preview is now, see aim_at()
var _looking := false          # right mouse button held
var _look_moved := 0.0
var _stroke := {}              # pieces of the drag you're drawing: Vector2i -> number
var _stroke_from := {}         # the first piece of it ({} = not drawing)
var _drag := {}                # moving pieces: {"main", "from", "offset", "started"}
var _band_from := Vector2.INF  # corner of the selection rectangle

static var _tints := {}
static var _last_view := []    # so the view is the same when you come back from playing


func _ready() -> void:
	get_tree().paused = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	LevelData.testing = ""
	id = LevelData.editing
	var loaded := LevelData.load_map(id) if id != "" else {}
	if loaded.is_empty():
		loaded = LevelData.blank("My map")
		id = LevelData.add_map(loaded)
		LevelData.editing = id
	data = loaded.duplicate()
	data.erase("items")
	cam = Camera3D.new()
	cam.fov = 60
	cam.far = 1100
	add_child(cam)
	cam.make_current()
	if _last_view.size() == 4 and _last_view[0] == id:
		cam.position = _last_view[1]
		_yaw = _last_view[2]
		_pitch = _last_view[3]
	else:
		cam.position = Vector3(0, data["size"] * 0.5, data["size"] * 0.55)
	_build_world()
	for it: Dictionary in loaded["items"]:
		_add(it)
	ui = LevelEditorUI.new()
	ui.ed = self
	add_child(ui)


func _exit_tree() -> void:
	_last_view = [id, cam.position, _yaw, _pitch]


func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_CLOSE_REQUEST and _save_t >= 0.0:
		save()


var true_light := false        # the surroundings panel is open: show the light and weather as in the game


func set_true_light(on: bool) -> void:
	if on != true_light:
		true_light = on
		_build_world()


func _build_world() -> void:
	if _world:
		_world.free()
	_world = Node3D.new()
	add_child(_world)
	var we := WorldEnvironment.new()
	we.environment = LevelSky.environment(data["sky"])
	_world.add_child(we)
	var sun := LevelSky.sun(data["sky"])
	_world.add_child(sun)
	Settings.apply_quality(we.environment, sun)
	# clear air while building, and never too dark to see what you're doing
	we.environment.volumetric_fog_enabled = false
	we.environment.fog_density = minf(we.environment.fog_density, 0.002)
	if not true_light:
		we.environment.ambient_light_color = we.environment.ambient_light_color.lerp(Color.WHITE, 0.5)
		we.environment.ambient_light_energy = maxf(we.environment.ambient_light_energy, 1.0)
	_weather = null
	if true_light:
		_weather = LevelWeather.new(data["weather"], sun, we.environment, data["size"])
		_world.add_child(_weather)
	_world.add_child(LevelScenery.new(data["scenery"], data["size"], data["sky"]))
	LevelMap.ground(_world, data)
	_lines = _grid()
	_world.add_child(_lines)
	_lines.position.y += floor_now * LevelPieces.STOREY


## Lines on the ground, 2 m apart, brighter every 4 m (the length of a wall).
func _grid() -> MeshInstance3D:
	var half: float = data["size"] / 2.0
	var im := ImmediateMesh.new()
	im.surface_begin(Mesh.PRIMITIVE_LINES)
	for i in range(-int(half), int(half) + 1, 2):
		im.surface_set_color(Color(1, 1, 1, 0.32 if i % 4 == 0 else 0.12))
		for v in [Vector3(i, 0, -half), Vector3(i, 0, half), Vector3(-half, 0, i), Vector3(half, 0, i)]:
			im.surface_add_vertex(v)
	im.surface_end()
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.vertex_color_use_as_albedo = true
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	var mi := MeshInstance3D.new()
	mi.mesh = im
	mi.material_override = m
	mi.position.y = 0.025
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return mi


# ---------------------------------------------------------------- pieces
static func _where(it: Dictionary) -> Transform3D:
	return LevelPieces.where(it)


## A name for "this piece, exactly here", to notice when two would be in the same spot.
static func _spot(it: Dictionary) -> String:
	return "%s %d %d %d %d" % [it["p"], roundi(it["x"] * 10), roundi(it["y"] * 10), roundi(it["z"] * 10), roundi(it["r"])]


func _forget_spot(n: int) -> void:
	if _spots.get(_spot(items[n])) == n:
		_spots.erase(_spot(items[n]))


## Pieces that change the openings in upstairs floors.
func _note_holes(it: Dictionary) -> void:
	if it["p"] == "roof" or LevelPieces.info(it["p"]).has("opens"):
		_holes_old = true


## Opens the floors above stairs and closes openings that aren't needed any more.
func _fit_holes() -> void:
	_holes_old = false
	var holes := LevelPieces.holes_in(items)
	for n in items:
		if items[n]["p"] == "roof" and nodes[n].get_meta("holes", []) != holes.get(n, []):
			_drop_node(n)
			_make_node(n, holes.get(n, []))


func _add(it: Dictionary, n := 0) -> int:
	if n == 0:
		n = _next
		_next += 1
	items[n] = it
	_spots[_spot(it)] = n
	_note_holes(it)
	_make_node(n)
	return n


func _make_node(n: int, holes: Array = []) -> void:
	var it: Dictionary = items[n]
	var node := LevelPieces.make(it["p"], LevelPieces.Mode.EDIT, it.get("c", -1), holes)
	node.transform = _where(it)
	node.set_meta("n", n)
	node.set_meta("holes", holes)
	add_child(node)
	nodes[n] = node
	_show(n)
	if n in selected:
		tint(node, "selected")


func _drop_node(n: int) -> void:
	nodes[n].queue_free()
	# gone right away for the mouse too, not at the end of the frame
	for b: StaticBody3D in nodes[n].find_children("*", "StaticBody3D", true, false):
		b.collision_layer = 0
	nodes.erase(n)


func _take_away(n: int) -> void:
	_note_holes(items[n])
	_forget_spot(n)
	_drop_node(n)
	items.erase(n)


func _replace(n: int, it: Dictionary) -> void:
	if it == items[n]:
		return
	if it["p"] == items[n]["p"] and it.get("c", -1) == items[n].get("c", -1):
		_forget_spot(n)
		items[n] = it
		_spots[_spot(it)] = n
		_note_holes(it)
		nodes[n].transform = _where(it)
		_show(n)
	else:
		_take_away(n)
		_add(it, n)


## Remember how it was, so Undo can go back here. Call before changing anything.
func checkpoint() -> void:
	_undo.append(items.duplicate())
	if _undo.size() > UNDO_STEPS:
		_undo.pop_front()
	_redo.clear()


func changed() -> void:
	_save_t = 1.0
	ui.refresh()


func undo() -> void:
	_step(_undo, _redo)


func redo() -> void:
	_step(_redo, _undo)


func _step(from: Array[Dictionary], to: Array[Dictionary]) -> void:
	if from.is_empty() or busy():
		return
	to.append(items.duplicate())
	var want: Dictionary = from.pop_back()
	for n in items.keys():
		if not want.has(n):
			_take_away(n)
	for n in want:
		if not items.has(n):
			_add(want[n], n)
		else:
			_replace(n, want[n])
	select(selected.filter(func(n): return items.has(n)))
	changed()


## In the middle of a drag.
func busy() -> bool:
	return not _stroke_from.is_empty() or not _drag.is_empty()


## Puts one piece down. Returns its number, or 0 if it can't go there.
func place(it: Dictionary) -> int:
	if items.size() >= LevelData.MAX_ITEMS:
		ui.say("That's the most pieces a map can have (%d)." % LevelData.MAX_ITEMS)
		return 0
	if _taken(it):
		return 0
	if it["p"] == "start":           # there's only one, so it moves
		for n in items.keys():
			if items[n]["p"] == "start":
				_take_away(n)
	return _add(it)


## The same piece is already exactly there.
func _taken(it: Dictionary) -> bool:
	return _spots.has(_spot(it))


# ---------------------------------------------------------------- selecting
func select(list: Array) -> void:
	for n in selected:
		if nodes.has(n):
			tint(nodes[n], "")
	selected.assign(list)
	for n in selected:
		tint(nodes[n], "selected")
	if ui:
		ui.refresh()


func delete_selected() -> void:
	if selected.is_empty() or busy():
		return
	var gone := selected.filter(func(n): return items[n]["p"] != "start")
	if gone.size() < selected.size():
		ui.say("Every map needs its player start. Drag it somewhere else instead.")
	if gone.is_empty():
		return
	checkpoint()
	select([])
	for n in gone:
		_take_away(n)
	changed()


## A copy of what's selected, one step to the side, ready to drag.
func duplicate_selected() -> void:
	if selected.is_empty() or busy():
		return
	checkpoint()
	var fresh := []
	var step := 1.0
	for n in selected:
		step = maxf(step, LevelPieces.info(items[n]["p"]).get("line", LevelPieces.info(items[n]["p"]).get("area", 1.0)))
	for n in selected:
		if items[n]["p"] == "start":
			continue
		var it: Dictionary = items[n].duplicate()
		var side := Vector3.RIGHT
		if LevelPieces.info(it["p"]).has("on_wall"):
			side = _where(it).basis.x * 1.75      # stays on its wall
		else:
			side *= step
		it["x"] += side.x
		it["z"] += side.z
		if not _inside(it):
			it["x"] -= side.x * 2.0
			it["z"] -= side.z * 2.0
		if not _inside(it):
			continue
		var made := place(it)
		if made:
			fresh.append(made)
	if fresh.is_empty():
		_undo.pop_back()
		ui.say("There's no room next to it for a copy.")
		return
	select(fresh)
	changed()


## Moves what's selected up or down a floor, or puts a copy there. Then goes to that floor.
func shift_floor(by: int, copy := false) -> void:
	if selected.is_empty() or busy():
		return
	var fresh := {}
	for n in selected:
		if copy and items[n]["p"] == "start":
			continue
		var it: Dictionary = items[n].duplicate()
		it["y"] = snappedf(it["y"] + by * LevelPieces.STOREY, 0.01)
		var f := LevelPieces.floor_of(it)
		if it["y"] < 0.0 or f >= LevelPieces.MAX_FLOORS:
			ui.say("There's no floor there." if by < 0 else "A building can have %d floors." % LevelPieces.MAX_FLOORS)
			return
		fresh[n] = it
	if copy and items.size() + fresh.size() > LevelData.MAX_ITEMS:
		ui.say("That's more pieces than a map can have (%d)." % LevelData.MAX_ITEMS)
		return
	checkpoint()
	var to := clampi(floor_now + by, 0, LevelPieces.MAX_FLOORS - 1)
	if copy:
		var made := []
		for n in fresh:
			if not _taken(fresh[n]):
				made.append(_add(fresh[n]))
		set_floor(to)
		select(made)
	else:
		for n in fresh:
			_replace(n, fresh[n])
		set_floor(to)
	changed()


func set_price(n: int, cost: int) -> void:
	if items.has(n) and items[n].get("c", LevelPieces.info(items[n]["p"])["cost"]) != cost:
		checkpoint()
		var it: Dictionary = items[n].duplicate()
		it["c"] = cost
		_replace(n, it)
		changed()


## R: turns the preview, or everything selected around its middle.
func turn(dir := 1.0) -> void:
	if tool_id != "":
		_ghost_rot = fposmod(_ghost_rot + dir * LevelPieces.info(tool_id).get("turn", 0.0), 360.0)
		return
	if selected.is_empty() or busy():
		return
	var free := selected.filter(func(n): return not LevelPieces.info(items[n]["p"]).has("on_wall"))
	if free.is_empty():
		ui.say("Guns face away from their wall. Drag it to another wall to turn it.")
		return
	var step: float = LevelPieces.info(items[free[0]]["p"])["turn"] if selected.size() == 1 else 90.0
	var mid := Vector3.ZERO
	if selected.size() > 1:
		var box := AABB(_where(items[selected[0]]).origin, Vector3.ZERO)
		for n in selected:
			box = box.expand(_where(items[n]).origin)
		mid = box.get_center().snappedf(2.0)
	else:
		mid = _where(items[selected[0]]).origin
	var by := deg_to_rad(step * dir)
	var fresh := {}
	for n in selected:
		var it: Dictionary = items[n].duplicate()
		var p := mid + (Vector3(it["x"], 0, it["z"]) - Vector3(mid.x, 0, mid.z)).rotated(Vector3.UP, by)
		it["x"] = p.x
		it["z"] = p.z
		it["r"] = fposmod(it["r"] + step * dir, 360.0)
		if not _inside(it):
			ui.say("There's no room to turn it this close to the edge.")
			return
		fresh[n] = it
	checkpoint()
	for n in fresh:
		_replace(n, fresh[n])
	changed()


func _inside(it: Dictionary) -> bool:
	var half: float = data["size"] / 2.0 + 0.01
	return absf(it["x"]) <= half and absf(it["z"]) <= half


# ---------------------------------------------------------------- looks
## "" = normal, "selected" = yellow, "good" / "bad" = the preview.
func tint(n: Node3D, how: String) -> void:
	if how != "" and not _tints.has(how):
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.albedo_color = {"selected": Color(1.0, 0.8, 0.2, 0.4), "good": Color(0.3, 1.0, 0.5, 0.35), "bad": Color(1.0, 0.2, 0.15, 0.55)}[how]
		_tints[how] = m
	for g: MeshInstance3D in n.find_children("*", "MeshInstance3D", true, false):
		g.material_overlay = _tints.get(how)


## Show or hide everything above the floor you're on, its ceiling included.
func set_above(on: bool) -> void:
	above_on = on
	for n in nodes:
		_show(n)
	if not on:
		select(selected.filter(func(n): return nodes[n].visible))
	ui.refresh()


func _show(n: int) -> void:
	var node: Node3D = nodes[n]
	var on: bool = above_on or items[n]["y"] < floor_now * LevelPieces.STOREY + LevelPieces.WALL_H - 0.1
	if on == node.visible and (on or node.has_meta("off")):
		return
	node.visible = on
	node.set_meta("off", not on)
	for b: StaticBody3D in node.find_children("*", "StaticBody3D", true, false):
		if not b.has_meta("layer"):
			b.set_meta("layer", b.collision_layer)
		b.collision_layer = b.get_meta("layer") if on else 0


## Go to another floor. What's above it is hidden so you can see what you're doing.
func set_floor(f: int) -> void:
	f = clampi(f, 0, LevelPieces.MAX_FLOORS - 1)
	if f == floor_now or busy():
		return
	var up := (f - floor_now) * LevelPieces.STOREY
	floor_now = f
	_lines.position.y += up
	_move_cam(Vector3.UP * up)
	set_above(tool_id != "" and LevelPieces.info(tool_id).has("lift"))


func set_tool(piece: String) -> void:
	_end_stroke()
	tool_id = piece
	if _ghost:
		_ghost.queue_free()
		_ghost = null
	if piece != "":
		select([])
		if LevelPieces.info(piece).has("lift") and not above_on:
			set_above(true)
		_ghost = LevelPieces.make(piece, LevelPieces.Mode.GHOST)
		_ghost.visible = false
		add_child(_ghost)
		for g: GeometryInstance3D in _ghost.find_children("*", "GeometryInstance3D", true, false):
			g.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			g.transparency = 0.25
	_aimed = {}
	ui.refresh()


# ---------------------------------------------------------------- where the mouse points
func _ray(from: Vector3, to: Vector3, mask: int, skip: Array[RID] = []) -> Dictionary:
	return get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(from, to, mask, skip))


func _snap(v: float, step: float) -> float:
	return snappedf(v, step if snap_on else 0.05)


## Where `piece` would go if you clicked at `mouse` (a spot on the screen).
## {"ok": can it go there, "it": the piece, "why": what's wrong}, or {} if you're pointing at the sky.
## `offset` keeps a piece you drag at the same distance from the mouse; `skip` is what to look through.
## `on` is the floor it goes on; -1 = the one you're building.
func aim_at(piece: String, mouse: Vector2, rot: float, offset := Vector3.ZERO, skip: Array[RID] = [], on := -1) -> Dictionary:
	var p := LevelPieces.info(piece)
	var base: float = (floor_now if on < 0 else on) * LevelPieces.STOREY
	var from := cam.project_ray_origin(mouse)
	var to := from + cam.project_ray_normal(mouse) * 1000.0
	if p.has("on_wall"):
		return _aim_wall(piece, from, to, skip)
	var at: Vector3
	if p.has("lift"):
		var hit: Variant = Plane(Vector3.UP, base + p["lift"]).intersects_segment(from, to)
		if hit == null:
			return {}
		at = hit + offset
	else:
		var hit := _ray(from, to, LevelPieces.STAND, skip)
		if p.has("hug"):
			var wall := _ray(from, to, 1, skip)
			if not wall.is_empty() and wall["collider"].has_meta("wall") and absf(wall["normal"].y) < 0.3:
				var n: Vector3 = wall["normal"]
				var w: Vector3 = wall["position"] + n * p["hug"]
				w = _slide(w, n, 0.5)
				return _done(piece, Vector3(w.x, _floor_under(w, skip), w.z), rad_to_deg(atan2(n.x, n.z)))
		# walls, floors and stairs stay on the floor you're building, even over a gap or in front of a roof
		var building: bool = p.has("line") or p.has("area") or p.has("run") or p.has("set") or p.get("make", "") == "pillar"
		if building and (hit.is_empty() or hit["position"].y < base - 0.05 or hit["position"].y > base + 3.8):
			var flat: Variant = Plane(Vector3.UP, base).intersects_segment(from, to)
			if flat == null:
				return {}
			hit = {"position": flat, "normal": Vector3.UP}
		if hit.is_empty():
			return {}
		at = hit["position"] + offset
		if hit["normal"].y < 0.5:                     # the side of a container: stand next to it
			at += hit["normal"] * 0.4
		if building:
			at.x = _snap(at.x, p["snap"])
			at.z = _snap(at.z, p["snap"])
			at.y = maxf(_floor_under(at + Vector3.UP * 0.3, skip), base)
			return _done(piece, at, rot)
	at.x = _snap(at.x, p["snap"])
	at.z = _snap(at.z, p["snap"])
	at.y = base + p["lift"] if p.has("lift") else _floor_under(at + Vector3.UP * 0.3, skip)
	return _done(piece, at, rot)


func _done(piece: String, at: Vector3, rot: float) -> Dictionary:
	var it := LevelData.piece(piece, snappedf(at.x, 0.01), snappedf(at.z, 0.01), fposmod(rot, 360.0), snappedf(at.y, 0.01))
	if not _inside(it):
		return {"ok": false, "it": it, "why": "That's outside the map."}
	return {"ok": true, "it": it, "why": ""}


## Moves a spot on a wall to the nearest grid line along that wall.
func _slide(p: Vector3, n: Vector3, step: float) -> Vector3:
	var along := Vector3(n.z, 0, -n.x).normalized()
	var d := p.dot(along)
	return p + along * (_snap(d, step) - d)


func _floor_under(p: Vector3, skip: Array[RID] = []) -> float:
	var hit := _ray(p + Vector3.UP * 0.05, p + Vector3.DOWN * 60.0, LevelPieces.STAND, skip)
	return hit["position"].y if not hit.is_empty() else 0.0


func _aim_wall(piece: String, from: Vector3, to: Vector3, skip: Array[RID]) -> Dictionary:
	var hit := _ray(from, to, 1, skip)
	if hit.is_empty():
		return {}
	var n: Vector3 = hit["normal"]
	if not hit["collider"].has_meta("wall") or absf(n.y) > 0.3:
		var lying := LevelData.piece(piece, hit["position"].x, hit["position"].z, rad_to_deg(cam.rotation.y), hit["position"].y + 1.0)
		return {"ok": false, "it": lying, "why": "This hangs on a wall. Point at a wall."}
	var at: Vector3 = _slide(hit["position"] + n * 0.03, n, 0.25)
	at.y = _floor_under(at + n * 0.3, skip) + 1.45
	var out := _done(piece, at, rad_to_deg(atan2(n.x, n.z)))
	# the whole frame needs wall behind it, not a door or a window
	var along := Vector3(n.z, 0, -n.x)
	for s in [-0.55, 0.0, 0.55]:
		var spot: Vector3 = at + along * s
		var back := _ray(spot + n * 0.2, spot - n * 0.3, 1, skip)
		if back.is_empty() or not back["collider"].has_meta("wall"):
			return {"ok": false, "it": out["it"], "why": "There isn't enough wall here to hang it on."}
	return out


## The number of the piece under the mouse (0 = none).
func piece_under(mouse: Vector2) -> int:
	var from := cam.project_ray_origin(mouse)
	var hit := _ray(from, from + cam.project_ray_normal(mouse) * 1000.0, LevelPieces.PICK)
	if hit.is_empty():
		return 0
	var n: Node = hit["collider"]
	while n and not n.has_meta("n"):
		n = n.get_parent()
	return n.get_meta("n") if n else 0


# ---------------------------------------------------------------- mouse
func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		_click(event)
	elif event is InputEventMouseMotion:
		if _looking:
			_look_moved += event.relative.length()
			if _look_moved > 6.0:
				_yaw -= event.relative.x * 0.004
				_pitch = clampf(_pitch - event.relative.y * 0.004, -PI / 2, PI / 3)
				_before_top = []
		else:
			_mouse_moved(event.position)
	elif event is InputEventKey and event.pressed and not event.echo:
		_key(event)


func _click(event: InputEventMouseButton) -> void:
	get_viewport().gui_release_focus()
	match event.button_index:
		MOUSE_BUTTON_LEFT:
			if event.pressed:
				_press(event.position, event.shift_pressed or event.ctrl_pressed)
			else:
				_release(event.position)
		MOUSE_BUTTON_RIGHT:
			_looking = event.pressed
			if event.pressed:
				_look_moved = 0.0
			elif _look_moved <= 6.0:         # a quick click: put the tool away
				set_tool("")
		MOUSE_BUTTON_MIDDLE:
			var n := piece_under(event.position)
			if event.pressed and n:
				var it: Dictionary = items[n]
				set_tool(it["p"])
				_ghost_rot = it["r"]
				ui.show_piece(it["p"])
		MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN:
			var dir := cam.project_ray_normal(event.position) * (1.0 if event.button_index == MOUSE_BUTTON_WHEEL_UP else -1.0)
			_move_cam(dir * maxf((cam.position.y - floor_now * LevelPieces.STOREY) * 0.12, 0.8))


func _press(mouse: Vector2, more: bool) -> void:
	if tool_id != "":
		_start_stroke(aim_at(tool_id, mouse, _ghost_rot))
		return
	var n := piece_under(mouse)
	if n == 0:
		if not more:
			select([])
		_band_from = mouse
		return
	if more:
		select(selected.filter(func(o): return o != n) if n in selected else selected + [n])
		return
	if not n in selected:
		select([n])
	# ready to drag it
	var aim := aim_at(items[n]["p"], mouse, items[n]["r"], Vector3.ZERO, _bodies(selected), LevelPieces.floor_of(items[n]))
	var off := Vector3.ZERO
	if not aim.is_empty() and not LevelPieces.info(items[n]["p"]).has("on_wall"):
		off = Vector3(items[n]["x"] - aim["it"]["x"], 0, items[n]["z"] - aim["it"]["z"])
	_drag = {"main": n, "from": mouse, "offset": off, "started": false, "was": items.duplicate()}


func _mouse_moved(mouse: Vector2) -> void:
	if not _stroke_from.is_empty():
		_pull_stroke(aim_at(tool_id, mouse, _stroke_from["r"]))
	elif not _drag.is_empty():
		if _drag["started"] or mouse.distance_to(_drag["from"]) > 6.0:
			_pull_selected(mouse)
	elif _band_from != Vector2.INF:
		ui.show_band(Rect2(_band_from, mouse - _band_from).abs())


func _release(mouse: Vector2) -> void:
	_end_stroke()
	if not _drag.is_empty():
		var moved: bool = _drag["started"]
		_drag = {}
		if moved:
			changed()
	if _band_from != Vector2.INF:
		var band := Rect2(_band_from, mouse - _band_from).abs()
		_band_from = Vector2.INF
		ui.show_band(Rect2())
		if band.size.length() > 8.0:
			var inside := selected.duplicate()
			for n in nodes:
				var mid: Vector3 = nodes[n].position + Vector3.UP * 0.5
				if nodes[n].visible and not cam.is_position_behind(mid) and band.has_point(cam.unproject_position(mid)) and not n in inside:
					inside.append(n)
			select(inside)


func _bodies(list: Array) -> Array[RID]:
	var out: Array[RID] = []
	for n in list:
		for b: StaticBody3D in nodes[n].find_children("*", "StaticBody3D", true, false):
			out.append(b.get_rid())
	return out


func _pull_selected(mouse: Vector2) -> void:
	var main: int = _drag["main"]
	var was: Dictionary = _drag["was"]
	var aim := aim_at(items[main]["p"], mouse, was[main]["r"], _drag["offset"], _bodies(selected), LevelPieces.floor_of(was[main]))
	if aim.is_empty() or not aim["ok"]:
		ui.say(aim.get("why", ""))
		return
	if not _drag["started"]:
		checkpoint()
		_drag["started"] = true
	var to: Dictionary = aim["it"]
	var by := Vector3(to["x"] - was[main]["x"], to["y"] - was[main]["y"], to["z"] - was[main]["z"])
	var fresh := {}
	for n in selected:
		var it: Dictionary = was[n].duplicate()
		it["x"] += by.x
		it["z"] += by.z
		it["y"] = maxf(it["y"] + by.y, 0.0)
		if n == main and LevelPieces.info(it["p"]).has("on_wall"):
			it["r"] = to["r"]
		if not _inside(it):
			ui.say("That's outside the map.")
			return
		fresh[n] = it
	for n in fresh:
		_replace(n, fresh[n])


# ---- drawing: click puts down one, dragging pulls out a row of walls or an area of floor
func _start_stroke(aim: Dictionary) -> void:
	if aim.is_empty():
		return
	if not aim["ok"]:
		ui.say(aim["why"])
		Sfx.play("deny", -8.0)
		return
	checkpoint()
	if LevelPieces.info(tool_id).has("set"):
		_place_set(aim["it"])
		return
	var n := place(aim["it"])
	if n == 0:
		_undo.pop_back()
	else:
		Sfx.play("ui_click", -6.0)
	_stroke_from = aim["it"]
	_stroke = {Vector2i.ZERO: n}


## A ready-made building: every piece of it, selected so you can drag it as one.
func _place_set(at: Dictionary) -> void:
	var made := []
	var all_of_it := LevelPieces.ready_made(LevelPieces.info(at["p"])["set"])
	if items.size() + all_of_it.size() > LevelData.MAX_ITEMS:
		_undo.pop_back()
		ui.say("There's no room for that many more pieces (%d at most)." % LevelData.MAX_ITEMS)
		return
	for part: Dictionary in all_of_it:
		var t := _where(at) * _where(part)
		var it := part.duplicate()
		it["x"] = snappedf(t.origin.x, 0.01)
		it["y"] = snappedf(t.origin.y, 0.01)
		it["z"] = snappedf(t.origin.z, 0.01)
		it["r"] = fposmod(part["r"] + at["r"], 360.0)
		if not _inside(it):
			for n in made:
				_take_away(n)
			_undo.pop_back()
			ui.say("It doesn't fit here. Keep it away from the edge of the map.")
			return
		var n := place(it)
		if n:
			made.append(n)
	Sfx.play("ui_click", -6.0)
	set_tool("")
	if not above_on:
		set_above(true)
	select(made)
	changed()


func _pull_stroke(aim: Dictionary) -> void:
	var p := LevelPieces.info(tool_id)
	if aim.is_empty() or not (p.has("line") or p.has("area")):
		return
	var step: float = p.get("line", p.get("area", 4.0))
	var base := Basis(Vector3.UP, deg_to_rad(_stroke_from["r"]))
	var gap := base.inverse() * Vector3(aim["it"]["x"] - _stroke_from["x"], 0, aim["it"]["z"] - _stroke_from["z"])
	var end := Vector2i(roundi(gap.x / step), roundi(gap.z / step) if p.has("area") else 0)
	if (absi(end.x) + 1) * (absi(end.y) + 1) > MAX_STROKE:
		return
	var want := {}
	for i in absi(end.x) + 1:
		for k in absi(end.y) + 1:
			want[Vector2i(i * signi(end.x), k * signi(end.y))] = true
	for cell: Vector2i in _stroke.keys():
		if not want.has(cell):
			if _stroke[cell]:
				_take_away(_stroke[cell])
			_stroke.erase(cell)
	for cell: Vector2i in want:
		if _stroke.has(cell):
			continue
		var at := base * Vector3(cell.x * step, 0, cell.y * step)
		var it := _stroke_from.duplicate()
		it["x"] = snappedf(it["x"] + at.x, 0.01)
		it["z"] = snappedf(it["z"] + at.z, 0.01)
		_stroke[cell] = place(it) if _inside(it) else 0


func _end_stroke() -> void:
	if _stroke_from.is_empty():
		return
	var made := _stroke.values().any(func(n): return n != 0)
	_stroke_from = {}
	_stroke = {}
	if made:
		changed()


# ---------------------------------------------------------------- keys
func _key(k: InputEventKey) -> void:
	var used := true
	if k.ctrl_pressed or k.meta_pressed:
		match k.keycode:
			KEY_Z: redo() if k.shift_pressed else undo()
			KEY_Y: redo()
			KEY_D: duplicate_selected()
			KEY_S: save()
			KEY_A: select(nodes.keys().filter(func(n): return nodes[n].visible))
			_: used = false
	else:
		match k.physical_keycode:
			KEY_R: turn(-1.0 if k.shift_pressed else 1.0)
			KEY_DELETE, KEY_BACKSPACE, KEY_X: delete_selected()
			KEY_T: toggle_top_view()
			KEY_H: set_above(not above_on)
			KEY_PAGEUP: set_floor(floor_now + 1)
			KEY_PAGEDOWN: set_floor(floor_now - 1)
			KEY_G: set_snap(not snap_on)
			KEY_F5: play()
			KEY_F1: ui.toggle_help()
			KEY_ESCAPE:
				if ui.close_windows():
					pass
				elif tool_id != "":
					set_tool("")
				else:
					select([])
			_: used = false
	if used:
		get_viewport().set_input_as_handled()


func set_snap(on: bool) -> void:
	snap_on = on
	ui.refresh()


# ---------------------------------------------------------------- camera
func toggle_top_view() -> void:
	if _before_top.is_empty():
		_before_top = [cam.position, _yaw, _pitch]
		_yaw = 0.0
		_pitch = -PI / 2
		cam.position = Vector3(0, data["size"] * 1.15 + floor_now * LevelPieces.STOREY, 0)
	else:
		cam.position = _before_top[0]
		_yaw = _before_top[1]
		_pitch = _before_top[2]
		_before_top = []


func _move_cam(by: Vector3) -> void:
	var lim: float = data["size"] * 0.9
	cam.position = (cam.position + by).clamp(Vector3(-lim, 1.0, -lim), Vector3(lim, data["size"] * 1.3 + 35.0, lim))


func _process(delta: float) -> void:
	if _looking and not Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT):
		_looking = false                # let go over a button or outside the window
	var typing := get_viewport().gui_get_focus_owner() is LineEdit
	if not typing and not Input.is_key_pressed(KEY_CTRL) and not Input.is_key_pressed(KEY_META) and not ui.window_open():
		var go := Vector3(
			float(Input.is_physical_key_pressed(KEY_D)) - float(Input.is_physical_key_pressed(KEY_A)),
			float(Input.is_physical_key_pressed(KEY_E)) - float(Input.is_physical_key_pressed(KEY_Q)),
			float(Input.is_physical_key_pressed(KEY_S)) - float(Input.is_physical_key_pressed(KEY_W)))
		if go != Vector3.ZERO:
			var speed := clampf((cam.position.y - floor_now * LevelPieces.STOREY) * 0.9, 6.0, 90.0) * (2.5 if Input.is_key_pressed(KEY_SHIFT) else 1.0)
			_move_cam(go.normalized().rotated(Vector3.UP, _yaw) * speed * delta)
	cam.rotation = Vector3(_pitch, _yaw, 0)
	if _holes_old:
		_fit_holes()
	_update_ghost()
	if _save_t >= 0.0:
		_save_t -= delta
		if _save_t < 0.0:
			save()


func _update_ghost() -> void:
	if _ghost == null:
		return
	if ui.mouse_over() or _looking or not _stroke_from.is_empty():
		_ghost.visible = false
		return
	var aim := aim_at(tool_id, get_viewport().get_mouse_position(), _ghost_rot)
	_ghost.visible = not aim.is_empty()
	if aim.is_empty():
		_aimed = {}
		return
	_ghost.transform = _where(aim["it"])
	if _aimed.get("ok") != aim["ok"]:
		tint(_ghost, "good" if aim["ok"] else "bad")
	_aimed = aim
	ui.hint(aim["why"])


# ---------------------------------------------------------------- the map as a whole
## Returns "" if it worked, or why not.
func set_size(size: int) -> String:
	var half := size / 2.0 + 0.01
	for n in items:
		if absf(items[n]["x"]) > half or absf(items[n]["z"]) > half:
			var out := items.keys().filter(func(m): return absf(items[m]["x"]) > half or absf(items[m]["z"]) > half)
			set_tool("")
			select(out)
			return "%d piece%s would end up outside (now yellow). Move or delete them first." % [out.size(), "" if out.size() == 1 else "s"]
	data["size"] = size
	_build_world()
	changed()
	return ""


func set_look(what: String, value: String) -> void:
	data[what] = value
	if what == "sky":        # a thunderstorm brings its own weather, and takes it along when it goes
		var brings: String = LevelSky.LIST[value].get("weather", "none")
		if brings != "none" or data["weather"] == "storm":
			data["weather"] = brings
	_build_world()
	changed()


func set_map_name(text: String) -> void:
	data["name"] = text.strip_edges() if text.strip_edges() != "" else "My map"
	changed()


func as_data() -> Dictionary:
	var out := data.duplicate()
	out["items"] = items.values()
	return out


func save() -> bool:
	_save_t = -1.0
	var err := LevelData.save_map(id, as_data()) if id != "" else ERR_CANT_CREATE
	ui.saved(err)
	return err == OK


## Looks the map over the way the game will. Returns what's wrong and selects those pieces.
func find_problems() -> Array[String]:
	var map := LevelMap.new(as_data(), true)
	map.visible = false
	add_child(map)
	var found := map.problems
	var numbers := items.keys()
	var bad := map.bad_items.map(func(i): return numbers[i])
	map.free()
	if not bad.is_empty():
		set_tool("")
		select(bad)
	return found


func play(sure := false) -> void:
	if busy() or not save():
		return
	if not sure:
		var found := find_problems()
		if not found.is_empty():
			ui.show_problems(found)
			return
	Settings.map_id = id
	Settings.save_settings()
	LevelData.testing = id
	get_tree().change_scene_to_file("res://scenes/zombies.tscn")


func leave() -> void:
	if _save_t >= 0.0 and not save():
		return
	get_tree().change_scene_to_file("res://scenes/main_menu.tscn")
