using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>The door to The Trenches: who you want to be, and how good the bots are. Or to the motel.</summary>
    public class DoorScreen : MonoBehaviour
    {
        const float Wide = 1180f, Tall = 740f, Half = 550f, Second = Wide - Ui.Edge - Half;

        HomeGame home;
        Transform sheet, others;
        Text about, pack, status;

        public static DoorScreen Open(Transform canvas, HomeGame home, Action closed)
        {
            var d = Ui.Dim(canvas, 0.45f).gameObject.AddComponent<DoorScreen>();
            d.home = home;
            d.Build(closed);
            return d;
        }

        void Build(Action closed)
        {
            var me = Profile.Me;
            sheet = Ui.Sheet(transform, Wide, Tall);
            Ui.Words(sheet, "GO TO THE TRENCHES", Ui.Edge, 18, 700, 38, null, true);
            Ui.Button(sheet, "Back", Wide - Ui.Edge - 130, 22, 130, 46, Style.plain, closed, 20);

            Ui.Words(sheet, "You are", Ui.Edge, 100, 300, 22, MenuScreen.gold);
            Ui.Choose(sheet, new[] { "Robber", "Cop" }, Ui.Edge, 140, Half, me.role == "cop" ? 1 : 0, i =>
            {
                me.role = i == 1 ? "cop" : "squad";
                me.Save();
                Describe();
            });
            about = Ui.Note(sheet, "", Ui.Edge, 202, Half, 80, 19);
            Ui.Words(sheet, "Computer players", Ui.Edge, 300, 300, 22, MenuScreen.gold);
            Ui.Choose(sheet, PvpBot.Skills.Select(s => s.name).ToArray(), Ui.Edge, 340, Half, me.skill, i =>
            {
                me.skill = i;
                me.Save();
            });
            Ui.Choose(sheet, new[] { "Bring two squadmates", "Go alone" }, Ui.Edge, 400, Half, me.mates ? 0 : 1, i =>
            {
                me.mates = i == 0;
                me.Save();
            });
            Ui.Words(sheet, "Your car", Ui.Edge, 480, 300, 22, MenuScreen.gold);
            var cars = me.cars.Select(CarKind.Get).ToArray();
            if (cars.Length == 0)
                Ui.Note(sheet, "You don't have one yet. Harbor City Motors in The Trenches sells them.", Ui.Edge, 524, Half, 60, 19);
            else
                Ui.Choose(sheet, cars.Select(c => c.name).Append("On foot").ToArray(), Ui.Edge, 520, Half, me.Drives == null ? cars.Length : Array.IndexOf(cars, me.Drives), i =>
                {
                    me.car = i < cars.Length ? cars[i].id : "";
                    me.Save();
                    Describe();
                });
            pack = Ui.Note(sheet, "", Ui.Edge, 630, 780, 80, 19);
            Ui.Button(sheet, "GO IN", Wide - Ui.Edge - 300, 630, 300, 80, Style.main, home.GoIn, 34);
            Describe();
            ShowOthers();
            var motel = Style.Round(MenuScreen.Box(sheet, Second, 350, Half, 260, new Color(1, 1, 1, 0.03f)));
            motel.raycastTarget = false;
            Ui.Words(motel.transform, "Or go to the Lucky Six motel", 16, 10, Half - 32, 22, MenuScreen.gold);
            Ui.Note(motel.transform, "Nobody can shoot or hurt you there. Play poker, blackjack and roulette with your cash. What you carry stays with you.", 16, 56, Half - 32, 84, 19);
            Ui.Button(motel.transform, "GO TO THE MOTEL", 16, 172, Half - 32, 66, Style.blue, home.GoToMotel, 26);
        }

        void Describe()
        {
            var me = Profile.Me;
            if (me.role == "cop")
            {
                about.text = $"Up to {RaidGame.MostCops} players can be cops. You get police gear and earn money for arrests. Your own things stay safe at home.";
                pack.text = "You're issued a rifle, a pistol, armor and bandages. Cops go on foot.";
                return;
            }
            about.text = "Go in, rob what you can and get out.";
            var guns = me.kit.worn.Take(2).Where(s => s != null).Select(s => $"{Items.Title(s.id)} with {s.mag + me.kit.Count(Items.AmmoOf[s.id])} rounds").ToArray();
            pack.text = $"You're taking: {(guns.Length > 0 ? string.Join(", ", guns) : "a free pistol")}, worth {Ui.Money(Items.Total(me.kit.Everything))} in all. You lose it if you die." + (me.Drives == null ? "" : $" The {me.Drives.name} is always back in your garage afterwards.");
        }

        /// <summary>Who's in there with you. Public lobbies will go here; there are no codes to join with (see HomeGame).</summary>
        public void ShowOthers()
        {
            if (others)
                Destroy(others.gameObject);
            var group = Style.Round(MenuScreen.Box(sheet, Second, 90, Half, 245, new Color(1, 1, 1, 0.03f)));
            group.raycastTarget = false;
            others = group.transform;
            Ui.Words(others, "Who's in there", 16, 10, 300, 22, MenuScreen.gold);
            Ui.Note(others, $"{RaidGame.Squads - 1} other squads of {RaidGame.Squad} and {RaidGame.MostCops} cops. Computer players take every spot for now.", 16, 56, Half - 32, 60, 19);
            status = Ui.Note(others, "Public lobbies that anybody can walk into are coming later.", 16, 130, Half - 32, 110, 19);
        }

        public void Say(string words)
        {
            status.text = words;
            status.color = new Color(0.6f, 0.9f, 1f);
        }
    }
}
