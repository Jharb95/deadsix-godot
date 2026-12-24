class_name LevelPieces
## Everything you can put down in the level builder.
##
## To add a piece, add a line to LIST. The usual kind is a model from assets/:
##   name   what the builder calls it
##   cat    which tab it's in
##   model  file in assets/ (without .gltf)
##   solid  "box" = you bump into it, "pole" = only a thin post is solid, "" = walk through it
##   y      moves the model up (for models whose middle, not bottom, is at 0)
##   snap   grid it lines up with, in meters
##   turn   how far one press of R turns it, in degrees
##   stand  things can be put on top of it
## Walls, floors and ramps have "make" instead: a small drawing in _draw() below.

const CATS := ["Walls", "Floors", "Ready-made", "Buildings", "Cover", "Small things", "Lights", "Zombies", "Guns"]

const WALL_H := 4.0            # height of a wall, and where an upstairs floor sits
const SLAB := 0.2              # thickness of a roof / upstairs floor
const STOREY := WALL_H + SLAB  # from one floor to the next
const MAX_FLOORS := 8
const HEADROOM := 2.4          # stairs open the floor above them where there would be less than this

const WALL := {"cat": "Walls", "snap": 2.0, "turn": 90.0, "line": 4.0}
const FLOOR := {"cat": "Floors", "snap": 2.0, "turn": 90.0, "area": 4.0}
const PROP := {"snap": 0.5, "turn": 45.0}

const LIST := {
	# ---- walls: 4 m long. Hold the mouse and drag to pull out a row
	"wall_brick": {"name": "Brick wall", "make": "wall", "mat": "brick", "like": WALL},
	"door_brick": {"name": "Brick door", "make": "door", "mat": "brick", "like": WALL},
	"window_brick": {"name": "Brick window", "make": "window", "mat": "brick", "like": WALL},
	"half_brick": {"name": "Short brick", "make": "half", "mat": "brick", "snap": 1.0, "line": 2.0, "like": WALL},
	"low_brick": {"name": "Low brick", "make": "low", "mat": "brick", "like": WALL},
	"wall_concrete": {"name": "Concrete wall", "make": "wall", "mat": "concrete", "like": WALL},
	"door_concrete": {"name": "Concrete door", "make": "door", "mat": "concrete", "like": WALL},
	"window_concrete": {"name": "Concrete window", "make": "window", "mat": "concrete", "like": WALL},
	"half_concrete": {"name": "Short concrete", "make": "half", "mat": "concrete", "snap": 1.0, "line": 2.0, "like": WALL},
	"low_concrete": {"name": "Low concrete", "make": "low", "mat": "concrete", "like": WALL},
	"gate_concrete": {"name": "Wide opening", "make": "gate", "mat": "concrete", "like": WALL},
	"wall_lab": {"name": "Lab wall", "make": "lab", "like": WALL},
	"pillar": {"name": "Pillar", "make": "pillar", "mat": "concrete", "snap": 1.0, "cat": "Walls", "turn": 90.0},
	# ---- floors: 4 x 4 m. Drag to fill an area
	"floor_marble": {"name": "Tiles", "make": "floor", "mat": "marble", "like": FLOOR},
	"floor_sidewalk": {"name": "Sidewalk", "make": "floor", "mat": "sidewalk", "like": FLOOR},
	"floor_concrete": {"name": "Concrete floor", "make": "floor", "mat": "concrete", "like": FLOOR},
	"floor_lab": {"name": "Lab floor", "make": "floor", "mat": "labtiles", "like": FLOOR},
	"floor_lab_metal": {"name": "Lab metal floor", "make": "floor", "mat": "treadplate", "like": FLOOR},
	"road_line": {"name": "Road line", "make": "roadline", "cat": "Floors", "snap": 1.0, "turn": 90.0, "line": 4.0},
	"roof": {"name": "Upstairs floor / roof", "make": "roof", "mat": "concrete", "lift": WALL_H, "stand": true, "like": FLOOR},
	"block": {"name": "Raised block", "make": "block", "mat": "concrete", "stand": true, "like": FLOOR},
	"ramp": {"name": "Ramp", "make": "ramp", "mat": "concrete", "rise": 2.0, "run": 4.0, "cat": "Floors", "snap": 2.0, "turn": 90.0},
	"ramp_tall": {"name": "Upstairs ramp", "make": "ramp", "mat": "concrete", "rise": STOREY, "run": 8.0, "wide": 4.0, "opens": true, "cat": "Floors", "snap": 2.0, "turn": 90.0},
	"stairs": {"name": "Stairs", "make": "stairs", "mat": "concrete", "rise": STOREY, "run": 6.0, "wide": 2.0, "opens": true, "cat": "Floors", "snap": 1.0, "turn": 90.0},
	# ---- ready-made: many pieces at once. You can change every one of them after
	"set_shop": {"name": "Small shop", "cat": "Ready-made", "set": 1, "snap": 2.0, "turn": 90.0},
	"set_house": {"name": "Two floors", "cat": "Ready-made", "set": 2, "snap": 2.0, "turn": 90.0},
	"set_tall": {"name": "Three floors", "cat": "Ready-made", "set": 3, "snap": 2.0, "turn": 90.0},
	# ---- tall buildings, for the edges of the map
	"building_small": {"name": "Small building", "cat": "Buildings", "model": "downtown/Building_Small_1", "solid": "box", "front": true, "snap": 1.0, "turn": 90.0},
	"building_medium": {"name": "Medium building", "cat": "Buildings", "model": "downtown/Building_Medium_2_001", "solid": "box", "front": true, "snap": 1.0, "turn": 90.0},
	"building_large": {"name": "Large building", "cat": "Buildings", "model": "downtown/Building_Large_2", "solid": "box", "front": true, "snap": 1.0, "turn": 90.0},
	# ---- cover
	"container_red": {"name": "Red container", "cat": "Cover", "model": "props/Container_Red", "solid": "box", "stand": true, "like": PROP},
	"container_green": {"name": "Green container", "cat": "Cover", "model": "props/Container_Green", "solid": "box", "stand": true, "like": PROP},
	"barrier_1": {"name": "Road barrier", "cat": "Cover", "model": "props/TrafficBarrier_1", "solid": "box", "like": PROP},
	"barrier_2": {"name": "Concrete barrier", "cat": "Cover", "model": "props/TrafficBarrier_2", "solid": "box", "like": PROP},
	"barrier_plastic": {"name": "Plastic barrier", "cat": "Cover", "model": "props/PlasticBarrier", "solid": "box", "like": PROP},
	"crate": {"name": "Lab crate", "cat": "Cover", "model": "lab/Prop_Crate4", "y": 0.56, "solid": "box", "stand": true, "like": PROP},
	"crate_small": {"name": "Small lab crate", "cat": "Cover", "model": "lab/Prop_Crate3", "y": 0.5, "solid": "box", "stand": true, "like": PROP},
	"barrel": {"name": "Barrel", "cat": "Cover", "model": "props/Barrel", "solid": "box", "like": PROP},
	"barrel_lab": {"name": "Lab barrel", "cat": "Cover", "model": "lab/Prop_Barrel_Large", "solid": "box", "like": PROP},
	"couch": {"name": "Couch", "cat": "Cover", "model": "props/Couch", "solid": "box", "like": PROP},
	"planter": {"name": "Planter", "cat": "Cover", "model": "downtown/Prop_Planter_Single", "solid": "box", "like": PROP},
	"planter_wide": {"name": "Street planter", "cat": "Cover", "model": "downtown/Sidewalk_Planter", "solid": "box", "like": PROP},
	"tires": {"name": "Tires", "cat": "Cover", "model": "props/Wheels_Stack", "solid": "box", "like": PROP},
	"computer": {"name": "Lab computer", "cat": "Cover", "model": "lab/Prop_Computer", "solid": "box", "like": PROP},
	"lab_chest": {"name": "Lab chest", "cat": "Cover", "model": "lab/Prop_Chest", "solid": "box", "like": PROP},
	# ---- small things
	"cone_1": {"name": "Traffic cone", "cat": "Small things", "model": "props/TrafficCone_1", "like": PROP},
	"cone_2": {"name": "Striped cone", "cat": "Small things", "model": "props/TrafficCone_2", "like": PROP},
	"trash_1": {"name": "Trash bag", "cat": "Small things", "model": "props/TrashBag_1", "like": PROP},
	"trash_2": {"name": "Trash bags", "cat": "Small things", "model": "props/TrashBag_2", "like": PROP},
	"pallet": {"name": "Pallet", "cat": "Small things", "model": "props/Pallet", "like": PROP},
	"pallet_broken": {"name": "Broken pallet", "cat": "Small things", "model": "props/Pallet_Broken", "like": PROP},
	"cinder": {"name": "Cinder block", "cat": "Small things", "model": "props/CinderBlock", "like": PROP},
	"hydrant": {"name": "Fire hydrant", "cat": "Small things", "model": "props/FireHydrant", "solid": "box", "like": PROP},
	"bollard": {"name": "Bollard", "cat": "Small things", "model": "downtown/Prop_Bollard", "solid": "box", "like": PROP},
	"manhole": {"name": "Manhole cover", "cat": "Small things", "model": "downtown/Prop_ManholeCover", "y": 0.01, "like": PROP},
	"drain": {"name": "Drain", "cat": "Small things", "model": "downtown/Prop_Drain", "like": PROP},
	"traffic_light": {"name": "Traffic light", "cat": "Small things", "model": "props/TrafficLight_2", "solid": "pole", "like": PROP},
	"fan": {"name": "Lab fan", "cat": "Small things", "model": "lab/Prop_Fan_Small", "y": 0.05, "like": PROP},
	# ---- lights
	"street_light": {"name": "Street light", "cat": "Lights", "model": "props/StreetLights", "solid": "pole",
		"light": [Color(1.0, 0.8, 0.54), 2.2, 9.0, Vector3(0, 6.0, 2.5)], "like": PROP},
	"lamp_warm": {"name": "Warm lamp", "cat": "Lights", "make": "lamp", "lift": WALL_H,
		"light": [Color(1.0, 0.78, 0.5), 1.8, 8.0, Vector3(0, -0.6, 0)], "like": PROP},
	"lamp_cool": {"name": "White lamp", "cat": "Lights", "make": "lamp", "lift": WALL_H,
		"light": [Color(0.7, 0.87, 1.0), 2.0, 9.0, Vector3(0, -0.6, 0)], "like": PROP},
	"lamp_red": {"name": "Red lamp", "cat": "Lights", "make": "lamp", "lift": WALL_H,
		"light": [Color(1.0, 0.2, 0.12), 2.4, 9.0, Vector3(0, -0.6, 0)], "like": PROP},
	"floor_light": {"name": "Lab floor light", "cat": "Lights", "model": "lab/Prop_Light_Floor",
		"light": [Color(0.56, 0.85, 1.0), 1.4, 6.0, Vector3(0, 0.6, 0)], "like": PROP},
	# ---- the game itself
	"start": {"name": "Player start", "cat": "Zombies", "make": "start", "tag": "PLAYER START", "like": PROP},
	"spawn": {"name": "Zombie spawn", "cat": "Zombies", "make": "spawn", "tag": "ZOMBIES", "like": PROP},
	"box": {"name": "Mystery Box spot", "cat": "Zombies", "make": "box", "tag": "MYSTERY BOX", "hug": 0.42, "like": PROP},
	"press": {"name": "Temper Press", "cat": "Guns", "make": "press", "tag": "GUN UPGRADES", "hug": 0.30, "like": PROP},
	"perk_skin": {"name": "Thick Skin machine", "cat": "Guns", "make": "perk", "perk": "skin", "tag": "PERK", "hug": 0.33, "like": PROP},
	"perk_hands": {"name": "Quick Hands machine", "cat": "Guns", "make": "perk", "perk": "hands", "tag": "PERK", "hug": 0.33, "like": PROP},
	"perk_trigger": {"name": "Hair Trigger machine", "cat": "Guns", "make": "perk", "perk": "trigger", "tag": "PERK", "hug": 0.33, "like": PROP},
	"perk_wind": {"name": "Second Wind machine", "cat": "Guns", "make": "perk", "perk": "wind", "tag": "PERK", "hug": 0.33, "like": PROP},
	"perk_legs": {"name": "Fresh Legs machine", "cat": "Guns", "make": "perk", "perk": "legs", "tag": "PERK", "hug": 0.33, "like": PROP},
	"perk_pockets": {"name": "Deep Pockets machine", "cat": "Guns", "make": "perk", "perk": "pockets", "tag": "PERK", "hug": 0.33, "like": PROP},
	"buy_vest": {"name": "Body armor", "cat": "Guns", "armor": "vest", "cost": 1000, "on_wall": true},
	"buy_plate": {"name": "Armor plate", "cat": "Guns", "armor": "plate", "cost": 250, "on_wall": true},
}

## What each gun costs when you first put it on a wall. You can change it in the builder.
const GUN_COST := {"jericho": 250, "glock": 750, "m870": 500, "mp5": 1000, "uzi": 1000, "m4": 1200, "ak47": 1200,
	"scar": 1500, "svd": 1500, "saiga": 1500, "aa12": 1750, "rpk": 1750, "barrett": 2500}

enum Mode { GAME, EDIT, GHOST }    # GHOST = the see-through preview: nothing solid

# collision layers only the builder uses
const PICK := 1 << 10          # can be clicked
const STAND := 1 << 11         # things can be put on top
const ROOF_LAYER := 8          # visual layer the minimap photo leaves out, so you can see inside

static var _all := {}
static var _mats := {}
static var _boxes := {}


## Every piece, guns included, with the shared settings filled in.
static func all() -> Dictionary:
	if _all.is_empty():
		for id in LIST:
			var p: Dictionary = LIST[id].duplicate()
			p.merge(p.get("like", {}))
			_all[id] = p
		for g in WeaponData.WEAPONS:
			_all["gun_" + g] = {"name": WeaponData.WEAPONS[g]["name"], "cat": "Guns", "gun": g,
				"cost": GUN_COST.get(g, 1500), "on_wall": true}
	return _all


static func has(id: String) -> bool:
	return all().has(id)


static func info(id: String) -> Dictionary:
	return all()[id]


# ---------------------------------------------------------------- making one
## The piece as a node, standing at 0,0,0. `holes` are the openings in an upstairs floor, see holes_in().
static func make(id: String, mode: Mode, cost := -1, holes: Array = []) -> Node3D:
	var p := info(id)
	if p.has("set"):
		var all_of_it := Node3D.new()
		for it in ready_made(p["set"]):
			var part := make(it["p"], mode, it.get("c", -1))
			part.transform = where(it)
			all_of_it.add_child(part)
		return all_of_it
	if p.has("cost"):
		var buy: Node3D = (load("res://scenes/armor_buy.tscn" if p.has("armor") else "res://scenes/wall_buy.tscn") as PackedScene).instantiate()
		if p.has("armor"):
			buy.set("item", p["armor"])
		else:
			buy.set("weapon_id", p["gun"])
		buy.set("cost", cost if cost >= 0 else p["cost"])
		if mode == Mode.EDIT:
			_pick_box(buy, AABB(Vector3(-0.75, -0.5, 0), Vector3(1.5, 1.0, 0.12)))
		return buy
	var root := Node3D.new()
	root.name = id
	if p.has("make"):
		_draw(root, p, mode, holes)
	else:
		var m := _model(root, p["model"])
		var box := bounds_of(m)
		m.position.y = p.get("y", 0.0)
		if p.get("front", false):          # a building: middle of its front at 0,0,0
			m.position.x = -box.get_center().x
			m.position.z = -box.end.z
		if mode != Mode.GHOST:
			match p.get("solid", ""):
				"box": _solid(root, m.position + box.get_center(), box.size, p)
				"pole": _solid(root, Vector3(0, 2, 0), Vector3(0.3, 4, 0.3), p)
	if p.has("light"):
		var l: Array = p["light"]
		var o := OmniLight3D.new()
		o.light_color = l[0]
		o.light_energy = l[1]
		o.omni_range = l[2]
		o.position = l[3]
		o.shadow_enabled = false
		o.distance_fade_enabled = true
		o.distance_fade_begin = 45.0
		root.add_child(o)
	if mode == Mode.EDIT:
		if p.has("tag"):
			_tag(root, p["tag"])
		var bodies := root.find_children("*", "StaticBody3D", true, false)
		for b: StaticBody3D in bodies:
			b.collision_layer |= PICK | (STAND if p.get("stand", false) or b.has_meta("slope") else 0)
		if bodies.is_empty() or p.get("solid", "") == "pole":
			_pick_box(root, bounds_of(root))
	return root


## The box around everything you can see in a node, measured from the node itself.
static func bounds_of(n: Node3D) -> AABB:
	var out := AABB()
	var first := true
	for m: MeshInstance3D in n.find_children("*", "MeshInstance3D", true, false):
		if m.mesh == null:
			continue
		var t := Transform3D()
		var cur: Node = m
		while cur != n:
			if cur is Node3D:
				t = (cur as Node3D).transform * t
			cur = cur.get_parent()
		var b := t * m.get_aabb()
		out = b if first else out.merge(b)
		first = false
	return out


static func _model(parent: Node3D, path: String) -> Node3D:
	var m: Node3D = (load("res://assets/%s.gltf" % path) as PackedScene).instantiate()
	parent.add_child(m)
	return m


static func material(kind: String) -> Material:
	if not _mats.has(kind):
		_mats[kind] = load("res://maps/materials/%s.tres" % kind)
	return _mats[kind]


static func _solid(root: Node3D, center: Vector3, size: Vector3, p: Dictionary) -> StaticBody3D:
	var body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bs := BoxShape3D.new()
	bs.size = size
	cs.shape = bs
	body.add_child(cs)
	body.position = center
	if p.get("make", "") in ["wall", "door", "window", "half", "gate", "lab"]:
		body.set_meta("wall", true)          # guns can hang here
	root.add_child(body)
	return body


## Something to click on, for pieces you can walk through.
static func _pick_box(root: Node3D, box: AABB) -> void:
	var body := _solid(root, box.get_center(), box.size.max(Vector3.ONE * 0.06), {})
	body.collision_layer = PICK


## A box you can see and (unless it's a preview) bump into.
static func _box(root: Node3D, mode: Mode, p: Dictionary, center: Vector3, size: Vector3, solid := true, mat := "") -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	if not _boxes.has(size):
		var bm := BoxMesh.new()
		bm.size = size
		_boxes[size] = bm
	mi.mesh = _boxes[size]
	mi.material_override = material(mat if mat != "" else p["mat"])
	mi.position = center
	root.add_child(mi)
	if solid and mode != Mode.GHOST:
		_solid(root, center, size, p)
	return mi


static func _draw(root: Node3D, p: Dictionary, mode: Mode, holes: Array) -> void:
	var h := WALL_H
	# walls reach 15 cm past their 4 m so corners close. Concrete is a hair thicker, so the two never flicker together
	var t := 0.3 if p.get("mat", "") == "brick" else 0.32
	match p["make"]:
		"wall":
			_box(root, mode, p, Vector3(0, h / 2, 0), Vector3(4 + t, h, t))
		"half":
			_box(root, mode, p, Vector3(0, h / 2, 0), Vector3(2 + t, h, t))
		"low":
			_box(root, mode, p, Vector3(0, 0.5, 0), Vector3(4 + t, 1.0, t))
		"door", "window":
			var gap := 2.0
			var side := (4 + t - gap) / 2
			for s in [-1.0, 1.0]:
				_box(root, mode, p, Vector3(s * (gap + side) / 2, h / 2, 0), Vector3(side, h, t))
			var top := 2.6 if p["make"] == "door" else 2.4
			_box(root, mode, p, Vector3(0, (top + h) / 2, 0), Vector3(gap, h - top, t))
			if p["make"] == "window":
				_box(root, mode, p, Vector3(0, 0.5, 0), Vector3(gap, 1.0, t))
		"gate":
			_box(root, mode, p, Vector3(0, (3.0 + h) / 2, 0), Vector3(4 + t, h - 3.0, t))
		"pillar":
			_box(root, mode, p, Vector3(0, h / 2, 0), Vector3(0.6, h, 0.6))
		"lab":
			_model(root, "lab/CleanRoomWall")
			if mode != Mode.GHOST:
				_solid(root, Vector3(0, h / 2, 0), Vector3(4.3, h, 0.34), p)
		"floor":
			_box(root, mode, p, Vector3(0, 0.0 if p["mat"] == "marble" else -0.002, 0), Vector3(4, 0.02, 4), false)
		"roadline":
			var line := MeshInstance3D.new()
			var strip := PlaneMesh.new()
			strip.size = Vector2(2.4, 0.16)
			line.mesh = strip
			line.material_override = material("paint")
			line.position.y = 0.014
			line.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			root.add_child(line)
		"roof":
			var left := [Rect2(-2.15, -2.15, 4.3, 4.3)]
			for hole: Rect2 in holes:
				var next := []
				for r: Rect2 in left:
					next.append_array(_cut(r, hole))
				left = next
			for r: Rect2 in left:
				var c := r.get_center()
				_box(root, mode, p, Vector3(c.x, SLAB / 2, c.y), Vector3(r.size.x, SLAB, r.size.y))
		"block":
			_box(root, mode, p, Vector3(0, 1, 0), Vector3(4, 2, 4))
		"ramp":
			# goes up toward -Z, like the way you face
			var rise: float = p["rise"]
			var run: float = p["run"]
			var mi := MeshInstance3D.new()
			var pm := PrismMesh.new()
			pm.left_to_right = 1.0
			pm.size = Vector3(run, rise, 4)
			mi.mesh = pm
			mi.material_override = material(p["mat"])
			mi.position.y = rise / 2
			mi.rotation.y = PI / 2
			root.add_child(mi)
			if mode != Mode.GHOST:
				_slope(root, 4.0, rise, run, 0.0)
		"stairs":
			_stairs(root, p, mode)
		"lamp":
			_model(root, "lab/TubeLight")
			var glow := StandardMaterial3D.new()
			glow.albedo_color = p["light"][0]
			glow.emission_enabled = true
			glow.emission = p["light"][0]
			glow.emission_energy_multiplier = 3.0
			for side in [-1.0, 1.0]:
				var tube := MeshInstance3D.new()
				var cm := CylinderMesh.new()
				cm.top_radius = 0.013
				cm.bottom_radius = 0.013
				cm.height = 1.18
				cm.radial_segments = 12
				cm.rings = 0
				tube.mesh = cm
				tube.material_override = glow
				tube.rotation.z = PI / 2
				tube.position = Vector3(0, -0.35, side * 0.06)
				tube.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				root.add_child(tube)
		"start":
			# where up to four of you stand in an online game
			for i in 4:
				var ring := MeshInstance3D.new()
				var disc := CylinderMesh.new()
				disc.top_radius = 0.42
				disc.bottom_radius = 0.42
				disc.height = 0.03
				ring.mesh = disc
				ring.material_override = _flat_color(Color(0.35, 0.75, 1.0))
				ring.position = Vector3((i - 1.5) * 1.6, 0.02, 0)
				root.add_child(ring)
			_actor(root, "res://assets/characters/Soldier.gltf", PI)
			_arrow(root, Color(0.35, 0.75, 1.0), -1.0)
		"spawn":
			_actor(root, "res://assets/zombies/Zombie_walker.glb", 0.0)
		"press":
			if mode == Mode.GAME:
				root.add_child(GunPress.new())
			else:
				_model(root, "press/press")
				_arrow(root, Color(1.0, 0.6, 0.2), 1.0)
		"perk":
			if mode == Mode.GAME:
				var pm := PerkMachine.new()
				pm.perk = p["perk"]
				root.add_child(pm)
			else:
				root.add_child(PerkMachine.make_model(p["perk"]))
				_arrow(root, Perks.LIST[p["perk"]]["color"], 1.0)
		"box":
			var chest := _model(root, "props/Chest_Special")
			chest.scale = Vector3.ONE * MysteryBox.SCALE
			_arrow(root, Color(0.4, 0.8, 1.0), 1.0)


## What's left of a rectangle with another one cut out of it: up to four pieces.
static func _cut(r: Rect2, hole: Rect2) -> Array:
	var h := r.intersection(hole)
	if h.size.x < 0.02 or h.size.y < 0.02:
		return [r]
	var out := []
	for part: Rect2 in [Rect2(r.position, Vector2(r.size.x, h.position.y - r.position.y)),
			Rect2(r.position.x, h.end.y, r.size.x, r.end.y - h.end.y),
			Rect2(r.position.x, h.position.y, h.position.x - r.position.x, h.size.y),
			Rect2(h.end.x, h.position.y, r.end.x - h.end.x, h.size.y)]:
		if part.size.x > 0.02 and part.size.y > 0.02:
			out.append(part)
	return out


## The solid part of a ramp or stairs. `early` = how far in front of the first step it starts.
static func _slope(root: Node3D, wide: float, rise: float, run: float, early: float) -> void:
	var body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var shape := ConvexPolygonShape3D.new()
	var pts := PackedVector3Array()
	for x in [-wide / 2, wide / 2]:
		pts.append(Vector3(x, 0, run / 2 + early))
		pts.append(Vector3(x, 0, -run / 2))
		pts.append(Vector3(x, rise, -run / 2 + early))
		pts.append(Vector3(x, rise, -run / 2))
	shape.points = pts
	cs.shape = shape
	body.add_child(cs)
	body.set_meta("slope", true)
	root.add_child(body)


## Real steps to look at, a smooth slope to walk on, and a rail around the opening upstairs.
static func _stairs(root: Node3D, p: Dictionary, mode: Mode) -> void:
	var rise: float = p["rise"]
	var run: float = p["run"]
	var wide: float = p["wide"]
	var steps := 20
	if not _boxes.has("stairs"):
		var st := SurfaceTool.new()
		st.begin(Mesh.PRIMITIVE_TRIANGLES)
		for i in steps:
			var top := rise * (i + 1) / steps
			var bm := BoxMesh.new()
			bm.size = Vector3(wide, top, run / steps)
			st.append_from(bm, 0, Transform3D(Basis(), Vector3(0, top / 2, run / 2 - run * (i + 0.5) / steps)))
		_boxes["stairs"] = st.commit()
	var mi := MeshInstance3D.new()
	mi.mesh = _boxes["stairs"]
	mi.material_override = material(p["mat"])
	root.add_child(mi)
	if mode != Mode.GHOST:
		_slope(root, wide, rise, run, run / steps / 2)
	var hole := opening(p)
	var from := hole.position.y + 0.1
	var to := hole.end.y
	for side in [-1.0, 1.0]:
		var x: float = side * (wide / 2 + 0.06)
		_box(root, mode, p, Vector3(x, rise + 1.0, (from + to) / 2), Vector3(0.05, 0.05, to - from), false, "dark")
		_box(root, mode, p, Vector3(x, rise + 0.55, (from + to) / 2), Vector3(0.03, 0.03, to - from), false, "dark")
		for i in 4:
			_box(root, mode, p, Vector3(x, rise + 0.5, lerpf(from, to, i / 3.0)), Vector3(0.05, 1.0, 0.05), false, "dark")
		if mode != Mode.GHOST:
			_solid(root, Vector3(x, rise + 0.5, (from + to) / 2), Vector3(0.05, 1.0, to - from), p)
	for y in [1.0, 0.55]:
		_box(root, mode, p, Vector3(0, rise + y, to), Vector3(wide + 0.12, 0.04, 0.04), false, "dark")
	if mode != Mode.GHOST:
		_solid(root, Vector3(0, rise + 0.5, to), Vector3(wide + 0.12, 1.0, 0.05), p)


## The part of the floor above that stairs or a ramp needs open (seen from above, around the piece).
static func opening(p: Dictionary) -> Rect2:
	var length: float = p["run"] * (1.0 - (WALL_H - HEADROOM) / p["rise"])
	return Rect2(-p["wide"] / 2 - 0.1, -p["run"] / 2, p["wide"] + 0.2, length)


## The openings stairs make in the floors above them: {key of the floor piece: [Rect2, ...]}.
## `items` is a list or a dictionary of pieces; the keys are the same as in there.
static func holes_in(items: Variant) -> Dictionary:
	var keys: Array = items.keys() if items is Dictionary else range(items.size())
	var ups := keys.filter(func(k): return info(items[k]["p"]).has("opens"))
	var out := {}
	if ups.is_empty():
		return out
	for k in keys:
		var it: Dictionary = items[k]
		if it["p"] != "roof":
			continue
		for u in ups:
			var s: Dictionary = items[u]
			var p := info(s["p"])
			if absf(s["y"] + p["rise"] - SLAB - it["y"]) > 0.3 or absf(s["x"] - it["x"]) > 10.0 or absf(s["z"] - it["z"]) > 10.0:
				continue
			var hole := opening(p)
			var t := where(it).affine_inverse() * where(s)
			var a := t * Vector3(hole.position.x, 0, hole.position.y)
			var b := t * Vector3(hole.end.x, 0, hole.end.y)
			var here := Rect2(a.x, a.z, b.x - a.x, b.z - a.z).abs()
			if here.intersects(Rect2(-2.15, -2.15, 4.3, 4.3)):
				if not out.has(k):
					out[k] = []
				out[k].append(here)
	return out


## Where a piece from a map file stands.
static func where(it: Dictionary) -> Transform3D:
	return Transform3D(Basis(Vector3.UP, deg_to_rad(it["r"])), Vector3(it["x"], it["y"], it["z"]))


## Which floor a piece belongs to (0 = ground). A ceiling belongs to the floor under it.
static func floor_of(it: Dictionary) -> int:
	return maxi(floori((it["y"] + (0.05 if info(it["p"]).has("lift") else 0.4)) / STOREY), 0)


## A brick building of 12 x 12 m around 0,0, door to the south, stairs on every floor.
static func ready_made(floors: int) -> Array:
	var out := []
	var put := func(id: String, x: float, y: float, z: float, r := 0.0) -> void:
		out.append(LevelData.piece(id, x, z, r, y))
	for f in floors:
		var y := f * STOREY
		for a in [-4, 0, 4]:
			put.call("window_brick" if a != 0 else ("door_brick" if f == 0 else "window_brick"), a, y, 6)
			put.call("window_brick" if a == 0 else "wall_brick", a, y, -6)
			put.call("window_brick" if a == 0 and f > 0 else "wall_brick", -6, y, a, 90.0)
			put.call("window_brick" if a == 0 and f > 0 else ("door_brick" if a == 0 and floors > 1 else "wall_brick"), 6, y, a, 90.0)
			for b in [-4, 0, 4]:
				if f == 0:
					put.call("floor_marble", a, y, b)
				put.call("roof", a, y + WALL_H, b)
		put.call("lamp_warm", 0, y + WALL_H, 2)
		put.call("lamp_warm", 0, y + WALL_H, -3)
		if floors > 1:
			# left, then right, then left, so there's room above every flight
			put.call("stairs", -4.75 if f % 2 == 0 else 4.75, y, 0)
	if floors > 1:
		var top := floors * STOREY
		for a in [-4, 0, 4]:
			for s in [-6, 6]:
				put.call("low_brick", a, top, s)
				put.call("low_brick", s, top, a, 90.0)
	return out


static func _flat_color(c: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.albedo_color = c
	return m


## A flat arrow on the ground, showing which way something faces.
static func _arrow(root: Node3D, c: Color, dir: float) -> void:
	var a := MeshInstance3D.new()
	var pm := PrismMesh.new()
	pm.size = Vector3(0.7, 0.6, 0.02)
	a.mesh = pm
	a.material_override = _flat_color(c)
	a.position = Vector3(0, 0.03, dir * 1.15)
	a.rotation = Vector3(PI / 2 * dir, 0, 0)
	root.add_child(a)


## A soldier or zombie standing still.
static func _actor(root: Node3D, path: String, yaw: float) -> void:
	var n: Node3D = (load(path) as PackedScene).instantiate()
	n.rotation.y = yaw
	root.add_child(n)
	var ap := n.find_child("AnimationPlayer", true, false) as AnimationPlayer
	if ap and ap.has_animation("Idle"):
		ap.ready.connect(func():
			ap.play("Idle")
			ap.advance(0.1)
			ap.pause(), CONNECT_ONE_SHOT)


static func _tag(root: Node3D, text: String) -> void:
	var l := Label3D.new()
	l.text = text
	l.font = load("res://assets/fonts/Oswald-Bold.woff2")
	l.font_size = 48
	l.outline_size = 14
	l.fixed_size = true            # readable from any distance
	l.pixel_size = 0.0006
	l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	l.no_depth_test = true
	l.position.y = 2.25 if text != "MYSTERY BOX" else 1.2
	root.add_child(l)
