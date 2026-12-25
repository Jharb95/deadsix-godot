# Extraction in Unity: paused on 2026-12-25

Paused by Muzz until it's extraction's turn. Everything is on the branch `claude/project-thread-1q9jrm`, not in main.
The code compiles (`python3 tools/unity/check.py`). None of the raid code has been run, not in the cloud either, and nothing has been opened in Unity.

## Written
- The city: data, shaders, loading (`City/`), room for better cars from `Resources/City/Cars` (car_sedan, car_hatch, car_suv, car_van .gltf).
- Items, kit, loot tables, bag screen, save file (`Raid/`, `Home/Profile.cs`).
- Raids: `RaidGame.cs` (people, coming and going, dying), `RaidGame.Kit.cs` (searching, keys, drills), `RaidGame.Law.cs` (cops, arrests, body cam routes), `RaidHud.cs`, `BodyCam.cs`, `RaidBot.cs`.
- Drills, colored keys and lootable shelves: `Locks.cs`, `LootSpot.cs` (a component with a "lootable" tick box), `LootBox.cs`, 16 safes and about 255 marked shelves in `city.bytes`. A drill takes 60 s, a key works once.

## Left, in this order
1. Home base: `HomeGame : GameBase`, a usable `HomeSpot`, shop screen (guns, ammo, armor and medicine, tools with the drill; keys aren't for sale), door screen (bots, role, friends, code). Copy scripts/home; mirror x and turn yaw around. The menu's EXTRACTION button already loads a scene "Home" that doesn't exist yet.
2. `Editor/HomeBuilder.cs` and `Editor/CityBuilder.cs` (moon, sky, fog, CityMap, RaidGame, start, one LootSpot object per loot mark), both in `Pieces.FirstTime`.
3. The city visible while editing, so shelves can be ticked and moved. In the editor CityMap has to use DestroyImmediate.
4. `ImportRules`: `_detail` and `patches` pictures are numbers, not colors; raise GetVersion to 3.
5. `tools/unity/draw_city.py` still reads version 2 of city.bytes; pack_city.py writes version 3.
6. The mini stand-in (`tools/unity/mini`): the missing Unity classes, the new scenes, a `RaidTest.cs`; then run it, alone and with friends.
7. README, pictures labelled as not from Unity, merge main, pull request.

## Small changes in files of other threads
MenuScreen, PlayerGuns (stowed), PlayerMove (pace), Layers, Looks, Bot, Soldier (lies, DrawOn, Hide), Minimap, PvpGame, PvpHud, GameBase (Load, Walkable, MayLeave). They haven't been told yet.
