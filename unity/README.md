# DEAD SIX in Unity

Three things to play so far: zombies mode on the Downtown map (on your own, or with up to three friends online), PvP (IDF against PLO, with bots and with friends
online), and a shooting range with all 13 guns.

## Open it

1. Install **Unity Hub**, and in it **Unity 6.7 LTS** (6000.7).
2. Get this project (green **Code** button on GitHub, or GitHub Desktop).
3. In Unity Hub: **Add**, **Add project from disk**, and pick this `unity` folder (not the one above it). Open it.
   The first time takes several minutes while Unity prepares the models and builds the menu and both places.
4. The main menu opens. Press the **Play** button at the top and choose what to play. If another place is open, use the
   menu **Dead Six**, **Open the main menu**. While playing: Esc, then M goes back to the menu.

If red lines say that models did not import properly: menu **Dead Six**, **Repair the models and build everything again**, and wait
until the main menu is on the screen.

## Play with friends

**PVP**, **HOST A MATCH** starts a match with bots and shows a join code (Esc, then C copies it). Friends type it under
**PVP**, **Join code**, and each takes over a bot, also halfway through a match. Everyone needs the same version of the game.
**ZOMBIES**, **HOST A GAME** gives you a code first. Press **START** when everybody is on the list: nobody can come in after that.
Hosting asks your router to let friends in. If it can't, forward UDP port 24567 to your computer in the router's settings.

## Keys

| Key | Does |
|---|---|
| W A S D, Shift, Space, C | Walk, sprint, jump, crouch |
| Left click, right click | Shoot, aim |
| R | Reload |
| V or F | Knife |
| Mouse wheel, Q, or 1 2 3 | Change gun |
| E | Buy or use (zombies mode) |
| G, held | Put armor plates in your vest (zombies mode) |
| Tab, held | Scores (PvP) |
| F1, or the key above Tab | Debug menu (zombies mode) |
| Z, T, X | Send zombies, walking or running, clear them (range) |
| Esc | Pause: 1/2 mouse speed, 3/4 view width, 5/6 volume, M menu, click to go on. In PvP also: G next gun, T switch team, C copy the join code |

The map in the top right corner shows guns and armor for sale, perk machines, the Mystery Box (blue ?), the Temper Press
(orange arrows), power-ups, your teammates and the Welder. In PvP it shows your team, and enemies for a moment when they fire.

The debug menu (F1) has everything from the Godot one, also AI teammates and third person. In a finished copy of the game it's hidden until you press Ctrl + Alt + Shift + D.

Not here yet: the Lab Zeta map (with zombies climbing through its vents), hair and torn shirts that swing,
extraction, the loot city.
