using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// What the screens of extraction mode are built from: a layer you can click on, and sheets in the middle of it. What's on
    /// a sheet is placed from its top left corner, in pixels of a 1080 high screen, like the main menu (see MenuScreen).
    /// </summary>
    public static class Ui
    {
        public const float Edge = 24f;                  // between the rim of a sheet and what's on it

        /// <summary>A layer over the game that hears the mouse. order: higher is on top; the Hud is 0.</summary>
        public static Transform Canvas(string name, int order)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            if (!EventSystem.current)
                new GameObject("Events", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>();
            return go.transform;
        }

        /// <summary>Darkens the whole screen. Destroy it to close whatever is on it.</summary>
        public static Transform Dim(Transform canvas, float dark)
        {
            var r = MenuScreen.Box(canvas, 0, 0, 0, 0, new Color(0.01f, 0.015f, 0.02f, dark)).rectTransform;
            r.gameObject.name = "Dim";
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.sizeDelta = Vector2.zero;
            return r;
        }

        /// <summary>A panel with its middle this far from the middle of the screen.</summary>
        public static Transform Sheet(Transform on, float wide, float tall, float right = 0f)
        {
            var r = MenuScreen.Box(on, 0, 0, wide, tall, MenuScreen.panel).rectTransform;
            r.gameObject.name = "Sheet";
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(right, 0);
            return r;
        }

        public static Text Words(Transform on, string words, float x, float y, float wide, int size, Color? color = null, bool bold = false) =>
            MenuScreen.Words(on, words, x, y, wide, size * 1.5f, size, color ?? MenuScreen.white, bold ? FontStyle.Bold : FontStyle.Normal);

        /// <summary>Several lines, from the top down.</summary>
        public static Text Note(Transform on, string words, float x, float y, float wide, float tall, int size = 20)
        {
            var t = MenuScreen.Words(on, words, x, y, wide, tall, size, MenuScreen.dim);
            t.alignment = TextAnchor.UpperLeft;
            return t;
        }

        /// <summary>Its color is the Image's: change that to show whether it's chosen.</summary>
        public static Image Button(Transform on, string words, float x, float y, float wide, float tall, Color color, Action does, int size = 22)
        {
            var back = MenuScreen.Box(on, x, y, wide, tall, color);
            back.gameObject.name = words;
            var b = back.gameObject.AddComponent<Button>();
            b.navigation = new Navigation { mode = Navigation.Mode.None };          // or the space bar would press it again
            b.onClick.AddListener(() =>
            {
                Sfx.Play("ui_click", -8f);
                does();
            });
            MenuScreen.Words(back.transform, words, 0, 0, wide, tall, size, MenuScreen.white, FontStyle.Bold).alignment = TextAnchor.MiddleCenter;
            return back;
        }

        /// <summary>A few buttons next to each other, one of them chosen.</summary>
        public static void Choose(Transform on, string[] names, float x, float y, float wide, int now, Action<int> chosen)
        {
            var all = new Image[names.Length];
            var each = (wide - 8f * (names.Length - 1)) / names.Length;
            void Show(int which)
            {
                for (var i = 0; i < all.Length; i++)
                    all[i].color = i == which ? MenuScreen.play : MenuScreen.plain;
            }
            for (var i = 0; i < names.Length; i++)
            {
                var n = i;
                all[i] = Button(on, names[i], x + i * (each + 8f), y, each, 48, MenuScreen.plain, () =>
                {
                    Show(n);
                    chosen(n);
                }, 20);
            }
            Show(now);
        }

        public static string Money(int n) => (n < 0 ? "-$" : "$") + Math.Abs(n).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
