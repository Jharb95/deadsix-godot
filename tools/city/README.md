# The Trenches (the loot city)

`maps/city.scn` is made by these scripts. Don't change it by hand in the editor: the next build would undo that.
Change the scripts and build again (about a minute altogether).

```
python3 tools/city/layout.py plan.png                                  # streets, lots and buildings -> layout.json
python3 tools/city/ground.py                                           # their shapes on the ground -> ground.json
godot --headless --path . -s res://tools/city/build_city.gd            # -> maps/city.scn, maps/city/meshes, walkable.res
python3 tools/city/bake_light.py <city_for_light.json> <folder>        # soft light in and around the buildings
godot --headless --path . -s res://tools/city/pack_light.gd -- <folder># -> maps/city/light_*.res
```

`city_for_light.json` is written by the build into Godot's user folder. Skip the first two if only rooms changed.
The Python parts need numpy, pillow, scipy, shapely, numba (and bpy for `cars.py`).

| File | What it has |
|---|---|
| `layout.py` | Where everything is: roads (width and course), the canal, lots, 210 buildings, squad starts, exits |
| `ground.py`, `ground.gd` | Streets, curbs, sidewalks, paint, canal, bridges, parked cars, street lamps, the edge of the map |
| `facade.gd` | The outside of buildings: looks, windows, shopfronts, roofs, fire escapes |
| `rooms.gd` | The insides. One function per place, plus the loot in it: `l(kind, x, z, turn, rich)` |
| `props.gd` | Furniture and small things. `SIZE` is how much of it is solid |
| `markers.gd` | Walkable ground, and the `Raid` node: `Spawns`, `Exits`, `Loot`, `Cops`. Tries every spot out first and says which ones don't fit |
| `kit.gd` | The drawing toolbox under all of it |
| `surfaces.py`, `cars.py` | Wall and floor pictures; the four car models (an ambulance is a white van here) |
| `shot.tscn` | Takes pictures: `-- <folder> name:x,y,z:tx,ty,tz` |

Good to know:

- A building's own space has its front at +z. Turn 0 looks to +z, 90 to +x.
- Doors indoors are at least 1.56 m wide, or the bots can't get through.
- Lamps indoors aren't real lights: `kit.lamp()` puts them in the baked light, which costs nothing while playing.
  Street lamps and signs are real lights.
- The city is on visual layer 12, upstairs floors on 13, so the minimap can leave them out.
- Godot can't save some things without a screen (many-copies buffers, 3D pictures, per-object shader values).
  They are kept as metadata and set by `maps/city/city.gd` when the map opens.

## Where things come from

- Surfaces and furniture: Poly Haven and ambientCG scans, CC0, from the npm packages `fitout-assets` and
  `aframe-enviropacks` (named in `surfaces.py`).
- Buildings, cars, street furniture and signs are drawn by these scripts after photos of real ones.
  The names on signs are made up, and the cars aren't copies of a brand.

## The car dealership

`dealership.gd` holds Harbor City Motors: 48 x 30 m, six podiums, reception, lounge, sales desks, offices, parts and a handover bay. Muzz had it put
by Grand Avenue on 2026-12-27, where nine houses stood. `place_dealership.py` did that in `layout.json`; `layout.py` would undo it. The `dice` in
`layout.json` and the end of `ground.py` keep every other shop, street lamp and parked car the way it was, which Muzz's own furniture edits need.
To take out more houses later, do it the same way: build first, then keep the dice from `city_dice.json` for whatever follows a house that goes.

`PODIUMS` in `dealership.gd`: x, z in the building's own space and which way the car looks. `pack_city.py` writes them into `city.bytes`, and
`CityMap.Showroom` puts the cars for sale on them. The flat top is 5.7 m across. A car gets out over the podium's sloped edge, through the opening
under "NEW CAR DELIVERY" and the roller door in the back (5 m wide, 3.8 high).

## Flicker

Two surfaces in exactly the same place flicker in the game, and still pictures often don't show it. `pack_city.py` moves such pairs a millimetre
apart by itself (`flicker.py --apart`, about three minutes) and prints how many are left: it must end with 0. After every build of the city, run
`python3 tools/city/flicker.py <Godot's user folder>/city_doors.json` (`build_city.gd` writes that file): it looks through `city.bytes` at every
doorway and must end with "0 of them flicker". Add `all` to list the rest of the city too.
