# Multiplayer in Unity: paused on 2026-12-25

Paused at Muzz's request while zombies mode is finished first. Delete this file when multiplayer is done.

## Written, but never compiled, run or tested
- `Assets/Scripts/Net/Msg.cs`: one message, written and read back in order.
- `Assets/Scripts/Net/JoinCode.cs`: the host's address as a 10-character code, the same as in Godot.
- `Assets/Scripts/Net/Router.cs`: asks the home router to open UDP port 24567 (UPnP).
- `Assets/Scripts/Net/Net.cs`: hosting, joining, who is there, starting a game, passing messages on. Looks on the home network first.
- `Assets/Plugins/LiteNetLib`: the networking library underneath (MIT, version 2.1.6 from NuGet).

## Left, in this order
1. Compile and test Net: a host and two joiners with real sockets, a full game, a wrong version, someone leaving, a pretend router.
2. `Scripts/Soldiers`: the soldier others see. Port of soldier_body.gd, remote_player.gd, pvp_body.gd and bot.gd.
   Needs assets/characters/moves.json, the blue armbands, the PLO arms and the soldier's hit shapes copied by tools/unity/pack.py.
3. `Scripts/Pvp`: port of scripts/pvp (match, bots, scoreboard, setup screen). Keep the places raid_game.gd and raid_bot.gd
   override open: any number of teams, up to 25 people, own bot class, own rules for damage, death and starting places.
4. Run `python tools/unity/metas.py`: the new files have no .meta files yet.

## Asked of the zombies thread (it owns the player, gun and HUD files), not answered yet
- An `IShootable` interface that bullets and the knife hit, instead of only `Zombie`.
- `PlayerGuns`: a `Fired` event, and a way to choose the guns carried.
- `Player`: health that can be set from outside, regeneration that can be turned off, and where a hit came from.
- `Hud`: a way to leave out the zombie count and the key help.
- How it compiles against the Unity 6.7 DLLs; Unity's download sites are blocked in this thread's cloud computer.
