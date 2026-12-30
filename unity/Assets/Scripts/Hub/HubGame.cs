using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// The Lucky Six motel: a place to meet where nobody can be hurt. Your gun stays put away. Its saloon has tables for poker, blackjack
    /// and roulette, played with your own cash (see the folder Casino), and next to it is a hall with empty counters for people to trade
    /// with later. Built by Editor/HubBuilder.cs. You come in from the door of your home base, and leave at the parking terminal.
    /// </summary>
    public class HubGame : GameBase
    {
        const string Keys = "WASD walk     E use     ESC pause";

        public static HubGame Now { get; private set; }

        Transform screens;
        Text cash;
        SearchDots dots;
        CasinoTable[] tables;

        protected override string[] Zombies => new string[0];
        protected override string OtherScene => "Home";
        protected override string LeaveWords => "Go home";
        protected override void FellOut() => player.StandUp(start.position, start.eulerAngles.y);
        protected override Bounds Walkable => new Bounds(new Vector3(-5, 2, -5), new Vector3(60, 10, 48));
        static Profile Mine => Profile.Me;
        protected override bool AllPixels => true;          // cards and numbers have to be sharp

        /// <summary>A line across the screen.</summary>
        public void Tell(string words) => hud.Big("", words, 5f);

        protected override IEnumerator Load()
        {
            tables = FindObjectsByType<CasinoTable>(FindObjectsInactive.Exclude);
            yield break;
        }

        protected override void SetUp()
        {
            Now = this;
            hud.Help(Keys);
            cash = hud.Words("Cash", 34, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -28), new Vector2(500, 46));
            cash.color = MenuScreen.gold;
            screens = Ui.Canvas("Table screens", 5);
            dots = SearchDots.Make(hud, player);
            var n = 20;
            foreach (var seat in FindObjectsByType<GuestSeat>(FindObjectsInactive.Exclude))
                Guest.Make(n++, seat.transform, Vector3.zero, 0f, new SoldierBody.Chair { seat = seat.seat, edge = seat.edge, away = seat.away, feet = seat.feet });
        }

        protected override void WarmedUp() => PutGunAway();

        /// <summary>You play with your own cash here.</summary>
        protected override void DebugRows(DebugMenu menu) => RaidDebug.Money(menu);

        protected override void Begin()
        {
            player.vitals.god = true;                   // nothing hurts here
            foreach (var t in tables)
                try
                {
                    t.Begin();
                }
                catch (System.Exception e)              // one table that can't start doesn't stop the others
                {
                    Debug.LogException(e);
                }
            if (Mine.news != null)
                hud.Big("", Mine.news, 8f);
            else
                hud.Big("LUCKY SIX", "Nobody can hurt you here", 4f, MenuScreen.gold);
            Mine.news = null;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Now == this)
                Now = null;
        }

        void PutGunAway()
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
            cash.text = Ui.Money(Mine.cash);
            if (paused)
                return;
            var thing = menu ? null : Usable.InReach(player);
            if (!menu)
                dots.Show(thing);
            hud.Prompt(thing ? thing.Prompt(player) : "");
            if (thing && Controls.Use)
                thing.Use(player);
        }

        // ================================================================= at a table
        public void Sit(CasinoTable table)
        {
            if (CasinoTable.Mine)
                return;
            hud.Prompt("");
            OwnBody.Of(player).onFoot = false;
            hud.GetComponent<Canvas>().enabled = false;         // the table has its own
            Menu(true);
            table.Sit(player, screens);
        }

        /// <summary>The button on the table's screen. Escape does the same.</summary>
        public void GetUp() => Menu(false);

        protected override void Menu(bool on)
        {
            if (!on && CasinoTable.Mine)
            {
                CasinoTable.Mine.GetUp();
                OwnBody.Of(player).onFoot = true;
                hud.GetComponent<Canvas>().enabled = true;
            }
            base.Menu(on);
        }

        void LateUpdate()
        {
            if (CasinoTable.Mine)
                CasinoTable.Mine.Look(player.view, Time.deltaTime, !paused);
        }

        protected override void Leaving()
        {
            if (CasinoTable.Mine)
                Menu(false);
            Mine.Save();
        }

        public void GoHome()
        {
            Leaving();
            Loading.Go("Home");
        }
    }
}
