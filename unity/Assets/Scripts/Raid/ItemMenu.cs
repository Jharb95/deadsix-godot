using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// The small list right at the mouse after a right click on something: what you can do with it. It works like the one of Old
    /// School RuneScape: its top is where you clicked, with the mouse in the middle, and it's gone once the mouse leaves it.
    /// </summary>
    public class ItemMenu : MonoBehaviour
    {
        const float Line = 32f, Head = 34f, Rim = 4f, Side = 12f, Least = 150f;
        const float Slack = 20f;                        // how far the mouse may stray before it closes

        static ItemMenu now;

        RectTransform on;
        /// <summary>Where it is, measured like everything on the layer below it: from that layer's pivot, up is more.</summary>
        public Rect Area { get; private set; }

        public static bool IsOpen => now;

        /// <param name="at">where the mouse is, in dots of the screen</param>
        public static void Open(Transform on, Stack s, Vector2 at, List<(string words, Action does)> choices)
        {
            Shut();
            if (choices.Count == 0)
                return;
            var back = Style.Rim(Style.Round(MenuScreen.Box(on, 0, 0, Least, Head, new Color(0.075f, 0.09f, 0.12f, 0.985f)), 4f), 4f);
            back.gameObject.name = "Item menu";
            now = back.gameObject.AddComponent<ItemMenu>();
            now.on = (RectTransform)on;
            var top = MenuScreen.Box(back.transform, Rim, Rim, 0, Head - Rim - 2f, new Color(0, 0, 0, 0.75f));
            top.raycastTarget = false;
            var title = Ui.Words(back.transform, "Choose Option", Side, 3, Least, 17, MenuScreen.dim, true);
            var wide = Mathf.Max(Least, title.preferredWidth + 2 * Side);
            var rows = new List<ItemMenuRow>();
            foreach (var (words, does) in choices)
                rows.Add(ItemMenuRow.Make(back.transform, words, Items.Title(s.id), Head + rows.Count * Line, Line, Side, does));
            rows.Add(ItemMenuRow.Make(back.transform, "Cancel", "", Head + rows.Count * Line, Line, Side, null));
            foreach (var r in rows)
                wide = Mathf.Max(wide, r.words.preferredWidth + 2 * Side);
            foreach (var r in rows)
            {
                ((RectTransform)r.transform).sizeDelta = new Vector2(wide - 2 * Rim, Line);
                ((RectTransform)r.transform).anchoredPosition += new Vector2(Rim, 0);
            }
            top.rectTransform.sizeDelta = new Vector2(wide - 2 * Rim, Head - Rim - 2f);
            now.Put(on.InverseTransformPoint(at), new Vector2(wide, Head + rows.Count * Line + Rim));
            Sfx.Play("ui_hover", -8f);
        }

        /// <summary>Under the mouse, but never over the edge of the screen.</summary>
        void Put(Vector2 mouse, Vector2 size)
        {
            var room = on.rect;
            var x = Mathf.Max(Mathf.Min(mouse.x - size.x / 2f, room.xMax - size.x), room.xMin);
            var top = Mathf.Min(Mathf.Max(mouse.y, room.yMin + size.y), room.yMax);
            Area = new Rect(x, top - size.y, size.x, size.y);
            var r = (RectTransform)transform;
            // the mouse is measured from the pivot of what it's on, so that's where this has to hang too
            r.anchorMin = r.anchorMax = on.pivot;
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, top);
            r.sizeDelta = size;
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

        /// <summary>The mouse leaving it closes it, and so does a click next to it.</summary>
        void Update()
        {
            var m = Mouse.current;
            if (now != this || m == null)
                return;
            Vector2 p = on.InverseTransformPoint(m.position.ReadValue());
            var off = Mathf.Max(Mathf.Max(Area.xMin - p.x, p.x - Area.xMax), Mathf.Max(Area.yMin - p.y, p.y - Area.yMax));
            if (off > Slack || off > 0f && m.leftButton.wasPressedThisFrame)
                Shut();
        }
    }

    /// <summary>One line of it: what it does in white, to what in orange. What it does turns yellow under the mouse.</summary>
    public class ItemMenuRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Text words;
        Image back;
        string does, what;

        /// <param name="act">null: it only closes the menu</param>
        public static ItemMenuRow Make(Transform on, string does, string what, float y, float tall, float side, Action act)
        {
            var back = MenuScreen.Box(on, 0, y, 0, tall, Color.clear);
            back.gameObject.name = does;
            var r = back.gameObject.AddComponent<ItemMenuRow>();
            (r.back, r.does, r.what) = (back, does, what);
            r.words = MenuScreen.Words(back.transform, "", side - 4f, 0, 0, tall, 18, Color.white, FontStyle.Bold);
            r.words.supportRichText = true;
            r.words.horizontalOverflow = HorizontalWrapMode.Overflow;
            var b = back.gameObject.AddComponent<Button>();
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() =>
            {
                Sfx.Play("ui_click", -8f);
                ItemMenu.Shut();
                act?.Invoke();
            });
            r.Paint(false);
            return r;
        }

        void Paint(bool over)
        {
            back.color = over ? new Color(1, 1, 1, 0.09f) : Color.clear;
            words.text = $"<color={(over ? "#FFFF00" : "#FFFFFF")}>{does}</color>" + (what == "" ? "" : $" <color=#FF9040>{what}</color>");
        }

        public void OnPointerEnter(PointerEventData e) => Paint(true);
        public void OnPointerExit(PointerEventData e) => Paint(false);
    }
}
