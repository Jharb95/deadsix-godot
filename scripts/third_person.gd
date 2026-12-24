class_name ThirdPerson
extends Node3D
## Debug menu: watch your own soldier over the shoulder. Add it to the player to switch it on,
## free it to go back to first person.
##
## Shots still come from your eyes. The camera turns to look at whatever your eyes are looking
## at, so the crosshair stays true.

const SHOULDER := Vector3(0.65, 0.2, 2.7)        # right, up and back from your eyes
const SHOULDER_ADS := Vector3(0.55, 0.12, 1.5)   # closer while aiming
const CAMERA_RADIUS := 0.2                       # keeps the picture out of walls
const MIN_FOV := 45.0                            # sniper zoom is meant for a scope, not this view
const HIDE_BODY := 0.8                           # squeezed against a wall: don't look through your own head


## Your own soldier: the same one other players see, moved by your player instead of the network.
class Body extends RemotePlayer:
	var player: Player

	func _ready() -> void:
		look = player.look
		super()
		remove_from_group("teammates")
		_label.visible = false

	func _process(delta: float) -> void:
		var p := player
		var gun := p.current_gun()
		var down: bool = p.downed or (not p.alive and p.game != null and p.game.game_over)
		apply_state(p.global_position, p.global_rotation.y, Vector2(p.velocity.x, p.velocity.z).length(),
			p.crouch, WeaponData.tag(gun.id, gun.level) if not gun.is_empty() else "", p.alive, down, p.points,
			p.pitch, p.doing(), p.doing_progress())
		global_position = _target_pos      # no smoothing needed, it's your own computer
		rotation.y = _target_yaw
		super(delta)

	func _travel(_delta: float) -> Vector3:
		return Vector3(player.velocity.x, 0, player.velocity.z)


var player: Player
var body: Body

var _cam: Camera3D


func _init(p: Player) -> void:
	player = p
	top_level = true


func _ready() -> void:
	body = Body.new()
	body.player = player
	body.game = player.game
	add_child(body)
	_cam = Camera3D.new()
	_cam.cull_mask = player.camera.cull_mask
	_cam.near = player.camera.near
	_cam.far = player.camera.far
	add_child(_cam)
	_place_camera()
	_cam.make_current()
	player.view_container.visible = false
	player.fired.connect(_on_fired)


func _exit_tree() -> void:
	player.view_container.visible = true
	if player.camera.is_inside_tree():
		player.camera.make_current()


func _process(_delta: float) -> void:
	_place_camera()


func _place_camera() -> void:
	var eye := player.camera.global_transform
	eye.basis = eye.basis.orthonormalized()
	var space := get_world_3d().direct_space_state
	var off := eye.basis * SHOULDER.lerp(SHOULDER_ADS, player.ads)
	if not player.noclip:
		var q := PhysicsShapeQueryParameters3D.new()
		var ball := SphereShape3D.new()
		ball.radius = CAMERA_RADIUS
		q.shape = ball
		q.transform.origin = eye.origin
		q.motion = off
		q.collision_mask = 1
		off *= space.cast_motion(q)[0]
	body.visible = body.visible and off.length() > HIDE_BODY
	# what the bullet would hit (walls and zombies)
	var ahead := -eye.basis.z
	var ray := PhysicsRayQueryParameters3D.create(eye.origin, eye.origin + ahead * 250.0, 1 | 8)
	ray.collide_with_areas = true
	var hit := space.intersect_ray(ray)
	var dist := 250.0 if hit.is_empty() else maxf(eye.origin.distance_to(hit.position), 1.0)
	_cam.look_at_from_position(eye.origin + off, eye.origin + ahead * dist, eye.basis.y)
	_cam.fov = maxf(player.camera.fov, MIN_FOV)


func _on_fired(_gun: String) -> void:
	body._show_shot()
