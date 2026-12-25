using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// Zombies mode on your own: rounds, points, buying things, going down and game over. The scene is made by the menu
    /// Dead Six, Build Downtown (Editor/DowntownBuilder.cs); the numbers are in the Rules folder.
    /// </summary>
    public class ZombiesGame : GameBase
    {
        const string Keys = "WASD walk     SHIFT sprint     SPACE jump     C crouch     LEFT CLICK shoot     RIGHT CLICK aim     R reload\n" +
            "E buy or use     V knife     G armor plate     MOUSE WHEEL or Q next gun     ESC pause     F1 debug menu";
        const float KeysStay = 25f;                 // seconds
        const float NearestSpot = 10f, BestSpot = 24f;      // metres from you that zombies come up

        public Transform[] zombieSpots;
        public string place = "downtown";           // best scores are kept for each map

        public Rounds Rounds { get; private set; }
        public PowerUps PowerUps { get; private set; }
        public int Kills { get; private set; }
        public int BestRound { get; private set; }
        public int BestKills { get; private set; }
        public Boss Boss { get; private set; }

        public MysteryBox Box { get; private set; }
        public bool Counts { get; private set; } = true;       // for best scores

        ZombiesHud screen;
        ZombiesDebug debug;
        float gettingUp, playing;
        bool over, brokeRecord;

        protected override string[] Zombies => new[] { "walker", "runner", "brute", "boss" };

        public const float DowntownSize = 84f;      // metres across
        protected override float MapSize => DowntownSize;

        WallBuy[] shops;
        PerkMachine[] machines;
        GunPress[] presses;

        void Mark(Minimap m)
        {
            foreach (var s in shops)
                if (s.Armor)
                    m.Shield(s.transform.position, new Color(0.35f, 0.62f, 0.95f));
                else
                    m.Gun(s.transform.position, new Color(1f, 0.82f, 0.25f));
            foreach (var p in presses)
                m.Upgrade(p.transform.position, new Color(1f, 0.55f, 0.15f));
            foreach (var p in machines)
                m.Icon(p, "Things/icon_" + p.perk, p.transform.position);
            var pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 4f);
            if (Box.Here)
                m.Letter(Box, "?", Box.transform.position, new Color(0.1f, 0.3f, 0.6f, 0.9f * pulse), new Color(0.5f, 0.85f, 1f, pulse));
            foreach (var d in PowerUps.Waiting)
            {
                m.Dot(d.transform.position, new Color(0.2f, 0.9f, 0.15f, 0.45f), 7f + Mathf.Sin(Time.time * 6f), false, 0f);
                m.Dot(d.transform.position, new Color(1f, 0.8f, 0.25f), 4f, false, 0f);
            }
            foreach (var z in Zombie.All)
                if (z.IsBoss && z.Alive)
                    m.Mask(z.Feet);
        }

        protected override void SetUp()
        {
            Rounds = new Rounds(new System.Random());
            PowerUps = new PowerUps(player, Rounds);
            BestRound = PlayerPrefs.GetInt($"best_{place}_round");
            BestKills = PlayerPrefs.GetInt($"best_{place}_kills");
            hud.Help(Keys);
            screen = hud.gameObject.AddComponent<ZombiesHud>();
            screen.Build(hud, player, this);

            Zombie.newSpot = () => Spot(PickSpot());
            Rounds.Send += Send;
            Rounds.Started += RoundStarts;
            Rounds.Finished += n =>
            {
                Sfx.Play("round_end", -4f);
                hud.Big($"ROUND {n} SURVIVED", $"Next round in {Rounds.Break:0} seconds");
            };
            player.Died += GoDown;
            player.GotPerk += id =>
            {
                var perk = Perks.Get(id);
                hud.Big(perk.name, perk.does, 2.5f, Looks.FromHex(perk.color));
            };
            player.guns.Struck += (who, head, killed, first) =>
            {
                if (killed)
                    Killed(head, false);
                else if (first)
                    player.Earn(PowerUps.Earned(Pay.Hit));
            };
            player.guns.left.Cut += (who, killed) =>
            {
                if (killed)
                    Killed(false, true);
                else
                    player.Earn(PowerUps.Earned(Pay.Hit));
            };
            Box = FindFirstObjectByType<MysteryBox>();
            Box.Leaving += () => hud.Big("BYE BYE", "The box is moving somewhere else", 2.5f);
            shops = FindObjectsByType<WallBuy>(FindObjectsInactive.Exclude);
            machines = FindObjectsByType<PerkMachine>(FindObjectsInactive.Exclude);
            presses = FindObjectsByType<GunPress>(FindObjectsInactive.Exclude);
            map.Marking += Mark;
            debug = new ZombiesDebug(this, player, () => Menu(false));
            Sfx.Loop(gameObject, "ambience_wind", -16f);
        }

        protected override List<GameObject> WarmUpThings(Vector3 at)
        {
            var things = new List<GameObject> { BossRock.Make(null).gameObject };
            foreach (var kind in Drops.Kinds)
                things.Add(PowerUp.Make(kind, at, 99f).gameObject);
            things.Add(PowerUp.Make("perk", at, 99f).gameObject);
            Fx.GroundHit(at, 3f);
            Fx.Sparks(at, Vector3.up);
            Fx.PowerBurst(at);
            Fx.Blast(at, 3f, 0.1f);
            return things;
        }

        protected override void WarmedUp()
        {
            player.vitals.points = Pay.AtStart;
            player.guns.endlessReserve = false;
            player.guns.Carry("jericho");
        }

        // ================================================================= every frame
        protected override void Play(float dt)
        {
            if (DebugMenu.Unlock() is string words)
                hud.Say(words);
            if (over)
            {
                if (menu)
                    Menu(false);
                if (Controls.Pressed(Key.R) || Controls.Pressed(Key.Enter))
                    SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }
            if (DebugMenu.KeyPressed)
                Menu(!menu);
            debug.Tick();
            playing += dt;
            if (playing > KeysStay)
                hud.Help("");
            var alive = 0;
            foreach (var z in Zombie.All)
                if (z.Alive)
                    alive++;
            Rounds.Tick(dt, alive);
            PowerUps.Tick(dt);

            var thing = player.alive && !paused ? Usable.InReach(player) : null;
            hud.Prompt(thing ? thing.Prompt(player) : "");
            if (thing && Controls.Use)
                thing.Use(player);

            if (gettingUp <= 0f)
                return;
            gettingUp -= dt;
            var blue = Looks.FromHex(Perks.Get("wind").color);
            hud.Big("SECOND WIND", $"Getting up in {Mathf.CeilToInt(gettingUp)}", 0.3f, blue);
            if (gettingUp > 0f)
                return;
            player.StandUp(Perks.WindHealth);
            player.vitals.safe = Perks.WindSafe;            // the zombies are still standing around you
            Controls.enabled = !paused;
            hud.Big("BACK ON YOUR FEET", "", 1.5f, blue);
        }

        // ================================================================= rounds
        void RoundStarts(int n)
        {
            PowerUps.NewRound();
            Sfx.Play("round_start", -2f);
            var record = Counts && !brokeRecord && n == BestRound + 1 && BestRound > 0;
            brokeRecord |= record;
            SaveBest();
            if (Rounds.IsBossRound(n))
                hud.Big("SOMETHING BIG IS COMING", "You can feel it in the ground", 4f);
            else if (record)
                hud.Big("NEW BEST ROUND", $"Your old best was round {n - 1}");
            else
                hud.Big($"ROUND {n}", "", 2.5f, new Color(0.8f, 0.1f, 0.06f));
        }

        void Send(string kind)
        {
            Make(kind, kind == "boss" ? BossSpot() : Spot(PickSpot()));
        }

        public void Make(string kind, Vector3 at)
        {
            var z = Zombie.Spawn(kind, at, player, Random.value < Rounds.RunChance(Rounds.Now), Mathf.Max(Rounds.Now, 1));
            z.Fell += Fell;
            if (z is Boss boss)
                Boss = boss;
        }

        void Fell(Zombie z)
        {
            if (z.IsBoss)
            {
                player.Earn(PowerUps.Earned(Pay.Boss));
                hud.Big($"{Boss.Name} IS DOWN", "He dropped something", 4f, new Color(1f, 0.75f, 0.3f));
            }
            PowerUps.ZombieDied(z);
        }

        void Killed(bool head, bool knife)
        {
            Kills++;
            player.Earn(PowerUps.Earned(Pay.ForKill(head, knife)));
        }

        // ================================================================= where they come up
        /// <summary>Not close to you, and rather out of your sight.</summary>
        Vector3 PickSpot()
        {
            var best = zombieSpots[Random.Range(0, zombieSpots.Length)].position;
            var score = float.MinValue;
            foreach (var s in zombieSpots)
            {
                var far = Vector3.Distance(s.position, player.transform.position);
                if (far < NearestSpot)
                    continue;
                var now = -Mathf.Abs(far - BestSpot) + Random.value * 14f;
                if (!Physics.Linecast(player.view.transform.position, s.position + Vector3.up * 1.2f, 1 << Layers.World))
                    now -= 12f;
                if (now <= score)
                    continue;
                score = now;
                best = s.position;
            }
            return best;
        }

        /// <summary>A little to the side of it, so they don't all come out of one hole, on ground they can walk on.</summary>
        static Vector3 Spot(Vector3 near)
        {
            for (var i = 0; i < 6; i++)
            {
                var to = near + new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-1.5f, 1.5f));
                if (NavMesh.SamplePosition(to, out var ground, 1.5f, NavMesh.AllAreas) &&
                    !Physics.Linecast(near + Vector3.up * 0.9f, ground.position + Vector3.up * 0.9f, 1 << Layers.World))
                    return ground.position;
            }
            return NavMesh.SamplePosition(near, out var any, 5f, NavMesh.AllAreas) ? any.position : near;
        }

        /// <summary>The Welder breaks out of the ground where you can see him, but never on top of you or under a roof.</summary>
        Vector3 BossSpot()
        {
            var you = player.transform.position;
            var tries = new List<Vector3>();
            foreach (var s in zombieSpots)
                tries.Add(s.position);
            for (var i = 0; i < 16; i++)
                tries.Add(you + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * (12f + 8f * (i % 2)));
            var best = Spot(PickSpot());
            var score = float.MinValue;
            var way = new NavMeshPath();
            NavMesh.SamplePosition(you, out var here, 3f, NavMesh.AllAreas);
            foreach (var t in tries)
            {
                if (!NavMesh.SamplePosition(t, out var there, 2f, NavMesh.AllAreas))
                    continue;
                var far = Vector3.Distance(there.position, you);
                if (far < 8f || !NavMesh.CalculatePath(there.position, here.position, NavMesh.AllAreas, way) || way.status != NavMeshPathStatus.PathComplete)
                    continue;
                var roof = Physics.Raycast(there.position + Vector3.up * 0.5f, Vector3.up, 2.9f, 1 << Layers.World);
                var now = -Mathf.Abs(far - 17f) + Random.value * 5f - (roof ? 40f : 0f);
                if (now <= score)
                    continue;
                score = now;
                best = there.position;
            }
            return best;
        }

        // ================================================================= going down
        void GoDown()
        {
            Controls.enabled = false;
            var wind = player.vitals.LosePerks();
            player.guns.DropExtra();
            hud.Prompt("");
            Sfx.Play("game_over", -6f, wind ? 1.4f : 1f);
            if (wind)
            {
                gettingUp = Perks.WindWait;
                return;
            }
            over = true;
            var record = Counts && brokeRecord;
            SaveBest();
            screen.GameOver(record);
        }

        /// <summary>The debug menu changed something. What you did up to now still counts, the rest of this game doesn't.</summary>
        public void StopCounting()
        {
            SaveBest();
            Counts = false;
        }

        public void Tell(string words) => hud.Say(words);

        protected override void Menu(bool open)
        {
            base.Menu(open);
            debug.Menu.Show(open);
        }

        void SaveBest()
        {
            if (!Counts)
                return;
            BestRound = Mathf.Max(BestRound, Rounds.Now);
            BestKills = Mathf.Max(BestKills, Kills);
            PlayerPrefs.SetInt($"best_{place}_round", BestRound);
            PlayerPrefs.SetInt($"best_{place}_kills", BestKills);
            PlayerPrefs.Save();
        }

        protected override void OnDestroy()
        {
            if (Rounds != null)
                SaveBest();                         // leaving halfway still counts
            Zombie.newSpot = null;
            Zombie.anyHitKills = false;
            Zombie.frozen = false;
            base.OnDestroy();
        }
    }
}
