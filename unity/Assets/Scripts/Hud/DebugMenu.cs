using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// A panel with buttons, switches and sliders for testing, laid out like a pause menu: the categories are tabs across the
    /// top, and only the options of the chosen category are shown below them. Click a tab, or go through them with Q and E.
    /// F1 or ` (the key above Tab) opens and closes it, and the game goes on behind it. Always there when you play in Unity; in
    /// a finished copy it's hidden until you press Ctrl + Alt + Shift + D (then it stays unlocked on that computer). Every
    /// mode has the options of DebugTools (yourself, the look, the sliders...), and its own next to them, see ZombiesDebug.
    /// </summary>
    public class DebugMenu : MonoBehaviour
    {
        const float Line = 38f, Gap = 6f, Inside = 430f, Between = 28f, Edge = 24f, Head = 176f, Fit = 446f;
        const int Columns = 3;
        const float Wide = Columns * Inside + (Columns - 1) * Between + Edge * 2f, Tall = Head + Fit + Edge;
        static readonly Color back = new Color(0.05f, 0.05f, 0.06f, 0.93f), button = new Color(0.20f, 0.20f, 0.23f), on = new Color(0.60f, 0.12f, 0.08f),
            gold = new Color(1f, 0.85f, 0.4f), white = new Color(0.93f, 0.92f, 0.88f), ink = new Color(0.06f, 0.06f, 0.07f);

        /// <summary>One category: its tab, and the page with its options.</summary>
        class Page
        {
            public string name;
            public RectTransform tab, list;
            public Text words;
            public int column;
            public float down, tallest;             // how far the column has come, and the longest one, in the canvas's pixels
        }

        readonly List<Page> pages = new List<Page>();
        Page page;                                  // the one that new options go in
        int shown;
        RectTransform panel, window;
        ScrollRect scroll;
        Text status;
        Func<string> says;
        Action whenUsed;
        Action refresh;

        const string Preference = "debug_unlocked";
        public static bool Available => Application.isEditor || PlayerPrefs.GetInt(Preference) == 1;

        public static void ToggleAvailability()
        {
            PlayerPrefs.SetInt(Preference, PlayerPrefs.GetInt(Preference) == 1 ? 0 : 1);
            PlayerPrefs.Save();
        }

        public static bool KeyPressed => Available && (Controls.Pressed(Key.F1) || Controls.Pressed(Key.Backquote));

        public bool Open => gameObject.activeSelf;

        /// <summary>says: the lines at the top. used: called whenever something is changed that makes the game not count.</summary>
        public static DebugMenu Create(Func<string> says, Action used)
        {
            var go = new GameObject("Debug menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            var m = go.AddComponent<DebugMenu>();
            m.says = says;
            m.whenUsed = used;
            m.Frame();
            go.SetActive(false);
            return m;
        }

        /// <summary>The key combination that locks it away or brings it back in finished copies. Returns what to tell the player, or null.</summary>
        public static string Unlock()
        {
            var k = Keyboard.current;
            if (k == null || !k.dKey.wasPressedThisFrame || !k.ctrlKey.isPressed || !k.altKey.isPressed || !k.shiftKey.isPressed)
                return null;
            ToggleAvailability();
            return PlayerPrefs.GetInt(Preference) == 1 ? "Debug menu unlocked. Press F1 to open it." : "Debug menu locked";
        }

        void Frame()
        {
            Style.Events();
            panel = Shape("Panel", transform, back);
            Style.Rim(Style.Round(panel.GetComponent<Image>(), Style.PanelCorner), Style.PanelCorner);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 1f);
            panel.anchoredPosition = new Vector2(0, -30);
            panel.sizeDelta = new Vector2(Wide, Tall);
            scroll = panel.gameObject.AddComponent<ScrollRect>();
            window = Shape("Window", panel, new Color(1, 1, 1, 0.003f));
            window.anchorMin = Vector2.zero;
            window.anchorMax = Vector2.one;
            window.offsetMin = new Vector2(Edge, Edge);
            window.offsetMax = new Vector2(-Edge, -Head);
            window.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = window;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            Top(Words("DEBUG MENU", panel, 30, white, FontStyle.Bold, TextAnchor.MiddleLeft), Edge, 18f, 300f, Line);
            Top(Words("Q  /  E    change category", panel, 16, new Color(white.r, white.g, white.b, 0.55f), FontStyle.Normal, TextAnchor.MiddleLeft), Edge + 230f, 20f, 300f, Line);
            status = Words("", panel, 17, gold, FontStyle.Normal, TextAnchor.UpperLeft);
            Top(status.rectTransform, Edge, 62f, Wide - Edge * 2f, 52f);
        }

        static RectTransform Top(Component what, float x, float y, float wide, float tall)
        {
            var r = (RectTransform)what.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(wide, tall);
            return r;
        }

        Text Words(string words, Transform parent, int size, Color color, FontStyle style, TextAnchor side)
        {
            var go = new GameObject("Words", typeof(Text));
            go.transform.SetParent(parent, false);
            return Write(go.GetComponent<Text>(), words, size, color, style, side);
        }

        // ================================================================= categories
        /// <summary>
        /// What comes after this goes on the page of this category, which gets a tab at the top. Naming one again adds to it.
        /// Without any, everything is in one called General.
        /// </summary>
        public void Category(string name)
        {
            page = pages.Find(p => p.name == name);
            if (page != null)
                return;
            page = new Page { name = name, tab = Shape("Tab", panel, button) };
            var index = pages.Count;
            Style.Button(page.tab.GetComponent<Image>()).onClick.AddListener(() =>
            {
                Sfx.Play("points", -12f);
                Go(index);
            });
            page.words = Words(name.ToUpperInvariant(), page.tab, 18, white, FontStyle.Bold, TextAnchor.MiddleCenter);
            page.words.rectTransform.anchorMin = Vector2.zero;
            page.words.rectTransform.anchorMax = Vector2.one;
            page.words.rectTransform.offsetMin = page.words.rectTransform.offsetMax = Vector2.zero;
            page.list = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            page.list.SetParent(window, false);
            page.list.anchorMin = page.list.anchorMax = page.list.pivot = new Vector2(0, 1);
            pages.Add(page);
            // the tabs share the whole width
            var wide = (Wide - Edge * 2f - Gap * (pages.Count - 1)) / pages.Count;
            for (var i = 0; i < pages.Count; i++)
                Top(pages[i].tab, Edge + i * (wide + Gap), Head - Line - 16f, wide, Line);
            Grow();
            Go(shown);
        }

        /// <summary>The names on the tabs, from left to right.</summary>
        public IEnumerable<string> Categories => pages.ConvertAll(p => p.name);

        /// <summary>The category whose options are shown.</summary>
        public string Chosen => pages.Count > 0 ? pages[shown].name : "";

        /// <summary>Shows the options of this category and hides the others. False when there's none of that name.</summary>
        public bool Go(string category)
        {
            var i = pages.FindIndex(p => p.name == category);
            if (i >= 0)
                Go(i);
            return i >= 0;
        }

        /// <summary>Goes to the category that has a button with these words. False when none has.</summary>
        public bool Find(string words)
        {
            var i = pages.FindIndex(p => Array.Exists(p.list.GetComponentsInChildren<Button>(true), b => b.GetComponentInChildren<Text>(true).text == words));
            if (i >= 0)
                Go(i);
            return i >= 0;
        }

        void Go(int to)
        {
            shown = (to % pages.Count + pages.Count) % pages.Count;
            for (var i = 0; i < pages.Count; i++)
            {
                var p = pages[i];
                p.list.gameObject.SetActive(i == shown);
                p.tab.GetComponent<Image>().color = i == shown ? white : button;
                p.words.color = i == shown ? ink : white;
            }
            scroll.content = pages[shown].list;
            pages[shown].list.anchoredPosition = Vector2.zero;
            Refresh();
        }

        /// <summary>Where the next thing goes: in the next column when this one is full.</summary>
        void Place(float needs = Line)
        {
            if (page == null)
                Category("General");
            if (page.down > 0 && page.down + needs > Fit && page.column < Columns - 1)
            {
                page.column++;
                page.down = 0;
            }
        }

        float Left => page.column * (Inside + Between);

        void Down(float much = Line + Gap)
        {
            page.down += much;
            page.tallest = Mathf.Max(page.tallest, page.down);
            Grow();
        }

        void Grow() => page.list.sizeDelta = new Vector2(Wide - Edge * 2f, page.tallest + 8f);

        RectTransform Shape(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go.GetComponent<RectTransform>();
        }

        RectTransform Put(RectTransform what, float x, float wide, float tall = Line)
        {
            what.anchorMin = what.anchorMax = what.pivot = new Vector2(0, 1);
            what.anchoredPosition = new Vector2(Left + x, -page.down);
            what.sizeDelta = new Vector2(wide, tall);
            return what;
        }

        Text Label(string words, float x, float wide, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            var t = Words(words, page.list, size, color, style, TextAnchor.MiddleLeft);
            Put(t.rectTransform, x, wide);
            return t;
        }

        Text Write(Text t, string words, int size, Color color, FontStyle style, TextAnchor side)
        {
            Style.Write(t, size, style == FontStyle.Bold);
            t.text = words;
            t.color = color;
            t.alignment = side;
            t.raycastTarget = false;
            return t;
        }

        // ================================================================= what a mode fills it with
        /// <summary>A heading inside a category. Starts a new column when this one is well filled.</summary>
        public void Section(string name)
        {
            if (page != null && page.down == 0 && page.column == 0 && string.Equals(name, page.name, StringComparison.OrdinalIgnoreCase))
                return;                             // the tab says it already
            Place(Line * 2f + Gap);
            if (page.down > Fit * 0.5f && page.column < Columns - 1)
            {
                page.column++;
                page.down = 0;
            }
            if (page.down > 0)
                page.down += 8f;
            Label(name.ToUpperInvariant(), 0, Inside, 18, gold, FontStyle.Bold);
            Down();
        }

        /// <summary>The button that closes the menu. It's at the top right, whatever category is shown.</summary>
        public void Close(string words, Action does)
        {
            var b = Top(Shape("Close", panel, button), Wide - Edge - 300f, 18f, 300f, Line);
            Fill(b, words, does);
        }

        /// <summary>A row of buttons. The ones marked harmless don't stop the game from counting for best scores.</summary>
        public void Row(params (string words, Action does)[] buttons) => Row(false, buttons);

        public void Row(bool harmless, params (string words, Action does)[] buttons)
        {
            Place();
            var wide = (Inside - Gap * (buttons.Length - 1)) / buttons.Length;
            for (var i = 0; i < buttons.Length; i++)
            {
                var does = buttons[i].does;
                MakeButton(buttons[i].words, i * (wide + Gap), wide, () =>
                {
                    if (!harmless)
                        whenUsed();
                    does();
                });
            }
            Down();
        }

        Text MakeButton(string words, float x, float wide, Action does) => Fill(Put(Shape("Button", page.list, button), x, wide), words, does);

        Text Fill(RectTransform b, string words, Action does)
        {
            Style.Button(b.GetComponent<Image>()).onClick.AddListener(() =>
            {
                Sfx.Play("points", -12f);
                does();
                Refresh();
            });
            var t = Words(words, b, 18, white, FontStyle.Normal, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return t;
        }

        /// <summary>Something that is on or off.</summary>
        public void Switch(string words, Func<bool> now, Action<bool> set, bool harmless = false)
        {
            Place();
            var t = MakeButton(words, 0, Inside, () =>
            {
                if (!harmless)
                    whenUsed();
                set(!now());
            });
            refresh += () =>
            {
                t.text = words + (now() ? ":  ON" : ":  off");
                t.transform.parent.GetComponent<Image>().color = now() ? on : button;
            };
            Down();
        }

        /// <summary>A number you drag.</summary>
        public void Slide(string words, float low, float high, Func<float> now, Action<float> set, Func<float, string> show, bool harmless = false)
        {
            const float Left = 180f, Right = 56f;
            Place();
            Label(words, 0, Left, 18, white);
            var value = Label("", Inside - Right, Right, 18, white);
            var bar = Put(Shape("Slider", page.list, new Color(1, 1, 1, 0.003f)), Left, Inside - Left - Right - 14f);
            var line = Shape("Line", bar, button);
            line.anchorMin = new Vector2(0, 0.42f);
            line.anchorMax = new Vector2(1, 0.58f);
            line.offsetMin = line.offsetMax = Vector2.zero;
            var knob = Shape("Knob", bar, white);
            knob.sizeDelta = new Vector2(14, -8);
            var s = bar.gameObject.AddComponent<Slider>();
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.handleRect = knob;
            s.targetGraphic = knob.GetComponent<Image>();
            s.minValue = low;
            s.maxValue = high;
            s.SetValueWithoutNotify(now());
            s.onValueChanged.AddListener(v =>
            {
                if (!harmless)
                    whenUsed();
                set(v);
                Refresh();
            });
            refresh += () =>
            {
                s.SetValueWithoutNotify(now());
                value.text = show(now());
                value.color = Mathf.Approximately(now(), 1f) ? white : gold;
            };
            Down();
        }

        /// <summary>One out of a list, with a button on both sides to go through it.</summary>
        public void Pick(int count, Func<int, string> name, Func<int> now, Action<int> set, string goWords, Action go, bool harmless = false)
        {
            Place();
            MakeButton("<", 0, 44, () => set((now() + count - 1) % count));
            var words = Label("", 52, 220, 18, white);
            words.alignment = TextAnchor.MiddleCenter;
            MakeButton(">", 280, 44, () => set((now() + 1) % count));
            MakeButton(goWords, 330, Inside - 330, () =>
            {
                if (!harmless)
                    whenUsed();
                go();
            });
            refresh += () => words.text = name(now());
            Down();
        }

        /// <summary>One out of a list that only looks are chosen with: what it is on the left, then a button on both sides to go through it.</summary>
        public void Choose(string words, int count, Func<int, string> name, Func<int> now, Action<int> set)
        {
            const float Left = 110f;
            Place();
            Label(words, 0, Left, 18, white);
            MakeButton("<", Left, 44, () => set((now() + count - 1) % count));
            var chosen = Label("", Left + 52, Inside - Left - 104, 18, white);
            chosen.alignment = TextAnchor.MiddleCenter;
            MakeButton(">", Inside - 44, 44, () => set((now() + 1) % count));
            refresh += () => chosen.text = name(now());
            Down();
        }

        // ================================================================= open and closed
        public void Show(bool open)
        {
            gameObject.SetActive(open);
            if (open)
                Refresh();
        }

        void Refresh() => refresh?.Invoke();

        void Update()
        {
            status.text = says();
            if (pages.Count > 1 && Controls.Pressed(Key.Q))
                Step(-1);
            if (pages.Count > 1 && Controls.Pressed(Key.E))
                Step(1);
        }

        void Step(int by)
        {
            Sfx.Play("points", -12f);
            Go(shown + by);
        }
    }
}
