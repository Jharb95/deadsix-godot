using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// What you're carrying, and next to it what you're looking into: a container in the city, a body, or your stash at home.
    /// The other half is an OtherSide; this screen only moves things.
    /// </summary>
    public class BagScreen : MonoBehaviour
    {
        const int Columns = 6;
        const float Step = ItemSlot.Size + ItemSlot.Gap, Wide = Columns * Step - ItemSlot.Gap + 2 * Ui.Edge;
        const float FindTime = 0.28f;                   // seconds for each thing you find

        /// <summary>The other half of the screen. In a raid the answer can come a moment later, because the host decides.</summary>
        public abstract class OtherSide
        {
            public virtual string Title => "";
            public virtual int Size => 0;
            public virtual IReadOnlyList<Stack> List => Array.Empty<Stack>();
            /// <summary>n of stack i, to that place in the kit (null: wherever there's room).</summary>
            public virtual void Take(int i, int n, string where, int slot) { }
            /// <param name="at">where you let go of it, or -1</param>
            public virtual void Give(Stack s, int at) { }
            public virtual void Shift(int from, int to, int n) { }
            /// <summary>Can you put things on the ground here?</summary>
            public virtual bool Drops => false;
            public virtual void Drop(Stack s) { }
        }

        [NonSerialized] public Kit kit;                 // or the editor would put empty things in the free slots
        public OtherSide side;
        public bool keepAGun;                           // in the city you can't put your last gun away
        public Action<string> use;                      // something to heal with; null where you can't
        public Action<bool> scratch;                    // a lottery ticket; true: one out of the stash
        public bool searching;                          // things on the other side turn up one after the other

        readonly List<ItemSlot> mine = new List<ItemSlot>(), others = new List<ItemSlot>();
        Transform left, right;
        Text packTitle, otherTitle, title, about, worth;
        int madeFor = -1;
        float shown;

        public static BagScreen Open(Transform canvas, Kit kit, OtherSide side, Action<BagScreen> setUp = null)
        {
            var s = Ui.Dim(canvas, 0.45f).gameObject.AddComponent<BagScreen>();
            s.kit = kit;
            s.side = side;
            setUp?.Invoke(s);
            s.Build();
            return s;
        }

        void Build()
        {
            var two = side.Size > 0;
            left = Ui.Sheet(transform, Wide, 750, two ? -Wide / 2 - 9 : 0);
            Ui.Words(left, "YOU", Ui.Edge, 14, 200, 28, null, true);
            worth = Ui.Words(left, "", Wide - Ui.Edge - 250, 18, 250, 20, MenuScreen.gold, true);
            worth.alignment = TextAnchor.MiddleRight;
            var x = Ui.Edge;
            foreach (var (where, wide, hint) in new[] { ("primary", 3 * Step - ItemSlot.Gap, "GUN"), ("sidearm", ItemSlot.Size, "PISTOL"), ("vest", ItemSlot.Size, "ARMOR"), ("bag", ItemSlot.Size, "BAG") })
            {
                Slot(left, mine, x, 66, where, 0, wide, hint);
                x += wide + ItemSlot.Gap;
            }
            Ui.Words(left, "Pockets", Ui.Edge, 152, 300, 18, MenuScreen.gold);
            for (var i = 0; i < Kit.Pockets; i++)
                Slot(left, mine, Ui.Edge + i * Step, 184, "pockets", i);
            packTitle = Ui.Words(left, "", Ui.Edge, 270, 450, 18, MenuScreen.gold);
            title = Ui.Words(left, "", Ui.Edge, 640, Wide - 2 * Ui.Edge, 20, null, true);
            about = Ui.Note(left, "", Ui.Edge, 674, Wide - 2 * Ui.Edge, 62, 16);
            if (two)
            {
                var rows = Mathf.CeilToInt(side.Size / (float)Columns);
                right = Ui.Sheet(transform, Wide, Mathf.Max(750, 66 + rows * Step + Ui.Edge), Wide / 2 + 9);
                otherTitle = Ui.Words(right, "", Ui.Edge, 14, Wide - 220, 28, null, true);
                if (side.Drops)
                    Ui.Button(right, "Take all  [F]", Wide - Ui.Edge - 170, 14, 170, 42, Style.main, TakeAll, 18);
            }
            kit.Changed += Refresh;
            Point(null);
            Refresh();
        }

        void OnDestroy() => kit.Changed -= Refresh;

        void Slot(Transform on, List<ItemSlot> to, float x, float y, string where, int i, float wide = ItemSlot.Size, string hint = "")
        {
            var s = ItemSlot.Make(on, x, y, where, i, wide, ItemSlot.Size, hint);
            s.moved = Move;
            s.options = Options;
            s.twice = Twice;
            s.pointed = Point;
            s.thrown = Throw;
            to.Add(s);
        }

        public void Refresh()
        {
            if (madeFor != kit.pack.Length)
            {
                madeFor = kit.pack.Length;
                foreach (var old in mine.Where(s => s.where == "pack"))
                    Destroy(old.gameObject);
                mine.RemoveAll(s => s.where == "pack");
                for (var i = 0; i < madeFor; i++)
                    Slot(left, mine, Ui.Edge + i % Columns * Step, 302 + i / Columns * Step, "pack", i);
                packTitle.text = madeFor > 0 ? "Backpack" : "No backpack: only your pockets";
            }
            foreach (var s in mine)
                s.Show(kit.At(s.where, s.index));
            if (menuOn && menuOn.stack != menuFor)
                ItemMenu.Shut();
            worth.text = Ui.Money(Items.Total(kit.Everything));
            if (!right)
                return;
            otherTitle.text = side.Title.ToUpperInvariant();
            while (others.Count < side.Size)
                Slot(right, others, Ui.Edge + others.Count % Columns * Step, 66 + others.Count / Columns * Step, "other", others.Count);
            for (var i = 0; i < others.Count; i++)
            {
                var there = i < side.List.Count ? side.List[i] : null;
                others[i].unseen = there != null && searching && shown < i + 1;
                others[i].Show(there);
            }
        }

        void Update()
        {
            if (full && (fullLeft -= Time.unscaledDeltaTime) <= 0f)
                full.gameObject.SetActive(false);
            if (pointing && dropping != ItemSlot.Dropping)
                pointing.Repaint();
            dropping = ItemSlot.Dropping;
            Sweep();
            if (side.Drops && right && Controls.Pressed(Key.F))
                TakeAll();
            if (!searching || shown >= side.List.Count)
                return;
            var before = (int)shown;
            shown += Time.deltaTime / FindTime;
            if ((int)shown == before)
                return;
            Sfx.Play("ui_hover", -8f);
            Refresh();
        }

        ItemSlot swept;

        /// <summary>
        /// G held down: whatever the mouse is on goes across. Once for each time it gets there, or something you have no room for
        /// would go there and back all the time.
        /// </summary>
        void Sweep()
        {
            var held = Keyboard.current != null && Keyboard.current.gKey.isPressed;
            if (!held || swept != pointing)
                swept = null;
            if (!held || swept || !right || !pointing || pointing.stack == null || pointing.unseen || ItemSlot.Dragging)
                return;
            swept = pointing;
            ItemMenu.Shut();
            Quick(pointing);
        }

        ItemSlot pointing;
        bool dropping;

        void Point(ItemSlot s)
        {
            pointing = s;
            var there = s && s.stack != null && !s.unseen;
            title.text = there ? $"{Items.Title(s.stack.id)}   {Ui.Money(Items.Worth(s.stack))}" : "";
            about.text = there ? Items.About(s.stack) : "Right click: options     Double click: " + (AtHome ? "equip" : right ? "other side" : "use or wear") + (right ? "     Hold G: move what you point at" : "") + (side.Drops ? "     Hold X and click: drop" : "") + "     Shift and drag: half";
        }

        // ================================================================= moving things
        void No(string why)
        {
            Sfx.Play("deny", -10f);
            title.text = why;
        }

        static void Rustle() => Sfx.Play("rustle", -14f, Random.Range(0.95f, 1.1f));

        /// <summary>Your stash is open next to it, not something in the city.</summary>
        bool AtHome => right && !side.Drops;

        /// <summary>
        /// The square shows something that isn't there any more. Moving that would make a copy of it, so look again instead.
        /// </summary>
        bool Gone(ItemSlot a)
        {
            var there = a.where != "other" ? kit.At(a.where, a.index) : a.index < side.List.Count ? side.List[a.index] : null;
            if (a.stack != null && a.stack == there)
                return false;
            Refresh();
            return true;
        }

        bool LastGun(ItemSlot a) => keepAGun && (a.where == "primary" && kit.At("sidearm") == null || a.where == "sidearm" && kit.At("primary") == null);

        /// <summary>Why this can't leave its slot, or null.</summary>
        string Stuck(ItemSlot a) => !kit.Fits(a.where, null) ? "Empty your backpack first" : LastGun(a) ? "You need one gun in your hands" : null;

        public void Move(ItemSlot a, ItemSlot b, int n)
        {
            var s = a.stack;
            if (a.unseen || b.unseen || Gone(a))
                return;
            Rustle();
            if (a.where == "other")
            {
                if (b.where == "other")
                    side.Shift(a.index, b.index, n);
                else if (kit.Fits(b.where, s))
                    side.Take(a.index, n, b.where, b.index);
                else
                    No(WontGo(b, s));
                Refresh();
                return;
            }
            n = Mathf.Clamp(n, 1, s.n);
            if (b.where == "other")
            {
                GiveAway(a, n, b.index);
                return;
            }
            var t = kit.At(b.where, b.index);
            if (t != null && t.id == s.id && !s.Alone)                      // on top of the same thing
            {
                var by = Mathf.Min(n, Items.Most(s.id) - t.n);
                t.n += by;
                Lose(a, by);
                kit.Tell();
                return;
            }
            if (t == null && n < s.n)                                       // part of a stack
            {
                Lose(a, n);
                kit.Put(b.where, b.index, s.Copy(n));
                return;
            }
            if (a.where == "bag" && b.where == "pack")
            {
                No("Empty your backpack first");
                return;
            }
            if (!kit.Fits(b.where, s) || t != null && !kit.Fits(a.where, t))
                No(a.where == "bag" ? "Empty your backpack first" : WontGo(b, s));
            else if (t == null && Stuck(a) is string why)
                No(why);
            else
            {
                // the bag's own slot last or first, so there's always room for what moves out of it
                if (b.where == "bag")
                    kit.Set(a.where, a.index, t);
                kit.Set(b.where, b.index, s);
                if (b.where != "bag")
                    kit.Set(a.where, a.index, t);
                kit.Tell();
            }
        }

        static string WontGo(ItemSlot b, Stack s) => b.where == "bag" && Kit.PlaceFor(s.id) == "bag" ? "You're carrying too much for that backpack" : "That doesn't go there";

        void Lose(ItemSlot a, int n)
        {
            a.stack.n -= n;
            if (a.stack.n <= 0)
                kit.Set(a.where, a.index, null);
        }

        /// <summary>Takes n out of a slot of yours, or says why not.</summary>
        bool Part(ItemSlot a, int n, out Stack part)
        {
            part = a.stack.Copy(Mathf.Clamp(n, 1, a.stack.n));
            if (Stuck(a) is string why)
            {
                No(why);
                return false;
            }
            Lose(a, part.n);
            return true;
        }

        void GiveAway(ItemSlot a, int n, int at)
        {
            if (!Part(a, n, out var part))
                return;
            side.Give(part, at);
            kit.Tell();
        }

        void Throw(ItemSlot a, int n)
        {
            if (a.where == "other" || Gone(a))
                return;
            if (!side.Drops)
            {
                No("You can only drop things in The Trenches");
                return;
            }
            if (!Part(a, n, out var part))
                return;
            Rustle();
            side.Drop(part);
            kit.Tell();
        }

        ItemSlot menuOn;
        Stack menuFor;

        /// <summary>Right click: everything you can do with it, in a small menu.</summary>
        public void Options(ItemSlot a)
        {
            if (a.unseen || Gone(a))
                return;
            var s = a.stack;
            var kind = Items.Kind(s.id);
            var worn = Kit.PlaceFor(s.id);
            var yours = a.where != "other";
            var all = new List<(string, Action)>();
            // by the time you choose, somebody else may have taken it
            void Add(string words, Action does) => all.Add((words, () =>
            {
                if (a && a.stack == s && !Gone(a))
                    does();
            }));
            if (kind == "ticket" && scratch != null && (yours || AtHome))
                Add("Scratch", () => scratch(!yours));
            if (kind == "heal" && use != null && yours)
                Add("Use", () => use(s.id));
            if (worn != null && a.where != worn && (yours || AtHome || kit.At(worn) == null))
                Add("Equip", () => Move(a, mine.Find(m => m.where == worn), 1));
            if (yours && a.where == worn)
                Add("Take off", () => TakeOff(a));
            if (!yours)
            {
                Add(AtHome ? "Pack" : "Take", () => Quick(a));
                if (s.n > 1)
                    Add(AtHome ? "Pack half" : "Take half", () =>
                    {
                        Rustle();
                        side.Take(a.index, Mathf.CeilToInt(s.n / 2f), null, 0);
                        Refresh();
                    });
            }
            else if (right)
                Add(AtHome ? "Put in stash" : "Put in here", () => Quick(a));
            if (yours && s.n > 1 && (Array.Exists(kit.pockets, p => p == null) || Array.Exists(kit.pack, p => p == null)))
                Add("Split in half", () => Split(a));
            if (yours && side.Drops)
                Add(s.n > 1 ? "Drop all" : "Drop", () => Throw(a, a.stack.n));
            (menuOn, menuFor) = (a, s);
            ItemMenu.Open(transform, s, Mouse.current?.position.ReadValue() ?? Vector2.zero, all);
        }

        /// <summary>Off your body, into the backpack or a pocket.</summary>
        void TakeOff(ItemSlot a)
        {
            var s = a.stack;
            if (Stuck(a) is string why)
            {
                No(why);
                return;
            }
            if (!Array.Exists(kit.pockets, p => p == null) && (a.where == "bag" || !Array.Exists(kit.pack, p => p == null)))
            {
                Full();
                return;
            }
            Rustle();
            kit.Set(a.where, a.index, null);
            kit.Add(s);
        }

        /// <summary>Half of it to a free place, in the same part of the bag if there's one.</summary>
        void Split(ItemSlot a)
        {
            foreach (var (where, list) in a.where == "pockets" ? new[] { ("pockets", kit.pockets), ("pack", kit.pack) } : new[] { ("pack", kit.pack), ("pockets", kit.pockets) })
            {
                var free = Array.IndexOf(list, null);
                if (free < 0)
                    continue;
                Rustle();
                var half = a.stack.Copy(a.stack.n / 2);
                Lose(a, half.n);
                kit.Put(where, free, half);
                return;
            }
        }

        /// <summary>Double click: across to the other side. With nothing open: use it, or wear it.</summary>
        public void Quick(ItemSlot a)
        {
            if (a.unseen || Gone(a))
                return;
            Rustle();
            if (a.where == "other")
            {
                var (s, n) = (a.stack, a.stack.n);
                side.Take(a.index, n, null, 0);
                Refresh();
                if (AtHome && a.stack == s && s.n == n)
                    Full();
            }
            else if (right)
                GiveAway(a, a.stack.n, -1);
            else if (Items.Kind(a.stack.id) == "heal")
                use?.Invoke(a.stack.id);
            else if (Items.Kind(a.stack.id) == "ticket")
                scratch?.Invoke(false);
            else if (Kit.PlaceFor(a.stack.id) is string worn && a.where != worn)
                Move(a, mine.Find(s => s.where == worn), 1);
        }

        /// <summary>
        /// Double click at home: wear it, and what you wore goes where it came from. On what you wear already it takes it off. Things
        /// you can't wear, and everything in the city, go across, see Quick.
        /// </summary>
        public void Twice(ItemSlot a)
        {
            if (AtHome && a.stack != null && !a.unseen && Kit.PlaceFor(a.stack.id) is string worn && a.where != worn)
                Move(a, mine.Find(s => s.where == worn), 1);
            else
                Quick(a);
        }

        /// <summary>
        /// Everything that fits, from the first square to the last. When something doesn't fit, what comes after it still gets a try.
        /// </summary>
        public void TakeAll()
        {
            shown = 999f;
            Rustle();
            // tried out on a copy first: with friends the host answers later, and what doesn't fit would travel there and back
            var trial = kit.Checked();
            var full = false;
            foreach (var s in side.List.Where(s => s != null).ToArray())
            {
                var had = s.n;
                var left = trial.PutIn(s.Copy(), null, 0);
                full |= left > 0;
                for (var i = 0; left < had && i < side.List.Count; i++)
                    if (side.List[i] == s)
                    {
                        side.Take(i, had - left, null, 0);
                        break;
                    }
            }
            Refresh();
            if (full)
                Full();
        }

        Image full;
        float fullLeft;

        /// <summary>Says above both halves that you can't carry more.</summary>
        public void Full()
        {
            Sfx.Play("deny", -10f);
            if (!full)
            {
                full = Style.Round(MenuScreen.Box(transform, 0, 0, 420, 58, new Color(0.45f, 0.08f, 0.06f, 0.95f)), 8f);
                full.raycastTarget = false;
                var r = full.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(0, -90);
                Ui.Words(full.transform, "Your inventory is full", 0, 10, 420, 25, null, true).alignment = TextAnchor.MiddleCenter;
            }
            full.gameObject.SetActive(true);
            fullLeft = 3f;
        }
    }

    /// <summary>Your stash at home, next to what you're packing.</summary>
    public class StashSide : BagScreen.OtherSide
    {
        static Profile Me => Profile.Me;

        public override string Title => "Your stash";
        public override int Size => Profile.StashSize;
        public override IReadOnlyList<Stack> List => Me.stash;

        public override void Take(int i, int n, string where, int slot)
        {
            var kit = Me.kit;
            var s = Me.stash[i].Copy(Mathf.Min(n, Me.stash[i].n));
            if (where != null && s.n == Me.stash[i].n && kit.At(where, slot) is Stack t && (t.id != s.id || s.Alone))
            {
                Me.stash[i] = t;                        // they change places
                kit.Put(where, slot, s);
                return;
            }
            var from = Me.stash[i];
            from.n -= s.n;
            if (from.n <= 0)
                Me.stash[i] = null;
            var left = kit.PutIn(s, where, slot);
            if (left <= 0)
                return;
            from.n += left;                             // what there's no room for stays where it was
            Me.stash[i] = from;
        }

        public override void Give(Stack s, int at)
        {
            if (at >= 0 && Me.stash[at] == null)
            {
                Me.stash[at] = s;
                return;
            }
            s.n = Me.Store(s);
            if (s.n > 0)                                // the stash is full: keep it
                Me.kit.PutIn(s, null, 0);
        }

        public override void Shift(int from, int to, int n)
        {
            var list = Me.stash;
            Stack a = list[from], b = list[to];
            if (b != null && b.id == a.id && !a.Alone)
            {
                var by = Mathf.Min(Mathf.Min(n, a.n), Items.Most(a.id) - b.n);
                b.n += by;
                a.n -= by;
                if (a.n <= 0)
                    list[from] = null;
            }
            else if (b == null && n < a.n)
            {
                list[to] = a.Copy(n);
                a.n -= n;
            }
            else
                (list[to], list[from]) = (a, b);
        }
    }
}
