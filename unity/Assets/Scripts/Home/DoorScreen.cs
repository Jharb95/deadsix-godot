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
        Transform sheet, others, options, motel;
        Image enter;
        InputField nameField, invite;
        int page;
        internal bool Typing => (nameField && nameField.isFocused) || (invite && invite.isFocused);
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
            sheet = Ui.Sheet(transform, Wide, Tall);
            Ui.Words(sheet, "GO TO THE TRENCHES", Ui.Edge, 18, 700, 38, null, true);
            Ui.Button(sheet, "Back", Wide - Ui.Edge - 130, 22, 130, 46, Style.plain, closed, 20);

            pack = Ui.Note(sheet, "", Ui.Edge, 630, 780, 80, 19);
            var box = Style.Round(MenuScreen.Box(sheet, Second, 400, Half, 210, new Color(1, 1, 1, 0.03f)));
            box.raycastTarget = false;
            motel = box.transform;
            Ui.Words(motel, "Or go to the Lucky Six motel", 16, 10, Half - 32, 22, MenuScreen.gold);
            Ui.Note(motel, "Nobody can shoot or hurt you there. Play poker, blackjack and roulette with your cash. What you carry stays with you.", 16, 52, Half - 32, 84, 19);
            Ui.Button(motel, "GO TO THE MOTEL", 16, 136, Half - 32, 58, Style.blue, home.GoToMotel, 24);
            ShowOthers();
        }

        void Options()
        {
            var me = Profile.Me;
            var left = MenuScreen.Box(sheet, Ui.Edge, 100, Half, 510, Color.clear);
            left.raycastTarget = false;
            options = left.transform;
            Ui.Words(options, home.Guest ? "Choose a team" : "You are", 0, 0, Half, 22, MenuScreen.gold);
            var roles = home.Guest ? new[] { "Host's squad", "Rival squad", "Cop" } : new[] { "Robber", "Cop" };
            Ui.Choose(options, roles, 0, 40, Half, home.Role == "cop" ? roles.Length - 1 : home.Guest && home.Role == "rival" ? 1 : 0, i =>
            {
                home.ChooseRole(i == roles.Length - 1 ? "cop" : i == 1 ? "rival" : "squad");
                ShowOthers();
            });
            about = Ui.Note(options, "", 0, 102, Half, 80, 19);
            if (home.Guest)
            {
                Ui.Words(options, "Playing together", 0, 200, Half, 22, MenuScreen.gold);
                Ui.Note(options, "The host sets the difficulty. Friends replace computer players. If your team is full, the game finds an open squad.", 0, 244, Half, 100, 19);
            }
            else
            {
                Ui.Words(options, "Computer players", 0, 200, Half, 22, MenuScreen.gold);
                Ui.Choose(options, PvpBot.Skills.Select(s => s.name).ToArray(), 0, 240, Half, me.skill, i =>
                {
                    me.skill = i;
                    me.Save();
                });
                Ui.Choose(options, Net.PrivateRaid ? new[] { "Fill squad with bots", "Friends only" } : new[] { "Bring two squadmates", "Go alone" }, 0, 300, Half, me.mates ? 0 : 1, i =>
                {
                    me.mates = i == 0;
                    me.Save();
                });
            }
            Describe();
            Ui.Words(options, "Your car", 0, 380, Half, 22, MenuScreen.gold);
            if (home.Police)
            {
                Ui.Note(options, "Police go in on foot.", 0, 424, Half, 60, 19);
                return;
            }
            var cars = me.cars.Select(CarKind.Get).ToArray();
            bool loan = Net.PrivateRaid && !home.Connecting;
            if (cars.Length == 0 && !loan)
            {
                Ui.Note(options, "You don't have one yet. Harbor City Motors in The Trenches sells them.", 0, 424, Half, 60, 19);
                return;
            }
            var names = cars.Select(c => c.name).Append("On foot");
            if (loan) names = names.Append("Borrow E30");
            int selected = loan && HomeGame.BorrowRedline ? cars.Length + 1 : me.Drives == null ? cars.Length : Array.IndexOf(cars, me.Drives);
            Ui.Choose(options, names.ToArray(), 0, 420, Half, selected, i =>
            {
                HomeGame.BorrowRedline = loan && i > cars.Length;
                if (!HomeGame.BorrowRedline)
                {
                    me.car = i < cars.Length ? cars[i].id : "";
                    me.Save();
                }
                Describe();
            });
        }

        void Describe()
        {
            var me = Profile.Me;
            if (home.Police)
            {
                about.text = home.Role == "squad" ? "The host is a cop, so you join the police. Choose Rival squad to play as a robber and drive a car." :
                    $"Up to {RaidGame.MostCops} players can be cops. You get police gear and earn money for arrests. Your own things stay safe at home.";
                pack.text = "You're issued a rifle, a pistol, armor and bandages. Cops go on foot.";
                return;
            }
            about.text = home.Guest && home.Role == "squad" ? "Join the host's team. Robber squads have three seats. If the host is a cop, you join the police." :
                home.Role == "rival" ? "Join a different robber squad and compete for loot." : "Go in, rob what you can and get out.";
            var guns = me.kit.worn.Take(2).Where(s => s != null).Select(s => $"{Items.Title(s.id)} with {s.mag + me.kit.Count(Items.AmmoOf[s.id])} rounds").ToArray();
            pack.text = $"You're taking {(guns.Length > 0 ? string.Join(", ", guns) : "a free pistol")}, worth {Ui.Money(Items.Total(me.kit.Everything))} in all. You lose it if you die." +
                (HomeGame.BorrowRedline ? (Net.CanUseClub ? " E30 Classic loan. Press B for Club." : " E30 Classic loan for this raid only.") :
                me.Drives == null ? "" : $" The {me.Drives.name} is always back in your garage afterwards.");
        }

        static void Retire(Transform old)
        {
            if (!old) return;
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);
        }

        public void ShowOthers()
        {
            Retire(others);
            Retire(options);
            if (enter) Retire(enter.transform);
            Options();
            var active = Net.PrivateRaid || home.Connecting;
            motel.gameObject.SetActive(!active);
            var action = home.Connecting ? "CONNECTING..." : !active ? "GO IN" : Net.IsHost ? "START RAID" : home.ReadyToGo ? "CANCEL READY" : "READY UP";
            enter = Ui.Button(sheet, action, Wide - Ui.Edge - 300, 630, 300, 80, home.ReadyToGo ? Style.plain : Style.main, home.GoIn, 30);
            enter.GetComponent<Button>().interactable = !home.Connecting;
            var group = Style.Round(MenuScreen.Box(sheet, Second, 90, Half, active ? 520 : 294, new Color(1, 1, 1, 0.04f)));
            group.raycastTarget = false;
            others = group.transform;
            if (!active)
                Friends();
            else if (home.Connecting)
            {
                Ui.Words(others, "Joining private raid", 16, 10, 350, 22, MenuScreen.gold);
                status = Ui.Note(others, "Waiting for the host to accept your invite.", 16, 66, Half - 32, 100, 20);
                Ui.Button(others, "CANCEL", 16, 440, Half - 32, 64, Style.plain, home.LeaveGroup);
            }
            else
                Group();
        }

        void Friends()
        {
            page = 0;
            Ui.Words(others, "Private raid with friends", 16, 8, Half - 32, 22, MenuScreen.gold);
            nameField = MenuScreen.Field(others, Net.MyName, "Your name", 16, 52, 287, 16);
            nameField.onEndEdit.AddListener(s => Net.MyName = s);
            Ui.Button(others, "HOST RAID", 313, 52, 221, 50, Style.blue, home.Host);
            invite = MenuScreen.Field(others, "", "Private invite", 16, 112, 287, 64);
            invite.name = "Raid invite";
            invite.contentType = InputField.ContentType.Password;
            invite.asteriskChar = '*';
            invite.onSubmit.AddListener(home.Join);
            Ui.Button(others, "PASTE", 313, 112, 105, 50, Style.plain, () => invite.text = GUIUtility.systemCopyBuffer.Trim(), 19);
            Ui.Button(others, "JOIN", 428, 112, 106, 50, Style.blue, () => home.Join(invite.text));
            status = Ui.Note(others, $"Hosting asks your router to open UDP port {Net.Port}. Share invites only with people you trust. To play solo with bots, choose GO IN.", 16, 180, Half - 32, 102, 19);
        }

        void Group()
        {
            const int perPage = 6;
            var people = Net.People.Values.ToArray();
            int pages = Mathf.Max(1, (people.Length + perPage - 1) / perPage);
            page = Mathf.Clamp(page, 0, pages - 1);
            Ui.Words(others, $"Private raid     {people.Length} / {Net.Most}", 16, 10, 315, 22, MenuScreen.gold);
            Ui.Button(others, "LEAVE GROUP", 374, 10, 160, 44, Style.plain, home.LeaveGroup, 18);
            int line = 0;
            foreach (var p in people.Skip(page * perPage).Take(perPage))
            {
                float y = 66 + line++ * 38;
                var who = (p.id == Net.Host1 ? "  (host)" : "") + (p.id == Net.MyId ? "  (you)" : "");
                var title = Ui.Words(others, p.name + who, 16, y, 345, 20, p.id == Net.MyId ? MenuScreen.gold : MenuScreen.white);
                title.supportRichText = false;
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 14;
                title.resizeTextMaxSize = 20;
                var role = p.role == "cop" ? "Cop" : p.role == "rival" ? "Rival squad" : "Host's squad";
                Ui.Words(others, role, 366, y, 168, 19, MenuScreen.dim);
            }
            if (pages > 1)
            {
                Ui.Words(others, $"Page {page + 1} / {pages}", 16, 298, 200, 18, MenuScreen.dim);
                Ui.Button(others, "Previous", 313, 294, 105, 40, Style.plain, () => { page = (page + pages - 1) % pages; ShowOthers(); }, 17);
                Ui.Button(others, "Next", 428, 294, 106, 40, Style.plain, () => { page = (page + 1) % pages; ShowOthers(); }, 17);
            }
            var lineBar = MenuScreen.Box(others, 16, 348, Half - 32, 1, Style.line);
            lineBar.raycastTarget = false;
            if (Net.IsHost)
            {
                string reach = Net.Code == "" ? "Preparing your invite..." : Net.FromOutside ? "Internet invite available." : "Local network invite.";
                status = Ui.Note(others, reach + " Friends can ready up before you start or join a raid in progress.", 16, 362, Half - 32, 74, 19);
                var copy = Ui.Button(others, "COPY INVITE", 16, 440, Half - 32, 64, Style.blue, () =>
                {
                    GUIUtility.systemCopyBuffer = Net.Code;
                    Say("Invite copied. It includes your address. Share it privately with friends on this build.");
                });
                copy.GetComponent<Button>().interactable = Net.Code != "";
            }
            else
                status = Ui.Note(others, home.ReadyToGo ? "Waiting for the host. Keep this screen open to enter together." :
                    "Choose a team and press READY UP. You'll join the current raid or wait here until the host starts one.", 16, 362, Half - 32, 130, 20);
        }

        public void Say(string words)
        {
            status.text = words;
            status.color = new Color(0.6f, 0.9f, 1f);
        }
    }
}
