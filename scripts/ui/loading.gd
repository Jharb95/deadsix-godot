class_name Loading
extends CanvasLayer
## The screen between places: the map's picture, a tip, and a bar. The next scene loads in the background, so the
## game doesn't freeze. If that scene has ready_to_show(), the picture stays up until it says yes.
##   Loading.go("res://scenes/raid.tscn", "city")

const TIPS := [
	"The green smoke marks the exits that are open. Not every exit is open every time.",
	"Kill somebody and you get their body cam: it shows where they came from, and where their squad is.",
	"Press X when a cop tells you to stop. You lose the loot, but you keep your guns and armor.",
	"Die, and everything you carry stays with your body. Leave your best gun at home if you can't afford to lose it.",
	"Safes hold the best loot, but cracking one sets off an alarm.",
	"Cops leave you alone until you rob something or shoot somebody.",
	"Wounds don't heal by themselves in the city. Press H to use a bandage.",
	"Anything you don't take to an exit isn't yours yet.",
	"Computer squads search the same containers you do. An empty one means somebody was here.",
	"When the time runs out, the police lock the city down and arrest everybody who's still inside.",
]
const PATIENCE := 45.0          # seconds, then it shows the scene ready or not

static var _held := {}          # what was loaded ahead of time, so that it's still there when it's needed

var _scene := ""
var _need: Array[String] = []
var _bar: ProgressBar
var _all: Control
var _t := 0.0
var _switched := false
var _shown := 0.0


static func go(scene: String, map_id := "") -> void:
	var tree := Engine.get_main_loop() as SceneTree
	for old in tree.root.get_children():
		if old is Loading:
			return                      # already on the way
	var l := Loading.new()
	l._scene = scene
	l._need = [scene]
	if map_id != "" and Maps.LIST.has(map_id):
		l._need.append(Maps.LIST[map_id]["scene"])
	l._build(map_id, scene.contains("home"))
	tree.root.add_child(l)


static func busy() -> bool:
	return (Engine.get_main_loop() as SceneTree).root.get_children().any(func(c): return c is Loading and not c.is_queued_for_deletion())


func _build(map_id: String, home: bool) -> void:
	layer = 100
	process_mode = Node.PROCESS_MODE_ALWAYS
	_all = Control.new()
	_all.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(_all)
	var back := ColorRect.new()
	back.color = Color(0.03, 0.035, 0.045)
	back.set_anchors_preset(Control.PRESET_FULL_RECT)
	_all.add_child(back)
	var path := "res://assets/ui/map_%s.jpg" % ("home" if home else map_id)
	if ResourceLoader.exists(path):
		var pic := TextureRect.new()
		pic.texture = load(path)
		pic.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		pic.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
		pic.set_anchors_preset(Control.PRESET_FULL_RECT)
		pic.modulate = Color(0.62, 0.62, 0.66)
		_all.add_child(pic)
	var shade := ColorRect.new()
	shade.set_anchors_preset(Control.PRESET_FULL_RECT)
	var sh := Shader.new()
	sh.code = "shader_type canvas_item;\nvoid fragment(){ COLOR = vec4(0.02,0.025,0.035, smoothstep(0.45, 1.0, UV.y) * 0.95); }"
	var m := ShaderMaterial.new()
	m.shader = sh
	shade.material = m
	_all.add_child(shade)
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 8)
	_all.add_child(box)
	UI.place(box, 0.0, 1.0, 80, -220, 1100, 160)
	UI.label(box, "GOING HOME" if home else "INTO THE CITY" if map_id == "city" else "GOING IN  ·  " + Maps.display_name(map_id).to_upper(), 54, Color.WHITE, UI.bold())
	var tip := UI.label(box, TIPS.pick_random(), 22, Color(1, 1, 1, 0.8))
	tip.autowrap_mode = TextServer.AUTOWRAP_WORD
	_bar = ProgressBar.new()
	_bar.show_percentage = false
	_bar.max_value = 1.0
	_bar.step = 0.001
	_bar.custom_minimum_size = Vector2(1100, 8)
	for part in [["background", Color(1, 1, 1, 0.14)], ["fill", UI.GOLD]]:
		var sb := StyleBoxFlat.new()
		sb.bg_color = part[1]
		sb.set_corner_radius_all(4)
		_bar.add_theme_stylebox_override(part[0], sb)
	box.add_child(_bar)


func _ready() -> void:
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	get_tree().paused = false
	Engine.time_scale = 1.0
	for path in _need:
		ResourceLoader.load_threaded_request(path)


func _process(delta: float) -> void:
	_t += delta
	if not _switched:
		_load_more(delta)
		return
	var scene := get_tree().current_scene
	_shown += delta
	_bar.value = lerpf(_bar.value, 1.0, clampf(delta * 3.0, 0, 1))
	if scene == null or (_shown < PATIENCE and scene.has_method("ready_to_show") and not scene.ready_to_show()):
		return
	set_process(false)
	var tw := create_tween()
	tw.tween_property(_all, "modulate:a", 0.0, 0.45)
	tw.tween_callback(queue_free)


func _load_more(delta: float) -> void:
	var sum := 0.0
	var done := true
	for path in _need:
		var p := []
		var s := ResourceLoader.load_threaded_get_status(path, p)
		if s == ResourceLoader.THREAD_LOAD_IN_PROGRESS:
			done = false
			sum += p[0]
		else:
			sum += 1.0
	_bar.value = lerpf(_bar.value, sum / _need.size() * 0.85, clampf(delta * 6.0, 0, 1))
	if not done or _t < 0.4:
		return
	_held.clear()
	for path in _need:
		_held[path] = ResourceLoader.load_threaded_get(path)
	_switched = true
	if _held[_scene] == null:
		push_error("Couldn't load " + _scene)
		get_tree().change_scene_to_file("res://scenes/main_menu.tscn")
		return
	get_tree().change_scene_to_packed(_held[_scene])
