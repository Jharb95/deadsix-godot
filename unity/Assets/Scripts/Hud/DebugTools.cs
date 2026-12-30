using System;
using System.Collections.Generic;
using DeadSixGraphics;
using UnityEngine;
using UnityEngine.AI;

namespace DeadSix
{
    /// <summary>
    /// The parts of the debug menu that work in every game mode: yourself, zombies, perks, the look of the picture and the
    /// tuning sliders. Each mode puts these in its own menu next to what only it has (rounds, loot, cars...), so the same
    /// options are in the same place wherever you play. Every part goes under a category, like everything in the menu.
    /// </summary>
    public static class DebugTools
    {
        const int MostZombies = 60;

        /// <summary>
        /// Goes on in the category that is chosen. armed: you carry guns here, so the options about guns, ammunition and armor
        /// are there too.
        /// </summary>
        public static void You(DebugMenu menu, GameBase game, Player player, bool armed = true)
        {
            var v = player.vitals;
            var guns = player.guns;
            var gun = 0;
            if (armed)
                menu.Pick(WeaponData.All.Length, i => WeaponData.All[i].name, () => gun, i => gun = i, "Give", () => guns.Give(WeaponData.All[gun].id));
            menu.Switch("God mode", () => v.god, on => v.god = on);
            if (armed)
                menu.Switch("Infinite ammo", () => guns.endlessMag, on => guns.endlessMag = on);
            menu.Switch("Fly / noclip (Space up, C down)", () => player.move.flying, player.move.Fly);
            menu.Switch("Third person", () => game.FromBehind, on => game.FromBehind = on, true);
            if (!armed)
            {
                menu.Row(("Full health", () => v.health = v.Most));
                return;
            }
            menu.Row(("Refill ammo", guns.FillAll), ("Full health", () => v.health = v.Most));
            menu.Row(("Full armor", () =>
            {
                v.vest = true;
                v.armor = Vitals.VestPlates * Vitals.Plate;
            }), ("Fill up plates", () => v.plates = Vitals.MostPlates));
        }

        /// <summary>The category Zombies: some more in front of you, and what to do with the ones that are here.</summary>
        /// <param name="make">puts one of this kind there; without it, a plain one that comes for you</param>
        /// <param name="killAll">without it, every one that's alive is killed</param>
        /// <param name="more">rows of the mode itself, under the buttons that make them</param>
        public static void Zombies(DebugMenu menu, Player player, Action<string, Vector3> make = null, Action killAll = null, Action more = null)
        {
            var many = 1;
            make ??= (kind, at) => Zombie.Spawn(kind, at, player, kind == "runner");
            void Spawn(string kind)
            {
                var n = Mathf.Min(many, MostZombies - Zombie.All.Count);
                for (var i = 0; i < n; i++)
                {
                    var row = Mathf.Min(n - i / 5 * 5, 5);
                    make(kind, Ahead(player, (i % 5 - (row - 1) * 0.5f) * 1.4f, 6f + i / 5 * 1.5f));
                }
            }
            menu.Category("Zombies");
            menu.Section("Spawn in front of you");
            menu.Slide("How many to spawn", 1, 24, () => many, to => many = Mathf.RoundToInt(to), to => to.ToString("0"), true);
            menu.Row(("Walker", () => Spawn("walker")), ("Runner", () => Spawn("runner")), ("Brute", () => Spawn("brute")));
            more?.Invoke();
            menu.Section("The ones that are here");
            menu.Row(("Despawn all", Despawn), ("Kill all", killAll ?? KillAll));
            menu.Switch("Freeze zombies", () => Zombie.frozen, on => Zombie.frozen = on);
            menu.Switch("Show hitboxes", () => Hitboxes.On, on => Hitboxes.On = on);
        }

        /// <summary>On the ground in front of you, this far to the side and ahead.</summary>
        public static Vector3 Ahead(Player player, float side, float far)
        {
            var at = player.transform.TransformPoint(new Vector3(side, 0, far));
            return NavMesh.SamplePosition(at, out var ground, 6f, NavMesh.AllAreas) ? ground.position : player.transform.position;
        }

        public static void KillAll()
        {
            foreach (var z in Zombie.All.ToArray())
                if (z.Alive)
                    z.TakeHit(1e9f, false, z.Feet + Vector3.up, Vector3.forward);
        }

        /// <summary>Takes them away without killing them.</summary>
        public static void Despawn()
        {
            foreach (var z in Zombie.All.ToArray())
                z.Vanish();
        }

        /// <summary>The category Perks. more: one more button next to "All perks" and "Lose all perks".</summary>
        public static void Perks(DebugMenu menu, Player player, (string words, Action does)? more = null)
        {
            menu.Category("Perks");
            menu.Section("Perks");
            var all = DeadSix.Perks.All;
            for (var i = 0; i < all.Length; i += 2)
            {
                var a = all[i];
                if (i + 1 == all.Length)
                {
                    menu.Row((Proper(a.name), () => player.GivePerk(a.id)));
                    break;
                }
                var b = all[i + 1];
                menu.Row((Proper(a.name), () => player.GivePerk(a.id)), (Proper(b.name), () => player.GivePerk(b.id)));
            }
            var last = new List<(string, Action)>
            {
                ("All perks", () =>
                {
                    foreach (var p in all)
                        player.GivePerk(p.id);
                }),
                ("Lose all perks", () =>
                {
                    player.vitals.LosePerks();
                    player.guns.DropExtra();
                }),
            };
            if (more != null)
                last.Add(more.Value);
            menu.Row(last.ToArray());
        }

        static string Proper(string name) => name[0] + name.Substring(1).ToLowerInvariant();

        /// <summary>The category Graphics: the look of the picture. Changes nothing about the game, so it always counts.</summary>
        public static void Graphics(DebugMenu menu)
        {
            menu.Category("Graphics");
            menu.Section("Graphics");
            menu.Row(true, ("Original   F6", () => WorldLook.Select(0)), ("Enhanced   F7", () => WorldLook.Select(1)), ("Wet   F8", () => WorldLook.Select(2)));
        }

        /// <summary>The category Tuning: the sliders of Rules/Tuning.cs. tell: says a line on the screen.</summary>
        public static void Tuning(DebugMenu menu, Action<string> tell)
        {
            menu.Category("Tuning");
            menu.Section("Tuning  (1x = normal)");
            foreach (var s in DeadSix.Tuning.Sliders)
                menu.Slide(s.name, s.low, s.high, () => DeadSix.Tuning.Of(s.id), to => DeadSix.Tuning.Put(s.id, to), DeadSix.Tuning.Number);
            menu.Row(true, ("Reset all to 1x", DeadSix.Tuning.Reset), ("Copy my numbers", () =>
            {
                GUIUtility.systemCopyBuffer = DeadSix.Tuning.AsText();
                tell("Copied. Paste it in the chat to keep these numbers.");
            }));
        }

        /// <summary>Draws the shapes that bullets hit on every zombie, while it's on. Gone with the scene.</summary>
        public class Hitboxes : MonoBehaviour
        {
            static Hitboxes now;
            readonly Dictionary<Zombie, List<GameObject>> shown = new Dictionary<Zombie, List<GameObject>>();
            bool on;

            public static bool On
            {
                get => now && now.on;
                set
                {
                    if (value && !now)
                        now = new GameObject("Seen hitboxes").AddComponent<Hitboxes>();
                    if (now)
                        now.on = value;
                }
            }

            /// <summary>Every frame: new zombies get them too.</summary>
            void Update()
            {
                foreach (var z in Zombie.All)
                    if (on && z.Alive && !shown.ContainsKey(z))
                        shown[z] = Mark(z);
                foreach (var z in new List<Zombie>(shown.Keys))
                {
                    if (on && z && z.Alive)
                        continue;
                    foreach (var m in shown[z])
                        Destroy(m);
                    shown.Remove(z);
                }
                if (!on && shown.Count == 0)
                    Destroy(gameObject);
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
}
