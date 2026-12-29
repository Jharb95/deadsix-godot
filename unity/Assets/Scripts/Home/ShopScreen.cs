using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// The trader at your hideout: buy on the left, your stash on the right. He doesn't buy anything from you. For that you
    /// have to go to the pawn shop in The Trenches, with what you want to sell in your bag: OpenPawn is its counter.
    /// </summary>
    public class ShopScreen : MonoBehaviour
    {
        static readonly (string name, string[] kinds)[] tabs =
        {
            ("Guns", new[] { "gun" }), ("Ammo", new[] { "ammo" }), ("Armor, medicine", new[] { "vest", "plate", "heal", "bag" }), ("Tools", new[] { "tool" }),
        };
        // how many you buy at once
        static readonly Dictionary<string, int> packs = new Dictionary<string, int> { ["ammo_9mm"] = 60, ["ammo_556"] = 30, ["ammo_762"] = 30, ["ammo_12g"] = 20, ["ammo_50"] = 10 };
        const float OfferWide = 186f, OfferTall = 112f, Tall = 800f, BuyWide = 3 * (OfferWide + 6) + 2 * Ui.Edge;
        const int Columns = 10;
        const float Step = ItemSlot.Size + ItemSlot.Gap, SellWide = Columns * Step + 2 * Ui.Edge;
        static readonly Color cant = new Color(1f, 0.45f, 0.4f);

        Transform buy, sell, shelf, mine;
        Text cash, about, all;
        Image allButton;
        int tab;
        Kit selling;                                // at the pawn shop: what you carry. Null at home
        Action<List<Stack>> noRoom;                 // there: rolls of money you couldn't hold

        /// <summary>What the pawn shop looks at: your pockets and your bag, not what you wear.</summary>
        Stack[] Mine => selling != null ? selling.pockets.Concat(selling.pack).ToArray() : Profile.Me.stash;
        static bool Sells(Stack s) => s != null && !Items.Money(s.id);
        static bool Valuable(Stack s) => Sells(s) && Items.Kind(s.id) == "valuable";

        /// <summary>The counter of the pawn shop, in a raid: click what you carry to sell it. You're paid in a roll of cash in your bag.</summary>
        public static ShopScreen OpenPawn(Transform canvas, Kit kit, Action<List<Stack>> noRoom, Action closed)
        {
            var s = Ui.Dim(canvas, 0.45f).gameObject.AddComponent<ShopScreen>();
            (s.selling, s.noRoom) = (kit, noRoom);
            s.Build(closed);
            return s;
        }

        public static ShopScreen Open(Transform canvas, Action closed)
        {
            var s = Ui.Dim(canvas, 0.45f).gameObject.AddComponent<ShopScreen>();
            s.Build(closed);
            return s;
        }

        void Build(Action closed)
        {
            if (selling != null)
            {
                sell = Ui.Sheet(transform, SellWide, PawnTall);
                Ui.Words(sell, Items.Pawn.ToUpperInvariant() + ": click what you want to sell", Ui.Edge, 14, 600, 24, null, true);
                cash = Ui.Words(sell, "", Ui.Edge, 46, 600, 22, MenuScreen.gold, true);
                Ui.Button(sell, "Close", SellWide - Ui.Edge - 130, 14, 130, 46, Style.plain, closed, 20);
                Ui.Note(sell, "You're paid in cash, in your bag. It isn't yours until you're out of the city: die and whoever finds you takes it.",
                    Ui.Edge, PawnTall - 184, SellWide - 2 * Ui.Edge, 50, 18);
                about = Ui.Note(sell, "", Ui.Edge, PawnTall - 130, SellWide - 2 * Ui.Edge, 50, 18);
                allButton = Ui.Button(sell, " ", Ui.Edge, PawnTall - 72, 420, 50, Style.main, SellValuables, 20);
                all = allButton.GetComponentInChildren<Text>();
                Refresh();
                return;
            }
            buy = Ui.Sheet(transform, BuyWide, Tall, -SellWide / 2 - 9);
            sell = Ui.Sheet(transform, SellWide, Tall, BuyWide / 2 + 9);
            Ui.Words(buy, "TRADER", Ui.Edge, 14, 300, 30, null, true);
            cash = Ui.Words(buy, "", BuyWide - Ui.Edge - 300, 14, 300, 30, MenuScreen.gold, true);
            cash.alignment = TextAnchor.MiddleRight;
            Ui.Choose(buy, tabs.Select(t => t.name).ToArray(), Ui.Edge, 72, BuyWide - 2 * Ui.Edge, 0, i =>
            {
                tab = i;
                Refresh();
            });
            Ui.Words(sell, "Your stash", Ui.Edge, 14, 600, 24, null, true);
            Ui.Button(sell, "Close", SellWide - Ui.Edge - 130, 14, 130, 46, Style.plain, closed, 20);
            about = Ui.Note(sell, "", Ui.Edge, Tall - 130, SellWide - 2 * Ui.Edge, 50, 18);
            Ui.Note(sell, NoSale, Ui.Edge, Tall - 76, SellWide - 2 * Ui.Edge, 50, 18);
            Refresh();
        }

        const float PawnTall = 640f;
        public const string NoSale = "The trader doesn't buy. " + Items.Pawn + " in The Trenches does: take it with you and sell it at the counter there.";

        /// <summary>An empty layer over a sheet, for what is made anew every time.</summary>
        static Transform Fresh(ref Transform old, Transform on)
        {
            if (old)
                Destroy(old.gameObject);
            var b = MenuScreen.Box(on, 0, 0, 0, 0, Color.clear);
            b.raycastTarget = false;
            return old = b.transform;
        }

        void Refresh()
        {
            var me = Profile.Me;
            var pawn = selling != null;
            var list = Mine;
            cash.text = pawn ? "Cash on you   " + Ui.Money(list.Where(s => s != null && Items.Money(s.id)).Sum(Items.Worth)) : Ui.Money(me.cash);
            Fresh(ref mine, sell);
            if (!pawn)
            {
                Fresh(ref shelf, buy);
                var offers = Items.Everything.Where(i => tabs[tab].kinds.Contains(i.kind)).OrderBy(i => i.value).ToArray();
                for (var i = 0; i < offers.Length; i++)
                    Offer(offers[i].id, packs.TryGetValue(offers[i].id, out var n) ? n : 1, Ui.Edge + i % 3 * (OfferWide + 6), 136 + i / 3 * (OfferTall + 6));
            }
            for (var i = 0; i < list.Length; i++)
            {
                if (list[i] == null)
                    continue;
                var s = list[i];
                float x = Ui.Edge + i % Columns * Step, y = (pawn ? 92 : 76) + i / Columns * (Step + 18);
                var sells = pawn && Sells(s);
                Tile(mine, s, x, y, ItemSlot.Size, ItemSlot.Size, sells ? () => Sell(s) : (Action)null, $"{Items.Title(s.id)}: {Items.About(s)}");
                if (sells || !pawn)
                    Price(mine, Ui.Money(Items.Worth(s)), x, y + ItemSlot.Size, ItemSlot.Size, pawn ? MenuScreen.gold : MenuScreen.dim);
            }
            if (!pawn)
                return;
            var total = list.Where(Valuable).Sum(Items.Worth);
            all.text = "Sell all valuables   " + Ui.Money(total);
            allButton.GetComponent<Button>().interactable = total > 0;
        }

        void Tile(Transform on, Stack s, float x, float y, float wide, float tall, Action click, string words)
        {
            var slot = ItemSlot.Make(on, x, y, "", 0, wide, tall);
            slot.Show(s);
            slot.pointed = over => about.text = over ? words : "";
            if (click == null)
                return;
            var b = slot.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => click());
        }

        static void Price(Transform on, string words, float x, float y, float wide, Color color)
        {
            var t = MenuScreen.Words(on, words, x - 10, y, wide + 20, 20, 14, color, FontStyle.Bold);
            t.alignment = TextAnchor.MiddleCenter;
        }

        static Stack Sample(string id, int n) => Items.Kind(id) == "gun" ? Stack.Loaded(id) : Stack.Of(id, n);

        void Offer(string id, int n, float x, float y)
        {
            var cost = Items.Price(id) * n;
            var s = Sample(id, n);
            var words = Items.Kind(id) == "vest" ? $"Comes empty and holds {Vitals.VestPlates} plates" : Items.About(s);
            Tile(shelf, s, x, y, OfferWide, OfferTall - 24, () => Buy(id, n), $"{Items.Title(id)}: {words}");
            Price(shelf, $"{Items.Title(id)}   {Ui.Money(cost)}", x, y + OfferTall - 23, OfferWide, cost <= Profile.Me.cash ? MenuScreen.gold : cant);
        }

        void Buy(string id, int n)
        {
            var why = Profile.Me.Buy(id, n);
            Sfx.Play(why == null ? "buy" : "deny", -7f);
            Refresh();
            about.text = why ?? Items.Title(id) + " is in your stash";
        }

        void Sell(Stack one)
        {
            Sold(s => s == one);
            Sfx.Play("buy", -8f, 1.15f);
            about.text = "";
            Refresh();
        }

        void SellValuables()
        {
            Sold(Valuable);
            Sfx.Play("buy", -6f);
            Refresh();
        }

        /// <summary>The pawn shop takes these out of your pockets and bag, and puts the money for them there.</summary>
        void Sold(Func<Stack, bool> which)
        {
            var money = 0;
            foreach (var list in new[] { selling.pockets, selling.pack })
                for (var i = 0; i < list.Length; i++)
                {
                    if (!Sells(list[i]) || !which(list[i]))
                        continue;
                    money += Items.Worth(list[i]);
                    list[i] = null;
                }
            var left = selling.Pay(money);            // tells the kit it changed, too
            if (left.Count > 0)
                noRoom?.Invoke(left);
        }
    }
}
