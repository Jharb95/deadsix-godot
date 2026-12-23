@tool
class_name WallBuy
extends Node3D
## A gun drawn in chalk on a wall. Walk up and press E to buy it.
## If you already own it, E buys a full refill of ammo for 500 points.

@export var weapon_id := "m4":
	set(v):
		weapon_id = v
		if is_inside_tree():
			_build()
@export var cost := 1200:
	set(v):
		cost = v
		if is_inside_tree():
			_build()

var _visual: Node3D


func _ready() -> void:
	_build()
	if not Engine.is_editor_hint():
		add_to_group("interactable")


func _build() -> void:
	if _visual:
		_visual.queue_free()
	_visual = Node3D.new()
	add_child(_visual)
	var font := load("res://assets/fonts/PermanentMarker.woff2")

	# chalk frame
	var frame := MeshInstance3D.new()
	var quad := QuadMesh.new()
	quad.size = _frame_size()
	frame.mesh = quad
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = _chalk_texture()
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.albedo_color = Color(1, 1, 1, 0.85)
	frame.material_override = mat
	frame.position.z = 0.005
	frame.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_visual.add_child(frame)

	_hang_model()

	var label := Label3D.new()
	label.text = "%s\n%d" % [_title(), cost]
	label.font = font
	label.font_size = 64
	label.pixel_size = _label_scale()
	label.modulate = Color(0.95, 0.95, 0.9, 0.95)
	label.outline_size = 0
	label.position = Vector3(0, _label_y(), 0.01)
	label.shaded = false
	_visual.add_child(label)


func _frame_size() -> Vector2:
	return Vector2(1.5, 0.95)


func _label_scale() -> float:
	return 0.0028


func _label_y() -> float:
	return -0.34


## What's written under it.
func _title() -> String:
	return WeaponData.get_stats(weapon_id)["name"]


## The gun itself, hung on the wall.
func _hang_model() -> void:
	var gun_scene := load(WeaponData.model_path(weapon_id)) as PackedScene
	if gun_scene:
		var gun: Node3D = gun_scene.instantiate()
		_visual.add_child(gun)
		gun.rotation_degrees = Vector3(0, 90, 0)    # muzzle points to the side
		var aabb := _aabb(gun)
		var s := 1.05 / maxf(aabb.size.z, 0.2)
		s = minf(s, 3.5)
		gun.scale = Vector3.ONE * s
		var c := aabb.get_center()
		gun.position = Vector3(-c.z * s, -c.y * s + 0.08, maxf(0.06, aabb.size.x * s * 0.5 + 0.005))    # a drum hangs clear of the wall


func _aabb(n: Node3D) -> AABB:
	var box := AABB()
	var first := true
	for m in n.find_children("*", "MeshInstance3D", true, false):
		var mi := m as MeshInstance3D
		var t := n.transform.affine_inverse() * _rel(mi, n)
		var b := t * mi.get_aabb()
		box = b if first else box.merge(b)
		first = false
	return box


func _rel(node: Node3D, top: Node3D) -> Transform3D:
	var t := Transform3D()
	var cur: Node = node
	while cur and cur != top.get_parent():
		if cur is Node3D:
			t = (cur as Node3D).transform * t
		cur = cur.get_parent()
	return t


static var _tex: Texture2D
static func _chalk_texture() -> Texture2D:
	if _tex:
		return _tex
	var w := 300
	var h := 190
	var img := Image.create(w, h, false, Image.FORMAT_RGBA8)
	var rng := RandomNumberGenerator.new()
	rng.seed = 42
	# rough chalk rectangle, drawn as lots of little dabs
	for side in 4:
		for k in 2:
			var steps := 900
			for i in steps:
				var t := float(i) / steps
				var x := 0.0
				var y := 0.0
				var j := rng.randf_range(-2.5, 2.5) + k * 3.0
				match side:
					0: x = lerpf(10, w - 10, t); y = 10 + j
					1: x = w - 10 + j; y = lerpf(10, h - 10, t)
					2: x = lerpf(w - 10, 10, t); y = h - 10 + j
					3: x = 10 + j; y = lerpf(h - 10, 10, t)
				if rng.randf() < 0.85:
					var a := rng.randf_range(0.35, 0.9)
					for dy in range(-1, 2):
						for dx in range(-1, 2):
							var px := int(x) + dx
							var py := int(y) + dy
							if px >= 0 and py >= 0 and px < w and py < h:
								var c := img.get_pixel(px, py)
								img.set_pixel(px, py, Color(0.95, 0.95, 0.92, maxf(c.a, a * rng.randf_range(0.5, 1.0))))
	img.generate_mipmaps()
	_tex = ImageTexture.create_from_image(img)
	return _tex


# ---------------------------------------------------------------- buying
## What a refill of ammo costs when you already own this gun.
const AMMO_COST := 500


func prompt_text(player: Node) -> String:
	var stats := WeaponData.get_stats(weapon_id)
	if player.has_weapon(weapon_id):
		return "Hold [E] for %s ammo [%d]" % [stats["name"], AMMO_COST]
	return "Hold [E] to buy %s [%d]" % [stats["name"], cost]


func interact(player: Node) -> void:
	var owned: bool = player.has_weapon(weapon_id)
	var price := AMMO_COST if owned else cost
	if not player.spend(price):
		Sfx.play("deny", -4.0)
		return
	Sfx.play("buy", -3.0)
	if owned:
		player.refill_ammo(weapon_id)
	else:
		player.give_weapon(weapon_id)
