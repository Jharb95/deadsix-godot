using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>The debug menu of The Trenches (F1). Only for whoever runs the raid.</summary>
    public partial class RaidGame
    {
        DebugMenu debug;
        int goTo;                                       // the place chosen in "Go to"
        readonly Dictionary<string, int> visited = new Dictionary<string, int>();

        /// <summary>For testing: computer players don't see you, or stand still.</summary>
        [NonSerialized] public bool unseen, frozen;

        void DebugKeys()
        {
            if (DebugMenu.Unlock() is string words)
                hud.Say(words);
            if (!DebugMenu.KeyPressed || how != "" || paused)
                return;
            if (!Net.IsHost)
            {
                hud.Say("Only the host can use the debug menu");
                return;
            }
            if (!debug)
                MakeDebug();
            Open(debug.Open ? null : () => debug.Show(true));
        }

        void HideDebug()
        {
            if (debug)
                debug.Show(false);
        }

        void MakeDebug()
        {
            debug = DebugMenu.Create(() => $"{fighters.Count(f => f.alive && f.team != Cops)} robbers and {fighters.Count(f => f.alive && f.team == Cops)} cops in the city\nWhat you get here is real: carry it out and it's yours.", () => { });
            var v = player.vitals;
            var guns = player.guns;

            debug.Category("You");
            debug.Section("You");
            debug.Switch("God mode", () => v.god, on => v.god = on);
            debug.Switch("Infinite ammo", () => guns.endlessMag, on => guns.endlessMag = on);
            debug.Switch("Fly / noclip (Space up, C down)", () => player.move.flying, player.move.Fly);
            debug.Switch("Third person", () => FromBehind, on => FromBehind = on, true);
            DebugTools.Camera(debug, this, player);
            debug.Switch("Computer players don't see you", () => unseen, on => unseen = on);
            debug.Row(("Full health", () => v.health = v.Most), ("Full armor", () =>
            {
                var vest = new Stack { id = "vest", n = 1, armor = Vitals.VestPlates * Vitals.Plate };
                kit.Put("vest", 0, null);               // or what's left of the old one is written into the new one
                kit.Put("vest", 0, vest);
            }), ("Ammo for my guns", () =>
            {
                foreach (var g in kit.worn.Take(2).Where(g => g != null).ToArray())
                    Get(Stack.Of(Items.AmmoOf[g.id], Items.Most(Items.AmmoOf[g.id])));
            }));
            debug.Section("Your bag");
            debug.Row(("Empty my backpack", () =>
            {
                Array.Clear(kit.pack, 0, kit.pack.Length);
                kit.Tell();
            }), ("Empty my pockets", () =>
            {
                Array.Clear(kit.pockets, 0, kit.pockets.Length);
                kit.Tell();
            }));

            debug.Section("Down and up");
            debug.Row(("Put me on the ground", () =>
            {
                if (!v.god)
                    IWasHit(9999f, Me.At, 0, "m4", false, Vector3.forward, Limb.None);
            }), ("Get me up", () => Tell(new Msg("up").Put(Me.id))), ("Put the nearest robber down", () =>
            {
                var f = fighters.Where(f => f != Me && f.bot && f.alive && f.Here && f.team != Cops && !Downed(f)).OrderBy(f => Vector3.Distance(f.At, Me.At)).FirstOrDefault();
                if (f != null)
                    PutDown(Mine, R(f), Known(guns.Current.stats.id), false);
            }));

            RaidDebug.CashInBag(debug, Get);
            RaidDebug.Money(debug, () => hud.Say($"You have {Ui.Money(Profile.Me.cash)} at home"));
            SpawnButtons();

            debug.Category("Go to");
            debug.Section("Go to");
            var places = CityMap.Now.places;
            debug.Pick(places.Length, i => places[i].needs, () => goTo, i => goTo = i, "Go", () => Go(OnGround(places[goTo].at), null));
            debug.Row(("Call the helicopter to the nearest exit", () => CallHeli(NearestExit(player.transform.position))));
            debug.Row(("Next exit", () => Next("exit", exits.Select(e => e.transform.position))), ("Next person", () => Next("person", fighters.Where(f => f != Me && f.alive && f.Here).Select(f => f.At))));
            debug.Row(("Next safe", () => NextBox("safe", b => b.kind == "safe" && !b.empty)), ("Next drill", () => NextBox("drill", b => b.TakenWhole && !b.empty)),
                ("Next till", () => NextBox("till", b => b.kind == "register" && !b.empty)), ("Bank vault", () => NextBox("vault", b => b.IsVault)));
            debug.Row(("Bank front door  (needs C4)", () => NextBox("bank", b => b.IsEntrance)), ("Give me C4", () => Get(Stack.Of("c4"))));
            debug.Row(("Next escape hatch  (needs C4)", () => NextBox("hatch", b => b.IsHatch)));

            debug.Category("Raid");
            debug.Section("Containers");
            debug.Row(("Open every lock", () =>
            {
                foreach (var b in boxes.Values.Where(b => !b.open).ToArray())
                    Tell(new Msg("open").Put(b.id));
            }), ("Fill everything again", () =>
            {
                foreach (var b in boxes.Values.Where(b => b.OfCity).ToArray())
                {
                    b.rolled = b.searched = false;
                    b.stacks = new List<Stack>();
                    if (b.empty)
                        Tell(new Msg("empty").Put(b.id).Put(false));
                }
            }));

            debug.Category("Police");
            debug.Section("Police and others");
            debug.Switch("You're wanted", () => Mine.Is(Raider.Wanted), on => Tell(new Msg("flags").Put(Me.id).Put(on ? Me.flags | Raider.Wanted : Me.flags & ~Raider.Wanted).Put(on ? "The debug menu says so" : "")));
            debug.Row(("Ring an alarm here", () => RingAlarm(player.transform.position)), ("Call the cops here", () =>
            {
                foreach (var f in Crew(Cops))
                    if (f.body is RaidBot b)
                        b.CalledTo(player.transform.position);
            }));
            debug.Switch("Freeze everybody", () => frozen, on => frozen = on);
            debug.Row(("Kill everybody within 30 m", () =>
            {
                foreach (var f in fighters.Where(f => f != Me && f.bot && f.alive && f.Here && f.team != Me.team && Vector3.Distance(f.At, Me.At) < 30f).ToArray())
                    Kill(Mine, R(f), Known(guns.Current.stats.id), false, Vector3.forward, Limb.None, Loot.OfBot(f.gun, R(f).armor, 1));
            }));

            debug.Category("Raid");
            debug.Section("The raid");
            debug.Slide("Minutes left", 1, RaidTime / 60f, () => Mathf.Max(timeLeft / 60f, 1f), to => timeLeft = to * 60f, to => to.ToString("0"));
            if (!Net.Online)
                debug.Slide("Game speed", 0.1f, 4f, () => Speed, to => Speed = to, Tuning.Number);
            debug.Row(("Leave now, with everything", () =>
            {
                CloseMenu();
                byWhom = "the debug menu";
                Net.Send(new Msg("im out").Put(player.transform.position), Net.Host1);
                Finish(cop ? "shift" : "left");
            }));

            RaidDebug.Items(debug, Get);
            DebugTools.Models(debug, player);
            DebugTools.Graphics(debug);
            DebugTools.Tuning(debug, hud.Say);
            debug.Close("Close  (F1)", CloseMenu);
        }

        /// <summary>Into your bag, or on the ground in front of you when it's full. What you can wear and don't have yet, you wear.</summary>
        void Get(Stack s)
        {
            s.n = kit.PutIn(s, null, 0);
            if (s.n > 0)
                Drop(s);
        }

        void Go(Vector3 at, Vector3? lookAt)
        {
            var to = (lookAt ?? at) - at;
            player.move.Teleport(at + Vector3.up * 0.1f, to.sqrMagnitude > 0.01f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : player.move.yaw);
        }

        /// <summary>Every press goes to another one.</summary>
        void Next(string what, IEnumerable<Vector3> all)
        {
            var list = all.ToArray();
            if (list.Length == 0)
            {
                hud.Say("There is none");
                return;
            }
            visited.TryGetValue(what, out var i);
            visited[what] = i + 1;
            var there = list[i % list.Length];
            Go(OnGround(there + Vector3.back * 1.5f), there);
        }

        void NextBox(string what, Func<LootBox, bool> which)
        {
            var list = boxes.Values.Where(which).ToArray();
            if (list.Length == 0)
            {
                hud.Say("There is none left");
                return;
            }
            visited.TryGetValue(what, out var i);
            visited[what] = i + 1;
            var b = list[i % list.Length];
            Go(b.Front, b.transform.position);
        }
    }
}
