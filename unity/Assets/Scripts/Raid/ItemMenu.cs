using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSix
{
    /// <summary>The small list next to the mouse after a right click on something: what you can do with it.</summary>
    public class ItemMenu : MonoBehaviour
    {
        const float Wide = 220f, Line = 42f, Head = 40f, Rim = 6f;

        static ItemMenu now;

        public Stack about;
        RectTransform me;

        public static bool IsOpen => now;

        /// <param name="at">where the mouse is, in dots of the screen</param>
        public static void Open(Transform on, Stack s, Vector2 at, List<(string words, Action does)> choices)
        {
            Shut();
            if (choices.Count == 0)
                return;
            var tall = Head + choices.Count * Line + Rim;
            var back = Style.Rim(Style.Round(MenuScreen.Box(on, 0, 0, Wide, tall, new Color(0.075f, 0.09f, 0.12f, 0.985f)), 10f), 10f);
            back.gameObject.name = "Item menu";
            now = back.gameObject.AddComponent<ItemMenu>();
            now.about = s;
            var r = now.me = back.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0, 1);
            // next to the mouse, but never over the edge of the screen
            Vector2 p = on.InverseTransformPoint(at);
            var room = ((RectTransform)on).rect;
            p.x = p.x + 6f + Wide > room.width * 0.5f ? p.x - 6f - Wide : p.x + 6f;
            p.y = Mathf.Max(p.y, tall - room.height * 0.5f + 8f);
            r.anchoredPosition = p;
            var title = Ui.Words(back.transform, Items.Title(s.id), 14, 5, Wide - 28, 18, MenuScreen.gold, true);
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            for (var i = 0; i < choices.Count; i++)
            {
                var does = choices[i].does;
                Ui.Button(back.transform, choices[i].words, Rim, Head + i * Line, Wide - 2 * Rim, Line - 4f, Style.plain, () =>
                {
                    Shut();
                    does();
                }, 18);
            }
            Sfx.Play("ui_hover", -8f);
        }

        /// <summary>Closes it. False if there was none.</summary>
        public static bool Shut()
        {
            if (!now)
                return false;
            Destroy(now.gameObject);
            now = null;
            return true;
        }

        /// <summary>A click next to it closes it. The same click can already open another one, when the button comes up.</summary>
        void Update()
        {
            var m = Mouse.current;
            if (now != this || m == null || !m.leftButton.wasPressedThisFrame && !m.rightButton.wasPressedThisFrame)
                return;
            var p = me.InverseTransformPoint(m.position.ReadValue());
            if (p.x < 0 || p.x > Wide || p.y > 0 || p.y < -me.sizeDelta.y)
                Shut();
        }
    }
}
