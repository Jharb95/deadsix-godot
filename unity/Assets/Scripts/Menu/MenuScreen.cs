using System;
using System.Collections.Generic;
using System.Linq;
using DeadSixGraphics;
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
        public static readonly Color white = new Color(0.93f, 0.92f, 0.88f), dim = new Color(0.65f, 0.67f, 0.70f), gold = new Color(1f, 0.85f, 0.4f);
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

        readonly List<Transform> pages = new List<Transform>();
        Transform home, zombies, pvp, lobby;
        readonly List<Text> status = new List<Text>();          // one on every page that needs it
        Text lobbyCode, lobbyPeople;
        Image lobbyStart;
        public Action refresh;                                  // shows the choices again, after every button
        Action refreshStudio;

        void Start()
        {
            Loading.Done();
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
            DeadSixGraphics.WorldLook.Attach(Camera.main);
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

        // Reflect keyboard shortcuts without refreshing the lobby's editable fields.
        void LateUpdate()
        {
            if (home && home.gameObject.activeInHierarchy)
                refreshStudio?.Invoke();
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
            Loading.Go(map);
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
            Style.Events();
            Words(go.transform, "DEAD <color=#D6332B>SIX</color>", Left, 80, Wide, 110, 100, white, FontStyle.Bold);

            home = Page(go.transform);
            var roam = Button(home, "FREE ROAM", 0, 0, 460, 98, Style.main, FreeRoamGame.Launch, 35);
            Put(roam.GetComponentInChildren<Text>().rectTransform, 0, 5, 460, 51);
            Words(roam.transform, "Redline E30   /   The Trenches", 0, 54, 460, 32, 20,
                Style.On(Style.main)).alignment = TextAnchor.MiddleCenter;
            Button(home, "ZOMBIES", 0, 110, 460, 72, Style.red, () => Open(zombies), 32);
            Button(home, "PVP", 0, 194, 460, 72, Style.blue, () => Open(pvp), 32);
            Button(home, "EXTRACTION", 0, 278, 460, 72, Style.chosen, () => Loading.Go("Home"), 32);
            Button(home, "SHOOTING RANGE", 0, 362, 460, 72, Style.plain, () => Loading.Go("Range"), 32);
            StudioControls();
            Button(home, "ALPINE CIRCUIT   /   Open Redline R6", 0, 714, 336, 56, Style.plain, Circuit, 20);
            Button(home, "QUIT", 346, 714, 114, 56, Style.plain, Style.Quit, 23);
            circuitHint = Words(home,"",0,778,728,36,20,gold);

            pvp = Page(go.transform);
            Panel(pvp, 720);
            Words(pvp, $"{Teams.All[0].name} against {Teams.All[1].name}", 0, 0, 500, 50, 38, white, FontStyle.Bold);
            Button(pvp, "BACK", Wide - 130, 0, 130, 46, Style.plain, () => Open(home), 20);
            Words(pvp, $"4 against 4, first to {PvpGame.KillsToWin} kills. Bots fill every empty spot, and friends who join take over a bot, even in the middle of a match.",
                0, 54, Wide, 60, 20, dim);

            Words(pvp, "Bots", 0, 140, 160, 50, 24, gold);
            for (var i = 0; i < PvpBot.Skills.Length; i++)
            {
                var n = i;
                var b = Button(pvp, PvpBot.Skills[i].name, 170 + i * 200, 140, 190, 50, Style.plain, () => PvpGame.BotSkill = n, 22);
                refresh += () => b.color = PvpGame.BotSkill == n ? Style.chosen : Style.plain;
            }
            Words(pvp, "Your gun", 0, 215, 160, 50, 24, gold);
            var guns = Array.FindAll(WeaponData.All, w => w.id != "jericho");
            void Step(int by) => PvpGame.MyGun = guns[(Array.FindIndex(guns, w => w.id == PvpGame.MyGun) + by + guns.Length) % guns.Length].id;
            Button(pvp, "<", 170, 215, 60, 50, Style.plain, () => Step(-1), 24);
            var gun = Words(pvp, "", 240, 215, 450, 50, 24, white);
            gun.alignment = TextAnchor.MiddleCenter;
            refresh += () => gun.text = $"{WeaponData.Get(PvpGame.MyGun).name}   ({WeaponData.Get(PvpGame.MyGun).kind})";
            Button(pvp, ">", 700, 215, 60, 50, Style.plain, () => Step(1), 24);
            Button(pvp, "PLAY AGAINST BOTS", 0, 295, Wide, 76, Style.main, () => PlayAlone("pvp"), 30);

            Friends(pvp, 400, "HOST A MATCH", Host, "Hosting starts the match right away and shows a code for your friends.");

            zombies = Page(go.transform);
            Panel(zombies, 560);
            Words(zombies, "Zombies", 0, 0, 500, 50, 38, white, FontStyle.Bold);
            Button(zombies, "BACK", Wide - 130, 0, 130, 46, Style.plain, () => Open(home), 20);
            Words(zombies, "Survive as many rounds as you can. With friends, up to four of you: more zombies come, and you can help each other up.",
                0, 54, Wide, 60, 20, dim);
            Button(zombies, "PLAY ALONE", 0, 140, Wide, 76, Style.main, () => PlayAlone("zombies"), 30);
            Friends(zombies, 245, "HOST A GAME", HostZombies, "Hosting gives you a code for your friends. You start when everybody is there.");

            Lobby(go.transform);
            Open(home);
        }

        Text circuitHint;
        // R6's original Alpine course and showroom use a different renderer.
        // Only the dedicated button may start the bundled Windows companion.
        void Circuit()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (Application.isBatchMode) return;
            try {
                var dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"..","Circuit"));
                var exe = System.IO.Path.Combine(dir,"Redline.exe");
                var info = System.IO.Path.Combine(dir,"Redline_Data","app.info");
                if (System.IO.File.Exists(exe) && System.IO.File.Exists(info) &&
                    System.IO.File.ReadAllText(info).Trim().EndsWith("Redline E30 - Cinnabar R6",StringComparison.Ordinal)) {
                    if (circuit != null && !circuit.HasExited) {
                        circuitHint.text = "Redline is running. Use Alt + Tab to switch.";
                        return;
                    }
                    circuit?.Dispose();
                    circuit = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) {
                        WorkingDirectory=dir, UseShellExecute=false
                    });
                    circuitHint.text = "The Alpine circuit opens in a separate window.";
                    return;
                }
            } catch (Exception ex) { Debug.LogWarning("Circuit launcher: "+ex.Message); }
#endif
            circuitHint.text = "Use the Windows package with its Circuit folder for the Alpine course.";
        }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        static System.Diagnostics.Process circuit;
#endif
        void StudioControls()
        {
            var panel = Style.Rim(Style.Round(Box(home, 0, 454, 460, 244, Style.panel))).transform;
            panel.name = "Studio controls";
            Words(panel, "GRAPHICS", 16, 8, 300, 32, 20, white, FontStyle.Bold);
            string[] modes = { "Original", "Enhanced", "Wet" };
            var cards = new Image[modes.Length];
            var captions = new Text[modes.Length];
            for (int i = 0; i < modes.Length; ++i)
            {
                int index = i;
                string label = modes[i];
                void Choose()
                {
                    int current = Array.IndexOf(modes, WorldLook.Label);
                    if (current >= 0 && index != current)
                        WorldLook.Cycle((index - current + modes.Length) % modes.Length == 1 ? 1 : -1);
                }
                var card = Button(panel, $"F{i + 6}   {label}", 16 + 146 * i, 48, 136, 50, Style.plain, Choose, 20);
                card.name = label;
                cards[i] = card;
                captions[i] = card.GetComponentInChildren<Text>();
            }
            var tools = Button(panel, "Developer tools", 16, 112, 428, 52, Style.plain, DebugMenu.ToggleAvailability, 21);
            var display = Button(panel, "Fullscreen", 16, 176, 428, 52, Style.plain, WorldLook.ToggleDisplay, 21);
            Put(tools.GetComponentInChildren<Text>().rectTransform, 16, 0, 260, 52);
            tools.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            Put(display.GetComponentInChildren<Text>().rectTransform, 16, 0, 260, 52);
            display.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            var state = Words(tools.transform, "", 268, 0, 144, 52, 20, gold, FontStyle.Bold);
            var screen = Words(display.transform, "", 268, 0, 144, 52, 20, gold, FontStyle.Bold);
            state.alignment = screen.alignment = TextAnchor.MiddleRight;

            string last = null;
            bool enabledLast = false, fullLast = false;
            refreshStudio = () =>
            {
                string look = WorldLook.Label;
                bool enabledNow = DebugMenu.Available, fullscreen = Screen.fullScreen;
                if (last == look && enabledLast == enabledNow && fullLast == fullscreen)
                    return;
                for (int i = 0; i < modes.Length; ++i)
                {
                    Color shade = modes[i] == look ? Style.main : Style.plain;
                    cards[i].color = shade;
                    captions[i].color = Style.On(shade);
                }
                state.text = enabledNow ? "F1     ON" : "F1     OFF";
                screen.text = fullscreen ? "F11     ON" : "F11     OFF";
                state.color = enabledNow ? gold : dim;
                screen.color = fullscreen ? gold : dim;
                (last, enabledLast, fullLast) = (look, enabledNow, fullscreen);
            };
            refreshStudio();
        }

        /// <summary>Your name, hosting, and joining with a code.</summary>
        void Friends(Transform on, float y, string host, Action hosts, string about)
        {
            Words(on, "With friends", 0, y, 400, 44, 24, gold);
            Words(on, "Your name", 0, y + 50, 160, 50, 22, white);
            var name = Field(on, Net.MyName, "Player", 170, y + 50, 330, 16);
            name.onEndEdit.AddListener(s => Net.MyName = s);
            refresh += () => name.text = Net.MyName;
            Button(on, host, 520, y + 50, 240, 50, Style.blue, hosts, 22);
            Words(on, "Join code", 0, y + 120, 160, 50, 22, white);
            var code = Field(on, "", "4KX9P-2M7QD", 170, y + 120, 330, 40);
            code.onSubmit.AddListener(Join);
            Button(on, "JOIN", 520, y + 120, 240, 50, Style.blue, () => Join(code.text), 22);
            status.Add(Words(on, about, 0, y + 190, Wide, 80, 20, dim));
        }

        /// <summary>Before a game starts: the code, and who's there.</summary>
        void Lobby(Transform canvas)
        {
            lobby = Page(canvas);
            Panel(lobby, 600);
            Words(lobby, "With friends", 0, 0, 500, 50, 38, white, FontStyle.Bold);
            Button(lobby, "LEAVE", Wide - 130, 0, 130, 46, Style.plain, () =>
            {
                Net.Leave();
                Tell("");
                Open(from);
            }, 20);
            lobbyCode = Words(lobby, "", 0, 70, Wide - 170, 60, 34, gold, FontStyle.Bold);
            var copy = Button(lobby, "COPY", Wide - 130, 77, 130, 46, Style.plain, () =>
            {
                GUIUtility.systemCopyBuffer = Net.Code;
                Tell("Copied. Paste it in a message to your friends.");
            }, 20);
            lobbyPeople = Words(lobby, "", 0, 145, Wide, 200, 28, white);
            lobbyPeople.alignment = TextAnchor.UpperLeft;
            lobbyStart = Button(lobby, "START", 0, 370, Wide, 76, Style.main, () => Net.StartGame("Downtown", "zombies"), 30);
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

        static void Panel(Transform page, float tall) => Style.Rim(Style.Round(Box(page, -30, -20, Wide + 60, tall, Style.panel), Style.PanelCorner), Style.PanelCorner);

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
            Style.Write(t, size, style == FontStyle.Bold);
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
            Style.Button(back).onClick.AddListener(() =>
            {
                Sfx.Play("ui_click", -8f);
                does();
                refresh?.Invoke();
            });
            Words(back.transform, words, 0, 0, wide, tall, size, Style.On(color), FontStyle.Bold).alignment = TextAnchor.MiddleCenter;
            return back;
        }

        public static InputField Field(Transform on, string words, string example, float x, float y, float wide, int most)
        {
            var back = Style.Rim(Style.Round(Box(on, x, y, wide, 50, new Color(0.02f, 0.025f, 0.035f, 1f))));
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
