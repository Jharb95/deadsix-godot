# DEAD SIX in Unity

See the [Redline integration guide](../REDLINE_REVIEW.md) for the optional E30, graphics and Free Roam changes, dependencies and demo checks.

Four things to play so far: zombies mode on the Downtown map (on your own, or with up to three friends online), PvP (IDF against PLO, with bots and with friends
online), extraction in The Trenches (with computer players), and a shooting range with all 13 guns.

## Open it

1. Install **Unity Hub**, and in it **Unity 6.7 LTS** (6000.7).
2. Get this project (green **Code** button on GitHub, or GitHub Desktop).
3. In Unity Hub: **Add**, **Add project from disk**, and pick this `unity` folder (not the one above it). Open it.
   The first time takes several minutes while Unity prepares the models and builds the menu and both places.
4. Press the **Play** button at the top and choose what to play. Play always starts in the main menu, whatever is open. To start in
   the place that is open instead, untick **Play starts in the main menu** in the menu **Dead Six**. While playing: Esc, then **Main menu** goes
   back to the menu.

If red lines say that models did not import properly: menu **Dead Six**, **Repair the models and build everything again**, and wait
until the main menu is on the screen.

## The shooting range

The wooden targets have the health a player has (100), heal like one, and count headshots like one. When it's gone they fall over
and stand up again after two seconds. When an update brings a new range, Unity builds it by itself the next time you open the
project, and puts a copy of the old one in `unity/Backups`. Nothing else is touched.

## Bullets far away

In PvP, in raids and on the shooting range (not in zombies mode) bullets do less damage the further they fly, and past the distance a gun's sight
is set for they land under the dot, so aim higher. The distances, bullet speeds and sight settings are at the end of each gun's lines in `Scripts/Guns/WeaponData.cs`; the
damage that's left and the strength of the drop (`Gravity`) are at the top of `Scripts/Guns/Ballistics.cs`. Computer soldiers lose damage with distance too.

## Play without Unity

Menu **Dead Six**, **Make the game (an .exe you can double-click)**. The first time takes a while. Then the folder opens: start
**Dead Six**. To give the game to a friend, zip that whole folder and send it. It's in `unity/Build`.

## Play with friends

**PVP**, **HOST A MATCH** starts a match with bots and shows a join code (Esc, then **Copy**). Friends type it under
**PVP**, **Join code**, and each takes over a bot, also halfway through a match. Everyone needs the same version of the game.
**ZOMBIES**, **HOST A GAME** gives you a code first. Press **START** when everybody is on the list: nobody can come in after that.
Hosting asks your router to let friends in. If it can't, forward UDP port 24567 to your computer in the router's settings.

## Extraction

**EXTRACTION** in the menu brings you to your hideout. Pack at the stash, buy and sell at the trader, and go to the city through
the door. There you choose to be a robber or a cop. Computer players fill
every other spot. This Redline test branch also lets you [host or join a private raid](../REDLINE_PRIVATE_RAIDS.md) from that door. Both players need the same build. Public lobbies are separate.

- A small white dot shows what you can search or use, only when you're close to it and nothing is in between.
- The minimap and the big map (M) have an icon for every place: a blue badge is the police station, and M lists them all.
- Search shelves, registers, crates and safes, then walk into green smoke to call a helicopter. Twenty seconds later its rope is down: hold on to it with E, and it pulls you up while it flies off. On the rope you can still be shot. Once you sit inside and its doors have slid shut you're out, with everything you carry. If you die you lose it all.
- Without health you first go down on hands and knees for a minute: you can crawl, a squadmate can help you up, and a cop can arrest you if you're wanted.
- Robbing makes you wanted. If a cop arrests you, you lose the loot but keep your guns and armor.
- **Orange** safes need a drill (from the trader): 60 seconds, and everybody hears it. **Green** keys lie in shops and houses. Green
  safes can hold a **purple** key, purple ones a **gold** key. A drill and a key work once.
- The **bank** is locked: its side and back doors and its windows never open, and the front doors only give way to **C4**, the rarest
  thing in the city (most raids have none; the F1 menu gives you one). Press E to plant it and get at least 8 metres away: 30 seconds later it blows.
- Three hidden **escape hatches** lie in back alleys, always in the same places. They aren't on the big map or in the list of exits; the small
  map shows one once you're within 40 meters. C4 opens it in 5 seconds (stand 8 meters back). After that it stays open for everybody: step in,
  or press E, and you're out at once with your loot. No alarm, and it doesn't make you wanted. The police can't use it. F1 has a button to jump there.
- The **bank vault** needs a **bank vault drill** (from the trader, or rarely in tool boxes, on tool shelves and in drilled safes):
  90 seconds. The cash pallets behind the door hold 10 to 25 thousand.
- A white bar under a drill at work shows how far it is. Only the squad that put the drill on sees it.
- Kill somebody and B shows their body cam: where they and their squad walked.

### Cars

At the hideout, the red door in the wall across from the way out opens into your garage: press E and walk in. It falls shut behind you. Cars are for sale at Harbor City Motors in The Trenches:
walk up to one, press E, and E again to pay with your money at home. The one you bought then stands in your garage. Press E at the driver's door to get in and drive, and E to get out once you stand still.

The car you sat in last is the one you take into The Trenches; the door also lets you choose another one, or go on foot. You start behind the wheel at the
edge of the map, where a street begins, and your squad's bots start next to you. Nobody else can drive your car and you can't switch cars during a raid. It's back in your
garage afterwards, whatever happens to you. Cops go on foot. The streets are listed in `Scripts/Raid/RaidGame.Cars.cs`.

To try cars and jumps there: F1, then the name of a car, and **Jump ramp** for something to jump off.
In the air you turn the car as in GTA 5: W nose down, S nose up, A and D roll it over, with Space held they spin it around. On its roof, A and D
rock it back. Friends see you drive, and you can run enemies over.

**Burnout:** hold W and S (or both triggers) while you stand. The rear tires spin, smoke and leave black stripes; A and D swing the tail around. Let go of S and you
shoot off. The handbrake (Space) with A or D brings the tail around, more the longer you hold it.

**Turbo:** hold Shift while you drive the Falke (A or cross on a controller). It whistles, blows up to 60% harder and eases off in tight bends.
At the bottom left you see the speed, gear, revs and turbo (`CarDash.cs`).

The tuning is dalbarq1's: `HandlingSetup.cs` has the numbers for each car, worked out in the separate test project `tools/handling-lab/Unity`. That project has its own copy of
`CarDrive.cs`, so a change made there has to be brought over to the game, and the other way around.

Cars don't roll over on curbs: `StayUp` in `CarDrive.cs` pushes them back while they're close to the ground. After a real jump you can still land on the roof. Tests:
`mini.dll tumble` (slides into curbs, corners and blocks at up to 130 km/h) and `mini.dll wild` (a few minutes of bad driving through The Trenches).

How it drives is in `Scripts/Cars/CarDrive.cs` (springs, tires, engine, turning in the air) and, for each car, in `CarKind.cs` (weight, power, grip, how soft
its springs are). `CarCamera.cs` is what you see, `CarSound.cs` what you hear. The numbers come from GTA 5's Sultan RS and footage of its stunt races.
In code, `CarForSale.Put(stand, CarKind.Get("falke"))` puts one on anything, such as a stand in a showroom.

### The Lucky Six motel

A place to meet where nobody can shoot or be hurt. At the hideout, walk to the way out, press E and choose **Go to the motel**. The parking terminal in front of the motel takes you home again.

- **Blackjack**, **poker** (no limit Texas hold'em) and **roulette** (one zero), with your own cash at home, never real money. Walk up to a table and press E; Esc gets you up again. The other players are computer players, and the dealers can't be seen.
- At poker you can choose before your turn: PRE-FOLD, and PRE-CHECK or PRE-CALL with what it costs now. It's played the moment your turn comes. Pressing it again takes it back, and a check or call is forgotten when somebody bets or raises first, so you never pay more than the button said.
- Blackjack is dealt from six decks of 52 cards, as in most casinos, and poker from one. The rules are written down at the top of `Scripts/Casino/Blackjack.cs`, `Holdem.cs` and `Roulette.cs`. The roulette ball really rolls: nothing picks the number beforehand.
- If the game closes while you sit at a table, chips that weren't in play come back to your cash. A bet in play is lost.
- The scene is `Assets/Scenes/Hub.unity`. It builds itself the first time the project is opened after the update; after that it's yours to change by hand: menu **Dead Six**, **Open the motel**. **Trader spot 1** to **4** in the hall next to the saloon mark where traders can stand later. **Guest at the bar** is a computer player: move, copy or delete it.
- The models, pictures and sounds are made by `tools/casino`, see its README.

### Change the garage and the hideout

Menu **Dead Six**, **Open extraction: the home base**. The garage is under **Garage** in the Hierarchy, on the other side of the wall with the red door:

- **Room** has the walls, lamps, lines and garage doors. Move, copy or delete them like anything else, then **Ctrl+S**.
- **Parking spot ...** is where each car stands, with its front to the arrow. The cars themselves come when you press Play, and so does the wood of the ramp.
- **Garage door 1** to **3** open with E, and by themselves when you sit in a car in front of them. They shut once you're away.
- **Test track** is the lot outside: cones, ramp, lamps, paint, the houses behind it. Copy a cone with Ctrl+D and move it like anything else. Cones
  you knock over stand up again while you're not looking. **Test track ground** is what you drive on and keeps you in.
- New things for the garage belong in **Room**, and for the hideout in **Hideout**: each is only drawn while you can see it, which saves speed.

A home base from before the garage was part of it gets it by itself the first time you open the project after the update. Nothing else in it changes except
the piece of wall behind the red door, and a copy of how it was goes to `unity/Backups`. **Dead Six**, **Build the garage again** makes the garage new and
throws away changes to the garage and the test track, not to the hideout. A garage from before the test track gets that by itself too, with holes in the
wall behind its doors.

### Move, add and delete furniture in The Trenches

1. Menu **Dead Six**, **Open extraction: The Trenches**. Wait until **Furniture** shows up in the Hierarchy on the left.
2. Click any piece in the Scene window. **W** moves it, **E** turns it, **Ctrl+D** makes a copy, **Delete** removes it, **Ctrl+Z**
   undoes it. **F** flies the camera to it. Every piece is on its own: press **Home** to also select what
   stands on it, for example to move a desk with its computer.
3. **End** puts what's selected on the floor, or on the table below it.
4. For something new: menu **Dead Six**, **Furniture**, **Add furniture...**, look at a spot on the floor, and click a name.
5. **Ctrl+S** saves. Pressing Play saves it too.

**Ramps** are pieces like any other: menu **Dead Six**, **Furniture**, **Add a ramp...**. A long ramp is 12 metres and climbs 3, a
platform is 4 by 4 metres, so they fit together: *0 to 3m* from the street, then *3 to 6m* behind it, then a *deck*. Hold **Ctrl** while
you drag to move in whole steps, or hold **V** to snap a corner of one onto a corner of another. Press **R** to make one longer or
steeper. A roof of one floor is about 5 to 7 metres up. You can walk on them, and so can computer players.

The game bumps you into furniture where you put it, computer players walk around it, and its loot goes along. All of it is melted
together when the city loads, so moved furniture costs no speed. Your changes are in a file of your own,
`Assets/Resources/City/my_furniture.json`: getting a new version from GitHub leaves it alone. **Put all furniture back as it was** in
the same menu throws it away.

Keep your own objects next to **Furniture** in the Hierarchy, not in it. Walls, doors, ceiling lamps, parked cars, jail bars, the vault
door and the things on the outside of buildings can't be moved this way.

### Change Downtown

Menu **Dead Six**, **Open zombies mode (Downtown)**. Click anything and move, turn, copy (**Ctrl+D**) or delete it: what you and the
zombies bump into is on the thing itself, so it goes along. **Ctrl+S** saves. The ground, the raised blocks under the pavement and the edge of the map
stay solid whatever you delete; they're in the group **Ground and map edge**.

In a Downtown from before that, everything solid was in a group called **Solid shapes**. The first time you open it, each shape moves to its own thing,
and shapes without a thing are removed. Your changes stay. A copy of the old file goes to the folder `unity/Backups`; to go back, put it over `Assets/Scenes/Downtown.unity`.

### Change what can be looted

Menu **Dead Six**, **Open extraction: The Trenches**. The city appears after a moment; **Show the city while editing** turns that on
and off. Click a shelf or till in the furniture and tick or untick **Lootable** in the Inspector. Or: in the Hierarchy, **Loot** has every container and shelf. Click one and change it in the Inspector: untick **Lootable** and
nobody can search it, **Holds** is what's in it, **Needs** is the drill or key that opens it. Click something in the Scene window: a
green box around it means it can be searched, gray means it can't, and locked spots have the color of their key. The game never shows these boxes.

To make something of your own lootable, put it in the scene, press **Add Component**, pick **Loot Spot**, and turn its blue arrow
to where people stand. Save the scene. **Build The Trenches again** undoes your changes, so only use that to start over.
The buildings themselves are one packed file (`Resources/City/city.bytes`) and can't be changed in Unity.

## Keys

| Key | Does |
|---|---|
| W A S D, Shift, Space, C | Walk, sprint, jump, crouch (C again, a jump or a sprint stands you up; the pause menu has a setting to hold it instead) |
| Left click, right click | Shoot, aim |
| R | Reload |
| V or F | Knife |
| Mouse wheel, Q, or 1 2 3 | Change gun |
| E | Buy, use, search or arrest (zombies mode and extraction) |
| G, held | Put armor plates in your vest (zombies mode and extraction) |
| In a car: W S, A D, Space, Shift, V | Drive and brake or reverse (both: burnout), steer, handbrake, turbo (Falke), from behind or from the driver's seat |
| In a car, with a controller | Triggers, left stick, right shoulder, View button; Y gets in and out |
| P | Third person, in every mode: you watch yourself over your shoulder. P again: back to your own eyes. In a car, on the rope and while you're down you see what you always did |
| Y | In third person: the camera goes over your other shoulder, and back (your soldier doesn't lean) |
| Tab, held | Scores (PvP) |
| Tab, M, B, H, X | Bag, map, body cam, heal, hands up or (as a cop) "stop, police" (extraction) |
| Mouse, with the map open | Names of the places on the map. You can keep walking meanwhile |
| In the bag: right click, double click, X and a click | What you can do with it, equip or send across, drop |
| In the bag: hold G and point at things | Each goes across, into your bag or out of it |
| In the bag: drag something onto something else | They change places, also when your bag is full |
| F3 | Under the frame rate: your graphics card, what the card and the game need for a frame, how many pixels are drawn, memory |
| F1, or the key above Tab | Debug menu (zombies mode, The Trenches and the home base) |
| Z, T, X | Send zombies, walking or running, clear them (range) |
| Esc | Closes the bag, the map, the trader or whatever is open. With nothing open: the pause menu, with mouse speed, field of view, volume and picture settings. Esc again goes back to the game |

**Picture quality** (Low, Medium, High) changes edge smoothing, how fine shadows are and how detailed far things are. It never changes how
far shadows reach, so nobody is easier to spot on one setting than on another. **Keep 90 FPS** draws fewer pixels while the graphics
card can't keep up. **V-sync** waits for the screen, so you never get more frames than it shows. `Scripts/Game/Smooth.cs` has the numbers;
`Scripts/Editor/SmoothSettings.cs` sets the project's part each time Unity opens and before the game is made.

The map in the top right corner shows guns and armor for sale, perk machines, the Mystery Box (blue ?), the Temper Press
(orange arrows), power-ups, your teammates and Big Weld. In PvP it shows your team, and enemies for a moment when they fire.

The debug menu (F1) has everything from the Godot one, also AI teammates and third person. In a finished copy of the game it's hidden until you press Ctrl + Alt + Shift + D.
In The Trenches and at home it gives you any item, money, god mode, a trip to any place, open locks and full containers, and it can freeze the others or
hide you from them. New items turn up in it by themselves.

Not here yet: the Lab Zeta map (with zombies climbing through its vents), hair and torn shirts that swing,
soldiers of their own for robbers and cops, and building at the hideout.
