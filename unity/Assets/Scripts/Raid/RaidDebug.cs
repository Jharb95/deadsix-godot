using System;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// What's in the debug menu (F1) at home and in The Trenches. See DebugMenu for where it's available. Things you get here are
    /// real: they stay in your bag and your stash.
    /// </summary>
    public static class RaidDebug
    {
        static readonly (string name, string[] kinds)[] groups =
        {
            ("Guns", new[] { "gun" }), ("Ammo  (a full stack each)", new[] { "ammo" }), ("Armor, medicine, backpacks", new[] { "vest", "plate", "heal", "bag" }),
            ("Keys, drills, C4, tickets", new[] { "key", "tool", "ticket" }), ("Valuables", new[] { "valuable" }), ("Materials, food", new[] { "material", "food" }),
        };

        /// <summary>A button for everything in the game that you can carry. New items turn up here by themselves.</summary>
        public static void Items(DebugMenu menu, Action<Stack> give, string where = "Give me")
        {
            var many = 1;
            menu.Category("Items");
            menu.Section(where);
            menu.Slide("How many", 1, 10, () => many, to => many = Mathf.RoundToInt(to), to => to.ToString("0"));
            foreach (var (name, kinds) in groups)
            {
                menu.Section(name);
                var all = DeadSix.Items.Everything.Where(i => kinds.Contains(i.kind)).OrderBy(i => i.value).ToArray();
                for (var i = 0; i < all.Length; i += 3)
                    menu.Row(all.Skip(i).Take(3).Select(item => (item.name, (Action)(() =>
                    {
                        for (var n = 0; n < many; n++)
                            give(One(item));
                    }))).ToArray());
            }
        }

        static Stack One(DeadSix.Items.Item i) => i.kind switch
        {
            "gun" => Stack.Loaded(i.id),
            "ammo" => Stack.Of(i.id, i.most),
            "vest" => new Stack { id = i.id, n = 1, armor = Vitals.VestPlates * Vitals.Plate },
            _ when i.id == Tickets.Winner => new Stack { id = i.id, n = 1, mag = Tickets.Prizes[UnityEngine.Random.Range(0, Tickets.Prizes.Length)].prize },
            _ => Stack.Of(i.id),
        };

        /// <param name="added">called afterwards, for places that don't show how much you have</param>
        public static void Money(DebugMenu menu, Action added = null)
        {
            (string, Action) More(int much) => ($"+{Ui.Money(much)}", () =>
            {
                Profile.Me.cash += much;
                added?.Invoke();
            });
            menu.Category("Money");
            menu.Section(added == null ? "Money at home" : "Money at home  (also buys cars here)");
            menu.Row(More(10000), More(100000));
        }

        /// <summary>Cash in your bag. Like any other loot, you lose it if you don't get out.</summary>
        public static void CashInBag(DebugMenu menu, Action<Stack> give)
        {
            (string, Action) Bundles(int thousands) => (Ui.Money(thousands * 1000), () =>
            {
                for (var left = thousands; left > 0; left -= DeadSix.Items.Most("cash_bundle"))
                    give(Stack.Of("cash_bundle", Mathf.Min(left, DeadSix.Items.Most("cash_bundle"))));
            });
            menu.Category("Money");
            menu.Section("Cash in your bag");
            menu.Row(Bundles(1), Bundles(10), Bundles(50));
        }
    }
}
