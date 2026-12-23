class_name DroppedMag
extends RigidBody3D
## The empty magazine after a reload: falls, bounces, lies there a moment and sinks into the ground.

const LIES := 3.0               # seconds before it starts to sink
const SINKS := 1.2
const MOST := 12                # never more than this many at once

var _age := 0.0


## mag: the gun's own magazine (it's copied). at: where it is right now, in the world.
static func spawn(parent: Node, mag: MeshInstance3D, at: Transform3D, push: Vector3) -> void:
	if parent == null or mag == null:
		return
	var old := parent.get_tree().get_nodes_in_group("dropped_mags")
	if old.size() >= MOST:
		old[0].queue_free()
	var d := DroppedMag.new()
	d.add_to_group("dropped_mags")
	var box := mag.get_aabb()
	var m := MeshInstance3D.new()
	m.name = "Mag"
	m.mesh = mag.mesh
	m.material_override = mag.material_override      # an upgraded gun's colors
	m.position = -box.get_center()              # turns about its own middle
	d.add_child(m)
	var rounds := mag.get_node_or_null("Rounds") as MeshInstance3D
	if rounds and rounds.visible:               # it wasn't empty
		var r := MeshInstance3D.new()
		r.name = "Rounds"
		r.mesh = rounds.mesh
		m.add_child(r)
	var shape := BoxShape3D.new()
	shape.size = box.size * 0.92
	var c := CollisionShape3D.new()
	c.shape = shape
	d.add_child(c)
	d.mass = 0.4
	d.collision_layer = 0                       # nobody trips over it
	d.collision_mask = 1
	d.continuous_cd = true
	d.gravity_scale = 1.3
	parent.add_child(d)
	d.global_transform = at.orthonormalized() * Transform3D(Basis.IDENTITY, box.get_center())
	d.linear_velocity = push
	d.angular_velocity = at.basis.orthonormalized() * Vector3(randf_range(-3.0, 3.0), randf_range(-2.0, 2.0), randf_range(-3.0, 3.0))


func _physics_process(delta: float) -> void:
	_age += delta
	if _age < LIES:
		return
	freeze = true
	global_position.y -= delta * 0.12
	if _age > LIES + SINKS:
		queue_free()
