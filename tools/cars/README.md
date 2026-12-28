# The cars you can own

Makes the three cars of the Unity version: `falke`, `kaze` and `hoshi` in `unity/Assets/Resources/Cars/`. Their list, with names and
prices, is `CarKind.cs`; `Car.cs` says which parts a model needs.

## How it works

Muzz's pictures show each car from the front, the rear and both sides. `outlines.py` has the outlines traced in them. `kinds.py` has each body
as a few curves, and `fit.py` moves the points of those curves, and the cameras, until the body just touches the outlines from all sides at
once, while it stays as wide as the real car (`measured/`). On average it is less than 1.5 cm off. `traced.py` turns a spot in a picture
into the place on the body, so lamps, windows, doors and openings are where the pictures have them (`details.py`).

`build.py` cuts all that into the surface, takes the doors out, lines them, and makes the cabin. `parts.py` has the seats and wheels, `finer.py` the small
things you see up close (lamp glass, seals, brakes, belts, stitching, door cards, knobs),
`looks.py` the pictures, `pack.py` (with `lighter.mjs`) the game's files, `draw.py` takes pictures in Blender. Much of it comes from
`tools/vehicles`, which makes the parked cars.

```
pip install bpy scipy shapely scikit-image pillow numba mapbox_earcut          # and: npm install meshoptimizer, in FOLDER
python3 tools/cars/looks.py /tmp/cars
python3 tools/cars/build.py /tmp/cars falke
python3 tools/cars/pack.py /tmp/cars FOLDER /tmp/cars/out falke
python3 tools/cars/draw.py /tmp/cars falke /tmp/cars/look.jpg fl,rl,in,door near
```

Then copy `falke.gltf` and `falke.bin` from `out`, and `cars_*` from `/tmp/cars`, to the Unity folder.

## Good to know

- Near is about 165,000 triangles (two doors) or 200,000 (four), Far about 7,000. LIMIT in `pack.py` sets that. Origin on the ground in the middle, front to +z.
- Doors, wheels and the steering wheel are parts of their own, for getting in and for driving.
- The glass is only there from outside: from the driver's seat you look out through nothing, so the dark tint doesn't get in the way.
- `panes.py` cuts every window out of the glass of all eight cars (these three and the parked ones of the city) as a part of its own, `Pane_0` and so on,
  and writes where they are to `unity/Assets/Scripts/Cars/CarPanes.cs`. Bullets get into a car through those and nowhere else (`CarGlass.cs`), and a
  window that's shot out is that part, hidden. Run `python3 tools/cars/panes.py` after making any car again, then `mini.dll car-glass` (see `tools/unity`).
- `wheels.py` makes a finished car ready for driving (`pack.py` runs it): the calipers get a node of their own (they don't roll along), each wheel gets a disc
  that looks like its spokes at speed, and the soft shadow under the car is a part of its own, so it can stay on the road.
- `e30.py` dresses the Falke the way dalbarq1 made it in `tools/handling-lab`: wing, front, lamps, mirrors, exhaust and silver wheels (`pack.py` runs it too). The shapes are in `e30.npz`. It first takes off
  the old parts his take the place of (lamps, trunk spoiler, mirrors), lays the bumper's lamps along the paint, and fills in the red beside the windscreen. It refuses a Falke that is already dressed.
- The names are made up. The Falke's badge is our own: six blue and white wedges for Dead Six, where the lab has BMW's four. The other two have none.
- After running `fit.py kaze`, keep the last two points of its `tail` in line with the one before: the pictures don't show them.
- The sounds of the door come from `tools/make_car_sounds.py`, the engine, tires and crashes from `tools/make_engine_sounds.py`.

## References

Muzz's twelve pictures, for shapes and details. Real sizes: BMW M3 E30 (auto-data.net), Mitsubishi Lancer Evolution IX and Nissan Silvia
S15 (vehiclesizes.com). The cabins aren't in the pictures (their glass is black); they are made up in the way of cars of that time.
