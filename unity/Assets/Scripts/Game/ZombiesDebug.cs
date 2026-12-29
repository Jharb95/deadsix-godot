using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DeadSix
{
    /// <summary>What's in the debug menu of zombies mode. The same things as in the Godot version, as far as they exist here.</summary>
    public class ZombiesDebug
    {
        const int MostZombies = 60;

        readonly ZombiesGame game;
        readonly Player player;
        readonly DebugMenu menu;
        int gun, round = 5, howMany = 1, machine = -1;
        bool hitboxes;
        readonly Dictionary<Zombie, List<GameObject>> shown = new Dictionary<Zombie, List<GameObject>>();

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
            menu.Pick(WeaponData.All.Length, i => WeaponData.All[i].name, () => gun, i => gun = i, "Give", () => guns.Give(WeaponData.All[gun].id));
            menu.Switch("God mode", () => v.god, on => v.god = on);
            menu.Switch("Infinite ammo", () => guns.endlessMag, on => guns.endlessMag = on);
            menu.Switch("Fly / noclip (Space up, C down)", () => player.move.flying, player.move.Fly);
            menu.Switch("Third person", () => game.FromBehind, on => game.FromBehind = on);
            menu.Row(("Refill ammo", guns.FillAll), ("Full health", () => v.health = v.Most));
            menu.Row(("Full armor", () =>
            {
                v.vest = true;
                v.armor = Vitals.VestPlates * Vitals.Plate;
            }), ("Fill up plates", () => v.plates = Vitals.MostPlates));

            menu.Category("Rounds");
            menu.Section("Rounds");
            menu.Slide("Round", 1, 50, () => round, to => round = Mathf.RoundToInt(to), to => to.ToString("0"), true);
            menu.Row(("Go to that round", () => GoTo(round)), ("Skip 1", () => GoTo(game.Rounds.Now + 1)), ("Skip 5", () => GoTo(game.Rounds.Now + 5)));
            menu.Section("Game speed");
            menu.Slide("Game speed", 0.1f, 4f, () => game.Speed, to => game.Speed = to, Tuning.Number);
            menu.Row(("Slow", () => game.Speed = 0.3f), ("Normal", () => game.Speed = 1f), ("2x", () => game.Speed = 2f), ("4x", () => game.Speed = 4f));

            menu.Category("Zombies");
            menu.Section("Spawn in front of you");
            menu.Slide("How many to spawn", 1, 24, () => howMany, to => howMany = Mathf.RoundToInt(to), to => to.ToString("0"), true);
            menu.Row(("Walker", () => Spawn("walker", howMany)), ("Runner", () => Spawn("runner", howMany)), ("Brute", () => Spawn("brute", howMany)));
            menu.Row(("The boss (Big Weld)", () => Spawn("boss", 1)),
                ("Go to a boss round", () => GoTo((game.Rounds.Now / Rounds.BossEvery + 1) * Rounds.BossEvery)));
            menu.Section("The ones that are here");
            menu.Row(("Despawn all", Despawn), ("Kill all", KillAll));
            menu.Switch("Stop new zombies coming", () => game.Rounds.hold, on => game.Rounds.hold = on);
            menu.Switch("Freeze zombies", () => Zombie.frozen, on => Zombie.frozen = on);
            menu.Switch("Show hitboxes", () => hitboxes, on => hitboxes = on);

            menu.Category("Teammates");
            menu.Section("AI teammates  (up to 3)");
            menu.Row(("Add teammate", game.AddMate), ("Remove all", game.RemoveMates));
            menu.Switch("Teammates can't be hurt", () => game.matesGod, game.MatesGod);

            menu.Category("Power-ups");
            menu.Section("Power-ups  (dropped in front of you)");
            menu.Row(("Max ammo", () => Drop("ammo")), ("Double points", () => Drop("double")));
            menu.Row(("Instant kill", () => Drop("skull")), ("Nuke", () => Drop("nuke")));

            menu.Category("Perks");
            menu.Section("Perks");
            for (var i = 0; i < Perks.All.Length; i += 2)
            {
                Perk a = Perks.All[i], b = Perks.All[i + 1];
                menu.Row((Proper(a.name), () => player.GivePerk(a.id)), (Proper(b.name), () => player.GivePerk(b.id)));
            }
            menu.Row(("All perks", () =>
            {
                foreach (var p in Perks.All)
                    player.GivePerk(p.id);
            }), ("Lose all perks", () =>
            {
                v.LosePerks();
                guns.DropExtra();
            }), ("Drop a free one", () => Drop("perk")));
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

            menu.Category("Tuning");
            menu.Section("Tuning  (1x = normal)");
            foreach (var s in Tuning.Sliders)
                menu.Slide(s.name, s.low, s.high, () => Tuning.Of(s.id), to => Tuning.Put(s.id, to), Tuning.Number);
            menu.Row(true, ("Reset all to 1x", Tuning.Reset), ("Copy my numbers", () =>
            {
                GUIUtility.systemCopyBuffer = Tuning.AsText();
                game.Tell("Copied. Paste it in the chat to keep these numbers.");
            }));
            menu.Close("Close  (F1)", close);
        }

        static string Proper(string name) => name[0] + name.Substring(1).ToLowerInvariant();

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

        Vector3 Ahead(float side, float far)
        {
            var at = player.transform.TransformPoint(new Vector3(side, 0, far));
            return NavMesh.SamplePosition(at, out var ground, 6f, NavMesh.AllAreas) ? ground.position : player.transform.position;
        }

        void Drop(string kind) => game.PowerUps.Drop(kind, Ahead(0, 4f), Drops.Stays);

        void Spawn(string kind, int many)
        {
            many = Mathf.Min(many, MostZombies - Zombie.All.Count);
            for (var i = 0; i < many; i++)
            {
                var row = Mathf.Min(many - i / 5 * 5, 5);
                game.Make(kind, Ahead((i % 5 - (row - 1) * 0.5f) * 1.4f, 6f + i / 5 * 1.5f));
            }
        }

        void KillAll()
        {
            game.PowerUps.nothingDrops = true;
            foreach (var z in Zombie.All.ToArray())
                if (z.Alive)
                    z.TakeHit(1e9f, false, z.Feet + Vector3.up, Vector3.forward);
            game.PowerUps.nothingDrops = false;
            game.Rounds.NoMore();
        }

        /// <summary>Takes them away without killing them. The rest of the round still comes.</summary>
        static void Despawn()
        {
            foreach (var z in Zombie.All.ToArray())
                z.Vanish();
        }

        // ================================================================= hitboxes
        /// <summary>Every frame: new zombies get them too.</summary>
        public void Tick()
        {
            if (!hitboxes && shown.Count == 0)
                return;
            foreach (var z in Zombie.All)
                if (hitboxes && z.Alive && !shown.ContainsKey(z))
                    shown[z] = Mark(z);
            foreach (var z in new List<Zombie>(shown.Keys))
            {
                if (hitboxes && z && z.Alive)
                    continue;
                foreach (var m in shown[z])
                    UnityEngine.Object.Destroy(m);
                shown.Remove(z);
            }
        }

        static List<GameObject> Mark(Zombie z)
        {
            var all = new List<GameObject>();
            foreach (var part in z.GetComponentsInChildren<HitPart>())
            {
                var shape = part.GetComponent<Collider>();
                var go = new GameObject("Seen hitbox", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(part.transform, false);
                if (shape is BoxCollider box)
                {
                    go.transform.localPosition = box.center;
                    go.GetComponent<MeshFilter>().sharedMesh = Shapes.Box(box.size, 1f);
                }
                else
                    go.GetComponent<MeshFilter>().sharedMesh = ((MeshCollider)shape).sharedMesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = Looks.SeenThrough(part.head ? new Color(1f, 0.1f, 0.1f, 0.35f) : new Color(0.1f, 0.6f, 1f, 0.25f));
                all.Add(go);
            }
            return all;
        }
    }
}
