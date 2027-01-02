using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DeadSix
{
    /// <summary>What's in the debug menu of zombies mode. The same things as in the Godot version, as far as they exist here.</summary>
    public class ZombiesDebug
    {
        readonly ZombiesGame game;
        readonly Player player;
        readonly DebugMenu menu;
        int round = 5, machine = -1;

        public DebugMenu Menu => menu;

        public ZombiesDebug(ZombiesGame game, Player player, Action close)
        {
            this.game = game;
            this.player = player;
            menu = DebugMenu.Create(Says, game.StopCounting);
            var v = player.vitals;
            var guns = player.guns;

            menu.Category("Player");
            menu.Section("Player");
            menu.Row(("+5,000 points", () => player.Earn(5000)), ("+50,000", () => player.Earn(50000)));
            menu.Switch("Infinite points", () => v.endlessPoints, on => v.endlessPoints = on);
            DebugTools.You(menu, game, player);

            menu.Category("Rounds");
            menu.Section("Rounds");
            menu.Slide("Round", 1, 50, () => round, to => round = Mathf.RoundToInt(to), to => to.ToString("0"), true);
            menu.Row(("Go to that round", () => GoTo(round)), ("Skip 1", () => GoTo(game.Rounds.Now + 1)), ("Skip 5", () => GoTo(game.Rounds.Now + 5)));
            menu.Section("Game speed");
            menu.Slide("Game speed", 0.1f, 4f, () => game.Speed, to => game.Speed = to, Tuning.Number);
            menu.Row(("Slow", () => game.Speed = 0.3f), ("Normal", () => game.Speed = 1f), ("2x", () => game.Speed = 2f), ("4x", () => game.Speed = 4f));

            DebugTools.Zombies(menu, player, game.Make, KillAll, () => menu.Row(("The boss (Big Weld)", () => game.Make("boss", DebugTools.Ahead(player, 0, 6f))),
                ("Go to a boss round", () => GoTo((game.Rounds.Now / Rounds.BossEvery + 1) * Rounds.BossEvery))));
            menu.Switch("Stop new zombies coming", () => game.Rounds.hold, on => game.Rounds.hold = on);

            menu.Category("Teammates");
            menu.Section("AI teammates  (up to 3)");
            menu.Row(("Add teammate", game.AddMate), ("Remove all", game.RemoveMates));
            menu.Switch("Teammates can't be hurt", () => game.matesGod, game.MatesGod);

            menu.Category("Power-ups");
            menu.Section("Power-ups  (dropped in front of you)");
            menu.Row(("Max ammo", () => Drop("ammo")), ("Double points", () => Drop("double")));
            menu.Row(("Instant kill", () => Drop("skull")), ("Nuke", () => Drop("nuke")));

            DebugTools.Perks(menu, player, ("Drop a free one", () => Drop("perk")));
            menu.Row(("Teleport to the next machine", () =>
            {
                var all = UnityEngine.Object.FindObjectsByType<PerkMachine>(FindObjectsInactive.Exclude);
                machine = (machine + 1) % all.Length;
                GoTo(all[machine].transform, 1.5f);
            }));

            menu.Category("Machines");
            menu.Section("Mystery Box");
            menu.Row(("Teleport to box", () => GoTo(game.Box.transform, 1.6f)), ("Move box", game.Box.Move));
            menu.Switch("Box always free", () => game.Box.free, on => game.Box.free = on);

            menu.Section("Temper Press (gun upgrades)");
            menu.Row(("Teleport to press", () => GoTo(UnityEngine.Object.FindFirstObjectByType<GunPress>().transform, 1.7f)), ("Upgrade my gun", () =>
            {
                var g = guns.Current;
                if (!g.loan && g.level < WeaponData.TopLevel)
                    guns.Take(g.stats.id, g.level + 1);
            }));

            menu.Section("World");
            menu.Row(("Teleport to start", () => player.move.Teleport(game.start.position, game.start.eulerAngles.y)));

            DebugTools.Models(menu, player);
            DebugTools.Graphics(menu);
            DebugTools.Tuning(menu, game.Tell);
            menu.Close("Close  (F1)", close);
        }

        string Says()
        {
            var alive = 0;
            foreach (var z in Zombie.All)
                if (z.Alive)
                    alive++;
            return $"Round {game.Rounds.Now}, zombies alive {alive}, points {player.vitals.points}\n" +
                (game.Counts ? "Changing things here stops this game counting for best scores." : "This game doesn't count for best scores any more.");
        }

        void GoTo(int n)
        {
            KillAll();
            game.Rounds.JumpTo(Mathf.Max(n, 1));
        }

        /// <summary>In front of a machine, looking at it.</summary>
        void GoTo(Transform thing, float away) =>
            player.move.Teleport(thing.position + thing.forward * away + Vector3.up * 0.1f, thing.eulerAngles.y + 180f);

        void Drop(string kind) => game.PowerUps.Drop(kind, DebugTools.Ahead(player, 0, 4f), Drops.Stays);

        void KillAll()
        {
            game.PowerUps.nothingDrops = true;
            foreach (var z in Zombie.All.ToArray())
                if (z.Alive)
                    z.TakeHit(1e9f, false, z.Feet + Vector3.up, Vector3.forward);
            game.PowerUps.nothingDrops = false;
            game.Rounds.NoMore();
        }
    }
}
