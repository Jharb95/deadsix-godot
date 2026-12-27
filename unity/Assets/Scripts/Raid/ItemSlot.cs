using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>One square of a bag. Drag things between squares, right click for what you can do with it, double click to wear it or send it across, X and a click to drop it.</summary>
    public class ItemSlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        public const float Size = 74f, Gap = 6f;
        static readonly Dictionary<string, Color> colors = new Dictionary<string, Color>
        {
            ["valuable"] = new Color(0.95f, 0.72f, 0.25f), ["gun"] = new Color(0.55f, 0.65f, 0.8f), ["ammo"] = new Color(0.72f, 0.62f, 0.42f),
            ["heal"] = new Color(0.4f, 0.85f, 0.5f), ["plate"] = new Color(0.35f, 0.62f, 1f), ["vest"] = new Color(0.35f, 0.62f, 1f),
            ["bag"] = new Color(0.6f, 0.7f, 0.5f), ["key"] = new Color(0.9f, 0.85f, 0.4f), ["tool"] = new Color(0.95f, 0.5f, 0.2f), ["material"] = new Color(0.6f, 0.6f, 0.62f), ["food"] = new Color(0.75f, 0.6f, 0.5f), ["ticket"] = new Color(0.85f, 0.4f, 0.8f),
        };

        public string where;                    // "primary", "pockets", "pack", "other"... see Kit
        public int index;
        [NonSerialized] public Stack stack;     // or the editor would put an empty thing in a free slot
        public bool unseen;                     // not found yet while searching

        public Action<ItemSlot, ItemSlot, int> moved;       // from, to, how many
        public Action<ItemSlot> options, twice, pointed;    // right click; double click; the mouse is on it (null: left)
        public Action<ItemSlot, int> thrown;                // let go of outside of everything, or clicked while holding X

        static ItemSlot dragging;
        public static bool Dragging => dragging;
        static int amount;
        static GameObject ghost;

        Image back;
        RawImage picture;
        Text count, words;
        readonly Image[] armor = new Image[Vitals.VestPlates];
        string hint;
        bool over;
        float wide, tall;

        /// <param name="hint">what goes in here, shown while it's empty</param>
        public static ItemSlot Make(Transform on, float x, float y, string where = "", int index = 0, float wide = Size, float tall = Size, string hint = "")
        {
            var back = Style.Round(MenuScreen.Box(on, x, y, wide, tall, Color.clear), 8f);
            back.name = "Slot";
            var s = back.gameObject.AddComponent<ItemSlot>();
            (s.back, s.where, s.index, s.hint, s.wide, s.tall) = (back, where, index, hint, wide, tall);
            s.picture = new GameObject("Picture", typeof(RawImage)).GetComponent<RawImage>();
            s.picture.raycastTarget = false;
            s.picture.transform.SetParent(back.transform, false);
            s.words = MenuScreen.Words(back.transform, "", 0, 0, wide, tall, 14, new Color(1, 1, 1, 0.3f), FontStyle.Bold);
            s.words.alignment = TextAnchor.MiddleCenter;
            s.count = MenuScreen.Words(back.transform, "", 4, tall - 24, wide - 10, 22, 16, Color.white, FontStyle.Bold);
            s.count.alignment = TextAnchor.LowerRight;
            s.count.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            for (var i = 0; i < s.armor.Length; i++)
            {
                s.armor[i] = MenuScreen.Box(back.transform, 0, 0, 0, 0, new Color(0.35f, 0.62f, 1f));
                s.armor[i].raycastTarget = false;
            }
            s.Show(null);
            return s;
        }

        public void Show(Stack s)
        {
            stack = s;
            var there = s != null && !unseen;
            words.text = s == null ? hint : unseen ? "?" : "";
            words.fontSize = unseen ? 26 : 14;
            picture.enabled = there;
            count.text = !there ? "" : Items.Kind(s.id) == "gun" ? s.mag.ToString() : s.id == Tickets.Winner ? Ui.Money(s.mag) : s.n > 1 ? "\u00d7" + s.n : "";
            var plate = (wide - 16f) / armor.Length;
            for (var i = 0; i < armor.Length; i++)
            {
                var full = there && Items.Kind(s.id) == "vest" ? Mathf.Clamp01(s.armor / Vitals.Plate - i) : 0f;
                var r = armor[i].rectTransform;
                r.anchoredPosition = new Vector2(8 + i * plate, -(tall - 9));
                r.sizeDelta = new Vector2((plate - 3) * full, 4);
            }
            if (there)
                Draw(picture, s.id, wide - 10f, tall - 10f);
            Paint();
        }

        static void Draw(RawImage on, string id, float wide, float tall)
        {
            var p = Items.Picture(id);
            on.texture = p;
            var r = on.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
            if (!p)
                return;
            // long guns have room above and below them in their pictures
            var k = Kit.PlaceFor(id) == "primary" ? Mathf.Min(wide / p.width * 1.04f, tall / p.height * 1.5f) : Mathf.Min(wide / p.width, tall / p.height);
            r.sizeDelta = new Vector2(p.width, p.height) * k;
        }

        void Paint()
        {
            var c = new Color(1, 1, 1, stack == null ? 0.055f : 0.1f);
            if (stack != null && !unseen)
            {
                c = colors[Items.Kind(stack.id)] * 0.3f;
                c.a = 0.75f;
            }
            if (over && Full && thrown != null && where != "other" && Dropping)
                c = new Color(0.85f, 0.16f, 0.12f, 0.8f);
            back.color = over ? Color.Lerp(c, Color.white, 0.2f) : c;
        }

        // ================================================================= the mouse
        bool Full => stack != null && !unseen;

        /// <summary>X is held: a click drops it.</summary>
        public static bool Dropping => Keyboard.current != null && Keyboard.current.xKey.isPressed;

        /// <summary>X went down or up while the mouse is on it.</summary>
        public void Repaint() => Paint();

        public void OnPointerEnter(PointerEventData e)
        {
            over = true;
            Paint();
            pointed?.Invoke(this);
        }

        public void OnPointerExit(PointerEventData e)
        {
            over = false;
            Paint();
            pointed?.Invoke(null);
        }

        /// <summary>The menu comes the moment the button goes down, where the mouse is then.</summary>
        public void OnPointerDown(PointerEventData e)
        {
            if (Full && e.button == PointerEventData.InputButton.Right)
                options?.Invoke(this);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!Full)
                return;
            if (e.button == PointerEventData.InputButton.Left && Dropping)
                thrown?.Invoke(this, stack.n);
            else if (e.button == PointerEventData.InputButton.Left && e.clickCount == 2)
                twice?.Invoke(this);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (!Full || moved == null || e.button != PointerEventData.InputButton.Left)
                return;
            dragging = this;
            amount = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed ? Mathf.CeilToInt(stack.n / 2f) : stack.n;
            var p = new GameObject("Dragged", typeof(RawImage)).GetComponent<RawImage>();
            p.raycastTarget = false;
            p.transform.SetParent(GetComponentInParent<Canvas>().transform, false);
            p.color = new Color(1, 1, 1, 0.9f);
            Draw(p, stack.id, wide - 10f, tall - 10f);
            ghost = p.gameObject;
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (dragging == this)
                ghost.transform.position = e.position;
        }

        public void OnDrop(PointerEventData e)
        {
            if (dragging && dragging != this && !unseen)
                moved?.Invoke(dragging, this, amount);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (dragging != this)
                return;
            Stop();
            var on = e.pointerCurrentRaycast.gameObject;
            if (Full && (!on || on.name == "Dim"))
                thrown?.Invoke(this, amount);
        }

        static void Stop()
        {
            dragging = null;
            Destroy(ghost);
        }

        void OnDisable()
        {
            if (dragging == this)
                Stop();
        }
    }
}
