# Unity copies of the models and sounds

The Unity version of the game lives in `unity/`. Its models are lighter copies of the Godot ones, made by these scripts.
Never edit the copies by hand: change the original (see the other folders in `tools/`), then make the copy again.

1. Get [gltfpack](https://www.npmjs.com/package/gltfpack): `npm install gltfpack` in any folder outside the game.
2. Write the animations made in Godot to files (only needed for zombies and soldiers):
   `godot --headless --path . -s tools/unity/dump_animations.gd -- /tmp/anims`
3. Make the copies: `python tools/unity/pack.py --gltfpack FOLDER --animations /tmp/anims`
   Add names to make only some: `guns arms soldiers zombies props surfaces sounds data`.
4. `python tools/unity/metas.py` gives new files their Unity ids. Commit the `.meta` files too.

The hand positions, reload timings and gun placement are written in Godot's directions (x right, y up, -z forward).
`Axes` in `unity/Assets/Scripts/Guns/Place.cs` turns them into Unity's.
