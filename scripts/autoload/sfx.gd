extends Node
## Plays sound effects. Sfx.play("buy") for UI / your own sounds,
## Sfx.play_at("zombie_groan1", position) for sounds that come from a place in the world.

const SOUNDS := [
	"shot_pistol", "shot_rifle", "shot_smg", "shot_shotgun", "shot_sniper",
	"reload_out", "reload_in", "reload_bolt", "dry_fire", "pump",
	"hitmarker", "headshot", "kill",
	"dirt_rise",
	"player_hurt", "step1", "step2", "step3", "step4", "land", "knife_swing", "knife_hit",
	"buy", "deny", "points", "round_start", "round_end", "game_over", "ui_click", "ui_hover",
	"plate_out", "plate_in", "armor_hit", "armor_break",
	"ambience_wind",
]

var streams := {}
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


func ui_click() -> void:
	play("ui_click", -4.0)
