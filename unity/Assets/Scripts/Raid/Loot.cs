using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>What you find where.</summary>
    public static class Loot
    {
        const int RichRolls = 1;                    // in risky places everything holds this much more
        const float RichRare = 2.5f;                // and what's rare turns up more often

        public class Table
        {
            public string name;
            public int fewest, most;                // how many times something is picked from the list
            public (string id, float odds, int fewest, int most)[] items;      // odds: how likely compared to the others
        }

        public static readonly Dictionary<string, Table> Tables = new Dictionary<string, Table>
        {
            ["crate"] = new Table
            {
                name = "Supply crate", fewest = 2, most = 4,
                items = new[]
                {
                    ("scrap", 5f, 2, 8), ("cloth", 5f, 2, 8), ("electronics", 2f, 1, 3), ("food", 3f, 1, 3), ("water", 3f, 1, 3), ("ammo_762", 2f, 15, 45),
                    ("ammo_12g", 2f, 6, 18), ("bag_small", 0.8f, 1, 1), ("plate", 1f, 1, 1), ("m870", 0.35f, 1, 1), ("uzi", 0.35f, 1, 1), ("ticket", 1.4f, 1, 1),
                },
            },
            ["duffel"] = new Table
            {
                name = "Duffel bag", fewest = 2, most = 4,
                items = new[]
                {
                    ("cloth", 4f, 1, 5), ("cash", 5f, 1, 6), ("phone", 2f, 1, 1), ("wallet", 3f, 1, 2), ("bandage", 3f, 1, 2), ("ammo_9mm", 4f, 15, 60),
                    ("glock", 0.6f, 1, 1), ("mp5", 0.4f, 1, 1), ("laptop", 0.8f, 1, 1), ("vest", 0.4f, 1, 1), ("bag_large", 0.25f, 1, 1), ("key_green", 1.2f, 1, 1), ("ticket", 1.7f, 1, 2),
                },
            },
            // C4 is meant to be the rarest thing there is: Muzz's rule. In most raids there is none in the whole city (RaidTest counts it)
            ["toolbox"] = new Table
            {
                name = "Toolbox", fewest = 1, most = 3,
                items = new[] { ("scrap", 6f, 3, 10), ("electronics", 4f, 1, 4), ("cloth", 2f, 1, 3), ("ammo_12g", 1f, 4, 12), ("drill", 0.5f, 1, 1), ("vault_drill", 0.1f, 1, 1), ("c4", 0.006f, 1, 1), ("ticket", 1.1f, 1, 1) },
            },
            // no lottery tickets in here: Muzz's rule
            ["medical"] = new Table
            {
                name = "First aid cabinet", fewest = 2, most = 3,
                items = new[] { ("bandage", 6f, 1, 4), ("painkillers", 4f, 1, 3), ("medkit", 2f, 1, 1), ("cloth", 2f, 1, 4), ("water", 2f, 1, 2) },
            },
            ["ammo"] = new Table
            {
                name = "Ammo cans", fewest = 2, most = 4,
                items = new[]
                {
                    ("ammo_9mm", 4f, 30, 90), ("ammo_556", 4f, 30, 90), ("ammo_762", 4f, 30, 90), ("ammo_12g", 3f, 10, 30), ("ammo_50", 0.7f, 5, 10),
                    ("plate", 2f, 1, 2), ("m4", 0.4f, 1, 1), ("ak47", 0.4f, 1, 1), ("vest", 0.7f, 1, 1),
                },
            },
            ["register"] = new Table
            {
                name = "Cash register", fewest = 1, most = 2,
                items = new[] { ("cash", 9f, 2, 9), ("wallet", 1f, 1, 1), ("phone", 1f, 1, 1), ("key_green", 1f, 1, 1), ("ticket", 1.6f, 1, 3) },
            },
            // green keys lie around in drawers, tills and bags. Purple ones are in green safes, gold ones in purple safes
            ["safe"] = new Table
            {
                name = "Safe", fewest = 2, most = 4,
                items = new[] { ("cash", 6f, 6, 20), ("jewelry", 4f, 1, 2), ("watch", 3f, 1, 1), ("key_purple", 4f, 1, 1), ("gold", 1f, 1, 1), ("medicine", 1f, 1, 3), ("electronics", 1f, 2, 5) },
            },
            ["safe drill"] = new Table
            {
                name = "Big safe", fewest = 3, most = 5,
                items = new[] { ("cash", 7f, 10, 20), ("gold", 3f, 1, 1), ("jewelry", 4f, 1, 2), ("watch", 3f, 1, 1), ("laptop", 1.5f, 1, 1), ("key_purple", 1.5f, 1, 1), ("key_gold", 0.4f, 1, 1), ("vault_drill", 0.4f, 1, 1), ("c4", 0.024f, 1, 1) },
            },
            ["safe purple"] = new Table
            {
                name = "Safe", fewest = 3, most = 5,
                items = new[] { ("cash", 4f, 12, 20), ("gold", 4f, 1, 1), ("jewelry", 4f, 1, 2), ("watch", 3f, 1, 1), ("key_gold", 3f, 1, 1), ("bag_large", 1f, 1, 1), ("scar", 0.6f, 1, 1), ("c4", 0.06f, 1, 1) },
            },
            ["safe gold"] = new Table
            {
                name = "Vault safe", fewest = 4, most = 6,
                items = new[] { ("gold", 9f, 1, 2), ("jewelry", 3f, 2, 2), ("watch", 2f, 1, 1), ("cash", 4f, 20, 20), ("barrett", 0.5f, 1, 1), ("c4", 0.12f, 1, 1) },
            },
            // ------------------------------------------------- shelves and the like: they stand in the city already
            ["liquor"] = Shelf("Liquor shelf", 1, 3, ("liquor", 8f, 1, 2), ("water", 1.5f, 1, 2), ("cash", 0.5f, 1, 3)),
            ["medicine"] = Shelf("Medicine shelf", 1, 3, ("medicine", 5f, 1, 2), ("bandage", 4f, 1, 3), ("painkillers", 4f, 1, 2), ("medkit", 0.9f, 1, 1)),
            ["groceries"] = Shelf("Shelf", 1, 2, ("food", 6f, 1, 3), ("water", 3f, 1, 3), ("bandage", 0.6f, 1, 2), ("cloth", 0.6f, 1, 3)),
            ["drinks"] = Shelf("Fridge", 1, 2, ("water", 8f, 1, 4), ("food", 1f, 1, 1), ("liquor", 0.7f, 1, 1)),
            ["jewelry"] = Shelf("Jewelry case", 1, 3, ("jewelry", 5f, 1, 2), ("watch", 3f, 1, 1), ("phone", 1f, 1, 1), ("gold", 0.2f, 1, 1)),
            ["clothes"] = Shelf("Clothes", 1, 2, ("cloth", 7f, 2, 6), ("wallet", 1f, 1, 1), ("bag_small", 0.7f, 1, 1), ("ticket", 0.8f, 1, 1)),
            ["tools"] = Shelf("Tools", 1, 3, ("scrap", 5f, 2, 7), ("electronics", 2f, 1, 3), ("ammo_12g", 1f, 4, 12), ("drill", 0.9f, 1, 1), ("vault_drill", 0.12f, 1, 1), ("c4", 0.006f, 1, 1)),
            ["electronics"] = Shelf("Electronics", 1, 3, ("electronics", 5f, 1, 4), ("phone", 3f, 1, 2), ("laptop", 1.5f, 1, 1)),
            ["guns"] = Shelf("Gun rack", 1, 3, ("ammo_556", 4f, 15, 60), ("ammo_9mm", 4f, 20, 60), ("ammo_12g", 3f, 5, 20), ("plate", 1.5f, 1, 1), ("vest", 0.5f, 1, 1),
                ("m870", 0.9f, 1, 1), ("mp5", 0.7f, 1, 1), ("m4", 0.4f, 1, 1), ("c4", 0.01f, 1, 1)),
            ["drawers"] = Shelf("Drawers", 1, 2, ("cash", 3f, 1, 4), ("wallet", 2f, 1, 1), ("phone", 1f, 1, 1), ("electronics", 1f, 1, 2), ("key_green", 2.5f, 1, 1), ("key_purple", 0.15f, 1, 1), ("ticket", 1.3f, 1, 2)),
            ["deposit"] = Shelf("Deposit boxes", 1, 2, ("cash", 5f, 3, 12), ("jewelry", 3f, 1, 1), ("watch", 2f, 1, 1), ("gold", 0.4f, 1, 1)),
            ["drill"] = new Table { name = "Drill", fewest = 1, most = 1, items = new[] { ("drill", 1f, 1, 1) } },       // you take the thing itself
            ["cash"] = new Table { name = "Cash pallet", items = new (string, float, int, int)[0] },                   // see Cash
            ["vault"] = new Table { name = "Bank vault", items = new (string, float, int, int)[0] },
            ["bank"] = new Table { name = "Bank doors", items = new (string, float, int, int)[0] },
            ["hatch"] = new Table { name = "Escape hatch", items = new (string, float, int, int)[0] },
            ["body"] = new Table
            {
                name = "Body", fewest = 1, most = 3,
                items = new[]
                {
                    ("cash", 5f, 1, 6), ("wallet", 4f, 1, 1), ("phone", 3f, 1, 1), ("bandage", 4f, 1, 2), ("scrap", 3f, 1, 5), ("electronics", 2f, 1, 3),
                    ("jewelry", 1f, 1, 1), ("watch", 0.6f, 1, 1), ("painkillers", 2f, 1, 1), ("food", 2f, 1, 2), ("key_green", 0.8f, 1, 1), ("ticket", 1.6f, 1, 1),
                },
            },
            ["bag"] = new Table { name = "Dropped things", items = new (string, float, int, int)[0] },
        };

        static Table Shelf(string name, int fewest, int most, params (string, float, int, int)[] items) => new Table { name = name, fewest = fewest, most = most, items = items };

        const int CashFrom = 10, CashTo = 25;       // thousands

        /// <summary>What's on a pallet in the bank's vault: 10,000 to 25,000. Half of them have less than 14,000, and one in sixty all 25,000.</summary>
        public static List<Stack> Cash()
        {
            var left = CashFrom + Mathf.RoundToInt((CashTo - CashFrom) * Mathf.Pow(Random.value, 2f));
            var all = new List<Stack>();
            for (; left > 0; left -= all[all.Count - 1].n)
                all.Add(Stack.Of("cash_bundle", Mathf.Min(left, Items.Most("cash_bundle"))));
            return all;
        }

        public static List<Stack> Roll(string kind, bool rich = false)
        {
            var t = Tables[kind];
            float Odds((string, float odds, int, int) e) => e.odds * (rich && e.odds <= 1f ? RichRare : 1f);
            var all = t.items.Sum(e => Odds(e));
            var found = new List<Stack>();
            for (var i = Random.Range(t.fewest, t.most + 1) + (rich ? RichRolls : 0); i > 0 && all > 0f; i--)
            {
                var pick = Random.value * all;
                foreach (var e in t.items)
                {
                    pick -= Odds(e);
                    if (pick > 0f)
                        continue;
                    Add(found, Items.Kind(e.id) == "gun" ? Stack.Loaded(e.id) : Stack.Of(e.id, Random.Range(e.fewest, e.most + 1)));
                    break;
                }
            }
            return found;
        }

        static void Add(List<Stack> list, Stack s)
        {
            var same = list.Find(have => have.id == s.id && have.n + s.n <= Items.Most(s.id));
            if (same != null)
                same.n += s.n;
            else
                list.Add(s);
        }

        /// <summary>What a bot had on it. searched: how many places it went through before.</summary>
        public static List<Stack> OfBot(string gun, float armor, int searched)
        {
            var g = Stack.Loaded(gun);
            g.mag = Random.Range(0, g.mag + 1);
            var ammo = Items.AmmoOf[gun];
            var had = new List<Stack> { g, Stack.Of(ammo, Random.Range(8, Mathf.Min(45, Items.Most(ammo)) + 1)) };
            if (armor > 0f || Random.value < 0.4f)
                had.Add(new Stack { id = "vest", n = 1, armor = Mathf.Clamp(armor, 0f, Vitals.VestPlates * Vitals.Plate) });
            if (Random.value < 0.45f)
                had.Add(Stack.Of("bag_small"));
            foreach (var s in Roll("body"))
                Add(had, s);
            var places = new[] { "duffel", "crate", "register" };
            for (var i = Mathf.Min(searched, 4); i > 0; i--)
                if (Roll(places[Random.Range(0, places.Length)]).FirstOrDefault() is Stack s)
                    Add(had, s);
            return had;
        }
    }
}
