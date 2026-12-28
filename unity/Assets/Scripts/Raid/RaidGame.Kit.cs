using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>What you carry, healing, and going through containers: searching, keys, drills, taking and dropping.</summary>
    public partial class RaidGame
    {
        const float SearchTime = 0.8f, TakeTime = 0.3f;     // seconds
        const float Chased = 0.9f;                  // metres you can move before what you're doing stops
        const float Busy = 0.6f, Slow = 0.35f;      // how fast you walk while doing something, and with your hands up
        const float Reach = 5f;                     // metres: further from a box than this and the host doesn't believe it
        const float QuietFor = 30f, QuietWithin = 40f;      // one alarm is enough for everything around it

        /// <summary>Something that takes a moment.</summary>
        public class Job
        {
            public string words;
            public float time, t;
            public Action done;
            public Vector3 at;
            public bool walk;                       // you can move while you do it
            public bool bandage;                    // you see yourself wrap it round your arm
        }

        [NonSerialized] public Kit kit = new Kit();     // or the editor would put empty things in the free slots
        public Job job;
        public LootBox lookingIn;                   // the container that's open on your screen
        public List<Stack> seized = new List<Stack>();      // what the police took

        readonly Dictionary<int, LootBox> boxes = new Dictionary<int, LootBox>();
        int nextBox = 1;
        readonly Dictionary<int, HashSet<int>> seenBoxes = new Dictionary<int, HashSet<int>>();     // by team
        readonly Queue<(LootBox from, string where, int slot, Stack instead)> wants = new Queue<(LootBox, string, int, Stack)>();     // where the things you asked for should go, and what of yours goes back for it

        // the stacks behind player.guns and your armor. Shooting changes those; UseUp writes it back
        readonly List<Stack> held = new List<Stack>();
        Stack heldVest;
        int platesSeen;

        // ================================================================= your things
        void Wear(Kit k)
        {
            kit.Changed -= KitChanged;
            kit = k;
            kit.Changed += KitChanged;
            held.Clear();
            heldVest = null;
            platesSeen = 0;
            player.vitals.plates = 0;
            KitChanged();
        }

        /// <summary>Your things outlive this raid: Profile keeps them, and changing them at home must not end up here.</summary>
        protected override void OnDestroy()
        {
            kit.Changed -= KitChanged;
            CarGlass.Broke -= TellGlass;
            base.OnDestroy();
        }

        /// <summary>The kit was changed: put the same in your hands.</summary>
        void KitChanged()
        {
            if (how != "" || Me == null)
                return;
            WriteBack();
            var now = new[] { kit.worn[0], kit.worn[1] }.Where(s => s != null).ToList();
            var guns = player.guns;
            if (!now.SequenceEqual(held))
            {
                var inHand = held.Count > 0 ? guns.Current.stats.id : null;
                held.Clear();
                held.AddRange(now);
                guns.Carry(now.Select(s => (s.id, 0, s.mag, kit.Count(Items.AmmoOf[s.id]))));
                var same = now.FindIndex(s => s.id == inHand);
                if (same > 0)
                    guns.Show(same);
            }
            else
                for (var i = 0; i < held.Count; i++)
                    guns.Carried[i].reserve = kit.Count(Items.AmmoOf[held[i].id]);
            heldVest = kit.worn[2];
            player.vitals.vest = heldVest != null;
            player.vitals.armor = heldVest?.armor ?? 0f;
            player.vitals.plates = platesSeen = Mathf.Min(kit.Count("plate"), Vitals.MostPlates);
        }

        /// <summary>What's in your guns and left of your armor, to the kit.</summary>
        void WriteBack()
        {
            for (var i = 0; i < held.Count && i < player.guns.Count; i++)
                held[i].mag = player.guns.Carried[i].inMag;
            if (heldVest != null)
                heldVest.armor = player.vitals.armor;
        }

        /// <summary>Every frame: what you shot, broke and used comes off the kit. Ammo from your pockets does that by itself (TookReserve).</summary>
        void UseUp()
        {
            WriteBack();
            var used = platesSeen - player.vitals.plates;
            if (used <= 0)
                return;
            platesSeen = player.vitals.plates;
            kit.Take("plate", used);
        }

        /// <summary>In the city, on your feet and not busy.</summary>
        bool Free => Inside && running && job == null && !handsUp && !downed && !Riding;

        void StartJob(string words, float time, Action done, bool walk = false) =>
            job = new Job { words = words, time = time, done = done, walk = walk, at = player.transform.position };

        void Work(float dt)
        {
            if (job != null)
            {
                job.t += dt;
                if (handsUp || !job.walk && Vector3.Distance(player.transform.position, job.at) > Chased || Controls.Fire)
                    job = null;
                else if (job.t >= job.time)
                {
                    var done = job.done;
                    job = null;
                    done();
                }
            }
            player.guns.stowed = handsUp || downed || job != null;
            player.guns.handsUp = handsUp;
            player.guns.bandage = job != null && job.bandage ? job.t / job.time : -1f;
            player.move.pace = downed ? (Time.time - downSince > DownFor ? Crawling : 0f) : handsUp ? Slow : job != null ? Busy : 1f;
        }

        /// <summary>The best thing for how badly you're hurt, or null.</summary>
        public string BestHeal()
        {
            if (player.vitals.Most - player.vitals.health > 60f && kit.Count("medkit") > 0)
                return "medkit";
            return Array.Find(new[] { "bandage", "painkillers", "medkit" }, id => kit.Count(id) > 0);
        }

        public void Heal(string id = null)
        {
            if (!Free)
                return;
            if (player.vitals.health >= player.vitals.Most - 0.5f)
            {
                hud.Big("", "You're not hurt", 1.5f);
                return;
            }
            id ??= BestHeal();
            if (id == null)
            {
                hud.Big("", "You have nothing to heal with", 2f);
                return;
            }
            var item = Items.Get(id);
            Sfx.Play("rustle", -6f);
            StartJob("Using " + item.name.ToLowerInvariant(), item.time, () =>
            {
                if (kit.Take(id, 1) == 0)
                    return;
                player.vitals.health = Mathf.Min(player.vitals.Most, player.vitals.health + item.heal);
                Sfx.Play("plate_in", -10f, 1.3f);
            }, true);
            job.bandage = id == "bandage";
        }

        // ================================================================= searching
        public static string The(LootBox b) => "the " + b.title.ToLowerInvariant();

        public string PromptFor(LootBox b)
        {
            if (cop)
                return "";                          // police don't loot
            if (b.TakenWhole)
                return b.empty ? "" : "Press E to take " + The(b);
            if (b.empty)
                return b.title + "  (empty)     E to open";
            if (b.Drilling)
                return "";                          // the bar under the drill says it all, see DrillBar
            if (b.IsHatch && b.open)
                return "Press E to climb down and get out";
            if (b.open && b.IsDoor)
                return "";
            if (b.open)
                return b.kind == "body" ? "Press E to search " + b.title : "Press E to search " + The(b);
            if (b.TakesC4)
                return kit.Count(Locks.Item(b.needs)) > 0 ? "Press E to plant your C4 on " + The(b) : $"{b.title}: locked. You need C4";
            var with = Items.Title(Locks.Item(b.needs)).ToLowerInvariant();
            if (kit.Count(Locks.Item(b.needs)) == 0)
                return $"{b.title}: you need a {with}";
            return Locks.Drilled(b.needs) ? $"Press E to put your drill on {The(b)}" : $"Press E to use your {with}";
        }

        public void Search(LootBox b)
        {
            if (!Free || cop || b.Drilling)
                return;
            if (b.IsHatch && b.open)
                ClimbDown(b);
            if (b.IsDoor && b.open)
                return;
            if (!b.open && !b.empty)
            {
                var with = Locks.Item(b.needs);
                if (kit.Count(with) == 0)
                {
                    Sfx.Play("deny", -8f);
                    return;
                }
                var drill = Locks.Drilled(b.needs);
                Sfx.Play(drill ? "rustle" : "unlock", -4f);
                StartJob(b.TakesC4 ? "Planting the C4" : drill ? "Putting the drill on" : "Unlocking", drill ? Locks.SetUp : Locks.Turn, () =>
                {
                    // somebody else may have been quicker
                    if (b && !b.open && !b.Drilling && kit.Take(with, 1) > 0)
                        Net.Send(new Msg("use lock").Put(b.id), Net.Host1);
                });
                return;
            }
            if (b.TakenWhole)
            {
                if (b.empty)
                    return;
                Sfx.Play("rustle", -6f);
                StartJob("Taking " + The(b), TakeTime, () =>
                {
                    if (!b || b.empty)
                        return;                     // somebody else was quicker
                    wants.Enqueue((b, null, 0, null));
                    Net.Send(new Msg("take whole").Put(b.id), Net.Host1);
                });
                return;
            }
            if (b.empty)
            {
                LookIn(b);
                return;
            }
            Sfx.Play("rustle", -6f);
            StartJob("Searching", SearchTime, () =>
            {
                if (b)
                    LookIn(b);
            });
        }

        void LookIn(LootBox b)
        {
            Open(() =>
            {
                lookingIn = b;
                Board.OpenBag(b);
            });
            Net.Send(new Msg("look").Put(b.id), Net.Host1);
        }

        void ListenForLoot()
        {
            LootBox Box(Msg m) => boxes.TryGetValue(m.Int(), out var b) ? b : null;
            Net.FromHost("new box", (by, m) => ReadBox(m));
            Net.FromHost("inside", (by, m) => ShowInside(Box(m), m));
            Net.FromHost("empty", (by, m) =>
            {
                if (Box(m) is LootBox b)
                    b.empty = m.Bool();
            });
            Net.FromHost("drilling", (by, m) =>
            {
                if (Box(m) is LootBox b)
                    b.Drill(m.Float(), m.Int());
            });
            Net.FromHost("open", (by, m) =>
            {
                if (!(Box(m) is LootBox b) || b.open)
                    return;
                if (!b.TakesC4)
                    Sfx.PlayAt("unlock", b.transform.position, 0f);
                b.Unlock();
            });
            Net.FromHost("got", (by, m) => Got(m.Bool() ? Stack.Read(m) : null));
            // from here on: what the host is asked
            Net.FromAnyone("look", (by, m) => LookedIn(Find(by), Box(m)));
            Net.FromAnyone("take whole", (by, m) => TookWhole(by, Box(m)));
            Net.FromAnyone("use lock", (by, m) => UsedLock(Find(by), Box(m)));
            Net.FromAnyone("want", (by, m) =>
            {
                if (Net.IsHost)
                    HandOver(by, Box(m), m.Byte(), m.Text(), m.Short());
            });
            Net.FromAnyone("give", (by, m) => PutIn(Find(by), Box(m), Stack.Read(m)));
            Net.FromAnyone("drop", (by, m) =>
            {
                var at = m.Vector();
                if (Net.IsHost && Stack.Read(m) is Stack s)
                    DropAt(at, s);
            });
        }

        static bool At(Fighter f, LootBox b) => f != null && b && f.alive && f.Here && Vector3.Distance(f.At, b.transform.position) < Reach;

        /// <summary>Host: a key was turned, or a drill put on.</summary>
        void UsedLock(Fighter f, LootBox b)
        {
            if (!Net.IsHost || !At(f, b) || b.open || b.Drilling)
                return;
            if (!b.IsHatch)                         // nothing is stolen there
                MakeWanted(R(f), "You're wanted for robbery");
            if (!Locks.Drilled(b.needs))
            {
                Tell(new Msg("open").Put(b.id));
                return;
            }
            Tell(new Msg("drilling").Put(b.id).Put(b.TakesFor).Put(f.team));
            b.planter = f;
            if (!b.TakesC4)                         // C4 is quiet until it goes off
                RingAlarm(b.transform.position);
        }

        /// <summary>Host: opens what's drilled through, and sets off the C4.</summary>
        void Drills()
        {
            var through = boxes.Values.Where(b => b.Drilling && Time.time >= b.drilled);
            if (!through.Any())
                return;
            foreach (var b in through.ToArray())            // whoever dies in the blast leaves a new box
            {
                Tell(new Msg("open").Put(b.id));
                if (b.TakesC4)
                    GoesOff(b);
            }
        }

        const float BlastReach = 8f, BlastPower = 190f;     // metres, and the damage right in front of it

        /// <summary>Host: the C4 hurts everybody near it, whoever they're with. Behind a wall you're safe.</summary>
        void GoesOff(LootBox b)
        {
            var from = b.transform.position + (b.IsHatch ? Vector3.up * 0.4f : Vector3.up * BankDoor.ChargeHigh + b.transform.forward * 0.4f);
            var by = b.planter as Raider;
            foreach (var f in fighters.Where(f => f.alive && f.Here && f.shield <= 0f).ToArray())
            {
                var to = f.At + Vector3.up - from;
                var k = 1f - to.magnitude / BlastReach;
                if (k <= 0f || Physics.Linecast(from, from + to, 1 << Layers.World))
                    continue;
                var foe = by != null && by.team != f.team ? by : null;
                if (foe != null)
                    Blame(foe, R(f));
                Harm(foe, R(f), BlastPower * Mathf.Pow(k, 1.2f), from, "c4", false, to.normalized, Limb.None);
            }
            if (!b.IsHatch)                         // no alarm is wired to a hatch, but everybody near hears the blast
                RingAlarm(b.transform.position);
        }

        void LookedIn(Fighter f, LootBox b)
        {
            if (!Net.IsHost || !At(f, b) || !b.open || b.IsDoor)
                return;
            Fill(b);
            if (b.OfCity)
                MakeWanted(R(f), "You're wanted for robbery");
            b.lookers.Add(f.id);
            TellInside(b);
        }

        /// <summary>Host: somebody picked up the thing itself. It may be gone already.</summary>
        void TookWhole(int by, LootBox b)
        {
            if (!Net.IsHost)
                return;
            var f = Find(by);
            if (b && b.TakenWhole && !b.empty && At(f, b))
            {
                Fill(b);
                MakeWanted(R(f), "You're wanted for robbery");
                if (b.stacks.Count > 0)
                {
                    HandOver(by, b, 0, b.stacks[0].id, b.stacks[0].n);
                    return;
                }
            }
            Net.Send(new Msg("got").Put(false), by);
        }

        /// <summary>Decides what's in it, the first time somebody looks.</summary>
        void Fill(LootBox b)
        {
            if (b.rolled)
                return;
            b.rolled = true;
            b.stacks = b.kind == "cash" ? Loot.Cash() : Loot.Roll(b.Table, b.rich);
            if (b.OfCity && (b.kind == "safe" || b.rich))
                RingAlarm(b.transform.position);
        }

        /// <summary>Tells everyone who has it open what's in there now.</summary>
        void TellInside(LootBox b)
        {
            foreach (var id in b.lookers)
                if (Find(id) != null)
                    Net.Send(Stack.PutAll(new Msg("inside").Put(b.id), b.stacks), id);
            var none = b.stacks.Count == 0;
            if (none != b.empty)
                Tell(new Msg("empty").Put(b.id).Put(none));
        }

        void ShowInside(LootBox b, Msg m)
        {
            if (!b)
                return;
            if (!Net.IsHost)
                b.stacks = Stack.ReadAll(m);
            Board.BoxChanged(b);
        }

        /// <summary>
        /// You want n of the stack at i. It goes to that slot of the kit, or wherever there's room (null). If something else is in
        /// that slot, they change places.
        /// </summary>
        public void Take(LootBox b, int i, int n, string where, int slot)
        {
            if (!b || i >= b.stacks.Count || !Inside)
                return;
            var s = b.stacks[i];
            var instead = where != null ? kit.At(where, slot) : null;
            if (instead != null && instead.id == s.id && !s.Alone)
                instead = null;                     // more of the same goes on top of it
            wants.Enqueue((b, where, slot, instead));
            Net.Send(new Msg("want").Put(b.id).Put((byte)i).Put(s.id).Put((ushort)n), Net.Host1);
        }

        /// <summary>Host: nothing if somebody else was quicker.</summary>
        void HandOver(int to, LootBox b, int i, string id, int n)
        {
            var m = new Msg("got");
            if (b && (i >= b.stacks.Count || b.stacks[i].id != id))
                i = b.stacks.FindIndex(s => s.id == id);        // the others moved up when something was taken out
            if (!b || i < 0 || n < 1)
            {
                Net.Send(m.Put(false), to);
                return;
            }
            var have = b.stacks[i];
            var part = have.Copy(Mathf.Min(n, have.n));
            have.n -= part.n;
            if (have.n <= 0)
                b.stacks.RemoveAt(i);
            TellInside(b);
            Net.Send(part.Put(m.Put(true)), to);
        }

        void Got(Stack s)
        {
            var (from, where, slot, instead) = wants.Count > 0 ? wants.Dequeue() : (null, null, 0, null);
            if (s == null)
                return;
            if (how == "")
            {
                // the answer can take a moment: only if what you dropped it on is still there
                if (instead != null && kit.At(where, slot) == instead && kit.Fits(where, s))
                {
                    kit.Put(where, slot, s);        // first, because this also writes down what's left in the gun you give away
                    s = instead;
                }
                else
                {
                    s.n = kit.PutIn(s, where, slot);
                    if (s.n <= 0)
                        return;
                    Board.NoRoom();
                }
            }
            if (from)
                Give(from, s);
            else
                Drop(s);
        }

        public void Give(LootBox b, Stack s) => Net.Send(s.Put(new Msg("give").Put(b.id)), Net.Host1);

        void PutIn(Fighter by, LootBox b, Stack s)
        {
            if (!Net.IsHost || !b || s == null)
                return;
            if (b.stacks.Count >= LootBox.Room)
            {
                DropAt(by != null && by.Here ? by.At : b.Front, s);
                return;
            }
            b.stacks.Add(s);
            TellInside(b);
        }

        /// <summary>On the ground in front of you, in a bag somebody else can find.</summary>
        public void Drop(Stack s) => Net.Send(s.Put(new Msg("drop").Put(player.transform.position + player.transform.forward * 0.7f)), Net.Host1);

        void DropAt(Vector3 at, Stack s)
        {
            foreach (var b in boxes.Values)
                if (b.kind == "bag" && Vector3.Distance(b.transform.position, at) < 2.5f && b.stacks.Count < LootBox.Room)
                {
                    b.stacks.Add(s);
                    TellInside(b);
                    return;
                }
            LeaveBox("bag", at, "", new List<Stack> { s });
        }

        /// <summary>Host: a body or a bag, on the floor under `at`.</summary>
        void LeaveBox(string kind, Vector3 at, string title, List<Stack> stacks)
        {
            if (Physics.Raycast(at + Vector3.up, Vector3.down, out var floor, 80f, 1 << Layers.World))       // from a helicopter's rope it's a long way down
                at = floor.point;
            var b = NewBox(kind, at, Random.value * 360f, false, false, LockKind.None, title);
            b.rolled = true;
            b.stacks = stacks;
            b.empty = stacks.Count == 0;
            Net.Send(PutBox(new Msg("new box"), b));
        }

        LootBox NewBox(string kind, Vector3 at, float yaw, bool rich, bool bare, LockKind needs, string title)
        {
            var id = nextBox++;
            return boxes[id] = LootBox.Make(this, id, kind, at, yaw, rich, bare, needs, title);
        }

        static Msg PutBox(Msg m, LootBox b) => m.Put(b.id).Put(b.kind).Put(b.transform.position).Put(b.transform.eulerAngles.y).Put(b.rich).Put(b.bare).Put((byte)b.needs).Put(b.title);

        LootBox ReadBox(Msg m)
        {
            var id = m.Int();
            var kind = m.Text();
            var b = LootBox.Make(this, id, Loot.Tables.ContainsKey(kind) ? kind : "bag", m.Vector(), m.Float(), m.Bool(), m.Bool(), (LockKind)Mathf.Min(m.Byte(), (int)LockKind.Blast), m.Text());
            return boxes[id] = b;
        }

        // ================================================================= bots
        /// <summary>In the bank, or behind its vault door, and that's still shut.</summary>
        static bool ShutIn(LootBox b) => CityMap.Now && (CityMap.Now.vault is VaultDoor v && v && !v.open && v.Inside(b.transform.position)
            || CityMap.Now.bank is BankDoor d && d && !d.open && d.Inside(b.transform.position));

        /// <summary>One of the nearest containers this squad hasn't been to, or null. Bots carry no keys and no drill.</summary>
        public LootBox NextBox(int team, Vector3 from)
        {
            if (!seenBoxes.TryGetValue(team, out var been))
                seenBoxes[team] = been = new HashSet<int>();
            var near = boxes.Values.Where(b => b.OfCity && b.open && !b.empty && !b.IsDoor && !ShutIn(b) && !been.Contains(b.id)).OrderBy(b => (b.transform.position - from).sqrMagnitude).Take(4).ToList();
            if (near.Count == 0)
                return null;
            var pick = near[Random.Range(0, near.Count)];
            been.Add(pick.id);
            return pick;
        }

        /// <summary>A bot went through this one.</summary>
        public void BotSearched(Raider by, LootBox b)
        {
            MakeWanted(by, "");
            Fill(b);
            for (var n = b.stacks.Count > 0 ? Random.Range(1, b.stacks.Count + 1) : 0; n > 0; n--)
                b.stacks.RemoveAt(b.stacks.Count - 1);
            TellInside(b);
        }

        /// <summary>A new squad comes in: they haven't been anywhere, and nobody is angry with them.</summary>
        void ForgetSquad(int team)
        {
            seenBoxes.Remove(team);
            foreach (var pair in quarrels.Keys.Where(k => k.Item1 == team || k.Item2 == team).ToArray())
                quarrels.Remove(pair);
        }
    }
}
