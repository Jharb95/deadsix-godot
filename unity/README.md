# DEAD SIX in Unity

Two places so far: zombies mode on the Downtown map (on your own), and a shooting range with all 13 guns.

## Open it

1. Install **Unity Hub**, and in it **Unity 6.7 LTS** (6000.7).
2. Get this project (green **Code** button on GitHub, or GitHub Desktop).
3. In Unity Hub: **Add**, **Add project from disk**, and pick this `unity` folder (not the one above it). Open it.
   The first time takes several minutes while Unity prepares the models and builds both places.
4. Zombies mode opens by itself. Press the **Play** button at the top. To choose yourself, use the menu **Dead Six**:
   **Open zombies mode (Downtown)** or **Open the shooting range**. While playing: Esc, then M goes to the other one.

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
| F1, or the key above Tab | Debug menu (zombies mode) |
| Z, T, X | Send zombies, walking or running, clear them (range) |
| Esc | Pause: 1/2 mouse speed, 3/4 view width, 5/6 volume, M other mode, click to go on |

The debug menu has everything from the Godot one except AI teammates and third person, which don't exist here yet. In a
finished copy of the game it's hidden until you press Ctrl + Alt + Shift + D.

Not here yet: rag doll deaths, the minimap, other players, extraction, the loot city.
