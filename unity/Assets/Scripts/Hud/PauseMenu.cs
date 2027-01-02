using System;
using DeadSixGraphics;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// The pause menu of every mode: go on, the mode's own choices (GameBase.PauseRows), the settings, and leaving. Next to it,
    /// a sheet with the volume of everything and of each kind of sound (Sfx.Kind). It's made when you pause and thrown away when you go on.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        const float Wide = 520f, Edge = 32f, Inside = Wide - 2 * Edge, Tall = 50f, Gap = 8f;

        static readonly string[] kinds = { "Guns", "Sound effects", "Zombies", "Vehicles", "Ambience", "Menu" };      // as Sfx.Kind

        RectTransform sheet, sound;
        float down = Edge;
        Action refresh;

        /// <summary>leaveWords: what the button to leave says now, which can change while it's open.</summary>
        public static PauseMenu Open(Action resume, Action<PauseMenu> more, Func<string> leaveWords, Action leave, bool quit)
        {
            var canvas = Ui.Canvas("Pause", 30);
            var p = canvas.gameObject.AddComponent<PauseMenu>();
            var dim = Ui.Dim(canvas, 0.55f);
            p.sheet = (RectTransform)Ui.Sheet(dim, Wide, 100);
            p.sound = (RectTransform)Ui.Sheet(dim, Wide, 100);
            p.Build(resume, more, leaveWords, leave, quit);
            return p;
        }

        void Build(Action resume, Action<PauseMenu> more, Func<string> leaveWords, Action leave, bool quit)
        {
            MenuScreen.Words(sheet, "PAUSED", Edge, down, Inside, 54, 42, MenuScreen.white, FontStyle.Bold);
            Style.Round(MenuScreen.Box(sheet, Edge, down + 62, 84, 5, Style.main), 2.5f);
            down += 88;
            Button("Resume", resume, Style.main);
            more(this);
            down += Gap;
            Slide("Mouse speed", 0.02f, 1f, () => Prefs.mouseSpeed, v => Prefs.mouseSpeed = Mathf.Round(v * 100f) / 100f, v => v.ToString("0.00"));
            Slide("Field of view", 60f, 110f, () => Prefs.fieldOfView, v => Prefs.fieldOfView = Mathf.Round(v), v => v.ToString("0"));
            Pick("Crouch", () => Prefs.holdCrouch ? "Hold" : "Toggle", _ => Prefs.holdCrouch = !Prefs.holdCrouch);
            Pick("Body", () => Prefs.body == "woman" ? "Woman" : "Man", _ =>
            {
                var was = SoldierLooks.Mine;
                Prefs.body = Prefs.body == "woman" ? "man" : "woman";
                if (Player.Here && Player.Here.guns.Wears == was)       // not while a team or a job dresses you
                    Player.Here.guns.Wear(SoldierLooks.Mine);
            });
            Pick("Outfit", () => Prefs.outfit == "" ? "None" : Prefs.outfit, way =>
            {
                var was = SoldierLooks.Mine;
                var all = Wardrobe.Outfits;
                var at = System.Array.FindIndex(all, o => o.name == Prefs.outfit);      // -1: none
                at = (at + 1 + (way < 0 ? -1 : 1) + all.Length + 1) % (all.Length + 1) - 1;
                Prefs.outfit = at < 0 ? "" : all[at].name;
                if (Player.Here && Player.Here.guns.Wears == was)
                    Player.Here.guns.Wear(SoldierLooks.Mine);
            });
            down += Gap;
            Pick("Graphics", () => WorldLook.Label, WorldLook.Cycle);
            Button(() => Screen.fullScreen ? "Windowed mode   (F11)" : "Fullscreen   (F11)", WorldLook.ToggleDisplay);
            Pick("Picture quality", () => Prefs.look.ToString(), way =>
            {
                Prefs.look = (Smooth.Looks)Mathf.Clamp((int)Prefs.look + way, 0, 2);
                Smooth.Begin();
            });
            Pick($"Keep {Smooth.Goal:0} FPS", () => Prefs.fewerPixels ? "On" : "Off", _ => Set(ref Prefs.fewerPixels));
            Pick("V-sync", () => Prefs.waitForScreen ? "On" : "Off", _ => Set(ref Prefs.waitForScreen));
            Button(leaveWords, leave, Style.plain);
            if (quit)
                Button("Quit game", Style.Quit, Style.plain);
            down += Edge - Gap;
            sheet.sizeDelta = new Vector2(Wide, down);
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = new Vector2(0, 0.5f);
            sheet.anchoredPosition = new Vector2(120, 0);
            // Hosted matches can include extra team and join-code controls.
            if (down > 1020f)
                sheet.localScale = Vector3.one * (1020f / down);
            Sound();
            Update();
        }

        /// <summary>The second sheet, to the right of the first: how loud everything is, then each kind of sound on its own.</summary>
        void Sound()
        {
            static float Step(float v) => Mathf.Round(v * 20f) / 20f;
            static string Percent(float v) => $"{v * 100f:0}%";
            var (first, firstDown) = (sheet, down);
            (sheet, down) = (sound, Edge);
            MenuScreen.Words(sheet, "SOUND", Edge, down, Inside, 44, 32, MenuScreen.white, FontStyle.Bold);
            Style.Round(MenuScreen.Box(sheet, Edge, down + 50, 64, 5, Style.main), 2.5f);
            down += 72;
            Slide("Master", 0f, 1f, () => Prefs.volume, v =>
            {
                AudioListener.volume = Prefs.volume = Step(v);
                Sfx.Sample(null);
            }, Percent);
            down += Gap;
            for (var i = 0; i < kinds.Length; i++)
            {
                var kind = i;
                Slide(kinds[i], 0f, 1f, () => Prefs.loud[kind], v =>
                {
                    Prefs.loud[kind] = Step(v);
                    Sfx.Refresh();
                    Sfx.Sample((Sfx.Kind)kind);
                }, Percent);
            }
            down += Edge - 4f;
            sheet.sizeDelta = new Vector2(Wide, down);
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = new Vector2(0, 0.5f);
            sheet.anchoredPosition = new Vector2(120 + Wide + 24, 0);
            (sheet, down) = (first, firstDown);
        }

        static void Set(ref bool choice)
        {
            choice = !choice;
            Smooth.Begin();
        }

        void Update() => refresh?.Invoke();

        // ================================================================= rows, from the top down
        public void Button(string words, Action does, Color? color = null) => Button(() => words, does, color);

        public void Button(Func<string> words, Action does, Color? color = null)
        {
            var b = Ui.Button(sheet, words(), Edge, down, Inside, Tall, color ?? Style.plain, does, 24);
            var t = b.GetComponentInChildren<Text>();
            refresh += () => t.text = words();
            down += Tall + Gap;
        }

        /// <summary>One out of several, with a button on both sides. step: 1 for the next, -1 for the one before.</summary>
        public void Pick(string name, Func<string> now, Action<int> step)
        {
            const float Side = 170f;
            MenuScreen.Words(sheet, name, Edge, down, Side, Tall, 22, MenuScreen.white);
            Ui.Button(sheet, "<", Edge + Side, down, Tall, Tall, Style.plain, () => step(-1), 24);
            var t = MenuScreen.Words(sheet, "", Edge + Side + Tall, down, Inside - Side - 2 * Tall, Tall, 22, MenuScreen.gold);
            t.alignment = TextAnchor.MiddleCenter;
            refresh += () => t.text = now();
            Ui.Button(sheet, ">", Edge + Inside - Tall, down, Tall, Tall, Style.plain, () => step(1), 24);
            down += Tall + Gap;
        }

        public void Note(Func<string> words, float tall, Color? color = null)
        {
            var t = Ui.Note(sheet, "", Edge, down, Inside, tall, 18);
            t.color = color ?? MenuScreen.dim;
            refresh += () => t.text = words();
            down += tall + Gap;
        }

        /// <summary>For whoever hosts: the code friends join with, and a button to copy it.</summary>
        public void JoinCode()
        {
            if (!Net.Online || !Net.IsHost || Net.Code == "")
                return;
            MenuScreen.Words(sheet, "Join code", Edge, down, 120, Tall, 22, MenuScreen.white);
            MenuScreen.Words(sheet, Net.PrivateRaid ? "Private raid" : Net.Code, Edge + 120, down, 220, Tall, 24, MenuScreen.gold, FontStyle.Bold);
            Ui.Button(sheet, "Copy", Edge + Inside - 100, down, 100, Tall, Style.blue, () => GUIUtility.systemCopyBuffer = Net.Code, 22);
            down += Tall + Gap;
        }

        void Slide(string name, float low, float high, Func<float> now, Action<float> set, Func<float, string> show)
        {
            const float Side = 150f, Number = 62f, High = 40f, Knob = 22f;
            MenuScreen.Words(sheet, name, Edge, down, Side, High, 21, MenuScreen.white);
            var value = MenuScreen.Words(sheet, "", Edge + Inside - Number, down, Number, High, 21, MenuScreen.gold);
            value.alignment = TextAnchor.MiddleRight;
            // the whole height hears the mouse; the line is thin
            var bar = MenuScreen.Box(sheet, Edge + Side, down, Inside - Side - Number - 6, High, new Color(1, 1, 1, 0.003f));
            bar.gameObject.name = name;
            Image Part(Transform on, Color color, float corner)
            {
                var i = Style.Round(MenuScreen.Box(on, 0, 0, 0, 0, color), corner);
                i.raycastTarget = false;
                return i;
            }
            var line = Part(bar.transform, Style.plain, 4f).rectTransform;
            line.pivot = new Vector2(0.5f, 0.5f);
            line.anchorMin = new Vector2(0, 0.5f);
            line.anchorMax = new Vector2(1, 0.5f);
            line.anchoredPosition = Vector2.zero;
            line.sizeDelta = new Vector2(0, 8);
            var fill = Part(line, Style.main, 4f).rectTransform;
            fill.pivot = new Vector2(0.5f, 0.5f);
            fill.anchoredPosition = fill.sizeDelta = Vector2.zero;
            var knob = Part(bar.transform, Color.white, Knob / 2f);
            knob.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            knob.rectTransform.anchoredPosition = Vector2.zero;
            knob.rectTransform.sizeDelta = new Vector2(Knob, Knob - High);      // the slider makes it as high as the bar, plus this
            var s = bar.gameObject.AddComponent<Slider>();
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.targetGraphic = knob;
            s.minValue = low;
            s.maxValue = high;
            s.fillRect = fill;
            s.handleRect = knob.rectTransform;
            s.SetValueWithoutNotify(now());
            s.onValueChanged.AddListener(v => set(v));
            refresh += () => value.text = show(now());
            down += High + 4f;
        }
    }
}
