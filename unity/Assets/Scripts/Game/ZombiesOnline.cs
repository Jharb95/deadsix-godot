using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeadSix
{
    /// <summary>
    /// Zombies mode with friends, up to four people. ZombiesGame makes one of these when the game is online.
    ///
    /// The host runs the zombies, the rounds, what drops, what the Mystery Box gives and whose gun is in the Temper Press.
    /// Everybody else sees copies of the zombies (Zombie.Copy) and tells the host what they hit. Your own place, health, guns,
    /// points and perks are kept on your own computer, like when you play alone.
    /// </summary>
    public class ZombiesOnline
    {
        const float StateEvery = 0.05f, ZombiesEvery = 1f / 15f, SettingsEvery = 0.5f;     // seconds
        const float LongestWait = 25f;              // seconds the host waits for a slow computer before the game starts anyway
        const float AllDown = 0.5f;                 // seconds nobody is standing before it's over: somebody may just be getting up
        const int InOne = 40;                       // zombies in one message

        readonly ZombiesGame game;
        readonly Player player;
        readonly Hud hud;
        readonly GunPress[] presses;                // these two in the same order on every computer
        readonly PerkMachine[] machines;
        readonly int[] pressOf;                     // host: whose gun is in it, 0 = nobody's
        readonly HashSet<int> living = new HashSet<int>();      // host: the zombies the others have a copy of
        readonly List<Friend> friends = new List<Friend>();
        float stateIn, zombiesIn, settingsIn, waited, nobodyUp;
        int lastZombie, credit;                     // credit: whose hit is being handled right now, 0 = the host's own
        bool creditKnife, over;
        readonly bool guest = !Net.IsHost;
        string settings = "";

        class Hit
        {
            public float damage;
            public Vector3 at, dir;
            public Limb limb;
        }

        // what you hit this frame, so a shotgun sends one message and not ten
        readonly Dictionary<(int id, bool head, bool knife), Hit> hits = new Dictionary<(int, bool, bool), Hit>();

        /// <summary>Everybody's map is there and the first round is on its way.</summary>
        public bool Going { get; private set; }

        MysteryBox Box => game.Box;

        public ZombiesOnline(ZombiesGame game, Hud hud, GunPress[] presses, PerkMachine[] machines)
        {
            this.game = game;
            this.hud = hud;
            player = game.You;
            this.presses = Sorted(presses);
            this.machines = Sorted(machines);
            pressOf = new int[presses.Length];
            Listen();
            Net.PeopleChanged += WhoIsHere;
            Net.PersonLoaded += CatchUp;
            Net.Left += HostWent;
            Net.Started += Again;
            player.guns.Fired += Fired;
            Watch();
        }

        static T[] Sorted<T>(T[] things) where T : Component =>
            things.OrderBy(t => Mathf.Round(t.transform.position.x * 10f)).ThenBy(t => Mathf.Round(t.transform.position.z * 10f))
                .ThenBy(t => Mathf.Round(t.transform.position.y * 10f)).ToArray();

        public void Close()
        {
            Net.PeopleChanged -= WhoIsHere;
            Net.PersonLoaded -= CatchUp;
            Net.Left -= HostWent;
            Net.Started -= Again;
            Zombie.struck = null;
            Net.StopListening();
            if (guest)
                Tuning.Reset();                     // those were the host's
        }

        // ================================================================= starting and ending
        /// <summary>Your map is there.</summary>
        public void Begin()
        {
            foreach (var p in Net.People.Values)
            {
                if (p.id == Net.MyId)
                    continue;
                var f = Friend.Join(game, p);
                friends.Add(f);
                game.mates.Add(f);
                Prey.All.Add(f);
            }
            game.Rounds.people = friends.Count + 1;
            // next to each other, not inside each other
            var place = Net.People.Keys.ToList().IndexOf(Net.MyId);
            if (place > 0)
                player.move.Teleport(game.PlaceBeside(new Vector3(place == 1 ? 1.4f : place == 2 ? -1.4f : 0f, 0, place == 3 ? -1.4f : 0f)), player.move.yaw);
            if (!Net.IsHost)
                Net.ReportLoaded();
        }

        void Go()
        {
            Going = true;
            hud.Big("", "", 0f);
            if (!Net.IsHost)
                return;
            Net.Send(new Msg("go"));
            SendSettings(true);
        }

        /// <summary>Host: everybody is down.</summary>
        void Over()
        {
            over = true;
            Net.Send(new Msg("over"));
            Net.EndGame();                          // friends can join again, for the next game
            game.End();
        }

        /// <summary>The host starts another game.</summary>
        static void Again(string map, string mode)
        {
            if (MenuScreen.Load(map, mode))
                return;
            Net.Leave();
            Loading.Go("Menu");
        }

        static void HostWent(string why)
        {
            MenuScreen.news = why;
            Loading.Go("Menu");
        }

        void WhoIsHere()
        {
            foreach (var f in friends.ToArray())
            {
                if (Net.People.ContainsKey(f.id))
                    continue;
                friends.Remove(f);
                game.mates.Remove(f);
                Prey.All.Remove(f);
                Object.Destroy(f.gameObject);
                game.Tell($"{f.title} left");
                for (var i = 0; i < presses.Length; i++)
                    if (Net.IsHost && pressOf[i] == f.id)
                        PressEmpty(i, true);
            }
            game.Rounds.people = friends.Count + 1;
        }

        /// <summary>Host: somebody's map took longer than we wanted to wait. This is how things are.</summary>
        void CatchUp(int id)
        {
            if (!Going || over)
                return;
            Net.Send(new Msg("go"), id);
            SendSettings(true);
            Net.Send(new Msg("round").Put(game.Rounds.Now).Put(game.Rounds.Fighting), id);
            Net.Send(new Msg("box at").Put(Box.Place), id);
            foreach (var z in Zombie.All)
            {
                if (!living.Contains(z.id))
                    continue;
                Net.Send(Born(z), id);
                if (z is Boss b && !b.Masked)
                    Net.Send(new Msg("boss").Put(b.id).Put("mask"), id);
            }
            foreach (var p in game.PowerUps.Waiting)
                Net.Send(Lying(p), id);
        }

        // ================================================================= the messages
        void Listen()
        {
            Net.FromHost("go", (by, m) => Go());
            Net.FromHost("over", (by, m) => game.End());
            Net.FromHost("settings", (by, m) => HearSettings(m));
            Net.FromHost("round", (by, m) => game.Rounds.Hear(m.Int(), m.Bool()));
            Net.FromHost("zombie", (by, m) => game.Made(Zombie.Copy(m.Int(), Known(m.Text()), m.Vector(), player, m.Bool(), m.Int(), m.Float())));
            Net.FromHost("zombies", (by, m) =>
            {
                while (m.Left > 0)
                    Zombie.Hear(Find, m);
            });
            Net.FromHost("zombie gone", (by, m) =>
            {
                var z = Find(m.Int());
                if (z)
                    z.Vanish();
            });
            Net.FromHost("fell", (by, m) => Fell(m.Int(), m.Int(), m.Bool(), m.Bool(), m.Vector(), m.Limb()));
            Net.FromHost("boss", (by, m) => (Find(m.Int()) as Boss)?.Act(m.Text()));
            Net.FromHost("rock", (by, m) => BossRock.Throw(m.Vector(), m.Vector()));
            Net.FromHost("bitten", (by, m) => player.TakeDamage(Mathf.Max(0f, m.Float()), m.Vector()));
            Net.FromHost("pushed", (by, m) => player.move.Push(m.Vector()));
            Net.FromHost("drop", (by, m) => game.PowerUps.Drop(m.Int(), KnownDrop(m.Text()), m.Vector(), m.Float()));
            Net.FromHost("drop gone", (by, m) => game.PowerUps.Go(m.Int(), m.Bool()));
            Net.FromHost("box", (by, m) => HearBox(m.Int(), m.Text(), m.Int()));
            Net.FromHost("box no", (by, m) =>
            {
                Box.Refuse();
                player.Earn(m.Int());
            });
            Net.FromHost("box at", (by, m) => Box.MoveTo(m.Int()));
            Net.FromHost("press", (by, m) =>
            {
                var i = m.Int();
                var whose = m.Int();
                Press(i)?.Begin(PvpGame.Known(m.Text()), Level(m.Int()), whose == Net.MyId ? player : null);
            });
            Net.FromHost("press no", (by, m) => Press(m.Int())?.Refuse());

            Net.FromAnyone("me", (by, m) => friends.Find(f => f.id == by)?.Hear(m));
            Net.FromAnyone("shot", (by, m) => friends.Find(f => f.id == by)?.Shoot(PvpGame.Known(m.Text())));
            Net.FromAnyone("get up", (by, m) => game.HelpedUp(player));
            Net.FromAnyone("hit zombie", HearHit);
            Net.FromAnyone("box ask", BoxAsk);
            Net.FromAnyone("box took", (by, m) => Box.Taken());
            Net.FromAnyone("press ask", PressAsk);
            Net.FromAnyone("press empty", (by, m) =>
            {
                var i = m.Int();
                if (Press(i))
                    PressEmpty(i, false);
            });
            Net.FromAnyone("vend", (by, m) =>
            {
                var i = m.Int();
                if (i >= 0 && i < machines.Length)
                    machines[i].Vend();
            });
        }

        static Zombie Find(int id) => Zombie.All.Find(z => z.id == id);

        GunPress Press(int i) => i >= 0 && i < presses.Length ? presses[i] : null;

        static string Known(string kind) => kind == "runner" || kind == "brute" || kind == "boss" ? kind : "walker";

        static string KnownDrop(string kind) => kind == "perk" || Array.IndexOf(Drops.Kinds, kind) >= 0 ? kind : "ammo";

        static int Level(int level) => Mathf.Clamp(level, 1, WeaponData.TopLevel);

        /// <summary>Tell the others about everything that happens here and that they can't see by themselves.</summary>
        void Watch()
        {
            for (var n = 0; n < machines.Length; n++)
            {
                var i = n;
                machines[i].Used += _ => Net.Send(new Msg("vend").Put(i));
            }
            Box.Took += () => Net.Send(new Msg("box took"));
            for (var n = 0; n < presses.Length; n++)
            {
                var i = n;
                presses[i].Emptied += () =>
                {
                    pressOf[i] = 0;
                    Net.Send(new Msg("press empty").Put(i));
                };
                if (Net.IsHost)
                    presses[i].Started += (gun, level) => PressBegins(i, Net.MyId, gun, level);
                else
                    presses[i].ask = (gun, level) => Net.Send(new Msg("press ask").Put(i).Put(gun).Put(level), Net.Host1);
            }
            if (!Net.IsHost)
            {
                game.PowerUps.follow = true;
                Zombie.struck = Struck;
                Box.ask = paid => Net.Send(new Msg("box ask").Put(paid).Put(string.Join(",", BoxLuck.Guns.Where(g => player.guns.Own(g) != null))), Net.Host1);
                return;
            }
            Box.Rolled += (what, paid) => Net.Send(new Msg("box").Put(Net.MyId).Put(what).Put(paid));
            Box.Moved += where => Net.Send(new Msg("box at").Put(where));
            game.Rounds.Started += n => Net.Send(new Msg("round").Put(n).Put(true));
            game.Rounds.Finished += n => Net.Send(new Msg("round").Put(n).Put(false));
            game.PowerUps.Dropped += p => Net.Send(Lying(p));
            game.PowerUps.Went += (p, taken) => Net.Send(new Msg("drop gone").Put(p.id).Put(taken));
        }

        // ================================================================= every frame
        /// <summary>dt: real seconds, also when the host slows the game down for testing.</summary>
        public void Tick(float dt)
        {
            if (!Going)
                Wait(dt);
            SendHits();
            stateIn -= dt;
            if (stateIn <= 0f)
            {
                stateIn = StateEvery;
                var m = new Msg("me");
                Friend.Tell(m, SoldierState.Of(player), game.Life, player.vitals.points);
                Net.Send(m, Net.Everyone, Way.Latest);
            }
            if (!Net.IsHost || !Going)
                return;
            zombiesIn -= dt;
            if (zombiesIn <= 0f)
            {
                zombiesIn = ZombiesEvery;
                SendZombies();
            }
            settingsIn -= dt;
            if (settingsIn <= 0f)
            {
                settingsIn = SettingsEvery;
                SendSettings(false);
            }
            nobodyUp = player.alive || friends.Exists(f => f.Up) ? 0f : nobodyUp + dt;
            if (nobodyUp > AllDown && !over)
                Over();
        }

        void Wait(float dt)
        {
            waited += dt;
            hud.Big("WAITING FOR FRIENDS", "Their maps are still loading", 0.3f);
            if (Net.IsHost && (waited > LongestWait || Net.People.Values.All(p => p.loaded)))
                Go();
        }

        void Fired(Weapon gun) => Net.Send(new Msg("shot").Put(gun.id), Net.Everyone, Way.Fast);

        // ================================================================= zombies
        /// <summary>Host: a new zombie, for everybody.</summary>
        public void Sent(Zombie z)
        {
            z.id = ++lastZombie;
            living.Add(z.id);
            z.Fell += x =>
            {
                living.Remove(x.id);
                Net.Send(new Msg("fell").Put(x.id).Put(credit).Put(x.Last.head).Put(creditKnife).Put(x.Last.dir).Put((byte)x.Last.limb));
            };
            z.Gone += x =>
            {
                if (living.Remove(x.id))
                    Net.Send(new Msg("zombie gone").Put(x.id));
            };
            Net.Send(Born(z));
            if (!(z is Boss boss))
                return;
            boss.Acts += what => Net.Send(new Msg("boss").Put(boss.id).Put(what));
            boss.Threw += (from, to) => Net.Send(new Msg("rock").Put(from).Put(to));
        }

        Msg Born(Zombie z) => new Msg("zombie").Put(z.id).Put(z.Kind).Put(z.Feet).Put(z.Runs).Put(Mathf.Max(game.Rounds.Now, 1)).Put(z.Size);

        void SendZombies()
        {
            Msg m = null;
            var n = 0;
            foreach (var z in Zombie.All)
            {
                if (!living.Contains(z.id))
                    continue;
                z.Put(m ??= new Msg("zombies"));
                if (++n % InOne != 0)
                    continue;
                Net.Send(m, Net.Everyone, Way.Latest);
                m = null;
            }
            if (m != null)
                Net.Send(m, Net.Everyone, Way.Latest);
        }

        /// <summary>You hit a copy of one of the host's zombies.</summary>
        void Struck(Zombie z, float damage, bool head, Vector3 at, Vector3 dir, bool knife, Limb limb)
        {
            var key = (z.id, head, knife);
            if (!hits.TryGetValue(key, out var h))
                hits[key] = h = new Hit { at = at, dir = dir };
            h.damage += damage;
            h.limb = limb == Limb.None ? h.limb : limb;
        }

        void SendHits()
        {
            foreach (var h in hits)
                Net.Send(new Msg("hit zombie").Put(h.Key.id).Put(h.Key.head).Put(h.Key.knife).Put(h.Value.damage).Put(h.Value.at).Put(h.Value.dir).Put((byte)h.Value.limb), Net.Host1);
            hits.Clear();
        }

        void HearHit(int by, Msg m)
        {
            var z = Find(m.Int());
            var head = m.Bool();
            var knife = m.Bool();
            var damage = Mathf.Clamp(m.Float(), 0f, 1e6f);
            if (!Net.IsHost || !z || !z.Alive)
                return;
            (credit, creditKnife) = (by, knife);
            z.TakeHit(damage, head, m.Vector(), m.Vector(), knife, m.Limb());
            (credit, creditKnife) = (0, false);
        }

        void Fell(int id, int by, bool head, bool knife, Vector3 dir, Limb limb)
        {
            var z = Find(id);
            if (z)
                z.Fall(dir, head, limb);
            if (by != Net.MyId)
                return;
            hud.ShowHit(head, true);
            game.Killed(head, knife, Pay.Hit);          // the hit itself has been paid already
        }

        // ================================================================= things you buy and find
        static Msg Lying(PowerUp p) => new Msg("drop").Put(p.id).Put(p.kind).Put(p.transform.position).Put(p.left);

        void BoxAsk(int by, Msg m)
        {
            var paid = Mathf.Clamp(m.Int(), 0, BoxLuck.Cost);
            var has = m.Text().Split(',');
            if (!Net.IsHost)
                return;
            if (!Box.Free)
            {
                Net.Send(new Msg("box no").Put(paid), by);
                return;
            }
            var what = Box.Roll(g => Array.IndexOf(has, g) >= 0);
            Box.Spin(what, null, paid);
            Net.Send(new Msg("box").Put(by).Put(what).Put(paid));
        }

        void HearBox(int by, string what, int paid) => Box.Spin(what, by == Net.MyId ? player : null, paid);

        void PressAsk(int by, Msg m)
        {
            var i = m.Int();
            var gun = PvpGame.Known(m.Text());
            var level = Level(m.Int());
            if (!Net.IsHost || !Press(i))
                return;
            if (!presses[i].Free)
            {
                Net.Send(new Msg("press no").Put(i), by);
                return;
            }
            presses[i].Begin(gun, level, null);
            PressBegins(i, by, gun, level);
        }

        void PressBegins(int i, int whose, string gun, int level)
        {
            pressOf[i] = whose;
            Net.Send(new Msg("press").Put(i).Put(whose).Put(gun).Put(level));
        }

        void PressEmpty(int i, bool tell)
        {
            pressOf[i] = 0;
            presses[i].Empty();
            if (tell)
                Net.Send(new Msg("press empty").Put(i));
        }

        // ================================================================= what the host changed in the debug menu
        void SendSettings(bool always)
        {
            var now = $"{Tuning.AsText()} {Box.free} {game.Counts}";
            if (now == settings && !always)
                return;
            settings = now;
            var m = new Msg("settings").Put(Box.free).Put(game.Counts);
            foreach (var s in Tuning.Sliders)
                m.Put(Tuning.Of(s.id));
            Net.Send(m);
        }

        void HearSettings(Msg m)
        {
            Box.free = m.Bool();
            if (!m.Bool() && game.Counts)
                game.StopCounting();
            foreach (var s in Tuning.Sliders)
                Tuning.Put(s.id, m.Float());
        }
    }
}
