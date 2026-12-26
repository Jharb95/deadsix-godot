using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// What's drawn over the game in every mode: crosshair, hit marker, ammunition, health, armor and the pause screen. A mode
    /// adds its own things with Box, Words and Icon (see ZombiesHud).
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public Player player;
        Font font;
        Text ammo, gun, count, message, help, paused, fps, prompt, title, under, plates;
        Image cover, red, health, dot;
        readonly Image[] armor = new Image[Vitals.VestPlates], armorBack = new Image[Vitals.VestPlates];
        string otherMode;
        public string morePaused;           // more lines for the pause screen, from the game mode
        float titleLeft;
        Color titleColor;
        readonly Image[] cross = new Image[4], marks = new Image[4];
        float messageLeft, hitLeft, frame = 1f / 60f;
        bool hitKilled;

        public static Hud Create()
        {
            var go = new GameObject("Hud", typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            var hud = go.AddComponent<Hud>();
            hud.Build();
            return hud;
        }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            red = Box("Hurt", Color.clear, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var middle = new Vector2(0.5f, 0.5f);
            for (var i = 0; i < 4; i++)
            {
                cross[i] = Box("Cross", Color.white, middle, middle, Vector2.zero, i < 2 ? new Vector2(10, 2) : new Vector2(2, 10));
                marks[i] = Box("Mark", Color.clear, middle, middle, new Vector2(i % 2 * 2 - 1, i / 2 * 2 - 1) * 8f, new Vector2(11, 2.5f));
                marks[i].transform.localRotation = Quaternion.Euler(0, 0, i == 0 || i == 3 ? 45 : -45);
            }
            dot = Box("Dot", Color.white, middle, middle, Vector2.zero, new Vector2(3, 3));

            var corner = new Vector2(1, 0);
            ammo = Words("Ammo", 54, TextAnchor.LowerRight, corner, new Vector2(-40, 62), new Vector2(500, 70));
            gun = Words("Gun", 28, TextAnchor.LowerRight, corner, new Vector2(-40, 30), new Vector2(500, 40));
            Box("Health back", new Color(0, 0, 0, 0.5f), Vector2.zero, Vector2.zero, new Vector2(170, 44), new Vector2(264, 18));
            health = Box("Health", new Color(0.72f, 0.08f, 0.06f), Vector2.zero, Vector2.zero, new Vector2(170, 44), new Vector2(260, 14));
            health.rectTransform.pivot = new Vector2(0, 0.5f);
            health.rectTransform.anchoredPosition = new Vector2(40, 44);
            count = Words("Zombies", 28, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -30), new Vector2(500, 40));
            fps = Words("Speed", 24, TextAnchor.UpperRight, Vector2.one, new Vector2(-40, -30), new Vector2(300, 40));
            message = Words("Message", 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(1400, 60));
            help = Words("Help", 20, TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1300, 60));
            for (var i = 0; i < armor.Length; i++)
            {
                armorBack[i] = Box("Armor back", new Color(0, 0, 0, 0.5f), Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(86, 12));
                armor[i] = Box("Armor", new Color(0.35f, 0.55f, 0.8f), Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(84, 9));
                armorBack[i].rectTransform.pivot = armor[i].rectTransform.pivot = new Vector2(0, 0.5f);
                armorBack[i].rectTransform.anchoredPosition = new Vector2(38 + i * 89, 64);
                armor[i].rectTransform.anchoredPosition = new Vector2(39 + i * 89, 64);
            }
            plates = Words("Plates", 22, TextAnchor.LowerLeft, Vector2.zero, new Vector2(312, 50), new Vector2(300, 30));
            prompt = Words("Prompt", 28, TextAnchor.MiddleCenter, middle, new Vector2(0, -190), new Vector2(1400, 40));
            title = Words("Title", 60, TextAnchor.MiddleCenter, middle, new Vector2(0, 300), new Vector2(1700, 80));
            under = Words("Under", 28, TextAnchor.MiddleCenter, middle, new Vector2(0, 250), new Vector2(1700, 40));
            cover = Box("Cover", new Color(0, 0, 0, 0.6f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            paused = Words("Paused", 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 700));
            ShowPaused(false);
        }

        /// <summary>A plain rectangle. from, to: the corners of the screen it hangs on, 0..1.</summary>
        public Image Box(string name, Color color, Vector2 from, Vector2 to, Vector2 at, Vector2 size)
        {
            var go = new GameObject(name, typeof(Image));
            Place(go);
            var i = go.GetComponent<Image>();
            i.color = color;
            i.raycastTarget = false;
            i.rectTransform.anchorMin = from;
            i.rectTransform.anchorMax = to;
            i.rectTransform.anchoredPosition = at;
            i.rectTransform.sizeDelta = size;
            return i;
        }

        /// <summary>A picture from Resources (null: you give it one yourself).</summary>
        public RawImage Icon(string path, Vector2 corner, Vector2 at, float size)
        {
            var go = new GameObject("Icon", typeof(RawImage));
            Place(go);
            var i = go.GetComponent<RawImage>();
            if (path != null)
                i.texture = Resources.Load<Texture2D>(path);
            i.raycastTarget = false;
            i.rectTransform.anchorMin = i.rectTransform.anchorMax = i.rectTransform.pivot = corner;
            i.rectTransform.anchoredPosition = at;
            i.rectTransform.sizeDelta = new Vector2(size, size);
            return i;
        }

        /// <summary>Under the pause screen, even when it's added later.</summary>
        void Place(GameObject go)
        {
            go.transform.SetParent(transform, false);
            if (cover)
                go.transform.SetSiblingIndex(cover.transform.GetSiblingIndex());
        }

        public Text Words(string name, int size, TextAnchor side, Vector2 corner, Vector2 at, Vector2 room)
        {
            var go = new GameObject(name, typeof(Text), typeof(Shadow));
            Place(go);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = side;
            t.color = new Color(0.93f, 0.92f, 0.88f);
            t.raycastTarget = false;
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = corner;
            t.rectTransform.anchoredPosition = at;
            t.rectTransform.sizeDelta = room;
            return t;
        }

        /// <summary>Something else takes this much of the top right corner: the frame rate goes below it.</summary>
        public void MakeRoom(float down) => fps.rectTransform.anchoredPosition = new Vector2(-40, -down - 6f);

        /// <summary>A black screen while everything loads.</summary>
        public void Cover(bool on)
        {
            cover.gameObject.SetActive(on);
            cover.color = on ? Color.black : new Color(0, 0, 0, 0.6f);
            paused.gameObject.SetActive(on);
            paused.text = "Loading...";
        }

        /// <summary>Loading went wrong. Better to read why than to look at a black screen forever.</summary>
        public void Broken(string why) => paused.text = "Loading stopped because of a mistake in the game.\nPlease send a picture of this screen.\n\n" +
            $"<size=20>{why}</size>\n\nM   go to the main menu";

        public void ShowPaused(bool on)
        {
            cover.gameObject.SetActive(on);
            paused.gameObject.SetActive(on);
            if (on)
                Settings();
        }

        /// <summary>The settings on the pause screen, changed with keys.</summary>
        public void Settings()
        {
            Change(ref Prefs.mouseSpeed, Key.Digit1, Key.Digit2, 0.01f, 0.02f, 1f);
            Change(ref Prefs.fieldOfView, Key.Digit3, Key.Digit4, 5f, 60f, 110f);
            Change(ref Prefs.volume, Key.Digit5, Key.Digit6, 0.1f, 0f, 1f);
            paused.text = "PAUSED\n\nClick to keep playing\n" + (otherMode != null ? $"M   {otherMode}\n\n" : "\n") +
                $"Mouse speed   {Prefs.mouseSpeed:0.00}      1 slower   2 faster\n" +
                $"Field of view   {Prefs.fieldOfView:0}      3 narrower   4 wider\n" +
                $"Volume   {Prefs.volume * 100:0}%      5 softer   6 louder" + (morePaused != null ? "\n\n" + morePaused : "");
        }

        static void Change(ref float what, Key less, Key more, float step, float low, float high)
        {
            var by = (Controls.Pressed(more) ? step : 0f) - (Controls.Pressed(less) ? step : 0f);
            if (by == 0f)
                return;
            what = Mathf.Clamp(what + by, low, high);
            Prefs.Save();
        }

        /// <summary>The line of keys at the bottom. Leave it out and there's none.</summary>
        public void Help(string keys) => help.text = keys;

        /// <summary>What the M key does on the pause screen.</summary>
        public void OtherMode(string words) => otherMode = words;

        /// <summary>How many zombies are alive, top left. 0 hides it.</summary>
        public void Count(int zombies) => count.text = zombies > 0 ? $"Zombies: {zombies}" : "";

        /// <summary>What you could use right now, or "".</summary>
        public void Prompt(string words) => prompt.text = words;

        /// <summary>Big words across the screen, with a smaller line under them.</summary>
        public void Big(string words, string small = "", float seconds = 3f, Color? color = null)
        {
            title.text = words;
            under.text = small;
            titleLeft = seconds;
            titleColor = color ?? new Color(0.93f, 0.92f, 0.88f);
        }

        public void Say(string words)
        {
            message.text = words;
            messageLeft = 2.5f;
        }

        public void ShowHit(bool head, bool killed)
        {
            hitLeft = killed ? 0.22f : 0.14f;
            hitKilled = killed;
            if (killed)
                Sfx.Play(head ? "headshot" : "kill", -6f);
            else
                Sfx.Play("hitmarker", -10f, Random.Range(0.95f, 1.05f));
        }

        void Update()
        {
            frame = Mathf.Lerp(frame, Time.unscaledDeltaTime, 0.05f);
            fps.text = $"{1f / frame:0} FPS";
            if (!player)
                return;
            var g = player.guns.Current;
            ammo.text = $"{g.inMag} / {(player.guns.endlessReserve ? "\u221E" : g.reserve.ToString())}";
            gun.text = g.stats.name;
            health.rectTransform.sizeDelta = new Vector2(260f * player.vitals.health / player.vitals.Most, 14);
            red.color = new Color(0.6f, 0f, 0f, 0.35f * player.hurt);

            var v = player.vitals;
            for (var i = 0; i < armor.Length; i++)
            {
                armorBack[i].enabled = v.vest || v.armor > 0f;
                armor[i].rectTransform.sizeDelta = new Vector2(84f * Mathf.Clamp01(v.armor / Vitals.Plate - i), 9);
            }
            plates.text = v.plates > 0 ? $"{v.plates} plate{(v.plates > 1 ? "s" : "")}" + (v.CanUsePlate ? "   hold G" : "") : "";
            titleLeft -= Time.deltaTime;
            titleColor.a = Mathf.Clamp01(titleLeft * 3f);
            title.color = titleColor;
            under.color = new Color(0.93f, 0.92f, 0.88f, titleColor.a);

            messageLeft -= Time.deltaTime;
            message.color = new Color(0.93f, 0.92f, 0.88f, Mathf.Clamp01(messageLeft * 2f));

            // the crosshair is as wide as your shots can go
            var seen = player.alive ? 0.9f * (1f - player.guns.aim) * (player.move.sprinting ? 0.2f : 1f) : 0f;
            hitLeft -= Time.deltaTime;
            var gap = 11f + player.guns.Spread * 420f;
            for (var i = 0; i < 4; i++)
            {
                var way = i % 2 * 2 - 1;
                cross[i].rectTransform.anchoredPosition = i < 2 ? new Vector2(way * gap, 0) : new Vector2(0, way * gap);
                cross[i].color = new Color(1, 1, 1, seen);
                var a = Mathf.Clamp01(hitLeft / 0.14f);
                marks[i].color = hitKilled ? new Color(1f, 0.2f, 0.15f, a) : new Color(1, 1, 1, a);
            }
            dot.color = new Color(1, 1, 1, seen);
        }
    }
}
