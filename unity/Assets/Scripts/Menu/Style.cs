using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// How everything on the screen looks: letters, colors and round corners, the same as in the Godot version. MenuScreen, Ui,
    /// PauseMenu and DebugMenu build with it.
    /// </summary>
    public static class Style
    {
        public static readonly Color panel = new Color(0.055f, 0.068f, 0.092f, 0.95f), plain = new Color(0.17f, 0.20f, 0.26f), main = new Color(0.95f, 0.64f, 0.17f),
            chosen = new Color(0.70f, 0.45f, 0.08f), red = new Color(0.76f, 0.20f, 0.16f), blue = new Color(0.17f, 0.42f, 0.80f), line = new Color(1f, 1f, 1f, 0.09f);
        static readonly Color ink = new Color(0.10f, 0.07f, 0.02f);
        public const float Corner = 12f, PanelCorner = 20f;

        public static Font Letters(bool bold) => Resources.Load<Font>(bold ? "Fonts/Oswald-Bold" : "Fonts/Oswald-Medium");

        /// <summary>
        /// Gives a text the game's letters. They're taller than others, and Unity leaves out a whole line that doesn't fit, so
        /// they may stick out above and below.
        /// </summary>
        public static void Write(Text t, int size, bool bold)
        {
            t.font = Letters(bold);
            t.fontSize = size;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 0.85f;
        }

        /// <summary>The color for words on something of this color.</summary>
        public static Color On(Color back) => back == main ? ink : MenuScreen.white;

        // ================================================================= round corners
        const int Dots = 64;
        static Sprite full, rim;

        static Sprite Make(bool hollow)
        {
            const float r = Dots / 2f;
            var dots = new Color[Dots * Dots];
            for (var i = 0; i < dots.Length; i++)
            {
                var d = r - new Vector2(i % Dots + 0.5f - r, i / Dots + 0.5f - r).magnitude;        // from the edge inwards
                dots[i] = new Color(1, 1, 1, Mathf.Clamp01(d + 0.5f) * (hollow ? Mathf.Clamp01(4.5f - d) : 1f));
            }
            var t = new Texture2D(Dots, Dots, TextureFormat.RGBA32, false) { name = "Round", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(dots);
            t.Apply();
            // the middle dot is stretched, the corners keep their shape
            return Sprite.Create(t, new Rect(0, 0, Dots, Dots), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * (r - 1f));
        }

        public static Image Round(Image i, float corner = Corner)
        {
            i.sprite = full ? full : full = Make(false);
            i.type = Image.Type.Sliced;
            i.pixelsPerUnitMultiplier = Dots / 2f / corner;
            return i;
        }

        /// <summary>A thin light line around it.</summary>
        public static Image Rim(Image i, float corner = Corner)
        {
            var r = new GameObject("Rim", typeof(Image)).GetComponent<Image>();
            r.transform.SetParent(i.transform, false);
            Round(r, corner).sprite = rim ? rim : rim = Make(true);
            r.color = line;
            r.raycastTarget = false;
            r.rectTransform.anchorMin = Vector2.zero;
            r.rectTransform.anchorMax = Vector2.one;
            r.rectTransform.sizeDelta = Vector2.zero;
            return i;
        }

        /// <summary>Round, and lighter when the mouse is on it. The space bar and the arrow keys leave it alone.</summary>
        public static Button Button(Image back)
        {
            Rim(Round(back));
            var b = back.gameObject.AddComponent<Button>();
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.colors = Shades;
            return b;
        }

        static ColorBlock Shades
        {
            get
            {
                Color Grey(float v, float a = 1f) => new Color(v, v, v, a);
                return new ColorBlock
                {
                    normalColor = Grey(0.88f), highlightedColor = Color.white, pressedColor = Grey(0.7f), selectedColor = Grey(0.88f), disabledColor = Grey(0.6f, 0.45f),
                    colorMultiplier = 1f, fadeDuration = 0.08f,
                };
            }
        }

        // ================================================================= the rest
        /// <summary>What hears the mouse. There must be exactly one.</summary>
        public static void Events()
        {
            if (!Object.FindFirstObjectByType<EventSystem>())
                new GameObject("Events", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>();
        }

        /// <summary>Closes the game. In the editor: stops playing.</summary>
        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
