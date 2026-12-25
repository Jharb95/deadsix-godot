# Unity copies of the models and sounds

The Unity version of the game lives in `unity/`. Its models are lighter copies of the Godot ones, made by these scripts.
Never edit the copies by hand: change the original (see the other folders in `tools/`), then make the copy again.

1. Get [gltfpack](https://www.npmjs.com/package/gltfpack): `npm install gltfpack` in any folder outside the game.
2. Write the animations made in Godot to files (only needed for zombies and soldiers):
   `godot --headless --path . -s tools/unity/dump_animations.gd -- /tmp/anims`
3. Make the copies: `python tools/unity/pack.py --gltfpack FOLDER --animations /tmp/anims`
   Add names to make only some: `guns arms soldiers zombies props things map surfaces sounds data moves`.
4. `python tools/unity/metas.py` gives new scripts and folders their Unity ids. Commit those `.meta` files too. Pictures, sounds and models must not have one.

Downtown is built inside Unity from `unity/Assets/Downtown/map.json`. After changing the map in Godot, write that file again:
`godot --headless --path . res://tools/unity/dump_map.tscn -- downtown unity/Assets/Downtown/map.json`, then use the menu
**Dead Six > Build Downtown again** in Unity.

## Checking without Unity

`python3 tools/unity/check.py --fetch` once, then `python3 tools/unity/check.py` compiles all scripts, and
`python3 tools/unity/check.py --rules` plays the rules of zombies mode (rounds, drops, the box, health, armor). Shaders,
models, scenes and how it plays can only be checked in Unity.

`python3 tools/unity/check.py --play` runs the real game scripts with a small stand-in for Unity (`mini/`), so mistakes show up
without the editor: zombies mode (also the map, AI teammates and helping each other up), the range, a PvP match against bots, a hosted match that three others join, and zombies mode with two friends. It needs the
.NET 8 SDK. The stand-in has no joints, so rag dolls fall apart in it.

To see where everything is: `python3 tools/unity/check.py --play /tmp/pics` writes down a few moments of a match, and
`node tools/unity/picture.mjs /tmp/pics FOLDER/node_modules/three` draws them (`npm install three` in FOLDER, and Playwright).
Light and colors are not Unity's: say so when you show these to anyone.

The hand positions, reload timings and gun placement are written in Godot's directions (x right, y up, -z forward).
`Axes` in `unity/Assets/Scripts/Guns/Place.cs` turns them into Unity's.
