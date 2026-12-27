# DEAD SIX (Godot)

An old-school zombies shooter: survive round after round in a ruined downtown,
earn points, buy guns off the walls. Built with [Godot 4.8](https://godotengine.org).

This is the Godot version of the browser game. Right now it has **Zombies** on two
maps, **Downtown** and **Lab Zeta**, with wall-buys, the Mystery Box, a minimap,
**online co-op for up to 4 players**, **PvP** for up to 8 with bots in the empty spots, an **extraction mode** with a home base, and a **level builder** to make your own maps.

A **Unity version** is being built piece by piece in the `unity/` folder; see [unity/README.md](unity/README.md).
The Godot game stays as it is meanwhile.

---

## Play it from the project (no coding needed)

1. **Get Godot.** Go to <https://godotengine.org/download/windows/> and download
   **Godot Engine 4.8** (the normal one, *not* ".NET"). It's a zip. Unzip it
   anywhere, for example `Documents\Godot`. There's nothing to install; just
   double-click `Godot_v4.8-stable_win64.exe`.
2. **Get this project.** On the GitHub page click the green **Code** button, then
   **Download ZIP**, and unzip it. (If you use GitHub Desktop, clone it instead,
   so you can pull new updates with one click.)
3. **Open it in Godot.** In the Project Manager click **Import**, pick the
   `project.godot` file inside the folder, then **Import & Edit**.
   The first time it opens, Godot spends a minute or two preparing the models
   and textures. That only happens once.
4. **Play.** Press **F5**, or the ▶ button at the top right.

### Controls

| Key | Does |
|---|---|
| W A S D | Move |
| Mouse | Look |
| Left click | Shoot |
| Right click | Aim down sights |
| R | Reload |
| V or F | Knife |
| E | Buy a gun off the wall (or its ammo), use the Mystery Box, the Temper Press or a perk machine, hold to revive a teammate |
| G | Put an armor plate in your body armor (hold to keep going) |
| Shift | Sprint |
| Space | Jump |
| C or Ctrl | Crouch |
| 1 / 2 / 3, scroll wheel, Q | Switch guns (3 with the Deep Pockets perk) |
| Esc | Pause menu (settings are in there) |
| F1 (or `) | Debug menu, for testing (see below) |

### Debug menu (for testing)
Press **F1** in a game, or pick **Debug menu** in the pause menu. It has:
- **Tuning:** sliders for recoil, weapon kick, player speed, jump height, zombie speed, zombie swipe
  speed, time between swipes and zombie damage. 1x is normal. They go back to 1x when you close the
  game; **Copy my numbers** copies what you changed so it can be made permanent.
- **Player:** infinite points, god mode, infinite ammo, noclip (fly through walls), third person, full armor, any gun.
- **Rounds:** skip one round or five, jump to any round, and slow down or fast forward the game.
- **Zombies:** spawn, despawn, kill, freeze, or stop new ones coming.
- **AI teammates:** up to 3 (single player only). They follow you, shoot, and revive you.
- Power-ups: drop any of them in front of you.
- Perks: get or lose any of them, or go to each machine. Bring in the boss, or jump to his next round.
- Temper Press: go to it, or upgrade the gun in your hands for free.
- Mystery Box controls, teleports and an FPS counter.

It's always there when you run the game from Godot. In an exported copy it's hidden until
someone presses **Ctrl + Alt + Shift + D**. Online, only the host can use it.

### How Extraction works
- **Extraction** in the main menu takes you to your **home base**: a stash, a trader and the door to the city.
- **Go in** with your squad of three, search containers and bodies (**E**), and stand in the ring at a **green smoke exit** for 8 seconds.
  What you carry out is yours to use or sell. **Tab** is your bag, **M** the map, **H** heals. Cracking a safe rings an alarm.
- **Die** and everything you carry is gone. **Get arrested** and you lose the loot, but keep your guns, armor, backpack and pocket ammo.
- Robbing or shooting makes you **wanted**. When a cop orders you to stop, **X** puts your hands up.
- **Body cam:** kill somebody and the map shows the way they came and where their squad was. **B** plays it from their chest.
- Up to **25 people** in a city and at most **4 cops**. Players can be cops too: **X** orders somebody to stop, **E** arrests them.
  Small maps like Downtown get 13. Bots fill every spot nobody plays; friends join from the door with a code, also in the middle of a raid.
- Loot and prices: `scripts/raid/loot.gd` and `items.gd`. Rules and times: the top of `scripts/raid/raid_game.gd`. Your things are saved in
  `user://home.json`. A map says where loot, exits and squads go with a `Raid` node (see `_make_world`); without one the game picks spots itself.
- **The Trenches** (`maps/city.scn`) is the big map for raids: 480 x 400 m at nightfall, made by the scripts in `tools/city` (its README says how).

### How PvP works
- **Play PvP** in the main menu: two teams of four, IDF (blue) against PLO (red). First to 40 kills, or the most after 10 minutes.
  The next match starts by itself.
- **Bots fill every empty spot.** *Play against bots* is just you and 7 bots. *Host for friends* starts right away and gives you
  a join code; whoever joins takes over a bot's spot, even in the middle of a match, and a bot takes over again when they leave.
- You bring one gun of your choice and a pistol. To change your gun or your team: **Esc**. A new gun comes with your next life.
- You're back 4 seconds after dying. **Tab** shows the scoreboard. Enemies show on the minimap for a moment when they shoot.
- Team names and colors: `scripts/pvp/teams.gd`. Match length, kills to win: the top of `scripts/pvp/pvp_game.gd`.
  How good the bots are: the top of `scripts/pvp/pvp_bot.gd`.

### How Zombies works
- You start with a pistol and **500 points**.
- Shooting a zombie: **+10**. Killing one: **+60**. Headshot kill: **+100**. Knife kill: **+130**.
- Chalk outlines on the walls are guns for sale. Walk up and press **E**.
  If you already have that gun, E buys a full refill of ammo for 500 points.
- You can carry 2 guns. Buying a third replaces the one in your hands.
- Zombies get tougher every round up to round 5. From round 11 their health climbs again, slowly,
  so upgrade your guns by then. Every round also brings more of them. From round 3 some of them run.
- **Body armor** (blue shield on the minimap) costs 1000 and comes empty. **Armor plates** cost 250 each:
  press **G** to put one in. Three fit in the vest and each soaks up 50 damage before your health is
  touched. You can carry 5 spares. Armor doesn't grow back, so keep buying plates.
- **Temper Press** (the workshop press with the glowing hearth, and the orange double arrow on the minimap):
  upgrades the gun in your hands three times, for **5,000**, **10,000** and **20,000** points. It does 2x, 3x and
  then 4x damage, holds more bullets, and turns gold, then blue and purple, then Damascus. Press **E**, wait a few seconds and
  press **E** again to take it. If it was your only gun you get a pistol to borrow meanwhile. Buying ammo keeps
  the upgrade; swapping the gun for another one loses it.
- **Perks**: six vending machines sell combat injectors, one jab each. You can have all of them at the same time, but
  you lose them all when you go down.

  | Perk | Points | Does |
  |---|---|---|
  | Thick Skin | 2,500 | 200 health instead of 100 |
  | Quick Hands | 3,000 | Reload twice as fast |
  | Hair Trigger | 2,000 | Every gun shoots a third faster |
  | Second Wind | 1,500 | Revive friends twice as fast. Playing alone it costs 500 and gets *you* back up, three times a game at most |
  | Fresh Legs | 2,000 | Walk and run faster |
  | Deep Pockets | 4,000 | Carry a third gun (key **3**) |
- **Boss rounds**: every fifth round **The Welder** climbs out of the ground, with half the usual zombies around him.
  - His steel mask stops bullets. Shoot it off, then headshots count in full, but he gets faster and angrier.
  - He raises both fists: get away or **jump**, the shockwave only hits you on the ground. He crouches: he's about to
    charge in a straight line, so step aside. If he hits a wall he's stunned and takes double damage for 3 seconds.
    Keep your distance and he throws lumps of the road; the dark spot shows where one lands.
  - A Nuke or Instant Kill hurts him but doesn't kill him. Dead, he's worth 1,000 points to everyone and leaves a
    **Max Ammo** and a **free perk**. He's tougher every time he comes back, and with more players.
- Get hit and the screen goes red. Get out of there and your health comes back.
- **Power-ups**: zombies sometimes drop one (at most 4 a round). Walk over it within 30 seconds and
  everyone gets it: **Max Ammo**, **Double Points** (30 s), **Instant Kill** (30 s) or a **Nuke** (kills
  every zombie, 400 points each). They show as gold dots on the minimap. How often they drop and how
  long they last: the numbers at the top of `scripts/power_ups.gd`.
- **Mystery Box** (the blue light, and the blue ? on the minimap): 950 points for a
  random gun. If the teddy bear comes out, you get your points back and the box
  moves somewhere else.

### Build your own maps
Click **Build a map** in the main menu. Start with an empty map or with the example, pick a piece on the
left and click in the world to put it down. Hold and drag to pull out a row of walls or fill in a floor.
**F1** in the builder lists everything it can do; the ones you'll use most:

| Key | Does |
|---|---|
| Left click | Put a piece down, or select and drag one |
| R | Turn it |
| Right click | Stop placing (hold it to look around) |
| W A S D, Q / E, scroll wheel | Move the camera |
| Page Up / Page Down | Go up or down a floor |
| T / H | See the map from above / hide everything above this floor |
| Delete, Ctrl + D, Ctrl + Z | Delete, copy, undo |
| F5 | Play your map. The pause menu takes you back to the builder |

- **Tall buildings:** the **Ready-made** tab has a finished building with three floors and a roof you can walk on.
  To make your own, put an *Upstairs floor* on top of the walls, press Page Up and keep building. *Stairs*
  open the floor above them by themselves, and zombies use them too. Up to 8 floors.
- **Surroundings** (the button at the top) sets the sky (sunset, full moon, dark moon, blood moon, eclipse,
  thunderstorm and more), the weather, what you see in the distance, the edge, the ground and the map size,
  from 32 up to 256 meters.
- Your map saves by itself, and it's in the map picker for **Play Zombies** and **Zombies Online**.
  Online, the host's map is sent to everyone when the game starts.
- When you press Play it checks the map first and tells you if, for example, a zombie spawn is walled in.
- Maps are small files. **Open maps folder** shows them, so you can back them up or give one to a friend.

### Playing with friends (online co-op)

One person **hosts** and everyone else **joins** with a code. Up to 4 players.

1. Everyone plays the same version of the game (same download / same update).
2. The host clicks **Zombies Online**, types a name, picks a map and clicks **Host a game**.
   A join code shows up, something like `3Z7QK-02QZQ`. Click **Copy code** and send it
   to your friends (Discord, text, whatever).
3. Friends click **Zombies Online**, paste the code and click **Join**.
4. When everyone is in the lobby, the host clicks **Start game**.

How it works in the game:
- The host runs the zombies, rounds and the Mystery Box. Everyone earns their own points.
- More players = more zombies each round.
- If a zombie downs you, you have 30 seconds. A teammate walks up and **holds E**
  to revive you. If everyone goes down, it's game over.
- If the host quits, the game ends for everyone.

**If friends can't join:** the game tries to open the port on the host's router by
itself (the lobby tells you if it worked). If it didn't, the host needs to forward
**UDP port 24567** to their PC in the router settings, or everyone can use a free
"virtual LAN" app like **Tailscale** or **ZeroTier** and join with the host's address
from that app (you can type an IP address instead of a code).
Friends on the same Wi-Fi can use the **local code** the lobby shows.

---

## A quick tour of Godot (for this project)

When the editor opens you'll see:
- **FileSystem** (bottom left): every file in the project.
- **Scene** (top left): what's inside the scene you have open.
- **Inspector** (right): the settings of whatever you clicked on.
- **The big middle area**: the 3D view of the open scene.

Where things live:

| Folder | What's in it |
|---|---|
| `scenes/` | The main menu, the game, the player, the wall-buy |
| `maps/` | The maps (`downtown.tscn`, `lab_zeta.tscn`). Double-click one to fly around it |
| `scripts/` | All the code (GDScript, Godot's language, a lot like Python) |
| `assets/` | Models, textures, sounds, fonts |
| `tools/` | Helper scripts used to build the map and test the game |

### Easy things to change
- **Gun stats** (damage, fire rate, magazine size…): open `scripts/weapon_data.gd`.
- **Gun upgrades** (prices, damage, magazines): `LEVELS` in `scripts/weapon_data.gd`. The colors and the Damascus
  pattern are in `scripts/gun_temper.gd`, and the machine is built by `tools/press/build.py`.
  If you move the machine in Downtown or Lab Zeta, run `godot --headless --path . res://tools/rebake_nav.tscn -- downtown lab`
  afterwards so zombies walk around it.
- **Perks** (prices, what they do): `scripts/perks.gd`. The machines and the injector are built by `tools/perks/build.py`.
  Moved a machine? Run `rebake_nav.tscn` as above. In the level builder they're under *Guns*.
- **The boss** (how often, health, damage, speed): the numbers at the top of `scripts/boss.gd`.
- **Armor** (damage per plate, how many fit, how long one takes): the body armor block at the top of
  `scripts/player.gd`. The vest and plate models are built by `tools/armor/build.py`.
- **Zombie health (and where it stops), speed, damage**: top of `scripts/zombie.gd`.
- **Points, how many zombies per round**: top of `scripts/zombies_game.gd`.
- **Move a wall-buy**: open `maps/downtown.tscn`, expand **WallBuys** in the
  Scene panel, click one and drag the arrows. In the Inspector you can change
  which gun it sells (**Weapon Id**) and the **Cost**.

- **Level builder pieces**: every piece is one line in the list at the top of `scripts/level/level_pieces.gd`.
  To add a model from `assets/`, copy a line and change the name and the file. The skies are at the top of
  `scripts/level/level_sky.gd`, with a line for each color, the light and the clouds.
- **Gun sounds**: swap any file in `assets/sounds/guns/` for your own `.wav` with the same name. They were cut
  by `tools/make_gun_sounds.py`, where every gun has a line for length, bass and loudness.
- **Gun models**: each gun is a short drawing in millimetres in `tools/guns/` (`ak47.py`, `ak.py`,
  `svd.py`, `m4.py`, `smg.py`, `shotgun.py`, `sniper.py`, `pistol.py`), built from the shared screws,
  sights and magazines in `parts.py`. With Python 3.13, run
  `pip install bpy` once, then `python tools/guns/build.py ak47 --draft pic_` for a quick
  picture, or `python tools/guns/build.py ak47` to rebuild it into the game (about 6 minutes).
  The realistic steel, wood and plastic surfaces are in `tools/guns/realmat.py`.

- **How often zombies make noise**: `VOICE_GAP` and `ATTACK_VOICE_GAP` at the top of `scripts/zombie.gd`.
  Bigger numbers = quieter crowds.
- **How the zombies walk and run**: `BODIES` at the top of `tools/zombies/bake_gaits.gd` (lean, arms, head tilt, speed of
  every walk). Then run it: `godot --headless --path . -s res://tools/zombies/bake_gaits.gd`.
- **How they fall when they die**: `TIP`, `PUSH`, `STIFF` and `LOOSE` at the top of `scripts/zombie_ragdoll.gd`.
- **How the zombies look**: shirt and skin colours, rips, blood, wounds, faces and hair are all numbers in
  `tools/zombies/looks.py`. The top of `tools/zombies/remodel.py` says how to build them (about 7 minutes).
  After Godot has imported new models, run `tools/zombies/texture_settings.py` once.
  If you change a zombie voice, run `tools/make_mouth_shapes.py` so the mouth matches it.

- **Menus**: colors and rounded corners are in `ui/theme.tres`, and the buttons, titles and cards in `scripts/ui/ui.gd`.
  The map pictures come from `tools/shot_maps.tscn`; run it again when a map changes.
- **Soldier and hands**: built by the scripts in `tools/soldier/`. Run them in this order:
  `build_soldier.py` (the character), `tools/zombies/animate.py soldier` (movement),
  `export_soldier.py`, `build_fparms.py` (your own arms), then `solve_grips.py`, which works
  out how both hands hold every gun. If you change a gun's shape, only the last one is needed.
- **PLO soldier**: `build_plo.py` (needs MakeHuman's data folder in `MH_DATA`; `--nobake --preview` for a quick look),
  save its `plo.blend` as `soldier.blend` in an empty folder, then `tools/zombies/animate.py soldier`, `export_soldier.py`
  to `assets/characters/Plo.gltf`, `build_fparms.py --plo` for the arms, and `texture_settings.py`. His colors and cloth
  are in `plo_materials.py`, the camouflage in `woodland.py`, his angry face in `angry()` and `BROW` in `build_plo.py`.
- **Blue armbands** of the IDF soldier: `build_armbands.py`. Godot only notices a rebuilt soldier when the `.gltf` text
  changed; if he looks wrong afterwards, select the file in Godot and press Reimport.
- **Which soldier a team wears**: `look` in `scripts/pvp/teams.gd`, one of the looks in `scripts/soldier_looks.gd`.
- **How teammates move and hold their guns**: `scripts/soldier_body.gd`. The numbers at the top say where the
  gun is carried, where it points, and how far the body turns while aiming, for each gun. Standing and aiming follow photos
  of real shooters: the left foot leads with a long gun, the right one with a pistol. The steps come from
  motion capture (`tools/soldier/pick_moves.py`). `tools/test_soldier.tscn` takes pictures of any gun in any
  pose, and its `check` measures that no stock goes into the body and the hands touch the gun.
- **Reloads**: when the old magazine drops, when the new one goes in and who pulls the bolt are at the top of
  `scripts/reload_moves.gd`. How long the dropped magazine lies there: `scripts/dropped_mag.gd`.
- **Light on the gun in your hands**: `scripts/gun_lighting.gd`.
- **How your arms sit on screen**: shoulders and elbows at the top of `scripts/arm_rig.gd`,
  the gun's place at the hip in `scripts/player.gd` (`HIP_POS`; pistols, held in one hand, have their own numbers ending in `_PISTOL`).
- **How slow the kick is**: `KICK_SPEED` in `scripts/player.gd`. How long a reload takes: `reload` in
  `scripts/weapon_data.gd`, and `TIME` in `scripts/shell_reload.gd` for the M870.

Press **F5** after any change to try it.

### Flying around in the 3D view
Hold the **right mouse button** and use **W A S D** to fly, like a game. The
mouse wheel zooms. Press **F** to jump to whatever you have selected.

---

## Credits
- Buildings and Lab Zeta's walls: [Quaternius](https://quaternius.com) (CC0)
- Street and lab objects (hydrants, cones, barriers, containers, lights, crates and so on): made for DEAD SIX in Blender after photos of real ones (`tools/pieces/`)
- Walls, floors and ground: brick, asphalt, brushed concrete and soil come from photo scans by Rob Tuytel, Matterfield and others at
  [Poly Haven](https://polyhaven.com) (CC0); tiles, poured concrete, tread plate and lab floor made by script (`tools/pieces/surfaces.py`)
- Couch: "Sofa 03" from [Poly Haven](https://polyhaven.com) (CC0)
- Soldier and first-person arms: made for DEAD SIX in Blender (`tools/soldier/`) on the same MakeHuman base (CC0)
- PLO soldier and armbands: made for DEAD SIX in Blender on the same base; the woodland camouflage is our own drawing. No real insignia
- Zombies: made for DEAD SIX in Blender from [MakeHuman](http://www.makehumancommunity.org) base meshes, skeleton and weights (CC0); textures and animations generated by script (`tools/zombies/`)
- Zombie and soldier walks and runs: based on motion capture. The data used in this project was obtained from
  [mocap.cs.cmu.edu](http://mocap.cs.cmu.edu). The database was created with funding from NSF EIA-0196217. Free for any use.
- Body armor and plates: made for DEAD SIX in Blender (`tools/armor/`)
- Guns, red dots and scopes: made for DEAD SIX in Blender at real-life size (`tools/guns/`). Real gun names belong to their makers, who have nothing to do with this game
- Temper Press: made for DEAD SIX in Blender (`tools/press/`)
- Perk machines, injectors and the boss's welding mask: made for DEAD SIX in Blender (`tools/perks/`)
- Shooting range (targets, shelter, benches, signs): made for DEAD SIX in Blender (`tools/range/`)
- Mountains around the shooting range: drawn by script (`tools/range/mountains.py`). The shape: produced using Copernicus WorldDEM-30
  © DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA; all rights
  reserved. Snow and rock: contains modified Copernicus Sentinel data 2019 and 2020
- Fonts: Oswald (SIL Open Font License), Permanent Marker (Apache 2.0)
- Gun sounds: recordings of real guns from The Free Firearm Sound Library by Ben Jaszczak, Brian Nelson,
  Kevin Heras and Matthew Nanney (CC0, public domain). Which gun is which: `assets/sounds/guns/CREDITS.md`
- Other sound effects: made for this game (`tools/make_sounds.py`, rain and thunder: `tools/make_weather_sounds.py`)
