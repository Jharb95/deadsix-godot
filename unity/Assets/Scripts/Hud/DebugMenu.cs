using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// A panel with buttons, switches and sliders for testing. F1 or ` (the key above Tab) opens and closes it, and the game
    /// goes on behind it. Always there when you play in Unity; in a finished copy it's hidden until you press
    /// Ctrl + Alt + Shift + D (then it stays unlocked on that computer). What's in it is up to the game mode, see ZombiesDebug.
    /// </summary>
    public class DebugMenu : MonoBehaviour
    {
        const float Wide = 460f, Tall = 960f, Line = 38f, Gap = 6f, Inside = 430f;
        static readonly Color back = new Color(0.05f, 0.05f, 0.06f, 0.93f), button = new Color(0.20f, 0.20f, 0.23f), on = new Color(0.60f, 0.12f, 0.08f),
            gold = new Color(1f, 0.85f, 0.4f), white = new Color(0.93f, 0.92f, 0.88f);

        Font font;
        RectTransform list;
        Text status;
        float down;                                 // how far the list has come, in the canvas's pixels
        Func<string> says;
        Action whenUsed;
        Action refresh;

        public static bool Available => Application.isEditor || PlayerPrefs.GetInt("debug_unlocked") == 1;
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

        /// <summary>The key combination that shows or hides it in finished copies. Returns what to tell the player, or null.</summary>
        public static string Unlock()
        {
            var k = Keyboard.current;
            if (k == null || !k.dKey.wasPressedThisFrame || !k.ctrlKey.isPressed || !k.altKey.isPressed || !k.shiftKey.isPressed)
                return null;
            var now = PlayerPrefs.GetInt("debug_unlocked") == 1 ? 0 : 1;
            PlayerPrefs.SetInt("debug_unlocked", now);
            PlayerPrefs.Save();
            return now == 1 ? "Debug menu unlocked. Press F1 to open it." : "Debug menu locked";
        }

        void Frame()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!FindFirstObjectByType<EventSystem>())
            {
                var events = new GameObject("Events", typeof(EventSystem));
                events.transform.SetParent(transform, false);
                events.AddComponent<InputSystemUIInputModule>();        // finds the mouse by itself
            }
            var panel = Shape("Panel", transform, back);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one;
            panel.anchoredPosition = new Vector2(-20, -20);
            panel.sizeDelta = new Vector2(Wide, Tall);
            var scroll = panel.gameObject.AddComponent<ScrollRect>();
            var window = Shape("Window", panel, new Color(1, 1, 1, 0.003f));
            window.anchorMin = Vector2.zero;
            window.anchorMax = Vector2.one;
            window.offsetMin = new Vector2(12, 12);
            window.offsetMax = new Vector2(-12, -12);
            window.gameObject.AddComponent<RectMask2D>();
            list = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>();
            list.SetParent(window, false);
            list.anchorMin = list.anchorMax = list.pivot = new Vector2(0, 1);
            scroll.viewport = window;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            Label("DEBUG MENU", 0, Inside, 30, white, FontStyle.Bold);
            Down();
            status = Label("", 0, Inside, 17, gold);
            status.rectTransform.sizeDelta = new Vector2(Inside, Line * 1.6f);
            down += Line * 1.6f + Gap;
            Grow();
        }

        void Down()
        {
            down += Line + Gap;
            Grow();
        }

        void Grow() => list.sizeDelta = new Vector2(Inside, down + 20f);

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
            what.anchoredPosition = new Vector2(x, -down);
            what.sizeDelta = new Vector2(wide, tall);
            return what;
        }

        Text Label(string words, float x, float wide, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject("Words", typeof(Text));
            go.transform.SetParent(list, false);
            Put(go.GetComponent<RectTransform>(), x, wide);
            return Write(go.GetComponent<Text>(), words, size, color, style, TextAnchor.MiddleLeft);
        }

        Text Write(Text t, string words, int size, Color color, FontStyle style, TextAnchor side)
        {
            t.font = font;
            t.text = words;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = side;
            t.raycastTarget = false;
            return t;
        }

        // ================================================================= what a mode fills it with
        public void Section(string name)
        {
            down += 8f;
            Label(name.ToUpperInvariant(), 0, Inside, 18, gold, FontStyle.Bold);
            Down();
        }

        /// <summary>A row of buttons. The ones marked harmless don't stop the game from counting for best scores.</summary>
        public void Row(params (string words, Action does)[] buttons) => Row(false, buttons);

        public void Row(bool harmless, params (string words, Action does)[] buttons)
        {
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

        Text MakeButton(string words, float x, float wide, Action does)
        {
            var b = Put(Shape("Button", list, button), x, wide);
            var click = b.gameObject.AddComponent<Button>();
            click.navigation = new Navigation { mode = Navigation.Mode.None };      // or the space bar would press it again
            click.onClick.AddListener(() =>
            {
                Sfx.Play("points", -12f);
                does();
                Refresh();
            });
            var go = new GameObject("Words", typeof(Text));
            go.transform.SetParent(b, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return Write(go.GetComponent<Text>(), words, 18, white, FontStyle.Normal, TextAnchor.MiddleCenter);
        }

        /// <summary>Something that is on or off.</summary>
        public void Switch(string words, Func<bool> now, Action<bool> set, bool harmless = false)
        {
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
            Label(words, 0, Left, 18, white);
            var value = Label("", Inside - Right, Right, 18, white);
            var bar = Put(Shape("Slider", list, new Color(1, 1, 1, 0.003f)), Left, Inside - Left - Right - 14f);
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
        public void Pick(int count, Func<int, string> name, Func<int> now, Action<int> set, string goWords, Action go)
        {
            MakeButton("<", 0, 44, () => set((now() + count - 1) % count));
            var words = Label("", 52, 220, 18, white);
            words.alignment = TextAnchor.MiddleCenter;
            MakeButton(">", 280, 44, () => set((now() + 1) % count));
            MakeButton(goWords, 330, Inside - 330, () =>
            {
                whenUsed();
                go();
            });
            refresh += () => words.text = name(now());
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

        void Update() => status.text = says();
    }
}
