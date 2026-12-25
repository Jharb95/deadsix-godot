# Parked vehicles (paused, not finished)

Detailed replacements for the parked cars of the loot city, for the Unity version. Paused on 2026-12-25 at Muzz's request.
Nothing in the game uses these files yet; the old cars are untouched.

## How it works

`kinds.py` has the curves of each body, `shape.py` turns them into a smooth surface and cuts outlines into it, `build.py` adds
windows, doors, lamps, grille, mirrors, wipers, handles, cabin and underside (`parts.py`: wheels, seats), `looks.py` makes the
shared pictures, `pack.py` (with `lighter.mjs`) writes the light copies, `draw.py` takes pictures in Blender.

```
pip install bpy scipy shapely scikit-image pillow numba        # and: npm install meshoptimizer, in FOLDER
python3 tools/vehicles/looks.py /tmp/cars
python3 tools/vehicles/build.py /tmp/cars sedan
python3 tools/vehicles/draw.py /tmp/cars sedan /tmp/cars/look.jpg
python3 tools/vehicles/pack.py /tmp/cars FOLDER /tmp/cars/out sedan
```

## Agreed with the city thread

- Files go in `unity/Assets/Resources/City/Cars/`: `car_sedan`, `car_hatch`, `car_suv`, `car_van` (.gltf), extra kinds welcome.
  Then run `tools/unity/metas.py`. `unity/Assets/Scripts/City` and `tools/unity/pack_city.py` belong to that thread, which places the cars.
- Origin on the ground in the middle, facing the way of the old cars, meters. Material "Paint" in neutral light gray (tinted per
  car), the rest in one or two materials. Nodes "Near" (up to about 25,000 triangles) and "Far" (up to about 1,500).

## Left to do

1. Sedan: the full model (about 550,000 triangles) looks good, but the light copies from `pack.py` DON'T WORK YET. In the one run,
   Near came out at 137,000 triangles and still visibly broken (wheels, lamps, hood torn). Far has 1,500 but wasn't looked at.
   Likely causes: "parts" is made of thousands of loose pieces that can't be simplified (cabin lining, flat-shaded walls), and one
   error limit is shared by all materials. Better: build wheels and small parts light from the start, and simplify only the skin.
   Check the last fixes (black trim over the door pillar, black panel under the windscreen, plate the right way round, tail lamps).
2. Hatchback, SUV, van; then maybe a pickup, police car or taxi. Only the sedan has curves so far.
3. Put the files in the Unity folder, load them in Unity, and tell the city thread.
4. Later, for driving: wheels are made as separate pieces, but the packed file joins them.

## References

Photos on Wikimedia Commons, only looked at and measured, nothing copied into the game. Seen from the side: Buick Verano Pro 003, Golf R
mk7 side view, Honda Passport TrailSport Elite (side view). Other angles: Hyundai Sonata LF, Toyota RAV4 XA50, Ford Transit
(HS Hotel Supplies, Lincare), '15 Ford F-150 Crew Cab. No brand names or badges are used, and the license plate is made up.
