extends Node
## Player settings (mouse, video, audio) and the key bindings.
## Saved to user://settings.cfg so they stick between play sessions.

signal changed

const PATH := "user://settings.cfg"

var mouse_sensitivity := 0.25      # degrees per mouse pixel
var ads_sensitivity := 0.7         # multiplier while aiming down sights
var invert_y := false
var fov := 80.0
var master_volume := 0.8
var sfx_volume := 1.0
var fullscreen := false
var vsync := true
var show_fps := false
var quality := 2                   # 0 low, 1 medium, 2 high
var motion_blur := true            # off = no smeared mist, and the camera glides (see player.gd)
var dev_unlocked := false          # debug menu unlocked (Ctrl+Alt+Shift+D)
var map_id := "downtown"           # last map picked
var player_name := ""              # your name in online games
var pvp_gun := "m4"                # the gun you start with in PvP
var pvp_skill := 1                 # how good the bots are: 0 easy, 1 normal, 2 hard

var _env: Environment = null       # the map being shown

# Key bindings. Each action -> list of keys / mouse buttons.
const ACTIONS := {
	"move_forward": [KEY_W], "move_back": [KEY_S], "move_left": [KEY_A], "move_right": [KEY_D],
	"jump": [KEY_SPACE], "sprint": [KEY_SHIFT], "crouch": [KEY_C, KEY_CTRL],
	"fire": [MOUSE_BUTTON_LEFT], "aim": [MOUSE_BUTTON_RIGHT], "reload": [KEY_R],
	"interact": [KEY_E], "melee": [KEY_V, KEY_F], "weapon_1": [KEY_1], "weapon_2": [KEY_2], "weapon_3": [KEY_3],
	"next_weapon": [MOUSE_BUTTON_WHEEL_DOWN, KEY_Q], "prev_weapon": [MOUSE_BUTTON_WHEEL_UP],
	"plate": [KEY_G], "pause": [KEY_ESCAPE], "scoreboard": [KEY_TAB],
	# raids
	"heal": [KEY_H], "surrender": [KEY_X], "body_cam": [KEY_B], "map": [KEY_M],
}


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	_setup_input()
	load_settings()
	apply()


func _setup_input() -> void:
	for action in ACTIONS:
		if not InputMap.has_action(action):
			InputMap.add_action(action)
		InputMap.action_erase_events(action)
		for code in ACTIONS[action]:
			var ev: InputEvent
			if action in ["fire", "aim", "next_weapon", "prev_weapon"] and code is int and code <= MOUSE_BUTTON_WHEEL_RIGHT and code != KEY_Q:
				ev = InputEventMouseButton.new()
				ev.button_index = code
			else:
				ev = InputEventKey.new()
				ev.physical_keycode = code
			InputMap.action_add_event(action, ev)


func load_settings() -> void:
	var cfg := ConfigFile.new()
	if cfg.load(PATH) != OK:
		return
	mouse_sensitivity = cfg.get_value("mouse", "sensitivity", mouse_sensitivity)
	ads_sensitivity = cfg.get_value("mouse", "ads_sensitivity", ads_sensitivity)
	invert_y = cfg.get_value("mouse", "invert_y", invert_y)
	fov = cfg.get_value("video", "fov", fov)
	fullscreen = cfg.get_value("video", "fullscreen", fullscreen)
	vsync = cfg.get_value("video", "vsync", vsync)
	show_fps = cfg.get_value("video", "show_fps", show_fps)
	quality = cfg.get_value("video", "quality", quality)
	motion_blur = cfg.get_value("video", "motion_blur", motion_blur)
	master_volume = cfg.get_value("audio", "master", master_volume)
	sfx_volume = cfg.get_value("audio", "sfx", sfx_volume)
	dev_unlocked = cfg.get_value("dev", "unlocked", dev_unlocked)
	map_id = cfg.get_value("game", "map", map_id)
	player_name = cfg.get_value("game", "name", player_name)
	pvp_gun = cfg.get_value("game", "pvp_gun", pvp_gun)
	pvp_skill = clampi(cfg.get_value("game", "pvp_skill", pvp_skill), 0, 2)


func save_settings() -> void:
	var cfg := ConfigFile.new()
	cfg.set_value("mouse", "sensitivity", mouse_sensitivity)
	cfg.set_value("mouse", "ads_sensitivity", ads_sensitivity)
	cfg.set_value("mouse", "invert_y", invert_y)
	cfg.set_value("video", "fov", fov)
	cfg.set_value("video", "fullscreen", fullscreen)
	cfg.set_value("video", "vsync", vsync)
	cfg.set_value("video", "show_fps", show_fps)
	cfg.set_value("video", "quality", quality)
	cfg.set_value("video", "motion_blur", motion_blur)
	cfg.set_value("audio", "master", master_volume)
	cfg.set_value("audio", "sfx", sfx_volume)
	cfg.set_value("dev", "unlocked", dev_unlocked)
	cfg.set_value("game", "map", map_id)
	cfg.set_value("game", "name", player_name)
	cfg.set_value("game", "pvp_gun", pvp_gun)
	cfg.set_value("game", "pvp_skill", pvp_skill)
	cfg.save(PATH)


func apply() -> void:
	DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_FULLSCREEN if fullscreen else DisplayServer.WINDOW_MODE_WINDOWED)
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_ENABLED if vsync else DisplayServer.VSYNC_DISABLED)
	AudioServer.set_bus_volume_db(0, linear_to_db(maxf(master_volume, 0.0001)))
	_apply_motion_blur()
	changed.emit()


## Called by the map so shadows / effects follow the quality setting.
func apply_quality(env: Environment, sun: DirectionalLight3D) -> void:
	_env = env
	_apply_motion_blur()
	if env:
		env.ssao_enabled = quality >= 1
		env.glow_enabled = true
		env.volumetric_fog_enabled = quality >= 2 and env.fog_enabled
	if sun:
		sun.shadow_enabled = true
		sun.directional_shadow_max_distance = [40.0, 70.0, 110.0][quality]
	get_viewport().msaa_3d = [Viewport.MSAA_DISABLED, Viewport.MSAA_2X, Viewport.MSAA_4X][quality]


## The mist (High quality) blends each frame with the ones before it, which leaves
## a smear behind anything that moves. The game has no other blur effect.
func _apply_motion_blur() -> void:
	if _env:
		_env.volumetric_fog_temporal_reprojection_enabled = motion_blur
