extends Node
## Plays sound effects. Sfx.play("buy") for UI / your own sounds,
## Sfx.play_at("zombie_groan1", position) for sounds that come from a place in the world.
## Guns: Sfx.shot("ak47") for your own, Sfx.shot_at("ak47", position) for a teammate's.
## The other gun sounds are normal sounds: "ak47_out", "ak47_in", "ak47_bolt", "ak47_dry".

const SOUNDS := [
	"hitmarker", "headshot", "kill",
	"dirt_rise",
	"player_hurt", "step1", "step2", "step3", "step4", "land", "knife_swing", "knife_hit",
	"buy", "deny", "points", "round_start", "round_end", "game_over", "ui_click", "ui_hover",
	"brute_step1", "brute_step2", "brute_step3", "brute_step4",
	"press_start", "press_hit", "press_done",
	"plate_out", "plate_in", "armor_hit", "armor_break",
	"power_drop", "power_hum", "power_ammo", "power_double", "power_skull", "power_nuke", "power_tick", "power_tock", "power_end",
	"perk_hum", "perk_vend", "perk_cap", "perk_jab", "perk_lost", "power_perk",
	"boss_roar1", "boss_roar2", "boss_slam", "boss_clang1", "boss_clang2", "boss_clang3", "boss_mask", "boss_crash", "boss_throw", "boss_rubble", "boss_in",
	"alarm", "whistle", "cuffs", "rustle", "dial",
	"ambience_wind", "ambience_rain", "thunder1", "thunder2", "thunder3",
]

const SHOTS := 3         # takes per gun, so a burst doesn't sound like one sound repeating
const SWIPES := 24       # zombie swipes that can sound at once: as many as there can be zombies
const SWIPE_DB := 3.0    # how loud one swipe is right next to you
const FAR_SHOTS := 2     # takes from further away, for teammates

var streams := {}
var _guns2d: Array[AudioStreamPlayer] = []      # guns get their own players: the boom of one
var _guns3d: Array[AudioStreamPlayer3D] = []    # shot is still going when the next ones start
var _swipes: Array[AudioStreamPlayer3D] = []    # swipes too, so that none is ever skipped
var _next_swipe := 0
var _next2d := 0
var _next3d := 0
var _take := 0
var _pool2d: Array[AudioStreamPlayer] = []
var _pool3d: Array[AudioStreamPlayer3D] = []


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	for s in SOUNDS:
		streams[s] = load("res://assets/sounds/%s.wav" % s)
	# zombie voices (made by tools/make_zombie_voice.py)
	for v in [["groan", 8], ["growl", 5], ["scream", 4], ["breath", 3], ["attack", 3], ["hit", 3], ["death", 3]]:
		for i in int(v[1]):
			var n := "zombie_%s%d" % [v[0], i + 1]
			streams[n] = load("res://assets/sounds/%s.wav" % n)
	_load_guns()
	for i in 16:
		var p := AudioStreamPlayer.new()
		add_child(p)
		_pool2d.append(p)
	for i in 32:
		var p := AudioStreamPlayer3D.new()
		p.unit_size = 6.0
		p.max_distance = 60.0
		p.attenuation_filter_cutoff_hz = 8000.0
		add_child(p)
		_pool3d.append(p)
	for i in SWIPES:
		var p := AudioStreamPlayer3D.new()
		p.unit_size = 6.0
		p.max_distance = 60.0
		p.attenuation_filter_cutoff_hz = 8000.0
		add_child(p)
		_swipes.append(p)


func _load_guns() -> void:
	# a limiter keeps fast guns from crackling when their shots pile up
	var bus := AudioServer.bus_count
	AudioServer.add_bus(bus)
	AudioServer.set_bus_name(bus, "Guns")
	var limit := AudioEffectHardLimiter.new()
	limit.ceiling_db = -1.0
	limit.release = 0.08
	AudioServer.add_bus_effect(bus, limit)
	for id in WeaponData.WEAPONS:
		var parts := ["dry"]
		for i in SHOTS:
			parts.append("shot%d" % (i + 1))
		for i in FAR_SHOTS:
			parts.append("far%d" % (i + 1))
		parts.append_array(["shell1", "shell2", "pump", "open", "close"] if WeaponData.WEAPONS[id].get("pump", false) else ["out", "in", "bolt"])
		for part in parts:
			var n := "%s_%s" % [id, part]
			streams[n] = load("res://assets/sounds/guns/%s.wav" % n)
	for i in 16:
		var p := AudioStreamPlayer.new()
		p.bus = "Guns"
		add_child(p)
		_guns2d.append(p)
	for i in 16:
		var p := AudioStreamPlayer3D.new()
		p.bus = "Guns"
		p.unit_size = 9.0
		p.max_distance = 120.0
		p.attenuation_filter_cutoff_hz = 6000.0
		add_child(p)
		_guns3d.append(p)


## Your own gun going off.
func shot(id: String, volume_db := -1.0) -> void:
	_take = (_take + randi_range(1, SHOTS - 1)) % SHOTS      # never the same take twice in a row
	var p := _guns2d[_next2d]
	_next2d = (_next2d + 1) % _guns2d.size()                 # the oldest one, which has almost faded out
	p.stream = streams.get("%s_shot%d" % [id, _take + 1])
	if p.stream == null:
		return
	p.volume_db = _vol(volume_db)
	p.pitch_scale = randf_range(0.98, 1.02)
	p.play()


## Somebody else's gun going off over there.
func shot_at(id: String, pos: Vector3, volume_db := -3.0) -> void:
	var p := _guns3d[_next3d]
	_next3d = (_next3d + 1) % _guns3d.size()
	p.stream = streams.get("%s_far%d" % [id, randi_range(1, FAR_SHOTS)])
	if p.stream == null:
		return
	p.global_position = pos
	p.volume_db = _vol(volume_db)
	p.pitch_scale = randf_range(0.97, 1.03)
	p.play()


func _vol(db: float) -> float:
	return db + linear_to_db(maxf(Settings.sfx_volume, 0.0001))


func play(sound: String, volume_db := 0.0, pitch := 1.0) -> AudioStreamPlayer:
	if not streams.has(sound):
		push_warning("missing sound " + sound)
		return null
	var p: AudioStreamPlayer = null
	for q in _pool2d:
		if not q.playing:
			p = q
			break
	if p == null:
		p = _pool2d[0]
	p.stream = streams[sound]
	p.volume_db = _vol(volume_db)
	p.pitch_scale = pitch
	p.play()
	return p


func play_at(sound: String, pos: Vector3, volume_db := 0.0, pitch := 1.0) -> void:
	if not streams.has(sound):
		return
	var p: AudioStreamPlayer3D = null
	for q in _pool3d:
		if not q.playing:
			p = q
			break
	if p == null:
		return  # too many sounds at once; skip this one
	p.stream = streams[sound]
	p.global_position = pos
	p.volume_db = _vol(volume_db)
	p.pitch_scale = pitch
	p.play()


## A zombie swinging at someone. Always plays. The more swipes near this one are already
## sounding, the quieter it is, so a whole crowd together is about as loud as one or two.
func swipe_at(sound: String, pos: Vector3, pitch := 1.0) -> void:
	if not streams.has(sound):
		return
	var crowd := 1
	for q in _swipes:
		if q.playing and q.global_position.distance_to(pos) < 6.0:
			crowd += 1
	var p := _swipes[_next_swipe]
	_next_swipe = (_next_swipe + 1) % _swipes.size()      # the oldest one, which is over by now
	p.stream = streams[sound]
	p.global_position = pos
	p.volume_db = _vol(SWIPE_DB - 10.0 * log(crowd) / log(10.0))
	p.max_db = clampf(p.volume_db, -24.0, 6.0)      # or up close they'd all be equally loud
	p.pitch_scale = pitch
	p.play()


func ui_click() -> void:
	play("ui_click", -4.0)
