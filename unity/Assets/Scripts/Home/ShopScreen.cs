using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>The trader: buy on the left, sell what's in your stash on the right.</summary>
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

        public static ShopScreen Open(Transform canvas, Action closed)
        {
            var s = Ui.Dim(canvas, 0.45f).gameObject.AddComponent<ShopScreen>();
            s.Build(closed);
            return s;
        }

        void Build(Action closed)
        {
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
            Ui.Words(sell, "Your stash: click what you want to sell", Ui.Edge, 14, 600, 24, null, true);
            Ui.Button(sell, "Close", SellWide - Ui.Edge - 130, 14, 130, 46, MenuScreen.plain, closed, 20);
            about = Ui.Note(sell, "", Ui.Edge, Tall - 130, SellWide - 2 * Ui.Edge, 50, 18);
            allButton = Ui.Button(sell, " ", Ui.Edge, Tall - 72, 420, 50, MenuScreen.play, SellValuables, 20);
            all = allButton.GetComponentInChildren<Text>();
            Refresh();
        }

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
            cash.text = Ui.Money(me.cash);
            Fresh(ref shelf, buy);
            Fresh(ref mine, sell);
            var offers = Items.Everything.Where(i => tabs[tab].kinds.Contains(i.kind)).OrderBy(i => i.value).ToArray();
            for (var i = 0; i < offers.Length; i++)
                Offer(offers[i].id, packs.TryGetValue(offers[i].id, out var n) ? n : 1, Ui.Edge + i % 3 * (OfferWide + 6), 136 + i / 3 * (OfferTall + 6));
            for (var i = 0; i < me.stash.Length; i++)
            {
                if (me.stash[i] == null)
                    continue;
                var n = i;
                var s = me.stash[i];
                float x = Ui.Edge + i % Columns * Step, y = 76 + i / Columns * (Step + 18);
                Tile(mine, s, x, y, ItemSlot.Size, ItemSlot.Size, () => Sell(n), $"{Items.Title(s.id)}: {Items.About(s)}");
                Price(mine, Ui.Money(Items.Worth(s)), x, y + ItemSlot.Size, ItemSlot.Size, MenuScreen.gold);
            }
            var total = me.stash.Where(s => s != null && Items.Kind(s.id) == "valuable").Sum(Items.Worth);
            all.text = "Sell all valuables   " + Ui.Money(total);
            allButton.GetComponent<Button>().interactable = total > 0;
        }

        void Tile(Transform on, Stack s, float x, float y, float wide, float tall, Action click, string words)
        {
            var slot = ItemSlot.Make(on, x, y, "", 0, wide, tall);
            slot.Show(s);
            slot.pointed = over => about.text = over ? words : "";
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

        void Sell(int i)
        {
            var one = Profile.Me.stash[i];
            Profile.Me.Sell(s => s == one);
            Sfx.Play("buy", -8f, 1.15f);
            about.text = "";
            Refresh();
        }

        void SellValuables()
        {
            Profile.Me.Sell(s => Items.Kind(s.id) == "valuable");
            Sfx.Play("buy", -6f);
            Refresh();
        }
    }
}
