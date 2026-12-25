# Extraction in Unity: paused, nothing built yet

Paused on 2026-12-25, because Muzz wants one piece at a time: zombies mode, then multiplayer, then this.
So far only the Godot version was read and the city measured. No Unity code or models exist for it.
Everything under "Plan" is a proposal that hasn't been tried.

## What was measured in maps/city.scn

- 3,316 things to draw. 0.96 million triangles drawn once, plus 12.1 million in repeated models, before the simpler far-away versions.
- Heaviest models (triangles x how many): car_sedan 10,921 x 106, street_lamp 8,942 x 116, shelf_steel_frame 4,348 x 182,
  car_suv 11,226 x 54, hydrant 15,504 x 36, trees 8,000 to 10,000 x 133, containers 51,337 x 9, tires 57,588 x 3.
- 1,134 lamps, nearly all small indoor ones. 116 street lamps.

## Plan

1. A Godot script writes out the city's meshes, repeated models and their places, solid shapes, lamps, walkable ground
   and the `Raid` markers. A Python script simplifies the models and packs it all in one file for `Resources/City`.
2. A Unity loader makes the city from that file when a raid starts: blocks of about 40 m, a lighter version for far away,
   box colliders, and walkable ground for the bots.
3. One city shader, ported from maps/city/*.gdshader. It keeps reading the baked light (light_outside, light_inside), which is
   cheap. Real lights only for the nearest street lamps. No volumetric fog. PC_Renderer already uses Forward+ (mode 2).
4. Port scripts/raid and scripts/home: items, loot, kit and profile first (no networking), then the home base, bag, shop and
   door screens, then RaidGame, RaidBot, exits, arrests and body cam on top of PvpGame and PvpBot.

New files go in unity/Assets/Scripts/Raid, Home and City, and Resources/Raid and City. The player, gun and range files belong to
zombies mode. The multiplayer thread said it is writing Net, Soldier, Fighter, PvpGame and PvpBot in the shape of the Godot ones,
on branch claude/project-thread-vc3290.

Asked of the zombies thread, no answer yet: chosen guns with real reserve ammunition, armor, who did the damage, bullets
hitting things that aren't zombies, a shared "press a key to use" and a shared way to open menus.

## Working in the cloud

- Godot 4.8 downloads from its GitHub releases. Copy only maps/city*, maps/materials, tools/city and assets/{city,surfaces,downtown,
  props,raid,fonts} to a new folder, take autoload, gui, input and display out of project.godot, and run --import (15 seconds).
  Loading the city without importing first drowns in errors.
- dotnet-sdk-8.0 installs with apt after apt-get update.
- Unity's DLLs, to check that code compiles: download.unity3d.com is blocked here. Ask the zombies thread how it got them.
