using System;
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
    /// PvP: two teams of four (see Teams), first to 40 kills. Bots fill every spot nobody has taken. People can join and leave
    /// whenever they like: they take over a bot's spot, and a bot takes over again when they go.
    ///
    /// Online, everybody moves, aims and decides what they hit on their own computer, and sends that around. The host keeps the
    /// health, the kills and the clock, picks where people come back, and runs the bots. The roster is the full list of who is
    /// playing. It's sent whenever it changes, so somebody who just arrived needs nothing else to catch up.
    ///
    /// Other modes with teams can be built on this one: everything marked virtual is there for them.
    /// </summary>
    public class PvpGame : GameBase
    {
        public const int KillsToWin = 40;
        const float MatchTime = 600f, Respawn = 4f, NextMatch = 12f;        // seconds
        const float Shield = 1.5f;                  // seconds you can't be hurt after coming back, or until you shoot
        const int RandomPlaces = 40;
        const float StateEvery = 0.05f;
        const int BotsInOne = 20;                   // how many bots fit in one message
        const string Sidearm = "jericho";
        const string Keys = "WASD walk     SHIFT sprint     SPACE jump     C crouch     LEFT CLICK shoot     RIGHT CLICK aim     R reload\n" +
            "V knife     MOUSE WHEEL or Q next gun     TAB scores     ESC pause, gun, team";
        const float KeysStay = 25f;
        static readonly string[] botNames = { "Hudson", "Reyes", "Novak", "Mercer", "Okafor", "Lindqvist", "Tanaka", "Doyle" };

        // what you picked in the menu, remembered on this computer
        public static string MyGun
        {
            get => Known(PlayerPrefs.GetString("pvpGun", "m4"));
            set => PlayerPrefs.SetString("pvpGun", value);
        }

        public static int BotSkill
        {
            get => PlayerPrefs.GetInt("pvpBots", 1);
            set => PlayerPrefs.SetInt("pvpBots", value);
        }

        public static string Known(string gun) => Array.Exists(WeaponData.All, w => w.id == gun) ? gun : "m4";

        public readonly List<Fighter> fighters = new List<Fighter>();
        public int[] score;
        public float timeLeft = MatchTime;
        public bool running;                        // false before the first match and while the final score is up
        public int skill = 1;
        public Fighter Me { get; protected set; }

        protected PvpHud board;
        protected Transform[] spots = new Transform[0];             // places on the map that are fine to appear
        protected readonly List<Vector3> places = new List<Vector3>();
        readonly Vector3[] sides = new Vector3[2];  // where each team starts the match
        bool firstWave;
        protected int nextLife = 1;
        float nextMatch, sendIn, played;

        class Struck
        {
            public int life;
            public float damage;
            public bool head, knife;
            public Vector3 dir;
            public Limb limb;
        }

        readonly Dictionary<int, Struck> struck = new Dictionary<int, Struck>();        // what you hit this frame, so a shotgun sends one message and not ten

        // ================================================================= what another mode can change
        protected virtual int Slots => 8;
        public virtual int TeamCount => 2;
        protected virtual int TeamOf(int slot) => slot % 2;
        protected virtual string BotName(int slot) => botNames[slot % botNames.Length];
        public virtual string TeamName(int team) => Teams.All[team].name;
        public virtual Color TeamColor(int team) => Teams.All[team].color;
        /// <summary>Of the name above somebody's head.</summary>
        public virtual Color NameColor(Fighter f) => TeamColor(f.team);
        public virtual string LookOf(Fighter f) => Teams.All[f.team].look;
        protected virtual Fighter NewFighter() => new Fighter();
        protected virtual Soldier MakeBody(Fighter f, bool foe) =>
            f.bot && Net.IsHost ? Soldier.Make<PvpBot>(f.id, f.name, LookOf(f), foe, Hidden, 0f) : Soldier.Make<Soldier>(f.id, f.name, LookOf(f), foe, Hidden, 0f);
        protected virtual void Equip(Fighter f) => player.guns.Carry(f.gun, Sidearm);

        protected static readonly Vector3 Hidden = Vector3.down * 50f;      // out of sight until we hear where they are

        // ================================================================= starting
        protected override string[] Zombies => new string[0];
        protected override bool StopsTime => !Net.Online;
        protected override bool CanPlay => player.alive && running;

        protected override void TakeOver(GameBase from)
        {
            if (from is ZombiesGame z)
                spots = z.zombieSpots;
        }

        const float HeardFor = 1.6f;                // seconds somebody who fired shows on the other team's map
        protected override float MapSize => ZombiesGame.DowntownSize;
        protected override float Edge => ZombiesGame.DowntownEdge;

        /// <summary>What's on the map in the corner: your own team, and the others for a moment when they fire.</summary>
        protected virtual void Mark(Minimap m)
        {
            foreach (var f in fighters)
            {
                if (Me == null || f == Me || !f.body || !f.alive)
                    continue;
                if (f.team == Me.team)
                    m.Arrow(f.At, f.body.now.yaw, new Color(0.35f, 0.75f, 1f));
                else if (Time.time - f.lastShot < HeardFor)
                    m.Dot(f.At, new Color(1f, 0.2f, 0.15f), 5f, true);
            }
        }

        protected override void SetUp()
        {
            if (map)
                map.Marking += Mark;
            score = new int[TeamCount];
            player.guns.ballistics = true;
            hud.Help(Keys);
            board = MakeBoard();
            foreach (var b in FindObjectsByType<WallBuy>(FindObjectsInactive.Exclude))      // there are no points, so nothing is for sale
                b.gameObject.SetActive(false);
            foreach (var b in FindObjectsByType<MysteryBox>(FindObjectsInactive.Exclude))
                b.gameObject.SetActive(false);
            Listen();
            Net.PersonLoaded += PersonArrived;
            Net.PersonLeft += PersonWent;
            Net.Left += HostWent;
            Sfx.Loop(gameObject, "ambience_wind", -16f);
        }

        protected virtual PvpHud MakeBoard()
        {
            var b = hud.gameObject.AddComponent<PvpHud>();
            b.Build(hud, this);
            return b;
        }

        protected override List<GameObject> WarmUpThings(Vector3 at)
        {
            var things = new List<GameObject>();
            for (var t = 0; t < TeamCount; t++)
            {
                var s = Soldier.Make<Soldier>(0, "", LookOf(new Fighter { team = t }), true, at + Vector3.right * t, 0f);
                s.Arm("m4");
                things.Add(s.gameObject);
            }
            return things;
        }

        protected override void WarmedUp()
        {
            player.guns.endlessReserve = false;
            player.guns.Carry(MyGun, Sidearm);
            player.guns.Fired += w => Fired(w.id);
            player.vitals.alive = false;            // until you're brought in
        }

        protected override void Begin()
        {
            hud.Big("GET READY", "", 30f);
            if (!Net.IsHost)
            {
                Net.ReportLoaded();
                return;
            }
            skill = BotSkill;
            for (var i = 0; i < Slots; i++)
                fighters.Add(MakeFighter(i, -1 - i, BotName(i), true));
            Put(0, Net.MyId, Net.MyName, false);
            FindPlaces();
            foreach (var p in Net.People.Values.ToArray())
                if (p.loaded)
                    PersonArrived(p.id);
            StartMatch();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (board == null)
                return;                             // it never started
            Net.PersonLoaded -= PersonArrived;
            Net.PersonLeft -= PersonWent;
            Net.Left -= HostWent;
            Net.StopListening();
        }

        protected virtual void HostWent(string why)
        {
            MenuScreen.news = why;
            Loading.Go("Menu");
        }

        protected override void Leaving() => Net.Leave();

        // ================================================================= the messages
        protected virtual void Listen()
        {
            Net.FromHost("roster", (by, m) => ReadRoster(m));
            Net.FromHost("match on", (by, m) => MatchOn());
            Net.FromHost("match over", (by, m) => MatchOver());
            Net.FromHost("back", (by, m) => Back(m.Int(), m.Int(), m.Vector(), m.Float(), Known(m.Text())));
            Net.FromHost("hurt", (by, m) => Hurt(m.Int(), m.Float(), m.Float(), m.Vector()));
            Net.FromHost("killed", (by, m) => Killed(m.Int(), m.Int(), m.Text(), m.Bool(), m.Vector(), m.Limb()));
            Net.FromHost("line", (by, m) => board.Line(m.Text()));
            Net.FromAnyone("state", (by, m) => Heard(by, by, m));
            Net.FromHost("bots", (by, m) =>
            {
                while (m.Left > 0)
                    Heard(by, m.Int(), m);
            });
            Net.FromAnyone("shot", (by, m) => ShowShot(Find(by), Known(m.Text()), null));
            Net.FromHost("bot shot", (by, m) => ShowShot(Find(m.Int()), Known(m.Text()), m.Vector()));
            Net.FromAnyone("hit", (by, m) => HearHit(by, m));
            Net.FromAnyone("fell out", (by, m) => SomebodyFell(by));
            Net.FromAnyone("switch", (by, m) => WantsSwitch(by));
        }

        public Fighter Find(int id) => fighters.Find(f => f.id == id);

        protected void Note(string words)
        {
            Net.Send(new Msg("line").Put(words));
            board.Line(words);
        }

        // ================================================================= who's playing
        protected Fighter MakeFighter(int slot, int id, string name, bool bot)
        {
            var f = NewFighter();
            f.id = id;
            f.name = name;
            f.bot = bot;
            f.team = TeamOf(slot);
            f.gun = bot ? PvpBot.Guns[Random.Range(0, PvpBot.Guns.Length)] : MyGun;
            return f;
        }

        protected void Put(int slot, int id, string name, bool bot)
        {
            RemoveBody(fighters[slot]);
            var f = fighters[slot] = MakeFighter(slot, id, name, bot);
            if (id == Net.MyId)
                ThisIsMe(f);
        }

        protected virtual void PutBot(int slot) => Put(slot, -1 - slot, BotName(slot), true);

        protected virtual void ThisIsMe(Fighter f)
        {
            Me = f;
            f.you = player;
        }

        protected virtual void RemoveBody(Fighter f)
        {
            if (f.body)
                Destroy(f.body.gameObject);
            f.body = null;
        }

        /// <summary>A bot's spot on this team, or -1 if it's all people. The bot with the fewest kills makes room.</summary>
        protected virtual int BotSlot(int team)
        {
            var best = -1;
            for (var i = 0; i < fighters.Count; i++)
                if (fighters[i].bot && fighters[i].team == team && (best < 0 || fighters[i].kills < fighters[best].kills))
                    best = i;
            return best;
        }

        /// <summary>Host: the spot for somebody new, or -1 if there's none.</summary>
        protected virtual int SlotFor(int id)
        {
            int People(int team) => fighters.Count(f => !f.bot && f.team == team);
            var team = People(0) < People(1) ? 0 : 1;
            var slot = BotSlot(team);
            return slot >= 0 ? slot : BotSlot(1 - team);
        }

        /// <summary>Host: somebody's map has loaded, so they can come in.</summary>
        protected virtual void PersonArrived(int id)
        {
            if (fighters.Count == 0 || Find(id) != null || !Net.People.TryGetValue(id, out var who))
                return;                             // still loading here: they're let in as soon as that's done
            var slot = SlotFor(id);
            if (slot < 0)
                return;
            Put(slot, id, who.name != "" ? who.name : "Player", false);
            SendRoster();
            Note($"{fighters[slot].name} joined {TeamName(fighters[slot].team)}");
        }

        protected virtual void PersonWent(int id)
        {
            var slot = fighters.FindIndex(f => f.id == id);
            if (slot < 0)
                return;
            var who = fighters[slot].name;
            PutBot(slot);
            SendRoster();
            Note($"{who} left. {fighters[slot].name} takes over.");
        }

        /// <summary>You trade places with a bot from the other team, and keep your own kills and deaths.</summary>
        protected virtual void WantsSwitch(int id)
        {
            var f = Find(id);
            if (!Net.IsHost || f == null || f.bot || !running)
                return;
            var from = fighters.IndexOf(f);
            var to = BotSlot(1 - f.team);
            if (to < 0)
                return;
            Put(to, id, f.name, false);
            fighters[to].kills = f.kills;
            fighters[to].deaths = f.deaths;
            PutBot(from);
            SendRoster();
            Note($"{f.name} switched to {TeamName(fighters[to].team)}");
        }

        protected void SendRoster()
        {
            var m = new Msg("roster").Put(running).Put(timeLeft).Put((byte)score.Length);
            foreach (var s in score)
                m.Put(s);
            m.Put((byte)fighters.Count);
            foreach (var f in fighters)
                f.Put(m);
            PutMore(m);
            Net.Send(m);
            AfterRoster();
        }

        /// <summary>For modes that tell everybody more than who is there. Read it back in the same order.</summary>
        protected virtual void PutMore(Msg m) { }
        protected virtual void ReadMore(Msg m) { }

        void ReadRoster(Msg m)
        {
            running = m.Bool();
            timeLeft = m.Float();
            score = new int[m.Byte()];
            for (var i = 0; i < score.Length; i++)
                score[i] = m.Int();
            var before = fighters.ToArray();
            fighters.Clear();
            for (var left = (int)m.Byte(); left > 0; left--)
            {
                var f = NewFighter();
                f.Read(m);
                f.team = Mathf.Min(f.team, TeamCount - 1);
                var old = Array.Find(before, x => x.id == f.id);
                if (old != null && f.alive && old.team == f.team && old.life == f.life)
                {
                    f.body = old.body;
                    old.body = null;
                }
                fighters.Add(f);
                if (f.id == Net.MyId)
                    ThisIsMe(f);
            }
            foreach (var f in before)
                RemoveBody(f);
            ReadMore(m);
            AfterRoster();
        }

        protected virtual void AfterRoster()
        {
            // if you were taken out of your body (switched teams), you wait to come back
            if (Me != null && !Me.alive && player.alive)
                player.vitals.alive = false;
            foreach (var f in fighters)
            {
                if (f.alive && f != Me && !f.body)
                    AddBody(f);
                if (f.body)
                    f.body.Foe = Me == null || AreFoes(f, Me);          // you may have switched teams
            }
            board.Refresh();
        }

        protected virtual void AddBody(Fighter f)
        {
            var s = f.body = MakeBody(f, Me == null || AreFoes(f, Me));
            s.struck = (who, damage, head, knife, dir, limb) => IHit(f, damage, head, knife, dir, limb);
            s.Arm(f.gun);
            if (s is PvpBot b)
            {
                b.game = this;
                b.me = f;
                b.Give(f.gun);
            }
        }

        public virtual bool AreFoes(Fighter a, Fighter b) => a.team != b.team;

        // ================================================================= what bots ask
        readonly List<Fighter> found = new List<Fighter>();

        /// <summary>Everyone this one can shoot right now. The list is used again by the next call.</summary>
        public virtual List<Fighter> EnemiesOf(Fighter who)
        {
            found.Clear();
            foreach (var f in fighters)
                if (f != who && f.alive && f.shield <= 0f && f.Here && AreFoes(who, f))
                    found.Add(f);
            return found;
        }

        /// <summary>Where a bot with nothing to do goes: mostly near an enemy, sometimes anywhere.</summary>
        public virtual Vector3 SomewhereToGo(int team)
        {
            var foes = fighters.FindAll(f => f.team != team && f.alive && f.Here);
            if (foes.Count > 0 && Random.value < 0.65f)
            {
                var near = foes[Random.Range(0, foes.Count)].At + new Vector3(Random.Range(-9f, 9f), 0, Random.Range(-9f, 9f));
                if (NavMesh.SamplePosition(near, out var hit, 6f, NavMesh.AllAreas))
                    return hit.position;
            }
            return places[Random.Range(0, places.Count)];
        }

        // ================================================================= every frame
        protected override void Play(float dt)
        {
            Controls.enabled = !paused && !menu && CanPlay;
            played += dt;
            if (played > KeysStay)
                hud.Help("");
            if (running)
                timeLeft = Mathf.Max(0f, timeLeft - dt);
            if (Net.IsHost)
                Referee(dt);
            SendHits();
            sendIn -= dt;
            if (sendIn > 0f)
                return;
            sendIn = StateEvery;
            SendStates();
        }

        protected virtual void Referee(float dt)
        {
            if (!running)
            {
                nextMatch -= dt;
                if (nextMatch <= 0f)
                    StartMatch();
                return;
            }
            foreach (var f in fighters)
            {
                if (f.alive)
                {
                    f.shield -= dt;
                    f.sinceHurt += dt;
                    if (f.sinceHurt > Vitals.RegenDelay)
                        f.health = Mathf.Min(Vitals.Full, f.health + Vitals.RegenRate * dt);
                    continue;
                }
                f.backIn -= dt;
                if (f.backIn <= 0f)
                    BringBack(f);
            }
            firstWave = false;
            if (timeLeft > 0f && score.Max() < KillsToWin)
                return;
            running = false;
            nextMatch = NextMatch;
            SendRoster();
            Net.Send(new Msg("match over"));
            MatchOver();
        }

        protected virtual void StartMatch()
        {
            score = new int[TeamCount];
            timeLeft = MatchTime;
            running = firstWave = true;
            foreach (var f in fighters)
            {
                RemoveBody(f);
                f.kills = f.deaths = 0;
                f.alive = false;
                f.backIn = 0f;
            }
            SendRoster();
            Net.Send(new Msg("match on"));
            MatchOn();
        }

        protected virtual void MatchOn()
        {
            board.CloseFinal();
            Sfx.Play("round_start", -6f);
        }

        protected virtual void MatchOver()
        {
            hud.Big("");
            board.ShowFinal(NextMatch);
            Sfx.Play("round_end", -4f);
        }

        protected override void PauseRows(PauseMenu rows)
        {
            rows.Pick("Next gun", () => WeaponData.Get(MyGun).name, by =>
            {
                var guns = Array.FindAll(WeaponData.All, w => w.id != Sidearm);
                MyGun = guns[(Array.FindIndex(guns, w => w.id == MyGun) + by + guns.Length) % guns.Length].id;
                PlayerPrefs.Save();
            });
            rows.Button("Switch team", () =>
            {
                Lock(true);
                Net.Send(new Msg("switch"), Net.Host1);
            });
            rows.JoinCode();
        }

        // ================================================================= coming back
        /// <summary>Every place somebody can walk to from the start: the map's own spots, and some picked at random.</summary>
        protected virtual void FindPlaces()
        {
            NavMesh.SamplePosition(start.position, out var home, 3f, NavMesh.AllAreas);
            var maybe = new List<Vector3> { home.position };
            foreach (var s in spots)
                if (s)
                    maybe.Add(s.position);
            var ground = NavMesh.CalculateTriangulation();
            for (var i = 0; i < RandomPlaces && ground.indices.Length > 0; i++)
            {
                var t = Random.Range(0, ground.indices.Length / 3) * 3;
                Vector3 Corner(int c) => ground.vertices[ground.indices[t + c]];
                float a = Random.value, b = Random.value * (1f - a);
                maybe.Add(Corner(0) * a + Corner(1) * b + Corner(2) * (1f - a - b));
            }
            var path = new NavMeshPath();
            foreach (var p in maybe)
                if (NavMesh.SamplePosition(p, out var at, 1f, NavMesh.AllAreas) && NavMesh.CalculatePath(home.position, at.position, NavMesh.AllAreas, path) &&
                    path.status == NavMeshPathStatus.PathComplete)
                    places.Add(at.position);
            if (places.Count == 0)
                places.Add(start.position);
            // the teams start as far from each other as the map allows
            var most = -1f;
            foreach (var a in places)
                foreach (var b in places)
                    if (Vector3.Distance(a, b) > most)
                    {
                        most = Vector3.Distance(a, b);
                        sides[0] = a;
                        sides[1] = b;
                    }
        }

        protected virtual Vector3 PickPlace(Fighter f)
        {
            var best = places[0];
            var bestScore = float.MinValue;
            foreach (var p in places)
            {
                var s = Random.value * 6f;
                var near = 40f;
                foreach (var o in fighters)
                {
                    if (o == f || !o.alive || !o.Here)
                        continue;
                    var far = Vector3.Distance(o.At, p);
                    if (!AreFoes(f, o))
                    {
                        if (far < 1.6f)
                            s -= 60f;               // not inside each other
                    }
                    else if (!firstWave)
                    {
                        near = Mathf.Min(near, far);
                        if (far < 45f && Bot.Clear(o.Chest, p + Vector3.up * 1.3f))
                            s -= 25f;
                    }
                }
                s += firstWave ? -Vector3.Distance(p, sides[f.team % 2]) * 1.5f : near - (near < 12f ? 30f : 0f);
                if (s <= bestScore)
                    continue;
                bestScore = s;
                best = p;
            }
            return best;
        }

        protected virtual void BringBack(Fighter f)
        {
            var at = PickPlace(f);
            var look = (firstWave ? sides[1 - f.team % 2] : start.position) - at;
            look.y = 0f;
            var yaw = look.magnitude > 1f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg : Random.value * 360f;
            f.health = Vitals.Full;
            f.sinceHurt = 99f;
            f.shield = Shield;
            if (f.bot)
                f.gun = PvpBot.Guns[Random.Range(0, PvpBot.Guns.Length)];
            var life = nextLife++;
            Net.Send(new Msg("back").Put(f.id).Put(life).Put(at).Put(yaw).Put(f.gun));
            Back(f.id, life, at, yaw, f.gun);
        }

        protected virtual void Back(int id, int life, Vector3 at, float yaw, string gun)
        {
            var f = Find(id);
            if (f == null)
                return;
            f.life = life;
            f.alive = true;
            f.gun = gun;
            if (f == Me)
            {
                f.gun = MyGun;
                player.guns.Wear(LookOf(f));
                Equip(f);
                player.StandUp(at + Vector3.up * 0.1f, yaw);
                var first = f.deaths == 0;
                hud.Big(first ? TeamName(f.team) : "", first ? $"You're on the {Teams.All[f.team % 2].side} team" : "", 2.5f, TeamColor(f.team));
                return;
            }
            RemoveBody(f);
            AddBody(f);
            f.body.Place(at, yaw);
        }

        // ================================================================= where everyone is
        protected virtual void SendStates()
        {
            if (!Net.Online || Me == null)
                return;
            if (Me.alive && player.alive)
                Net.Send(SoldierState.Of(player).Put(new Msg("state").Put(Me.life)), Net.Everyone, Way.Fast);
            if (!Net.IsHost)
                return;
            Msg m = null;
            var count = 0;
            foreach (var f in fighters)
            {
                if (!f.bot || !f.alive || !f.body)
                    continue;
                m ??= new Msg("bots");
                f.body.now.Put(m.Put(f.id).Put(f.life));
                if (++count % BotsInOne != 0)
                    continue;
                Net.Send(m, Net.Everyone, Way.Fast);
                m = null;
            }
            if (m != null)
                Net.Send(m, Net.Everyone, Way.Fast);
        }

        /// <summary>People speak for themselves, the host speaks for the bots.</summary>
        void Heard(int by, int about, Msg m)
        {
            var life = m.Int();
            var s = SoldierState.Read(m);
            var f = Find(about);
            if (f != null && f.life == life && f.alive && f.body && (by == about || f.bot))
                f.body.Hear(s);
        }

        // ================================================================= shooting
        protected virtual void Fired(string gun)
        {
            if (Me == null)
                return;
            Me.shield = 0f;
            Net.Send(new Msg("shot").Put(gun), Net.Everyone, Way.Fast);
        }

        /// <param name="end">where the bullet went, or null to work it out from where they're looking</param>
        void ShowShot(Fighter f, string gun, Vector3? end)
        {
            if (f == null)
                return;
            f.shield = 0f;
            var s = f.body;
            if (!s)
                return;
            s.ShowShot(gun);
            f.lastShot = Time.time;
            if (end == null)
            {
                var dir = Quaternion.Euler(-s.now.pitch, s.now.yaw, 0) * Vector3.forward;
                end = Physics.Raycast(s.Eye, dir, out var hit, 120f, 1 << Layers.World) ? hit.point : s.Eye + dir * 120f;
            }
            Fx.Tracer(s.Muzzle, end.Value);
        }

        /// <summary>Host only, called by the bots.</summary>
        public void BotShot(PvpBot b, Vector3 end)
        {
            Net.Send(new Msg("bot shot").Put(b.id).Put(b.now.gun).Put(end), Net.Everyone, Way.Fast);
            if (b.me.body)
                Pane.Along(b.me.body.Eye, end);         // windows in the way crack and come down
            ShowShot(b.me, b.now.gun, end);
        }

        public void BotHit(PvpBot b, Fighter who, float damage, bool head, Vector3 at, Vector3 dir, Limb limb)
        {
            if (who != Me)
                Fx.Blood(at, dir, head);
            Deal(b.me, who, damage, head, false, dir, limb);
        }

        /// <summary>One of your bullets hit someone.</summary>
        protected void IHit(Fighter f, float damage, bool head, bool knife, Vector3 dir, Limb limb)
        {
            if (Me == null)
                return;
            if (!struck.TryGetValue(f.id, out var h))
                struck[f.id] = h = new Struck { life = f.life, knife = knife, dir = dir };
            h.damage += damage;
            h.head |= head;
            h.limb = limb == Limb.None ? h.limb : limb;
        }

        void SendHits()
        {
            if (struck.Count == 0)
                return;
            foreach (var h in struck)
                Net.Send(new Msg("hit").Put(h.Key).Put(h.Value.life).Put(h.Value.damage).Put(h.Value.head).Put(h.Value.knife).Put(h.Value.dir).Put((byte)h.Value.limb), Net.Host1);
            struck.Clear();
        }

        void HearHit(int from, Msg m)
        {
            var f = Find(m.Int());
            var life = m.Int();
            var by = Find(from);
            if (Net.IsHost && by != null && f != null && f.life == life)
                Deal(by, f, m.Float(), m.Bool(), m.Bool(), m.Vector(), m.Limb());
        }

        // ================================================================= health and dying (host)
        /// <summary>Somebody in a car can only hurt you with the car.</summary>
        protected bool Drives(Fighter f) => f == Me ? Car.Mine : f.body && f.body.Sits;

        protected virtual bool CanHurt(Fighter by, Fighter to) => AreFoes(by, to);

        protected virtual void Deal(Fighter by, Fighter to, float damage, bool head, bool knife, Vector3 dir, Limb limb)
        {
            if (!running || by == null || !to.alive || to.shield > 0f || damage <= 0f || !CanHurt(by, to))
                return;
            to.health = Mathf.Max(0f, to.health - damage);
            to.sinceHurt = 0f;
            if (!to.bot)
                Net.Send(new Msg("hurt").Put(by.id).Put(damage).Put(to.health).Put(by.At), to.id);
            else if (to.body is PvpBot b)
                b.HurtBy(by);
            if (to.health > 0f)
                return;
            Died(by, to);
            var gun = knife ? "knife" : Drives(by) ? "car" : by == Me ? player.guns.Current.stats.id : by.body ? by.body.now.gun : by.gun;
            Net.Send(new Msg("killed").Put(by.id).Put(to.id).Put(gun).Put(head).Put(dir).Put((byte)limb));
            Killed(by.id, to.id, gun, head, dir, limb);
            SendRoster();
        }

        protected override void FellOut()
        {
            if (Me != null && Me.alive)
                Net.Send(new Msg("fell out"), Net.Host1);
        }

        void SomebodyFell(int id)
        {
            var f = Find(id);
            if (!Net.IsHost || !running || f == null || !f.alive)
                return;
            f.backIn = Respawn;
            f.deaths++;
            Net.Send(new Msg("killed").Put(id).Put(id).Put("").Put(false).Put(Vector3.down).Put((byte)Limb.None));
            Killed(id, id, "", false, Vector3.down, Limb.None);
            SendRoster();
        }

        /// <summary>Host: keeps the score.</summary>
        protected virtual void Died(Fighter by, Fighter to)
        {
            to.backIn = Respawn;
            by.kills++;
            to.deaths++;
            score[by.team]++;
        }

        /// <param name="left">the health the host says you have now</param>
        protected virtual void Hurt(int by, float damage, float left, Vector3 from)
        {
            if (!player.alive)
                return;
            player.vitals.health = left + damage;
            player.TakeDamage(damage, from, Find(by));
        }

        protected virtual void Killed(int byId, int id, string gun, bool head, Vector3 dir, Limb limb)
        {
            var by = Find(byId);
            var f = Find(id);
            if (by == null || f == null)
                return;
            f.alive = false;
            if (by == f)
                board.Line($"{f.name} fell out of the map");
            else
                board.Kill(by, f, gun, head);
            if (f == Me)
            {
                if (player.alive)
                    player.SetHealth(0f, 0f);
                board.WaitToReturn(by == f ? "" : by.name, Respawn);
            }
            else if (f.body)
            {
                f.body.Fall(dir, head, limb);
                f.body = null;
            }
            if (by == Me && by != f)
                hud.ShowHit(head, true);
        }
    }
}
