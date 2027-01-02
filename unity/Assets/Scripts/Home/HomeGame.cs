using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// Your hideout between raids: the stash, somebody to trade with, and the door to the city. What's yours is in Profile. The
    /// room is made by Editor/HomeBuilder.cs, and the garage behind its red door by Editor/GarageBuilder.cs. Its workbench is for later: that's where building your own base starts.
    /// </summary>
    public class HomeGame : GameBase
    {
        const string Keys = "WASD walk     E use     TAB stash     ESC close or pause";

        public static HomeGame Now { get; private set; }
        // One private raid only. The garage and equipped car in Profile are untouched.
        public static bool BorrowRedline { get; internal set; }

        /// <summary>The scene has the garage. Editor/GarageBuilder.cs adds it to the ones from before, and looks for this in the file.</summary>
        [HideInInspector] public bool hasGarage;
        /// <summary>And its three doors are the ones with panels and windows, not the plain ones from before.</summary>
        [HideInInspector] public bool panelDoors;
        /// <summary>And they open, onto the test track (Editor/TrackBuilder.cs).</summary>
        [HideInInspector] public bool testTrack;
        /// <summary>And the red door's way through the wall is lined, so you can't look past the shut door.</summary>
        [HideInInspector] public bool linedDoorway;
        /// <summary>And the garage's light comes out of its lamps.</summary>
        [HideInInspector] public bool tubeLights;

        Transform screens, open;
        DoorScreen door;
        Text cash;
        SearchDots dots;
        Garage garage;
        float joinDeadline;
        bool entering;
        string guestRole = "squad";
        internal bool Connecting => joinDeadline > 0;
        internal bool Guest => Net.PrivateRaid && !Net.IsHost && !Connecting;
        internal bool ReadyToGo { get; private set; }
        internal string Role => Guest ? guestRole : Mine.role;
        internal bool Police => Role == "cop" || Guest && Role == "squad" &&
            Net.People.TryGetValue(Net.Host1, out var host) && host.role == "cop";

        protected override string[] Zombies => new string[0];
        protected override void FellOut() => player.StandUp(start.position, start.eulerAngles.y);       // nobody dies at home

        protected override Bounds Walkable => new Bounds(Vector3.zero, new Vector3(20, 8, 20));
        protected override bool StopsTime => !Net.Online;
        static Profile Mine => Profile.Me;

        protected override IEnumerator Load()
        {
            garage = FindAnyObjectByType<Garage>();
            if (garage)
                garage.Park(this);                      // here, so the cars are in the first picture of the reflections
            else
                Debug.LogWarning("The home base has no garage. In Unity: menu Dead Six, Build the garage again.");
            yield break;
        }

        public bool InGarage(Vector3 at) => garage && (garage.Outside(at) || garage.door.Behind(at));

        /// <summary>A line across the screen.</summary>
        public void Tell(string words) => hud.Big("", words, 6f);

        protected override void SetUp()
        {
            Now = this;
            BorrowRedline = false;
            hud.Help(Keys);
            cash = hud.Words("Cash", 34, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -28), new Vector2(500, 46));
            cash.color = MenuScreen.gold;
            screens = Ui.Canvas("Home screens", 5);
            dots = SearchDots.Make(hud, player);
        }

        protected override void WarmedUp() => HoldGun();

        protected override void Begin()
        {
            if (garage)
                garage.Begin(player);                   // all of it was there while everything was shown once
            Net.GoAlong = MayGo;
            Net.Started += Go;
            Net.NotYet += HostIsHome;
            Net.Left += Lost;
            Net.Failed += Lost;
            Net.Joined += Connected;
            Net.PeopleChanged += ShowGroup;
            Net.CodeReady += ShowGroup;
            if (Guest && Net.People.TryGetValue(Net.MyId, out var me))
                guestRole = me.role;
            if (Mine.news != null)
                hud.Big("", Mine.news, 8f);
            else if (Mine.stats.raids == 0)
                Help();
            Mine.news = null;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Now != this)
                return;
            Now = null;
            Net.GoAlong = null;
            Net.Started -= Go;
            Net.NotYet -= HostIsHome;
            Net.Left -= Lost;
            Net.Failed -= Lost;
            Net.Joined -= Connected;
            Net.PeopleChanged -= ShowGroup;
            Net.CodeReady -= ShowGroup;
        }

        /// <summary>The gun you packed is on you, but put away.</summary>
        void HoldGun()
        {
            Mine.Arm();
            player.guns.endlessReserve = false;
            var gun = Mine.kit.worn[0] ?? Mine.kit.worn[1];
            player.guns.Carry(new[] { (gun.id, 0, gun.mag, Mine.kit.Count(Items.AmmoOf[gun.id])) });
            player.guns.stowed = true;
            OwnBody.Of(player).onFoot = true;
            player.gunView.enabled = false;             // your hands are the ones on your body here
        }

        protected override void Play(float dt)
        {
            if (Connecting && Time.realtimeSinceStartup >= joinDeadline)
            {
                Net.Leave();
                Lost("No answer. Check the invite, the host's network and the game version.");
            }
            cash.text = Ui.Money(Mine.cash);
            hud.Help(Car.Mine ? Car.Keys : Keys);
            if (Car.Mine && Mine.Owns(Car.Mine.kind.id) && Car.Mine.kind.id != Mine.car)       // the one you sat in last is the one you take
            {
                Mine.car = Car.Mine.kind.id;
                Mine.Save();
                Tell($"You'll drive the {Car.Mine.kind.name} into The Trenches.");
            }
            if (paused || entering || door && door.Typing)
                return;
            DebugKeys();
            if (Controls.Pressed(Key.Tab))
            {
                if (menu)
                    Menu(false);
                else if (!Car.Mine)
                    Use(HomeSpot.What.Stash);
                return;
            }
            var thing = menu ? null : Usable.InReach(player);
            if (!menu)
                dots.Show(thing);
            hud.Prompt(thing ? thing.Prompt(player) : "");
            if (thing && Controls.Use)
                thing.Use(player);
        }

        // ================================================================= screens
        public void Use(HomeSpot.What what)
        {
            if (what == HomeSpot.What.Workbench)
            {
                hud.Big("", "Keep your scrap, cloth and electronics. You'll build with them here later.", 5f);
                return;
            }
            Close();
            Menu(true);
            if (what == HomeSpot.What.Stash)
            {
                Sfx.Play("rustle", -8f);
                open = BagScreen.Open(screens, Mine.kit, new StashSide(), s => s.scratch = Scratch).transform;
            }
            else if (what == HomeSpot.What.Trader)
                open = ShopScreen.Open(screens, () => Menu(false)).transform;
            else
                open = (door = DoorScreen.Open(screens, this, () => Menu(false))).transform;
        }

        // ================================================================= the debug menu
        DebugMenu debug;

        void DebugKeys()
        {
            if (DebugMenu.Unlock() is string words)
                hud.Say(words);
            if (!DebugMenu.KeyPressed)
                return;
            if (!debug)
            {
                debug = DebugMenu.Create(() => $"{Mine.stash.Count(s => s == null)} free places in your stash", () => { });
                debug.Category("Player");
                DebugTools.You(debug, this, player, false);
                if (garage && !Net.Online) debug.Category("Garage");
                if (garage && !Net.Online) debug.Row(true, ("Test E30 in garage", () => {
                    if (Net.Online || Car.Mine) { Tell("Leave the car or online group first."); return; }
                    Menu(false);
                    garage.TestRedline();
                }));
                RaidDebug.Money(debug);
                RaidDebug.Items(debug, s =>
                {
                    s.n = Mine.Store(s);
                    if (s.n > 0)
                        hud.Say("Your stash is full");
                }, "What you choose here goes in your stash");
                DebugTools.Models(debug, player);
                DebugTools.Graphics(debug);
                DebugTools.Tuning(debug, hud.Say);
                debug.Close("Close  (F1)", () => Menu(false));
            }
            var show = !debug.Open;
            Close();
            Menu(show);
            debug.Show(show);
        }

        ScratchTicket ticket;

        /// <summary>A lottery ticket out of your bag, or out of the stash. What it wins goes back there.</summary>
        void Scratch(bool stash)
        {
            Close();
            ticket = ScratchTicket.Open(screens, () => stash ? Mine.stash.Where(s => s?.id == "ticket").Sum(s => s.n) : Mine.kit.Count("ticket"),
                () => stash ? Kit.Out(Mine.stash, "ticket", 1) == 0 : Mine.kit.Take("ticket", 1) > 0, prize =>
                {
                    var s = new Stack { id = Tickets.Winner, n = 1, mag = prize };
                    if ((stash ? Mine.Store(s) : Mine.kit.Add(s)) > 0 && (stash ? Mine.kit.Add(s) : Mine.Store(s)) > 0)
                        Mine.cash += prize;                 // no room for it anywhere
                }, () => Use(HomeSpot.What.Stash));
            open = ticket.transform;
        }

        void Help()
        {
            Menu(true);
            open = new GameObject("Help", typeof(RectTransform)).transform;
            open.SetParent(screens, false);
            var r = (RectTransform)open;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.sizeDelta = Vector2.zero;
            RaidHud.Help(open, () => Menu(false));
        }

        void Close()
        {
            // Leaving the door to repack should never take you into a raid unexpectedly.
            if (door && !entering)
            {
                ReadyToGo = false;
                if (Connecting)
                {
                    joinDeadline = 0;
                    Net.Leave();
                }
            }
            if (ticket && ticket.PutAway() is var prize && prize > 0)
                hud.Big("", $"Your lottery ticket won {Ui.Money(prize)}", 4f, MenuScreen.gold);
            ticket = null;
            foreach (Transform t in screens)                // all of them, so a screen that went wrong can't stay either
                Destroy(t.gameObject);
            open = null;
            door = null;
            if (debug)
                debug.Show(false);
        }

        protected override void Menu(bool on)
        {
            if (!on)
            {
                Close();
                HoldGun();
                Mine.Save();
            }
            base.Menu(on);
        }

        protected override void PauseRows(PauseMenu rows)
        {
            rows.Button("How it works", () =>
            {
                Lock(true);
                Help();
            });
        }

        protected override void Leaving()
        {
            BorrowRedline = false;
            Mine.Save();
            Net.Leave();
        }

        /// <summary>News, on the door screen if that's open.</summary>
        public void Say(string words)
        {
            if (door)
                door.Say(words);
            else
                hud.Big("", words, 6f);
        }

        // ================================================================= going in, and friends
        // A private group stays together between raids. Each guest opts in again at the door.
        bool MayGo(string mode)
        {
            if (mode != "raid" || !Guest || entering)
                return false;
            if (ReadyToGo)
                return true;
            Say("The host is in The Trenches. Choose READY UP at the door to join.");
            return false;
        }

        void HostIsHome()
        {
            if (ReadyToGo)
                Say("Waiting for the host. Keep the door screen open to enter together.");
        }

        void Connected()
        {
            joinDeadline = 0;
            guestRole = "squad";
            Net.TellRole(guestRole);
            ShowGroup();
        }

        void Lost(string why)
        {
            joinDeadline = 0;
            ReadyToGo = false;
            BorrowRedline = false;
            ShowGroup();
            Say(why);
        }

        void ShowGroup()
        {
            if (Police)
                BorrowRedline = false;
            if (door)
                door.ShowOthers();
        }

        internal void ChooseRole(string role)
        {
            if (Guest)
                guestRole = role;
            else
            {
                Mine.role = role;
                Mine.Save();
            }
            if (Police)
                BorrowRedline = false;
            if (Net.PrivateRaid && !Connecting)
                Net.TellRole(role);
        }

        public void GoIn()
        {
            if (Connecting || entering)
                return;
            if (ReadyToGo)
            {
                ReadyToGo = false;
                ShowGroup();
                return;
            }
            Mine.Arm();
            Mine.Save();
            if (Net.Online)
                Net.TellRole(Role);
            if (!Net.IsHost)
            {
                ReadyToGo = true;
                ShowGroup();
                Net.AskIn();
            }
            else if (Net.Online)
                Net.StartGame("City", "raid");
            else
                Go("City", "raid");
        }

        void Go(string map, string mode)
        {
            // A simultaneous AskIn and StartGame can both deliver the same start.
            if (entering)
                return;
            if (mode != "raid" || map != "City" || !MenuScreen.Load(map, mode))
                Say("That game is something this version doesn't have.");
            else
                entering = true;
        }

        /// <summary>The motel, where nobody shoots.</summary>
        public void GoToMotel()
        {
            if (!Application.CanStreamedLevelBeLoaded("Hub"))
            {
                Say("The motel isn't built yet. In Unity: menu Dead Six, Build the motel again.");
                return;
            }
            BorrowRedline = false;
            Mine.Save();
            Net.Leave();
            Loading.Go("Hub");
        }

        public void Host()
        {
            if (!Net.Online && !Connecting && !entering && Net.HostPrivateRaid())
            {
                Net.TellRole(Mine.role);
                ShowGroup();
            }
        }

        public void Join(string code)
        {
            if (Net.Online || Connecting || entering)
                return;
            ReadyToGo = false;
            joinDeadline = Time.realtimeSinceStartup + 25f;
            if (Net.JoinPrivateRaid(code.Trim()))
                ShowGroup();
            else
                joinDeadline = 0;       // Net.Failed reports the reason
        }

        public void LeaveGroup()
        {
            Net.Leave();
            BorrowRedline = false;
            ReadyToGo = false;
            joinDeadline = 0;
            ShowGroup();
        }
    }
}
