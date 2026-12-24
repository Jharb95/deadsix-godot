class_name Zombie
extends CharacterBody3D
## One zombie. Rises out of the ground, finds a path to the player on the
## navigation mesh, attacks up close. Headshots hit a shape wrapped around
## the head and stuck to the head bone.

const TYPES := {
	"walker": {"model": "res://assets/zombies/Zombie_walker.glb", "hp": 1.0, "speed": 1.0, "height": 1.78},
	"brute": {"model": "res://assets/zombies/Zombie_brute.glb", "hp": 1.6, "speed": 0.85, "height": 2.1},
	"runner": {"model": "res://assets/zombies/Zombie_runner.glb", "hp": 0.8, "speed": 1.15, "height": 1.7},
	"boss": {"model": "res://assets/zombies/Zombie_boss.glb", "hp": 1.0, "speed": 1.0, "height": 2.95},      # see boss.gd
}
## Health before the type's multiplier: starts at 150 and grows by 100 a round up to round 5.
## It stays there while you save up for gun upgrades, then climbs slowly from round 11. It stops where a
## fully upgraded gun (4x damage) needs as many shots as a plain one does in rounds 5 to 10.
## Every round also brings more zombies (see _zombie_count in zombies_game.gd).
const HEALTH_START := 150.0
const HEALTH_PER_ROUND := 100.0
const HEALTH_PLAIN := 550.0    # reached in round 5
const LATE_ROUND := 10         # the slow climb starts after this round
const HEALTH_PER_LATE := 50.0
const HEALTH_MAX := 2200.0     # reached in round 43
const ATTACK_RANGE := 1.35
const HIT_RANGE := 1.75
const ARMS_LENGTH := 1.05     # it comes no closer than this, so you can see the swing coming
const OTHER_FLOOR := 3.2       # a player this much higher or lower is on another floor
const DAMAGE := 40.0
## Attack swings, made by tools/zombies/bake_swipes.gd and kept apart from the models.
## Index 0 = walking zombies, 1 = running ones.
const SWIPES := [
	["swipes/Swipe_R", "swipes/Swipe_L", "swipes/Swipe_Both"],
	["swipes/Run_Swipe_R", "swipes/Run_Swipe_L", "swipes/Run_Swipe_Both"],
]
const SWIPE_HIT := [0.32, 0.26]    # seconds into the swing when the hand reaches you
const SWIPE_LEN := [0.8, 0.7]      # when it can walk again; after that the animation just sways
const ATTACK_EVERY := 1.4          # seconds from the start of one swing to the next
## Zombies take turns groaning, so a crowd doesn't turn into a wall of sound.
## This gap is for ALL zombies together, in seconds (a random time between the two numbers).
## Swipes don't take turns: every swing is heard (Sfx.swipe_at keeps a crowd of them bearable).
const VOICE_GAP := [0.9, 1.8]      # between any two groans, growls or screams
const VOICE_REACH := 45.0          # metres: further away than this they don't use up a turn

var kind := "walker"
var max_hp := 150.0
var hp := 150.0
var speed := 1.1
var runs := false
var alive := true
var rising := 0.0              # 1 = still under ground, 0 = up
var target: Node3D = null
var game: Node = null

# online
var zid := 0
var puppet := false            # a copy on a non-host computer: the host moves it
var last_hitter := 1           # who hit it last (gets the kill points)
var last_head := false
var last_melee := false
var _net_pos := Vector3.ZERO
var _net_yaw := 0.0
var _net_anim := 0

var _model: Node3D
var _anim: AnimationPlayer
var _agent: NavigationAgent3D
var _hitboxes: Array[Area3D] = []
var _repath := 0.0
var _attack_t := -1.0
var _attack_cd := 0.0
var _attack_len := 1.0
var _snarl := randi() % 3      # which attack snarl it made last
var _swipe := 0                # which of the SWIPES it's doing (or did last)
var _stagger := 0.0
var _groan := 0.0
var _progress_t := 0.0
var _progress_pos := Vector3.ZERO
var _anim_now := ""
var _ground_y := 0.0
var _vault := 0.0              # > 0 while climbing through a window
var _vault_from := Vector3.ZERO
var _vault_to := Vector3.ZERO
var _twitch: SkeletonModifier3D      # head twitches while it closes in on you
var _ragdoll: SkeletonModifier3D      # once it's dead
var _jaw: SkeletonModifier3D         # opens the mouth along with the voice
var _gaits := ["", ""]                # its own walk and run, picked from several (see _gait)
var _step_t := -1.0                   # the brute's footsteps: where the animation was last frame
var _foot := 0                        # and which thud it made last
var _pace := 0.0                      # how fast it's really going, smoothed


static func base_health(round_num: int) -> float:
	var early := minf(HEALTH_START + HEALTH_PER_ROUND * (round_num - 1), HEALTH_PLAIN)
	return minf(early + HEALTH_PER_LATE * maxi(round_num - LATE_ROUND, 0), HEALTH_MAX)


func setup(p_kind: String, round_num: int, p_target: Node3D, p_game: Node) -> void:
	kind = p_kind
	target = p_target
	game = p_game
	var t: Dictionary = TYPES[kind]
	max_hp = base_health(round_num) * float(t["hp"])
	hp = max_hp
	# early rounds walk, later rounds sprint
	var run_chance := clampf((round_num - 2) * 0.16, 0.0, 0.85)
	runs = randf() < run_chance or (kind == "runner" and round_num >= 2)
	speed = (randf_range(3.3, 4.2) if runs else randf_range(0.9, 1.35)) * float(t["speed"])


func _ready() -> void:
	add_to_group("zombies")
	collision_layer = 4
	collision_mask = 1 | 2
	floor_snap_length = 0.4
	var shape := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.32
	cap.height = 1.75
	shape.shape = cap
	shape.position.y = 0.875
	add_child(shape)

	var t: Dictionary = TYPES[kind]
	_model = (load(t["model"]) as PackedScene).instantiate()
	add_child(_model)
	_model.rotation.y = PI          # the models face +Z, Godot's "forward" is -Z
	var aabb := _mesh_aabb(_model)
	var s: float = float(t["height"]) / maxf(aabb.size.y, 0.5) * randf_range(0.95, 1.06)
	_model.scale = Vector3.ONE * s
	_anim = _model.find_child("AnimationPlayer", true, false)
	for n in ["Walk", "Walk2", "Walk3", "Walk4", "Run", "Idle", "Crawl"]:
		if _anim and _anim.has_animation(n):
			_anim.get_animation(n).loop_mode = Animation.LOOP_LINEAR
	_add_animations("swipes")
	_add_animations("gaits")
	for m in _model.find_children("*", "GeometryInstance3D", true, false):
		(m as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	_tune_materials()

	# hitboxes: one shape per body part, stuck to the bones so they follow every animation
	var skel := _model.find_child("Skeleton3D", true, false) as Skeleton3D
	if skel:
		_build_hitboxes(skel)
		_add_shirt_physics(skel)
		_add_hair_physics(skel)
		_twitch = SkeletonModifier3D.new()
		_twitch.set_script(load("res://scripts/head_twitch.gd"))
		skel.add_child(_twitch)
		_jaw = SkeletonModifier3D.new()
		_jaw.set_script(load("res://scripts/zombie_jaw.gd"))
		if kind in ["brute", "boss"]:          # his mouth hangs open and he screams wider
			_jaw.slack = 9.0
			_jaw.most = 48.0
		skel.add_child(_jaw)
	if _hitboxes.is_empty():
		var top := aabb.end.y * s
		_fallback_hitboxes(top if top > 1.0 else float(t["height"]))

	_agent = NavigationAgent3D.new()
	_agent.path_desired_distance = 0.6
	_agent.target_desired_distance = 1.0
	_agent.radius = 0.4
	_agent.height = 1.8
	_agent.avoidance_enabled = true
	_agent.neighbor_distance = 3.0
	_agent.max_neighbors = 6
	_agent.max_speed = 6.0 * float(Tuning.SLIDERS["zombie_speed"][2])
	_agent.velocity_computed.connect(_on_velocity)
	_agent.link_reached.connect(_on_link)
	add_child(_agent)

	_groan = randf_range(1.0, 6.0)
	_ground_y = global_position.y
	rising = 1.0
	collision_layer = 0
	_model.position.y = -1.9
	_play("Idle")
	_rise_fx.call_deferred()     # after the game has moved us to the spawn point


## Gives the model its attack swings ("swipes") or its walks and runs ("gaits"), which are kept
## next to the model. A re-exported model with a renamed skeleton can't use them; it keeps the
## old animations that are inside the .glb.
func _add_animations(what: String) -> void:
	var path := "res://assets/zombies/%s_%s.res" % [what, kind]
	if _anim == null or not ResourceLoader.exists(path):
		return
	var lib := load(path) as AnimationLibrary
	var bone := lib.get_animation(lib.get_animation_list()[0]).track_get_path(0)
	if _anim.get_node(_anim.root_node).get_node_or_null(NodePath(bone.get_concatenated_names())):
		_anim.add_animation_library(what, lib)
	else:
		push_warning("%s: skeleton not found at %s, using the old animations" % [kind, bone])


## This zombie's own walk (or run). Picked once, from the ones that suit its speed.
func _gait(run: bool) -> String:
	var i := int(run)
	if _gaits[i] == "":
		var fits := []
		var nearest := "Run" if run else "Walk"
		var off := INF
		for n in _anim.get_animation_list():
			if not n.begins_with("gaits/Run_" if run else "gaits/Walk_"):
				continue
			var hurry := speed / (_gait_speed(n) * _model.scale.x)
			if hurry > 0.7 and hurry < 1.45:
				fits.append(n)
			if absf(log(hurry)) < off:
				off = absf(log(hurry))
				nearest = n
		_gaits[i] = fits.pick_random() if not fits.is_empty() else nearest
	return _gaits[i]


## How fast a walk or run goes at normal size and playing speed, in metres a second.
func _gait_speed(n: String) -> float:
	return _anim.get_animation(n).get_meta("speed", 3.4 if n.contains("Run") else 1.05)


## Walks or runs, with the steps matched to how fast it's really moving so the feet don't slide.
func _move_anim(run: bool, spd: float, delta: float) -> void:
	if _anim == null:
		return
	var n := _gait(run)
	if not _anim.has_animation(n):
		return
	_pace = lerpf(_pace, spd, 1.0 - exp(-delta * 8.0))
	var fresh := _anim_now != n
	_play(n, 0.25, clampf(_pace / (_gait_speed(n) * _model.scale.x), 0.35, 3.0))
	if fresh:              # not everybody in step
		_anim.seek(randf() * _anim.current_animation_length)


func _swipe_anim() -> String:
	var n: String = SWIPES[int(runs)][_swipe]
	if _anim and _anim.has_animation(n):
		return n
	return "Run_Attack" if runs else "Punch"


func _rise_fx() -> void:
	if not is_inside_tree():
		return
	Sfx.play_at("dirt_rise", global_position, -2.0, randf_range(0.85, 1.1))
	FX.dirt(get_parent(), global_position)


# Which hitbox (named after the bone it hangs on) each bone's vertices count toward.
static func _part_of(b: String) -> String:
	var side := b.substr(b.length() - 2) if b.ends_with(".L") or b.ends_with(".R") else ""
	if b in ["head", "jaw"]:
		return "head"
	if b in ["neck02", "neck03"]:
		return "neck02"
	if b == "neck01":
		return "neck01"
	if b in ["spine01", "spine02"] or b.begins_with("breast") or b.begins_with("clavicle"):
		return "spine01"
	if b in ["spine03", "spine04"]:
		return "spine04"
	if b in ["spine05", "root"] or b.begins_with("pelvis"):
		return "root"
	if b.begins_with("shoulder01") or b.begins_with("upperarm"):
		return "upperarm02" + side
	if b.begins_with("lowerarm"):
		return "lowerarm01" + side
	if b.begins_with("wrist") or b.begins_with("finger") or b.begins_with("metacarpal"):
		return "wrist" + side
	if b.begins_with("upperleg"):
		return "upperleg02" + side
	if b.begins_with("lowerleg"):
		return "lowerleg01" + side
	if b.begins_with("foot") or b.begins_with("toe"):
		return "foot" + side
	return ""     # shirt flaps, hanging hair and anything else: no hitbox


# Which damage zone each hitbox is. The upper neck counts as a headshot; anything not listed is a limb.
const PART_ZONE := {"head": "head", "neck02": "head", "neck01": "body", "spine01": "body", "spine04": "body", "root": "body"}
const MAX_HULL_POINTS := 120
const HULL_MARGIN := 0.008      # metres of slack, so a shot that grazes the edge still counts

static var _shape_cache := {}   # model path -> [{bone, shape, part}]


## Measures the model once (per zombie type) and wraps a tight shape around each body part.
func _build_hitboxes(skel: Skeleton3D) -> void:
	var path: String = TYPES[kind]["model"]
	if not _shape_cache.has(path):
		_shape_cache[path] = measure(_model, skel)
	for d in _shape_cache[path]:
		var att := BoneAttachment3D.new()
		att.bone_name = d.bone
		skel.add_child(att)
		var area := _make_hitbox(d.part)
		(area.get_child(0) as CollisionShape3D).shape = d.shape
		att.add_child(area)


## Works for the soldier too, which has the same bones.
static func measure(model: Node3D, skel: Skeleton3D) -> Array:
	var groups := {}   # hitbox bone -> PackedVector3Array (in that bone's own space, bind pose)
	for m in model.find_children("*", "MeshInstance3D", true, false):
		var mi := m as MeshInstance3D
		if mi.mesh == null or mi.skin == null:
			continue
		var skin := mi.skin
		# look every bone up once, not once per vertex
		var part_of_bind: Array[String] = []
		var to_part: Array[Transform3D] = []
		for bind in skin.get_bind_count():
			var bname: String = skin.get_bind_name(bind)
			if bname == "":
				bname = skel.get_bone_name(skin.get_bind_bone(bind))
			var part := _part_of(bname)
			var pi := skel.find_bone(part) if part != "" else -1
			part_of_bind.append(part if pi >= 0 else "")
			to_part.append(skel.get_bone_global_rest(pi).affine_inverse() * skel.get_bone_global_rest(skel.find_bone(bname)) * skin.get_bind_pose(bind) if pi >= 0 else Transform3D.IDENTITY)
		for si in mi.mesh.get_surface_count():
			var arr := mi.mesh.surface_get_arrays(si)
			if arr.is_empty() or arr[Mesh.ARRAY_BONES] == null:
				continue
			var verts: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
			var bones: PackedInt32Array = arr[Mesh.ARRAY_BONES]
			var weights: PackedFloat32Array = arr[Mesh.ARRAY_WEIGHTS]
			var mat := mi.mesh.surface_get_material(si)
			var hair := "hair" in String(mi.name).to_lower() or (mat != null and "hair" in mat.resource_name.to_lower())
			var per := bones.size() / verts.size()
			for vi in verts.size():
				var best := vi * per
				for k in range(vi * per + 1, (vi + 1) * per):
					if weights[k] > weights[best]:
						best = k
				var part: String = part_of_bind[bones[best]]
				if part == "":
					continue
				var p: Vector3 = to_part[bones[best]] * verts[vi]
				# long hair hangs past the shoulders: only the part on the skull is a target
				if hair and (part != "head" or p.y < 0.0):
					continue
				if not groups.has(part):
					groups[part] = PackedVector3Array()
				groups[part].append(p)
	var out := []
	for part in groups:
		if groups[part].size() < 12:
			continue
		var shape := ConvexPolygonShape3D.new()
		var hull := _hull_points(groups[part])
		var mid := Vector3.ZERO
		for q in hull:
			mid += q / hull.size()
		for i in hull.size():
			hull[i] += (hull[i] - mid).normalized() * HULL_MARGIN
		shape.points = hull
		out.append({"bone": part, "shape": shape, "part": PART_ZONE.get(part, "limb")})
	return out


## The outermost points of a cloud, thinned to a number the physics engine is happy with.
static func _hull_points(pts: PackedVector3Array) -> PackedVector3Array:
	while pts.size() % 3 != 0:              # a mesh is made of triangles
		pts.append(pts[0])
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = pts
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	var hull := mesh.create_convex_shape(true, false).points
	if hull.size() <= MAX_HULL_POINTS:
		return hull
	# keep the furthest point in each of many evenly spread directions
	var keep := {}
	for i in MAX_HULL_POINTS:
		var y := 1.0 - 2.0 * (i + 0.5) / MAX_HULL_POINTS
		var a := i * PI * (3.0 - sqrt(5.0))
		var dir := Vector3(cos(a) * sqrt(1.0 - y * y), y, sin(a) * sqrt(1.0 - y * y))
		var far := hull[0]
		for q in hull:
			if q.dot(dir) > far.dot(dir):
				far = q
		keep[far] = true
	return PackedVector3Array(keep.keys())


## The bottom of the shirt hangs on little bone chains ("flaps"); spring physics swings them.
func _add_shirt_physics(skel: Skeleton3D) -> void:
	if skel.find_bone("flap0_1") < 0:
		return
	var sim := SpringBoneSimulator3D.new()
	var chains := []
	for k in 16:
		if skel.find_bone("flap%d_1" % k) >= 0:
			chains.append(k)
	sim.setting_count = chains.size()
	for i in chains.size():
		var k: int = chains[i]
		sim.set_root_bone_name(i, "flap%d_1" % k)
		sim.set_end_bone_name(i, "flap%d_2" % k)
		sim.set_extend_end_bone(i, true)
		sim.set_end_bone_length(i, 0.06)
		sim.set_stiffness(i, 1.2)
		sim.set_drag(i, 0.6)
		sim.set_gravity(i, 0.45)
		sim.set_radius(i, 0.03)
	skel.add_child(sim)


## Long hair hangs on bone chains of its own ("hair0_1", "hair0_2", ...), so it falls straight
## down when the zombie leans over and sways when it runs.
func _add_hair_physics(skel: Skeleton3D) -> void:
	var count := 0
	while skel.find_bone("hair%d_2" % count) >= 0:
		count += 1
	if count == 0:
		return
	var sim := SpringBoneSimulator3D.new()
	sim.setting_count = count
	for i in count:
		sim.set_root_bone_name(i, "hair%d_1" % i)
		sim.set_end_bone_name(i, "hair%d_2" % i)
		sim.set_extend_end_bone(i, true)
		sim.set_end_bone_length(i, 0.1)
		sim.set_stiffness(i, 0.9)
		sim.set_drag(i, 0.55)
		sim.set_gravity(i, 1.6)
		sim.set_radius(i, 0.02)
	skel.add_child(sim)
	# so the hair rests on the shoulders and neck instead of sinking in
	for part in [["neck01", 0.055, 0.0], ["spine01", 0.12, 0.02], ["clavicle.L", 0.06, 0.05], ["clavicle.R", 0.06, 0.05]]:
		if skel.find_bone(part[0]) < 0:
			continue
		var ball := SpringBoneCollisionSphere3D.new()
		ball.bone_name = part[0]
		ball.radius = part[1]
		ball.position_offset = Vector3(0, part[2], 0)
		sim.add_child(ball)


static var _tuned := {}      # model paths whose materials are done (every zombie of a type shares them)


## Things a .glb file can't say: soft edges on hair and torn cloth, and light shining through both.
func _tune_materials() -> void:
	var path: String = TYPES[kind]["model"]
	if _tuned.has(path):
		return
	_tuned[path] = true
	for m in _model.find_children("*", "MeshInstance3D", true, false):
		var mesh := (m as MeshInstance3D).mesh
		if mesh == null:
			continue
		for i in mesh.get_surface_count():
			var mat := mesh.surface_get_material(i) as BaseMaterial3D
			if mat == null or mat.transparency != BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR:
				continue
			var hair := "hair" in mat.resource_name.to_lower()
			mat.alpha_scissor_threshold = 0.35 if hair else 0.45
			mat.alpha_antialiasing_mode = BaseMaterial3D.ALPHA_ANTIALIASING_ALPHA_TO_COVERAGE
			mat.alpha_antialiasing_edge = 0.3
			mat.backlight_enabled = true
			mat.backlight = Color(0.10, 0.07, 0.05) if hair else Color(0.12, 0.11, 0.1)
			if hair:
				mat.metallic_specular = 0.25


func _first_child(skel: Skeleton3D, bi: int) -> int:
	var kids := skel.get_bone_children(bi)
	for k in kids:
		var n := skel.get_bone_name(k)
		if not n.begins_with("Pinky") and not n.begins_with("Thumb") and not n.begins_with("Index") and not n.begins_with("Pole") and not n.begins_with("Tongue") and not n.begins_with("Eyelid"):
			return k
	return kids[0] if kids.size() > 0 else -1


## Simple shapes if a model has no skeleton.
func _fallback_hitboxes(top_y: float) -> void:
	var body := _make_hitbox("body")
	var bcap := CapsuleShape3D.new()
	bcap.radius = 0.36
	bcap.height = top_y - 0.35
	(body.get_child(0) as CollisionShape3D).shape = bcap
	body.position.y = bcap.height * 0.5
	add_child(body)
	var head := _make_hitbox("head")
	var sph := SphereShape3D.new()
	sph.radius = 0.25
	(head.get_child(0) as CollisionShape3D).shape = sph
	head.position.y = top_y - 0.25
	add_child(head)


func _make_hitbox(part: String) -> Area3D:
	var a := Area3D.new()
	a.collision_layer = 8
	a.collision_mask = 0
	a.monitoring = false
	a.set_meta("zombie", self)
	a.set_meta("part", part)
	var cs := CollisionShape3D.new()
	a.add_child(cs)
	_hitboxes.append(a)
	return a


## A see-through mesh of a hitbox shape, for the debug menu and the dev tools.
static func hitbox_mesh(shape: Shape3D) -> Mesh:
	if shape is ConvexPolygonShape3D:
		return shape.get_debug_mesh()
	if shape is CapsuleShape3D:
		var cm := CapsuleMesh.new()
		cm.radius = shape.radius
		cm.height = shape.height
		return cm
	var sm := SphereMesh.new()
	sm.radius = shape.radius
	sm.height = shape.radius * 2.0
	return sm


func hitbox_rids() -> Array[RID]:
	var out: Array[RID] = []
	for h in _hitboxes:
		out.append(h.get_rid())
	return out


func _mesh_aabb(root: Node3D) -> AABB:
	var box := AABB()
	var first := true
	for m in root.find_children("*", "MeshInstance3D", true, false):
		var b := (m as MeshInstance3D).get_aabb()
		box = b if first else box.merge(b)
		first = false
	return box


func _play(anim_name: String, blend := 0.2, spd := 1.0) -> void:
	if _anim == null or not _anim.has_animation(anim_name):
		return
	_anim.speed_scale = spd
	if _anim_now == anim_name:
		return
	_anim_now = anim_name
	_anim.play(anim_name, blend)


static var _next_voice := 0.0          # when the next zombie may make a sound


static func _now() -> float:
	return float(Engine.get_physics_frames()) / Engine.physics_ticks_per_second


## Plays a voice and moves the mouth with it.
func _say(sound: String, volume_db: float, pitch: float) -> void:
	Sfx.play_at(sound, global_position + Vector3.UP * 1.6, volume_db, pitch)
	if _jaw:
		_jaw.say(sound, pitch)


## How far the listener (this computer's camera) is.
func _ear_distance() -> float:
	var cam := get_viewport().get_camera_3d()
	return global_position.distance_to(cam.global_position) if cam else 999.0


## The snarl that goes with a swing: every swing, right as it starts.
func _attack_voice() -> void:
	_groan = maxf(_groan, 1.0)      # don't groan over your own snarl
	_snarl = (_snarl + randi_range(1, 2)) % 3      # never the same one twice in a row
	var sound := "zombie_attack%d" % (_snarl + 1)
	var pitch := randf_range(0.9, 1.1)
	Sfx.swipe_at(sound, global_position + Vector3.UP * 1.6, pitch)
	if _jaw:
		_jaw.say(sound, pitch)


## What this zombie says right now, if it's its turn: sprinters scream, close ones growl, the rest moan or wheeze.
func _voice() -> void:
	var near := _ear_distance()
	if near > VOICE_REACH:
		return
	var now := _now()
	if now < _next_voice:
		_groan = randf_range(0.8, 3.0)      # somebody else is at it: try again in a moment
		return
	_next_voice = now + randf_range(VOICE_GAP[0], VOICE_GAP[1])
	var pitch := randf_range(0.9, 1.1) * (0.9 if kind == "brute" else (1.08 if kind == "runner" else 1.0))
	if runs and randf() < 0.55:
		_say("zombie_scream%d" % randi_range(1, 4), -3.0, pitch)
	elif near < 7.0:
		_say("zombie_growl%d" % randi_range(1, 5), -3.0, pitch)
	elif _anim_now == "Idle" and randf() < 0.5:
		_say("zombie_breath%d" % randi_range(1, 3), -6.0, pitch)
	else:
		_say("zombie_groan%d" % randi_range(1, 8), -4.0, pitch)


# ---------------------------------------------------------------- update
func _process(_delta: float) -> void:
	if _twitch:
		_twitch.set("twitching", alive and rising <= 0.0 and _vault <= 0.0 and (_anim_now.begins_with("gaits/") or _anim_now.begins_with("Walk") or _anim_now == "Run"))


	if kind in ["brute", "boss"]:
		_heavy_steps()


## A deep thud every time one of the brute's feet comes down. The walks and runs know when that is.
func _heavy_steps() -> void:
	if not alive or _anim == null or not _anim_now.begins_with("gaits/") or not _anim.is_playing():
		_step_t = -1.0
		return
	var now := _anim.current_animation_position
	if _step_t >= 0.0:
		for at in _anim.get_animation(_anim_now).get_meta("steps", []):
			var landed: bool = (at > _step_t and at <= now) if now >= _step_t else (at > _step_t or at <= now)
			if landed:
				_foot = (_foot + randi_range(1, 3)) % 4        # never the same thud twice in a row
				Sfx.play_at("brute_step%d" % (_foot + 1), global_position, (5.0 if runs else 3.0) + (4.0 if kind == "boss" else 0.0), randf_range(0.92, 1.05) * (0.8 if kind == "boss" else 1.0))
				break
	_step_t = now


func _physics_process(delta: float) -> void:
	if puppet and alive and rising <= 0.0:
		_puppet_step(delta)
		return
	if not alive:
		velocity.x = 0
		velocity.z = 0
		velocity.y -= 14.0 * delta
		move_and_slide()
		return
	if rising > 0.0:
		rising = maxf(0.0, rising - delta / 1.3)
		_model.position.y = -1.9 * rising * rising
		if rising <= 0.0:
			collision_layer = 4
			_progress_pos = global_position
		return

	if _vault > 0.0:
		_do_vault(delta)
		return
	_attack_cd -= delta
	_stagger = maxf(0.0, _stagger - delta)
	_groan -= delta
	if _groan <= 0.0:
		_groan = randf_range(3.0, 8.0)
		_voice()

	var to_target := Vector3.ZERO
	var dist := 999.0
	var target_alive: bool = target != null and is_instance_valid(target) and target.alive
	if target_alive:
		to_target = target.global_position - global_position
		var up := absf(to_target.y)
		to_target.y = 0
		dist = to_target.length()
		if up > OTHER_FLOOR:       # right above or below us isn't close: the way there is over the stairs
			dist += 10.0

	# attacking: stand still, swing, hit if we're still close
	if _attack_t >= 0.0:
		var swing_step := delta * Tuning.of("swipe_speed")
		_attack_t += swing_step
		var brake := (60.0 if dist < ARMS_LENGTH else 10.0) * maxf(1.0, pow(Tuning.of("zombie_speed"), 2.0))
		velocity.x = move_toward(velocity.x, 0, delta * brake)
		velocity.z = move_toward(velocity.z, 0, delta * brake)
		if target_alive:
			_face(to_target, delta * 6.0)
		var hit_at: float = SWIPE_HIT[int(runs)]
		if _attack_t >= hit_at and _attack_t - swing_step < hit_at and target_alive and dist < HIT_RANGE:
			target.take_damage(DAMAGE * Tuning.of("zombie_damage"), global_position)
		if _attack_t >= _attack_len:
			_attack_t = -1.0
			_attack_cd = maxf(ATTACK_EVERY * Tuning.of("swipe_gap") - _attack_len / Tuning.of("swipe_speed"), 0.0)
			if _attack_cd > 0.0 and _anim:      # sway for exactly as long as the wait
				_anim.speed_scale = (ATTACK_EVERY - _attack_len) / _attack_cd
		_apply_gravity_and_move(delta)
		return

	if target_alive and dist < ATTACK_RANGE and _attack_cd <= 0.0:
		_attack_t = 0.0
		_anim_now = ""
		_swipe = (_swipe + randi_range(1, 2)) % 3      # never the same swing twice in a row
		var swing := _swipe_anim()
		_attack_len = SWIPE_LEN[int(runs)] if swing.begins_with("swipes/") else 1.0
		_play(swing, 0.1, Tuning.of("swipe_speed"))
		_attack_voice()
		return

	# move: follow the nav path, or walk straight at the player when close and nothing's in the way
	var move_dir := Vector3.ZERO
	if target_alive:
		_repath -= delta
		if _repath <= 0.0:
			_repath = 0.25 if dist < 15.0 else 0.7
			_agent.target_position = target.global_position
		if dist < 3.0 and _clear_line():
			if dist > ARMS_LENGTH:
				move_dir = to_target.normalized()
			else:
				_face(to_target, delta * 7.0)
		elif not _agent.is_navigation_finished():
			var nxt := _agent.get_next_path_position()
			move_dir = nxt - global_position
			move_dir.y = 0
			move_dir = move_dir.normalized()
	var spd := speed * Tuning.of("zombie_speed") * (0.25 if _stagger > 0.0 else 1.0)
	var want := move_dir * spd
	if _agent.avoidance_enabled:
		_agent.velocity = want
	else:
		_on_velocity(want)
	if move_dir.length() > 0.1:
		_face(move_dir, delta * 7.0)
	if _stagger <= 0.0:
		if target_alive and dist <= ARMS_LENGTH and move_dir == Vector3.ZERO:
			if not _anim_now.begins_with("swipes/"):      # those already sway until the next swing
				_play("Idle", 0.25)
		else:
			_move_anim(runs, Vector2(velocity.x, velocity.z).length(), delta)

	# stuck for a long time far from the player? the game moves us to a better spawn
	_progress_t += delta
	if _progress_t > 6.0:
		if global_position.distance_to(_progress_pos) < minf(1.0, Tuning.of("zombie_speed")) and dist > 6.0 and game:
			game.respawn_zombie(self)
		_progress_t = 0.0
		_progress_pos = global_position


## The path goes through a window (a navigation link): climb over the sill.
func _on_link(details: Dictionary) -> void:
	if not alive or _vault > 0.0:
		return
	_vault_from = global_position
	_vault_to = details.get("link_exit_position", global_position)
	_vault_to.y = global_position.y
	_vault = 1.0
	collision_mask = 0
	_anim_now = ""
	_play("Crawl" if _anim and _anim.has_animation("Crawl") else "Walk", 0.15, 1.3)
	_voice()


func _do_vault(delta: float) -> void:
	_vault = maxf(0.0, _vault - delta / 1.15)
	var k := 1.0 - _vault
	var p := _vault_from.lerp(_vault_to, k)
	p.y += sin(k * PI) * 1.15            # up over the sill and down the other side
	global_position = p
	var dir := _vault_to - _vault_from
	dir.y = 0
	if dir.length() > 0.1:
		_face(dir, 0.3)
	velocity = Vector3.ZERO
	if _vault <= 0.0:
		collision_mask = 1 | 2
		_anim_now = ""
		_repath = 0.0


func _on_velocity(v: Vector3) -> void:
	if not alive or rising > 0.0 or _attack_t >= 0.0 or _vault > 0.0:
		return
	velocity.x = v.x
	velocity.z = v.z
	_apply_gravity_and_move(get_physics_process_delta_time())


func _apply_gravity_and_move(delta: float) -> void:
	if is_on_floor():
		velocity.y = -0.5
	else:
		velocity.y -= 14.0 * delta
	move_and_slide()


func _face(dir: Vector3, t: float) -> void:
	var want := atan2(-dir.x, -dir.z)
	rotation.y = lerp_angle(rotation.y, want, clampf(t, 0, 1))


func _clear_line() -> bool:
	var from := global_position + Vector3.UP * 0.5
	var to := target.global_position + Vector3.UP * 0.5
	var q := PhysicsRayQueryParameters3D.create(from, to, 1)
	return get_world_3d().direct_space_state.intersect_ray(q).is_empty()


# ---------------------------------------------------------------- online
const ANIMS := ["Idle", "Walk", "Run", "Punch", "HitReact", "Crawl", "Run_Attack",
	"swipes/Swipe_R", "swipes/Swipe_L", "swipes/Swipe_Both",
	"swipes/Run_Swipe_R", "swipes/Run_Swipe_L", "swipes/Run_Swipe_Both"]


## Host: which animation to show on everyone else's copy.
func net_anim() -> int:
	if _vault > 0.0:
		return 5
	if _attack_t >= 0.0 or _anim_now.begins_with("swipes/"):
		return ANIMS.find(_swipe_anim())
	if _stagger > 0.0:
		return 4
	if Vector2(velocity.x, velocity.z).length() < 0.2:
		return 0
	return 2 if runs else 1


## Copy: the latest position the host sent.
func net_target(pos: Vector3, yaw: float, anim: int) -> void:
	_net_pos = pos
	_net_yaw = yaw
	if anim != _net_anim and alive and ANIMS[clampi(anim, 0, ANIMS.size() - 1)].begins_with("swipes/"):
		_attack_voice()      # a new swing: it's never the same one twice in a row
	_net_anim = anim


func _puppet_step(delta: float) -> void:
	if _net_pos == Vector3.ZERO:
		return
	global_position = global_position.lerp(_net_pos, clampf(delta * 12.0, 0, 1))
	rotation.y = lerp_angle(rotation.y, _net_yaw, clampf(delta * 12.0, 0, 1))
	var a: String = ANIMS[clampi(_net_anim, 0, ANIMS.size() - 1)]
	var spd := 1.0
	if a.begins_with("swipes/") and _anim and not _anim.has_animation(a):
		a = "Run_Attack" if a.contains("Run") else "Punch"
	if _anim and not _anim.has_animation(a):
		a = "Walk"
	if a.begins_with("swipes/"):
		spd = Tuning.of("swipe_speed")
	if a == "Walk" or a == "Run":
		_move_anim(a == "Run", speed * Tuning.of("zombie_speed"), delta)
	else:
		_play(a, 0.2, spd)
	_groan -= delta
	if _groan <= 0.0:
		_groan = randf_range(3.0, 8.0)
		_voice()


## Copy: the host says this zombie died.
func net_die() -> void:
	if alive:
		_die(Vector3.ZERO)


# ---------------------------------------------------------------- damage
## Returns true if this hit killed the zombie.
func take_hit(dmg: float, headshot: bool, pos: Vector3, dir: Vector3, _from: Node, melee := false) -> bool:
	if not alive:
		return false
	if puppet:
		# not ours to kill: show the hit, tell the host
		FX.blood(get_parent(), pos, dir, headshot or melee)
		Sfx.play_at("zombie_hit%d" % randi_range(1, 3), pos, -6.0, randf_range(0.9, 1.15))
		if game:
			game.client_hit(zid, dmg, headshot, melee, pos, dir)
		return false
	if _from is Player:
		last_hitter = (_from as Player).net_id
	last_head = headshot
	last_melee = melee
	if game and game.power_ups.on("skull"):
		dmg = maxf(dmg, hp)
	hp -= dmg
	FX.blood(get_parent(), pos, dir, headshot or melee)
	if hp <= 0.0:
		_die(dir)
		return true
	Sfx.play_at("zombie_hit%d" % randi_range(1, 3), pos, -6.0, randf_range(0.9, 1.15))
	if rising <= 0.0 and _attack_t < 0.0 and randf() < (0.6 if melee else 0.25):
		_stagger = 0.3
		_anim_now = ""
		_play("HitReact", 0.08, 1.4)
	return false


func _die(dir: Vector3) -> void:
	alive = false
	remove_from_group("zombies")
	collision_layer = 0
	collision_mask = 1
	_agent.avoidance_enabled = false     # living zombies walk over the body, not around it
	for h in _hitboxes:
		h.collision_layer = 0
	if not _drop(dir):
		_anim_now = ""
		_play("Death", 0.1, 1.0)
	_say("zombie_death%d" % randi_range(1, 3), -1.0, randf_range(0.85, 1.1))
	velocity = dir * 1.5
	if game:
		game.on_zombie_died(self)
	var tw := create_tween()
	tw.tween_interval(5.0)
	tw.tween_callback(func() -> void:
		if _ragdoll:
			_ragdoll.freeze())
	tw.tween_property(_model, "position:y", -1.4, 1.6)
	tw.tween_callback(queue_free)


## Falls over backwards like a rag doll. False if it can't: still half in the ground, or a
## model without the bones for it.
func _drop(dir: Vector3) -> bool:
	var skel := _model.find_child("Skeleton3D", true, false) as Skeleton3D
	var shapes: Array = _shape_cache.get(TYPES[kind]["model"], [])
	if skel == null or shapes.is_empty() or skel.find_bone("spine04") < 0 or _model.position.y < -0.1:
		return false
	_anim.pause()
	_ragdoll = SkeletonModifier3D.new()
	_ragdoll.set_script(load("res://scripts/zombie_ragdoll.gd"))
	skel.add_child(_ragdoll)
	skel.move_child(_ragdoll, 0)          # before the shirt and hair, so they hang on the falling body
	var side := global_basis.x * dir.dot(global_basis.x)
	_ragdoll.start(shapes, -global_basis.z, Vector3(velocity.x, 0, velocity.z), side * 0.6, last_head)
	set_physics_process(false)            # the body parts do the falling now
	return true
