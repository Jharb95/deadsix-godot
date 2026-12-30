# Unity copies of the models and sounds

The Unity version of the game lives in `unity/`. Its models are lighter copies of the Godot ones, made by these scripts.
Never edit the copies by hand: change the original (see the other folders in `tools/`), then make the copy again.

1. Get [gltfpack](https://www.npmjs.com/package/gltfpack): `npm install gltfpack` in any folder outside the game.
2. Write the animations made in Godot to files (only needed for zombies and soldiers):
   `godot --headless --path . -s tools/unity/dump_animations.gd -- /tmp/anims`
3. Make the copies: `python tools/unity/pack.py --gltfpack FOLDER --animations /tmp/anims`
   The buildings of Downtown keep every triangle: with fewer, doors and arches lose their shape. Other copies may move a little
   (OFF in `pack.py`). After changing a soldier or a gun, `pack.py far` makes the simple version that is drawn from
   further away. New parked cars need `python tools/unity/pack.py seams` afterwards, for the light on mirrored parts.
   Add names to make only some: `guns arms soldiers zombies props things map surfaces sounds data moves raid`.
   Soldiers get their armholes moved up into the armpit at the end (`armpits.py`, which says why); after making a soldier's pieces again with `tools/gore`, run `python3 tools/unity/armpits.py` yourself.
4. `python tools/unity/metas.py` gives new scripts and folders their Unity ids. Commit those `.meta` files too. Pictures, sounds and models must not have one.

Downtown is built inside Unity from `unity/Assets/Downtown/map.json`. After changing the map in Godot, write that file again:
`godot --headless --path . res://tools/unity/dump_map.tscn -- downtown unity/Assets/Downtown/map.json`, then use the menu
**Dead Six > Build Downtown again** in Unity.

The Trenches (the loot city) is a packed file. After changing it in Godot:
`godot --headless --path . -s res://tools/unity/dump_city.gd -- /tmp/city`, then `python3 tools/unity/pack_city.py /tmp/city`.
Which shelves can be searched and what each safe needs is at the top of `pack_city.py` (SHELVES, LOCKS). The scene has a
`LootSpot` for each of them, made by **Dead Six > Build The Trenches again**; changes made by hand in the scene are lost then.
What lies on a shelf is drawn between `kit.goods = true` and `false` in `tools/city/props.gd`: the game hides that part when the shelf has been
emptied (`CityMap.ShowGoods`). What's drawn while `kit.opened` is 0, 1 or 2 is the opposite: it only shows once it's empty, and each thing gets one of the
three (`_cabinet` in `props.gd`: closed drawers are goods, open ones with papers hanging out are not). In Godot nothing changes. `draw_city.py --looted` shows every shelf that way.
It also writes the places for the map (`CityMap.Now.places`); their icons are made by `map_icons.py`. A scene that somebody built before
keeps its own `LootSpot`s: `old_loot.json` is the list from before the rooms were furnished, so the game can move or add only what changed.
The cars you can own are `Resources/Cars/*.gltf`, made by `tools/cars` (its README says how).
Parked cars are `Resources/City/Cars/{car_sedan,car_hatch,car_suv,car_van,car_ambulance}.gltf`, made by `tools/vehicles`: with a node Near and
a node Far, a material Paint that gets each car's own color, and a material Plate that gets one of eight number plates.
After making any car again, `python3 tools/cars/panes.py` cuts its windows out as parts `Pane_0`...: bullets go through those and are stopped by the rest.

Furniture that can be moved in the Unity editor: `pack_city.py` lists every piece at the end of `city.bytes` (`furniture()`; FIXED says what
stays put), with the things, solid boxes and loot that belong to it. A piece is known by its model and where it first stood. What somebody
changed is in `my_furniture.json`, which is never in this repository unless they add it; `CityFile.Change` applies it while the city loads. If a
piece is gone from the city, one that was moved stays as a thing of its own.

Packaging, labels, book spines, screens, posters and other printed things in the city are drawn by `tools/city/prints/draw.js`
(made-up brands, fonts from npm under the OFL). To change them: `npm i` the `@fontsource/...` packages it lists under FONTS in some folder,
`node tools/city/prints/draw.js THAT_FOLDER`, `godot --headless --path . --import`, build the city, then the two commands above with `pictures city` after
`/tmp/city`. In `props.gd`, `_on`, `_flat`, `_pack` and `_wrap` put a print on something.

## Surfaces that flicker

Two surfaces in exactly the same place flicker as you move. After changing Downtown, the home base or the range:
`mini.dll scene Downtown /tmp/downtown.json` (or `Home`, `Range`), then `python3 tools/unity/flicker.py /tmp/downtown.json` lists every place
where that can be seen. `flicker.py --fix MODEL.gltf` moves parts inside one model apart by 3 mm; `pack.py map` does it for the buildings.
The four walls at the ends of the streets are always listed: they lie outside the map.

## Checking without Unity

`python3 tools/unity/check.py --fetch` once, then `python3 tools/unity/check.py` compiles all scripts, and
`python3 tools/unity/check.py --rules` plays the rules of zombies mode (rounds, drops, the box, health, armor). Shaders,
models, scenes and how it plays can only be checked in Unity.

`python3 tools/unity/check.py --play` runs the real game scripts with a small stand-in for Unity (`mini/`), so mistakes show up
without the editor: zombies mode (also the map, AI teammates and helping each other up), the range, a PvP match against bots, a hosted match that three others join, the home base, raids alone, with a friend and with a cop, furniture moved in the editor, and zombies mode with two friends. It needs the
.NET 8 SDK. The stand-in has no joints, so rag dolls fall apart in it, except in `mini.dll dolls FOLDER/node_modules [/tmp/pics]`: that one uses PhysX,
the physics engine Unity has too (`npm install physx-js-webidl` in FOLDER, `dolls.mjs`), and shows how zombies fall, how far each gun throws them,
and how bodies on the ground react to bullets and feet. Cars do have real physics there: `mini.dll drive` drives all three around and
prints how fast they are, how they brake, lean, slide and turn in the air (`mini/DriveTest.cs`). `mini.dll tune falke` looks for better steering and brake numbers by itself: it changes one, drives the same test, and keeps what helps (`mini/TuneTest.cs`).

To see where everything is: `python3 tools/unity/check.py --play /tmp/pics` writes down a few moments of a match, and
`node tools/unity/picture.mjs /tmp/pics FOLDER/node_modules/three` draws them (`npm install three` in FOLDER, and Playwright).
Limbs that are shot off: `mini.dll limbs-picture /tmp/pics`. The helicopter and its rope: `mini.dll heli-picture /tmp/pics [gun]`. The same for the home base and its screens: `mini.dll raid-picture /tmp/pics`. The city: `python3 tools/unity/draw_city.py`. The bank's front doors blowing up: `mini.dll bank-picture /tmp/pics`, and `draw_city.py --moment=FILE.json` for the building around them. The escape hatch, shut, blown up and open: `mini.dll hatch-picture /tmp/pics`; its test is `mini.dll hatch`, which also says if a changed city now has something standing on one of its places (`Hatch.places`). Big Weld with his animations and his fire: `mini.dll boss-picture /tmp/pics`. Everything on the screen in zombies mode: `mini.dll hud-picture /tmp/pics`. Jabbing a perk, all the way through: `mini.dll inject-picture /tmp/pics m4` (any gun), another soldier
doing it: `mini.dll inject-outside /tmp/pics`. How the hand holds the injector comes from `tools/soldier/fit_stim.py`. Wrapping a bandage: `mini.dll bandage-picture /tmp/pics m4 "" 22` (gun, look, how many moments) and `mini.dll bandage-outside /tmp/pics`; the cloth is made by `tools/raid/bandage.py`.
The round number's bloody digits are painted by `tools/unity/blood_digits.py`, the red screen edges by `tools/unity/blood_edges.py`.
The shooting range and its mountains: `mini.dll range-picture /tmp/pics`; how those are made: `tools/range/README.md`.

What distance does to bullets: `mini.dll bullets` shoots all 13 guns and prints the damage left and the drop at 5 to 200 metres.
The garage behind the red door: `mini.dll garage-picture /tmp/pics`; `mini.dll garage` adds it to a home base from before. The door's two parts are made by `tools/raid/door_leaf.py`, the three garage doors by `tools/raid/gate.py`.
The test track outside: `mini.dll track` opens the doors and drives out and back in, `mini.dll track-picture /tmp/pics` draws it.
Your own body, at the base and in the three cars: `mini.dll body-picture /tmp/pics` (a folder called `home`: only the guns at the base), running with a pistol in zombies mode: `mini.dll run-picture /tmp/pics`; your own bare hands on a gun from the hip and down the sights: `mini.dll pistol-picture /tmp/pics jericho woman` (any gun; man or woman), which also writes down where every arm bone is (`*-aim.txt`, `*-hip.txt`) so `tools/soldier/bare_hands.py ... arm=FILE views=sights,left` can draw the game's own pose with real light; `mini.dll body` tests that a gun stays in the hands, and that the hands go around with the steering wheel.
`python3 tools/unity/check_shaders.py` finds mistakes in shaders (`--fetch` the first time).
Light and colors are not Unity's: say so when you show these to anyone.

The hand positions, reload timings and gun placement are written in Godot's directions (x right, y up, -z forward).
`Axes` in `unity/Assets/Scripts/Guns/Place.cs` turns them into Unity's.

## Limbs that are shot off

`python3 tools/gore/build.py [walker runner brute boss soldier plo armbands_blue]` cuts the models of the Unity version into pieces with wounds
(`<name>_parts.gltf`, `gore_*` textures). Run it again after `pack.py zombies` or `pack.py soldiers`, or a body changes its looks the moment it
loses a limb. Where the cuts are is in `CUTS` there and in `unity/Assets/Scripts/World/Limb.cs`: keep them the same. The sounds:
`python3 tools/make_gore_sounds.py`, then `pack.py sounds`.

## The WHALE fireworks

Four shots into each of the two windows over the bank's sign start them (`Raid/RaidGame.Whale.cs`, `City/Fireworks.cs`). `mini.dll whale-picture FOLDER`
shoots at the windows and writes down nine moments. Their sounds come from `tools/raid/make_fireworks.py`, which also says which public
domain recording they were cut from. If the bank's front changes, the places of the windows at the top of `City/BankDoor.cs` have to follow; the test says so.

## Windows that are shot out

The first bullet leaves a hole with cracks, the second brings the pane down (`World/Pane.cs`; the hole, shards and sounds are in `World/Fx.cs`,
`World/GlassShards.cs` and `Looks.Crack`, and car windows use the same ones from `Cars/CarGlass.cs`). The panes of The Trenches aren't in
`city.bytes` as such: `CityFile.FindPanes` and `FindWindows` pick every upright sheet of glass out of it when the city loads, take away the thin
solid box that stood for it and put a `Pane` on the layer `Layers.Glass` there. People and cars bump into that layer, eyes and the bots' sight go
through, and only bullets ask for it. Left alone: panes in the bank's outside walls (nobody gets into the bank through a window, and the WHALE
fireworks count shots there), and panes with a wall or a closed floor right behind them. The teller windows' brass frames get their solid boxes
in `CityFile.FrameOf`. In a raid everybody has the same broken panes (`Raid/RaidGame.Glass.cs`). `mini.dll glass` tries all of it and prints how
many panes it found; `mini.dll glass-picture FOLDER` writes down the two pictures of a hole. The sounds are cut by `tools/raid/make_glass_sounds.py`.
