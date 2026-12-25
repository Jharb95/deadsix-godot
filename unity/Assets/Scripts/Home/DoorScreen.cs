using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>The door to the city: who you want to be, how good the bots are, and friends.</summary>
    public class DoorScreen : MonoBehaviour
    {
        const float Wide = 1180f, Tall = 620f, Half = 550f, Second = Wide - Ui.Edge - Half;

        HomeGame home;
        Transform sheet, friends;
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
            Ui.Words(sheet, "GO TO THE CITY", Ui.Edge, 18, 700, 38, null, true);
            Ui.Button(sheet, "Back", Wide - Ui.Edge - 130, 22, 130, 46, MenuScreen.plain, closed, 20);

            Ui.Words(sheet, "You are", Ui.Edge, 100, 300, 22, MenuScreen.gold);
            Ui.Choose(sheet, new[] { "Robber", "Rival squad", "Cop" }, Ui.Edge, 140, Half, Array.IndexOf(Profile.Roles, me.role), i =>
            {
                me.role = Profile.Roles[i];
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
            pack = Ui.Note(sheet, "", Ui.Edge, 510, 780, 80, 19);
            Ui.Button(sheet, "GO IN", Wide - Ui.Edge - 300, 510, 300, 80, MenuScreen.play, home.GoIn, 34);
            Describe();
            ShowFriends();
        }

        void Describe()
        {
            var me = Profile.Me;
            if (me.role == "cop")
            {
                about.text = $"Up to {RaidGame.MostCops} players can be cops. You get police gear and earn money for arrests. Your own things stay safe at home.";
                pack.text = "You're issued a rifle, a pistol, armor and bandages.";
                return;
            }
            about.text = me.role == "squad" ? "Go in, rob what you can and get out. Friends who pick this are in your squad of three."
                : "The same, but in a squad of your own: against your friends, not with them.";
            var guns = me.kit.worn.Take(2).Where(s => s != null).Select(s => $"{Items.Title(s.id)} with {s.mag + me.kit.Count(Items.AmmoOf[s.id])} rounds").ToArray();
            pack.text = $"You're taking: {(guns.Length > 0 ? string.Join(", ", guns) : "a free pistol")}, worth {Ui.Money(Items.Total(me.kit.Everything))} in all. You lose it if you die.";
        }

        public void ShowFriends()
        {
            if (friends)
                Destroy(friends.gameObject);
            var group = MenuScreen.Box(sheet, Second, 90, Half, 400, new Color(1, 1, 1, 0.03f));
            group.raycastTarget = false;
            friends = group.transform;
            Ui.Words(friends, "Friends", 16, 10, 300, 22, MenuScreen.gold);
            if (!Net.Online)
            {
                var name = MenuScreen.Field(friends, Net.MyName, "Your name", 16, 56, 250, 16);
                name.onEndEdit.AddListener(s => Net.MyName = s);
                Ui.Button(friends, "Open to friends", 280, 56, 254, 50, MenuScreen.blue, home.Host, 20);
                var code = MenuScreen.Field(friends, "", "4KX9P-2M7QD", 16, 122, 250, 40);
                code.onSubmit.AddListener(s => home.Join(s));
                Ui.Button(friends, "Join with this code", 280, 122, 254, 50, MenuScreen.blue, () => home.Join(code.text), 20);
                status = Ui.Note(friends, "Bots take every spot nobody plays, so you can go in by yourself too.", 16, 190, Half - 32, 110, 19);
                return;
            }
            var y = 56f;
            if (Net.IsHost)
            {
                Ui.Words(friends, Net.Code != "" ? Net.Code : "Getting your code...", 16, y, 340, 32, MenuScreen.gold, true);
                if (Net.Code != "")
                    Ui.Button(friends, "Copy", 400, y, 134, 46, MenuScreen.plain, () => GUIUtility.systemCopyBuffer = Net.Code, 20);
                y += 64;
            }
            Ui.Note(friends, "In your group: " + (Net.People.Count == 0 ? "connecting..." : string.Join(", ", Net.People.Values.Select(p => p.name != "" ? p.name : "Player"))), 16, y, Half - 32, 70, 19);
            status = Ui.Note(friends, !Net.IsHost || Net.Code == "" ? "" : Net.FromOutside ? "Friends anywhere can join with this code."
                : $"This code works on your Wi-Fi. For friends elsewhere, forward UDP port {Net.Port} on your router.", 16, y + 80, Half - 32, 110, 19);
            Ui.Button(friends, "Leave the group", 16, 336, 254, 48, MenuScreen.plain, home.LeaveGroup, 20);
        }

        public void Say(string words)
        {
            status.text = words;
            status.color = new Color(0.6f, 0.9f, 1f);
        }
    }
}
