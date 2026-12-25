# Parked vehicles

Makes the parked cars of the loot city in the Unity version: `car_sedan`, `car_hatch`, `car_suv` and `car_van` in
`unity/Assets/Resources/City/Cars/`. The Godot version keeps its old, simple cars.

## How it works

`kinds.py` has the curves of each body, `shape.py` turns them into a smooth surface and cuts outlines into it, `build.py` adds
windows, doors, lamps, grille, mirrors, wipers, handles, cabin and underside (`parts.py`: wheels, seats), `looks.py` makes the
shared pictures, `pack.py` (with `lighter.mjs`) writes the light copies, `draw.py` takes pictures in Blender.

```
pip install bpy scipy shapely scikit-image pillow numba moderngl        # and: npm install meshoptimizer, in FOLDER
python3 tools/vehicles/looks.py /tmp/cars
python3 tools/vehicles/build.py /tmp/cars sedan
python3 tools/vehicles/pack.py /tmp/cars FOLDER /tmp/cars/out sedan
python3 tools/vehicles/draw.py /tmp/cars sedan_near /tmp/cars/look.jpg
python3 tools/vehicles/facing.py /tmp/cars/holes.png /tmp/cars/out/sedan.gltf
```

Then copy `sedan.gltf` and `sedan.bin` to the Unity folder as `car_sedan.gltf` and `car_sedan.bin`, change `"sedan.bin"` to
`"car_sedan.bin"` inside the .gltf, and run `tools/unity/metas.py`. `python3 tools/unity/draw_city.py` shows them on the street.

## Good to know

- Each file has a node Near (about 30,000 triangles) and a node Far (about 2,400). Origin on the ground in the middle.
- The body is a material called Paint in neutral light gray; `CityMap.cs` gives every car its own color. All kinds share one set of pictures.
- Always run `facing.py` after changing a shape. It paints surfaces seen from behind pink. Blender's pictures don't show them.
- Every car has the same license plate, because the plate is part of the shared picture.
- The wheels are separate pieces while building, but the packed file joins them. Cars you can drive will need them apart.

## References

Photos on Wikimedia Commons, only looked at and measured, nothing copied into the game. Seen from the side: Buick Verano Pro 003, Golf R
mk7 side view, Honda Passport TrailSport Elite (side view). Other angles: Hyundai Sonata LF, Toyota RAV4 XA50, Ford Transit
(HS Hotel Supplies, Lincare), '15 Ford F-150 Crew Cab. No brand names or badges are used, and the license plate is made up.
