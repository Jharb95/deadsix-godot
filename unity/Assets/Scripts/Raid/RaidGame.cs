using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// Extraction: go into the city with your own gear, take what you can find, and leave at a green smoke exit.
    ///   lose all health  you go down and can only crawl, see RaidGame.Down.cs
    ///   die           everything you carry is gone. Whoever finds your body can take it
    ///   get arrested  the loot is gone, but you keep your guns, armor, backpack and pocket ammo
    ///   get out       all of it is yours (Profile)
    /// Squads of three and up to four cops share the city. Bots fill the spots nobody has taken.
    ///
    /// Who decides what online: your own computer keeps your health, what you carry and whether you made it out. The host runs
    /// the bots, and knows what's in every container, who is wanted, the arrests and the clock.
    ///
    /// RaidGame.Marks.cs: the squad's colors and waypoints.
    /// This file: who's in the city, coming, leaving and dying. RaidGame.Kit.cs: your things and searching. RaidGame.Law.cs: the
    /// police and body cams. RaidGame.Spawn.cs: what the debug menu adds. RaidGame.Whale.cs: an easter egg at the bank.
    /// </summary>
    public partial class RaidGame : PvpGame
    {
        public const int Squad = 3, Squads = 7, Cops = Squads, MostCops = 4;       // the police are the team after the squads
        public const float RaidTime = 1200f;        // seconds
        public const float BodyLies = 45f;          // then only their bag is left
        const int OpenExits = 3;
        const int LooseDrills = 6;                  // lie on tables and workbenches; there are more places for them, so you have to look
        const float HealsAfter = 14f, HealRate = 12f;       // bots patch themselves up
        const float FreshSquad = 30f;               // seconds until a new squad takes the place of one that's gone, and up to 40 more
        static readonly float[] copBack = { 10f, 30f, 45f };        // seconds until a cop is back: the first time, the second, and every time after that
        const float TooLate = 120f;                 // nobody new comes in this close to the end
        const float FarFromExit = 20f;              // metres: an exit next to you is too easy
        const float NewShield = 3f;
        const float FarBots = 70f;                  // metres: bots further away are sent less often
        const string RaidKeys = "WASD walk     SHIFT sprint     C crouch     E search, use     TAB bag     M map     H heal     G armor plate\n" +
            "X hands up     B body cam     R reload     V knife     1 2 guns     F1 debug menu     ESC close or pause";

        static readonly Color[] cloth =
        {
            new Color(0.62f, 0.64f, 0.66f), new Color(0.95f, 0.72f, 0.5f), new Color(0.55f, 0.72f, 0.52f), new Color(1f, 0.95f, 0.82f),
            new Color(0.8f, 0.52f, 0.5f), new Color(0.5f, 0.55f, 0.75f), new Color(0.42f, 0.42f, 0.44f), new Color(0.24f, 0.32f, 0.62f),
        };
        static readonly string[] names =
        {
            "Hudson", "Reyes", "Novak", "Mercer", "Okafor", "Lindqvist", "Tanaka", "Doyle", "Vargas", "Petrov", "Kowalski", "Silva", "Haddad", "Bauer", "Moreau", "Rossi",
            "Nguyen", "Farah", "Jensen", "Castillo", "Weiss", "Kaya", "Dubois", "Marsh", "Quinn", "Sato", "Ibarra", "Holt", "Brandt", "Costa", "Ives", "Larsen",
        };
        static readonly string[] badges = { "Officer Grant", "Officer Bell", "Officer Tran", "Officer Shaw" };
        static readonly string[] copGuns = { "m4", "mp5", "m4", "m870" };

        /// <summary>Which list of loot this scene was built with, see MakeWorld. Editor/CityBuilder.cs fills it in.</summary>
        [HideInInspector] public int lootList;

        public bool cop;
        public Camera View => player ? player.view : null;          // what you look through
        /// <summary>How your raid ended: left, died, arrested, lockdown, shift, lost, quit. "" while you're in it.</summary>
        public string how = "";
        public string byWhom = "";
        public int pay;
        public readonly List<ExitZone> exits = new List<ExitZone>();

        readonly Dictionary<int, List<Vector3>> starts = new Dictionary<int, List<Vector3>>();
        readonly List<Vector3> beats = new List<Vector3>();
        readonly HashSet<int> told = new HashSet<int>();        // clock warnings already given
        string[] mixed;                             // the names in another order every raid
        int nextName, turn;
        float tidyIn, comeBack = float.MaxValue;
        bool wentAway;                              // from the exits, since you came in
        bool quitting;                              // you pressed the key to give up once
        int brought;
        Raider lastHitBy;
        SearchDots dots;
        string lastGun = "knife";
        bool lastHead;
        Limb lastLimb;                          // only while that hit is being dealt with: bleeding out takes nothing off
        Vector3 lastDir = Vector3.forward;

        RaidHud Board => (RaidHud)board;
        Raider Mine => (Raider)Me;
        static Raider R(Fighter f) => (Raider)f;
        /// <summary>You're in the city, on your feet.</summary>
        /// <summary>You're a cop who died, and you'll be back in a moment.</summary>
        bool Waiting => cop && how == "" && Me != null && !Me.alive;
        public bool Inside => Me != null && Me.alive && how == "" && player.alive;
        public Player You => player;
        public Minimap Map => map;

        /// <summary>To everybody, yourself included.</summary>
        static void Tell(Msg m)
        {
            Net.Send(m);
            Net.Send(m, Net.MyId);
        }

        // ================================================================= what's different from PvP
        protected override int Slots => Squads * Squad + MostCops;
        public override int TeamCount => AllTeams;
        protected override int TeamOf(int slot) => slot >= Slots ? extras[slot - Slots] : slot < Cops * Squad ? slot / Squad : Cops;
        public override string LookOf(Fighter f) => "";
        public override string TeamName(int team) => team == Cops ? "the police" : "a squad";
        protected override Fighter NewFighter() => new Raider { backIn = float.MaxValue };
        protected override float MapSize => CityMap.Wide;
        protected override float Edge => 0f;            // the city has its own
        protected override Bounds Walkable => new Bounds(new Vector3(0, 10, 0), new Vector3(CityMap.Wide, 60, 400));
        protected override string OtherScene => "Home";
        protected override bool CanPlay => running && Inside;

        public override Color TeamColor(int team) =>
            Me != null && team == Me.team ? new Color(0.45f, 0.8f, 1f) : team == Cops ? new Color(0.4f, 0.55f, 1f) : new Color(1f, 0.55f, 0.35f);

        protected override string BotName(int slot)
        {
            if (slot < Slots && TeamOf(slot) == Cops)
                return badges[slot - Cops * Squad];
            mixed ??= names.OrderBy(n => Random.value).ToArray();
            var name = mixed[nextName++ % mixed.Length];
            return TeamOf(slot) == Cops ? "Officer " + name : name;
        }

        protected override void PutBot(int slot)
        {
            base.PutBot(slot);
            var f = R(fighters[slot]);
            f.gun = f.team == Cops ? copGuns[slot % copGuns.Length] : f.gun;
            f.armor = f.team == Cops ? 100f : new[] { 0f, 0f, 50f, 100f }[Random.Range(0, 4)];
        }

        protected override Soldier MakeBody(Fighter f, bool foe) =>
            f.bot && Net.IsHost ? Soldier.Make<RaidBot>(f.id, f.name, "", foe, Hidden, 0f) : Soldier.Make<Soldier>(f.id, f.name, "", foe, Hidden, 0f);

        protected override void AddBody(Fighter f)
        {
            base.AddBody(f);
            f.body.lies = BodyLies;
            Dress(f.body, f.team);
            f.body.DrawOn(Layers.People);
            if (f.body is RaidBot b)
                b.raid = this;
            var cuffs = f.body.gameObject.AddComponent<CuffPoint>();
            (cuffs.game, cuffs.who) = (this, R(f));
        }

        protected override void AfterRoster()
        {
            base.AfterRoster();
            foreach (var f in fighters)             // a new list, but the same bodies
                if (f.body && f.body.TryGetComponent<CuffPoint>(out var cuffs))
                    cuffs.who = R(f);
        }

        /// <summary>The plain soldier in cloth of another color: a stand-in until robbers and cops have soldiers of their own.</summary>
        public static void Dress(Soldier s, int team) => Looks.Tint(s.Model.gameObject, cloth[team > Cops ? (team - Cops - 1) % Squads : Mathf.Max(team, 0)], "Head");

        /// <summary>
        /// Everybody this one would shoot at. Cops only care about wanted people, and squads leave cops alone until one of them
        /// is wanted.
        /// </summary>
        public override List<Fighter> EnemiesOf(Fighter who)
        {
            var all = base.EnemiesOf(who);
            if (who.team == Cops)
            {
                all.RemoveAll(f => !R(f).Is(Raider.Wanted));
                // first the ones who still shoot, then whoever is on the ground
                if (all.Exists(f => !Downed(f) && Quarrels(Cops, f.team) && Vector3.Distance(f.At, who.At) < 25f))
                    all.RemoveAll(Downed);
            }
            else if (!fighters.Exists(f => f.team == who.team && R(f).Is(Raider.Wanted)))
                all.RemoveAll(f => f.team == Cops);
            if (who.team != Cops)
                all.RemoveAll(Downed);
            if (unseen)
                all.Remove(Me);
            return all;
        }

        /// <summary>In a raid you have to use your eyes, or a body cam: only your own squad is on the map.</summary>
        protected override void Mark(Minimap m)
        {
            if (Me == null)
                return;
            foreach (var p in CityMap.Now.places)
                m.Place(p, MapIcon(p), p.at);
            foreach (var e in exits)
                m.Dot(e.transform.position, ExitZone.green, 6f, true);
            MarkHatches(m);
            if (callAt is Vector3 call)
                m.Pointer(call, new Color(1f, 0.6f, 0.1f));
            if (route != null)
            {
                var way = route.list[0].at;
                for (var i = 1; i < way.Length; i++)
                    m.Line(way[i - 1], way[i], new Color(1f, 0.35f, 0.2f, 0.25f + 0.75f * i / way.Length));
                for (var i = 1; i < route.list.Count; i++)
                    m.Dot(route.list[i].at[route.list[i].at.Length - 1], new Color(1f, 0.35f, 0.25f), 6f, true);
            }
            foreach (var f in fighters)
                if (f != Me && f.team == Me.team && f.alive && f.body)
                    m.Arrow(f.At, f.body.now.yaw, Downed(f) ? new Color(1f, 0.35f, 0.3f) : MateColor(f));
            foreach (var (who, at) in Marks)
                m.Pin(at, MateColor(who));
            if (MyCar)
                m.Car(MyCar.transform.position, MateColor(Me));
            m.you = MateColor(Me);
        }

        /// <summary>The picture for a place on the map, made by tools/unity/map_icons.py.</summary>
        public static string MapIcon(CityFile.Mark place) => "Raid/map_" + place.name;

        // ================================================================= starting
        protected override IEnumerator Load()
        {
            var city = CityMap.Now ? CityMap.Now : new GameObject("City").AddComponent<CityMap>();
            yield return city.Load();
            if (!start)
                start = new GameObject("Start").transform;
            start.SetPositionAndRotation(city.start.at, Quaternion.Euler(0, city.start.yaw, 0));
            CityMap.Flat(true);                     // for the picture of the map
        }

        protected override void SetUp()
        {
            base.SetUp();
            CityMap.Flat(false);
            hud.Help(RaidKeys);
            player.view.cullingMask &= ~(1 << Layers.Ghosts);
            player.vitals.heals = false;
            player.Died += IDied;
            player.vitals.lastChance = FallDown;
            dots = SearchDots.Make(hud, player);
            Waypoints.Make(hud, this);
            PawnCounter.Make(this, CityMap.Now);
        }

        protected override PvpHud MakeBoard()
        {
            var b = hud.gameObject.AddComponent<RaidHud>();
            b.Build(hud, this);
            return b;
        }

        protected override List<GameObject> WarmUpThings(Vector3 at)
        {
            var things = new List<GameObject>();
            for (var t = 0; t <= Cops; t++)
            {
                var s = Soldier.Make<Soldier>(0, "", "", false, at + Vector3.right * t, 0f);
                s.Arm("m4");
                Dress(s, t);
                things.Add(s.gameObject);
            }
            foreach (var model in new[] { "ammo", "crate", "duffel", "drill", "medical", "register", "safe", "toolbox", "vault_drill", "c4", "hatch" })
                things.Add(Instantiate(Resources.Load<GameObject>("Raid/" + model), at, Quaternion.identity));
            var exit = ExitZone.Make(transform, "", at);
            things.Add(exit.gameObject);
            exit.heli = Helicopter.Make(exit);              // hangs right in view, with its rope out
            exit.heli.Call(Helicopter.RopeDown + 2f, 999f);
            things.Add(exit.heli.gameObject);
            return things;
        }

        protected override void WarmedUp()
        {
            player.guns.endlessReserve = false;
            player.guns.Carry(Kit.FreePistol);
            player.guns.Fired += w => Fired(w.id);
            player.guns.Landed += ShotAtWindow;
            player.guns.TookReserve += (g, n) => kit.Take(Items.AmmoOf[g.stats.id], n);
            player.vitals.alive = false;            // until you're brought in
        }

        protected override void Begin()
        {
            if (!Net.IsHost)
            {
                hud.Big("GOING IN", "", 30f);
                Net.ReportLoaded();
                return;
            }
            skill = Profile.Me.skill;
            for (var i = 0; i < Slots; i++)
            {
                fighters.Add(new Raider());
                PutBot(i);
            }
            Put(Profile.Me.role == "cop" ? Cops * Squad : 0, Net.MyId, Net.MyName, false);
            FindPlaces();
            MakeWorld();
            timeLeft = RaidTime;
            running = true;
            foreach (var f in fighters)
                f.flags = Raider.Away;
            SendRoster();
            foreach (var f in fighters)
                if (!f.bot || f.team != 0 || Me.team != 0 || Profile.Me.mates)
                    BringBack(f);
            foreach (var p in Net.People.Values.ToArray())
                if (p.loaded)
                    PersonArrived(p.id);
        }

        protected override void Listen()
        {
            base.Listen();
            Net.FromHost("world", (by, m) => ReadWorld(m));
            Net.FromHost("got out", (by, m) => GotOut(m.Int()));
            Net.FromHost("wait", (by, m) => board.WaitToReturn(lastHitBy != null ? lastHitBy.name : "", m.Float()));
            Net.FromHost("time up", (by, m) => TimeUp());
            Net.FromHost("no room", (by, m) => NoRoom(m.Text()));
            Net.FromHost("city closed", (by, m) => CityClosed("The host went home, so the raid is over"));
            Net.FromHost("struck", (by, m) => IWasHit(m.Float(), m.Vector(), m.Int(), Known(m.Text()), m.Bool(), m.Vector(), m.Limb()));
            Net.FromAnyone("i fell", (by, m) => HeFell(by, m));
            Net.FromAnyone("im out", (by, m) => SomebodyLeft(by, m.Vector()));
            Net.FromAnyone("bye", (by, m) => SaidBye(by));
            ListenForLoot();
            ListenForLaw();
            ListenForDown();
            Net.FromAnyone("waypoint", HearMark);
            ListenForSpawns();
            ListenForCars();
            ListenForWhale();
            ListenForHeli();
            ListenForGlass();
        }

        // ================================================================= the city: containers and exits (host)
        void MakeWorld()
        {
            var city = CityMap.Now;
            // the scene is built once and may be older than the city: then some things in it have moved, such as the tills that
            // are on counters now, and others are new. What was changed by hand stays as it is
            var spots = FindObjectsByType<LootSpot>(FindObjectsInactive.Exclude).ToList();
            var none = spots.Count == 0;
            var old = !none && lootList < CityFile.LootList;
            if (old)
                spots.RemoveAll(s => city.gone.Any(g => (g.at - s.transform.position).sqrMagnitude < 0.01f && g.name == s.Kind));
            // furniture that was moved or deleted in the editor takes its loot along, unless that was moved by hand
            foreach (var s in spots.ToArray())
            {
                var m = city.loot.FirstOrDefault(m => (m.moved || m.away || m.search >= 0) && m.name == s.Kind && (m.was - s.transform.position).sqrMagnitude < 0.01f);
                if (m.name == null)
                    continue;
                if (m.away)
                    spots.Remove(s);
                else
                    s.transform.SetPositionAndRotation(m.at, Quaternion.Euler(0, m.yaw, 0));
                if (m.search >= 0)
                    s.lootable = m.search == 1;
            }
            var copied = city.loot.Skip(city.loot.Length - city.added);
            var add = (none ? city.loot : old ? city.fresh.Select(i => city.loot[i]).Concat(copied) : copied).Where(m => m.on && !m.away).ToList();
            var forDrills = spots.Count(s => s.lootable && s.holds == LootSpot.Holds.Drill) + add.Count(m => m.name == "drill");
            var skip = Enumerable.Range(0, forDrills).OrderBy(i => Random.value).Skip(LooseDrills).ToHashSet();
            var drills = 0;
            bool Here(string kind) => kind != "drill" || !skip.Contains(drills++);
            foreach (var s in spots)
                if (s.lootable && Here(s.Kind))
                    NewBox(s.Kind, s.Place, s.transform.eulerAngles.y, s.rich, s.Looks, s.needs, s.title);
            foreach (var m in add)
                if (Here(m.name))
                    NewBox(m.name, m.at, m.yaw, m.rich, !Enum.TryParse<LootSpot.Holds>(m.name, true, out var h) || !LootSpot.HasModel(h), Locks.Named(m.needs), "");
            if (city.vault)
                NewBox("vault", city.vault.Place, city.vault.Yaw, false, true, LockKind.Vault, "");
            if (city.bank)
                NewBox("bank", city.bank.Place, city.bank.Yaw, false, true, LockKind.Blast, "");
            MakeHatches();
            foreach (var e in city.exits.OrderBy(e => Random.value).Take(OpenExits))
                exits.Add(ExitZone.Make(transform, e.name, OnGround(e.at)));
            var begins = city.spawns.Select(s => OnGround(s.at)).OrderBy(s => Random.value).ToList();
            bool Far(Vector3 p) => exits.All(e => Vector3.Distance(p, e.transform.position) > FarFromExit);
            begins = Apart(begins.Where(Far)).Concat(begins.Where(p => !Far(p))).ToList();
            for (var t = 0; t < Squads; t++)
                starts[t] = new List<Vector3> { begins[t % begins.Count] };
            starts[Cops] = city.cops.Select(c => OnGround(c.at)).ToList();
            foreach (var b in boxes.Values)
                if (!ShutIn(b) && !b.IsHatch)
                    beats.Add(b.Front);
        }

        /// <summary>The nearest place somebody can stand.</summary>
        static Vector3 OnGround(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 8f, NavMesh.AllAreas) ? hit.position : p;

        /// <summary>The same places in another order: each next one is as far as it gets from those before it.</summary>
        static List<Vector3> Apart(IEnumerable<Vector3> places)
        {
            var left = places.ToList();
            var done = new List<Vector3>();
            while (left.Count > 0)
            {
                var best = done.Count == 0 ? left[0] : left.OrderByDescending(p => done.Min(o => Vector3.Distance(o, p))).First();
                left.Remove(best);
                done.Add(best);
            }
            return done;
        }

        /// <summary>Everything somebody who comes in later has to know.</summary>
        Msg World()
        {
            var m = new Msg("world").Put((ushort)boxes.Count);
            foreach (var b in boxes.Values)
            {
                PutBox(m, b);
                m.Put(b.empty).Put(b.open).Put(b.Drilling ? b.drilled - Time.time : 0f).Put(b.drilledBy);
            }
            m.Put((byte)exits.Count);
            foreach (var e in exits)
                m.Put(e.title).Put(e.transform.position).Put(e.Called).Put(e.Called ? e.heli.since : 0f).Put(e.Called ? e.heli.leaves : 0f);
            PutCars(m);
            PutGlass(m);
            return m;
        }

        void ReadWorld(Msg m)
        {
            foreach (var b in boxes.Values)
                Destroy(b.gameObject);
            boxes.Clear();
            for (var left = (int)m.Short(); left > 0; left--)
            {
                var b = ReadBox(m);
                b.empty = m.Bool();
                if (m.Bool() && !b.open)
                    b.Unlock(true);
                var (drilling, team) = (m.Float(), m.Int());
                if (drilling > 0f)
                    b.Drill(drilling, team);
            }
            foreach (var e in exits)
            {
                if (e.heli)
                    Destroy(e.heli.gameObject);
                Destroy(e.gameObject);
            }
            exits.Clear();
            for (var left = (int)m.Byte(); left > 0; left--)
            {
                exits.Add(ExitZone.Make(transform, m.Text(), m.Vector()));
                var (called, since, leaves) = (m.Bool(), m.Float(), m.Float());
                if (called)
                    HeliComes(exits.Count - 1, since, leaves, false);
            }
            ReadCars(m);
            ReadGlass(m);
        }

        // ================================================================= what bots ask
        /// <summary>Who the rest of a bot squad follows: a person if there is one.</summary>
        public Raider LeaderOf(int team)
        {
            Fighter first = null;
            foreach (var f in fighters)
            {
                if (f.team != team || !f.alive || !f.Here)
                    continue;
                if (!f.bot)
                    return R(f);
                if (first == null || Downed(first))
                    first = f;
            }
            return (Raider)first;
        }

        public ExitZone NearestExit(Vector3 from) => exits.OrderBy(e => Vector3.Distance(from, e.transform.position)).FirstOrDefault();

        /// <summary>Somewhere to run to when there's somebody at `from`.</summary>
        public Vector3 AwayFrom(Vector3 from, Vector3 me)
        {
            var best = me;
            var most = float.MinValue;
            for (var i = 0; i < 12; i++)
            {
                var p = places[Random.Range(0, places.Count)];
                var good = Vector3.Distance(p, from) - Mathf.Abs(Vector3.Distance(p, me) - 30f);
                if (good <= most)
                    continue;
                most = good;
                best = p;
            }
            return best;
        }

        /// <summary>Where a cop on patrol walks to.</summary>
        public Vector3 Beat(Vector3 from) =>
            Enumerable.Range(0, 6).Select(i => beats[Random.Range(0, beats.Count)]).OrderBy(p => Vector3.Distance(p, from)).ElementAt(Random.Range(0, 3));

        // ================================================================= people coming and going (host)
        static string RoleOf(int id) => Net.People.TryGetValue(id, out var p) ? p.role : "squad";
        int People(int team) => fighters.Count(f => !f.bot && f.team == team);
        IEnumerable<Fighter> Crew(int team) => fighters.Where(f => f.team == team);

        protected override void PersonArrived(int id)
        {
            if (boxes.Count == 0 || !Net.People.TryGetValue(id, out var who))
                return;                             // the city is still loading here: they're let in as soon as that's done
            if (Find(id) is Fighter was)
            {
                if (was.alive)
                    return;
                FreeSlot(id);                       // back for another go
            }
            var slot = running && timeLeft > TooLate ? SlotFor(id) : -1;
            if (slot < 0)
            {
                Net.Send(new Msg("no room").Put(running && timeLeft > TooLate ? "The Trenches are full." : "That raid is almost over. Go in with the next one."), id);
                return;
            }
            var team = TeamOf(slot);
            var alone = People(team) == 0;
            Put(slot, id, who.name != "" ? who.name : "Player", false);
            fighters[slot].flags = Raider.Away;
            if (alone && team != Cops)              // a squad of your own: the bots in it make room
                foreach (var f in Crew(team))
                    if (f.bot)
                        TakeOut(f);
            SendRoster();
            Net.Send(World(), id);
            BringBack(fighters[slot]);
            Note($"{fighters[slot].name} came into The Trenches");
        }

        /// <summary>By what they want to be: "squad" (with the host), "rival" or "cop".</summary>
        protected override int SlotFor(int id)
        {
            var role = RoleOf(id);
            var with = Me.team;
            var slot = role == "cop" || role == "squad" && with == Cops ? BotSlot(Cops) : role == "squad" ? BotSlot(with) : -1;
            if (slot >= 0)
                return slot;
            // a squad without people, best of all one that's gone already
            foreach (var t in Enumerable.Range(0, Squads).Where(t => t != with && People(t) == 0).OrderBy(t => Crew(t).Count(f => f.alive)))
                return BotSlot(t);
            return Enumerable.Range(0, Squads).Select(BotSlot).Where(s => s >= 0).DefaultIfEmpty(-1).First();
        }

        /// <summary>People don't take over somebody the debug menu made.</summary>
        protected override int BotSlot(int team)
        {
            var best = -1;
            for (var i = 0; i < Slots && i < fighters.Count; i++)
                if (fighters[i].bot && fighters[i].team == team && (best < 0 || fighters[i].kills < fighters[best].kills))
                    best = i;
            return best;
        }

        /// <summary>Gone without a trace, for bots whose spot is needed.</summary>
        void TakeOut(Fighter f)
        {
            f.alive = false;
            f.flags = Raider.Away;
            f.backIn = float.MaxValue;
            RemoveBody(f);
        }

        void NoRoom(string why)
        {
            Profile.Me.news = why;
            GoHome();
        }

        protected override void PersonWent(int id)
        {
            var f = Find(id);
            if (f == null)
                return;
            FreeSlot(id);
            if (f.alive)
                Note($"{f.name} is gone");
        }

        /// <summary>A person doesn't need their spot any more.</summary>
        void FreeSlot(int id)
        {
            var i = fighters.FindIndex(f => f.id == id);
            if (i < 0)
                return;
            PutBot(i);
            fighters[i].flags = Raider.Away;
            CheckSquad(fighters[i].team);
            SendRoster();
        }

        /// <summary>Somebody whose raid is over goes to their home base. They stay connected.</summary>
        void SaidBye(int id)
        {
            if (!Net.IsHost || id == Net.MyId)
                return;
            Net.Unload(id);
            FreeSlot(id);
        }

        protected override void WantsSwitch(int id) { }

        // ================================================================= coming in
        protected override Vector3 PickPlace(Fighter f)
        {
            Vector3 at;
            var slot = fighters.IndexOf(f);
            if (f.team == Cops)
                at = starts[Cops][(slot - Cops * Squad) % starts[Cops].Count];
            else if (timeLeft > RaidTime - 5f)
                at = starts[f.team][0];
            else if (LeaderOf(f.team) is Raider lead && (!f.bot || R(f).late))
                at = lead.At;                       // later on: with your squad if they've just arrived
            else                                    // otherwise as far from everybody as it gets
                at = Enumerable.Range(0, Squads).Select(t => starts[t][0]).OrderByDescending(p =>
                    fighters.Where(o => o.alive && o.Here).Select(o => Vector3.Distance(o.At, p)).DefaultIfEmpty(999f).Min()).First();
            return OnGround(at + Quaternion.Euler(0, slot % Squad * 360f / Squad, 0) * Vector3.forward * 1.4f);
        }

        protected override void BringBack(Fighter f)
        {
            var at = PickPlace(f);
            PutAt(f, at, at.magnitude > 1f ? Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg : Random.value * 360f);     // towards the middle of the city
        }

        void PutAt(Fighter f, Vector3 at, float yaw)
        {
            f.health = Vitals.Full;
            f.sinceHurt = 99f;
            f.shield = NewShield;
            f.backIn = float.MaxValue;
            f.flags = 0;
            var life = nextLife++;
            Net.Send(new Msg("back").Put(f.id).Put(life).Put(at).Put(yaw).Put(f.gun));
            Back(f.id, life, at, yaw, f.gun);
        }

        protected override void Back(int id, int life, Vector3 at, float yaw, string gun)
        {
            var f = Find(id);
            if (f == null || f == Me && how != "")
                return;
            f.flags = 0;
            MarksFor(f);
            if (f != Me)
            {
                base.Back(id, life, at, yaw, gun);
                return;
            }
            f.life = life;
            f.alive = true;
            GoIn(at, yaw);
        }

        /// <summary>You step into the city with what you packed at home.</summary>
        void GoIn(Vector3 at, float yaw)
        {
            var again = Waiting;
            wentAway = false;
            cop = Me.team == Cops;
            if (!cop)
            {
                Profile.Me.Arm();
                Profile.Me.stats.raids++;
            }
            Wear(cop ? Kit.Police() : Profile.Me.kit);
            Profile.Me.Save(true);
            brought = Items.Total(kit.Everything);
            StopCrawling();
            player.StandUp(at + Vector3.up * 0.1f, yaw);
            if (again)
                hud.Big("BACK ON DUTY", "", 2.5f, new Color(0.55f, 0.75f, 1f));
            else if (cop)
                hud.Big("YOU'RE ON DUTY", "Find wanted people. Press X to order them to stop, then arrest them", 6f, new Color(0.55f, 0.75f, 1f));
            else
                hud.Big("LOOT THE TRENCHES", "Walk into green smoke to call a helicopter, before the time runs out", 6f, MenuScreen.gold);
            if (!cop && Net.PrivateRaid && HomeGame.BorrowRedline)
                Net.Send(new Msg("my car").Put("e30"), Net.Host1);         // a loaner. The Falke you own stays a Falke
            else if (!cop && Profile.Me.Drives is CarKind mine)
                Net.Send(new Msg("my car").Put(mine.id), Net.Host1);        // the host finds a place for it
        }

        // ================================================================= every frame
        protected override void Play(float dt)
        {
            base.Play(dt);
            LegsOnly();
            DebugKeys();
            Drive(dt);
            hud.Help(Riding ? "" : Car.Mine ? Car.Keys : RaidKeys);
            if (Net.IsHost && running)
            {
                RememberRoutes(dt);
                Drills();
                BotsFlyOff();
            }
            var free = Inside && !paused && !menu && job == null && !handsUp && !downed && !Riding;
            var thing = free || downed && Inside && !paused && !menu ? Usable.InReach(player) : null;
            if (downed && !(thing is RopePoint))
                thing = null;                       // hurt as you are, you can still hold on to the rope
            if (free)
                dots.Show(thing);
            hud.Prompt(thing ? thing.Prompt(player) : "");
            if (thing && Controls.Use)
                thing.Use(player);
            if (route != null && (route.left -= dt) <= 0f)
            {
                route = null;
                Board.NewFootage();
            }
            if (Inside)
            {
                UseUp();
                Bleed(dt);
            }
            if (Inside)
            {
                Work(dt);
                if (!paused)
                    Keys();
                WatchExits(dt);
                WatchHatches();
                Warn();
            }
            Tidy(dt);
            Watch();
        }

        void Keys()
        {
            if (Riding || downed && !Controls.Pressed(Key.M))
                return;
            if (Controls.Pressed(Key.Tab))
                Open(Board.Bag ? null : () => Board.OpenBag(null));
            else if (Controls.Pressed(Key.M))
                Open(Board.MapOpen ? null : Board.OpenMap);
            else if (Controls.Pressed(Key.B) && !(Car.Mine && Car.Mine.Drive.Sim))
                Board.ToggleFootage();
            else if (menu)
                return;
            else if (Controls.Pressed(Key.H))
                Heal();
            else if (Controls.Pressed(Key.X))
            {
                if (cop)
                    Shout();
                else
                    PutHandsUp(!handsUp);
            }
        }

        /// <summary>Shows one of the screens instead of whichever was there, or none.</summary>
        void Open(Action show)
        {
            Board.CloseAll();
            HideDebug();
            lookingIn = null;
            if (show != null)
                show();
            Menu(show != null);
        }

        public void CloseMenu() => Menu(false);

        /// <summary>The counter of the pawn shop: what you carry, to sell. The raid goes on behind your back.</summary>
        public void Pawn()
        {
            if (Free && !cop)
                Open(Board.OpenPawn);
        }

        /// <summary>A lottery ticket out of your bag. You can walk on meanwhile.</summary>
        public void Scratch() => Open(Board.OpenTicket);

        protected override bool Shut() => Board.StopFootage();

        protected override void Menu(bool open)
        {
            if (!open && how != "")
                return;                             // the last screen stays until you go home
            if (!open)
            {
                Board.CloseAll();
                HideDebug();
                lookingIn = null;
            }
            base.Menu(open);
            LegsOnly();
        }

        /// <summary>The map and a lottery ticket don't stop you: you walk on meanwhile. The mouse is for what's on the screen.</summary>
        void LegsOnly() => Controls.legsOnly = menu && !paused && (Board.MapOpen || Board.Scratching) && CanPlay;

        void Warn()
        {
            foreach (var s in new[] { 300, 60 })
                if (timeLeft < s && timeLeft > s - 5 && told.Add(s))
                    hud.Big($"{s / 60} MINUTE{(s > 60 ? "S" : "")} LEFT", cop ? "Then your shift is over" : "Then the police lock the city down and arrest everybody", 5f, MenuScreen.gold);
        }

        /// <summary>Host: a person got out. Bots of the squad who are close by come along.</summary>
        void SomebodyLeft(int id, Vector3 at)
        {
            var f = Find(id);
            if (!Net.IsHost || f == null || !f.alive)
                return;
            Gone(f);
            if (f.team == Cops)
                return;
            foreach (var o in Crew(f.team))
                if (o.bot && o.alive && o.body && !IsOnRope(o) && Vector3.Distance(o.At, at) < SquadComes)
                    Gone(o);
        }

        void Gone(Fighter f)
        {
            Tell(new Msg("got out").Put(f.id));
            f.backIn = float.MaxValue;
            CheckSquad(f.team);
        }

        void GotOut(int id)
        {
            var f = Find(id);
            if (f == null)
                return;
            f.alive = false;
            f.flags = Raider.Away;
            if (f != Me && Matters(f))
                board.Line($"{f.name} got out");
            RemoveBody(f);
        }

        /// <summary>Host: when a whole bot squad is gone, another one comes into the city later, all of them together.</summary>
        void CheckSquad(int team)
        {
            if (team > Cops)
                return;                             // spawned by the debug menu: nobody takes their place
            if (team == Cops)
            {
                foreach (var f in Crew(team))
                    if (!Extra(f) && f.bot && !f.alive && f.backIn >= float.MaxValue)
                        f.backIn = copBack[0];          // the spot of a person who went home
                return;
            }
            var all = Crew(team).ToList();
            var gone = all.All(f => f.bot && !f.alive);
            var wait = gone ? FreshSquad + Random.Range(0f, 40f) : float.MaxValue;
            foreach (var f in all)
                if (f.bot && !f.alive)
                    f.backIn = wait;
        }

        protected override void Referee(float dt)
        {
            if (!running)
                return;
            List<int> fresh = null;
            for (var i = 0; i < fighters.Count; i++)
            {
                var f = R(fighters[i]);
                if (f.alive)
                {
                    f.shield -= dt;
                    f.sinceHurt += dt;
                    if (f.bot && Downed(f))
                        BleedBot(f, dt);
                    else if (f.bot && f.sinceHurt > HealsAfter)
                        f.health = Mathf.Min(Vitals.Full, f.health + HealRate * dt);
                    if (f.lastShot > f.shotHeard)
                    {
                        f.shotHeard = f.lastShot;
                        HeardShot(f);
                    }
                    continue;
                }
                if (!f.bot && f.team != Cops || f.backIn >= float.MaxValue)
                    continue;
                f.backIn -= dt;
                if (f.backIn <= 0f && timeLeft > (f.team == Cops ? 0f : TooLate))
                    (fresh ??= new List<int>()).Add(i);
            }
            if (fresh != null)
            {
                foreach (var i in fresh)
                {
                    if (fighters[i].team == Cops)
                    {
                        R(fighters[i]).armor = 100f;        // the same person again, not somebody new
                        continue;
                    }
                    PutBot(i);
                    ForgetSquad(fighters[i].team);
                }
                SendRoster();
                foreach (var i in fresh)
                {
                    R(fighters[i]).late = fighters[i].team != Cops && LeaderOf(fighters[i].team) != null;
                    BringBack(fighters[i]);
                }
            }
            if (timeLeft > 0f)
                return;
            running = false;
            Tell(new Msg("time up"));
        }

        void TimeUp()
        {
            running = false;
            if (how != "" || Me == null || !Me.alive && !Waiting)
                return;
            if (Riding)
            {
                GetAway();                          // you're in the air already
                return;
            }
            Board.PutTicketAway();
            if (!cop)
                seized = kit.Confiscate();
            Finish(cop ? "shift" : "lockdown");
        }

        // ================================================================= getting hurt and dying
        protected override void Fired(string gun)
        {
            base.Fired(gun);
            if (Me != null)
                Me.lastShot = Time.time;
        }

        static string Holding(Fighter f, Player you) => f.you ? you.guns.Current.stats.id : f.body ? f.body.now.gun : f.gun;

        protected override void Deal(Fighter by, Fighter to, float damage, bool head, bool knife, Vector3 dir, Limb limb)
        {
            if (!running || by == null || !to.alive || to.shield > 0f || damage <= 0f || !AreFoes(by, to))
                return;
            Raider a = R(by), b = R(to);
            Blame(a, b);
            Harm(a, b, damage, a.At, knife ? "knife" : Drives(by) ? "car" : Holding(by, player), head, dir, limb);
        }

        /// <summary>Host. a: null when nobody gets the credit, such as for your own C4. from: where it came from.</summary>
        void Harm(Raider a, Raider b, float damage, Vector3 from, string gun, bool head, Vector3 dir, Limb limb)
        {
            b.sinceHurt = 0f;
            if (!b.bot)
            {
                Net.Send(new Msg("struck").Put(damage).Put(from).Put(a != null ? a.id : 0).Put(gun).Put(head).Put(dir).Put((byte)limb), b.id);     // their computer keeps their health, because it knows their armor
                return;
            }
            if (Downed(b))
                damage /= Tough;
            var soaked = Mathf.Min(b.armor, damage);
            b.armor -= soaked;
            b.health = Mathf.Max(0f, b.health - (damage - soaked));
            var bot = b.body as RaidBot;
            if (bot && a != null)
                bot.HurtBy(a);
            if (b.health > 0f)
                return;
            if (CanGoDown(b) && !IsOnRope(b))           // nobody crawls on a rope: they fall
                PutDown(a, b, gun, head);
            else
                Kill(a, b, gun, head, dir, limb, LootOf(b));
        }

        /// <summary>Known() would turn the knife, cars and C4 into a gun.</summary>
        static new string Known(string gun) => gun == "knife" || gun == "car" || gun == "c4" ? gun : PvpGame.Known(gun);

        void IWasHit(float damage, Vector3 from, int by, string gun, bool head, Vector3 dir, Limb limb)
        {
            if (!Inside || Riding && flight.Safe(ride))
                return;
            (lastHitBy, lastGun, lastHead, lastDir, lastLimb) = ((Raider)Find(by), gun, head, dir, limb);
            job = null;
            player.TakeDamage(downed ? damage / Tough : damage, from, lastHitBy);
            lastLimb = Limb.None;
        }

        protected override void FellOut()
        {
            if (!Inside)
                return;
            (lastHitBy, lastGun) = (null, "knife");
            player.SetHealth(0f, 0f);
        }

        void IDied()
        {
            if (how != "" || Me == null || !Me.alive)
                return;
            byWhom = lastHitBy != null ? lastHitBy.name : lastGun == "c4" ? "C4" : "";
            StopRiding();
            if (!cop)
            {
                LeaveEverything();
                Finish("died");
                return;
            }
            (job, route, handsUp) = (null, null, false);
            CloseMenu();
            LeaveEverything();
            Me.alive = false;                       // the host only tells the others
        }

        /// <summary>Tells the host you're dead, and what's in your bag.</summary>
        void LeaveEverything()
        {
            Board.PutTicketAway();
            UseUp();
            Net.Send(Stack.PutAll(new Msg("i fell").Put(lastHitBy != null ? lastHitBy.id : 0).Put(lastGun).Put(lastHead).Put(lastDir).Put((byte)lastLimb), kit.Everything), Net.Host1);
        }

        void HeFell(int id, Msg m)
        {
            var f = Find(id);
            if (!Net.IsHost || f == null || !f.alive)
                return;
            var by = Find(m.Int());
            Kill(by == null ? null : R(by), R(f), Known(m.Text()), m.Bool(), m.Vector(), m.Limb(), Stack.ReadAll(m));
        }

        /// <summary>Host. by: can be null, for somebody who gave up.</summary>
        void Kill(Raider by, Raider to, string gun, bool head, Vector3 dir, Limb limb, List<Stack> had)
        {
            var at = to.At;
            to.deaths++;
            if (by != null)
            {
                by.kills++;
                by.falls = 0;
                if (by.team == Cops && to.Is(Raider.Wanted))
                    Pay(by, PayKill, "Stopped " + to.name);
            }
            Net.Send(new Msg("killed").Put(by != null ? by.id : 0).Put(to.id).Put(gun).Put(head).Put(dir).Put((byte)limb));
            Killed(by != null ? by.id : 0, to.id, gun, head, dir, limb);
            LeaveBox("body", at, to.name, had);
            if (by != null)
                SendFootage(by, to);
            if (to.team == Cops)
            {
                to.backIn = Extra(to) ? float.MaxValue : copBack[Mathf.Min(to.falls++, copBack.Length - 1)];
                if (!to.bot)
                    Net.Send(new Msg("wait").Put(to.backIn), to.id);
            }
            else
                CheckSquad(to.team);
        }

        protected override void Killed(int byId, int id, string gun, bool head, Vector3 dir, Limb limb)
        {
            var by = Find(byId);
            var f = Find(id);
            if (f == null)
                return;
            f.alive = false;
            foreach (var e in exits)                    // whoever dies on the rope lets go of it
                if (e.heli)
                    e.heli.LetGo(id);
            if (by != null && (Matters(f) || Matters(by)))
                board.Kill(by, f, gun, head);
            if (f != Me && f.body)
            {
                Destroy(f.body.GetComponent<CuffPoint>());
                f.body.Fall(dir, head, limb);
                f.body = null;
            }
            if (by != null && by == Me)
            {
                Me.kills = Mathf.Max(Me.kills, Net.IsHost ? 0 : Me.kills + 1);
                hud.ShowHit(head, true);
            }
        }

        /// <summary>News is only shown when it's about your own squad: a list of every kill in the city would give too much away.</summary>
        bool Matters(Fighter f) => Me != null && f.team == Me.team;

        // ================================================================= the end of your raid
        /// <summary>Your raid is over. What you keep is saved right away, before anything can go wrong.</summary>
        public List<Stack> carriedOut;              // what you had on you when you got out, for the last screen
        public int banked;                          // how much of it was cash, which is in your money at home now

        void Finish(string ending)
        {
            if (how != "")
                return;
            Board.PutTicketAway();
            how = ending;
            job = null;
            route = null;
            handsUp = false;
            StopCrawling();
            var found = Items.Total(kit.Everything) - brought;
            if (!Net.IsHost || ending == "lost" || ending == "shift" || ending == "lockdown")
                Me.alive = false;                   // otherwise the host has just been told, and did this
            var home = Profile.Me;
            if (cop)
            {
                pay = how == "quit" ? 0 : pay;
                home.cash += pay;
            }
            else if (how == "left" || how == "lost")
            {
                home.stats.escaped++;
                home.stats.best = Mathf.Max(home.stats.best, found);
                carriedOut = kit.Loot;
                home.cash += banked = kit.Bank();       // bills are money, now that you're out with them
            }
            else if (how == "arrested" || how == "lockdown")
                home.stats.arrested++;
            else
            {
                home.stats.died++;
                Wear(new Kit());
                home.kit = kit;
            }
            home.Save();
            player.vitals.alive = false;
            if (paused)
                Lock(true);
            hud.Big("");
            Board.CloseAll();
            HideDebug();
            Board.ShowResult(found);
            Menu(true);
            Sfx.Play(how == "left" || how == "shift" || how == "lost" ? "round_end" : "game_over", -6f);
        }

        /// <summary>Anybody of flesh and blood still in the city, besides you?</summary>
        public bool OthersInside => Net.IsHost && Net.Online && fighters.Exists(f => !f.bot && f != Me && (f.alive || f.team == Cops && f.backIn < float.MaxValue));

        public void GoHome()
        {
            SayGoodbye();
            Loading.Go("Home");
        }

        void SayGoodbye()
        {
            if (!Net.Online)
                return;
            if (!Net.IsHost)
            {
                Net.Send(new Msg("bye"), Net.Host1);
                return;
            }
            Net.Send(new Msg("city closed"));
            foreach (var p in Net.People.Keys.ToArray())
                Net.Unload(p);
            Net.EndGame();
        }

        /// <summary>There's no city any more. Nobody should lose their things because of that.</summary>
        void CityClosed(string why)
        {
            if (how != "")
            {
                Profile.Me.news = why;
                return;
            }
            byWhom = why;
            if (Me != null && (Me.alive || Waiting))
                Finish(cop ? "shift" : "lost");
            else
                NoRoom(why);
        }

        protected override void HostWent(string why) => CityClosed(why.TrimEnd('.'));

        protected override void PauseRows(PauseMenu rows)
        {
            if (Net.PrivateRaid) rows.JoinCode();
            rows.Note(() => quitting ? $"If you give up, you lose {(cop ? "this shift's pay" : "everything you're carrying, guns and armor too")}. Press the button again to do it."
                : RaidHud.Rules, 84);
        }

        protected override string LeaveWords => quitting ? "Yes, give up" : "Give up and go home";
        protected override bool MayQuit => false;       // or closing the game would be the way to keep your things

        /// <summary>Walking out in the middle of a raid is the same as dying there, so it asks first.</summary>
        protected override bool MayLeave()
        {
            if (!Inside && !Waiting || quitting)
                return true;
            quitting = true;
            Invoke(nameof(StayedAfterAll), 6f);
            return false;
        }

        void StayedAfterAll() => quitting = false;

        protected override void Leaving()
        {
            if (Inside)
            {
                lastHitBy = null;
                LeaveEverything();
                Finish("quit");
            }
            else if (Waiting)
                Finish("quit");
            SayGoodbye();
        }

        // ================================================================= after your own raid: watch the others
        Camera watcher;

        void Watch()
        {
            var who = how == "" || !Net.Online ? null : fighters.Where(f => !f.bot && f.alive && f.body).OrderBy(f => f.team == Me?.team ? 0 : 1).FirstOrDefault();
            if (watcher && who == null)
                Destroy(watcher.gameObject);
            if (who == null)
                return;
            if (!watcher)
            {
                watcher = new GameObject("Watcher").AddComponent<Camera>();
                watcher.CopyFrom(player.view);
                watcher.depth = player.view.depth + 5;
            }
            var head = who.At + Vector3.up * 1.7f;
            var ahead = who.body.transform.forward;
            var back = head - ahead * 2.6f + Vector3.up * 0.4f;
            watcher.transform.position = Physics.Linecast(head, back, out var hit, 1 << Layers.World) ? Vector3.Lerp(hit.point, head, 0.1f) : back;
            watcher.transform.LookAt(head + ahead * 4f);
        }

        // ================================================================= the network, and saving work
        /// <summary>Everybody hears about the bots, but about the ones far away from them five times less often.</summary>
        protected override void SendStates()
        {
            if (!Net.Online || Me == null)
                return;
            if (Me.alive && player.alive)
            {
                var s = SoldierState.Of(player);
                if (handsUp || downed)
                    s.doing = (downed ? Doing.Crawl : Doing.HandsUp) | s.doing & Doing.Sit;
                Net.Send(s.Put(new Msg("state").Put(Me.life)), Net.Everyone, Way.Fast);
            }
            if (!Net.IsHost)
                return;
            turn = (turn + 1) % 5;
            foreach (var p in fighters)
            {
                if (p.bot || p == Me)
                    continue;
                Msg m = null;
                var count = 0;
                foreach (var f in fighters)
                {
                    if (!f.bot || !f.alive || !f.body || p.Here && Mathf.Abs(f.id) % 5 != turn && Vector3.Distance(p.At, f.At) > FarBots)
                        continue;
                    f.body.now.Put((m ??= new Msg("bots")).Put(f.id).Put(f.life));
                    if (++count % 20 != 0)
                        continue;
                    Net.Send(m, p.id, Way.Fast);
                    m = null;
                }
                if (m != null)
                    Net.Send(m, p.id, Way.Fast);
            }
        }

        /// <summary>Soldiers nobody can see aren't drawn or posed: with 24 of them that's a lot of work.</summary>
        void Tidy(float dt)
        {
            tidyIn -= dt;
            if (tidyIn > 0f)
                return;
            tidyIn = 0.2f;
            var eye = watcher ? watcher : player.view;
            var from = eye.transform.position;
            foreach (var f in fighters)
            {
                if (!f.body || !f.body.Alive)
                    continue;
                var to = f.body.Chest - from;
                f.body.Hide(to.magnitude > 12f && Vector3.Angle(eye.transform.forward, to) > 70f || to.magnitude > 260f);
            }
            foreach (var b in boxes.Values)
                b.SeenFrom(from);
        }
    }
}
