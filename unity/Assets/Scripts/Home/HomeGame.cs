using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// Your hideout between raids: the stash, somebody to trade with, and the door to the city. What's yours is in Profile. The
    /// room is made by Editor/HomeBuilder.cs. Its workbench is for later: that's where building your own base starts.
    /// </summary>
    public class HomeGame : GameBase
    {
        const string Keys = "WASD walk     E use     TAB stash     ESC close or pause";

        public static HomeGame Now { get; private set; }

        Transform screens, open;
        DoorScreen door;
        Text cash;
        SearchDots dots;
        bool readyToGo;                             // you pressed Go in, so the host's city may take you

        protected override string[] Zombies => new string[0];
        protected override void FellOut() => player.StandUp(start.position, start.eulerAngles.y);       // nobody dies at home

        protected override Bounds Walkable => new Bounds(Vector3.zero, new Vector3(20, 8, 20));
        protected override bool StopsTime => !Net.Online;
        static Profile Mine => Profile.Me;

        protected override void SetUp()
        {
            Now = this;
            hud.Help(Keys);
            cash = hud.Words("Cash", 34, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -28), new Vector2(500, 46));
            cash.color = MenuScreen.gold;
            screens = Ui.Canvas("Home screens", 5);
            dots = SearchDots.Make(hud, player);
        }

        protected override void WarmedUp() => HoldGun();

        protected override void Begin()
        {
            Net.GoAlong = MayGo;
            Net.Started += Go;
            Net.NotYet += HostIsHome;
            Net.Left += Lost;
            Net.Failed += Say;
            Net.Joined += Connected;
            Net.PeopleChanged += ShowGroup;
            Net.CodeReady += ShowGroup;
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
            Net.Failed -= Say;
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
        }

        protected override void Play(float dt)
        {
            cash.text = Ui.Money(Mine.cash);
            if (paused)
                return;
            if (Controls.Pressed(Key.Tab))
            {
                if (menu)
                    Menu(false);
                else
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
                open = BagScreen.Open(screens, Mine.kit, new StashSide()).transform;
            }
            else if (what == HomeSpot.What.Trader)
                open = ShopScreen.Open(screens, () => Menu(false)).transform;
            else
                open = (door = DoorScreen.Open(screens, this, () => Menu(false))).transform;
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
            foreach (Transform t in screens)                // all of them, so a screen that went wrong can't stay either
                Destroy(t.gameObject);
            open = null;
            door = null;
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
        // No screen offers playing with others now: Muzz wants free public lobbies here instead of codes. Until those are there you
        // play with the computer. What's below still works (tools/unity/mini tests it) and is what they can be built on.
        /// <summary>Net asks this when the host's raid starts.</summary>
        bool MayGo(string mode)
        {
            if (mode != "raid" || readyToGo)
                return true;
            Say("The host went into The Trenches. Press Go in at the door when you're ready.");
            return false;
        }

        void HostIsHome() => Say("The host is still at home. You go in together when they do.");
        void Connected() => Say("You're in. Go in whenever you like, or wait for the host.");

        void Lost(string why)
        {
            readyToGo = false;
            Say(why);
            ShowGroup();
        }

        void ShowGroup()
        {
            if (door)
                door.ShowOthers();
        }

        public void GoIn()
        {
            Mine.Arm();
            Mine.Save();
            if (Net.Online)
                Net.TellRole(Mine.role);
            if (!Net.IsHost)
            {
                readyToGo = true;
                Net.AskIn();
            }
            else if (Net.Online)
                Net.StartGame("City", "raid");
            else
                Go("City", "raid");
        }

        void Go(string map, string mode)
        {
            if (!MenuScreen.Load(map, mode))
                Say("That game is something this version doesn't have.");
        }

        public void Host()
        {
            if (Net.Host(Net.MaxRaid))
                ShowGroup();
        }

        public void Join(string code)
        {
            readyToGo = false;
            Say("Connecting...");
            Net.Join(code);
        }

        public void LeaveGroup()
        {
            Net.Leave();
            readyToGo = false;
            ShowGroup();
        }
    }
}
