extends RefCounted
## The car dealership: a hall of glass, 48 x 30 m and 6.6 m high, with six podiums. Its own furniture is drawn here too.
## place_dealership.py put it in the plan. pack_city.py notes where the podiums are, and CityMap.cs puts the cars on them.
##
##        back:   office | office | staff room | parts | handover bay with a roller door
##                 lounge and coffee    reception     sales desks
##                        podium 5               podium 6
##        front:  podium 1    podium 2   ENTRANCE   podium 3    podium 4

# x, z in the building's own space, and which way the car's nose points (0 = to the street, 90 = to +x)
const PODIUMS := [[-16.6, 9.4, 24.0], [-7.4, 9.4, 24.0], [7.4, 9.4, -24.0], [16.6, 9.4, -24.0], [-10.5, 0.8, 38.0], [10.5, 0.8, -38.0]]
const PODIUM_TOP := 0.21           # a car's wheels stand this high above the floor
const PODIUM_R := 2.84             # the flat part: cars up to 5 m long stay on it

const WHITE := Color(0.93, 0.93, 0.92)
const COAL := Color(0.075, 0.08, 0.088)
const RED := Color(0.66, 0.05, 0.045)
const CHROME := Color(0.74, 0.75, 0.76)
const OAK := Color(0.86, 0.76, 0.64)

var r: RefCounted                  # rooms.gd
var kit: RefCounted
var props: RefCounted


func setup(rooms: RefCounted) -> void:
	r = rooms
	kit = r.kit
	props = r.props
	_podium()
	_lamps()
	_desks()
	_displays()
	_wheels()
	_flags()


# ---------------------------------------------------------------- the building
func build() -> void:
	var tile := ["showfloor", Color(0.74, 0.75, 0.76)]
	r.shell({0: [["E", 0.0, 4.6, 5.2], ["G", -13.0, 21.2, 5.2], ["G", 13.0, 21.2, 5.2]], 1: [["G", -8.9, 11.0, 5.2]], 3: [["G", 8.9, 11.0, 5.2]],
			2: [["R", -16.4, 5.0, 3.8], ["D", 4.5, 1.5]]},
		[[[-24, -5, 24, 15] + tile, [-24, -15, -9, -5] + ["carpet", Color(0.42, 0.45, 0.50)], [-9, -15, 9, -5] + ["floortile", Color(0.78, 0.80, 0.80)],
			[9, -15, 24, -5] + ["showfloor", Color(0.62, 0.63, 0.65)]]], [], ["lacquer", Color(0.80, 0.80, 0.79)], "", ["plaster", Color(0.30, 0.31, 0.33)])
	_walls()
	for i in PODIUMS.size():
		var q: Array = PODIUMS[i]
		podium(q[0], q[1], q[2])
		var side := signf(q[0])
		r.p("show_stand", q[0] - side * 2.45, q[1] + 2.45, -side * 20.0)
	_hall()
	_back()
	_front()


## One podium with the ring of light over it. You can walk and drive up its edge from every side.
func podium(x: float, z: float, turn := 0.0) -> void:
	r.grp("podiums", 0.0)
	kit.put("podium", kit.at(x, r.y, z, turn))
	var foot := PackedVector3Array()
	for k in 24:
		var a := Vector3(cos(TAU * k / 24), 0, sin(TAU * k / 24))
		foot.append(Vector3(x, r.y, z) + a * 3.12)
		foot.append(Vector3(x, r.y + PODIUM_TOP, z) + a * PODIUM_R)
	kit.slope(foot)
	# where the car stands, so nobody's way leads through it. Smaller than any of the cars, which have solid shapes of their own in Unity
	kit.solid(kit.at(x, r.y + PODIUM_TOP, z, turn), Vector3(-0.8, 0, -2.1), Vector3(0.8, 0.85, 2.1), false)
	r.grp("halos", 0.0, false)
	kit.put("halo", kit.at(x, r.top, z))
	kit.lamp(Vector3(x, r.top - 1.75, z), 5.0, true, 10.0)
	r.real_light(Vector3(x, r.top - 1.5, z), Color(0.90, 0.96, 1.0), 1.1, 7.5)      # the cars aren't part of the city: they need a real one


## A wall of glass inside, 2.9 m high, with a closed wall above it. doors = [how far along, width]
func glaze(x0: float, z: float, x1: float, doors: Array) -> void:
	var t: Transform3D = kit.at(x0, r.y, z)
	var long := x1 - x0
	var high := 2.9
	r.grp("walls", 130.0)
	kit.wall("lacquer", t, Vector3(0, high, -0.07), Vector3(long, r.top - r.y, 0.07), COAL * 1.5, "u")
	var x := 0.0
	for d: Array in doors + [[long + 1.0, 0.0]]:
		var e := minf(d[0] - d[1] / 2, long)
		var n := maxi(1, roundi((e - x) / 1.5))
		r.grp("walls", 130.0)
		kit.box("steel", t, Vector3(x, 0, -0.03), Vector3(e, 0.07, 0.03), COAL, "d")
		for i in n + 1:
			var p := lerpf(x + 0.025, e - 0.025, float(i) / n)
			kit.box("steel", t, Vector3(p - 0.025, 0.0, -0.035), Vector3(p + 0.025, high, 0.035), COAL, "du")
		for y: float in [1.0, 1.5]:                           # the frosted stripes that keep people from walking into it
			kit.box("lacquer", t, Vector3(x + 0.05, y, -0.004), Vector3(e - 0.05, y + 0.06, 0.004), Color(0.8, 0.82, 0.83), "lr")
		kit.quad("glass", t * Vector3(x, 0.07, 0), t * Vector3(e, 0.07, 0), t * Vector3(e, high, 0), t * Vector3(x, high, 0))
		kit.solid(t, Vector3(x, 0, -0.04), Vector3(e, high, 0.04), false)
		if e >= long:
			break
		x = d[0] + d[1] / 2
		kit.box("steel", t, Vector3(e, 2.35, -0.035), Vector3(x, 2.42, 0.035), COAL)
		kit.quad("glass", t * Vector3(e, 2.42, 0), t * Vector3(x, 2.42, 0), t * Vector3(x, high, 0), t * Vector3(e, high, 0))
		r.over.doors.append([t, e, x, r.y, -0.8, 0.8])


func _walls() -> void:
	r.w(-9, -5, 9, -5, [[1.1, 1.5, "d"], [16.9, 1.5, "d"]])
	r.w(9, -5, 99, -5, [[8.0, 5.0, "raw", 3.7]])
	glaze(-23.68, -5.0, -9.07, [[3.6, 1.6], [11.0, 1.6]])
	r.w(-16.4, -99, -16.4, -5.03)
	r.w(-9, -99, -9, -5)
	r.w(0, -99, 0, -5, [[4.98, 1.5, "d"]])
	r.w(9, -99, 9, -5, [[4.5, 1.5, "d"]])
	# the opening to the handover bay: a dark steel frame, a little further in than the wall it covers
	r.grp("walls", 130.0)
	for q in [[14.42, 14.52, 0.0, 3.68], [19.48, 19.58, 0.0, 3.68], [14.42, 19.58, 3.68, 3.82]]:
		kit.box("steel", Transform3D(), Vector3(q[0], q[2], -5.11), Vector3(q[1], q[3], -4.89), COAL, "d" if q[2] == 0.0 else "")
	# behind the reception: oak slats on black, with the name in lights
	var h: float = r.top
	kit.box("lacquer", Transform3D(), Vector3(-6.7, 0, -4.93), Vector3(6.7, h, -4.89), COAL, "bdu")
	for i in 53:
		var x := -6.65 + i * 0.253
		kit.box("veneer", Transform3D(), Vector3(x, 0.12, -4.89), Vector3(x + 0.145, h, -4.83), OAK, "bud")
	kit.box("lacquer", Transform3D(), Vector3(-6.7, 0, -4.89), Vector3(6.7, 0.12, -4.82), COAL, "bd")
	for x: float in [-6.76, 6.7]:
		kit.box("glow_white", Transform3D(), Vector3(x, 0, -4.93), Vector3(x + 0.06, h, -4.86), Color.WHITE, "bdu")
	kit.box("lacquer", Transform3D(), Vector3(-4.7, 2.72, -4.86), Vector3(4.7, 3.72, -4.78), COAL, "b")
	kit.words("glow_white", kit.at(0, 3.22, -4.76), "HARBOR CITY MOTORS", 0.62, 0.05)
	anchor("glow_white", kit.at(0, 4.62, -4.80), 0.6)
	kit.lamp(Vector3(0, 3.4, -4.0), 2.2, true, 8.0)
	# dark panels behind the lounge and the sales desks, and what is where
	for s: float in [-1.0, 1.0]:
		kit.box("lacquer", Transform3D(), Vector3(minf(s * 23.69, s * 23.665), 0.0, -4.93), Vector3(maxf(s * 23.69, s * 23.665), h, 3.08), COAL * 0.4, "du")
		for i in 4:
			var z := -4.92 + i * 2.0
			var x := s * 23.68
			kit.box("lacquer", Transform3D(), Vector3(minf(x, x - s * 0.03), 0.0, z + 0.01), Vector3(maxf(x, x - s * 0.03), h, z + 1.99), COAL * 1.5, "du")
	kit.box("lacquer", Transform3D(), Vector3(9.0, 3.82, -4.93), Vector3(23.68, h, -4.90), COAL * 1.5, "b")
	kit.words("glow_white", kit.at(-16.4, 4.6, -4.91), "FINANCE & LEASING", 0.5, 0.04)
	kit.words("glow_white", kit.at(17.0, 4.6, -4.88), "NEW CAR DELIVERY", 0.5, 0.04)
	# slim columns
	for x: float in [-12.0, 12.0]:
		for z: float in [5.15, 13.4]:
			r.grp("walls", 0.0)
			kit.rod("lacquer", Transform3D(), Vector3(x, 0.0, z), Vector3(x, h, z), 0.2, -1, WHITE, 28, false)
			kit.rod("steel", Transform3D(), Vector3(x, 0.0, z), Vector3(x, 0.14, z), 0.215, -1, CHROME, 28)
			kit.solid(kit.at(x, 0, z), Vector3(-0.18, 0, -0.18), Vector3(0.18, h, 0.18))
	# lines of light in the ceiling
	for x: float in [-2.4, 2.4]:
		for i in 4:
			_line(x, 12.0 - i * 4.0, 0.0, 2.6)
	for x: float in [-20.6, -17.2, 17.2, 20.9]:
		_line(x, -0.8, 0.0, 2.4)
	for x: float in [-12.0, 12.0]:
		_line(x, 5.15, 90.0, 0.0)


func _line(x: float, z: float, turn: float, power: float) -> void:
	r.grp("halos", 0.0, false)
	kit.put("light_line", kit.at(x, r.top, z, turn))
	if power > 0.0:
		kit.lamp(Vector3(x, r.top - 0.5, z), power, true, 10.0)


## The sign: an anchor in a ring, as big around as r.
func anchor(m: String, t: Transform3D, big: float) -> void:
	var n := 40
	var bar := func(a: Vector2, b: Vector2, w: float) -> void:
		var d := (b - a).normalized()
		var s := Vector2(-d.y, d.x) * w / 2
		var p := func(v: Vector2, z: float) -> Vector3: return t * Vector3(v.x * big, v.y * big, z)
		for q in [[a - s, b - s, b + s, a + s]]:
			kit.quad(m, p.call(q[0], 0.03), p.call(q[1], 0.03), p.call(q[2], 0.03), p.call(q[3], 0.03))
			for i in 4:
				kit.quad(m, p.call(q[i], 0.0), p.call(q[(i + 1) % 4], 0.0), p.call(q[(i + 1) % 4], 0.03), p.call(q[i], 0.03))
	for i in n:
		bar.call(Vector2.from_angle(TAU * i / n), Vector2.from_angle(TAU * (i + 1.04) / n), 0.11)
	for i in 14:
		bar.call(Vector2(0, 0.5) + Vector2.from_angle(TAU * i / 14) * 0.13, Vector2(0, 0.5) + Vector2.from_angle(TAU * (i + 1.1) / 14) * 0.13, 0.09)
	bar.call(Vector2(0, -0.62), Vector2(0, 0.37), 0.12)
	bar.call(Vector2(-0.26, 0.18), Vector2(0.26, 0.18), 0.11)
	for i in 14:
		var a := lerpf(PI * 1.03, PI * 1.97, i / 14.0)
		var b := lerpf(PI * 1.03, PI * 1.97, (i + 1.08) / 14.0)
		bar.call(Vector2(cos(a) * 0.55, sin(a) * 0.52 - 0.12), Vector2(cos(b) * 0.55, sin(b) * 0.52 - 0.12), 0.11)
	for s: float in [-1.0, 1.0]:
		bar.call(Vector2(s * 0.55, -0.05), Vector2(s * 0.67, -0.24), 0.1)
		bar.call(Vector2(s * 0.55, -0.05), Vector2(s * 0.39, -0.2), 0.1)


func _hall() -> void:
	# reception
	r.p("show_reception", 0, -1.5)
	r.l("register", -1.5, -1.42, 180, false, 1.1)
	r.on("card_reader", -0.9, -1.35, 0, 1.1)
	r.on("computer", 0.9, -1.92, 180, 0.76)
	r.on("phone", 1.6, -1.9, 180, 0.76)
	r.p("office_chair", 0.9, -2.8, 0)
	r.p("office_chair", -1.3, -2.8, 8)
	r.on("table_lamp", 2.05, -1.45, 0, 1.1)
	r.p("show_brochures", 3.7, -1.4, 0)
	r.p("show_kiosk", -4.2, -0.9, 0)
	r.p("plant_floor_tall", -6.1, -4.2)
	r.p("plant_floor_tall", 6.1, -4.2)
	r.p("doormat", 0, 13.6)
	r.on("show_rug", 0, 9.4, 0, 0.0)
	# lounge, on the left
	r.on("show_rug", -18.6, -1.2, 0, 0.0)
	r.p("sofa_three_seat", -18.6, -3.6, 0)
	r.p("sofa_three_seat", -21.7, -1.2, 90)
	r.p("chair_lounge_midcentury", -16.1, -1.9, -90)
	r.p("chair_lounge_midcentury", -16.1, -0.5, -90)
	r.p("table_coffee_rect", -18.6, -1.2, 0)
	r.on("papers", -18.4, -1.2, 20, 0.42)
	r.on("show_tv", -23.66, -1.2, 90, 2.75)
	r.p("show_bar", -22.95, 2.5, 90)
	r.on("coffee_machine", -23.0, 3.1, 90, 1.05)
	r.on("glasses", -22.9, 2.2, 90, 1.05)
	r.p("stool_bar_metal", -21.9, 2.0, -90)
	r.p("stool_bar_metal", -21.9, 3.0, -90)
	r.p("water_cooler", -23.35, 0.75, 90)
	r.p("plant_floor_tall", -23.0, -4.3)
	r.p("plant_floor_tall", -22.9, 13.8)
	r.p("plant_floor_tall", 22.9, 13.8)
	# where the papers are signed, on the right
	for z: float in [-3.1, 0.7, 4.5]:
		r.p("show_desk", 21.5, z, -90)
		r.on("computer", 21.75, z - 0.35, 90, 0.75)
		r.on("papers", 21.4, z + 0.35, 70, 0.75)
		r.p("office_chair", 22.6, z, -90)
		r.p("chair_arm_modern", 20.15, z - 0.45, 90)
		r.p("chair_arm_modern", 20.15, z + 0.45, 90)
	r.on("desk_lamp", 21.75, 1.4, 90, 0.75)
	r.on("show_poster_0", 23.66, -2.9, -90, 2.9)
	r.on("show_poster_1", 23.66, 0.95, -90, 2.9)
	r.on("show_poster_2", 21.65, -4.92, 0, 2.9)
	# wheels to choose from, and the paints
	r.on("show_wheel_wall", 11.75, -4.92, 0, 0.35)
	for i in 6:
		r.on("show_wheel_%d" % (i % 3), 10.85 + (i % 3) * 0.9, -4.86, 0, 1.15 + (i / 3) * 0.9)
	r.p("plant_floor_tall", 14.6, 4.2)
	r.p("plant_floor_tall", -14.6, 4.2)


func _back() -> void:
	# lower ceilings, everywhere but in the bay
	var hall: float = r.top
	r.top = r.y + 3.2
	kit.group("dealership_low", 60.0)
	kit.quad("ceiling", Vector3(-23.7, r.top, -14.7), Vector3(8.93, r.top, -14.7), Vector3(8.93, r.top, -5.07), Vector3(-23.7, r.top, -5.07), Color(0.9, 0.9, 0.9).srgb_to_linear())
	# the manager and the one who does the loans, behind glass
	for x: float in [-20.0, -12.7]:
		r.p("show_desk", x, -10.4, 0)
		r.on("computer", x + 0.35, -10.6, 180, 0.75)
		r.on("papers", x - 0.4, -10.3, 10, 0.75)
		r.on("desk_lamp", x - 0.75, -10.6, 0, 0.75)
		r.p("office_chair", x, -11.5, 0)
		r.p("chair_arm_modern", x - 0.5, -9.1, 180)
		r.p("chair_arm_modern", x + 0.5, -9.1, 180)
		r.row("bookcase", x - 1.0, -14.45, x + 1.0, -14.45, 3)
		r.p("plant_floor_tall", x + 2.6, -14.1)
		r.lights(x - 3, -14, x + 3, -5.6, "lamp_panel", 4.2, 1.0, 1.7)
	r.on("show_paints", -23.66, -8.0, 90, 0.95)
	r.l("safe", -23.2, -13.2, 90, true)
	r.p("cabinet", -9.4, -12.4, -90)
	r.p("cabinet", -9.4, -11.9, -90)
	r.on("wall_clock", -16.32, -8.0, 90, 2.3)
	# staff room: the keys, lockers, a table
	r.p("desk", -6.9, -13.9, 180)
	r.on("computer", -6.9, -13.8, 0, 0.75)
	r.p("office_chair", -6.9, -13.0, 180)
	r.on("key_board", -8.92, -11.6, 90, 1.6)
	r.on("key_board", -8.92, -10.2, 90, 1.6)
	r.row("cabinet", -8.65, -8.6, -8.65, -7.6, 3, 90)
	r.p("table_cafe_round", -3.4, -8.6)
	r.p("chair_dining", -4.35, -8.6, 90)
	r.p("chair_dining", -2.45, -8.6, -90)
	r.p("kitchen", -1.75, -14.35, 0)
	r.on("coffee_pot", -1.2, -14.3, 0, 0.92)
	r.on("microwave", -2.2, -14.3, 0, 0.92)
	r.row("locker", -5.6, -5.35, -3.8, -5.35, 3, 180)
	r.p("copier", -0.5, -6.0, -90)
	r.l("safe", -0.5, -11.8, -90)
	r.lights(-8.6, -14.4, -0.4, -5.4, "lamp_panel", 4.0, 1.0, 1.7)
	# parts
	r.row("shelf_steel_frame", 1.0, -14.2, 5.6, -14.2, 7)
	r.row("wall_shelf_1_tools", 1.6, -5.32, 4.6, -5.32, 3, 180)
	r.p("tires", 8.3, -13.9)
	r.p("tires", 7.2, -14.0, 30)
	r.p("boxes_1", 4.4, -10.2, 10)
	r.p("boxes_0", 5.6, -10.1, -8)
	r.p("hand_truck", 0.6, -12.6, 90)
	r.l("crate", 8.3, -12.2, -90)
	r.lights(0.4, -14.4, 8.6, -5.4, "lamp_tube", 4.0, 1.0, 1.7)
	r.top = hall
	# the handover bay, where cars come in from the back and get their last polish
	r.p("workbench", 23.2, -9.0, -90)
	r.l("toolbox", 23.2, -9.0, -90, false, 0.9)
	r.p("tool_chest", 23.35, -6.8, -90)
	r.p("tool_chest", 23.35, -11.4, -90)
	r.p("tires", 9.8, -13.9, 20)
	r.p("mop_bucket", 10.6, -12.8, 30)
	r.p("ladder", 9.2, -7.0, 90)
	r.on("extinguisher", 9.09, -8.6, 90, 1.1)
	for q in [[14.6, 14.7, -13.6, -6.0], [19.3, 19.4, -13.6, -6.0]]:         # where the car goes
		kit.box("lacquer", Transform3D(), Vector3(q[0], 0.0, q[2]), Vector3(q[1], 0.016, q[3]), RED, "d")
	r.on("show_poster_2", 23.66, -9.0, -90, 3.4)
	for x: float in [12.6, 20.4]:
		for z: float in [-12.2, -7.6]:
			r.grp("halos", 0.0, false)
			kit.put("light_line", kit.at(x, r.top, z))
			kit.lamp(Vector3(x, r.top - 0.5, z), 3.6, true, 11.0)


## Outside, against the front: the name over the glass, flags, and planters by the door.
func _front() -> void:
	r.letters("HARBOR CITY MOTORS", 0, 6.27, 0.15, 0.95, "glow_white")
	var keep: int = kit.room
	kit.room = -1
	kit.group("dealership_sign", 260.0)
	var hd: float = r.b["d"] / 2
	for x: float in [-8.6, 8.6]:
		anchor("glow_white", kit.at(x, 6.27, hd + 0.13), 0.62)
	kit.group("dealership_flags", 170.0)
	for x: float in [-21.5, -12.0, 12.0, 21.5]:
		kit.put("show_flag", kit.at(x, 0, hd + 3.0))
		kit.solid(kit.at(x, 0, hd + 3.0), Vector3(-0.2, 0, -0.2), Vector3(0.2, 2.5, 0.2), false)
	for x: float in [-3.5, 3.5]:
		kit.put("planter", kit.at(x, 0, hd + 1.0))
		var s: Vector3 = kit.sizes["planter"]
		kit.solid(kit.at(x, 0, hd + 1.0), Vector3(-s.x, 0, -s.z), Vector3(s.x, s.y, s.z), false)
	# what the hall sheds on the pavement, and on the cars that stand there
	for x: float in [-16.0, -5.5, 5.5, 16.0]:
		r.real_light(Vector3(x, 3.6, hd + 2.2), Color(0.86, 0.94, 1.0), 3.0, 11.0)
	kit.room = keep


# ---------------------------------------------------------------- furniture
## A round shape: outline = [Vector2(how far from the middle, how high), ...] going up on the outside, then inward over the top.
func _round(m: String, outline: Array, c := Color.WHITE, n := 64, at := Transform3D()) -> void:
	var col := c.srgb_to_linear()
	var t: Transform3D = at
	for i in outline.size() - 1:
		var a: Vector2 = outline[i]
		var b: Vector2 = outline[i + 1]
		var d := (b - a).normalized()
		for k in n:
			var p := Vector3(cos(TAU * k / n), 0, sin(TAU * k / n))
			var q := Vector3(cos(TAU * (k + 1) / n), 0, sin(TAU * (k + 1) / n))
			var np := (t.basis * (p * d.y - Vector3(0, d.x, 0))).normalized()
			var nq := (t.basis * (q * d.y - Vector3(0, d.x, 0))).normalized()
			var up := Vector3.UP
			if b.x < 0.001:
				kit.tri(m, t * (q * a.x + up * a.y), t * (p * a.x + up * a.y), t * (up * b.y), col)
			else:
				kit.quad(m, t * (q * a.x + up * a.y), t * (p * a.x + up * a.y), t * (p * b.x + up * b.y), t * (q * b.x + up * b.y), col, Vector2.ONE, Vector2.ZERO, [nq, np, np, nq])


func _podium() -> void:
	props._make("podium", [], func() -> void:
		_round("steel", [Vector2(3.12, 0.012), Vector2(3.10, 0.03), Vector2(2.93, 0.165)], COAL * 1.5)      # the slope you drive up
		_round("glow_white", [Vector2(2.93, 0.165), Vector2(2.90, 0.19)])                                     # the light around it
		_round("steel", [Vector2(2.90, 0.19), Vector2(2.88, PODIUM_TOP), Vector2(2.80, PODIUM_TOP)], CHROME)
		_round("lacquer", [Vector2(2.80, PODIUM_TOP), Vector2(2.42, PODIUM_TOP)], COAL * 1.3)
		_round("steel", [Vector2(2.42, PODIUM_TOP + 0.001), Vector2(2.39, PODIUM_TOP + 0.001)], CHROME)      # the seam of the turntable
		_round("lacquer", [Vector2(2.39, PODIUM_TOP), Vector2(0, PODIUM_TOP)], WHITE))


func _lamps() -> void:
	props._make("halo", [], func() -> void:                        # a ring of light, 4.4 m across, 1.35 m under the ceiling
		_round("lacquer", [Vector2(2.08, -1.35), Vector2(2.08, -1.24), Vector2(2.2, -1.24), Vector2(2.2, -1.35)].map(func(v: Vector2) -> Vector2: return v), COAL, 56)
		_round("lacquer", [Vector2(2.2, -1.35), Vector2(2.2, -1.24), Vector2(2.06, -1.24)], COAL * 1.4, 56)
		_round("glow_white", [Vector2(2.06, -1.35), Vector2(2.2, -1.35)], Color.WHITE, 56)
		_round("glow_white", [Vector2(2.06, -1.24), Vector2(2.06, -1.35)], Color.WHITE, 56)
		for i in 4:
			var a := Vector3(cos(TAU * i / 4 + 0.4), 0, sin(TAU * i / 4 + 0.4)) * 2.13
			props._r("steel", a + Vector3(0, -1.24, 0), Vector3(a.x * 0.12, -0.03, a.z * 0.12), 0.004, -1, CHROME, 4)
		props._r("lacquer", Vector3(0, -0.05, 0), Vector3.ZERO, 0.32, -1, WHITE, 24))
	props._make("light_line", [], func() -> void:                  # 3 m of light, flush with the ceiling
		props._b("steel", Vector3(-0.07, -0.03, -1.5), Vector3(0.07, 0, 1.5), COAL, "u")
		props._b("glow_white", Vector3(-0.05, -0.034, -1.48), Vector3(0.05, -0.03, 1.48), Color.WHITE, "u"))


func _desks() -> void:
	props._make("show_reception", [2.6, 1.1, 0.45], func() -> void:
		props._b("steel", Vector3(-2.5, 0.012, -0.32), Vector3(2.5, 0.09, 0.32), COAL)
		props._b("glow_white", Vector3(-2.5, 0.09, -0.3), Vector3(2.5, 0.115, 0.335), Color.WHITE, "b")
		props._s("lacquer", Vector3(-2.6, 0.115, 0.02), Vector3(2.6, 1.05, 0.38), WHITE, 0.02)
		for x: float in [-2.6, 2.3]:
			props._s("lacquer", Vector3(x, 0.115, -0.6), Vector3(x + 0.3, 1.05, 0.1), WHITE, 0.02)
		for i in 26:                                              # a band of oak slats on the right half
			props._b("veneer", Vector3(0.3 + i * 0.085, 0.16, 0.38), Vector3(0.355 + i * 0.085, 1.0, 0.4), OAK, "b")
		props._s("lacquer", Vector3(-2.66, 1.05, -0.02), Vector3(2.66, 1.1, 0.45), COAL * 1.4, 0.012)
		props._s("oak", Vector3(-2.3, 0.72, -0.62), Vector3(2.3, 0.76, 0.02), OAK, 0.006)
		kit.words("steel", kit.at(-1.15, 0.6, 0.39), "WELCOME", 0.24, 0.012, COAL * 1.3))
	props._make("show_desk", [0.95, 0.75, 0.42], func() -> void:
		props._s("lacquer", Vector3(-0.95, 0.70, -0.42), Vector3(0.95, 0.75, 0.42), WHITE, 0.012)
		props._s("lacquer", Vector3(-0.95, 0.0, -0.42), Vector3(-0.89, 0.70, 0.42), WHITE, 0.01)
		props._b("veneer", Vector3(0.52, 0.03, -0.38), Vector3(0.93, 0.70, 0.36), OAK)
		for i in 3:
			props._b("veneer", Vector3(0.535, 0.05 + i * 0.215, -0.395), Vector3(0.915, 0.255 + i * 0.215, -0.38), OAK * 1.08, "f")
			props._b("steel", Vector3(0.66, 0.2 + i * 0.215, -0.41), Vector3(0.79, 0.212 + i * 0.215, -0.395), CHROME)
		props._b("veneer", Vector3(-0.89, 0.25, 0.27), Vector3(0.52, 0.70, 0.29), OAK)
		props._b("steel", Vector3(0.54, 0, -0.36), Vector3(0.91, 0.03, 0.34), COAL))
	props._make("show_bar", [1.2, 1.05, 0.36], func() -> void:
		props._b("steel", Vector3(-1.16, 0.0, -0.3), Vector3(1.16, 0.09, 0.26), COAL)
		props._b("veneer", Vector3(-1.2, 0.09, -0.34), Vector3(1.2, 1.0, 0.3), OAK)
		for i in 4:
			props._b("steel", Vector3(-0.6 + i * 0.6 - 0.603, 0.11, 0.3), Vector3(-0.6 + i * 0.6 - 0.597, 0.99, 0.302), COAL)
		props._s("lacquer", Vector3(-1.24, 1.0, -0.36), Vector3(1.24, 1.05, 0.38), WHITE, 0.012))


func _displays() -> void:
	props._make("show_stand", [0.24, 1.45, 0.15], func() -> void:      # the sheet next to each car
		props._s("steel", Vector3(-0.24, 0.012, -0.15), Vector3(0.24, 0.03, 0.15), COAL * 1.3, 0.006)
		props._s("lacquer", Vector3(-0.235, 0.03, -0.02), Vector3(0.235, 1.45, 0.012), COAL, 0.006)
		props._on("show_sheet", -0.215, 0.82, 0.215, 1.425, 0.0135)
		props._b("lacquer", Vector3(-0.235, 0.74, 0.012), Vector3(0.235, 0.765, 0.016), RED, "b"))
	props._make("show_brochures", [0.28, 1.4, 0.2], func() -> void:
		props._s("steel", Vector3(-0.27, 0.012, -0.2), Vector3(0.27, 0.03, 0.2), COAL * 1.3, 0.006)
		for x: float in [-0.26, 0.24]:
			props._b("steel", Vector3(x, 0.03, -0.1), Vector3(x + 0.02, 1.4, -0.08), COAL * 1.3)
		for i in 4:
			var t := Transform3D(Basis(Vector3.RIGHT, -0.3), Vector3(0, 0.38 + i * 0.27, 0.02))
			kit.box("lacquer", t, Vector3(-0.26, -0.01, -0.012), Vector3(0.26, 0.17, -0.004), WHITE)
			kit.box("lacquer", t, Vector3(-0.26, -0.015, -0.012), Vector3(0.26, 0.03, 0.03), WHITE)
			for k in 3:
				props._on("show_brochure_%d" % ((k + i) % 3), -0.24 + k * 0.163, 0.0, -0.092 + k * 0.163, 0.21, 0.004 + 0.002 * k, Color.WHITE, Rect2(0, 0, 1, 1), t)
				kit.box("card", t, Vector3(-0.24 + k * 0.163, 0.0, -0.004), Vector3(-0.092 + k * 0.163, 0.209, 0.003), Color(0.9, 0.9, 0.88), "f"))
	props._make("show_kiosk", [0.5, 1.35, 0.25], func() -> void:
		props._s("steel", Vector3(-0.35, 0.012, -0.24), Vector3(0.35, 0.035, 0.24), COAL * 1.3, 0.008)
		props._s("lacquer", Vector3(-0.12, 0.035, -0.09), Vector3(0.12, 1.0, 0.0), WHITE, 0.015)
		var t := Transform3D(Basis(Vector3.RIGHT, -0.42), Vector3(0, 1.12, 0.02))
		kit.soft("lacquer", t, Vector3(-0.51, -0.3, -0.05), Vector3(0.51, 0.3, 0.0), COAL, 0.012)
		props._on("show_config", -0.48, -0.27, 0.48, 0.27, 0.0015, Color.WHITE, Rect2(0, 0, 1, 1), t))
	props._make("show_tv", [], func() -> void:                      # 3 m of screen on the wall, 0,0,0 in the middle at the back
		props._s("steel", Vector3(-1.55, -0.88, 0.02), Vector3(1.55, 0.88, 0.07), COAL * 0.6, 0.008)
		props._on("show_wall", -1.52, -0.855, 1.52, 0.855, 0.0712)
		props._b("steel", Vector3(-0.4, -0.3, 0), Vector3(0.4, 0.3, 0.02), COAL))
	for k in 3:
		props._make("show_poster_%d" % k, [], func() -> void:       # 3.2 x 1.8 m, in a thin frame that stands off the wall
			props._b("steel", Vector3(-1.5, -0.8, 0), Vector3(1.5, 0.8, 0.03), COAL, "bf")
			props._s("steel", Vector3(-1.62, -0.92, 0.03), Vector3(1.62, 0.92, 0.055), CHROME, 0.006)
			props._on("show_poster_%d" % k, -1.6, -0.9, 1.6, 0.9, 0.0562))
	props._make("show_rug", [], func() -> void:
		props._b("carpet", Vector3(-1.8, 0.013, -1.8), Vector3(1.8, 0.024, 1.8), Color(0.12, 0.13, 0.15), "du")
		props._flat("show_rug", -1.8, -1.8, 1.8, 1.8, 0.024))
	props._make("show_paints", [], func() -> void:                  # every color you can have, on small bent plates
		props._s("lacquer", Vector3(-1.1, 0, 0), Vector3(1.1, 1.5, 0.03), WHITE, 0.01)
		var paints := [RED, Color(0.85, 0.86, 0.87), Color(0.03, 0.03, 0.035), Color(0.03, 0.12, 0.42), Color(0.92, 0.62, 0.04), Color(0.30, 0.32, 0.34), Color(0.03, 0.20, 0.10),
			Color(0.62, 0.64, 0.66), Color(0.90, 0.28, 0.03), Color(0.20, 0.03, 0.06), Color(0.10, 0.35, 0.62), Color(0.20, 0.17, 0.13), Color(0.75, 0.72, 0.62), Color(0.32, 0.10, 0.42), Color(0.45, 0.62, 0.68)]
		for i in 15:
			var x := -0.84 + (i % 5) * 0.42
			var y := 1.06 - (i / 5) * 0.4
			for j in 6:                                             # bent, so they catch the light like a fender
				var a := lerpf(-1.0, 1.0, j / 6.0)
				var b := lerpf(-1.0, 1.0, (j + 1) / 6.0)
				var p := func(v: float, h: float) -> Vector3: return Vector3(x + v * 0.17, h, 0.03 + 0.05 * (1.0 - v * v))
				var na := Vector3(a * 0.6, 0, 1).normalized()
				var nb := Vector3(b * 0.6, 0, 1).normalized()
				kit.quad("lacquer", p.call(a, y), p.call(b, y), p.call(b, y + 0.3), p.call(a, y + 0.3), (paints[i] as Color).srgb_to_linear(), Vector2.ONE, Vector2.ZERO, [na, nb, nb, na]))


## Three kinds of alloy wheels with their tires, 0,0,0 in the middle at the back, and the panel they hang on.
func _wheels() -> void:
	props._make("show_wheel_wall", [], func() -> void:
		props._s("lacquer", Vector3(-1.5, 0, 0), Vector3(1.5, 2.3, 0.05), COAL, 0.01)
		props._b("lacquer", Vector3(-1.5, 2.3, 0), Vector3(1.5, 2.36, 0.05), RED, "b")
		kit.words("steel", kit.at(0, 0.2, 0.055), "PICK YOUR WHEELS", 0.16, 0.012, WHITE))
	var lying := Transform3D(Basis(Vector3.RIGHT, PI / 2), Vector3.ZERO)       # what was up looks to the front
	for k in 3:
		var metal: Color = [CHROME, Color(0.20, 0.21, 0.22), Color(0.62, 0.52, 0.32)][k]
		props._make("show_wheel_%d" % k, [], func() -> void:
			_round("carpet", [Vector2(0.27, 0.0), Vector2(0.315, 0.02), Vector2(0.325, 0.05), Vector2(0.325, 0.15), Vector2(0.31, 0.185), Vector2(0.245, 0.2)], Color(0.05, 0.05, 0.052), 30, lying)
			_round("steel", [Vector2(0.245, 0.198), Vector2(0.238, 0.205), Vector2(0.228, 0.2), Vector2(0.215, 0.10), Vector2(0.19, 0.06)], metal, 30, lying)
			_round("steel", [Vector2(0.2, 0.06), Vector2(0, 0.06)], Color(0.03, 0.03, 0.032), 30, lying)
			_round("steel", [Vector2(0.15, 0.06), Vector2(0.15, 0.08), Vector2(0.05, 0.08)], CHROME * 0.55, 24, lying)      # the brake disc
			var many: int = [5, 10, 7][k]
			for i in many:
				var a := TAU * i / many + PI / 2
				for s: float in ([-0.11, 0.11] if k == 0 else [0.0]):          # pairs, single thin ones, wide ones
					var w: float = [0.012, 0.012, 0.024][k]
					var from := Vector3(cos(a + s * 0.6) * 0.04, sin(a + s * 0.6) * 0.04, 0.165)
					var to := Vector3(cos(a + s) * 0.224, sin(a + s) * 0.224, 0.185)
					var d := (to - from).normalized()
					var side := d.cross(Vector3.BACK).normalized()
					kit.box("steel", Transform3D(Basis(d, side, d.cross(side)), from), Vector3(0, -w, -0.012), Vector3(from.distance_to(to), w, 0.014), metal, "lr")
			_round("steel", [Vector2(0.06, 0.12), Vector2(0.058, 0.18), Vector2(0.045, 0.19), Vector2(0.032, 0.19), Vector2(0.03, 0.182), Vector2(0, 0.182)], metal, 18, lying)
			for i in 5:
				var a := TAU * i / 5
				props._r("steel", Vector3(cos(a) * 0.045, sin(a) * 0.045, 0.18), Vector3(cos(a) * 0.045, sin(a) * 0.045, 0.196), 0.007, -1, CHROME * 0.6, 6))


func _flags() -> void:
	props._make("show_flag", [], func() -> void:                     # a feather flag, 4 m high, on a cross of steel
		for a: float in [0.0, PI / 2]:
			kit.box("steel", Transform3D(Basis(Vector3.UP, a + PI / 4), Vector3.ZERO), Vector3(-0.42, 0, -0.03), Vector3(0.42, 0.025, 0.03), COAL * 1.5)
		var n := 14
		var pole := func(k: float) -> Vector3: return Vector3(-0.32 + 0.62 * pow(maxf(k - 0.62, 0.0) / 0.38, 2.2), 4.05 * k - 0.25 * pow(maxf(k - 0.62, 0.0) / 0.38, 2.0), 0)
		props._r("steel", Vector3(-0.32, 0.0, 0), pole.call(0.1), 0.02, -1, CHROME, 8)
		for i in n:
			props._r("steel", pole.call(0.1 + 0.9 * i / n), pole.call(0.1 + 0.9 * (i + 1) / n), 0.014, -1, CHROME, 6)
		var edge := func(k: float) -> Vector3:                        # the loose side hangs in a soft wave
			var p: Vector3 = pole.call(k)
			return Vector3(maxf(p.x + 0.02, 0.36 - 0.10 * pow(1.0 - k, 2.0)), p.y, 0.05 * sin(k * 9.0))
		for i in n:
			var a := 0.17 + 0.83 * i / n
			var b := 0.17 + 0.83 * (i + 1) / n
			var c: Color = (WHITE if a > 0.17 and a < 0.27 else RED * 1.2).srgb_to_linear()
			kit.quad("carpet", pole.call(a), edge.call(a), edge.call(b), pole.call(b), c)
			kit.quad("carpet", edge.call(a), pole.call(a), pole.call(b), edge.call(b), c)
		for s: float in [0.0, PI]:
			for i in 4:
				var y := 3.0 - i * 0.5
				kit.words("lacquer", Transform3D(Basis(Vector3.UP, s), Vector3(0.03, y, 0.0)).translated_local(Vector3(0, 0, 0.05)), "CARS"[i], 0.36, 0.004, WHITE))
