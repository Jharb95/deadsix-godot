using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// The first screen: choose what to play, alone or with friends, who join with a code. The scene is made by
    /// Editor/MenuBuilder.cs.
    /// </summary>
    public class MenuScreen : MonoBehaviour
    {
        public static readonly Color panel = new Color(0.055f, 0.068f, 0.092f, 0.92f), plain = new Color(0.17f, 0.19f, 0.23f), play = new Color(0.62f, 0.13f, 0.09f),
            blue = new Color(0.13f, 0.32f, 0.55f), white = new Color(0.93f, 0.92f, 0.88f), dim = new Color(0.65f, 0.67f, 0.70f), gold = new Color(1f, 0.85f, 0.4f);
        public const float Left = 90f, Wide = 760f;

        /// <summary>What a host can send you to: the kind of game that runs it, and the scenes it can be played in.</summary>
        public static readonly Dictionary<string, (Type game, string[] maps)> modes = new Dictionary<string, (Type, string[])>
        {
            ["zombies"] = (typeof(ZombiesGame), new[] { "Downtown" }),
            ["pvp"] = (typeof(PvpGame), new[] { "Downtown" }),
            ["raid"] = (typeof(RaidGame), new[] { "City" }),
        };

        /// <summary>Why you ended up here, if there's something to tell.</summary>
        public static string news;

        public Transform[] standing;                            // where the soldiers stand, one for each team

        static Font Letters => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        readonly List<Transform> pages = new List<Transform>();
        Transform home, zombies, pvp, lobby;
        readonly List<Text> status = new List<Text>();          // one on every page that needs it
        Text lobbyCode, lobbyPeople;
        Image lobbyStart;
        public Action refresh;                                  // shows the choices again, after every button

        void Start()
        {
            Time.timeScale = 1f;
            Controls.enabled = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            AudioListener.pause = false;
            Prefs.Save();                                       // also sets the volume
            Net.Leave();
            new GameObject("Sounds").AddComponent<Sfx>();
            foreach (var probe in FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude))
                probe.RenderProbe();
            Soldiers();
            Canvas();
            Net.Started += Go;
            Net.Failed += Tell;
            Net.Left += Kicked;
            Net.Joined += Connected;
            Net.PeopleChanged += Refresh;
            Net.CodeReady += Refresh;
            if (news == null)
                return;
            Open(Net.Mode == "zombies" ? zombies : pvp);
            Tell(news);
            news = null;
        }

        void OnDestroy()
        {
            Net.Started -= Go;
            Net.Failed -= Tell;
            Net.Left -= Kicked;
            Net.Joined -= Connected;
            Net.PeopleChanged -= Refresh;
            Net.CodeReady -= Refresh;
        }

        /// <summary>One of each team, breathing and looking around.</summary>
        void Soldiers()
        {
            for (var t = 0; t < standing.Length && t < Teams.All.Length; t++)
            {
                var s = Soldier.Make<Soldier>(0, "", Teams.All[t].look, false, standing[t].position, standing[t].eulerAngles.y);
                s.Arm(t == 0 ? "m4" : "ak47");
                s.now.gun = t == 0 ? "m4" : "ak47";
            }
        }

        // ================================================================= going somewhere
        public void Go(string map, string mode)
        {
            if (Load(map, mode))
                return;
            Net.Leave();
            Kicked("That game is something this version doesn't have.");
        }

        /// <summary>To this map, to play this. False if there's no such thing.</summary>
        public static bool Load(string map, string mode)
        {
            if (!modes.TryGetValue(mode, out var m) || Array.IndexOf(m.maps, map) < 0)
                return false;
            GameBase.wanted = m.game;
            SceneManager.LoadScene(map);
            return true;
        }

        public void Tell(string words)
        {
            foreach (var s in status)
                s.text = words;
        }

        void Refresh() => refresh?.Invoke();

        Transform from;                                         // the page you went to the lobby from

        void Connected()
        {
            Tell("Connected. Waiting for the host to start...");
            Wait();
        }

        /// <summary>To the page where you see who's there.</summary>
        void Wait()
        {
            from = pvp.gameObject.activeSelf ? pvp : zombies;
            Open(lobby);
        }

        /// <summary>You're not connected any more, and why.</summary>
        void Kicked(string why)
        {
            if (lobby.gameObject.activeSelf)
                Open(from);
            Tell(why);
        }

        void PlayAlone(string mode)
        {
            Net.Leave();
            Go("Downtown", mode);
        }

        void HostZombies()
        {
            Net.Leave();
            if (!Net.Host(Net.MaxZombies))
                return;
            Tell("Give your friends the code. Start when everybody is here: nobody can come in after that.");
            Wait();
        }

        void Host()
        {
            Net.Leave();
            if (Net.Host(Net.MaxPvp))
                Net.StartGame("Downtown", "pvp");
        }

        void Join(string code)
        {
            Tell("Connecting...");
            Net.Join(code);
        }

        // ================================================================= what's on the screen
        void Canvas()
        {
            var go = new GameObject("Menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            var events = new GameObject("Events", typeof(EventSystem));
            events.AddComponent<InputSystemUIInputModule>();
            Words(go.transform, "DEAD SIX", Left, 80, Wide, 110, 96, white, FontStyle.Bold);

            home = Page(go.transform);
            Button(home, "ZOMBIES", 0, 0, 460, 84, play, () => Open(zombies), 34);
            Button(home, "PVP", 0, 100, 460, 84, blue, () => Open(pvp), 34);
            Button(home, "EXTRACTION", 0, 200, 460, 84, new Color(0.55f, 0.36f, 0.08f), () => SceneManager.LoadScene("Home"), 34);
            Button(home, "SHOOTING RANGE", 0, 300, 460, 84, plain, () => SceneManager.LoadScene("Range"), 34);
            Button(home, "QUIT", 0, 400, 460, 60, plain, Application.Quit, 24);

            pvp = Page(go.transform);
            Box(pvp, -30, -20, Wide + 60, 720, panel);
            Words(pvp, $"{Teams.All[0].name} against {Teams.All[1].name}", 0, 0, 500, 50, 38, white, FontStyle.Bold);
            Button(pvp, "BACK", Wide - 130, 0, 130, 46, plain, () => Open(home), 20);
            Words(pvp, $"4 against 4, first to {PvpGame.KillsToWin} kills. Bots fill every empty spot, and friends who join take over a bot, even in the middle of a match.",
                0, 54, Wide, 60, 20, dim);

            Words(pvp, "Bots", 0, 140, 160, 50, 24, gold);
            for (var i = 0; i < PvpBot.Skills.Length; i++)
            {
                var n = i;
                var b = Button(pvp, PvpBot.Skills[i].name, 170 + i * 200, 140, 190, 50, plain, () => PvpGame.BotSkill = n, 22);
                refresh += () => b.color = PvpGame.BotSkill == n ? play : plain;
            }
            Words(pvp, "Your gun", 0, 215, 160, 50, 24, gold);
            var guns = Array.FindAll(WeaponData.All, w => w.id != "jericho");
            void Step(int by) => PvpGame.MyGun = guns[(Array.FindIndex(guns, w => w.id == PvpGame.MyGun) + by + guns.Length) % guns.Length].id;
            Button(pvp, "<", 170, 215, 60, 50, plain, () => Step(-1), 24);
            var gun = Words(pvp, "", 240, 215, 450, 50, 24, white);
            gun.alignment = TextAnchor.MiddleCenter;
            refresh += () => gun.text = $"{WeaponData.Get(PvpGame.MyGun).name}   ({WeaponData.Get(PvpGame.MyGun).kind})";
            Button(pvp, ">", 700, 215, 60, 50, plain, () => Step(1), 24);
            Button(pvp, "PLAY AGAINST BOTS", 0, 295, Wide, 76, play, () => PlayAlone("pvp"), 30);

            Friends(pvp, 400, "HOST A MATCH", Host, "Hosting starts the match right away and shows a code for your friends.");

            zombies = Page(go.transform);
            Box(zombies, -30, -20, Wide + 60, 560, panel);
            Words(zombies, "Zombies", 0, 0, 500, 50, 38, white, FontStyle.Bold);
            Button(zombies, "BACK", Wide - 130, 0, 130, 46, plain, () => Open(home), 20);
            Words(zombies, "Survive as many rounds as you can. With friends, up to four of you: more zombies come, and you can help each other up.",
                0, 54, Wide, 60, 20, dim);
            Button(zombies, "PLAY ALONE", 0, 140, Wide, 76, play, () => PlayAlone("zombies"), 30);
            Friends(zombies, 245, "HOST A GAME", HostZombies, "Hosting gives you a code for your friends. You start when everybody is there.");

            Lobby(go.transform);
            Open(home);
        }

        /// <summary>Your name, hosting, and joining with a code.</summary>
        void Friends(Transform on, float y, string host, Action hosts, string about)
        {
            Words(on, "With friends", 0, y, 400, 44, 24, gold);
            Words(on, "Your name", 0, y + 50, 160, 50, 22, white);
            var name = Field(on, Net.MyName, "Player", 170, y + 50, 330, 16);
            name.onEndEdit.AddListener(s => Net.MyName = s);
            refresh += () => name.text = Net.MyName;
            Button(on, host, 520, y + 50, 240, 50, blue, hosts, 22);
            Words(on, "Join code", 0, y + 120, 160, 50, 22, white);
            var code = Field(on, "", "4KX9P-2M7QD", 170, y + 120, 330, 40);
            code.onSubmit.AddListener(Join);
            Button(on, "JOIN", 520, y + 120, 240, 50, blue, () => Join(code.text), 22);
            status.Add(Words(on, about, 0, y + 190, Wide, 80, 20, dim));
        }

        /// <summary>Before a game starts: the code, and who's there.</summary>
        void Lobby(Transform canvas)
        {
            lobby = Page(canvas);
            Box(lobby, -30, -20, Wide + 60, 600, panel);
            Words(lobby, "With friends", 0, 0, 500, 50, 38, white, FontStyle.Bold);
            Button(lobby, "LEAVE", Wide - 130, 0, 130, 46, plain, () =>
            {
                Net.Leave();
                Tell("");
                Open(from);
            }, 20);
            lobbyCode = Words(lobby, "", 0, 70, Wide - 170, 60, 34, gold, FontStyle.Bold);
            var copy = Button(lobby, "COPY", Wide - 130, 77, 130, 46, plain, () =>
            {
                GUIUtility.systemCopyBuffer = Net.Code;
                Tell("Copied. Paste it in a message to your friends.");
            }, 20);
            lobbyPeople = Words(lobby, "", 0, 145, Wide, 200, 28, white);
            lobbyPeople.alignment = TextAnchor.UpperLeft;
            lobbyStart = Button(lobby, "START", 0, 370, Wide, 76, play, () => Net.StartGame("Downtown", "zombies"), 30);
            status.Add(Words(lobby, "", 0, 460, Wide, 90, 20, dim));
            refresh += () =>
            {
                var hosting = Net.Online && Net.IsHost;
                lobbyStart.gameObject.SetActive(hosting);
                copy.gameObject.SetActive(hosting && Net.Code != "");
                lobbyCode.text = !hosting ? "" : Net.Code == "" ? "Getting your join code..." : Net.Code + (Net.FromOutside ? "" : "   (same Wi-Fi only)");
                lobbyPeople.text = string.Join("\n", Net.People.Values.Select(p => p.name + (p.id == Net.Host1 ? "   (host)" : "") + (p.id == Net.MyId ? "   (you)" : "")));
            };
        }

        public void Open(Transform page)
        {
            foreach (var p in pages)
                p.gameObject.SetActive(p == page);
            refresh?.Invoke();
        }

        /// <summary>Another page of the menu. Fill it with the pieces below, and give the home page a button that opens it.</summary>
        public Transform Page(Transform canvas)
        {
            var r = new GameObject("Page", typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(canvas, false);
            pages.Add(r);
            return Put(r, Left, 230, Wide, 700);
        }

        /// <summary>From the top left corner of what it's in, in pixels of a 1080 high screen.</summary>
        static RectTransform Put(RectTransform r, float x, float y, float wide, float tall)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(wide, tall);
            return r;
        }

        public static Image Box(Transform on, float x, float y, float wide, float tall, Color color)
        {
            var i = new GameObject("Box", typeof(Image)).GetComponent<Image>();
            i.transform.SetParent(on, false);
            i.color = color;
            Put(i.rectTransform, x, y, wide, tall);
            return i;
        }

        public static Text Words(Transform on, string words, float x, float y, float wide, float tall, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            var t = new GameObject("Words", typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(on, false);
            t.font = Letters;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.text = words;
            t.alignment = TextAnchor.MiddleLeft;
            t.raycastTarget = false;
            Put(t.rectTransform, x, y, wide, tall);
            return t;
        }

        public Image Button(Transform on, string words, float x, float y, float wide, float tall, Color color, Action does, int size)
        {
            var back = Box(on, x, y, wide, tall, color);
            back.gameObject.name = words;
            back.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                Sfx.Play("ui_click", -8f);
                does();
                refresh?.Invoke();
            });
            Words(back.transform, words, 0, 0, wide, tall, size, white, FontStyle.Bold).alignment = TextAnchor.MiddleCenter;
            return back;
        }

        public static InputField Field(Transform on, string words, string example, float x, float y, float wide, int most)
        {
            var back = Box(on, x, y, wide, 50, new Color(0.02f, 0.025f, 0.035f, 1f));
            var f = back.gameObject.AddComponent<InputField>();
            f.textComponent = Words(back.transform, "", 14, 0, wide - 28, 50, 24, white);
            f.textComponent.supportRichText = false;
            f.placeholder = Words(back.transform, example, 14, 0, wide - 28, 50, 24, new Color(1, 1, 1, 0.25f));
            f.characterLimit = most;
            f.text = words;
            return f;
        }
    }
}
