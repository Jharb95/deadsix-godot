# Parked vehicles

Makes the parked cars of the loot city in the Unity version: `car_sedan`, `car_hatch`, `car_suv`, `car_van` and `car_ambulance` in
`unity/Assets/Resources/City/Cars/`. The Godot version keeps its old, simple cars, and shows a plain white van for an ambulance.

## How it works

`kinds.py` has the curves of each body, `shape.py` turns them into a smooth surface and cuts outlines into it, `build.py` adds
windows, doors, lamps, grille, mirrors, wipers, handles, cabin and underside (`parts.py`: wheels, seats), `looks.py` makes the
shared pictures and the number plates, `livery.py` each kind's own paint pictures (dirt, door seams, the ambulance's stripes and words), `pack.py` (with `lighter.mjs`) writes the light copies, `draw.py` takes pictures in Blender.

```
pip install bpy scipy shapely scikit-image pillow numba moderngl        # and: npm install meshoptimizer, in FOLDER
python3 tools/vehicles/looks.py /tmp/cars
python3 tools/vehicles/build.py /tmp/cars sedan
python3 tools/vehicles/pack.py /tmp/cars FOLDER /tmp/cars/out sedan
python3 tools/vehicles/draw.py /tmp/cars sedan_near /tmp/cars/look.jpg
python3 tools/vehicles/facing.py /tmp/cars/holes.png /tmp/cars/out/car_sedan.gltf
```

Then copy `car_sedan.gltf` and `car_sedan.bin` from `out`, and `vehicle_*`, `plate_*` and `car_sedan_paint*` from `/tmp/cars`, to the Unity
folder, and run `python3 tools/unity/pack.py seams`, then `python3 tools/cars/panes.py`, which makes each window a part of its own for bullets (see `tools/cars`). `python3 tools/unity/draw_city.py` shows them on the street.

## Good to know

- Each file has a node Near (about 42,000 triangles) and a node Far (about 2,700). Origin on the ground in the middle.
- The body is a material called Paint in neutral light gray; `CityMap.cs` gives every car its own color. All kinds share the pictures
  of the parts and the glass; each has its own paint picture.
- Always run `facing.py` after changing a shape. It paints surfaces seen from behind pink. Blender's pictures don't show them.
- There are eight number plates; `CityMap.cs` hands them out in turn.
- The soft shadow under a car is part of its glass, in both versions, so it doesn't seem to float.
- The ambulance is the box van with other paint and lights (`ambulance()` in `kinds.py` and `build.py`). Its emblem is made up: the red
  cross and the Star of Life are protected signs. Where they stand: `tools/city/rooms.gd`, at the hospital.
- The wheels are separate pieces while building, but the packed file joins them. Cars you can drive will need them apart.

## References

Photos on Wikimedia Commons, only looked at and measured, nothing copied into the game. Seen from the side: Buick Verano Pro 003, Golf R
mk7 side view, Honda Passport TrailSport Elite (side view). Other angles: Hyundai Sonata LF, Toyota RAV4 XA50, Ford Transit
(HS Hotel Supplies, Lincare), '15 Ford F-150 Crew Cab. No brand names or badges are used, and the license plate is made up.
The ambulance's words and stripes follow the sizes in the American ambulance standard KKK-A-1822 (AMBULANCE mirrored on the hood, large on
the sides and back, an emblem on each side and the roof). The town's name and the service are made up.
