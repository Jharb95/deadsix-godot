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
